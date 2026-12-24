using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        sealed class AllyTransferRow
        {
            public VisualElement Root;
            public Button GiveBtn, GiveAllBtn;
            public int TargetUnitId = -1;
        }

        sealed class CombineMenuRow
        {
            public Button Btn;
            public int PartnerSlot = -1;
        }

        VisualElement itemContextMenu, itemCtxDivider, contextMenuAnchor, itemCtxTransferSection, itemCtxCombineSection;
        Label itemCtxTitle, itemCtxLocked;
        Button itemCtxStashBtn, itemCtxSellBtn, itemCtxSellAllBtn, itemCtxDiscardBtn;
        readonly List<AllyTransferRow> allyTransferRows = new List<AllyTransferRow>(4);
        readonly List<CombineMenuRow> combineMenuRows = new List<CombineMenuRow>(4);
        readonly List<(int partnerSlot, ItemSynthesisRecipe recipe, bool canCombine, ItemCombineFailReason reason)> ctxCombineBuffer =
            new List<(int, ItemSynthesisRecipe, bool, ItemCombineFailReason)>(4);
        readonly List<Unit> ctxAllyBuffer = new List<Unit>(4);
        int contextMenuSlot = -1;
        ItemId contextMenuItemId;
        int contextMenuOpenedFrame = -1;
        int shownCtxSig = int.MinValue;
        float lastCtxLeft = float.NaN;
        float lastCtxBottom = float.NaN;
        float lastCtxMeasuredW = float.NaN;

        void InitItemContextMenu(VisualElement root)
        {
            itemContextMenu = root.Q("item-context-menu");
            if (itemContextMenu == null) return;
            ChamferFrame.Attach(itemContextMenu, cut: 7f, border: HudTheme.Gold, accent: Color.clear, shadow: 7f, sheen: 0.06f);
            itemContextMenu.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            itemContextMenu.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (contextMenuSlot >= 0 && contextMenuAnchor != null)
                    PositionItemContextMenuAbove(contextMenuAnchor, isRefresh: true);
            });

            itemCtxTitle = root.Q<Label>("item-ctx-title");
            itemCtxStashBtn = root.Q<Button>("item-ctx-stash");
            itemCtxSellBtn = root.Q<Button>("item-ctx-sell");
            itemCtxSellAllBtn = root.Q<Button>("item-ctx-sell-all");
            itemCtxDivider = root.Q("item-ctx-divider");
            itemCtxDiscardBtn = root.Q<Button>("item-ctx-discard");
            itemCtxLocked = root.Q<Label>("item-ctx-locked");

            itemCtxCombineSection = new VisualElement { name = "item-ctx-combine-section" };
            itemCtxCombineSection.style.display = DisplayStyle.None;
            var combineHead = new Label("СИНТЕЗ ШИРО") { pickingMode = PickingMode.Ignore };
            combineHead.AddToClassList("item-ctx-combine-head");
            itemCtxCombineSection.Add(combineHead);
            if (itemCtxTitle != null && itemCtxTitle.parent == itemContextMenu)
                itemContextMenu.Insert(itemContextMenu.IndexOf(itemCtxTitle) + 1, itemCtxCombineSection);
            else
                itemContextMenu.Insert(0, itemCtxCombineSection);

            itemCtxTransferSection = new VisualElement { name = "item-ctx-transfer-section" };
            itemCtxTransferSection.style.display = DisplayStyle.None;
            var transferHead = new Label("ПЕРЕДАТЬ СОЮЗНИКУ") { pickingMode = PickingMode.Ignore };
            transferHead.AddToClassList("item-ctx-transfer-head");
            itemCtxTransferSection.Add(transferHead);
            if (itemCtxDivider != null && itemCtxDivider.parent == itemContextMenu)
                itemContextMenu.Insert(itemContextMenu.IndexOf(itemCtxDivider), itemCtxTransferSection);
            else
                itemContextMenu.Add(itemCtxTransferSection);

            if (itemCtxStashBtn != null)
            {
                itemCtxStashBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    if (!world.IsInOwnBase(economyHero)) return;
                    int slot = contextMenuSlot;
                    int dest = FindOppositeInventorySlot(economyHero, slot);
                    if (dest < 0) return;
                    GameAudioManager.PlayUiClick();
                    net?.RequestSwapItemSlots(slot, dest);
                    CloseItemContextMenu();
                };
            }

            if (itemCtxSellBtn != null)
            {
                itemCtxSellBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    if (world.GetSellRefund(economyHero, contextMenuSlot, wholeStack: false) <= 0) return;
                    var item = economyHero.Inventory[contextMenuSlot];
                    int pack = Mathf.Max(1, ItemCatalog.InitialCharges(item.Id));
                    bool stayOpen = ItemCatalog.IsStackable(item.Id) && item.Charges > pack;
                    int slot = contextMenuSlot;
                    GameAudioManager.PlayUiClick();
                    net?.RequestSellItem(slot, wholeStack: false);
                    if (!stayOpen) CloseItemContextMenu();
                };
            }

            if (itemCtxSellAllBtn != null)
            {
                itemCtxSellAllBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    if (world.GetSellRefund(economyHero, contextMenuSlot, wholeStack: true) <= 0) return;
                    int slot = contextMenuSlot;
                    GameAudioManager.PlayUiClick();
                    net?.RequestSellItem(slot, wholeStack: true);
                    CloseItemContextMenu();
                };
            }

            if (itemCtxDiscardBtn != null)
            {
                itemCtxDiscardBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    int slot = contextMenuSlot;
                    bool isStash = slot >= ItemCatalog.MainSlotCount;
                    var item = economyHero.Inventory[slot];
                    if (item.IsEmpty || !ItemCatalog.IsDroppable(item.Id) || (isStash && !world.IsInOwnBase(economyHero))) return;
                    GameAudioManager.PlayUiClick();
                    net?.RequestDiscardItem(slot);
                    CloseItemContextMenu();
                };
            }
        }

        void ToggleItemContextMenu(int slotIndex, VisualElement anchor)
        {
            if (contextMenuSlot == slotIndex)
            {
                CloseItemContextMenu();
                return;
            }
            if (itemContextMenu == null || IsReadOnlyInspect || world == null || economyHero == null
                || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount
                || IsItemConcealed(economyHero, slotIndex))
            {
                CloseItemContextMenu();
                return;
            }
            var item = economyHero.Inventory[slotIndex];
            if (item.IsEmpty)
            {
                CloseItemContextMenu();
                return;
            }
            HideTooltip();
            contextMenuSlot = slotIndex;
            contextMenuItemId = item.Id;
            contextMenuAnchor = anchor;
            contextMenuOpenedFrame = Time.frameCount;
            shownCtxSig = int.MinValue;
            lastCtxLeft = lastCtxBottom = lastCtxMeasuredW = float.NaN;
            RefreshItemContextMenu(world, economyHero);
            itemContextMenu.style.display = DisplayStyle.Flex;
            PositionItemContextMenuAbove(anchor);
        }

        bool CloseItemContextMenu()
        {
            bool wasOpen = contextMenuSlot >= 0;
            contextMenuSlot = -1;
            contextMenuItemId = ItemId.None;
            contextMenuAnchor = null;
            shownCtxSig = int.MinValue;
            lastCtxLeft = lastCtxBottom = lastCtxMeasuredW = float.NaN;
            if (itemContextMenu != null) itemContextMenu.style.display = DisplayStyle.None;
            return wasOpen;
        }

        void UpdateItemContextMenu(Simulation sim, Unit hero, bool readOnly)
        {
            if (contextMenuSlot < 0) return;
            if (readOnly || sim == null || hero == null || contextMenuSlot >= ItemCatalog.TotalSlotCount
                || IsItemConcealed(hero, contextMenuSlot))
            {
                CloseItemContextMenu();
                return;
            }

            var mouse = Mouse.current;
            if (Time.frameCount != contextMenuOpenedFrame && mouse != null
                && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                var screenPos = mouse.position.ReadValue();
                var panelPos = hudRoot?.panel != null
                    ? RuntimePanelUtils.ScreenToPanel(hudRoot.panel, new Vector2(screenPos.x, Screen.height - screenPos.y))
                    : new Vector2(-1f, -1f);
                bool insideMenu = itemContextMenu != null && itemContextMenu.worldBound.Contains(panelPos);
                bool onAnchor = contextMenuAnchor != null && contextMenuAnchor.worldBound.Contains(panelPos);
                if (!insideMenu && !onAnchor)
                {
                    CloseItemContextMenu();
                    return;
                }
            }

            var item = hero.Inventory[contextMenuSlot];
            if (item.IsEmpty || item.Id != contextMenuItemId)
            {
                CloseItemContextMenu();
                return;
            }

            RefreshItemContextMenu(sim, hero);
        }

        void RefreshItemContextMenu(Simulation sim, Unit hero)
        {
            var item = hero.Inventory[contextMenuSlot];
            bool isStash = contextMenuSlot >= ItemCatalog.MainSlotCount;
            bool inOwnBase = sim.IsInOwnBase(hero);
            bool canSellHere = isStash ? inOwnBase : sim.IsInBaseShop(hero);
            bool isStackable = ItemCatalog.IsStackable(item.Id);
            int pack = Mathf.Max(1, ItemCatalog.InitialCharges(item.Id));
            bool hasMultiplePacks = isStackable && item.Charges > pack;
            int itemCost = sim.GetBaseShopBaseCost(hero, item.Id);
            bool isGrace = IsSlotInSellGrace(item);
            bool canEverSell = !item.Projected && ItemCatalog.IsDroppable(item.Id) && itemCost > 0
                && (ItemCatalog.IsSellable(item.Id) || isGrace);
            int sellOne = sim.GetSellRefund(hero, contextMenuSlot, wholeStack: false);
            int sellAll = hasMultiplePacks ? sim.GetSellRefund(hero, contextMenuSlot, wholeStack: true) : 0;
            int graceSec = isGrace ? Mathf.Max(1, Mathf.CeilToInt(item.RefundRemaining)) : 0;
            bool canDiscard = ItemCatalog.IsDroppable(item.Id) && (!isStash || inOwnBase);
            int stashDest = inOwnBase ? FindOppositeInventorySlot(hero, contextMenuSlot) : -1;
            bool canMoveStash = inOwnBase && stashDest >= 0;

            ctxCombineBuffer.Clear();
            if (sim.CanUseItemSynthesis(hero))
            {
                var recipes = ItemCatalog.SynthesisRecipes;
                int searchLimit = inOwnBase ? ItemCatalog.TotalSlotCount : ItemCatalog.MainSlotCount;
                for (int r = 0; r < recipes.Length; r++)
                {
                    var rec = recipes[r];
                    var partnerId = rec.OtherOf(item.Id);
                    if (partnerId == ItemId.None) continue;
                    int partnerSlot = -1;
                    for (int s = 0; s < searchLimit; s++)
                    {
                        if (s == contextMenuSlot || IsItemConcealed(hero, s)) continue;
                        if (hero.Inventory[s].Id == partnerId) { partnerSlot = s; break; }
                    }
                    if (partnerSlot < 0) continue;
                    bool canCombine = sim.CanCombineItemSlots(hero, contextMenuSlot, partnerSlot, out _, out var combineFail);
                    ctxCombineBuffer.Add((partnerSlot, rec, canCombine, combineFail));
                }
            }
            bool hasCombineSection = ctxCombineBuffer.Count > 0;

            ctxAllyBuffer.Clear();
            bool shareable = ItemCatalog.IsShareable(item.Id);
            if (shareable)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u.Kind == UnitKind.Hero && sim.AreAllies(u, hero) && u.Id != hero.Id)
                        ctxAllyBuffer.Add(u);
                }
            }
            bool hasTransferSection = shareable && ctxAllyBuffer.Count > 0;
            var inventoryEffect = isStash ? null : HudPerception.InventoryEffect(ownHero, hero);
            bool hidden = inventoryEffect != null;
            ushort shownCount = HudPerception.ItemCount(sim, inventoryEffect, contextMenuSlot, item);

            int sig = 17;
            unchecked
            {
                sig = sig * 31 + (int)item.Id;
                sig = sig * 31 + (hidden ? 1 : 0);
                sig = sig * 31 + item.Charges;
                sig = sig * 31 + shownCount;
                sig = sig * 31 + (item.Projected ? 1 : 0);
                sig = sig * 31 + (inOwnBase ? 1 : 0);
                sig = sig * 31 + (canSellHere ? 1 : 0);
                sig = sig * 31 + (canMoveStash ? 1 : 0);
                sig = sig * 31 + (isStash ? 1 : 0);
                sig = sig * 31 + (canEverSell ? 1 : 0);
                sig = sig * 31 + sellOne;
                sig = sig * 31 + sellAll;
                sig = sig * 31 + (isGrace ? 1 : 0);
                sig = sig * 31 + graceSec;
                sig = sig * 31 + (canDiscard ? 1 : 0);
                sig = sig * 31 + (hasCombineSection ? 1 : 0);
                sig = sig * 31 + ctxCombineBuffer.Count;
                for (int i = 0; i < ctxCombineBuffer.Count; i++)
                {
                    var c = ctxCombineBuffer[i];
                    sig = sig * 31 + c.partnerSlot;
                    sig = sig * 31 + (int)c.recipe.Result;
                    sig = sig * 31 + (c.canCombine ? 1 : 0);
                    sig = sig * 31 + (int)c.reason;
                }
                sig = sig * 31 + (hasTransferSection ? 1 : 0);
                sig = sig * 31 + ctxAllyBuffer.Count;
                for (int i = 0; i < ctxAllyBuffer.Count; i++)
                {
                    var ally = ctxAllyBuffer[i];
                    sim.CanTransferItem(hero, contextMenuSlot, ally, out var r, wholeStack: false);
                    sig = sig * 31 + ally.Id;
                    sig = sig * 31 + (int)r;
                }
            }
            if (sig == shownCtxSig) return;
            shownCtxSig = sig;

            if (itemCtxTitle != null)
                itemCtxTitle.text = hidden ? $"Неизвестный предмет ×{shownCount}" : item.Charges > 1
                    ? $"{ItemVisual.TitleOf(item.Id)} ×{item.Charges}"
                    : ItemVisual.TitleOf(item.Id);

            if (itemCtxCombineSection != null)
            {
                itemCtxCombineSection.style.display = hasCombineSection ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasCombineSection)
                {
                    EnsureCombineRows(ctxCombineBuffer.Count);
                    for (int i = 0; i < combineMenuRows.Count; i++)
                    {
                        var row = combineMenuRows[i];
                        bool active = i < ctxCombineBuffer.Count;
                        HudChrome.SetDisplay(row.Btn, active);
                        if (!active) continue;
                        var entry = ctxCombineBuffer[i];
                        row.PartnerSlot = entry.partnerSlot;
                        row.Btn.SetEnabled(entry.canCombine);
                        row.Btn.EnableInClassList("unavailable", !entry.canCombine);
                        row.Btn.text = entry.canCombine
                            ? $"→ {ItemVisual.TitleOf(entry.recipe.Result)}"
                            : $"→ {ItemVisual.TitleOf(entry.recipe.Result)} (недоступно)";
                    }
                }
            }

            if (itemCtxStashBtn != null)
            {
                itemCtxStashBtn.style.display = canMoveStash ? DisplayStyle.Flex : DisplayStyle.None;
                if (canMoveStash)
                {
                    itemCtxStashBtn.SetEnabled(true);
                    itemCtxStashBtn.text = isStash ? "В инвентарь" : "В тайник";
                }
            }

            if (itemCtxSellBtn != null)
            {
                itemCtxSellBtn.style.display = canEverSell ? DisplayStyle.Flex : DisplayStyle.None;
                if (canEverSell)
                {
                    bool avail = canSellHere && sellOne > 0;
                    itemCtxSellBtn.SetEnabled(avail);
                    itemCtxSellBtn.EnableInClassList("grace", avail && isGrace);
                    itemCtxSellBtn.EnableInClassList("unavailable", !avail);
                    if (!avail)
                        itemCtxSellBtn.text = isStash ? "Продать (на своей базе)" : "Продать (только на базе)";
                    else if (hasMultiplePacks)
                    {
                        string unitLabel = pack > 1 ? $"{pack} зар." : "1 шт.";
                        itemCtxSellBtn.text = isGrace
                            ? $"Продать {unitLabel}  +{sellOne:N0} зол. ({graceSec} с)"
                            : $"Продать {unitLabel}  +{sellOne:N0} зол.";
                    }
                    else
                        itemCtxSellBtn.text = isGrace
                            ? $"Продать  +{sellOne:N0} зол. (100% · {graceSec} с)"
                            : $"Продать  +{sellOne:N0} зол.";
                }
            }

            if (itemCtxSellAllBtn != null)
            {
                bool showAll = canEverSell && canSellHere && hasMultiplePacks && sellAll > 0;
                itemCtxSellAllBtn.style.display = showAll ? DisplayStyle.Flex : DisplayStyle.None;
                if (showAll)
                {
                    itemCtxSellAllBtn.SetEnabled(true);
                    itemCtxSellAllBtn.text = $"Продать весь стак (×{shownCount})  +{sellAll:N0} зол.";
                }
            }

            if (itemCtxTransferSection != null)
            {
                itemCtxTransferSection.style.display = hasTransferSection ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasTransferSection)
                {
                    EnsureAllyTransferRows(ctxAllyBuffer.Count);
                    for (int i = 0; i < allyTransferRows.Count; i++)
                    {
                        var row = allyTransferRows[i];
                        bool active = i < ctxAllyBuffer.Count;
                        HudChrome.SetDisplay(row.Root, active);
                        if (!active) continue;
                        var ally = ctxAllyBuffer[i];
                        row.TargetUnitId = ally.Id;
                        bool canOne = sim.CanTransferItem(hero, contextMenuSlot, ally, out var reason, wholeStack: false);
                        string allyName = HeroVisual.For(ally.Loadout).ShortName;
                        row.GiveBtn.SetEnabled(canOne);
                        row.GiveBtn.EnableInClassList("unavailable", !canOne);
                        if (canOne)
                        {
                            string unitLabel = pack > 1 ? $"{pack} зар." : "1 шт.";
                            row.GiveBtn.text = hasMultiplePacks
                                ? $"→ {allyName} ({unitLabel})"
                                : $"→ {allyName}";
                        }
                        else
                        {
                            row.GiveBtn.text = $"→ {allyName} ({FormatTransferFailShort(reason)})";
                        }
                        bool showAllBtn = hasMultiplePacks && canOne;
                        HudChrome.SetDisplay(row.GiveAllBtn, showAllBtn);
                        row.GiveAllBtn.SetEnabled(showAllBtn);
                    }
                }
            }

            if (itemCtxDivider != null)
                itemCtxDivider.style.display = (hasCombineSection || canMoveStash || canEverSell || hasTransferSection) && canDiscard ? DisplayStyle.Flex : DisplayStyle.None;

            if (itemCtxDiscardBtn != null)
            {
                itemCtxDiscardBtn.style.display = canDiscard ? DisplayStyle.Flex : DisplayStyle.None;
                if (canDiscard)
                {
                    itemCtxDiscardBtn.SetEnabled(true);
                    itemCtxDiscardBtn.text = hasMultiplePacks
                        ? $"Выбросить стак (×{shownCount})"
                        : "Выбросить";
                }
            }

            if (itemCtxLocked != null)
            {
                bool showLocked = !hasCombineSection && !canMoveStash && !canEverSell && !hasTransferSection && !canDiscard;
                itemCtxLocked.style.display = showLocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (showLocked)
                    itemCtxLocked.text = !ItemCatalog.IsDroppable(item.Id) && !shareable
                        ? "Нельзя продать, выбросить или передать"
                        : !ItemCatalog.IsDroppable(item.Id)
                            ? "Нельзя продать или выбросить"
                            : isStash ? "Доступно только на своей базе" : "Доступно только на базе";
            }
        }

        void EnsureCombineRows(int count)
        {
            if (itemCtxCombineSection == null) return;
            while (combineMenuRows.Count < count)
            {
                var row = new CombineMenuRow();
                row.Btn = new Button();
                row.Btn.AddToClassList("item-ctx-btn");
                row.Btn.AddToClassList("combine");
                row.Btn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || row.PartnerSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    if (!world.CanCombineItemSlots(economyHero, contextMenuSlot, row.PartnerSlot, out _, out _)) return;
                    int slotA = contextMenuSlot;
                    int slotB = row.PartnerSlot;
                    GameAudioManager.PlayUiClick();
                    net?.RequestCombineItems(slotA, slotB);
                    CloseItemContextMenu();
                };
                HudChrome.AllowModifierClicks(row.Btn);
                itemCtxCombineSection.Add(row.Btn);
                combineMenuRows.Add(row);
            }
        }

        void EnsureAllyTransferRows(int count)
        {
            if (itemCtxTransferSection == null) return;
            while (allyTransferRows.Count < count)
            {
                var row = new AllyTransferRow();
                row.Root = new VisualElement();
                row.Root.AddToClassList("item-ctx-transfer-row");

                row.GiveBtn = new Button();
                row.GiveBtn.AddToClassList("item-ctx-btn");
                row.GiveBtn.AddToClassList("transfer");
                row.GiveBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    int allyId = row.TargetUnitId;
                    var ally = world.GetUnit(allyId);
                    if (!world.CanTransferItem(economyHero, contextMenuSlot, ally, out var reason, wholeStack: false))
                    {
                        NotifySlotRejected(-1, FormatTransferFailToast(reason));
                        return;
                    }
                    var cur = economyHero.Inventory[contextMenuSlot];
                    int pack = Mathf.Max(1, ItemCatalog.InitialCharges(cur.Id));
                    bool stayOpen = ItemCatalog.IsStackable(cur.Id) && cur.Charges > pack;
                    int slot = contextMenuSlot;
                    GameAudioManager.PlayUiClick();
                    net?.RequestTransferItem(slot, allyId, wholeStack: false);
                    if (!stayOpen) CloseItemContextMenu();
                };

                row.GiveAllBtn = new Button { text = "Всё" };
                row.GiveAllBtn.AddToClassList("item-ctx-btn");
                row.GiveAllBtn.AddToClassList("transfer-all");
                row.GiveAllBtn.clicked += () =>
                {
                    if (contextMenuSlot < 0 || IsReadOnlyInspect || world == null || economyHero == null) return;
                    int allyId = row.TargetUnitId;
                    var ally = world.GetUnit(allyId);
                    if (!world.CanTransferItem(economyHero, contextMenuSlot, ally, out var reason, wholeStack: true))
                    {
                        NotifySlotRejected(-1, FormatTransferFailToast(reason));
                        return;
                    }
                    int slot = contextMenuSlot;
                    GameAudioManager.PlayUiClick();
                    net?.RequestTransferItem(slot, allyId, wholeStack: true);
                    CloseItemContextMenu();
                };

                row.Root.Add(row.GiveBtn);
                row.Root.Add(row.GiveAllBtn);
                HudChrome.AllowModifierClicks(row.Root);
                itemCtxTransferSection.Add(row.Root);
                allyTransferRows.Add(row);
            }
        }

        internal static string FormatTransferFailShort(ItemTransferFailReason reason) => reason switch
        {
            ItemTransferFailReason.NotShareable => "Нельзя передать",
            ItemTransferFailReason.OutOfRange => "Далеко (>600)",
            ItemTransferFailReason.StashRequiresBase => "Тайник на базе",
            ItemTransferFailReason.NoRoom => "Нет места",
            ItemTransferFailReason.NotAlive => "Погиб",
            ItemTransferFailReason.SenderBlocked => "Недоступно",
            ItemTransferFailReason.RecipientBlocked => "Недоступен",
            ItemTransferFailReason.MatchEnded => "Матч окончен",
            _ => "Нельзя передать",
        };

        internal static string FormatTransferFailToast(ItemTransferFailReason reason) => reason switch
        {
            ItemTransferFailReason.NotShareable => "Этот предмет нельзя передать союзнику",
            ItemTransferFailReason.OutOfRange => "Союзник слишком далеко (нужно ≤ 600 ед. или обеим сторонам на базе)",
            ItemTransferFailReason.StashRequiresBase => "Предмет из тайника можно передать только со своей базы",
            ItemTransferFailReason.NoRoom => "У союзника нет свободного слота",
            ItemTransferFailReason.NotAlive => "Оба героя должны быть живы для передачи предмета",
            ItemTransferFailReason.SenderBlocked => "Сейчас нельзя передать предмет",
            ItemTransferFailReason.RecipientBlocked => "Союзник сейчас не может принять предмет",
            ItemTransferFailReason.MatchEnded => "Матч уже завершён",
            _ => "Нельзя передать предмет",
        };

        static int FindOppositeInventorySlot(Unit hero, int sourceSlot)
        {
            if (hero == null || sourceSlot < 0 || sourceSlot >= ItemCatalog.TotalSlotCount) return -1;
            var src = hero.Inventory[sourceSlot];
            if (src.IsEmpty) return -1;
            bool isStash = sourceSlot >= ItemCatalog.MainSlotCount;
            int start = isStash ? 0 : ItemCatalog.MainSlotCount;
            int end = isStash ? ItemCatalog.MainSlotCount : ItemCatalog.TotalSlotCount;
            ushort maxStack = ItemCatalog.MaxStackCharges(src.Id);
            if (maxStack > 1 && src.Charges > 0 && src.Charges < maxStack)
            {
                for (int i = start; i < end; i++)
                {
                    var dst = hero.Inventory[i];
                    if (!dst.IsEmpty && dst.Id == src.Id && dst.Projected == src.Projected && dst.Charges > 0 && dst.Charges < maxStack)
                        return i;
                }
            }
            for (int i = start; i < end; i++)
                if (hero.Inventory[i].IsEmpty) return i;
            return -1;
        }

        void PositionItemContextMenuAbove(VisualElement anchor, bool isRefresh = false)
        {
            if (anchor == null || hudRoot == null || itemContextMenu == null) return;
            float resolvedW = itemContextMenu.resolvedStyle.width;
            bool measured = !float.IsNaN(resolvedW) && resolvedW > 10f;
            // Yoga pixel-snaps edges independently at fractional PanelSettings scales (e.g. 1080p -> 1600x900 = 1.2x),
            // so changing style.left can shift resolvedStyle.width by ±1 physical pixel and cause a recursive layout loop.
            if (isRefresh && !float.IsNaN(lastCtxLeft) && measured && Mathf.Abs(resolvedW - lastCtxMeasuredW) <= 2f)
                return;

            var rootBounds = hudRoot.worldBound;
            var anchorBounds = anchor.worldBound;
            if (rootBounds.width <= 0f || anchorBounds.width <= 0f) return;

            float menuWidth = measured ? resolvedW : 246f;
            float centerX = anchorBounds.center.x - rootBounds.xMin;
            float left = Mathf.Round(Mathf.Clamp(centerX - menuWidth * 0.5f, 12f, Mathf.Max(12f, rootBounds.width - menuWidth - 12f)));
            float bottom = Mathf.Round(Mathf.Max(16f, rootBounds.yMax - anchorBounds.yMin + 6f));

            if (measured) lastCtxMeasuredW = resolvedW;

            bool writeLeft = float.IsNaN(lastCtxLeft) || Mathf.Abs(left - lastCtxLeft) > 2f;
            bool writeBottom = float.IsNaN(lastCtxBottom) || Mathf.Abs(bottom - lastCtxBottom) > 2f;
            if (!writeLeft && !writeBottom) return;

            if (itemContextMenu.style.top.keyword != StyleKeyword.Auto)
                itemContextMenu.style.top = StyleKeyword.Auto;
            if (writeLeft)
            {
                lastCtxLeft = left;
                itemContextMenu.style.left = left;
            }
            if (writeBottom)
            {
                lastCtxBottom = bottom;
                itemContextMenu.style.bottom = bottom;
            }
        }

        static bool IsSlotInSellGrace(in ItemSlot item)
        {
            if (item.IsEmpty || item.RefundRemaining <= 0f || !ItemCatalog.IsBaseShopItem(item.Id)) return false;
            if (ItemCatalog.IsStackable(item.Id)) return item.RefundCharges > 0;
            byte init = ItemCatalog.InitialCharges(item.Id);
            return init == 0 || item.Charges == init;
        }
    }
}
