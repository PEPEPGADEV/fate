using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        bool suppressNextEventBriefing;

        /// <summary>
        /// Immediately starts the Round 8 Duel Event (F10 Events tab &amp; test entry point).
        /// Preserves team score/inventories/talents while cleanly entering the Round 8 waiting rooms.
        /// </summary>
        public void StartDuelEventRound(bool showBriefing = true) =>
            StartDuelEventRoundInternal(DuelState.EventRound, showBriefing);

        /// <summary>
        /// Immediately starts the Round 16 Triad Duel Event (F10 Events tab &amp; test entry point;
        /// requires &gt;= 3 heroes per team to enter Triad mode, otherwise falls back to Classic Duel).
        /// </summary>
        public void StartTriadDuelEventRound(bool showBriefing = true) =>
            StartDuelEventRoundInternal(DuelState.RepeatEventRound, showBriefing);

        void StartDuelEventRoundInternal(int targetRound, bool showBriefing)
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ResetMapProps();
            RestoreDuelZoneOverrides();
            StripDuelItems();
            Rounds.EventBriefing.ClearActive();
            Rounds.Duel.EndActive(-1, recordResult: false);
            ClearAllMasterDuelState();
            if (Rounds.PepsimanRace.IsActive)
                CleanupPepsimanRace(keepLastResult: false);
            if (Rounds.AngraMainyu.Active)
                CleanupAngraMainyuEvent();
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.Active = false;
            Rounds.PendingNextRound = false;
            Rounds.MatchWinner = -1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;
            ReturnRoundHeroes();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); }
            }
            Rounds.RoundNumber = targetRound - 1;
            unchecked { Rounds.FreshMatchSeq++; }
            suppressNextEventBriefing = !showBriefing;
            try { StartRound(); }
            finally { suppressNextEventBriefing = false; }
        }

        /// <summary>True when both teams have at least <see cref="DuelState.TriadMinTeamSize"/> round heroes (3v3+).</summary>
        public bool CanStartTriadDuel()
        {
            int team0 = 0, team1 = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                if (u.Team == 0) team0++;
                else if (u.Team == 1) team1++;
            }
            return team0 >= DuelState.TriadMinTeamSize && team1 >= DuelState.TriadMinTeamSize;
        }

        /// <summary>
        /// Claims, swaps, or unclaims a Triad role (<see cref="TriadRole.Head"/>, <see cref="TriadRole.Hands"/>,
        /// or <see cref="TriadRole.Legs"/>) during Round 16 Triad Selection. Cannot steal an already-claimed role.
        /// </summary>
        public bool SelectTriadRole(Unit hero, TriadRole role)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active || !Rounds.Duel.IsTriadSelection) return false;
            if (!IsRoundHero(hero) || !hero.IsAlive || (hero.Team != 0 && hero.Team != 1)) return false;
            if (role > TriadRole.Legs) return false;
            if (role == TriadRole.None)
            {
                if (Rounds.Duel.GetTriadRole(hero) == TriadRole.None) return false;
                Rounds.Duel.ClearTriadRoleOf(hero.Id);
                return true;
            }
            int holder = Rounds.Duel.TriadPilotOf(hero.Team, role);
            if (holder == hero.Id)
            {
                Rounds.Duel.SetTriadPilot(hero.Team, role, -1);
                return true;
            }
            if (holder >= 0 && GetUnit(holder) is Unit current && IsRoundHero(current) && current.IsAlive && current.Team == hero.Team)
                return false;
            Rounds.Duel.ClearTriadRoleOf(hero.Id);
            Rounds.Duel.SetTriadPilot(hero.Team, role, hero.Id);
            return true;
        }

        /// <summary>Opens the authoritative start-of-event briefing pause until all required human heroes confirm.</summary>
        public bool BeginEventBriefing(RoundEventId eventId)
        {
            if (!IsAuthority || !Rounds.Enabled || eventId == RoundEventId.None) return false;
            ulong allHeroes = ComputeRoundHeroMask();
            ulong required = RequiredHumanHeroMask != 0UL ? (RequiredHumanHeroMask & allHeroes) : allHeroes;
            if (required == 0UL) required = allHeroes;
            if (required == 0UL) return false;
            Rounds.EventBriefing.Begin(eventId, required);
            return Rounds.EventBriefing.IsActive;
        }

        /// <summary>Marks <paramref name="hero"/> as ready to play the active event; resumes simulation once all required heroes decide.</summary>
        public bool AcknowledgeEventBriefing(Unit hero)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.EventBriefing.IsActive) return false;
            var ownerHero = hero != null && hero.Kind != UnitKind.Hero ? GetHero(hero) : hero;
            if (ownerHero == null) return false;
            var eventId = Rounds.EventBriefing.EventId;
            if (!Rounds.EventBriefing.Acknowledge(ownerHero.Id, out var resolution)) return false;
            if (resolution == EventBriefingResolution.Skip)
                SkipActiveEventToNormalRound(eventId);
            return true;
        }

        /// <summary>Casts <paramref name="hero"/>'s vote to skip the active event into a normal Fuyuki round (&gt; 50% required).</summary>
        public bool VoteSkipEventBriefing(Unit hero)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.EventBriefing.IsActive) return false;
            var ownerHero = hero != null && hero.Kind != UnitKind.Hero ? GetHero(hero) : hero;
            if (ownerHero == null) return false;
            var eventId = Rounds.EventBriefing.EventId;
            if (!Rounds.EventBriefing.VoteSkip(ownerHero.Id, out var resolution)) return false;
            if (resolution == EventBriefingResolution.Skip)
                SkipActiveEventToNormalRound(eventId);
            return true;
        }

        /// <summary>Updates the connected human-player bitmask so disconnected players never softlock an active event briefing.</summary>
        public bool SyncEventBriefingRequiredMask(ulong connectedHumanMask)
        {
            RequiredHumanHeroMask = connectedHumanMask;
            if (!IsAuthority || !Rounds.Enabled || !Rounds.EventBriefing.IsActive) return false;
            ulong allHeroes = ComputeRoundHeroMask();
            ulong required = connectedHumanMask != 0UL ? (connectedHumanMask & allHeroes) : allHeroes;
            var eventId = Rounds.EventBriefing.EventId;
            if (!Rounds.EventBriefing.SyncRequiredMask(required, out var resolution)) return false;
            if (resolution == EventBriefingResolution.Skip)
                SkipActiveEventToNormalRound(eventId);
            return true;
        }

        void SkipActiveEventToNormalRound(RoundEventId eventId)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;

            sbyte mansionOutcome = -1;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ClearPendingClashOutcomes();
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;

            if (Rounds.Duel.IsActive)
            {
                RestoreDuelZoneOverrides();
                StripDuelItems();
                Rounds.Duel.EndActive(-1, recordResult: false);
                ClearAllMasterDuelState();

                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u)) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a] is IVoidTrialAbility vt && vt.IsVoidTrialActive(u))
                            vt.ExitVoidTrialImmediate(this, u);
                }

                ReturnSkippedEventHeroesToNormalBase();
                RestoreNormalRoundClockAndZone();
                if (!Rounds.BlackMarket.Open)
                    StartBlackMarketAuction();
            }
            else if (Rounds.PepsimanRace.IsActive)
            {
                CleanupPepsimanRace(keepLastResult: false);
                ReturnSkippedEventHeroesToNormalBase();
                RestoreNormalRoundClockAndZone();
                if (!Rounds.BlackMarket.Open)
                    StartBlackMarketAuction();
            }
            else if (Rounds.TohnoMansionEvent.Active)
            {
                int outcome = -1;
                float finalChance = Rounds.TohnoMansionEvent.RolledChancePercent;
                float rollPct = Rounds.TohnoMansionEvent.RollPercent;
                if (RollTohnoMansionSatsujinkiOutcome(out finalChance, out rollPct, out outcome))
                    mansionOutcome = (sbyte)outcome;

                ReturnSkippedEventHeroesToNormalBase();
                NotifyMansionEventEnded(outcome, restarted: false, immediateAwakening: true);
                Rounds.TohnoMansionEvent.EndActive();
                Rounds.TohnoMansionEvent.RolledChancePercent = finalChance;
                Rounds.TohnoMansionEvent.RollPercent = rollPct;
                RestoreNormalRoundClockAndZone();
                if (!Rounds.BlackMarket.Open)
                    StartBlackMarketAuction();
            }
            else if (Rounds.AngraMainyu.Active)
            {
                CleanupAngraMainyuEvent();
                ReturnSkippedEventHeroesToNormalBase();
                RestoreNormalRoundClockAndZone();
                if (!Rounds.BlackMarket.Open)
                    StartBlackMarketAuction();
            }

            Rounds.EventBriefing.RecordSkipped(eventId, mansionOutcome);
            SyncTimeScales();
        }

        void ReturnSkippedEventHeroesToNormalBase()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                u.modifiers.RemoveAll(m => m is DuelHorseMotivationModifier
                    || m is DuelKneeBrokenModifier
                    || m is DuelIntrusionModifier
                    || m is MansionEventHeroModifier
                    || m is PepsimanEventHeroModifier);
                if (!u.IsAlive) continue;
                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                SnapHeroToTeamSpawn(u);
                var toEnemy = Rounds.SpawnOf(1 - u.Team) - u.Position;
                if (toEnemy.LengthSquared() > 1f)
                    Face(u, toEnemy, instant: true);
                u.Health = u.MaxHealth;
                if (u.FindModifier<RoundStartHasteModifier>() == null)
                    ApplyModifier<RoundStartHasteModifier>(u, u, RoundState.RoundStartMoveSpeedDuration);
            }
        }

        void RestoreNormalRoundClockAndZone()
        {
            Rounds.Remaining = RoundState.RoundDuration;
            Rounds.BuyTimeRemaining = Rounds.BuyTimeDuration;
            Rounds.BaseZoneRadius = RoundState.ComputeZoneRadiusForTeamSize(MaxTeamHeroCount());
            Rounds.SelectZoneForCurrentScore();
        }

        /// <summary>Sandbox F10 helper: advances the active Duel event phase (Briefing -&gt; Selection -&gt; Intro -&gt; Fight).</summary>
        public bool SkipDuelEventTimer()
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return false;
            if (Rounds.EventBriefing.IsActive)
            {
                Rounds.EventBriefing.ClearActive();
                return true;
            }
            if (Rounds.Duel.IsSelection)
            {
                if (AnyTeamBlockedByVoidTrial())
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (!IsRoundHero(u)) continue;
                        for (int a = 0; a < u.abilities.Count; a++)
                            if (u.abilities[a] is IVoidTrialAbility vt && vt.IsVoidTrialActive(u))
                                vt.ExitVoidTrialImmediate(this, u);
                    }
                }
                BeginDuelIntro();
                return true;
            }
            if (Rounds.Duel.IsIntro)
            {
                StepDuelIntro(DuelState.IntroDuration);
                return true;
            }
            if (Rounds.Duel.IsFighting && Rounds.ZoneActivationRemaining > 0f)
            {
                Rounds.ZoneActivationRemaining = 0f;
                return true;
            }
            if (Rounds.Duel.IsVoidEscapeHold)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u)) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a] is IVoidTrialAbility vt && vt.IsVoidTrialActive(u))
                            vt.ExitVoidTrialImmediate(this, u);
                }
                EndRound(Rounds.Duel.PendingVoidHoldWinner, Rounds.Duel.PendingVoidHoldReason);
                return true;
            }
            return false;
        }

        ulong ComputeRoundHeroMask()
        {
            ulong mask = 0UL;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && (uint)u.Id < 64u)
                    mask |= 1UL << u.Id;
            }
            return mask;
        }

        /// <summary>
        /// Purchases one of the Pig Merchant ("БОЛЬШИЕ ВЫИГРЫШИ") offerings during Duel Selection (Round 8 &amp; Round 16).
        /// Trained Assassin can be purchased once per team (no buyouts).
        /// </summary>
        public bool BuyDuelOffer(Unit hero, DuelMerchantOffer offer)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active || !Rounds.Duel.IsSelection || Rounds.Duel.IsTriad) return false;
            if (hero == null || hero.Kind != UnitKind.Hero || !hero.IsAlive) return false;
            if (hero.Team != 0 && hero.Team != 1) return false;

            switch (offer)
            {
                case DuelMerchantOffer.HorseMotivation:
                {
                    if (Rounds.Duel.HasHorseBuff(hero.Team)) return false;
                    if (hero.Gold < DuelState.HorseCost) return false;
                    hero.Gold -= DuelState.HorseCost;
                    if (hero.Team == 0) Rounds.Duel.HorseBuff0 = true;
                    else Rounds.Duel.HorseBuff1 = true;
                    return true;
                }
                case DuelMerchantOffer.HorseDisrespect:
                {
                    if (Rounds.Duel.HasHorseDisrespect(hero.Team)) return false;
                    if (hero.Gold < DuelState.HorseCost) return false;
                    hero.Gold -= DuelState.HorseCost;
                    if (hero.Team == 0) Rounds.Duel.HorseDisrespect0 = true;
                    else Rounds.Duel.HorseDisrespect1 = true;
                    return true;
                }
                case DuelMerchantOffer.TrainedAssassin:
                {
                    if (Rounds.Duel.HasAssassin(hero.Team)) return false;
                    if (hero.Gold < DuelState.AssassinCost) return false;
                    hero.Gold -= DuelState.AssassinCost;
                    if (hero.Team == 0) Rounds.Duel.AssassinBought0 = true;
                    else Rounds.Duel.AssassinBought1 = true;
                    return true;
                }
                case DuelMerchantOffer.TagInItem:
                {
                    if (hero.Gold < DuelState.TagInCost) return false;
                    int slot = TryGiveItemToUnit(hero, ItemId.DuelTagIn, 1);
                    if (slot < 0) return false;
                    hero.Gold -= DuelState.TagInCost;
                    return true;
                }
                case DuelMerchantOffer.SquashRain:
                {
                    if (Rounds.Duel.HasBoughtSquashRain(hero.Team)) return false;
                    if (hero.Gold < DuelState.SquashRainCost) return false;
                    int slot = TryGiveItemToUnit(hero, ItemId.DuelSquashRain, 1);
                    if (slot < 0) return false;
                    hero.Gold -= DuelState.SquashRainCost;
                    if (hero.Team == 0) Rounds.Duel.SquashRainBought0 = true;
                    else Rounds.Duel.SquashRainBought1 = true;
                    return true;
                }
                case DuelMerchantOffer.SquashSquad:
                {
                    if (Rounds.Duel.HasBoughtSquashSquad(hero.Team)) return false;
                    if (hero.Gold < DuelState.SquashSquadCost) return false;
                    hero.Gold -= DuelState.SquashSquadCost;
                    if (hero.Team == 0) Rounds.Duel.SquashSquadBought0 = true;
                    else Rounds.Duel.SquashSquadBought1 = true;
                    return true;
                }
                case DuelMerchantOffer.TomatoPack:
                {
                    if (Rounds.Duel.HasBoughtTomato(hero.Id)) return false;
                    if (hero.Gold < DuelState.TomatoCost) return false;
                    int slot = TryGiveItemToUnit(hero, ItemId.DuelTomato, DuelState.TomatoCharges);
                    if (slot < 0) return false;
                    hero.Gold -= DuelState.TomatoCost;
                    Rounds.Duel.MarkTomatoBought(hero.Id);
                    return true;
                }
                case DuelMerchantOffer.BigBob:
                {
                    if (Rounds.Duel.HasBoughtBigBob(hero.Team)) return false;
                    if (hero.Gold < DuelState.BigBobCost) return false;
                    hero.Gold -= DuelState.BigBobCost;
                    if (hero.Team == 0) Rounds.Duel.BigBobBought0 = true;
                    else Rounds.Duel.BigBobBought1 = true;
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// Places or tops up a gold bet at the Pig Merchant ("БОЛЬШИЕ ВЫИГРЫШИ") during Duel Selection.
        /// Deducts gold immediately; pays 2× stake on the chosen team's victory (1× refund on draw).
        /// </summary>
        public bool PlaceDuelBet(Unit hero, int targetTeam, int amount)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active || !Rounds.Duel.IsSelection || Rounds.Duel.IsTriad) return false;
            if (hero == null || hero.Kind != UnitKind.Hero || !hero.IsAlive) return false;
            if (hero.Team != 0 && hero.Team != 1) return false;
            if (targetTeam != 0 && targetTeam != 1) return false;
            if (amount <= 0) return false;

            int stake = Math.Min(amount, hero.Gold);
            if (stake <= 0) return false;
            if (!Rounds.Duel.AddOrIncreaseBet(hero.Id, (sbyte)targetTeam, stake)) return false;
            hero.Gold -= stake;
            return true;
        }

        int TryGiveItemToUnit(Unit hero, ItemId id, ushort charges)
        {
            int slot = FindItemPlacementSlot(hero, id, charges, projected: false, preferMain: true, allowStash: true, out bool merge);
            if (slot < 0) return -1;
            if (merge)
            {
                hero.inventory[slot].Charges = (ushort)(hero.inventory[slot].Charges + charges);
            }
            else
            {
                hero.inventory[slot] = new ItemSlot
                {
                    Id = id,
                    Charges = charges,
                    CooldownRemaining = SharedCooldownRemaining(hero, id),
                };
            }
            return slot;
        }

        void BeginDuelEventSelection()
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;

            if (Rounds.Duel.SavedNormalHasCaptureZone < 0)
                Rounds.Duel.SavedNormalHasCaptureZone = Rounds.HasCaptureZone ? (sbyte)1 : (sbyte)0;
            if (Rounds.Duel.SavedNormalZoneActivationDuration < 0f)
                Rounds.Duel.SavedNormalZoneActivationDuration = Rounds.ZoneActivationDuration;
            if (Rounds.Duel.SavedNormalZoneRadius < 0f)
                Rounds.Duel.SavedNormalZoneRadius = Rounds.BaseZoneRadius;

            StripDuelItems();

            Rounds.BuyTimeRemaining = 0f;
            Rounds.HasCaptureZone = true;
            Rounds.ZoneCenter = Nav != null && Nav.IsLoaded
                ? Nav.NearestFree(MapNavGrid.DuelArenaCenter, MapNavGrid.ZoneDuel)
                : MapNavGrid.DuelArenaCenter;
            Rounds.BaseZoneRadius = DuelState.ZoneRadius;
            Rounds.ZoneActivationDuration = DuelState.ZoneActivationDelay;
            Rounds.ZoneActivationRemaining = DuelState.ZoneActivationDelay;
            Rounds.ZoneColumn = -1;
            Rounds.ZoneRow = -1;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;

            bool isTriad = Rounds.RoundNumber == DuelState.RepeatEventRound && CanStartTriadDuel();
            Rounds.Duel.BeginSelection(DuelState.SelectionDuration, isTriad ? DuelMode.Triad : DuelMode.Classic);
            ClearAllMasterDuelState();

            bool isFirstEventRound = Rounds.RoundNumber == DuelState.EventRound;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                u.modifiers.RemoveAll(m => m is RoundStartHasteModifier || m is DuelHorseMotivationModifier || m is DuelKneeBrokenModifier || m is DuelIntrusionModifier);
                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                bool enteredVoid = false;
                if (isFirstEventRound && u.IsAlive)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                    {
                        if (u.abilities[a] is IVoidTrialAbility vt && vt.TryEnterRound8Event(this, u))
                        {
                            enteredVoid = true;
                            break;
                        }
                    }
                }
                if (enteredVoid) continue;
                SnapHeroToDuelLobby(u);
                var towardSeal = MapNavGrid.DuelLobbySealCenter(u.Team) - u.Position;
                Face(u, towardSeal.LengthSquared() > 1f ? towardSeal : new Vector2(u.Team == 1 ? -1f : 1f, 0f), instant: true);
            }

            UpdateDuelSealCandidates();
            if (!suppressNextEventBriefing)
                BeginEventBriefing(isTriad ? RoundEventId.Round16TriadDuel : RoundEventId.Round8Duel);
            SyncTimeScales();
        }

        void StepDuelSelection(float globalDt)
        {
            UpdateDuelSealCandidates();
            float next = Rounds.Duel.SelectionRemaining - globalDt <= Epsilon
                ? 0f
                : Rounds.Duel.SelectionRemaining - globalDt;
            // If a team's only alive hero is still inside a personal Round 8 Void Trial, hold Duel start cleanly until they return.
            if (next < 1.0f && AnyTeamBlockedByVoidTrial())
                next = 1.0f;
            Rounds.Duel.SelectionRemaining = next;
            if (Rounds.Duel.SelectionRemaining <= Epsilon)
                BeginDuelIntro();
        }

        bool AnyTeamBlockedByVoidTrial()
        {
            for (int team = 0; team < 2; team++)
            {
                bool hasVoid = false;
                bool hasOther = false;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u) || u.Team != team || !u.IsAlive) continue;
                    if (IsInVoidTrial(u)) hasVoid = true;
                    else hasOther = true;
                }
                if (hasVoid && !hasOther) return true;
            }
            return false;
        }

        internal void ReturnHeroToDuelLobbyFromVoid(Unit hero, Vector2? overridePos = null, Vector2? overrideFacing = null)
        {
            if (hero == null || !hero.IsAlive) return;
            if (overridePos.HasValue)
            {
                var dest = ClampToDuelLobbyBox(hero.Team, overridePos.Value);
                if (Nav != null && Nav.IsLoaded)
                    dest = Nav.NearestFree(dest, MapNavGrid.DuelLobbyZone(hero.Team));
                dest = FindClearSpace(hero, dest);
                MasterCore.SnapUnit(this, hero, dest);
            }
            else
            {
                SnapHeroToDuelLobby(hero);
            }
            var dir = overrideFacing.HasValue && overrideFacing.Value.LengthSquared() > 1e-4f
                ? overrideFacing.Value
                : MapNavGrid.DuelLobbySealCenter(hero.Team) - hero.Position;
            Face(hero, dir.LengthSquared() > 1f ? dir : new Vector2(hero.Team == 1 ? -1f : 1f, 0f), instant: true);
            if (Rounds.Duel.IsSelection) UpdateDuelSealCandidates();
        }

        bool AnyAliveHeroInVoidTrial()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && u.IsAlive && IsInVoidTrial(u))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns the first alive round hero on <paramref name="team"/> currently inside a Void Mansion trial
        /// (optionally excluding <paramref name="excludeUnitId"/>), or null if none.
        /// </summary>
        public Unit FindTeamVoidMansionHero(int team, int excludeUnitId = -1)
        {
            if (team != 0 && team != 1) return null;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || u.Team != team || !u.IsAlive || u.Id == excludeUnitId) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a] is IVoidTrialAbility vt
                        && vt.TryGetVoidTrialState(u, out var st)
                        && st.Active
                        && MapNavGrid.IsInsideMansionBounds(st.ArenaCenter.X, st.ArenaCenter.Y, 64f))
                    {
                        return u;
                    }
                }
            }
            return null;
        }

        void BeginDuelVoidEscapeHold(int winner, RoundEndReason reason)
        {
            projectiles.Clear();
            ClearPendingClashOutcomes();
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.HasCaptureZone = false;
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
                if (!IsRoundHero(u) || IsInVoidTrial(u)) continue;
                ForceEndHeroCombos(u);
                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                u.MoveTarget = null;
                u.moveWaypoints.Clear();
                u.ClearBufferedOrders();
            }

            Rounds.Duel.BeginVoidEscapeHold(winner, reason, DuelState.VoidEscapeHoldDuration);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || !u.IsAlive) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IVoidTrialAbility vt && vt.IsVoidTrialActive(u))
                        vt.OnRound8DuelFinished(this, u, DuelState.VoidEscapeHoldDuration);
            }
            SyncTimeScales();
        }

        void StepDuelVoidEscapeHold(float globalDt)
        {
            _ = globalDt;
            bool anyInVoid = false;
            float maxRem = 0f;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || !u.IsAlive) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a] is IVoidTrialAbility vt && vt.TryGetVoidEscapeRemaining(u, out float rem))
                    {
                        anyInVoid = true;
                        if (rem > maxRem) maxRem = rem;
                    }
                }
            }
            Rounds.Duel.VoidHoldRemaining = maxRem;
            if (!anyInVoid)
                EndRound(Rounds.Duel.PendingVoidHoldWinner, Rounds.Duel.PendingVoidHoldReason);
        }

        void BeginDuelIntro()
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;

            UpdateDuelSealCandidates();
            int duelist0Id = Rounds.Duel.Candidate0Id >= 0 ? Rounds.Duel.Candidate0Id : PickRandomTeamHeroId(0);
            int duelist1Id = Rounds.Duel.Candidate1Id >= 0 ? Rounds.Duel.Candidate1Id : PickRandomTeamHeroId(1);

            Rounds.Duel.BeginIntro(duelist0Id, duelist1Id, DuelState.IntroDuration);
            ClearAllMasterDuelState();

            Rounds.Remaining = RoundState.RoundDuration;
            Rounds.ZoneActivationRemaining = DuelState.ZoneActivationDelay;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.Team0HadDeath = false;
            Rounds.Team1HadDeath = false;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                if (u.Casting != null) CancelCast(u, startCooldown: false);
                for (int a = 0; a < u.abilities.Count; a++)
                    u.abilities[a].OnRoundReturn(this, u);
                if (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand)
                    MasterCore.ReturnToHolding(this, u);
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || IsInVoidTrial(u)) continue;
                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                u.MoveTarget = null;
                u.moveWaypoints.Clear();
                u.Health = u.MaxHealth;
            }

            if (duelist0Id >= 0 && GetUnit(duelist0Id) is Unit d0)
                SnapDuelistToArena(d0, 0);
            if (duelist1Id >= 0 && GetUnit(duelist1Id) is Unit d1)
                SnapDuelistToArena(d1, 1);

            if (Rounds.Duel.IsTriad)
            {
                FinalizeTriadRolesForTeam(0, duelist0Id);
                FinalizeTriadRolesForTeam(1, duelist1Id);
                var c0 = duelist1Id >= 0 && GetUnit(duelist1Id) is Unit enemy1 ? enemy1.Position : DuelState.ArenaSpawnOf(1);
                var c1 = duelist0Id >= 0 && GetUnit(duelist0Id) is Unit enemy0 ? enemy0.Position : DuelState.ArenaSpawnOf(0);
                Rounds.Duel.SetTriadCursor(0, c0, -1);
                Rounds.Duel.SetTriadCursor(1, c1, -1);
            }

            SyncTimeScales();
        }

        void FinalizeTriadRolesForTeam(int team, int duelistId)
        {
            var claimed = new HashSet<int>();
            TriadRole[] roles = { TriadRole.Head, TriadRole.Hands, TriadRole.Legs };
            for (int r = 0; r < roles.Length; r++)
            {
                int id = Rounds.Duel.TriadPilotOf(team, roles[r]);
                if (id >= 0 && GetUnit(id) is Unit u && IsRoundHero(u) && u.Team == team && u.IsAlive && !claimed.Contains(id))
                    claimed.Add(id);
                else
                    Rounds.Duel.SetTriadPilot(team, roles[r], -1);
            }

            var pool = new List<int>(6);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || u.Team != team || !u.IsAlive || claimed.Contains(u.Id)) continue;
                pool.Add(u.Id);
            }

            // Collect missing roles and assign them randomly; if the chosen Duelist hero hasn't claimed a role yet,
            // guarantee they receive one of the missing roles first (picked uniformly among missing roles).
            var missing = new List<TriadRole>(3);
            for (int r = 0; r < roles.Length; r++)
                if (Rounds.Duel.TriadPilotOf(team, roles[r]) < 0)
                    missing.Add(roles[r]);

            int duelistPoolIdx = duelistId >= 0 ? pool.IndexOf(duelistId) : -1;
            if (duelistPoolIdx >= 0 && missing.Count > 0)
            {
                int mIdx = Rounds.NextRandomInt(missing.Count);
                Rounds.Duel.SetTriadPilot(team, missing[mIdx], duelistId);
                missing.RemoveAt(mIdx);
                pool.RemoveAt(duelistPoolIdx);
            }

            for (int m = 0; m < missing.Count && pool.Count > 0; m++)
            {
                int pick = Rounds.NextRandomInt(pool.Count);
                Rounds.Duel.SetTriadPilot(team, missing[m], pool[pick]);
                pool.RemoveAt(pick);
            }
        }

        void StepDuelIntro(float globalDt)
        {
            Rounds.Duel.IntroRemaining = Rounds.Duel.IntroRemaining - globalDt <= Epsilon
                ? 0f
                : Rounds.Duel.IntroRemaining - globalDt;

            float elapsed = DuelState.IntroDuration - Rounds.Duel.IntroRemaining;

            // 1. Motivating Horse (+15 stats) & Disrespect Horse (-15 stats on enemy) cues (full 60 s starts once Fighting begins).
            if (!Rounds.Duel.IntroHorseEmitted && elapsed >= DuelState.IntroHorseCueElapsed)
            {
                Rounds.Duel.IntroHorseEmitted = true;
                for (int team = 0; team < 2; team++)
                {
                    if (Rounds.Duel.HasHorseBuff(team))
                    {
                        var duelist = GetUnit(Rounds.Duel.DuelistOf(team));
                        if (duelist != null && duelist.IsAlive)
                        {
                            ApplyModifier<DuelHorseMotivationModifier>(duelist, duelist, DuelState.HorseBuffDuration + Rounds.Duel.IntroRemaining, bypassInvulnerability: true);
                            EmitEvent(duelist.Id, SimEventKind.DuelCue, position: duelist.Position, secondaryId: DuelState.CueHorseSpawn);
                        }
                    }
                    if (Rounds.Duel.HasHorseDisrespect(team))
                    {
                        var enemyDuelist = GetUnit(Rounds.Duel.DuelistOf(1 - team));
                        if (enemyDuelist != null && enemyDuelist.IsAlive)
                        {
                            ApplyModifier<DuelHorseDisrespectModifier>(enemyDuelist, enemyDuelist, DuelState.HorseBuffDuration + Rounds.Duel.IntroRemaining, bypassInvulnerability: true);
                            EmitEvent(enemyDuelist.Id, SimEventKind.DuelCue, position: enemyDuelist.Position, secondaryId: DuelState.CueHorseDisrespectSpawn);
                        }
                    }
                }
            }

            // 2. Trained Assassin (Li Shuwen) appears behind each targeted enemy duelist (once per team).
            if (!Rounds.Duel.IntroAssassinAppearEmitted && elapsed >= DuelState.IntroAssassinAppearElapsed)
            {
                Rounds.Duel.IntroAssassinAppearEmitted = true;
                for (int team = 0; team < 2; team++)
                {
                    if (!Rounds.Duel.HasAssassin(team)) continue;
                    var victim = GetUnit(Rounds.Duel.DuelistOf(1 - team));
                    if (victim != null && victim.IsAlive)
                        EmitEvent(victim.Id, SimEventKind.DuelCue, position: victim.Position, secondaryId: DuelState.CueAssassinAppear);
                }
            }

            // 3. Trained Assassin lands T one-inch knee-breaker (-50 flat MS + vision for full 30 s once Fighting begins).
            if (!Rounds.Duel.IntroAssassinHitEmitted && elapsed >= DuelState.IntroAssassinHitElapsed)
            {
                Rounds.Duel.IntroAssassinHitEmitted = true;
                for (int team = 0; team < 2; team++)
                {
                    if (!Rounds.Duel.HasAssassin(team)) continue;
                    var victim = GetUnit(Rounds.Duel.DuelistOf(1 - team));
                    if (victim != null && victim.IsAlive)
                    {
                        ApplyModifier<DuelKneeBrokenModifier>(victim, victim, DuelState.AssassinSlowDuration + Rounds.Duel.IntroRemaining, bypassInvulnerability: true);
                        EmitEvent(victim.Id, SimEventKind.DuelCue, position: victim.Position, secondaryId: DuelState.CueAssassinHit);
                    }
                }
            }

            if (Rounds.Duel.IntroRemaining <= Epsilon)
                BeginDuelFight();
        }

        void UpdateDuelSealCandidates()
        {
            Rounds.Duel.Candidate0Id = FindSealCandidateId(0);
            Rounds.Duel.Candidate1Id = FindSealCandidateId(1);
        }

        int FindSealCandidateId(int team)
        {
            var seal = MapNavGrid.DuelLobbySealCenter(team);
            float maxR2 = DuelState.SealRadius * DuelState.SealRadius;
            int bestId = -1;
            float bestDist2 = float.PositiveInfinity;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || u.Team != team || !u.IsAlive || IsInVoidTrial(u)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, seal);
                if (d2 > maxR2) continue;
                if (bestId < 0 || d2 < bestDist2 - 1e-3f || (MathF.Abs(d2 - bestDist2) <= 1e-3f && u.Id < bestId))
                {
                    bestId = u.Id;
                    bestDist2 = d2;
                }
            }
            return bestId;
        }

        int PickRandomTeamHeroId(int team)
        {
            var pool = new List<int>(4);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && u.Team == team && u.IsAlive && !IsInVoidTrial(u))
                    pool.Add(u.Id);
            }
            if (pool.Count == 0) return -1;
            return pool[Rounds.NextRandomInt(pool.Count)];
        }

        void BeginDuelFight()
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;

            int duelist0Id = Rounds.Duel.Duelist0Id;
            int duelist1Id = Rounds.Duel.Duelist1Id;
            Rounds.Duel.BeginFight(duelist0Id, duelist1Id);
            if (Rounds.Duel.IsTriad)
            {
                uint seed = unchecked((uint)(Tick * 2654435761L) ^ ((uint)(duelist0Id + 17) * 2246822519u) ^ ((uint)(duelist1Id + 31) * 3266489917u) ^ 0x7A1AD301u);
                Rounds.Duel.ResetTriadFightMalfunctions(seed);
            }
            ClearAllMasterDuelState();

            Rounds.Remaining = RoundState.RoundDuration;
            Rounds.ZoneActivationRemaining = DuelState.ZoneActivationDelay;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.Team0HadDeath = false;
            Rounds.Team1HadDeath = false;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;

            // Ensure full 60 s / 30 s durations run from the exact start of Fighting.
            for (int team = 0; team < 2; team++)
            {
                var d = GetUnit(Rounds.Duel.DuelistOf(team));
                if (d == null) continue;
                if (DuelHorseMotivationModifier.Of(d) is DuelHorseMotivationModifier hm)
                    hm.Remaining = DuelState.HorseBuffDuration;
                if (DuelHorseDisrespectModifier.Of(d) is DuelHorseDisrespectModifier hd)
                    hd.Remaining = DuelState.HorseBuffDuration;
                if (DuelKneeBrokenModifier.Of(d) is DuelKneeBrokenModifier kb)
                    kb.Remaining = DuelState.AssassinSlowDuration;

                // Auto-spawn "Кабачковая братва" (8 allied Squashes guarding the capture zone for 30 s) at fight start!
                if (Rounds.Duel.HasBoughtSquashSquad(team) && d.IsAlive)
                    SpawnDuelSquashSquadForTeam(d);

                // Auto-spawn "Большой Боб" (giant persistent hopping Squash for the whole arena fight) at fight start!
                if (Rounds.Duel.HasBoughtBigBob(team) && d.IsAlive)
                    SpawnDuelBigBobForTeam(d);
            }

            int cueUnitId = duelist0Id >= 0 ? duelist0Id : (duelist1Id >= 0 ? duelist1Id : 0);
            if (units.Count > cueUnitId)
                EmitEvent(cueUnitId, SimEventKind.DuelCue, abilityIndex: Rounds.Duel.IsTriad ? 1 : 0, position: MapNavGrid.DuelArenaCenter, secondaryId: DuelState.CueFightStart);

            SyncTimeScales();
        }

        internal bool ExecuteDuelTagIn(Unit ally, int slot)
        {
            if (!IsAuthority) return false;
            if (!Rounds.Duel.IsFighting || !IsBenchedInDuel(ally)) return false;
            var duelist = GetUnit(Rounds.Duel.DuelistOf(ally.Team));
            if (duelist == null || !duelist.IsAlive) return false;

            var fromPos = ally.Position;
            ConsumeItemCharge(ally, slot, ItemId.DuelTagIn, DuelState.TagInTeamCooldown);

            // Put 15 s cooldown on all OTHER allied heroes' Tag-In copies (enemies unaffected).
            StartTeamItemCooldown(ally, ItemId.DuelTagIn, DuelState.TagInTeamCooldown);

            // Teleport immediately beside our Duelist inside ZoneDuel, facing the enemy Duelist.
            var enemy = GetUnit(Rounds.Duel.DuelistOf(1 - ally.Team));
            var toEnemy = enemy != null && enemy.IsAlive
                ? enemy.Position - duelist.Position
                : new Vector2(ally.Team == 0 ? 1f : -1f, 0f);
            if (toEnemy.LengthSquared() < 1e-4f) toEnemy = new Vector2(ally.Team == 0 ? 1f : -1f, 0f);
            toEnemy = Vector2.Normalize(toEnemy);
            var side = new Vector2(-toEnemy.Y, toEnemy.X);
            var desired = duelist.Position + side * 165f + toEnemy * 80f;
            if (Nav != null && Nav.IsLoaded)
                desired = Nav.NearestFree(desired, MapNavGrid.ZoneDuel);
            else
                desired = ClampBlink(duelist.Position, desired);
            desired = FindClearSpace(ally, desired);

            CancelHeroActiveState(ally, cancelCastWithCooldown: false);
            MasterCore.SnapUnit(this, ally, desired);
            Face(ally, toEnemy, instant: true);
            ApplyModifier<DuelIntrusionModifier>(ally, ally, DuelState.TagInDuration);
            EmitEvent(ally.Id, SimEventKind.Blink, position: fromPos);
            EmitEvent(ally.Id, SimEventKind.ItemUse, (int)ItemId.DuelTagIn, position: desired);
            return true;
        }

        internal void ReturnIntrudingDuelAlly(Unit ally)
        {
            if (!IsAuthority || ally == null || !ally.IsAlive || !Rounds.Duel.IsActive) return;
            if (Rounds.Duel.IsDuelist(ally)) return;
            var fromPos = ally.Position;
            CancelHeroActiveState(ally, cancelCastWithCooldown: false);
            SnapHeroToDuelLobby(ally);
            EmitEvent(ally.Id, SimEventKind.DuelCue, position: fromPos, secondaryId: DuelState.CueTagInReturn);
        }

        internal bool ExecuteDuelSquashRain(Unit caster, int slot)
        {
            if (!IsAuthority) return false;
            if (!Rounds.Duel.IsFighting || caster == null || (caster.Team != 0 && caster.Team != 1)) return false;

            ConsumeItemCharge(caster, slot, ItemId.DuelSquashRain, 0f);
            if (caster.Team == 0)
            {
                Rounds.Duel.SquashRainRemaining0 = DuelState.SquashRainDuration;
                Rounds.Duel.SquashRainSpawnTimer0 = 0f;
                Rounds.Duel.SquashRainOwnerUnitId0 = caster.Id;
            }
            else
            {
                Rounds.Duel.SquashRainRemaining1 = DuelState.SquashRainDuration;
                Rounds.Duel.SquashRainSpawnTimer1 = 0f;
                Rounds.Duel.SquashRainOwnerUnitId1 = caster.Id;
            }
            Rounds.Duel.SquashRainRngState ^= unchecked((uint)(Tick * 2654435761L + (caster.Id + 1) * 1013904223L));
            EmitEvent(caster.Id, SimEventKind.ItemUse, (int)ItemId.DuelSquashRain, position: MapNavGrid.DuelArenaCenter);
            SpawnDuelSkySquash(caster.Team, caster);
            return true;
        }

        /// <summary>
        /// Purely cosmetic tomato throw from the cavern stands onto the duel arena.
        /// Consumes 1 charge and emits a one-shot DuelCue with zero damage, zero projectiles,
        /// zero clashes, zero invisibility break, and zero enemy cast-reaction triggers.
        /// </summary>
        internal bool ExecuteDuelTomato(Unit caster, int slot, Vector2 point)
        {
            if (!IsAuthority) return false;
            if (!Rounds.Duel.IsFighting || caster == null || (caster.Team != 0 && caster.Team != 1)) return false;

            var target = ClampPointToDuelArena(point);
            ConsumeItemCharge(caster, slot, ItemId.DuelTomato, DuelState.TomatoCooldown);
            EmitEvent(caster.Id, SimEventKind.DuelCue, position: target, secondaryId: DuelState.CueTomatoThrow);
            return true;
        }

        void SpawnDuelBigBobForTeam(Unit owner)
        {
            if (!IsAuthority || owner == null || (owner.Team != 0 && owner.Team != 1)) return;
            var enemy = GetUnit(Rounds.Duel.DuelistOf(1 - owner.Team));
            var toEnemy = enemy != null && enemy.IsAlive && TryDirection(owner.Position, enemy.Position, out var d, out _)
                ? d
                : new Vector2(owner.Team == 0 ? 1f : -1f, 0f);
            var side = new Vector2(-toEnemy.Y, toEnemy.X);
            var target = ClampPointToDuelArena(
                owner.Position + toEnemy * DuelState.BigBobSpawnForwardOffset + side * DuelState.BigBobSpawnSideOffset);
            if (Nav != null && Nav.IsLoaded)
                target = Nav.NearestFree(target, MapNavGrid.ZoneDuel);

            var squash = SpawnOrReuseStrashilkaUnit(owner, Loadouts.Squash, target);
            var faceDir = enemy != null && enemy.IsAlive && TryDirection(target, enemy.Position, out var fd, out _)
                ? fd
                : toEnemy;
            Face(squash, faceDir, instant: true);
            SquashAbility.Of(squash)?.ArmBigBob(squash, target, DuelState.BigBobIntroFallDuration);
            EmitEvent(owner.Id, SimEventKind.ItemUse, (int)ItemId.DuelBigBob, position: target);
        }

        static Vector2 ClampPointToDuelArena(Vector2 point)
        {
            var center = MapNavGrid.DuelArenaCenter;
            if (float.IsNaN(point.X) || float.IsNaN(point.Y) || point == default)
                return center;
            float rx = Math.Max(1f, MapNavGrid.DuelArenaWalkRadiusX - 120f);
            float ry = Math.Max(1f, MapNavGrid.DuelArenaWalkRadiusY - 120f);
            float dx = point.X - center.X;
            float dy = point.Y - center.Y;
            float normSq = (dx / rx) * (dx / rx) + (dy / ry) * (dy / ry);
            if (normSq <= 1f) return point;
            float inv = 1f / MathF.Sqrt(normSq);
            return new Vector2(center.X + dx * inv, center.Y + dy * inv);
        }

        void SpawnDuelSquashSquadForTeam(Unit owner)
        {
            if (!IsAuthority || owner == null) return;
            var center = MapNavGrid.DuelArenaCenter;
            int count = DuelState.SquashSquadCount;
            float ringR = DuelState.SquashSquadRingRadius;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * (MathF.PI * 2f);
                var outward = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                var pos = center + outward * ringR;
                if (Nav != null && Nav.IsLoaded)
                    pos = Nav.NearestFree(pos, MapNavGrid.ZoneDuel);
                var squash = SpawnOrReuseStrashilkaUnit(owner, Loadouts.Squash, pos);
                Face(squash, outward, instant: true);
                SquashAbility.Of(squash)?.Arm(squash, DuelState.SquashSquadDuration);
            }
            EmitEvent(owner.Id, SimEventKind.ItemUse, (int)ItemId.DuelSquashSquad, position: center);
        }

        void StepDuelSquashRain(float globalDt)
        {
            if (!IsAuthority || !Rounds.Duel.IsFighting) return;
            StepTeamSquashRain(0, globalDt);
            StepTeamSquashRain(1, globalDt);
        }

        void StepTriadDuelMalfunctions(float globalDt)
        {
            if (!IsAuthority || !Rounds.Duel.IsTriadFighting || !(globalDt > 0f)) return;
            Rounds.Duel.TriadFightElapsed = MathF.Min(3600f, Rounds.Duel.TriadFightElapsed + globalDt);
            if (Rounds.Duel.TriadMalfunctionCooldown0 > 0f)
                Rounds.Duel.TriadMalfunctionCooldown0 = MathF.Max(0f, Rounds.Duel.TriadMalfunctionCooldown0 - globalDt);
            if (Rounds.Duel.TriadMalfunctionCooldown1 > 0f)
                Rounds.Duel.TriadMalfunctionCooldown1 = MathF.Max(0f, Rounds.Duel.TriadMalfunctionCooldown1 - globalDt);
        }

        internal void OnTriadDuelistTookDamage(Unit victim, Unit source, float dealt, bool isDoT)
        {
            if (!IsAuthority || !Rounds.Duel.IsTriadFighting || victim == null || !victim.IsAlive
                || victim.Kind != UnitKind.Hero || !Rounds.Duel.IsDuelist(victim))
                return;
            if (source == null || !AreHostile(source, victim) || dealt < DuelState.TriadMalfunctionMinDamage)
                return;
            int team = victim.Team;
            if (team != 0 && team != 1) return;
            float cd = team == 0 ? Rounds.Duel.TriadMalfunctionCooldown0 : Rounds.Duel.TriadMalfunctionCooldown1;
            if (cd > Epsilon) return;

            var active = Rounds.Duel.TriadMalfunctionsOf(team);
            Span<TriadMalfunction> unbroken = stackalloc TriadMalfunction[3];
            int unbrokenCount = 0;
            if ((active & TriadMalfunction.HandsGunDamaged) == 0) unbroken[unbrokenCount++] = TriadMalfunction.HandsGunDamaged;
            if ((active & TriadMalfunction.LegsControlsBroken) == 0) unbroken[unbrokenCount++] = TriadMalfunction.LegsControlsBroken;
            if ((active & TriadMalfunction.HeadConcussed) == 0) unbroken[unbrokenCount++] = TriadMalfunction.HeadConcussed;
            if (unbrokenCount == 0) return;

            float chance = DuelState.ComputeTriadMalfunctionChance(Rounds.Duel.TriadFightElapsed);
            if (isDoT) chance *= DuelState.TriadMalfunctionDotScale;
            if (Rounds.Duel.NextTriadMalfunctionRandom01() >= chance) return;

            var chosen = unbroken[(int)(Rounds.Duel.NextTriadMalfunctionRandom() % (uint)unbrokenCount)];
            ApplyTriadMalfunctionInternal(team, chosen, victim);
        }

        internal bool TryTriggerTriadMalfunction(int team, TriadMalfunction malfunction)
        {
            if (!IsAuthority || !Rounds.Duel.IsTriadFighting || (team != 0 && team != 1) || !DuelState.IsSingleMalfunction(malfunction))
                return false;
            if (Rounds.Duel.HasTriadMalfunction(team, malfunction)) return false;
            var duelist = GetUnit(Rounds.Duel.DuelistOf(team));
            if (duelist == null || !duelist.IsAlive) return false;
            return ApplyTriadMalfunctionInternal(team, malfunction, duelist);
        }

        bool ApplyTriadMalfunctionInternal(int team, TriadMalfunction malfunction, Unit duelist)
        {
            if (team == 0)
            {
                Rounds.Duel.TriadMalfunctions0 |= malfunction;
                Rounds.Duel.TriadMalfunctionCooldown0 = DuelState.TriadMalfunctionIcd;
                if (malfunction == TriadMalfunction.HeadConcussed)
                {
                    byte next = unchecked((byte)(Rounds.Duel.TriadHeadScrambleSeq0 + 1));
                    Rounds.Duel.TriadHeadScrambleSeq0 = next == 0 ? (byte)1 : next;
                }
            }
            else
            {
                Rounds.Duel.TriadMalfunctions1 |= malfunction;
                Rounds.Duel.TriadMalfunctionCooldown1 = DuelState.TriadMalfunctionIcd;
                if (malfunction == TriadMalfunction.HeadConcussed)
                {
                    byte next = unchecked((byte)(Rounds.Duel.TriadHeadScrambleSeq1 + 1));
                    Rounds.Duel.TriadHeadScrambleSeq1 = next == 0 ? (byte)1 : next;
                }
            }

            short cue = malfunction switch
            {
                TriadMalfunction.HandsGunDamaged => DuelState.CueTriadHandsDamaged,
                TriadMalfunction.LegsControlsBroken => DuelState.CueTriadLegsBroken,
                _ => DuelState.CueTriadHeadConcussed,
            };
            EmitEvent(duelist.Id, SimEventKind.DuelCue, abilityIndex: team, position: duelist.Position, secondaryId: cue);
            return true;
        }

        /// <summary>
        /// Repairs a single active Triad crew/module malfunction on <paramref name="actor"/>'s team.
        /// Authoritatively restricted to the team's <see cref="TriadRole.Head"/> pilot during Triad Fighting.
        /// </summary>
        public bool RepairTriadMalfunction(Unit actor, TriadMalfunction malfunction)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active || !Rounds.Duel.IsTriadFighting) return false;
            var hero = actor != null && actor.Kind != UnitKind.Hero ? GetHero(actor) : actor;
            if (hero == null || (hero.Team != 0 && hero.Team != 1)) return false;
            if (Rounds.Duel.GetTriadRole(hero) != TriadRole.Head) return false;
            if (!DuelState.IsSingleMalfunction(malfunction)) return false;
            int team = hero.Team;
            if (!Rounds.Duel.HasTriadMalfunction(team, malfunction)) return false;
            var duelist = GetUnit(Rounds.Duel.DuelistOf(team));
            if (duelist == null || !duelist.IsAlive) return false;

            if (team == 0)
            {
                Rounds.Duel.TriadMalfunctions0 &= ~malfunction;
                Rounds.Duel.TriadMalfunctionCooldown0 = MathF.Max(Rounds.Duel.TriadMalfunctionCooldown0, DuelState.TriadMalfunctionPostRepairGrace);
            }
            else
            {
                Rounds.Duel.TriadMalfunctions1 &= ~malfunction;
                Rounds.Duel.TriadMalfunctionCooldown1 = MathF.Max(Rounds.Duel.TriadMalfunctionCooldown1, DuelState.TriadMalfunctionPostRepairGrace);
            }

            int packed = (team << 4) | (int)malfunction;
            EmitEvent(duelist.Id, SimEventKind.DuelCue, abilityIndex: packed, position: duelist.Position, secondaryId: DuelState.CueTriadRepaired);
            return true;
        }

        void StepTeamSquashRain(int team, float globalDt)
        {
            float rem = team == 0 ? Rounds.Duel.SquashRainRemaining0 : Rounds.Duel.SquashRainRemaining1;
            if (rem <= 0f) return;

            rem = rem - globalDt <= Epsilon ? 0f : rem - globalDt;
            float timer = (team == 0 ? Rounds.Duel.SquashRainSpawnTimer0 : Rounds.Duel.SquashRainSpawnTimer1) + globalDt;

            while (rem > 0f && timer >= DuelState.SquashRainSpawnInterval)
            {
                timer -= DuelState.SquashRainSpawnInterval;
                int ownerId = team == 0 ? Rounds.Duel.SquashRainOwnerUnitId0 : Rounds.Duel.SquashRainOwnerUnitId1;
                var owner = GetUnit(ownerId) ?? GetUnit(Rounds.Duel.DuelistOf(team));
                if (owner != null)
                    SpawnDuelSkySquash(team, owner);
            }

            if (team == 0)
            {
                Rounds.Duel.SquashRainRemaining0 = rem;
                Rounds.Duel.SquashRainSpawnTimer0 = rem > 0f ? timer : 0f;
            }
            else
            {
                Rounds.Duel.SquashRainRemaining1 = rem;
                Rounds.Duel.SquashRainSpawnTimer1 = rem > 0f ? timer : 0f;
            }
        }

        void SpawnDuelSkySquash(int team, Unit owner)
        {
            var center = MapNavGrid.DuelArenaCenter;
            var enemy = GetUnit(Rounds.Duel.DuelistOf(1 - team));
            bool preferNearEnemy = enemy != null && enemy.IsAlive && Rounds.Duel.NextRainRandom01() < 0.55f;
            float minSep2 = DuelState.SquashRainMinSeparation * DuelState.SquashRainMinSeparation;
            float ellipseRx = Math.Max(100f, MapNavGrid.DuelArenaWalkRadiusX - 380f);
            float ellipseRy = Math.Max(100f, MapNavGrid.DuelArenaWalkRadiusY - 380f);

            Vector2 bestPos = center;
            float bestMinD2 = -1f;
            const int MaxAttempts = 16;
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                Vector2 cand;
                if (preferNearEnemy && attempt < 8)
                {
                    float angle = Rounds.Duel.NextRainRandom01() * MathF.PI * 2f;
                    float dist = 120f + MathF.Sqrt(Rounds.Duel.NextRainRandom01()) * 720f;
                    cand = enemy.Position + new Vector2(MathF.Cos(angle) * dist, MathF.Sin(angle) * dist);
                }
                else
                {
                    float angle = Rounds.Duel.NextRainRandom01() * MathF.PI * 2f;
                    float rad = MathF.Sqrt(Rounds.Duel.NextRainRandom01());
                    cand = center + new Vector2(MathF.Cos(angle) * ellipseRx * rad, MathF.Sin(angle) * ellipseRy * rad);
                }

                cand = ClampPointToDuelArena(cand);
                if (Nav != null && Nav.IsLoaded)
                    cand = Nav.NearestFree(cand, MapNavGrid.ZoneDuel);

                float nearestSquashD2 = NearestActiveSquashDistSq(cand);
                if (nearestSquashD2 >= minSep2)
                {
                    bestPos = cand;
                    bestMinD2 = nearestSquashD2;
                    break;
                }
                if (nearestSquashD2 > bestMinD2)
                {
                    bestMinD2 = nearestSquashD2;
                    bestPos = cand;
                }
            }

            var squash = SpawnOrReuseStrashilkaUnit(owner, Loadouts.Squash, bestPos);
            float faceAngle = Rounds.Duel.NextRainRandom01() * MathF.PI * 2f;
            Face(squash, new Vector2(MathF.Cos(faceAngle), MathF.Sin(faceAngle)), instant: true);
            SquashAbility.Of(squash)?.ArmFallingFromSky(squash, bestPos, DuelState.SquashRainFallDuration);
        }

        float NearestActiveSquashDistSq(Vector2 point)
        {
            float minD2 = float.PositiveInfinity;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq != null && sq.IsPrivateHallucination) continue;
                float d2 = Vector2.DistanceSquared(u.Position, point);
                if (d2 < minD2) minD2 = d2;
                if (sq != null && sq.Stage != SquashStage.Idle)
                {
                    float ld2 = Vector2.DistanceSquared(sq.LandPosition, point);
                    if (ld2 < minD2) minD2 = ld2;
                }
            }
            return minD2;
        }

        internal void StripDuelItems()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                for (int s = 0; s < u.inventory.Length; s++)
                    if (ItemCatalog.IsDuelExclusiveItem(u.inventory[s].Id)) u.inventory[s].Clear();
                ClearDuelItemCooldown(u, ItemId.DuelTagIn);
                ClearDuelItemCooldown(u, ItemId.DuelSquashRain);
                ClearDuelItemCooldown(u, ItemId.DuelSquashSquad);
                ClearDuelItemCooldown(u, ItemId.DuelTomato);
                ClearDuelItemCooldown(u, ItemId.DuelBigBob);
                if (ItemCatalog.IsDuelExclusiveItem(u.PendingItemId))
                    u.ClearPendingItem();
            }
        }

        static void ClearDuelItemCooldown(Unit u, ItemId id)
        {
            if ((int)id < u.itemCooldowns.Length)
                u.itemCooldowns[(int)id] = 0f;
        }

        internal Vector2 ComputeDuelLobbySpawn(Unit hero)
        {
            int slot = 0;
            int total = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (!IsRoundHero(units[i]) || units[i].Team != hero.Team) continue;
                if (units[i].Id < hero.Id) slot++;
                total++;
            }
            float yOffset = (slot - (total - 1) * 0.5f) * 140f;
            var dest = DuelState.LobbySpawnOriginOf(hero.Team) + new Vector2(0f, yOffset);
            dest = ClampToDuelLobbyBox(hero.Team, dest);
            if (Nav != null && Nav.IsLoaded)
                dest = Nav.NearestFree(dest, MapNavGrid.DuelLobbyZone(hero.Team));
            return FindClearSpace(hero, dest);
        }

        void SnapHeroToDuelLobby(Unit hero) => MasterCore.SnapUnit(this, hero, ComputeDuelLobbySpawn(hero));

        void SnapDuelistToArena(Unit hero, int team)
        {
            var dest = DuelState.ArenaSpawnOf(team);
            if (Nav != null && Nav.IsLoaded)
                dest = Nav.NearestFree(dest, MapNavGrid.ZoneDuel);
            dest = FindClearSpace(hero, dest);
            MasterCore.SnapUnit(this, hero, dest);
            Face(hero, new Vector2(team == 1 ? -1f : 1f, 0f), instant: true);
        }

        void RestoreDuelZoneOverrides()
        {
            if (Rounds.Duel.SavedNormalHasCaptureZone >= 0)
            {
                Rounds.HasCaptureZone = Rounds.Duel.SavedNormalHasCaptureZone != 0;
                Rounds.Duel.SavedNormalHasCaptureZone = -1;
            }
            if (Rounds.Duel.SavedNormalZoneActivationDuration >= 0f)
            {
                Rounds.ZoneActivationDuration = Rounds.Duel.SavedNormalZoneActivationDuration;
                Rounds.Duel.SavedNormalZoneActivationDuration = -1f;
            }
            if (Rounds.Duel.SavedNormalZoneRadius > 0f)
            {
                Rounds.BaseZoneRadius = Rounds.Duel.SavedNormalZoneRadius;
                Rounds.Duel.SavedNormalZoneRadius = -1f;
            }
        }

        void FinishDuelOnRoundEnd(int winner)
        {
            if (!Rounds.Duel.IsActive) return;

            bool wasFighting = Rounds.Duel.IsFighting || Rounds.Duel.IsVoidEscapeHold;
            int winnerDuelistId = wasFighting && (winner == 0 || winner == 1)
                ? Rounds.Duel.DuelistOf(winner)
                : -1;

            // Pay out Pig Merchant bets before EndActive clears them (2× payout on win, 1× refund on draw).
            if (wasFighting && Rounds.Duel.Bets.Count > 0)
            {
                for (int i = 0; i < Rounds.Duel.Bets.Count; i++)
                {
                    var bet = Rounds.Duel.Bets[i];
                    var bettor = GetUnit(bet.UnitId);
                    if (bettor == null || bet.Amount <= 0) continue;
                    if (winner == 0 || winner == 1)
                    {
                        if (bet.TargetTeam == winner)
                        {
                            long payout = (long)bet.Amount * DuelState.BetPayoutMultiplier;
                            bettor.Gold = (int)Math.Min(int.MaxValue, (long)bettor.Gold + payout);
                            EmitEvent(bettor.Id, SimEventKind.DuelCue, position: bettor.Position, secondaryId: DuelState.CueBetWon);
                        }
                    }
                    else
                    {
                        // Draw: refund original stake.
                        bettor.Gold = (int)Math.Min(int.MaxValue, (long)bettor.Gold + bet.Amount);
                    }
                }
            }

            RestoreDuelZoneOverrides();
            StripDuelItems();
            ClearAllMasterDuelState();
            Rounds.EventBriefing.ClearActive();
            Rounds.Duel.EndActive(winnerDuelistId, recordResult: wasFighting);

            if (winnerDuelistId >= 0 && GetUnit(winnerDuelistId) is Unit winnerDuelist
                && TalentCatalog.HasManualNodesInTier(winnerDuelist.Loadout, TalentTier.Yellow))
            {
                AddTalentCurrency(winnerDuelist, TalentTier.Yellow, 1);
            }
        }

        internal Vector2 ResolveNearestInCurrentZone(Vector2 origin, Vector2 desired)
        {
            if (Nav == null || !Nav.IsLoaded)
                return Rounds.Duel.IsActive ? ClampBlink(origin, desired) : desired;
            byte zone = Nav.ZoneId(origin.X, origin.Y);
            if (zone == MapNavGrid.ZoneOutside)
                zone = MapNavGrid.ZoneArena;
            return Nav.NearestFree(desired, zone);
        }
    }
}
