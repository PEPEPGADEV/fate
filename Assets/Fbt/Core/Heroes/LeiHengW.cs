using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng W (lei_heng_w — Triple Slash - Blast [爆]):
    /// Charged piercing dash (0.5..1.0 s charge) opening 2-slash recast <see cref="LeiHengWRecast"/>,
    /// or 3-hit melee slash series if an enemy stands nearby.
    /// </summary>
    public sealed class LeiHengW : LeiHengSlashDashBase
    {
        public const string Name = "lei_heng_w";

        public LeiHengWRecast Recast { get; internal set; }
        public override int CloseHitCount => 3;
        protected override Ability RecastAbility => Recast;

        public static LeiHengW Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 2 && unit.Abilities[2] is LeiHengW w)
                return w;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengW found) return found;
            return null;
        }

        public static LeiHengW FromData()
        {
            var w = new LeiHengW();
            w.LoadSharedData(Name, defaultLevel: 1, defaultCooldown: 12.0f, defaultCloseMult: 1.00f, defaultMinMult: 0.85f, defaultMaxMult: 1.65f);
            return w;
        }
    }

    /// <summary>
    /// Lei Heng W recast (lei_heng_w_recast — Triple Slash - Blast [爆] follow-up):
    /// Two consecutive frontal slashes (can interrupt W's dash mid-flight at the current point),
    /// each spending 1 round to apply Burn.
    /// </summary>
    public sealed class LeiHengWRecast : Ability
    {
        public const string Name = "lei_heng_w_recast";

        public int CombatLevel { get; set; } = 1;
        public float StepDistance { get; private set; } = 145f;
        public float SlashRadius { get; private set; } = 275f;
        public float SlashAngle { get; private set; } = 200f;
        public float HitInterval { get; private set; } = 0.22f;
        public float DamageMultiplier { get; private set; } = 0.95f;
        public float TigermarkBonusMultiplier { get; private set; } = 0.25f;
        public float SavageBonusMultiplier { get; private set; } = 0.45f;
        public float Hit1KnockbackDistance { get; private set; } = 110f;
        public float Hit1KnockbackDuration { get; private set; } = 0.12f;
        public float KnockbackDistance { get; private set; } = 190f;
        public float KnockbackDuration { get; private set; } = 0.18f;
        public int BurnStacks { get; private set; } = 2;
        public int SavageBurnStacks { get; private set; } = 4;
        public int TremorStacks { get; private set; } = 1;
        public LeiHengW Primary { get; internal set; }

        public bool PendingSecondSlash { get; internal set; }
        public float SecondSlashRemaining { get; internal set; }
        public Vector2 SlashDirection { get; internal set; }
        public LeiHengAmmoKind LastExecutedAmmo { get; internal set; }

        public static LeiHengWRecast Of(Unit unit) => unit?.FindAbility<LeiHengWRecast>();

        public static LeiHengWRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengWRecast
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.14f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0f),
                StepDistance = Kv1.Float(v, "step_distance", 145f),
                SlashRadius = Kv1.Float(v, "slash_radius", 275f),
                SlashAngle = Kv1.Float(v, "slash_angle", 200f),
                HitInterval = Math.Max(0.05f, Kv1.Float(v, "hit_interval", 0.22f)),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 0.95f),
                TigermarkBonusMultiplier = Kv1.Float(v, "tigermark_bonus_multiplier", 0.25f),
                SavageBonusMultiplier = Kv1.Float(v, "savage_bonus_multiplier", 0.45f),
                Hit1KnockbackDistance = Math.Max(0f, Kv1.Float(v, "hit1_knockback_distance", 110f)),
                Hit1KnockbackDuration = Math.Max(0f, Kv1.Float(v, "hit1_knockback_duration", 0.12f)),
                KnockbackDistance = Kv1.Float(v, "knockback_distance", 190f),
                KnockbackDuration = Kv1.Float(v, "knockback_duration", 0.18f),
                BurnStacks = Math.Max(0, (int)Kv1.Float(v, "burn_stacks", 2f)),
                SavageBurnStacks = Math.Max(0, (int)Kv1.Float(v, "savage_burn_stacks", 4f)),
                TremorStacks = Math.Max(0, (int)Kv1.Float(v, "tremor_stacks", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlashRadius;
        public override float AreaHint => SlashRadius;
        public override float ConeAngleHintFor(Unit caster) => SlashAngle;
        public override bool AimOnHudClick => true;
        internal override bool BlocksActions(Unit caster) => PendingSecondSlash;
        internal override bool IgnoresStunDuringCast(Unit caster) => LeiHengShinModifier.Of(caster) != null;
        internal override bool IgnoresStunDuringActive(Unit caster) => PendingSecondSlash && LeiHengShinModifier.Of(caster) != null;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !PendingSecondSlash && Primary != null && Primary.RecastRemaining > 0f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        public float RawSlashDamage(Unit caster, LeiHengAmmoKind ammo)
        {
            float bonus = ammo == LeiHengAmmoKind.Savage ? SavageBonusMultiplier
                : ammo == LeiHengAmmoKind.Tigermark ? TigermarkBonusMultiplier
                : 0f;
            return LeiHengD.AttackPower(caster) * (DamageMultiplier + bonus);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            SlashDirection = dir;
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary != null)
                Primary.RecastRemaining = 0f;

            var fallback = SlashDirection.LengthSquared() > 1e-6f ? SlashDirection : caster.Facing;
            SlashDirection = Simulation.SafeDirection(caster.Position, target.Point, fallback, out _);
            Simulation.Face(caster, SlashDirection, instant: true);

            PendingSecondSlash = true;
            SecondSlashRemaining = HitInterval;
            PerformRecastSlash(sim, caster, slashIndex: 1, isFinal: false);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!PendingSecondSlash) return false;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                PendingSecondSlash = false;
                SecondSlashRemaining = 0f;
                return false;
            }

            Simulation.Face(caster, Simulation.SafeForwardOr(SlashDirection, caster.Facing), instant: true);
            SecondSlashRemaining -= dt;
            if (SecondSlashRemaining > 1e-4f) return true;

            PendingSecondSlash = false;
            SecondSlashRemaining = 0f;
            PerformRecastSlash(sim, caster, slashIndex: 2, isFinal: true);
            return true;
        }

        void PerformRecastSlash(Simulation sim, Unit caster, int slashIndex, bool isFinal)
        {
            var dir = Simulation.SafeForwardOr(SlashDirection, caster.Facing);
            SlashDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            int slashLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            LeiHengSlashDashBase.StepForwardMelee(sim, caster, dir, StepDistance, attackLevel: slashLevel, attackLevelClampDelta: clampDelta);

            var ammo = LeiHengD.Of(caster)?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            LastExecutedAmmo = ammo;
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: LeiHengSlashDashBase.EncodeSlashCue(slashIndex, ammo));

            int burn = ammo == LeiHengAmmoKind.Savage ? SavageBurnStacks : ammo == LeiHengAmmoKind.Tigermark ? BurnStacks : 0;
            float kbDist = isFinal ? KnockbackDistance : Hit1KnockbackDistance;
            float kbDur = isFinal ? KnockbackDuration : Hit1KnockbackDuration;
            LeiHengSlashDashBase.ExecuteArcSlash(sim, caster, this, dir, SlashRadius, SlashAngle,
                RawSlashDamage(caster, ammo), slashLevel, burn, TremorStacks, kbDist, kbDur, clampDelta: clampDelta);
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (!Simulation.IsEffectivelyStunned(caster)) return;
            PendingSecondSlash = false;
            SecondSlashRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            PendingSecondSlash = false;
            SecondSlashRemaining = 0f;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            PendingSecondSlash = false;
            SecondSlashRemaining = 0f;
            if (caster?.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            PendingSecondSlash || SecondSlashRemaining > 0f || SlashDirection != default || LastExecutedAmmo != LeiHengAmmoKind.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingSecondSlash);
            w.Write(SecondSlashRemaining);
            w.Write(SlashDirection.X);
            w.Write(SlashDirection.Y);
            w.Write((byte)LastExecutedAmmo);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingSecondSlash = r.ReadBoolean();
            SecondSlashRemaining = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte rawAmmo = r.ReadByte();
            if (!float.IsFinite(SecondSlashRemaining) || SecondSlashRemaining < 0f || SecondSlashRemaining > 10f
                || !Simulation.IsFinite(dir)
                || rawAmmo > (byte)LeiHengAmmoKind.Savage)
                throw new InvalidDataException("Bad LeiHengWRecast snapshot state.");
            SlashDirection = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : default;
            LastExecutedAmmo = (LeiHengAmmoKind)rawAmmo;
        }

        internal override void ResetSnapshotState()
        {
            PendingSecondSlash = false;
            SecondSlashRemaining = 0f;
            SlashDirection = default;
            LastExecutedAmmo = LeiHengAmmoKind.None;
        }
    }
}
