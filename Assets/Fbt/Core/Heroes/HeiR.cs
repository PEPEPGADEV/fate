using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei R ("Шквал Чёрного Жнеца"): after a 1.0 s cast time, Hei refills all electric dagger charges, vanishes
    /// from the map (untargetable, invulnerable, no collision), and unleashes 7 rapid shadow-electric strikes across a
    /// 350 u AoE around his cast spot, culminating in a converging cross-cut finisher before Hei reappears.
    /// With red talent <see cref="HeiTalents.ContractorJudgment"/>:
    /// - R becomes unit-targeted (enemy or self on ground; enemy-only while airborne in <see cref="HeiW"/>).
    /// - Self-targeted R acts as the AoE form: 23 s CD, casts in 0.8 s, runs 30% faster, and scatters 6 linked electric daggers.
    /// - Targeted R on an enemy scales with 0–5 lightning conditions (low HP, isolated, unseen at cast start, night,
    ///   previously targeted by R this round): 0 = finisher only; 1 = 7 strikes + finisher; 2 = 7 strikes become pure
    ///   damage delivered with the finisher in one impact; 3 = scatters 6 daggers around target; 4 = unlimited cast range;
    ///   5 = electrifies conductive map props within 750 u and pulls all electrified props within 1500 u.
    /// - Targeted R applies a 15 s <see cref="HeiRMarkModifier"/> (reveals target + reduces target's personal sight of
    ///   Hei by 9% per lightning stack) and has a 20 s + 3.5 s/stack cooldown.
    /// </summary>
    public sealed partial class HeiR : Ability, ITargetConditionBarAbility
    {
        public const string Name = "hei_r";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;

        public const int CueCastStart = 1;
        public const int CueVanish = 2;
        public const int CueStrike = 3;
        public const int CueStrikeHit = 4;
        public const int CueFinisher = 5;
        public const int CueReappear = 6;
        public const int CueShadowEnterStart = 7;
        public const int CueShadowEnter = 8;
        public const int CueDispelBroken = 12;
        public const int CueShadowBroken = 13;
        public const int CuePropsLaunch = 14;
        public const int CuePropImpact = 15;

        public const byte CondLowHp = 1 << 0;
        public const byte CondIsolated = 1 << 1;
        public const byte CondUnseen = 1 << 2;
        public const byte CondNight = 1 << 3;
        public const byte CondPreviouslyTargeted = 1 << 4;

        public int CombatLevel { get; set; } = 2;
        public float Radius { get; set; } = 350f;
        public float TargetCastRange { get; set; } = HeiTalents.RedRTargetRange;
        public float StormDuration { get; set; } = 1.65f;
        public float FirstStrikeDelay { get; set; } = 0.10f;
        public int StrikeCount { get; set; } = 7;
        public float StrikeInterval { get; set; } = 0.20f;
        public float StrikeAgiMult { get; set; } = 0.44f;
        public float FinisherDelay { get; set; } = 0.22f;
        public float FinisherAgiMult { get; set; } = 0.98f;
        public float FinisherStun { get; set; } = 0f;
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
        public int StormLightningStacks { get; private set; }
        public int AccumulatedStrikes { get; private set; }
        public bool IsSingleTargetLock => Vanished && LockedTargetId >= 0;

        public bool CastIsTargeted { get; internal set; }
        public int CastLightningStacks { get; internal set; }
        public byte CastLightningMask { get; internal set; }
        public bool CastFromW { get; internal set; }
        public float CastAirHeight { get; internal set; }
        public float LastAppliedCooldownTotal { get; internal set; }

        // 4+ lightning shadow infiltration state (enter enemy's shadow for up to 5 s at 4 bolts / 10 s at 5 bolts).
        public bool ShadowActive { get; private set; }
        public int ShadowHostId { get; private set; } = -1;
        public float ShadowRemaining { get; private set; }
        public float ShadowTotalDuration { get; private set; }
        public int ShadowLightningStacks { get; private set; }
        public bool ShadowEnteredFromW { get; private set; }
        public float ShadowEnterHeight { get; private set; }

        public bool IsShadowEntering(Unit caster) =>
            caster != null && caster.Casting == this && CastIsTargeted && CastLightningStacks >= 4;

        public static float ShadowMaxDurationForStacks(int stacks) =>
            stacks >= 5 ? HeiTalents.RedR5ShadowMaxDuration : HeiTalents.RedR4ShadowMaxDuration;

        bool pendingFromW;
        float pendingAirHeight;

        readonly List<Unit> scratchTargets = new List<Unit>(4);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float EffectiveCooldown(Unit caster)
        {
            float raw = HeiTalents.HasContractorJudgment(caster) ? HeiTalents.RedRAoECooldown : Cooldown;
            return caster != null ? raw * caster.CooldownMultiplier : raw;
        }
        public override float CastTimeFor(Unit caster) =>
            HeiTalents.HasContractorJudgment(caster) ? HeiTalents.RedRCastTime : CastTime;
        protected override float MinCastTime => MathF.Min(CastTime, HeiTalents.RedRCastTime);
        public override float CastAnimationRateScale(Unit caster) =>
            HeiTalents.HasContractorJudgment(caster) && CastTime > 1e-4f
                ? CastTime / HeiTalents.RedRCastTime
                : 1f;
        // Delay invisibility strip into PrepareCast so Condition 3 ("unseen when R pressed") sees active stealth,
        // and targeted Red 1 (ContractorJudgment) R preserves invisibility through its cast windup.
        internal override bool BreaksInvisibilityOnCast => false;
        public override bool SuppressesDefaultCastClip(Unit caster) => IsShadowEntering(caster);
        public override float RangeHint => Radius;
        public override float RangeHintFor(Unit caster) =>
            ShadowActive ? 0f : (HeiTalents.HasContractorJudgment(caster) ? TargetCastRange : Radius);
        public override float InnerRangeHintFor(Unit caster) =>
            !ShadowActive && !CanCastRFromW(caster) && HeiTalents.HasContractorJudgment(caster) && Radius < TargetCastRange ? Radius : 0f;
        public override float UnitCastRangeFor(Unit caster) =>
            !Vanished && !ShadowActive && HeiTalents.HasContractorJudgment(caster) ? TargetCastRange : 0f;
        public override float UnitCastRangeFor(Simulation sim, Unit caster, Unit target)
        {
            if (Vanished || ShadowActive || !HeiTalents.HasContractorJudgment(caster) || target == null || target == caster)
                return 0f;
            int stacks = sim != null ? EvaluateLightningConditions(sim, caster, target, out _) : 0;
            if (stacks >= 4)
                return 0f;
            return TargetCastRange + stacks * HeiTalents.RedRRangePerLightning;
        }
        public override float AreaHint => Radius;
        public override float AreaHintFor(Unit caster) => HeiTalents.HasContractorJudgment(caster) ? 0f : Radius;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool CanBypassCooldown(Unit caster) => ShadowActive;
        public override bool AimOnHudClick => false;
        public override bool AimOnHudClickFor(Unit caster) => !ShadowActive && HeiTalents.HasContractorJudgment(caster);
        public override bool RequiresUnitTargetFor(Unit caster) =>
            !Vanished && !ShadowActive && HeiTalents.HasContractorJudgment(caster);
        public override bool AllowsSelfTarget(Unit caster) =>
            !Vanished && !ShadowActive && HeiTalents.HasContractorJudgment(caster) && !CanCastRFromW(caster);

        internal override bool AffectsUnitHeight => true;
        internal override bool GrantsFreePathingActive(Unit caster) =>
            CastFromW && caster != null && caster.Casting == this;
        internal override bool IsHiddenFromMapActive(Unit caster) => Vanished || ShadowActive;
        internal override bool BlocksActions(Unit caster) => Vanished || ShadowActive;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Vanished
            || (ShadowActive
                && !(order.Kind == OrderKind.Cast
                    && caster != null
                    && order.AbilityIndex >= 0
                    && order.AbilityIndex < caster.abilities.Count
                    && caster.abilities[order.AbilityIndex] == this));
        internal override bool HasSnapshotState =>
            Vanished
            || ShadowActive
            || CastFromW
            || CastIsTargeted
            || CastLightningStacks != 0
            || (CooldownRemaining > 0f && LastAppliedCooldownTotal > 0f)
            || targetedEnemyIds.Count > 0;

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
                TargetCastRange = Math.Max(150f, Kv1.Float(v, "target_cast_range", HeiTalents.RedRTargetRange)),
                StormDuration = Math.Max(0.4f, Kv1.Float(v, "storm_duration", 1.65f)),
                FirstStrikeDelay = Math.Max(0.02f, Kv1.Float(v, "first_strike_delay", 0.10f)),
                StrikeCount = Math.Clamp((int)Kv1.Float(v, "strike_count", 7f), 1, 24),
                StrikeInterval = Math.Max(0.05f, Kv1.Float(v, "strike_interval", 0.20f)),
                StrikeAgiMult = Math.Max(0f, Kv1.Float(v, "strike_agi_mult", 0.44f)),
                FinisherDelay = Math.Max(0.05f, Kv1.Float(v, "finisher_delay", 0.22f)),
                FinisherAgiMult = Math.Max(0f, Kv1.Float(v, "finisher_agi_mult", 0.98f)),
                FinisherStun = Math.Max(0f, Kv1.Float(v, "finisher_stun", 0f)),
                ReappearLock = Math.Max(0f, Kv1.Float(v, "reappear_lock", 0.12f)),
            };
        }

        public static HeiR Of(Unit unit) => unit?.FindAbility<HeiR>();

        static float EffectiveDamageMultiplier(Unit caster) =>
            HeiTalents.HasNightEyes(caster) ? HeiTalents.NightEyesRDamageMultiplier : 1f;

        public float RawStrikeDamage(Unit caster) => (caster?.Agility ?? 0f) * StrikeAgiMult * EffectiveDamageMultiplier(caster);
        public float RawFinisherDamage(Unit caster) => (caster?.Agility ?? 0f) * FinisherAgiMult * EffectiveDamageMultiplier(caster);
        public float RawTotalDamage(Unit caster) => RawStrikeDamage(caster) * StrikeCount + RawFinisherDamage(caster);
        public static bool IsHeavyConductiveProp(MapPropKind kind) =>
            kind == MapPropKind.Car || kind == MapPropKind.VendingMachine || kind == MapPropKind.StreetLamp;
        public float RawPulledPropDamage(Unit caster, MapPropKind kind) =>
            (caster?.Agility ?? 0f)
            * (IsHeavyConductiveProp(kind) ? HeiTalents.RedR5PropHeavyAgiMult : HeiTalents.RedR5PropLightAgiMult)
            * EffectiveDamageMultiplier(caster);

        public static float EffectiveStormSpeed(Unit caster) =>
            HeiTalents.HasContractorJudgment(caster) ? HeiTalents.RedRStormSpeedMultiplier : 1f;

        public static float TargetedCooldownForStacks(Unit caster, int stacks)
        {
            int s = Math.Clamp(stacks, 0, 5);
            float raw = HeiTalents.RedRTargetBaseCooldown + s * HeiTalents.RedRCooldownPerLightning;
            return caster != null ? raw * caster.CooldownMultiplier : raw;
        }

        public float EffectiveStormDuration =>
            MathF.Max(StormDuration, FirstStrikeDelay + Math.Max(0, StrikeCount - 1) * StrikeInterval + FinisherDelay + 0.13f);

        public float EffectiveStormDurationFor(Unit caster) => EffectiveStormDuration / EffectiveStormSpeed(caster);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            remaining = CooldownRemaining;
            total = CooldownRemaining > 0f && LastAppliedCooldownTotal > 0f
                ? LastAppliedCooldownTotal
                : EffectiveCooldown(caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Vanished;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (ShadowActive)
                return sim != null && !sim.Rounds.InBuyPhase && caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && !caster.HasModifierActionBlocker;
            if (!Vanished && CanCastRFromW(caster))
                return sim != null && caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && !caster.HasModifierActionBlocker
                    && IsReady
                    && CanCast(sim, caster)
                    && !HeiQ.HasNonGrappleActionBlocker(caster, HeiW.Of(caster));
            return base.CanUseInCurrentState(sim, caster);
        }

        internal bool IsValidStormLockTarget(Simulation sim, Unit caster, Unit target) =>
            sim != null && caster != null && target != null && target != caster
            && target.IsAlive && target.Kind != UnitKind.Ward
            && sim.CanHitEnemy(caster, target, isDirect: true);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (ShadowActive)
                return true;
            if (!HeiTalents.HasContractorJudgment(caster))
                return target.Unit == null || target.Unit == caster;
            if (target.Unit == null)
                return false;
            if (target.Unit == caster)
                return !CanCastRFromW(caster);
            return IsValidStormLockTarget(sim, caster, target.Unit);
        }

        public float CastLeashRangeForStacks(int stacks) =>
            stacks >= 4
                ? 0f
                : TargetCastRange + Math.Clamp(stacks, 0, 3) * HeiTalents.RedRRangePerLightning + HeiTalents.RedRCastLeashBuffer;

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CastIsTargeted) return true;
            if (target.Unit == null || !target.Unit.IsAlive || target.Unit.IsHiddenFromMap)
                return false;
            float leash = CastLeashRangeForStacks(CastLightningStacks);
            if (leash > 0f && caster != null && sim != null
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) > leash * leash)
                return false;
            return true;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (ShadowActive && ShadowTotalDuration > 1e-4f && ShadowRemaining > 0f)
            {
                remainingSeconds = ShadowRemaining;
                return Math.Clamp(ShadowRemaining / ShadowTotalDuration, 0f, 1f);
            }
            if (Vanished && StormTotalDuration > 1e-4f && StormRemaining > 0f)
            {
                remainingSeconds = StormRemaining;
                return Math.Clamp(StormRemaining / StormTotalDuration, 0f, 1f);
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

        static float ApplyAbilityCombinedDamage(Simulation sim, Unit caster, Unit target, float effectiveDmg, float preResDmg)
        {
            if (!sim.IsAuthority || !(effectiveDmg > 0f)) return 0f;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Ability;
            try { return sim.ApplyDamage(caster, target, effectiveDmg, preResistanceAmount: preResDmg, isDirect: true); }
            finally { sim.activeDamageSource = prevSource; }
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            CastFromW = pendingFromW;
            CastAirHeight = pendingFromW ? pendingAirHeight : 0f;
            pendingFromW = false;
            pendingAirHeight = 0f;

            bool isTargeted = HeiTalents.HasContractorJudgment(caster)
                && target.Unit != null && target.Unit != caster
                && IsValidStormLockTarget(sim, caster, target.Unit);
            CastIsTargeted = isTargeted;
            if (isTargeted)
            {
                CastLightningStacks = EvaluateLightningConditions(sim, caster, target.Unit, out byte mask);
                CastLightningMask = mask;
            }
            else
            {
                CastLightningStacks = 0;
                CastLightningMask = 0;
            }

            // Non-targeted AoE R strips stealth on cast start; targeted Red 1 R keeps invisibility through cast windup.
            if (!isTargeted && caster != null)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is InvisibleModifier)
                        caster.modifiers.RemoveAt(i);
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (!CastFromW && HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);

            if (CastIsTargeted && caster.CastTarget.Unit is Unit targetUnit
                && caster.IsSkillOpponent(targetUnit) && targetUnit.IsAlive)
            {
                var dir = Simulation.SafeDirection(caster.Position, targetUnit.Position, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            EmitCue(sim, caster, caster.Position,
                CastIsTargeted && CastLightningStacks >= 4 ? CueShadowEnterStart : CueCastStart);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            bool settleAir = CastFromW;
            ClearCastState();
            if (settleAir && sim != null && caster != null && caster.IsAlive
                && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
            {
                caster.Position = sim.FindClearSpace(caster, caster.Position);
                caster.LastTeleportTick = sim.Tick;
            }
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // For 4+ lightning targeted R, Hei enters the enemy's shadow first; cooldown begins on exit/release.
            if (CastIsTargeted && CastLightningStacks >= 4)
            {
                LastAppliedCooldownTotal = TargetedCooldownForStacks(caster, CastLightningStacks);
                CooldownRemaining = 0f;
                return;
            }
            float total = CastIsTargeted
                ? TargetedCooldownForStacks(caster, CastLightningStacks)
                : EffectiveCooldown(caster);
            LastAppliedCooldownTotal = total;
            CooldownRemaining = sim.Wtf ? 0f : total;
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) return;
            float total = CastIsTargeted
                ? TargetedCooldownForStacks(caster, CastLightningStacks)
                : EffectiveCooldown(caster);
            LastAppliedCooldownTotal = total;
            CooldownRemaining = sim.Wtf ? 0f : total;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && CastFromW && owner.Casting == this ? CastAirHeight : 0f;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            bool wasTargeted = CastIsTargeted;
            int stacks = wasTargeted ? Math.Clamp(CastLightningStacks, 0, 5) : 0;
            bool enteredFromW = CastFromW;
            float enteredAirH = CastAirHeight;
            Vector2 departPos = caster.Position;
            ClearCastState();

            ClearCasterTransientActions(sim, caster);
            HeiDaggerNetwork.Of(caster)?.RefillCharges(caster);

            int lockedId = -1;
            Vector2 center = caster.Position;
            Unit lockUnit = null;
            if (wasTargeted && HeiTalents.HasContractorJudgment(caster) && target.Unit is Unit cand
                && cand.IsAlive && cand.IsTargetable
                && cand.Kind != UnitKind.Ward && caster.IsSkillOpponent(cand))
            {
                lockUnit = cand;
                lockedId = cand.Id;
                center = cand.Position;
                RecordTargetedEnemy(lockedId);
            }
            else
            {
                stacks = 0;
            }

            // 4+ lightnings: sink into the target's shadow (up to 5 s at 4 bolts / 10 s at 5 bolts) until recast or expiry.
            if (lockedId >= 0 && stacks >= 4)
            {
                float maxDur = ShadowMaxDurationForStacks(stacks);
                ShadowActive = true;
                ShadowHostId = lockedId;
                ShadowLightningStacks = stacks;
                ShadowTotalDuration = maxDur;
                ShadowRemaining = maxDur;
                ShadowEnteredFromW = enteredFromW;
                ShadowEnterHeight = enteredAirH;
                if (Vector2.DistanceSquared(caster.Position, center) > 400f * 400f)
                    caster.LastTeleportTick = sim.Tick;
                caster.Position = center;
                Simulation.Face(caster, Simulation.SafeForward(lockUnit), instant: true);
                EmitCue(sim, caster, departPos, CueShadowEnter);
                return;
            }

            StartStorm(sim, caster, lockedId, center, stacks);
        }

        void StartStorm(Simulation sim, Unit caster, int lockedId, Vector2 center, int stacks)
        {
            float speed = EffectiveStormSpeed(caster);
            bool finisherOnly = lockedId >= 0 && stacks == 0;
            float totalDur = finisherOnly
                ? (FirstStrikeDelay + 0.13f) / speed
                : EffectiveStormDurationFor(caster);

            Vanished = true;
            LockedTargetId = lockedId;
            StormCenter = center;
            StormLightningStacks = stacks;
            AccumulatedStrikes = 0;
            StormTotalDuration = totalDur;
            StormRemaining = totalDur;
            NextEventIn = FirstStrikeDelay / speed;
            StrikesFired = finisherOnly ? StrikeCount : 0;
            FinisherFired = false;
            StormSeed = unchecked((int)(sim.Tick * 2654435761u) ^ (caster.Id * 73856093));

            if (Vector2.DistanceSquared(caster.Position, StormCenter) > 400f * 400f)
                caster.LastTeleportTick = sim.Tick;
            caster.Position = StormCenter;

            EmitCue(sim, caster, StormCenter, CueVanish);

            if (lockedId < 0)
            {
                if (HeiTalents.HasContractorJudgment(caster) && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net)
                    net.ScatterRingFromAoER(sim, caster, center, HeiTalents.AoERDaggerRingRadius, net.EffectiveMaxCharges(caster));
            }
            else
            {
                if (stacks >= 3 && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net)
                    net.ScatterRingFromAoER(sim, caster, center, HeiTalents.AoERDaggerRingRadius, net.EffectiveMaxCharges(caster));
                if (stacks >= 5)
                    ElectrifyAndPullConductiveProps(sim, caster, center);
            }
        }

        internal void TriggerShadowStormRelease(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !ShadowActive)
                return;

            int hostId = ShadowHostId;
            int stacks = Math.Clamp(ShadowLightningStacks, 4, 5);
            float cdTotal = TargetedCooldownForStacks(caster, stacks);
            ClearShadow();

            LastAppliedCooldownTotal = cdTotal;
            CooldownRemaining = sim.Wtf ? 0f : cdTotal;

            if (!caster.IsAlive)
                return;

            HeiDaggerNetwork.Of(caster)?.RefillCharges(caster);
            var host = sim.GetUnit(hostId);
            if (host != null && host.IsAlive && host.IsTargetable && !host.IsHiddenFromMap && sim.AreHostile(caster, host))
            {
                StartStorm(sim, caster, hostId, host.Position, stacks);
            }
            else
            {
                Vector2 emergePos = sim.FindClearSpace(caster, caster.Position);
                caster.Position = emergePos;
                caster.LastTeleportTick = sim.Tick;
                caster.modifiers.RemoveAll(m => m is HeiShadowExitHasteModifier);
                EmitCue(sim, caster, emergePos, CueShadowBroken);
            }
        }

        void BreakShadow(Simulation sim, Unit caster, bool startCooldown)
        {
            int stacks = Math.Clamp(ShadowLightningStacks, 4, 5);
            ClearShadow();
            if (startCooldown && sim != null && caster != null)
            {
                float cdTotal = TargetedCooldownForStacks(caster, stacks);
                LastAppliedCooldownTotal = cdTotal;
                CooldownRemaining = sim.Wtf ? 0f : cdTotal;
            }
            if (sim == null || caster == null || !caster.IsAlive)
                return;
            Vector2 emergePos = sim.FindClearSpace(caster, caster.Position);
            caster.Position = emergePos;
            caster.LastTeleportTick = sim.Tick;
            caster.modifiers.RemoveAll(m => m is HeiShadowExitHasteModifier);
            EmitCue(sim, caster, emergePos, CueShadowBroken);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => ShadowActive;

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!ShadowActive || sim == null || caster == null || !caster.IsAlive)
                return;
            var host = sim.GetUnit(ShadowHostId);
            if (host == null || !host.IsAlive || host.IsHiddenFromMap || !sim.AreHostile(caster, host) || !HeiTalents.HasContractorJudgment(caster))
            {
                BreakShadow(sim, caster, startCooldown: !sim.Rounds.InBuyPhase);
                return;
            }
            var hostPos = host.Position;
            if (Vector2.DistanceSquared(caster.Position, hostPos) > 400f * 400f)
                caster.LastTeleportTick = sim.Tick;
            caster.Position = hostPos;
            Simulation.Face(caster, Simulation.SafeForward(host), instant: true);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (CooldownRemaining <= 0f && !ShadowActive)
                LastAppliedCooldownTotal = 0f;

            if (ShadowActive)
            {
                if (caster == null || !caster.IsAlive)
                {
                    ClearShadow();
                    return;
                }
                var host = sim.GetUnit(ShadowHostId);
                if (host == null || !host.IsAlive || host.IsHiddenFromMap || !sim.AreHostile(caster, host) || !HeiTalents.HasContractorJudgment(caster))
                {
                    BreakShadow(sim, caster, startCooldown: !sim.Rounds.InBuyPhase);
                    return;
                }
                caster.MoveTarget = null;
                caster.AttackWardId = -1;
                caster.AttackSwingRemaining = 0f;
                if (!sim.Rounds.InBuyPhase)
                {
                    ShadowRemaining = MathF.Max(0f, ShadowRemaining - dt);
                    if (ShadowRemaining <= 1e-4f)
                        TriggerShadowStormRelease(sim, caster);
                }
                return;
            }

            if (!Vanished)
            {
                if (caster != null && caster.IsAlive && caster.Casting == this)
                {
                    if (CastIsTargeted && caster.CastTarget.Unit is Unit castTarget
                        && caster.IsSkillOpponent(castTarget) && castTarget.IsAlive)
                    {
                        var dir = Simulation.SafeDirection(caster.Position, castTarget.Position, caster.Facing, out _);
                        Simulation.Face(caster, dir, instant: true);
                    }
                    if (CastFromW)
                    {
                        float castTotal = MathF.Max(0.05f, CastTimeFor(caster));
                        float progress = Math.Clamp(1f - caster.CastRemaining / castTotal, 0f, 1f);
                        CastAirHeight = MathF.Min(2500f, CastAirHeight + 55f * dt * (1f - progress));
                    }
                }
                else if (CastFromW || CastIsTargeted)
                {
                    OnCastInterrupted(sim, caster);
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

            if (IsSingleTargetLock && StormLightningStacks >= 2)
            {
                if (!isFinisher)
                {
                    if (scratchTargets.Count > 0)
                    {
                        var target = scratchTargets[0];
                        if (target != null && target.IsAlive && target.IsTargetable && sim.CanAffect(caster, target, isDirect: true))
                        {
                            AccumulatedStrikes = Math.Min(64, AccumulatedStrikes + 1);
                            EmitCue(sim, caster, target.Position, CueStrikeHit);
                        }
                    }
                    scratchTargets.Clear();
                    return;
                }

                ApplyPureAccumulatedFinisher(sim, caster, strikeIndex);
                return;
            }

            ApplyStormStrikeHits(sim, caster, strikeIndex,
                isFinisher ? RawFinisherDamage(caster) : RawStrikeDamage(caster),
                isFinisher ? FinisherStun : 0f,
                isSingleLock: LockedTargetId >= 0,
                fallbackDir: caster.Facing);
        }

        void ApplyPureAccumulatedFinisher(Simulation sim, Unit caster, int strikeIndex)
        {
            if (scratchTargets.Count == 0) return;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float pureStrikeRaw = AccumulatedStrikes * RawStrikeDamage(caster);
            float finisherRaw = RawFinisherDamage(caster);

            for (int i = 0; i < scratchTargets.Count; i++)
            {
                var target = scratchTargets[i];
                if (target == null || !target.IsAlive || !target.IsTargetable) continue;
                if (!sim.CanAffect(caster, target, isDirect: true)) continue;

                float ang = strikeIndex * 2.3999632f + (StormSeed & 255) * 0.02454369f;
                var hitDir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var attackOrigin = target.Position - hitDir * 120f;

                float estPure = sim.EstimateHitDamage(caster, target, pureStrikeRaw, magical: false);
                float estFin = sim.EstimateHitDamage(caster, target, finisherRaw, magical: true);
                var def = sim.ResolveDefense(
                    target, level, hitDir, attackOrigin,
                    canParry: true, out _, isProjectile: false, blockedDamage: estPure + estFin,
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                    isUnitTargeted: true);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    continue;

                float effectiveDmg = pureStrikeRaw + finisherRaw * (1f - target.MagicResistance);
                float preResDmg = pureStrikeRaw + finisherRaw;
                ApplyAbilityCombinedDamage(sim, caster, target, effectiveDmg, preResDmg);

                if (sim.IsAuthority && target.IsAlive && target.IsTargetable && FinisherStun > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, FinisherStun, isDirect: true);

                EmitCue(sim, caster, target.Position, CueStrikeHit);
            }

            scratchTargets.Clear();
        }

        void ApplyStormStrikeHits(Simulation sim, Unit caster, int strikeIndex, float rawDmg, float stunDuration, bool isSingleLock, Vector2 fallbackDir)
        {
            if (scratchTargets.Count == 0) return;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            for (int i = 0; i < scratchTargets.Count; i++)
            {
                var target = scratchTargets[i];
                if (target == null || !target.IsAlive || !target.IsTargetable) continue;
                if (!sim.CanHitEnemy(caster, target, isDirect: true)) continue;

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
                if (locked != null && locked != caster && locked.IsAlive && locked.IsTargetable && caster.IsSkillOpponent(locked))
                    scratchTargets.Add(locked);
                return;
            }

            float r2 = Radius * Radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == caster || !u.IsAlive || !u.IsTargetable) continue;
                if (!caster.IsSkillOpponent(u)) continue;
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
            int lockedId = LockedTargetId;
            int stacks = StormLightningStacks;
            Unit locked = lockedId >= 0 ? sim.GetUnit(lockedId) : null;

            if (locked != null && locked.IsAlive && sim.IsAuthority && HeiTalents.HasContractorJudgment(caster))
                ApplyPostRMark(sim, caster, locked, stacks);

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
            caster.modifiers.RemoveAll(m => m is HeiShadowExitHasteModifier);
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

        static void ApplyPostRMark(Simulation sim, Unit caster, Unit target, int stacks)
        {
            byte clampedStacks = (byte)Math.Clamp(stacks, 0, 5);
            float reductionPct = clampedStacks * HeiTalents.RedRVisionReductionPerStackPct;
            var existing = HeiRMarkModifier.Of(target, caster);
            if (existing != null)
            {
                existing.Remaining = HeiTalents.RedRMarkDuration;
                existing.TotalDuration = HeiTalents.RedRMarkDuration;
                existing.ViewerTeam = (sbyte)caster.Team;
                existing.HiddenHeroId = caster.Id;
                existing.Stacks = clampedStacks;
                existing.VisionReductionPercent = reductionPct;
                return;
            }

            var mark = sim.ApplyModifier<HeiRMarkModifier>(target, caster, HeiTalents.RedRMarkDuration, isDirect: true);
            if (mark != null)
            {
                mark.TotalDuration = HeiTalents.RedRMarkDuration;
                mark.ViewerTeam = (sbyte)caster.Team;
                mark.HiddenHeroId = caster.Id;
                mark.Stacks = clampedStacks;
                mark.VisionReductionPercent = reductionPct;
            }
        }

        void ClearStorm()
        {
            Vanished = false;
            LockedTargetId = -1;
            StormCenter = default;
            StormLightningStacks = 0;
            AccumulatedStrikes = 0;
            StormRemaining = 0f;
            StormTotalDuration = 0f;
            NextEventIn = 0f;
            StrikesFired = 0;
            FinisherFired = false;
            StormSeed = 0;
            scratchTargets.Clear();
        }

        void ClearCastState()
        {
            CastIsTargeted = false;
            CastLightningStacks = 0;
            CastLightningMask = 0;
            CastFromW = false;
            CastAirHeight = 0f;
            pendingFromW = false;
            pendingAirHeight = 0f;
        }

        void ClearShadow()
        {
            ShadowActive = false;
            ShadowHostId = -1;
            ShadowRemaining = 0f;
            ShadowTotalDuration = 0f;
            ShadowLightningStacks = 0;
            ShadowEnteredFromW = false;
            ShadowEnterHeight = 0f;
        }

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (owner == null || dispelledTarget == null) return;
            if (ShadowActive && ShadowHostId == dispelledTarget.Id)
            {
                int stacks = Math.Clamp(ShadowLightningStacks, 4, 5);
                ClearShadow();
                float cdTotal = TargetedCooldownForStacks(owner, stacks);
                LastAppliedCooldownTotal = cdTotal;
                CooldownRemaining = sim.Wtf ? 0f : cdTotal;
                EmergeAfterDispel(sim, owner, dispelledTarget.Position);
                return;
            }
            if (Vanished && LockedTargetId == dispelledTarget.Id)
            {
                Vector2 emergePos = StormCenter;
                ClearStorm();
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
                caster.modifiers.RemoveAll(m => m is HeiShadowExitHasteModifier);
                if (ReappearLock > 0f)
                    caster.LockRemaining = MathF.Max(caster.LockRemaining, ReappearLock);
            }
            EmitCue(sim, caster, emergePos, CueDispelBroken);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) { ClearStorm(); ClearShadow(); ClearCastState(); }
        internal override void CancelActive(Simulation sim, Unit caster) { ClearStorm(); ClearShadow(); OnCastInterrupted(sim, caster); }
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearStorm();
            ClearShadow();
            ClearCastState();
            LastAppliedCooldownTotal = 0f;
            targetedEnemyIds.Clear();
        }

        internal override void ResetSnapshotState()
        {
            ClearStorm();
            ClearShadow();
            ClearCastState();
            LastAppliedCooldownTotal = 0f;
            targetedEnemyIds.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            bool hasCast = CastFromW || CastIsTargeted || CastLightningStacks != 0;
            bool hasCdTotal = CooldownRemaining > 0f && LastAppliedCooldownTotal > 0f;
            bool hasTracked = targetedEnemyIds.Count > 0;
            byte flags = (byte)(
                (Vanished ? 1 : 0)
                | (hasCast ? 2 : 0)
                | (hasCdTotal ? 4 : 0)
                | (hasTracked ? 8 : 0)
                | (ShadowActive ? 16 : 0));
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
                w.Write((byte)Math.Clamp(StormLightningStacks, 0, 5));
                w.Write((byte)Math.Clamp(AccumulatedStrikes, 0, 64));
            }
            if (hasCast)
            {
                byte castBits = (byte)((CastIsTargeted ? 1 : 0) | (CastFromW ? 2 : 0));
                w.Write(castBits);
                w.Write((byte)Math.Clamp(CastLightningStacks, 0, 5));
                w.Write(CastLightningMask);
                if (CastFromW)
                    w.Write(CastAirHeight);
            }
            if (hasCdTotal)
                w.Write(LastAppliedCooldownTotal);
            if (hasTracked)
                WriteTrackedEnemies(w);
            if (ShadowActive)
            {
                w.Write(ShadowHostId);
                w.Write(ShadowRemaining);
                w.Write(ShadowTotalDuration);
                w.Write((byte)Math.Clamp(ShadowLightningStacks, 4, 5));
                w.Write(ShadowEnteredFromW);
                if (ShadowEnteredFromW)
                    w.Write(ShadowEnterHeight);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x1F) != 0)
                throw new InvalidDataException("Bad HeiR snapshot flags.");

            bool readVanished = (flags & 1) != 0;
            bool readCast = (flags & 2) != 0;
            bool readCdTotal = (flags & 4) != 0;
            bool readTracked = (flags & 8) != 0;
            bool readShadow = (flags & 16) != 0;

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
                StormLightningStacks = r.ReadByte();
                AccumulatedStrikes = r.ReadByte();

                if (LockedTargetId < -1
                    || !Simulation.IsFinite(StormCenter)
                    || !(StormRemaining >= 0f && StormRemaining <= 30f)
                    || !(StormTotalDuration > 0f && StormTotalDuration <= 30f)
                    || !(float.IsFinite(NextEventIn) || float.IsPositiveInfinity(NextEventIn))
                    || NextEventIn < -1f
                    || StrikesFired > 64
                    || StormLightningStacks > 5
                    || AccumulatedStrikes > 64)
                    throw new InvalidDataException("Bad HeiR snapshot state.");
            }
            else
            {
                ClearStorm();
            }

            if (readCast)
            {
                byte castBits = r.ReadByte();
                byte stacks = r.ReadByte();
                byte mask = r.ReadByte();
                bool fromW = (castBits & 2) != 0;
                float airH = fromW ? r.ReadSingle() : 0f;
                if ((castBits & ~0x03) != 0 || stacks > 5 || (mask & ~0x1F) != 0
                    || !float.IsFinite(airH) || airH < 0f || airH > 3000f)
                    throw new InvalidDataException("Bad HeiR cast snapshot state.");
                CastIsTargeted = (castBits & 1) != 0;
                CastFromW = fromW;
                CastLightningStacks = stacks;
                CastLightningMask = mask;
                CastAirHeight = airH;
                pendingFromW = false;
                pendingAirHeight = 0f;
            }
            else
            {
                ClearCastState();
            }

            if (readCdTotal)
            {
                float cdTotal = r.ReadSingle();
                if (!float.IsFinite(cdTotal) || cdTotal < 0f || cdTotal > 600f)
                    throw new InvalidDataException("Bad HeiR cooldown total snapshot state.");
                LastAppliedCooldownTotal = cdTotal;
            }
            else
            {
                LastAppliedCooldownTotal = 0f;
            }

            if (readTracked)
                ReadTrackedEnemies(r);
            else
                targetedEnemyIds.Clear();

            if (readShadow)
            {
                int hostId = r.ReadInt32();
                float sRem = r.ReadSingle();
                float sTotal = r.ReadSingle();
                byte sStacks = r.ReadByte();
                bool sFromW = r.ReadBoolean();
                float sAirH = sFromW ? r.ReadSingle() : 0f;
                if (hostId < 0
                    || !(sRem >= 0f && sRem <= 30f)
                    || !(sTotal > 0f && sTotal <= 30f)
                    || sStacks < 4 || sStacks > 5
                    || !float.IsFinite(sAirH) || sAirH < 0f || sAirH > 3000f)
                    throw new InvalidDataException("Bad HeiR shadow snapshot state.");
                ShadowActive = true;
                ShadowHostId = hostId;
                ShadowRemaining = sRem;
                ShadowTotalDuration = sTotal;
                ShadowLightningStacks = sStacks;
                ShadowEnteredFromW = sFromW;
                ShadowEnterHeight = sAirH;
            }
            else
            {
                ClearShadow();
            }
        }
    }
}
