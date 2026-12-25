using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Signature moves that leave the hand: Vespa's harpoon, Hei's dagger on a wire, Billy's revolver.

    /// <summary>From Vespa: a harpoon that stays in an enemy or in the ground; the second press flies him to it.</summary>
    public sealed class LancelotHarpoon : LancelotRecast
    {
        public const string Name = "lancelot_technique_harpoon";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        public float FlySpeed { get; private set; }
        public float FlyMinDistance { get; private set; }
        public float FlyMaxDistance { get; private set; }
        public float FlyHitRadius { get; private set; }
        public float FlyMultiplier { get; private set; }

        /// <summary>Thrown and not stuck yet.</summary>
        public bool IsFlying { get; private set; }
        /// <summary>Where it is stuck, and in whom (-1: in the ground).</summary>
        public Vector2 StuckPoint { get; private set; }
        public int StuckUnitId { get; private set; } = -1;
        public bool IsStuck => WindowRemaining > 0f;

        public static LancelotHarpoon FromData()
        {
            var a = new LancelotHarpoon
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Radius = LancelotCommon.Value(Name, "radius"),
                FlySpeed = LancelotCommon.Value(Name, "fly_speed"),
                FlyMinDistance = LancelotCommon.Value(Name, "fly_min_distance"),
                FlyMaxDistance = LancelotCommon.Value(Name, "fly_max_distance"),
                FlyHitRadius = LancelotCommon.Value(Name, "fly_hit_radius"),
                FlyMultiplier = LancelotCommon.Value(Name, "fly_strength_mult"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;
        internal override bool IsRunning => IsFlying || base.IsRunning;
        protected override bool CanPressAgain(Unit caster) => !caster.IsRooted;

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            StuckUnitId = -1;
            IsFlying = true;
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster));
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, dir, Speed, Distance, Distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out _)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (!projectile.Parried && target.IsAlive && target.Kind != UnitKind.Ward) StuckUnitId = target.Id;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (!IsFlying) return;
            IsFlying = false;
            if (!source.IsAlive || projectile.Parried || reason == ProjectileEnd.SourceLost)
            {
                StuckUnitId = -1;
                return;
            }
            StuckPoint = projectile.Position;
            Follow(sim, source);
            OpenWindow();
            if (StuckUnitId < 0) EmitCue(sim, source, LancelotCues.Land, StuckPoint);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (IsStuck) Follow(sim, caster);
            base.StepAbility(sim, caster, dt, cdDt);
        }

        // An enemy he does not see keeps the harpoon where it was seen last.
        void Follow(Simulation sim, Unit caster)
        {
            if (StuckUnitId < 0) return;
            var holder = sim.GetUnit(StuckUnitId);
            if (holder == null || !holder.IsAlive) StuckUnitId = -1;
            else if (sim.IsVisibleTo(holder, caster)) StuckPoint = sim.SeenPosition(caster, holder);
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            CloseWindow();
            if (!CanPressAgain(caster)) return;
            var dir = Simulation.SafeDirection(caster.Position, StuckPoint, caster.Facing, out _);
            float distance = Vector2.Distance(caster.Position, StuckPoint) - (StuckUnitId >= 0 ? Simulation.HullRadius * 2f : 0f);
            distance = Math.Clamp(distance, FlyMinDistance, FlyMaxDistance);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, LancelotCues.Second, StuckPoint);
            sim.StartDash(caster, this, caster.Position + dir * distance, FlySpeed, LancelotCommon.Dash(caster, CombatLevel, FlyHitRadius, distance, FlySpeed));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * FlyMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, FlyMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }

        protected override void OnWindowOver(Simulation sim, Unit caster) => EmitCue(sim, caster, LancelotCues.Faded, StuckPoint);

        internal override bool HasSnapshotState => IsFlying || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(IsFlying);
            w.Write(StuckUnitId);
            WritePoint(w, StuckPoint);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            IsFlying = r.ReadBoolean();
            StuckUnitId = r.ReadInt32();
            if (StuckUnitId < -1) throw new InvalidDataException("Bad LancelotHarpoon holder.");
            StuckPoint = ReadPoint(r);
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            IsFlying = false;
            StuckUnitId = -1;
            StuckPoint = default;
        }
    }

    /// <summary>From Hei: a dagger on a wire holds the first enemy on a taut leash; the second press yanks them to him.</summary>
    public sealed class LancelotWire : LancelotTwoPress
    {
        public const string Name = "lancelot_technique_wire";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        public float HoldDuration { get; private set; }
        public float MinLeash { get; private set; }
        public float BreakDistance { get; private set; }
        public float PullMultiplier { get; private set; }
        public float PullSpeed { get; private set; }
        public float PullStopDistance { get; private set; }

        public static LancelotWire FromData()
        {
            var a = new LancelotWire
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Radius = LancelotCommon.Value(Name, "radius"),
                HoldDuration = LancelotCommon.Value(Name, "hold_duration"),
                MinLeash = LancelotCommon.Value(Name, "min_leash"),
                BreakDistance = LancelotCommon.Value(Name, "break_distance"),
                PullMultiplier = LancelotCommon.Value(Name, "pull_strength_mult"),
                PullSpeed = LancelotCommon.Value(Name, "pull_speed"),
                PullStopDistance = LancelotCommon.Value(Name, "pull_stop_distance"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public static LancelotWireModifier HoldOf(Unit caster) => LancelotCommon.MarkOf<LancelotWireModifier>(caster);

        public override float RangeHint => Distance;
        public override bool AwaitsSecondPress(Unit caster) => HoldOf(caster) != null;
        protected override float WindowLeft(Unit caster) => HoldOf(caster)?.Remaining ?? 0f;
        protected override float WindowLength => HoldDuration;

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster), dieWithSource: true);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, dir, Speed, Distance, Distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out _)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (projectile.Parried || !source.IsAlive || !target.IsAlive || target.Kind == UnitKind.Ward) return;
            var hold = sim.ApplyModifier<LancelotWireModifier>(target, source, HoldDuration);
            if (hold != null) hold.LastPosition = target.Position;
        }

        /// <summary>The held enemy may come closer or walk around him, but never gets further than they already are.</summary>
        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority) return;
            var hold = HoldOf(caster);
            if (hold == null) return;
            if (!KeepOnLeash(sim, caster, hold.Parent, EffectiveCombatLevel(caster), ref hold.LastPosition, MinLeash, BreakDistance))
                hold.Parent.modifiers.Remove(hold);
        }

        /// <summary>One step of a leash; false when it has to let go.</summary>
        internal static bool KeepOnLeash(Simulation sim, Unit caster, Unit victim, int level, ref Vector2 last, float minLeash, float breakDistance)
        {
            float distance = Vector2.Distance(caster.Position, victim.Position);
            if (!caster.IsAlive || !victim.IsAlive || !caster.IsSkillOpponent(victim) || distance > breakDistance) return false;
            // Lancelot walking away does not drag them: the wire is paid out from where they stood.
            float leash = MathF.Max(minLeash, Vector2.Distance(caster.Position, last));
            if (distance > leash + 0.5f && Simulation.CanGrabEnemy(sim, caster, victim, level, maintainingLeash: true))
                Hold(sim, caster, victim, last, leash);
            last = victim.Position;
            return true;
        }

        static void Hold(Simulation sim, Unit caster, Unit victim, Vector2 last, float leash)
        {
            var away = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            var spot = caster.Position + away * leash;
            if (sim.Nav != null && sim.Nav.IsLoaded
                && (!sim.Nav.TraceSegment(last, spot, out _) || !sim.Nav.IsWalkablePoint(spot.X, spot.Y)))
                spot = last;
            victim.Position = spot;
            if (victim.Dash is DashState dash && Vector2.Dot(dash.Destination - spot, away) > 0f)
                sim.EndDash(victim, DashEnd.Interrupted);
            if (victim.Knockback is KnockbackState push && Vector2.Dot(push.End - push.Start, away) > 0f)
                victim.Knockback = null;
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            var hold = HoldOf(caster);
            var victim = hold.Parent;
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, LancelotCues.Second, victim.Position);
            if (!sim.IsAuthority) return;
            victim.modifiers.Remove(hold);
            if (!LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, dir, PullMultiplier, out bool canDisplace)) return;
            float pull = Vector2.Distance(caster.Position, victim.Position) - PullStopDistance;
            if (canDisplace && pull > 1f && Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster)))
                sim.ApplyKnockback(victim, caster, -dir, pull, pull / PullSpeed, source: this);
        }
    }

    /// <summary>From Billy: the bullet flies through everyone to the point and ricochets from there into the nearest enemy.</summary>
    public sealed class LancelotRicochet : LancelotTechnique
    {
        public const string Name = "lancelot_technique_ricochet";
        public const byte RicochetVariant = 1;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        public float RicochetRange { get; private set; }
        public float RicochetSpeed { get; private set; }
        public float RicochetMultiplier { get; private set; }
        /// <summary>An enemy the bullet went through is hit again only from this far.</summary>
        public float RepeatDistance { get; private set; }

        public static LancelotRicochet FromData()
        {
            var a = new LancelotRicochet
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Radius = LancelotCommon.Value(Name, "radius"),
                RicochetRange = LancelotCommon.Value(Name, "ricochet_range"),
                RicochetSpeed = LancelotCommon.Value(Name, "ricochet_speed"),
                RicochetMultiplier = LancelotCommon.Value(Name, "ricochet_strength_mult"),
                RepeatDistance = LancelotCommon.Value(Name, "repeat_distance"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Distance;
        public override float AreaHintFor(Unit caster) => RicochetRange;

        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
        {
            var dir = Simulation.SafeDirection(caster.Position, point, caster.Facing, out _);
            return caster.Position + dir * Math.Clamp(Vector2.Distance(caster.Position, point), MinDistance, Distance);
        }

        float MultiplierOf(Projectile projectile) => projectile.Variant == RicochetVariant ? RicochetMultiplier : DamageMultiplier;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotCommon.FaceAim(caster, target.Point);
            var end = ClampAreaCenter(sim, caster, target.Point);
            float distance = Vector2.Distance(caster.Position, end);
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster), destroyOnHit: false);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, end - caster.Position, Speed, distance, distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, MultiplierOf(projectile));

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (LancelotCommon.ProjectileDamage(sim, source, projectile, target, MultiplierOf(projectile), out _))
                EmitCue(sim, source, LancelotCues.Hit, target.Position);
        }

        // A wall ends the flight like a shield does: this tells them apart.
        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            projectile.Ricocheted = true;
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile.Variant == RicochetVariant || projectile.Parried || !source.IsAlive) return;
            if (reason != ProjectileEnd.Distance && reason != ProjectileEnd.Duration && !projectile.Ricocheted) return;
            var from = projectile.Position;
            EmitCue(sim, source, LancelotCues.Second, from);
            var next = NextTarget(sim, source, projectile, from);
            if (next == null) return;
            var shot = sim.LaunchTrackingProjectile(source, this, next, RicochetSpeed, RicochetRange * 3f / RicochetSpeed,
                ProjectileParams.Tracking(next.Id, Radius, EffectiveCombatLevel(source)), origin: from);
            if (shot != null) shot.Variant = RicochetVariant;
        }

        Unit NextTarget(Simulation sim, Unit source, Projectile projectile, Vector2 from)
        {
            Unit nearest = null;
            float best = RicochetRange * RicochetRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Kind == UnitKind.Ward || !sim.CanHitEnemy(source, enemy, isDirect: true) || !sim.IsVisibleTo(enemy, source)) continue;
                var seen = sim.SeenPosition(source, enemy);
                float distance = Vector2.DistanceSquared(from, seen);
                if (distance > best || (projectile.hitTimes.ContainsKey(enemy.Id) && distance < RepeatDistance * RepeatDistance)) continue;
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, seen, out _)) continue;
                best = distance;
                nearest = enemy;
            }
            return nearest;
        }
    }
}