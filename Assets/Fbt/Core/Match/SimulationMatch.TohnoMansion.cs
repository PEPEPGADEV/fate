using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        bool forceNextTohnoMansionEvent;

        internal bool IsStartingForcedTohnoMansionEvent => forceNextTohnoMansionEvent;

        static readonly QteKey[] MansionQteKeys =
        {
            QteKey.Q, QteKey.W, QteKey.E, QteKey.D, QteKey.F, QteKey.R, QteKey.T,
        };

        /// <summary>
        /// Unified hero-agnostic local hallucination lookup: checks the unit's own
        /// <see cref="ILocalIllusionAbility"/> first, then falls back to Round 10 Mansion Event
        /// contagious hallucinations (PhantomNanaya QTE / FakeGank strictly on Tohno's allies).
        /// </summary>
        public bool TryGetLocalIllusionState(Unit unit, out LocalIllusionState state)
        {
            state = default;
            if (unit == null || !unit.IsAlive) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (unit.abilities[i] is ILocalIllusionAbility ill
                    && ill.TryGetLocalIllusionState(unit, out var ownState)
                    && (ownState.Active || ownState.SchizoRouteAmbient || ownState.SnapAtmosphere || MathF.Abs(ownState.CameraOrbitYawDegrees) > 1f))
                {
                    state = ownState;
                    return true;
                }
            }
            return Rounds.TohnoMansionEvent.TryGetLocalIllusionState(unit, out state);
        }

        internal bool TryEnterTohnoMansionRound()
        {
            bool forced = forceNextTohnoMansionEvent;
            bool rolled = ShouldTriggerTohnoMansionRound(out int trigId, out float chancePct, out float rollPct);
            if (!forced && !rolled)
                return false;
            if (forced && trigId < 0)
                trigId = FindFallbackMansionTriggerUnitId();
            BeginTohnoMansionEvent(trigId, chancePct, rollPct);
            return true;
        }

        int FindFallbackMansionTriggerUnitId()
        {
            int anyVoidCarrier = -1;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a] is IVoidTrialAbility vt)
                    {
                        if (vt.TryGetRound10MansionEventChance(this, u, out _))
                            return u.Id;
                        if (anyVoidCarrier < 0) anyVoidCarrier = u.Id;
                    }
                }
            }
            return anyVoidCarrier;
        }

        /// <summary>
        /// Evaluates whether the Round 10 Tohno Mansion Event triggers at the start of Round 10.
        /// Always returns true whenever at least one round hero is on the 3rd (Schizophrenic) route;
        /// the accumulated percentage determines the Satsujinki transformation roll after the Mansion battle.
        /// </summary>
        internal bool ShouldTriggerTohnoMansionRound(out int triggerUnitId, out float chancePct, out float rollPct)
        {
            triggerUnitId = -1;
            chancePct = 0f;
            rollPct = 0f;
            if (Rounds.RoundNumber != TohnoMansionEventState.EventRound)
                return false;

            Unit bestUnit = null;
            float bestChance = -1f;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a] is IVoidTrialAbility vt
                        && vt.TryGetRound10MansionEventChance(this, u, out float ch)
                        && (bestUnit == null || ch > bestChance))
                    {
                        bestChance = ch;
                        bestUnit = u;
                    }
                }
            }

            if (bestUnit == null)
                return false;

            triggerUnitId = bestUnit.Id;
            chancePct = Math.Clamp(bestChance, 0f, 100f);
            rollPct = 0f;
            return true;
        }

        /// <summary>
        /// Launches the Round 10 Tohno Mansion Event directly (for F10 sandbox &amp; tests).
        /// </summary>
        public void StartTohnoMansionEventRound(bool showBriefing = true)
        {
            if (!IsAuthority) return;
            carryingVoidTrialAcrossRound = false;
            if (!Rounds.Enabled)
            {
                PlaceHeroesInTohnoMansionEvent(FindFallbackMansionTriggerUnitId(), 0x51A7F319u);
                return;
            }

            projectiles.Clear();
            ClearPendingClashOutcomes();
            if (Rounds.Duel.IsActive)
            {
                RestoreDuelZoneOverrides();
                StripDuelItems();
                Rounds.Duel.EndActive(-1, recordResult: false);
                ClearAllMasterDuelState();
            }
            if (Rounds.PepsimanRace.IsActive)
                CleanupPepsimanRace(keepLastResult: false);
            if (Rounds.AngraMainyu.Active)
                CleanupAngraMainyuEvent();
            if (Rounds.TohnoMansionEvent.Active)
            {
                RestoreMansionZoneOverrides();
                Rounds.TohnoMansionEvent.EndActive();
                SyncTimeScales();
            }
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.EventBriefing.ClearActive();
            Rounds.MatchWinner = -1;

            // Prepare the fallback trigger hero before StartRound() bumps RoundNumber to 10 & runs OnRoundReset,
            // so launching Round 10 Mansion from F10 without pre-setting 50/50 never triggers Round-6 Pure Nanaya auto-evolution.
            int preTrigId = FindFallbackMansionTriggerUnitId();
            if (preTrigId >= 0 && GetUnit(preTrigId) is Unit preTrig)
            {
                for (int a = 0; a < preTrig.abilities.Count; a++)
                    if (preTrig.abilities[a] is IVoidTrialAbility vt)
                        vt.PrepareForForcedMansionEvent(this, preTrig);
            }

            Rounds.RoundNumber = TohnoMansionEventState.EventRound - 1;
            suppressNextEventBriefing = !showBriefing;
            forceNextTohnoMansionEvent = true;
            try
            {
                StartRound();
            }
            finally
            {
                suppressNextEventBriefing = false;
                forceNextTohnoMansionEvent = false;
            }
        }

        internal bool HasMansionFullVision(Unit unit)
        {
            if (unit == null || unit.Kind != UnitKind.Hero) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IVoidTrialAbility vt && vt.HasMansionFullVision(unit))
                    return true;
            return false;
        }

        bool HasOtherMansionHeroes(TohnoMansionEventState ev)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && u.Id != ev.TriggerUnitId)
                    return true;
            }
            return false;
        }

        int CountAliveMansionHeroes()
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && (u.IsAlive || u.RoundRevivePending))
                    count++;
            }
            return count;
        }

        Unit FindSoleAliveMansionHero()
        {
            Unit sole = null;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || (!u.IsAlive && !u.RoundRevivePending)) continue;
                if (sole != null) return null;
                sole = u;
            }
            return sole;
        }

        /// <summary>Sandbox/test helper: grants the Tohno Mansion victory trophy (<see cref="ItemId.Nanatsuyoru"/>).</summary>
        public bool GiveNanatsuyoruForTesting(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            return TryAddItem(hero, ItemId.Nanatsuyoru, preferMain: true, out _, allowStash: true);
        }

        internal bool IsMansionTriggerVictoryPending()
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!Rounds.Enabled || !Rounds.Active || !ev.Active || ev.FinaleActive) return false;
            return HasOtherMansionHeroes(ev) && CountAliveMansionHeroes() <= 1;
        }

        /// <summary>Sandbox F10 helper: advances the active Round 10 Mansion Event phase (Briefing -&gt; Buy -&gt; Fire -&gt; Finale finish).</summary>
        public bool SkipTohnoMansionTimer()
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return false;
            if (Rounds.EventBriefing.IsActive)
            {
                Rounds.EventBriefing.ClearActive();
                return true;
            }
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active) return false;
            if (ev.FinaleActive)
            {
                ev.FinaleElapsed = ev.FinaleDuration;
                EndRound(-1, ev.FinaleEndReason);
                return true;
            }
            if (Rounds.BuyTimeRemaining > 0f)
            {
                Rounds.BuyTimeRemaining = 0f;
                return true;
            }
            if (!ev.FireActive)
            {
                Rounds.Remaining = 0f;
                StartMansionFire();
                return true;
            }
            return false;
        }

        void BeginTohnoMansionEvent(int triggerUnitId, float chancePct, float rollPct)
        {
            var trigUnit = triggerUnitId >= 0 ? GetUnit(triggerUnitId) : null;
            int trigTeam = trigUnit != null ? trigUnit.Team : -1;
            uint seed = (uint)(Tick * 2654435761L) ^ (uint)((Rounds.RoundNumber + 17) * 374761393) ^ (uint)((Rounds.FreshMatchSeq + 1) * 668265263);
            if (seed == 0u) seed = 0x51A7F319u;

            var ev = Rounds.TohnoMansionEvent;
            bool prevHasCap = ev.Active ? ev.SavedHasCaptureZone : Rounds.HasCaptureZone;
            float prevActDur = ev.Active ? ev.SavedZoneActivationDuration : Rounds.ZoneActivationDuration;
            Vector2 prevCenter = ev.Active ? ev.SavedZoneCenter : Rounds.ZoneCenter;
            ev.Begin(triggerUnitId, trigTeam, chancePct, rollPct, seed);
            ev.SavedHasCaptureZone = prevHasCap;
            ev.SavedZoneActivationDuration = prevActDur;
            ev.SavedZoneCenter = prevCenter;

            // Round 10 rules: no capture zone; 1 minute of night-fog hunting, then burning mansion with shrinking safe circle.
            Rounds.HasCaptureZone = false;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.ZoneColumn = -1;
            Rounds.ZoneRow = -1;
            Rounds.Remaining = TohnoMansionEventState.Phase1Duration;
            Rounds.BuyTimeRemaining = MathF.Max(Rounds.BuyTimeRemaining, TohnoMansionEventState.MansionBuyTimeDuration);

            // Safe circle always converges on the Grand Entrance Foyer (Room 0, central carpet medallion).
            Vector2 safeWorld = MapNavGrid.MansionCenter + TohnoMansionEventState.SafeZoneLocalPos;
            bool hasMansionNav = Nav != null && Nav.IsLoaded && Nav.MansionSubGrid != null;
            if (hasMansionNav)
                safeWorld = Nav.NearestFree(safeWorld, MapNavGrid.ZoneMansion);
            ev.SafeZoneRoomId = TohnoMansionEventState.SafeZoneDefaultRoomId;
            ev.SafeZoneCenter = safeWorld;
            ev.SafeZoneRadius = TohnoMansionEventState.FireStartRadius;

            // Place trigger Tohno at the main entrance and scatter all other heroes across rooms with >= 3000 u ally separation.
            var spawnedPositions = PlaceHeroesInTohnoMansionEvent(triggerUnitId, ev.RngState ^ 0xA511E9B3u);
            ev.NextRand(); // advance RNG past spawn salt

            // Place 3 light/mirror beacons in 3 distinct interior rooms well-separated from each other.
            PlaceMansionBeacons(ev, spawnedPositions, hasMansionNav);

            // Track alive hero mask for distant ally death knell cues & initialize illusion victim slots.
            ulong aliveMask = 0ul;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if ((uint)u.Id < 64u) aliveMask |= 1ul << u.Id;
            }
            ev.AliveHeroMask = aliveMask;
            InitMansionIllusionSlots(ev);
            InitMansionHeartbeatPingSlots(ev);

            // Notify heroes (e.g. Tohno permanently locks Mystic Eyes ON with -6 u/s decay), strip round-start haste,
            // and grant the permanent +100 MS event aura for the whole Tohno Mansion round.
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero) continue;
                u.modifiers.RemoveAll(m => m is RoundStartHasteModifier);
                EnsureMansionEventHeroModifier(u);
                if (!u.IsAlive) continue;
                bool isTrig = u.Id == triggerUnitId;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IVoidTrialAbility vt)
                        vt.OnMansionEventStarted(this, u, isTrig);
            }

            // Initialize door open states immediately so doors near spawns behave deterministically from tick 0.
            StepMansionDoors(ev, 0f, emitCues: false);

            if (!suppressNextEventBriefing)
                BeginEventBriefing(RoundEventId.Round10TohnoMansion);
        }

        List<Vector2> PlaceHeroesInTohnoMansionEvent(int triggerUnitId, uint rngSeed)
        {
            var placedAll = new List<Vector2>(10);
            bool hasMansionNav = Nav != null && Nav.IsLoaded && Nav.MansionSubGrid != null;

            uint rng = rngSeed == 0u ? 0x6C8E9CF5u : rngSeed;
            float NextF()
            {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                return (rng & 0x00FFFFFFu) / 16777216f;
            }

            // 1. Trigger Tohno spawns right at the Grand Entrance facing north into the foyer.
            Unit trigHero = triggerUnitId >= 0 ? GetUnit(triggerUnitId) : null;
            if (trigHero != null && trigHero.Kind == UnitKind.Hero && trigHero.IsAlive)
            {
                Vector2 entrancePos = MapNavGrid.MansionCenter + TohnoMansionEventState.EntranceSpawnLocal;
                if (hasMansionNav)
                    entrancePos = Nav.NearestFree(entrancePos, MapNavGrid.ZoneMansion);
                MasterCore.SnapUnit(this, trigHero, entrancePos);
                Face(trigHero, new Vector2(0f, 1f), instant: true);
                placedAll.Add(entrancePos);
            }

            // 2. Collect all remaining alive heroes & shuffle candidate room anchors.
            var remaining = new List<Unit>(10);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive || u == trigHero) continue;
                remaining.Add(u);
            }

            int anchorCount = TohnoMansionEventState.RoomAnchors.Length;
            var anchorPos = new Vector2[anchorCount];
            var anchorUsed = new bool[anchorCount];
            for (int i = 0; i < anchorCount; i++)
            {
                var p = MapNavGrid.MansionCenter + TohnoMansionEventState.RoomAnchors[i].LocalPos;
                anchorPos[i] = hasMansionNav ? Nav.NearestFree(p, MapNavGrid.ZoneMansion) : p;
            }

            // Shuffle order of anchors so every match has fresh room assignments.
            var order = new int[anchorCount];
            for (int i = 0; i < anchorCount; i++) order[i] = i;
            for (int i = anchorCount - 1; i > 0; i--)
            {
                int j = Math.Clamp((int)(NextF() * (i + 1)), 0, i);
                (order[i], order[j]) = (order[j], order[i]);
            }

            // FFA placement: maximize spacing from every already-placed hero equally.
            for (int i = 0; i < remaining.Count; i++)
            {
                var hero = remaining[i];
                int chosen = PickMansionFfaSpawnAnchor(anchorPos, anchorUsed, order, placedAll, hasMansionNav);
                Vector2 dest;
                if (chosen >= 0)
                {
                    anchorUsed[chosen] = true;
                    dest = anchorPos[chosen];
                }
                else
                {
                    dest = MapNavGrid.MansionTeamSpawn(hero.Team);
                    if (hasMansionNav) dest = Nav.NearestFree(dest, MapNavGrid.ZoneMansion);
                }

                MasterCore.SnapUnit(this, hero, dest);
                var inward = MapNavGrid.MansionFoyerSpawn - dest;
                if (inward.LengthSquared() > 1f)
                    Face(hero, inward, instant: true);

                placedAll.Add(dest);
            }

            return placedAll;
        }

        int PickMansionFfaSpawnAnchor(
            Vector2[] anchorPos,
            bool[] anchorUsed,
            int[] order,
            List<Vector2> placed,
            bool hasMansionNav)
        {
            // Strict-to-relaxed passes: maximize uniform FFA spacing across all heroes with no initial LoS.
            float[] minDists = { TohnoMansionEventState.MinFfaSpawnDistance, 1800f, 1200f, 0f };

            for (int pass = 0; pass < minDists.Length; pass++)
            {
                float minDistSq = minDists[pass] * minDists[pass];
                bool requireNoLos = pass <= 1 && hasMansionNav;

                int bestIdx = -1;
                float bestScore = -1f;
                for (int k = 0; k < order.Length; k++)
                {
                    int idx = order[k];
                    if (anchorUsed[idx]) continue;
                    var cand = anchorPos[idx];

                    float nearestSq = float.MaxValue;
                    bool tooClose = false;
                    for (int p = 0; p < placed.Count; p++)
                    {
                        float dSq = Vector2.DistanceSquared(cand, placed[p]);
                        if (dSq < nearestSq) nearestSq = dSq;
                        if (dSq < minDistSq) { tooClose = true; break; }
                        if (requireNoLos && dSq < 1100f * 1100f
                            && Nav.HasLineOfSight(cand, placed[p], TohnoMansionEventState.AllDoorsMask))
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    float score = MathF.Min(nearestSq, 6000f * 6000f);
                    if (bestIdx < 0 || score > bestScore)
                    {
                        bestIdx = idx;
                        bestScore = score;
                        if (pass == 0 && placed.Count == 0)
                            return bestIdx;
                    }
                }
                if (bestIdx >= 0) return bestIdx;
            }
            return -1;
        }

        void PlaceMansionBeacons(TohnoMansionEventState ev, List<Vector2> heroSpawns, bool hasMansionNav)
        {
            // Eligible interior/courtyard rooms (skip Foyer West/East 15..16 so beacons draw players deeper into wings/2F).
            const int eligibleCount = 15;
            var order = new int[eligibleCount];
            for (int i = 0; i < eligibleCount; i++) order[i] = i;
            for (int i = eligibleCount - 1; i > 0; i--)
            {
                int j = Math.Clamp((int)(ev.NextRand() * (i + 1)), 0, i);
                (order[i], order[j]) = (order[j], order[i]);
            }

            int placed = 0;
            float[] minBeaconSpacing = { 2600f, 1800f, 0f };
            for (int pass = 0; pass < minBeaconSpacing.Length && placed < TohnoMansionEventState.BeaconCount; pass++)
            {
                float minSpaceSq = minBeaconSpacing[pass] * minBeaconSpacing[pass];
                float minSpawnSq = pass == 0 ? 520f * 520f : 200f * 200f;
                for (int k = 0; k < eligibleCount && placed < TohnoMansionEventState.BeaconCount; k++)
                {
                    int idx = order[k];
                    bool dup = false;
                    for (int p = 0; p < placed; p++)
                        if (ev.Beacons[p].RoomAnchorIndex == idx) { dup = true; break; }
                    if (dup) continue;

                    Vector2 pos = MapNavGrid.MansionCenter + TohnoMansionEventState.RoomAnchors[idx].LocalPos;
                    if (hasMansionNav) pos = Nav.NearestFree(pos, MapNavGrid.ZoneMansion);

                    bool tooClose = false;
                    for (int p = 0; p < placed; p++)
                        if (Vector2.DistanceSquared(pos, ev.Beacons[p].Position) < minSpaceSq) { tooClose = true; break; }
                    if (tooClose) continue;

                    for (int h = 0; h < heroSpawns.Count; h++)
                        if (Vector2.DistanceSquared(pos, heroSpawns[h]) < minSpawnSq) { tooClose = true; break; }
                    if (tooClose) continue;

                    var b = ev.Beacons[placed++];
                    b.Reset();
                    b.RoomAnchorIndex = (byte)idx;
                    b.Position = pos;
                }
            }
        }

        void InitMansionIllusionSlots(TohnoMansionEventState ev)
        {
            ev.IllusionSlots.Clear();

            // FFA: every alive hero except trigger Tohno (and any Schizo Tohno with full eyes) receives contagious illusions.
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if (u.Id == ev.TriggerUnitId || HasMansionFullVision(u)) continue;
                if (ev.IllusionSlots.Count >= TohnoMansionEventState.MaxIllusionSlots) break;
                ev.IllusionSlots.Add(new MansionIllusionSlot
                {
                    VictimUnitId = u.Id,
                    Cooldown = ev.NextRange(10f, 16f),
                });
            }
        }

        void InitMansionHeartbeatPingSlots(TohnoMansionEventState ev)
        {
            ev.HeartbeatPingSlots.Clear();

            // FFA: every alive hero EXCEPT trigger Tohno (and any Schizo Tohno with full eyes) pulses heartbeat echoes in Fog of War.
            int idx = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if (u.Id == ev.TriggerUnitId || HasMansionFullVision(u)) continue;
                if (ev.HeartbeatPingSlots.Count >= TohnoMansionEventState.MaxHeartbeatPingSlots) break;
                ev.HeartbeatPingSlots.Add(new MansionHeartbeatPingSlot
                {
                    UnitId = u.Id,
                    Cooldown = ev.NextRange(
                        TohnoMansionEventState.HeartbeatPingInitialMin,
                        TohnoMansionEventState.HeartbeatPingInitialMax)
                        + idx * TohnoMansionEventState.HeartbeatPingStagger,
                });
                idx++;
            }
        }

        void RestoreMansionZoneOverrides()
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active) return;
            Rounds.HasCaptureZone = ev.SavedHasCaptureZone;
            if (ev.SavedHasCaptureZone)
            {
                Rounds.ZoneActivationDuration = ev.SavedZoneActivationDuration;
                if (!Rounds.HasZoneLayout)
                    Rounds.ZoneCenter = ev.SavedZoneCenter;
            }
        }

        internal void NotifyMansionEventEnded(int mansionOutcome, bool restarted = false, bool immediateAwakening = false)
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active) return;
            RestoreMansionZoneOverrides();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero) continue;
                u.modifiers.RemoveAll(m => m is MansionEventHeroModifier);
                bool isTrig = u.Id == ev.TriggerUnitId;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IVoidTrialAbility vt)
                        vt.OnMansionEventEnded(this, u, mansionOutcome, isTrig, restarted, immediateAwakening);
            }
        }

        void EnsureMansionEventHeroModifier(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return;
            if (MansionEventHeroModifier.Of(hero) == null)
                hero.modifiers.Add(new MansionEventHeroModifier { Parent = hero, Caster = hero });
        }

        void SyncMansionTriggerChance(TohnoMansionEventState ev)
        {
            if (ev.TriggerUnitId < 0) return;
            var trig = GetUnit(ev.TriggerUnitId);
            if (trig == null) return;
            for (int a = 0; a < trig.abilities.Count; a++)
            {
                if (trig.abilities[a] is IVoidTrialAbility vt
                    && vt.TryGetRound10MansionEventChance(this, trig, out float ch))
                {
                    ev.RolledChancePercent = Math.Clamp(ch, 0f, 100f);
                    return;
                }
            }
        }

        void EnsureMansionEventHeroModifiers()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u != null && u.Kind == UnitKind.Hero)
                    EnsureMansionEventHeroModifier(u);
            }
        }

        internal void StartMansionFire()
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active || ev.FireActive) return;
            ev.FireActive = true;
            ev.FireElapsed = 0f;
            ev.SafeZoneRadius = TohnoMansionEventState.FireStartRadius;
            ev.FireTickAccum = 0f;
            EmitEvent(-1, SimEventKind.MansionCue, abilityIndex: ev.SafeZoneRoomId, position: ev.SafeZoneCenter, secondaryId: TohnoMansionEventState.CueFireStarted);
        }

        internal bool TryBeginTohnoMansionFinale(bool isVictory, RoundEndReason reason)
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!IsAuthority || !ev.Active || ev.FinaleActive) return false;
            if (ev.TriggerUnitId < 0) return false;

            var trig = GetUnit(ev.TriggerUnitId);
            if (trig == null) return false;

            IVoidTrialAbility vt = null;
            for (int a = 0; a < trig.abilities.Count; a++)
            {
                if (trig.abilities[a] is IVoidTrialAbility cand)
                {
                    vt = cand;
                    break;
                }
            }
            if (vt == null) return false;

            vt.GetMansionFinaleDurations(out float defeatDur, out float victoryDur);
            float duration = isVictory ? victoryDur : defeatDur;

            projectiles.Clear();
            ClearPendingClashOutcomes();
            Rounds.BuyTimeRemaining = 0f;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Master)
                {
                    if (u.Casting != null) CancelCast(u, startCooldown: false);
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].OnRoundReturn(this, u);
                    if (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand)
                        MasterCore.ReturnToHolding(this, u);
                    continue;
                }
                if (!IsRoundHero(u) || !u.IsAlive) continue;
                ForceEndHeroCombos(u);
                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                u.MoveTarget = null;
                u.moveWaypoints.Clear();
                u.ClearBufferedOrders();
            }

            ev.BeginFinale(-1, reason, isVictory, duration);
            SyncTimeScales();
            return true;
        }

        internal void StepTohnoMansionFinale(float dt)
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active || !ev.FinaleActive) return;
            ev.FinaleElapsed += dt;
            if (ev.FinaleElapsed >= ev.FinaleDuration - Epsilon)
                EndRound(-1, ev.FinaleEndReason);
        }

        internal bool RollTohnoMansionSatsujinkiOutcome(out float finalChance, out float rollPercent, out int mansionOutcome)
        {
            var ev = Rounds.TohnoMansionEvent;
            finalChance = Math.Clamp(ev.RolledChancePercent, 0f, 100f);
            rollPercent = 100f;
            mansionOutcome = -1;
            if (ev.TriggerUnitId < 0) return false;

            var trig = GetUnit(ev.TriggerUnitId);
            if (trig == null) return false;

            for (int a = 0; a < trig.abilities.Count; a++)
            {
                if (trig.abilities[a] is IVoidTrialAbility vt
                    && vt.TryGetRound10MansionEventChance(this, trig, out float ch))
                {
                    finalChance = Math.Clamp(ch, 0f, 100f);
                    break;
                }
            }
            float roll = Roll(trig, 1010) * 100f;
            rollPercent = Math.Clamp(roll, 0f, 100f);
            ev.RolledChancePercent = finalChance;
            ev.RollPercent = rollPercent;
            bool becameSatsujinki = finalChance >= 100f || (finalChance > 0f && rollPercent < finalChance);
            mansionOutcome = becameSatsujinki ? 1 : 0;
            return true;
        }

        bool CheckMansionFfaOutcome(TohnoMansionEventState ev)
        {
            if (!IsAuthority || !ev.Active || ev.FinaleActive) return false;
            if (ev.TriggerUnitId < 0) return false;

            var trig = GetUnit(ev.TriggerUnitId);
            if (trig == null) return false;

            int aliveCount = CountAliveMansionHeroes();
            bool hasOthers = HasOtherMansionHeroes(ev);
            bool battleOver = hasOthers ? aliveCount <= 1 : aliveCount == 0;
            if (!battleOver)
                return false;
            if (HasRoundEndBlocker())
                return false;

            var survivor = aliveCount == 1 ? FindSoleAliveMansionHero() : null;
            ev.WinnerUnitId = survivor != null ? survivor.Id : -1;

            RollTohnoMansionSatsujinkiOutcome(out _, out _, out int mansionOutcome);
            EndRound(-1, mansionOutcome > 0 ? RoundEndReason.MansionSurvived : RoundEndReason.MansionDefeat);
            return true;
        }

        internal void StepTohnoMansionEvent(float dt, bool inBuyPhase)
        {
            var ev = Rounds.TohnoMansionEvent;
            if (!ev.Active || ev.FinaleActive) return;

            if (IsAuthority)
            {
                EnsureMansionEventHeroModifiers();
                SyncMansionTriggerChance(ev);
            }

            StepMansionDoors(ev, dt, emitCues: !inBuyPhase);
            if (inBuyPhase) return;

            ev.Elapsed += dt;
            StepMansionDistantDeaths(ev);
            if (CheckMansionFfaOutcome(ev)) return;

            StepMansionPhantomDoorSlams(ev, dt);
            StepMansionBeacons(ev, dt);
            StepMansionIllusions(ev, dt);
            StepMansionHeartbeatPings(ev, dt);
            if (ev.FireActive && !IsMansionTriggerVictoryPending())
                StepMansionFire(ev, dt);
            CheckMansionFfaOutcome(ev);
        }

        void StepMansionDoors(TohnoMansionEventState ev, float dt, bool emitCues)
        {
            bool hasNav = Nav != null && Nav.IsLoaded;
            var doors = MapNavGrid.MansionDoors;
            uint openMask = ev.OpenDoorMask;
            uint signMask = ev.DoorPushSignMask;

            for (int i = 0; i < doors.Length; i++)
            {
                var d = doors[i];
                Vector2 dc = MapNavGrid.MansionCenter + new Vector2(d.LocalX, d.LocalY);
                bool triggered = false;
                bool fast = false;
                bool pushPos = (signMask & (1u << i)) != 0u;
                float bestDistSq = float.MaxValue;

                for (int uIdx = 0; uIdx < units.Count; uIdx++)
                {
                    var u = units[uIdx];
                    if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.Kind == UnitKind.Ward) continue;
                    if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand) continue;
                    bool dashing = u.Dash != null || u.Knockback != null;
                    float r = dashing ? TohnoMansionEventState.DoorDashTriggerRadius : TohnoMansionEventState.DoorWalkTriggerRadius;
                    float dx = u.Position.X - dc.X;
                    float dy = u.Position.Y - dc.Y;
                    float dSq = dx * dx + dy * dy;
                    if (dSq > r * r) continue;
                    if (hasNav && MathF.Abs(Nav.GroundHeight(u.Position.X, u.Position.Y) - d.ElevationY) > TohnoMansionEventState.DoorFloorTolerance)
                        continue;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        triggered = true;
                        fast |= dashing;
                        float side = d.AxisIsX ? dx : dy;
                        if ((openMask & (1u << i)) == 0u && MathF.Abs(side) > 10f)
                            pushPos = side < 0f;
                    }
                }

                uint bit = 1u << i;
                bool wasOpen = (openMask & bit) != 0u;
                if (triggered)
                {
                    ev.DoorHoldRemaining[i] = TohnoMansionEventState.DoorHoldOpenSeconds;
                    openMask |= bit;
                    if (pushPos) signMask |= bit; else signMask &= ~bit;
                    if (!wasOpen && emitCues)
                        EmitEvent(-1, SimEventKind.MansionCue, abilityIndex: i, position: dc, secondaryId: TohnoMansionEventState.CueDoorOpen);
                }
                else if (ev.DoorHoldRemaining[i] > 0f)
                {
                    ev.DoorHoldRemaining[i] = MathF.Max(0f, ev.DoorHoldRemaining[i] - dt);
                    if (ev.DoorHoldRemaining[i] <= Epsilon)
                        openMask &= ~bit;
                }
                else
                {
                    openMask &= ~bit;
                }
            }

            ev.OpenDoorMask = openMask & TohnoMansionEventState.AllDoorsMask;
            ev.DoorPushSignMask = signMask & TohnoMansionEventState.AllDoorsMask;
        }

        void StepMansionPhantomDoorSlams(TohnoMansionEventState ev, float dt)
        {
            ev.PhantomSlamCooldown -= dt;
            if (ev.PhantomSlamCooldown > 0f) return;
            ev.PhantomSlamCooldown = ev.NextRange(10f, 17f);

            // Pick a random alive hero and slam a nearby closed empty-room door to heighten paranoia.
            int heroCount = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && units[i].Kind == UnitKind.Hero && units[i].IsAlive) heroCount++;
            if (heroCount == 0) return;

            int pick = Math.Clamp((int)(ev.NextRand() * heroCount), 0, heroCount - 1);
            Unit listener = null;
            for (int i = 0, seen = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if (seen++ == pick) { listener = u; break; }
            }
            if (listener == null) return;

            var doors = MapNavGrid.MansionDoors;
            int chosenDoor = -1;
            int candCount = 0;
            for (int d = 0; d < doors.Length; d++)
            {
                if ((ev.OpenDoorMask & (1u << d)) != 0u) continue;
                Vector2 dc = MapNavGrid.MansionCenter + new Vector2(doors[d].LocalX, doors[d].LocalY);
                float distSq = Vector2.DistanceSquared(listener.Position, dc);
                if (distSq < 580f * 580f || distSq > 1750f * 1750f) continue;

                bool occupied = false;
                for (int u = 0; u < units.Count; u++)
                {
                    var other = units[u];
                    if (other == null || other.Kind != UnitKind.Hero || !other.IsAlive) continue;
                    if (Vector2.DistanceSquared(other.Position, dc) < 420f * 420f) { occupied = true; break; }
                }
                if (occupied) continue;

                candCount++;
                if (ev.NextRand() * candCount < 1f)
                    chosenDoor = d;
            }

            if (chosenDoor >= 0)
            {
                var d = doors[chosenDoor];
                Vector2 dc = MapNavGrid.MansionCenter + new Vector2(d.LocalX, d.LocalY);
                EmitEvent(-1, SimEventKind.MansionCue, abilityIndex: chosenDoor, position: dc, secondaryId: TohnoMansionEventState.CuePhantomDoorSlam);
            }
        }

        void StepMansionDistantDeaths(TohnoMansionEventState ev)
        {
            ulong curMask = 0ul;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || (uint)u.Id >= 64u) continue;
                ulong bit = 1ul << u.Id;
                if (u.IsAlive)
                {
                    curMask |= bit;
                }
                else if ((ev.AliveHeroMask & bit) != 0ul)
                {
                    EmitEvent(u.Id, SimEventKind.MansionCue, abilityIndex: u.Team, position: u.Position, secondaryId: TohnoMansionEventState.CueAllyDistantDeath);
                }
            }
            ev.AliveHeroMask = curMask;
        }

        void StepMansionBeacons(TohnoMansionEventState ev, float dt)
        {
            bool hasNav = Nav != null && Nav.IsLoaded;
            for (int i = 0; i < TohnoMansionEventState.BeaconCount; i++)
            {
                var b = ev.Beacons[i];
                if (b.Lit)
                {
                    b.LitElapsed = MathF.Min(60f, b.LitElapsed + dt);
                    continue;
                }

                float bHeight = hasNav ? Nav.GroundHeight(b.Position.X, b.Position.Y) : MapNavGrid.MansionGroundHeight;
                for (int uIdx = 0; uIdx < units.Count; uIdx++)
                {
                    var hero = units[uIdx];
                    if (hero == null || hero.Kind != UnitKind.Hero || !hero.IsAlive || hero.IsHiddenFromMap) continue;
                    if (Vector2.DistanceSquared(hero.Position, b.Position) > TohnoMansionEventState.BeaconTriggerRadius * TohnoMansionEventState.BeaconTriggerRadius)
                        continue;
                    if (hasNav && MathF.Abs(Nav.GroundHeight(hero.Position.X, hero.Position.Y) - bHeight) > TohnoMansionEventState.DoorFloorTolerance)
                        continue;

                    b.Lit = true;
                    b.LitByUnitId = hero.Id;
                    b.LitElapsed = 0f;

                    Unit nearestTarget = null;
                    float bestTargetSq = float.MaxValue;
                    for (int a = 0; a < units.Count; a++)
                    {
                        var cand = units[a];
                        if (cand == null || cand == hero || cand.Kind != UnitKind.Hero || !cand.IsAlive || cand.IsHiddenFromMap) continue;
                        float dSq = Vector2.DistanceSquared(hero.Position, cand.Position);
                        if (dSq < bestTargetSq) { bestTargetSq = dSq; nearestTarget = cand; }
                    }
                    b.RevealedTargetId = nearestTarget != null ? nearestTarget.Id : -1;
                    b.RevealedTargetPos = nearestTarget != null ? nearestTarget.Position : default;

                    var mod = ApplyModifier<MansionBeaconVisionModifier>(hero, hero, TohnoMansionEventState.BeaconBuffDuration, bypassInvulnerability: true);
                    if (mod != null)
                    {
                        mod.BeaconPos = b.Position;
                        mod.NearestTargetId = b.RevealedTargetId;
                        mod.NearestTargetPos = b.RevealedTargetPos;
                        mod.TargetRevealRemaining = nearestTarget != null ? TohnoMansionEventState.BeaconTargetRevealDuration : 0f;
                        mod.EnemyFlareRemaining = TohnoMansionEventState.BeaconEnemyFlareDuration;
                    }

                    var healMod = ApplyModifier<MansionBeaconHealModifier>(hero, hero, TohnoMansionEventState.BeaconHealDuration, bypassInvulnerability: true);
                    if (healMod != null)
                    {
                        healMod.TotalDuration = TohnoMansionEventState.BeaconHealDuration;
                        healMod.HealPerSecond = hero.MaxHealth * TohnoMansionEventState.BeaconHealFraction / TohnoMansionEventState.BeaconHealDuration;
                    }

                    EmitEvent(hero.Id, SimEventKind.MansionCue, abilityIndex: i, position: b.Position, secondaryId: TohnoMansionEventState.CueBeaconLit);
                    break;
                }
            }
        }

        void StepMansionFire(TohnoMansionEventState ev, float dt)
        {
            ev.FireElapsed += dt;
            ev.SafeZoneRadius = TohnoMansionEventState.ComputeFireRadius(ev.FireElapsed);
            ev.FireTickAccum += dt;
            if (ev.FireTickAccum < TohnoMansionEventState.FireTickInterval) return;

            float interval = TohnoMansionEventState.FireTickInterval;
            ev.FireTickAccum -= interval;
            float pctPerSec = Math.Clamp(
                TohnoMansionEventState.FireBaseMaxHpPctPerSec + ev.FireElapsed * 0.12f,
                TohnoMansionEventState.FireBaseMaxHpPctPerSec,
                TohnoMansionEventState.FireMaxHpPctPerSecCap);
            float safeRSq = ev.SafeZoneRadius * ev.SafeZoneRadius;

            using (BeginDamageSourceScope(DamageSourceKind.DamageOverTime))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive || u.IsHiddenFromMap) continue;
                    bool outside = ev.SafeZoneRadius <= 1f
                        || Vector2.DistanceSquared(u.Position, ev.SafeZoneCenter) > safeRSq;
                    if (!outside) continue;

                    float dps = MathF.Max(u.MaxHealth * (pctPerSec * 0.01f), TohnoMansionEventState.FireMinFlatDps);
                    ApplyDamage(null, u, dps * interval, bypassInvulnerability: false, isDirect: false, breaksInvisibility: false, triggerReactions: false);
                }
            }
        }

        void SyncMansionIllusionSlots(TohnoMansionEventState ev)
        {
            for (int i = ev.IllusionSlots.Count - 1; i >= 0; i--)
            {
                var slot = ev.IllusionSlots[i];
                var u = GetUnit(slot.VictimUnitId);
                if (u == null || u.Kind != UnitKind.Hero
                    || u.Id == ev.TriggerUnitId || HasMansionFullVision(u))
                {
                    ev.IllusionSlots.RemoveAt(i);
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                if (ev.IllusionSlots.Count >= TohnoMansionEventState.MaxIllusionSlots) break;
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if (u.Id == ev.TriggerUnitId || HasMansionFullVision(u)) continue;
                if (ev.FindIllusionSlot(u.Id) != null) continue;
                ev.IllusionSlots.Add(new MansionIllusionSlot
                {
                    VictimUnitId = u.Id,
                    Cooldown = ev.NextRange(8f, 14f),
                });
            }
        }

        void StepMansionIllusions(TohnoMansionEventState ev, float dt)
        {
            SyncMansionIllusionSlots(ev);

            for (int i = 0; i < ev.IllusionSlots.Count; i++)
            {
                var slot = ev.IllusionSlots[i];
                var victim = GetUnit(slot.VictimUnitId);
                if (victim == null || !victim.IsAlive || victim.IsHiddenFromMap)
                {
                    if (slot.IsActive) slot.ClearActive(ev.NextRange(14f, 20f));
                    continue;
                }

                if (!slot.IsActive)
                {
                    slot.Cooldown -= dt;
                    if (slot.Cooldown <= 0f)
                        TryStartMansionIllusion(ev, victim, slot);
                    continue;
                }

                if (slot.Phase == MansionIllusionPhase.Aftermath)
                {
                    slot.Elapsed += dt;
                    if (slot.QteKey1Done) slot.QteParry1Age += dt;
                    if (slot.QteKey2Done) slot.QteParry2Age += dt;
                    if (slot.Elapsed >= slot.Duration)
                        slot.ClearActive(ev.NextRange(15f, 22f));
                    continue;
                }

                if (slot.Kind == MansionIllusionKind.FakeGank)
                    StepMansionFakeGank(ev, victim, slot, dt);
                else if (slot.Kind == MansionIllusionKind.PhantomNanaya)
                    StepMansionPhantomNanaya(ev, victim, slot, dt);
            }
        }

        void TryStartMansionIllusion(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot)
        {
            // Never ambush trigger Tohno (or any Schizo Tohno with full eyes) or someone mid-combo/stunned.
            if (victim.Id == ev.TriggerUnitId || HasMansionFullVision(victim))
            {
                slot.ClearActive(999f);
                return;
            }
            if (victim.IsComboProtected || victim.IsComboAnchored || victim.IsStunned)
            {
                slot.Cooldown = 2.0f;
                return;
            }

            bool pickNanaya = ev.NextRand() < TohnoMansionEventState.IllusionPhantomChance;
            if (!pickNanaya)
            {
                if (TryStartMansionFakeGank(ev, victim, slot))
                    return;
                if (TryStartMansionPhantomNanaya(ev, victim, slot))
                    return;
            }
            else
            {
                if (TryStartMansionPhantomNanaya(ev, victim, slot))
                    return;
                if (TryStartMansionFakeGank(ev, victim, slot))
                    return;
            }
            slot.Cooldown = 4.0f;
        }

        bool TryStartMansionFakeGank(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot)
        {
            // FFA: pick any other hero to mimic (prefer one currently unseen by victim).
            int mimicId = -1;
            int unseenCount = 0;
            int anyCount = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || u.Id == victim.Id) continue;
                bool unseen = !u.IsAlive || !IsVisibleTo(u, victim);
                if (unseen)
                {
                    unseenCount++;
                    if (ev.NextRand() * unseenCount < 1f) mimicId = u.Id;
                }
                else if (unseenCount == 0)
                {
                    anyCount++;
                    if (ev.NextRand() * anyCount < 1f) mimicId = u.Id;
                }
            }
            if (mimicId < 0) return false;

            // Find a spawn point just outside victim's 600 u personal vision (720..1250 u) on the same mansion floor.
            bool hasNav = Nav != null && Nav.IsLoaded;
            float victimH = hasNav ? Nav.GroundHeight(victim.Position.X, victim.Position.Y) : MapNavGrid.MansionGroundHeight;
            Vector2 spawnPos = default;
            bool found = false;
            float baseAngle = ev.NextRand() * MathF.PI * 2f;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float ang = baseAngle + attempt * (MathF.PI * 2f / 16f);
                float dist = 760f + (attempt % 3) * 180f;
                var cand = victim.Position + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist);
                if (hasNav)
                {
                    if (!MapNavGrid.IsInsideMansionBounds(cand.X, cand.Y)) continue;
                    cand = Nav.NearestFree(cand, MapNavGrid.ZoneMansion);
                    if (MathF.Abs(Nav.GroundHeight(cand.X, cand.Y) - victimH) > TohnoMansionEventState.DoorFloorTolerance) continue;
                    float d = Vector2.Distance(victim.Position, cand);
                    if (d < 640f || d > 1550f) continue;
                    if (HasSightFor(victim, cand)) continue;
                }
                spawnPos = cand;
                found = true;
                break;
            }
            if (!found) return false;

            slot.Kind = MansionIllusionKind.FakeGank;
            slot.Phase = MansionIllusionPhase.Active;
            slot.Elapsed = 0f;
            slot.Duration = TohnoMansionEventState.IllusionFakeGankMaxApproach;
            slot.TargetMimicUnitId = mimicId;
            slot.AnchorStartPos = spawnPos;
            slot.AnchorPos = spawnPos;
            var toV = victim.Position - spawnPos;
            slot.Facing = toV.LengthSquared() > 1e-4f ? Vector2.Normalize(toV) : Vector2.UnitX;
            slot.FakeGankInSight = false;
            slot.FakeGankBaited = false;
            slot.Waypoints.Clear();
            slot.RepathTimer = 0f;
            return true;
        }

        internal bool TryStartMansionPhantomNanaya(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot)
        {
            float ang = ev.NextRand() * MathF.PI * 2f;
            float dist = 780f + ev.NextRand() * 200f;
            Vector2 start = victim.Position + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist);
            if (Nav != null && Nav.IsLoaded)
            {
                var clamped = new Vector2(
                    Math.Clamp(start.X, MapNavGrid.MansionCenter.X - MapNavGrid.MansionInnerHalfW + 128f, MapNavGrid.MansionCenter.X + MapNavGrid.MansionInnerHalfW - 128f),
                    Math.Clamp(start.Y, MapNavGrid.MansionCenter.Y - MapNavGrid.MansionInnerHalfD + 128f, MapNavGrid.MansionCenter.Y + MapNavGrid.MansionInnerHalfD - 128f));
                start = clamped;
            }

            slot.Kind = MansionIllusionKind.PhantomNanaya;
            slot.Phase = MansionIllusionPhase.Telegraph;
            slot.Elapsed = 0f;
            slot.Duration = TohnoMansionEventState.IllusionPhantomTelegraph;
            slot.TargetMimicUnitId = -1;
            slot.AnchorStartPos = start;
            slot.AnchorPos = start;
            var toV = victim.Position - start;
            slot.Facing = toV.LengthSquared() > 1e-4f ? Vector2.Normalize(toV) : Vector2.UnitX;
            bool isDouble = ev.FireActive;
            slot.QteIsDouble = isDouble;
            slot.QteKey1Done = false;
            slot.QteKey2Done = false;
            slot.QteParry1Age = 0f;
            slot.QteParry2Age = 0f;
            int idx1 = Math.Clamp((int)(ev.NextRand() * MansionQteKeys.Length), 0, MansionQteKeys.Length - 1);
            slot.QteExpectedKey = MansionQteKeys[idx1];
            if (isDouble)
            {
                int offset = 1 + Math.Clamp((int)(ev.NextRand() * (MansionQteKeys.Length - 1)), 0, MansionQteKeys.Length - 2);
                slot.QteExpectedKey2 = MansionQteKeys[(idx1 + offset) % MansionQteKeys.Length];
            }
            else
            {
                slot.QteExpectedKey2 = QteKey.None;
            }
            return true;
        }

        void StepMansionFakeGank(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot, float dt)
        {
            slot.Elapsed += dt;

            // Check if the victim got baited into attacking/dashing/casting at the FakeGank!
            if ((slot.FakeGankInSight || HasSightFor(victim, slot.AnchorPos)) && WasFakeGankHitByVictim(victim, slot.AnchorPos))
            {
                slot.FakeGankInSight = true;
                slot.FakeGankBaited = true;
                slot.Phase = MansionIllusionPhase.Aftermath;
                slot.Elapsed = 0f;
                slot.Duration = 0.62f;
                EmitEvent(victim.Id, SimEventKind.MansionCue, position: slot.AnchorPos, secondaryId: TohnoMansionEventState.CueIllusionFakeGankBaited);
                return;
            }

            if (slot.Phase == MansionIllusionPhase.Active)
            {
                var toV = victim.Position - slot.AnchorPos;
                float dist = toV.Length();
                bool navLoaded = Nav != null && Nav.IsLoaded;
                bool clearLine = !navLoaded || Nav.LineFree(slot.AnchorPos, victim.Position);
                slot.FakeGankInSight = HasSightFor(victim, slot.AnchorPos);

                if ((slot.FakeGankInSight && clearLine && dist <= TohnoMansionEventState.IllusionFakeGankEngageDist)
                    || slot.Elapsed >= TohnoMansionEventState.IllusionFakeGankMaxApproach)
                {
                    if (!slot.FakeGankInSight && slot.Elapsed >= TohnoMansionEventState.IllusionFakeGankMaxApproach)
                    {
                        slot.ClearActive(ev.NextRange(8f, 12f));
                        return;
                    }
                    slot.Phase = MansionIllusionPhase.Telegraph;
                    slot.Elapsed = 0f;
                    slot.Duration = TohnoMansionEventState.IllusionFakeGankLungeDuration;
                    slot.AnchorStartPos = slot.AnchorPos;
                    if (dist > 1e-4f) slot.Facing = toV / dist;
                    slot.Waypoints.Clear();
                    return;
                }

                var mimicked = slot.TargetMimicUnitId >= 0 ? GetUnit(slot.TargetMimicUnitId) : null;
                float runSpeed = mimicked != null && mimicked.CurrentMoveSpeed > 120f
                    ? Math.Clamp(mimicked.CurrentMoveSpeed, 320f, 520f)
                    : TohnoMansionEventState.IllusionFakeGankSpeed;

                Vector2 steerTarget = victim.Position;
                if (navLoaded && !clearLine)
                {
                    slot.RepathTimer -= dt;
                    if (slot.Waypoints.Count == 0 || slot.RepathTimer <= 0f)
                    {
                        slot.RepathTimer = 0.30f;
                        if (TryFindNavPath(slot.AnchorPos, victim.Position, slot.Waypoints, out var firstWp))
                        {
                            slot.Waypoints.Insert(0, firstWp);
                            steerTarget = firstWp;
                        }
                    }
                    else
                    {
                        while (slot.Waypoints.Count > 1
                            && (Vector2.DistanceSquared(slot.AnchorPos, slot.Waypoints[0]) <= 40f * 40f
                                || Nav.LineFreeForPath(slot.AnchorPos, slot.Waypoints[1])))
                            slot.Waypoints.RemoveAt(0);
                        steerTarget = slot.Waypoints[0];
                    }
                }
                else
                {
                    slot.Waypoints.Clear();
                }

                var toGoal = steerTarget - slot.AnchorPos;
                float goalDist = toGoal.Length();
                if (goalDist > 1e-4f)
                {
                    var dir = toGoal / goalDist;
                    float step = MathF.Min(goalDist, runSpeed * dt);
                    var desired = slot.AnchorPos + dir * step;
                    if (navLoaded)
                    {
                        if (Nav.TraceSegment(slot.AnchorPos, desired, out var safe))
                            slot.AnchorPos = desired;
                        else if (Vector2.DistanceSquared(slot.AnchorPos, safe) > 1f)
                            slot.AnchorPos = safe;
                    }
                    else
                    {
                        slot.AnchorPos = desired;
                    }
                    slot.Facing = dir;
                }
                slot.FakeGankInSight = HasSightFor(victim, slot.AnchorPos);
                return;
            }

            if (slot.Phase == MansionIllusionPhase.Telegraph)
            {
                float u = slot.Duration > 1e-4f ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f) : 1f;
                if (u >= 0.36f)
                {
                    float dashU = Math.Clamp((u - 0.36f) / 0.64f, 0f, 1f);
                    float inv = 1f - dashU;
                    float easeOut = 1f - inv * inv * inv;
                    var fromStart = victim.Position - slot.AnchorStartPos;
                    float startDist = fromStart.Length();
                    var lungeDir = startDist > 1e-4f ? fromStart / startDist : slot.Facing;
                    float travel = MathF.Max(0f, startDist - TohnoMansionEventState.IllusionFakeGankStopDist);
                    var desired = slot.AnchorStartPos + lungeDir * (travel * easeOut);
                    slot.AnchorPos = Nav != null && Nav.IsLoaded
                        ? (Nav.TraceDashSegment(slot.AnchorPos, desired, out var safe) ? desired : safe)
                        : desired;
                    slot.Facing = lungeDir;
                }
                slot.FakeGankInSight = HasSightFor(victim, slot.AnchorPos);

                if (slot.Elapsed >= slot.Duration)
                {
                    slot.FakeGankBaited = false;
                    slot.Phase = MansionIllusionPhase.Aftermath;
                    slot.Elapsed = 0f;
                    slot.Duration = 0.48f;
                    EmitEvent(victim.Id, SimEventKind.MansionCue, position: slot.AnchorPos, secondaryId: TohnoMansionEventState.CueIllusionFakeGankSawThrough);
                }
            }
        }

        bool WasFakeGankHitByVictim(Unit victim, Vector2 fakePos)
        {
            // 1. Any projectile fired by victim passing through fakePos.
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.SourceId != victim.Id || p.Parried || !p.Params.HitUnits) continue;
                float r = MathF.Max(p.Params.Radius, p.Params.ForwardRadius) + HullRadius;
                if (DistanceToSegment(fakePos, p.From, p.Position) <= r)
                    return true;
            }

            // 2. Active dash by victim intersecting fakePos.
            if (victim.Dash != null && !victim.Dash.Params.NoUnitHits && !victim.Dash.Parried)
            {
                float r = MathF.Max(victim.Dash.Params.HitRadius, victim.Dash.Params.ForwardRadius) + HullRadius;
                if (Vector2.DistanceSquared(victim.Position, fakePos) <= r * r)
                    return true;
            }

            // 3. Any ability cast executed this tick by victim while aimed toward or near fakePos.
            var toFake = fakePos - victim.Position;
            float distSq = toFake.LengthSquared();
            if (distSq <= 680f * 680f)
            {
                for (int i = events.Count - 1; i >= 0; i--)
                {
                    var ev = events[i];
                    if (ev.Tick < Tick) break;
                    if (ev.UnitId != victim.Id) continue;
                    if (ev.Kind != SimEventKind.CastExecute && ev.Kind != SimEventKind.ItemEffect) continue;
                    if (Vector2.DistanceSquared(ev.Position, fakePos) <= 320f * 320f)
                        return true;
                    if (distSq <= 420f * 420f)
                    {
                        var fwd = SafeForward(victim);
                        if (distSq < 1f || Vector2.Dot(Vector2.Normalize(toFake), fwd) >= 0.45f)
                            return true;
                    }
                }
            }
            return false;
        }

        void StepMansionPhantomNanaya(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot, float dt)
        {
            if (victim.IsComboProtected || victim.IsComboAnchored)
            {
                slot.ClearActive(6.0f);
                return;
            }

            slot.Elapsed += dt;
            if (slot.QteKey1Done) slot.QteParry1Age += dt;
            if (slot.QteKey2Done) slot.QteParry2Age += dt;
            var toHero = victim.Position - slot.AnchorStartPos;
            var dir = toHero.LengthSquared() > 1e-4f ? Vector2.Normalize(toHero) : SafeForward(victim);
            var strikeStop = victim.Position - dir * 185f;
            slot.Facing = dir;

            if (slot.Phase == MansionIllusionPhase.Telegraph)
            {
                float u = slot.Duration > 1e-4f ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f) : 1f;
                float easeOut = 1f - (1f - u) * (1f - u);
                slot.AnchorPos = Vector2.Lerp(slot.AnchorStartPos, strikeStop, 0.72f * easeOut);
                if (slot.Elapsed >= slot.Duration)
                {
                    slot.Phase = MansionIllusionPhase.FieldQte;
                    slot.Elapsed = 0f;
                    slot.Duration = slot.QteIsDouble
                        ? TohnoMansionEventState.IllusionPhantomDoubleQteWindow
                        : TohnoMansionEventState.IllusionPhantomQteWindow;
                }
                return;
            }

            if (slot.Phase == MansionIllusionPhase.FieldQte)
            {
                float u = slot.Duration > 1e-4f ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f) : 1f;
                float slowCreep = 0.72f + 0.28f * (1f - (1f - u) * (1f - u));
                slot.AnchorPos = Vector2.Lerp(slot.AnchorStartPos, strikeStop, slowCreep);
                if (slot.Elapsed >= slot.Duration)
                    ev.ResolvePhantomFail(this, victim, slot, QteJudge.Miss);
            }
        }

        void SyncMansionHeartbeatPingSlots(TohnoMansionEventState ev)
        {
            for (int i = ev.HeartbeatPingSlots.Count - 1; i >= 0; i--)
            {
                var slot = ev.HeartbeatPingSlots[i];
                var u = GetUnit(slot.UnitId);
                if (u == null || u.Kind != UnitKind.Hero || u.Id == ev.TriggerUnitId || HasMansionFullVision(u))
                {
                    ev.HeartbeatPingSlots.RemoveAt(i);
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                if (ev.HeartbeatPingSlots.Count >= TohnoMansionEventState.MaxHeartbeatPingSlots) break;
                var u = units[i];
                if (u == null || u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                if (u.Id == ev.TriggerUnitId || HasMansionFullVision(u)) continue;
                if (ev.FindHeartbeatPingSlot(u.Id) != null) continue;
                ev.HeartbeatPingSlots.Add(new MansionHeartbeatPingSlot
                {
                    UnitId = u.Id,
                    Cooldown = ev.NextRange(2.5f, 4.5f),
                });
            }
        }

        void StepMansionHeartbeatPings(TohnoMansionEventState ev, float dt)
        {
            SyncMansionHeartbeatPingSlots(ev);

            for (int i = 0; i < ev.HeartbeatPingSlots.Count; i++)
            {
                var slot = ev.HeartbeatPingSlots[i];
                if (slot.Active)
                {
                    slot.Elapsed += dt;
                    if (slot.Elapsed >= slot.Duration)
                    {
                        slot.ClearActive(ev.NextRange(
                            TohnoMansionEventState.HeartbeatPingIntervalMin,
                            TohnoMansionEventState.HeartbeatPingIntervalMax));
                    }
                    continue;
                }

                var ally = GetUnit(slot.UnitId);
                if (ally == null || !ally.IsAlive || ally.IsHiddenFromMap)
                    continue;

                slot.Cooldown -= dt;
                if (slot.Cooldown > 0f)
                    continue;

                slot.Active = true;
                slot.Elapsed = 0f;
                slot.Duration = TohnoMansionEventState.HeartbeatPingDuration;
                slot.Position = ally.Position;
                slot.Facing = SafeForward(ally);
                slot.PoseHint = (ally.Dash != null || ally.Casting != null)
                    ? (byte)2
                    : ((ally.MoveTarget.HasValue || ally.moveWaypoints.Count > 0) ? (byte)1 : (byte)0);

                EmitEvent(
                    ally.Id,
                    SimEventKind.MansionCue,
                    abilityIndex: ally.Team,
                    position: ally.Position,
                    secondaryId: TohnoMansionEventState.CueAllyHeartbeatPing);
            }
        }
    }
}
