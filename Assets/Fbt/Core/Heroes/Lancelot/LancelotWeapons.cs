using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>A button of the weapon in hand: usable once, spent when its cast completes and not when it is interrupted.</summary>
    public abstract class LancelotWeaponAbility : Ability
    {
        public abstract LancelotButton Button { get; }
        public int CombatLevel { get; private set; }
        public float DamageMultiplier { get; private set; }

        protected void LoadBase(string name)
        {
            CastTime = LancelotCommon.Value(name, "custom_cast_time");
            Cooldown = LancelotCommon.Value(name, "custom_cooldown");
            CombatLevel = LancelotCommon.Level(name);
            DamageMultiplier = Kv1.Float(Kv1.Block(HeroData.Ability(name), "AbilityValues"), "strength_mult", 0f);
        }

        /// <summary>The move goes on after its cast without a dash; the weapon waits for its end.</summary>
        internal virtual bool IsRunning => false;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;

        public override bool IsExhausted(Simulation sim, Unit caster) => LancelotD.Of(caster) is LancelotD d && d.IsUsedUp(Button) && !(Button == LancelotButton.Hit && d.RepeatUsesLeft > 0);

        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotD.Of(caster)?.CanUse(Button) ?? false;

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            LancelotCommon.FaceAim(caster, caster.CastTarget.Point);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false) { }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            base.ApplyCompleteCooldown(sim, caster);
            LancelotD.Of(caster)?.Spend(Button);
        }

        /// <summary>Hits every enemy in a frontal arc and pushes the ones that can be moved.</summary>
        protected void StrikeArc(Simulation sim, Unit caster, Vector2 dir, float reach, float angle, float knockback, float knockbackDuration, float multiplier = -1f, float height = 0f)
        {
            LancelotCommon.StrikeArc(sim, caster, this, CombatLevel, dir, reach, angle, multiplier < 0f ? DamageMultiplier : multiplier, knockback, knockbackDuration, height);
        }
    }

    /// <summary>Club Q: a step towards the cursor and a sweep. The prop decides its reach, arc, damage, push and speed.</summary>
    public sealed class LancelotClubSweep : LancelotWeaponAbility
    {
        public const string Name = "lancelot_club_sweep";
        public override LancelotButton Button => LancelotButton.Hit;
        public float KnockbackDuration { get; private set; }
        public float StepDistance { get; private set; }
        /// <summary>The step takes the last seconds of the cast.</summary>
        public float StepTime { get; private set; }

        public static LancelotClubSweep FromData()
        {
            var a = new LancelotClubSweep
            {
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                StepDistance = LancelotCommon.Value(Name, "step_distance"),
                StepTime = LancelotCommon.Value(Name, "step_time"),
            };
            a.LoadBase(Name);
            return a;
        }

        public static LancelotPropStats StatsFor(Unit caster) => LancelotD.Of(caster)?.ClubStats;
        public override float RangeHintFor(Unit caster) => StepDistance + (StatsFor(caster)?.Reach ?? 0f);
        public override float ConeAngleHintFor(Unit caster) => StatsFor(caster)?.Angle ?? 0f;
        public override float CastTimeFor(Unit caster) => StatsFor(caster)?.SwingTime ?? CastTime;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster.Casting != this || caster.CastRemaining > StepTime || caster.Knockback != null || Simulation.IsEffectivelyStunned(caster)) return;
            var d = LancelotD.Of(caster);
            if (d == null || d.SweepStepped >= StepDistance) return;
            float step = MathF.Min(StepDistance - d.SweepStepped, StepDistance * dt / StepTime);
            d.SweepStepped += step;
            MeleeStep.Forward(sim, caster, Simulation.SafeForward(caster), step, attackLevel: CombatLevel);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // The step may have carried him past the cursor: the blow goes where he faces, not back at the point.
            var dir = Simulation.SafeForward(caster);
            EmitCue(sim, caster, LancelotCues.Start);
            var prop = StatsFor(caster);
            StrikeArc(sim, caster, dir, prop.Reach, prop.Angle, prop.Knockback, KnockbackDuration, prop.DamageMultiplier);
        }
    }

    /// <summary>Club E: a pole vault over walls. He lands short of the point, so that the head of the prop comes down on it.</summary>
    public sealed class LancelotClubVault : LancelotWeaponAbility, ILancelotMove
    {
        public const string Name = "lancelot_club_vault";
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }

        public static LancelotClubVault FromData()
        {
            var a = new LancelotClubVault
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        public override float RangeHintFor(Unit caster) => Distance + SlamReachFor(caster);
        public static float SlamReachFor(Unit caster) => LancelotD.Of(caster)?.ClubStats.SlamReach ?? 0f;
        /// <summary>How far he flies himself.</summary>
        public float FlightFor(Unit caster, Vector2 point) => Math.Clamp(Vector2.Distance(caster.Position, point) - SlamReachFor(caster), MinDistance, Distance);
        public static float SlamRadiusFor(Unit caster) => LancelotD.Of(caster)?.ClubStats.SlamRadius ?? 0f;
        public override float AreaHintFor(Unit caster) => SlamRadiusFor(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float distance = FlightFor(caster, target.Point);
            var dash = LancelotCommon.Dash(caster, CombatLevel, SlamRadiusFor(caster) * 0.4f, distance, Speed);
            dash.NoUnitHits = true;
            dash.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * distance, Speed, dash);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!caster.IsAlive || (reason != DashEnd.Completed && reason != DashEnd.Duration)) return;
            var head = caster.Position + Simulation.SafeForward(caster) * SlamReachFor(caster);
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, head, out var wall)) head = wall;
            EmitCue(sim, caster, LancelotCues.Land, head);
            LancelotCommon.StrikeCircle(sim, caster, this, CombatLevel, head, SlamRadiusFor(caster), DamageMultiplier);
        }
    }
}
