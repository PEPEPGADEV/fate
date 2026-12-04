using System;
using System.Numerics;

namespace Fbt.Core
{
    public abstract class ZenitsuChargedDash : Ability
    {
        public float Distance { get; }
        public float MinSpeed { get; }
        public float MaxSpeed { get; }
        public float MinDamageMultiplier { get; }
        public float MaxDamageMultiplier { get; }
        public float MaxStunDuration { get; }
        public float MinStunDuration { get; }
        readonly float hitRadius;
        readonly int maxLevel;

        protected ZenitsuChargedDash(string name)
        {
            var data = HeroData.Ability(name);
            var values = Kv1.Block(data, "AbilityValues");
            CastTime = Kv1.Float(values, "custom_cast_time");
            Cooldown = Kv1.Float(values, "custom_cooldown");
            bool dance = name == "zenitsu_t";
            Distance = Kv1.Float(values, dance ? "final_dash_range" : "dash_distance");
            MinSpeed = Kv1.Float(values, dance ? "min_final_dash_speed" : "min_dash_speed");
            MaxSpeed = Kv1.Float(values, dance ? "final_dash_speed" : "max_dash_speed");
            MinDamageMultiplier = Kv1.Float(values, dance ? "min_distant_damage_multiplier"
                : name == "zenitsu_e" ? "initial_damage_multiplier" : "damage_multiplier");
            MaxDamageMultiplier = Kv1.Float(values, dance ? "distant_damage_multiplier"
                : name == "zenitsu_e" ? "max_initial_damage_multiplier" : "max_damage_multiplier");
            MinStunDuration = Kv1.Float(values, "min_hit_stun_duration", 0f);
            MaxStunDuration = Kv1.Float(values, "max_hit_stun_duration");
            hitRadius = Kv1.Float(values, "hit_radius");
            maxLevel = (int)Kv1.Float(data, "CombatLevel");
        }

        protected override float MinCastTime => 0f;
        internal override float CastRateMultiplier(Unit caster) => caster.ResourceGainMultiplier;
        public override int BaseCombatLevel => maxLevel;
        public override int EffectiveCombatLevel(Unit caster)
        {
            if (caster?.Casting != this) return Simulation.BoostCombatLevel(caster, maxLevel);
            float p = Progress(caster);
            int raw = Math.Max(1, maxLevel - (p >= 1f ? 0 : p >= 0.5f - 1e-5f ? 1 : 2));
            return Simulation.BoostCombatLevel(caster, raw);
        }
        public override DamageKind DamageKind => DamageKind.Adaptive;
        public override float RangeHint => Distance;
        public override bool AimOnHudClick => true;
        public override bool CastCountsUp => true;
        public override float CastDisplayValue(Unit caster) => Progress(caster) * CastTime;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (caster.Casting == this && caster.IsAlive && !caster.IsStunned) || base.CanUseInCurrentState(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting == this && caster.IsAlive && !caster.IsStunned)
            {
                sim.CompleteCast(caster);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected static Vector2 Aim(Vector2 origin, Vector2 target, Vector2 facing, out double distance) =>
            Simulation.SafeDirection(origin, target, facing, out distance);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Simulation.Face(caster, Aim(caster.Position, caster.CastTarget.Point, caster.Facing, out _), instant: true);
            caster.CastRemaining -= ZenitsuD.Of(caster)?.TakeCharge(CastTime) ?? 0f;
            if (caster.CastRemaining <= 1e-4f) sim.CompleteCast(caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) =>
            ZenitsuD.Of(caster)?.AddCharge(Math.Clamp(CastTime - caster.CastRemaining, 0f, CastTime));

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float progress = Progress(caster);
            float speed = MinSpeed + (MaxSpeed - MinSpeed) * progress;
            var dash = DashParams.Default(hitRadius);
            int raw = Math.Max(1, maxLevel - (progress >= 1f ? 0 : progress >= 0.5f - 1e-5f ? 1 : 2));
            dash.Level = Simulation.BoostCombatLevel(caster, raw);
            dash.FrontOnly = true;
            dash.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            LaunchDash(sim, caster, target, speed, progress, dash);
        }

        public float Progress(Unit caster) =>
            caster.CastRemaining <= 1e-4f ? 1f : Math.Clamp(1f - caster.CastRemaining / CastTime, 0f, 1f);

        protected abstract void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash);

        public static bool IsFullDash(Unit unit) =>
            unit.Dash is DashState dash && dash.AbilityIndex >= 0
            && unit.Abilities[dash.AbilityIndex].IgnoresLowerLevelClash(unit, dash);

        protected virtual bool ProtectedDash(DashState dash) => dash.Speed >= MaxSpeed;
        internal override bool IgnoresLowerLevelClash(Unit caster, DashState dash) => ProtectedDash(dash);

        internal override bool IsDirectOnlyActive(Unit caster) =>
            caster.Dash is DashState dash && dash.PendingEnd == null && dash.AbilityIndex >= 0 && caster.Abilities[dash.AbilityIndex] == this && ProtectedDash(dash);

        protected virtual float DamageBonus(DashState dash) => 0f;

        protected bool LastHitCanDisplace { get; private set; }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (dash == null || MaxSpeed <= MinSpeed) return 0f;
            float progress = (dash.Speed - MinSpeed) / (MaxSpeed - MinSpeed);
            float multiplier = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * progress + DamageBonus(dash);
            return sim.EstimateHitDamage(caster, target, caster.Agility * multiplier, magical: progress < 1f);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var dash = caster.Dash;
            // Speed is fixed at launch and serialized with the dash, including after a parry.
            float progress = (dash.Speed - MinSpeed) / (MaxSpeed - MinSpeed);
            float multiplier = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * progress + DamageBonus(dash);
            float rawDamage = caster.Agility * multiplier;
            float damage = progress < 1f ? rawDamage * (1f - target.MagicResistance) : rawDamage;
            float hpBefore = target.Health;
            float dealt = progress < 1f
                ? sim.ApplyMagicalDamage(caster, target, rawDamage)
                : sim.ApplyDamage(caster, target, rawDamage);
            if (sim.WasHitCountered(caster, target, dealt))
            {
                LastHitCanDisplace = false;
                return;
            }
            float finalDamage = damage * caster.OutgoingDamageMultiplier;
            bool survives = sim.SurvivedHit(caster, target, hpBefore, finalDamage);
            LastHitCanDisplace = sim.CanDisplaceAfterHit(caster, target, hpBefore, finalDamage);
            sim.ApplyModifier<StunModifier>(target, caster, MinStunDuration + (MaxStunDuration - MinStunDuration) * progress);
            if (survives) ZenitsuD.Of(caster)?.MarkTarget(caster, target, progress * CastTime);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
    }
}
