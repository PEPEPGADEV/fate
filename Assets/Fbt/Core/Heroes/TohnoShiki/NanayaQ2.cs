using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaQ2Phase : byte
    {
        None = 0,
        Dash = 1,
        Hit1Slide = 2,
        AirFollow = 3,
        SlamRecover = 4,
    }

    /// <summary>
    /// Pure Nanaya post-W Q follow-up (<c>nanaya_q2</c>, ported 1-to-1 from WC3 <c>QY_Q2</c> no-stack +
    /// <c>QY_Q2_Duang</c>): 0.18 s windup -> 1000 u LVL 2 stop-on-hit dash -> 3-hit aerial combo
    /// (Hit 1 ground slide -> Hit 2 parabolic knockup + aerial follow -> Hit 3 downward slam +
    /// caster back-hop descent &amp; landing crouch).
    /// </summary>
    public sealed class NanayaQ2 : Ability
    {
        public const string Name = "nanaya_q2";
        public const int CueCastWindup = 1;
        public const int CueDashStart = 2;
        public const int CueHit1 = 3;
        public const int CueHit2 = 4;
        public const int CueHit3 = 5;
        public const int CueVictimSlamLand = 6;
        public const int CueLandPose = 7;

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 1000f;
        public float DashSpeedMsMult { get; private set; } = 8.2f;
        public float DashMinSpeed { get; private set; } = 2200f;
        public float DashMaxSpeed { get; private set; } = 3800f;
        public float DashMaxDuration { get; private set; } = 0.65f;
        public float DashHitRadius { get; private set; } = 155f;
        public float CollisionRadius { get; private set; } = 95f;

        public float Hit1DamageMult { get; private set; } = 0.60f;
        public float Hit2DamageMult { get; private set; } = 0.80f;
        public float Hit3DamageMult { get; private set; } = 1.00f;
        public float Hit1StunDuration { get; private set; } = 0f;
        public float Hit2StunDuration { get; private set; } = 0f;
        public float Hit3StunDuration { get; private set; } = 0f;

        public float CasterOffset { get; private set; } = 130f;
        public float Hit1SlideDistance { get; private set; } = 80f;
        public float Hit1SlideDuration { get; private set; } = 0.16f;
        public float Hit2Time { get; private set; } = 0.16f;
        public float LaunchDistance { get; private set; } = 320f;
        public float LaunchDuration { get; private set; } = 1.20f;
        public float LaunchHeight { get; private set; } = 400f;
        public float Hit3Time { get; private set; } = 0.66f;
        public float SlamDistance { get; private set; } = 280f;
        public float SlamDuration { get; private set; } = 0.10f;
        public float CasterBackDistance { get; private set; } = 190f;
        public float CasterBackDuration { get; private set; } = 0.20f;
        public float LandPoseTime { get; private set; } = 0.94f;
        public float FinishTime { get; private set; } = 1.00f;
        public float MaxFollowLeash { get; private set; } = 680f;

        public NanayaQ2Phase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public int TargetId { get; internal set; } = -1;
        public Vector2 StrikeDir { get; internal set; } = Vector2.UnitX;
        public float VictimSlamStartHeight { get; internal set; }
        public float VictimSlamHeight { get; internal set; }
        public bool VictimSlamLanded { get; internal set; }
        public bool LandPoseEmitted { get; internal set; }
        public Vector2 BackStartPos { get; internal set; }
        public Vector2 BackEndPos { get; internal set; }

        public bool IsActive => Phase != NanayaQ2Phase.None;

        public static NanayaQ2 Of(Unit unit) => unit?.FindAbility<NanayaQ2>();

        public static NanayaQ2 FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float minSpeed = Math.Max(400f, Kv1.Float(values, "dash_min_speed", 2200f));
            float maxSpeed = Math.Max(minSpeed, Kv1.Float(values, "dash_max_speed", 3800f));
            return new NanayaQ2
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.18f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
                DashDistance = Math.Max(150f, Kv1.Float(values, "dash_distance", 1000f)),
                DashSpeedMsMult = Math.Max(0.5f, Kv1.Float(values, "dash_speed_ms_mult", 8.2f)),
                DashMinSpeed = minSpeed,
                DashMaxSpeed = maxSpeed,
                DashMaxDuration = Math.Max(0.10f, Kv1.Float(values, "dash_max_duration", 0.65f)),
                DashHitRadius = Math.Max(40f, Kv1.Float(values, "dash_hit_radius", 155f)),
                CollisionRadius = Math.Max(30f, Kv1.Float(values, "collision_radius", 95f)),
                Hit1DamageMult = Math.Max(0f, Kv1.Float(values, "hit1_damage_mult", 0.60f)),
                Hit2DamageMult = Math.Max(0f, Kv1.Float(values, "hit2_damage_mult", 0.80f)),
                Hit3DamageMult = Math.Max(0f, Kv1.Float(values, "hit3_damage_mult", 1.00f)),
                Hit1StunDuration = Math.Max(0f, Kv1.Float(values, "hit1_stun_duration", 0f)),
                Hit2StunDuration = Math.Max(0f, Kv1.Float(values, "hit2_stun_duration", 0f)),
                Hit3StunDuration = Math.Max(0f, Kv1.Float(values, "hit3_stun_duration", 0f)),
                CasterOffset = Math.Max(40f, Kv1.Float(values, "caster_offset", 130f)),
                Hit1SlideDistance = Math.Max(0f, Kv1.Float(values, "hit1_slide_distance", 80f)),
                Hit1SlideDuration = Math.Max(0.04f, Kv1.Float(values, "hit1_slide_duration", 0.16f)),
                Hit2Time = Math.Max(0.06f, Kv1.Float(values, "hit2_time", 0.16f)),
                LaunchDistance = Math.Max(40f, Kv1.Float(values, "launch_distance", 320f)),
                LaunchDuration = Math.Max(0.20f, Kv1.Float(values, "launch_duration", 1.20f)),
                LaunchHeight = Math.Max(60f, Kv1.Float(values, "launch_height", 400f)),
                Hit3Time = Math.Max(0.25f, Kv1.Float(values, "hit3_time", 0.66f)),
                SlamDistance = Math.Max(40f, Kv1.Float(values, "slam_distance", 280f)),
                SlamDuration = Math.Max(0.04f, Kv1.Float(values, "slam_duration", 0.10f)),
                CasterBackDistance = Math.Max(20f, Kv1.Float(values, "caster_back_distance", 190f)),
                CasterBackDuration = Math.Max(0.06f, Kv1.Float(values, "caster_back_duration", 0.20f)),
                LandPoseTime = Math.Max(0.75f, Kv1.Float(values, "land_pose_time", 0.94f)),
                FinishTime = Math.Max(0.85f, Kv1.Float(values, "finish_time", 1.00f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster) ? null : caster?.FindAbility<TohnoShikiQ>();

        public float RawHit1Damage(Unit caster) => (caster?.Agility ?? 0f) * Hit1DamageMult;
        public float RawHit2Damage(Unit caster) => (caster?.Agility ?? 0f) * Hit2DamageMult;
        public float RawHit3Damage(Unit caster) => (caster?.Agility ?? 0f) * Hit3DamageMult;
        public float RawTotalDamage(Unit caster) => RawHit1Damage(caster) + RawHit2Damage(caster) + RawHit3Damage(caster);

        public float EffectiveDashSpeed(Unit caster) =>
            Math.Clamp((caster?.CurrentMoveSpeed ?? 340f) * DashSpeedMsMult * TohnoShikiD.NanayaDashSpeedMultiplier(caster), DashMinSpeed, DashMaxSpeed);

        internal override bool PreservesAirArcOnWallHit => true;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;

        internal override bool BlocksActions(Unit caster) =>
            Phase == NanayaQ2Phase.Hit1Slide
            || Phase == NanayaQ2Phase.AirFollow
            || Phase == NanayaQ2Phase.SlamRecover;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase == NanayaQ2Phase.SlamRecover && !VictimSlamLanded && unit != null && unit.Id == TargetId)
                return Math.Max(0f, VictimSlamHeight);
            return 0f;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var nw = NanayaW.Of(caster);
            if (nw != null && nw.PostWWindowRemaining > 1e-4f
                && TohnoShikiD.HasNanayaFollowUps(caster) && TohnoShikiD.IsNanayaStance(caster))
            {
                remainingSeconds = nw.PostWWindowRemaining;
                return Math.Clamp(nw.PostWWindowRemaining / Math.Max(0.1f, nw.PostWWindowDuration), 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive
                || !TohnoShikiD.HasNanayaFollowUps(caster) || !TohnoShikiD.IsNanayaStance(caster))
                return false;
            var nw = NanayaW.Of(caster);
            if (nw == null || nw.PostWWindowRemaining <= 1e-4f)
                return false;
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, CueCastWindup, caster.Position);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive
                || !TohnoShikiD.HasNanayaFollowUps(caster) || !TohnoShikiD.IsNanayaStance(caster))
                return;

            NanayaW.Of(caster)?.ConsumePostWWindow();

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            ResetActiveState();
            Phase = NanayaQ2Phase.Dash;
            StrikeDir = dir;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashMaxDuration,
                HitRadius = DashHitRadius,
                ForwardRadius = 45f,
                FrontOnly = false,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };

            sim.StartDash(caster, this, caster.Position + dir * DashDistance, EffectiveDashSpeed(caster), dp);
            if (caster.Dash == null)
            {
                ResetActiveState();
                return;
            }

            EmitCue(sim, caster, CueDashStart, caster.Position);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            Phase == NanayaQ2Phase.Dash
                ? sim.EstimateHitDamage(caster, target, RawHit1Damage(caster), magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Phase != NanayaQ2Phase.Dash || sim == null || caster == null || target == null)
                return;

            var dir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, dir, instant: true);
            StrikeDir = dir;

            float raw = RawHit1Damage(caster);
            bool countered = false;
            if (sim.IsAuthority)
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, raw);
                countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
                if (!countered && dealt > 0f)
                    TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
                if (!countered && target.IsAlive)
                {
                    if (Hit1StunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, Hit1StunDuration);
                    if (target.IsAlive && Hit1SlideDistance > 0f && Hit1SlideDuration > 0f)
                        sim.ApplyKnockback(target, caster, dir, Hit1SlideDistance, Hit1SlideDuration, source: this);
                }
            }

            EmitCue(sim, caster, CueHit1, target.Position);

            if (countered || !caster.IsAlive || caster.IsStunned || !target.IsAlive
                || target.IsComboProtected || target.IsProtected || target.IsHiddenFromMap)
            {
                ResetActiveState();
                return;
            }

            Phase = NanayaQ2Phase.Hit1Slide;
            Timer = 0f;
            TargetId = target.Id;
            SnapCasterInFrontOfTarget(sim, caster, target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase == NanayaQ2Phase.Dash && reason != DashEnd.Hit)
                ResetActiveState();
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == NanayaQ2Phase.None || Phase == NanayaQ2Phase.Dash)
                return;

            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned)
            {
                ResetActiveState();
                return;
            }

            Timer += dt;

            if (Phase == NanayaQ2Phase.Hit1Slide || Phase == NanayaQ2Phase.AirFollow)
            {
                var target = sim.GetUnit(TargetId);
                if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.IsComboProtected
                    || Vector2.Distance(caster.Position, target.Position) > MaxFollowLeash)
                {
                    ResetActiveState();
                    return;
                }

                SnapCasterInFrontOfTarget(sim, caster, target);

                if (Phase == NanayaQ2Phase.Hit1Slide && Timer + 1e-5f >= Hit2Time)
                {
                    DeliverHit2Launch(sim, caster, target);
                    return;
                }

                if (Phase == NanayaQ2Phase.AirFollow && Timer + 1e-5f >= Hit3Time)
                {
                    DeliverHit3Slam(sim, caster, target);
                    return;
                }
                return;
            }

            if (Phase == NanayaQ2Phase.SlamRecover)
            {
                float sinceSlam = Math.Max(0f, Timer - Hit3Time);

                // Smooth caster back-hop descent over CasterBackDuration (0.66s..0.86s).
                if (CasterBackDuration > 1e-4f)
                {
                    float bu = Math.Clamp(sinceSlam / CasterBackDuration, 0f, 1f);
                    var desired = Vector2.Lerp(BackStartPos, BackEndPos, bu);
                    caster.Position = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, desired, out var safePos)
                        ? safePos
                        : desired;
                }

                // Linear victim Z slam descent over SlamDuration (0.66s..0.76s).
                if (!VictimSlamLanded)
                {
                    float su = SlamDuration > 1e-4f ? Math.Clamp(sinceSlam / SlamDuration, 0f, 1f) : 1f;
                    VictimSlamHeight = Math.Max(0f, VictimSlamStartHeight * (1f - su));
                    if (su >= 1f - 1e-4f)
                    {
                        VictimSlamLanded = true;
                        VictimSlamHeight = 0f;
                        var victim = sim.GetUnit(TargetId);
                        if (victim != null && victim.IsAlive)
                            EmitCue(sim, caster, CueVictimSlamLand, victim.Position);
                    }
                }

                if (!LandPoseEmitted && Timer + 1e-5f >= LandPoseTime)
                {
                    LandPoseEmitted = true;
                    EmitCue(sim, caster, CueLandPose, caster.Position);
                }

                if (Timer + 1e-5f >= FinishTime)
                    ResetActiveState();
            }
        }

        void DeliverHit2Launch(Simulation sim, Unit caster, Unit target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, dir, instant: true);
            StrikeDir = dir;

            float raw = RawHit2Damage(caster);
            bool countered = false;
            if (sim.IsAuthority)
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, raw);
                countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
                if (!countered && dealt > 0f)
                    TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
                if (!countered && target.IsAlive)
                {
                    if (Hit2StunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, Hit2StunDuration);
                    if (target.IsAlive && LaunchDuration > 0f)
                        sim.ApplyKnockback(target, caster, dir, LaunchDistance, LaunchDuration, height: LaunchHeight, source: this);
                }
            }

            EmitCue(sim, caster, CueHit2, target.Position);

            if (countered || !caster.IsAlive || caster.IsStunned || !target.IsAlive)
            {
                ResetActiveState();
                return;
            }

            Phase = NanayaQ2Phase.AirFollow;
        }

        void DeliverHit3Slam(Simulation sim, Unit caster, Unit target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, dir, instant: true);
            StrikeDir = dir;

            float startZ = sim.UnitHeight(target);
            float raw = RawHit3Damage(caster);
            bool countered = false;
            if (sim.IsAuthority)
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, raw);
                countered = raw > 0f && sim.WasHitCountered(caster, target, dealt);
                if (!countered && dealt > 0f)
                    TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
                if (!countered && target.IsAlive)
                {
                    if (Hit3StunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, Hit3StunDuration);
                    if (target.IsAlive && SlamDistance > 0f && SlamDuration > 0f)
                        sim.ApplyKnockback(target, caster, dir, SlamDistance, SlamDuration, height: 0f, source: this);
                }
            }

            VictimSlamStartHeight = countered ? 0f : Math.Max(0f, startZ);
            VictimSlamHeight = VictimSlamStartHeight;
            VictimSlamLanded = VictimSlamStartHeight <= 1e-2f;

            EmitCue(sim, caster, CueHit3, target.Position);

            if (!caster.IsAlive || caster.IsStunned)
            {
                ResetActiveState();
                return;
            }

            BackStartPos = caster.Position;
            var desiredBack = caster.Position - dir * CasterBackDistance;
            BackEndPos = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, desiredBack, out var safeBack)
                ? safeBack
                : desiredBack;
            LandPoseEmitted = false;
            Phase = NanayaQ2Phase.SlamRecover;
        }

        void SnapCasterInFrontOfTarget(Simulation sim, Unit caster, Unit target)
        {
            // Keep caster on the original attacker side (-StrikeDir) so fast dash contact never flips Nanaya 180°.
            var sideDir = StrikeDir.LengthSquared() > 1e-6f
                ? -Vector2.Normalize(StrikeDir)
                : Simulation.SafeDirection(target.Position, caster.Position, -Vector2.UnitX, out _);
            var desired = target.Position + sideDir * CasterOffset;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (!sim.Nav.TraceDashSegment(target.Position, desired, out var safe))
                    desired = safe;
                desired = sim.SettleOnNav(desired);
            }
            caster.Position = desired;
            var faceTarget = Simulation.SafeDirection(caster.Position, target.Position, StrikeDir, out _);
            Simulation.Face(caster, faceTarget, instant: true);
            StrikeDir = faceTarget;
        }

        void ResetActiveState()
        {
            Phase = NanayaQ2Phase.None;
            Timer = 0f;
            TargetId = -1;
            StrikeDir = Vector2.UnitX;
            VictimSlamStartHeight = 0f;
            VictimSlamHeight = 0f;
            VictimSlamLanded = false;
            LandPoseEmitted = false;
            BackStartPos = default;
            BackEndPos = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ResetActiveState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetActiveState();
        internal override void CancelActive(Simulation sim, Unit caster) => ResetActiveState();

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && Phase != NanayaQ2Phase.None)
                ResetActiveState();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetActiveState();

        internal override bool HasSnapshotState =>
            Phase != NanayaQ2Phase.None || TargetId != -1 || Timer != 0f;

        internal override void ResetSnapshotState() => ResetActiveState();

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(TargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
            w.Write(VictimSlamStartHeight);
            w.Write(VictimSlamHeight);
            w.Write(VictimSlamLanded);
            w.Write(LandPoseEmitted);
            w.Write(BackStartPos.X);
            w.Write(BackStartPos.Y);
            w.Write(BackEndPos.X);
            w.Write(BackEndPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            float timer = r.ReadSingle();
            int targetId = r.ReadInt32();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float slamStart = r.ReadSingle();
            float slamH = r.ReadSingle();
            bool slamLanded = r.ReadBoolean();
            bool landPose = r.ReadBoolean();
            var backStart = new Vector2(r.ReadSingle(), r.ReadSingle());
            var backEnd = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (phase > (byte)NanayaQ2Phase.SlamRecover
                || !float.IsFinite(timer) || timer < 0f || timer > 10f
                || (targetId != -1 && sim.GetUnit(targetId) == null)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f
                || !float.IsFinite(slamStart) || slamStart < 0f || slamStart > 2000f
                || !float.IsFinite(slamH) || slamH < 0f || slamH > 2000f
                || !Simulation.IsFinite(backStart) || !Simulation.IsFinite(backEnd))
            {
                throw new InvalidDataException("Bad NanayaQ2 state.");
            }

            Phase = (NanayaQ2Phase)phase;
            Timer = timer;
            TargetId = targetId;
            StrikeDir = Vector2.Normalize(dir);
            VictimSlamStartHeight = slamStart;
            VictimSlamHeight = slamH;
            VictimSlamLanded = slamLanded;
            LandPoseEmitted = landPose;
            BackStartPos = backStart;
            BackEndPos = backEnd;
        }
    }
}
