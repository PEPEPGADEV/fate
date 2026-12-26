using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ryougi Shiki W (<c>ryougi_shiki_w</c>): dashes to a targeted ground knife or enemy unit within
    /// <see cref="CastRange"/>, damaging all enemies along the path. Picking up any ground knife
    /// (during this dash or via <see cref="RyougiShikiD"/>) immediately resets W's cooldown.
    /// </summary>
    public sealed class RyougiShikiW : Ability
    {
        public const string Name = "ryougi_shiki_w";

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; set; } = 700f;
        public float DashSpeed { get; set; } = 2400f;
        public float HitRadius { get; set; } = 95f;
        public float CollisionRadius { get; set; } = 85f;
        public float DamageAgiMult { get; set; } = 1.35f;
        public float EnemyOvershoot { get; set; } = 65f;
        public float KnifeSnapRadius { get; set; } = 200f;
        public float EnemySnapRadius { get; set; } = 150f;

        // Pending target resolved on PrepareCast so a brief 0.06s windup never fizzles if a knife nears expiry.
        public bool HasPendingTarget { get; private set; }
        public int PendingTargetUnitId { get; private set; } = -1;
        public int PendingTargetKnifeId { get; private set; } = -1;
        public Vector2 PendingDest { get; private set; }

        public static RyougiShikiW Of(Unit unit) => unit?.FindAbility<RyougiShikiW>();

        public static RyougiShikiW FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiW
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.06f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 9.0f)),
                CastRange = Math.Max(150f, Kv1.Float(v, "cast_range", 700f)),
                DashSpeed = Math.Max(400f, Kv1.Float(v, "dash_speed", 2400f)),
                HitRadius = Math.Max(24f, Kv1.Float(v, "hit_radius", 95f)),
                CollisionRadius = Math.Max(20f, Kv1.Float(v, "collision_radius", 85f)),
                DamageAgiMult = Math.Max(0f, Kv1.Float(v, "damage_agi_mult", 1.35f)),
                EnemyOvershoot = Math.Max(0f, Kv1.Float(v, "enemy_overshoot", 65f)),
                KnifeSnapRadius = Math.Max(40f, Kv1.Float(v, "knife_snap_radius", 200f)),
                EnemySnapRadius = Math.Max(40f, Kv1.Float(v, "enemy_snap_radius", 150f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override bool RequiresUnitTarget => false;
        public override bool AllowsOptionalUnitTarget(Unit caster) => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool AimOnHudClick => true;

        public float RawDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageAgiMult;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted;

        /// <summary>
        /// Resolves whether <paramref name="target"/> selects an enemy or a ground knife within <see cref="CastRange"/>.
        /// Used both by Core targeting and by View hover highlight preview.
        /// </summary>
        public bool TryResolveDashTarget(Simulation sim, Unit caster, CastTarget target,
            out Vector2 destination, out int targetUnitId, out int targetKnifeId)
        {
            destination = default;
            targetUnitId = -1;
            targetKnifeId = -1;
            if (sim == null || caster == null) return false;

            // 1. Explicit enemy unit target hovered/clicked directly.
            if (target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true))
            {
                var pos = sim.SeenPosition(caster, target.Unit);
                float maxReach = CastRange + target.Unit.HullRadius;
                if (Vector2.DistanceSquared(caster.Position, pos) <= maxReach * maxReach)
                {
                    destination = ComputeEnemyDashDestination(caster.Position, pos);
                    targetUnitId = target.Unit.Id;
                    return true;
                }
            }

            // 2. Ground knife near cursor within CastRange.
            var passive = RyougiShikiD.Of(caster);
            if (passive != null && passive.TryFindClosestKnife(caster.Position, target.Point, CastRange, KnifeSnapRadius, out var knife))
            {
                destination = knife.Position;
                targetKnifeId = knife.Id;
                return true;
            }

            // 3. Visible enemy near cursor within CastRange.
            Unit bestEnemy = null;
            float bestSnapSq = EnemySnapRadius * EnemySnapRadius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (!sim.IsVisibleToTeam(u, caster.Team)) continue;
                var pos = sim.SeenPosition(caster, u);
                float maxReach = CastRange + u.HullRadius;
                if (Vector2.DistanceSquared(caster.Position, pos) > maxReach * maxReach) continue;
                float snapSq = Vector2.DistanceSquared(target.Point, pos);
                if (snapSq <= bestSnapSq)
                {
                    bestSnapSq = snapSq;
                    bestEnemy = u;
                }
            }
            if (bestEnemy != null)
            {
                destination = ComputeEnemyDashDestination(caster.Position, sim.SeenPosition(caster, bestEnemy));
                targetUnitId = bestEnemy.Id;
                return true;
            }

            return false;
        }

        Vector2 ComputeEnemyDashDestination(Vector2 origin, Vector2 enemyPos)
        {
            var dir = Simulation.SafeDirection(origin, enemyPos, Vector2.UnitX, out double dist);
            float travel = Math.Min(CastRange + EnemyOvershoot, Math.Max(30f, (float)dist + EnemyOvershoot));
            return origin + dir * travel;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            TryResolveDashTarget(sim, caster, target, out _, out _, out _);

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (TryResolveDashTarget(sim, caster, target, out var dest, out int uid, out int kid))
            {
                HasPendingTarget = true;
                PendingDest = dest;
                PendingTargetUnitId = uid;
                PendingTargetKnifeId = kid;
            }
            else
            {
                ClearPending();
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aimPos = HasPendingTarget ? PendingDest : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.IsRooted) return false;
            return HasPendingTarget || TryResolveDashTarget(sim, caster, target, out _, out _, out _);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => ClearPending();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Vector2 dest;
            int targetUnitId = PendingTargetUnitId;
            int targetKnifeId = PendingTargetKnifeId;

            if (HasPendingTarget)
            {
                dest = PendingDest;
                if (targetUnitId >= 0 && sim.GetUnit(targetUnitId) is Unit liveEnemy && liveEnemy.IsAlive
                    && sim.CanHitEnemy(caster, liveEnemy, isDirect: true))
                {
                    var pos = sim.SeenPosition(caster, liveEnemy);
                    if (Vector2.Distance(caster.Position, pos) <= CastRange + liveEnemy.HullRadius + 140f)
                        dest = ComputeEnemyDashDestination(caster.Position, pos);
                }
                else if (targetKnifeId >= 0 && RyougiShikiD.Of(caster)?.TryFindKnifeById(targetKnifeId, out var liveKnife) == true)
                {
                    dest = liveKnife.Position;
                }
            }
            else if (!TryResolveDashTarget(sim, caster, target, out dest, out targetUnitId, out targetKnifeId))
            {
                ClearPending();
                CooldownRemaining = 0f;
                return;
            }
            ClearPending();

            if (caster.IsRooted) return;

            var dir = Simulation.SafeDirection(caster.Position, dest, caster.Facing, out double dist);
            if (dist <= 1.0)
            {
                // Already standing right on the target knife — pick up immediately.
                RyougiShikiD.Of(caster)?.TryPickupKnivesAt(sim, caster, caster.Position);
                return;
            }
            Simulation.Face(caster, dir, instant: true);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float dur = Math.Max(0.06f, (float)dist / Math.Max(1f, DashSpeed) + 0.08f);
            var dp = new DashParams
            {
                Duration = dur,
                HitRadius = HitRadius,
                ForwardRadius = 40f,
                FrontOnly = false,
                CollisionRadius = CollisionRadius,
                Level = lvl,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, dest, DashSpeed, dp);
            EmitCue(sim, caster, RyougiShikiCues.WDash, caster.Position);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawDamage(caster), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = sim.ApplyMagicalDamage(caster, target, RawDamage(caster), isDirect: false);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);
        }

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            RyougiShikiD.Of(caster)?.TryPickupKnivesAlongSegment(sim, caster, fromPos, toPos);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (reason == DashEnd.Completed || reason == DashEnd.Duration || reason == DashEnd.Blocked)
                RyougiShikiD.Of(caster)?.TryPickupKnivesAt(sim, caster, caster.Position);
        }

        /// <summary>Called by <see cref="RyougiShikiD"/> whenever Ryougi picks up a ground knife.</summary>
        internal void OnKnifePickedUp(Simulation sim, Unit caster)
        {
            if (CooldownRemaining > 0f)
            {
                CooldownRemaining = 0f;
                EmitCue(sim, caster, RyougiShikiCues.WRefresh, caster.Position);
            }
        }

        void ClearPending()
        {
            HasPendingTarget = false;
            PendingTargetUnitId = -1;
            PendingTargetKnifeId = -1;
            PendingDest = default;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ClearPending();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearPending();

        internal override bool HasSnapshotState => HasPendingTarget;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HasPendingTarget);
            w.Write(PendingTargetUnitId);
            w.Write(PendingTargetKnifeId);
            w.Write(PendingDest.X);
            w.Write(PendingDest.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HasPendingTarget = r.ReadBoolean();
            PendingTargetUnitId = r.ReadInt32();
            PendingTargetKnifeId = r.ReadInt32();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            if (!float.IsFinite(dx) || !float.IsFinite(dy) || PendingTargetUnitId < -1 || PendingTargetKnifeId < -1)
                throw new InvalidDataException("Corrupt RyougiShikiW pending target state.");
            PendingDest = new Vector2(dx, dy);
        }

        internal override void ResetSnapshotState() => ClearPending();
    }
}
