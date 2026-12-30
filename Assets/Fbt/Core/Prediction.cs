using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    // One client input command. Seq counts client inputs from 1.
    public readonly struct InputFrame
    {
        public readonly uint Seq;
        public readonly Order Order;
        /// <summary>World tick the client was showing when it sent this input, -1 = unknown. Only press timing reads it (<see cref="Unit.PressLag"/>); hits never rewind.</summary>
        public readonly double ViewTick;

        public InputFrame(uint seq, Order order, double viewTick = -1)
        {
            Seq = seq;
            Order = order;
            ViewTick = viewTick;
        }
    }

    // Client side (unified server timeline, Dota/LoL model). Remote clients never predict/rollback local positions:
    // all units (including OwnUnit) and projectiles render from RemoteInterpolation.World on one authoritative
    // timeline. Unacked inputs stay in Pending for unreliable-UDP retransmission and exact ack-based RTT measurement.
    // Local host bypasses UDP/interpolation and mirrors server state directly on the same 60 Hz tick.
    public sealed class ClientPrediction
    {
        /// <summary>Bounds unacked input storage across a long stall/disconnect.</summary>
        public const int MaxPending = Simulation.TickRate;
        /// <summary>Idle RTT probe cadence (seconds) when no player orders are pending.</summary>
        public const double HeartbeatIntervalSeconds = 0.25;

        const int RttRingSize = 128;
        const int RttRingMask = RttRingSize - 1;
        const double RttAlpha = 0.125;

        readonly Simulation localWorld = new Simulation(isAuthority: false);
        readonly DelusionIllusionWorld delusionIllusion = new DelusionIllusionWorld();
        Simulation localWorldAlias;
        readonly List<InputFrame> pending = new List<InputFrame>();
        readonly ByteArrayReadStream readStream = new ByteArrayReadStream();
        readonly BinaryReader readReader;
        readonly double[] sentTimesSec = new double[RttRingSize];
        readonly uint[] sentSeqs = new uint[RttRingSize];
        uint nextSeq = 1;
        uint lastMeasuredAckSeq;
        long lastSnapshotTick = -1;
        double lastSentSec = double.NegativeInfinity;
        double lastHeartbeatTransmitSec = double.NaN;
        bool latestServerPaused;
        sbyte latestServerPauseTeam = -1;
        bool latestServerBriefingPaused;

        public ClientPrediction(MapNavGrid nav = null)
        {
            readReader = new BinaryReader(readStream, System.Text.Encoding.UTF8, leaveOpen: true);
            Nav = nav;
        }

        Simulation ActiveLocalWorld => localWorldAlias ?? localWorld;

        /// <summary>Authoritative display simulation (real server state on host or interpolated remote world on remote clients).</summary>
        public Simulation AuthoritativeWorld => IsLocalHost ? ActiveLocalWorld : Remote.World;
        /// <summary>Active display simulation: local delusion illusion sandbox when trapped in one, otherwise <see cref="AuthoritativeWorld"/>.</summary>
        public Simulation World => delusionIllusion.Active ? delusionIllusion.World : AuthoritativeWorld;
        /// <summary>True while the local player is trapped inside a forked delusion illusion simulation.</summary>
        public bool IsDelusionIllusionActive => delusionIllusion.Active;
        /// <summary>True when <see cref="World"/> steps locally on a 60 Hz timeline (local host or active local delusion illusion).</summary>
        public bool UsesLocalTimeline => IsLocalHost || delusionIllusion.Active;
        /// <summary>Monotonic counter incremented whenever the local player enters or shatters out of a delusion illusion.</summary>
        public uint DelusionTransitionVersion => delusionIllusion.TransitionVersion;
        /// <summary>True when the most recent delusion transition entered an illusion; false when it shattered back to reality.</summary>
        public bool LastDelusionTransitionEntered => delusionIllusion.LastTransitionEntered;
        /// <summary>0..1 collapse progression during the final lead window before the local delusion illusion shatters.</summary>
        public float DelusionCollapseProgress => delusionIllusion.CollapseProgress;
        public RemoteInterpolation Remote { get; } = new RemoteInterpolation();
        /// <summary>True when fed directly from the local server on the same 60 Hz tick (no loopback or interpolation buffer).</summary>
        public bool IsLocalHost { get; private set; }
        /// <summary>Latest authoritative server simulation pause state (manual/disconnect pause or Event Briefing).</summary>
        public bool IsServerSimulationPaused =>
            IsLocalHost ? ActiveLocalWorld.IsSimulationPaused : (latestServerPaused || latestServerBriefingPaused);
        /// <summary>
        /// True when a remote client should step <see cref="RemoteInterpolation.Advance"/>: pauses immediately on
        /// manual/disconnect pause, glides through buffered ticks up to an Event Briefing tick, and always resumes
        /// once the latest authoritative snapshot unpauses (preventing briefing-end deadlocks even under UDP loss).
        /// </summary>
        public bool ShouldAdvanceRemote =>
            !IsLocalHost && !AuthoritativeWorld.Paused && (!IsServerSimulationPaused || Remote.World.Tick < Remote.LatestTick);
        /// <summary>Alias for <see cref="World"/>: all units share one authoritative server timeline.</summary>
        public Simulation RemoteWorld => World;
        public MapNavGrid Nav
        {
            get => ActiveLocalWorld.Nav;
            set
            {
                var unwrapped = value?.BaseGrid;
                if (!ReferenceEquals(localWorld.Nav?.BaseGrid, unwrapped))
                    localWorld.ReleaseDynamicOverlay();
                if (!ReferenceEquals(Remote.World.Nav?.BaseGrid, unwrapped))
                    Remote.World.ReleaseDynamicOverlay();
                localWorld.Nav = value;
                if (localWorldAlias != null) localWorldAlias.Nav = value;
                Remote.World.Nav = value;
                delusionIllusion.Nav = value;
            }
        }

        /// <summary>
        /// Prewarms the remote mirror's dynamic prop nav overlay and static prop spatial grid on <see cref="Nav"/>
        /// so mid-combat prop displacement avoids 659 KB LOH allocations on remote clients.
        /// </summary>
        public void WarmupNavigation()
        {
            Remote.World.WarmupNavigation();
        }

        /// <summary>
        /// Returns any rented dynamic prop nav overlays held by this client's owned simulations back to the base nav
        /// grid pool without touching an aliased authoritative server simulation.
        /// </summary>
        public void ReleaseDynamicOverlay()
        {
            localWorld.ReleaseDynamicOverlay();
            Remote.World.ReleaseDynamicOverlay();
            delusionIllusion.ReleaseDynamicOverlay();
        }

        /// <summary>Synchronizes the local delusion illusion sandbox against <see cref="AuthoritativeWorld"/>.</summary>
        public bool SyncDelusionIllusion() => delusionIllusion.Sync(AuthoritativeWorld, OwnUnitId);

        /// <summary>Advances the local delusion illusion simulation by one 60 Hz tick with the local player's order.</summary>
        public void StepDelusionIllusionTick(Order localOrder) => delusionIllusion.StepTick(AuthoritativeWorld, localOrder);

        /// <summary>Immediately clears any active local delusion illusion sandbox.</summary>
        public void ClearDelusionIllusion() => delusionIllusion.Clear();
        internal int LocalReadCount { get; private set; }
        public int OwnUnitId { get; private set; } = -1;
        public Unit OwnUnit => World.GetUnit(OwnUnitId);
        public int PendingCount => pending.Count;
        /// <summary>Smoothed end-to-end input→ack RTT in milliseconds (0 on local host).</summary>
        public double SmoothedRttMs { get; private set; }
        /// <summary>True once at least one RTT sample has been measured (always true on local host).</summary>
        public bool HasMeasuredRtt { get; private set; }
        /// <summary>Always false under unified server timeline (snapshots apply immediately without replay).</summary>
        public bool HasPendingReconcile => false;

        /// <summary>
        /// Enqueues a client order into the unacked resend window without predicting local world state.
        /// Empty (<see cref="OrderKind.None"/>) ticks are omitted while orders are pending, emitting a lightweight
        /// RTT heartbeat at <see cref="HeartbeatIntervalSeconds"/> when idle.
        /// </summary>
        public InputFrame Tick(Order order, double now = -1.0)
        {
            if (order.Kind == OrderKind.None)
            {
                if (pending.Count > 0) return default;
                if (now >= 0.0 && now - lastSentSec < HeartbeatIntervalSeconds) return default;
            }
            var frame = new InputFrame(nextSeq++, order, ResolveClientViewTick());
            if (pending.Count >= MaxPending) EvictOldestExpendable();
            pending.Add(frame);
            lastHeartbeatTransmitSec = double.NaN;
            if (now >= 0.0)
            {
                int slot = (int)(frame.Seq & RttRingMask);
                sentSeqs[slot] = frame.Seq;
                sentTimesSec[slot] = now;
                lastSentSec = now;
            }
            return frame;
        }

        double ResolveClientViewTick()
        {
            if (IsLocalHost || World.Tick <= 0) return -1.0;
            double viewTick = World.Tick;
            if (!World.IsSimulationPaused && OwnUnit is Unit own)
            {
                var timingUnit = World.Rounds.Duel.IsTriadFighting
                    && own.Kind == UnitKind.Hero
                    && World.Rounds.Duel.GetTriadRole(own) == TriadRole.Head
                    && World.GetUnit(World.Rounds.Duel.DuelistOf(own.Team)) is Unit duelist
                    ? duelist
                    : own;
                if (timingUnit.IsAlive && RhythmScaleState.TryGet(timingUnit, out var scale) && scale.RatePerTick > 0f)
                    viewTick += Remote.TicksPastWorld;
            }
            return viewTick;
        }

        /// <summary>
        /// Returns true when the client should transmit an input packet on this tick.
        /// Real orders transmit at 60 Hz until acked; a lone idle <see cref="OrderKind.None"/> heartbeat
        /// is throttled to <see cref="HeartbeatIntervalSeconds"/> (4 Hz) while awaiting ack.
        /// </summary>
        public bool ShouldSendInputPacket(double now)
        {
            if (pending.Count == 0) return false;
            if (pending.Count == 1 && pending[0].Order.Kind == OrderKind.None)
            {
                if (!double.IsNaN(lastHeartbeatTransmitSec) && now >= 0.0)
                {
                    if (now - lastHeartbeatTransmitSec < HeartbeatIntervalSeconds)
                        return false;
                    // Karn's algorithm: clear RTT timestamp on heartbeat retransmission so retransmit delay never poisons SmoothedRttMs.
                    sentSeqs[(int)(pending[0].Seq & RttRingMask)] = 0;
                }
                if (now >= 0.0) lastHeartbeatTransmitSec = now;
                return true;
            }
            return true;
        }

        void EvictOldestExpendable()
        {
            // Never evict a discrete order (Cast/Stop/UseItem/AttackMove/Interact) while continuous/empty frames exist.
            for (int i = 0; i < pending.Count; i++)
            {
                if (!InputPacket.IsDiscreteOrder(pending[i].Order.Kind))
                {
                    pending.RemoveAt(i);
                    return;
                }
            }
            pending.RemoveAt(0);
        }

        /// <summary>Advances the client input sequence without stepping a local mirror (local host applies directly to server).</summary>
        public InputFrame CreateLocalHostFrame(Order order, double viewTick = -1.0) =>
            new InputFrame(nextSeq++, order, viewTick);

        /// <summary>
        /// Zero-serialization local-host direct sync: aliases <see cref="World"/> straight to the authoritative server
        /// simulation so solo sandbox and hosted matches incur zero local <c>WriteState</c>/<c>ReadState</c> work.
        /// </summary>
        public void SyncLocalHost(Simulation authoritativeWorld, int ownUnitId)
        {
            if (authoritativeWorld == null) throw new ArgumentNullException(nameof(authoritativeWorld));
            IsLocalHost = true;
            localWorldAlias = authoritativeWorld;
            pending.Clear();
            lastHeartbeatTransmitSec = double.NaN;
            lastSnapshotTick = authoritativeWorld.Tick;
            OwnUnitId = ownUnitId;
            latestServerPaused = authoritativeWorld.Paused;
            latestServerPauseTeam = authoritativeWorld.PauseTeam;
            latestServerBriefingPaused = authoritativeWorld.IsEventBriefingPaused;
            SmoothedRttMs = 0.0;
            HasMeasuredRtt = true;
            delusionIllusion.Sync(authoritativeWorld, ownUnitId);
        }

        /// <summary>
        /// Local-host direct sync from serialized bytes (retained for headless tests): mirrors authoritative state on the same 60 Hz tick.
        /// </summary>
        public void SyncLocalHost(byte[] stateBuffer, int stateLength, int ownUnitId)
        {
            if (stateBuffer == null || stateLength < 8 || stateLength > stateBuffer.Length)
                throw new InvalidDataException("Snapshot too short.");
            IsLocalHost = true;
            localWorldAlias = null;
            pending.Clear();
            lastHeartbeatTransmitSec = double.NaN;
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(stateBuffer.AsSpan(0, 8));
            ReadLocalState(stateBuffer, 0, stateLength);
            lastSnapshotTick = tick;
            OwnUnitId = ownUnitId;
            latestServerPaused = localWorld.Paused;
            latestServerPauseTeam = localWorld.PauseTeam;
            latestServerBriefingPaused = localWorld.IsEventBriefingPaused;
            SmoothedRttMs = 0.0;
            HasMeasuredRtt = true;
            delusionIllusion.Sync(localWorld, ownUnitId);
        }

        /// <summary>Frames the server has not acked yet, oldest first: each input packet resends the newest of them.</summary>
        public IReadOnlyList<InputFrame> Pending => pending;

        /// <summary>Zero-serialization local-host control switch (training hero swap / F10 actions) without replaying prior orders.</summary>
        public uint ResetControl(Simulation authoritativeWorld, int ownUnitId)
        {
            if (authoritativeWorld == null) throw new ArgumentNullException(nameof(authoritativeWorld));
            delusionIllusion.Clear();
            uint discardThrough = nextSeq - 1;
            SyncLocalHost(authoritativeWorld, ownUnitId);
            return discardThrough;
        }

        // Local training or same-tick control switch changes control without replaying previous hero's orders.
        public uint ResetControl(byte[] state, int ownUnitId, double now) =>
            ResetControl(state != null ? new ArraySegment<byte>(state, 0, state.Length) : default, ownUnitId, now);

        public uint ResetControl(ArraySegment<byte> state, int ownUnitId, double now)
        {
            if (state.Array == null || state.Count < 8) throw new InvalidDataException("Snapshot too short.");
            delusionIllusion.Clear();
            uint discardThrough = nextSeq - 1;
            pending.Clear();
            lastHeartbeatTransmitSec = double.NaN;
            lastSnapshotTick = -1;
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state.Array.AsSpan(state.Offset, 8));
            if (!IsLocalHost && Simulation.TryValidateInterpTrailer(state, out int trailerOffset, out int trailerLen,
                    out bool pausedNow, out sbyte pauseTeamNow, out bool briefingPausedNow))
            {
                localWorldAlias = null;
                lastSnapshotTick = tick;
                OwnUnitId = ownUnitId;
                latestServerPaused = pausedNow;
                latestServerPauseTeam = pauseTeamNow;
                latestServerBriefingPaused = briefingPausedNow;
                Remote.SetLivePaused(pausedNow, pauseTeamNow);
                Remote.ResetForControlSwitchFromTrailer(tick, pausedNow || briefingPausedNow, state, trailerOffset, trailerLen, now);
                return discardThrough;
            }
            localWorldAlias = null;
            ReadLocalState(state.Array, state.Offset, state.Count);
            lastSnapshotTick = tick;
            OwnUnitId = ownUnitId;
            latestServerPaused = localWorld.Paused;
            latestServerPauseTeam = localWorld.PauseTeam;
            latestServerBriefingPaused = localWorld.IsEventBriefingPaused;
            if (!IsLocalHost)
            {
                Remote.SetLivePaused(localWorld.Paused, localWorld.PauseTeam);
                Remote.ResetForControlSwitch(localWorld, ownUnitId, now, state);
            }
            return discardThrough;
        }

        /// <summary>Updates pause state on a same-tick snapshot, clearing pre-pause pending orders and RTT tracking across pause boundaries.</summary>
        public void SetPaused(bool paused, sbyte pauseTeam = -1)
        {
            sbyte resolvedTeam = paused ? pauseTeam : (sbyte)-1;
            if (paused)
            {
                pending.Clear();
                lastHeartbeatTransmitSec = double.NaN;
            }
            var activeLocal = ActiveLocalWorld;
            bool changed = activeLocal.Paused != paused || Remote.World.Paused != paused
                || activeLocal.PauseTeam != resolvedTeam || Remote.World.PauseTeam != resolvedTeam
                || latestServerPaused != paused || latestServerPauseTeam != resolvedTeam;
            if (!changed) return;
            bool pauseChanged = activeLocal.Paused != paused || Remote.World.Paused != paused || latestServerPaused != paused;
            activeLocal.Paused = paused;
            activeLocal.PauseTeam = resolvedTeam;
            if (localWorldAlias != null)
            {
                localWorld.Paused = paused;
                localWorld.PauseTeam = resolvedTeam;
            }
            latestServerPaused = paused;
            latestServerPauseTeam = resolvedTeam;
            Remote.SetLivePaused(paused, resolvedTeam);
            if (pauseChanged)
            {
                Array.Clear(sentSeqs, 0, sentSeqs.Length);
                Remote.NotifyPaused();
            }
        }

        /// <param name="ackSeq">Last input seq the server applied before writing this state.</param>
        /// <param name="now">Local monotonic time in seconds of the arrival (interpolation &amp; RTT clock).</param>
        /// <returns>False for a snapshot not newer than the last one (unreliable channel: late or doubled); it is ignored.</returns>
        public bool OnSnapshot(byte[] state, uint ackSeq, int ownUnitId, double now) =>
            OnSnapshot(state != null ? new ArraySegment<byte>(state, 0, state.Length) : default, ackSeq, ownUnitId, now);

        /// <summary>Zero-allocation slice overload for assembled snapshots; reads once via trailer when present.</summary>
        public bool OnSnapshot(ArraySegment<byte> state, uint ackSeq, int ownUnitId, double now)
        {
            if (state.Array == null || state.Count < 8) throw new InvalidDataException("Snapshot too short.");
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state.Array.AsSpan(state.Offset, 8));
            if (tick <= lastSnapshotTick) return false;

            bool wasSimPaused = IsServerSimulationPaused;
            bool wasBriefingPaused = IsLocalHost ? ActiveLocalWorld.IsEventBriefingPaused : latestServerBriefingPaused;
            bool hasTrailer = Simulation.TryValidateInterpTrailer(state, out int trailerOffset, out int trailerLen,
                out bool pausedNow, out sbyte pauseTeamNow, out bool briefingPausedNow);

            IsLocalHost = false;
            localWorldAlias = null;
            if (!hasTrailer)
            {
                ReadLocalState(state.Array, state.Offset, state.Count);
                pausedNow = localWorld.Paused;
                pauseTeamNow = localWorld.PauseTeam;
                briefingPausedNow = localWorld.IsEventBriefingPaused;
            }

            lastSnapshotTick = tick;
            latestServerPaused = pausedNow;
            latestServerPauseTeam = pauseTeamNow;
            latestServerBriefingPaused = briefingPausedNow;
            bool simPausedNow = pausedNow || briefingPausedNow;
            OwnUnitId = ownUnitId;

            if (simPausedNow)
            {
                Array.Clear(sentSeqs, 0, sentSeqs.Length);
            }
            else if (now >= 0.0 && ackSeq > lastMeasuredAckSeq)
            {
                int slot = (int)(ackSeq & RttRingMask);
                if (sentSeqs[slot] == ackSeq)
                {
                    double sampleMs = (now - sentTimesSec[slot]) * 1000.0;
                    if (sampleMs >= 0.0 && sampleMs < 2500.0)
                    {
                        SmoothedRttMs = HasMeasuredRtt
                            ? SmoothedRttMs + (sampleMs - SmoothedRttMs) * RttAlpha
                            : sampleMs;
                        HasMeasuredRtt = true;
                    }
                    lastMeasuredAckSeq = ackSeq;
                }
            }

            Remote.SetLivePaused(pausedNow, pauseTeamNow);
            if (wasBriefingPaused && !briefingPausedNow) Remote.ClearLiveEventBriefing();
            if (wasSimPaused && !simPausedNow) Remote.NotifyPaused();
            if (hasTrailer)
                Remote.RecordFromTrailer(tick, simPausedNow, state, trailerOffset, trailerLen, now);
            else
                Remote.Record(localWorld, ownUnitId, now, state);
            if (simPausedNow) Remote.NotifyPaused();

            if (OwnUnitId < 0 || simPausedNow)
            {
                pending.Clear();
                lastHeartbeatTransmitSec = double.NaN;
            }
            else
            {
                int drop = 0;
                while (drop < pending.Count && pending[drop].Seq <= ackSeq) drop++;
                if (drop > 0) pending.RemoveRange(0, drop);
                if (pending.Count == 0) lastHeartbeatTransmitSec = double.NaN;
            }
            delusionIllusion.Sync(AuthoritativeWorld, OwnUnitId);
            return true;
        }

        /// <summary>
        /// Applies a newer-sequence authoritative broadcast at the current tick (e.g. Event Briefing readiness/close
        /// while simulation tick is frozen, or between-tick UI/match actions) without disturbing jitter timing or RTT.
        /// </summary>
        public bool ApplySameTickUpdate(byte[] state, int ownUnitId) =>
            ApplySameTickUpdate(state != null ? new ArraySegment<byte>(state, 0, state.Length) : default, ownUnitId);

        public bool ApplySameTickUpdate(ArraySegment<byte> state, int ownUnitId)
        {
            if (state.Array == null || state.Count < 8) throw new InvalidDataException("Snapshot too short.");
            long tick = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state.Array.AsSpan(state.Offset, 8));
            if (tick != lastSnapshotTick) return false;

            bool wasSimPaused = IsServerSimulationPaused;
            bool wasBriefingPaused = IsLocalHost ? ActiveLocalWorld.IsEventBriefingPaused : latestServerBriefingPaused;
            int trailerOffset = 0;
            int trailerLen = 0;
            bool pausedNow = false;
            sbyte pauseTeamNow = -1;
            bool briefingPausedNow = false;
            bool hasTrailer = !IsLocalHost && Simulation.TryValidateInterpTrailer(state, out trailerOffset, out trailerLen,
                out pausedNow, out pauseTeamNow, out briefingPausedNow);

            if (!hasTrailer)
            {
                localWorldAlias = null;
                ReadLocalState(state.Array, state.Offset, state.Count);
                pausedNow = localWorld.Paused;
                pauseTeamNow = localWorld.PauseTeam;
                briefingPausedNow = localWorld.IsEventBriefingPaused;
            }

            latestServerPaused = pausedNow;
            latestServerPauseTeam = pauseTeamNow;
            latestServerBriefingPaused = briefingPausedNow;
            bool simPausedNow = pausedNow || briefingPausedNow;
            OwnUnitId = ownUnitId;

            if (!IsLocalHost)
            {
                Remote.SetLivePaused(pausedNow, pauseTeamNow);
                if (wasBriefingPaused && !briefingPausedNow) Remote.ClearLiveEventBriefing();
                if (hasTrailer)
                    Remote.UpdateSameTickFromTrailer(tick, state, trailerOffset, trailerLen);
                else
                    Remote.UpdateSameTickState(localWorld, state);
                if (simPausedNow || wasSimPaused) Remote.NotifyPaused();
            }

            if (OwnUnitId < 0 || simPausedNow)
            {
                pending.Clear();
                lastHeartbeatTransmitSec = double.NaN;
                Array.Clear(sentSeqs, 0, sentSeqs.Length);
            }
            delusionIllusion.Sync(AuthoritativeWorld, OwnUnitId);
            return true;
        }

        /// <summary>Ingests a snapshot immediately (no rollback replay required under unified server timeline).</summary>
        public bool IngestSnapshot(byte[] state, uint ackSeq, int ownUnitId, double now) =>
            OnSnapshot(state, ackSeq, ownUnitId, now);

        /// <summary>Zero-allocation slice overload for <see cref="IngestSnapshot(byte[], uint, int, double)"/>.</summary>
        public bool IngestSnapshot(ArraySegment<byte> state, uint ackSeq, int ownUnitId, double now) =>
            OnSnapshot(state, ackSeq, ownUnitId, now);

        /// <summary>No-op retained for API compatibility: unified server timeline performs zero rollback replay.</summary>
        public void ReconcilePending() { }

        void ReadLocalState(byte[] state, int offset, int length)
        {
            readStream.Reset(state, offset, length);
            try
            {
                localWorld.ReadState(readReader);
                LocalReadCount++;
            }
            finally
            {
                readStream.ClearReference();
            }
        }
    }

    // Server side, one per player. Applies at most one non-empty order per server tick in strict FIFO order:
    // immediately drains empty heartbeat frames and coalesces consecutive identical continuous orders (Move/Aim)
    // to the freshest point so network bursts never leave a standing input-lag backlog.
    public sealed class ServerInputQueue
    {
        /// <summary>Threshold above which excess empty/stale backlog frames are shed.</summary>
        public const int MaxQueued = Simulation.TickRate / 8;

        /// <summary>Hard cap on queued frames per client to block packet-flood DoS.</summary>
        public const int MaxBuffer = Simulation.TickRate;

        readonly List<InputFrame> frames = new List<InputFrame>();
        uint lastQueued;
        double maxViewTick = -1.0;

        /// <summary>Seq of the last applied frame; send it with the snapshot.</summary>
        public uint LastApplied { get; private set; }

        // Also reject old resend packets after a local control switch.
        public void DiscardThrough(uint seq)
        {
            frames.Clear();
            lastQueued = Math.Max(lastQueued, seq);
            LastApplied = Math.Max(LastApplied, seq);
            maxViewTick = -1.0;
        }

        double ClampMonotonicViewTick(Simulation sim, double viewTick)
        {
            if (viewTick < 0.0 || sim == null) return viewTick;
            // Reset monotonic floor if the simulation restarted from an earlier tick (e.g. fresh sim).
            if (maxViewTick > sim.Tick) maxViewTick = -1.0;
            // Ignore spoofed future ViewTicks so they cannot advance or poison the monotonic floor.
            if (viewTick > sim.Tick) return sim.Tick;
            if (maxViewTick >= 0.0 && viewTick < maxViewTick) return maxViewTick;
            maxViewTick = viewTick;
            return viewTick;
        }

        /// <summary>Drops queued pre-pause inputs without resetting sequence tracking.</summary>
        public void ClearPendingForPause()
        {
            frames.Clear();
            LastApplied = Math.Max(LastApplied, lastQueued);
        }

        public void Enqueue(InputFrame frame)
        {
            if (frame.Seq <= lastQueued) return;
            if (frames.Count >= MaxBuffer) CompactAndShed(MaxBuffer - 1);
            lastQueued = frame.Seq;
            frames.Add(frame);
        }

        /// <summary>Call for each player before Simulation.Step().</summary>
        public void ApplyTick(Simulation sim, Unit unit)
        {
            // Drain all leading empty heartbeat frames immediately so they never add input latency,
            // refreshing PressLag from the newest heartbeat so idle players keep accurate timing grace.
            int lead = 0;
            double lastHbViewTick = -1.0;
            while (lead < frames.Count && frames[lead].Order.Kind == OrderKind.None)
            {
                var hb = frames[lead++];
                LastApplied = Math.Max(LastApplied, hb.Seq);
                if (hb.ViewTick >= 0.0) lastHbViewTick = ClampMonotonicViewTick(sim, hb.ViewTick);
            }
            if (lead > 0) frames.RemoveRange(0, lead);

            if (frames.Count == 0)
            {
                if (lastHbViewTick >= 0.0 && unit != null && sim != null)
                    sim.UpdatePressLag(unit, lastHbViewTick);
                LastApplied = Math.Max(LastApplied, lastQueued);
                return;
            }

            var chosen = frames[0];
            int consumed = 1;
            LastApplied = Math.Max(LastApplied, chosen.Seq);

            // Coalesce consecutive identical continuous orders (Move/Aim) to the newest point in one tick,
            // never skipping or colliding with discrete orders (Cast/Stop/UseItem/AttackMove/Interact).
            var k = chosen.Order.Kind;
            if (k == OrderKind.Move || k == OrderKind.Aim)
            {
                while (consumed < frames.Count)
                {
                    var next = frames[consumed];
                    if (next.Order.Kind == OrderKind.None)
                    {
                        LastApplied = Math.Max(LastApplied, next.Seq);
                        consumed++;
                        continue;
                    }
                    if (next.Order.Kind == k
                        && next.Order.ForMaster == chosen.Order.ForMaster
                        && next.Order.ForCompanion == chosen.Order.ForCompanion
                        && next.Order.NoCancel == chosen.Order.NoCancel)
                    {
                        chosen = next;
                        LastApplied = Math.Max(LastApplied, chosen.Seq);
                        consumed++;
                        continue;
                    }
                    break;
                }
            }
            frames.RemoveRange(0, consumed);

            if (unit != null && sim != null)
            {
                double clampedViewTick = ClampMonotonicViewTick(sim, chosen.ViewTick);
                sim.Apply(unit, clampedViewTick == chosen.ViewTick ? chosen : new InputFrame(chosen.Seq, chosen.Order, clampedViewTick));
            }

            // Under extreme packet flood (> 2x MaxQueued), coalesce continuous frames and shed expendables without dropping discrete orders.
            if (frames.Count > MaxQueued * 2)
                CompactAndShed(MaxQueued * 2);

            if (frames.Count == 0)
                LastApplied = Math.Max(LastApplied, lastQueued);
        }

        void CompactAndShed(int maxCount)
        {
            // Leading empty heartbeats before any real order can advance LastApplied safely.
            int lead = 0;
            while (lead < frames.Count && frames[lead].Order.Kind == OrderKind.None)
                LastApplied = Math.Max(LastApplied, frames[lead++].Seq);
            if (lead > 0) frames.RemoveRange(0, lead);

            // Strip embedded empty heartbeats and coalesce adjacent matching continuous (Move/Aim) frames to the newest.
            int write = 0;
            for (int read = 0; read < frames.Count; read++)
            {
                var cur = frames[read];
                var k = cur.Order.Kind;
                if (k == OrderKind.None) continue;
                if (write > 0 && (k == OrderKind.Move || k == OrderKind.Aim))
                {
                    var prev = frames[write - 1];
                    if (prev.Order.Kind == k
                        && prev.Order.ForMaster == cur.Order.ForMaster
                        && prev.Order.ForCompanion == cur.Order.ForCompanion
                        && prev.Order.NoCancel == cur.Order.NoCancel)
                    {
                        frames[write - 1] = cur;
                        continue;
                    }
                }
                frames[write++] = cur;
            }
            if (write < frames.Count) frames.RemoveRange(write, frames.Count - write);

            // Shed oldest expendable frame (None/Move/Aim) first; only drop a discrete head order if all remaining are discrete.
            while (frames.Count > maxCount)
            {
                int dropIdx = -1;
                for (int i = 0; i < frames.Count; i++)
                {
                    if (!InputPacket.IsDiscreteOrder(frames[i].Order.Kind))
                    {
                        dropIdx = i;
                        break;
                    }
                }
                if (dropIdx >= 0)
                {
                    if (dropIdx == 0) LastApplied = Math.Max(LastApplied, frames[0].Seq);
                    frames.RemoveAt(dropIdx);
                }
                else
                {
                    LastApplied = Math.Max(LastApplied, frames[0].Seq);
                    frames.RemoveAt(0);
                }
            }

            if (frames.Count == 0)
                LastApplied = Math.Max(LastApplied, lastQueued);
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
