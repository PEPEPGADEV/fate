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

        public Unit GetMaster(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Kind == UnitKind.Master) return unit;
            var hero = GetHero(unit);
            return hero != null && GetUnit(hero.MasterUnitId) is Unit m && m.Kind == UnitKind.Master ? m : null;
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
            master.MasterMana = master.MasterMaxMana;
            hero.MasterUnitId = master.Id;
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.HoldingPosition = hold;
            SyncZelretchSword(master);
            return master;
        }

        public void SetMasterLoadout(Unit master, string masterLoadout, bool refill = true)
        {
            if (master == null || master.Kind != UnitKind.Master || !Loadouts.IsMaster(masterLoadout)) return;
            var hold = MasterCoreAbility.Of(master)?.HoldingPosition ?? master.Position;
            if (master.Casting != null) CancelCast(master, startCooldown: false);
            MasterCore.StopMasterActions(this, master);
            master.ClearBufferedOrders();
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
            if (MasterCoreAbility.Of(master) is MasterCoreAbility core)
                core.HoldingPosition = hold;
            MasterCore.SnapUnit(this, master, hold);
            master.MasterMana = refill ? master.MasterMaxMana : Math.Min(master.MasterMana, master.MasterMaxMana);
            if (refill) master.Health = master.MaxHealth;
            SyncZelretchSword(master);
        }

        public void SetHeroLoadout(Unit hero, string heroLoadout, bool refill = true)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || Loadouts.HeroKey(heroLoadout) == null) return;
            if (hero.Casting != null) CancelCast(hero, startCooldown: false);
            CancelHeroActiveState(hero, cancelCastWithCooldown: false);
            hero.ClearBufferedOrders();
            ResetUnitTransientEventsAndProjectiles(hero);
            hero.modifiers.RemoveAll(m => !(m is BlackMarketGuardModifier));
            hero.BaseTimeScale = 1f;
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
            SyncTimeScales();
        }

        internal Unit SpawnOrReuseCompanion(Unit ownerMaster, UnitKind kind, string loadout, float maxHealth, float moveSpeed)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == kind && u.OwnerUnitId == ownerMaster.Id)
                {
                    u.MaxHealth = maxHealth;
                    u.Health = maxHealth;
                    u.MoveSpeed = moveSpeed;
                    u.BaseTimeScale = 1f;
                    u.modifiers.Clear();
                    u.Casting = null;
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    u.LockRemaining = 0f;
                    ResetUnitTransientEventsAndProjectiles(u);
                    if (u.Loadout != loadout)
                    {
                        u.ClearAbilities();
                        u.SetLoadout(loadout);
                        Loadouts.Apply(u);
                    }
                    else
                    {
                        for (int a = 0; a < u.abilities.Count; a++)
                        {
                            u.abilities[a].CooldownRemaining = 0f;
                            u.abilities[a].ResetSnapshotState();
                        }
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
            unit != null && unit.Kind == UnitKind.Hero && GetMaster(unit)?.Loadout == Loadouts.Len;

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
            hero.Knockback = null;
            hero.MoveTarget = null;
            hero.ClearPendingItem();
            hero.ClearPendingCast();
            hero.ClearBufferedOrders();
        }

        public void OnRoundStart()
        {
            if (!IsAuthority) return;
            foreach (var u in units)
            {
                if (u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy)
                {
                    u.Dash = null;
                    u.MoveTarget = null;
                    u.Health = 0f;
                    foreach (var a in u.abilities) a.ResetSnapshotState();
                }
                else if (u.Kind == UnitKind.Master)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                        u.abilities[a].OnRoundReset(this, u);
                }
            }
            SyncTimeScales();
        }

    }
}
