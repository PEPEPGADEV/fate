using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public const float WardAttackRange = 200f;
        public const float HeroAttackInterval = 1.5f;
        public const float WardAttackInterval = HeroAttackInterval;
        public const float HeroAttackPoint = 0.35f;
        public const float HeroAttackAcquireRange = 400f;
        public const float HeroVisionRange = 1800f;
        public const float MasterVisionRange = 1200f;
        public const float ObserverWardVisionRange = 1600f;


        internal float SharedCooldownRemaining(Unit hero, ItemId id)
        {
            string group = ItemCatalog.SharedCooldownGroup(id);
            float max = (uint)id < (uint)hero.itemCooldowns.Length ? hero.itemCooldowns[(int)id] : 0f;
            if (group != null)
            {
                for (int i = 1; i < hero.itemCooldowns.Length; i++)
                    if (hero.itemCooldowns[i] > max && ItemCatalog.SharedCooldownGroup((ItemId)i) == group)
                        max = hero.itemCooldowns[i];
            }
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                var slot = hero.inventory[s];
                if (slot.IsEmpty) continue;
                if ((slot.Id == id || (group != null && ItemCatalog.SharedCooldownGroup(slot.Id) == group))
                    && slot.CooldownRemaining > max)
                    max = slot.CooldownRemaining;
            }
            return max;
        }

        void StartItemCooldown(Unit hero, int slot, ItemId id, float cd)
        {
            if (Wtf) cd = 0f;
            else if (cd > 0f && hero != null) cd *= hero.ItemCooldownMultiplier;
            if (slot >= 0 && slot < hero.inventory.Length && hero.inventory[slot].Id == id)
            {
                hero.inventory[slot].CooldownRemaining = cd;
                hero.inventory[slot].RefundRemaining = 0f; hero.inventory[slot].RefundCharges = 0; hero.inventory[slot].RefundUnitCost = 0;
            }

            if (cd <= 0f) return;
            string group = ItemCatalog.SharedCooldownGroup(id);
            if ((uint)id < (uint)hero.itemCooldowns.Length)
                hero.itemCooldowns[(int)id] = Math.Max(hero.itemCooldowns[(int)id], cd);
            if (group != null)
            {
                for (int i = 1; i < hero.itemCooldowns.Length; i++)
                    if (ItemCatalog.SharedCooldownGroup((ItemId)i) == group)
                        hero.itemCooldowns[i] = Math.Max(hero.itemCooldowns[i], cd);
            }
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                if (s == slot || hero.inventory[s].IsEmpty) continue;
                if (hero.inventory[s].Id == id || (group != null && ItemCatalog.SharedCooldownGroup(hero.inventory[s].Id) == group))
                    hero.inventory[s].CooldownRemaining = Math.Max(hero.inventory[s].CooldownRemaining, cd);
            }
        }

        internal void StartTeamItemCooldown(Unit caster, ItemId id, float cd)
        {
            if (Wtf || caster == null || cd <= 0f || IsFreeForAll) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || u.Team != caster.Team || u.Id == caster.Id) continue;
                StartItemCooldown(u, -1, id, cd);
            }
        }

        void ConsumeItemCharge(Unit hero, int slot, ItemId id, float cd)
        {
            bool breakProjectedBm = hero.inventory[slot].Projected
                && (ItemCatalog.BreaksAfterSingleUseWhenProjected(id)
                    || (ItemCatalog.IsMegaItem(id) && ItemCatalog.InitialCharges(id) > 0));
            int charges = hero.inventory[slot].Charges - 1;
            if (charges <= 0)
            {
                hero.inventory[slot].Clear();
                StartItemCooldown(hero, -1, id, cd);
            }
            else
            {
                hero.inventory[slot].Charges = (ushort)charges;
                hero.inventory[slot].RefundRemaining = 0f; hero.inventory[slot].RefundCharges = 0; hero.inventory[slot].RefundUnitCost = 0;
                StartItemCooldown(hero, slot, id, cd);
            }
            if (breakProjectedBm)
                EmitEvent(hero.Id, SimEventKind.ItemBroken, (int)id, position: hero.Position);
        }

        public const float ItemCastTurnToleranceCos = 0.98f;

        IHiddenItemCastOriginAbility FindHiddenItemCastOrigin(Unit unit, ItemId id)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IHiddenItemCastOriginAbility h && h.CanCastItemWhileHidden(this, unit, id))
                    return h;
            return null;
        }

        public bool CanCastHiddenItem(Unit unit, ItemId id) => FindHiddenItemCastOrigin(unit, id) != null;

        public bool TryGetItemCastOrigin(Unit unit, ItemId id, Vector2 targetPoint, out Vector2 origin)
        {
            var hiddenAb = FindHiddenItemCastOrigin(unit, id);
            if (hiddenAb != null && hiddenAb.TryGetHiddenItemCastOrigin(this, unit, targetPoint, out origin, out _))
                return true;
            origin = unit != null ? unit.Position : default;
            return unit != null;
        }

        public bool UseItem(Unit unit, int slot, Vector2 point = default, int targetUnitId = -1)
        {
            if (IsSimulationPaused) return false;
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.IsStunned
                || unit.IsSilenced || unit.IsComboProtected
                || VanishStepModifier.Of(unit) != null)
                return false;
            if (slot < 0 || slot >= ItemCatalog.MainSlotCount) return false;
            var item = unit.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)) return false;
            if (Rounds.Duel.IsPreFight) return false;
            if (IsItemLockedInDuel(unit, item)) return false;
            if (IsBenchedInDuel(unit) && !ItemCatalog.IsDuelExclusiveItem(item.Id)) return false;
            if (Rounds.InBuyPhase && !ItemCatalog.UsableInBuyPhase(item.Id)) return false;

            bool blockedByAction = unit.HasActionBlocker || unit.HasOrderBlockingAbility;
            IHiddenItemCastOriginAbility hiddenOriginAb = null;
            bool usingHiddenOrigin = false;
            Vector2 hiddenOrigin = default;
            Vector2 hiddenDefaultFwd = default;
            if (blockedByAction)
            {
                hiddenOriginAb = FindHiddenItemCastOrigin(unit, item.Id);
                if (hiddenOriginAb == null || !hiddenOriginAb.TryGetHiddenItemCastOrigin(this, unit, point, out hiddenOrigin, out hiddenDefaultFwd))
                    return false;
                usingHiddenOrigin = true;
            }

            if (item.Id == ItemId.Bat && BatRecastModifier.Of(unit) is BatRecastModifier batRecast && batRecast.CanRecastNow)
                return !usingHiddenOrigin && ExecuteBatRecast(unit, batRecast);

            if (!item.IsReady) return false;

            if (ItemCatalog.IsImmediate(item.Id))
            {
                bool ok = ExecuteImmediateItem(unit, slot, item.Id, point, targetUnitId, usingHiddenOrigin ? hiddenOrigin : (Vector2?)null);
                if (ok && usingHiddenOrigin) hiddenOriginAb.OnHiddenItemCast(this, unit, item.Id, hiddenOrigin);
                return ok;
            }

            if (unit.Casting != null || unit.Dash != null || unit.LockRemaining > 0f)
                return false;
            Vector2? originOpt = usingHiddenOrigin ? hiddenOrigin : (Vector2?)null;
            if (!TryGetItemCastDirection(unit, item.Id, point, targetUnitId, out var dir, out bool needsTurn, out bool outOfRange, originOpt))
                return false;
            if (usingHiddenOrigin) needsTurn = false;

            if (outOfRange)
            {
                if (usingHiddenOrigin || HasFirstPersonMode(unit)) return false;
                if (!TryGetItemChaseGoal(unit, item.Id, point, targetUnitId, out var goalPos)) return false;
                if (IssueMove(unit, goalPos) && unit.MoveTarget.HasValue)
                {
                    unit.PendingItemSlot = slot;
                    unit.PendingItemId = item.Id;
                    unit.PendingItemPoint = point;
                    unit.PendingItemTargetId = targetUnitId;
                    return true;
                }
                return false;
            }

            if (!usingHiddenOrigin)
            {
                unit.MoveTarget = null;
                unit.AttackWardId = -1;
                unit.AttackSwingRemaining = 0f;
                unit.ClearPendingCast();
            }

            if (needsTurn)
            {
                Face(unit, dir, instant: false);
                unit.PendingItemSlot = slot;
                unit.PendingItemId = item.Id;
                unit.PendingItemPoint = point;
                unit.PendingItemTargetId = targetUnitId;
                return true;
            }

            unit.ClearPendingItem();
            if (!usingHiddenOrigin && dir != default) Face(unit, dir, instant: HasFirstPersonMode(unit));
            bool nonImmOk = ExecuteNonImmediateItem(unit, slot, item.Id, point, targetUnitId, originOpt, hiddenDefaultFwd);
            if (nonImmOk && usingHiddenOrigin) hiddenOriginAb.OnHiddenItemCast(this, unit, item.Id, hiddenOrigin);
            return nonImmOk;
        }

        bool ExecuteImmediateItem(Unit unit, int slot, ItemId id, Vector2 point, int targetUnitId, Vector2? originOverride = null)
        {
            bool executed;
            switch (id)
            {
                case ItemId.ZelretchSword:
                    BreakInvisForItem(unit);
                    ExecuteZelretchSword(unit, slot);
                    executed = true;
                    break;
                case ItemId.GuardCharm:
                    BreakInvisForItem(unit);
                    ExecuteGuardCharm(unit, slot);
                    executed = true;
                    break;
                case ItemId.Kaleidoscope:
                    BreakInvisForItem(unit);
                    ExecuteKaleidoscope(unit, slot);
                    executed = true;
                    break;
                case ItemId.TohsakaTokiomi:
                case ItemId.Bat:
                case ItemId.Kawarimi:
                    BreakInvisForItem(unit);
                    ExecuteReactionCharmCast(unit, slot, id);
                    return true;
                case ItemId.DanteClock:
                    BreakInvisForItem(unit);
                    ExecuteDanteClock(unit, slot);
                    executed = true;
                    break;
                case ItemId.TeterivBeer:
                    BreakInvisForItem(unit);
                    ExecuteTeterivBeer(unit, slot);
                    executed = true;
                    break;
                case ItemId.CraftBeer:
                    BreakInvisForItem(unit);
                    ExecuteCraftBeer(unit, slot);
                    executed = true;
                    break;
                case ItemId.LancelotRelic:
                    // A joke with no effect on the fight: keeps invisibility and does not count as an item use for other skills.
                    StartItemCooldown(unit, slot, id, ItemCatalog.LancelotRelicCooldown);
                    EmitEvent(unit.Id, SimEventKind.ItemUse, (int)id);
                    return true;
                case ItemId.Contract:
                    executed = ExecuteContract(unit, slot, targetUnitId);
                    break;
                case ItemId.DustOfAppearance:
                    ExecuteDustOfAppearance(unit, slot, originOverride);
                    executed = true;
                    break;
                case ItemId.DuelTagIn:
                    executed = ExecuteDuelTagIn(unit, slot);
                    break;
                case ItemId.DuelSquashRain:
                    executed = ExecuteDuelSquashRain(unit, slot);
                    break;
                case ItemId.DuelTomato:
                    executed = ExecuteDuelTomato(unit, slot, point);
                    break;
                case ItemId.BigPepsiCan:
                    BreakInvisForItem(unit);
                    executed = ExecuteBigPepsiCan(unit, slot);
                    break;
                default:
                    return false;
            }
            if (executed && id != ItemId.DuelTomato) NotifyItemUsed(unit, id);
            return executed;
        }

        bool ExecuteNonImmediateItem(Unit unit, int slot, ItemId id, Vector2 point, int targetUnitId,
            Vector2? originOverride = null, Vector2 defaultForward = default)
        {
            bool executed;
            switch (id)
            {
                case ItemId.PigBrick:
                    executed = ExecutePigBrick(unit, slot, targetUnitId, originOverride);
                    break;
                case ItemId.PepsiCan:
                case ItemId.ColaCan:
                    executed = ExecutePepsimanCanThrow(unit, slot, id, targetUnitId);
                    break;
                case ItemId.HitogamiRat:
                    executed = ExecuteHitogamiRat(unit, slot, point, originOverride);
                    break;
                case ItemId.Nanatsuyoru:
                    executed = ExecuteNanatsuyoru(unit, slot, point, originOverride);
                    break;
                case ItemId.PigBrickPoint:
                    BreakInvisForItem(unit);
                    ExecutePigBrickPoint(unit, slot, point, originOverride, defaultForward);
                    executed = true;
                    break;
                case ItemId.FatePig:
                    BreakInvisForItem(unit);
                    ExecuteFatePig(unit, slot, point, originOverride, defaultForward);
                    executed = true;
                    break;
                case ItemId.MegaPigShroom:
                    BreakInvisForItem(unit);
                    ExecuteMegaPigShroom(unit, slot, point, originOverride, defaultForward);
                    executed = true;
                    break;
                case ItemId.VanishStep:
                    if (unit.IsComboAnchored || unit.IsTeleportLocked || unit.Casting?.IsCombo == true) return false;
                    BreakInvisForItem(unit);
                    ExecuteVanishStep(unit, slot, point);
                    return true;
                case ItemId.MegaShadowGuard:
                    if (unit.IsComboAnchored || unit.IsTeleportLocked || unit.Casting?.IsCombo == true) return false;
                    BreakInvisForItem(unit);
                    ExecuteMegaShadowGuard(unit, slot, point);
                    return true;
                case ItemId.WardObserver:
                case ItemId.WardSentry:
                    BreakInvisForItem(unit);
                    ExecutePlantWard(unit, slot, id, point, originOverride);
                    executed = true;
                    break;
                case ItemId.Strashilka:
                    BreakInvisForItem(unit);
                    ExecuteStrashilka(unit, slot, point, originOverride);
                    executed = true;
                    break;
                case ItemId.MegaStrashilkaSquash:
                    BreakInvisForItem(unit);
                    ExecuteMegaStrashilkaSquash(unit, slot, point, originOverride);
                    executed = true;
                    break;
                case ItemId.Squash:
                    BreakInvisForItem(unit);
                    ExecutePlantSquash(unit, slot, point, originOverride);
                    executed = true;
                    break;
                case ItemId.BigBob:
                    if (Rounds.Duel.IsActive) return false;
                    BreakInvisForItem(unit);
                    ExecutePlantBigBob(unit, slot, point, originOverride);
                    executed = true;
                    break;
                case ItemId.BlinkDagger:
                    return ExecuteBlinkDagger(unit, slot, point);
                case ItemId.MegaBlinkShroom:
                    return ExecuteMegaBlinkShroom(unit, slot, point);
                default:
                    return false;
            }
            if (executed) NotifyItemUsed(unit, id);
            return executed;
        }

        static void BreakInvisForItem(Unit unit) =>
            unit.modifiers.RemoveAll(m => m is InvisibleModifier);

        void ExecuteZelretchSword(Unit hero, int slot)
        {
            bool isProjected = hero.inventory[slot].Projected;
            var master = GetMaster(hero);
            bool upgraded = !isProjected && master?.MasterUpgraded == true && !MasterCore.IsPermanentlyDead(master);
            bool refreshCombo = upgraded && MasterProvisionPassive.Of(master)?.DisableZelretchComboRefresh != true;

            float refreshed = 0f;
            for (int i = 0; i < hero.abilities.Count; i++)
            {
                var a = hero.abilities[i];
                bool isCombo = a.IsComboFor(hero);
                if (upgraded && (!isCombo || refreshCombo)) refreshed += a.ResetRoundUsageCooldown();
                if (!refreshCombo && isCombo) continue;
                if (a.CooldownRemaining > 0f)
                    refreshed += a.RefreshAbilityCooldown(hero);
                if (a is IChargeAbility charged)
                    refreshed += charged.RefillCharges(hero);
            }
            for (int i = 0; i < hero.inventory.Length; i++)
            {
                if (i == slot || hero.inventory[i].IsEmpty || hero.inventory[i].Id == ItemId.ZelretchSword) continue;
                if (hero.inventory[i].CooldownRemaining > 0f)
                {
                    refreshed += hero.inventory[i].CooldownRemaining;
                    hero.inventory[i].CooldownRemaining = 0f;
                }
            }
            float savedZelretchCd = hero.itemCooldowns[(int)ItemId.ZelretchSword];
            hero.ClearItemCooldowns();
            hero.itemCooldowns[(int)ItemId.ZelretchSword] = savedZelretchCd;

            if (isProjected)
            {
                ConsumeItemCharge(hero, slot, ItemId.ZelretchSword, 0f);
            }
            else
            {
                float cd = Wtf ? 0f
                    : upgraded ? (refreshed > 0f ? refreshed : ItemCatalog.ZelretchEmptyCooldown)
                    : ItemCatalog.ZelretchCooldown;
                hero.inventory[slot].CooldownRemaining = cd;
            }
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.ZelretchSword);
        }

        void ExecuteTeterivBeer(Unit hero, int slot)
        {
            float duration = ItemCatalog.TeterivBeerDuration;
            float healPerSec = duration > 0f ? ItemCatalog.TeterivBeerHealTotal / duration : 0f;
            if (IsAuthority && duration > 0f)
            {
                hero.modifiers.RemoveAll(m => m is TeterivBeerModifier);
                hero.modifiers.Add(new TeterivBeerModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    HealPerSecond = healPerSec,
                });
            }
            ConsumeItemCharge(hero, slot, ItemId.TeterivBeer, ItemCatalog.TeterivBeerCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.TeterivBeer);
        }

        void ExecuteCraftBeer(Unit hero, int slot)
        {
            float fraction = ItemCatalog.CraftBeerRefillFraction;
            for (int i = 0; i < hero.abilities.Count; i++)
                if (hero.abilities[i] is IUniqueResourceRefillAbility refill)
                    refill.RefillUniqueResource(this, hero, fraction);
            ConsumeItemCharge(hero, slot, ItemId.CraftBeer, ItemCatalog.CraftBeerCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.CraftBeer);
        }

        bool ExecuteContract(Unit hero, int slot, int targetUnitId)
        {
            var target = GetUnit(targetUnitId);
            if (target == null || target.Kind != UnitKind.Hero || target.Team == hero.Team) return false;
            if (Rounds.HasPendingContract(hero.Id, target.Id) || Rounds.PendingContracts.Count >= RoundState.MaxPendingContracts)
                return false;

            ConsumeItemCharge(hero, slot, ItemId.Contract, ItemCatalog.ContractCooldown);
            if (IsAuthority) Rounds.AddPendingContract(hero.Id, target.Id);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.Contract, secondaryId: target.Id);
            return true;
        }

        void ExecuteDustOfAppearance(Unit hero, int slot, Vector2? originOverride = null)
        {
            var origin = originOverride ?? hero.Position;
            ConsumeItemCharge(hero, slot, ItemId.DustOfAppearance, ItemCatalog.DustCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.DustOfAppearance, position: origin);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.DustOfAppearance, position: origin);
            if (!IsAuthority) return;

            RegisterDustTrueSightZone(origin, ItemCatalog.DustRadius, hero.Team, ItemCatalog.DustDuration, hero.Id);
            float r2 = ItemCatalog.DustRadius * ItemCatalog.DustRadius;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsTargetable || !AreHostile(hero, u)) continue;
                if (Vector2.DistanceSquared(origin, SeenPosition(hero, u)) > r2) continue;
                float dur = ItemCatalog.DustDuration * (HasUpgradedLenStealth(u) ? 0.5f : 1f);
                DustRevealModifier existing = null;
                for (int m = 0; m < u.modifiers.Count; m++)
                {
                    if (u.modifiers[m] is DustRevealModifier dm && (IsFreeForAll ? dm.Caster == hero : dm.ViewerTeam == hero.Team))
                    {
                        existing = dm;
                        break;
                    }
                }
                if (existing != null)
                {
                    existing.Remaining = Math.Max(existing.Remaining, dur);
                    existing.Caster = hero;
                }
                else
                {
                    u.modifiers.Add(new DustRevealModifier
                    {
                        Parent = u,
                        Caster = hero,
                        Remaining = dur,
                        ViewerTeam = hero.Team,
                    });
                }
            }
        }

        bool ExecuteBatRecast(Unit hero, BatRecastModifier recast)
        {
            var target = GetUnit(recast.TargetUnitId);
            if (target == null || !target.IsAlive)
            {
                if (IsAuthority) hero.modifiers.Remove(recast);
                return false;
            }
            if (!AreHostile(hero, target) || target.IsComboProtected || !hero.IsAlive || hero.IsComboProtected || hero.IsAnchored) return false;
            hero.modifiers.Remove(recast);
            BreakInvisForItem(hero);
            NotifyItemUsed(hero);
            if (!hero.IsAlive) return true;
            var behind = target.Position - MasterCore.SafeForward(target) * ItemCatalog.BatBehindDistance;
            if (!MasterCore.TryTeleportHero(this, hero, behind)) return true;

            Face(hero, target.Position - hero.Position, instant: true);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.Bat, position: hero.Position);
            return true;
        }
        // ── Pig Brick / Point / Fate Pig (items/pig_brick.lua) ───────────────

        bool ExecutePigBrick(Unit hero, int slot, int targetUnitId, Vector2? originOverride = null)
        {
            var origin = originOverride ?? hero.Position;
            var target = GetUnit(targetUnitId);
            if (!CanHitEnemy(hero, target, isDirect: true) || HidesFromAiming(target, hero) || !IsVisibleTo(target, hero))
                return false;
            float range = ItemCatalog.CastRange(ItemId.PigBrick);
            if (Vector2.DistanceSquared(origin, SeenPosition(hero, target)) > range * range)
                return false;

            BreakInvisForItem(hero);
            var p = ProjectileParams.Tracking(target.Id, ItemCatalog.PigBrickRadius,
                BoostItemCombatLevel(hero, ItemCatalog.CombatLevelOf(ItemId.PigBrick)));
            LaunchTrackingProjectile(hero, null, target, ItemCatalog.PigBrickSpeed,
                ItemCatalog.PigBrickLifetime, p, origin: origin, sourceItem: ItemId.PigBrick);
            ConsumeItemCharge(hero, slot, ItemId.PigBrick, ItemCatalog.PigBrickCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.PigBrick, position: origin);
            return true;
        }

        void ExecutePigBrickPoint(Unit hero, int slot, Vector2 point, Vector2? originOverride = null, Vector2 defaultForward = default)
        {
            var origin = originOverride ?? hero.Position;
            var fallback = defaultForward.LengthSquared() > 1e-4f ? defaultForward : MasterCore.SafeForward(hero);
            var dir = TryDirection(origin, point, out var d, out _) ? d : fallback;
            float dist = ItemCatalog.PigBrickPointDistance;
            float speed = ItemCatalog.PigBrickSpeed;
            var p = ProjectileParams.Linear(ItemCatalog.PigBrickRadius,
                BoostItemCombatLevel(hero, ItemCatalog.CombatLevelOf(ItemId.PigBrickPoint)), destroyOnHit: true);
            LaunchProjectile(hero, null, dir, speed, dist, dist / Math.Max(1f, speed) + 0.1f, p, origin: origin, sourceItem: ItemId.PigBrickPoint);
            ConsumeItemCharge(hero, slot, ItemId.PigBrickPoint, ItemCatalog.PigBrickCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.PigBrickPoint, position: origin);
        }

        void ExecuteFatePig(Unit hero, int slot, Vector2 point, Vector2? originOverride = null, Vector2 defaultForward = default) =>
            LaunchFatePigItem(hero, slot, point, ItemId.FatePig, originOverride, defaultForward);

        void ExecuteMegaPigShroom(Unit hero, int slot, Vector2 point, Vector2? originOverride = null, Vector2 defaultForward = default) =>
            LaunchFatePigItem(hero, slot, point, ItemId.MegaPigShroom, originOverride, defaultForward);

        void LaunchFatePigItem(Unit hero, int slot, Vector2 point, ItemId itemId, Vector2? originOverride = null, Vector2 defaultForward = default)
        {
            var origin = originOverride ?? hero.Position;
            var fallback = defaultForward.LengthSquared() > 1e-4f ? defaultForward : MasterCore.SafeForward(hero);
            var dir = TryDirection(origin, point, out var d, out _) ? d : fallback;
            float speed = ItemCatalog.FatePigSpeed;
            float duration = ItemCatalog.FatePigChargeTime;
            var p = ProjectileParams.Linear(64f, BoostItemCombatLevel(hero, ItemCatalog.CombatLevelOf(itemId)), destroyOnHit: false);
            LaunchProjectile(hero, null, dir, speed, speed * duration * 2f, duration, p, origin: origin, sourceItem: itemId);
            ConsumeItemCharge(hero, slot, itemId, ItemCatalog.FatePigCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)itemId, position: origin);
        }

        float EstimateItemProjectileHitDamage(Unit source, Projectile p, Unit target)
        {
            if (p.SourceItem != ItemId.PigBrick && p.SourceItem != ItemId.PigBrickPoint) return 0f;
            var attacker = EffectiveProjectileAttacker(p, source);
            return EstimateHitDamage(attacker, target, ItemCatalog.PigBrickDamage, magical: true);
        }

        void OnItemProjectileHit(Unit source, Projectile p, Unit target)
        {
            if (p.SourceItem != ItemId.PigBrick && p.SourceItem != ItemId.PigBrickPoint) return;
            var attacker = EffectiveProjectileAttacker(p, source);
            EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.PigBrick, position: target.Position);
            bool direct = p.Params.DirectOnly;
            if (p.SourceItem == ItemId.PigBrick)
                Dispel(target, strong: false, buffs: true, debuffs: false);
            float dealt;
            using (BeginItemDamageScope(p.SourceItem))
                dealt = ApplyMagicalDamage(attacker, target, ItemCatalog.PigBrickDamage, isDirect: direct);
            if (!target.IsAlive || !target.IsTargetable || WasHitCountered(attacker, target, dealt)) return;
            using (BeginItemDamageScope(p.SourceItem))
            {
                ApplyModifier<StunModifier>(target, attacker, ItemCatalog.PigBrickStunDuration, isDirect: direct);
                ApplyKnockback(target, attacker, p.Direction, ItemCatalog.PigBrickKnockbackDistance, ItemCatalog.PigBrickKnockbackDuration, isDirect: direct);
            }
        }

        bool OnItemProjectileParried(Unit source, Projectile p, Unit parrier) => false;

        void OnItemProjectileFinish(Unit source, Projectile p, ProjectileEnd reason)
        {
            if (reason == ProjectileEnd.Manual) return;
            if (p.SourceItem == ItemId.PepsiCan || p.SourceItem == ItemId.ColaCan)
            {
                if (reason == ProjectileEnd.Hit)
                    OnPepsimanCanProjectileHit(source, p);
                return;
            }
            if (p.SourceItem == ItemId.DoomShroom)
            {
                var shroomSource = p.Variant == 1 ? ItemId.MegaBlinkShroom : ItemId.DoomShroom;
                DetonateDoomShroom(source, p, damageSourceOverride: shroomSource, emitEvent: true, chargeScale: 1f);
                return;
            }
            bool isMegaPig = p.SourceItem == ItemId.MegaPigShroom;
            if (p.SourceItem != ItemId.FatePig && !isMegaPig) return;
            float charge = p.Duration > 0f ? Math.Clamp(p.Elapsed / p.Duration, 0f, 1f) : 1f;
            float radius = ItemCatalog.FatePigMaxRadius * charge;
            if (radius <= 0f) return;

            var attacker = EffectiveProjectileAttacker(p, source);
            var damageItem = isMegaPig ? ItemId.MegaPigShroom : ItemId.FatePig;
            EmitEvent(attacker?.Id ?? 0, SimEventKind.ItemEffect, (int)damageItem, position: p.Position);

            float maxDmg = ItemCatalog.FatePigMaxDamage * charge;
            float maxStun = ItemCatalog.FatePigMaxStun * charge;
            float r2 = radius * radius;
            using (BeginItemDamageScope(damageItem))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsTargetable || u.IsProtected || u.IsComboProtected || IsDirectOnlyFrom(u, attacker)) continue;
                    var uPos = attacker != null && !p.Parried && AreHostile(attacker, u) ? SeenPosition(attacker, u) : u.Position;
                    float d2 = Vector2.DistanceSquared(uPos, p.Position);
                    if (d2 > r2) continue;
                    float falloff = Math.Max(0f, 1f - MathF.Sqrt(d2) / radius);
                    if (falloff <= 0f) continue;
                    ApplyMagicalDamage(attacker, u, maxDmg * falloff);
                    float stun = maxStun * falloff;
                    if (stun > 0f && u.IsAlive && u.IsTargetable)
                        ApplyModifier<StunModifier>(u, attacker, stun);
                }
            }

            // MegaPigShroom carries a growing Doom Shroom on its back that detonates together with the pig.
            if (isMegaPig)
                DetonateDoomShroom(source, p, damageSourceOverride: ItemId.MegaPigShroom, emitEvent: false, chargeScale: charge);
        }

        void TryTriggerDeathItems(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return;
            if (SharedCooldownRemaining(hero, ItemId.DoomShroom) > 0f) return;
            int slot = -1;
            for (int i = 0; i < ItemCatalog.MainSlotCount; i++)
            {
                var item = hero.inventory[i];
                if (item.Id == ItemId.DoomShroom && item.IsReady) { slot = i; break; }
            }
            if (slot < 0) return;

            ConsumeItemCharge(hero, slot, ItemId.DoomShroom, ItemCatalog.DoomShroomCooldown);

            var p = ProjectileParams.Marker;
            p.DieWithSource = false;
            LaunchProjectile(hero, null, Vector2.UnitX, speed: 0f, distance: 1f, duration: ItemCatalog.DoomShroomFuseDuration,
                p, slowImmune: true, origin: hero.Position, sourceItem: ItemId.DoomShroom);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.DoomShroom, position: hero.Position);
        }

        void DetonateDoomShroom(Unit source, Projectile p, ItemId damageSourceOverride = ItemId.DoomShroom, bool emitEvent = true, float chargeScale = 1f)
        {
            var attacker = EffectiveProjectileAttacker(p, source);
            if (emitEvent)
                EmitEvent(attacker?.Id ?? 0, SimEventKind.ItemEffect, (int)ItemId.DoomShroom, position: p.Position);

            float scale = Math.Clamp(chargeScale, 0f, 1f);
            if (scale <= 0f) return;
            float innerR = ItemCatalog.DoomShroomInnerRadius;
            float outerR = ItemCatalog.DoomShroomOuterRadius;
            float innerR2 = innerR * innerR;
            float outerR2 = outerR * outerR;
            var damageItem = damageSourceOverride != ItemId.None ? damageSourceOverride : ItemId.DoomShroom;
            using (BeginItemDamageScope(damageItem))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive || !u.IsTargetable || u.IsProtected || u.IsComboProtected || u.Kind == UnitKind.Ward) continue;
                    if (u == attacker) continue;
                    if (attacker != null && AreHostile(attacker, u) && IsDirectOnlyFrom(u, attacker)) continue;
                    float d2 = Vector2.DistanceSquared(u.Position, p.Position);
                    if (d2 > outerR2) continue;
                    bool inner = d2 <= innerR2;
                    float dmg = (inner ? ItemCatalog.DoomShroomInnerDamage : ItemCatalog.DoomShroomOuterDamage) * scale;
                    float stun = (inner ? ItemCatalog.DoomShroomInnerStun : ItemCatalog.DoomShroomOuterStun) * scale;
                    ApplyMagicalDamage(attacker, u, dmg);
                    if (stun > 0f && u.IsAlive && u.IsTargetable)
                        ApplyModifier<StunModifier>(u, attacker, stun);
                }
            }
        }

        // ── Guard Charm (items/guard_charm.lua) ──────────────────────────────

        void ExecuteGuardCharm(Unit hero, int slot)
        {
            int lvl = BoostItemDefenseLevel(hero, ItemCatalog.GuardCharmLevel);
            using (BeginItemDamageScope(ItemId.GuardCharm))
                ApplyDefense(hero, hero, lvl, ItemCatalog.GuardCharmDuration, 360f, ParryKind.None, persistent: true);
            StartItemCooldown(hero, slot, ItemId.GuardCharm, ItemCatalog.GuardCharmCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.GuardCharm);
        }

        // ── Kaleidoscope (WC3 jo_fbt I02Z / A0CM) ────────────────────────────

        void ExecuteKaleidoscope(Unit hero, int slot)
        {
            float duration = ItemCatalog.KaleidoscopeDuration;
            if (IsAuthority && duration > 0f)
            {
                hero.modifiers.RemoveAll(m => m is KaleidoscopeModifier);
                hero.modifiers.Add(new KaleidoscopeModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    MarkedPosition = hero.Position,
                    DamageAmpPercent = ItemCatalog.KaleidoscopeDamageAmpPercent,
                });
            }
            StartItemCooldown(hero, slot, ItemId.Kaleidoscope, ItemCatalog.KaleidoscopeCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.Kaleidoscope, position: hero.Position);
        }

        internal void FinishKaleidoscope(Unit hero, KaleidoscopeModifier mod)
        {
            if (!IsAuthority || hero == null || !hero.IsAlive) return;
            if (hero.IsComboProtected || hero.IsAnchored) return;

            for (int i = hero.modifiers.Count - 1; i >= 0; i--)
            {
                var m = hero.modifiers[i];
                if (m.Stuns && m.CanDispel(strong: true, buffs: false, debuffs: true))
                {
                    hero.modifiers.RemoveAt(i);
                    m.OnDispelled(this, hero);
                }
            }
            hero.Knockback = null;

            var fromPos = hero.Position;
            if (!MasterCore.TryTeleportHero(this, hero, mod.MarkedPosition)) return;
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.Kaleidoscope, secondaryId: 0, position: fromPos);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.Kaleidoscope, secondaryId: 1, position: hero.Position);
        }

        // ── Vanish Step (items/vanish_step.lua) ──────────────────────────────

        void ExecuteVanishStep(Unit hero, int slot, Vector2 point)
        {
            StartItemCooldown(hero, slot, ItemId.VanishStep, ItemCatalog.VanishStepCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.VanishStep);
            NotifyItemUsed(hero, ItemId.VanishStep);
            if (!hero.IsAlive) return;
            BeginVanishStep(hero, point);
        }

        void ExecuteMegaShadowGuard(Unit hero, int slot, Vector2 point)
        {
            int lvl = BoostItemDefenseLevel(hero, ItemCatalog.GuardCharmLevel);
            using (BeginItemDamageScope(ItemId.MegaShadowGuard))
                ApplyDefense(hero, hero, lvl, ItemCatalog.MegaShadowGuardDefenseDuration, 360f, ParryKind.None, persistent: true);
            StartItemCooldown(hero, slot, ItemId.MegaShadowGuard, ItemCatalog.MegaShadowGuardCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.MegaShadowGuard);
            NotifyItemUsed(hero, ItemId.MegaShadowGuard);
            if (!hero.IsAlive) return;
            BeginVanishStep(hero, point);
        }

        void BeginVanishStep(Unit hero, Vector2 point)
        {
            float delay = ItemCatalog.VanishStepHideDelay;
            float duration = ItemCatalog.VanishStepHideDuration;
            float range = ItemCatalog.VanishStepBlinkRange;

            if (hero.Casting != null) CancelCast(hero, startCooldown: true);
            if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);

            hero.modifiers.RemoveAll(m => m is VanishStepModifier);
            var mod = new VanishStepModifier
            {
                Parent = hero,
                Caster = hero,
                TargetPoint = point,
                BlinkRange = range,
                HideDelay = delay,
                HideDuration = duration,
                Remaining = delay > 0f ? delay : duration,
                Hidden = false,
            };
            hero.modifiers.Add(mod);
            if (delay <= 0f)
            {
                ActivateVanishHide(hero, mod);
            }
            else
            {
                hero.MoveTarget = null;
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                hero.ClearPendingItem();
                hero.ClearPendingCast();
            }
        }

        internal void ActivateVanishHide(Unit hero, VanishStepModifier vanish)
        {
            vanish.Hidden = true;
            vanish.Remaining = vanish.HideDuration;
            if (!hero.IsAlive) return;
            if (hero.Casting != null && !hero.Casting.IsCombo) CancelCast(hero, startCooldown: true);
            if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);
            hero.MoveTarget = null;
            hero.AttackWardId = -1;
            hero.AttackSwingRemaining = 0f;
            hero.ClearPendingItem();
            hero.ClearPendingCast();
            var offset = vanish.TargetPoint - hero.Position;
            float len = offset.Length();
            if (len > vanish.BlinkRange && len > 1e-4f)
                offset = offset / len * vanish.BlinkRange;
            var dest = ClampBlink(hero.Position, hero.Position + offset);
            if (!hero.IsAnchored)
            {
                DisplaceUnit(hero);
                hero.LastTeleportTick = Tick;
                hero.Position = dest;
            }
        }

        // ── Reaction Charms (items/reaction_charms.lua) ──────────────────────

        void ExecuteReactionCharmCast(Unit hero, int slot, ItemId charmId)
        {
            StartItemCooldown(hero, slot, charmId, ItemCatalog.ReactionCharmCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)charmId);
            if (IsAuthority)
            {
                // Commit cost first. A penalty for using the charm precedes its reaction window,
                // while incoming attacks in response to that use must still trigger the charm.
                hero.modifiers.RemoveAll(m => m is ReactionCharmModifier);
                for (int i = 0; i < units.Count; i++)
                    NotifyItemObservers(units[i], hero, charmId);
                if (!hero.IsAlive) return;
                hero.modifiers.Add(new ReactionCharmModifier
                {
                    Parent = hero,
                    Caster = hero,
                    CharmId = charmId,
                    DamageThreshold = ItemCatalog.ReactionCharmThreshold,
                    AccumulatedThreshold = ItemCatalog.ReactionCharmAccumulatedThreshold,
                    AccumulatedDamage = 0f,
                    TotalDuration = ItemCatalog.ReactionCharmDuration,
                    Remaining = ItemCatalog.ReactionCharmDuration,
                });
            }
            NotifyItemUsed(hero);
        }

        void OnReactionCharmDamage(Unit attacker, Unit target, float rawAmount)
        {
            var charm = ReactionCharmModifier.Of(target);
            if (charm == null || charm.Triggered || !(rawAmount > 0f)) return;
            bool singleHit = rawAmount > charm.DamageThreshold;
            bool accumulatedHit = !singleHit && charm.AccumulatedThreshold > 0f
                && charm.AccumulatedDamage + rawAmount >= charm.AccumulatedThreshold - 1e-4f;
            if (!singleHit && !accumulatedHit)
            {
                if (charm.AccumulatedThreshold > 0f)
                    charm.AccumulatedDamage = Math.Min(charm.AccumulatedThreshold, charm.AccumulatedDamage + rawAmount);
                return;
            }
            charm.AccumulatedDamage = 0f;
            charm.Triggered = true;
            charm.AttackerId = attacker?.Id ?? -1;
            charm.TriggerDelayRemaining = 0.03f;
        }

        internal void ExecuteReactionCharm(Unit parent, ReactionCharmModifier charm)
        {
            if (!IsAuthority || !parent.IsAlive) return;
            Dispel(parent, strong: false, buffs: false, debuffs: true);

            using (BeginItemDamageScope(charm.CharmId))
            switch (charm.CharmId)
            {
                case ItemId.TohsakaTokiomi:
                {
                    EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.TohsakaTokiomi, position: parent.Position);
                    float radius = ItemCatalog.TohsakaRadius;
                    float r2 = radius * radius;
                    float stun = ItemCatalog.TohsakaStunDuration;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var enemy = units[i];
                        bool canHit = AreHostile(parent, enemy)
                            ? CanHitEnemy(parent, enemy, isDirect: false)
                            : (enemy.Id == charm.AttackerId && SkillOpponent(enemy, parent)
                                && !enemy.IsProtected && !enemy.IsComboProtected && !IsHarmPrevented(parent, enemy)
                                && CanAffect(parent, enemy, isDirect: false));
                        if (!canHit) continue;
                        if (Vector2.DistanceSquared(SeenPosition(parent, enemy), parent.Position) <= r2)
                            ApplyModifier<StunModifier>(enemy, parent, stun);
                    }
                    if (parent.HasBlackMarketGuard)
                    {
                        Heal(parent, parent.MaxHealth * ItemCatalog.TohsakaGuardHealFraction);
                        parent.modifiers.RemoveAll(m => m is TohsakaGuardBuffModifier);
                        parent.modifiers.Add(new TohsakaGuardBuffModifier
                        {
                            Parent = parent,
                            Caster = parent,
                            Remaining = ItemCatalog.TohsakaGuardDuration,
                            BonusMagicResistance = ItemCatalog.TohsakaGuardMagicResist,
                        });
                    }
                    break;
                }
                case ItemId.Bat:
                {
                    var attacker = charm.AttackerId >= 0 ? GetUnit(charm.AttackerId) : null;
                    if (attacker == null || !attacker.IsAlive
                        || (!AreHostile(attacker, parent) && !SkillOpponent(attacker, parent))
                        || attacker.IsComboProtected || !IsVisibleTo(attacker, parent)) return;
                    var behind = attacker.Position - MasterCore.SafeForward(attacker) * ItemCatalog.BatBehindDistance;
                    if (!MasterCore.TryTeleportHero(this, parent, behind)) return;
                    Face(parent, attacker.Position - parent.Position, instant: true);
                    EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.Bat, position: parent.Position);
                    if (parent.HasBlackMarketGuard)
                    {
                        if (AreHostile(attacker, parent) || !attacker.IsProtected)
                            ApplyModifier<StunModifier>(attacker, parent, ItemCatalog.BatGuardMicroStunDuration);
                        attacker.modifiers.RemoveAll(m => m is BatMarkModifier bm && (IsFreeForAll ? bm.Caster == parent : bm.ViewerTeam == parent.Team));
                        attacker.modifiers.Add(new BatMarkModifier
                        {
                            Parent = attacker,
                            Caster = parent,
                            Remaining = ItemCatalog.BatGuardVisionDuration,
                            ViewerTeam = parent.Team,
                        });
                        parent.modifiers.RemoveAll(m => m is BatRecastModifier);
                        parent.modifiers.Add(new BatRecastModifier
                        {
                            Parent = parent,
                            Caster = parent,
                            Remaining = ItemCatalog.BatGuardVisionDuration,
                            LockoutRemaining = ItemCatalog.BatGuardRecastLockout,
                            TargetUnitId = attacker.Id,
                        });
                    }
                    break;
                }
                case ItemId.Kawarimi:
                {
                    if (!parent.IsAnchored)
                    {
                        var oldPos = parent.Position;
                        uint seed = (uint)(Tick * 2654435761u ^ (uint)(parent.Id * 40503) ^ 0x9E3779B9u);
                        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                        float baseAngle = (seed & 0xFFFFu) / 65536f * (2f * MathF.PI);
                        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                        float frac = (seed & 0xFFFFu) / 65536f;
                        float minR = ItemCatalog.KawarimiMinRadius;
                        float maxR = ItemCatalog.KawarimiMaxRadius;
                        float dist = minR + (maxR - minR) * frac;

                        Vector2 bestDest = oldPos + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * dist;
                        float bestSq = -1f;
                        float goodSq = (minR * 0.75f) * (minR * 0.75f);
                        for (int attempt = 0; attempt < 8; attempt++)
                        {
                            float angle = baseAngle + attempt * (MathF.PI * 0.25f);
                            var candidate = oldPos + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
                            var resolved = FindClearSpace(parent, ClampBlink(oldPos, candidate));
                            float dSq = Vector2.DistanceSquared(oldPos, resolved);
                            if (dSq > bestSq)
                            {
                                bestSq = dSq;
                                bestDest = resolved;
                            }
                            if (dSq >= goodSq) break;
                        }

                        if (MasterCore.TryTeleportHero(this, parent, bestDest))
                            EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.Kawarimi, position: oldPos);
                    }
                    if (parent.HasBlackMarketGuard)
                    {
                        parent.modifiers.RemoveAll(m => m is KawarimiStealthModifier);
                        parent.modifiers.Add(new KawarimiStealthModifier
                        {
                            Parent = parent,
                            Caster = parent,
                            Remaining = ItemCatalog.KawarimiGuardDuration,
                            BonusMoveSpeedPercent = ItemCatalog.KawarimiGuardMoveSpeedPercent,
                            BonusVisionPercent = ItemCatalog.KawarimiGuardVisionPercent,
                        });
                    }
                    else if (ItemCatalog.KawarimiBaseInvisDuration > 0f)
                    {
                        ApplyModifier<InvisibleModifier>(parent, parent, ItemCatalog.KawarimiBaseInvisDuration, isDirect: true);
                    }
                    break;
                }
            }
        }

        // ── Dante's Clock (items/dante_clock.lua) ────────────────────────────

        void ExecuteDanteClock(Unit hero, int slot)
        {
            float duration = ItemCatalog.DanteClockDuration;
            if (IsAuthority)
            {
                hero.modifiers.RemoveAll(m => m is DanteClockModifier);
                hero.RoundRevivePending = true;
                var rewindRes = FindRewindableResource(hero);
                hero.modifiers.Add(new DanteClockModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    SavedHealth = hero.Health,
                    SavedZenitsuCharge = rewindRes != null ? rewindRes.CaptureClockResource(this, hero) : -1f,
                });
            }
            if (hero.inventory[slot].Projected)
                ConsumeItemCharge(hero, slot, ItemId.DanteClock, ItemCatalog.DanteClockCooldown);
            else
                StartItemCooldown(hero, slot, ItemId.DanteClock, ItemCatalog.DanteClockCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.DanteClock);
        }

        static IRewindableResourceAbility FindRewindableResource(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IRewindableResourceAbility r) return r;
            return null;
        }

        internal void FinishDanteClock(Unit hero, DanteClockModifier dante)
        {
            hero.SyncRoundRevivePending();
            if (!IsAuthority) return;
            bool wasDead = !hero.IsAlive;
            hero.Health = Math.Clamp(dante.SavedHealth, 1f, hero.MaxHealth);
            SyncSharedCompanionHealth(hero);
            if (wasDead)
            {
                var pos = hero.Position;
                pos = ResolveNearestInCurrentZone(pos, pos);
                hero.SnapPosition(FindClearSpace(hero, pos), Tick);
                hero.Casting = null;
                hero.Dash = null;
                hero.Knockback = null;
                hero.MoveTarget = null;
                hero.LockRemaining = 0f;
                hero.ClearBufferedOrders();
                hero.ClearPendingItem();
                hero.ClearPendingCast();
                SyncTimeScales();
            }
            if (dante.SavedZenitsuCharge >= 0f)
                FindRewindableResource(hero)?.RestoreClockResource(this, hero, dante.SavedZenitsuCharge);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.DanteClock, position: hero.Position);
        }

        // ── Blink Dagger (Black Market purple tier) & Mega Blink-Shroom ──────

        bool ExecuteBlinkDagger(Unit hero, int slot, Vector2 point) =>
            ExecuteBlinkItem(hero, slot, point, ItemId.BlinkDagger, spawnDoomShroomAtOrigin: false);

        bool ExecuteMegaBlinkShroom(Unit hero, int slot, Vector2 point) =>
            ExecuteBlinkItem(hero, slot, point, ItemId.MegaBlinkShroom, spawnDoomShroomAtOrigin: true);

        bool ExecuteBlinkItem(Unit hero, int slot, Vector2 point, ItemId itemId, bool spawnDoomShroomAtOrigin)
        {
            if (!hero.IsAlive || hero.IsComboProtected || hero.IsAnchored || hero.IsTeleportLocked) return false;
            var oldPos = hero.Position;
            var dest = MasterCore.ClampTeleportLocation(hero, point, ItemCatalog.BlinkDaggerRange);
            ConsumeItemCharge(hero, slot, itemId, ItemCatalog.BlinkDaggerCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)itemId, position: oldPos);
            NotifyItemUsed(hero, itemId);
            if (spawnDoomShroomAtOrigin)
            {
                var marker = ProjectileParams.Marker;
                marker.DieWithSource = false;
                var shroom = LaunchProjectile(hero, null, Vector2.UnitX, speed: 0f, distance: 1f, duration: ItemCatalog.DoomShroomFuseDuration,
                    marker, slowImmune: true, origin: oldPos, sourceItem: ItemId.DoomShroom);
                if (shroom != null) shroom.Variant = 1;
            }
            if (!hero.IsAlive || !MasterCore.TryTeleportHero(this, hero, dest)) return true;
            if (TryDirection(oldPos, dest, out var dir, out _))
                Face(hero, dir, instant: true);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            hero.modifiers.Add(new InvisibleModifier
            {
                Parent = hero,
                Caster = hero,
                Remaining = ItemCatalog.BlinkDaggerInvisDuration,
                SourceKind = ModifierSourceKind.Item,
                SourceIndex = (short)itemId,
            });
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.BlinkDagger, position: oldPos);
            return true;
        }

        // ── Kiritsugu Black Market Auction (black_market.lua) ────────────────

        bool IsUpgradedKiritsuguOwner(Unit hero) =>
            hero != null && hero.Kind == UnitKind.Hero
            && GetMaster(hero) is Unit m && m.Loadout == Loadouts.Kiritsugu && m.MasterUpgraded && !MasterCore.IsPermanentlyDead(m);

        /// <summary>True when <paramref name="hero"/>'s Master is Kiritsugu (grants access to the Duel Selection Direct Black Market).</summary>
        public bool HasKiritsuguMaster(Unit hero) =>
            hero != null && hero.Kind == UnitKind.Hero
            && GetMaster(hero) is Unit m && m.Loadout == Loadouts.Kiritsugu && !MasterCore.IsPermanentlyDead(m);

        /// <summary>
        /// True when the Duel Direct Black Market is open for <paramref name="hero"/>:
        /// strictly during <see cref="DuelPhase.Selection"/> (closed on Intro/Fighting) and only for heroes with Master Kiritsugu.
        /// </summary>
        public bool IsDuelDirectBlackMarketOpen(Unit hero) =>
            Rounds.Enabled && Rounds.Active && !Rounds.MatchEnded && Rounds.Duel.IsSelection && !Rounds.Duel.IsTriad
            && hero != null && hero.Kind == UnitKind.Hero && hero.IsAlive
            && HasKiritsuguMaster(hero);

        public bool BuyDuelBlackMarketItem(Unit hero, ItemId item)
        {
            if (!IsAuthority || !IsDuelDirectBlackMarketOpen(hero)) return false;
            if (!BlackMarketState.TryGetDuelDirectTier(item, out _)) return false;
            int price = BlackMarketState.DuelDirectPrice(item);
            if (price <= 0 || hero.Gold < price) return false;
            if (!CanReceiveItem(hero, item, projected: false, allowStash: true)) return false;
            if (!GiveBlackMarketLot(hero, item)) return false;
            hero.Gold -= price;
            return true;
        }

        public void StartBlackMarketAuction()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            ResolveBlackMarketAuction();
            Rounds.BlackMarket.RollNewAuction();
        }

        void StepBlackMarket(float globalDt)
        {
            if (Rounds.Duel.IsActive) return;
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
            if (lot.Item == ItemId.BlackMarketGuard ? hero.HasBlackMarketGuard : !CanReceiveItem(hero, lot.Item, projected: false))
                return false;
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
    }
}
