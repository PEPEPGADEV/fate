using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TohnoSchizoKind : byte
    {
        None = 0,
        Chairs = 1,
        PhantomNanaya = 2,
        Heartbeat = 3,
        FakeGank = 4,
        AllyParanoia = 5,
        FakeSquashes = 6,
        SkillObsession = 7,
        MirrorControls = 8,
        SilhouetteGaze = 9,
        MansionFlashback = 10,
        BloodEclipse = 11,
        AnemiaAttack = 12,
        StreetBlackout = 13,
    }

    public enum TohnoSchizoSubPhase : byte
    {
        None = 0,
        Active = 1,
        Telegraph = 2,
        FieldQte = 3,
        Aftermath = 4,
    }

    /// <summary>
    /// Authoritative, snapshot-serializable state machine for Tohno Shiki's Schizophrenia mode:
    /// activates once unevolved Tohno reaches >= 50 Nanaya stacks (disabled permanently upon any evolution).
    /// Drives local-only visions (Chairs, Phantom Nanaya QTE, Heartbeat muffle, Fake Gank bait,
    /// Ally Paranoia "17 pieces", and silent FoW Fake Squashes) plus per-round Invisible Big Bob at 75+ stacks.
    /// Combat pauses all visions except occasional Phantom Nanaya ambush QTEs.
    /// </summary>
    public sealed class TohnoSchizophreniaState
    {
        static readonly QteKey[] CombatQteKeyPool = { QteKey.Q, QteKey.W, QteKey.E, QteKey.D, QteKey.F, QteKey.R, QteKey.T };

        static bool IsCombatQteKey(QteKey key) =>
            key == QteKey.Q || key == QteKey.W || key == QteKey.E || key == QteKey.D
            || key == QteKey.F || key == QteKey.R || key == QteKey.T;

        // Tuning parameters populated from TohnoShikiD.FromData (KV defaults below).
        public int MinNanayaStacks = 50;
        public float CombatGraceSeconds = 4.0f;
        public float CooldownMin = 40.0f;
        public float CooldownMax = 40.0f;
        public float CombatPhantomCooldownMin = 15.0f;
        public float CombatPhantomCooldownMax = 24.0f;

        public float ChairProximityRadius = 260f;
        public float ChairStackInterval = 1.0f;
        public int ChairMaxStacks = 5;
        public float ChairMaxDuration = 42.0f;

        public float PhantomAloneRadius = 900f;
        public float PhantomTelegraphDuration = 0.48f;
        public float PhantomQteWindow = 1.25f;
        public float PhantomAftermathDuration = 0.65f;
        public int PhantomPenaltyStacks = 3;
        public float PhantomFailDamage = 120f;
        public float PhantomFailStunDuration = 0.55f;

        public float HeartbeatAloneRadius = 750f;
        public float HeartbeatCalmDuration = 3.5f;
        public float HeartbeatMaxDuration = 13.0f;
        public int HeartbeatFailPenaltyStacks = 2;

        public float FakeGankSpawnMin = 840f;
        public float FakeGankSpawnMax = 1180f;
        public float FakeGankSpeed = 470f;
        public float FakeGankEngageDistance = 420f;
        public float FakeGankStopDistance = 105f;
        public float FakeGankLungeDuration = 0.54f;
        public float FakeGankMaxApproachDuration = 4.6f;
        public int FakeGankBaitPenaltyStacks = 3;

        public float AllyParanoiaTriggerRadius = 1000f;
        public float AllyParanoiaDangerRadius = 480f;
        public float AllyParanoiaSafeRadius = 600f;
        public float AllyParanoiaDuration = 6.5f;
        public float AllyParanoiaCalmNeed = 2.2f;
        public float AllyParanoiaTickInterval = 1.25f;
        public int AllyParanoiaMaxGain = 4;

        public int FakeSquashCount = 3;
        public int FakeSquashMaxActive = 6;
        public float FakeSquashLifetime = 90.0f;
        public float FakeSquashMinDist = 520f;
        public float FakeSquashMaxDist = 1750f;
        public int FakeSquashHitPenaltyStacks = 3;

        public int BigBobMinNanayaStacks = 60;
        public float BigBobSpawnDelay = 4.5f;
        public float BigBobSpawnMinDist = 2800f;
        public float BigBobSpawnMaxDist = 4200f;
        public int BigBobHitPenaltyStacks = 2;

        public float SkillObsessionGraceDuration = 1.0f;
        public float SkillObsessionActiveDuration = 4.5f;
        public int SkillObsessionPenaltyStacks = 4;

        public int MirrorControlsMinNanayaStacks = 80;
        public float MirrorControlsWarnDuration = 1.0f;
        public float MirrorControlsActiveDuration = 3.5f;

        public float RoundCameraFlipChance = 0.45f;
        public int RoundCameraFlipMinRound = 6;
        public int RoundCameraFlipGuaranteeRound = 9;

        public float SilhouetteGazeDuration = 9.0f;
        public float SilhouetteGazeRampDuration = 1.6f;
        public float SilhouetteGazeGraceDuration = 1.1f;
        public float SilhouetteGazeAwayNeed = 1.8f;
        public float SilhouetteGazeTickInterval = 1.5f;
        public int SilhouetteGazeMaxGain = 4;
        public float SilhouetteGazeSafeCamDist = 1350f;

        public float MansionFlashbackMinDuration = 4.5f;
        public float MansionFlashbackMaxDuration = 6.5f;

        public int BloodEclipseMinNanayaStacks = 65;
        public float BloodEclipseWarnDuration = 0.55f;
        public float BloodEclipseDuration = 7.5f;
        public float BloodEclipseAftermathDuration = 0.55f;

        public float AnemiaDuration = 6.5f;
        public float AnemiaGraceDuration = 1.2f;
        public float AnemiaTickInterval = 1.6f;
        public int AnemiaMaxGain = 3;

        public int StreetBlackoutMinNanayaStacks = 65;
        public float StreetBlackoutWarnDuration = 0.75f;
        public float StreetBlackoutDuration = 7.5f;
        public float StreetBlackoutAftermathDuration = 0.50f;
        public float StreetBlackoutLampMinDist = 400f;
        public float StreetBlackoutLampMaxDist = 650f;
        public float StreetBlackoutSafeRadius = 215f;
        public float StreetBlackoutHoldNeed = 1.45f;
        public int StreetBlackoutPenaltyStacks = 2;

        public float FakeSquashAmbientCooldownMin = 18.0f;
        public float FakeSquashAmbientCooldownMax = 30.0f;

        /// <summary>
        /// Automatically enabled on Tohno's 3rd (Schizophrenic) route (50/50 before Round 6);
        /// manual F10 sandbox presets also step cleanly outside the route.
        /// </summary>
        public bool AutoTriggersEnabled { get; internal set; }

        // Snapshot-replicated runtime state.
        public TohnoSchizoKind ActiveKind { get; internal set; }
        public TohnoSchizoKind LastKind { get; internal set; }
        public TohnoSchizoSubPhase SubPhase { get; internal set; }
        public float NextTriggerCooldown { get; internal set; }
        public float CombatPhantomCooldown { get; internal set; }
        public float Elapsed { get; internal set; }
        public float Duration { get; internal set; }
        public float Accumulator { get; internal set; }
        public float SecondaryAccum { get; internal set; }
        public int StacksDeltaCount { get; internal set; }
        public int TargetUnitId { get; internal set; } = -1;
        public Vector2 AnchorPos { get; internal set; }
        public Vector2 AnchorStartPos { get; internal set; }
        public Vector2 LastCheckedPos { get; internal set; }
        public Vector2 FakeGankFacing { get; internal set; }
        public QteKey QteExpectedKey { get; internal set; }
        public QteJudge QteLastJudge { get; internal set; }
        public int QteJudgeSeq { get; internal set; }
        public bool CombatPaused { get; internal set; }
        public bool FakeGankBaited { get; internal set; }
        public bool FakeGankInSight { get; internal set; }
        public long LastCombatActionTick { get; internal set; } = -10000L;
        public bool BigBobSpawnedThisRound { get; internal set; }
        public float BigBobDelayRemaining { get; internal set; }
        public bool HasActiveFakeSquashes { get; internal set; }
        public bool HasActiveBigBob { get; internal set; }
        public bool SilhouetteCamAway { get; internal set; }
        public float FakeSquashAmbientCooldown { get; internal set; }
        /// <summary>Full-round 180-deg orbital map perception flip (occurs once per match in one Fuyuki round on 3rd route; coexists with other visions).</summary>
        public bool RoundCameraFlipped { get; internal set; }
        /// <summary>True once the full-round 180-deg map flip has occurred in this match (persists across round resets until rematch/evolution).</summary>
        public bool RoundFlipUsedInMatch { get; internal set; }
        /// <summary>True when StreetBlackout began with glasses ON so taking glasses OFF via F slices the blackout immediately.</summary>
        public bool BlackoutGlassesArmed { get; internal set; }
        /// <summary>True when AnemiaAttack began with Mystic Eyes active (glasses OFF), requiring Shiki to put glasses ON; false when started with glasses ON (must remove glasses).</summary>
        public bool AnemiaStartedWithEyesOn { get; internal set; }

        // Non-serialized nav path cache rebuilt deterministically on demand during Fake Gank approach.
        readonly List<Vector2> fakeGankWaypoints = new List<Vector2>(24);
        float fakeGankRepathTimer;

        public bool IsActive => ActiveKind != TohnoSchizoKind.None;
        public bool IsFieldQteOpen =>
            ActiveKind == TohnoSchizoKind.PhantomNanaya
            && SubPhase == TohnoSchizoSubPhase.FieldQte;
        public bool IsSkillIconDisguiseActive =>
            ActiveKind == TohnoSchizoKind.SkillObsession
            && (SubPhase == TohnoSchizoSubPhase.Telegraph || SubPhase == TohnoSchizoSubPhase.Active);
        public bool IsSkillPressGrace =>
            ActiveKind == TohnoSchizoKind.SkillObsession
            && SubPhase == TohnoSchizoSubPhase.Telegraph;
        public bool IsSkillPressForbidden =>
            ActiveKind == TohnoSchizoKind.SkillObsession
            && SubPhase == TohnoSchizoSubPhase.Active;
        public bool IsMirrorControlsWarn =>
            ActiveKind == TohnoSchizoKind.MirrorControls
            && SubPhase == TohnoSchizoSubPhase.Telegraph;
        public bool IsMirrorControlsActive =>
            ActiveKind == TohnoSchizoKind.MirrorControls
            && SubPhase == TohnoSchizoSubPhase.Active;

        public bool HasSnapshotState =>
            ActiveKind != TohnoSchizoKind.None || LastKind != TohnoSchizoKind.None
            || SubPhase != TohnoSchizoSubPhase.None || NextTriggerCooldown > 0f
            || CombatPhantomCooldown > 0f || Elapsed > 0f || Duration > 0f
            || Accumulator != 0f || SecondaryAccum != 0f || StacksDeltaCount != 0
            || TargetUnitId != -1 || AnchorPos != default || AnchorStartPos != default
            || LastCheckedPos != default || FakeGankFacing != default || QteExpectedKey != QteKey.None
            || QteLastJudge != QteJudge.None || QteJudgeSeq != 0
            || CombatPaused || FakeGankBaited || FakeGankInSight || SilhouetteCamAway || LastCombatActionTick != -10000L
            || BigBobSpawnedThisRound || BigBobDelayRemaining > 0f
            || HasActiveFakeSquashes || HasActiveBigBob || FakeSquashAmbientCooldown > 0f
            || RoundCameraFlipped || RoundFlipUsedInMatch || BlackoutGlassesArmed || AnemiaStartedWithEyesOn;

        public void Reset(bool preserveLastKind = false, Simulation sim = null, Unit caster = null, bool resetRoundFlags = false, bool resetMatchFlags = false)
        {
            if (sim != null && sim.IsAuthority && caster != null)
                sim.ClearHallucinationSquashesFor(caster.Id);
            var prev = preserveLastKind ? LastKind : TohnoSchizoKind.None;
            ActiveKind = TohnoSchizoKind.None;
            LastKind = prev;
            SubPhase = TohnoSchizoSubPhase.None;
            NextTriggerCooldown = 0f;
            CombatPhantomCooldown = 0f;
            Elapsed = 0f;
            Duration = 0f;
            Accumulator = 0f;
            SecondaryAccum = 0f;
            StacksDeltaCount = 0;
            TargetUnitId = -1;
            AnchorPos = default;
            AnchorStartPos = default;
            LastCheckedPos = default;
            FakeGankFacing = default;
            QteExpectedKey = QteKey.None;
            QteLastJudge = QteJudge.None;
            QteJudgeSeq = 0;
            CombatPaused = false;
            FakeGankBaited = false;
            FakeGankInSight = false;
            SilhouetteCamAway = false;
            BlackoutGlassesArmed = false;
            AnemiaStartedWithEyesOn = false;
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;
            LastCombatActionTick = -10000L;
            HasActiveFakeSquashes = false;
            HasActiveBigBob = false;
            FakeSquashAmbientCooldown = 0f;
            if (resetRoundFlags)
            {
                BigBobSpawnedThisRound = false;
                BigBobDelayRemaining = 0f;
                RoundCameraFlipped = false;
            }
            if (resetMatchFlags)
            {
                RoundCameraFlipped = false;
                RoundFlipUsedInMatch = false;
            }
        }

        internal void SetRoundCameraFlipped(bool enabled, bool markUsed = false)
        {
            RoundCameraFlipped = enabled;
            if (enabled && markUsed)
                RoundFlipUsedInMatch = true;
        }

        /// <summary>
        /// Rolls the once-per-match full-round 180-deg orbital map flip at the start of an eligible Fuyuki round
        /// (skips Round 8 Void/Duel, Round 10 Mansion Event, Round 12 Pepsiman Race, and Round 16 Duel).
        /// </summary>
        internal bool TryRollRoundCameraFlip(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            if (sim == null || !sim.IsAuthority || caster == null || ownerD == null)
                return false;
            if (!ownerD.SchizoRouteActive || ownerD.Evolution != TohnoEvolution.None || ownerD.IsSchizophreniaSuppressed(sim) || !sim.Rounds.Enabled || !sim.Rounds.Active)
                return false;
            if (RoundFlipUsedInMatch)
                return false;
            int round = sim.Rounds.RoundNumber;
            if (round < RoundCameraFlipMinRound
                || DuelState.IsEventRound(round)
                || round == TohnoMansionEventState.EventRound
                || round == PepsimanRaceState.EventRound)
                return false;
            if (sim.Rounds.Duel.IsActive || sim.Rounds.PepsimanRace.IsActive
                || sim.Rounds.TohnoMansionEvent.Active || ownerD.VoidTrial.IsActive)
                return false;

            bool guaranteed = round >= RoundCameraFlipGuaranteeRound;
            if (!guaranteed && sim.Roll(caster, 791) >= RoundCameraFlipChance)
                return false;

            RoundCameraFlipped = true;
            RoundFlipUsedInMatch = true;
            return true;
        }

        void EndActiveVision(Simulation sim, Unit caster, TohnoShikiD ownerD, bool shortCooldown = false)
        {
            if (ActiveKind != TohnoSchizoKind.None)
                LastKind = ActiveKind;
            ActiveKind = TohnoSchizoKind.None;
            SubPhase = TohnoSchizoSubPhase.None;
            Elapsed = 0f;
            Duration = 0f;
            Accumulator = 0f;
            SecondaryAccum = 0f;
            StacksDeltaCount = 0;
            TargetUnitId = -1;
            AnchorPos = default;
            AnchorStartPos = default;
            FakeGankFacing = default;
            QteExpectedKey = QteKey.None;
            CombatPaused = false;
            FakeGankBaited = false;
            FakeGankInSight = false;
            SilhouetteCamAway = false;
            BlackoutGlassesArmed = false;
            AnemiaStartedWithEyesOn = false;
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;
            if (sim != null && sim.IsAuthority && caster != null && ownerD != null)
            {
                NextTriggerCooldown = RollNextCooldown(sim, caster, ownerD.NanayaStacks(caster), shortCooldown);
                if (CombatPhantomCooldown <= 0f)
                    CombatPhantomCooldown = RollRange(sim, caster, 702, CombatPhantomCooldownMin, CombatPhantomCooldownMax);
            }
        }

        static float RollRange(Simulation sim, Unit caster, int salt, float min, float max)
        {
            if (sim == null || caster == null || !sim.IsAuthority || max <= min) return min;
            return min + sim.Roll(caster, salt) * (max - min);
        }

        float RollNextCooldown(Simulation sim, Unit caster, int nanayaStacks, bool shortCooldown)
        {
            float t = Math.Clamp((nanayaStacks - MinNanayaStacks) / Math.Max(1f, 95f - MinNanayaStacks), 0f, 1f);
            float scale = 1f - 0.42f * t; // 1.0x at 50 stacks -> 0.58x near 95+ stacks
            float min = CooldownMin * scale * (shortCooldown ? 0.65f : 1f);
            float max = CooldownMax * scale * (shortCooldown ? 0.65f : 1f);
            return RollRange(sim, caster, 701, Math.Max(4.0f, min), Math.Max(5.5f, max));
        }

        internal bool IsInCombat(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            if (caster.IsStunned || caster.Knockback != null || caster.Dash != null) return true;
            if (caster.IsComboProtected || caster.IsComboAnchored) return true;
            if (caster.Casting != null && caster.Casting is not TohnoShikiD)
                return true;
            if (TohnoShikiD.IsAnyOwnSkillInFlightPublic(caster)) return true;

            long graceTicks = Math.Max(1L, (long)MathF.Round(CombatGraceSeconds * Simulation.TickRate));
            long recentTick = Math.Max(
                Math.Max(caster.LastDamagedTick, caster.LastAttackTick),
                Math.Max(caster.LastDashEndTick, LastCombatActionTick));
            return recentTick >= 0L && (sim.Tick - recentTick) <= graceTicks;
        }

        static bool WasDamagedRecently(Simulation sim, Unit caster) =>
            sim != null && caster != null && caster.LastDamagedTick >= 0 && (sim.Tick - caster.LastDamagedTick) <= 2;

        static bool IsContextBlocked(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            if (sim == null || caster == null || !caster.IsAlive || ownerD == null) return true;
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active || ownerD.IsSchizophreniaSuppressed(sim)) return true;
            if (caster.IsHiddenFromMap || caster.ArePassivesDisabled) return true;
            if (sim.Rounds.Enabled && sim.Rounds.InBuyPhase) return true;
            if (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster)) return true;
            return false;
        }

        internal void OnOwnerAbilityCastStarted(Simulation sim, Unit owner, Ability ability, TohnoShikiD ownerD)
        {
            if (sim == null || owner == null || ability == null) return;
            if (ability is TohnoShikiD) return;

            LastCombatActionTick = sim.Tick;
        }

        internal void OnOwnerAbilityCastExecuted(Simulation sim, Unit owner, Ability ability, TohnoShikiD ownerD)
        {
            if (sim == null || owner == null || ability == null) return;
            if (ability is TohnoShikiD) return;

            LastCombatActionTick = sim.Tick;

            if (!sim.IsAuthority) return;
            if (ActiveKind == TohnoSchizoKind.AllyParanoia && SubPhase == TohnoSchizoSubPhase.Active)
            {
                TryTriggerParanoiaCastSurge(sim, owner, ownerD);
            }
        }

        internal bool TryInterceptSkillObsessionCast(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            if (sim == null || caster == null || !caster.IsAlive || ownerD == null)
                return false;
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active || ownerD.IsSchizophreniaSuppressed(sim))
                return false;
            if (!IsSkillPressForbidden)
                return false;

            SubPhase = TohnoSchizoSubPhase.Aftermath;
            Elapsed = 0f;
            Duration = 0.58f;
            StacksDeltaCount = 1; // > 0 indicates failed (player pressed a skill during the forbidden window).
            if (sim.IsAuthority)
            {
                ownerD.ModifyNanayaStacks(caster, SkillObsessionPenaltyStacks);
                ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteFail, caster.Position);
                ownerD.CheckAutoEvolution(sim, caster);
            }
            return true;
        }

        bool CanHitFakeGank(Simulation sim, Unit caster) =>
            sim != null && sim.IsAuthority && caster != null && caster.IsAlive
            && ActiveKind == TohnoSchizoKind.FakeGank
            && (SubPhase == TohnoSchizoSubPhase.Active || SubPhase == TohnoSchizoSubPhase.Telegraph)
            && (FakeGankInSight || sim.HasSightFor(caster, AnchorPos));

        float FakeGankHullRadius(Simulation sim) =>
            TargetUnitId >= 0 && sim?.GetUnit(TargetUnitId) is Unit mimicked && mimicked.HullRadius > 0f
                ? mimicked.HullRadius
                : Simulation.HullRadius;

        float FakeGankExtraHullRadius(Simulation sim) =>
            MathF.Max(0f, FakeGankHullRadius(sim) - Simulation.HullRadius);

        internal bool TryHitFakeGankCircle(Simulation sim, Unit caster, TohnoShikiD ownerD, Vector2 center, float radius)
        {
            if (!CanHitFakeGank(sim, caster)) return false;
            float maxDist = MathF.Max(0f, radius) + FakeGankExtraHullRadius(sim);
            if (Vector2.DistanceSquared(center, AnchorPos) > maxDist * maxDist) return false;
            TriggerFakeGankBaited(sim, caster, ownerD);
            return true;
        }

        internal bool TryHitFakeGankCone(Simulation sim, Unit caster, TohnoShikiD ownerD, Vector2 origin, Vector2 forward, float radius, float angleDeg)
        {
            if (!CanHitFakeGank(sim, caster)) return false;
            var fwd = Simulation.SafeForwardOr(forward, caster.Facing);
            var delta = AnchorPos - origin;
            float dist = delta.Length();
            float maxDist = MathF.Max(0f, radius) + FakeGankExtraHullRadius(sim);
            if (dist > maxDist) return false;
            if (angleDeg < 360f && dist > 1e-4f)
            {
                float minDot = MathF.Cos(angleDeg * MathF.PI / 360f);
                if (Vector2.Dot(fwd, delta) < dist * minDot - 1e-6f) return false;
            }
            TriggerFakeGankBaited(sim, caster, ownerD);
            return true;
        }

        internal bool TryHitFakeGankSegment(Simulation sim, Unit caster, TohnoShikiD ownerD, Vector2 from, Vector2 to, float radius)
        {
            if (!CanHitFakeGank(sim, caster)) return false;
            float maxDist = MathF.Max(0f, radius) + FakeGankExtraHullRadius(sim);
            if (Simulation.DistanceToSegment(AnchorPos, from, to) > maxDist) return false;
            TriggerFakeGankBaited(sim, caster, ownerD);
            return true;
        }

        internal bool TryHitFakeGankDashStep(Simulation sim, Unit caster, TohnoShikiD ownerD, DashState dash, Vector2 from, Vector2 to)
        {
            if (dash == null || dash.Params.NoUnitHits || dash.Parried || !CanHitFakeGank(sim, caster))
                return false;
            var p = dash.Params;
            float hull = FakeGankHullRadius(sim);
            float baseWidth = MathF.Max(p.HitRadius, p.ForwardRadius);
            if (Simulation.DistanceToSegment(AnchorPos, from, to) > baseWidth + hull)
                return false;
            if ((p.ForwardRadius >= 0f || p.FrontOnly)
                && Simulation.ContactDistance(p, from, to, AnchorPos, Simulation.SafeForward(caster), hull) == null)
                return false;
            TriggerFakeGankBaited(sim, caster, ownerD);
            return true;
        }

        internal bool TryHitFakeGankProjectileStep(Simulation sim, Unit caster, TohnoShikiD ownerD, Projectile proj, Vector2 from, Vector2 to)
        {
            if (proj == null || !proj.Params.HitUnits || proj.Parried || !CanHitFakeGank(sim, caster))
                return false;
            var p = proj.Params;
            float hull = FakeGankHullRadius(sim);
            float baseRadius = MathF.Max(MathF.Max(0f, p.Radius), p.ForwardRadius);
            if (Simulation.DistanceToSegment(AnchorPos, from, to) > baseRadius + hull)
                return false;
            if (p.FrontOnly && Vector2.Dot(AnchorPos - from, proj.Direction) < 0f)
                return false;
            TriggerFakeGankBaited(sim, caster, ownerD);
            return true;
        }

        internal void StepFakeGankAfterDashes(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            if (!CanHitFakeGank(sim, caster)) return;

            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.SourceItem == ItemId.None || p.SourceId != caster.Id || p.Parried || !p.Params.HitUnits || p.TargetUnitId >= 0)
                    continue;
                if (TryHitFakeGankProjectileStep(sim, caster, ownerD, p, p.From, p.Position))
                    return;
            }

            var evs = sim.Events;
            for (int i = evs.Count - 1; i >= 0; i--)
            {
                var ev = evs[i];
                if (ev.Tick < sim.Tick) break;
                if (ev.Kind != SimEventKind.ItemEffect || ev.UnitId != caster.Id) continue;
                float radius = ev.AbilityIndex == (int)ItemId.DoomShroom
                    ? ItemCatalog.DoomShroomOuterRadius
                    : ev.AbilityIndex == (int)ItemId.FatePig
                        ? ItemCatalog.FatePigMaxRadius
                        : ev.AbilityIndex == (int)ItemId.MegaPigShroom
                            ? MathF.Max(ItemCatalog.FatePigMaxRadius, ItemCatalog.DoomShroomOuterRadius)
                            : 0f;
                if (radius > 0f && TryHitFakeGankCircle(sim, caster, ownerD, ev.Position, radius))
                    return;
            }
        }

        void TriggerFakeGankBaited(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            FakeGankBaited = true;
            SubPhase = TohnoSchizoSubPhase.Aftermath;
            Elapsed = 0f;
            Duration = 0.62f;
            if (sim.IsAuthority && ownerD != null)
            {
                ownerD.ModifyNanayaStacks(caster, FakeGankBaitPenaltyStacks);
                ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteFail, AnchorPos);
                ownerD.CheckAutoEvolution(sim, caster);
            }
        }

        void TryTriggerParanoiaCastSurge(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            if (StacksDeltaCount >= AllyParanoiaMaxGain) return;
            var ally = sim.GetUnit(TargetUnitId);
            if (ally == null || !ally.IsAlive) return;
            var toAlly = ally.Position - caster.Position;
            float distSq = toAlly.LengthSquared();
            if (distSq > 580f * 580f || distSq < 1e-4f) return;
            var fwd = Simulation.SafeForward(caster);
            float cos = Vector2.Dot(Vector2.Normalize(toAlly), fwd);
            if (cos < 0.65f) return;

            int add = Math.Min(2, AllyParanoiaMaxGain - StacksDeltaCount);
            if (add <= 0) return;
            StacksDeltaCount += add;
            ownerD.ModifyNanayaStacks(caster, add);
            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, ally.Position);
            ownerD.CheckAutoEvolution(sim, caster);
        }

        internal bool TryHandleFieldQteInput(Simulation sim, Unit caster, TohnoShikiD ownerD, QteKey key)
        {
            if (sim == null || caster == null || !caster.IsAlive || ownerD == null || key == QteKey.None)
                return false;
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active || ownerD.IsSchizophreniaSuppressed(sim))
                return false;

            if (ActiveKind == TohnoSchizoKind.PhantomNanaya)
            {
                // Allow slight early grace in final 0.12 s of aerial launch so snappy reactions register.
                bool inGrace = SubPhase == TohnoSchizoSubPhase.Telegraph && (Duration - Elapsed) <= 0.12f;
                if (SubPhase != TohnoSchizoSubPhase.FieldQte && !inGrace)
                    return false;
                if (!IsCombatQteKey(key))
                    return false;

                if (key == QteExpectedKey)
                {
                    float prog = SubPhase == TohnoSchizoSubPhase.FieldQte && Duration > 1e-4f
                        ? Math.Clamp(Elapsed / Duration, 0f, 1f)
                        : 0.25f;
                    QteLastJudge = prog >= 0.35f && prog <= 0.88f ? QteJudge.Perfect : QteJudge.Good;
                    QteJudgeSeq++;
                    SubPhase = TohnoSchizoSubPhase.Aftermath;
                    Elapsed = 0f;
                    Duration = PhantomAftermathDuration;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, AnchorPos);
                    return true;
                }

                // Wrong Q/W/E/D/F/R/T key pressed during ambush -> Nanaya punishes immediately!
                ResolvePhantomFail(sim, caster, ownerD, QteJudge.WrongKey);
                return true;
            }

            if (ActiveKind == TohnoSchizoKind.SilhouetteGaze && SubPhase == TohnoSchizoSubPhase.Active)
            {
                if (key == QteKey.CameraLookAway)
                {
                    SilhouetteCamAway = true;
                    return true;
                }
                if (key == QteKey.CameraLookAt)
                {
                    SilhouetteCamAway = false;
                    return true;
                }
            }

            return false;
        }

        internal void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            if (IsContextBlocked(sim, caster, ownerD))
            {
                if (ActiveKind != TohnoSchizoKind.None || HasActiveFakeSquashes || HasActiveBigBob)
                    Reset(preserveLastKind: true, sim: sim, caster: caster, resetRoundFlags: false);
                return;
            }

            HasActiveFakeSquashes = sim.HasActiveHallucinationSquash(caster.Id, regularOnly: true);
            HasActiveBigBob = sim.HasActiveHallucinationSquash(caster.Id, bigBobOnly: true);

            int nanayaStacks = ownerD.NanayaStacks(caster);
            if (AutoTriggersEnabled)
            {
                StepInvisibleBigBob(sim, caster, ownerD, dt, nanayaStacks);
                StepAmbientFakeSquashes(sim, caster, dt, nanayaStacks);
            }

            if (nanayaStacks < MinNanayaStacks)
            {
                // Let brief aftermath finish visually, otherwise end cleanly once stacks drop below threshold.
                if (ActiveKind != TohnoSchizoKind.None && SubPhase != TohnoSchizoSubPhase.Aftermath)
                    EndActiveVision(sim, caster, ownerD, shortCooldown: false);
                else if (ActiveKind != TohnoSchizoKind.None)
                    StepAftermath(sim, caster, ownerD, dt);
                return;
            }

            if (ActiveKind != TohnoSchizoKind.None)
            {
                StepActiveVision(sim, caster, ownerD, dt);
                return;
            }

            if (!AutoTriggersEnabled)
                return;

            // Scheduler (authority decides triggers; timers still tick deterministically).
            if (NextTriggerCooldown <= 0f && sim.IsAuthority)
                NextTriggerCooldown = RollRange(sim, caster, 703, 3.5f, 6.0f); // Quick first onset after crossing 50 stacks.

            // All visions can proc even in combat; only defer starting a brand-new vision during full cinematic combo locks.
            if (caster.IsComboProtected || caster.IsComboAnchored)
                return;

            NextTriggerCooldown = Math.Max(0f, NextTriggerCooldown - dt);
            if (NextTriggerCooldown <= 0f && sim.IsAuthority)
            {
                if (!TryPickAndStartRandomVision(sim, caster, ownerD))
                    NextTriggerCooldown = RollRange(sim, caster, 707, 3.5f, 5.5f);
            }
        }

        void StepAmbientFakeSquashes(Simulation sim, Unit caster, float dt, int nanayaStacks)
        {
            if (sim.Rounds.TohnoMansionEvent.Active || nanayaStacks < MinNanayaStacks)
            {
                FakeSquashAmbientCooldown = 0f;
                return;
            }
            if (FakeSquashAmbientCooldown <= 0f)
            {
                if (sim.IsAuthority)
                    FakeSquashAmbientCooldown = RollRange(sim, caster, 748, FakeSquashAmbientCooldownMin, FakeSquashAmbientCooldownMax);
                return;
            }
            FakeSquashAmbientCooldown = Math.Max(0f, FakeSquashAmbientCooldown - dt);
            if (FakeSquashAmbientCooldown <= 0f && sim.IsAuthority)
            {
                if (sim.CountActiveHallucinationSquashes(caster.Id, regularOnly: true) < FakeSquashMaxActive)
                {
                    int spawned = TohnoSchizophreniaPlacement.SpawnFakeSquashesInFog(
                        sim, caster, 2, FakeSquashMaxActive, FakeSquashMinDist, FakeSquashMaxDist, FakeSquashLifetime, forceSandbox: false);
                    if (spawned > 0) HasActiveFakeSquashes = true;
                }
                FakeSquashAmbientCooldown = RollRange(sim, caster, 749, FakeSquashAmbientCooldownMin, FakeSquashAmbientCooldownMax);
            }
        }

        void StepActiveVision(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            if (SubPhase == TohnoSchizoSubPhase.Aftermath)
            {
                StepAftermath(sim, caster, ownerD, dt);
                return;
            }

            switch (ActiveKind)
            {
                case TohnoSchizoKind.Chairs:
                    StepChairs(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.PhantomNanaya:
                    StepPhantomNanaya(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.Heartbeat:
                    StepHeartbeat(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.FakeGank:
                    StepFakeGank(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.AllyParanoia:
                    StepAllyParanoia(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.SkillObsession:
                    StepSkillObsession(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.MirrorControls:
                    StepMirrorControls(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.SilhouetteGaze:
                    StepSilhouetteGaze(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.MansionFlashback:
                    StepMansionFlashback(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.BloodEclipse:
                    StepBloodEclipse(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.AnemiaAttack:
                    StepAnemiaAttack(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.StreetBlackout:
                    StepStreetBlackout(sim, caster, ownerD, dt);
                    break;
            }
        }

        void StepSilhouetteGaze(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            var nearest = TohnoSchizophreniaPlacement.FindNearestAnyOtherHero(sim, caster, 5000f, visibleOnly: true);
            if (nearest != null)
            {
                TargetUnitId = nearest.Id;
                AnchorPos = nearest.Position;
            }

            if (SilhouetteCamAway)
            {
                Accumulator = Math.Max(0f, Accumulator - dt * 0.5f);
                SecondaryAccum += dt;
                if (SecondaryAccum >= SilhouetteGazeAwayNeed)
                {
                    SubPhase = TohnoSchizoSubPhase.Aftermath;
                    Elapsed = 0f;
                    Duration = 0.45f;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    return;
                }
            }
            else
            {
                SecondaryAccum = Math.Max(0f, SecondaryAccum - dt * 0.45f);
                if (Elapsed >= SilhouetteGazeGraceDuration)
                {
                    Accumulator += dt;
                    if (Accumulator >= SilhouetteGazeTickInterval)
                    {
                        Accumulator -= SilhouetteGazeTickInterval;
                        if (StacksDeltaCount < SilhouetteGazeMaxGain)
                        {
                            StacksDeltaCount++;
                            if (sim.IsAuthority)
                            {
                                ownerD.ModifyNanayaStacks(caster, 1);
                                ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, AnchorPos != default ? AnchorPos : caster.Position);
                                ownerD.CheckAutoEvolution(sim, caster);
                            }
                        }
                    }
                }
            }

            if (Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = 0.45f;
            }
        }

        void StepMansionFlashback(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (Elapsed >= Duration)
            {
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                EndActiveVision(sim, caster, ownerD);
            }
        }

        void StepBloodEclipse(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                if (Elapsed >= Duration)
                {
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Elapsed = 0f;
                    Duration = BloodEclipseDuration;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                }
                return;
            }
            if (Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = BloodEclipseAftermathDuration;
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
            }
        }

        void StepStreetBlackout(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            // Removing Aoko's glasses during a blackout started with glasses ON cuts the darkness immediately.
            if (BlackoutGlassesArmed && TohnoShikiCombo.IsActive(caster))
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = StreetBlackoutAftermathDuration;
                StacksDeltaCount = 0;
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                return;
            }

            Elapsed += dt;
            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                if (Elapsed >= Duration)
                {
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Elapsed = 0f;
                    Duration = StreetBlackoutDuration;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, AnchorPos);
                }
                return;
            }

            bool underLamp = Vector2.DistanceSquared(caster.Position, AnchorPos) <= StreetBlackoutSafeRadius * StreetBlackoutSafeRadius;
            if (underLamp)
            {
                SecondaryAccum += dt;
                if (SecondaryAccum >= StreetBlackoutHoldNeed)
                {
                    SubPhase = TohnoSchizoSubPhase.Aftermath;
                    Elapsed = 0f;
                    Duration = StreetBlackoutAftermathDuration;
                    StacksDeltaCount = 0;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, AnchorPos);
                    return;
                }
            }
            else
            {
                SecondaryAccum = Math.Max(0f, SecondaryAccum - dt * 0.45f);
            }

            if (Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = StreetBlackoutAftermathDuration;
                StacksDeltaCount = StreetBlackoutPenaltyStacks;
                if (sim.IsAuthority)
                {
                    if (StreetBlackoutPenaltyStacks > 0)
                        ownerD.ModifyNanayaStacks(caster, StreetBlackoutPenaltyStacks);
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteFail, caster.Position);
                    ownerD.CheckAutoEvolution(sim, caster);
                }
            }
        }

        void StepAnemiaAttack(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            // Toggling Aoko's glasses opposite to the state when Anemia started (put ON if off, take OFF if on) clears the attack immediately.
            bool eyesOn = TohnoShikiCombo.IsActive(caster);
            bool cured = AnemiaStartedWithEyesOn ? !eyesOn : eyesOn;
            if (cured)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = 0.42f;
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                return;
            }

            Elapsed += dt;
            if (Elapsed >= AnemiaGraceDuration)
            {
                Accumulator += dt;
                if (Accumulator >= AnemiaTickInterval)
                {
                    Accumulator -= AnemiaTickInterval;
                    if (StacksDeltaCount < AnemiaMaxGain)
                    {
                        StacksDeltaCount++;
                        if (sim.IsAuthority)
                        {
                            ownerD.ModifyNanayaStacks(caster, 1);
                            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                            ownerD.CheckAutoEvolution(sim, caster);
                        }
                    }
                }
            }

            if (Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = 0.45f;
            }
        }

        void StepAftermath(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (Elapsed >= Duration)
                EndActiveVision(sim, caster, ownerD);
        }

        void StepSkillObsession(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                // 1.0 s anti-misclick grace period: icons already show D, but skill presses are forgiven.
                if (Elapsed >= Duration)
                {
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Elapsed = 0f;
                    Duration = SkillObsessionActiveDuration;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                }
                return;
            }

            if (SubPhase == TohnoSchizoSubPhase.Active && Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = 0.42f;
                StacksDeltaCount = 0; // 0 indicates resisted cleanly.
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
            }
        }

        void StepMirrorControls(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                if (Elapsed >= Duration)
                {
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Elapsed = 0f;
                    Duration = MirrorControlsActiveDuration;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                }
                return;
            }

            if (SubPhase == TohnoSchizoSubPhase.Active && Elapsed >= Duration)
            {
                SubPhase = TohnoSchizoSubPhase.Aftermath;
                Elapsed = 0f;
                Duration = 0.35f;
                if (sim.IsAuthority)
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
            }
        }

        void StepChairs(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            CombatPaused = false;
            Elapsed += dt;
            bool nearChair = TohnoSchizophreniaPlacement.TryFindNearestLivePropOrBuilding(sim, caster.Position, ChairProximityRadius, out var nearestChairPos);
            if (nearChair)
                AnchorPos = nearestChairPos;
            SecondaryAccum = nearChair
                ? Math.Min(1f, SecondaryAccum + dt * 3.5f)
                : Math.Max(0f, SecondaryAccum - dt * 2.5f);

            if (nearChair)
            {
                Accumulator += dt;
                if (Accumulator >= ChairStackInterval)
                {
                    Accumulator -= ChairStackInterval;
                    StacksDeltaCount++;
                    if (sim.IsAuthority)
                    {
                        ownerD.ModifyNanayaStacks(caster, 1);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, AnchorPos);
                        ownerD.CheckAutoEvolution(sim, caster);
                    }
                    if (StacksDeltaCount >= ChairMaxStacks)
                    {
                        SubPhase = TohnoSchizoSubPhase.Aftermath;
                        Elapsed = 0f;
                        Duration = 0.55f;
                        if (sim.IsAuthority)
                            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteFail, AnchorPos);
                        return;
                    }
                }
            }
            else
            {
                Accumulator = Math.Max(0f, Accumulator - dt * 0.5f);
            }

            if (Elapsed >= Duration)
                EndActiveVision(sim, caster, ownerD);
        }

        void ResolvePhantomFail(Simulation sim, Unit caster, TohnoShikiD ownerD, QteJudge judge)
        {
            QteLastJudge = judge;
            QteJudgeSeq++;
            SubPhase = TohnoSchizoSubPhase.Aftermath;
            Elapsed = 0f;
            Duration = PhantomAftermathDuration;
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;

            ownerD.ModifyNanayaStacks(caster, PhantomPenaltyStacks);

            // Real slash impact: non-lethal pure hallucination laceration + brief stun respecting every interrupt-safety guard.
            if (!caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsAnchored && !caster.IsProtected && !caster.IsHiddenFromMap
                && (caster.Casting == null || !caster.Casting.IsComboFor(caster)))
            {
                float dmg = MathF.Min(PhantomFailDamage, MathF.Max(0f, caster.Health - 1f));
                if (dmg > 0.5f)
                    sim.ApplyDamage(caster, caster, dmg, bypassInvulnerability: false, isDirect: false, breaksInvisibility: false, triggerReactions: false);

                if (PhantomFailStunDuration > 0f
                    && !Simulation.IgnoresActiveStun(caster)
                    && !ReactionCharmModifier.IsStunGuarded(caster))
                {
                    sim.ApplyModifier<StunModifier>(caster, caster, PhantomFailStunDuration, isDirect: false);
                }
            }

            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteFail, caster.Position);
            ownerD.CheckAutoEvolution(sim, caster);
        }

        void StepPhantomNanaya(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            if (caster.IsComboProtected || caster.IsComboAnchored)
            {
                EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                return;
            }

            Elapsed += dt;
            var toHero = caster.Position - AnchorStartPos;
            var dir = toHero.LengthSquared() > 1e-4f ? Vector2.Normalize(toHero) : Simulation.SafeForward(caster);
            var strikeStop = caster.Position - dir * 185f;

            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                // High-speed aerial dive emerging from fog of war (covers first 72% toward strikeStop).
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                float easeOut = 1f - (1f - u) * (1f - u);
                AnchorPos = Vector2.Lerp(AnchorStartPos, strikeStop, 0.72f * easeOut);
                if (Elapsed >= Duration)
                {
                    SubPhase = TohnoSchizoSubPhase.FieldQte;
                    Elapsed = 0f;
                    Duration = PhantomQteWindow;
                }
                return;
            }

            if (SubPhase == TohnoSchizoSubPhase.FieldQte)
            {
                // Dramatic mid-air bullet-time dive right before impact (72% -> 100% into strikeStop).
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                float slowCreep = 0.72f + 0.28f * (1f - (1f - u) * (1f - u));
                AnchorPos = Vector2.Lerp(AnchorStartPos, strikeStop, slowCreep);
                if (Elapsed >= Duration)
                    ResolvePhantomFail(sim, caster, ownerD, QteJudge.Miss);
            }
        }

        void StepHeartbeat(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            float movedSq = Vector2.DistanceSquared(caster.Position, LastCheckedPos);
            LastCheckedPos = caster.Position;

            float maxStep = 24f * dt + 1.5f;
            bool standingStill = movedSq <= maxStep * maxStep && caster.MoveTarget == null;
            bool isolated = !TohnoSchizophreniaPlacement.HasOtherHeroWithin(sim, caster, HeartbeatAloneRadius, alliesOnly: false);
            bool calming = standingStill && isolated;

            if (calming)
            {
                Accumulator = Math.Min(1f, Accumulator + dt / Math.Max(0.5f, HeartbeatCalmDuration));
                if (Accumulator >= 1f)
                {
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    EndActiveVision(sim, caster, ownerD);
                    return;
                }
            }
            else
            {
                Accumulator = Math.Max(0f, Accumulator - dt * 0.22f);
            }

            // Smooth muffle factor ramps in over 1.2 s and fades down smoothly as CalmProgress approaches 1.
            float rampIn = Math.Clamp(Elapsed / 1.2f, 0f, 1f);
            float calmFade = 1f - Accumulator;
            SecondaryAccum = Math.Clamp(rampIn * calmFade, 0f, 1f);

            if (Elapsed >= Duration)
            {
                if (sim.IsAuthority)
                {
                    if (Accumulator >= 0.50f)
                    {
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    }
                    else if (HeartbeatFailPenaltyStacks > 0)
                    {
                        ownerD.ModifyNanayaStacks(caster, HeartbeatFailPenaltyStacks);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                        ownerD.CheckAutoEvolution(sim, caster);
                    }
                }
                EndActiveVision(sim, caster, ownerD);
            }
        }

        void StepFakeGank(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (SubPhase == TohnoSchizoSubPhase.Active)
            {
                var toCaster = caster.Position - AnchorPos;
                float dist = toCaster.Length();
                bool navLoaded = sim.Nav != null && sim.Nav.IsLoaded;
                bool clearLine = !navLoaded || sim.Nav.LineFree(AnchorPos, caster.Position);
                FakeGankInSight = sim.HasSightFor(caster, AnchorPos);

                bool readyToEngage = FakeGankInSight && clearLine && dist <= FakeGankEngageDistance;
                if (readyToEngage || Elapsed >= FakeGankMaxApproachDuration)
                {
                    // If approach timed out without ever entering sight, quietly dissolve with no fake reward/lunge.
                    if (!FakeGankInSight && Elapsed >= FakeGankMaxApproachDuration)
                    {
                        EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                        return;
                    }
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Elapsed = 0f;
                    Duration = FakeGankLungeDuration;
                    AnchorStartPos = AnchorPos;
                    if (dist > 1e-4f) FakeGankFacing = toCaster / dist;
                    fakeGankWaypoints.Clear();
                    return;
                }

                var mimicked = TargetUnitId >= 0 ? sim.GetUnit(TargetUnitId) : null;
                float runSpeed = mimicked != null && mimicked.CurrentMoveSpeed > 120f
                    ? Math.Clamp(mimicked.CurrentMoveSpeed, 320f, 520f)
                    : FakeGankSpeed;

                Vector2 steerTarget = caster.Position;
                if (navLoaded && !clearLine)
                {
                    fakeGankRepathTimer -= dt;
                    if (fakeGankWaypoints.Count == 0 || fakeGankRepathTimer <= 0f)
                    {
                        fakeGankRepathTimer = 0.28f;
                        if (sim.TryFindNavPath(AnchorPos, caster.Position, fakeGankWaypoints, out var firstWp))
                        {
                            fakeGankWaypoints.Insert(0, firstWp);
                            steerTarget = firstWp;
                        }
                    }
                    else
                    {
                        while (fakeGankWaypoints.Count > 1
                            && (Vector2.DistanceSquared(AnchorPos, fakeGankWaypoints[0]) <= 36f * 36f
                                || sim.Nav.LineFreeForPath(AnchorPos, fakeGankWaypoints[1])))
                        {
                            fakeGankWaypoints.RemoveAt(0);
                        }
                        steerTarget = fakeGankWaypoints[0];
                    }
                }
                else
                {
                    fakeGankWaypoints.Clear();
                }

                var toGoal = steerTarget - AnchorPos;
                float goalDist = toGoal.Length();
                if (goalDist > 1e-4f)
                {
                    var dir = toGoal / goalDist;
                    float step = MathF.Min(goalDist, runSpeed * dt);
                    var desired = AnchorPos + dir * step;
                    if (navLoaded)
                    {
                        if (sim.Nav.TraceSegment(AnchorPos, desired, out var safe))
                        {
                            AnchorPos = desired;
                        }
                        else if (Vector2.DistanceSquared(AnchorPos, safe) > 1f)
                        {
                            AnchorPos = safe;
                        }
                        else
                        {
                            // Smooth axis slide past grazing building corners so approach never stalls.
                            var candX = new Vector2(desired.X, AnchorPos.Y);
                            var candY = new Vector2(AnchorPos.X, desired.Y);
                            if (MathF.Abs(desired.X - AnchorPos.X) > 1e-3f && sim.Nav.IsWalkablePoint(candX.X, candX.Y))
                                AnchorPos = candX;
                            else if (MathF.Abs(desired.Y - AnchorPos.Y) > 1e-3f && sim.Nav.IsWalkablePoint(candY.X, candY.Y))
                                AnchorPos = candY;
                        }
                    }
                    else
                    {
                        AnchorPos = desired;
                    }
                    FakeGankFacing = TurnTowards(FakeGankFacing, dir, dt * 14f);
                }
                FakeGankInSight = sim.HasSightFor(caster, AnchorPos);
                return;
            }

            if (SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                var toHero = caster.Position - AnchorPos;
                float dNow = toHero.Length();
                if (dNow > 1e-4f)
                    FakeGankFacing = TurnTowards(FakeGankFacing, toHero / dNow, dt * 18f);

                // First 36%: authentic cast windup coil (tiny forward lean); remaining 64%: explosive gap-closer dash!
                if (u >= 0.36f)
                {
                    float dashU = Math.Clamp((u - 0.36f) / 0.64f, 0f, 1f);
                    float inv = 1f - dashU;
                    float easeOut = 1f - inv * inv * inv;
                    var fromStart = caster.Position - AnchorStartPos;
                    float startDist = fromStart.Length();
                    var lungeDir = startDist > 1e-4f ? fromStart / startDist : (FakeGankFacing.LengthSquared() > 1e-4f ? FakeGankFacing : Simulation.SafeForward(caster));
                    float travel = MathF.Max(0f, startDist - FakeGankStopDistance);
                    var desired = AnchorStartPos + lungeDir * (travel * easeOut);
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                        AnchorPos = sim.Nav.TraceDashSegment(AnchorPos, desired, out var safe) ? desired : safe;
                    else
                        AnchorPos = desired;
                    FakeGankFacing = lungeDir;
                }
                FakeGankInSight = sim.HasSightFor(caster, AnchorPos);

                if (Elapsed >= Duration)
                {
                    // Tohno didn't hit the hallucination -> saw through it right before impact!
                    FakeGankBaited = false;
                    SubPhase = TohnoSchizoSubPhase.Aftermath;
                    Elapsed = 0f;
                    Duration = 0.48f;
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, AnchorPos);
                }
            }
        }

        static Vector2 TurnTowards(Vector2 current, Vector2 desired, float maxLerp)
        {
            if (desired.LengthSquared() < 1e-6f) return current;
            if (current.LengthSquared() < 1e-6f) return desired;
            var blended = Vector2.Lerp(current, desired, Math.Clamp(maxLerp, 0f, 1f));
            return blended.LengthSquared() > 1e-6f ? Vector2.Normalize(blended) : desired;
        }

        void StepAllyParanoia(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            var ally = sim.GetUnit(TargetUnitId);
            if (ally == null || !ally.IsAlive)
            {
                EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                return;
            }

            // Track live disguised ally position for cursor pull and screen Death-Lines targeting.
            AnchorPos = ally.Position;
            Elapsed += dt;
            float dist = Vector2.Distance(caster.Position, ally.Position);
            bool inDanger = dist <= AllyParanoiaDangerRadius;
            bool inSafe = dist >= AllyParanoiaSafeRadius;

            if (inDanger)
            {
                SecondaryAccum = 0f;
                Accumulator += dt;
                if (Accumulator >= AllyParanoiaTickInterval)
                {
                    Accumulator -= AllyParanoiaTickInterval;
                    if (StacksDeltaCount < AllyParanoiaMaxGain)
                    {
                        StacksDeltaCount++;
                        if (sim.IsAuthority)
                        {
                            ownerD.ModifyNanayaStacks(caster, 1);
                            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, ally.Position);
                            ownerD.CheckAutoEvolution(sim, caster);
                        }
                    }
                }
            }
            else if (inSafe)
            {
                Accumulator = Math.Max(0f, Accumulator - dt * 0.5f);
                SecondaryAccum += dt;
                if (SecondaryAccum >= AllyParanoiaCalmNeed)
                {
                    if (sim.IsAuthority)
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    EndActiveVision(sim, caster, ownerD);
                    return;
                }
            }
            else
            {
                SecondaryAccum = Math.Max(0f, SecondaryAccum - dt * 0.4f);
            }

            if (Elapsed >= Duration)
                EndActiveVision(sim, caster, ownerD);
        }

        void StepInvisibleBigBob(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt, int nanayaStacks)
        {
            if (sim.Rounds.TohnoMansionEvent.Active || HasActiveBigBob || BigBobSpawnedThisRound)
                return;
            if (nanayaStacks < BigBobMinNanayaStacks)
            {
                BigBobDelayRemaining = 0f;
                return;
            }
            if (BigBobDelayRemaining <= 0f)
            {
                if (sim.IsAuthority)
                    BigBobDelayRemaining = Math.Max(0.5f, BigBobSpawnDelay);
                return;
            }
            BigBobDelayRemaining = Math.Max(0f, BigBobDelayRemaining - dt);
            if (BigBobDelayRemaining <= 0f && sim.IsAuthority)
            {
                if (TryStartInvisibleBigBob(sim, caster, ownerD, forceSandbox: false))
                    BigBobSpawnedThisRound = true;
                else
                    BigBobDelayRemaining = 3.0f;
            }
        }

        internal bool TryStartInvisibleBigBob(Simulation sim, Unit caster, TohnoShikiD ownerD, bool forceSandbox = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || ownerD == null)
                return false;
            if (!forceSandbox && IsContextBlocked(sim, caster, ownerD))
                return false;

            sim.ClearHallucinationSquashesFor(caster.Id, bigBobOnly: true);
            var pos = TohnoSchizophreniaPlacement.PickInvisibleBigBobSpawn(sim, caster, BigBobSpawnMinDist, BigBobSpawnMaxDist, forceSandbox);
            var bob = sim.SpawnHallucinationBigBob(caster, pos, DuelState.BigBobIntroFallDuration, lifetime: 0f);
            if (bob == null) return false;
            HasActiveBigBob = true;
            BigBobSpawnedThisRound = true;
            BigBobDelayRemaining = 0f;
            return true;
        }

        internal void StopInvisibleBigBob(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && caster != null)
                sim.ClearHallucinationSquashesFor(caster.Id, bigBobOnly: true);
            HasActiveBigBob = false;
            BigBobDelayRemaining = 0f;
            BigBobSpawnedThisRound = true;
        }

        internal void OnHallucinationSquashLanded(Simulation sim, Unit caster, TohnoShikiD ownerD, bool hitOwner, bool directHit, bool isBigBob, Vector2 landPos)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || ownerD == null)
                return;
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active || ownerD.IsSchizophreniaSuppressed(sim))
                return;
            _ = directHit;
            _ = landPos;

            if (isBigBob)
            {
                if (hitOwner && BigBobHitPenaltyStacks > 0)
                {
                    ownerD.ModifyNanayaStacks(caster, BigBobHitPenaltyStacks);
                    ownerD.CheckAutoEvolution(sim, caster);
                }
                return;
            }

            if (hitOwner && FakeSquashHitPenaltyStacks > 0)
            {
                ownerD.ModifyNanayaStacks(caster, FakeSquashHitPenaltyStacks);
                ownerD.CheckAutoEvolution(sim, caster);
            }
        }

        bool TryPickAndStartRandomVision(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            Span<TohnoSchizoKind> candidates = stackalloc TohnoSchizoKind[16];
            int count = 0;

            bool hasProps = (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.PropCount > 0);
            if (hasProps) candidates[count++] = TohnoSchizoKind.Chairs;

            candidates[count++] = TohnoSchizoKind.PhantomNanaya;
            candidates[count++] = TohnoSchizoKind.Heartbeat;
            candidates[count++] = TohnoSchizoKind.FakeGank;
            candidates[count++] = TohnoSchizoKind.SkillObsession;

            if (ownerD.NanayaStacks(caster) >= MirrorControlsMinNanayaStacks)
                candidates[count++] = TohnoSchizoKind.MirrorControls;

            if (TohnoSchizophreniaPlacement.FindNearestAllyHero(sim, caster, AllyParanoiaTriggerRadius) != null)
                candidates[count++] = TohnoSchizoKind.AllyParanoia;

            if (TohnoSchizophreniaPlacement.FindNearestAnyOtherHero(sim, caster, 2400f, visibleOnly: true) != null)
                candidates[count++] = TohnoSchizoKind.SilhouetteGaze;

            bool alreadyInMansion = sim.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) == MapNavGrid.ZoneMansion;
            if (!alreadyInMansion && sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.MansionSubGrid != null)
                candidates[count++] = TohnoSchizoKind.MansionFlashback;

            if (!alreadyInMansion && ownerD.NanayaStacks(caster) >= BloodEclipseMinNanayaStacks)
                candidates[count++] = TohnoSchizoKind.BloodEclipse;

            if (!alreadyInMansion && ownerD.NanayaStacks(caster) >= StreetBlackoutMinNanayaStacks)
                candidates[count++] = TohnoSchizoKind.StreetBlackout;

            candidates[count++] = TohnoSchizoKind.AnemiaAttack;

            if (sim.CountActiveHallucinationSquashes(caster.Id, regularOnly: true) < FakeSquashMaxActive)
                candidates[count++] = TohnoSchizoKind.FakeSquashes;

            if (count == 0) return false;

            // Avoid repeating the exact same vision back-to-back when other options exist.
            if (count > 1 && LastKind != TohnoSchizoKind.None)
            {
                int write = 0;
                for (int i = 0; i < count; i++)
                    if (candidates[i] != LastKind)
                        candidates[write++] = candidates[i];
                if (write > 0) count = write;
            }

            int pick = Math.Clamp((int)(sim.Roll(caster, 720) * count), 0, count - 1);
            return TryStartVision(sim, caster, ownerD, candidates[pick], ignoreAloneCheck: true);
        }

        internal bool TryStartVision(Simulation sim, Unit caster, TohnoShikiD ownerD, TohnoSchizoKind kind, bool ignoreAloneCheck = false, bool forceSandbox = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || ownerD == null)
                return false;
            if (kind == TohnoSchizoKind.None) return false;
            if (!forceSandbox && IsContextBlocked(sim, caster, ownerD))
                return false;

            // FakeSquashes silently plants hidden squashes in Fog of War without interrupting or flashing crimson.
            if (kind == TohnoSchizoKind.FakeSquashes)
            {
                int spawned = TohnoSchizophreniaPlacement.SpawnFakeSquashesInFog(
                    sim, caster, FakeSquashCount, FakeSquashMaxActive, FakeSquashMinDist, FakeSquashMaxDist, FakeSquashLifetime, forceSandbox);
                if (spawned <= 0) return false;
                LastKind = TohnoSchizoKind.FakeSquashes;
                HasActiveFakeSquashes = true;
                NextTriggerCooldown = RollNextCooldown(sim, caster, ownerD.NanayaStacks(caster), shortCooldown: true);
                return true;
            }

            // Clear any prior active vision state cleanly without altering LastKind until end.
            ActiveKind = TohnoSchizoKind.None;
            SubPhase = TohnoSchizoSubPhase.None;
            Elapsed = 0f;
            Duration = 0f;
            Accumulator = 0f;
            SecondaryAccum = 0f;
            StacksDeltaCount = 0;
            TargetUnitId = -1;
            AnchorPos = default;
            AnchorStartPos = default;
            LastCheckedPos = caster.Position;
            FakeGankFacing = default;
            QteExpectedKey = QteKey.None;
            QteLastJudge = QteJudge.None;
            CombatPaused = false;
            FakeGankBaited = false;
            FakeGankInSight = false;
            SilhouetteCamAway = false;
            BlackoutGlassesArmed = false;
            AnemiaStartedWithEyesOn = false;
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;

            switch (kind)
            {
                case TohnoSchizoKind.Chairs:
                    if (!forceSandbox && (sim.Rounds.TohnoMansionEvent.Active || sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.PropCount == 0))
                        return false;
                    ActiveKind = TohnoSchizoKind.Chairs;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = ChairMaxDuration;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;

                case TohnoSchizoKind.PhantomNanaya:
                    if (!ignoreAloneCheck && !forceSandbox && TohnoSchizophreniaPlacement.HasOtherHeroWithin(sim, caster, PhantomAloneRadius, alliesOnly: true))
                        return false;
                    ActiveKind = TohnoSchizoKind.PhantomNanaya;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = PhantomTelegraphDuration;
                    AnchorStartPos = TohnoSchizophreniaPlacement.PickFlankAnchor(sim, caster, 920f, 1080f);
                    AnchorPos = AnchorStartPos;
                    QteExpectedKey = CombatQteKeyPool[Math.Clamp((int)(sim.Roll(caster, 721) * CombatQteKeyPool.Length), 0, CombatQteKeyPool.Length - 1)];
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, AnchorPos);
                    return true;

                case TohnoSchizoKind.Heartbeat:
                    ActiveKind = TohnoSchizoKind.Heartbeat;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = HeartbeatMaxDuration;
                    LastCheckedPos = caster.Position;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;

                case TohnoSchizoKind.FakeGank:
                {
                    var enemy = TohnoSchizophreniaPlacement.PickFakeGankMimic(sim, caster);
                    TargetUnitId = enemy != null ? enemy.Id : -1;
                    var spawn = TohnoSchizophreniaPlacement.PickFakeGankSpawn(sim, caster, FakeGankSpawnMin, FakeGankSpawnMax, fakeGankWaypoints);
                    ActiveKind = TohnoSchizoKind.FakeGank;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = FakeGankMaxApproachDuration;
                    AnchorStartPos = spawn;
                    AnchorPos = spawn;
                    var toHero = caster.Position - spawn;
                    FakeGankFacing = toHero.LengthSquared() > 1e-4f ? Vector2.Normalize(toHero) : Simulation.SafeForward(caster);
                    FakeGankInSight = sim.HasSightFor(caster, spawn);
                    fakeGankRepathTimer = 0.20f;
                    // Deliberately NO CueSchizoStart flash or heartbeat tell: a convincing fake gank must look 100% real!
                    return true;
                }

                case TohnoSchizoKind.AllyParanoia:
                {
                    var ally = TohnoSchizophreniaPlacement.FindNearestAllyHero(sim, caster, forceSandbox ? 5000f : AllyParanoiaTriggerRadius);
                    if (ally == null && forceSandbox)
                        ally = TohnoSchizophreniaPlacement.FindNearestAnyOtherHero(sim, caster, 5000f);
                    if (ally == null) return false;
                    ActiveKind = TohnoSchizoKind.AllyParanoia;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = AllyParanoiaDuration;
                    TargetUnitId = ally.Id;
                    AnchorPos = ally.Position;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, ally.Position);
                    return true;
                }

                case TohnoSchizoKind.SkillObsession:
                    ActiveKind = TohnoSchizoKind.SkillObsession;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = SkillObsessionGraceDuration;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;

                case TohnoSchizoKind.MirrorControls:
                    if (!forceSandbox && ownerD.NanayaStacks(caster) < MirrorControlsMinNanayaStacks)
                        return false;
                    ActiveKind = TohnoSchizoKind.MirrorControls;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = MirrorControlsWarnDuration;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;

                case TohnoSchizoKind.SilhouetteGaze:
                {
                    var other = TohnoSchizophreniaPlacement.FindNearestAnyOtherHero(sim, caster, forceSandbox ? 5000f : 2400f, visibleOnly: !forceSandbox);
                    if (other == null && !forceSandbox) return false;
                    ActiveKind = TohnoSchizoKind.SilhouetteGaze;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = SilhouetteGazeDuration;
                    TargetUnitId = other != null ? other.Id : -1;
                    AnchorPos = other != null ? other.Position : (caster.Position + Simulation.SafeForward(caster) * 420f);
                    SilhouetteCamAway = false;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, AnchorPos);
                    return true;
                }

                case TohnoSchizoKind.MansionFlashback:
                {
                    bool alreadyInMansion = sim.Nav != null && sim.Nav.IsLoaded
                        && sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) == MapNavGrid.ZoneMansion;
                    if (!forceSandbox && alreadyInMansion)
                        return false;
                    var spot = TohnoVoidTrial.PickRandomMansionInteriorSpot(sim.Roll(caster, 760), out float floorY);
                    ActiveKind = TohnoSchizoKind.MansionFlashback;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = forceSandbox ? 5.5f : RollRange(sim, caster, 761, MansionFlashbackMinDuration, MansionFlashbackMaxDuration);
                    AnchorStartPos = caster.Position;
                    AnchorPos = spot;
                    SecondaryAccum = floorY;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;
                }

                case TohnoSchizoKind.BloodEclipse:
                {
                    bool alreadyInMansion = sim.Nav != null && sim.Nav.IsLoaded
                        && sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) == MapNavGrid.ZoneMansion;
                    if (!forceSandbox && alreadyInMansion)
                        return false;
                    ActiveKind = TohnoSchizoKind.BloodEclipse;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = BloodEclipseWarnDuration;
                    AnchorPos = caster.Position;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;
                }

                case TohnoSchizoKind.AnemiaAttack:
                {
                    AnemiaStartedWithEyesOn = TohnoShikiCombo.IsActive(caster);
                    ActiveKind = TohnoSchizoKind.AnemiaAttack;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = AnemiaDuration;
                    AnchorPos = caster.Position;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;
                }

                case TohnoSchizoKind.StreetBlackout:
                {
                    bool alreadyInMansion = sim.Nav != null && sim.Nav.IsLoaded
                        && sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) == MapNavGrid.ZoneMansion;
                    if (!forceSandbox && alreadyInMansion)
                        return false;
                    if (!forceSandbox && ownerD.NanayaStacks(caster) < StreetBlackoutMinNanayaStacks)
                        return false;
                    ActiveKind = TohnoSchizoKind.StreetBlackout;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = StreetBlackoutWarnDuration;
                    AnchorStartPos = caster.Position;
                    AnchorPos = TohnoSchizophreniaPlacement.PickBlackoutSafeLamp(sim, caster, StreetBlackoutLampMinDist, StreetBlackoutLampMaxDist);
                    BlackoutGlassesArmed = !TohnoShikiCombo.IsActive(caster);
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, AnchorPos);
                    return true;
                }
            }

            return false;
        }

        internal bool TryBuildIllusionState(Unit caster, TohnoShikiD ownerD, out LocalIllusionState state)
        {
            if (caster == null || !caster.IsAlive || ownerD == null
                || ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active
                || ownerD.MansionEventReached)
            {
                state = default;
                return false;
            }
            bool schizoAmbient = ownerD.SchizoRouteActive && !ownerD.VoidTrial.IsActive;
            float madness01 = schizoAmbient
                ? Math.Clamp((ownerD.NanayaStacks(caster) - MinNanayaStacks) / Math.Max(1f, (float)(ownerD.MaxStacks - MinNanayaStacks)), 0f, 1f)
                : 0f;
            float worldDereal = schizoAmbient ? Math.Clamp(0.24f + 0.76f * madness01, 0f, 1f) : 0f;
            bool glassesOff = TohnoShikiCombo.IsActive(caster);
            bool roundFlipActive = RoundCameraFlipped && !ownerD.VoidTrial.IsActive;
            if (ActiveKind == TohnoSchizoKind.None)
            {
                if (!schizoAmbient && !roundFlipActive)
                {
                    state = default;
                    return false;
                }
                state = new LocalIllusionState(
                    active: false,
                    replacePropsWithChairs: false,
                    chairStrain01: 0f,
                    chairsStacksGained: 0,
                    chairsStacksMax: ChairMaxStacks,
                    audioMuffle01: 0f,
                    heartbeatIntensity01: 0f,
                    heartbeatCalming: false,
                    hasPhantomMinimap: false,
                    phantomMinimapPos: default,
                    hasPhantomUnit: false,
                    phantomUnitPos: default,
                    phantomMimicUnitId: -1,
                    phantomUnitAlpha: 0f,
                    hostileDisguiseUnitId: -1,
                    paranoiaStrain01: 0f,
                    cursorPullActive: false,
                    cursorPullTargetPos: default,
                    cursorPullStrength01: 0f,
                    cameraFocusActive: false,
                    cameraFocusPos: default,
                    cameraFocusZoom: 1f,
                    cameraFocusWeight: 0f,
                    deathLinesIntensity01: 0f,
                    hasDeathLinesTarget: false,
                    deathLinesTargetPos: default,
                    fieldQteActive: false,
                    fieldQteBlocksSkillKeys: false,
                    fieldQteExpectedKey: QteKey.None,
                    fieldQteProgress: 0f,
                    fieldQteSweetSpot: 0.72f,
                    fieldQteLastJudge: QteJudge.None,
                    fieldQteJudgeSeq: 0,
                    fieldQteWorldAnchor: default,
                    fieldQteHasWorldAnchor: false,
                    hint: LocalIllusionHint.None,
                    hintProgress01: 0f,
                    schizoRouteAmbient: schizoAmbient,
                    madnessLevel01: madness01,
                    cameraOrbitYawDegrees: roundFlipActive ? 180f : 0f,
                    worldDerealization01: worldDereal,
                    glassesOffActive: glassesOff);
                return true;
            }

            bool chairs = ActiveKind == TohnoSchizoKind.Chairs;
            bool chairsAftermath = chairs && SubPhase == TohnoSchizoSubPhase.Aftermath;
            float chairsAftermathFade = chairsAftermath && Duration > 1e-4f
                ? Math.Clamp(1f - Elapsed / Duration, 0f, 1f)
                : 0f;
            float chairStrain = chairs
                ? (chairsAftermath ? chairsAftermathFade : Math.Clamp(SecondaryAccum, 0f, 1f))
                : 0f;
            bool chairsCombatPaused = chairs && CombatPaused;
            bool hasNearestChair = chairs && !CombatPaused && SubPhase == TohnoSchizoSubPhase.Active
                && SecondaryAccum > 0.05f && AnchorPos != default;

            bool heartbeat = ActiveKind == TohnoSchizoKind.Heartbeat && SubPhase == TohnoSchizoSubPhase.Active;
            float muffle = heartbeat ? Math.Clamp(SecondaryAccum, 0f, 1f) : 0f;
            float beatIntensity = heartbeat ? Math.Clamp(1f - Accumulator, 0f, 1f) : 0f;
            bool heartbeatCalming = heartbeat && Accumulator > 0.04f;

            bool fakeGankLive = ActiveKind == TohnoSchizoKind.FakeGank
                && (SubPhase == TohnoSchizoSubPhase.Active || SubPhase == TohnoSchizoSubPhase.Telegraph)
                && FakeGankInSight;
            bool fakeGankAftermathGlitch = ActiveKind == TohnoSchizoKind.FakeGank
                && SubPhase == TohnoSchizoSubPhase.Aftermath && Elapsed < 0.34f;
            bool fakeGankVisible = fakeGankLive || fakeGankAftermathGlitch;
            float fakeGankAlpha = fakeGankLive
                ? 1f
                : (fakeGankAftermathGlitch ? Math.Clamp(1f - Elapsed / 0.34f, 0f, 1f) : 0f);
            float fakeGankCastProg = fakeGankLive && SubPhase == TohnoSchizoSubPhase.Telegraph && Duration > 1e-4f
                && Elapsed <= Duration * 0.42f
                ? Math.Clamp(Elapsed / Math.Max(0.05f, Duration * 0.36f), 0f, 1f)
                : 0f;

            int hostileAllyId = ActiveKind == TohnoSchizoKind.AllyParanoia && SubPhase == TohnoSchizoSubPhase.Active
                ? TargetUnitId
                : -1;
            float paranoiaStrain = hostileAllyId >= 0
                ? Math.Clamp(0.28f + 0.72f * (Accumulator / Math.Max(0.1f, AllyParanoiaTickInterval)), 0f, 1f)
                : 0f;
            bool cursorPullActive = hostileAllyId >= 0 && AnchorPos != default;
            float cursorPullStrength = cursorPullActive
                ? Math.Clamp(0.65f + 0.35f * paranoiaStrain, 0f, 1f)
                : 0f;

            bool phantomAttacking = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && (SubPhase == TohnoSchizoSubPhase.Telegraph || SubPhase == TohnoSchizoSubPhase.FieldQte);
            bool phantomAftermathCam = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && SubPhase == TohnoSchizoSubPhase.Aftermath && Elapsed < 0.34f;
            bool camFocusActive = phantomAttacking || phantomAftermathCam;
            Vector2 camFocusPos = default;
            float camFocusZoom = 1f;
            float camFocusWeight = 0f;
            if (phantomAttacking)
            {
                bool inQte = SubPhase == TohnoSchizoSubPhase.FieldQte;
                camFocusPos = Vector2.Lerp(caster.Position, AnchorPos, inQte ? 0.42f : 0.26f);
                camFocusZoom = inQte ? 0.66f : 0.88f;
                camFocusWeight = inQte ? 1f : Math.Clamp(Elapsed / Math.Max(0.05f, Duration), 0.25f, 0.68f);
            }
            else if (phantomAftermathCam)
            {
                float hold = Math.Clamp(1f - Elapsed / 0.34f, 0f, 1f);
                camFocusPos = Vector2.Lerp(caster.Position, AnchorPos, 0.36f);
                camFocusZoom = 0.68f;
                camFocusWeight = hold * hold;
            }

            float deathLines = 0f;
            bool hasDeathLinesTarget = false;
            Vector2 deathLinesTarget = default;
            if (hostileAllyId >= 0)
            {
                deathLines = Math.Clamp(0.55f + 0.45f * paranoiaStrain, 0f, 1f);
                hasDeathLinesTarget = AnchorPos != default;
                deathLinesTarget = AnchorPos;
            }
            else if (phantomAttacking)
            {
                deathLines = SubPhase == TohnoSchizoSubPhase.FieldQte ? 0.85f : 0.45f;
            }
            else if (chairs && (chairStrain > 0.05f || chairsAftermath))
            {
                deathLines = chairsAftermath ? 0.90f * chairsAftermathFade : chairStrain * 0.62f;
                if (hasNearestChair)
                {
                    hasDeathLinesTarget = true;
                    deathLinesTarget = AnchorPos;
                }
            }
            else if (ActiveKind == TohnoSchizoKind.FakeGank && SubPhase == TohnoSchizoSubPhase.Aftermath && FakeGankBaited)
            {
                float fade = Duration > 1e-4f ? Math.Clamp(1f - Elapsed / Duration, 0f, 1f) : 0f;
                deathLines = 0.85f * fade;
            }
            else if (ActiveKind == TohnoSchizoKind.SkillObsession)
            {
                if (SubPhase == TohnoSchizoSubPhase.Active)
                    deathLines = 0.45f;
                else if (SubPhase == TohnoSchizoSubPhase.Aftermath && StacksDeltaCount > 0)
                {
                    float fade = Duration > 1e-4f ? Math.Clamp(1f - Elapsed / Duration, 0f, 1f) : 0f;
                    deathLines = 0.85f * fade;
                }
            }

            bool fieldQte = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && (SubPhase == TohnoSchizoSubPhase.FieldQte || SubPhase == TohnoSchizoSubPhase.Aftermath);
            bool blocksSkillKeys = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && SubPhase == TohnoSchizoSubPhase.FieldQte;
            float qteProg = SubPhase == TohnoSchizoSubPhase.FieldQte && Duration > 1e-4f
                ? Math.Clamp(Elapsed / Duration, 0f, 1f)
                : 1f;

            int replaceIconAbilityIndex = IsSkillIconDisguiseActive ? caster.abilities.IndexOf(ownerD) : -1;
            bool skillPressGrace = IsSkillPressGrace;
            bool forbidSkillPress = IsSkillPressForbidden;
            bool mirrorMoveWarn = IsMirrorControlsWarn;
            bool mirrorMoveActive = IsMirrorControlsActive;
            float chromaticShift = 0f;
            if (ActiveKind == TohnoSchizoKind.MirrorControls)
            {
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                chromaticShift = SubPhase == TohnoSchizoSubPhase.Telegraph
                    ? 0.25f + 0.35f * u
                    : (SubPhase == TohnoSchizoSubPhase.Active ? 1.0f : (1f - u));
            }
            else if (chairsAftermath)
            {
                chromaticShift = 0.72f * chairsAftermathFade;
            }
            else if (ActiveKind == TohnoSchizoKind.MansionFlashback)
            {
                chromaticShift = Elapsed < 0.45f ? 0.75f * (1f - Elapsed / 0.45f) : 0.14f;
            }

            bool mansionFlashback = ActiveKind == TohnoSchizoKind.MansionFlashback && SubPhase == TohnoSchizoSubPhase.Active;
            float cameraOrbitYawDeg = roundFlipActive && !mansionFlashback ? 180f : 0f;

            float silhouetteBlend = 0f;
            bool camPullActive = false;
            Vector2 camPullTarget = default;
            float camPullStrength = 0f;
            if (ActiveKind == TohnoSchizoKind.SilhouetteGaze)
            {
                if (SubPhase == TohnoSchizoSubPhase.Active)
                {
                    silhouetteBlend = SilhouetteGazeRampDuration > 1e-4f
                        ? Math.Clamp(Elapsed / SilhouetteGazeRampDuration, 0f, 1f)
                        : 1f;
                    camPullActive = silhouetteBlend > 0.12f;
                    camPullTarget = AnchorPos != default ? AnchorPos : caster.Position;
                    camPullStrength = Math.Clamp(0.35f + 0.58f * silhouetteBlend, 0f, 1f);
                }
                else if (SubPhase == TohnoSchizoSubPhase.Aftermath)
                {
                    float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                    silhouetteBlend = 1f - u;
                }
            }

            Vector2 mansionVisualPos = default;
            float mansionElev = 0f;
            if (mansionFlashback)
            {
                var rel = caster.Position - AnchorStartPos;
                var raw = AnchorPos + rel;
                float minX = MapNavGrid.MansionCenter.X - (MapNavGrid.MansionHalfWidth - 180f);
                float maxX = MapNavGrid.MansionCenter.X + (MapNavGrid.MansionHalfWidth - 180f);
                float minY = MapNavGrid.MansionCenter.Y - (MapNavGrid.MansionHalfDepth - 180f);
                float maxY = MapNavGrid.MansionCenter.Y + (MapNavGrid.MansionHalfDepth - 180f);
                mansionVisualPos = new Vector2(Math.Clamp(raw.X, minX, maxX), Math.Clamp(raw.Y, minY, maxY));
                mansionElev = MapNavGrid.SampleMansionHeight(mansionVisualPos.X, mansionVisualPos.Y);
            }

            bool bloodEclipse = ActiveKind == TohnoSchizoKind.BloodEclipse;
            float bloodEclipse01 = 0f;
            if (bloodEclipse)
            {
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                bloodEclipse01 = SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                    : (SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
            }
            bool bloodEclipseActive = bloodEclipse && (SubPhase == TohnoSchizoSubPhase.Telegraph || SubPhase == TohnoSchizoSubPhase.Active);

            bool anemia = ActiveKind == TohnoSchizoKind.AnemiaAttack;
            float anemia01 = 0f;
            if (anemia)
            {
                if (SubPhase == TohnoSchizoSubPhase.Active)
                    anemia01 = Math.Clamp(0.28f + 0.72f * Math.Clamp(Elapsed / 0.85f, 0f, 1f), 0f, 1f);
                else if (SubPhase == TohnoSchizoSubPhase.Aftermath)
                    anemia01 = Duration > 1e-4f ? Math.Clamp(1f - Elapsed / Duration, 0f, 1f) * 0.6f : 0f;
            }

            bool blackout = ActiveKind == TohnoSchizoKind.StreetBlackout;
            float blackout01 = 0f;
            if (blackout)
            {
                float u = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 1f;
                blackout01 = SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                    : (SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
            }
            bool blackoutActive = blackout && (SubPhase == TohnoSchizoSubPhase.Telegraph || SubPhase == TohnoSchizoSubPhase.Active);

            LocalIllusionHint hint = LocalIllusionHint.None;
            float hintProg = 0f;
            if (chairs && !CombatPaused)
            {
                hint = LocalIllusionHint.Chairs;
                hintProg = Math.Clamp(StacksDeltaCount / (float)Math.Max(1, ChairMaxStacks), 0f, 1f);
            }
            else if (heartbeat)
            {
                hint = heartbeatCalming ? LocalIllusionHint.HeartbeatCalming : LocalIllusionHint.HeartbeatCalm;
                hintProg = Math.Clamp(Accumulator, 0f, 1f);
            }
            else if (hostileAllyId >= 0)
            {
                hint = LocalIllusionHint.AllyParanoia;
                hintProg = Math.Clamp(SecondaryAccum / Math.Max(0.1f, AllyParanoiaCalmNeed), 0f, 1f);
            }
            else if (ActiveKind == TohnoSchizoKind.SkillObsession && (skillPressGrace || forbidSkillPress))
            {
                hint = LocalIllusionHint.SkillObsession;
                hintProg = forbidSkillPress && Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 0f;
            }
            else if (ActiveKind == TohnoSchizoKind.MirrorControls && (mirrorMoveWarn || mirrorMoveActive))
            {
                hint = LocalIllusionHint.MirrorControls;
                hintProg = mirrorMoveActive && Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 0f;
            }
            else if (ActiveKind == TohnoSchizoKind.SilhouetteGaze && SubPhase == TohnoSchizoSubPhase.Active)
            {
                hint = SilhouetteCamAway ? LocalIllusionHint.SilhouetteGazeSafe : LocalIllusionHint.SilhouetteGaze;
                hintProg = Math.Clamp(SecondaryAccum / Math.Max(0.1f, SilhouetteGazeAwayNeed), 0f, 1f);
            }
            else if (mansionFlashback)
            {
                hint = LocalIllusionHint.MansionFlashback;
                hintProg = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 0f;
            }
            else if (bloodEclipseActive)
            {
                hint = LocalIllusionHint.BloodEclipse;
                hintProg = SubPhase == TohnoSchizoSubPhase.Active && Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 0f;
            }
            else if (anemia && SubPhase == TohnoSchizoSubPhase.Active)
            {
                hint = AnemiaStartedWithEyesOn ? LocalIllusionHint.AnemiaPutGlassesOn : LocalIllusionHint.AnemiaAttack;
                hintProg = Duration > 1e-4f ? Math.Clamp(Elapsed / Duration, 0f, 1f) : 0f;
            }
            else if (blackoutActive)
            {
                hint = LocalIllusionHint.StreetBlackout;
                hintProg = Math.Clamp(SecondaryAccum / Math.Max(0.1f, StreetBlackoutHoldNeed), 0f, 1f);
            }

            state = new LocalIllusionState(
                active: true,
                replacePropsWithChairs: chairs,
                chairStrain01: chairStrain,
                chairsStacksGained: chairs ? StacksDeltaCount : 0,
                chairsStacksMax: ChairMaxStacks,
                audioMuffle01: muffle,
                heartbeatIntensity01: beatIntensity,
                heartbeatCalming: heartbeatCalming,
                hasPhantomMinimap: fakeGankVisible,
                phantomMinimapPos: fakeGankVisible ? AnchorPos : default,
                hasPhantomUnit: fakeGankVisible,
                phantomUnitPos: fakeGankVisible ? AnchorPos : default,
                phantomMimicUnitId: fakeGankVisible ? TargetUnitId : -1,
                phantomUnitAlpha: fakeGankAlpha,
                hostileDisguiseUnitId: hostileAllyId,
                paranoiaStrain01: paranoiaStrain,
                cursorPullActive: cursorPullActive,
                cursorPullTargetPos: cursorPullActive ? AnchorPos : default,
                cursorPullStrength01: cursorPullStrength,
                cameraFocusActive: camFocusActive,
                cameraFocusPos: camFocusPos,
                cameraFocusZoom: camFocusZoom,
                cameraFocusWeight: camFocusWeight,
                deathLinesIntensity01: deathLines,
                hasDeathLinesTarget: hasDeathLinesTarget,
                deathLinesTargetPos: deathLinesTarget,
                fieldQteActive: fieldQte,
                fieldQteBlocksSkillKeys: blocksSkillKeys,
                fieldQteExpectedKey: fieldQte ? QteExpectedKey : QteKey.None,
                fieldQteProgress: qteProg,
                fieldQteSweetSpot: 0.72f,
                fieldQteLastJudge: QteLastJudge,
                fieldQteJudgeSeq: QteJudgeSeq,
                fieldQteWorldAnchor: ActiveKind == TohnoSchizoKind.PhantomNanaya ? Vector2.Lerp(caster.Position, AnchorPos, 0.50f) : caster.Position,
                fieldQteHasWorldAnchor: ActiveKind == TohnoSchizoKind.PhantomNanaya,
                hint: hint,
                hintProgress01: hintProg,
                replaceSkillIconsAbilityIndex: replaceIconAbilityIndex,
                skillPressGraceActive: skillPressGrace,
                forbidSkillPressActive: forbidSkillPress,
                mirrorMoveWarnActive: mirrorMoveWarn,
                mirrorMoveActive: mirrorMoveActive,
                chromaticShift01: chromaticShift,
                schizoRouteAmbient: schizoAmbient,
                madnessLevel01: madness01,
                chairsCombatPaused: chairsCombatPaused,
                hasNearestChair: hasNearestChair,
                nearestChairPos: hasNearestChair ? AnchorPos : default,
                chairDangerRadius: chairs ? ChairProximityRadius : 0f,
                cameraOrbitYawDegrees: cameraOrbitYawDeg,
                silhouetteBlend01: silhouetteBlend,
                cameraPullActive: camPullActive,
                cameraPullTargetPos: camPullTarget,
                cameraPullStrength01: camPullStrength,
                silhouetteSafeDist: ActiveKind == TohnoSchizoKind.SilhouetteGaze ? SilhouetteGazeSafeCamDist : 0f,
                mansionFlashbackActive: mansionFlashback,
                mansionVisualPos: mansionVisualPos,
                mansionVisualElevation: mansionElev,
                hideMinimap: mansionFlashback,
                worldDerealization01: worldDereal,
                bloodEclipseActive: bloodEclipseActive,
                bloodEclipse01: bloodEclipse01,
                anemiaIntensity01: anemia01,
                glassesOffActive: glassesOff,
                streetBlackoutActive: blackoutActive,
                streetBlackout01: blackout01,
                streetBlackoutLampPos: blackout ? AnchorPos : default,
                streetBlackoutSafeRadius: blackout ? StreetBlackoutSafeRadius : 0f,
                phantomUnitCastProgress01: fakeGankCastProg,
                phantomUnitGlitch: fakeGankAftermathGlitch);
            return true;
        }

        internal void Write(BinaryWriter w)
        {
            bool any = HasSnapshotState;
            w.Write(any);
            if (!any) return;
            w.Write((byte)ActiveKind);
            w.Write((byte)LastKind);
            w.Write((byte)SubPhase);
            w.Write(NextTriggerCooldown);
            w.Write(CombatPhantomCooldown);
            w.Write(Elapsed);
            w.Write(Duration);
            w.Write(Accumulator);
            w.Write(SecondaryAccum);
            w.Write(StacksDeltaCount);
            w.Write(TargetUnitId);
            w.Write(AnchorPos.X);
            w.Write(AnchorPos.Y);
            w.Write(AnchorStartPos.X);
            w.Write(AnchorStartPos.Y);
            w.Write(LastCheckedPos.X);
            w.Write(LastCheckedPos.Y);
            w.Write(FakeGankFacing.X);
            w.Write(FakeGankFacing.Y);
            w.Write((byte)QteExpectedKey);
            w.Write((byte)QteLastJudge);
            w.Write(QteJudgeSeq);
            w.Write(CombatPaused);
            w.Write(FakeGankBaited);
            w.Write(LastCombatActionTick);
            ushort extraFlags = (ushort)((BigBobSpawnedThisRound ? 1 : 0)
                | (HasActiveFakeSquashes ? 2 : 0)
                | (HasActiveBigBob ? 4 : 0)
                | (FakeGankInSight ? 8 : 0)
                | (SilhouetteCamAway ? 16 : 0)
                | (RoundCameraFlipped ? 32 : 0)
                | (RoundFlipUsedInMatch ? 64 : 0)
                | (BlackoutGlassesArmed ? 128 : 0)
                | (AnemiaStartedWithEyesOn ? 256 : 0));
            w.Write(extraFlags);
            w.Write(BigBobDelayRemaining);
            w.Write(FakeSquashAmbientCooldown);
        }

        internal void Read(BinaryReader r)
        {
            if (!r.ReadBoolean())
            {
                Reset(resetRoundFlags: true, resetMatchFlags: true);
                return;
            }
            byte activeRaw = r.ReadByte();
            byte lastRaw = r.ReadByte();
            byte subRaw = r.ReadByte();
            float nextCd = r.ReadSingle();
            float combatCd = r.ReadSingle();
            float elapsed = r.ReadSingle();
            float duration = r.ReadSingle();
            float accum = r.ReadSingle();
            float secAccum = r.ReadSingle();
            int stacksDelta = r.ReadInt32();
            int targetId = r.ReadInt32();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            float sx = r.ReadSingle();
            float sy = r.ReadSingle();
            float lx = r.ReadSingle();
            float ly = r.ReadSingle();
            float fx = r.ReadSingle();
            float fy = r.ReadSingle();
            byte key1Raw = r.ReadByte();
            byte judgeRaw = r.ReadByte();
            int judgeSeq = r.ReadInt32();
            bool combatPaused = r.ReadBoolean();
            bool baited = r.ReadBoolean();
            long lastCombatTick = r.ReadInt64();
            ushort extraFlags = r.ReadUInt16();
            float bigBobDelay = r.ReadSingle();
            float squashAmbCd = r.ReadSingle();

            if (activeRaw > (byte)TohnoSchizoKind.StreetBlackout
                || lastRaw > (byte)TohnoSchizoKind.StreetBlackout
                || subRaw > (byte)TohnoSchizoSubPhase.Aftermath
                || !float.IsFinite(nextCd) || nextCd < 0f || nextCd > 300f
                || !float.IsFinite(combatCd) || combatCd < 0f || combatCd > 300f
                || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 300f
                || !float.IsFinite(duration) || duration < 0f || duration > 300f
                || !float.IsFinite(accum) || accum < -10f || accum > 300f
                || !float.IsFinite(secAccum) || secAccum < -10f || secAccum > 1000f
                || stacksDelta < -50 || stacksDelta > 100
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(lx) || !float.IsFinite(ly)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || key1Raw > (byte)QteKey.CameraLookAt
                || judgeRaw > (byte)QteJudge.WrongKey
                || judgeSeq < 0
                || !float.IsFinite(bigBobDelay) || bigBobDelay < 0f || bigBobDelay > 300f
                || !float.IsFinite(squashAmbCd) || squashAmbCd < 0f || squashAmbCd > 300f)
                throw new InvalidDataException("Bad TohnoSchizophreniaState.");

            ActiveKind = (TohnoSchizoKind)activeRaw;
            LastKind = (TohnoSchizoKind)lastRaw;
            SubPhase = (TohnoSchizoSubPhase)subRaw;
            NextTriggerCooldown = nextCd;
            CombatPhantomCooldown = combatCd;
            Elapsed = elapsed;
            Duration = duration;
            Accumulator = accum;
            SecondaryAccum = secAccum;
            StacksDeltaCount = stacksDelta;
            TargetUnitId = targetId;
            AnchorPos = new Vector2(ax, ay);
            AnchorStartPos = new Vector2(sx, sy);
            LastCheckedPos = new Vector2(lx, ly);
            FakeGankFacing = new Vector2(fx, fy);
            QteExpectedKey = (QteKey)key1Raw;
            QteLastJudge = (QteJudge)judgeRaw;
            QteJudgeSeq = judgeSeq;
            CombatPaused = combatPaused;
            FakeGankBaited = baited;
            LastCombatActionTick = lastCombatTick;
            BigBobSpawnedThisRound = (extraFlags & 1) != 0;
            HasActiveFakeSquashes = (extraFlags & 2) != 0;
            HasActiveBigBob = (extraFlags & 4) != 0;
            FakeGankInSight = (extraFlags & 8) != 0;
            SilhouetteCamAway = (extraFlags & 16) != 0;
            RoundCameraFlipped = (extraFlags & 32) != 0;
            RoundFlipUsedInMatch = (extraFlags & 64) != 0;
            BlackoutGlassesArmed = (extraFlags & 128) != 0;
            AnemiaStartedWithEyesOn = (extraFlags & 256) != 0;
            BigBobDelayRemaining = bigBobDelay;
            FakeSquashAmbientCooldown = squashAmbCd;
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;
        }
    }
}
