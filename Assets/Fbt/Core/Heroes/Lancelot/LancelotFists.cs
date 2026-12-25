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

        public LancelotClubSweep Sweep { get; internal set; }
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
        public override float RangeHint => Distance;
        public override bool AimOnHudClick => true;
        public bool IsHolding => VictimId >= 0;
        internal override bool BlocksActions(Unit caster) => IsHolding;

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
                _ => this,
            };
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            LancelotCommon.FaceAim(caster, caster.CastTarget.Point);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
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
            // Read before the hit: a clashing dash keeps its owner out of the pull.
            bool canGrab = !projectile.Parried && target.Kind != UnitKind.Ward && Simulation.CanGrabEnemy(sim, source, target, EffectiveCombatLevel(source));
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (!canGrab || !canDisplace || !source.IsAlive || !target.IsAlive || Simulation.IsEffectivelyStunned(source)) return;

            float pull = MathF.Max(0f, Vector2.Distance(source.Position, target.Position) - PullStopDistance);
            float time = pull / PullSpeed + SlamDelay;
            if (sim.ApplyModifier<StunModifier>(target, source, time + 0.05f) == null) return;
            var toHim = Simulation.SafeDirection(target.Position, source.Position, -Simulation.SafeForward(source), out _);
            sim.ApplyKnockback(target, source, toHim, MathF.Max(1f, pull), time, LiftHeight, source: this);
            VictimId = target.Id;
            SlamRemaining = time;
            source.MoveTarget = null;
            Simulation.Face(source, -toHim, instant: true);
            EmitCue(sim, source, LancelotCues.Second, target.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsHolding) return;
            var victim = sim.GetUnit(VictimId);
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
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => IsHolding;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(VictimId);
            w.Write(SlamRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int victim = r.ReadInt32();
            float left = r.ReadSingle();
            if (victim < -1 || !(left >= 0f && left <= 5f)) throw new InvalidDataException("Bad LancelotQ hold.");
            VictimId = victim;
            SlamRemaining = left;
        }

        internal override void ResetSnapshotState()
        {
            VictimId = -1;
            SlamRemaining = 0f;
        }
    }

    /// <summary>Lancelot E with bare hands: a lunge on all fours that stops on the first enemy.</summary>
    public sealed class LancelotE : Ability, ILancelotMove
    {
        public const string Name = "lancelot_lunge";

        public int CombatLevel { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float DamageMultiplier { get; private set; }

        public LancelotClubVault Vault { get; internal set; }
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
        };

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Distance;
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
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed);
            dash.StopOnHit = true;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, dash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }
    }
}