using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public Unit GetHero(Unit unit)
        {
            int guard = 0;
            while (unit != null && unit.Kind != UnitKind.Hero && guard++ < 8)
                unit = GetUnit(unit.OwnerUnitId);
            return unit?.Kind == UnitKind.Hero ? unit : null;
        }

        /// <summary>
        /// Hero targeted by a Master (or Master summon/decoy) when casting seals and Master abilities.
        /// During the Round 8 Duel fight, benched allies' Masters redirect onto their team's active Duelist.
        /// </summary>
        public Unit GetMasterTargetHero(Unit unit)
        {
            var owner = GetHero(unit);
            if (owner == null) return null;
            if (Rounds.Duel.IsFighting && unit != null && unit.Kind != UnitKind.Hero
                && !(unit.Kind == UnitKind.Decoy && GetUnit(unit.OwnerUnitId)?.Kind == UnitKind.Hero))
            {
                int duelistId = Rounds.Duel.DuelistOf(owner.Team);
                if (duelistId >= 0 && owner.Id != duelistId && GetUnit(duelistId) is Unit duelist)
                    return duelist;
            }
            return owner;
        }

        /// <summary>
        /// True when <paramref name="master"/> belongs to a hero currently fighting in the Round 8/16 Duel (own Q/W/E/D seals locked; F/R allowed).
        /// False when an allied hero owns an <see cref="IDuelReplacementMasterAbility"/> that keeps the Duelist's Master fully open as a replacement Master.
        /// </summary>
        public bool IsDuelistOwnMasterInDuel(Unit master) =>
            Rounds.Duel.IsFighting && master != null && master.Kind == UnitKind.Master
            && GetHero(master) is Unit owner && Rounds.Duel.IsDuelist(owner)
            && !IsDuelistMasterOpenedByAlly(owner);

        bool IsDuelistMasterOpenedByAlly(Unit duelist)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var ally = units[i];
                if (ally.Kind != UnitKind.Hero || ally.Team != duelist.Team || ally.Id == duelist.Id) continue;
                var abilities = ally.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                    if (abilities[a] is IDuelReplacementMasterAbility r && r.OpensAllyDuelistMaster(this, ally))
                        return true;
            }
            return false;
        }

        /// <summary>
        /// True when <paramref name="unit"/> (hero or Master) is blocked from using its Master by the active Round 10 Tohno Mansion Event.
        /// False outside Mansion or when the paired hero carries an <see cref="IMansionMasterExemptionAbility"/>.
        /// </summary>
        public bool IsMasterBlockedInMansionEvent(Unit unit)
        {
            if (!Rounds.TohnoMansionEvent.Active || unit == null) return false;
            var hero = unit.Kind == UnitKind.Hero ? unit : GetHero(unit);
            if (hero != null)
            {
                for (int a = 0; a < hero.abilities.Count; a++)
                    if (hero.abilities[a] is IMansionMasterExemptionAbility ex && ex.AllowsMasterInMansionEvent(this, hero))
                        return false;
            }
            return true;
        }

        /// <summary>
        /// True when <paramref name="ability"/> on <paramref name="master"/> is blocked by round-event rules
        /// (all abilities during Duel pre-fight, combat freeze, or Round 10 Tohno Mansion Event unless exempt; Q/W/E/D seals on the duelist's own Master during Duel Fighting).
        /// </summary>
        public bool IsMasterAbilityLockedInDuel(Unit master, Ability ability)
        {
            if (master == null || master.Kind != UnitKind.Master) return false;
            if (Rounds.Duel.IsPreFight || IsCombatFrozenByRoundEvent || IsMasterBlockedInMansionEvent(master)) return true;
            if (IsDuelistOwnMasterInDuel(master) && ability is MasterAbilityBase mb && mb.IsCommonSeal)
                return true;
            return false;
        }

        /// <summary>
        /// True when <paramref name="item"/> is locked by an active round event:
        /// Master Rin's passive Zelretch's Sword (non-projected) during Round 8/16 Duel or Round 10 Tohno Mansion Event (unless Master-exempt),
        /// and inventory/projected Big Bob (<see cref="ItemId.BigBob"/>) during Round 8/16 Duel.
        /// </summary>
        public bool IsItemLockedInDuel(Unit unit, ItemSlot item) =>
            !item.IsEmpty
            && ((Rounds.Duel.IsActive && ((item.Id == ItemId.ZelretchSword && !item.Projected) || item.Id == ItemId.BigBob))
                || (IsMasterBlockedInMansionEvent(unit) && item.Id == ItemId.ZelretchSword && !item.Projected));

        /// <summary>True when <paramref name="unit"/> is a non-dueling ally waiting in the Round 8 Duel lobby (not currently intruding via Tag-In).</summary>
        public bool IsBenchedInDuel(Unit unit) => Rounds.Duel.IsBenchedHero(unit);

        /// <summary>Applies the 1 s anti-overlap lockout to every OTHER benched allied Master on <paramref name="casterMaster"/>'s team during the Round 8 Duel.</summary>
        internal void NotifyDuelMasterAbilityUsed(Unit casterMaster, MasterAbilityBase ability)
        {
            if (!Rounds.Duel.IsFighting || casterMaster == null || casterMaster.Kind != UnitKind.Master
                || ability == null || !ability.AppliesDuelTeamLockout
                || IsDuelistOwnMasterInDuel(casterMaster))
                return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master || u.Team != casterMaster.Team || u.Id == casterMaster.Id)
                    continue;
                if (IsDuelistOwnMasterInDuel(u)) continue;
                MasterCoreAbility.Of(u)?.ApplyDuelLockout(DuelState.AllyMasterLockoutDuration);
            }
        }

        internal void ClearAllMasterDuelState()
        {
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Master)
                    MasterCoreAbility.Of(units[i])?.ClearDuelState();
        }

        public Unit GetMaster(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Kind == UnitKind.Master) return unit;
            var hero = GetHero(unit);
            return hero != null && GetUnit(hero.MasterUnitId) is Unit m && m.Kind == UnitKind.Master ? m : null;
        }

        public bool ToggleMasterPassive(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || IsMasterBlockedInMansionEvent(hero)) return false;
            var master = GetMaster(hero);
            if (master == null || master.Loadout != Loadouts.Rin || !master.MasterUpgraded || MasterCore.IsPermanentlyDead(master)) return false;
            var prov = MasterProvisionPassive.Of(master);
            if (prov == null) return false;
            prov.DisableZelretchComboRefresh = !prov.DisableZelretchComboRefresh;
            return true;
        }

        public Unit SpawnMaster(Unit hero, string masterLoadout)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || !Loadouts.IsMaster(masterLoadout))
                throw new ArgumentException($"Invalid master spawn for '{masterLoadout}'.");
            float maxHp = 1000f, ms = 300f, tr = 0.6f;
            if (HeroData.HasHero(MasterCore.UnitKey))
            {
                var kv = HeroData.Hero(MasterCore.UnitKey);
                maxHp = Kv1.Float(kv, "StatusHealth", 1000f);
                ms = Kv1.Float(kv, "MovementSpeed", 300f);
                tr = Kv1.Float(kv, "MovementTurnRate", 0.6f);
            }
            int slot = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Hero && units[i].Team == hero.Team && units[i].Id < hero.Id) slot++;
            var hold = MasterHoldingOrigin(slot, hero.Team);
            var master = Spawn(hero.Team, hold, maxHp, ms, masterLoadout);
            master.Kind = UnitKind.Master;
            master.OwnerUnitId = hero.Id;
            master.TurnRate = tr;
            master.MasterState = MasterState.Parked;
            int roundNum = Rounds.Enabled ? Math.Max(1, Rounds.RoundNumber) : 1;
            master.MasterMaxMana = MasterCore.MaxManaForRound(masterLoadout, roundNum, master.MasterUpgraded);
            master.MasterMana = master.MasterMaxMana;
            hero.MasterUnitId = master.Id;
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.HoldingPosition = hold;
            SyncZelretchSword(master);
            ShiroEvolution.Sync(this, master);
            LenPassive.Sync(this, master);
            return master;
        }

        void ScrubCrossUnitLoadoutReferences(Unit swapped)
        {
            if (swapped == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Knockback is KnockbackState kb && kb.ClockOwnerId == swapped.Id && kb.SourceAbilityIndex >= 0)
                {
                    if (kb.PassThroughTerrain && Nav != null && Nav.IsLoaded)
                        u.Position = SettleOnNav(u.Position, kb.StartZone, kb.StartComponent);
                    u.Knockback = null;
                }
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m].Caster == swapped && u.modifiers[m].RemovedOnCasterLoadoutChange)
                        u.modifiers.RemoveAt(m);
                u.Dash?.Clock.ReleaseOwner(swapped.Id);
            }
            for (int i = 0; i < projectiles.Count; i++)
                projectiles[i].Clock.ReleaseOwner(swapped.Id);
        }

        public void SetMasterLoadout(Unit master, string masterLoadout, bool refill = true)
        {
            if (master == null || master.Kind != UnitKind.Master || !Loadouts.IsMaster(masterLoadout)) return;
            var hold = MasterCoreAbility.Of(master)?.HoldingPosition ?? master.Position;
            if (master.Casting != null) CancelCast(master, startCooldown: false);
            for (int i = 0; i < master.abilities.Count; i++)
                master.abilities[i].CancelActive(this, master);
            MasterCore.StopMasterActions(this, master);
            master.ClearBufferedOrders();
            ScrubCrossUnitLoadoutReferences(master);
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].OwnerUnitId == master.Id)
                {
                    units[i].Dash = null;
                    units[i].MoveTarget = null;
                    units[i].Health = 0f;
                    ResetUnitTransientEventsAndProjectiles(units[i]);
                }
            }
            ResetUnitTransientEventsAndProjectiles(master);
            master.modifiers.Clear();
            master.MasterState = MasterState.Parked;
            master.ClearAbilities();
            master.SetLoadout(masterLoadout);
            Loadouts.Apply(master);
            RefreshCachedFlags();
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.HoldingPosition = hold;
            MasterCore.SnapUnit(this, master, hold);
            int roundNum = Rounds.Enabled ? Math.Max(1, Rounds.RoundNumber) : 1;
            master.MasterMaxMana = MasterCore.MaxManaForRound(masterLoadout, roundNum, master.MasterUpgraded);
            master.MasterMana = refill ? master.MasterMaxMana : Math.Min(master.MasterMana, master.MasterMaxMana);
            if (refill) master.Health = master.MaxHealth;
            SyncZelretchSword(master);
            ShiroEvolution.Sync(this, master);
            LenPassive.Sync(this, master);
        }

        public void SetHeroLoadout(Unit hero, string heroLoadout, bool refill = true)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || Loadouts.HeroKey(heroLoadout) == null) return;
            if (hero.Casting != null) CancelCast(hero, startCooldown: false);
            CancelHeroActiveState(hero, cancelCastWithCooldown: false);
            ScrubCrossUnitLoadoutReferences(hero);
            ResetTalents(hero, refundCurrency: true);
            hero.ClearBufferedOrders();
            ResetUnitTransientEventsAndProjectiles(hero);
            RestoreInventoryOrder(hero);
            hero.modifiers.RemoveAll(m => !(m is BlackMarketGuardModifier));
            hero.BaseTimeScale = 1f;
            hero.ClearAllChannelMultipliers();
            hero.RoundRevivePending = false;
            hero.WardAttackCooldown = 0f;

            var oldRelic = ItemCatalog.RelicForHero(hero.Loadout);
            int oldRelicSlot = oldRelic != ItemId.None ? hero.FindItemSlot(oldRelic) : -1;

            var kv = HeroData.Hero(Loadouts.HeroKey(heroLoadout));
            hero.MaxHealth = Kv1.Float(kv, "StatusHealth");
            hero.MoveSpeed = Kv1.Float(kv, "MovementSpeed", 300f);
            hero.ClearAbilities();
            hero.SetLoadout(heroLoadout);
            Loadouts.Apply(hero);
            if (hero.HasGrailBoon(RoundState.BoonStats))
            {
                hero.BaseStrength += RoundState.GrailStatBonus;
                hero.BaseAgility += RoundState.GrailStatBonus;
                hero.BaseIntelligence += RoundState.GrailStatBonus;
            }
            if (oldRelicSlot >= 0)
            {
                var newRelic = ItemCatalog.RelicForHero(heroLoadout);
                if (newRelic != ItemId.None) hero.inventory[oldRelicSlot].Id = newRelic;
                else hero.inventory[oldRelicSlot].Clear();
            }
            hero.Health = refill ? hero.MaxHealth : Math.Min(hero.Health, hero.MaxHealth);
            if (GetMaster(hero) is Unit heroMaster)
            {
                ShiroEvolution.Sync(this, heroMaster);
                LenPassive.Sync(this, heroMaster);
            }
            SyncTimeScales();
        }

        internal Unit SpawnOrReuseCompanion(Unit ownerMaster, UnitKind kind, string loadout, float maxHealth, float moveSpeed)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == kind && u.OwnerUnitId == ownerMaster.Id && u.Loadout == loadout)
                {
                    u.MaxHealth = maxHealth;
                    u.Health = maxHealth;
                    u.MoveSpeed = moveSpeed;
                    u.BaseTimeScale = 1f;
                    u.ClearAllChannelMultipliers();
                    u.modifiers.Clear();
                    u.Casting = null;
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    u.LockRemaining = 0f;
                    ResetUnitTransientEventsAndProjectiles(u);
                    for (int a = 0; a < u.abilities.Count; a++)
                    {
                        u.abilities[a].CooldownRemaining = 0f;
                        u.abilities[a].ResetSnapshotState();
                    }
                    SyncTimeScales();
                    return u;
                }
            }
            if (!IsAuthority) return null;
            var spawned = Spawn(ownerMaster.Team, ownerMaster.Position, maxHealth, moveSpeed, loadout);
            spawned.Kind = kind;
            spawned.OwnerUnitId = ownerMaster.Id;
            return spawned;
        }

        public bool HasLenOrderCancel(Unit unit) =>
            unit != null && unit.Kind == UnitKind.Hero && GetMaster(unit) is Unit m && m.Loadout == Loadouts.Len && !MasterCore.IsPermanentlyDead(m);

        /// <summary>True when a hero's paired Master is Len, suppressing FoW self-reveals and localizing global skill sounds.</summary>
        public bool HasLenStealth(Unit unit) => HasLenOrderCancel(unit);

        /// <summary>True when a hero's paired Master is upgraded Len, hiding the hero from enemy Observer Wards and Capture Zone sight and halving Sentry True Sight &amp; Dust duration.</summary>
        public bool HasUpgradedLenStealth(Unit unit) =>
            unit != null && unit.Kind == UnitKind.Hero && GetMaster(unit) is Unit m && m.Loadout == Loadouts.Len && m.MasterUpgraded && !MasterCore.IsPermanentlyDead(m);

        internal void InterruptHeroForSupportTeleport(Unit hero) =>
            CancelHeroActiveState(hero, cancelCastWithCooldown: true);

        internal void CancelHeroActiveState(Unit hero, bool cancelCastWithCooldown)
        {
            if (hero == null) return;
            if (hero.Casting != null && !hero.Casting.IsCombo)
                CancelCast(hero, startCooldown: cancelCastWithCooldown);
            if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);
            for (int i = 0; i < hero.abilities.Count; i++)
                hero.abilities[i].CancelActive(this, hero);
            hero.AttackWardId = -1;
            hero.AttackSwingRemaining = 0f;
            hero.LockRemaining = 0f;
            if (hero.Knockback is KnockbackState kb && kb.PassThroughTerrain && Nav != null && Nav.IsLoaded)
                hero.Position = SettleOnNav(hero.Position, kb.StartZone, kb.StartComponent);
            hero.Knockback = null;
            hero.MoveTarget = null;
            hero.ClearPendingItem();
            hero.ClearPendingCast();
            hero.ClearBufferedOrders();
        }

        public void OnRoundStart()
        {
            if (!IsAuthority) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Health = 0f;
                    foreach (var a in u.abilities) a.ResetSnapshotState();
                }
            }
            int count = units.Count;
            for (int i = 0; i < count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Master)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].OnRoundReset(this, u);
                }
                else if (u.Kind == UnitKind.Hero)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].OnRoundStarted(this, u);
                }
            }
            SyncTimeScales();
        }

        public bool CanReceiveItem(Unit hero, ItemId id, bool projected = false, bool allowStash = true)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || id == ItemId.None) return false;
            if (id == ItemId.BlackMarketGuard) return !hero.HasBlackMarketGuard;
            if (ItemCatalog.IsRelic(id) && hero.HasItem(id)) return false;
            return FindItemPlacementSlot(hero, id, ItemCatalog.InitialChargesFor(id, projected), projected, preferMain: true, allowStash, out _) >= 0;
        }

        internal bool GrantProjectedItem(Unit hero, ItemId id)
        {
            if (!IsAuthority || !CanReceiveItem(hero, id, projected: true)) return false;
            if (id == ItemId.BlackMarketGuard)
            {
                hero.modifiers.Add(new BlackMarketGuardModifier { Parent = hero, Caster = hero, Remaining = 1f });
                return true;
            }
            if (!TryAddItem(hero, id, preferMain: true, out _, projected: true)) return false;
            if (ItemCatalog.IsRelic(id))
            {
                OnHeroRelicAcquired(hero, id);
                EmitEvent(hero.Id, SimEventKind.RelicAcquired, (int)id);
            }
            return true;
        }
    }
}
