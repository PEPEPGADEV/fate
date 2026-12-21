using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    /// <summary>A moving attack's timeline; its owner's other actions keep their ordinary clock.</summary>
    public sealed class AttackClock
    {
        internal AttackClock(int id, bool slowImmune = false) { Id = id; SlowImmune = slowImmune; }

        internal void ResetForLaunch(int id, bool slowImmune = false)
        {
            Id = id;
            SlowImmune = slowImmune;
            multiplier = 1f;
            capturedBy?.Clear();
            SlowOwnerId = -1;
            SlowRemaining = 0f;
            SlowFactor = 1f;
        }
        public int Id { get; private set; }
        public bool SlowImmune { get; private set; }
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
        List<int> capturedBy;
        public int SlowOwnerId { get; internal set; } = -1;
        public float SlowRemaining { get; internal set; }
        public float SlowFactor { get; internal set; } = 1f;
        public float Scale => Multiplier * (SlowOwnerId >= 0 ? SlowFactor : 1f);

        internal bool IsCapturedBy(int ownerId) => capturedBy != null && capturedBy.Contains(ownerId);

        internal void Capture(int ownerId) => (capturedBy ??= new List<int>(2)).Add(ownerId);

        internal void ReleaseOwner(int ownerId)
        {
            capturedBy?.Remove(ownerId);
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

        const byte FlagSlowImmune = 1 << 0;
        const byte FlagMultiplier = 1 << 1;
        const byte FlagSlowed = 1 << 2;
        const byte FlagCaptured = 1 << 3;
        const byte ValidFlagsMask = FlagSlowImmune | FlagMultiplier | FlagSlowed | FlagCaptured;

        internal void Write(BinaryWriter w)
        {
            WriteVarUInt(w, (uint)Id);
            byte flags = 0;
            if (SlowImmune) flags |= FlagSlowImmune;
            if (multiplier != 1f) flags |= FlagMultiplier;
            if (SlowOwnerId >= 0) flags |= FlagSlowed;
            int capturedCount = capturedBy != null ? capturedBy.Count : 0;
            if (capturedCount > 0) flags |= FlagCaptured;
            w.Write(flags);
            if ((flags & FlagMultiplier) != 0) w.Write(multiplier);
            if ((flags & FlagSlowed) != 0)
            {
                w.Write(SlowOwnerId);
                w.Write(SlowRemaining);
                w.Write(SlowFactor);
            }
            if ((flags & FlagCaptured) != 0)
            {
                WriteVarUInt(w, (uint)capturedCount);
                for (int i = 0; i < capturedCount; i++) w.Write(capturedBy[i]);
            }
        }

        internal static AttackClock Read(BinaryReader r, Simulation sim, int nextId) =>
            ReadInto(r, sim, nextId, existing: null);

        internal static AttackClock ReadInto(BinaryReader r, Simulation sim, int nextId, AttackClock existing)
        {
            int id = ReadVarInt(r, "Bad attack clock id.");
            byte flags = r.ReadByte();
            if ((flags & ~ValidFlagsMask) != 0) throw new InvalidDataException("Bad attack clock flags.");
            bool slowImmune = (flags & FlagSlowImmune) != 0;
            float mult = (flags & FlagMultiplier) != 0 ? r.ReadSingle() : 1f;
            int slowOwnerId = -1;
            float slowRemaining = 0f;
            float slowFactor = 1f;
            if ((flags & FlagSlowed) != 0)
            {
                slowOwnerId = r.ReadInt32();
                slowRemaining = r.ReadSingle();
                slowFactor = r.ReadSingle();
                if (slowOwnerId < 0 || !HasAttackClockCaptor(sim.GetUnit(slowOwnerId))
                    || !(slowRemaining > 0f) || float.IsInfinity(slowRemaining)
                    || !(slowFactor > 0f && slowFactor <= 1f))
                    throw new InvalidDataException("Bad attack clock.");
            }
            if (id <= 0 || id >= nextId || !(mult > 0f) || float.IsInfinity(mult))
                throw new InvalidDataException("Bad attack clock.");
            int count = (flags & FlagCaptured) != 0 ? ReadVarInt(r, "Bad attack captures.") : 0;
            if (count < 0 || count > sim.Units.Count || ((flags & FlagCaptured) != 0 && count == 0))
                throw new InvalidDataException("Bad attack captures.");
            var clock = existing ?? new AttackClock(id, slowImmune);
            clock.Id = id;
            clock.SlowImmune = slowImmune;
            clock.multiplier = mult;
            clock.SlowOwnerId = slowOwnerId;
            clock.SlowRemaining = slowRemaining;
            clock.SlowFactor = slowFactor;
            clock.capturedBy?.Clear();
            if (count > 0)
            {
                var list = clock.capturedBy ??= new List<int>(count);
                for (int i = 0; i < count; i++)
                {
                    int owner = r.ReadInt32();
                    if (!HasAttackClockCaptor(sim.GetUnit(owner)) || list.Contains(owner)) throw new InvalidDataException("Bad attack capture owner.");
                    list.Add(owner);
                }
            }
            if (clock.SlowOwnerId >= 0 && !clock.IsCapturedBy(clock.SlowOwnerId)) throw new InvalidDataException("Missing attack capture owner.");
            return clock;
        }

        static void WriteVarUInt(BinaryWriter w, uint value)
        {
            while (value >= 0x80u)
            {
                w.Write((byte)(value | 0x80u));
                value >>= 7;
            }
            w.Write((byte)value);
        }

        static int ReadVarInt(BinaryReader r, string errMsg)
        {
            uint result = 0;
            int shift = 0;
            while (true)
            {
                if (shift >= 35) throw new InvalidDataException(errMsg);
                byte b = r.ReadByte();
                if (shift == 28 && (b & 0xF8) != 0) throw new InvalidDataException(errMsg);
                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return (int)result;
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
