using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LiShuwenECloneStage : byte
    {
        None = 0,
        Windup = 1,
        Dashing = 2,
    }

    /// <summary>
    /// Li Shuwen E (li_shuwen_e): 0.2s castpoint into a stop-on-hit dash that deals magical damage
    /// and knocks the struck enemy back; slamming them into impassable terrain stuns and deals bonus damage.
    /// With <see cref="LiShuwenTalents.TwinBarge"/> (Yellow talent #2), spawns a shadow clone on the opposite end
    /// of the dash that barges back toward Li Shuwen; catching an enemy between them counts as an obstacle wall-slam.
    /// </summary>
    public sealed class LiShuwenE : Ability
    {
        public const string Name = "li_shuwen_e";
        const float MinCloneSpan = 60f;
        internal const float CloneEnemyClearance = 110f;
        const float MaxCloneExtraReach = 240f;

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float ForwardRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float KnockbackDistance { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float WallStunDuration { get; private set; }
        public float WallDamageMultiplier { get; private set; }

        public int HitSeq { get; private set; }
        public int HitTargetId { get; private set; } = -1;
        public int WallHitSeq { get; private set; }
        public int WallHitTargetId { get; private set; } = -1;

        public LiShuwenECloneStage CloneStage { get; private set; }
        public Vector2 CloneStart { get; private set; }
        public Vector2 ClonePos { get; private set; }
        public Vector2 CloneDestination { get; private set; }
        public Vector2 CloneDir { get; private set; }
        public float CloneElapsed { get; private set; }
        public float CloneDuration { get; private set; }
        public float CloneDelay { get; private set; }
        public float CloneSpeed { get; private set; }
        public int CloneCastSeq { get; private set; }
        public int CloneLaunchSeq { get; private set; }
        public int CloneHitSeq { get; private set; }
        public int CloneEndSeq { get; private set; }
        public int CloneHitTargetId { get; private set; } = -1;
        public Vector2 CloneHitPos { get; private set; }
        public int RealHitTargetId { get; private set; } = -1;
        public bool WallSlammedThisCast { get; private set; }

        public static LiShuwenE Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 2 && unit.Abilities[2] is LiShuwenE e)
                return e;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenE found) return found;
            return null;
        }

        public static LiShuwenE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                ForwardRadius = Kv1.Float(values, "hit_forward_radius", 80f),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                KnockbackDistance = Kv1.Float(values, "knockback_distance"),
                KnockbackDuration = Kv1.Float(values, "knockback_duration"),
                WallStunDuration = Kv1.Float(values, "wall_stun_duration"),
                WallDamageMultiplier = Kv1.Float(values, "wall_damage_multiplier"),
            };
        }

        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (LiShuwenTalents.HasRelentlessAdvance(caster) ? LiShuwenTalents.RelentlessEDashBonus : 0f);
        public float EffectiveWallDamageMultiplier(Unit caster) =>
            LiShuwenTalents.EffectiveWallDamageMultiplier(caster, WallDamageMultiplier);
        public float EffectiveWallStunDuration(Unit caster) =>
            LiShuwenTalents.EffectiveWallStunDuration(caster, WallStunDuration);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        public override bool AimOnHudClick => true;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            if (LiShuwenTalents.HasTwinBarge(caster) && TrySetupClone(sim, caster, dir))
            {
                CloneStage = LiShuwenECloneStage.Windup;
                CloneCastSeq++;
            }
            else if (CloneStage == LiShuwenECloneStage.Windup)
            {
                CloneStage = LiShuwenECloneStage.None;
            }
            if (CloneStage != LiShuwenECloneStage.Dashing)
                CloneDuration = 0f;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (CloneStage == LiShuwenECloneStage.Windup)
                CloneStage = LiShuwenECloneStage.None;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            RealHitTargetId = -1;
            CloneHitTargetId = -1;
            WallSlammedThisCast = false;

            if (LiShuwenTalents.HasTwinBarge(caster))
            {
                if (CloneStage != LiShuwenECloneStage.Windup)
                {
                    if (TrySetupClone(sim, caster, dir))
                    {
                        CloneCastSeq++;
                        LaunchClone(sim, caster, dir);
                    }
                }
                else
                {
                    LaunchClone(sim, caster, dir);
                }
            }
            else if (CloneStage == LiShuwenECloneStage.Windup)
            {
                CloneStage = LiShuwenECloneStage.None;
            }
            if (CloneStage != LiShuwenECloneStage.Dashing)
                CloneDuration = 0f;

            float dashDist = EffectiveDashDistance(caster);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? dashDist / DashSpeed + 0.1f : 0.35f,
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * dashDist, DashSpeed, dp);
        }

        static Vector2 PredictKnockbackPosition(Simulation sim, Unit caster, Unit target, float futureSeconds)
        {
            var seen = sim.SeenPosition(caster, target);
            if (target.Knockback is not KnockbackState kb || kb.Duration <= 1e-4f || futureSeconds <= 1e-4f)
                return seen;
            var kbOwner = sim.GetUnit(kb.ClockOwnerId) ?? target;
            float curProgress = Math.Clamp(kb.Elapsed / kb.Duration, 0f, 1f);
            float targetElapsed = MathF.Min(kb.Duration, kb.Elapsed + futureSeconds * kbOwner.TimeScale);
            float nextProgress = Math.Clamp(targetElapsed / kb.Duration, 0f, 1f);
            var delta = (kb.End - kb.Start) * (nextProgress - curProgress);
            if (delta.LengthSquared() <= 1e-6f)
                return seen;
            var predicted = seen + delta;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (kb.PassThroughTerrain)
                {
                    if (kb.StartZone != MapNavGrid.ZoneOutside && sim.Nav.IsExterior(predicted.X, predicted.Y, kb.StartZone))
                        predicted = sim.SettleOnNav(seen, kb.StartZone, kb.StartComponent);
                    else if (nextProgress >= 1f - 1e-4f)
                        predicted = sim.SettleOnNav(predicted, kb.StartZone, kb.StartComponent);
                }
                else
                {
                    if (!sim.Nav.TraceDashSegment(seen, predicted, out var safe))
                    {
                        bool exitingEdge = !sim.Nav.IsDashTraversablePoint(seen.X, seen.Y)
                            && sim.Nav.IsDashTraversablePoint(predicted.X, predicted.Y);
                        if (!exitingEdge)
                            return sim.SettleOnNav(safe);
                    }
                    if (nextProgress >= 1f - 1e-4f)
                        predicted = sim.SettleOnNav(predicted);
                }
            }
            return predicted;
        }

        bool TryPredictCorridorTarget(Simulation sim, Unit caster, Unit target, Vector2 dir,
            float castLeadSeconds, float baseReach, float combined, float combinedSq, float forward,
            out Vector2 predictedPos, out float along, out float entry)
        {
            float castLead = castLeadSeconds > 1e-4f
                ? castLeadSeconds / MathF.Max(1e-4f, caster.TimeScaleFor(TimeChannel.Cast))
                : 0f;
            float dashRate = DashSpeed * caster.TimeScaleFor(TimeChannel.Dash) * caster.DashSpeedMultiplier;

            predictedPos = PredictKnockbackPosition(sim, caster, target, castLead);
            if (target.Knockback is KnockbackState kb && kb.Duration > 1e-4f && dashRate > 1e-3f)
            {
                // Solve exact linear intercept time when real Li Shuwen's dash reaches the knocked-back target.
                var kbOwner = sim.GetUnit(kb.ClockOwnerId) ?? target;
                float kbRate = kbOwner.TimeScale;
                float remKb = kbRate > 1e-4f ? MathF.Max(0f, (kb.Duration - kb.Elapsed) / kbRate - castLead) : 0f;
                if (remKb > 1e-4f)
                {
                    var rel0 = predictedPos - caster.Position;
                    float along0 = Vector2.Dot(rel0, dir);
                    if (along0 > 0f)
                    {
                        float perp0Sq = (rel0 - dir * along0).LengthSquared();
                        float entry0 = perp0Sq <= combinedSq && combined > 0f
                            ? MathF.Sqrt(MathF.Max(0f, combinedSq - perp0Sq)) * forward / combined
                            : forward;
                        float remDist = MathF.Max(0f, along0 - entry0);
                        float kbAlongSpeed = Vector2.Dot(kb.End - kb.Start, dir) * (kbRate / kb.Duration);
                        float closing = dashRate - kbAlongSpeed;
                        float tDash;
                        if (remDist <= 1e-3f)
                            tDash = Simulation.TickDt;
                        else if (closing > 1e-3f && remDist <= closing * remKb)
                            tDash = MathF.Max(Simulation.TickDt, remDist / closing);
                        else
                            tDash = MathF.Max(Simulation.TickDt, remKb);
                        predictedPos = PredictKnockbackPosition(sim, caster, target, castLead + tDash);
                    }
                }
            }

            var rel = predictedPos - caster.Position;
            along = Vector2.Dot(rel, dir);
            if (along <= 0f) { entry = 0f; return false; }
            float perpSq = (rel - dir * along).LengthSquared();
            if (perpSq > combinedSq) { entry = 0f; return false; }
            entry = combined > 0f
                ? MathF.Sqrt(MathF.Max(0f, combinedSq - perpSq)) * forward / combined
                : forward;
            return along <= baseReach + entry;
        }

        static bool HasBlockingEnemyNear(Simulation sim, Unit caster, Vector2 point, float minDist)
        {
            float minDistSq = minDist * minDist;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (Vector2.DistanceSquared(point, u.Position) < minDistSq) return true;
            }
            return false;
        }

        bool TrySetupClone(Simulation sim, Unit caster, Vector2 dir)
        {
            float baseReach = EffectiveDashDistance(caster);
            var units = sim.Units;
            float castLeadRemaining = caster.Casting == this ? caster.CastRemaining : 0f;
            float castLeadSeconds = castLeadRemaining > 1e-4f
                ? castLeadRemaining / MathF.Max(1e-4f, caster.TimeScaleFor(TimeChannel.Cast))
                : 0f;

            // Mirror the clone symmetrically across the nearest visible enemy hit by the dash corridor (2 * along),
            // including enemies within hit-ellipse reach past DashDistance and accounting for active knockbacks
            // (e.g. Q -> Q2 -> W -> E) so the clone never spawns in front of a flying target.
            float combined = HitRadius + Simulation.HullRadius;
            float combinedSq = combined * combined;
            float forward = ForwardRadius + Simulation.HullRadius;
            float nearestAlong = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: true) || !sim.IsVisibleTo(u, caster)) continue;
                if (!TryPredictCorridorTarget(sim, caster, u, dir, castLeadRemaining, baseReach, combined, combinedSq, forward,
                        out _, out float along, out _))
                    continue;
                if (along < nearestAlong) nearestAlong = along;
            }

            // Shadow clone ignores obstacles so it always spawns symmetrically behind the target and barges straight through walls.
            float reach = nearestAlong < float.MaxValue ? nearestAlong * 2f : baseReach;
            float maxReach = MathF.Max(baseReach, reach) + MaxCloneExtraReach;
            Vector2 start = caster.Position + dir * reach;

            // Never spawn the clone directly inside an enemy (current or post-windup knockback position): push past their back along +dir.
            float clearSq = CloneEnemyClearance * CloneEnemyClearance;
            for (int pass = 0; pass < 2; pass++)
            {
                float bestNeeded = reach;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                    TryPushPast(u.Position);
                    if (u.Knockback != null && castLeadSeconds > 1e-4f && sim.IsVisibleTo(u, caster))
                        TryPushPast(PredictKnockbackPosition(sim, caster, u, castLeadSeconds));
                }
                if (bestNeeded <= reach + 1e-3f) break;
                reach = bestNeeded;
                start = caster.Position + dir * reach;

                void TryPushPast(Vector2 enemyPos)
                {
                    if (Vector2.DistanceSquared(start, enemyPos) >= clearSq) return;
                    var rel = enemyPos - caster.Position;
                    float along = Vector2.Dot(rel, dir);
                    float perpSq = (rel - dir * along).LengthSquared();
                    float chord = MathF.Sqrt(MathF.Max(0f, clearSq - perpSq));
                    float needed = MathF.Min(maxReach, along + chord + 8f);
                    if (needed > bestNeeded) bestNeeded = needed;
                }
            }

            if (HasBlockingEnemyNear(sim, caster, start, CloneEnemyClearance * 0.85f))
            {
                var perp = new Vector2(-dir.Y, dir.X);
                for (int side = -1; side <= 1; side += 2)
                {
                    var cand = start + perp * (side * CloneEnemyClearance);
                    if (Vector2.DistanceSquared(caster.Position, cand) >= MinCloneSpan * MinCloneSpan
                        && !HasBlockingEnemyNear(sim, caster, cand, CloneEnemyClearance * 0.85f))
                    {
                        start = cand;
                        break;
                    }
                }
            }

            if (Vector2.DistanceSquared(caster.Position, start) < MinCloneSpan * MinCloneSpan)
                return false;
            CloneStart = start;
            ClonePos = start;
            CloneDestination = caster.Position;
            CloneDir = Simulation.SafeDirection(start, caster.Position, -dir, out _);
            CloneElapsed = 0f;
            CloneDuration = 0f;
            CloneDelay = 0f;
            CloneSpeed = DashSpeed;
            return true;
        }

        void LaunchClone(Simulation sim, Unit caster, Vector2 dir)
        {
            CloneStage = LiShuwenECloneStage.Dashing;
            ClonePos = CloneStart;
            CloneElapsed = 0f;
            CloneDelay = 0f;
            CloneSpeed = DashSpeed;

            float span = Vector2.Distance(CloneStart, CloneDestination);
            if (DashSpeed > 1e-3f && span > 1e-3f)
            {
                // Synchronize clone arrival with real Li Shuwen on the nearest visible corridor enemy
                // still ahead of CloneStart (handles clearance offsets, knockback carry, or target motion during windup).
                float baseReach = EffectiveDashDistance(caster);
                float combined = HitRadius + Simulation.HullRadius;
                float combinedSq = combined * combined;
                float forward = ForwardRadius + Simulation.HullRadius;
                Unit focus = null;
                float bestAlong = float.MaxValue;
                float bestEntry = 0f;
                float bestCloneAlong = 0f;
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: true) || !sim.IsVisibleTo(u, caster)) continue;
                    if (!TryPredictCorridorTarget(sim, caster, u, dir, 0f, baseReach, combined, combinedSq, forward,
                            out var targetPos, out float along, out float entry))
                        continue;
                    float signedCloneAlong = Vector2.Dot(targetPos - CloneStart, CloneDir);
                    if (signedCloneAlong <= 0f) continue;
                    if (along < bestAlong)
                    {
                        bestAlong = along;
                        bestEntry = entry;
                        bestCloneAlong = signedCloneAlong;
                        focus = u;
                    }
                }
                if (focus != null)
                {
                    float dReal = MathF.Max(0f, bestAlong);
                    float dClone = MathF.Max(0f, bestCloneAlong);
                    float remReal = MathF.Max(0f, dReal - bestEntry);
                    float remClone = MathF.Max(0f, dClone - bestEntry);
                    if (remClone + 1e-2f < remReal)
                    {
                        CloneDelay = (remReal - remClone) / DashSpeed;
                        CloneSpeed = DashSpeed;
                    }
                    else if (remClone > remReal + 1e-2f)
                    {
                        float tReal = MathF.Max(Simulation.TickDt, remReal / DashSpeed);
                        CloneSpeed = Math.Clamp(remClone / tReal, DashSpeed, DashSpeed * 3.0f);
                    }
                }
            }

            float effSpeed = CloneSpeed > 1e-3f ? CloneSpeed : DashSpeed;
            CloneDuration = effSpeed > 0f ? span / effSpeed + 0.08f : 0.35f;
            if (CloneDelay <= 1e-5f)
                CloneLaunchSeq++;
        }

        internal void CancelClone()
        {
            CloneStage = LiShuwenECloneStage.None;
            CloneElapsed = 0f;
            CloneDuration = 0f;
            CloneDelay = 0f;
            CloneSpeed = 0f;
        }

        static bool SameOrSharedPartner(Simulation sim, Unit target, int otherId) =>
            target != null && otherId >= 0
            && (target.Id == otherId || sim.GetSharedHealthPartner(target)?.Id == otherId);

        bool WillCloneSandwichThisTick(Simulation sim, Unit caster, Unit target)
        {
            if (CloneStage != LiShuwenECloneStage.Dashing || target == null || SameOrSharedPartner(sim, target, CloneHitTargetId))
                return false;
            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash) * caster.DashSpeedMultiplier;
            if (dt <= 0f) return false;
            float delay = CloneDelay;
            if (delay > 0f)
            {
                float consume = Math.Min(dt, delay);
                delay -= consume;
                dt -= consume;
                if (delay > 1e-5f) return false;
            }
            float speed = CloneSpeed > 1e-3f ? CloneSpeed : DashSpeed;
            float stepDt = Math.Min(dt, Math.Max(0f, CloneDuration - CloneElapsed));
            float step = speed * stepDt;
            var from = ClonePos;
            var toDest = CloneDestination - from;
            float dist = toDest.Length();
            bool arrived = dist <= step || dist - step < 1f || CloneElapsed + dt >= CloneDuration - 1e-4f;
            var moveDir = dist > 1e-4f ? toDest / dist : CloneDir;
            var desired = arrived ? CloneDestination : from + moveDir * step;
            var dp = new DashParams
            {
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                FrontOnly = true,
            };
            return Simulation.ContactDistance(dp, from, desired, target.Position, fallbackForward: CloneDir).HasValue;
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (CloneStage == LiShuwenECloneStage.Windup)
            {
                if (!caster.IsAlive || caster.Casting != this)
                    CloneStage = LiShuwenECloneStage.None;
                return;
            }
            if (CloneStage != LiShuwenECloneStage.Dashing) return;
            // On the cast-completion tick, caster's dash has just started and has not stepped yet;
            // hold the clone until the next tick so real Li Shuwen and clone dash in exact lockstep.
            if (CloneElapsed == 0f && caster.Dash != null && !caster.Dash.Moved) return;

            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash) * caster.DashSpeedMultiplier;
            if (dt <= 0f) return;

            if (CloneDelay > 0f)
            {
                float consume = Math.Min(dt, CloneDelay);
                CloneDelay = Math.Max(0f, CloneDelay - consume);
                dt -= consume;
                if (CloneDelay > 1e-5f) return;
                CloneDelay = 0f;
                CloneLaunchSeq++;
            }

            float speed = CloneSpeed > 1e-3f ? CloneSpeed : DashSpeed;
            float stepDt = Math.Min(dt, Math.Max(0f, CloneDuration - CloneElapsed));
            float step = speed * stepDt;
            CloneElapsed += Math.Max(dt, 1e-5f);

            var from = ClonePos;
            var toDest = CloneDestination - from;
            float dist = toDest.Length();
            bool arrived = dist <= step || dist - step < 1f || CloneElapsed >= CloneDuration - 1e-4f;
            var moveDir = dist > 1e-4f ? toDest / dist : CloneDir;
            var desired = arrived ? CloneDestination : from + moveDir * step;
            ClonePos = desired;

            var dp = new DashParams
            {
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                FrontOnly = true,
            };
            Unit bestTarget = null;
            float bestDist = float.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (SameOrSharedPartner(sim, u, CloneHitTargetId) || !sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (Simulation.ContactDistance(dp, from, ClonePos, u.Position, fallbackForward: CloneDir) is float c && c < bestDist)
                {
                    bestDist = c;
                    bestTarget = u;
                }
            }

            if (bestTarget != null)
            {
                var segDelta = ClonePos - from;
                float segLen = segDelta.Length();
                if (segLen > 1e-4f)
                    ClonePos = from + (segDelta / segLen) * Math.Clamp(bestDist, 0f, segLen);
                ResolveCloneHit(sim, caster, bestTarget);
                CloneStage = LiShuwenECloneStage.None;
                CloneEndSeq++;
                return;
            }

            if (arrived)
            {
                CloneStage = LiShuwenECloneStage.None;
                CloneEndSeq++;
            }
        }

        void ResolveCloneHit(Simulation sim, Unit caster, Unit target)
        {
            var seen = sim.SeenPosition(caster, target);
            bool isSandwich = SameOrSharedPartner(sim, target, RealHitTargetId);
            float dmgMult = isSandwich ? EffectiveWallDamageMultiplier(caster) : DamageMultiplier;
            var def = sim.ResolveDefense(target, EffectiveCombatLevel(caster), CloneDir, ClonePos, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Strength * dmgMult, ClonePos, forceBackstab: isSandwich), attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            if (isSandwich)
            {
                CloneHitTargetId = target.Id;
                CloneHitPos = ClonePos;
                if (!WallSlammedThisCast)
                {
                    target.Knockback = null;
                    TriggerWallSlam(sim, caster, target, ClonePos, forceBackstab: true);
                }
                return;
            }

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * DamageMultiplier,
                isDirect: true, attackOrigin: ClonePos, multiTickOnRed2: true, sourceAbility: this);
            if (sim.WasHitCountered(caster, target, dealt))
                return;
            CloneHitTargetId = target.Id;
            CloneHitPos = ClonePos;
            CloneHitSeq++;
            if (target.IsAlive)
                LiShuwenTalents.ApplyScaledKnockback(sim, target, caster, CloneDir, KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            bool isSandwich = SameOrSharedPartner(sim, target, CloneHitTargetId);
            bool forceBackstab = isSandwich || (target != null && WillCloneSandwichThisTick(sim, caster, target));
            return LiShuwenTalents.EstimateSkillDamage(sim, caster, target,
                caster.Strength * (isSandwich ? EffectiveWallDamageMultiplier(caster) : DamageMultiplier),
                forceBackstab: forceBackstab);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (SameOrSharedPartner(sim, target, CloneHitTargetId))
            {
                RealHitTargetId = target.Id;
                if (!WallSlammedThisCast)
                {
                    target.Knockback = null;
                    TriggerWallSlam(sim, caster, target, forceBackstab: true);
                }
                return;
            }
            bool simultaneousSandwich = WillCloneSandwichThisTick(sim, caster, target);
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * DamageMultiplier,
                multiTickOnRed2: true, sourceAbility: this, forceBackstab: simultaneousSandwich);
            if (sim.WasHitCountered(caster, target, dealt))
                return;
            HitTargetId = target.Id;
            RealHitTargetId = target.Id;
            HitSeq++;
            LiShuwenTalents.ApplyScaledKnockback(sim, target, caster, Simulation.SafeForward(caster), KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (WallSlammedThisCast) return;
            TriggerWallSlam(sim, caster, target);
        }

        void TriggerWallSlam(Simulation sim, Unit caster, Unit target, Vector2? attackOrigin = null, bool forceBackstab = false)
        {
            if (!target.IsAlive) return;
            WallSlammedThisCast = true;
            WallHitTargetId = target.Id;
            WallHitSeq++;
            float wallStun = EffectiveWallStunDuration(caster);
            if (wallStun > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, wallStun, isDirect: false);
            float wallDmg = EffectiveWallDamageMultiplier(caster);
            if (wallDmg > 0f)
                LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * wallDmg,
                    isDirect: false, attackOrigin: attackOrigin, sourceAbility: this, forceBackstab: forceBackstab);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (CloneStage == LiShuwenECloneStage.Windup)
                CloneStage = LiShuwenECloneStage.None;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (CloneStage == LiShuwenECloneStage.Windup)
                CloneStage = LiShuwenECloneStage.None;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => CancelClone();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            HitSeq = 0;
            HitTargetId = -1;
            WallHitSeq = 0;
            WallHitTargetId = -1;
            CloneStage = LiShuwenECloneStage.None;
            CloneStart = default;
            ClonePos = default;
            CloneDestination = default;
            CloneDir = default;
            CloneElapsed = 0f;
            CloneDuration = 0f;
            CloneDelay = 0f;
            CloneSpeed = 0f;
            CloneCastSeq = 0;
            CloneLaunchSeq = 0;
            CloneHitSeq = 0;
            CloneEndSeq = 0;
            CloneHitTargetId = -1;
            CloneHitPos = default;
            RealHitTargetId = -1;
            WallSlammedThisCast = false;
        }

        internal override bool HasSnapshotState =>
            HitSeq != 0 || HitTargetId >= 0 || WallHitSeq != 0 || WallHitTargetId >= 0
            || CloneStage != LiShuwenECloneStage.None
            || CloneCastSeq != 0 || CloneLaunchSeq != 0 || CloneHitSeq != 0 || CloneEndSeq != 0
            || CloneHitTargetId >= 0 || RealHitTargetId >= 0 || WallSlammedThisCast;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HitSeq);
            w.Write(HitTargetId);
            w.Write(WallHitSeq);
            w.Write(WallHitTargetId);
            w.Write((byte)CloneStage);
            w.Write(CloneStart.X);
            w.Write(CloneStart.Y);
            w.Write(ClonePos.X);
            w.Write(ClonePos.Y);
            w.Write(CloneDestination.X);
            w.Write(CloneDestination.Y);
            w.Write(CloneDir.X);
            w.Write(CloneDir.Y);
            w.Write(CloneElapsed);
            w.Write(CloneDuration);
            w.Write(CloneDelay);
            w.Write(CloneSpeed);
            w.Write(CloneCastSeq);
            w.Write(CloneLaunchSeq);
            w.Write(CloneHitSeq);
            w.Write(CloneEndSeq);
            w.Write(CloneHitTargetId);
            w.Write(CloneHitPos.X);
            w.Write(CloneHitPos.Y);
            w.Write(RealHitTargetId);
            w.Write(WallSlammedThisCast);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HitSeq = r.ReadInt32();
            HitTargetId = r.ReadInt32();
            WallHitSeq = r.ReadInt32();
            WallHitTargetId = r.ReadInt32();
            byte stage = r.ReadByte();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float px = r.ReadSingle(), py = r.ReadSingle();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            float dirX = r.ReadSingle(), dirY = r.ReadSingle();
            CloneElapsed = r.ReadSingle();
            CloneDuration = r.ReadSingle();
            CloneDelay = r.ReadSingle();
            CloneSpeed = r.ReadSingle();
            CloneCastSeq = r.ReadInt32();
            CloneLaunchSeq = r.ReadInt32();
            CloneHitSeq = r.ReadInt32();
            CloneEndSeq = r.ReadInt32();
            CloneHitTargetId = r.ReadInt32();
            float hx = r.ReadSingle(), hy = r.ReadSingle();
            RealHitTargetId = r.ReadInt32();
            WallSlammedThisCast = r.ReadBoolean();

            if (HitSeq < 0 || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null)
                || WallHitSeq < 0 || WallHitTargetId < -1 || (WallHitTargetId >= 0 && sim.GetUnit(WallHitTargetId) == null)
                || stage > (byte)LiShuwenECloneStage.Dashing
                || !float.IsFinite(sx) || !float.IsFinite(sy) || !float.IsFinite(px) || !float.IsFinite(py)
                || !float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(dirX) || !float.IsFinite(dirY)
                || !float.IsFinite(hx) || !float.IsFinite(hy)
                || !(CloneElapsed >= 0f && CloneElapsed <= 10f) || !(CloneDuration >= 0f && CloneDuration <= 10f)
                || !(CloneDelay >= 0f && CloneDelay <= 10f) || !(CloneSpeed >= 0f && CloneSpeed <= 20000f)
                || CloneCastSeq < 0 || CloneLaunchSeq < 0 || CloneHitSeq < 0 || CloneEndSeq < 0
                || CloneHitTargetId < -1 || (CloneHitTargetId >= 0 && sim.GetUnit(CloneHitTargetId) == null)
                || RealHitTargetId < -1 || (RealHitTargetId >= 0 && sim.GetUnit(RealHitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenE state.");

            CloneStage = (LiShuwenECloneStage)stage;
            CloneStart = new Vector2(sx, sy);
            ClonePos = new Vector2(px, py);
            CloneDestination = new Vector2(dx, dy);
            var cDir = new Vector2(dirX, dirY);
            CloneDir = cDir.LengthSquared() > 1e-6f ? Vector2.Normalize(cDir) : default;
            CloneHitPos = new Vector2(hx, hy);
        }
    }
}
