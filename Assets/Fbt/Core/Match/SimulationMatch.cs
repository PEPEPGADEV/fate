using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public RoundState Rounds { get; } = new RoundState();

        public static bool IsRoundHero(Unit u) =>
            u != null && u.Kind == UnitKind.Hero && !string.IsNullOrEmpty(u.Loadout) && (u.Team == 0 || u.Team == 1);

        /// <summary>Starts the round system with team spawns, midpoint capture zone, and optional Secret Shop.</summary>
        public void StartMatch(Vector2 team0Spawn, Vector2 team1Spawn, Vector2? captureZoneCenter = null, Vector2? secretShopPos = null, bool startRoundImmediately = true, float buyTime = 0f)
        {
            if (!IsAuthority) return;
            byte prevSeq = Rounds.FreshMatchSeq;
            Rounds.Reset();
            Rounds.FreshMatchSeq = unchecked((byte)(prevSeq + 1));
            Rounds.Enabled = true;
            Rounds.BuyTimeDuration = float.IsFinite(buyTime) ? Math.Clamp(buyTime, 0f, 60f) : 0f;
            Rounds.Team0Spawn = team0Spawn;
            Rounds.Team1Spawn = team1Spawn;

            var zone = captureZoneCenter ?? (team0Spawn + team1Spawn) * 0.5f;
            if (Nav != null && Nav.IsLoaded) zone = Nav.NearestFree(zone, MapNavGrid.ZoneArena);
            Rounds.HasCaptureZone = true;
            Rounds.ZoneCenter = zone;
            Rounds.ZoneRadius = RoundState.DefaultZoneRadius;

            if (secretShopPos.HasValue)
            {
                var shop = secretShopPos.Value;
                if (Nav != null && Nav.IsLoaded) shop = Nav.NearestFree(shop, MapNavGrid.ZoneArena);
                Rounds.HasSecretShop = true;
                Rounds.SecretShopPosition = shop;
            }

            UpdateMasterHoldingOrigins();
            if (startRoundImmediately) StartRound();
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

        /// <summary>Begins the next round: +2500 gold, reset once-per-round skills, revive dead heroes, reset Masters, Grail shards at round 6.</summary>
        public void StartRound()
        {
            if (!IsAuthority || !Rounds.Enabled || Rounds.MatchEnded) return;
            projectiles.Clear();
            Rounds.PendingNextRound = false;
            Rounds.RoundNumber++;
            Rounds.Active = true;
            Rounds.Remaining = RoundState.RoundDuration;
            Rounds.BuyTimeRemaining = Rounds.BuyTimeDuration;
            Rounds.Team0HadDeath = false;
            Rounds.Team1HadDeath = false;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ZoneProgress0 = 0f;
            Rounds.ZoneProgress1 = 0f;
            Rounds.ZoneContested = false;

            PrepareRoundHeroes();
            OnRoundStart();
            StartBlackMarketAuction();
            OnHolyGrailRound(Rounds.RoundNumber);
        }

        /// <summary>Restarts the current round (test control): revives dead heroes and resets round timer/zone without changing score.</summary>
        public void RestartRound()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            projectiles.Clear();
            Rounds.Active = false;
            Rounds.PendingNextRound = false;
            Rounds.MatchWinner = -1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            ReturnRoundHeroes();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); }
                else if (IsRoundHero(u) && u.IsAlive) u.Health = u.MaxHealth;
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
            projectiles.Clear();
            Rounds.BlackMarket.Reset();
            foreach (var u in units)
            {
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); continue; }
                if (IsRoundHero(u)) ResetHeroForFreshMatch(u, clearInventory: false);
            }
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
            u.Kills = 0;
            u.Deaths = 0;
            u.RoundDamageDealt = 0f;
            u.TotalDamageDealt = 0f;
            u.LastDamagedTick = -1;
            u.LastDamageSourceHeroId = -1;
            u.LastDamageAbilityCode = -1;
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
            if (clearInventory && Loadouts.HeroKey(u.Loadout) is string heroKey && HeroData.HasHero(heroKey))
            {
                var kv = HeroData.Hero(heroKey);
                u.BaseStrength = Kv1.Float(kv, "AttributeBaseStrength", 0f);
                u.BaseAgility = Kv1.Float(kv, "AttributeBaseAgility", 0f);
                u.BaseIntelligence = Kv1.Float(kv, "AttributeBaseIntelligence", 0f);
            }
            u.Health = u.MaxHealth;
            u.modifiers.Clear();
            u.Casting = null;
            u.Dash = null;
            u.Knockback = null;
            u.MoveTarget = null;
            u.LockRemaining = 0f;
            u.BaseTimeScale = 1f;
            u.ClearAllChannelMultipliers();
            u.ClearBufferedOrders();
            foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.ResetSnapshotState(); }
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
            }
            return true;
        }

        public void EndRound(int winner, RoundEndReason reason = RoundEndReason.Forced)
        {
            if (!IsAuthority || !Rounds.Enabled || !Rounds.Active) return;
            projectiles.Clear();
            Rounds.Active = false;
            Rounds.BuyTimeRemaining = 0f;
            Rounds.LastEndReason = reason;
            Rounds.LastRoundWinner = (winner == 0 || winner == 1) ? (sbyte)winner : (sbyte)-1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.ZoneContested = false;

            ReturnRoundHeroes();

            bool matchEnded = false;
            if (winner == 0 || winner == 1)
            {
                AddRoundWin(winner);
                matchEnded = Rounds.MatchEnded;
            }

            if (!matchEnded)
                Rounds.PendingNextRound = true;
        }

        public void Rematch()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            projectiles.Clear();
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
            Rounds.BlackMarket.Reset();

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Knockback = null;
                    u.Casting = null;
                    u.LockRemaining = 0f;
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
                    u.MasterUpgraded = false;
                    u.MasterEmpowered = false;
                    u.MasterState = MasterState.Parked;
                    u.MasterIsLenCat = false;
                    u.MasterCastFacingLocked = false;
                    u.MasterMana = u.MasterMaxMana;
                    u.Health = u.MaxHealth;
                    u.BaseTimeScale = 1f;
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
                    SyncZelretchSword(units[i]);
            SyncTimeScales();
            StartRound();
        }

        void PrepareRoundHeroes()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero)) continue;
                hero.Gold += RoundState.RoundGold;
                hero.RoundDamageDealt = 0f;
                hero.LastDamageSourceHeroId = -1;
                hero.LastDamageAbilityCode = -1;
                ResetOncePerRound(hero);
                if (Rounds.RoundNumber > 1)
                    hero.modifiers.RemoveAll(m => !m.SurvivesDeath || m is DanteClockModifier);
                hero.RoundRevivePending = false;
                hero.BaseTimeScale = 1f;
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                if (hero.Casting != null) CancelCast(hero, startCooldown: false);
                if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);
                for (int a = 0; a < hero.abilities.Count; a++)
                    hero.abilities[a].OnRoundReset(this, hero);
                if (!hero.IsAlive)
                {
                    hero.Health = hero.MaxHealth;
                    hero.Casting = null;
                    hero.Dash = null;
                    hero.Knockback = null;
                    hero.MoveTarget = null;
                    hero.LockRemaining = 0f;
                    SnapHeroToTeamSpawn(hero);
                }
            }
        }

        void ReturnRoundHeroes()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Health = 0f;
                    foreach (var a in u.abilities) a.ResetSnapshotState();
                    continue;
                }
                if (u.Kind == UnitKind.Master)
                {
                    if (u.Casting != null) CancelCast(u, startCooldown: false);
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].CancelActive(this, u);
                    if (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand)
                        MasterCore.ReturnToHolding(this, u);
                    continue;
                }
                if (!IsRoundHero(u)) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    u.abilities[a].OnRoundReset(this, u);
                u.modifiers.RemoveAll(m => !m.SurvivesDeath || m is DanteClockModifier);
                u.RoundRevivePending = false;
                u.BaseTimeScale = 1f;
                if (!u.IsAlive) continue;
                ForceEndHeroCombos(u);
                if (u.IsComboProtected || u.IsAnchored) continue;

                CancelHeroActiveState(u, cancelCastWithCooldown: false);
                SnapHeroToTeamSpawn(u);
                u.Health = Math.Min(u.MaxHealth, u.Health + u.MaxHealth * 0.5f);
            }
            SyncTimeScales();
        }

        void SnapHeroToTeamSpawn(Unit hero)
        {
            int slot = 0;
            for (int i = 0; i < units.Count; i++)
                if (IsRoundHero(units[i]) && units[i].Team == hero.Team && units[i].Id < hero.Id) slot++;
            var basePos = Rounds.SpawnOf(hero.Team);
            var offset = slot == 0 ? Vector2.Zero : new Vector2((slot % 3 - 1) * 90f, (slot / 3) * 90f);
            var dest = basePos + offset;
            if (Nav != null && Nav.IsLoaded) dest = Nav.NearestFree(dest, MapNavGrid.ZoneArena);
            MasterCore.SnapUnit(this, hero, dest);
        }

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

        bool IsTeamDefeated(int team)
        {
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
            int team = killed.Team;
            if (team == 0) Rounds.Team0HadDeath = true;
            else if (team == 1) Rounds.Team1HadDeath = true;
            else return;

            if (!IsTeamDefeated(team)) return;
            if (team == 0) Rounds.DefeatRemaining0 = RoundState.DefeatConfirmDuration;
            else Rounds.DefeatRemaining1 = RoundState.DefeatConfirmDuration;
        }

        void StepRound()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            if (Rounds.PendingNextRound)
            {
                Rounds.PendingNextRound = false;
                StartRound();
                return;
            }
            if (!Rounds.Active) return;

            float globalDt = TickDt * GlobalTimeScale;
            if (Rounds.BuyTimeRemaining > 0f)
            {
                Rounds.BuyTimeRemaining = Rounds.BuyTimeRemaining - globalDt <= Epsilon
                    ? 0f
                    : Rounds.BuyTimeRemaining - globalDt;
                return;
            }

            StepBlackMarket(globalDt);

            // Defeat confirmation windows (7 simulated seconds per team).
            if (StepTeamDefeatTimer(0, globalDt) || !Rounds.Active) return;
            if (StepTeamDefeatTimer(1, globalDt) || !Rounds.Active) return;

            // Capture zone: 15 simulated seconds uncontested wins immediately.
            if (Rounds.HasCaptureZone)
            {
                int c0 = 0, c1 = 0;
                float r2 = Rounds.ZoneRadius * Rounds.ZoneRadius;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u) || !u.IsAlive || u.IsComboProtected) continue;
                    if (Vector2.DistanceSquared(u.Position, Rounds.ZoneCenter) <= r2)
                    {
                        if (u.Team == 0) c0++;
                        else if (u.Team == 1) c1++;
                    }
                }
                Rounds.ZoneContested = c0 > 0 && c1 > 0;
                if (c0 > 0 && c1 == 0)
                {
                    Rounds.ZoneProgress0 = Math.Min(RoundState.ZoneCaptureTime, Rounds.ZoneProgress0 + globalDt);
                    if (Rounds.ZoneProgress0 >= RoundState.ZoneCaptureTime - Epsilon)
                    {
                        EndRound(0, RoundEndReason.ZoneCapture);
                        return;
                    }
                }
                else if (c1 > 0 && c0 == 0)
                {
                    Rounds.ZoneProgress1 = Math.Min(RoundState.ZoneCaptureTime, Rounds.ZoneProgress1 + globalDt);
                    if (Rounds.ZoneProgress1 >= RoundState.ZoneCaptureTime - Epsilon)
                    {
                        EndRound(1, RoundEndReason.ZoneCapture);
                        return;
                    }
                }
            }

            if (!Rounds.NoTimeLimit)
            {
                Rounds.Remaining = Math.Max(0f, Rounds.Remaining - globalDt);
                if (Rounds.Remaining <= Epsilon)
                    EndRound(-1, RoundEndReason.TimeoutDraw);
            }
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
            rem = Math.Max(0f, rem - globalDt);
            if (team == 0) Rounds.DefeatRemaining0 = rem;
            else Rounds.DefeatRemaining1 = rem;
            if (rem > Epsilon) return false;

            int other = team == 0 ? 1 : 0;
            bool otherHadDeath = other == 0 ? Rounds.Team0HadDeath : Rounds.Team1HadDeath;
            if (otherHadDeath && IsTeamDefeated(other))
                EndRound(-1, RoundEndReason.MutualWipeDraw);
            else
                EndRound(other, RoundEndReason.Elimination);
            return true;
        }

        // ── Shop zones, Relics & Zelretch Sword ──────────────────────────────

        public bool IsInBaseShop(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!Rounds.Enabled || Rounds.UniversalShop) return true;
            var spawn = Rounds.SpawnOf(hero.Team);
            return Vector2.DistanceSquared(hero.Position, spawn) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius;
        }

        public bool IsInSecretShop(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!Rounds.Enabled || Rounds.UniversalShop) return true;
            if (!Rounds.HasSecretShop) return IsInBaseShop(hero);
            return Vector2.DistanceSquared(hero.Position, Rounds.SecretShopPosition) <= RoundState.SecretShopRadius * RoundState.SecretShopRadius;
        }

        /// <summary>Buys item_hero_relic (10000 gold) at the Secret Shop (or anywhere in solo training).</summary>
        public bool BuyHeroRelic(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            var relic = ItemCatalog.RelicForHero(hero.Loadout);
            if (relic == ItemId.None || hero.HasItem(relic)) return false;
            if (!IsInSecretShop(hero)) return false;
            int cost = ItemCatalog.RelicCost;
            if (hero.Gold < cost) return false;
            if (!TryAddItem(hero, relic, preferMain: true)) return false;
            hero.Gold -= cost;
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
            EmitEvent(hero.Id, SimEventKind.RelicAcquired, (int)relic);
            return true;
        }

        /// <summary>Grants or revokes item_zelretch_sword based on whether the hero's Master is Rin.</summary>
        public void SyncZelretchSword(Unit master)
        {
            if (!IsAuthority || master == null || master.Kind != UnitKind.Master) return;
            var hero = GetHero(master);
            if (hero == null) return;
            int slot = hero.FindItemSlot(ItemId.ZelretchSword);
            if (master.Loadout == Loadouts.Rin)
            {
                if (slot < 0) TryAddItem(hero, ItemId.ZelretchSword, preferMain: true);
            }
            else if (slot >= 0)
            {
                hero.inventory[slot].Clear();
            }
        }

        /// <summary>Buys a regular base-shop item (shops.txt consumables) at the Base Shop (or anywhere in solo training).</summary>
        public bool BuyShopItem(Unit hero, ItemId id)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!ItemCatalog.IsBaseShopItem(id) || !IsInBaseShop(hero)) return false;
            int cost = ItemCatalog.Cost(id);
            if (cost <= 0 || hero.Gold < cost) return false;
            if (!TryAddItem(hero, id, preferMain: true, out int placedSlot)) return false;
            hero.inventory[placedSlot].RefundRemaining = RoundState.SellGraceDuration;
            hero.Gold -= cost;
            return true;
        }

        /// <summary>Gold returned if <paramref name="slot"/> is sold now (100% during 10 s grace for unused Base Shop items, 50% if ItemSellable, else 0).</summary>
        public int GetSellRefund(Unit hero, int slot)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || slot < 0 || slot >= ItemCatalog.TotalSlotCount)
                return 0;
            var item = hero.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsDroppable(item.Id) || !IsInBaseShop(hero))
                return 0;
            int cost = ItemCatalog.Cost(item.Id);
            if (cost <= 0) return 0;
            if (item.RefundRemaining > 0f && ItemCatalog.IsBaseShopItem(item.Id)
                && (ItemCatalog.IsStackable(item.Id) || item.Charges == ItemCatalog.InitialCharges(item.Id)))
                return cost;
            return ItemCatalog.IsSellable(item.Id) ? cost / 2 : 0;
        }

        /// <summary>Sells a refundable item at the Base Shop, refunding gold and clearing the slot (or 1 ward from a stack).</summary>
        public bool SellItem(Unit hero, int slot)
        {
            if (!IsAuthority) return false;
            int refund = GetSellRefund(hero, slot);
            if (refund <= 0) return false;
            var item = hero.inventory[slot];
            if (ItemCatalog.IsStackable(item.Id) && item.Charges > 1)
            {
                hero.inventory[slot].Charges--;
                hero.inventory[slot].RefundRemaining = 0f;
            }
            else
            {
                hero.inventory[slot].Clear();
            }
            hero.Gold += refund;
            return true;
        }

        /// <summary>Discards any droppable item (ItemDroppable=1) to free an inventory/stash slot without gold refund.</summary>
        public bool DiscardItem(Unit hero, int slot)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            if (slot < 0 || slot >= ItemCatalog.TotalSlotCount) return false;
            if (slot >= ItemCatalog.MainSlotCount && !IsInBaseShop(hero)) return false;
            var item = hero.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsDroppable(item.Id)) return false;
            hero.inventory[slot].Clear();
            return true;
        }

        // ── Kiritsugu Black Market Auction (black_market.lua) ────────────────

        bool IsUpgradedKiritsuguOwner(Unit hero) =>
            hero != null && hero.Kind == UnitKind.Hero
            && GetMaster(hero) is Unit m && m.Loadout == Loadouts.Kiritsugu && m.MasterUpgraded;

        public void StartBlackMarketAuction()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            ResolveBlackMarketAuction();
            Rounds.BlackMarket.RollNewAuction();
        }

        void StepBlackMarket(float globalDt)
        {
            var bm = Rounds.BlackMarket;
            if (!bm.Open || bm.Frozen) return;
            bm.Remaining = Math.Max(0f, bm.Remaining - globalDt);
            if (bm.Remaining <= Epsilon)
                ResolveBlackMarketAuction();
        }

        public bool PlaceBlackMarketBid(Unit hero, int lotIndex, int amount)
        {
            var bm = Rounds.BlackMarket;
            if (!IsAuthority || !bm.Open || lotIndex < 0 || lotIndex >= bm.Lots.Count) return false;
            if (!IsUpgradedKiritsuguOwner(hero)) return false;

            var lot = bm.Lots[lotIndex];
            int minimum = lot.LeaderUnitId < 0 ? lot.StartPrice : lot.Price + BlackMarketState.BidStep;
            if (amount < minimum || (amount - lot.StartPrice) % BlackMarketState.BidStep != 0) return false;

            int reserved = lot.LeaderUnitId == hero.Id ? lot.Price : 0;
            if (hero.Gold < amount - reserved) return false;

            RefundBlackMarketLot(lot);
            hero.Gold -= amount;
            lot.LeaderUnitId = hero.Id;
            lot.Price = amount;
            bm.SetLot(lotIndex, lot);
            return true;
        }

        public void ResolveBlackMarketAuction()
        {
            var bm = Rounds.BlackMarket;
            if (!IsAuthority || !bm.Open) return;
            bm.Open = false;
            bm.Remaining = 0f;
            for (int i = 0; i < bm.Lots.Count; i++)
            {
                var lot = bm.Lots[i];
                if (lot.LeaderUnitId < 0) continue;
                var hero = GetUnit(lot.LeaderUnitId);
                if (GiveBlackMarketLot(hero, lot.Item))
                {
                    lot.Sold = true;
                }
                else
                {
                    RefundBlackMarketLot(lot);
                    lot.LeaderUnitId = -1;
                }
                bm.SetLot(i, lot);
            }
        }

        public bool GiveBlackMarketLot(Unit hero, ItemId item)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !BlackMarketState.IsLotItem(item))
                return false;
            if (item == ItemId.BlackMarketGuard)
            {
                if (hero.HasBlackMarketGuard) return false;
                hero.modifiers.Add(new BlackMarketGuardModifier { Parent = hero, Caster = hero, Remaining = 1f });
                return true;
            }
            return TryAddItem(hero, item, preferMain: true);
        }

        void RefundBlackMarketLot(BlackMarketLot lot)
        {
            if (lot.LeaderUnitId >= 0 && GetUnit(lot.LeaderUnitId) is Unit prev && prev.Kind == UnitKind.Hero)
                prev.Gold += lot.Price;
        }

        public bool TryAddItem(Unit hero, ItemId id, bool preferMain = true) =>
            TryAddItem(hero, id, preferMain, out _);

        bool TryAddItem(Unit hero, ItemId id, bool preferMain, out int placedSlot)
        {
            placedSlot = -1;
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || id == ItemId.None) return false;
            byte addCharges = ItemCatalog.InitialCharges(id);
            if (ItemCatalog.IsStackable(id))
            {
                int existing = hero.FindItemSlot(id);
                if (existing >= 0 && hero.inventory[existing].Charges + addCharges <= 99)
                {
                    hero.inventory[existing].Charges = (byte)(hero.inventory[existing].Charges + addCharges);
                    placedSlot = existing;
                    return true;
                }
            }
            int slot = preferMain ? hero.FindOpenSlot(includeStash: true) : hero.FindOpenStashSlot();
            if (slot < 0 && !preferMain) slot = hero.FindOpenSlot(includeStash: false);
            if (slot < 0) return false;
            hero.inventory[slot] = new ItemSlot
            {
                Id = id,
                Charges = addCharges,
                CooldownRemaining = SharedCooldownRemaining(hero, id),
            };
            placedSlot = slot;
            return true;
        }

        public bool TransferStashToInventory(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !IsInBaseShop(hero)) return false;
            bool moved = false;
            for (int s = ItemCatalog.MainSlotCount; s < ItemCatalog.TotalSlotCount; s++)
            {
                if (hero.inventory[s].IsEmpty) continue;
                int open = hero.FindOpenSlot(includeStash: false);
                if (open < 0) break;
                hero.inventory[open] = hero.inventory[s];
                hero.inventory[s].Clear();
                moved = true;
            }
            return moved;
        }

        public bool SwapItemSlots(Unit hero, int fromSlot, int toSlot)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            if (fromSlot < 0 || fromSlot >= ItemCatalog.TotalSlotCount || toSlot < 0 || toSlot >= ItemCatalog.TotalSlotCount || fromSlot == toSlot)
                return false;
            bool touchesStash = fromSlot >= ItemCatalog.MainSlotCount || toSlot >= ItemCatalog.MainSlotCount;
            if (touchesStash && !IsInBaseShop(hero)) return false;
            var tmp = hero.inventory[fromSlot];
            hero.inventory[fromSlot] = hero.inventory[toSlot];
            hero.inventory[toSlot] = tmp;
            return true;
        }

        // ── Holy Grail Shards (holy_grail.lua) ───────────────────────────────

        void OnHolyGrailRound(int roundNumber)
        {
            if (roundNumber != RoundState.GrailGrantRound) return;
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero)) continue;
                var master = GetMaster(hero);
                int amount = master?.Loadout == Loadouts.Kiritsugu ? 2 : 1;
                hero.GrailShards += amount;
            }
        }

        public void AddHolyGrailShards(Unit hero, int amount)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || amount <= 0) return;
            hero.GrailShards += amount;
        }

        public bool SpendHolyGrailShard(Unit hero, int boon)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero) return false;
            var master = GetMaster(hero);
            if (master == null || boon < 1 || boon > RoundState.GrailBoonCount) return false;
            if (hero.GrailShards < 1 || hero.HasGrailBoon(boon)) return false;

            switch (boon)
            {
                case RoundState.BoonStats:
                    hero.BaseStrength += RoundState.GrailStatBonus;
                    hero.BaseAgility += RoundState.GrailStatBonus;
                    hero.BaseIntelligence += RoundState.GrailStatBonus;
                    break;
                case RoundState.BoonAntiStun:
                    if (!TryAddItem(hero, ItemId.HolyGrailAntiStun, preferMain: true))
                        return false;
                    break;
                case RoundState.BoonEmpoweredSeals:
                    master.MasterEmpowered = true;
                    break;
                case RoundState.BoonMasterUpgrade:
                    master.MasterUpgraded = true;
                    break;
                default:
                    return false;
            }

            hero.GrailShards--;
            hero.GrailBoonsMask |= (byte)(1 << (boon - 1));
            return true;
        }

        // ── Active Item Execution (60 Hz OrderKind.UseItem) ──────────────────
        // Full item handlers live in SimulationItems.cs.
    }
}
