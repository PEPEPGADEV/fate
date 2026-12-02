using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen Q (li_shuwen_q): 0.8s steerable crane-stance castpoint (narrows surrounding vision while
    /// extending forward cone vision with charge duration) followed by a 750-unit piercing dash (stops at walls
    /// or shortly past a struck enemy), dealing magical damage and opening a 3s backdash-teleport recast
    /// (<see cref="LiShuwenQRecast"/>) onto the struck enemy.
    /// </summary>
    public sealed class LiShuwenQ : Ability
    {
        public const string Name = "li_shuwen_q";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float HitOvershoot { get; private set; } = 200f;
        public float DamageMultiplier { get; private set; }
        public float RecastWindow { get; private set; } = 3f;
        public float VisionAroundMin { get; private set; } = 450f;
        public float VisionForwardMax { get; private set; } = 3600f;
        public float VisionConeInnerCos { get; private set; } = MathF.Cos(26f * MathF.PI / 180f);
        public float VisionConeOuterCos { get; private set; } = MathF.Cos(40f * MathF.PI / 180f);
        public LiShuwenQRecast Recast { get; internal set; }

        public float RecastRemaining { get; private set; }
        public int RecastTargetId { get; private set; } = -1;
        public bool RecastOpen => RecastRemaining > 1e-4f && RecastTargetId >= 0;
        bool dashBlinkGranted;

        public static LiShuwenQ Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 0 && unit.Abilities[0] is LiShuwenQ q)
                return q;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenQ found) return found;
            return null;
        }

        public static LiShuwenQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float halfAngleDeg = Math.Clamp(Kv1.Float(values, "vision_cone_half_angle", 26f), 5f, 80f);
            float featherDeg = Math.Clamp(Kv1.Float(values, "vision_cone_feather_angle", 14f), 1f, 45f);
            return new LiShuwenQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                HitOvershoot = Kv1.Float(values, "hit_overshoot", 200f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                RecastWindow = Kv1.Float(values, "recast_window", 3f),
                VisionAroundMin = Kv1.Float(values, "vision_around_min", 450f),
                VisionForwardMax = Kv1.Float(values, "vision_forward_max", 3600f),
                VisionConeInnerCos = MathF.Cos(halfAngleDeg * MathF.PI / 180f),
                VisionConeOuterCos = MathF.Cos(MathF.Min(175f, halfAngleDeg + featherDeg) * MathF.PI / 180f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastOpen && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (RecastOpen && RecastWindow > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (owner == null || owner.Casting != this || baseRadius <= 0f)
            {
                profile = default;
                return false;
            }
            float p = Math.Clamp(CastFraction(owner), 0f, 1f);
            float around = baseRadius + (VisionAroundMin - baseRadius) * p;
            float forward = baseRadius + (VisionForwardMax - baseRadius) * p;
            profile = VisionProfile.Directional(around, forward, Simulation.SafeForward(owner), VisionConeInnerCos, VisionConeOuterCos, unobstructed: true);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + 0.1f : 0.4f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = false,
                TerrainMode = LiShuwenTalents.HasGhostLunge(caster)
                    ? DashTerrainMode.PassThroughAndSettle
                    : DashTerrainMode.Stop,
            };
            dashBlinkGranted = false;
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Agility * DamageMultiplier);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Agility * DamageMultiplier,
                out bool landed, grantBlink: !dashBlinkGranted, multiTickOnRed2: true);
            if (landed) dashBlinkGranted = true;
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance;
            if (!countered)
            {
                if (caster.Dash is DashState dash && HitOvershoot >= 0f)
                {
                    var from = dash.From;
                    var toDest = dash.Destination - from;
                    float remLen = toDest.Length();
                    if (remLen > 1e-4f)
                    {
                        var dir = toDest / remLen;
                        var seen = sim.SeenPosition(caster, target);
                        float targetAlong = Vector2.Dot(seen - from, dir);
                        float desiredAlong = MathF.Max(0f, targetAlong + HitOvershoot);
                        if (desiredAlong < remLen)
                        {
                            float curAlong = Vector2.Dot(caster.Position - from, dir);
                            if (desiredAlong <= curAlong + 1f)
                            {
                                dash.Destination = caster.Position;
                                dash.Arrived = true;
                            }
                            else
                            {
                                dash.Destination = from + dir * desiredAlong;
                            }
                        }
                    }
                }
                if (target.IsAlive && RecastWindow > 0f)
                {
                    RecastTargetId = target.Id;
                    RecastRemaining = RecastWindow;
                }
            }
        }

        internal void ConsumeRecast()
        {
            RecastRemaining = 0f;
            RecastTargetId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining <= 0f) return;
            RecastRemaining -= dt;
            var target = sim.GetUnit(RecastTargetId);
            if (RecastRemaining <= 1e-4f || target == null || !target.IsAlive)
                ConsumeRecast();
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (RecastOpen && RecastTargetId == targetId)
            {
                remainingSeconds = RecastRemaining;
                return true;
            }
            remainingSeconds = 0f;
            return false;
        }

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) =>
            RecastOpen && target != null && RecastTargetId == target.Id && LiShuwenTalents.HasGhostLunge(owner);

        internal override void OnEnemyDispelled(Unit owner, Unit dispelledTarget, bool strong)
        {
            if (!RecastOpen || dispelledTarget == null || RecastTargetId != dispelledTarget.Id) return;
            if (LiShuwenTalents.HasGhostLunge(owner)) return;
            ConsumeRecast();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void ResetSnapshotState() => ConsumeRecast();

        internal override bool HasSnapshotState => RecastRemaining > 0f || RecastTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write(RecastTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            RecastTargetId = r.ReadInt32();
            if (!(RecastRemaining >= 0f && RecastRemaining <= 60f)
                || RecastTargetId < -1 || (RecastTargetId >= 0 && sim.GetUnit(RecastTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenQ state.");
        }
    }

    /// <summary>
    /// Li Shuwen Q recast (li_shuwen_q_recast): K-BW D-style backdash (300u backwards keeping facing at 3000 u/s),
    /// then teleports in front of the Q-struck enemy facing them and lands a LVL 1 magical strike with stun.
    /// </summary>
    public sealed class LiShuwenQRecast : Ability
    {
        public const string Name = "li_shuwen_q_recast";

        public int CombatLevel { get; set; } = 1;
        public float BackdashDistance { get; private set; } = 300f;
        public float BackdashSpeed { get; private set; } = 3000f;
        public float ArriveOffset { get; private set; } = 100f;
        public float DamageMultiplier { get; private set; } = 1.8f;
        public float StunDuration { get; private set; } = 0.45f;
        public LiShuwenQ Primary { get; internal set; }

        public int PendingTargetId { get; private set; } = -1;
        public int TeleportSeq { get; private set; }
        public int HitSeq { get; private set; }
        public int LastHitTargetId { get; private set; } = -1;

        public static LiShuwenQRecast Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 6 && unit.Abilities[6] is LiShuwenQRecast q2)
                return q2;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenQRecast found) return found;
            return null;
        }

        public static LiShuwenQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenQRecast
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
                BackdashDistance = Kv1.Float(values, "backdash_distance", 300f),
                BackdashSpeed = Kv1.Float(values, "backdash_speed", 3000f),
                ArriveOffset = Kv1.Float(values, "arrive_offset", 100f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.8f),
                StunDuration = Kv1.Float(values, "stun_duration", 0.45f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) =>
            PendingTargetId >= 0 && target != null && PendingTargetId == target.Id && LiShuwenTalents.HasGhostLunge(owner);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastOpen
            && sim.GetUnit(Primary.RecastTargetId) is Unit t
            && t.IsAlive && t.IsTargetable && !t.IsHiddenByItem;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            int targetId = Primary != null ? Primary.RecastTargetId : -1;
            Primary?.ConsumeRecast();
            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            PendingTargetId = targetId;
            var backDir = -Simulation.SafeForward(caster);
            var dp = new DashParams
            {
                Duration = BackdashSpeed > 0f ? BackdashDistance / BackdashSpeed + 0.05f : 0.15f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + backDir * BackdashDistance, BackdashSpeed, dp);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            int targetId = PendingTargetId;
            PendingTargetId = -1;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned) return;

            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            var forward = Simulation.SafeForward(caster);
            var desired = victim.Position - forward * ArriveOffset;
            caster.Position = sim.FindClearSpace(caster, desired);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, forward, out _);
            Simulation.Face(caster, faceDir, instant: true);
            TeleportSeq++;

            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, victim);
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), faceDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Agility * DamageMultiplier));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * DamageMultiplier,
                multiTickOnRed2: true);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
            if (countered) return;

            LastHitTargetId = victim.Id;
            HitSeq++;
            if (victim.IsAlive && StunDuration > 0f)
                sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => PendingTargetId = -1;
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => PendingTargetId = -1;
        internal override void CancelActive(Simulation sim, Unit caster) => PendingTargetId = -1;
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            PendingTargetId = -1;
            TeleportSeq = 0;
            HitSeq = 0;
            LastHitTargetId = -1;
        }

        internal override bool HasSnapshotState => PendingTargetId >= 0 || TeleportSeq != 0 || HitSeq != 0 || LastHitTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingTargetId);
            w.Write(TeleportSeq);
            w.Write(HitSeq);
            w.Write(LastHitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingTargetId = r.ReadInt32();
            TeleportSeq = r.ReadInt32();
            HitSeq = r.ReadInt32();
            LastHitTargetId = r.ReadInt32();
            if (PendingTargetId < -1 || (PendingTargetId >= 0 && sim.GetUnit(PendingTargetId) == null)
                || TeleportSeq < 0 || HitSeq < 0
                || LastHitTargetId < -1 || (LastHitTargetId >= 0 && sim.GetUnit(LastHitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenQRecast state.");
        }
    }
}
