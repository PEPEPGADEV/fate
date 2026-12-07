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

    /// <summary>Passive talent carrier synced by <see cref="LeiHengD"/> for Red 1 damage scale, Red 2 attack LVL shift, Beastly Instinct, and The Thumb shop discount.</summary>
    public sealed class LeiHengPassiveStatsModifier : Modifier
    {
        public float OutgoingDamageScale { get; internal set; } = 1f;
        public int LevelBonus { get; internal set; }
        public bool BeastlyInstinctActive { get; internal set; }
        public float ShopDiscountPct { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override float OutgoingDamageFactor => OutgoingDamageScale;
        public override bool AffectsDamageOverTime => false;
        public override float OutgoingDamageFactorAgainst(Unit target) =>
            BeastlyInstinctActive && Parent != null && target != null && target != Parent && target.Health > Parent.Health
                ? 1f + LeiHengTalents.BeastlyInstinctDamageBonusPct * 0.01f
                : 1f;
        public override float BaseShopDiscountPercent => ShopDiscountPct;
        public override int CombatLevelBonus => LevelBonus;
        public override int DefenseLevelBonus => 0;
        public override bool CombatLevelAppliesToItems => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengPassiveStatsModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengPassiveStatsModifier p) return p;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(OutgoingDamageScale);
            w.Write(LevelBonus);
            w.Write(BeastlyInstinctActive);
            w.Write(ShopDiscountPct);
        }

        internal override void Read(BinaryReader r)
        {
            OutgoingDamageScale = r.ReadSingle();
            LevelBonus = r.ReadInt32();
            BeastlyInstinctActive = r.ReadBoolean();
            ShopDiscountPct = r.ReadSingle();
            if (!(OutgoingDamageScale >= 0.1f && OutgoingDamageScale <= 5f)
                || LevelBonus < -5 || LevelBonus > 5
                || !(ShopDiscountPct >= 0f && ShopDiscountPct <= 90f))
                throw new InvalidDataException("Bad Lei Heng passive stats modifier.");
        }
    }

    /// <summary>Tigermark / Savage Tigermark propellant Burn debuff; stacks detonate alongside Tremor on Tremor - Scorch.</summary>
    public sealed class LeiHengBurnModifier : Modifier
    {
        public const float TickInterval = 0.5f;

        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 20;
        public float DpsPerStack { get; internal set; } = 7f;
        public float TotalDuration { get; internal set; } = 5f;
        public float TickAccum { get; internal set; }
        public bool PowderChokeActive { get; internal set; }

        public override float MoveSpeedPercent => Stacks > 0 && PowderChokeActive ? -LeiHengTalents.PowderChokeMoveSlowPct : 0f;
        public override float IncomingHealingReductionPercent => Stacks > 0 && PowderChokeActive ? LeiHengTalents.PowderChokeHealReductionPct : 0f;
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
                TickAccum = Math.Max(0f, TickAccum - TickInterval);
                if (sim.IsAuthority && Stacks > 0 && unit.IsAlive && !unit.IsComboProtected && !unit.IsProtected)
                {
                    float raw = Stacks * DpsPerStack * TickInterval;
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.DamageOverTime;
                    try
                    {
                        sim.ApplyMagicalDamage(Caster, unit, raw, isDirect: false, breaksInvisibility: false);
                    }
                    finally
                    {
                        sim.activeDamageSource = prevSource;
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
            w.Write(PowderChokeActive);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            DpsPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            TickAccum = r.ReadSingle();
            PowderChokeActive = r.ReadBoolean();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(DpsPerStack >= 0f && DpsPerStack <= 500f)
                || !(TotalDuration > 0f && TotalDuration <= 60f)
                || !(TickAccum >= 0f && TickAccum <= 10f))
                throw new InvalidDataException("Bad Lei Heng burn modifier.");
        }
    }

    /// <summary>Prey mark from Lei Heng's F: grants +1 LVL in clashes; dispellable by default, undispellable + fog reveal + 3 s Master escape trap with Yellow 4.</summary>
    public sealed class LeiHengPreyModifier : Modifier
    {
        public float DamageAmpPercent { get; internal set; } = 0f;
        public float TotalDuration { get; internal set; } = 10f;
        public bool Undispellable { get; internal set; }
        public float MasterTrapRemaining { get; internal set; }

        public override float IncomingDamageAmpPercent => DamageAmpPercent;
        public override int CasterVsParentLevelBonus => 1;
        public override bool CombatLevelAppliesToItems => false;
        public override bool PreventsMasterReturn => MasterTrapRemaining > 1e-4f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs && !Undispellable;
        public override bool RemovedOnMasterReturn => true;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (MasterTrapRemaining > 0f)
                MasterTrapRemaining = Math.Max(0f, MasterTrapRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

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
            w.Write(Undispellable);
            w.Write(MasterTrapRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            DamageAmpPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            Undispellable = r.ReadBoolean();
            MasterTrapRemaining = r.ReadSingle();
            if (!(DamageAmpPercent >= 0f && DamageAmpPercent <= 100f)
                || !(TotalDuration > 0f && TotalDuration <= 60f)
                || !(MasterTrapRemaining >= 0f && MasterTrapRemaining <= 30f))
                throw new InvalidDataException("Bad Lei Heng prey modifier.");
        }
    }

    /// <summary>Propellant blast movement slow applied by Lei Heng's R (Tanglecleaver) slam.</summary>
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

    /// <summary>Chachihu [揷翅虎] passive Inner Strength [底力] / Red 1 Extreme Strength [極力] stacks.</summary>
    public sealed class LeiHengInnerStrengthModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public float StrengthPerStack { get; internal set; } = 7f;
        public float MoveSpeedPerStack { get; internal set; } = 20f;
        public float MagicResistancePerStack { get; internal set; }
        public bool IsExtremeStrength { get; internal set; }

        public override bool InfiniteDuration => true;
        public override float StrengthBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : Stacks * StrengthPerStack;
        public override float MoveSpeedBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : Stacks * MoveSpeedPerStack;
        public override float MagicResistanceBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : Stacks * MagicResistancePerStack;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengInnerStrengthModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengInnerStrengthModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(StrengthPerStack);
            w.Write(MoveSpeedPerStack);
            w.Write(MagicResistancePerStack);
            w.Write(IsExtremeStrength);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            StrengthPerStack = r.ReadSingle();
            MoveSpeedPerStack = r.ReadSingle();
            MagicResistancePerStack = r.ReadSingle();
            IsExtremeStrength = r.ReadBoolean();
            if (Stacks < 0 || Stacks > 100
                || !(StrengthPerStack >= 0f && StrengthPerStack <= 100f)
                || !(MoveSpeedPerStack >= 0f && MoveSpeedPerStack <= 200f)
                || !(MagicResistancePerStack >= 0f && MagicResistancePerStack <= 0.2f))
                throw new InvalidDataException("Bad Lei Heng inner strength modifier.");
        }
    }

    /// <summary>Red 1 (Lei Heng) Shin (心) - Tiantui Star [天退星]: granted after spending 6 rounds; -15% incoming damage, 20% skill lifesteal, +1 attack LVL (not defenses), unstoppable Q/W/E strikes and R leap.</summary>
    public sealed class LeiHengShinModifier : Modifier
    {
        public float DamageReductionPercent { get; internal set; } = LeiHengTalents.ShinDamageReductionPct;
        public float SkillLifestealPercent { get; internal set; } = LeiHengTalents.ShinSkillLifestealPct;

        public override bool InfiniteDuration => true;
        public override float IncomingDamageReductionPercent => DamageReductionPercent;
        public override int CombatLevelBonus => LeiHengTalents.ShinCombatLevelBonus;
        public override int DefenseLevelBonus => 0;
        public override bool CombatLevelAppliesToItems => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengShinModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengShinModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageReductionPercent);
            w.Write(SkillLifestealPercent);
        }

        internal override void Read(BinaryReader r)
        {
            DamageReductionPercent = r.ReadSingle();
            SkillLifestealPercent = r.ReadSingle();
            if (!(DamageReductionPercent >= 0f && DamageReductionPercent <= 90f)
                || !(SkillLifestealPercent >= 0f && SkillLifestealPercent <= 100f))
                throw new InvalidDataException("Bad Lei Heng shin modifier.");
        }
    }

    /// <summary>Red 2 (Tiantui Star) Overheat debuff: +1 stack per bullet spent (-3% outgoing damage, +3% incoming damage per stack); clears after 15 s out of combat.</summary>
    public sealed class LeiHengOverheatModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public float OutgoingPenaltyPerStack { get; internal set; } = LeiHengTalents.OverheatOutgoingPctPerStack;
        public float IncomingAmpPerStack { get; internal set; } = LeiHengTalents.OverheatIncomingAmpPctPerStack;
        public float OutOfCombatElapsed { get; internal set; }

        public float ClearRemaining => Math.Max(0f, LeiHengTalents.OverheatOutOfCombatClearTime - OutOfCombatElapsed);
        public override bool InfiniteDuration => true;
        public override float OutgoingDamagePercent => -Stacks * OutgoingPenaltyPerStack;
        public override bool AffectsDamageOverTime => false;
        public override float IncomingDamageAmpPercent => Stacks * IncomingAmpPerStack;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LeiHengOverheatModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LeiHengOverheatModifier o) return o;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(OutgoingPenaltyPerStack);
            w.Write(IncomingAmpPerStack);
            w.Write(OutOfCombatElapsed);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            OutgoingPenaltyPerStack = r.ReadSingle();
            IncomingAmpPerStack = r.ReadSingle();
            OutOfCombatElapsed = r.ReadSingle();
            if (Stacks < 0 || Stacks > 200
                || !(OutgoingPenaltyPerStack >= 0f && OutgoingPenaltyPerStack <= 50f)
                || !(IncomingAmpPerStack >= 0f && IncomingAmpPerStack <= 50f)
                || !(OutOfCombatElapsed >= 0f && OutOfCombatElapsed <= 60f))
                throw new InvalidDataException("Bad Lei Heng overheat modifier.");
        }
    }
}
