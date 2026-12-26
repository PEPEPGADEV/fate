using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Formats and broadcasts Dota/MOBA-style Alt+LMB status announcements (abilities, combos,
    /// Master skills/seals, items, shop gold, buffs, vitals, top-bar missing calls, round clock,
    /// and talents) to team chat while strictly respecting Fog of War and enemy-info privacy.
    /// </summary>
    internal static class HudChatAnnouncer
    {
        public static bool IsAltClick(PointerDownEvent e) => e != null && e.button == 0 && e.altKey;

        static bool Send(GameNet net, string message)
        {
            if (net == null || string.IsNullOrWhiteSpace(message)) return false;
            return net.SendChatMessage(message, ChatChannel.Team, ChatMessageKind.StatusPing);
        }

        static string FormatSec(float seconds) => $"{HudFormat.CooldownTimer(Mathf.Max(0.1f, seconds))} с";

        static string UnitDisplayName(Unit unit, bool isOwnerViewer)
        {
            if (unit == null) return "Герой";
            var hv = HeroVisual.For(unit, isOwnerViewer);
            if (!string.IsNullOrEmpty(hv?.ShortName) && hv.ShortName != "ГЕРОЙ")
                return hv.ShortName;
            if (!string.IsNullOrEmpty(hv?.Name) && hv.Name != "ГЕРОЙ")
                return hv.Name;
            return unit.Kind == UnitKind.Master ? "Мастер" : "Герой";
        }

        static string SubjectPrefix(Simulation world, Unit ownHero, Unit targetUnit, bool isEnemy)
        {
            if (targetUnit == null) return "";
            bool isOwn = ownHero != null && targetUnit.Id == ownHero.Id;
            if (isOwn) return "";

            if (targetUnit.Kind == UnitKind.Master)
            {
                var ownerHero = world?.GetHero(targetUnit);
                if (ownHero != null && ownerHero != null && ownerHero.Id == ownHero.Id)
                    return "Мастер · ";
                string mName = UnitDisplayName(targetUnit, isOwnerViewer: false);
                return isEnemy ? $"Враг (Мастер {mName}) · " : $"Союзник (Мастер {mName}) · ";
            }

            string hName = UnitDisplayName(targetUnit, isOwnerViewer: false);
            return isEnemy ? $"Враг {hName} · " : $"Союзник {hName} · ";
        }

        public static string FormatAbilityStatus(
            Simulation world,
            Unit ownHero,
            Unit targetUnit,
            int abilityIndex,
            string keyLabel,
            bool isEnemyInspect,
            bool fogged,
            bool hideCooldowns,
            bool hideEnemyDetails,
            bool canPreview)
        {
            if (world == null || targetUnit == null || abilityIndex < 0 || abilityIndex >= targetUnit.Abilities.Count)
                return null;

            bool isOwnerViewer = ownHero != null && targetUnit.Id == ownHero.Id;
            var baseAbility = targetUnit.Abilities[abilityIndex];
            Ability ability;
            AbilityVisual look;
            if (fogged)
            {
                ability = baseAbility;
                look = AbilityVisual.For(baseAbility, boosted: false);
            }
            else
            {
                look = AbilityVisual.ForSlot(world, targetUnit, abilityIndex, out ability, isOwnerViewer);
            }

            string title = !string.IsNullOrEmpty(look?.Title) ? look.Title : "Способность";
            bool enemyRestricted = isEnemyInspect && !canPreview;
            if (enemyRestricted && (fogged || hideCooldowns))
            {
                string enemyName = UnitDisplayName(targetUnit, isOwnerViewer: false);
                return targetUnit.Kind == UnitKind.Master
                    ? $"Осторожно: у вражеского Мастера ({enemyName}) есть «{title}»"
                    : $"Осторожно: у врага {enemyName} есть «{title}»";
            }

            bool passive = ability.IsPassiveFor(fogged ? null : targetUnit);
            string keySuffix = !passive && !string.IsNullOrEmpty(keyLabel) && keyLabel != "—" ? $" [{keyLabel}]" : "";
            string prefix = SubjectPrefix(world, ownHero, targetUnit, isEnemyInspect);

            bool cooldownsSpoofed = !hideCooldowns && Perception.Find(ownHero, PerceptionEffect.Cooldowns) != null;
            float sealedRem = hideEnemyDetails ? 0f : targetUnit.GetAbilityDisabledRemaining(abilityIndex, ability);
            bool lockedByRelic = !fogged && ability.IsLocked(world, targetUnit);
            bool mansionMasterLocked = !fogged && !passive && targetUnit.Kind == UnitKind.Master && world.Rounds.TohnoMansionEvent.Active;
            bool duelLocked = !fogged && !passive && (targetUnit.Kind == UnitKind.Master
                ? world.IsMasterAbilityLockedInDuel(targetUnit, ability)
                : world.IsAbilityBlockedInDuel(targetUnit, ability));
            bool exhausted = !hideCooldowns && !lockedByRelic && ability.IsExhausted(world, targetUnit);
            bool casting = !fogged && targetUnit.Casting == ability;
            bool toggled = !fogged && ability.IsToggleOn(targetUnit);
            bool silenced = !fogged && !passive && targetUnit.IsSilenced;

            float remaining = 0f, cdTotal = 0f;
            if (!hideCooldowns)
            {
                ability.GetDisplayedCooldown(world, targetUnit, out remaining, out cdTotal);
                if (cooldownsSpoofed)
                    remaining = HudPerception.Cooldown(world, ownHero, targetUnit, ability, cdTotal > 0f ? cdTotal : ability.EffectiveCooldown(targetUnit));
            }

            var (chargeRem, chargeTotal) = (hideCooldowns || cooldownsSpoofed) ? (0f, 0f) : ability.ChargeCooldown;
            if (chargeTotal > 0f)
                chargeRem = HudPerception.Cooldown(world, ownHero, targetUnit, ability, chargeTotal, chargeRem);

            var (curCount, maxCount) = (hideEnemyDetails || cooldownsSpoofed) ? (0, 0) : ability.SlotCounter(targetUnit);
            bool canUse = !lockedByRelic && !mansionMasterLocked && !duelLocked && !exhausted
                && (passive || casting || hideEnemyDetails || cooldownsSpoofed || ability.CanUseInCurrentState(world, targetUnit));

            if (!cooldownsSpoofed && remaining <= 0.05f && !canUse && !exhausted && chargeRem > 0.05f && chargeTotal > 0f)
                remaining = chargeRem;

            float activeRem = 0f;
            float activeWin = hideEnemyDetails ? -1f : ability.ActiveWindowFraction(world, targetUnit, out activeRem);
            bool comboProtectedActive = ability.IsCombo && !fogged && targetUnit.IsComboProtected
                && (targetUnit.ComboProtectedSourceAbility == null || targetUnit.ComboProtectedSourceAbility.IsCombo);

            int sealCost = !fogged && ability is MasterAbilityBase mbCost
                ? mbCost.EffectiveManaCost(world, targetUnit)
                : 0;
            int sealDeficit = sealCost > 0 && !world.Wtf && targetUnit.MasterMana < sealCost
                ? sealCost - targetUnit.MasterMana
                : 0;

            string state;
            if (sealedRem > 0.05f)
            {
                state = $"запечатано ({FormatSec(sealedRem)})";
            }
            else if (lockedByRelic)
            {
                state = "недоступно (нужна реликвия)";
            }
            else if (mansionMasterLocked)
            {
                state = "заблокировано в Поместье Тоно";
            }
            else if (duelLocked)
            {
                state = "заблокировано в дуэли";
            }
            else if (exhausted)
            {
                state = "использовано в этом раунде";
            }
            else if (casting)
            {
                state = "применяется";
            }
            else if (activeWin >= 0f || comboProtectedActive)
            {
                state = activeRem > 0.05f ? $"активно ({FormatSec(activeRem)})" : "активно";
            }
            else if (toggled && !(ability is IRightClickToggleAbility))
            {
                state = "включено";
            }
            else if (remaining > 0.05f)
            {
                state = $"перезарядка: {FormatSec(remaining)}";
                if (maxCount > 0) state += $" (заряды: {curCount}/{maxCount})";
                if (sealDeficit > 0) state += $", не хватает печатей: {sealDeficit}";
            }
            else if (sealDeficit > 0)
            {
                state = $"не хватает печатей (нужно ещё {sealDeficit}: {targetUnit.MasterMana}/{sealCost})";
            }
            else if (passive)
            {
                if (ability is MasterProvisionPassive prov && targetUnit.MasterUpgraded && prov.DisableZelretchComboRefresh)
                    state = "пассивно (обновление комбо отключено)";
                else if (maxCount > 0)
                    state = $"пассивно ({curCount}/{maxCount})";
                else
                    state = "пассивно";
            }
            else if (silenced)
            {
                state = "готово, но действует безмолвие";
            }
            else if (!canUse)
            {
                state = ability.IsCombo ? "условия комбо не выполнены" : "недоступно сейчас";
            }
            else if (maxCount > 0)
            {
                state = curCount < maxCount && chargeRem > 0.05f
                    ? $"готово (заряды: {curCount}/{maxCount}, +1 через {FormatSec(chargeRem)})"
                    : $"готово (заряды: {curCount}/{maxCount})";
            }
            else if (maxCount < 0)
            {
                state = "готово (∞)";
            }
            else
            {
                state = "готово";
            }

            // Append dual/alt cooldown status when visible (e.g., separate Alt+E shield cooldown).
            if (!hideEnemyDetails && !fogged)
            {
                var alt = ability.AltSlotAbility(world, targetUnit) ?? baseAbility.AltSlotAbility(world, targetUnit);
                if (alt != null && (ability.ShowsDualCooldownSlot(world, targetUnit) || baseAbility.ShowsDualCooldownSlot(world, targetUnit)))
                {
                    float altTotal = alt.EffectiveCooldown(targetUnit);
                    float altRem = hideCooldowns ? 0f : HudPerception.Cooldown(world, ownHero, targetUnit, alt, altTotal);
                    var altVis = AbilityVisual.For(alt, targetUnit, isOwnerViewer);
                    string altTitle = !string.IsNullOrEmpty(altVis?.Title) ? altVis.Title : "Альт.";
                    string altState = altRem > 0.05f ? $"перезарядка: {FormatSec(altRem)}" : "готово";
                    state += $" · {altTitle}: {altState}";
                }
            }

            return $"{prefix}«{title}»{keySuffix} — {state}";
        }

        public static bool AnnounceAbility(
            GameNet net,
            Simulation world,
            Unit ownHero,
            Unit targetUnit,
            int abilityIndex,
            string keyLabel,
            bool isEnemyInspect,
            bool fogged,
            bool hideCooldowns,
            bool hideEnemyDetails,
            bool canPreview) =>
            Send(net, FormatAbilityStatus(world, ownHero, targetUnit, abilityIndex, keyLabel, isEnemyInspect, fogged, hideCooldowns, hideEnemyDetails, canPreview));

        public static string FormatItemStatus(
            Unit ownHero,
            Unit itemHero,
            in ItemSlot item,
            int slotIndex,
            bool isEnemyInspect,
            bool restrictEnemyItems,
            bool canPreview)
        {
            if (itemHero == null || item.IsEmpty) return null;
            string title = ItemVisual.TitleOf(item.Id);
            bool isStash = slotIndex >= ItemCatalog.MainSlotCount;
            bool enemyRestricted = isEnemyInspect && !canPreview;

            if (enemyRestricted && restrictEnemyItems)
            {
                string enemyName = UnitDisplayName(itemHero, isOwnerViewer: false);
                return item.Charges > 1
                    ? $"Осторожно: у врага {enemyName} есть «{title}» ({item.Charges} зар.)"
                    : $"Осторожно: у врага {enemyName} есть «{title}»";
            }

            string prefix = ownHero != null && itemHero.Id == ownHero.Id
                ? ""
                : isEnemyInspect
                    ? $"Враг {UnitDisplayName(itemHero, isOwnerViewer: false)} · "
                    : $"Союзник {UnitDisplayName(itemHero, isOwnerViewer: false)} · ";
            string stashTag = isStash ? " (в тайнике)" : "";
            string chargesTag = item.Charges > 1 || (item.Charges > 0 && ItemCatalog.IsStackable(item.Id))
                ? $" ({item.Charges} зар.)"
                : "";

            float remaining = ItemVisual.DisplayedCooldown(itemHero, item, out var batRecast);
            string state;
            if (batRecast != null && batRecast.CanRecastNow)
                state = "доступен повторный рывок";
            else if (remaining > 0.05f)
                state = $"перезарядка: {FormatSec(remaining)}";
            else if (!ItemCatalog.IsActive(item.Id))
                state = "в наличии";
            else
                state = "готов";

            return $"{prefix}«{title}»{chargesTag}{stashTag} — {state}";
        }

        public static bool AnnounceItem(
            GameNet net,
            Unit ownHero,
            Unit itemHero,
            in ItemSlot item,
            int slotIndex,
            bool isEnemyInspect,
            bool restrictEnemyItems,
            bool canPreview) =>
            Send(net, FormatItemStatus(ownHero, itemHero, item, slotIndex, isEnemyInspect, restrictEnemyItems, canPreview));

        public static string FormatShopItemStatus(Simulation world, Unit hero, ItemId itemId)
        {
            if (world == null || hero == null || itemId == ItemId.None) return null;
            string title = ItemVisual.TitleOf(itemId);
            int cost = ItemCatalog.IsBaseShopItem(itemId)
                ? world.GetBaseShopItemCost(hero, itemId)
                : ItemCatalog.Cost(itemId);
            int gold = hero.Gold;

            string stockSuffix = "";
            if (ItemCatalog.HasShopStock(itemId))
            {
                int stock = world.GetShopItemStock(hero.Team, itemId, out int maxStock, out float restockRem);
                if (stock <= 0 && stock < maxStock)
                    stockSuffix = $" (нет в наличии, +1 через {FormatSec(restockRem)})";
            }

            if (gold >= cost)
                return $"Хватает золота на «{title}» ({HudFormat.Gold(cost)} зол.){stockSuffix}";
            int need = cost - gold;
            return $"Не хватает {HudFormat.Gold(need)} зол. на «{title}» ({HudFormat.Gold(gold)} / {HudFormat.Gold(cost)}){stockSuffix}";
        }

        public static bool AnnounceShopItem(GameNet net, Simulation world, Unit hero, ItemId itemId) =>
            Send(net, FormatShopItemStatus(world, hero, itemId));

        public static bool AnnounceMasterService(GameNet net, Simulation world, Unit hero, bool isRefresh)
        {
            if (world == null || hero == null) return false;
            int cost = isRefresh ? world.GetMasterRefreshSealsCost(hero) : world.GetMasterSealShopCost(hero);
            string title = isRefresh ? "Сброс перезарядки печатей" : "+1 Командная Печать";
            string msg = hero.Gold >= cost
                ? $"Хватает золота на «{title}» ({HudFormat.Gold(cost)} зол.)"
                : $"Не хватает {HudFormat.Gold(cost - hero.Gold)} зол. на «{title}» ({HudFormat.Gold(hero.Gold)} / {HudFormat.Gold(cost)})";
            return Send(net, msg);
        }

        public static bool AnnounceRelicOffer(GameNet net, Simulation world, Unit hero)
        {
            if (world == null || hero == null) return false;
            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            if (relicId == ItemId.None) return false;
            string title = ItemVisual.TitleOf(relicId);
            if (hero.HasItem(relicId))
                return Send(net, $"Реликвия «{title}» уже получена");
            int cost = world.GetHeroRelicCost(hero);
            string msg = hero.Gold >= cost
                ? $"Хватает золота на реликвию «{title}» ({HudFormat.Gold(cost)} зол.)"
                : $"Не хватает {HudFormat.Gold(cost - hero.Gold)} зол. на реликвию «{title}» ({HudFormat.Gold(hero.Gold)} / {HudFormat.Gold(cost)})";
            return Send(net, msg);
        }

        public static bool AnnounceGrailBoon(GameNet net, Unit hero, int boon)
        {
            if (hero == null || boon < 1 || boon > RoundState.GrailBoonCount) return false;
            string title = ItemVisual.GrailBoonTitle(boon);
            var master = net?.Client?.World?.GetMaster(hero);
            if (master != null && MasterCore.DevoursOwnGrailShards(master.Loadout))
            {
                int dev = MasterCoreAbility.Of(master)?.DevouredGrailShards ?? 0;
                string darkMsg = boon == RoundState.BoonMasterUpgrade && master.MasterUpgraded
                    ? $"Дар Грааля «{title}» — Тёмная Сакура улучшена по умолчанию"
                    : $"Тёмная Сакура поглощает осколки Грааля (+1 макс. печать и усиление R за каждый; поглощено: {dev})";
                return Send(net, darkMsg);
            }
            string msg = hero.HasGrailBoon(boon)
                ? $"Дар Грааля «{title}» — уже взят"
                : hero.GrailShards > 0
                    ? $"Дар Грааля «{title}» — доступен (осколков: {hero.GrailShards})"
                    : $"Дар Грааля «{title}» — нужен осколок Святого Грааля";
            return Send(net, msg);
        }

        public static bool AnnounceGold(GameNet net, Unit ownHero, Unit targetHero, bool isEnemyInspect, bool canPreview)
        {
            if (targetHero == null || (isEnemyInspect && !canPreview)) return false;
            bool isOwn = ownHero != null && targetHero.Id == ownHero.Id;
            string msg = isOwn
                ? $"Золото: {HudFormat.Gold(targetHero.Gold)}"
                : $"Золото союзника {UnitDisplayName(targetHero, isOwnerViewer: false)}: {HudFormat.Gold(targetHero.Gold)}";
            return Send(net, msg);
        }

        public static string FormatHealthStatus(
            Simulation world,
            Unit ownHero,
            Unit targetUnit,
            bool isEnemyInspect,
            bool fogged,
            bool canPreview)
        {
            if (world == null || targetUnit == null) return null;
            if (fogged) return null;
            bool enemyRestricted = isEnemyInspect && !canPreview;
            if (enemyRestricted && targetUnit.HidesHealthFromEnemies)
                return $"Здоровье врага {UnitDisplayName(targetUnit, isOwnerViewer: false)} скрыто";

            bool isMaster = targetUnit.Kind == UnitKind.Master;
            bool dead = !targetUnit.IsAlive || (isMaster && targetUnit.MasterState == MasterState.Downed);
            string prefix = SubjectPrefix(world, ownHero, targetUnit, isEnemyInspect);
            if (dead)
            {
                if (ownHero != null && targetUnit.Id == ownHero.Id) return "Я мёртв";
                return isMaster ? $"{prefix}выведен из строя" : $"{prefix}мёртв";
            }

            var pool = world.HealthPoolUnit(targetUnit);
            float maxF = pool != null ? pool.MaxHealth : 0f;
            if (maxF <= 0f) return null;
            bool healthFake = Perception.Find(ownHero, PerceptionEffect.Health) != null;
            int hp = Mathf.Clamp(Mathf.CeilToInt(HudPerception.Health(world, ownHero, targetUnit, maxF)), 0, Mathf.Max(1, Mathf.CeilToInt(maxF)));
            int max = Mathf.Max(1, Mathf.CeilToInt(maxF));
            int pct = Mathf.Clamp(Mathf.RoundToInt(hp * 100f / max), 0, 100);
            int barrier = healthFake ? 0 : Mathf.CeilToInt(pool.Barrier);
            string barrierPart = barrier > 0 ? $" (+{barrier} барьер)" : "";
            return $"{prefix}Здоровье: {hp}/{max} ({pct}%){barrierPart}";
        }

        public static bool AnnounceHealth(
            GameNet net, Simulation world, Unit ownHero, Unit targetUnit, bool isEnemyInspect, bool fogged, bool canPreview) =>
            Send(net, FormatHealthStatus(world, ownHero, targetUnit, isEnemyInspect, fogged, canPreview));

        public static string FormatResourceStatus(
            Simulation world,
            Unit ownHero,
            Unit targetUnit,
            bool secondary,
            bool isEnemyInspect,
            bool fogged,
            bool canPreview)
        {
            if (world == null || targetUnit == null || fogged) return null;
            bool isOwnerViewer = ownHero != null && targetUnit.Id == ownHero.Id;
            bool hideEnemySeals = isEnemyInspect && !canPreview;
            ResourceBarState res;
            bool ok = secondary
                ? world.TryGetSecondaryResourceBar(targetUnit, out res, isOwnerViewer)
                : world.TryGetResourceBar(targetUnit, out res, isOwnerViewer);
            if (!ok || res.Max <= 0f) return null;
            if (hideEnemySeals && res.Style == ResourceBarStyle.Seals) return null;

            string prefix = SubjectPrefix(world, ownHero, targetUnit, isEnemyInspect);
            string name = ResourceStyleTitle(res.Style);
            int cur = res.Style == ResourceBarStyle.Barrier
                ? Mathf.CeilToInt(res.Value)
                : res.Style == ResourceBarStyle.Ink
                    ? Mathf.FloorToInt(res.Value)
                    : Mathf.RoundToInt(res.Value);
            int max = Mathf.RoundToInt(res.Max);
            string extra = "";
            if (res.Style == ResourceBarStyle.PortalCharges && cur < max && res.CooldownRemaining > 0.05f)
                extra = $" (+1 через {FormatSec(res.CooldownRemaining)})";
            else if (res.Style == ResourceBarStyle.Barrier && res.Threshold1 > 0f)
                extra = " (сломан)";
            return $"{prefix}{name}: {cur}/{max}{extra}";
        }

        public static bool AnnounceResource(
            GameNet net, Simulation world, Unit ownHero, Unit targetUnit, bool secondary,
            bool isEnemyInspect, bool fogged, bool canPreview) =>
            Send(net, FormatResourceStatus(world, ownHero, targetUnit, secondary, isEnemyInspect, fogged, canPreview));

        static string ResourceStyleTitle(ResourceBarStyle style) => style switch
        {
            ResourceBarStyle.Seals => "Командные Печати",
            ResourceBarStyle.Shin => "Shin",
            ResourceBarStyle.ShinActive => "Shin (активно)",
            ResourceBarStyle.Harmony => "Гармония",
            ResourceBarStyle.Destruction => "Разрушение",
            ResourceBarStyle.FightingSpirit => "Боевой дух",
            ResourceBarStyle.Vengeance => "Месть",
            ResourceBarStyle.Barrier => "Барьер",
            ResourceBarStyle.Ink => "Чернила",
            ResourceBarStyle.PortalCharges => "Вход в портал",
            ResourceBarStyle.Tohno => "Тоно",
            ResourceBarStyle.Nanaya => "Импульс Нанаи",
            ResourceBarStyle.Eye => "Мистические глаза",
            ResourceBarStyle.Bloodlust => "Жажда крови",
            ResourceBarStyle.Overcharge => "Перезаряд",
            ResourceBarStyle.ComboFlight => "Комбо",
            _ => "Ресурс",
        };

        public static bool AnnounceMaster(
            GameNet net, Simulation world, Unit ownHero, Unit masterUnit, bool isEnemyInspect, bool fogged, bool canPreview)
        {
            if (world == null || masterUnit == null || fogged) return false;
            if (masterUnit.Kind != UnitKind.Master)
                return AnnounceHealth(net, world, ownHero, masterUnit, isEnemyInspect, fogged, canPreview);

            string mName = UnitDisplayName(masterUnit, isOwnerViewer: false);
            bool enemyRestricted = isEnemyInspect && !canPreview;
            if (masterUnit.MasterState == MasterState.Downed || !masterUnit.IsAlive)
            {
                string who = enemyRestricted ? $"Вражеский Мастер ({mName})" : $"Мастер ({mName})";
                return Send(net, $"{who} — выведен из строя");
            }
            if (enemyRestricted)
                return Send(net, $"Вражеский Мастер ({mName}) активен");

            var ownerHero = world.GetHero(masterUnit);
            bool isOwn = ownHero != null && ownerHero != null && ownerHero.Id == ownHero.Id;
            string prefix = isOwn ? $"Мастер ({mName})" : $"Союзный Мастер ({mName})";
            return Send(net, $"{prefix}: печати {masterUnit.MasterMana}/{masterUnit.MasterMaxMana}");
        }

        public static bool AnnounceBuff(
            GameNet net, Simulation world, Unit ownHero, Unit targetUnit, in HudBuffInfo info, bool isEnemyInspect, bool fogged)
        {
            if (world == null || targetUnit == null || fogged || string.IsNullOrEmpty(info.Title)) return false;
            string who = ownHero != null && targetUnit.Id == ownHero.Id
                ? "На мне"
                : isEnemyInspect
                    ? $"На враге {UnitDisplayName(targetUnit, isOwnerViewer: false)}"
                    : $"На союзнике {UnitDisplayName(targetUnit, isOwnerViewer: false)}";
            string stacks = !string.IsNullOrEmpty(info.Badge) ? $" ({info.Badge})" : "";
            string rem = info.Remaining > 0.05f ? $" — ещё {FormatSec(info.Remaining)}" : "";
            return Send(net, $"{who} эффект «{info.Title}»{stacks}{rem}");
        }

        public static string FormatHeroCardStatus(Simulation world, Unit ownHero, Unit cardUnit, bool visible)
        {
            if (world == null || cardUnit == null) return null;
            bool isOwn = ownHero != null && cardUnit.Id == ownHero.Id;
            bool isEnemy = ownHero != null && cardUnit.IsHostile(ownHero);
            string name = UnitDisplayName(cardUnit, isOwnerViewer: isOwn);

            if (!cardUnit.IsAlive)
            {
                if (isOwn) return "Я мёртв";
                return isEnemy ? $"Враг {name} мёртв" : $"Союзник {name} мёртв";
            }

            if (isEnemy && !visible)
                return $"Враг {name} пропал с карты!";

            if (isEnemy && cardUnit.HidesHealthFromEnemies)
                return $"Враг {name} на карте";

            int pct = cardUnit.MaxHealth > 0f
                ? Mathf.Clamp(Mathf.RoundToInt(cardUnit.Health * 100f / cardUnit.MaxHealth), 0, 100)
                : 100;
            if (isOwn) return $"Здоровье: {Mathf.CeilToInt(cardUnit.Health)}/{Mathf.CeilToInt(cardUnit.MaxHealth)} ({pct}%)";
            return isEnemy
                ? $"Враг {name} замечен (здоровье: {pct}%)"
                : $"Союзник {name} жив (здоровье: {pct}%)";
        }

        public static bool AnnounceHeroCard(GameNet net, Simulation world, Unit ownHero, Unit cardUnit, bool visible) =>
            Send(net, FormatHeroCardStatus(world, ownHero, cardUnit, visible));

        public static string FormatClockStatus(Simulation world)
        {
            if (world == null) return null;
            if (!world.Rounds.Enabled)
            {
                long elapsed = Math.Max(0L, (long)(world.Tick * (double)Simulation.TickDt));
                return $"Время боя — {elapsed / 60}:{elapsed % 60:00}";
            }

            var r = world.Rounds;
            var duel = r.Duel;
            var mansion = r.TohnoMansionEvent;
            bool mansionActive = mansion.Active;
            if (mansionActive && mansion.FireActive && !r.InBuyPhase)
            {
                int safeMeters = Mathf.CeilToInt(Mathf.Max(0f, mansion.SafeZoneRadius * 0.01f));
                return $"Раунд {r.RoundNumber} · Поместье в огне — безопасный круг {safeMeters} м";
            }

            bool inOvertime = !r.InBuyPhase && !duel.IsIntro && !duel.IsVoidEscapeHold && !r.NoTimeLimit && !mansionActive && r.OvertimeActive;
            if (!r.InBuyPhase && !duel.IsSelection && !duel.IsIntro && !duel.IsVoidEscapeHold && r.NoTimeLimit)
                return $"Раунд {r.RoundNumber} · Бой (без лимита времени)";

            long sec = duel.IsSelection ? Mathf.CeilToInt(Mathf.Max(0f, duel.SelectionRemaining))
                : duel.IsIntro ? Mathf.CeilToInt(Mathf.Max(0f, duel.IntroRemaining))
                : duel.IsVoidEscapeHold ? Mathf.CeilToInt(Mathf.Max(0f, duel.VoidHoldRemaining))
                : r.InBuyPhase ? Mathf.CeilToInt(Mathf.Max(0f, r.BuyTimeRemaining))
                : inOvertime ? Mathf.FloorToInt(Mathf.Max(0f, r.OvertimeElapsed))
                : Mathf.CeilToInt(Mathf.Max(0f, r.Remaining));

            string phase = world.Paused ? $"Раунд {r.RoundNumber} · Пауза"
                : duel.IsSelection ? $"Раунд {r.RoundNumber} · Дуэль (выбор)"
                : duel.IsIntro ? $"Раунд {r.RoundNumber} · Дуэль (старт)"
                : duel.IsVoidEscapeHold ? $"Раунд {r.RoundNumber} · Дуэль (финал)"
                : duel.IsFighting ? (inOvertime ? $"Раунд {r.RoundNumber} · Дуэль (овертайм)" : $"Раунд {r.RoundNumber} · Дуэль 1×1")
                : r.InBuyPhase ? $"Раунд {r.RoundNumber} · Закупка"
                : mansionActive ? $"Раунд {r.RoundNumber} · Поместье Тоно"
                : inOvertime ? $"Раунд {r.RoundNumber} · Овертайм"
                : $"Раунд {r.RoundNumber} · Бой";

            string timeStr = inOvertime ? $"+{sec / 60}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";
            return $"{phase} — {timeStr}";
        }

        public static bool AnnounceClock(GameNet net, Simulation world) =>
            Send(net, FormatClockStatus(world));

        public static bool AnnounceTalent(GameNet net, Unit hero, in TalentNodeDef node, bool unlocked, bool available)
        {
            if (hero == null) return false;
            string title = TalentVisual.TitleOf(node, hero.Loadout);
            string state = unlocked
                ? "изучен"
                : available
                    ? "доступен к изучению"
                    : "не изучен";
            return Send(net, $"Талант «{title}» — {state}");
        }
    }
}
