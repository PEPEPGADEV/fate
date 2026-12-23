using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki Q (<c>tohno_shiki_q</c>): quick crouch-lean windup followed by a linear LVL 2 forward dash
    /// (LVL 3 while Mystic Eyes are open) stopping on the first enemy hit or terrain, ending in a frontal knife
    /// slash that deals Agility-scaled magical damage and knocks struck enemies forward.
    /// </summary>
    public sealed class TohnoShikiQ : Ability
    {
        public const string Name = "tohno_shiki_q";
        public const int CueSlash = 1;
        public const int CueHit = 2;

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 620f;
        public float DashSpeed { get; private set; } = 2400f;
        public float DashHitRadius { get; private set; } = 105f;
        public float DashForwardRadius { get; private set; } = 70f;
        public float CollisionRadius { get; private set; } = 90f;
        public float StrikeRadius { get; private set; } = 185f;
        public float StrikeAngle { get; private set; } = 150f;
        public float DamageMultiplier { get; private set; } = 1.6f;
        public float StunDuration { get; private set; } = 0f;
        public float KnockbackDistance { get; private set; } = 140f;
        public float KnockbackDuration { get; private set; } = 0.18f;
        public float PostAttackLock { get; private set; } = 0.16f;

        public static TohnoShikiQ Of(Unit unit) => unit?.FindAbility<TohnoShikiQ>();

        public static TohnoShikiQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new TohnoShikiQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.16f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 10.0f)),
                DashDistance = Math.Max(50f, Kv1.Float(values, "dash_distance", 620f)),
                DashSpeed = Math.Max(200f, Kv1.Float(values, "dash_speed", 2400f)),
                DashHitRadius = Math.Max(20f, Kv1.Float(values, "dash_hit_radius", 105f)),
                DashForwardRadius = Kv1.Float(values, "dash_hit_forward_radius", 70f),
                CollisionRadius = Math.Max(20f, Kv1.Float(values, "collision_radius", 90f)),
                StrikeRadius = Math.Max(50f, Kv1.Float(values, "strike_radius", 185f)),
                StrikeAngle = Math.Clamp(Kv1.Float(values, "strike_angle", 150f), 30f, 360f),
                DamageMultiplier = Math.Max(0f, Kv1.Float(values, "damage_multiplier", 1.6f)),
                StunDuration = Math.Max(0f, Kv1.Float(values, "stun_duration", 0f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(values, "knockback_distance", 140f)),
                KnockbackDuration = Math.Max(0f, Kv1.Float(values, "knockback_duration", 0.18f)),
                PostAttackLock = Math.Max(0f, Kv1.Float(values, "post_attack_lock", 0.16f)),
            };
        }

        public int RawCombatLevel(Unit caster) =>
            TohnoShikiD.HasTrueTohnoPowers(caster) && TohnoShikiCombo.IsActive(caster) ? CombatLevel + 1 : CombatLevel;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, RawCombatLevel(caster));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsTrueTohno(caster) ? null : caster?.FindAbility<NanayaQ>();

        public float RawDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageMultiplier;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            int level = Simulation.BoostCombatLevel(caster, RawCombatLevel(caster), out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + Simulation.TickDt : 0.30f,
                HitRadius = DashHitRadius,
                ForwardRadius = DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawDamage(caster), magical: true);

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, fromPos, toPos);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            ApplyStrikeHit(sim, caster, target, Simulation.SafeForward(caster));
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!(reason == DashEnd.Completed || reason == DashEnd.Hit) || !caster.IsAlive || caster.IsStunned)
                return;

            if (reason == DashEnd.Hit && dash != null)
                TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, dash.From, caster.Position);

            var forward = Simulation.SafeForward(caster);
            float minDot = MathF.Cos(StrikeAngle * MathF.PI / 360f);
            float raw = RawDamage(caster);
            int attackLvl = Simulation.BoostCombatLevel(caster, RawCombatLevel(caster), out int clampDelta);
            bool bothTeams = dash != null && dash.Parried;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (dash != null && (dash.hitIds.Contains(u.Id) || u.Id == dash.IgnoreId))
                    continue;
                if (bothTeams
                    ? (u == caster || !u.IsTargetable || u.IsProtected || sim.IsDirectOnlyFrom(u, caster.Team) || u.IsComboProtected)
                    : !sim.CanHitEnemy(caster, u, isDirect: false))
                    continue;

                var seen = sim.SeenPosition(caster, u);
                var delta = seen - caster.Position;
                float dist = delta.Length();
                if (dist > StrikeRadius + u.ExtraHullRadius) continue;
                if (dist > 1e-4f && Vector2.Dot(forward, delta) < dist * minDot - 1e-6f) continue;

                var def = sim.ResolveDefense(u, attackLvl, forward, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, u, raw, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                ApplyStrikeHit(sim, caster, u, forward);
            }

            if (caster.IsAlive && !caster.IsStunned)
                TohnoShikiD.NotifyFakeGankConeHit(sim, caster, caster.Position, forward, StrikeRadius, StrikeAngle);

            if (PostAttackLock > 0f)
                caster.LockRemaining = Math.Max(caster.LockRemaining, PostAttackLock);

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueSlash);
        }

        void ApplyStrikeHit(Simulation sim, Unit caster, Unit target, Vector2 forward)
        {
            float raw = RawDamage(caster);
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CueHit);
            bool countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!countered)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
            if (!target.IsAlive || countered) return;
            if (StunDuration > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
            if (target.IsAlive && KnockbackDistance > 0f && KnockbackDuration > 0f)
                sim.ApplyKnockback(target, caster, forward, KnockbackDistance, KnockbackDuration);
        }
    }
}
