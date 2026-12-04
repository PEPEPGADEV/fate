using System;
using System.IO;

namespace Fbt.Core
{
    public enum LeiHengAmmoKind : byte
    {
        None = 0,
        Tigermark = 1,
        Savage = 2,
    }

    /// <summary>Passive stat modifier synced by <see cref="LeiHengD"/> for Lei Heng's White stat/speed talents.</summary>
    public sealed class LeiHengPassiveStatsModifier : Modifier
    {
        public float BonusStrength { get; internal set; }
        public float BonusAgility { get; internal set; }
        public float BonusMoveSpeed { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override float StrengthBonus => BonusStrength;
        public override float AgilityBonus => BonusAgility;
        public override float MoveSpeedBonus => BonusMoveSpeed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengPassiveStatsModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengPassiveStatsModifier p) return p;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(BonusStrength);
            w.Write(BonusAgility);
            w.Write(BonusMoveSpeed);
        }

        internal override void Read(BinaryReader r)
        {
            BonusStrength = r.ReadSingle();
            BonusAgility = r.ReadSingle();
            BonusMoveSpeed = r.ReadSingle();
            if (!(BonusStrength >= 0f && BonusStrength <= 500f)
                || !(BonusAgility >= 0f && BonusAgility <= 500f)
                || !(BonusMoveSpeed >= 0f && BonusMoveSpeed <= 1000f))
                throw new InvalidDataException("Bad Lei Heng passive stats modifier.");
        }
    }

    /// <summary>Tigermark / Savage Tigermark propellant Burn debuff; stacks detonate alongside Tremor on Tremor - Scorch.</summary>
    public sealed class LeiHengBurnModifier : Modifier
    {
        public const float TickInterval = 0.5f;

        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 12;
        public float DpsPerStack { get; internal set; } = 14f;
        public float TotalDuration { get; internal set; } = 5f;
        public float TickAccum { get; internal set; }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LeiHengBurnModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengBurnModifier b) return b;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            TickAccum += dt;
            while (TickAccum >= TickInterval - 1e-5f)
            {
                TickAccum -= TickInterval;
                if (sim.IsAuthority && Stacks > 0 && unit.IsAlive && !unit.IsComboProtected && !unit.IsProtected)
                {
                    float raw = Stacks * DpsPerStack * TickInterval;
                    LeiHengD.ApplyingBurnDot = true;
                    try
                    {
                        sim.ApplyMagicalDamage(Caster, unit, raw, isDirect: false);
                    }
                    finally
                    {
                        LeiHengD.ApplyingBurnDot = false;
                    }
                }
            }
            return Remaining <= 1e-4f || Stacks <= 0;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(DpsPerStack);
            w.Write(TotalDuration);
            w.Write(TickAccum);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            DpsPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            TickAccum = r.ReadSingle();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(DpsPerStack >= 0f && DpsPerStack <= 500f)
                || !(TotalDuration > 0f && TotalDuration <= 60f)
                || !(TickAccum >= 0f && TickAccum <= 10f))
                throw new InvalidDataException("Bad Lei Heng burn modifier.");
        }
    }

    /// <summary>Non-dispellable Prey (Добыча) mark from Lei Heng's F: reveals target, amplifies damage, and enables Unbreakable chip damage through blocks.</summary>
    public sealed class LeiHengPreyModifier : Modifier
    {
        public float DamageAmpPercent { get; internal set; } = 12f;
        public float TotalDuration { get; internal set; } = 6.5f;

        public override float IncomingDamageAmpPercent => DamageAmpPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengPreyModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengPreyModifier p) return p;
            return null;
        }

        public static bool HasFrom(Unit target, Unit caster)
        {
            if (target == null || caster == null) return false;
            foreach (var m in target.modifiers)
                if (m is LeiHengPreyModifier p && p.Caster == caster) return true;
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageAmpPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            DamageAmpPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(DamageAmpPercent >= 0f && DamageAmpPercent <= 100f)
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Lei Heng prey modifier.");
        }
    }

    /// <summary>Lei Heng F (Unrelenting Spirit: Chachihu) self-buff granting flat move speed and Unbreakable focus.</summary>
    public sealed class LeiHengOverdriveModifier : Modifier
    {
        public float BonusMoveSpeed { get; internal set; } = 95f;
        public float TotalDuration { get; internal set; } = 6.5f;

        public override float MoveSpeedBonus => BonusMoveSpeed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengOverdriveModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengOverdriveModifier o) return o;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(BonusMoveSpeed);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            BonusMoveSpeed = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(BonusMoveSpeed >= 0f && BonusMoveSpeed <= 2000f)
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Lei Heng overdrive modifier.");
        }
    }

    /// <summary>Propellant blast movement slow applied by Lei Heng's R / T shockwaves.</summary>
    public sealed class LeiHengSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 35f;
        public float TotalDuration { get; internal set; } = 2f;

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LeiHengSlowModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengSlowModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 100f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Lei Heng slow modifier.");
        }
    }

    /// <summary>Savage Tigermark propellant magic resistance shred applied by Q2 / Scorch blasts.</summary>
    public sealed class LeiHengMrShredModifier : Modifier
    {
        public float ShredAmount { get; internal set; } = 0.12f;
        public float TotalDuration { get; internal set; } = 4f;

        public override float MagicResistanceBonus => -ShredAmount;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LeiHengMrShredModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengMrShredModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(ShredAmount);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            ShredAmount = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(ShredAmount >= 0f && ShredAmount <= 1f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Lei Heng MR shred modifier.");
        }
    }

    /// <summary>Immobilizes and anchors the primary target during Lei Heng's 6-coin Savage Tigerslayer combo.</summary>
    public sealed class LeiHengComboHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool Anchors => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengComboHoldModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengComboHoldModifier h) return h;
            return null;
        }
    }
}
