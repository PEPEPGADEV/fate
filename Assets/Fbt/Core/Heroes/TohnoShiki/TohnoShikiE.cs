using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TohnoEPhase : byte
    {
        None = 0,
        LaunchWindup = 1,
        WaitingPeak = 2,
        AirWindup = 3,
        Slamming = 4,
        Falling = 5,
    }

    /// <summary>
    /// Tohno Shiki E (<c>tohno_shiki_e</c>): unit-targeted LVL 2 launch into the air followed by an
    /// aerial leap to the target's apex, downward slam back to the ground, and a short back-hop descent.
    /// When cast outside melee <see cref="CastRange"/> (up to <see cref="RunUpRange"/>), performs a
    /// homing LVL 2 run-up dash (matching <c>jo_fbt YY_E</c>) and transitions directly into the launch strike on contact.
    /// </summary>
    public sealed class TohnoShikiE : Ability
    {
        public const string Name = "tohno_shiki_e";
        public const int CueLaunch = 1;
        public const int CueAirLeap = 2;
        public const int CueSlam = 3;
        public const int CueGroundImpact = 4;
        public const int CueRunUp = 5;

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; } = 130f;
        public float CastLeashBonus { get; private set; } = 50f;
        public float RunUpRange { get; private set; } = 600f;
        public float RunUpMaxDistance { get; private set; } = 800f;
        public float RunUpSpeed { get; private set; } = 2275f;
        public float RunUpMaxDuration { get; private set; } = 0.45f;
        public float RunUpHitRadius { get; private set; } = 100f;
        public float RunUpCollisionRadius { get; private set; } = 90f;
        public float LaunchWindupDuration { get; private set; } = 0.26f;
        public float LaunchDamageMult { get; private set; } = 1.25f;
        public float LaunchStunDuration { get; private set; } = 0.55f;
        public float LaunchDistance { get; private set; } = 145f;
        public float LaunchDuration { get; private set; } = 0.72f;
        public float LaunchHeight { get; private set; } = 185f;
        public float PeakWaitDuration { get; private set; } = 0.34f;
        public float FollowupMaxReach { get; private set; } = 520f;
        public float AirWindupDuration { get; private set; } = 0.20f;
        public float AirCasterOffset { get; private set; } = 85f;
        public float AirCasterHeightBonus { get; private set; } = 45f;
        public float SlamDamageMult { get; private set; } = 1.85f;
        public float SlamStunDuration { get; private set; } = 0.35f;
        public float SlamDistance { get; private set; } = 105f;
        public float SlamDuration { get; private set; } = 0.12f;
        public float FallDuration { get; private set; } = 0.24f;
        public float FallBackDistance { get; private set; } = 80f;

        public TohnoEPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public int TargetId { get; internal set; } = -1;
        public Vector2 SlamDir { get; internal set; } = Vector2.UnitX;
        public float CasterHeight { get; internal set; }
        public float TargetSlamStartHeight { get; internal set; }
        public float TargetSlamHeight { get; internal set; }
        public float FallStartHeight { get; internal set; }
        public Vector2 FallStartPos { get; internal set; }
        public Vector2 FallEndPos { get; internal set; }
        public bool InterruptedFall { get; internal set; }

        public static TohnoShikiE Of(Unit unit) => unit?.FindAbility<TohnoShikiE>();

        public static TohnoShikiE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new TohnoShikiE
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0.02f, Kv1.Float(values, "custom_cast_time", 0.10f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 10.0f)),
                CastRange = Math.Max(60f, Kv1.Float(values, "cast_range", 130f)),
                CastLeashBonus = Math.Max(0f, Kv1.Float(values, "cast_leash_bonus", 50f)),
                RunUpRange = Math.Max(130f, Kv1.Float(values, "run_up_range", 600f)),
                RunUpMaxDistance = Math.Max(180f, Kv1.Float(values, "run_up_max_distance", 800f)),
                RunUpSpeed = Math.Max(400f, Kv1.Float(values, "run_up_speed", 2275f)),
                RunUpMaxDuration = Math.Max(0.10f, Kv1.Float(values, "run_up_max_duration", 0.45f)),
                RunUpHitRadius = Math.Max(30f, Kv1.Float(values, "run_up_hit_radius", 100f)),
                RunUpCollisionRadius = Math.Max(20f, Kv1.Float(values, "run_up_collision_radius", 90f)),
                LaunchWindupDuration = Math.Max(0f, Kv1.Float(values, "launch_windup_duration", 0.26f)),
                LaunchDamageMult = Math.Max(0f, Kv1.Float(values, "launch_damage_mult", 1.25f)),
                LaunchStunDuration = Math.Max(0f, Kv1.Float(values, "launch_stun_duration", 0.55f)),
                LaunchDistance = Math.Max(0f, Kv1.Float(values, "launch_distance", 145f)),
                LaunchDuration = Math.Max(0.05f, Kv1.Float(values, "launch_duration", 0.72f)),
                LaunchHeight = Math.Max(0f, Kv1.Float(values, "launch_height", 185f)),
                PeakWaitDuration = Math.Max(0.02f, Kv1.Float(values, "peak_wait_duration", 0.34f)),
                FollowupMaxReach = Math.Max(100f, Kv1.Float(values, "followup_max_reach", 520f)),
                AirWindupDuration = Math.Max(0.02f, Kv1.Float(values, "air_windup_duration", 0.20f)),
                AirCasterOffset = Math.Max(0f, Kv1.Float(values, "air_caster_offset", 85f)),
                AirCasterHeightBonus = Math.Clamp(Kv1.Float(values, "air_caster_height_bonus", 45f), -120f, 150f),
                SlamDamageMult = Math.Max(0f, Kv1.Float(values, "slam_damage_mult", 1.85f)),
                SlamStunDuration = Math.Max(0f, Kv1.Float(values, "slam_stun_duration", 0.35f)),
                SlamDistance = Math.Max(0f, Kv1.Float(values, "slam_distance", 105f)),
                SlamDuration = Math.Max(0.02f, Kv1.Float(values, "slam_duration", 0.12f)),
                FallDuration = Math.Max(0.02f, Kv1.Float(values, "fall_duration", 0.24f)),
                FallBackDistance = Math.Max(0f, Kv1.Float(values, "fall_back_distance", 80f)),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => Math.Max(CastRange, RunUpRange);
        public override float RangeHint => Math.Max(CastRange, RunUpRange);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsTrueTohno(caster) ? null : caster?.FindAbility<NanayaE>();

        internal override bool PreservesAirArcOnWallHit => true;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;
        internal override bool IsDirectDashHitFor(DashState dash, int targetId) =>
            dash != null && dash.TargetUnitId == targetId;

        public bool NeedsRunUp(Simulation sim, Unit caster, Unit target)
        {
            if (caster == null || target == null) return false;
            var seen = sim != null ? sim.SeenPosition(caster, target) : target.Position;
            return Vector2.Distance(caster.Position, seen) > CastRange + 15f;
        }

        public float RawLaunchDamage(Unit caster) => (caster?.Agility ?? 0f) * LaunchDamageMult;
        public float RawSlamDamage(Unit caster) => (caster?.Agility ?? 0f) * SlamDamageMult;
        public float RawTotalDamage(Unit caster) => RawLaunchDamage(caster) + RawSlamDamage(caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var u = target.Unit;
            if (u == null || !u.IsAlive || !sim.CanHitEnemy(caster, u, isDirect: true))
                return false;
            float dist = Vector2.Distance(caster.Position, sim.SeenPosition(caster, u));
            if (caster.IsRooted)
                return dist <= CastRange + CastLeashBonus;
            return dist <= Math.Max(CastRange + CastLeashBonus, RunUpMaxDistance);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var u = caster.CastTarget.Unit;
            var aimPos = u != null ? sim.SeenPosition(caster, u) : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        internal override bool BlocksActions(Unit caster) =>
            Phase == TohnoEPhase.LaunchWindup
            || Phase == TohnoEPhase.WaitingPeak
            || Phase == TohnoEPhase.AirWindup
            || Phase == TohnoEPhase.Slamming
            || (Phase == TohnoEPhase.Falling && !InterruptedFall);

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase == TohnoEPhase.None || unit == null) return 0f;
            if (unit == owner) return Math.Max(0f, CasterHeight);
            if (Phase == TohnoEPhase.Slamming && unit.Id == TargetId) return Math.Max(0f, TargetSlamHeight);
            return 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var enemy = target.Unit;
            if (enemy == null || !enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: true))
                return;

            var seen = sim.SeenPosition(caster, enemy);
            float dist = Vector2.Distance(caster.Position, seen);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            bool useMelee = dist <= CastRange + 15f || (caster.IsRooted && dist <= CastRange + CastLeashBonus);
            if (!useMelee)
            {
                if (caster.IsRooted || dist > Math.Max(CastRange + CastLeashBonus, RunUpMaxDistance))
                    return;

                var dest = enemy.Position;
                if (Vector2.DistanceSquared(caster.Position, dest) <= 1f)
                    dest = caster.Position + dir * 2f;

                int dashLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int dashClampDelta);
                var dp = new DashParams
                {
                    Duration = RunUpMaxDuration,
                    HitRadius = RunUpHitRadius,
                    ForwardRadius = 40f,
                    FrontOnly = false,
                    CollisionRadius = RunUpCollisionRadius,
                    Level = dashLevel,
                    LevelClampDelta = (sbyte)Math.Clamp(dashClampDelta, sbyte.MinValue, sbyte.MaxValue),
                    StopOnHit = true,
                    TerrainMode = DashTerrainMode.Stop,
                };
                sim.StartDash(caster, this, dest, RunUpSpeed, dp);
                if (caster.Dash != null)
                {
                    caster.Dash.TargetUnitId = enemy.Id;
                    caster.Dash.TargetBehind = false;
                    caster.Dash.TargetStopDistance = 0f;
                    caster.Dash.MaxTrackDistance = RunUpMaxDistance;
                    EmitCue(sim, caster, CueRunUp, caster.Position);
                }
                return;
            }

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float launchRaw = RawLaunchDamage(caster);
            var def = sim.ResolveDefense(enemy, attackLvl, dir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, enemy, launchRaw, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            if (LaunchWindupDuration <= 1e-5f)
            {
                DeliverLaunchStrike(sim, caster, enemy, dir, checkDefense: false);
                return;
            }

            // Closer to jo_fbt YY_D: short 0.10 s cast locks into a brief close-range windup hold before the upward launch strike.
            var hold = sim.ApplyModifier<StunModifier>(enemy, caster, LaunchWindupDuration + 0.12f, isDirect: true);
            if ((sim.IsAuthority && hold == null) || !enemy.IsAlive || !caster.IsAlive || caster.IsStunned)
                return;

            Phase = TohnoEPhase.LaunchWindup;
            Timer = 0f;
            TargetId = enemy.Id;
            SlamDir = dir;
            CasterHeight = 0f;
            TargetSlamStartHeight = 0f;
            TargetSlamHeight = 0f;
            FallStartHeight = 0f;
            FallStartPos = caster.Position;
            FallEndPos = caster.Position;
            InterruptedFall = false;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawLaunchDamage(caster), magical: true);

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, fromPos, toPos);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (reason == DashEnd.Hit && dash != null && caster != null && caster.IsAlive)
                TohnoShikiD.NotifyFakeGankDashStep(sim, caster, dash, dash.From, caster.Position);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive)
                return;
            bool isDirect = caster.Dash != null && caster.Dash.TargetUnitId == target.Id;
            bool isParriedAlly = caster.Dash != null && caster.Dash.Parried && target.Team == caster.Team;
            var dir = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            DeliverLaunchStrike(sim, caster, target, dir, checkDefense: false, isDirect: isDirect, allowFollowup: !isParriedAlly);
        }

        void StepLaunchWindup(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;

            var target = sim.GetUnit(TargetId);
            if (target == null
                || !target.IsAlive
                || !sim.CanHitEnemy(caster, target, isDirect: true))
            {
                ResetState();
                return;
            }

            var seen = sim.SeenPosition(caster, target);
            if (Vector2.Distance(caster.Position, seen) > CastRange + CastLeashBonus + 120f)
            {
                ResetState();
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, seen, SlamDir, out _);
            SlamDir = dir;
            Simulation.Face(caster, dir, instant: true);

            if (Timer < LaunchWindupDuration - 1e-5f)
                return;

            DeliverLaunchStrike(sim, caster, target, dir, checkDefense: true);
        }

        void DeliverLaunchStrike(Simulation sim, Unit caster, Unit enemy, Vector2 dir, bool checkDefense, bool isDirect = true, bool allowFollowup = true)
        {
            var seen = sim.SeenPosition(caster, enemy);
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float launchRaw = RawLaunchDamage(caster);
            if (checkDefense)
            {
                var def = sim.ResolveDefense(enemy, attackLvl, dir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, launchRaw, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: isDirect);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    ResetState();
                    return;
                }
            }

            float preHp = enemy.Health;
            float estLaunch = sim.EstimateHitDamage(caster, enemy, launchRaw, magical: true);
            float dealt = sim.ApplyMagicalDamage(caster, enemy, launchRaw, isDirect: isDirect);
            EmitCue(sim, caster, CueLaunch, enemy.Position);

            bool countered = launchRaw > 0f && sim.WasHitCountered(caster, enemy, dealt);
            if (!countered)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, enemy, this, dealt);

            if (!sim.SurvivedHit(caster, enemy, preHp, estLaunch) || !enemy.IsAlive)
            {
                ResetState();
                return;
            }
            if (countered)
            {
                ResetState();
                return;
            }

            if (LaunchStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(enemy, caster, LaunchStunDuration, isDirect: isDirect);

            if (!enemy.IsAlive || !caster.IsAlive || caster.IsStunned)
            {
                ResetState();
                return;
            }

            if (!allowFollowup || !CanLaunchOrFollowup(sim, caster, enemy))
            {
                ResetState();
                return;
            }

            sim.ApplyKnockback(enemy, caster, dir, LaunchDistance, LaunchDuration, height: LaunchHeight, isDirect: isDirect, source: this);
            if (sim.IsAuthority && enemy.Knockback == null)
            {
                ResetState();
                return;
            }

            Phase = TohnoEPhase.WaitingPeak;
            Timer = 0f;
            TargetId = enemy.Id;
            SlamDir = dir;
            CasterHeight = 0f;
            TargetSlamStartHeight = 0f;
            TargetSlamHeight = 0f;
            FallStartHeight = 0f;
            FallStartPos = caster.Position;
            FallEndPos = caster.Position;
            InterruptedFall = false;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == TohnoEPhase.None) return;

            if (!caster.IsAlive)
            {
                ResetState();
                return;
            }

            if (Phase == TohnoEPhase.Falling)
            {
                StepFalling(sim, caster, dt);
                return;
            }

            if (caster.IsStunned)
            {
                AbortToGround(caster);
                return;
            }

            switch (Phase)
            {
                case TohnoEPhase.LaunchWindup:
                    StepLaunchWindup(sim, caster, dt);
                    break;
                case TohnoEPhase.WaitingPeak:
                    StepWaitingPeak(sim, caster, dt);
                    break;
                case TohnoEPhase.AirWindup:
                    StepAirWindup(sim, caster, dt);
                    break;
                case TohnoEPhase.Slamming:
                    StepSlamming(sim, caster, dt);
                    break;
            }
        }

        void StepWaitingPeak(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;

            var target = sim.GetUnit(TargetId);
            if (target != null && target.IsAlive)
            {
                var faceDir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, target), SlamDir, out _);
                SlamDir = faceDir;
                Simulation.Face(caster, faceDir, instant: true);
            }

            if (Timer < PeakWaitDuration - 1e-5f) return;

            if (caster.IsRooted
                || target == null
                || !target.IsAlive
                || !sim.CanHitEnemy(caster, target, isDirect: true)
                || target.IsComboProtected
                || target.IsComboAnchored
                || target.IsAnchored)
            {
                ResetState();
                return;
            }

            var seen = sim.SeenPosition(caster, target);
            if (Vector2.Distance(caster.Position, seen) > FollowupMaxReach)
            {
                ResetState();
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, seen, SlamDir, out _);
            SlamDir = dir;
            var departPos = caster.Position;
            caster.Position = ResolveAirCasterPos(sim, caster.Position, target.Position, SlamDir, AirCasterOffset);
            Simulation.Face(caster, dir, instant: true);
            CasterHeight = Math.Max(75f, sim.UnitHeight(target) + AirCasterHeightBonus);

            Phase = TohnoEPhase.AirWindup;
            Timer = 0f;
            EmitCue(sim, caster, CueAirLeap, departPos);
        }

        void StepAirWindup(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;

            var target = sim.GetUnit(TargetId);
            if (target == null
                || !target.IsAlive
                || !sim.CanHitEnemy(caster, target, isDirect: true)
                || target.IsComboProtected
                || target.IsComboAnchored)
            {
                AbortToGround(caster);
                return;
            }

            var seen = sim.SeenPosition(caster, target);
            if (Vector2.Distance(caster.Position, seen) > FollowupMaxReach + 120f)
            {
                AbortToGround(caster);
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, seen, SlamDir, out _);
            SlamDir = dir;
            if (!caster.IsRooted && caster.Knockback == null)
                caster.Position = ResolveAirCasterPos(sim, caster.Position, target.Position, SlamDir, AirCasterOffset);
            Simulation.Face(caster, dir, instant: true);
            CasterHeight = Math.Max(75f, sim.UnitHeight(target) + AirCasterHeightBonus);

            if (Timer < AirWindupDuration - 1e-5f) return;

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float slamRaw = RawSlamDamage(caster);
            var def = sim.ResolveDefense(target, attackLvl, SlamDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, target, slamRaw, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                StartNormalFall(sim, caster, -SlamDir);
                return;
            }

            float curTargetH = Math.Max(0f, sim.UnitHeight(target));
            float preHp = target.Health;
            float estSlam = sim.EstimateHitDamage(caster, target, slamRaw, magical: true);
            float dealt = sim.ApplyMagicalDamage(caster, target, slamRaw, isDirect: true);
            EmitCue(sim, caster, CueSlam, target.Position);

            bool slamCountered = slamRaw > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!slamCountered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);

            if (!caster.IsAlive)
            {
                ResetState();
                return;
            }
            if (caster.IsStunned)
            {
                AbortToGround(caster);
                return;
            }

            bool survivedAndNotCountered = sim.SurvivedHit(caster, target, preHp, estSlam)
                && target.IsAlive
                && !slamCountered;

            if (survivedAndNotCountered && SlamStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, SlamStunDuration, isDirect: true);

            if (!caster.IsAlive)
            {
                ResetState();
                return;
            }
            if (caster.IsStunned)
            {
                AbortToGround(caster);
                return;
            }

            if (survivedAndNotCountered && CanLaunchOrFollowup(sim, caster, target))
            {
                // Release prior upward arc before starting the downward ground-slam push;
                // stay in AirWindup until after ApplyKnockback so its internal DisplaceUnit(target)
                // cannot clear the new Slamming height state.
                sim.DisplaceUnit(target, this);
                sim.ApplyKnockback(target, caster, SlamDir, SlamDistance, SlamDuration, height: 0f, isDirect: true, source: this);

                Phase = TohnoEPhase.Slamming;
                Timer = 0f;
                TargetId = target.Id;
                TargetSlamStartHeight = curTargetH;
                TargetSlamHeight = curTargetH;
                FallStartHeight = CasterHeight;
                FallStartPos = caster.Position;
                FallEndPos = ComputeSafeBackHop(sim, caster.Position, -SlamDir, FallBackDistance);
                InterruptedFall = false;
                return;
            }

            StartNormalFall(sim, caster, -SlamDir);
        }

        void StepSlamming(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, SlamDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);

            if (TargetId >= 0)
            {
                var target = sim.GetUnit(TargetId);
                if (target == null || !target.IsAlive)
                {
                    TargetId = -1;
                    TargetSlamStartHeight = 0f;
                    TargetSlamHeight = 0f;
                }
                else
                {
                    TargetSlamHeight = Math.Max(0f, TargetSlamStartHeight * (1f - u));
                }
            }

            if (Timer >= dur - 1e-5f)
            {
                var groundTarget = TargetId >= 0 ? sim.GetUnit(TargetId) : null;
                if (groundTarget != null)
                    EmitCue(sim, caster, CueGroundImpact, groundTarget.Position);
                TargetSlamStartHeight = 0f;
                TargetSlamHeight = 0f;
                TargetId = -1;
                StartNormalFall(sim, caster, -SlamDir);
            }
        }

        void StepFalling(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, FallDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            CasterHeight = Math.Max(0f, FallStartHeight * (1f - u));

            if (!InterruptedFall && !caster.IsRooted && caster.Knockback == null && !caster.IsStunned)
            {
                var desired = Vector2.Lerp(FallStartPos, FallEndPos, u);
                caster.Position = TohnoShikiD.StepHorizontallySafe(sim, caster.Position, desired);
            }

            if (Timer >= dur - 1e-5f)
            {
                if (!InterruptedFall && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                    caster.Position = sim.Nav.SettleDashPosition(caster.Position, FallStartPos);
                ResetState();
            }
        }

        static bool CanLaunchOrFollowup(Simulation sim, Unit caster, Unit target) =>
            target != null
            && target.IsAlive
            && !target.IsAnchored
            && !target.IsComboAnchored
            && !target.IsComboProtected
            && !sim.IsKnockbackBlocked(target, caster)
            && !Simulation.IgnoresActiveStun(target)
            && !ReactionCharmModifier.IsStunGuarded(target);

        void StartNormalFall(Simulation sim, Unit caster, Vector2 backDir)
        {
            TargetId = -1;
            TargetSlamStartHeight = 0f;
            TargetSlamHeight = 0f;

            if (CasterHeight <= 1f && FallBackDistance <= 0f)
            {
                ResetState();
                return;
            }

            Phase = TohnoEPhase.Falling;
            Timer = 0f;
            InterruptedFall = false;
            FallStartHeight = Math.Max(0f, CasterHeight);
            FallStartPos = caster.Position;
            FallEndPos = ComputeSafeBackHop(sim, caster.Position, backDir, FallBackDistance);
        }

        void StartInterruptedFall(Unit caster)
        {
            TargetId = -1;
            TargetSlamStartHeight = 0f;
            TargetSlamHeight = 0f;

            if (CasterHeight <= 1f)
            {
                ResetState();
                return;
            }

            Phase = TohnoEPhase.Falling;
            Timer = 0f;
            InterruptedFall = true;
            FallStartHeight = Math.Max(0f, CasterHeight);
            FallStartPos = caster.Position;
            FallEndPos = caster.Position;
        }

        void AbortToGround(Unit caster)
        {
            if (caster != null && CasterHeight > 1f)
                StartInterruptedFall(caster);
            else
                ResetState();
        }

        void ResetState()
        {
            Phase = TohnoEPhase.None;
            Timer = 0f;
            TargetId = -1;
            SlamDir = Vector2.UnitX;
            CasterHeight = 0f;
            TargetSlamStartHeight = 0f;
            TargetSlamHeight = 0f;
            FallStartHeight = 0f;
            FallStartPos = default;
            FallEndPos = default;
            InterruptedFall = false;
        }

        static Vector2 ResolveAirCasterPos(Simulation sim, Vector2 casterPos, Vector2 targetPos, Vector2 slamDir, float offset)
        {
            var desired = targetPos - slamDir * offset;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = sim.Nav.ZoneId(casterPos.X, casterPos.Y);
                var candidate = sim.Nav.TraceDashSegment(casterPos, desired, out var safe) ? desired : safe;
                return sim.Nav.IsTraversableInZone(candidate.X, candidate.Y, zone)
                    ? candidate
                    : sim.Nav.NearestFree(candidate, zone);
            }
            return sim.ClampBlink(casterPos, desired);
        }

        static Vector2 ComputeSafeBackHop(Simulation sim, Vector2 from, Vector2 backDir, float distance)
        {
            if (!(distance > 0f)) return from;
            var dir = Simulation.SafeForwardOr(backDir, Vector2.UnitX);
            var desired = from + dir * distance;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = sim.Nav.ZoneId(from.X, from.Y);
                var candidate = sim.Nav.TraceDashSegment(from, desired, out var safe) ? desired : safe;
                return sim.Nav.IsTraversableInZone(candidate.X, candidate.Y, zone)
                    ? candidate
                    : sim.Nav.SettleDashPosition(candidate, from, zone);
            }
            return sim.ClampBlink(from, desired);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == TohnoEPhase.None || displaced == null || source == this) return;

            if (displaced == owner)
            {
                if (Phase == TohnoEPhase.Falling)
                    InterruptedFall = true;
                else
                    AbortToGround(owner);
                return;
            }

            if (displaced.Id == TargetId && Phase == TohnoEPhase.Slamming)
            {
                TargetId = -1;
                TargetSlamStartHeight = 0f;
                TargetSlamHeight = 0f;
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase == TohnoEPhase.None) return;
            if (Phase == TohnoEPhase.Falling)
                InterruptedFall = true;
            else
                AbortToGround(caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetState();

        internal override void CancelActive(Simulation sim, Unit caster) => ResetState();

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetState();

        internal override bool HasSnapshotState => Phase != TohnoEPhase.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(TargetId);
            w.Write(SlamDir.X);
            w.Write(SlamDir.Y);
            w.Write(CasterHeight);
            w.Write(TargetSlamStartHeight);
            w.Write(TargetSlamHeight);
            w.Write(FallStartHeight);
            w.Write(FallStartPos.X);
            w.Write(FallStartPos.Y);
            w.Write(FallEndPos.X);
            w.Write(FallEndPos.Y);
            w.Write(InterruptedFall);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            float timer = r.ReadSingle();
            int targetId = r.ReadInt32();
            var slamDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float casterH = r.ReadSingle();
            float targetSlamStartH = r.ReadSingle();
            float targetSlamH = r.ReadSingle();
            float fallStartH = r.ReadSingle();
            var fallStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var fallEndPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            bool interruptedFall = r.ReadBoolean();

            if (phaseRaw > (byte)TohnoEPhase.Falling
                || !float.IsFinite(timer) || timer < 0f || timer > 60f
                || targetId < -1
                || !Simulation.IsFinite(slamDir) || slamDir.LengthSquared() <= 1e-6f
                || !float.IsFinite(casterH) || casterH < 0f || casterH > 5000f
                || !float.IsFinite(targetSlamStartH) || targetSlamStartH < 0f || targetSlamStartH > 5000f
                || !float.IsFinite(targetSlamH) || targetSlamH < 0f || targetSlamH > 5000f
                || !float.IsFinite(fallStartH) || fallStartH < 0f || fallStartH > 5000f
                || !Simulation.IsFinite(fallStartPos)
                || !Simulation.IsFinite(fallEndPos))
                throw new InvalidDataException("Bad TohnoShikiE state.");

            Phase = (TohnoEPhase)phaseRaw;
            Timer = timer;
            TargetId = targetId;
            SlamDir = Vector2.Normalize(slamDir);
            CasterHeight = casterH;
            TargetSlamStartHeight = targetSlamStartH;
            TargetSlamHeight = targetSlamH;
            FallStartHeight = fallStartH;
            FallStartPos = fallStartPos;
            FallEndPos = fallEndPos;
            InterruptedFall = interruptedFall;
        }

        internal override void ResetSnapshotState() => ResetState();

        internal override void ValidateSnapshotState(Unit caster)
        {
            if ((byte)Phase > (byte)TohnoEPhase.Falling)
                throw new InvalidDataException("Bad TohnoShikiE phase.");
            if (Phase == TohnoEPhase.None) return;
            if (!float.IsFinite(Timer) || Timer < 0f || Timer > 60f
                || TargetId < -1
                || !Simulation.IsFinite(SlamDir) || SlamDir.LengthSquared() <= 1e-6f
                || !float.IsFinite(CasterHeight) || CasterHeight < 0f || CasterHeight > 5000f
                || !float.IsFinite(TargetSlamStartHeight) || TargetSlamStartHeight < 0f || TargetSlamStartHeight > 5000f
                || !float.IsFinite(TargetSlamHeight) || TargetSlamHeight < 0f || TargetSlamHeight > 5000f
                || !float.IsFinite(FallStartHeight) || FallStartHeight < 0f || FallStartHeight > 5000f
                || !Simulation.IsFinite(FallStartPos)
                || !Simulation.IsFinite(FallEndPos))
                throw new InvalidDataException("Bad TohnoShikiE state.");
        }
    }
}
