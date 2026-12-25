using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Every E of the kit, so that one E locks the others (<see cref="LancelotD.LockMoves"/>).</summary>
    interface ILancelotMove { }

    /// <summary>
    /// Lancelot Q with bare hands: the back cables shoot out, bring the first enemy to him, and he slams them into the ground.
    /// </summary>
    public sealed class LancelotQ : Ability
    {
        public const string Name = "lancelot_grab";

        public int CombatLevel { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        /// <summary>Damage of the cables, then of the slam.</summary>
        public float DamageMultiplier { get; private set; }
        public float SlamMultiplier { get; private set; }
        public float SlamRadius { get; private set; }
        /// <summary>Added to the way at <see cref="PullSpeed"/>: together they are the arc that ends with the slam.</summary>
        public float SlamDelay { get; private set; }
        public float SlamReach { get; private set; }
        public float PullSpeed { get; private set; }
        public float PullStopDistance { get; private set; }
        /// <summary>Height of the arc in which the enemy is brought to him.</summary>
        public float LiftHeight { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }

        /// <summary>The enemy on the cables, or -1, and the time left until the slam.</summary>
        public int VictimId { get; private set; } = -1;
        public float SlamRemaining { get; private set; }

        /// <summary>«Швырнуть добычу»: the enemy goes to <see cref="ThrowPoint"/> instead of his feet.</summary>
        public bool IsThrowing { get; private set; }
        public Vector2 ThrowPoint { get; private set; }
        const byte PreyVariant = 1;

        public LancelotClubSweep Sweep { get; internal set; }
        public LancelotBurst Burst { get; internal set; }
        public LancelotPierceShot PierceShot { get; internal set; }
        /// <summary>Stolen moves; the last one is the fallback for heroes without their own.</summary>
        public LancelotTechnique[] Techniques { get; internal set; } = Array.Empty<LancelotTechnique>();

        public static LancelotQ Of(Unit unit) => unit?.FindAbility<LancelotQ>();

        public static LancelotQ FromData() => new LancelotQ
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            CombatLevel = LancelotCommon.Level(Name),
            Distance = LancelotCommon.Value(Name, "distance"),
            Speed = LancelotCommon.Value(Name, "speed"),
            Radius = LancelotCommon.Value(Name, "radius"),
            DamageMultiplier = LancelotCommon.Value(Name, "strength_mult"),
            SlamMultiplier = LancelotCommon.Value(Name, "slam_strength_mult"),
            SlamRadius = LancelotCommon.Value(Name, "slam_radius"),
            SlamDelay = LancelotCommon.Value(Name, "slam_delay"),
            SlamReach = LancelotCommon.Value(Name, "slam_reach"),
            PullSpeed = LancelotCommon.Value(Name, "pull_speed"),
            PullStopDistance = LancelotCommon.Value(Name, "pull_stop_distance"),
            LiftHeight = LancelotCommon.Value(Name, "lift_height"),
            Knockback = LancelotCommon.Value(Name, "knockback"),
            KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
        };

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public float DistanceFor(Unit caster) => Distance + LancelotTalents.Bonus(caster, LancelotTalents.LongCables, LancelotTalents.LongCablesGrab);
        public override float EffectiveCooldown(Unit caster) => base.EffectiveCooldown(caster)
            - LancelotTalents.Bonus(caster, LancelotTalents.BeastGrip, LancelotTalents.BeastGripCooldown) * (caster?.CooldownMultiplier ?? 1f);
        public override float RangeHint => Distance;
        public override float RangeHintFor(Unit caster) => DistanceFor(caster);
        public override bool AimOnHudClick => true;
        public bool IsHolding => VictimId >= 0;
        // A thrown enemy flies without him.
        internal override bool BlocksActions(Unit caster) => IsHolding && !IsThrowing;

        public LancelotTechnique TechniqueFor(string loadout)
        {
            for (int i = 0; i < Techniques.Length; i++)
                if (Techniques[i].SourceHero != null && Techniques[i].SourceHero == loadout) return Techniques[i];
            return Techniques.Length > 0 ? Techniques[Techniques.Length - 1] : null;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            var d = LancelotD.Of(caster);
            // A move that waits for its second press keeps Q, whatever is in his hands by now.
            if (caster != null)
                for (int i = 0; i < Techniques.Length; i++)
                    if (Techniques[i] is LancelotTwoPress move && move.AwaitsSecondPress(caster)) return move;
            return d?.Weapon switch
            {
                LancelotWeapon.Club => Sweep,
                LancelotWeapon.Trophy => TechniqueFor(d.TrophyLoadout),
                LancelotWeapon.Automatic => Burst,
                LancelotWeapon.Rifle => PierceShot,
                _ => this,
            };
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            LancelotCommon.FaceAim(caster, caster.CastTarget.Point);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            float distance = DistanceFor(caster);
            if (LancelotE.Of(caster)?.TakePrey(sim, caster, distance) is Unit prey)
            {
                // One press: the cables find the beaten enemy themselves, the cursor says where to.
                ThrowPoint = target.Point;
                var cables = sim.LaunchTrackingProjectile(caster, this, prey, Speed, distance * 2f / Speed,
                    ProjectileParams.Tracking(prey.Id, Radius, EffectiveCombatLevel(caster), dieWithSource: true));
                if (cables != null) cables.Variant = PreyVariant;
                return;
            }
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster), dieWithSource: true);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, dir, Speed, distance, distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            // Read before the hit: a clashing dash keeps its owner out of the pull.
            bool canGrab = !projectile.Parried && target.Kind != UnitKind.Ward && Simulation.CanGrabEnemy(sim, source, target, EffectiveCombatLevel(source));
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (!canGrab || !canDisplace || !source.IsAlive || !target.IsAlive || Simulation.IsEffectivelyStunned(source)) return;
            if (projectile.Variant == PreyVariant)
            {
                Throw(sim, source, target);
                return;
            }

            float pull = MathF.Max(0f, Vector2.Distance(source.Position, target.Position) - PullStopDistance);
            float time = pull / PullSpeed + SlamDelay;
            if (sim.ApplyModifier<StunModifier>(target, source, time + 0.05f) == null) return;
            var toHim = Simulation.SafeDirection(target.Position, source.Position, -Simulation.SafeForward(source), out _);
            sim.ApplyKnockback(target, source, toHim, MathF.Max(1f, pull), time, LiftHeight, source: this);
            VictimId = target.Id;
            SlamRemaining = time;
            IsThrowing = false;
            source.MoveTarget = null;
            Simulation.Face(source, -toHim, instant: true);
            EmitCue(sim, source, LancelotCues.Second, target.Position);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile.Variant == PreyVariant && !IsThrowing) ThrowPoint = default;
        }

        void Throw(Simulation sim, Unit caster, Unit target)
        {
            float time = LancelotTalents.PreyThrowTime;
            if (sim.ApplyModifier<StunModifier>(target, caster, time + 0.05f) == null) return;
            var dir = Simulation.SafeDirection(target.Position, ThrowPoint, Simulation.SafeForward(caster), out _);
            float distance = Math.Clamp(Vector2.Distance(target.Position, ThrowPoint), 1f, LancelotTalents.PreyThrowDistance);
            VictimId = target.Id;
            SlamRemaining = time;
            IsThrowing = true;
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, LancelotCues.Thrown, target.Position + dir * distance);
            sim.ApplyKnockback(target, caster, dir, distance, time, LancelotTalents.PreyThrowHeight, source: this);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!IsThrowing || target.Id != VictimId) return;
            // He comes down where the wall stopped him, in the next step.
            SlamRemaining = 0f;
            if (!sim.CanHitEnemy(caster, target)) return;
            EmitCue(sim, caster, LancelotCues.WallHit, target.Position);
            LancelotCommon.Damage(sim, caster, target, LancelotTalents.PreyWallMultiplier, out _, this);
            if (target.IsAlive) sim.ApplyModifier<StunModifier>(target, caster, LancelotTalents.PreyWallStun);
        }

        void StepThrow(Simulation sim, Unit caster, Unit victim, float dt)
        {
            SlamRemaining = MathF.Max(0f, SlamRemaining - dt);
            if (SlamRemaining > 1e-4f) return;
            var spot = victim.Position;
            ResetSnapshotState();
            EmitCue(sim, caster, LancelotCues.Land, spot);
            LancelotCommon.StrikeCircle(sim, caster, this, CombatLevel, spot, SlamRadius, SlamMultiplier);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsHolding) return;
            var victim = sim.GetUnit(VictimId);
            if (IsThrowing && caster.IsAlive && victim != null)
            {
                StepThrow(sim, caster, victim, dt);
                return;
            }
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || victim == null || !victim.IsAlive)
            {
                ResetSnapshotState();
                return;
            }
            caster.MoveTarget = null;
            SlamRemaining = MathF.Max(0f, SlamRemaining - dt);
            if (SlamRemaining > 1e-4f) return;
            ResetSnapshotState();
            // Something else carried them away: he slams nothing.
            if (Vector2.DistanceSquared(caster.Position, victim.Position) > SlamReach * SlamReach) return;
            var spot = victim.Position;
            var dir = Simulation.SafeDirection(caster.Position, spot, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, LancelotCues.Land, spot);
            LancelotCommon.StrikeCircle(sim, caster, this, CombatLevel, spot, SlamRadius, SlamMultiplier, Knockback, KnockbackDuration, push: dir);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ResetSnapshotState();

        // Another motion took the enemy off the cables, his own bare E among them: there is nobody to slam.
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (IsHolding && !IsThrowing && source != this && displaced != null && displaced.Id == VictimId) ResetSnapshotState();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => IsHolding || ThrowPoint != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(VictimId);
            w.Write(SlamRemaining);
            w.Write(IsThrowing);
            w.Write(ThrowPoint.X);
            w.Write(ThrowPoint.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int victim = r.ReadInt32();
            float left = r.ReadSingle();
            bool throwing = r.ReadBoolean();
            var point = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (victim < -1 || !(left >= 0f && left <= 5f) || !Simulation.IsFinite(point)) throw new InvalidDataException("Bad LancelotQ hold.");
            VictimId = victim;
            SlamRemaining = left;
            IsThrowing = throwing;
            ThrowPoint = point;
        }

        internal override void ResetSnapshotState()
        {
            VictimId = -1;
            SlamRemaining = 0f;
            IsThrowing = false;
            ThrowPoint = default;
        }
    }

    /// <summary>
    /// Lancelot E with bare hands: a lunge on all fours towards the cursor, always its whole length. The first enemy on the way is knocked down, dragged further and beaten into the ground.
    /// </summary>
    public sealed class LancelotE : Ability, ILancelotMove
    {
        public const string Name = "lancelot_lunge";

        public int CombatLevel { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        /// <summary>Damage of the touch, then of the blow into the ground. Whoever cannot be dragged takes both at the touch.</summary>
        public float DamageMultiplier { get; private set; }
        public float SlamMultiplier { get; private set; }
        public float DragDistance { get; private set; }
        public float DragDuration { get; private set; }
        public float StunDuration { get; private set; }

        // The stun of the drag outlives it only by this much, so that a broken grab lets go at once.
        const float StunSlack = 0.06f, CarryOffset = Simulation.HullRadius * 3f, LeashBreak = 300f;

        /// <summary>The enemy under him, or -1.</summary>
        public int VictimId { get; private set; } = -1;
        public bool IsDragging => VictimId >= 0;
        float elapsed;
        Vector2 direction = Vector2.UnitX;

        /// <summary>«Швырнуть добычу»: whom he has just beaten into the ground, or -1.</summary>
        public int PreyId { get; private set; } = -1;
        public float PreyRemaining { get; private set; }
        /// <summary>«Сорвался с цепи»: seconds of the long lunge.</summary>
        public float LooseRemaining { get; private set; }

        public LancelotClubVault Vault { get; internal set; }
        public LancelotSlideFire SlideFire { get; internal set; }
        public LancelotRecoil Recoil { get; internal set; }
        /// <summary>One move per kind of stolen weapon.</summary>
        public LancelotWeaponAbility[] Moves { get; internal set; } = Array.Empty<LancelotWeaponAbility>();

        public static LancelotE Of(Unit unit) => unit?.FindAbility<LancelotE>();

        public static LancelotE FromData() => new LancelotE
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            CombatLevel = LancelotCommon.Level(Name),
            Distance = LancelotCommon.Value(Name, "distance"),
            Speed = LancelotCommon.Value(Name, "speed"),
            HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            DamageMultiplier = LancelotCommon.Value(Name, "strength_mult"),
            SlamMultiplier = LancelotCommon.Value(Name, "slam_strength_mult"),
            DragDistance = LancelotCommon.Value(Name, "drag_distance"),
            DragDuration = LancelotCommon.Value(Name, "drag_duration"),
            StunDuration = LancelotCommon.Value(Name, "stun_duration"),
        };

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public float DistanceFor(Unit caster) => LooseRemaining > 0f ? LancelotTalents.UnchainedDistance : Distance;
        public float StunDurationFor(Unit caster) => StunDuration + LancelotTalents.Bonus(caster, LancelotTalents.BeastGrip, LancelotTalents.BeastGripStun);
        public override float RangeHint => Distance;
        public override float RangeHintFor(Unit caster) => DistanceFor(caster);
        public override bool AimOnHudClick => true;

        public LancelotWeaponAbility MoveFor(LancelotTrophyKind kind)
        {
            for (int i = 0; i < Moves.Length; i++)
                if (Moves[i] is ILancelotTrophyMove move && move.Kind == kind) return Moves[i];
            return null;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (caster != null)
                for (int i = 0; i < Moves.Length; i++)
                    if (Moves[i] is LancelotTwoPress move && move.AwaitsSecondPress(caster)) return move;
            return LancelotD.Of(caster)?.Weapon switch
            {
                LancelotWeapon.Club => Vault,
                LancelotWeapon.Trophy => MoveFor(LancelotD.KindOf(caster)),
                LancelotWeapon.Automatic => SlideFire,
                LancelotWeapon.Rifle => Recoil,
                _ => this,
            };
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted;

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            LancelotCommon.FaceAim(caster, caster.CastTarget.Point);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float flight = DistanceFor(caster);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, flight, Speed);
            dash.StopOnHit = true;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * flight, Speed, dash);
        }

        internal override bool BlocksActions(Unit caster) => IsDragging;

        bool CanCarry(Simulation sim, Unit caster, Unit victim) =>
            victim != null && victim.IsAlive && victim.IsTargetable && victim.Kind is UnitKind.Hero or UnitKind.Master
            && Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster));

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * (CanCarry(sim, caster, target) ? DamageMultiplier : DamageMultiplier + SlamMultiplier), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            // Read before the hit, as in the pull of Q.
            bool canGrab = CanCarry(sim, caster, target) && !sim.IsSkillControlIntercepted(caster, target, this);
            if (!LancelotCommon.Damage(sim, caster, target, canGrab ? DamageMultiplier : DamageMultiplier + SlamMultiplier, out bool canDisplace)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            if (!canGrab || !canDisplace || !caster.IsAlive || !target.IsAlive || Simulation.IsEffectivelyStunned(caster)) return;
            if (sim.IsAuthority && sim.ApplyModifier<StunModifier>(target, caster, DragDuration + StunSlack) == null) return;
            target.MoveTarget = null;
            target.Knockback = null;
            sim.DisplaceUnit(target, this);
            VictimId = target.Id;
            direction = Simulation.SafeForward(caster);
            elapsed = 0f;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (reason is DashEnd.Completed or DashEnd.Duration && !IsDragging) EmitCue(sim, caster, LancelotCues.Whiff);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepTalents(caster, dt);
            if (!IsDragging || caster.Dash != null) return;
            var victim = sim.GetUnit(VictimId);
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsRooted || !CanCarry(sim, caster, victim)
                || (sim.IsAuthority && !Simulation.IsEffectivelyStunned(victim))
                || Vector2.DistanceSquared(caster.Position, victim.Position) > LeashBreak * LeashBreak)
            {
                End(sim, caster);
                return;
            }
            caster.MoveTarget = null;
            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            caster.Position = sim.SlideStep(caster, caster.Position, direction, DragDistance * dt / DragDuration, level, clampDelta);
            Simulation.Face(caster, direction, instant: true);
            var held = caster.Position + direction * CarryOffset;
            victim.Position = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(victim.Position, held, out var stop) ? stop : held;
            elapsed += dt;
            if (elapsed + 1e-4f < DragDuration) return;

            End(sim, caster);
            EmitCue(sim, caster, LancelotCues.Land, victim.Position);
            if (LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, direction, SlamMultiplier, out bool canStun) && canStun)
            {
                sim.ApplyModifier<StunModifier>(victim, caster, StunDurationFor(caster));
                if (!LancelotTalents.Has(caster, LancelotTalents.HurlPrey) || !victim.IsAlive) return;
                PreyId = victim.Id;
                PreyRemaining = LancelotTalents.PreyDuration;
            }
        }

        // ------------------------------------------------------------------ talents

        void StepTalents(Unit caster, float dt)
        {
            var d = LancelotD.Of(caster);
            bool bare = d == null || d.Weapon == LancelotWeapon.None;
            // A Q already begun still finds the prey, and a lunge already begun keeps its length.
            if (PreyRemaining > 0f && !(caster.Casting is LancelotQ)) PreyRemaining = MathF.Max(0f, PreyRemaining - dt);
            if (PreyRemaining <= 0f) PreyId = -1;
            if (LooseRemaining <= 0f || caster.Casting == this) return;
            // The automatic is still in his hands while its last bullets fly; any other weapon ends the bonus.
            if (!bare && !(caster.Casting is LancelotMagazine)) LooseRemaining = 0f;
            else if (bare) LooseRemaining = MathF.Max(0f, LooseRemaining - dt);
        }

        /// <summary>A thrown weapon has landed: he is off the chain.</summary>
        internal void BreakLoose(Simulation sim, Unit caster)
        {
            CooldownRemaining = 0f;
            LooseRemaining = LancelotTalents.UnchainedDuration;
            EmitCue(sim, caster, LancelotCues.Unleashed);
        }

        /// <summary>The beaten enemy the cables can take from here, or null. They have to be close, seen and with no wall between.</summary>
        public Unit PreyFor(Simulation sim, Unit caster, float reach)
        {
            var prey = PreyRemaining > 0f ? sim?.GetUnit(PreyId) : null;
            if (prey == null || !prey.IsAlive || !sim.CanHitEnemy(caster, prey, isDirect: true) || !sim.IsVisibleTo(prey, caster)) return null;
            var seen = sim.SeenPosition(caster, prey);
            reach += prey.HullRadius;
            return Vector2.DistanceSquared(caster.Position, seen) <= reach * reach && Simulation.CanGrabEnemy(sim, caster, prey, EffectiveCombatLevel(caster))
                && (sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.TraceDashSegment(caster.Position, seen, out _)) ? prey : null;
        }

        internal Unit TakePrey(Simulation sim, Unit caster, float reach)
        {
            var prey = PreyFor(sim, caster, reach);
            PreyId = -1;
            PreyRemaining = 0f;
            return prey;
        }

        internal void ForgetTalents()
        {
            PreyId = -1;
            PreyRemaining = LooseRemaining = 0f;
        }

        void End(Simulation sim, Unit caster)
        {
            var victim = sim.GetUnit(VictimId);
            LetGo();
            Settle(sim, victim);
            Settle(sim, caster);
        }

        static void Settle(Simulation sim, Unit unit)
        {
            if (unit != null && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y))
                unit.Position = sim.SettleOnNav(unit.Position);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsDragging) End(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster)) CancelActive(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (source != this && displaced != null && (displaced == owner || displaced.Id == VictimId)) CancelActive(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ForgetTalents();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => IsDragging || PreyRemaining > 0f || LooseRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(VictimId);
            w.Write(elapsed);
            w.Write(direction.X);
            w.Write(direction.Y);
            w.Write(PreyId);
            w.Write(PreyRemaining);
            w.Write(LooseRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int victim = r.ReadInt32();
            float time = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            int prey = r.ReadInt32();
            float hunt = r.ReadSingle(), loose = r.ReadSingle();
            if (victim < -1 || victim == caster.Id || !(time >= 0f && time <= DragDuration + 1f) || !Simulation.IsFinite(dir)
                || prey < -1 || !(hunt >= 0f && hunt <= 10f) || !(loose >= 0f && loose <= 10f))
                throw new InvalidDataException("Bad LancelotE drag.");
            VictimId = victim;
            elapsed = time;
            direction = dir;
            PreyId = prey;
            PreyRemaining = hunt;
            LooseRemaining = loose;
        }

        internal override void ResetSnapshotState()
        {
            LetGo();
            ForgetTalents();
        }

        void LetGo()
        {
            VictimId = -1;
            elapsed = 0f;
            direction = Vector2.UnitX;
        }
    }
}