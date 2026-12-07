using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        VisualElement itemContextMenu, itemCtxDivider, contextMenuAnchor;
        Label itemCtxTitle, itemCtxLocked;
        Button itemCtxStashBtn, itemCtxSellBtn, itemCtxSellAllBtn, itemCtxDiscardBtn;
        int contextMenuSlot = -1;
        ItemId contextMenuItemId;
        int contextMenuOpenedFrame = -1;
        int shownCtxSig = int.MinValue;

        void InitItemContextMenu(VisualElement root)
        {
            itemContextMenu = root.Q("item-context-menu");
            if (itemContextMenu == null) return;
            ChamferFrame.Attach(itemContextMenu, cut: 7f, border: HudTheme.Gold, accent: Color.clear, shadow: 7f, sheen: 0.06f);
            itemContextMenu.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            itemContextMenu.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (contextMenuSlot >= 0 && contextMenuAnchor != null)
                    PositionItemContextMenuAbove(contextMenuAnchor);
            });

            itemCtxTitle = root.Q<Label>("item-ctx-title");
            itemCtxStashBtn = root.Q<Button>("item-ctx-stash");
            itemCtxSellBtn = root.Q<Button>("item-ctx-sell");
            itemCtxSellAllBtn = root.Q<Button>("item-ctx-sell-all");
            itemCtxDivider = root.Q("item-ctx-divider");
            itemCtxDiscardBtn = root.Q<Button>("item-ctx-discard");
            itemCtxLocked = root.Q<Label>("item-ctx-locked");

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
                || slotIndex < 0 || slotIndex >= ItemCatalog.TotalSlotCount)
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
            if (itemContextMenu != null) itemContextMenu.style.display = DisplayStyle.None;
            return wasOpen;
        }

        void UpdateItemContextMenu(Simulation sim, Unit hero, bool readOnly)
        {
            if (contextMenuSlot < 0) return;
            if (readOnly || sim == null || hero == null || contextMenuSlot >= ItemCatalog.TotalSlotCount)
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

            int sig = 17;
            unchecked
            {
                sig = sig * 31 + (int)item.Id;
                sig = sig * 31 + item.Charges;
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
            }
            if (sig == shownCtxSig) return;
            shownCtxSig = sig;

            if (itemCtxTitle != null)
                itemCtxTitle.text = item.Charges > 1
                    ? $"{ItemVisual.TitleOf(item.Id)} ×{item.Charges}"
                    : ItemVisual.TitleOf(item.Id);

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
                    itemCtxSellAllBtn.text = $"Продать весь стак (×{item.Charges})  +{sellAll:N0} зол.";
                }
            }

            if (itemCtxDivider != null)
                itemCtxDivider.style.display = (canMoveStash || canEverSell) && canDiscard ? DisplayStyle.Flex : DisplayStyle.None;

            if (itemCtxDiscardBtn != null)
            {
                itemCtxDiscardBtn.style.display = canDiscard ? DisplayStyle.Flex : DisplayStyle.None;
                if (canDiscard)
                {
                    itemCtxDiscardBtn.SetEnabled(true);
                    itemCtxDiscardBtn.text = hasMultiplePacks
                        ? $"Выбросить стак (×{item.Charges})"
                        : "Выбросить";
                }
            }

            if (itemCtxLocked != null)
            {
                bool showLocked = !canMoveStash && !canEverSell && !canDiscard;
                itemCtxLocked.style.display = showLocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (showLocked)
                    itemCtxLocked.text = !ItemCatalog.IsDroppable(item.Id)
                        ? "Нельзя продать или выбросить"
                        : isStash ? "Доступно только на своей базе" : "Доступно только на базе";
            }
        }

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

        void PositionItemContextMenuAbove(VisualElement anchor)
        {
            if (anchor == null || hudRoot == null || itemContextMenu == null) return;
            var rootBounds = hudRoot.worldBound;
            var anchorBounds = anchor.worldBound;
            if (rootBounds.width <= 0f || anchorBounds.width <= 0f) return;

            float menuWidth = itemContextMenu.resolvedStyle.width > 10f ? itemContextMenu.resolvedStyle.width : 246f;
            float centerX = anchorBounds.center.x - rootBounds.xMin;
            float left = Mathf.Clamp(centerX - menuWidth * 0.5f, 12f, Mathf.Max(12f, rootBounds.width - menuWidth - 12f));
            float bottomFromRoot = rootBounds.yMax - anchorBounds.yMin + 6f;

            itemContextMenu.style.top = StyleKeyword.Auto;
            itemContextMenu.style.left = left;
            itemContextMenu.style.bottom = Mathf.Max(16f, bottomFromRoot);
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
