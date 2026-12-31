using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public RoundState Rounds { get; } = new RoundState();
        bool carryingVoidTrialAcrossRound;

        internal bool ShouldCarryVoidTrialAcrossRound(Unit hero) =>
            carryingVoidTrialAcrossRound && hero != null && hero.IsAlive && IsInVoidTrial(hero);

        public static bool IsRoundHero(Unit u) =>
            u != null && u.Kind == UnitKind.Hero && !string.IsNullOrEmpty(u.Loadout) && (u.Team == 0 || u.Team == 1);

        /// <summary>Starts the round system with team spawns and dynamic (5x3) or fixed capture zone.</summary>
        public void StartMatch(
            Vector2 team0Spawn,
            Vector2 team1Spawn,
            Vector2? captureZoneCenter = null,
            bool startRoundImmediately = true,
            float buyTime = 0f,
            IReadOnlyList<Vector2> captureZoneGrid = null,
            float zoneActivationDelay = RoundState.DefaultZoneActivationDelay,
            uint? zoneRngSeed = null)
        {
            if (!IsAuthority) return;
            carryingVoidTrialAcrossRound = false;
            byte prevSeq = Rounds.FreshMatchSeq;
            Rounds.Reset();
            SyncSakuraCount();
            Rounds.FreshMatchSeq = unchecked((byte)(prevSeq + 1));
            Rounds.Enabled = true;
            Rounds.BuyTimeDuration = float.IsFinite(buyTime) ? Math.Clamp(buyTime, 0f, 60f) : 0f;
            Rounds.Team0Spawn = team0Spawn;
            Rounds.Team1Spawn = team1Spawn;
            if (zoneRngSeed.HasValue) Rounds.SeedZoneRng(zoneRngSeed.Value);
            Rounds.ConfigureCaptureZone(team0Spawn, team1Spawn, captureZoneCenter, captureZoneGrid, Nav, zoneActivationDelay);
            Rounds.BaseZoneRadius = RoundState.ComputeZoneRadiusForTeamSize(MaxTeamHeroCount());

            UpdateMasterHoldingOrigins();
            if (startRoundImmediately) StartRound();
        }

        int MaxTeamHeroCount()
        {
            int t0 = 0, t1 = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                if (u.Team == 0) t0++;
                else if (u.Team == 1) t1++;
            }
            return Math.Max(t0, t1);
        }

        void UpdateMasterHoldingOrigins()
        {
            if (!Rounds.Enabled) return;
            int slot0 = 0, slot1 = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                int slot = u.Team == 1 ? slot1++ : slot0++;
                var origin = MasterHoldingOrigin(slot, u.Team);
                if (MasterCoreAbility.Of(u) is MasterCoreAbility core)
                {
                    core.HoldingPosition = origin;
                    if (u.MasterState == MasterState.Parked) MasterCore.SnapUnit(this, u, origin);
                }
            }
        }

        internal Vector2 MasterHoldingOrigin(int slot, int team)
        {
            if (!Rounds.Enabled) return MasterCore.HoldingOrigin(slot, team);
            var basePos = Rounds.SpawnOf(team) + new Vector2(0f, -250f);
            return basePos + new Vector2((slot % 5) * 64f, (slot / 5) * 64f);
        }

        /// <summary>Begins the next round: +2500 gold, reset once-per-round skills, restore full HP &amp; grant round-start haste, reset Masters, Grail shards at round 6.</summary>
        public void StartRound()
        {
            if (!IsAuthority || !Rounds.Enabled || Rounds.MatchEnded) return;
            projectiles.Clear();
            ResetMapProps();
            Rounds.PendingNextRound = false;
            Rounds.RoundNumber++;
            Rounds.Active = true;
            Rounds.Remaining = RoundState.RoundDuration;
            Rounds.BuyTimeRemaining = Rounds.BuyTimeDuration;
            Rounds.Team0HadDeath = false;
            Rounds.Team1HadDeath = false;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ResetOvertime();
            Rounds.BaseZoneRadius = RoundState.ComputeZoneRadiusForTeamSize(MaxTeamHeroCount());
            Rounds.SelectZoneForCurrentScore();
            ClearPendingClashOutcomes();

            PrepareRoundHeroes();
            OnRoundStart();
            carryingVoidTrialAcrossRound = false;
            OnHolyGrailRound(Rounds.RoundNumber);
            if (forceNextAngraMainyu)
            {
                StartBlackMarketAuction();
                BeginAngraMainyuEvent();
            }
            else if (DuelState.IsEventRound(Rounds.RoundNumber))
            {
                ResolveBlackMarketAuction();
                BeginDuelEventSelection();
            }
            else if (forceNextPepsimanRace || ShouldTriggerPepsimanRaceRound())
            {
                StartBlackMarketAuction();
                BeginPepsimanRaceEvent();
            }
            else if (TryEnterTohnoMansionRound())
            {
                StartBlackMarketAuction();
            }
            else if (ShouldTriggerAngraMainyuRound())
            {
                StartBlackMarketAuction();
                BeginAngraMainyuEvent();
            }
            else
            {
                StartBlackMarketAuction();
            }
        }

        /// <summary>Restarts the current round (test control): revives dead heroes and resets round timer/zone without changing score.</summary>
        public void RestartRound()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ClearPendingClashOutcomes();
            ResetMapProps();
            Rounds.Active = false;
            Rounds.PendingNextRound = false;
            Rounds.MatchWinner = -1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ResetOvertime();
            if (Rounds.Duel.IsActive)
            {
                RestoreDuelZoneOverrides();
                StripDuelItems();
                Rounds.Duel.EndActive(-1, recordResult: false);
                ClearAllMasterDuelState();
            }
            if (Rounds.PepsimanRace.IsActive)
                CleanupPepsimanRace(keepLastResult: false);
            if (Rounds.TohnoMansionEvent.Active)
            {
                NotifyMansionEventEnded(-1, restarted: true);
                Rounds.TohnoMansionEvent.EndActive();
            }
            if (Rounds.AngraMainyu.Active)
                CleanupAngraMainyuEvent();
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.EventBriefing.ClearActive();
            ReturnRoundHeroes();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); }
            }
            if (Rounds.RoundNumber > 0) Rounds.RoundNumber--;
            unchecked { Rounds.FreshMatchSeq++; }
            StartRound();
        }

        /// <summary>Resets round 1 cleanly when the first opponent connects before any score or round 2.</summary>
        public void ResetFirstRoundForMatchStart()
        {
            if (!IsAuthority || !Rounds.Enabled || Rounds.RoundNumber > 1 || Rounds.Team0Score > 0 || Rounds.Team1Score > 0)
                return;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ResetMapProps();
            Rounds.BlackMarket.Reset();
            Rounds.Duel.Reset();
            Rounds.EventBriefing.Reset();
            CleanupPepsimanRace(keepLastResult: false);
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.PepsimanRace.Reset();
            Rounds.TohnoMansionEvent.Reset();
            CleanupAngraMainyuEvent();
            Rounds.AngraMainyu.Reset();
            SyncSakuraCount();
            Rounds.NoTimeLimit = false;
            Rounds.ResetWardStock();
            ResetAllUnitsForFreshMatch();
            Rounds.RoundNumber = 0;
            unchecked { Rounds.FreshMatchSeq++; }
            StartRound();
        }

        void ResetHeroForFreshMatch(Unit u, bool clearInventory)
        {
            ForceEndHeroCombos(u);
            u.Gold = 0;
            u.GrailShards = 0;
            u.GrailBoonsMask = 0;
            u.ClearTalents();
            u.Kills = 0;
            u.Deaths = 0;
            u.Assists = 0;
            u.RoundDamageDealt = 0f;
            u.TotalDamageDealt = 0f;
            u.ZoneContestSeconds = 0f;
            u.LastDamagedTick = -1;
            u.LastDamageSourceHeroId = -1;
            u.LastDamageAbilityCode = -1;
            u.recentDamageTicks.Clear();
            u.ClearDeathRecap();
            u.RoundRevivePending = false;
            u.AttackWardId = -1;
            u.WardAttackCooldown = 0f;
            u.AttackSwingRemaining = 0f;
            u.LastAttackTick = -1;
            for (int s = 0; s < u.inventory.Length; s++)
            {
                if (clearInventory) u.inventory[s].Clear();
                else if (!u.inventory[s].IsEmpty) u.inventory[s].CooldownRemaining = 0f;
            }
            u.ClearItemCooldowns();
            if (clearInventory && Loadouts.HeroKey(u.Loadout) is string heroKey && HeroData.HasHero(heroKey))
            {
                var kv = HeroData.Hero(heroKey);
                u.BaseStrength = Kv1.Float(kv, "AttributeBaseStrength", 0f);
                u.BaseAgility = Kv1.Float(kv, "AttributeBaseAgility", 0f);
                u.BaseIntelligence = Kv1.Float(kv, "AttributeBaseIntelligence", 0f);
            }
            u.Health = u.MaxHealth;
            if (!clearInventory) RestoreInventoryOrder(u);
            u.modifiers.Clear();
            u.Casting = null;
            u.Dash = null;
            u.Knockback = null;
            u.MoveTarget = null;
            u.LockRemaining = 0f;
            u.BaseTimeScale = 1f;
            u.ClearAllChannelMultipliers();
            u.ClearBufferedOrders();
            u.ClearPendingItem();
            u.ClearPendingCast();
            u.PressLag = 0;
            foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.LastCastTick = -1; a.LastCastTargetId = -1; a.ResetSnapshotState(); }
            ResetOncePerRound(u);
            SnapHeroToTeamSpawn(u);
        }

        public bool AddRoundWin(int team)
        {
            if (!IsAuthority || !Rounds.Enabled || (team != 0 && team != 1)) return false;
            if (team == 0) Rounds.Team0Score++;
            else Rounds.Team1Score++;
            if (Rounds.ScoreOf(team) >= RoundState.RoundWinTarget)
            {
                Rounds.MatchWinner = team;
                Rounds.Active = false;
                Rounds.PendingNextRound = false;
                if (Rounds.BlackMarket.Open) ResolveBlackMarketAuction();
            }
            return true;
        }

        public void EndRound(int winner, RoundEndReason reason = RoundEndReason.Forced)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;

            bool mansionActive = Rounds.TohnoMansionEvent.Active;
            int mansionOutcome = -1;
            if (mansionActive)
            {
                if (reason == RoundEndReason.MansionSurvived)
                    mansionOutcome = 1;
                else if (reason == RoundEndReason.MansionDefeat)
                    mansionOutcome = 0;
                else if (reason == RoundEndReason.Forced)
                {
                    if (winner >= 0 && winner == Rounds.TohnoMansionEvent.TriggerTeam)
                        mansionOutcome = 1;
                    else if (winner == 0 || winner == 1)
                        mansionOutcome = 0;
                }
                else
                {
                    bool trigWon = winner >= 0 && winner == Rounds.TohnoMansionEvent.TriggerTeam;
                    mansionOutcome = trigWon ? 1 : 0;
                    reason = trigWon ? RoundEndReason.MansionSurvived : RoundEndReason.MansionDefeat;
                }
                // Round 10 Mansion FFA awards no team round score; it decides Tohno's 3rd-route evolution only.
                winner = -1;
            }

            if (reason != RoundEndReason.Forced)
            {
                if (!mansionActive && winner != 0 && winner != 1 && IsDrawForbiddenThisRound())
                {
                    winner = ResolveNoDrawWinner(mutualWipe: reason == RoundEndReason.MutualWipeDraw);
                    if (reason == RoundEndReason.MutualWipeDraw) reason = RoundEndReason.Elimination;
                    else if (reason == RoundEndReason.TimeoutDraw) reason = RoundEndReason.TimeoutZone;
                }

                if (Rounds.Duel.IsFighting && AnyAliveHeroInVoidTrial())
                {
                    bool willEndMatch = (winner == 0 || winner == 1) && (Rounds.ScoreOf(winner) + 1 >= RoundState.RoundWinTarget);
                    if (!willEndMatch)
                    {
                        carryingVoidTrialAcrossRound = true;
                        for (int i = 0; i < units.Count; i++)
                        {
                            var u = units[i];
                            if (!IsRoundHero(u) || !u.IsAlive) continue;
                            for (int a = 0; a < u.abilities.Count; a++)
                                if (u.abilities[a] is IVoidTrialAbility vt && vt.IsVoidTrialActive(u))
                                    vt.OnRound8DuelFinished(this, u, DuelState.VoidEscapeHoldDuration);
                        }
                    }
                }

                if (mansionActive && !Rounds.TohnoMansionEvent.FinaleActive
                    && TryBeginTohnoMansionFinale(mansionOutcome > 0, reason))
                {
                    return;
                }
            }

            projectiles.Clear();
            ClearPendingClashOutcomes();
            Rounds.Active = false;
            Rounds.BuyTimeRemaining = 0f;
            Rounds.LastEndReason = reason;
            Rounds.LastRoundWinner = (winner == 0 || winner == 1) ? (sbyte)winner : (sbyte)-1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.ResetOvertime();

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    u.abilities[a].OnRoundEnded(this, u, winner);
            }

            FinishDuelOnRoundEnd(winner);
            if (Rounds.PepsimanRace.IsActive)
                FinishPepsimanEventOnRoundEnd(winner);
            if (Rounds.TohnoMansionEvent.Active)
            {
                if (reason != RoundEndReason.Forced && Rounds.TohnoMansionEvent.WinnerUnitId >= 0
                    && GetUnit(Rounds.TohnoMansionEvent.WinnerUnitId) is Unit mansionWinner
                    && mansionWinner.Kind == UnitKind.Hero && !mansionWinner.HasItem(ItemId.Nanatsuyoru))
                {
                    TryAddItem(mansionWinner, ItemId.Nanatsuyoru, preferMain: true, out _, allowStash: true);
                }
                NotifyMansionEventEnded(mansionOutcome);
                Rounds.TohnoMansionEvent.EndActive();
            }
            if (Rounds.AngraMainyu.Active)
                CleanupAngraMainyuEvent();
            CleanupActiveBigPepsiCansOnRoundReset();
            ReturnRoundHeroes();

            bool matchEnded = false;
            if (winner == 0 || winner == 1)
            {
                GrantRoundWinGold(winner);
                GrantLostRoundWhiteTalents(1 - winner);
                AddRoundWin(winner);
                matchEnded = Rounds.MatchEnded;
            }

            if (!matchEnded)
                Rounds.PendingNextRound = true;
        }

        public void Rematch()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ClearPendingClashOutcomes();
            Rounds.Active = false;
            Rounds.PendingNextRound = false;
            Rounds.Team0Score = 0;
            Rounds.Team1Score = 0;
            Rounds.MatchWinner = -1;
            Rounds.LastEndReason = RoundEndReason.None;
            Rounds.LastRoundWinner = -1;
            Rounds.RoundNumber = 0;
            Rounds.BuyTimeRemaining = 0f;
            unchecked { Rounds.FreshMatchSeq++; }
            Rounds.Team0HadDeath = false;
            Rounds.Team1HadDeath = false;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.ResetOvertime();
            Rounds.BlackMarket.Reset();
            Rounds.Duel.Reset();
            Rounds.EventBriefing.Reset();
            CleanupPepsimanRace(keepLastResult: false);
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.PepsimanRace.Reset();
            Rounds.TohnoMansionEvent.Reset();
            CleanupAngraMainyuEvent();
            Rounds.AngraMainyu.Reset();
            SyncSakuraCount();
            Rounds.NoTimeLimit = false;
            Rounds.ResetWardStock();

            ResetAllUnitsForFreshMatch();
            StartRound();
        }

        void ResetAllUnitsForFreshMatch()
        {
            Rounds.ClearPendingContracts();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy || u.Kind == UnitKind.Objective)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Knockback = null;
                    u.Casting = null;
                    u.LockRemaining = 0f;
                    u.ClearBufferedOrders();
                    u.ClearPendingCast();
                    u.Health = 0f;
                    u.modifiers.Clear();
                    foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.ResetSnapshotState(); }
                    continue;
                }
                if (u.Kind == UnitKind.Master)
                {
                    if (u.Casting != null) CancelCast(u, startCooldown: false);
                    MasterCore.StopMasterActions(this, u);
                    u.modifiers.Clear();
                    u.MasterUpgraded = MasterCore.IsUpgradedByDefault(u.Loadout);
                    u.MasterEmpowered = false;
                    u.MasterState = MasterState.Parked;
                    u.MasterIsLenCat = false;
                    u.MasterCastFacingLocked = false;
                    u.MasterMaxMana = MasterCore.MaxManaForRound(u.Loadout, 1, masterUpgraded: u.MasterUpgraded);
                    u.MasterMana = u.MasterMaxMana;
                    u.Health = u.MaxHealth;
                    u.BaseTimeScale = 1f;
                    u.ClearAllChannelMultipliers();
                    u.LastDamagedTick = -1;
                    foreach (var a in u.abilities)
                    {
                        a.CooldownRemaining = a is ManaRestoreAbility ? a.Cooldown : 0f;
                        a.ResetSnapshotState();
                    }
                    continue;
                }
                if (IsRoundHero(u)) ResetHeroForFreshMatch(u, clearInventory: true);
            }

            UpdateMasterHoldingOrigins();
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Master)
                {
                    SyncZelretchSword(units[i]);
                    ShiroEvolution.Sync(this, units[i]);
                    LenPassive.Sync(this, units[i]);
                }
            SyncTimeScales();
        }

        void GrantRoundWinGold(int winningTeam)
        {
            if (!IsAuthority || (winningTeam != 0 && winningTeam != 1)) return;
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero) || hero.Team != winningTeam) continue;
                hero.Gold = Math.Min(MaxHeroGold, hero.Gold + ComputeGoldGain(hero, RoundState.RoundWinGold));
            }
        }

        void PrepareRoundHeroes()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero)) continue;
                hero.Gold = Math.Min(MaxHeroGold, hero.Gold + ComputeGoldGain(hero, RoundState.RoundGold));
                hero.RoundDamageDealt = 0f;
                hero.LastDamageSourceHeroId = -1;
                hero.LastDamageAbilityCode = -1;
                hero.recentDamageTicks.Clear();
                hero.ClearRollingDamageLog();
                ResetOncePerRound(hero);
                if (Rounds.RoundNumber > 1)
                {
                    RestoreInventoryOrder(hero);
                    hero.modifiers.RemoveAll(m => !m.SurvivesRoundReset || m is DanteClockModifier || m is ContractModifier);
                }
                else
                    hero.modifiers.RemoveAll(m => m is ContractModifier);
                bool keepVoid = ShouldCarryVoidTrialAcrossRound(hero);
                hero.RoundRevivePending = false;
                hero.BaseTimeScale = 1f;
                hero.ClearAllChannelMultipliers();
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                if (!keepVoid)
                {
                    hero.ClearPendingItem();
                    hero.ClearPendingCast();
                    hero.ClearBufferedOrders();
                    if (hero.Casting != null) CancelCast(hero, startCooldown: false);
                    if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);
                    hero.Knockback = null;
                    hero.MoveTarget = null;
                    hero.LockRemaining = 0f;
                }
                for (int a = 0; a < hero.abilities.Count; a++)
                    hero.abilities[a].OnRoundReset(this, hero);
                bool wasDead = !hero.IsAlive;
                hero.Health = hero.MaxHealth;
                if (wasDead && !keepVoid)
                {
                    hero.Casting = null;
                    hero.Dash = null;
                    hero.Knockback = null;
                    hero.MoveTarget = null;
                    hero.LockRemaining = 0f;
                    hero.ClearPendingItem();
                    hero.ClearPendingCast();
                    SnapHeroToTeamSpawn(hero);
                }
                if (!keepVoid)
                    ApplyModifier<RoundStartHasteModifier>(hero, hero, RoundState.RoundStartMoveSpeedDuration);
            }
            ActivatePendingContracts();
        }

        void ActivatePendingContracts()
        {
            var pending = Rounds.PendingContracts;
            if (pending.Count == 0) return;
            for (int i = 0; i < pending.Count; i++)
            {
                var pc = pending[i];
                var caster = GetUnit(pc.CasterUnitId);
                var target = GetUnit(pc.TargetUnitId);
                if (caster == null || target == null || caster.Kind != UnitKind.Hero || target.Kind != UnitKind.Hero || caster.Team == target.Team)
                    continue;
                if (ContractModifier.FindPartnerLink(caster, target.Id) != null)
                    continue;
                float allyMult = ItemCatalog.ContractAllyDamageMultiplier;
                caster.modifiers.Add(new ContractModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = 1f,
                    PartnerUnitId = target.Id,
                    PartnerTeam = target.Team,
                    IsInitiator = true,
                    AllyDamageMultiplier = allyMult,
                });
                target.modifiers.Add(new ContractModifier
                {
                    Parent = target,
                    Caster = caster,
                    Remaining = 1f,
                    PartnerUnitId = caster.Id,
                    PartnerTeam = caster.Team,
                    IsInitiator = false,
                    AllyDamageMultiplier = allyMult,
                });
                EmitEvent(caster.Id, SimEventKind.ItemEffect, (int)ItemId.Contract, position: caster.Position);
                EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.Contract, position: target.Position);
            }
            Rounds.ClearPendingContracts();
        }

        void ReturnRoundHeroes()
        {
            // Clear non-hero entities and end Master abilities (e.g. LenSnowstorm) first without
            // teleporting duelists back to mid-map origins, then snap every living hero to team spawn.
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy || u.Kind == UnitKind.Objective)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Knockback = null;
                    u.Casting = null;
                    u.LockRemaining = 0f;
                    u.ClearBufferedOrders();
                    u.ClearPendingCast();
                    u.Health = 0f;
                    u.modifiers.Clear();
                    foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.ResetSnapshotState(); }
                    continue;
                }
                if (u.Kind == UnitKind.Master)
                {
                    if (u.Casting != null) CancelCast(u, startCooldown: false);
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].OnRoundReturn(this, u);
                    if (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand)
                        MasterCore.ReturnToHolding(this, u);
                }
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                bool keepVoid = ShouldCarryVoidTrialAcrossRound(u);
                RestoreInventoryOrder(u);
                u.modifiers.RemoveAll(m => !m.SurvivesRoundReset || m is DanteClockModifier || m is ContractModifier);
                for (int a = 0; a < u.abilities.Count; a++)
                    u.abilities[a].OnRoundReset(this, u);
                u.RoundRevivePending = false;
                u.BaseTimeScale = 1f;
                u.ClearAllChannelMultipliers();
                if (!u.IsAlive) continue;
                if (keepVoid)
                {
                    u.Health = u.MaxHealth;
                    continue;
                }
                ForceEndHeroCombos(u);

                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                SnapHeroToTeamSpawn(u);
                u.Health = u.MaxHealth;
            }
            SyncTimeScales();
        }

        internal Vector2 ComputeTeamBaseSpawn(Unit hero)
        {
            int slot = 0;
            for (int i = 0; i < units.Count; i++)
                if (IsRoundHero(units[i]) && units[i].Team == hero.Team && units[i].Id < hero.Id) slot++;
            var basePos = Rounds.SpawnOf(hero.Team);
            Vector2 offset = slot switch
            {
                0 => Vector2.Zero,
                1 => new Vector2(-90f, 0f),
                2 => new Vector2(90f, 0f),
                _ => new Vector2(((slot - 3) % 3 - 1) * 90f, ((slot - 3) / 3 + 1) * 90f),
            };
            var dest = basePos + offset;
            if (Nav != null && Nav.IsLoaded) dest = Nav.NearestFree(dest, MapNavGrid.ZoneArena);
            return FindClearSpace(hero, dest);
        }

        void SnapHeroToTeamSpawn(Unit hero) => MasterCore.SnapUnit(this, hero, ComputeTeamBaseSpawn(hero));

        public void ForceEndHeroCombos(Unit hero)
        {
            if (hero == null) return;
            for (int i = 0; i < hero.abilities.Count; i++)
                hero.abilities[i].ForceEndCombo(this, hero);
        }

        public void ResetOncePerRound(Unit hero)
        {
            if (hero == null) return;
            for (int i = 0; i < hero.abilities.Count; i++)
                hero.abilities[i].ResetRoundUsage();
        }

        bool HasRoundEndBlocker()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                if (Rounds.Duel.IsFighting && !Rounds.Duel.IsDuelist(u)) continue;
                if (u.BlocksRoundEnd) return true;
            }
            return false;
        }

        bool IsTeamDefeated(int team)
        {
            if (Rounds.Duel.IsPreFight || IsCombatFrozenByRoundEvent || Rounds.TohnoMansionEvent.Active) return false;
            if (Rounds.Duel.IsFighting)
            {
                int duelistId = Rounds.Duel.DuelistOf(team);
                if (duelistId < 0) return false;
                var duelist = GetUnit(duelistId);
                return duelist == null || (!duelist.IsAlive && !duelist.RoundRevivePending);
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsRoundHero(u) && u.Team == team && (u.IsAlive || u.RoundRevivePending))
                    return false;
            }
            return true;
        }

        void NotifyRoundHeroKilled(Unit killed)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active || !IsRoundHero(killed)) return;
            if (Rounds.Duel.IsPreFight || IsCombatFrozenByRoundEvent || Rounds.TohnoMansionEvent.Active) return;
            if (Rounds.Duel.IsFighting && !Rounds.Duel.IsDuelist(killed)) return;
            int team = killed.Team;
            if (team == 0) Rounds.Team0HadDeath = true;
            else if (team == 1) Rounds.Team1HadDeath = true;
            else return;

            if (Rounds.AngraMainyu.Active && Rounds.AngraMainyu.BossAlive) return;
            if (!IsTeamDefeated(team)) return;
            if (team == 0) Rounds.DefeatRemaining0 = RoundState.DefeatConfirmDuration;
            else Rounds.DefeatRemaining1 = RoundState.DefeatConfirmDuration;
        }

        void StepRound()
        {
            if (!Rounds.Enabled)
            {
                if (Rounds.AngraMainyu.Active)
                    StepAngraMainyuEvent(TickDt * GlobalTimeScale);
                return;
            }
            if (!IsAuthority)
            {
                if (Rounds.Active)
                {
                    float clientDt = TickDt * GlobalTimeScale;
                    if (Rounds.Duel.IsSelection && Rounds.Duel.SelectionRemaining > 0f)
                    {
                        Rounds.Duel.SelectionRemaining = Rounds.Duel.SelectionRemaining - clientDt <= Epsilon
                            ? 0f : Rounds.Duel.SelectionRemaining - clientDt;
                    }
                    else if (Rounds.Duel.IsIntro && Rounds.Duel.IntroRemaining > 0f)
                    {
                        Rounds.Duel.IntroRemaining = Rounds.Duel.IntroRemaining - clientDt <= Epsilon
                            ? 0f : Rounds.Duel.IntroRemaining - clientDt;
                    }
                    else if (Rounds.Duel.IsVoidEscapeHold && Rounds.Duel.VoidHoldRemaining > 0f)
                    {
                        Rounds.Duel.VoidHoldRemaining = Rounds.Duel.VoidHoldRemaining - clientDt <= Epsilon
                            ? 0f : Rounds.Duel.VoidHoldRemaining - clientDt;
                    }
                    else if (Rounds.TohnoMansionEvent.Active && Rounds.TohnoMansionEvent.FinaleActive)
                    {
                        Rounds.TohnoMansionEvent.FinaleElapsed = MathF.Min(
                            Rounds.TohnoMansionEvent.FinaleDuration,
                            Rounds.TohnoMansionEvent.FinaleElapsed + clientDt);
                    }
                    else if (Rounds.BuyTimeRemaining > 0f)
                    {
                        Rounds.BuyTimeRemaining = Rounds.BuyTimeRemaining - clientDt <= Epsilon
                            ? 0f : Rounds.BuyTimeRemaining - clientDt;
                    }
                    else if (Rounds.AngraMainyu.Active)
                    {
                        StepAngraMainyuEvent(clientDt);
                    }
                }
                return;
            }
            if (Rounds.PendingNextRound)
            {
                Rounds.PendingNextRound = false;
                StartRound();
                return;
            }
            if (!Rounds.Active) return;

            float globalDt = TickDt * GlobalTimeScale;
            if (Rounds.Duel.IsSelection)
            {
                StepDuelSelection(globalDt);
                return;
            }
            if (Rounds.Duel.IsIntro)
            {
                StepDuelIntro(globalDt);
                return;
            }
            if (Rounds.Duel.IsVoidEscapeHold)
            {
                StepDuelVoidEscapeHold(globalDt);
                return;
            }
            if (Rounds.TohnoMansionEvent.Active && Rounds.TohnoMansionEvent.FinaleActive)
            {
                StepTohnoMansionFinale(globalDt);
                return;
            }
            if (Rounds.BuyTimeRemaining > 0f)
            {
                if (Rounds.TohnoMansionEvent.Active)
                    StepTohnoMansionEvent(globalDt, inBuyPhase: true);
                Rounds.BuyTimeRemaining = Rounds.BuyTimeRemaining - globalDt <= Epsilon
                    ? 0f
                    : Rounds.BuyTimeRemaining - globalDt;
                return;
            }

            if (Rounds.Duel.IsFighting)
            {
                StepDuelSquashRain(globalDt);
                if (Rounds.Duel.IsTriad)
                    StepTriadDuelMalfunctions(globalDt);
            }

            StepBlackMarket(globalDt);

            if (Rounds.TohnoMansionEvent.Active)
            {
                StepTohnoMansionEvent(globalDt, inBuyPhase: false);
                if (!Rounds.Active || Rounds.TohnoMansionEvent.FinaleActive) return;
                if (!Rounds.NoTimeLimit && !Rounds.TohnoMansionEvent.FireActive)
                {
                    if (Rounds.Remaining > Epsilon)
                    {
                        Rounds.Remaining = Math.Max(0f, Rounds.Remaining - globalDt);
                        if (Rounds.Remaining > Epsilon) return;
                    }
                    StartMansionFire();
                }
                return;
            }

            if (Rounds.PepsimanRace.IsActive)
                StepPepsimanRace(globalDt);
            if (Rounds.AngraMainyu.Active)
                StepAngraMainyuEvent(globalDt);

            if (Rounds.AngraMainyu.Active && Rounds.AngraMainyu.BossAlive)
            {
                if (IsAngraIntroActive)
                    return;

                Rounds.StepCaptureZone(this, units, globalDt, Epsilon, out _, out _, out _);

                bool allDefeated = IsTeamDefeated(0) && IsTeamDefeated(1) && (Rounds.Team0HadDeath || Rounds.Team1HadDeath);
                if (!allDefeated)
                {
                    Rounds.DefeatRemaining0 = -1f;
                    Rounds.DefeatRemaining1 = -1f;
                }
                else
                {
                    Rounds.DefeatRemaining1 = -1f;
                    if (Rounds.DefeatRemaining0 < 0f)
                        Rounds.DefeatRemaining0 = AngraMainyuEventState.GrailWinConfirmDuration;
                    if (!HasRoundEndBlocker() && !AnyActiveHeroPausesDefeatTimer())
                    {
                        Rounds.DefeatRemaining0 = Math.Max(0f, Rounds.DefeatRemaining0 - globalDt);
                        if (Rounds.DefeatRemaining0 <= Epsilon)
                        {
                            ResolveAngraGrailVictory();
                            return;
                        }
                    }
                    return;
                }

                if (!Rounds.NoTimeLimit)
                {
                    if (Rounds.Remaining > Epsilon)
                    {
                        Rounds.Remaining = Math.Max(0f, Rounds.Remaining - globalDt);
                        if (Rounds.Remaining > Epsilon) return;
                    }
                    ResolveAngraGrailVictory();
                }
                return;
            }

            // Defeat confirmation windows (7 simulated seconds per team).
            if (Rounds.DefeatRemaining0 >= 0f && !IsTeamDefeated(0))
                Rounds.DefeatRemaining0 = -1f;
            if (Rounds.DefeatRemaining1 >= 0f && !IsTeamDefeated(1))
                Rounds.DefeatRemaining1 = -1f;
            if (Rounds.DefeatRemaining0 < 0f && Rounds.Team0HadDeath && IsTeamDefeated(0))
                Rounds.DefeatRemaining0 = RoundState.DefeatConfirmDuration;
            if (Rounds.DefeatRemaining1 < 0f && Rounds.Team1HadDeath && IsTeamDefeated(1))
                Rounds.DefeatRemaining1 = RoundState.DefeatConfirmDuration;
            if (HasRoundEndBlocker())
                return;
            if (StepTeamDefeatTimer(0, globalDt) || !Rounds.Active) return;
            if (StepTeamDefeatTimer(1, globalDt) || !Rounds.Active) return;

            // Capture zone: activates after ZoneActivationDuration, then 20 s uncontested wins immediately.
            if (Rounds.StepCaptureZone(this, units, globalDt, Epsilon, out int zoneWinner, out int zoneTeam0, out int zoneTeam1))
            {
                EndRound(zoneWinner, RoundEndReason.ZoneCapture);
                return;
            }

            if (!Rounds.NoTimeLimit && Rounds.DefeatRemaining0 < 0f && Rounds.DefeatRemaining1 < 0f)
            {
                bool holdOvertime = Rounds.ZoneCaptureSuspended || Rounds.ShouldHoldOvertime(zoneTeam0, zoneTeam1, Epsilon);
                if (Rounds.Remaining > Epsilon)
                {
                    Rounds.Remaining = Math.Max(0f, Rounds.Remaining - globalDt);
                    if (holdOvertime)
                        Rounds.OvertimeEntryGraceRemaining = RoundState.OvertimeEntryBufferDuration;
                    else if (Rounds.OvertimeEntryGraceRemaining > 0f)
                        Rounds.OvertimeEntryGraceRemaining = Math.Max(0f, Rounds.OvertimeEntryGraceRemaining - globalDt);
                    if (Rounds.Remaining > Epsilon) return;
                }
                if (!Rounds.OvertimeActive)
                {
                    if (holdOvertime || Rounds.OvertimeEntryGraceRemaining > Epsilon)
                    {
                        Rounds.OvertimeActive = true;
                        Rounds.OvertimeGraceRemaining = holdOvertime
                            ? RoundState.OvertimeGraceDuration
                            : Math.Min(RoundState.OvertimeGraceDuration, Rounds.OvertimeEntryGraceRemaining);
                        Rounds.OvertimeEntryGraceRemaining = 0f;
                        return;
                    }
                    ResolveRoundTimeout();
                    return;
                }

                Rounds.OvertimeElapsed = Math.Min(RoundState.MaxOvertimeSeconds, Rounds.OvertimeElapsed + globalDt);
                float maxGrace = Rounds.OvertimeMaxGraceDuration;
                if (holdOvertime)
                {
                    Rounds.OvertimeGraceRemaining = maxGrace;
                    return;
                }
                Rounds.OvertimeGraceRemaining = Math.Max(0f, Math.Min(Rounds.OvertimeGraceRemaining, maxGrace) - globalDt);
                if (Rounds.OvertimeGraceRemaining <= Epsilon)
                    ResolveRoundTimeout();
            }
        }

        bool IsDrawForbiddenThisRound() =>
            (Rounds.Duel.IsActive && (Rounds.RoundNumber == DuelState.EventRound || Rounds.Duel.IsTriad))
            || Rounds.TohnoMansionEvent.Active;

        int ResolveNoDrawWinner(bool mutualWipe)
        {
            if (Rounds.TohnoMansionEvent.Active)
            {
                int trigTeam = Rounds.TohnoMansionEvent.TriggerTeam;
                if (mutualWipe && (trigTeam == 0 || trigTeam == 1))
                    return 1 - trigTeam;

                int alive0 = 0, alive1 = 0;
                float hpFrac0 = 0f, hpFrac1 = 0f;
                float dmg0 = 0f, dmg1 = 0f;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u)) continue;
                    if (u.Team == 0)
                    {
                        dmg0 += u.RoundDamageDealt;
                        if (u.IsAlive) { alive0++; hpFrac0 += u.MaxHealth > 1e-3f ? u.Health / u.MaxHealth : 0f; }
                    }
                    else if (u.Team == 1)
                    {
                        dmg1 += u.RoundDamageDealt;
                        if (u.IsAlive) { alive1++; hpFrac1 += u.MaxHealth > 1e-3f ? u.Health / u.MaxHealth : 0f; }
                    }
                }
                if (alive0 != alive1) return alive0 > alive1 ? 0 : 1;
                if (MathF.Abs(hpFrac0 - hpFrac1) > 1e-4f) return hpFrac0 > hpFrac1 ? 0 : 1;
                if (MathF.Abs(dmg0 - dmg1) > 1e-2f) return dmg0 > dmg1 ? 0 : 1;
                if (trigTeam == 0 || trigTeam == 1) return 1 - trigTeam;
                return Rounds.NextRandomInt(2);
            }

            if (Rounds.Duel.IsActive)
            {
                var d0 = GetUnit(Rounds.Duel.Duelist0Id);
                var d1 = GetUnit(Rounds.Duel.Duelist1Id);
                bool a0 = d0 != null && d0.IsAlive;
                bool a1 = d1 != null && d1.IsAlive;
                if (a0 != a1) return a0 ? 0 : 1;
                if (Rounds.HasCaptureZone && MathF.Abs(Rounds.ZoneProgress0 - Rounds.ZoneProgress1) > Epsilon)
                    return Rounds.ZoneProgress0 > Rounds.ZoneProgress1 ? 0 : 1;
                float frac0 = d0 != null && d0.MaxHealth > 1e-3f ? d0.Health / d0.MaxHealth : 0f;
                float frac1 = d1 != null && d1.MaxHealth > 1e-3f ? d1.Health / d1.MaxHealth : 0f;
                if (MathF.Abs(frac0 - frac1) > 1e-4f) return frac0 > frac1 ? 0 : 1;
                float hp0 = d0 != null ? d0.Health : 0f;
                float hp1 = d1 != null ? d1.Health : 0f;
                if (MathF.Abs(hp0 - hp1) > 1e-2f) return hp0 > hp1 ? 0 : 1;
                float dmg0 = d0 != null ? d0.RoundDamageDealt : 0f;
                float dmg1 = d1 != null ? d1.RoundDamageDealt : 0f;
                if (MathF.Abs(dmg0 - dmg1) > 1e-2f) return dmg0 > dmg1 ? 0 : 1;
                if (Rounds.Team0Score != Rounds.Team1Score) return Rounds.Team0Score < Rounds.Team1Score ? 0 : 1;
                return Rounds.NextRandomInt(2);
            }

            if (Rounds.Team0Score != Rounds.Team1Score) return Rounds.Team0Score < Rounds.Team1Score ? 0 : 1;
            return Rounds.NextRandomInt(2);
        }

        void ResolveRoundTimeout()
        {
            bool team0Wiped = Rounds.Team0HadDeath && IsTeamDefeated(0);
            bool team1Wiped = Rounds.Team1HadDeath && IsTeamDefeated(1);
            if (team0Wiped && team1Wiped)
            {
                if (IsDrawForbiddenThisRound())
                    EndRound(ResolveNoDrawWinner(mutualWipe: true), RoundEndReason.Elimination);
                else
                    EndRound(-1, RoundEndReason.MutualWipeDraw);
                return;
            }
            if (team0Wiped)
            {
                EndRound(1, RoundEndReason.Elimination);
                return;
            }
            if (team1Wiped)
            {
                EndRound(0, RoundEndReason.Elimination);
                return;
            }
            if (Rounds.HasCaptureZone)
            {
                if (Rounds.ZoneProgress0 > Rounds.ZoneProgress1 + Epsilon)
                {
                    EndRound(0, RoundEndReason.TimeoutZone);
                    return;
                }
                if (Rounds.ZoneProgress1 > Rounds.ZoneProgress0 + Epsilon)
                {
                    EndRound(1, RoundEndReason.TimeoutZone);
                    return;
                }
            }
            if (IsDrawForbiddenThisRound())
                EndRound(ResolveNoDrawWinner(mutualWipe: false), RoundEndReason.TimeoutZone);
            else
                EndRound(-1, RoundEndReason.TimeoutDraw);
        }

        bool AnyActiveHeroPausesDefeatTimer()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (Rounds.Duel.IsFighting && !Rounds.Duel.IsDuelist(u)) continue;
                if ((u.IsAlive || u.RoundRevivePending) && u.PausesDefeatTimer)
                    return true;
            }
            return false;
        }

        bool StepTeamDefeatTimer(int team, float globalDt)
        {
            float rem = team == 0 ? Rounds.DefeatRemaining0 : Rounds.DefeatRemaining1;
            if (rem < 0f) return false;
            if (!IsTeamDefeated(team))
            {
                if (team == 0) Rounds.DefeatRemaining0 = -1f;
                else Rounds.DefeatRemaining1 = -1f;
                return false;
            }
            if (AnyActiveHeroPausesDefeatTimer())
                return false;
            rem = Math.Max(0f, rem - globalDt);
            if (team == 0) Rounds.DefeatRemaining0 = rem;
            else Rounds.DefeatRemaining1 = rem;
            if (rem > Epsilon) return false;

            int other = team == 0 ? 1 : 0;
            bool otherHadDeath = other == 0 ? Rounds.Team0HadDeath : Rounds.Team1HadDeath;
            if (otherHadDeath && IsTeamDefeated(other))
            {
                if (IsDrawForbiddenThisRound())
                    EndRound(ResolveNoDrawWinner(mutualWipe: true), RoundEndReason.Elimination);
                else
                    EndRound(-1, RoundEndReason.MutualWipeDraw);
            }
            else
            {
                EndRound(other, RoundEndReason.Elimination);
            }
            return true;
        }

        // ── Shop zones, Relics & Zelretch Sword ──────────────────────────────

        /// <summary>True when <paramref name="hero"/> is inside their own team's Base Shop (or solo UniversalShop / rounds disabled). Required for stash access and stash overflow.</summary>
        public bool IsInOwnBase(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!Rounds.Enabled || Rounds.UniversalShop) return true;
            return IsPhysicallyInOwnBase(hero);
        }

        /// <summary>True when <paramref name="hero"/> is physically inside their own team's base zone (ignores <see cref="RoundState.UniversalShop"/>).</summary>
        public bool IsPhysicallyInOwnBase(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || !Rounds.Enabled) return false;
            if (hero.Team != 0 && hero.Team != 1) return false;
            if (Rounds.Duel.IsActive && DuelState.IsInTeamLobby(hero.Team, hero.Position))
                return true;
            if (Rounds.TohnoMansionEvent.Active && Rounds.InBuyPhase)
                return true;
            var spawn = Rounds.SpawnOf(hero.Team);
            return Vector2.DistanceSquared(hero.Position, spawn) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius;
        }

        /// <summary>True when <paramref name="hero"/> is inside the opposing team's Base Shop (1× shop pricing, base-only purchases into main inventory, and main-inventory sales; no stash access).</summary>
        public bool IsInEnemyBase(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!Rounds.Enabled || Rounds.UniversalShop) return false;
            if (hero.Team != 0 && hero.Team != 1) return false;
            var enemySpawn = Rounds.SpawnOf(1 - hero.Team);
            return Vector2.DistanceSquared(hero.Position, enemySpawn) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius;
        }

        /// <summary>True when <paramref name="hero"/> is inside either team's Base Shop (own or enemy) for 1× shop pricing, base-only purchases, and main-inventory sales.</summary>
        public bool IsInBaseShop(Unit hero) => IsInOwnBase(hero) || IsInEnemyBase(hero);

        static int ApplyShopDiscount(int baseCost, Unit hero)
        {
            if (baseCost <= 0 || hero == null) return baseCost;
            float pct = hero.BaseShopDiscountPercent;
            return pct > 0f ? Math.Max(1, (int)MathF.Round(baseCost * (1f - pct * 0.01f))) : baseCost;
        }

        /// <summary>1× Base Shop gold cost of <paramref name="id"/> for <paramref name="hero"/> (applies <see cref="Unit.BaseShopDiscountPercent"/>, without remote surcharge).</summary>
        public int GetBaseShopBaseCost(Unit hero, ItemId id) =>
            ItemCatalog.IsBaseShopItem(id) ? ApplyShopDiscount(ItemCatalog.Cost(id), hero) : ItemCatalog.Cost(id);

        /// <summary>Effective gold cost of a Base Shop item for <paramref name="hero"/> at their current position (1× on own/enemy base, <see cref="RoundState.RemoteShopPriceMultiplier"/> outside both bases for remote-buyable consumables; applies <see cref="Unit.BaseShopDiscountPercent"/>).</summary>
        public int GetBaseShopItemCost(Unit hero, ItemId id)
        {
            int baseCost = GetBaseShopBaseCost(hero, id);
            if (baseCost > 0 && hero != null && ItemCatalog.IsBaseShopItem(id) && ItemCatalog.IsBuyableAnywhere(id) && !IsInBaseShop(hero))
                return Math.Max(1, (int)MathF.Round(baseCost * RoundState.RemoteShopPriceMultiplier));
            return baseCost;
        }

        /// <summary>Computes effective gold gained by <paramref name="hero"/> (Master Kiritsugu grants +25% gold gain).</summary>
        public int ComputeGoldGain(Unit hero, int baseAmount)
        {
            if (hero != null && baseAmount > 0 && GetMaster(hero)?.Loadout == Loadouts.Kiritsugu)
                return (int)MathF.Round(baseAmount * 1.25f);
            return baseAmount;
        }

        /// <summary>Effective gold cost of a hero's personal Relic in the Base Shop (applies <see cref="Unit.BaseShopDiscountPercent"/>).</summary>
        public int GetHeroRelicCost(Unit hero) =>
            ApplyShopDiscount(ItemCatalog.RelicCost, hero);

        /// <summary>Effective gold cost of buying +1 Command Seal for the hero's Master in the Base Shop (applies <see cref="Unit.BaseShopDiscountPercent"/>).</summary>
        public int GetMasterSealShopCost(Unit hero) =>
            ApplyShopDiscount(RoundState.MasterSealShopCost, hero);

        /// <summary>Effective gold cost of refreshing all Master ability/seal cooldowns in the Base Shop (applies <see cref="Unit.BaseShopDiscountPercent"/>).</summary>
        public int GetMasterRefreshSealsCost(Unit hero) =>
            ApplyShopDiscount(RoundState.MasterRefreshSealsCost, hero);

        /// <summary>Buys +1 Command Seal for the hero's paired Master at the Base Shop (3000 gold base).</summary>
        public bool BuyMasterSeal(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !hero.IsAlive || IsInVoidTrial(hero)) return false;
            if (!IsInBaseShop(hero)) return false;
            var master = GetMaster(hero);
            if (master == null || master.MasterMana >= master.MasterMaxMana) return false;
            int cost = GetMasterSealShopCost(hero);
            if (cost <= 0 || hero.Gold < cost) return false;
            hero.Gold -= cost;
            master.MasterMana++;
            return true;
        }

        /// <summary>Refreshes cooldowns on the 4 basic Master Command Seals (Q/W/E/D) at the Base Shop (5000 gold base); never resets unique Master abilities (F/R) or passive ManaRestoreAbility.</summary>
        public bool RefreshMasterSeals(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !hero.IsAlive || IsInVoidTrial(hero)) return false;
            if (!IsInBaseShop(hero)) return false;
            var master = GetMaster(hero);
            if (master == null) return false;
            bool anyOnCd = false;
            for (int i = 0; i < master.abilities.Count; i++)
            {
                if (master.abilities[i] is MasterAbilityBase seal && seal.IsCommonSeal && seal.CooldownRemaining > 0f)
                {
                    anyOnCd = true;
                    break;
                }
            }
            if (!anyOnCd) return false;
            int cost = GetMasterRefreshSealsCost(hero);
            if (cost <= 0 || hero.Gold < cost) return false;
            hero.Gold -= cost;
            for (int i = 0; i < master.abilities.Count; i++)
                if (master.abilities[i] is MasterAbilityBase seal && seal.IsCommonSeal)
                    seal.CooldownRemaining = 0f;
            return true;
        }

        /// <summary>Buys item_hero_relic (10000 gold base) at either Base Shop (or anywhere in solo training). Outside own base requires an empty main inventory slot.</summary>
        public bool BuyHeroRelic(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || IsInVoidTrial(hero)) return false;
            var relic = ItemCatalog.RelicForHero(hero.Loadout);
            if (relic == ItemId.None || hero.HasItem(relic)) return false;
            if (!IsInBaseShop(hero)) return false;
            int cost = GetHeroRelicCost(hero);
            if (hero.Gold < cost) return false;
            if (!TryAddItem(hero, relic, preferMain: true, out _, projected: false, allowStash: IsInOwnBase(hero))) return false;
            hero.Gold -= cost;
            OnHeroRelicAcquired(hero, relic);
            EmitEvent(hero.Id, SimEventKind.RelicAcquired, (int)relic);
            return true;
        }

        /// <summary>Grants the hero's personal relic free of charge (F10 test action); false if none or already owned.</summary>
        public bool GiveHeroRelic(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            var relic = ItemCatalog.RelicForHero(hero.Loadout);
            if (relic == ItemId.None || hero.HasItem(relic)) return false;
            if (!TryAddItem(hero, relic, preferMain: true)) return false;
            OnHeroRelicAcquired(hero, relic);
            EmitEvent(hero.Id, SimEventKind.RelicAcquired, (int)relic);
            return true;
        }

        void OnHeroRelicAcquired(Unit hero, ItemId relic)
        {
            if (ItemCatalog.GrantsTalentCurrencyOnAcquire(relic))
            {
                AddTalentCurrency(hero, TalentTier.Yellow, 1);
                AddTalentCurrency(hero, TalentTier.Red, 1);
            }
        }

        /// <summary>Grants or revokes item_zelretch_sword based on whether the hero's Master is Rin.</summary>
        public void SyncZelretchSword(Unit master)
        {
            if (!IsAuthority || master == null || master.Kind != UnitKind.Master) return;
            var hero = GetHero(master);
            if (hero == null) return;
            int slot = -1;
            for (int s = 0; s < hero.inventory.Length; s++)
                if (hero.inventory[s].Id == ItemId.ZelretchSword && !hero.inventory[s].Projected) { slot = s; break; }
            if (master.Loadout == Loadouts.Rin)
            {
                if (slot < 0) TryAddItem(hero, ItemId.ZelretchSword, preferMain: true);
            }
            else if (slot >= 0)
            {
                hero.inventory[slot].Clear();
            }
        }

        /// <summary>Current team stock for stock-limited Base Shop items (Observer / Sentry wards).</summary>
        public int GetShopItemStock(int team, ItemId id, out int maxStock, out float restockRemaining) =>
            Rounds.GetShopStock(team, id, out maxStock, out restockRemaining);

        /// <summary>Buys a base-shop item at 1× on either base, or a remote-eligible consumable (<see cref="ItemCatalog.IsBuyableAnywhere"/>) outside base at <see cref="RoundState.RemoteShopPriceMultiplier"/> directly into main inventory.</summary>
        public bool BuyShopItem(Unit hero, ItemId id)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || IsInVoidTrial(hero)) return false;
            if (!ItemCatalog.IsBaseShopItem(id) || (!ItemCatalog.IsBuyableAnywhere(id) && !IsInBaseShop(hero))) return false;
            if (ItemCatalog.HasShopStock(id) && Rounds.GetShopStock(hero.Team, id) <= 0) return false;
            int cost = GetBaseShopItemCost(hero, id);
            if (cost <= 0 || hero.Gold < cost) return false;
            if (!TryAddItem(hero, id, preferMain: true, out int placedSlot, projected: false, allowStash: IsInOwnBase(hero))) return false;
            if (ItemCatalog.HasShopStock(id))
                Rounds.ConsumeShopStock(hero.Team, id);
            ref var slotRef = ref hero.inventory[placedSlot];
            if (ItemCatalog.IsStackable(id))
            {
                ushort prevGrace = slotRef.RefundRemaining > 0f ? slotRef.RefundCharges : (ushort)0;
                slotRef.RefundCharges = (ushort)Math.Min(slotRef.Charges, prevGrace + ItemCatalog.InitialCharges(id));
                slotRef.RefundUnitCost = prevGrace > 0 && slotRef.RefundUnitCost > 0
                    ? Math.Min(slotRef.RefundUnitCost, cost) : cost;
                if (prevGrace == 0) slotRef.RefundRemaining = RoundState.SellGraceDuration;
            }
            else
            {
                slotRef.RefundCharges = 1;
                slotRef.RefundUnitCost = cost;
                slotRef.RefundRemaining = RoundState.SellGraceDuration;
            }
            hero.Gold -= cost;
            return true;
        }

        /// <summary>Gold returned if <paramref name="slot"/> is sold now (100% during 10 s grace for unused Base Shop items, 50% of 1× cost if ItemSellable, else 0). Main slots sell on own or enemy base; stash slots require own base.</summary>
        public int GetSellRefund(Unit hero, int slot, bool wholeStack = false)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || slot < 0 || slot >= ItemCatalog.TotalSlotCount)
                return 0;
            var item = hero.inventory[slot];
            bool isStash = slot >= ItemCatalog.MainSlotCount;
            if (item.IsEmpty || item.Projected || !ItemCatalog.IsDroppable(item.Id)
                || (isStash ? !IsInOwnBase(hero) : !IsInBaseShop(hero)))
                return 0;
            int cost = GetBaseShopBaseCost(hero, item.Id);
            if (cost <= 0) return 0;
            int graceCost = item.RefundUnitCost > 0 ? item.RefundUnitCost : cost;
            if (ItemCatalog.IsStackable(item.Id))
            {
                int charges = item.Charges;
                if (charges <= 0) return 0;
                int pack = Math.Max(1, (int)ItemCatalog.InitialCharges(item.Id));
                int grace = item.RefundRemaining > 0f && ItemCatalog.IsBaseShopItem(item.Id)
                    ? Math.Min(charges, (int)item.RefundCharges) : 0;
                int sellCharges = wholeStack ? charges : Math.Min(charges, pack);
                int graceSold = Math.Min(sellCharges, grace);
                int normalSold = sellCharges - graceSold;
                long total = (long)(graceSold / pack) * graceCost + (long)(graceSold % pack) * graceCost / pack;
                if (ItemCatalog.IsSellable(item.Id))
                    total += (long)(normalSold / pack) * (cost / 2) + (long)(normalSold % pack) * cost / (2L * pack);
                return total > int.MaxValue ? int.MaxValue : (int)total;
            }
            byte initCharges = ItemCatalog.InitialCharges(item.Id);
            if (initCharges > 0 && item.Charges == 0) return 0;
            if (item.RefundRemaining > 0f && ItemCatalog.IsBaseShopItem(item.Id) && (initCharges == 0 || item.Charges == initCharges))
                return graceCost;
            if (!ItemCatalog.IsSellable(item.Id)) return 0;
            return initCharges > 1
                ? (int)((long)cost * Math.Min(item.Charges, initCharges) / (2L * initCharges))
                : cost / 2;
        }

        /// <summary>Sells a refundable item at the Base Shop, refunding gold and clearing the slot (or 1 piece from a stack unless <paramref name="wholeStack"/> is true).</summary>
        public bool SellItem(Unit hero, int slot, bool wholeStack = false)
        {
            if (!IsAuthority || IsInVoidTrial(hero)) return false;
            int refund = GetSellRefund(hero, slot, wholeStack);
            if (refund <= 0) return false;
            ref var item = ref hero.inventory[slot];
            var soldId = item.Id;
            int pack = Math.Max(1, (int)ItemCatalog.InitialCharges(soldId));
            int graceSold = 0;
            if (ItemCatalog.HasShopStock(soldId) && item.RefundRemaining > 0f && item.RefundCharges > 0)
            {
                int sellCharges = wholeStack ? item.Charges : Math.Min((int)item.Charges, pack);
                graceSold = Math.Min(sellCharges, Math.Min((int)item.Charges, (int)item.RefundCharges));
            }
            if (!wholeStack && ItemCatalog.IsStackable(soldId) && item.Charges > pack)
            {
                item.Charges = (ushort)(item.Charges - pack);
                if (item.RefundRemaining > 0f && item.RefundCharges > 0)
                {
                    item.RefundCharges = item.RefundCharges > pack ? (ushort)(item.RefundCharges - pack) : (ushort)0;
                    if (item.RefundCharges == 0) { item.RefundRemaining = 0f; item.RefundUnitCost = 0; }
                }
                else { item.RefundRemaining = 0f; item.RefundCharges = 0; item.RefundUnitCost = 0; }
            }
            else
            {
                item.Clear();
                if (hero.PendingItemSlot == slot) hero.ClearPendingItem();
            }
            if (graceSold > 0)
                Rounds.RestoreShopStock(hero.Team, soldId, graceSold);
            hero.Gold = Math.Min(10_000_000, hero.Gold + refund);
            return true;
        }

        /// <summary>Discards any droppable item (ItemDroppable=1) to free an inventory/stash slot without gold refund (never drops to ground or transfers). Stash slots require own base.</summary>
        public bool DiscardItem(Unit hero, int slot)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(hero) != TriadRole.Head) return false;
                hero = GetTriadControlledHero(hero);
                if (hero == null) return false;
            }
            if (slot < 0 || slot >= ItemCatalog.TotalSlotCount) return false;
            if (slot >= ItemCatalog.MainSlotCount && !IsInOwnBase(hero)) return false;
            var item = hero.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsDroppable(item.Id)) return false;
            hero.inventory[slot].Clear();
            if (hero.PendingItemSlot == slot) hero.ClearPendingItem();
            return true;
        }

        public bool TryAddItem(Unit hero, ItemId id, bool preferMain = true) =>
            TryAddItem(hero, id, preferMain, out _);

        static int FindItemPlacementSlot(Unit hero, ItemId id, ushort addCharges, bool projected, bool preferMain, bool allowStash, out bool mergeIntoStack)
        {
            mergeIntoStack = false;
            if (hero == null || id == ItemId.None) return -1;
            bool stackable = ItemCatalog.IsStackable(id) && addCharges > 0;
            ushort maxStack = stackable ? ItemCatalog.MaxStackCharges(id) : (ushort)0;

            if (preferMain)
            {
                if (stackable)
                {
                    for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                    {
                        var cur = hero.inventory[s];
                        if (!cur.IsEmpty && cur.Id == id && cur.Projected == projected && cur.Charges + addCharges <= maxStack)
                        {
                            mergeIntoStack = true;
                            return s;
                        }
                    }
                }
                int openMain = hero.FindOpenSlot(includeStash: false);
                if (openMain >= 0) return openMain;
                if (!allowStash) return -1;
                if (stackable)
                {
                    for (int s = ItemCatalog.MainSlotCount; s < hero.inventory.Length; s++)
                    {
                        var cur = hero.inventory[s];
                        if (!cur.IsEmpty && cur.Id == id && cur.Projected == projected && cur.Charges + addCharges <= maxStack)
                        {
                            mergeIntoStack = true;
                            return s;
                        }
                    }
                }
                return hero.FindOpenStashSlot();
            }

            if (stackable)
            {
                int stackLimit = allowStash ? hero.inventory.Length : ItemCatalog.MainSlotCount;
                for (int s = 0; s < stackLimit; s++)
                {
                    var cur = hero.inventory[s];
                    if (!cur.IsEmpty && cur.Id == id && cur.Projected == projected && cur.Charges + addCharges <= maxStack)
                    {
                        mergeIntoStack = true;
                        return s;
                    }
                }
            }
            if (!allowStash) return hero.FindOpenSlot(includeStash: false);
            int openStash = hero.FindOpenStashSlot();
            return openStash >= 0 ? openStash : hero.FindOpenSlot(includeStash: false);
        }

        bool TryAddItem(Unit hero, ItemId id, bool preferMain, out int placedSlot, bool projected = false, bool allowStash = true)
        {
            placedSlot = -1;
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || id == ItemId.None) return false;
            ushort addCharges = ItemCatalog.InitialChargesFor(id, projected);
            int slot = FindItemPlacementSlot(hero, id, addCharges, projected, preferMain, allowStash, out bool merge);
            if (slot < 0) return false;
            if (merge)
            {
                hero.inventory[slot].Charges = (ushort)(hero.inventory[slot].Charges + addCharges);
            }
            else
            {
                hero.inventory[slot] = new ItemSlot
                {
                    Id = id,
                    Charges = addCharges,
                    CooldownRemaining = SharedCooldownRemaining(hero, id),
                    Projected = projected,
                };
            }
            placedSlot = slot;
            return true;
        }

        static bool TryMergeItemStacks(ref ItemSlot source, ref ItemSlot destination)
        {
            if (source.IsEmpty || source.Id != destination.Id || source.Projected != destination.Projected) return false;
            ushort maxStack = ItemCatalog.MaxStackCharges(source.Id);
            if (maxStack <= 1 || source.Charges == 0 || destination.Charges == 0
                || source.Charges >= maxStack || destination.Charges >= maxStack)
                return false;
            int transfer = Math.Min(source.Charges, maxStack - destination.Charges);
            destination.Charges = (ushort)(destination.Charges + transfer);
            destination.CooldownRemaining = Math.Max(destination.CooldownRemaining, source.CooldownRemaining);
            destination.RefundRemaining = 0f; destination.RefundCharges = 0; destination.RefundUnitCost = 0;
            if (source.Charges == transfer)
                source.Clear();
            else
            {
                source.Charges = (ushort)(source.Charges - transfer);
                source.RefundRemaining = 0f; source.RefundCharges = 0; source.RefundUnitCost = 0;
            }
            return true;
        }

        public bool TransferStashToInventory(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !IsInOwnBase(hero)) return false;
            bool moved = false;
            for (int s = ItemCatalog.MainSlotCount; s < ItemCatalog.TotalSlotCount; s++)
            {
                if (hero.inventory[s].IsEmpty) continue;
                ushort maxStack = ItemCatalog.MaxStackCharges(hero.inventory[s].Id);
                if (maxStack > 1 && hero.inventory[s].Charges > 0 && hero.inventory[s].Charges < maxStack)
                {
                    for (int m = 0; m < ItemCatalog.MainSlotCount && !hero.inventory[s].IsEmpty; m++)
                        if (TryMergeItemStacks(ref hero.inventory[s], ref hero.inventory[m])) moved = true;
                    if (hero.inventory[s].IsEmpty) continue;
                }
                int open = hero.FindOpenSlot(includeStash: false);
                if (open < 0) continue;
                hero.inventory[open] = hero.inventory[s];
                hero.inventory[s].Clear();
                moved = true;
            }
            return moved;
        }

        public bool SwapItemSlots(Unit hero, int fromSlot, int toSlot)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || IsInVoidTrial(hero)) return false;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(hero) != TriadRole.Head) return false;
                hero = GetTriadControlledHero(hero);
                if (hero == null) return false;
            }
            if (fromSlot < 0 || fromSlot >= ItemCatalog.TotalSlotCount || toSlot < 0 || toSlot >= ItemCatalog.TotalSlotCount || fromSlot == toSlot)
                return false;
            bool touchesMain = fromSlot < ItemCatalog.MainSlotCount || toSlot < ItemCatalog.MainSlotCount;
            if (touchesMain && Perception.Find(hero, PerceptionEffect.Inventory) != null) return false;
            bool touchesStash = fromSlot >= ItemCatalog.MainSlotCount || toSlot >= ItemCatalog.MainSlotCount;
            if (touchesStash && !IsInOwnBase(hero)) return false;
            if (TryMergeItemStacks(ref hero.inventory[fromSlot], ref hero.inventory[toSlot])) return true;
            (hero.inventory[fromSlot], hero.inventory[toSlot]) = (hero.inventory[toSlot], hero.inventory[fromSlot]);
            return true;
        }

        // ── Master Shirou Item Synthesis (Mega-Items) ────────────────────────

        /// <summary>True when <paramref name="hero"/> is paired with Master Emiya Shirou and can synthesize mega-items.</summary>
        public bool CanUseItemSynthesis(Unit hero) =>
            hero != null && hero.Kind == UnitKind.Hero && GetMaster(hero) is Unit m && m.Loadout == Loadouts.Shiro && !MasterCore.IsPermanentlyDead(m);

        /// <summary>Checks whether Shirou can fuse <paramref name="slotA"/> and <paramref name="slotB"/> into a mega-item.</summary>
        public bool CanCombineItemSlots(Unit hero, int slotA, int slotB, out ItemSynthesisRecipe recipe, out ItemCombineFailReason reason)
        {
            recipe = default;
            reason = ItemCombineFailReason.None;
            if (hero == null || hero.Kind != UnitKind.Hero) { reason = ItemCombineFailReason.Unavailable; return false; }
            var master = GetMaster(hero);
            if (master == null || master.Loadout != Loadouts.Shiro) { reason = ItemCombineFailReason.NotShiroMaster; return false; }
            if ((Rounds.Enabled && Rounds.MatchEnded) || !hero.IsAlive || master.MasterState == MasterState.Downed)
            {
                reason = ItemCombineFailReason.Unavailable;
                return false;
            }
            if (!Rounds.InBuyPhase && (hero.IsStunned || hero.IsSilenced || hero.IsComboProtected || master.IsStunned))
            {
                reason = ItemCombineFailReason.Unavailable;
                return false;
            }
            if (slotA < 0 || slotA >= ItemCatalog.TotalSlotCount || slotB < 0 || slotB >= ItemCatalog.TotalSlotCount || slotA == slotB)
            {
                reason = ItemCombineFailReason.NoRecipe;
                return false;
            }
            var itemA = hero.inventory[slotA];
            var itemB = hero.inventory[slotB];
            if (itemA.IsEmpty || itemB.IsEmpty || !ItemCatalog.TryFindSynthesisRecipe(itemA.Id, itemB.Id, out recipe))
            {
                reason = ItemCombineFailReason.NoRecipe;
                return false;
            }
            bool touchesStash = slotA >= ItemCatalog.MainSlotCount || slotB >= ItemCatalog.MainSlotCount;
            if (touchesStash && !IsInOwnBase(hero))
            {
                reason = ItemCombineFailReason.StashRequiresBase;
                return false;
            }
            bool projected = itemA.Projected || itemB.Projected;
            if (ResolveSynthesisDestinationSlot(hero, slotA, slotB, recipe.Result, projected, allowStash: IsInOwnBase(hero)) < 0)
            {
                reason = ItemCombineFailReason.NoRoom;
                return false;
            }
            return true;
        }

        /// <summary>Finds two inventory/stash slots on <paramref name="hero"/> that can synthesize <paramref name="resultId"/>.</summary>
        public bool TryFindSynthesisSlots(Unit hero, ItemId resultId, out int slotA, out int slotB, out ItemCombineFailReason reason)
        {
            slotA = -1;
            slotB = -1;
            reason = ItemCombineFailReason.None;
            if (!ItemCatalog.TryGetSynthesisRecipeForResult(resultId, out var recipe))
            {
                reason = ItemCombineFailReason.NoRecipe;
                return false;
            }
            if (hero == null || hero.Kind != UnitKind.Hero) { reason = ItemCombineFailReason.Unavailable; return false; }
            var master = GetMaster(hero);
            if (master == null || master.Loadout != Loadouts.Shiro) { reason = ItemCombineFailReason.NotShiroMaster; return false; }

            bool inOwnBase = IsInOwnBase(hero);
            int limit = inOwnBase ? ItemCatalog.TotalSlotCount : ItemCatalog.MainSlotCount;
            int foundA = FindIngredientSlot(hero, recipe.First, limit);
            int foundB = FindIngredientSlot(hero, recipe.Second, limit);
            if (foundA < 0 || foundB < 0)
            {
                // Report stash hint if the missing ingredient sits in stash outside own base.
                if (!inOwnBase && (FindIngredientSlot(hero, recipe.First, ItemCatalog.TotalSlotCount) >= 0
                    && FindIngredientSlot(hero, recipe.Second, ItemCatalog.TotalSlotCount) >= 0))
                {
                    reason = ItemCombineFailReason.StashRequiresBase;
                    return false;
                }
                reason = ItemCombineFailReason.MissingIngredient;
                return false;
            }
            if (!CanCombineItemSlots(hero, foundA, foundB, out _, out reason))
                return false;
            slotA = foundA;
            slotB = foundB;
            return true;
        }

        /// <summary>Fuses two compatible items in <paramref name="slotA"/> and <paramref name="slotB"/> into a Shirou mega-item.</summary>
        public bool CombineItemSlots(Unit hero, int slotA, int slotB)
        {
            if (!IsAuthority) return false;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(hero) != TriadRole.Head) return false;
                hero = GetTriadControlledHero(hero);
                if (hero == null) return false;
            }
            if (!CanCombineItemSlots(hero, slotA, slotB, out var recipe, out _)) return false;

            var itemA = hero.inventory[slotA];
            var itemB = hero.inventory[slotB];
            bool projected = itemA.Projected || itemB.Projected;
            float cd = Math.Max(SharedCooldownRemaining(hero, recipe.Result),
                Math.Max(itemA.CooldownRemaining, itemB.CooldownRemaining));
            int dest = ResolveSynthesisDestinationSlot(hero, slotA, slotB, recipe.Result, projected, allowStash: IsInOwnBase(hero));
            if (dest < 0) return false;

            ConsumeOneSynthesisIngredient(hero, slotA);
            ConsumeOneSynthesisIngredient(hero, slotB);

            ushort addCharges = ItemCatalog.InitialChargesFor(recipe.Result, projected);
            var existing = hero.inventory[dest];
            if (!existing.IsEmpty && existing.Id == recipe.Result && existing.Projected == projected && ItemCatalog.IsStackable(recipe.Result))
            {
                hero.inventory[dest].Charges = (ushort)(existing.Charges + addCharges);
                hero.inventory[dest].CooldownRemaining = Math.Max(existing.CooldownRemaining, cd);
                hero.inventory[dest].RefundRemaining = 0f;
                hero.inventory[dest].RefundCharges = 0;
                hero.inventory[dest].RefundUnitCost = 0;
            }
            else
            {
                hero.inventory[dest] = new ItemSlot
                {
                    Id = recipe.Result,
                    Charges = addCharges,
                    CooldownRemaining = cd,
                    Projected = projected,
                };
            }

            EmitEvent(hero.Id, SimEventKind.ItemCombined, (int)recipe.Result, position: hero.Position);
            return true;
        }

        static bool SynthesisSlotEmpties(in ItemSlot slot) =>
            ItemCatalog.InitialCharges(slot.Id) == 0 || slot.Charges <= 1;

        static int FindIngredientSlot(Unit hero, ItemId id, int limit)
        {
            int best = -1;
            float bestCd = float.MaxValue;
            for (int s = 0; s < limit; s++)
            {
                var item = hero.inventory[s];
                if (item.Id != id) continue;
                if (best < 0 || item.CooldownRemaining < bestCd)
                {
                    best = s;
                    bestCd = item.CooldownRemaining;
                }
            }
            return best;
        }

        static int ResolveSynthesisDestinationSlot(Unit hero, int slotA, int slotB, ItemId resultId, bool projected, bool allowStash)
        {
            bool emptiesA = SynthesisSlotEmpties(hero.inventory[slotA]);
            bool emptiesB = SynthesisSlotEmpties(hero.inventory[slotB]);
            ushort addCharges = ItemCatalog.InitialChargesFor(resultId, projected);
            if (ItemCatalog.IsStackable(resultId))
            {
                ushort maxStack = ItemCatalog.MaxStackCharges(resultId);
                for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                {
                    var cur = hero.inventory[s];
                    if (cur.Id == resultId && cur.Projected == projected && cur.Charges + addCharges <= maxStack)
                        return s;
                }
            }
            if (emptiesA && slotA < ItemCatalog.MainSlotCount) return slotA;
            if (emptiesB && slotB < ItemCatalog.MainSlotCount) return slotB;
            int openMain = hero.FindOpenSlot(includeStash: false);
            if (openMain >= 0) return openMain;
            if (!allowStash) return -1;
            if (ItemCatalog.IsStackable(resultId))
            {
                ushort maxStack = ItemCatalog.MaxStackCharges(resultId);
                for (int s = ItemCatalog.MainSlotCount; s < ItemCatalog.TotalSlotCount; s++)
                {
                    var cur = hero.inventory[s];
                    if (cur.Id == resultId && cur.Projected == projected && cur.Charges + addCharges <= maxStack)
                        return s;
                }
            }
            if (emptiesA) return slotA;
            if (emptiesB) return slotB;
            return hero.FindOpenStashSlot();
        }

        static void ConsumeOneSynthesisIngredient(Unit hero, int slot)
        {
            if (SynthesisSlotEmpties(hero.inventory[slot]))
            {
                hero.inventory[slot].Clear();
                if (hero.PendingItemSlot == slot) hero.ClearPendingItem();
            }
            else
            {
                hero.inventory[slot].Charges = (ushort)(hero.inventory[slot].Charges - 1);
                hero.inventory[slot].RefundRemaining = 0f;
                hero.inventory[slot].RefundCharges = 0;
                hero.inventory[slot].RefundUnitCost = 0;
            }
        }

        // ── Ally Gold & Item Transfers ───────────────────────────────────────

        public const int MaxHeroGold = 10_000_000;

        /// <summary>Transfers <paramref name="amount"/> gold 1:1 from <paramref name="sender"/> to an allied hero <paramref name="recipient"/>.</summary>
        public bool TransferGold(Unit sender, Unit recipient, int amount)
        {
            if (!IsAuthority || sender == null || recipient == null) return false;
            if (sender.Kind != UnitKind.Hero || recipient.Kind != UnitKind.Hero) return false;
            if (sender.Id == recipient.Id || !AreAllies(sender, recipient)) return false;
            if (Rounds.Enabled && Rounds.MatchEnded) return false;
            if (amount <= 0 || amount > sender.Gold) return false;
            int room = MaxHeroGold - recipient.Gold;
            if (room <= 0) return false;
            int actual = Math.Min(amount, room);
            sender.Gold -= actual;
            recipient.Gold += actual;
            EmitEvent(sender.Id, SimEventKind.GoldTransferred, abilityIndex: actual, secondaryId: recipient.Id);
            return true;
        }

        /// <summary>Checks whether <paramref name="sender"/> can transfer <paramref name="fromSlot"/> to allied hero <paramref name="recipient"/>.</summary>
        public bool CanTransferItem(Unit sender, int fromSlot, Unit recipient, out ItemTransferFailReason reason, bool wholeStack = false)
        {
            reason = ItemTransferFailReason.None;
            if (sender == null || recipient == null || sender.Kind != UnitKind.Hero || recipient.Kind != UnitKind.Hero
                || sender.Id == recipient.Id || !AreAllies(sender, recipient))
            {
                reason = ItemTransferFailReason.InvalidUnit;
                return false;
            }
            if (Rounds.Enabled && Rounds.MatchEnded)
            {
                reason = ItemTransferFailReason.MatchEnded;
                return false;
            }
            if (fromSlot < 0 || fromSlot >= ItemCatalog.TotalSlotCount)
            {
                reason = ItemTransferFailReason.InvalidSlot;
                return false;
            }
            var src = sender.inventory[fromSlot];
            if (src.IsEmpty)
            {
                reason = ItemTransferFailReason.InvalidSlot;
                return false;
            }
            if (!ItemCatalog.IsShareable(src.Id))
            {
                reason = ItemTransferFailReason.NotShareable;
                return false;
            }
            if (fromSlot >= ItemCatalog.MainSlotCount && !IsInOwnBase(sender))
            {
                reason = ItemTransferFailReason.StashRequiresBase;
                return false;
            }
            if (!sender.IsAlive || !recipient.IsAlive)
            {
                reason = ItemTransferFailReason.NotAlive;
                return false;
            }
            if (sender.IsStunned || sender.IsComboProtected || sender.IsHiddenFromMap)
            {
                reason = ItemTransferFailReason.SenderBlocked;
                return false;
            }
            if (recipient.IsComboProtected || recipient.IsHiddenFromMap)
            {
                reason = ItemTransferFailReason.RecipientBlocked;
                return false;
            }
            bool inSharedBase = !Rounds.TohnoMansionEvent.Active
                && IsPhysicallyInOwnBase(sender) && IsPhysicallyInOwnBase(recipient);
            if (!inSharedBase
                && Vector2.DistanceSquared(sender.Position, recipient.Position) > ItemCatalog.ItemTransferRange * ItemCatalog.ItemTransferRange)
            {
                reason = ItemTransferFailReason.OutOfRange;
                return false;
            }
            ushort moveCharges = ResolveTransferCharges(in src, wholeStack);
            if (ItemCatalog.IsStackable(src.Id) && moveCharges == 0)
            {
                reason = ItemTransferFailReason.InvalidSlot;
                return false;
            }
            if (FindTransferDestinationSlot(recipient, src.Id, moveCharges, src.Projected, allowStash: IsInOwnBase(recipient), out _) < 0)
            {
                reason = ItemTransferFailReason.NoRoom;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Transfers a shareable item (or 1 pack of a stack when <paramref name="wholeStack"/> is false) from
        /// <paramref name="sender"/> to allied hero <paramref name="recipient"/>. Preserves remaining cooldown
        /// (adopting recipient's shared cooldown if longer) and Projected flag, and clears full-refund grace.
        /// </summary>
        public bool TransferItem(Unit sender, int fromSlot, Unit recipient, bool wholeStack = false)
        {
            if (!IsAuthority || !CanTransferItem(sender, fromSlot, recipient, out _, wholeStack))
                return false;

            ref var src = ref sender.inventory[fromSlot];
            ItemId id = src.Id;
            bool projected = src.Projected;
            ushort moveCharges = ResolveTransferCharges(in src, wholeStack);
            bool allowStash = IsInOwnBase(recipient);
            int destSlot = FindTransferDestinationSlot(recipient, id, moveCharges, projected, allowStash, out bool mergeIntoStack);
            if (destSlot < 0) return false;

            float transferredCd = Math.Max(src.CooldownRemaining, SharedCooldownRemaining(recipient, id));
            if (mergeIntoStack)
            {
                ref var dst = ref recipient.inventory[destSlot];
                dst.Charges = (ushort)(dst.Charges + moveCharges);
                dst.CooldownRemaining = Math.Max(dst.CooldownRemaining, transferredCd);
                dst.RefundRemaining = 0f;
                dst.RefundCharges = 0;
                dst.RefundUnitCost = 0;
            }
            else
            {
                recipient.inventory[destSlot] = new ItemSlot
                {
                    Id = id,
                    Charges = moveCharges,
                    CooldownRemaining = transferredCd,
                    Projected = projected,
                };
            }

            if (ItemCatalog.IsStackable(id) && !wholeStack && src.Charges > moveCharges)
            {
                src.Charges = (ushort)(src.Charges - moveCharges);
                if (src.RefundCharges > src.Charges)
                    src.RefundCharges = src.Charges;
                if (src.RefundCharges == 0)
                {
                    src.RefundRemaining = 0f;
                    src.RefundUnitCost = 0;
                }
            }
            else
            {
                src.Clear();
                if (sender.PendingItemSlot == fromSlot) sender.ClearPendingItem();
            }

            int payload = ((int)id & 0xFF) | (((int)moveCharges & 0xFFFF) << 8);
            EmitEvent(sender.Id, SimEventKind.ItemTransferred, abilityIndex: payload, secondaryId: recipient.Id);
            return true;
        }

        static ushort ResolveTransferCharges(in ItemSlot src, bool wholeStack)
        {
            if (!ItemCatalog.IsStackable(src.Id)) return src.Charges;
            int pack = Math.Max(1, (int)ItemCatalog.InitialCharges(src.Id));
            return wholeStack ? src.Charges : (ushort)Math.Min((int)src.Charges, pack);
        }

        static int FindTransferDestinationSlot(Unit recipient, ItemId id, ushort moveCharges, bool projected, bool allowStash, out bool mergeIntoStack) =>
            FindItemPlacementSlot(recipient, id, moveCharges, projected, preferMain: true, allowStash, out mergeIntoStack);

        // ── Holy Grail Shards (holy_grail.lua) ───────────────────────────────

        void OnHolyGrailRound(int roundNumber)
        {
            if (roundNumber != RoundState.GrailGrantRound) return;
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero)) continue;
                AddHolyGrailShards(hero, GetMaster(hero)?.Loadout == Loadouts.Kiritsugu ? 2 : 1);
            }
        }

        public void AddHolyGrailShards(Unit hero, int amount, bool grantYellowTalent = true)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || amount <= 0) return;
            if (grantYellowTalent) GrantGrailYellowTalent(hero);
            var master = GetMaster(hero);
            if (master != null && MasterCore.DevoursOwnGrailShards(master.Loadout))
            {
                DevourGrailShards(master, amount);
                return;
            }
            hero.GrailShards += amount;
        }

        internal void DevourGrailShards(Unit master, int amount)
        {
            if (!IsAuthority || master == null || amount <= 0) return;
            var core = MasterCoreAbility.Of(master);
            if (core == null) return;
            int prev = core.DevouredGrailShards;
            core.DevouredGrailShards = Math.Min(100, prev + amount);
            int gained = core.DevouredGrailShards - prev;
            if (gained <= 0) return;
            int roundNum = Rounds.Enabled ? Math.Max(1, Rounds.RoundNumber) : 1;
            int stageBonus = master.Loadout == Loadouts.DarkSakura ? Rounds.AngraMainyu.CurrentSealBonus : 0;
            master.MasterMaxMana = MasterCore.MaxManaForRound(master.Loadout, roundNum, master.MasterUpgraded, core.DevouredGrailShards + stageBonus);
            if (!MasterCore.IsPermanentlyDead(master))
                master.MasterMana = Math.Min(master.MasterMaxMana, master.MasterMana + gained);
            var devour = DarkSakuraDevourCorpse.Of(master);
            int devourIdx = devour != null ? master.abilities.IndexOf(devour) : -1;
            if (devourIdx >= 0)
            {
                var hero = GetHero(master);
                EmitEvent(master.Id, SimEventKind.AbilityCue, devourIdx,
                    position: hero != null ? hero.Position : master.Position,
                    secondaryId: DarkSakuraDevourCorpse.CueGrailDevoured);
            }
            else
            {
                var corr = DarkSakuraCorruption.Of(master);
                int abIdx = corr != null ? master.abilities.IndexOf(corr) : -1;
                if (abIdx >= 0)
                {
                    var hero = GetHero(master);
                    EmitEvent(master.Id, SimEventKind.AbilityCue, abIdx,
                        position: hero != null ? hero.Position : master.Position,
                        secondaryId: DarkSakuraCorruption.CueGrailDevoured);
                }
            }
        }

        public bool SpendHolyGrailShard(Unit hero, int boon)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            var master = GetMaster(hero);
            if (master == null || MasterCore.DevoursOwnGrailShards(master.Loadout) || boon < 1 || boon > RoundState.GrailBoonCount) return false;
            if (hero.GrailShards < 1 || hero.HasGrailBoon(boon)) return false;

            switch (boon)
            {
                case RoundState.BoonStats:
                    hero.BaseStrength += RoundState.GrailStatBonus;
                    hero.BaseAgility += RoundState.GrailStatBonus;
                    hero.BaseIntelligence += RoundState.GrailStatBonus;
                    break;
                case RoundState.BoonEmpoweredSeals: master.MasterEmpowered = true; break;
                case RoundState.BoonMasterUpgrade: master.MasterUpgraded = true; ShiroEvolution.Sync(this, master); LenPassive.Sync(this, master); break;
                default: return false;
            }

            hero.GrailShards--;
            hero.GrailBoonsMask |= (byte)(1 << (boon - 1));
            return true;
        }
    }
}
