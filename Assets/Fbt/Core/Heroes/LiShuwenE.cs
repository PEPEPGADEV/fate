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
        internal const float CloneEnemyClearance = 135f;
        const float MaxCloneExtraReach = 240f;

        public int CombatLevel { get; set; } = 1;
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
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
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
        public override float EffectiveCooldown(Unit caster) =>
            LiShuwenTalents.EffectiveReducedCooldown(caster, Cooldown,
                LiShuwenTalents.HasRelentlessAdvance(caster) ? LiShuwenTalents.RelentlessCooldownReduction : 0f);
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
                        LaunchClone();
                    }
                }
                else
                {
                    LaunchClone();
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

        static Vector2 ResolveClonePoint(Simulation sim, Vector2 origin, Vector2 desired)
        {
            Vector2 pt = desired;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte startZone = sim.Nav.ZoneId(origin.X, origin.Y);
                ushort startComp = sim.Nav.ComponentId(origin.X, origin.Y);
                if (!sim.Nav.TraceDashSegment(origin, desired, out var safe))
                    pt = safe;
                pt = sim.Nav.SettleDashPosition(pt, origin, startZone, startComp);
            }
            return pt;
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
            float reach = EffectiveDashDistance(caster);
            float maxReach = reach + MaxCloneExtraReach;
            Vector2 start = ResolveClonePoint(sim, caster.Position, caster.Position + dir * reach);

            // Never spawn the clone directly inside an enemy: push past the enemy's back along +dir.
            float clearSq = CloneEnemyClearance * CloneEnemyClearance;
            var units = sim.Units;
            for (int pass = 0; pass < 2; pass++)
            {
                float bestNeeded = reach;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                    if (Vector2.DistanceSquared(start, u.Position) >= clearSq) continue;
                    var rel = u.Position - caster.Position;
                    float along = Vector2.Dot(rel, dir);
                    float perpSq = (rel - dir * along).LengthSquared();
                    float chord = MathF.Sqrt(MathF.Max(0f, clearSq - perpSq));
                    float needed = MathF.Min(maxReach, along + chord + 8f);
                    if (needed > bestNeeded) bestNeeded = needed;
                }
                if (bestNeeded <= reach + 1e-3f) break;
                reach = bestNeeded;
                start = ResolveClonePoint(sim, caster.Position, caster.Position + dir * reach);
            }

            // If a wall directly behind the enemy blocked pushing past them, step slightly sideways to avoid overlap.
            if (HasBlockingEnemyNear(sim, caster, start, CloneEnemyClearance * 0.85f))
            {
                var perp = new Vector2(-dir.Y, dir.X);
                for (int side = -1; side <= 1; side += 2)
                {
                    var cand = ResolveClonePoint(sim, start, start + perp * (side * CloneEnemyClearance));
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
            return true;
        }

        void LaunchClone()
        {
            CloneStage = LiShuwenECloneStage.Dashing;
            ClonePos = CloneStart;
            CloneElapsed = 0f;
            float span = Vector2.Distance(CloneStart, CloneDestination);
            CloneDuration = DashSpeed > 0f ? span / DashSpeed + 0.08f : 0.35f;
            CloneLaunchSeq++;
        }

        internal void CancelClone()
        {
            CloneStage = LiShuwenECloneStage.None;
            CloneElapsed = 0f;
            CloneDuration = 0f;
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

            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash);
            if (dt <= 0f) return;

            float stepDt = Math.Min(dt, Math.Max(0f, CloneDuration - CloneElapsed));
            float step = DashSpeed * stepDt;
            CloneElapsed += dt;

            var from = ClonePos;
            var toDest = CloneDestination - from;
            float dist = toDest.Length();
            bool arrived = dist <= step || dist - step < 1f || CloneElapsed >= CloneDuration - 1e-4f;
            var moveDir = dist > 1e-4f ? toDest / dist : CloneDir;
            var desired = arrived ? CloneDestination : from + moveDir * step;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, desired, out var safe))
            {
                desired = safe;
                arrived = true;
            }
            ClonePos = desired;

            var dp = new DashParams
            {
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
            };
            Unit bestTarget = null;
            float bestDist = float.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == CloneHitTargetId || !sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (Simulation.ContactDistance(dp, from, ClonePos, u.Position) is float c && c < bestDist)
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
            bool isSandwich = target.Id == RealHitTargetId;
            float dmgMult = isSandwich ? EffectiveWallDamageMultiplier(caster) : DamageMultiplier;
            var def = sim.ResolveDefense(target, EffectiveCombatLevel(caster), CloneDir, ClonePos, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Strength * dmgMult, ClonePos));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            if (isSandwich)
            {
                CloneHitTargetId = target.Id;
                CloneHitPos = ClonePos;
                if (!WallSlammedThisCast)
                {
                    target.Knockback = null;
                    TriggerWallSlam(sim, caster, target, ClonePos);
                }
                return;
            }

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * DamageMultiplier,
                isDirect: true, attackOrigin: ClonePos, multiTickOnRed2: true);
            if (sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance)
                return;
            CloneHitTargetId = target.Id;
            CloneHitPos = ClonePos;
            CloneHitSeq++;
            if (target.IsAlive)
                LiShuwenTalents.ApplyScaledKnockback(sim, target, caster, CloneDir, KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            LiShuwenTalents.EstimateSkillDamage(sim, caster, target,
                caster.Strength * (target != null && target.Id == CloneHitTargetId ? EffectiveWallDamageMultiplier(caster) : DamageMultiplier));

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (target.Id == CloneHitTargetId)
            {
                RealHitTargetId = target.Id;
                if (!WallSlammedThisCast)
                {
                    target.Knockback = null;
                    TriggerWallSlam(sim, caster, target);
                }
                return;
            }
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * DamageMultiplier,
                multiTickOnRed2: true);
            if (sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance)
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

        void TriggerWallSlam(Simulation sim, Unit caster, Unit target, Vector2? attackOrigin = null)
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
                    isDirect: false, attackOrigin: attackOrigin);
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
