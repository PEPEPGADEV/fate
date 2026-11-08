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

        public InputFrame(uint seq, Order order)
        {
            Seq = seq;
            Order = order;
        }
    }

    // Client side. Keeps a mirror world one round trip ahead of the last snapshot: the own unit
    // with its inputs, every other unit with the orders it last had. On each server snapshot it
    // restores the world and replays the inputs the server has not applied yet.
    // Others are then shown where they will be when this client's input reaches the server,
    // so aiming matches the server's hit checks; only a new remote order is learned late.
    public sealed class ClientPrediction
    {
        readonly List<InputFrame> pending = new List<InputFrame>();
        readonly Stopwatch resimTimer = new Stopwatch();
        uint nextSeq = 1;

        public Simulation World { get; } = new Simulation(isAuthority: false);
        public int OwnUnitId { get; private set; } = -1;
        public Unit OwnUnit => World.GetUnit(OwnUnitId);
        public int PendingCount => pending.Count;
        /// <summary>Time the last snapshot restore and replay took, in milliseconds.</summary>
        public double LastResimMs { get; private set; }
        /// <summary>Raised inside OnSnapshot after the server state is restored, before inputs are replayed:
        /// World then holds exactly the server's state at its tick.</summary>
        public event Action<Simulation> Restored;

        /// <summary>Call once per client tick; send the returned frame to the server.</summary>
        public InputFrame Tick(Order order)
        {
            var frame = new InputFrame(nextSeq++, order);
            pending.Add(frame);
            Advance(frame);
            return frame;
        }

        /// <param name="ackSeq">Last input seq the server applied before writing this state.</param>
        public void OnSnapshot(byte[] state, uint ackSeq, int ownUnitId)
        {
            resimTimer.Restart();
            using (var reader = new BinaryReader(new MemoryStream(state)))
                World.ReadState(reader);
            OwnUnitId = ownUnitId;
            Restored?.Invoke(World);
            pending.RemoveAll(f => f.Seq <= ackSeq);
            foreach (var frame in pending) Advance(frame);
            LastResimMs = resimTimer.Elapsed.TotalMilliseconds;
        }

        // Same order as the server tick: apply input, then step the whole world.
        void Advance(InputFrame frame)
        {
            var unit = OwnUnit;
            if (unit != null) World.Apply(unit, frame.Order);
            World.Step();
        }
    }

    // Server side, one per player. Applies exactly one input frame per server tick,
    // the same cadence the client predicted with.
    public sealed class ServerInputQueue
    {
        /// <summary>A client running ahead piles up frames; beyond this (~1/8 s) the backlog is applied at once.</summary>
        public const int MaxQueued = Simulation.TickRate / 8;

        readonly Queue<InputFrame> frames = new Queue<InputFrame>();
        uint lastQueued;

        /// <summary>Seq of the last applied frame; send it with the snapshot.</summary>
        public uint LastApplied { get; private set; }

        public void Enqueue(InputFrame frame)
        {
            if (frame.Seq <= lastQueued) return;
            lastQueued = frame.Seq;
            frames.Enqueue(frame);
        }

        /// <summary>Call for each player before Simulation.Step().</summary>
        public void ApplyTick(Simulation sim, Unit unit)
        {
            while (frames.Count > MaxQueued) ApplyNext(sim, unit);
            if (frames.Count > 0) ApplyNext(sim, unit);
        }

        void ApplyNext(Simulation sim, Unit unit)
        {
            var frame = frames.Dequeue();
            if (unit != null) sim.Apply(unit, frame.Order);
            LastApplied = frame.Seq;
        }
    }
}
