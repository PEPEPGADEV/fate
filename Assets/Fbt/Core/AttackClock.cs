using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    /// <summary>A moving attack's timeline; its owner's other actions keep their ordinary clock.</summary>
    public sealed class AttackClock
    {
        internal AttackClock(int id, bool slowImmune = false) { Id = id; SlowImmune = slowImmune; }
        public int Id { get; }
        public bool SlowImmune { get; }
        float multiplier = 1f;
        public float Multiplier
        {
            get => multiplier;
            set
            {
                if (!(value > 0f) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
                multiplier = value;
            }
        }
        internal readonly List<int> capturedBy = new List<int>();
        public int SlowOwnerId { get; internal set; } = -1;
        public float SlowRemaining { get; internal set; }
        public float SlowFactor { get; internal set; } = 1f;
        public float Scale => Multiplier * (SlowOwnerId >= 0 ? SlowFactor : 1f);

        internal void ReleaseOwner(int ownerId)
        {
            capturedBy.Remove(ownerId);
            if (SlowOwnerId == ownerId)
            {
                SlowOwnerId = -1;
                SlowRemaining = 0f;
                SlowFactor = 1f;
            }
        }

        // Split an expiry tick between slowed and ordinary time; the timer uses Ikki's clock.
        internal float Advance(Simulation sim)
        {
            if (SlowOwnerId < 0) return Multiplier;
            float dt = Simulation.TickDt * sim.GetUnit(SlowOwnerId).TimeScale;
            float scale = Multiplier * (1f - (1f - SlowFactor) * Math.Min(1f, SlowRemaining / dt));
            SlowRemaining = Math.Max(0f, SlowRemaining - dt);
            if (SlowRemaining <= 0.00001f) { SlowOwnerId = -1; SlowRemaining = 0f; SlowFactor = 1f; }
            return scale;
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(Id); w.Write(SlowImmune); w.Write(Multiplier);
            w.Write(SlowOwnerId); w.Write(SlowRemaining); w.Write(SlowFactor);
            w.Write(capturedBy.Count);
            foreach (int owner in capturedBy) w.Write(owner);
        }

        internal static AttackClock Read(BinaryReader r, Simulation sim, int nextId)
        {
            int id = r.ReadInt32();
            var clock = new AttackClock(id, r.ReadBoolean())
            {
                multiplier = r.ReadSingle(), SlowOwnerId = r.ReadInt32(),
                SlowRemaining = r.ReadSingle(), SlowFactor = r.ReadSingle(),
            };
            if (id <= 0 || id >= nextId || !(clock.Multiplier > 0f) || float.IsInfinity(clock.Multiplier)
                || !(clock.SlowRemaining >= 0f) || float.IsInfinity(clock.SlowRemaining)
                || !(clock.SlowFactor > 0f && clock.SlowFactor <= 1f)
                || (clock.SlowOwnerId != -1 && !HasAttackClockCaptor(sim.GetUnit(clock.SlowOwnerId)))
                || (clock.SlowOwnerId == -1 ? clock.SlowRemaining != 0f || clock.SlowFactor != 1f : clock.SlowRemaining <= 0f))
                throw new InvalidDataException("Bad attack clock.");
            int count = r.ReadInt32();
            if (count < 0 || count > sim.Units.Count) throw new InvalidDataException("Bad attack captures.");
            for (int i = 0; i < count; i++)
            {
                int owner = r.ReadInt32();
                if (!HasAttackClockCaptor(sim.GetUnit(owner)) || clock.capturedBy.Contains(owner)) throw new InvalidDataException("Bad attack capture owner.");
                clock.capturedBy.Add(owner);
            }
            if (clock.SlowOwnerId >= 0 && !clock.capturedBy.Contains(clock.SlowOwnerId)) throw new InvalidDataException("Missing attack capture owner.");
            return clock;
        }

        static bool HasAttackClockCaptor(Unit unit)
        {
            if (unit == null) return false;
            var list = unit.Abilities;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IAttackClockCaptor) return true;
            return false;
        }
    }
}
