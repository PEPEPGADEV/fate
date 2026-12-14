using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public enum DeathRecapSourceKind : byte
    {
        Unknown = 0,
        HeroAbility = 1,
        MasterAbility = 2,
        Item = 3,
        BasicAttack = 4,
        ElectrifiedProp = 5,
        Bleed = 6,
    }

    public enum DeathRecapDamageType : byte
    {
        Magical = 0,
        Pure = 1,
        Attack = 2,
    }

    public struct DeathRecapEntry
    {
        public int AttackerHeroId;
        public DeathRecapSourceKind SourceKind;
        public short SourceIndex;
        public DeathRecapDamageType DamageType;
        public ushort Hits;
        public float Damage;
        public bool KillingBlow;
    }

    /// <summary>
    /// Frozen per-hero breakdown of damage taken leading up to the most recent death,
    /// replicated to clients in snapshots for the post-death recap HUD.
    /// </summary>
    public sealed class DeathRecap
    {
        public const int MaxEntries = 16;
        public const float CombatResetIdleSeconds = 15f;

        readonly List<DeathRecapEntry> entries = new List<DeathRecapEntry>(MaxEntries);

        public int DeathId { get; internal set; }
        public int KillerHeroId { get; internal set; } = -1;
        public float TotalDamage { get; private set; }
        public float TotalMagicalDamage { get; private set; }
        public float TotalPureDamage { get; private set; }
        public float TotalAttackDamage { get; private set; }
        public float TotalBarrierAbsorbed { get; internal set; }
        public float DurationSeconds { get; internal set; }
        public IReadOnlyList<DeathRecapEntry> Entries => entries;
        public bool HasData => DeathId > 0 && entries.Count > 0;

        internal void Clear()
        {
            DeathId = 0;
            KillerHeroId = -1;
            TotalDamage = 0f;
            TotalMagicalDamage = 0f;
            TotalPureDamage = 0f;
            TotalAttackDamage = 0f;
            TotalBarrierAbsorbed = 0f;
            DurationSeconds = 0f;
            entries.Clear();
        }

        internal void SetFromRolling(
            int deathId,
            int killerHeroId,
            float durationSeconds,
            float barrierAbsorbed,
            List<DeathRecapEntry> sourceEntries,
            int killingEntryIndex)
        {
            DeathId = deathId;
            KillerHeroId = killerHeroId;
            DurationSeconds = MathF.Max(0f, durationSeconds);
            TotalBarrierAbsorbed = MathF.Max(0f, barrierAbsorbed);
            entries.Clear();

            for (int i = 0; i < sourceEntries.Count; i++)
            {
                var e = sourceEntries[i];
                if (i == killingEntryIndex) e.KillingBlow = true;
                entries.Add(e);
            }

            entries.Sort((a, b) =>
            {
                int cmp = b.Damage.CompareTo(a.Damage);
                if (cmp != 0) return cmp;
                if (a.KillingBlow != b.KillingBlow) return a.KillingBlow ? -1 : 1;
                return a.AttackerHeroId.CompareTo(b.AttackerHeroId);
            });

            if (entries.Count > MaxEntries)
            {
                int killIdx = -1;
                for (int i = MaxEntries; i < entries.Count; i++)
                    if (entries[i].KillingBlow) { killIdx = i; break; }
                if (killIdx >= 0)
                    entries[MaxEntries - 1] = entries[killIdx];
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }

            RecomputeTotals();
        }

        internal void CopyFrom(DeathRecap other)
        {
            if (other == null || other.DeathId <= 0)
            {
                Clear();
                return;
            }
            DeathId = other.DeathId;
            KillerHeroId = other.KillerHeroId;
            TotalBarrierAbsorbed = other.TotalBarrierAbsorbed;
            DurationSeconds = other.DurationSeconds;
            entries.Clear();
            entries.AddRange(other.entries);
            RecomputeTotals();
        }

        internal void Write(BinaryWriter w)
        {
            if (DeathId <= 0)
            {
                w.Write((byte)0);
                return;
            }
            byte count = (byte)Math.Min(MaxEntries, entries.Count);
            w.Write((byte)(0x80 | count));
            w.Write(DeathId);
            w.Write((short)Math.Clamp(KillerHeroId, short.MinValue, short.MaxValue));
            w.Write(DurationSeconds);
            w.Write(TotalBarrierAbsorbed);
            for (int i = 0; i < count; i++)
            {
                var e = entries[i];
                w.Write((short)Math.Clamp(e.AttackerHeroId, short.MinValue, short.MaxValue));
                byte kindFlags = (byte)(((byte)e.SourceKind & 0x0F)
                    | (((byte)e.DamageType & 0x07) << 4)
                    | (e.KillingBlow ? 0x80 : 0));
                w.Write(kindFlags);
                w.Write(e.SourceIndex);
                w.Write(e.Hits);
                w.Write(e.Damage);
            }
        }

        internal void Read(BinaryReader r, int unitCount)
        {
            byte header = r.ReadByte();
            if ((header & 0x80) == 0)
            {
                if (header != 0) throw new InvalidDataException("Bad death recap header.");
                Clear();
                return;
            }
            int count = header & 0x7F;
            if (count > MaxEntries) throw new InvalidDataException("Bad death recap entry count.");

            int deathId = r.ReadInt32();
            int killerId = r.ReadInt16();
            float dur = r.ReadSingle();
            float barrier = r.ReadSingle();
            if (deathId <= 0 || killerId < -1 || killerId >= unitCount
                || !float.IsFinite(dur) || dur < 0f || dur > 3600f
                || !float.IsFinite(barrier) || barrier < 0f)
                throw new InvalidDataException("Bad death recap header values.");

            DeathId = deathId;
            KillerHeroId = killerId;
            DurationSeconds = dur;
            TotalBarrierAbsorbed = barrier;
            entries.Clear();

            for (int i = 0; i < count; i++)
            {
                int attackerId = r.ReadInt16();
                byte kindFlags = r.ReadByte();
                short sourceIndex = r.ReadInt16();
                ushort hits = r.ReadUInt16();
                float damage = r.ReadSingle();

                var sourceKind = (DeathRecapSourceKind)(kindFlags & 0x0F);
                var damageType = (DeathRecapDamageType)((kindFlags >> 4) & 0x07);
                bool killingBlow = (kindFlags & 0x80) != 0;

                if (attackerId < -1 || attackerId >= unitCount
                    || sourceKind > DeathRecapSourceKind.Bleed
                    || damageType > DeathRecapDamageType.Attack
                    || hits == 0
                    || !float.IsFinite(damage) || damage < 0f)
                    throw new InvalidDataException("Bad death recap entry.");

                entries.Add(new DeathRecapEntry
                {
                    AttackerHeroId = attackerId,
                    SourceKind = sourceKind,
                    SourceIndex = sourceIndex,
                    DamageType = damageType,
                    Hits = hits,
                    Damage = damage,
                    KillingBlow = killingBlow,
                });
            }

            RecomputeTotals();
        }

        void RecomputeTotals()
        {
            float total = 0f, mag = 0f, pure = 0f, atk = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                float d = entries[i].Damage;
                total += d;
                switch (entries[i].DamageType)
                {
                    case DeathRecapDamageType.Magical: mag += d; break;
                    case DeathRecapDamageType.Pure: pure += d; break;
                    case DeathRecapDamageType.Attack: atk += d; break;
                }
            }
            TotalDamage = total;
            TotalMagicalDamage = mag;
            TotalPureDamage = pure;
            TotalAttackDamage = atk;
        }
    }
}
