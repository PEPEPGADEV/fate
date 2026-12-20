using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen Q (li_shuwen_q — No Second Strike moved from G onto Q): steerable Bajiquan kata charge up to 2.0 s
    /// (press Q again during charge to launch early; narrows surrounding vision while extending an unobstructed forward
    /// cone). Launches a piercing fist thrust (LVL 2) that scales distance, speed, damage, and knockback,
    /// stops on contact to blast the struck enemy back (wall-slamming into impassable terrain for bonus damage
    /// and stun like W/E), and opens the 1 s Q2 recast (<see cref="LiShuwenQRecast"/>).
    /// With <see cref="LiShuwenTalents.GhostLunge"/>, Q dashes through buildings, stuns on hit, and makes Q2 undispellable
    /// while revealing the marked target. With <see cref="LiShuwenTalents.GrandmasterFlow"/>, Q grants AoE immunity
    /// (<see cref="Unit.IsDirectOnly"/>) during charge and dash.
    /// </summary>
    public sealed class LiShuwenQ : Ability
    {
        public const string Name = "li_shuwen_q";
        public const int CueWallHitBase = -1000;

        public int CombatLevel { get; set; } = 2;
        public float MinDashDistance { get; private set; } = 250f;
        public float MaxDashDistance { get; private set; } = 1650f;
        public float MinDashSpeed { get; private set; } = 2400f;
        public float MaxDashSpeed { get; private set; } = 4600f;
        public float HitRadius { get; private set; } = 130f;
        public float CollisionRadius { get; private set; } = 110f;
        public float MinDamageMultiplier { get; private set; } = 2.0f;
        public float MaxDamageMultiplier { get; private set; } = 5.5f;
        public float MinStunDuration { get; private set; } = 0.25f;
        public float MaxStunDuration { get; private set; } = 0.90f;
        public float MinKnockbackDistance { get; private set; } = 220f;
        public float MaxKnockbackDistance { get; private set; } = 850f;
        public float MinKnockbackDuration { get; private set; } = 0.18f;
        public float MaxKnockbackDuration { get; private set; } = 0.34f;
        public float WallStunDuration { get; private set; } = 1.25f;
        public float WallDamageMultiplier { get; private set; } = 2.0f;
        public float RecastWindow { get; private set; } = 1.0f;
        public float GhostRecastWindow { get; private set; } = 1.5f;
        public float VisionAroundMin { get; private set; } = 450f;
        public float VisionForwardMax { get; private set; } = 3600f;
        public float VisionConeInnerCos { get; private set; } = MathF.Cos(26f * MathF.PI / 180f);
        public float VisionConeOuterCos { get; private set; } = MathF.Cos(40f * MathF.PI / 180f);
        public LiShuwenQRecast Recast { get; internal set; }

        public float DashDistance => MaxDashDistance;
        public float DashSpeed => MaxDashSpeed;
        public float DamageMultiplier => MaxDamageMultiplier;

        public float RecastRemaining { get; private set; }
        public int RecastTargetId { get; private set; } = -1;
        public Vector2 RecastDashDir { get; private set; }
        public bool RecastOpen => RecastRemaining > 1e-4f && RecastTargetId >= 0;

        public static int EncodeHitCue(int targetId, float chargeFraction)
        {
            int pct = Math.Clamp((int)MathF.Round(chargeFraction * 100f), 0, 100);
            return (targetId & 63) | (pct << 6);
        }

        public static void DecodeHitCue(int secondaryId, out int targetId, out float chargeFraction)
        {
            targetId = secondaryId & 63;
            chargeFraction = Math.Clamp(((secondaryId >> 6) & 127) * 0.01f, 0f, 1f);
        }

        public static int EncodeWallHitCue(int targetId) => CueWallHitBase - (targetId & 63);

        public static bool TryDecodeWallHitCue(int secondaryId, out int targetId)
        {
            if (secondaryId <= CueWallHitBase)
            {
                targetId = (CueWallHitBase - secondaryId) & 63;
                return true;
            }
            targetId = -1;
            return false;
        }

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
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 2.0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 15.3f),
                MinDashDistance = Kv1.Float(values, "min_dash_distance", 250f),
                MaxDashDistance = Kv1.Float(values, "max_dash_distance", 1650f),
                MinDashSpeed = Kv1.Float(values, "min_dash_speed", 2400f),
                MaxDashSpeed = Kv1.Float(values, "max_dash_speed", 4600f),
                HitRadius = Kv1.Float(values, "hit_radius", 130f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 110f),
                MinDamageMultiplier = Kv1.Float(values, "min_damage_multiplier", 2.0f),
                MaxDamageMultiplier = Kv1.Float(values, "max_damage_multiplier", 5.5f),
                MinStunDuration = Kv1.Float(values, "min_stun_duration", 0.25f),
                MaxStunDuration = Kv1.Float(values, "max_stun_duration", 0.90f),
                MinKnockbackDistance = Kv1.Float(values, "min_knockback_distance", 220f),
                MaxKnockbackDistance = Kv1.Float(values, "max_knockback_distance", 850f),
                MinKnockbackDuration = Kv1.Float(values, "min_knockback_duration", 0.18f),
                MaxKnockbackDuration = Kv1.Float(values, "max_knockback_duration", 0.34f),
                WallStunDuration = Kv1.Float(values, "wall_stun_duration", 1.25f),
                WallDamageMultiplier = Kv1.Float(values, "wall_damage_multiplier", 2.0f),
                RecastWindow = Kv1.Float(values, "recast_window", 1.0f),
                GhostRecastWindow = Kv1.Float(values, "ghost_recast_window", 1.5f),
                VisionAroundMin = Kv1.Float(values, "vision_around_min", 450f),
                VisionForwardMax = Kv1.Float(values, "vision_forward_max", 3600f),
                VisionConeInnerCos = MathF.Cos(halfAngleDeg * MathF.PI / 180f),
                VisionConeOuterCos = MathF.Cos(MathF.Min(175f, halfAngleDeg + featherDeg) * MathF.PI / 180f),
            };
        }

        protected override float MinCastTime => 0f;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public float EffectiveWallDamageMultiplier(Unit caster) =>
            LiShuwenTalents.EffectiveWallDamageMultiplier(caster, WallDamageMultiplier);
        public float EffectiveWallStunDuration(Unit caster) =>
            LiShuwenTalents.EffectiveWallStunDuration(caster, WallStunDuration);
        public override float RangeHint => MaxDashDistance;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        public override bool SupportsHoldChargeRelease(Unit caster) => true;
        public override bool CastCountsUp => true;
        public override float CastDisplayValue(Unit caster) => Progress(caster) * CastTime;

        internal override bool IsDirectOnlyActive(Unit caster) =>
            LiShuwenTalents.HasGrandmasterFlow(caster)
            && (caster.Casting == this
                || (caster.Dash is DashState dash && dash.PendingEnd != DashEnd.Collide
                    && dash.AbilityIndex >= 0 && dash.AbilityIndex < caster.Abilities.Count
                    && caster.Abilities[dash.AbilityIndex] == this));

        public float Progress(Unit caster)
        {
            if (caster == null || CastTime <= 1e-4f) return 1f;
            return caster.CastRemaining <= 1e-4f ? 1f : Math.Clamp(1f - caster.CastRemaining / CastTime, 0f, 1f);
        }

        public float ChargeFromDash(DashState dash)
        {
            if (dash == null || MaxDashSpeed <= MinDashSpeed + 1e-3f) return 1f;
            return Math.Clamp((dash.Speed - MinDashSpeed) / (MaxDashSpeed - MinDashSpeed), 0f, 1f);
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (caster.Casting == this && caster.IsAlive && !caster.IsStunned) || base.CanUseInCurrentState(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting == this && caster.IsAlive && !caster.IsStunned)
            {
                sim.CompleteCast(caster, notifyReaction: true);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastOpen && Recast != null ? Recast : this;

        public float EffectiveRecastWindow(Unit caster) =>
            LiShuwenTalents.HasGhostLunge(caster) ? GhostRecastWindow : RecastWindow;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float window = EffectiveRecastWindow(caster);
            if (RecastOpen && window > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / window, 0f, 1f);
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
            profile = VisionProfile.Directional(around, forward, Simulation.SafeForward(owner), VisionConeInnerCos, VisionConeOuterCos,
                unobstructed: true, hideEnemyCone: LiShuwenTalents.HasLethalShadow(owner));
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float p = Progress(caster);
            var dir = Simulation.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);
            float dist = MinDashDistance + (MaxDashDistance - MinDashDistance) * p;
            float speed = MinDashSpeed + (MaxDashSpeed - MinDashSpeed) * p;
            var dp = new DashParams
            {
                Duration = speed > 0f ? dist / speed + 0.1f : 0.4f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel),
                StopOnHit = true,
                TerrainMode = LiShuwenTalents.HasGhostLunge(caster)
                    ? DashTerrainMode.PassThroughAndSettle
                    : DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * dist, speed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            float p = ChargeFromDash(dash);
            float mult = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * p;
            return LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Strength * mult);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float p = ChargeFromDash(caster.Dash);
            float mult = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * p;
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * mult,
                multiTickOnRed2: true, sourceAbility: this);
            bool countered = sim.WasHitCountered(caster, target, dealt);
            if (countered) return;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex: 0, position: target.Position,
                secondaryId: EncodeHitCue(target.Id, p));

            if (target.IsAlive)
            {
                if (LiShuwenTalents.HasGhostLunge(caster))
                {
                    float stunDur = MinStunDuration + (MaxStunDuration - MinStunDuration) * p;
                    if (stunDur > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, stunDur);
                }
                float kbDist = MinKnockbackDistance + (MaxKnockbackDistance - MinKnockbackDistance) * p;
                float kbDur = MinKnockbackDuration + (MaxKnockbackDuration - MinKnockbackDuration) * p;
                if (kbDist > 0f && kbDur > 0f)
                    LiShuwenTalents.ApplyScaledKnockback(sim, target, caster, Simulation.SafeForward(caster), kbDist, kbDur,
                        height: 0f, isDirect: true, source: this);
                float recastWindow = EffectiveRecastWindow(caster);
                if (recastWindow > 0f)
                {
                    RecastTargetId = target.Id;
                    RecastRemaining = recastWindow;
                    RecastDashDir = Simulation.SafeForward(caster);
                }
            }
        }

        internal static bool TryApplyLiShuwenWallSlam(
            Simulation sim,
            Unit caster,
            Unit target,
            Ability sourceAbility,
            float wallStunDuration,
            float wallDamageMultiplier,
            Vector2? attackOrigin = null,
            bool forceBackstab = false)
        {
            if (sim == null || caster == null || target == null || !target.IsAlive) return false;
            if (wallStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, wallStunDuration, isDirect: false);
            if (wallDamageMultiplier > 0f)
                LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * wallDamageMultiplier,
                    isDirect: false, attackOrigin: attackOrigin, sourceAbility: sourceAbility, forceBackstab: forceBackstab);
            return true;
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!target.IsAlive) return;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex: 0, position: target.Position,
                secondaryId: EncodeWallHitCue(target.Id));
            TryApplyLiShuwenWallSlam(sim, caster, target, this,
                EffectiveWallStunDuration(caster), EffectiveWallDamageMultiplier(caster));
        }

        internal void ConsumeRecast()
        {
            RecastRemaining = 0f;
            RecastTargetId = -1;
            RecastDashDir = default;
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

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (!RecastOpen || dispelledTarget == null || RecastTargetId != dispelledTarget.Id) return;
            if (LiShuwenTalents.HasGhostLunge(owner)) return;
            ConsumeRecast();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void ResetSnapshotState() => ConsumeRecast();

        internal override bool HasSnapshotState => RecastRemaining > 0f || RecastTargetId >= 0 || RecastDashDir.LengthSquared() > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write(RecastTargetId);
            w.Write(RecastDashDir.X);
            w.Write(RecastDashDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            RecastTargetId = r.ReadInt32();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            if (!(RecastRemaining >= 0f && RecastRemaining <= 60f)
                || RecastTargetId < -1 || (RecastTargetId >= 0 && sim.GetUnit(RecastTargetId) == null)
                || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad LiShuwenQ state.");
            var d = new Vector2(dx, dy);
            RecastDashDir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : default;
        }
    }

    /*
    // Legacy LiShuwenQ (crane-stance 0.8s piercing dash with 200u HitOvershoot) — commented out per request;
    // replaced above by chargeable G-to-Q (max 2.0s charge) while keeping LiShuwenQRecast (Q2) active below.
    // Original Execute: fixed 0.8s cast -> 750u @ 2500u/s LVL 1 dash (StopOnHit=false), OnDashHit shortened
    // dash.Destination to targetAlong + HitOvershoot (200u) and opened RecastRemaining = 3s.
    */

    /// <summary>
    /// Li Shuwen Q recast (li_shuwen_q_recast): K-BW D-style backdash (300u backwards keeping facing at 3000 u/s),
    /// then teleports in front of the Q-struck enemy facing them and lands a LVL 1 magical strike with stun.
    /// </summary>
    public sealed class LiShuwenQRecast : Ability
    {
        public const string Name = "li_shuwen_q_recast";

        public int CombatLevel { get; set; } = 0;
        public float BackdashDistance { get; private set; } = 300f;
        public float BackdashSpeed { get; private set; } = 3000f;
        public float ArriveOffset { get; private set; } = 100f;
        public float DamageMultiplier { get; private set; } = 1.0f;
        public float StunDuration { get; private set; } = 0.45f;
        public LiShuwenQ Primary { get; internal set; }

        public int PendingTargetId { get; private set; } = -1;
        public Vector2 PendingDashDir { get; private set; }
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
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 0f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
                BackdashDistance = Kv1.Float(values, "backdash_distance", 300f),
                BackdashSpeed = Kv1.Float(values, "backdash_speed", 3000f),
                ArriveOffset = Kv1.Float(values, "arrive_offset", 100f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.0f),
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
            var dashDir = Primary != null && Primary.RecastDashDir.LengthSquared() > 1e-6f
                ? Primary.RecastDashDir
                : Simulation.SafeForward(caster);
            Primary?.ConsumeRecast();
            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            PendingTargetId = targetId;
            PendingDashDir = dashDir;
            InterruptQweKnockback(sim, victim);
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
            if (caster.Dash == null) { PendingTargetId = -1; PendingDashDir = default; }
        }

        static void InterruptQweKnockback(Simulation sim, Unit victim)
        {
            if (victim?.Knockback is not KnockbackState kb) return;
            var owner = sim.GetUnit(kb.ClockOwnerId);
            if (owner != null && kb.SourceAbilityIndex >= 0 && kb.SourceAbilityIndex < owner.Abilities.Count
                && owner.Abilities[kb.SourceAbilityIndex] is LiShuwenQ or LiShuwenW or LiShuwenE)
            {
                victim.Knockback = null;
                sim.SettleUnit(victim);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            int targetId = PendingTargetId;
            var qDir = PendingDashDir.LengthSquared() > 1e-6f
                ? Vector2.Normalize(PendingDashDir)
                : Simulation.SafeForward(caster);
            PendingTargetId = -1;
            PendingDashDir = default;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned) return;

            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            InterruptQweKnockback(sim, victim);

            // With Red #1 (LethalShadow), teleport directly behind the enemy's back for x2 backstab;
            // otherwise teleport to the far side of the enemy along the Q dash direction (+qDir).
            var offsetDir = LiShuwenTalents.HasLethalShadow(caster)
                ? -Simulation.SafeForward(victim)
                : qDir;
            caster.Position = LiShuwenR.FindTeleportSpot(sim, caster, victim, offsetDir, ArriveOffset);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, -offsetDir, out _);
            Simulation.Face(caster, faceDir, instant: true);
            TeleportSeq++;

            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, victim);
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), faceDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Strength * DamageMultiplier), attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Strength * DamageMultiplier,
                multiTickOnRed2: true, sourceAbility: this);
            bool countered = sim.WasHitCountered(caster, victim, dealt);
            if (countered) return;

            LastHitTargetId = victim.Id;
            HitSeq++;
            if (victim.IsAlive && StunDuration > 0f)
                sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) { PendingTargetId = -1; PendingDashDir = default; }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) { PendingTargetId = -1; PendingDashDir = default; }
        internal override void CancelActive(Simulation sim, Unit caster) { PendingTargetId = -1; PendingDashDir = default; }
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            PendingTargetId = -1;
            PendingDashDir = default;
            TeleportSeq = 0;
            HitSeq = 0;
            LastHitTargetId = -1;
        }

        internal override bool HasSnapshotState => PendingTargetId >= 0 || PendingDashDir.LengthSquared() > 0f || TeleportSeq != 0 || HitSeq != 0 || LastHitTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingTargetId);
            w.Write(PendingDashDir.X);
            w.Write(PendingDashDir.Y);
            w.Write(TeleportSeq);
            w.Write(HitSeq);
            w.Write(LastHitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingTargetId = r.ReadInt32();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            TeleportSeq = r.ReadInt32();
            HitSeq = r.ReadInt32();
            LastHitTargetId = r.ReadInt32();
            if (PendingTargetId < -1 || (PendingTargetId >= 0 && sim.GetUnit(PendingTargetId) == null)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || TeleportSeq < 0 || HitSeq < 0
                || LastHitTargetId < -1 || (LastHitTargetId >= 0 && sim.GetUnit(LastHitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenQRecast state.");
            var d = new Vector2(dx, dy);
            PendingDashDir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : default;
        }
    }
}
