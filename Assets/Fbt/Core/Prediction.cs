using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Fbt.Core
{
    // One client tick of input. Seq counts client ticks from 1.
    public readonly struct InputFrame
    {
        public readonly uint Seq;
        public readonly Order Order;
        /// <summary>Server tick (fractional) the client was drawing other units at; negative: none yet.</summary>
        public readonly double ViewTick;

        public InputFrame(uint seq, Order order, double viewTick = -1)
        {
            Seq = seq;
            Order = order;
            ViewTick = viewTick;
        }
    }

    // Client side. Keeps a mirror world one round trip ahead of the last snapshot: the own unit
    // with its inputs, every other unit with the orders it last had. On each server snapshot it
    // restores the world and replays the inputs the server has not applied yet.
    // Others in this world are where they will be when this client's input reaches the server
    // (only a new remote order is learned late); the view draws them from RemoteInterpolation instead.
    public sealed class ClientPrediction
    {
        /// <summary>Bounds replay work after a long stall so reconciliation cannot trigger a freeze spiral.</summary>
        public const int MaxPending = Simulation.TickRate;

        readonly List<InputFrame> pending = new List<InputFrame>();
        readonly Stopwatch resimTimer = new Stopwatch();
        readonly ByteArrayReadStream readStream = new ByteArrayReadStream();
        readonly BinaryReader readReader;
        uint nextSeq = 1;
        long lastSnapshotTick = -1;
        bool hasPendingReconcile;

        public ClientPrediction(MapNavGrid nav = null)
        {
            readReader = new BinaryReader(readStream, System.Text.Encoding.UTF8, leaveOpen: true);
            Nav = nav;
        }

        public Simulation World { get; } = new Simulation(isAuthority: false);
        public RemoteInterpolation Remote { get; } = new RemoteInterpolation();
        /// <summary>True when fed directly from the local server on the same 60 Hz tick (no loopback or interpolation buffer).</summary>
        public bool IsLocalHost { get; private set; }
        /// <summary>Non-local unit simulation: <see cref="World"/> on local host, <see cref="RemoteInterpolation.World"/> on remote clients.</summary>
        public Simulation RemoteWorld => IsLocalHost ? World : Remote.World;
        public MapNavGrid Nav
        {
            get => World.Nav;
            set
            {
                World.Nav = value;
                Remote.World.Nav = value;
            }
        }
        public int OwnUnitId { get; private set; } = -1;
        public Unit OwnUnit => World.GetUnit(OwnUnitId);
        public int PendingCount => pending.Count;
        /// <summary>Time the last snapshot restore and replay took, in milliseconds.</summary>
        public double LastResimMs { get; private set; }
        /// <summary>
        /// Other units as drawn: server snapshots, in the past. Fed here; advance it once per rendered frame.
        /// Its render tick goes out with each input frame, for the server's lag compensation.
        /// </summary>

        public bool HasPendingReconcile => hasPendingReconcile;

        /// <summary>Call once per client tick; send the returned frame to the server.</summary>
        public InputFrame Tick(Order order)
        {
            if (hasPendingReconcile) ReconcilePending();
            var frame = new InputFrame(nextSeq++, order, double.IsNaN(Remote.RenderTick) ? -1 : Remote.RenderTick);
            if (pending.Count >= MaxPending) pending.RemoveAt(0);
            pending.Add(frame);
            Advance(frame);
            return frame;
        }

        /// <summary>Advances the client input sequence without stepping the local mirror (local host applies directly to server).</summary>
        public InputFrame CreateLocalHostFrame(Order order, double viewTick) =>
            new InputFrame(nextSeq++, order, viewTick);

        /// <summary>
        /// Local-host direct sync: mirrors the authoritative server state on the same 60 Hz tick with zero
        /// pending rollback and zero interpolation buffer delay.
        /// </summary>
        public void SyncLocalHost(byte[] stateBuffer, int stateLength, int ownUnitId)
        {
            if (stateBuffer == null || stateLength < 8 || stateLength > stateBuffer.Length)
                throw new InvalidDataException("Snapshot too short.");
            IsLocalHost = true;
            pending.Clear();
            hasPendingReconcile = false;
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(stateBuffer.AsSpan(0, 8));
            ReadWorldState(stateBuffer, stateLength);
            lastSnapshotTick = tick;
            OwnUnitId = ownUnitId;
            LastResimMs = 0.0;
        }

        /// <summary>Frames the server has not acked yet, oldest first: each input packet resends the newest of them.</summary>
        public IReadOnlyList<InputFrame> Pending => pending;

        // Local training changes control without replaying the previous hero's orders.
        public uint ResetControl(byte[] state, int ownUnitId, double now)
        {
            uint discardThrough = nextSeq - 1;
            pending.Clear();
            hasPendingReconcile = false;
            lastSnapshotTick = -1;
            if (state.Length < 8) throw new InvalidDataException("Snapshot too short.");
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state);
            ReadWorldState(state, state.Length);
            lastSnapshotTick = tick;
            OwnUnitId = ownUnitId;
            if (!IsLocalHost)
            {
                Remote.ResetForControlSwitch(World, ownUnitId, now, state);
                World.SyncHistoryFrom(Remote, ownUnitId);
            }
            return discardThrough;
        }

        /// <summary>Updates pause state on a same-tick snapshot without discarding unacked pending client inputs.</summary>
        public void SetPaused(bool paused, sbyte pauseTeam = -1)
        {
            sbyte resolvedTeam = paused ? pauseTeam : (sbyte)-1;
            bool changed = World.Paused != paused || Remote.World.Paused != paused
                || World.PauseTeam != resolvedTeam || Remote.World.PauseTeam != resolvedTeam;
            if (!changed) return;
            bool pauseChanged = World.Paused != paused || Remote.World.Paused != paused;
            World.Paused = paused;
            World.PauseTeam = resolvedTeam;
            Remote.World.Paused = paused;
            Remote.World.PauseTeam = resolvedTeam;
            if (pauseChanged) Remote.NotifyPaused();
        }

        /// <param name="ackSeq">Last input seq the server applied before writing this state.</param>
        /// <param name="now">Local time in seconds of the arrival (interpolation clock).</param>
        /// <returns>False for a snapshot not newer than the last one (unreliable channel: late or doubled); it is ignored.</returns>
        public bool OnSnapshot(byte[] state, uint ackSeq, int ownUnitId, double now)
        {
            if (!IngestSnapshot(state, ackSeq, ownUnitId, now)) return false;
            ReconcilePending();
            return true;
        }

        /// <summary>
        /// Restores the snapshot into <see cref="World"/> and feeds <see cref="Remote"/> without replaying
        /// unacked inputs yet. Call <see cref="ReconcilePending"/> once after draining a socket batch so burst
        /// arrivals after a hitch replay pending inputs once instead of N times.
        /// </summary>
        public bool IngestSnapshot(byte[] state, uint ackSeq, int ownUnitId, double now)
        {
            // Restoring an older state would replay without the frames a newer ack already dropped.
            if (state.Length < 8) throw new InvalidDataException("Snapshot too short.");
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state);
            if (tick <= lastSnapshotTick) return false;
            resimTimer.Restart();
            bool wasPaused = World.Paused;
            ReadWorldState(state, state.Length);
            lastSnapshotTick = tick;
            bool pausedNow = World.Paused;
            sbyte pauseTeamNow = World.PauseTeam;
            OwnUnitId = ownUnitId;
            if (wasPaused && !pausedNow) Remote.NotifyPaused();
            // World holds exactly the server's state at its tick until ReconcilePending replays below.
            Remote.Record(World, ownUnitId, now, state);
            if (pausedNow) Remote.NotifyPaused();
            Remote.World.Paused = pausedNow;
            Remote.World.PauseTeam = pauseTeamNow;
            if (OwnUnitId < 0 || pausedNow)
            {
                pending.Clear();
            }
            else
            {
                int drop = 0;
                while (drop < pending.Count && pending[drop].Seq <= ackSeq) drop++;
                if (drop > 0) pending.RemoveRange(0, drop);
            }
            hasPendingReconcile = true;
            return true;
        }

        /// <summary>Hydrates rewind history and replays remaining unacked inputs once after ingesting snapshot(s).</summary>
        public void ReconcilePending()
        {
            if (!hasPendingReconcile) return;
            hasPendingReconcile = false;
            resimTimer.Restart();
            World.SyncHistoryFrom(Remote, OwnUnitId);
            if (!World.Paused && OwnUnitId >= 0 && pending.Count > 0)
            {
                for (int i = 0; i < pending.Count; i++) Advance(pending[i]);
            }
            LastResimMs = resimTimer.Elapsed.TotalMilliseconds;
        }

        void ReadWorldState(byte[] state, int length)
        {
            readStream.Reset(state, 0, length);
            try
            {
                World.ReadState(readReader);
            }
            finally
            {
                readStream.ClearReference();
            }
        }

        // Same order as the server tick: apply input, then step the whole world.
        void Advance(InputFrame frame)
        {
            var unit = OwnUnit;
            if (unit != null) World.Apply(unit, frame);
            World.Step();
        }
    }

    // Server side, one per player. Applies exactly one input frame per server tick,
    // the same cadence the client predicted with.
    public sealed class ServerInputQueue
    {
        /// <summary>A client running ahead piles up frames; beyond this (~1/8 s) the backlog is applied at once.</summary>
        public const int MaxQueued = Simulation.TickRate / 8;

        /// <summary>Hard cap on queued frames per client to block packet-flood DoS.</summary>
        public const int MaxBuffer = Simulation.TickRate;

        /// <summary>
        /// Frames arrive one per tick and leave one per tick, so a backlog left by a lag burst would stay as input
        /// delay forever. When the queue never ran below 2 frames during this many ticks, one extra frame is applied.
        /// </summary>
        public const int DrainWindow = Simulation.TickRate / 2;

        readonly Queue<InputFrame> frames = new Queue<InputFrame>();
        uint lastQueued;
        double maxViewTick = -1;
        int windowTicks;
        int windowMin = int.MaxValue;

        /// <summary>Seq of the last applied frame; send it with the snapshot.</summary>
        public uint LastApplied { get; private set; }

        // Also reject old resend packets after a local control switch.
        public void DiscardThrough(uint seq)
        {
            frames.Clear();
            lastQueued = Math.Max(lastQueued, seq);
            LastApplied = Math.Max(LastApplied, seq);
            maxViewTick = -1;
            windowTicks = 0;
            windowMin = int.MaxValue;
        }

        /// <summary>Drops queued pre-pause inputs without resetting sequence tracking.</summary>
        public void ClearPendingForPause()
        {
            frames.Clear();
            LastApplied = Math.Max(LastApplied, lastQueued);
            maxViewTick = -1;
            windowTicks = 0;
            windowMin = int.MaxValue;
        }

        public void Enqueue(InputFrame frame)
        {
            if (frame.Seq <= lastQueued) return;
            lastQueued = frame.Seq;
            if (frames.Count >= MaxBuffer) frames.Dequeue();
            frames.Enqueue(frame);
        }

        /// <summary>Call for each player before Simulation.Step().</summary>
        public void ApplyTick(Simulation sim, Unit unit)
        {
            int appliedNonEmpty = 0;
            while (frames.Count > MaxQueued)
            {
                var next = frames.Peek();
                if (next.Order.Kind == OrderKind.None)
                {
                    LastApplied = frames.Dequeue().Seq;
                    continue;
                }
                if (appliedNonEmpty == 0)
                {
                    ApplyNext(sim, unit);
                    appliedNonEmpty++;
                    continue;
                }
                // Under extreme packet flood (> 2x MaxQueued), shed excess frames without executing conflicting orders in one tick.
                if (frames.Count > MaxQueued * 2)
                {
                    LastApplied = frames.Dequeue().Seq;
                    continue;
                }
                break;
            }
            windowMin = Math.Min(windowMin, frames.Count);
            if (++windowTicks >= DrainWindow)
            {
                // A frame always waiting is one tick of added delay, not jitter cover: the jittery link dips to 0 or 1.
                // Only collapse a drain frame when it will not collide a cast with a following move in the same tick.
                if (appliedNonEmpty == 0 && windowMin >= 2 && frames.Count >= 2 && frames.Peek().Order.Kind == OrderKind.None)
                    LastApplied = frames.Dequeue().Seq;
                windowTicks = 0;
                windowMin = int.MaxValue;
            }
            if (frames.Count > 0 && (appliedNonEmpty == 0 || frames.Peek().Order.Kind == OrderKind.None))
                ApplyNext(sim, unit);
        }

        void ApplyNext(Simulation sim, Unit unit)
        {
            var frame = frames.Dequeue();
            if (sim != null)
            {
                // Reset monotonic ViewTick tracking only when the server tick itself genuinely rewound/reset.
                if (maxViewTick > sim.Tick + 2.0) maxViewTick = -1;
                double viewTick = frame.ViewTick;
                if (viewTick >= 0 && !double.IsInfinity(viewTick))
                {
                    // Clamp spoofed future ViewTick without wiping or poisoning maxViewTick.
                    if (viewTick > sim.Tick + 1.0) viewTick = sim.Tick + 1.0;
                    else if (maxViewTick >= 0 && viewTick < maxViewTick - 2.0) viewTick = maxViewTick;
                    else if (viewTick > maxViewTick) maxViewTick = viewTick;
                    if (viewTick != frame.ViewTick) frame = new InputFrame(frame.Seq, frame.Order, viewTick);
                }
            }
            if (unit != null && sim != null) sim.Apply(unit, frame);
            LastApplied = frame.Seq;
        }
    }

    /// <summary>Reusable zero-copy read-only <see cref="Stream"/> over a caller-owned byte array slice.</summary>
    internal sealed class ByteArrayReadStream : Stream
    {
        byte[] buffer = Array.Empty<byte>();
        int origin;
        int length;
        int position;

        public void Reset(byte[] data, int offset, int count)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if ((uint)offset > (uint)data.Length || count < 0 || offset + count > data.Length)
                throw new ArgumentOutOfRangeException(nameof(count));
            buffer = data;
            origin = offset;
            length = count;
            position = 0;
        }

        public void ClearReference()
        {
            buffer = Array.Empty<byte>();
            origin = 0;
            length = 0;
            position = 0;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;

        public override long Position
        {
            get => position;
            set
            {
                if (value < 0 || value > length) throw new ArgumentOutOfRangeException(nameof(value));
                position = (int)value;
            }
        }

        public override int ReadByte() => position < length ? buffer[origin + position++] : -1;

        public override int Read(byte[] dst, int offset, int count)
        {
            int avail = length - position;
            if (avail <= 0 || count <= 0) return 0;
            int n = count < avail ? count : avail;
            Buffer.BlockCopy(buffer, origin + position, dst, offset, n);
            position += n;
            return n;
        }

        public override int Read(Span<byte> dst)
        {
            int avail = length - position;
            if (avail <= 0 || dst.IsEmpty) return 0;
            int n = dst.Length < avail ? dst.Length : avail;
            buffer.AsSpan(origin + position, n).CopyTo(dst);
            position += n;
            return n;
        }

        public override long Seek(long offset, SeekOrigin loc)
        {
            long next = loc switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => position + offset,
                SeekOrigin.End => length + offset,
                _ => throw new ArgumentOutOfRangeException(nameof(loc)),
            };
            if (next < 0 || next > length) throw new IOException("Seek out of range.");
            position = (int)next;
            return position;
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
