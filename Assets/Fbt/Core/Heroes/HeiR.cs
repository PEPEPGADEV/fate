using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei R ("Шквал Чёрного Жнеца"): after a 1.0 s cast time, Hei refills all electric dagger charges, vanishes
    /// from the map (untargetable, invulnerable, no collision), scatters 6 linked electric daggers in a ring on AoE
    /// casts, and unleashes rapid shadow-electric strikes across a 350 u AoE around his cast spot, culminating in a
    /// converging cross-cut finisher stun before Hei reappears.
    /// With yellow talent <see cref="HeiTalents.PhantomStorm"/>: lowers cast time to 0.8 s, grants anti-stun
    /// during cast, allows targeting an enemy within 450 u so all strikes lock onto them, and accelerates
    /// strikes and total storm duration by 30%.
    /// With red talent <see cref="HeiTalents.ShadowInfiltration"/>: during Buy Phase R opens an enemy-hero picker;
    /// outside Buy Phase casting R on an enemy hero (beyond 450 u when also holding Yellow R, or at any distance
    /// without Yellow R, or unconditionally while airborne in W) sinks Hei into their shadow (R on self/ground casts
    /// normal R). Recasting R fires rapid R strikes around the host and delivers all accumulated strike + exit damage
    /// in a single burst on emergence, followed by a directional dash and 700 MS for 1.5 s via
    /// <see cref="HeiShadowExitHasteModifier"/>.
    /// </summary>
    public sealed partial class HeiR : Ability, IEnemyHeroPickerAbility
    {
        public const string Name = "hei_r";

        public const int CueCastStart = 1;
        public const int CueVanish = 2;
        public const int CueStrike = 3;
        public const int CueStrikeHit = 4;
        public const int CueFinisher = 5;
        public const int CueReappear = 6;
        public const int CueShadowEnter = 10;
        public const int CueShadowExitSlash = 11;
        public const int CueShadowBroken = 12;
        public const int CueShadowEnterStart = 13;
        public const int CueShadowPropsLaunch = 14;
        public const int CueShadowPropImpact = 15;

        public int CombatLevel { get; set; } = 2;
        public float Radius { get; set; } = 350f;
        public float TargetCastRange { get; set; } = HeiTalents.PhantomStormTargetRange;
        public float StormDuration { get; set; } = 1.65f;
        public float FirstStrikeDelay { get; set; } = 0.10f;
        public int StrikeCount { get; set; } = 7;
        public float StrikeInterval { get; set; } = 0.20f;
        public float StrikeAgiMult { get; set; } = 0.55f;
        public float FinisherDelay { get; set; } = 0.22f;
        public float FinisherAgiMult { get; set; } = 1.23f;
        public float FinisherStun { get; set; } = 0.35f;
        public float ReappearLock { get; set; } = 0.12f;

        public bool Vanished { get; private set; }
        public Vector2 StormCenter { get; private set; }
        public float StormRemaining { get; private set; }
        public float StormTotalDuration { get; private set; }
        public float NextEventIn { get; private set; }
        public int StrikesFired { get; private set; }
        public bool FinisherFired { get; private set; }
        public int StormSeed { get; private set; }
        public int LockedTargetId { get; private set; } = -1;
        public bool IsSingleTargetLock => Vanished && LockedTargetId >= 0;

        public bool ShadowEntering { get; internal set; }
        public float ShadowEnterRemaining { get; internal set; }
        public bool ShadowActive { get; internal set; }
        public bool ShadowBursting { get; internal set; }
        public float ShadowBurstRemaining { get; internal set; }
        public float ShadowBurstTotalDuration { get; internal set; }
        public Vector2 ShadowExitDir { get; internal set; }
        public int ShadowHostId { get; internal set; } = -1;
        public float ShadowRemaining { get; internal set; }
        public bool ShadowFromW { get; internal set; }
        public float ShadowEnterHeight { get; internal set; }
        public float ShadowChargeElapsed { get; internal set; }

        public float ShadowChargeFraction =>
            ShadowActive && HeiTalents.ShadowChargeDuration > 1e-4f
                ? Math.Clamp(ShadowChargeElapsed / HeiTalents.ShadowChargeDuration, 0f, 1f)
                : 0f;

        public float CurrentShadowChargeRadius =>
            ShadowActive
                ? HeiTalents.ShadowChargeMinRadius + (HeiTalents.ShadowChargeMaxRadius - HeiTalents.ShadowChargeMinRadius) * ShadowChargeFraction
                : 0f;

        readonly List<Unit> scratchTargets = new List<Unit>(4);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float CastTimeFor(Unit caster) =>
            HeiTalents.HasPhantomStorm(caster) ? HeiTalents.PhantomStormCastTime : CastTime;
        protected override float MinCastTime => MathF.Min(CastTime, HeiTalents.PhantomStormCastTime);
        public override float CastAnimationRateScale(Unit caster) =>
            HeiTalents.HasPhantomStorm(caster) && CastTime > 1e-4f
                ? CastTime / HeiTalents.PhantomStormCastTime
                : 1f;
        internal override bool IgnoresStunDuringCast(Unit caster) =>
            HeiTalents.HasPhantomStorm(caster) && !ShadowEntering && !ShadowActive && !ShadowBursting && !Vanished;
        public override float RangeHint => Radius;
        public override float RangeHintFor(Unit caster) =>
            ShadowActive ? HeiTalents.ShadowExitDashDistance
            : (HeiTalents.HasPhantomStorm(caster) ? TargetCastRange : Radius);
        public override float InnerRangeHintFor(Unit caster) =>
            !ShadowActive && HeiTalents.HasPhantomStorm(caster) && Radius < TargetCastRange ? Radius : 0f;
        public override float UnitCastRangeFor(Unit caster) =>
            !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished && HeiTalents.HasPhantomStorm(caster)
                ? TargetCastRange
                : 0f;
        public override float OptionalUnitTargetRangeFor(Unit caster) => 0f;
        public override float AreaHint => Radius;
        public override float AreaHintFor(Unit caster) => ShadowActive || ShadowBursting ? 0f : Radius;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AimOnHudClick => false;
        public override bool AimOnHudClickFor(Unit caster) =>
            ShadowActive || HeiTalents.HasPhantomStorm(caster) || HeiTalents.HasShadowInfiltration(caster);
        public override bool AllowsOptionalUnitTarget(Unit caster) =>
            !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished
            && (HeiTalents.HasPhantomStorm(caster) || HeiTalents.HasShadowInfiltration(caster));
        public override bool UsableInBuyPhaseFor(Unit owner) =>
            HeiTalents.HasShadowInfiltration(owner) && !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished;
        public override bool CanBypassCooldown(Unit caster) => ShadowActive;

        public bool UsesEnemyHeroPicker(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.InBuyPhase
            && HeiTalents.HasShadowInfiltration(caster)
            && !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished;

        public bool CanPickEnemyHero(Simulation sim, Unit caster, Unit target) =>
            target != null && target.IsAlive && target.Kind == UnitKind.Hero && target.Team != caster.Team;

        internal override bool AffectsUnitHeight => true;
        internal override bool GrantsFreePathingActive(Unit caster) => ShadowEntering && ShadowFromW;
        internal override bool IsHiddenFromMapActive(Unit caster) => Vanished || ShadowActive || ShadowBursting;
        internal override bool BlocksActions(Unit caster) => Vanished || ShadowActive || ShadowEntering || ShadowBursting;
        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (Vanished || ShadowEntering || ShadowBursting) return true;
            if (!ShadowActive) return false;
            int myIndex = caster != null ? caster.abilities.IndexOf(this) : -1;
            return !(order.Kind == OrderKind.Cast && order.AbilityIndex == myIndex);
        }
        internal override bool HasSnapshotState => Vanished || ShadowActive || ShadowEntering || ShadowBursting;

        public static HeiR FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiR
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 1.0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 36.0f),
                Radius = Math.Max(100f, Kv1.Float(v, "radius", 350f)),
                TargetCastRange = Math.Max(150f, Kv1.Float(v, "target_cast_range", HeiTalents.PhantomStormTargetRange)),
                StormDuration = Math.Max(0.4f, Kv1.Float(v, "storm_duration", 1.65f)),
                FirstStrikeDelay = Math.Max(0.02f, Kv1.Float(v, "first_strike_delay", 0.10f)),
                StrikeCount = Math.Clamp((int)Kv1.Float(v, "strike_count", 7f), 1, 24),
                StrikeInterval = Math.Max(0.05f, Kv1.Float(v, "strike_interval", 0.20f)),
                StrikeAgiMult = Math.Max(0f, Kv1.Float(v, "strike_agi_mult", 0.55f)),
                FinisherDelay = Math.Max(0.05f, Kv1.Float(v, "finisher_delay", 0.22f)),
                FinisherAgiMult = Math.Max(0f, Kv1.Float(v, "finisher_agi_mult", 1.23f)),
                FinisherStun = Math.Max(0f, Kv1.Float(v, "finisher_stun", 0.35f)),
                ReappearLock = Math.Max(0f, Kv1.Float(v, "reappear_lock", 0.12f)),
            };
        }

        public static HeiR Of(Unit unit) => unit?.FindAbility<HeiR>();

        static float EffectiveDamageMultiplier(Unit caster) =>
            HeiTalents.HasNightEyes(caster) ? HeiTalents.NightEyesRDamageMultiplier : 1f;

        public float RawStrikeDamage(Unit caster) => (caster?.Agility ?? 0f) * StrikeAgiMult * EffectiveDamageMultiplier(caster);
        public float RawFinisherDamage(Unit caster) => (caster?.Agility ?? 0f) * FinisherAgiMult * EffectiveDamageMultiplier(caster);
        public float RawTotalDamage(Unit caster) => RawStrikeDamage(caster) * StrikeCount + RawFinisherDamage(caster);
        public float RawShadowExitStrikeDamage(Unit caster) => (caster?.Agility ?? 0f) * HeiTalents.ShadowExitStrikeAgiMult * EffectiveDamageMultiplier(caster);
        public float RawShadowExitDamage(Unit caster) => (caster?.Agility ?? 0f) * HeiTalents.ShadowExitAgiMult * EffectiveDamageMultiplier(caster);
        public static bool IsHeavyConductiveProp(MapPropKind kind) =>
            kind == MapPropKind.Car || kind == MapPropKind.VendingMachine || kind == MapPropKind.StreetLamp;
        public float RawShadowPropDamage(Unit caster, MapPropKind kind) =>
            (caster?.Agility ?? 0f)
            * (IsHeavyConductiveProp(kind) ? HeiTalents.ShadowPropHeavyAgiMult : HeiTalents.ShadowPropLightAgiMult)
            * EffectiveDamageMultiplier(caster);

        public static float EffectiveStormSpeed(Unit caster) =>
            HeiTalents.HasPhantomStorm(caster) ? HeiTalents.PhantomStormSpeedMultiplier : 1f;

        public float EffectiveStormDuration =>
            MathF.Max(StormDuration, FirstStrikeDelay + Math.Max(0, StrikeCount - 1) * StrikeInterval + FinisherDelay + 0.13f);

        public float EffectiveStormDurationFor(Unit caster) => EffectiveStormDuration / EffectiveStormSpeed(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Vanished && !ShadowActive && !ShadowEntering && !ShadowBursting;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (ShadowEntering || ShadowBursting) return false;
            if (ShadowActive)
                return sim != null && caster != null && caster.IsAlive
                    && !sim.Rounds.InBuyPhase && !caster.IsStunned && !caster.IsSilenced;
            if (!Vanished && CanShadowEnterFromW(caster))
                return sim != null && caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && !caster.HasModifierActionBlocker
                    && IsReady
                    && CanCast(sim, caster)
                    && !HeiQ.HasNonGrappleActionBlocker(caster, HeiW.Of(caster));
            return base.CanUseInCurrentState(sim, caster);
        }

        bool IsValidStormLockTarget(Simulation sim, Unit caster, Unit target) =>
            sim != null && caster != null && target != null && target != caster
            && target.IsAlive && target.Kind != UnitKind.Ward && target.Team != caster.Team
            && sim.CanHitEnemy(caster, target, isDirect: true);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (ShadowActive || ShadowEntering || ShadowBursting)
                return true;
            if (UsesEnemyHeroPicker(sim, caster))
                return target.Unit != null && CanPickEnemyHero(sim, caster, target.Unit);
            if (!Vanished && CanShadowEnterFromW(caster))
                return target.Unit == null || target.Unit == caster || CanPickEnemyHero(sim, caster, target.Unit);
            if (target.Unit == null || target.Unit == caster)
                return true;
            if (sim == null || caster == null)
                return false;

            bool hasYellow = HeiTalents.HasPhantomStorm(caster);
            bool hasRed = HeiTalents.HasShadowInfiltration(caster);
            if (hasYellow && !hasRed)
                return IsValidStormLockTarget(sim, caster, target.Unit);
            if (hasYellow && hasRed)
            {
                float dist = Vector2.Distance(caster.Position, sim.SeenPosition(caster, target.Unit));
                if (dist <= TargetCastRange + 15f)
                    return IsValidStormLockTarget(sim, caster, target.Unit);
                return CanPickEnemyHero(sim, caster, target.Unit);
            }
            return hasRed && CanPickEnemyHero(sim, caster, target.Unit);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Vanished && StormTotalDuration > 1e-4f && StormRemaining > 0f)
            {
                remainingSeconds = StormRemaining;
                return Math.Clamp(StormRemaining / StormTotalDuration, 0f, 1f);
            }
            if (ShadowEntering)
            {
                remainingSeconds = ShadowEnterRemaining;
                return HeiTalents.ShadowEnterDuration > 1e-4f
                    ? Math.Clamp(ShadowEnterRemaining / HeiTalents.ShadowEnterDuration, 0f, 1f)
                    : 0f;
            }
            if (ShadowBursting && ShadowBurstTotalDuration > 1e-4f && ShadowBurstRemaining > 0f)
            {
                remainingSeconds = ShadowBurstRemaining;
                return Math.Clamp(ShadowBurstRemaining / ShadowBurstTotalDuration, 0f, 1f);
            }
            if (ShadowActive)
            {
                remainingSeconds = ShadowRemaining;
                if (sim != null && sim.Rounds.InBuyPhase)
                    return 1f;
                float maxDur = ShadowFromW ? HeiTalents.ShadowFromWMaxDuration : HeiTalents.ShadowFollowMaxDuration;
                return maxDur > 1e-4f
                    ? Math.Clamp(ShadowRemaining / maxDur, 0f, 1f)
                    : 1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        void EmitCue(Simulation sim, Unit caster, Vector2 pos, int cue)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        static void ClearCasterTransientActions(Simulation sim, Unit caster)
        {
            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.ClearBufferedOrders();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
        }

        static float ApplyAbilityMagicalDamage(Simulation sim, Unit caster, Unit target, float rawDmg)
        {
            if (!sim.IsAuthority || !(rawDmg > 0f)) return 0f;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Ability;
            try { return sim.ApplyMagicalDamage(caster, target, rawDmg, isDirect: true); }
            finally { sim.activeDamageSource = prevSource; }
        }

        void CollectCombatEnemiesInRadius(Simulation sim, Unit caster, Vector2 origin, float radius)
        {
            scratchTargets.Clear();
            float r2 = radius * radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == caster || !u.IsAlive || !u.IsTargetable || u.Team == caster.Team)
                    continue;
                if (u.Kind != UnitKind.Hero && (u.Kind != UnitKind.Master || (u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand)))
                    continue;
                if (Vector2.DistanceSquared(origin, u.Position) <= r2)
                    scratchTargets.Add(u);
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);

            if (HeiTalents.HasPhantomStorm(caster) && caster.CastTarget.Unit is Unit targetUnit
                && targetUnit != caster && targetUnit.Team != caster.Team && targetUnit.IsAlive)
            {
                var dir = Simulation.SafeDirection(caster.Position, targetUnit.Position, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            EmitCue(sim, caster, caster.Position, CueCastStart);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (caster == null || !caster.IsAlive || ShadowActive || ShadowBursting) return;
            if (ShadowEntering)
                AbortShadowEnter(sim, caster);
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && ShadowEntering && ShadowFromW ? ShadowEnterHeight : 0f;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            ClearCasterTransientActions(sim, caster);
            HeiDaggerNetwork.Of(caster)?.RefillCharges(caster);

            int lockedId = -1;
            Vector2 center = caster.Position;
            if (HeiTalents.HasPhantomStorm(caster) && target.Unit is Unit lockUnit
                && lockUnit != caster && lockUnit.IsAlive && lockUnit.IsTargetable
                && lockUnit.Kind != UnitKind.Ward && lockUnit.Team != caster.Team)
            {
                lockedId = lockUnit.Id;
                center = lockUnit.Position;
            }

            float speed = EffectiveStormSpeed(caster);
            float totalDur = EffectiveStormDurationFor(caster);
            Vanished = true;
            LockedTargetId = lockedId;
            StormCenter = center;
            StormTotalDuration = totalDur;
            StormRemaining = totalDur;
            NextEventIn = FirstStrikeDelay / speed;
            StrikesFired = 0;
            FinisherFired = false;
            StormSeed = unchecked((int)(sim.Tick * 2654435761u) ^ (caster.Id * 73856093));
            EmitCue(sim, caster, caster.Position, CueVanish);

            if (HeiTalents.HasShadowInfiltration(caster))
                HeiDaggerNetwork.Of(caster)?.ScatterRingFromAoER(sim, caster, center, HeiTalents.AoERDaggerRingRadius, HeiTalents.AoERDaggerRingCount);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ShadowEntering)
            {
                StepShadowEntering(sim, caster, dt);
                return;
            }
            if (ShadowBursting)
            {
                StepShadowBursting(sim, caster, dt);
                return;
            }
            if (ShadowActive)
            {
                StepShadowActive(sim, caster, dt);
                return;
            }

            if (!Vanished)
            {
                if (caster != null && caster.IsAlive && caster.Casting == this
                    && HeiTalents.HasPhantomStorm(caster)
                    && caster.CastTarget.Unit is Unit castTarget
                    && castTarget != caster && castTarget.Team != caster.Team && castTarget.IsAlive)
                {
                    var dir = Simulation.SafeDirection(caster.Position, castTarget.Position, caster.Facing, out _);
                    Simulation.Face(caster, dir, instant: true);
                }
                return;
            }
            if (caster == null || !caster.IsAlive)
            {
                ClearStorm();
                return;
            }

            if (LockedTargetId >= 0)
            {
                var locked = sim.GetUnit(LockedTargetId);
                if (locked == null || !locked.IsAlive)
                {
                    FinishStorm(sim, caster);
                    return;
                }
                if (locked.IsTargetable)
                    StormCenter = locked.Position;
            }

            caster.Position = StormCenter;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.Knockback = null;

            float stormSpeed = EffectiveStormSpeed(caster);
            StormRemaining = MathF.Max(0f, StormRemaining - dt);
            NextEventIn -= dt;

            int guard = 0;
            while (Vanished && (!FinisherFired || StrikesFired < StrikeCount) && NextEventIn <= 1e-4f && guard++ < 8)
            {
                if (StrikesFired < StrikeCount)
                {
                    int strikeIndex = StrikesFired;
                    StrikesFired++;
                    FireStrike(sim, caster, strikeIndex, isFinisher: false);
                    if (!Vanished) return;
                    NextEventIn += (StrikesFired < StrikeCount ? StrikeInterval : FinisherDelay) / stormSpeed;
                }
                else if (!FinisherFired)
                {
                    FinisherFired = true;
                    FireStrike(sim, caster, StrikeCount, isFinisher: true);
                    if (!Vanished) return;
                    NextEventIn = float.PositiveInfinity;
                }
            }

            if (Vanished && LockedTargetId >= 0)
            {
                var locked = sim.GetUnit(LockedTargetId);
                if (locked == null || !locked.IsAlive)
                {
                    FinishStorm(sim, caster);
                    return;
                }
            }

            if (Vanished && StormRemaining <= 1e-4f)
                FinishStorm(sim, caster);
        }

        void FireStrike(Simulation sim, Unit caster, int strikeIndex, bool isFinisher)
        {
            CollectTargetsInRadius(sim, caster);
            Vector2 cuePos = isFinisher ? StormCenter : ComputeStrikeVisualPosition(strikeIndex, Radius);
            EmitCue(sim, caster, cuePos, isFinisher ? CueFinisher : CueStrike);
            ApplyStormStrikeHits(sim, caster, strikeIndex,
                isFinisher ? RawFinisherDamage(caster) : RawStrikeDamage(caster),
                isFinisher ? FinisherStun : 0f,
                isSingleLock: LockedTargetId >= 0,
                fallbackDir: caster.Facing);
        }

        void ApplyStormStrikeHits(Simulation sim, Unit caster, int strikeIndex, float rawDmg, float stunDuration, bool isSingleLock, Vector2 fallbackDir)
        {
            if (scratchTargets.Count == 0) return;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            for (int i = 0; i < scratchTargets.Count; i++)
            {
                var target = scratchTargets[i];
                if (target == null || !target.IsAlive || !target.IsTargetable) continue;
                if (!sim.CanAffect(caster, target, isDirect: true)) continue;

                Vector2 attackOrigin = StormCenter;
                Vector2 hitDir;
                if (isSingleLock || Vector2.DistanceSquared(StormCenter, target.Position) < 1f)
                {
                    float ang = strikeIndex * 2.3999632f + (StormSeed & 255) * 0.02454369f;
                    hitDir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                    attackOrigin = target.Position - hitDir * 120f;
                }
                else
                {
                    hitDir = Simulation.SafeDirection(StormCenter, target.Position, fallbackDir, out _);
                }

                float estDmg = sim.EstimateHitDamage(caster, target, rawDmg, magical: true);
                var def = sim.ResolveDefense(
                    target, level, hitDir, attackOrigin,
                    canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                    isUnitTargeted: isSingleLock);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    continue;

                ApplyAbilityMagicalDamage(sim, caster, target, rawDmg);

                if (sim.IsAuthority && target.IsAlive && target.IsTargetable && stunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, stunDuration, isDirect: true);

                EmitCue(sim, caster, target.Position, CueStrikeHit);
            }

            scratchTargets.Clear();
        }

        void CollectTargetsInRadius(Simulation sim, Unit caster)
        {
            scratchTargets.Clear();
            if (LockedTargetId >= 0)
            {
                var locked = sim.GetUnit(LockedTargetId);
                if (locked != null && locked != caster && locked.IsAlive && locked.IsTargetable && locked.Team != caster.Team)
                    scratchTargets.Add(locked);
                return;
            }

            float r2 = Radius * Radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == caster || !u.IsAlive || !u.IsTargetable) continue;
                if (u.Team == caster.Team) continue;
                if (Vector2.DistanceSquared(StormCenter, u.Position) <= r2)
                    scratchTargets.Add(u);
            }
        }

        Vector2 ComputeStrikeVisualPosition(int strikeIndex, float areaRadius)
        {
            if (scratchTargets.Count > 0)
            {
                var picked = scratchTargets[strikeIndex % scratchTargets.Count];
                return picked.Position;
            }
            uint h = unchecked((uint)(StormSeed ^ (strikeIndex * 0x45d9f3b)));
            h = unchecked((h ^ (h >> 16)) * 0x45d9f3b);
            h = unchecked(h ^ (h >> 16));
            float angle = strikeIndex * 2.3999632f + (h & 1023u) * (MathF.PI * 2f / 1024f);
            float radialFrac = 0.24f + ((h >> 10) & 1023u) / 1023f * 0.56f;
            return StormCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (areaRadius * radialFrac);
        }

        void FinishStorm(Simulation sim, Unit caster)
        {
            Vector2 emergePos = StormCenter;
            Unit locked = LockedTargetId >= 0 ? sim.GetUnit(LockedTargetId) : null;
            bool sameZoneAsLocked = true;
            if (locked != null && sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte stormZone = sim.Nav.ZoneId(StormCenter.X, StormCenter.Y);
                byte lockZone = sim.Nav.ZoneId(locked.Position.X, locked.Position.Y);
                if (stormZone != MapNavGrid.ZoneOutside && lockZone != MapNavGrid.ZoneOutside && stormZone != lockZone)
                    sameZoneAsLocked = false;
            }
            if (locked != null && locked.IsAlive && !locked.IsHiddenFromMap && sameZoneAsLocked)
            {
                var behind = -Simulation.SafeForward(locked);
                var cand = locked.Position + behind * 115f;
                emergePos = sim.Nav != null && sim.Nav.IsLoaded
                    ? (sim.Nav.TraceSegment(locked.Position, cand, out _) ? cand : sim.Nav.SettleDashPosition(cand, locked.Position))
                    : cand;
            }
            else if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(emergePos.X, emergePos.Y))
            {
                emergePos = sim.Nav.SettleDashPosition(emergePos, emergePos);
            }

            ClearStorm();
            caster.Position = emergePos;
            if (locked != null && locked.IsAlive)
            {
                var faceDir = Simulation.SafeDirection(emergePos, locked.Position, caster.Facing, out _);
                Simulation.Face(caster, faceDir, instant: true);
            }
            caster.LastTeleportTick = sim.Tick;
            if (ReappearLock > 0f)
                caster.LockRemaining = MathF.Max(caster.LockRemaining, ReappearLock);

            EmitCue(sim, caster, emergePos, CueReappear);
        }

        void ClearStorm()
        {
            Vanished = false;
            LockedTargetId = -1;
            StormCenter = default;
            StormRemaining = 0f;
            StormTotalDuration = 0f;
            NextEventIn = 0f;
            StrikesFired = 0;
            FinisherFired = false;
            StormSeed = 0;
            scratchTargets.Clear();
        }

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (owner == null || dispelledTarget == null) return;
            if (Vanished && LockedTargetId == dispelledTarget.Id)
            {
                Vector2 emergePos = StormCenter;
                ClearStorm();
                EmergeAfterDispel(sim, owner, emergePos);
                return;
            }
            if (ShadowBursting && ShadowHostId == dispelledTarget.Id)
            {
                Vector2 emergePos = StormCenter;
                ClearShadow();
                EmergeAfterDispel(sim, owner, emergePos);
            }
        }

        void EmergeAfterDispel(Simulation sim, Unit caster, Vector2 origin)
        {
            if (sim == null || caster == null) return;
            Vector2 emergePos = caster.IsAlive ? sim.FindClearSpace(caster, origin) : origin;
            if (caster.IsAlive)
            {
                caster.Position = emergePos;
                caster.LastTeleportTick = sim.Tick;
                if (ReappearLock > 0f)
                    caster.LockRemaining = MathF.Max(caster.LockRemaining, ReappearLock);
            }
            EmitCue(sim, caster, emergePos, CueShadowBroken);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) { ClearStorm(); ClearShadow(); }
        internal override void CancelActive(Simulation sim, Unit caster) { ClearStorm(); AbortShadowEnter(sim, caster); }
        internal override void OnRoundReset(Simulation sim, Unit caster) { ClearStorm(); ClearShadow(); }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = (byte)(
                (Vanished ? 1 : 0)
                | (ShadowActive ? 2 : 0)
                | (ShadowEntering ? 4 : 0)
                | (ShadowBursting ? 8 : 0)
                | ((ShadowActive || ShadowEntering) && ShadowFromW ? 16 : 0));
            w.Write(flags);
            if (Vanished)
            {
                w.Write(LockedTargetId);
                w.Write(StormCenter.X);
                w.Write(StormCenter.Y);
                w.Write(StormRemaining);
                w.Write(StormTotalDuration);
                w.Write(NextEventIn);
                w.Write((byte)Math.Clamp(StrikesFired, 0, 64));
                w.Write(FinisherFired);
                w.Write(StormSeed);
            }
            if (ShadowActive)
            {
                w.Write(ShadowHostId);
                w.Write(ShadowRemaining);
                w.Write(ShadowChargeElapsed);
            }
            else if (ShadowEntering)
            {
                w.Write(ShadowHostId);
                w.Write(ShadowEnterRemaining);
                if (ShadowFromW)
                    w.Write(ShadowEnterHeight);
            }
            else if (ShadowBursting)
            {
                w.Write(ShadowHostId);
                w.Write(StormCenter.X);
                w.Write(StormCenter.Y);
                w.Write(ShadowExitDir.X);
                w.Write(ShadowExitDir.Y);
                w.Write(ShadowBurstRemaining);
                w.Write(ShadowBurstTotalDuration);
                w.Write(NextEventIn);
                w.Write((byte)Math.Clamp(StrikesFired, 0, 64));
                w.Write(StormSeed);
                WriteShadowBurstAccum(w);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            bool readVanished = (flags & 1) != 0;
            bool readShadow = (flags & 2) != 0;
            bool readEntering = (flags & 4) != 0;
            bool readBursting = (flags & 8) != 0;
            bool readFromW = (flags & 16) != 0;
            int shadowBits = (readShadow ? 1 : 0) + (readEntering ? 1 : 0) + (readBursting ? 1 : 0);
            if ((flags & ~0x1F) != 0 || shadowBits > 1 || (readVanished && shadowBits > 0)
                || (readFromW && !readShadow && !readEntering))
                throw new InvalidDataException("Bad HeiR snapshot flags.");

            if (readVanished)
            {
                Vanished = true;
                LockedTargetId = r.ReadInt32();
                StormCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
                StormRemaining = r.ReadSingle();
                StormTotalDuration = r.ReadSingle();
                NextEventIn = r.ReadSingle();
                StrikesFired = r.ReadByte();
                FinisherFired = r.ReadBoolean();
                StormSeed = r.ReadInt32();

                if (LockedTargetId < -1
                    || !Simulation.IsFinite(StormCenter)
                    || !(StormRemaining >= 0f && StormRemaining <= 30f)
                    || !(StormTotalDuration > 0f && StormTotalDuration <= 30f)
                    || !(float.IsFinite(NextEventIn) || float.IsPositiveInfinity(NextEventIn))
                    || NextEventIn < -1f
                    || StrikesFired > 64)
                    throw new InvalidDataException("Bad HeiR snapshot state.");
            }
            else
            {
                ClearStorm();
            }

            if (readShadow)
            {
                int hostId = r.ReadInt32();
                float rem = r.ReadSingle();
                float chargeElapsed = r.ReadSingle();
                if (hostId < 0 || sim.GetUnit(hostId) == null
                    || !(rem >= 0f && rem <= 60f)
                    || !(chargeElapsed >= 0f && chargeElapsed <= 30f))
                    throw new InvalidDataException("Bad HeiR shadow snapshot state.");

                ClearShadow();
                ShadowActive = true;
                ShadowHostId = hostId;
                ShadowRemaining = rem;
                ShadowFromW = readFromW;
                ShadowChargeElapsed = chargeElapsed;
            }
            else if (readEntering)
            {
                int hostId = r.ReadInt32();
                float rem = r.ReadSingle();
                float enterHeight = readFromW ? r.ReadSingle() : 0f;
                if (hostId < 0 || sim.GetUnit(hostId) == null || !(rem >= 0f && rem <= 10f)
                    || !float.IsFinite(enterHeight) || enterHeight < 0f || enterHeight > 3000f)
                    throw new InvalidDataException("Bad HeiR shadow entry snapshot state.");

                ClearShadow();
                ShadowEntering = true;
                ShadowHostId = hostId;
                ShadowEnterRemaining = rem;
                ShadowFromW = readFromW;
                ShadowEnterHeight = enterHeight;
            }
            else if (readBursting)
            {
                int hostId = r.ReadInt32();
                var center = new Vector2(r.ReadSingle(), r.ReadSingle());
                var exitDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rem = r.ReadSingle();
                float total = r.ReadSingle();
                float nextIn = r.ReadSingle();
                byte strikes = r.ReadByte();
                int seed = r.ReadInt32();
                ReadShadowBurstAccum(r);

                if (hostId < -1 || (hostId >= 0 && sim.GetUnit(hostId) == null)
                    || !Simulation.IsFinite(center)
                    || !Simulation.IsFinite(exitDir)
                    || !(rem >= 0f && rem <= 10f)
                    || !(total > 0f && total <= 10f)
                    || !(float.IsFinite(nextIn) || float.IsPositiveInfinity(nextIn))
                    || nextIn < -1f
                    || strikes > 64)
                {
                    scratchBurstAccum.Clear();
                    throw new InvalidDataException("Bad HeiR shadow burst snapshot state.");
                }

                ClearShadow();
                ShadowBursting = true;
                ShadowHostId = hostId;
                StormCenter = center;
                ShadowExitDir = exitDir;
                ShadowBurstRemaining = rem;
                ShadowBurstTotalDuration = total;
                NextEventIn = nextIn;
                StrikesFired = strikes;
                StormSeed = seed;
                CommitScratchBurstAccum();
            }
            else
            {
                ClearShadow();
            }
        }

        internal override void ResetSnapshotState() { ClearStorm(); ClearShadow(); }
    }
}
