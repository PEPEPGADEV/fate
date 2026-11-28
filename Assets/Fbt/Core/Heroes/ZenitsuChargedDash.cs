// Created by ChatGPT/Codex.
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
        // Created by ChatGPT/Codex.
        public float MinStunDuration { get; }
        readonly float hitRadius;
        readonly int maxLevel;

        protected ZenitsuChargedDash(string name)
        {
            var data = HeroData.Ability(name);
            var values = Kv1.Block(data, "AbilityValues");
            CastTime = Kv1.Float(values, "custom_cast_time");
            Cooldown = Kv1.Float(values, "custom_cooldown");
            // Created by ChatGPT/Codex: T's baseline is its distant final dash, named separately in KV.
            bool dance = name == "zenitsu_t";
            Distance = Kv1.Float(values, dance ? "final_dash_range" : "dash_distance");
            MinSpeed = Kv1.Float(values, dance ? "min_final_dash_speed" : "min_dash_speed");
            MaxSpeed = Kv1.Float(values, dance ? "final_dash_speed" : "max_dash_speed");
            // Created by ChatGPT/Codex: E names its dash damage separately from landing damage.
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

        protected static Vector2 Aim(Vector2 origin, Vector2 target, Vector2 facing, out double distance)
        {
            // Use double for a finite network point even when its squared length would overflow.
            double x = (double)target.X - origin.X, y = (double)target.Y - origin.Y;
            distance = Math.Sqrt(x * x + y * y);
            return distance >= 0.001 ? new Vector2((float)(x / distance), (float)(y / distance)) : facing;
        }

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
            LaunchDash(sim, caster, target, speed, progress, dash);
        }

        public float Progress(Unit caster) =>
            caster.CastRemaining <= 1e-4f ? 1f : Math.Clamp(1f - caster.CastRemaining / CastTime, 0f, 1f);

        protected abstract void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash);

        public static bool IsFullDash(Unit unit) =>
            unit.Dash is DashState dash && dash.AbilityIndex >= 0
            && (unit.Abilities[dash.AbilityIndex] is ZenitsuChargedDash ability && ability.ProtectedDash(dash)
                // Created by ChatGPT/Codex: combo Q retains the full dash's LVL clash floor.
                || unit.Abilities[dash.AbilityIndex] is ZenitsuComboDash);

        // Created by ChatGPT/Codex: R's protection starts at half charge and also covers its fixed-speed circle.
        protected virtual bool ProtectedDash(DashState dash) => dash.Speed >= MaxSpeed;

        internal override bool IsDirectOnlyActive(Unit caster) =>
            caster.Dash is DashState dash && dash.AbilityIndex >= 0 && caster.Abilities[dash.AbilityIndex] == this && ProtectedDash(dash);

        protected virtual float DamageBonus(DashState dash) => 0f;

        protected bool LastHitSurvived { get; private set; }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var dash = caster.Dash;
            // Speed is fixed at launch and serialized with the dash, including after a parry.
            float progress = (dash.Speed - MinSpeed) / (MaxSpeed - MinSpeed);
            float multiplier = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * progress + DamageBonus(dash);
            float rawDamage = caster.Agility * multiplier;
            float damage = progress < 1f ? rawDamage * (1f - target.MagicResistance) : rawDamage;
            bool survives = target.Health > damage * caster.OutgoingDamageMultiplier;
            if (progress < 1f) sim.ApplyMagicalDamage(caster, target, rawDamage);
            else sim.ApplyDamage(caster, target, rawDamage);
            LastHitSurvived = sim.IsAuthority ? target.IsAlive : survives;
            // Created by ChatGPT/Codex.
            sim.ApplyModifier<StunModifier>(target, caster, MinStunDuration + (MaxStunDuration - MinStunDuration) * progress);
            if (survives) ZenitsuD.Of(caster)?.MarkTarget(target, progress * CastTime);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
    }
}
