using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TrueTohnoTPhase : byte
    {
        None = 0,
        ZigZag = 1,
        DeathLineCoil = 2,
        FinalLunge = 3,
        FinalImpactHold = 4,
        Recovery = 5,
    }

    /// <summary>
    /// True Tohno Shiki T (<c>true_tohno_t</c>, Death-Line Severance / Рассечение линий смерти —
    /// inspired by Shiki Tohno's Melty Blood: Type Lumina Arc Drive):
    /// brief AoE-immune cyan ring startup followed by a high-speed LVL 3 directional lunge dash.
    /// Contacting a grabbable enemy launches a 6-pass electric-blue zig-zag blitz straight through
    /// the target (stacking Death-Line deferred damage on every pass), skids back into a low crimson
    /// Death-Line coil, then rockets forward into a 7th crimson X-slash finisher that detonates 65%
    /// of the target's accumulated deferred damage (in True Tohno form) and launches them backward through the air.
    /// Hidden from HUD outside <see cref="TohnoEvolution.TrueTohno"/> and <see cref="TohnoEvolution.Satsujinki"/>.
    /// </summary>
    public sealed class TrueTohnoT : Ability
    {
        public const string Name = "true_tohno_t";

        public const int CueStartupFlash = 1;
        public const int CueLungeStart = 2;
        public const int CueZigZagSlash = 3;
        public const int CueDeathLineCoil = 5;
        public const int CueFinalLunge = 6;
        public const int CueFinalImpact = 7;
        public const int CueFinalLaunch = 8;

        public int CombatLevel { get; set; } = 3;
        public float DashDistance { get; private set; } = 680f;
        public float DashSpeed { get; private set; } = 2600f;
        public float DashHitRadius { get; private set; } = 115f;
        public float DashForwardRadius { get; private set; } = 75f;
        public float CollisionRadius { get; private set; } = 95f;
        public int ZigZagSlashCount { get; private set; } = 6;
        public float ZigZagPassDuration { get; private set; } = 0.15f;
        public float ZigZagOffset { get; private set; } = 255f;
        public float ZigZagDamageMult { get; private set; } = 0.35f;
        public float CoilDistance { get; private set; } = 265f;
        public float CoilDuration { get; private set; } = 0.44f;
        public float FinalLungeDuration { get; private set; } = 0.14f;
        public float FinalStrikeOffset { get; private set; } = 115f;
        public float FinisherDamageMult { get; private set; } = 2.20f;
        public float DeferredDetonatePercent { get; private set; } = 65f;
        public float ImpactHoldDuration { get; private set; } = 0.06f;
        public float LaunchDistance { get; private set; } = 480f;
        public float LaunchDuration { get; private set; } = 0.58f;
        public float LaunchHeight { get; private set; } = 155f;
        public float FinalStunDuration { get; private set; } = 0.65f;
        public float RecoveryDuration { get; private set; } = 0.16f;
        public float MissRecoveryLock { get; private set; } = 0.12f;
        public float BreakRange { get; private set; } = 540f;

        public TrueTohnoTPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public int TargetId { get; internal set; } = -1;
        public int SlashesDone { get; internal set; }
        public sbyte ZigZagSide { get; internal set; } = 1;
        public bool PassHitApplied { get; internal set; }
        public Vector2 AxisDir { get; internal set; } = Vector2.UnitX;
        public Vector2 PassStartPos { get; internal set; }
        public Vector2 PassEndPos { get; internal set; }

        public bool IsActive => Phase != TrueTohnoTPhase.None;

        public static TrueTohnoT Of(Unit unit) => unit?.FindAbility<TrueTohnoT>();

        public static TrueTohnoT FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new TrueTohnoT
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 3f))),
                CastTime = Math.Max(0.04f, F("custom_cast_time", 0.22f)),
                Cooldown = Math.Max(0.5f, F("custom_cooldown", 36.0f)),
                DashDistance = Math.Max(120f, F("dash_distance", 680f)),
                DashSpeed = Math.Max(400f, F("dash_speed", 2600f)),
                DashHitRadius = Math.Max(30f, F("dash_hit_radius", 115f)),
                DashForwardRadius = F("dash_hit_forward_radius", 75f),
                CollisionRadius = Math.Max(20f, F("collision_radius", 95f)),
                ZigZagSlashCount = Math.Clamp((int)MathF.Round(F("zigzag_slash_count", 6f)), 2, 12),
                ZigZagPassDuration = Math.Clamp(F("zigzag_pass_duration", 0.15f), 0.05f, 0.50f),
                ZigZagOffset = Math.Clamp(F("zigzag_offset", 255f), 90f, 420f),
                ZigZagDamageMult = Math.Max(0f, F("zigzag_damage_mult", 0.35f)),
                CoilDistance = Math.Clamp(F("coil_distance", 265f), 110f, 440f),
                CoilDuration = Math.Clamp(F("coil_duration", 0.44f), 0.15f, 1.50f),
                FinalLungeDuration = Math.Clamp(F("final_lunge_duration", 0.14f), 0.05f, 0.50f),
                FinalStrikeOffset = Math.Clamp(F("final_strike_offset", 115f), 50f, 200f),
                FinisherDamageMult = Math.Max(0f, F("finisher_damage_mult", 2.20f)),
                DeferredDetonatePercent = Math.Clamp(F("deferred_detonate_pct", 65f), 0f, 100f),
                ImpactHoldDuration = Math.Clamp(F("impact_hold_duration", 0.06f), 0f, 1.00f),
                LaunchDistance = Math.Max(0f, F("launch_distance", 480f)),
                LaunchDuration = Math.Clamp(F("launch_duration", 0.58f), 0.10f, 1.50f),
                LaunchHeight = Math.Max(0f, F("launch_height", 155f)),
                FinalStunDuration = Math.Max(0f, F("final_stun_duration", 0.65f)),
                RecoveryDuration = Math.Max(0f, F("recovery_duration", 0.16f)),
                MissRecoveryLock = Math.Max(0f, F("miss_recovery_lock", 0.12f)),
                BreakRange = Math.Max(260f, F("break_range", 540f)),
            };
        }

        public float RawZigZagHitDamage(Unit caster) => (caster?.Agility ?? 0f) * ZigZagDamageMult;
        public float RawZigZagTotalDamage(Unit caster) => RawZigZagHitDamage(caster) * ZigZagSlashCount;
        public float RawFinisherDamage(Unit caster) => (caster?.Agility ?? 0f) * FinisherDamageMult;
        public float RawTotalDamage(Unit caster) => RawZigZagTotalDamage(caster) + RawFinisherDamage(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => null;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        internal override bool PreservesAirArcOnWallHit => true;
        internal override float EvaluateKnockbackHorizontalProgress(float linearProgress) =>
            1f - MathF.Pow(1f - Math.Clamp(linearProgress, 0f, 1f), 1.65f);

        public static bool IsUnlockedFor(Unit caster) =>
            TohnoShikiD.HasTrueTohnoPowers(caster);

        internal override bool IsHiddenSlot(Unit caster) => !IsUnlockedFor(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IsUnlockedFor(caster) && Phase == TrueTohnoTPhase.None;

        internal override bool BlocksActions(Unit caster) => Phase != TrueTohnoTPhase.None;
        internal override bool IsDirectOnlyActive(Unit caster) =>
            caster != null && (caster.Casting == this
                || IsOurDash(caster)
                || Phase == TrueTohnoTPhase.ZigZag
                || Phase == TrueTohnoTPhase.FinalLunge);

        internal bool IsOurDash(Unit caster) =>
            caster?.Dash != null
            && caster.Dash.AbilityIndex >= 0
            && caster.Dash.AbilityIndex < caster.abilities.Count
            && caster.abilities[caster.Dash.AbilityIndex] == this;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, CueStartupFlash, caster.Position);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            ResetState();
            AxisDir = dir;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashSpeed > 1f ? DashDistance / DashSpeed + Simulation.TickDt : 0.30f,
                HitRadius = DashHitRadius,
                ForwardRadius = DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)Math.Clamp(clampDelta, sbyte.MinValue, sbyte.MaxValue),
                StopOnHit = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
            EmitCue(sim, caster, CueLungeStart, caster.Position);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawZigZagHitDamage(caster), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !caster.IsAlive || !target.IsAlive)
                return;
            if (target.Kind == UnitKind.Ward || !sim.CanHitEnemy(caster, target, isDirect: true))
                return;

            var axis = Simulation.SafeDirection(caster.Position, target.Position, AxisDir, out _);
            AxisDir = axis;
            Simulation.Face(caster, axis, instant: true);

            float rawHit = RawZigZagHitDamage(caster);
            float dealt = sim.ApplyMagicalDamage(caster, target, rawHit, isDirect: true);
            bool countered = rawHit > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!countered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);

            EmitCue(sim, caster, CueZigZagSlash, target.Position);

            if (!caster.IsAlive || caster.IsStunned || caster.IsRooted || !target.IsAlive || countered)
                return;

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            if (!Simulation.CanGrabEnemy(sim, caster, target, attackLvl, clampDelta))
                return;

            // Apply dispellable stun so cleanses, Reaction Charm, combos, and stun-immune skills are respected.
            sim.ApplyModifier<StunModifier>(target, caster, ZigZagPassDuration + 0.16f, isDirect: true);
            if (!caster.IsAlive || caster.IsStunned || !target.IsAlive)
                return;

            Phase = TrueTohnoTPhase.ZigZag;
            Timer = 0f;
            TargetId = target.Id;
            SlashesDone = 1;
            ZigZagSide = 1;
            PassHitApplied = true;
            PassStartPos = caster.Position;
            PassEndPos = ResolvePassEndpoint(sim, target.Position, axis, +ZigZagOffset);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase != TrueTohnoTPhase.None || caster == null || !caster.IsAlive || caster.IsStunned)
                return;
            if ((reason == DashEnd.Completed || reason == DashEnd.Blocked) && MissRecoveryLock > 0f)
                caster.LockRemaining = Math.Max(caster.LockRemaining, MissRecoveryLock);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == TrueTohnoTPhase.None) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            switch (Phase)
            {
                case TrueTohnoTPhase.ZigZag:
                    StepZigZag(sim, caster, dt);
                    break;
                case TrueTohnoTPhase.DeathLineCoil:
                    StepDeathLineCoil(sim, caster, dt);
                    break;
                case TrueTohnoTPhase.FinalLunge:
                    StepFinalLunge(sim, caster, dt);
                    break;
                case TrueTohnoTPhase.FinalImpactHold:
                    StepFinalImpactHold(sim, caster, dt);
                    break;
                case TrueTohnoTPhase.Recovery:
                    StepRecovery(dt);
                    break;
            }
        }

        void StepZigZag(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            var target = ResolveLiveTarget(sim, caster, out bool canContinue);
            if (!canContinue)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, ZigZagPassDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            float eased = 1f - (1f - u) * (1f - u);
            var desired = Vector2.Lerp(PassStartPos, PassEndPos, eased);
            caster.Position = TohnoShikiD.StepHorizontallySafe(sim, caster.Position, desired);

            var moveDir = PassEndPos - PassStartPos;
            if (moveDir.LengthSquared() > 1e-4f)
                Simulation.Face(caster, Vector2.Normalize(moveDir), instant: true);

            if (!PassHitApplied && u >= 0.42f)
            {
                PassHitApplied = true;
                if (!ApplyZigZagPassStrike(sim, caster, target))
                    return;
            }

            if (Timer < dur - 1e-5f)
                return;

            if (!target.IsAlive)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            if (SlashesDone < ZigZagSlashCount)
            {
                ZigZagSide = (sbyte)-ZigZagSide;
                bool isLastPass = SlashesDone + 1 >= ZigZagSlashCount;
                float offset = isLastPass ? CoilDistance : ZigZagOffset;
                PassStartPos = caster.Position;
                PassEndPos = ResolvePassEndpoint(sim, target.Position, AxisDir, ZigZagSide * offset);
                PassHitApplied = false;
                Timer = 0f;

                var nextDir = PassEndPos - PassStartPos;
                if (nextDir.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, Vector2.Normalize(nextDir), instant: true);
                return;
            }

            // Completed all 6 crossing passes — skid into the low Death-Line coil facing the target.
            var toTarget = Simulation.SafeDirection(caster.Position, target.Position, AxisDir, out _);
            AxisDir = toTarget;
            Simulation.Face(caster, toTarget, instant: true);

            Phase = TrueTohnoTPhase.DeathLineCoil;
            Timer = 0f;
            EmitCue(sim, caster, CueDeathLineCoil, target.Position);
        }

        bool ApplyZigZagPassStrike(Simulation sim, Unit caster, Unit target)
        {
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var strikeDir = Simulation.SafeDirection(PassStartPos, PassEndPos, AxisDir, out _);
            var seen = sim.SeenPosition(caster, target);
            float rawHit = RawZigZagHitDamage(caster);
            float est = sim.EstimateHitDamage(caster, target, rawHit, magical: true);

            var def = sim.ResolveDefense(target, attackLvl, strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: est, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                AbortAndSettle(sim, caster);
                return false;
            }

            float dealt = sim.ApplyMagicalDamage(caster, target, rawHit, isDirect: true);
            bool countered = rawHit > 0f && sim.WasHitCountered(caster, target, dealt);
            if (!countered && dealt > 0f)
                TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);

            SlashesDone++;
            EmitCue(sim, caster, CueZigZagSlash, target.Position);

            if (!caster.IsAlive || caster.IsStunned || countered)
            {
                AbortAndSettle(sim, caster);
                return false;
            }

            if (!target.IsAlive)
            {
                AbortAndSettle(sim, caster);
                return false;
            }

            if (!Simulation.CanGrabEnemy(sim, caster, target, attackLvl, clampDelta, maintainingLeash: true))
            {
                AbortAndSettle(sim, caster);
                return false;
            }

            float stunDur = SlashesDone >= ZigZagSlashCount
                ? CoilDuration + FinalLungeDuration + 0.16f
                : ZigZagPassDuration + 0.16f;
            sim.ApplyModifier<StunModifier>(target, caster, stunDur, isDirect: true);

            if (!caster.IsAlive || caster.IsStunned)
            {
                AbortAndSettle(sim, caster);
                return false;
            }

            return true;
        }

        void StepDeathLineCoil(Simulation sim, Unit caster, float dt)
        {
            var target = ResolveLiveTarget(sim, caster, out bool canContinue);
            if (!canContinue)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            var toTarget = Simulation.SafeDirection(caster.Position, target.Position, AxisDir, out _);
            AxisDir = toTarget;
            Simulation.Face(caster, toTarget, instant: true);

            // Keep Death-Line deferred wounds from decaying during the brief coil beat.
            if (sim.IsAuthority && TohnoDeferredDamageModifier.Of(target, caster) is TohnoDeferredDamageModifier defMod)
                defMod.DecayDelayRemaining = Math.Max(defMod.DecayDelayRemaining, 0.25f);

            Timer += dt;
            if (Timer < CoilDuration - 1e-5f)
                return;

            if (caster.IsRooted)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            PassStartPos = caster.Position;
            PassEndPos = ResolveMeleeStop(sim, caster.Position, target.Position, toTarget, FinalStrikeOffset);
            Phase = TrueTohnoTPhase.FinalLunge;
            Timer = 0f;
            EmitCue(sim, caster, CueFinalLunge, caster.Position);
        }

        void StepFinalLunge(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            var target = ResolveLiveTarget(sim, caster, out bool canContinue);
            if (!canContinue)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            var toTarget = Simulation.SafeDirection(PassStartPos, target.Position, AxisDir, out _);
            AxisDir = toTarget;
            Simulation.Face(caster, toTarget, instant: true);
            PassEndPos = ResolveMeleeStop(sim, PassStartPos, target.Position, toTarget, FinalStrikeOffset);

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, FinalLungeDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            float eased = u * u * (3f - 2f * u);
            caster.Position = TohnoShikiD.StepHorizontallySafe(sim, caster.Position, Vector2.Lerp(PassStartPos, PassEndPos, eased));

            if (Timer < dur - 1e-5f)
                return;

            ResolveFinalCrimsonStrike(sim, caster, target);
        }

        void ResolveFinalCrimsonStrike(Simulation sim, Unit caster, Unit target)
        {
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var strikeDir = Simulation.SafeDirection(caster.Position, target.Position, AxisDir, out _);
            AxisDir = strikeDir;
            Simulation.Face(caster, strikeDir, instant: true);

            var seen = sim.SeenPosition(caster, target);
            float rawFinisher = RawFinisherDamage(caster);
            float est = sim.EstimateHitDamage(caster, target, rawFinisher, magical: true);

            var def = sim.ResolveDefense(target, attackLvl, strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: est, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            float dealt = sim.ApplyMagicalDamage(caster, target, rawFinisher, isDirect: true);
            bool countered = rawFinisher > 0f && sim.WasHitCountered(caster, target, dealt);

            if (!countered && sim.IsAuthority)
            {
                if (target.IsAlive && DeferredDetonatePercent > 0f)
                    DetonateDeferredDamageFraction(sim, caster, target, DeferredDetonatePercent * 0.01f);

                if (target.IsAlive && dealt > 0f)
                    TohnoShikiD.OnTrueTohnoSkillDamage(sim, caster, target, this, dealt);
            }

            EmitCue(sim, caster, CueFinalImpact, target.Position);

            if (!caster.IsAlive || caster.IsStunned || countered)
            {
                AbortAndSettle(sim, caster);
                return;
            }

            if (target.IsAlive && ImpactHoldDuration > 1e-4f)
            {
                if (Simulation.CanGrabEnemy(sim, caster, target, attackLvl, clampDelta, maintainingLeash: true))
                    sim.ApplyModifier<StunModifier>(target, caster, ImpactHoldDuration + 0.12f, isDirect: true);
                Phase = TrueTohnoTPhase.FinalImpactHold;
                Timer = 0f;
                return;
            }

            ExecuteFinalLaunchAndRecover(sim, caster, target);
        }

        void StepFinalImpactHold(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            if (Timer < ImpactHoldDuration - 1e-5f)
                return;

            ExecuteFinalLaunchAndRecover(sim, caster, sim.GetUnit(TargetId));
        }

        void ExecuteFinalLaunchAndRecover(Simulation sim, Unit caster, Unit target)
        {
            // Transition to Recovery before ApplyKnockback so its internal DisplaceUnit(target)
            // never trips OnUnitDisplaced into aborting Recovery, while keeping TargetId intact
            // until ResetState() so View can track the launched victim on CueFinalLaunch.
            bool enterRecovery = RecoveryDuration > 1e-4f;
            Phase = enterRecovery ? TrueTohnoTPhase.Recovery : TrueTohnoTPhase.None;
            Timer = 0f;

            if (target != null && target.IsAlive && sim.CanHitEnemy(caster, target, isDirect: true))
            {
                var dist = Vector2.Distance(caster.Position, target.Position);
                int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                if (dist <= BreakRange && Simulation.CanGrabEnemy(sim, caster, target, attackLvl, clampDelta, maintainingLeash: true))
                {
                    var launchDir = Simulation.SafeDirection(caster.Position, target.Position, AxisDir, out _);
                    if (FinalStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, FinalStunDuration, isDirect: true);
                    if (target.IsAlive && LaunchDistance > 0f && LaunchDuration > 0f && !sim.IsKnockbackBlocked(target, caster))
                        sim.ApplyKnockback(target, caster, launchDir, LaunchDistance, LaunchDuration, height: LaunchHeight, isDirect: true, source: this);
                    EmitCue(sim, caster, CueFinalLaunch, target.Position);
                }
            }

            if (!enterRecovery)
                ResetState();
        }

        void DetonateDeferredDamageFraction(Simulation sim, Unit caster, Unit target, float fraction)
        {
            var defMod = TohnoDeferredDamageModifier.Of(target, caster);
            if (defMod == null) return;

            float total = defMod.TotalDeferredDamage;
            if (total <= 0.5f) return;

            float burst = total * Math.Clamp(fraction, 0f, 1f);
            if (total - burst < 1.0f)
                burst = total;
            if (burst <= 0.5f) return;

            // Consume StoredDamage first, then PendingDamage.
            float takeStored = MathF.Min(defMod.StoredDamage, burst);
            defMod.StoredDamage = Math.Max(0f, defMod.StoredDamage - takeStored);
            float rem = burst - takeStored;
            if (rem > 0f)
                defMod.PendingDamage = Math.Max(0f, defMod.PendingDamage - rem);

            var d = TohnoShikiD.Of(caster);
            using (sim.BeginAbilityDamageScope(caster, d != null ? (Ability)d : this))
                sim.ApplyStoredDamage(caster, target, burst, isDirect: false, breaksInvisibility: false);

            TohnoShikiD.EmitDeferredPopCue(sim, caster, target.Position);

            if (defMod.TotalDeferredDamage <= 0.5f)
                target.modifiers.Remove(defMod);
        }

        void StepRecovery(float dt)
        {
            Timer += dt;
            if (Timer >= RecoveryDuration - 1e-5f)
                ResetState();
        }

        Unit ResolveLiveTarget(Simulation sim, Unit caster, out bool canContinue)
        {
            canContinue = false;
            var target = sim.GetUnit(TargetId);
            if (target == null || !target.IsAlive || !sim.CanHitEnemy(caster, target, isDirect: true))
                return null;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsHiddenFromMap)
                return null;
            if (Vector2.Distance(caster.Position, target.Position) > BreakRange)
                return null;
            canContinue = true;
            return target;
        }

        static Vector2 ResolvePassEndpoint(Simulation sim, Vector2 targetPos, Vector2 axisDir, float signedDist)
        {
            var desired = targetPos + axisDir * signedDist;
            return sim.ClampBlink(targetPos, desired);
        }

        static Vector2 ResolveMeleeStop(Simulation sim, Vector2 fromPos, Vector2 targetPos, Vector2 dirToTarget, float stopOffset)
        {
            var desired = targetPos - dirToTarget * stopOffset;
            return sim.ClampBlink(fromPos, desired);
        }

        void AbortAndSettle(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null)
                caster.Position = TohnoShikiD.SettleLanding(sim, caster.Position, caster.Position);
            ResetState();
        }

        void ResetState()
        {
            Phase = TrueTohnoTPhase.None;
            Timer = 0f;
            TargetId = -1;
            SlashesDone = 0;
            ZigZagSide = 1;
            PassHitApplied = false;
            AxisDir = Vector2.UnitX;
            PassStartPos = default;
            PassEndPos = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => AbortAndSettle(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetState();
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == TrueTohnoTPhase.None || source == this) return;
            if (displaced == owner)
                ResetState();
            else if (displaced != null && displaced.Id == TargetId
                && Phase != TrueTohnoTPhase.FinalImpactHold && Phase != TrueTohnoTPhase.Recovery)
                AbortAndSettle(sim, owner);
        }
        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null && IsOurDash(caster))
                sim.EndDash(caster, DashEnd.Interrupted);
            AbortAndSettle(sim, caster);
        }
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetState();

        internal override bool HasSnapshotState => Phase != TrueTohnoTPhase.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(TargetId);
            w.Write((byte)Math.Clamp(SlashesDone, 0, 255));
            w.Write(ZigZagSide);
            w.Write(PassHitApplied);
            w.Write(AxisDir.X);
            w.Write(AxisDir.Y);
            w.Write(PassStartPos.X);
            w.Write(PassStartPos.Y);
            w.Write(PassEndPos.X);
            w.Write(PassEndPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            float timer = r.ReadSingle();
            int targetId = r.ReadInt32();
            byte slashesDone = r.ReadByte();
            sbyte side = r.ReadSByte();
            bool passHit = r.ReadBoolean();
            var axis = new Vector2(r.ReadSingle(), r.ReadSingle());
            var startPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var endPos = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (phaseRaw > (byte)TrueTohnoTPhase.Recovery
                || !float.IsFinite(timer) || timer < 0f || timer > 30f
                || (side != -1 && side != 1)
                || !Simulation.IsFinite(axis) || axis.LengthSquared() <= 1e-6f
                || !Simulation.IsFinite(startPos) || !Simulation.IsFinite(endPos))
                throw new InvalidDataException("Bad TrueTohnoT state.");

            Phase = (TrueTohnoTPhase)phaseRaw;
            Timer = timer;
            TargetId = targetId;
            SlashesDone = slashesDone;
            ZigZagSide = side;
            PassHitApplied = passHit;
            AxisDir = Vector2.Normalize(axis);
            PassStartPos = startPos;
            PassEndPos = endPos;
        }

        internal override void ResetSnapshotState() => ResetState();
    }
}
