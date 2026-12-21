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
        public float CooldownMin = 11.5f;
        public float CooldownMax = 16.0f;
        public float CombatPhantomCooldownMin = 15.0f;
        public float CombatPhantomCooldownMax = 24.0f;

        public float ChairProximityRadius = 260f;
        public float ChairStackInterval = 1.0f;
        public int ChairMaxStacks = 10;
        public float ChairMaxDuration = 42.0f;

        public float PhantomAloneRadius = 900f;
        public float PhantomTelegraphDuration = 0.48f;
        public float PhantomQteWindow = 1.25f;
        public float PhantomAftermathDuration = 0.65f;
        public int PhantomRewardStacks = 3;
        public int PhantomPenaltyStacks = 3;
        public float PhantomFailDamage = 120f;
        public float PhantomFailStunDuration = 0.55f;

        public float HeartbeatAloneRadius = 750f;
        public float HeartbeatCalmDuration = 3.5f;
        public float HeartbeatMaxDuration = 13.0f;
        public int HeartbeatCalmRewardStacks = 4;
        public int HeartbeatFailPenaltyStacks = 2;

        public float FakeGankSpawnMin = 840f;
        public float FakeGankSpawnMax = 1180f;
        public float FakeGankSpeed = 470f;
        public float FakeGankEngageDistance = 420f;
        public float FakeGankStopDistance = 105f;
        public float FakeGankLungeDuration = 0.54f;
        public float FakeGankMaxApproachDuration = 4.6f;
        public int FakeGankBaitPenaltyStacks = 4;
        public int FakeGankCalmRewardStacks = 3;

        public float AllyParanoiaTriggerRadius = 1000f;
        public float AllyParanoiaDangerRadius = 480f;
        public float AllyParanoiaSafeRadius = 600f;
        public float AllyParanoiaDuration = 6.5f;
        public float AllyParanoiaCalmNeed = 2.2f;
        public float AllyParanoiaTickInterval = 1.25f;
        public int AllyParanoiaMaxGain = 4;
        public int AllyParanoiaCalmRewardStacks = 3;

        public int FakeSquashCount = 3;
        public int FakeSquashMaxActive = 6;
        public float FakeSquashLifetime = 90.0f;
        public float FakeSquashMinDist = 520f;
        public float FakeSquashMaxDist = 1750f;
        public int FakeSquashHitPenaltyStacks = 3;
        public int FakeSquashDodgeRewardStacks = 2;
        public int FakeSquashMaxDodgeReward = 4;

        public int BigBobMinNanayaStacks = 75;
        public float BigBobSpawnDelay = 4.5f;
        public float BigBobSpawnMinDist = 1350f;
        public float BigBobSpawnMaxDist = 1950f;
        public int BigBobHitPenaltyStacks = 2;

        /// <summary>
        /// Schizophrenia is parked for future Satsujinki implementation and disabled in normal Nanaya/Tohno play
        /// (manual F10 sandbox presets still step cleanly).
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
        public byte FakeSquashDodgeAwarded { get; internal set; }

        // Non-serialized nav path cache rebuilt deterministically on demand during Fake Gank approach.
        readonly List<Vector2> fakeGankWaypoints = new List<Vector2>(24);
        float fakeGankRepathTimer;

        public bool IsActive => ActiveKind != TohnoSchizoKind.None;
        public bool IsFieldQteOpen =>
            ActiveKind == TohnoSchizoKind.PhantomNanaya
            && SubPhase == TohnoSchizoSubPhase.FieldQte;

        public bool HasSnapshotState =>
            ActiveKind != TohnoSchizoKind.None || LastKind != TohnoSchizoKind.None
            || SubPhase != TohnoSchizoSubPhase.None || NextTriggerCooldown > 0f
            || CombatPhantomCooldown > 0f || Elapsed > 0f || Duration > 0f
            || Accumulator != 0f || SecondaryAccum != 0f || StacksDeltaCount != 0
            || TargetUnitId != -1 || AnchorPos != default || AnchorStartPos != default
            || LastCheckedPos != default || FakeGankFacing != default || QteExpectedKey != QteKey.None
            || QteLastJudge != QteJudge.None || QteJudgeSeq != 0
            || CombatPaused || FakeGankBaited || FakeGankInSight || LastCombatActionTick != -10000L
            || BigBobSpawnedThisRound || BigBobDelayRemaining > 0f
            || HasActiveFakeSquashes || HasActiveBigBob || FakeSquashDodgeAwarded != 0;

        public void Reset(bool preserveLastKind = false, Simulation sim = null, Unit caster = null, bool resetRoundFlags = false)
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
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;
            LastCombatActionTick = -10000L;
            HasActiveFakeSquashes = false;
            HasActiveBigBob = false;
            FakeSquashDodgeAwarded = 0;
            if (resetRoundFlags)
            {
                BigBobSpawnedThisRound = false;
                BigBobDelayRemaining = 0f;
            }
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
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active) return true;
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

            if (!sim.IsAuthority) return;
            if (ActiveKind == TohnoSchizoKind.FakeGank
                && (SubPhase == TohnoSchizoSubPhase.Active || SubPhase == TohnoSchizoSubPhase.Telegraph)
                && (FakeGankInSight || Elapsed >= 0.25f))
            {
                TriggerFakeGankBaited(sim, owner, ownerD);
            }
            else if (ActiveKind == TohnoSchizoKind.AllyParanoia && SubPhase == TohnoSchizoSubPhase.Active)
            {
                TryTriggerParanoiaCastSurge(sim, owner, ownerD);
            }
        }

        internal void OnOwnerItemUsed(Simulation sim, Unit owner, ItemId itemId, TohnoShikiD ownerD)
        {
            if (sim == null || owner == null || itemId == ItemId.None) return;
            if (!sim.IsAuthority) return;
            if (ActiveKind == TohnoSchizoKind.FakeGank
                && (SubPhase == TohnoSchizoSubPhase.Active || SubPhase == TohnoSchizoSubPhase.Telegraph)
                && (FakeGankInSight || Elapsed >= 0.25f))
            {
                TriggerFakeGankBaited(sim, owner, ownerD);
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
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active)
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
                    {
                        ownerD.ModifyNanayaStacks(caster, -PhantomRewardStacks);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, AnchorPos);
                    }
                    return true;
                }

                // Wrong Q/W/E/D/F/R/T key pressed during ambush -> Nanaya punishes immediately!
                ResolvePhantomFail(sim, caster, ownerD, QteJudge.WrongKey);
                return true;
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
                StepInvisibleBigBob(sim, caster, ownerD, dt, nanayaStacks);

            if (nanayaStacks < MinNanayaStacks)
            {
                // Let brief aftermath finish visually, otherwise end cleanly once stacks drop below threshold.
                if (ActiveKind != TohnoSchizoKind.None && SubPhase != TohnoSchizoSubPhase.Aftermath)
                    EndActiveVision(sim, caster, ownerD, shortCooldown: false);
                else if (ActiveKind != TohnoSchizoKind.None)
                    StepAftermath(sim, caster, ownerD, dt);
                return;
            }

            bool inCombat = IsInCombat(sim, caster);
            bool damagedNow = WasDamagedRecently(sim, caster);

            if (ActiveKind != TohnoSchizoKind.None)
            {
                StepActiveVision(sim, caster, ownerD, dt, inCombat, damagedNow);
                return;
            }

            if (!AutoTriggersEnabled)
                return;

            // Scheduler (authority decides triggers; timers still tick deterministically).
            if (NextTriggerCooldown <= 0f && sim.IsAuthority)
                NextTriggerCooldown = RollRange(sim, caster, 703, 3.5f, 6.0f); // Quick first onset after crossing 50 stacks.
            if (CombatPhantomCooldown <= 0f && sim.IsAuthority)
                CombatPhantomCooldown = RollRange(sim, caster, 704, CombatPhantomCooldownMin, CombatPhantomCooldownMax);

            if (inCombat)
            {
                // Combat pauses all visions EXCEPT occasional Phantom Nanaya ambush!
                if (!caster.IsComboProtected && !caster.IsComboAnchored)
                {
                    CombatPhantomCooldown = Math.Max(0f, CombatPhantomCooldown - dt);
                    if (CombatPhantomCooldown <= 0f && sim.IsAuthority)
                    {
                        if (!TryStartVision(sim, caster, ownerD, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true))
                            CombatPhantomCooldown = RollRange(sim, caster, 705, 8.0f, 12.0f);
                        else
                            CombatPhantomCooldown = RollRange(sim, caster, 706, CombatPhantomCooldownMin, CombatPhantomCooldownMax);
                    }
                }
                return;
            }

            NextTriggerCooldown = Math.Max(0f, NextTriggerCooldown - dt);
            if (NextTriggerCooldown <= 0f && sim.IsAuthority)
            {
                if (!TryPickAndStartRandomVision(sim, caster, ownerD))
                    NextTriggerCooldown = RollRange(sim, caster, 707, 3.5f, 5.5f);
            }
        }

        void StepActiveVision(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt, bool inCombat, bool damagedNow)
        {
            if (SubPhase == TohnoSchizoSubPhase.Aftermath)
            {
                StepAftermath(sim, caster, ownerD, dt);
                return;
            }

            switch (ActiveKind)
            {
                case TohnoSchizoKind.Chairs:
                    StepChairs(sim, caster, ownerD, dt, inCombat);
                    break;
                case TohnoSchizoKind.PhantomNanaya:
                    StepPhantomNanaya(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.Heartbeat:
                    if (inCombat || damagedNow)
                    {
                        EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                        return;
                    }
                    StepHeartbeat(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.FakeGank:
                    if (damagedNow || caster.IsStunned || caster.IsComboProtected || caster.IsComboAnchored)
                    {
                        EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                        return;
                    }
                    StepFakeGank(sim, caster, ownerD, dt);
                    break;
                case TohnoSchizoKind.AllyParanoia:
                    if (inCombat || damagedNow)
                    {
                        EndActiveVision(sim, caster, ownerD, shortCooldown: true);
                        return;
                    }
                    StepAllyParanoia(sim, caster, ownerD, dt);
                    break;
            }
        }

        void StepAftermath(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            Elapsed += dt;
            if (Elapsed >= Duration)
                EndActiveVision(sim, caster, ownerD);
        }

        void StepChairs(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt, bool inCombat)
        {
            CombatPaused = inCombat;
            if (inCombat)
            {
                SecondaryAccum = Math.Max(0f, SecondaryAccum - dt * 3.0f);
                return;
            }

            Elapsed += dt;
            bool nearChair = IsNearAnyLiveProp(sim, caster.Position, ChairProximityRadius);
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
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoPulse, caster.Position);
                        ownerD.CheckAutoEvolution(sim, caster);
                    }
                    if (StacksDeltaCount >= ChairMaxStacks)
                    {
                        EndActiveVision(sim, caster, ownerD);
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

        static bool IsNearAnyLiveProp(Simulation sim, Vector2 pos, float radius)
        {
            if (sim == null) return false;
            float rSq = radius * radius;
            if (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                var enumerator = sim.Nav.QueryPropsInRadius(pos, radius);
                while (enumerator.MoveNext())
                {
                    int id = enumerator.Current;
                    if ((uint)id >= (uint)props.Length) continue;
                    var dp = sim.FindDynamicProp(id);
                    if (dp != null)
                    {
                        if (dp.State == DynamicPropState.Broken || dp.State == DynamicPropState.InFlight)
                            continue;
                        if (Vector2.DistanceSquared(pos, dp.Position) <= (radius + dp.Radius) * (radius + dp.Radius))
                            return true;
                        continue;
                    }
                    var p = props[id];
                    if (MapPropDef.IsProceduralClutterKind(p.Kind) && !sim.HasInteractivePropBatter())
                        continue;
                    float reach = radius + p.SpatialExtent;
                    if (Vector2.DistanceSquared(pos, p.Position) <= reach * reach)
                        return true;
                }
            }
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (!dp.IsTemporary || dp.State == DynamicPropState.Broken || dp.State == DynamicPropState.InFlight)
                    continue;
                float reach = radius + dp.Radius;
                if (Vector2.DistanceSquared(pos, dp.Position) <= reach * reach)
                    return true;
            }
            // Buildings also transform into giant chairs during the Chairs vision — check proximity to building walls.
            if (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.BuildingCount > 0)
            {
                byte casterZone = sim.Nav.ZoneId(pos.X, pos.Y);
                float cellHalf = sim.Nav.Cell * 0.5f;
                int bCount = sim.Nav.BuildingCount;
                for (int b = 0; b < bCount; b++)
                {
                    var bldg = sim.Nav.GetBuilding(b);
                    if (bldg == null || bldg.Zone != casterZone) continue;
                    if (bldg.AabbDistanceSq(pos) > rSq) continue;
                    if (bldg.DistanceToEdgeSq(pos, cellHalf, out _) <= rSq)
                        return true;
                }
            }
            return false;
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
            bool isolated = !HasOtherHeroWithin(sim, caster, HeartbeatAloneRadius, alliesOnly: false);
            bool calming = standingStill && isolated;

            if (calming)
            {
                Accumulator = Math.Min(1f, Accumulator + dt / Math.Max(0.5f, HeartbeatCalmDuration));
                if (Accumulator >= 1f)
                {
                    if (sim.IsAuthority)
                    {
                        ownerD.ModifyNanayaStacks(caster, -HeartbeatCalmRewardStacks);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    }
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
                        int partial = Math.Max(1, HeartbeatCalmRewardStacks / 2);
                        ownerD.ModifyNanayaStacks(caster, -partial);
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
                    ? Math.Clamp(mimicked.CurrentMoveSpeed * 1.15f, 420f, 540f)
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
                    // Tohno didn't panic-cast a skill -> saw through the hallucination right before impact!
                    FakeGankBaited = false;
                    SubPhase = TohnoSchizoSubPhase.Aftermath;
                    Elapsed = 0f;
                    Duration = 0.48f;
                    if (sim.IsAuthority)
                    {
                        ownerD.ModifyNanayaStacks(caster, -FakeGankCalmRewardStacks);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, AnchorPos);
                    }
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
                    {
                        ownerD.ModifyNanayaStacks(caster, -AllyParanoiaCalmRewardStacks);
                        ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoQteWin, caster.Position);
                    }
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
            if (HasActiveBigBob || BigBobSpawnedThisRound)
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
            var pos = PickInvisibleBigBobSpawn(sim, caster, forceSandbox);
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
            if (ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active)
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

            if (hitOwner)
            {
                if (FakeSquashHitPenaltyStacks > 0)
                {
                    ownerD.ModifyNanayaStacks(caster, FakeSquashHitPenaltyStacks);
                    ownerD.CheckAutoEvolution(sim, caster);
                }
            }
            else if (FakeSquashDodgeRewardStacks > 0 && FakeSquashDodgeAwarded < FakeSquashMaxDodgeReward)
            {
                int reward = Math.Min(FakeSquashDodgeRewardStacks, FakeSquashMaxDodgeReward - FakeSquashDodgeAwarded);
                if (reward > 0)
                {
                    FakeSquashDodgeAwarded = (byte)Math.Min(255, FakeSquashDodgeAwarded + reward);
                    ownerD.ModifyNanayaStacks(caster, -reward);
                }
            }
        }

        bool TryPickAndStartRandomVision(Simulation sim, Unit caster, TohnoShikiD ownerD)
        {
            Span<TohnoSchizoKind> candidates = stackalloc TohnoSchizoKind[7];
            int count = 0;

            bool hasProps = (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.PropCount > 0);
            if (hasProps) candidates[count++] = TohnoSchizoKind.Chairs;

            bool allyNearby = HasOtherHeroWithin(sim, caster, PhantomAloneRadius, alliesOnly: true);
            if (!allyNearby) candidates[count++] = TohnoSchizoKind.PhantomNanaya;

            candidates[count++] = TohnoSchizoKind.Heartbeat;
            candidates[count++] = TohnoSchizoKind.FakeGank;

            if (FindNearestAllyHero(sim, caster, AllyParanoiaTriggerRadius) != null)
                candidates[count++] = TohnoSchizoKind.AllyParanoia;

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
            return TryStartVision(sim, caster, ownerD, candidates[pick], ignoreAloneCheck: false);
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
                int spawned = SpawnFakeSquashesInFog(sim, caster, forceSandbox);
                if (spawned <= 0) return false;
                LastKind = TohnoSchizoKind.FakeSquashes;
                HasActiveFakeSquashes = true;
                FakeSquashDodgeAwarded = 0;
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
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;

            switch (kind)
            {
                case TohnoSchizoKind.Chairs:
                    if (!forceSandbox && (sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.PropCount == 0))
                        return false;
                    ActiveKind = TohnoSchizoKind.Chairs;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = ChairMaxDuration;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, caster.Position);
                    return true;

                case TohnoSchizoKind.PhantomNanaya:
                    if (!ignoreAloneCheck && !forceSandbox && HasOtherHeroWithin(sim, caster, PhantomAloneRadius, alliesOnly: true))
                        return false;
                    ActiveKind = TohnoSchizoKind.PhantomNanaya;
                    SubPhase = TohnoSchizoSubPhase.Telegraph;
                    Duration = PhantomTelegraphDuration;
                    AnchorStartPos = PickFlankAnchor(sim, caster, 920f, 1080f);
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
                    var enemy = PickFakeGankMimic(sim, caster);
                    TargetUnitId = enemy != null ? enemy.Id : -1;
                    var spawn = PickFakeGankSpawn(sim, caster, FakeGankSpawnMin, FakeGankSpawnMax, fakeGankWaypoints);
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
                    var ally = FindNearestAllyHero(sim, caster, forceSandbox ? 5000f : AllyParanoiaTriggerRadius);
                    if (ally == null && forceSandbox)
                        ally = FindNearestAnyOtherHero(sim, caster, 5000f);
                    if (ally == null) return false;
                    ActiveKind = TohnoSchizoKind.AllyParanoia;
                    SubPhase = TohnoSchizoSubPhase.Active;
                    Duration = AllyParanoiaDuration;
                    TargetUnitId = ally.Id;
                    AnchorPos = ally.Position;
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueSchizoStart, ally.Position);
                    return true;
                }
            }

            return false;
        }

        int SpawnFakeSquashesInFog(Simulation sim, Unit caster, bool forceSandbox)
        {
            int existing = sim.CountActiveHallucinationSquashes(caster.Id, regularOnly: true);
            int room = forceSandbox ? Math.Clamp(FakeSquashCount, 1, 6) : Math.Max(0, FakeSquashMaxActive - existing);
            int targetCount = Math.Min(Math.Clamp(FakeSquashCount, 1, 6), room);
            if (targetCount <= 0) return 0;

            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte casterZone = hasNav ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneOutside;
            float visionR = Math.Max(450f, sim.GetUnitVision(caster).MaxRadius);
            float minHeroDist = Math.Max(FakeSquashMinDist, ItemCatalog.SquashDetectionRadius + 130f);
            float minHeroDistSq = minHeroDist * minHeroDist;
            const float MinSep = 420f;
            float minSepSq = MinSep * MinSep;

            Span<Vector2> placed = stackalloc Vector2[8];
            int placedCount = 0;
            var fwd = Simulation.SafeForward(caster);
            float fwdAngle = MathF.Atan2(fwd.Y, fwd.X);

            for (int idx = 0; idx < targetCount; idx++)
            {
                float sectorAngle = idx == 0
                    ? fwdAngle
                    : fwdAngle + (idx / (float)targetCount) * (MathF.PI * 2f);

                for (int attempt = 0; attempt < 24; attempt++)
                {
                    bool nearCornerPass = attempt < 12;
                    float jitterRoll = sim.Roll(caster, 730 + idx * 53 + attempt * 2);
                    float distRoll = sim.Roll(caster, 731 + idx * 53 + attempt * 2);

                    float angle = nearCornerPass
                        ? fwdAngle + (jitterRoll * 2f - 1f) * 1.85f + attempt * 0.42f
                        : sectorAngle + (jitterRoll * 2f - 1f) * 0.95f + (attempt - 12) * 0.52f;

                    float dMin, dMax;
                    if (hasNav)
                    {
                        if (nearCornerPass)
                        {
                            // Priority 1: nearby building-occluded Fog-of-War corners along Tohno's path.
                            dMin = minHeroDist;
                            dMax = Math.Max(visionR + 320f, 1550f);
                        }
                        else
                        {
                            // Priority 2: just past Tohno's current vision edge in Fog of War.
                            dMin = Math.Max(visionR + 120f, 1180f);
                            dMax = Math.Max(dMin + 650f, FakeSquashMaxDist);
                        }
                    }
                    else
                    {
                        dMin = Math.Max(visionR + 140f, minHeroDist);
                        dMax = Math.Max(dMin + 450f, FakeSquashMaxDist);
                    }

                    float dist = dMin + distRoll * Math.Max(1f, dMax - dMin);
                    var raw = caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
                    Vector2 cand;
                    if (hasNav)
                    {
                        if (!sim.Nav.IsWalkablePoint(raw.X, raw.Y)) continue;
                        if (casterZone != MapNavGrid.ZoneOutside && sim.Nav.ZoneId(raw.X, raw.Y) != casterZone) continue;
                        // Strictly inside Fog of War so squashes NEVER pop into view in front of Tohno!
                        if (sim.HasSightFor(caster, raw)) continue;
                        cand = raw;
                    }
                    else
                    {
                        cand = sim.ClampBlink(caster.Position, raw);
                    }

                    if (Vector2.DistanceSquared(caster.Position, cand) < minHeroDistSq)
                        continue;

                    bool crowded = false;
                    for (int p = 0; p < placedCount; p++)
                    {
                        if (Vector2.DistanceSquared(placed[p], cand) < minSepSq)
                        {
                            crowded = true;
                            break;
                        }
                    }
                    if (!crowded)
                    {
                        for (int u = 0; u < sim.Units.Count; u++)
                        {
                            var unit = sim.Units[u];
                            if (!unit.IsAlive || unit.Loadout != Loadouts.Squash) continue;
                            if (Vector2.DistanceSquared(unit.Position, cand) < minSepSq)
                            {
                                crowded = true;
                                break;
                            }
                        }
                    }
                    if (crowded) continue;

                    placed[placedCount++] = cand;
                    break;
                }
            }

            for (int i = 0; i < placedCount; i++)
                sim.SpawnHallucinationSquash(caster, placed[i], FakeSquashLifetime);

            return placedCount;
        }

        Vector2 PickInvisibleBigBobSpawn(Simulation sim, Unit caster, bool forceSandbox)
        {
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte casterZone = hasNav ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneOutside;
            var fwd = Simulation.SafeForward(caster);
            float backAngle = MathF.Atan2(-fwd.Y, -fwd.X);

            float p1Min = forceSandbox ? 850f : BigBobSpawnMinDist;
            float p1Max = forceSandbox ? 1280f : Math.Max(BigBobSpawnMinDist + 200f, BigBobSpawnMaxDist);

            for (int pass = 0; pass < 3; pass++)
            {
                bool requireFog = hasNav && pass < 2;
                float dMin = pass == 0 ? p1Min : (pass == 1 ? 750f : 520f);
                float dMax = pass == 0 ? p1Max : (pass == 1 ? 1350f : 980f);

                for (int attempt = 0; attempt < 16; attempt++)
                {
                    float aRoll = sim.Roll(caster, 770 + pass * 41 + attempt * 2);
                    float dRoll = sim.Roll(caster, 771 + pass * 41 + attempt * 2);
                    float angle = attempt < 8
                        ? backAngle + (aRoll * 2f - 1f) * 1.45f
                        : backAngle + (aRoll * 2f - 1f) * MathF.PI;
                    float dist = dMin + dRoll * Math.Max(1f, dMax - dMin);
                    var raw = caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;

                    if (hasNav)
                    {
                        if (!sim.Nav.IsWalkablePoint(raw.X, raw.Y)) continue;
                        if (casterZone != MapNavGrid.ZoneOutside && sim.Nav.ZoneId(raw.X, raw.Y) != casterZone) continue;
                        if (requireFog && sim.HasSightFor(caster, raw)) continue;
                        return raw;
                    }
                    return sim.ClampBlink(caster.Position, raw);
                }
            }

            return TohnoShikiD.SettleLanding(sim, caster.Position - fwd * (forceSandbox ? 750f : 1100f), caster.Position);
        }

        static bool HasOtherHeroWithin(Simulation sim, Unit caster, float radius, bool alliesOnly)
        {
            float rSq = radius * radius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                if (alliesOnly && u.Team != caster.Team) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) <= rSq)
                    return true;
            }
            return false;
        }

        static Unit FindNearestAllyHero(Simulation sim, Unit caster, float radius)
        {
            float bestSq = radius * radius;
            Unit best = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Team != caster.Team || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        static Unit FindNearestAnyOtherHero(Simulation sim, Unit caster, float radius)
        {
            float bestSq = radius * radius;
            Unit best = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        static Unit PickFakeGankMimic(Simulation sim, Unit caster)
        {
            // Strongly prefer an alive enemy hero currently missing in Fog of War so Tohno doesn't see duplicates on screen!
            int hiddenCount = 0;
            int totalCount = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.Team == caster.Team || u.Kind != UnitKind.Hero) continue;
                totalCount++;
                if (!sim.IsVisibleTo(u, caster))
                    hiddenCount++;
            }
            if (totalCount == 0) return null;
            bool preferHidden = hiddenCount > 0;
            int poolCount = preferHidden ? hiddenCount : totalCount;
            int targetIdx = Math.Clamp((int)(sim.Roll(caster, 722) * poolCount), 0, poolCount - 1);
            int seen = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.Team == caster.Team || u.Kind != UnitKind.Hero) continue;
                if (preferHidden && sim.IsVisibleTo(u, caster)) continue;
                if (seen == targetIdx) return u;
                seen++;
            }
            return null;
        }

        static Vector2 PickFlankAnchor(Simulation sim, Unit caster, float minDist, float maxDist)
        {
            // Spawn out in the fog of war on a lateral / 3-quarter diagonal (east/west ±28 deg)
            // so Nanaya dives in from high air over buildings/streets with clear silhouette separation.
            var fwd = Simulation.SafeForward(caster);
            float dist = minDist + sim.Roll(caster, 723) * Math.Max(1f, maxDist - minDist);
            float horizSide = MathF.Abs(fwd.X) > 0.25f
                ? (fwd.X >= 0f ? 1f : -1f)
                : (sim.Roll(caster, 724) < 0.5f ? -1f : 1f);
            float tilt = (sim.Roll(caster, 725) * 2f - 1f) * 0.48f; // ±27.5 deg around horizontal broadside
            float angle = (horizSide >= 0f ? 0f : MathF.PI) + tilt;
            return caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
        }

        static Vector2 PickFakeGankSpawn(Simulation sim, Unit caster, float minDist, float maxDist, List<Vector2> outWaypoints)
        {
            outWaypoints?.Clear();
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            var fwd = Simulation.SafeForward(caster);
            float fwdAngle = MathF.Atan2(fwd.Y, fwd.X);
            float sideSign = sim.Roll(caster, 726) < 0.5f ? 1f : -1f;

            if (hasNav)
            {
                byte casterZone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
                float sightR = Math.Max(550f, sim.GetUnitVision(caster).MaxRadius);
                var tmpPath = new List<Vector2>(24);
                Vector2 bestFallback = default;
                bool hasFallback = false;

                // Pass 0: genuine Fog-of-War corner/edge ambush with a short walkable A* path so the fake enemy rounds a corner into view!
                // Pass 1: walkable edge-of-vision ambush fallback on wide open plazas.
                for (int pass = 0; pass < 2; pass++)
                {
                    bool requireFog = pass == 0;
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        float offset = sideSign * (0.45f + (attempt % 8) * 0.36f) + (attempt >= 8 ? MathF.PI : 0f);
                        float a = fwdAngle + offset;
                        float dist = requireFog
                            ? (attempt < 8 ? Math.Clamp(minDist + (attempt % 4) * 110f, 700f, sightR + 220f) : sightR + 90f + (attempt % 4) * 75f)
                            : (minDist + sim.Roll(caster, 727 + attempt) * Math.Max(1f, maxDist - minDist));
                        var cand = caster.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dist;
                        if (!sim.Nav.IsWalkablePoint(cand.X, cand.Y)) continue;
                        if (sim.Nav.ZoneId(cand.X, cand.Y) != casterZone) continue;
                        bool inFog = !sim.HasSightFor(caster, cand);
                        if (requireFog && !inFog) continue;

                        if (!sim.TryFindNavPath(cand, caster.Position, tmpPath, out var firstWp))
                            continue;
                        tmpPath.Insert(0, firstWp);
                        float pathLen = ComputePathLength(cand, tmpPath, caster.Position);
                        if (pathLen > 1650f) continue;

                        if (outWaypoints != null)
                        {
                            outWaypoints.Clear();
                            outWaypoints.AddRange(tmpPath);
                        }
                        return cand;
                    }
                }

                if (hasFallback) return bestFallback;
            }

            float baseAngle = fwdAngle + sideSign * (0.65f + sim.Roll(caster, 728) * 1.15f);
            float openDist = minDist + sim.Roll(caster, 727) * Math.Max(1f, maxDist - minDist);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float a = baseAngle + attempt * (MathF.PI / 3f);
                var cand = caster.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * openDist;
                if (hasNav)
                {
                    if (sim.Nav.IsWalkablePoint(cand.X, cand.Y))
                        return cand;
                }
                else
                {
                    return sim.ClampBlink(caster.Position, cand);
                }
            }
            var fallback = caster.Position + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * minDist;
            return TohnoShikiD.SettleLanding(sim, fallback, caster.Position);
        }

        static float ComputePathLength(Vector2 start, List<Vector2> waypoints, Vector2 fallbackGoal)
        {
            float sum = 0f;
            var cur = start;
            if (waypoints != null && waypoints.Count > 0)
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    sum += Vector2.Distance(cur, waypoints[i]);
                    cur = waypoints[i];
                }
            }
            sum += Vector2.Distance(cur, fallbackGoal);
            return sum;
        }

        internal bool TryBuildIllusionState(Unit caster, TohnoShikiD ownerD, out LocalIllusionState state)
        {
            if (caster == null || !caster.IsAlive || ownerD == null || ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active)
            {
                state = default;
                return false;
            }
            if (ActiveKind == TohnoSchizoKind.None)
            {
                state = default;
                return false;
            }

            bool chairs = ActiveKind == TohnoSchizoKind.Chairs;
            float chairStrain = chairs ? Math.Clamp(SecondaryAccum, 0f, 1f) : 0f;

            bool heartbeat = ActiveKind == TohnoSchizoKind.Heartbeat && SubPhase == TohnoSchizoSubPhase.Active;
            float muffle = heartbeat ? Math.Clamp(SecondaryAccum, 0f, 1f) : 0f;
            float beatIntensity = heartbeat ? Math.Clamp(1f - Accumulator, 0f, 1f) : 0f;
            bool heartbeatCalming = heartbeat && Accumulator > 0.04f;

            bool fakeGankVisible = ActiveKind == TohnoSchizoKind.FakeGank
                && (SubPhase == TohnoSchizoSubPhase.Active || SubPhase == TohnoSchizoSubPhase.Telegraph)
                && FakeGankInSight;
            float fakeGankAlpha = fakeGankVisible ? 1f : 0f;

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
            else if (chairs && chairStrain > 0.05f)
            {
                deathLines = chairStrain * 0.52f;
            }
            else if (ActiveKind == TohnoSchizoKind.FakeGank && SubPhase == TohnoSchizoSubPhase.Aftermath && FakeGankBaited)
            {
                float fade = Duration > 1e-4f ? Math.Clamp(1f - Elapsed / Duration, 0f, 1f) : 0f;
                deathLines = 0.85f * fade;
            }

            bool fieldQte = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && (SubPhase == TohnoSchizoSubPhase.FieldQte || SubPhase == TohnoSchizoSubPhase.Aftermath);
            bool blocksSkillKeys = ActiveKind == TohnoSchizoKind.PhantomNanaya
                && SubPhase == TohnoSchizoSubPhase.FieldQte;
            float qteProg = SubPhase == TohnoSchizoSubPhase.FieldQte && Duration > 1e-4f
                ? Math.Clamp(Elapsed / Duration, 0f, 1f)
                : 1f;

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
                hintProgress01: hintProg);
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
            byte extraFlags = (byte)((BigBobSpawnedThisRound ? 1 : 0)
                | (HasActiveFakeSquashes ? 2 : 0)
                | (HasActiveBigBob ? 4 : 0)
                | (FakeGankInSight ? 8 : 0));
            w.Write(extraFlags);
            w.Write(BigBobDelayRemaining);
            w.Write(FakeSquashDodgeAwarded);
        }

        internal void Read(BinaryReader r)
        {
            if (!r.ReadBoolean())
            {
                Reset(resetRoundFlags: true);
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
            byte extraFlags = r.ReadByte();
            float bigBobDelay = r.ReadSingle();
            byte dodgeAwarded = r.ReadByte();

            if (activeRaw > (byte)TohnoSchizoKind.FakeSquashes
                || lastRaw > (byte)TohnoSchizoKind.FakeSquashes
                || subRaw > (byte)TohnoSchizoSubPhase.Aftermath
                || !float.IsFinite(nextCd) || nextCd < 0f || nextCd > 300f
                || !float.IsFinite(combatCd) || combatCd < 0f || combatCd > 300f
                || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 300f
                || !float.IsFinite(duration) || duration < 0f || duration > 300f
                || !float.IsFinite(accum) || accum < -10f || accum > 300f
                || !float.IsFinite(secAccum) || secAccum < -10f || secAccum > 300f
                || stacksDelta < -50 || stacksDelta > 100
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(lx) || !float.IsFinite(ly)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || key1Raw > (byte)QteKey.D
                || judgeRaw > (byte)QteJudge.WrongKey
                || judgeSeq < 0
                || !float.IsFinite(bigBobDelay) || bigBobDelay < 0f || bigBobDelay > 300f)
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
            BigBobDelayRemaining = bigBobDelay;
            FakeSquashDodgeAwarded = dodgeAwarded;
            fakeGankWaypoints.Clear();
            fakeGankRepathTimer = 0f;
        }
    }
}
