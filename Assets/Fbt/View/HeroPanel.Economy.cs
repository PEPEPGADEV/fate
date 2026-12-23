using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        VisualElement dragItemCapturer;
        int capturedPointerId = -1;
        VisualElement masterShopSection, masterSealCard, masterRefreshCard;
        Label masterSealCostLabel, masterRefreshCostLabel;
        readonly int[] shownShopStockKey = new int[ItemCatalog.BaseShopItems.Length];
        float nextStashPulseTime;
        bool stashShiftDirty = true;
        int lastStashShiftScreenW, lastStashShiftScreenH, lastStashShiftStyleKey;

        void InitEconomyAndPopovers(VisualElement root)
        {
            economyCard = root.Q("economy-card");
            rightTopActions = root.Q("right-top-actions");
            ChamferFrame.Attach(economyCard, cut: 9f, border: HudTheme.FrameEdge, accent: Color.clear, shadow: 5f, sheen: 0.07f);
            itemDragGhost = root.Q("item-drag-ghost");
            if (itemDragGhost != null)
            {
                itemDragGhost.style.overflow = Overflow.Visible;
                itemDragHint = new Label { pickingMode = PickingMode.Ignore };
                itemDragHint.AddToClassList("item-drag-hint");
                HudChrome.SetDisplay(itemDragHint, DisplayStyle.None);
                itemDragGhost.Add(itemDragHint);
            }
            InitItemContextMenu(root);

            goldLabel = root.Q<Label>("gold-label");
            shopZoneLabel = root.Q<Label>("shop-zone-label");
            stashDock = root.Q("stash-dock");
            hudRoot?.RegisterCallback<GeometryChangedEvent>(OnStashShiftGeometryChanged);
            bottomDock?.RegisterCallback<GeometryChangedEvent>(OnStashShiftGeometryChanged);
            economyCard?.RegisterCallback<GeometryChangedEvent>(OnStashShiftGeometryChanged);
            stashDock?.RegisterCallback<GeometryChangedEvent>(OnStashShiftGeometryChanged);
            stashToggleBtn = root.Q<Button>("stash-toggle-btn");
            stashToggleArrow = root.Q<Label>("stash-toggle-arrow");
            stashToggleCount = root.Q<Label>("stash-toggle-count");
            stashPanel = root.Q("stash-panel");
            ChamferFrame.Attach(stashPanel, cut: 9f, border: HudTheme.FrameEdge, accent: Color.clear, shadow: 5f, sheen: 0.07f);
            stashPanel?.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            stashTabChrome = StashTabChrome.Attach(stashToggleBtn);
            if (stashToggleBtn != null)
            {
                stashToggleBtn.SetEnabled(false);
                stashToggleBtn.clicked += () =>
                {
                    if (shownStashCount <= 0 && !stashOpen) return;
                    GameAudioManager.PlayUiClick();
                    stashOpen = !stashOpen;
                    CloseItemContextMenu();
                    HideTooltip();
                };
                stashToggleBtn.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    stashToggleHovered = true;
                    stashTabChrome?.SetState(
                        shownStashCount > 0,
                        stashPanel?.style.display == DisplayStyle.Flex,
                        shownStashTransferState >= 2,
                        shownStashCount > 0);
                });
                stashToggleBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    stashToggleHovered = false;
                    stashTabChrome?.SetState(
                        shownStashCount > 0,
                        stashPanel?.style.display == DisplayStyle.Flex,
                        shownStashTransferState >= 2,
                        false);
                });
            }
            stashTransferBtn = root.Q<Button>("stash-transfer-btn");
            if (stashTransferBtn != null)
            {
                stashTransferBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    if (this.net != null) this.net.RequestTransferStash();
                };
            }
            shopToggleBtn = root.Q<Button>("shop-toggle-btn");
            if (shopToggleBtn != null)
            {
                shopToggleBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    shopOpen = !shopOpen;
                    if (shopOpen) grailOpen = false;
                    CloseItemContextMenu();
                    HideTooltip();
                };
            }
            grailToggleBtn = root.Q<Button>("grail-toggle-btn");
            if (grailToggleBtn != null)
            {
                grailToggleBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    grailOpen = !grailOpen;
                    if (grailOpen) shopOpen = false;
                    CloseItemContextMenu();
                    HideTooltip();
                };
            }
            talentToggleBtn = root.Q<Button>("talent-toggle-btn");
            if (talentToggleBtn != null)
            {
                talentToggleBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    shopOpen = false;
                    grailOpen = false;
                    CloseItemContextMenu();
                    HideTooltip();
                    this.toggleTalentTree?.Invoke();
                };
            }
            blackMarketBtn = root.Q<Button>("black-market-btn");
            if (blackMarketBtn != null)
            {
                blackMarketBtn.style.display = DisplayStyle.None;
                blackMarketBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    shopOpen = false;
                    grailOpen = false;
                    CloseItemContextMenu();
                    HideTooltip();
                    this.toggleBlackMarket?.Invoke();
                };
            }

            var invGrid = root.Q("inventory-grid");
            var stashGrid = root.Q("stash-grid");
            for (int i = 0; i < ItemCatalog.TotalSlotCount; i++)
            {
                var view = CreateItemSlotView(i);
                itemSlotViews[i] = view;
                if (i < ItemCatalog.MainSlotCount) invGrid?.Add(view.Root);
                else stashGrid?.Add(view.Root);
            }

            holyGrailBoard = root.Q("holy-grail-board");
            ChamferFrame.Attach(holyGrailBoard, cut: 10f, border: HudTheme.Gold, accent: Color.clear, shadow: 9f, sheen: 0.07f);
            grailShardsLabel = root.Q<Label>("grail-shards-label");
            var grailClose = root.Q<Button>("grail-close-btn");
            if (grailClose != null) grailClose.clicked += () => { GameAudioManager.PlayUiClick(); grailOpen = false; HideTooltip(); };
            for (int b = 1; b <= RoundState.GrailBoonCount; b++)
            {
                int boon = b;
                var card = root.Q($"grail-boon-{b}");
                var iconEl = root.Q($"grail-boon-{b}-icon");
                var stateLbl = root.Q<Label>($"grail-boon-{b}-state");
                grailBoonCards[b - 1] = card;
                grailBoonStates[b - 1] = stateLbl;
                if (iconEl != null)
                {
                    var tex = ItemVisual.GrailBoonIcon(b);
                    if (tex != null) iconEl.style.backgroundImage = new StyleBackground(tex);
                }
                if (card != null)
                {
                    card.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (e.button != 0) return;
                        e.StopPropagation();
                        GameAudioManager.PlayUiClick();
                        if (this.net != null) this.net.RequestSpendGrailBoon(boon);
                    });
                    card.RegisterCallback<PointerEnterEvent>(_ => OpenGrailTooltip(boon, card));
                    card.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredGrailBoon == boon) HideTooltip(); });
                }
            }

            relicShopPanel = root.Q("relic-shop-panel");
            ChamferFrame.Attach(relicShopPanel, cut: 10f, border: HudTheme.Gold, accent: Color.clear, shadow: 9f, sheen: 0.07f);
            baseShopHeader = root.Q<Label>("base-shop-header");
            baseShopGrid = root.Q("base-shop-grid");
            if (baseShopGrid != null)
            {
                for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
                {
                    var itemId = ItemCatalog.BaseShopItems[i];
                    var card = new VisualElement();
                    card.AddToClassList("shop-item-card");
                    if (i % 4 == 3) card.AddToClassList("row-end");
                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("shop-item-icon");
                    var tex = ItemVisual.IconOf(itemId);
                    if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
                    if (ItemCatalog.HasShopStock(itemId))
                    {
                        var restock = new Label { pickingMode = PickingMode.Ignore };
                        restock.AddToClassList("shop-item-restock");
                        var stock = new Label { pickingMode = PickingMode.Ignore };
                        stock.AddToClassList("shop-item-stock");
                        icon.Add(restock);
                        icon.Add(stock);
                        baseShopRestockLabels[i] = restock;
                        baseShopStockLabels[i] = stock;
                    }
                    var texts = new VisualElement { pickingMode = PickingMode.Ignore };
                    texts.AddToClassList("shop-item-texts");
                    var title = new Label(ItemVisual.TitleOf(itemId)) { pickingMode = PickingMode.Ignore };
                    title.AddToClassList("shop-item-name");
                    var cost = new Label($"{ItemCatalog.Cost(itemId):N0}") { pickingMode = PickingMode.Ignore };
                    cost.AddToClassList("shop-item-cost");
                    texts.Add(title);
                    texts.Add(cost);
                    card.Add(icon);
                    card.Add(texts);
                    card.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (e.button != 0 && e.button != 1) return;
                        e.StopPropagation();
                        GameAudioManager.PlayUiClick();
                        if (this.net != null) this.net.RequestBuyShopItem(itemId);
                    });
                    card.RegisterCallback<PointerEnterEvent>(_ => OpenShopItemTooltip(itemId, card));
                    card.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredShopItem == itemId) HideTooltip(); });
                    baseShopGrid.Add(card);
                    baseShopCards[i] = card;
                    baseShopCostLabels[i] = cost;
                    shownShopStockKey[i] = int.MinValue;
                }
                InitMasterShopServices(root);
            }
            relicOffer = root.Q("relic-offer");
            relicOfferIcon = root.Q("relic-offer-icon");
            relicOfferTitle = root.Q<Label>("relic-offer-title");
            relicOfferCost = root.Q<Label>("relic-offer-cost");
            relicOfferStatus = root.Q<Label>("relic-offer-status");
            var shopClose = root.Q<Button>("shop-close-btn");
            if (shopClose != null) shopClose.clicked += () => { GameAudioManager.PlayUiClick(); shopOpen = false; HideTooltip(); };
            buyRelicBtn = root.Q<Button>("buy-relic-btn");
            if (buyRelicBtn != null)
            {
                buyRelicBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    if (this.net != null) this.net.RequestBuyRelic();
                };
            }
            if (relicOffer != null)
            {
                relicOffer.RegisterCallback<PointerEnterEvent>(_ => OpenRelicOfferTooltip(relicOffer));
                relicOffer.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredRelicOffer) HideTooltip(); });
            }
        }

        void InitMasterShopServices(VisualElement root)
        {
            if (baseShopGrid?.parent == null) return;
            var footerRow = root?.Q("shop-footer-row");
            masterShopSection = new VisualElement { name = "master-shop-services" };
            if (footerRow != null)
            {
                masterShopSection.AddToClassList("shop-master-section");
            }
            else
            {
                var divider = new VisualElement { pickingMode = PickingMode.Ignore };
                divider.AddToClassList("popover-divider");
                masterShopSection.Add(divider);
            }

            var heading = new Label("УСЛУГИ МАСТЕРА") { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("shop-section-title");
            masterShopSection.Add(heading);

            var row = new VisualElement();
            row.AddToClassList("shop-master-row");

            masterSealCard = CreateMasterServiceCard(
                "shop-buy-master-seal", "+1 Командная Печать",
                RoundState.MasterSealShopCost, "Hud/cmd_seal_4",
                isRefresh: false, out masterSealCostLabel);
            masterRefreshCard = CreateMasterServiceCard(
                "shop-refresh-master-seals", "Обновить КД печатей",
                RoundState.MasterRefreshSealsCost, "Hud/master_resonator",
                isRefresh: true, out masterRefreshCostLabel);
            masterRefreshCard.AddToClassList("row-end");

            row.Add(masterSealCard);
            row.Add(masterRefreshCard);
            masterShopSection.Add(row);

            if (footerRow != null)
                footerRow.Insert(0, masterShopSection);
            else
                baseShopGrid.parent.Insert(baseShopGrid.parent.IndexOf(baseShopGrid) + 1, masterShopSection);
        }

        VisualElement CreateMasterServiceCard(string elementName, string titleText, int baseCost, string iconPath, bool isRefresh, out Label costLabel)
        {
            var card = new VisualElement { name = elementName };
            card.AddToClassList("shop-item-card");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("shop-item-icon");
            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);

            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("shop-item-texts");
            var title = new Label(titleText) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shop-item-name");
            costLabel = new Label($"{baseCost:N0}") { pickingMode = PickingMode.Ignore };
            costLabel.AddToClassList("shop-item-cost");
            texts.Add(title);
            texts.Add(costLabel);

            card.Add(icon);
            card.Add(texts);

            card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 && e.button != 1) return;
                e.StopPropagation();
                GameAudioManager.PlayUiClick();
                if (this.net != null)
                {
                    if (isRefresh) this.net.RequestRefreshMasterSeals();
                    else this.net.RequestBuyMasterSeal();
                }
            });
            card.RegisterCallback<PointerEnterEvent>(_ => OpenMasterServiceTooltip(card, isRefresh));
            card.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
            return card;
        }

        ItemSlotView CreateItemSlotView(int slotIndex)
        {
            bool isStash = slotIndex >= ItemCatalog.MainSlotCount;
            var slotRoot = new VisualElement();
            slotRoot.AddToClassList("item-slot");
            if (isStash) slotRoot.AddToClassList("stash-slot");

            var progress = new AbilityProgress();
            var cd = new Label { pickingMode = PickingMode.Ignore };
            cd.AddToClassList("cooldown");
            var charges = new Label { pickingMode = PickingMode.Ignore };
            charges.AddToClassList("item-charges");

            Label keycap = null;
            if (!isStash)
            {
                keycap = new Label(FormatItemKey(slotIndex)) { pickingMode = PickingMode.Ignore };
                keycap.AddToClassList("keycap");
            }

            slotRoot.Add(progress);
            HudChrome.AttachSocketOverlay(slotRoot);
            slotRoot.Add(cd);
            if (keycap != null) slotRoot.Add(keycap);
            slotRoot.Add(charges);

            var view = new ItemSlotView
            {
                Root = slotRoot,
                Progress = progress,
                Keycap = keycap,
                Cooldown = cd,
                Charges = charges,
                SlotIndex = slotIndex,
            };

            slotRoot.RegisterCallback<PointerDownEvent>(e =>
            {
                if (IsReadOnlyInspect) return;
                if (e.button == 0)
                {
                    e.StopPropagation();
                    CloseItemContextMenu();
                    if (economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty && !IsItemConcealed(economyHero, slotIndex))
                    {
                        if (!isStash && economyHero == ownHero && ownHeroIllusionSkillForbid && playerInput != null)
                        {
                            playerInput.ClickItemSlot(slotIndex);
                            return;
                        }
                        ClearItemDragVisuals();
                        dragItemSlot = slotIndex;
                        dropTargetSlot = -1;
                        draggingItem = false;
                        dragStartPanel = e.position;
                        dragItemCapturer = slotRoot;
                        capturedPointerId = e.pointerId;
                        slotRoot.CapturePointer(e.pointerId);
                    }
                    else if (!isStash && playerInput != null)
                    {
                        playerInput.ClickItemSlot(slotIndex);
                    }
                }
                else if (e.button == 1)
                {
                    e.StopPropagation();
                    CancelItemDrag(slotRoot, e.pointerId);
                    if (economyHero != null && IsItemConcealed(economyHero, slotIndex))
                    {
                        CloseItemContextMenu();
                        return;
                    }
                    if (e.shiftKey && economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty)
                    {
                        CloseItemContextMenu();
                        if (world != null && world.GetSellRefund(economyHero, slotIndex) > 0)
                        {
                            GameAudioManager.PlayUiClick();
                            net?.RequestSellItem(slotIndex);
                        }
                        else if (ItemCatalog.IsDroppable(economyHero.Inventory[slotIndex].Id)
                            && (!isStash || (world != null && world.IsInOwnBase(economyHero))))
                        {
                            GameAudioManager.PlayUiClick();
                            net?.RequestDiscardItem(slotIndex);
                        }
                        return;
                    }
                    ToggleItemContextMenu(slotIndex, slotRoot);
                }
            });

            slotRoot.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (dragItemSlot != slotIndex) return;
                if ((e.pressedButtons & 1) == 0 || (economyHero != null && IsItemConcealed(economyHero, slotIndex)))
                {
                    CancelItemDrag(slotRoot, e.pointerId);
                    return;
                }
                Vector2 cur = e.position;
                if (!draggingItem && (cur - dragStartPanel).sqrMagnitude >= 36f)
                {
                    draggingItem = true;
                    HideTooltip();
                    if (itemDragGhost != null && economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty)
                    {
                        var tex = IsItemConcealed(economyHero, slotIndex)
                            ? null
                            : (economyHero == ownHero && ownHeroIllusionDisguiseIcon != null
                                ? ownHeroIllusionDisguiseIcon
                                : ItemVisual.IconOf(economyHero.Inventory[slotIndex].Id));
                        itemDragGhost.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                        HudChrome.SetDisplay(itemDragGhost, DisplayStyle.Flex);
                    }
                    if (stashPanel != null && world != null && economyHero != null && world.IsInOwnBase(economyHero))
                    {
                        HudChrome.SetDisplay(stashPanel, DisplayStyle.Flex);
                        UpdateStashDockShift(true);
                    }
                    HighlightCombineCandidates(slotIndex);
                    if (playerInput != null && economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty)
                        playerInput.DraggingShareableItem = ItemCatalog.IsShareable(economyHero.Inventory[slotIndex].Id);
                }
                if (draggingItem)
                {
                    UpdateDragGhostAndDropTarget(cur);
                    e.StopPropagation();
                }
            });

            slotRoot.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button == 0 || dragItemSlot != slotIndex)
                {
                    if (slotRoot.HasPointerCapture(e.pointerId))
                        slotRoot.ReleasePointer(e.pointerId);
                    if (dragItemCapturer == slotRoot && capturedPointerId == e.pointerId)
                    {
                        dragItemCapturer = null;
                        capturedPointerId = -1;
                    }
                }
                if (e.button != 0 || dragItemSlot != slotIndex) return;
                e.StopPropagation();
                bool wasDragging = draggingItem;
                int target = wasDragging ? FindItemSlotAt(e.position) : -1;
                int allyTarget = wasDragging && target < 0 ? dropAllyUnitId : -1;
                CancelItemDrag(slotRoot, e.pointerId);
                if (wasDragging)
                {
                    if (target >= 0 && target != slotIndex && net != null)
                    {
                        if (!e.shiftKey && world != null && economyHero != null
                            && world.CanCombineItemSlots(economyHero, slotIndex, target, out _, out _))
                        {
                            GameAudioManager.PlayUiClick();
                            net.RequestCombineItems(slotIndex, target);
                        }
                        else
                        {
                            net.RequestSwapItemSlots(slotIndex, target);
                        }
                    }
                    else if (target < 0 && allyTarget >= 0 && world != null && economyHero != null)
                    {
                        var allyUnit = world.GetUnit(allyTarget);
                        if (world.CanTransferItem(economyHero, slotIndex, allyUnit, out var failReason, wholeStack: e.shiftKey))
                        {
                            GameAudioManager.PlayUiClick();
                            net?.RequestTransferItem(slotIndex, allyTarget, wholeStack: e.shiftKey);
                        }
                        else
                        {
                            NotifySlotRejected(-1, FormatTransferFailToast(failReason));
                        }
                    }
                    else if (target < 0 && shopOpen && relicShopPanel != null && relicShopPanel.worldBound.Contains(e.position)
                        && world != null && economyHero != null && world.GetSellRefund(economyHero, slotIndex) > 0)
                    {
                        GameAudioManager.PlayUiClick();
                        net?.RequestSellItem(slotIndex);
                    }
                }
                else if (!isStash && playerInput != null)
                {
                    playerInput.ClickItemSlot(slotIndex);
                }
            });

            slotRoot.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (dragItemCapturer == slotRoot)
                {
                    dragItemCapturer = null;
                    capturedPointerId = -1;
                }
                if (dragItemSlot == slotIndex) ClearItemDragVisuals();
            });

            slotRoot.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (draggingItem) return;
                if (!isStash && !IsReadOnlyInspect && playerInput != null) playerInput.HoveredItemSlot = slotIndex;
                OpenItemTooltip(slotIndex, slotRoot);
            });
            slotRoot.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!isStash && playerInput != null && playerInput.HoveredItemSlot == slotIndex)
                    playerInput.HoveredItemSlot = -1;
                if (hoveredItemSlot == slotIndex) HideTooltip();
            });
            return view;
        }

        void UpdateDragGhostAndDropTarget(Vector2 panelPos)
        {
            lastDragPanelPos = panelPos;
            if (itemDragGhost != null && hudRoot != null)
            {
                var rb = hudRoot.worldBound;
                itemDragGhost.style.left = panelPos.x - rb.xMin - 24f;
                itemDragGhost.style.top = panelPos.y - rb.yMin - 17f;
            }
            int nextTarget = FindItemSlotAt(panelPos);
            if (nextTarget == dragItemSlot) nextTarget = -1;
            ItemSynthesisRecipe combineRecipe = default;
            bool canCombineTarget = nextTarget >= 0 && world != null && economyHero != null && dragItemSlot >= 0
                && !IsItemConcealed(economyHero, dragItemSlot) && !IsItemConcealed(economyHero, nextTarget)
                && world.CanCombineItemSlots(economyHero, dragItemSlot, nextTarget, out combineRecipe, out _);
            if (nextTarget != dropTargetSlot)
            {
                if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
                {
                    HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-hot", false);
                    HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-combine", false);
                }
                dropTargetSlot = nextTarget;
                if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
                {
                    HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-hot", !canCombineTarget);
                    HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-combine", canCombineTarget);
                }
            }
            if (canCombineTarget)
            {
                ClearAllyDropTarget();
                if (itemDragHint != null)
                {
                    itemDragHint.text = $"Синтез → {ItemVisual.TitleOf(combineRecipe.Result)}";
                    HudChrome.SetClass(itemDragHint, "valid", true);
                    HudChrome.SetClass(itemDragHint, "invalid", false);
                    HudChrome.SetDisplay(itemDragHint, DisplayStyle.Flex);
                }
                return;
            }
            UpdateAllyDropTarget(panelPos);
        }

        void HighlightCombineCandidates(int sourceSlot)
        {
            if (world == null || economyHero == null || !world.CanUseItemSynthesis(economyHero)) return;
            for (int i = 0; i < itemSlotViews.Length; i++)
            {
                var v = itemSlotViews[i];
                if (v == null) continue;
                bool match = i != sourceSlot && !IsItemConcealed(economyHero, sourceSlot) && !IsItemConcealed(economyHero, i)
                    && world.CanCombineItemSlots(economyHero, sourceSlot, i, out _, out _);
                HudChrome.SetClass(v.Root, "combine-candidate", match);
            }
        }

        void UpdateAllyDropTarget(Vector2 panelPos)
        {
            if (dropTargetSlot >= 0 || !draggingItem || dragItemSlot < 0 || world == null || economyHero == null || IsReadOnlyInspect)
            {
                ClearAllyDropTarget();
                return;
            }

            int nextAlly = topBar != null ? topBar.FindAllyUnitAt(panelPos, economyHero) : -1;
            bool fromTopBar = nextAlly >= 0;
            if (!fromTopBar)
            {
                bool overShop = shopOpen && relicShopPanel != null && relicShopPanel.worldBound.Contains(panelPos);
                if (!overShop && Mouse.current != null && playerInput != null)
                    nextAlly = playerInput.PickAllyHeroUnderScreenPos(world, economyHero, Mouse.current.position.ReadValue());
            }

            if (nextAlly < 0)
            {
                ClearAllyDropTarget();
                return;
            }

            var allyUnit = world.GetUnit(nextAlly);
            var kb = Keyboard.current;
            bool wholeStack = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            bool valid = world.CanTransferItem(economyHero, dragItemSlot, allyUnit, out var failReason, wholeStack: wholeStack);

            if (dropAllyUnitId >= 0 && !dropAllyFromTopBar && (fromTopBar || nextAlly != dropAllyUnitId))
                unitViews?.ClearHoveredUnit();

            dropAllyUnitId = nextAlly;
            dropAllyValid = valid;
            dropAllyFromTopBar = fromTopBar;
            topBar?.SetItemDropHighlight(fromTopBar ? nextAlly : -1, valid);

            if (!fromTopBar)
            {
                if (unitViews == null) unitViews = UnityEngine.Object.FindFirstObjectByType<UnitViews>();
                unitViews?.SetHoveredUnit(nextAlly, valid
                    ? new Color(0.32f, 0.94f, 0.56f, 1f)
                    : new Color(0.95f, 0.34f, 0.36f, 1f));
            }

            if (itemDragHint != null)
            {
                string shortName = allyUnit != null ? HeroVisual.For(allyUnit.Loadout).ShortName : "";
                var srcSlot = economyHero.Inventory[dragItemSlot];
                int pack = Math.Max(1, (int)ItemCatalog.InitialCharges(srcSlot.Id));
                bool stackNote = wholeStack && ItemCatalog.IsStackable(srcSlot.Id) && srcSlot.Charges > pack;
                itemDragHint.text = valid
                    ? (stackNote ? $"→ {shortName} (весь стак)" : $"→ {shortName}")
                    : FormatTransferFailShort(failReason);
                HudChrome.SetClass(itemDragHint, "valid", valid);
                HudChrome.SetClass(itemDragHint, "invalid", !valid);
                HudChrome.SetDisplay(itemDragHint, DisplayStyle.Flex);
            }
        }

        void ClearAllyDropTarget()
        {
            if (dropAllyUnitId >= 0)
            {
                topBar?.SetItemDropHighlight(-1, false);
                if (!dropAllyFromTopBar) unitViews?.ClearHoveredUnit();
                dropAllyUnitId = -1;
                dropAllyValid = false;
                dropAllyFromTopBar = false;
            }
            HudChrome.SetDisplay(itemDragHint, DisplayStyle.None);
        }

        int FindItemSlotAt(Vector2 panelPos)
        {
            for (int i = 0; i < itemSlotViews.Length; i++)
            {
                var v = itemSlotViews[i];
                if (v == null || v.Root.resolvedStyle.display == DisplayStyle.None) continue;
                if (v.Root.worldBound.Contains(panelPos)) return i;
            }
            return -1;
        }

        void CancelItemDrag(VisualElement capturer, int pointerId)
        {
            if (capturer != null && capturer.HasPointerCapture(pointerId))
                capturer.ReleasePointer(pointerId);
            ClearItemDragVisuals();
        }

        void ClearItemDragVisuals()
        {
            var capturer = dragItemCapturer;
            int ptrId = capturedPointerId;
            dragItemCapturer = null;
            capturedPointerId = -1;
            dragItemSlot = -1;
            draggingItem = false;
            if (playerInput != null) playerInput.DraggingShareableItem = false;
            if (capturer != null && ptrId >= 0 && capturer.HasPointerCapture(ptrId))
                capturer.ReleasePointer(ptrId);
            if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
            {
                HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-hot", false);
                HudChrome.SetClass(itemSlotViews[dropTargetSlot]?.Root, "drop-combine", false);
            }
            for (int i = 0; i < itemSlotViews.Length; i++)
                HudChrome.SetClass(itemSlotViews[i]?.Root, "combine-candidate", false);
            dropTargetSlot = -1;
            ClearAllyDropTarget();
            HudChrome.SetDisplay(itemDragGhost, DisplayStyle.None);
        }

        bool IsItemConcealed(Unit hero, int slot) =>
            slot >= 0 && slot < ItemCatalog.MainSlotCount && HudPerception.InventoryEffect(ownHero, hero) != null;

        void UpdateEconomy(Simulation world, Unit hero, bool readOnly = false)
        {
            economyHero = hero;
            if (economyCard == null) return;
            if (world == null || hero == null)
            {
                if (itemShakeActiveMask != 0u)
                {
                    for (int s = 0; s < itemSlotViews.Length; s++)
                        if (itemSlotViews[s] != null) itemSlotViews[s].Root.style.translate = StyleKeyword.Null;
                    itemShakeActiveMask = 0u;
                }
                HudChrome.SetDisplay(economyCard, DisplayStyle.None);
                HudChrome.SetDisplay(stashDock, DisplayStyle.None);
                HudChrome.SetDisplay(stashPanel, DisplayStyle.None);
                HudChrome.SetDisplay(grailToggleBtn, DisplayStyle.None);
                HudChrome.SetDisplay(talentToggleBtn, DisplayStyle.None);
                HudChrome.SetDisplay(blackMarketBtn, DisplayStyle.None);
                HudChrome.SetDisplay(holyGrailBoard, DisplayStyle.None);
                HudChrome.SetDisplay(relicShopPanel, DisplayStyle.None);
                shopOpen = false;
                grailOpen = false;
                stashOpen = false;
                ResetStashDockShift();
                CloseItemContextMenu();
                ClearItemDragVisuals();
                return;
            }

            HudChrome.SetDisplay(economyCard, DisplayStyle.Flex);

            if (readOnly)
            {
                shopOpen = false;
                grailOpen = false;
                stashOpen = false;
                ResetStashDockShift();
                CloseItemContextMenu();
                ClearItemDragVisuals();
                bool showEnemyGold = ownHero != null && ownHero.CanSeeEnemyGold && hero.Team != ownHero.Team;
                HudChrome.SetDisplay(goldLabel, showEnemyGold ? DisplayStyle.Flex : DisplayStyle.None);
                if (showEnemyGold && hero.Gold != shownGold)
                {
                    shownGold = hero.Gold;
                    if (goldLabel != null) goldLabel.text = $"{hero.Gold:N0}";
                }
                HudChrome.SetDisplay(shopZoneLabel, DisplayStyle.None);
                HudChrome.SetDisplay(shopToggleBtn, DisplayStyle.None);
                HudChrome.SetDisplay(grailToggleBtn, DisplayStyle.None);
                HudChrome.SetDisplay(talentToggleBtn, DisplayStyle.None);
                HudChrome.SetDisplay(blackMarketBtn, DisplayStyle.None);
                HudChrome.SetDisplay(stashDock, DisplayStyle.None);
                HudChrome.SetDisplay(stashPanel, DisplayStyle.None);
                HudChrome.SetDisplay(holyGrailBoard, DisplayStyle.None);
                HudChrome.SetDisplay(relicShopPanel, DisplayStyle.None);
            }
            else
            {
                HudChrome.SetDisplay(goldLabel, DisplayStyle.Flex);
                HudChrome.SetDisplay(shopZoneLabel, DisplayStyle.Flex);
                HudChrome.SetDisplay(shopToggleBtn, DisplayStyle.Flex);
                HudChrome.SetDisplay(grailToggleBtn, DisplayStyle.Flex);
                HudChrome.SetDisplay(talentToggleBtn, DisplayStyle.Flex);
                HudChrome.SetDisplay(stashDock, DisplayStyle.Flex);

                if (hero.Gold != shownGold)
                {
                    shownGold = hero.Gold;
                    if (goldLabel != null) goldLabel.text = $"{hero.Gold:N0}";
                }
                if (dragItemSlot >= 0 && IsItemConcealed(hero, dragItemSlot))
                    ClearItemDragVisuals();
                else if (draggingItem)
                {
                    if (dragItemSlot < 0 || dragItemSlot >= ItemCatalog.TotalSlotCount || hero.Inventory[dragItemSlot].IsEmpty)
                        ClearItemDragVisuals();
                    else
                        UpdateAllyDropTarget(lastDragPanelPos);
                }
            }

            bool inOwnBase = !readOnly && world.IsInOwnBase(hero);
            bool inEnemyBase = !readOnly && !inOwnBase && world.IsInEnemyBase(hero);
            bool inBaseShop = inOwnBase || inEnemyBase;
            if (!readOnly)
            {
                string zoneTag = world.Rounds.UniversalShop ? "ВСЕ"
                    : inOwnBase ? "БАЗА"
                    : inEnemyBase ? "ЧУЖАЯ"
                    : "×1.5";
                if (zoneTag != shownShopZone && shopZoneLabel != null)
                {
                    shownShopZone = zoneTag;
                    shopZoneLabel.text = zoneTag;
                    HudChrome.SetClass(shopZoneLabel, "enemy", inEnemyBase);
                    HudChrome.SetClass(shopZoneLabel, "remote", !inBaseShop && !world.Rounds.UniversalShop);
                }
            }

            int stashCount = 0;
            var inventoryEffect = HudPerception.InventoryEffect(ownHero, hero);
            bool hidden = inventoryEffect != null;
            if (hidden && hoveredItemSlot >= 0 && hoveredItemSlot < ItemCatalog.MainSlotCount) HideTooltip();
            int slotLimit = readOnly ? ItemCatalog.MainSlotCount : ItemCatalog.TotalSlotCount;
            float itemNow = Time.unscaledTime;
            for (int i = 0; i < slotLimit; i++)
            {
                var view = itemSlotViews[i];
                if (view == null) continue;
                var item = DisplayedItemSlot(hero, i);
                if (i >= ItemCatalog.MainSlotCount && !item.IsEmpty) stashCount++;

                bool concealedSlot = hidden && i < ItemCatalog.MainSlotCount;
                var shownId = concealedSlot ? ItemId.None : item.Id;
                bool disguiseItemSlot = !readOnly && hero == ownHero && !concealedSlot && !item.IsEmpty && ownHeroIllusionDisguiseIcon != null;
                var desiredTex = disguiseItemSlot ? ownHeroIllusionDisguiseIcon : ItemVisual.IconOf(shownId);
                if (shownId != view.ShownId || desiredTex != view.ShownIcon)
                {
                    view.ShownId = shownId;
                    view.ShownIcon = desiredTex;
                    view.Root.style.backgroundImage = desiredTex != null
                        ? new StyleBackground(desiredTex)
                        : new StyleBackground(StyleKeyword.None);
                    if (draggingItem && dragItemSlot == i && itemDragGhost != null)
                        itemDragGhost.style.backgroundImage = view.Root.style.backgroundImage;
                    if (hoveredItemSlot == i && item.IsEmpty) HideTooltip();
                }

                ushort count = HudPerception.ItemCount(world, inventoryEffect, i, item);
                if (count != view.ShownCharges)
                {
                    view.ShownCharges = count;
                    view.Charges.text = count > 0 ? FormatWholeInt(count) : "";
                    HudChrome.SetDisplay(view.Charges, count > 0);
                }

                bool duelItemLocked = !concealedSlot && !item.IsEmpty && !inspectedHeroFogged && world != null && world.IsItemLockedInDuel(hero, item);
                BatRecastModifier batRecast = null;
                float cdRem = (restrictEnemyItems || concealedSlot) ? 0f : ItemVisual.DisplayedCooldown(hero, item, out batRecast);
                bool batRecastReady = !concealedSlot && !duelItemLocked && batRecast != null && batRecast.CanRecastNow;
                float cdTotal = concealedSlot ? 0f
                    : batRecast != null && batRecast.LockoutRemaining > 0f
                        ? ItemCatalog.BatGuardRecastLockout : item.IsEmpty ? 0f : ItemCatalog.BaseCooldown(item.Id);
                float cdFrac = duelItemLocked ? 1f : cdRem > 0f ? (cdTotal > 0f ? Mathf.Clamp01(cdRem / cdTotal) : 1f) : 0f;
                view.Progress.SetProgress(cdFrac, -1f, -1f);

                int cdKey = duelItemLocked ? -999
                    : cdRem >= 1f ? 100000 + Mathf.CeilToInt(cdRem)
                    : cdRem > 0f ? Mathf.Max(1, Mathf.RoundToInt(cdRem * 10f)) : 0;
                if (cdKey != view.ShownCdKey)
                {
                    view.ShownCdKey = cdKey;
                    string cdText = duelItemLocked ? "БЛОК"
                        : cdRem >= 1f ? FormatWholeInt(Mathf.CeilToInt(cdRem))
                        : cdRem > 0f ? FormatTenths(cdRem) : "";
                    if (cdText != view.ShownCd)
                    {
                        view.ShownCd = cdText;
                        view.Cooldown.text = cdText;
                    }
                }

                if (i < ItemCatalog.MainSlotCount)
                    HudChrome.SetDisplay(view.Keycap, !readOnly);

                bool mutedItem = !concealedSlot && !inspectedHeroFogged && !item.IsEmpty && ItemCatalog.IsActive(item.Id) && i < ItemCatalog.MainSlotCount && hero.IsSilenced;
                HudChrome.SetClass(view.Root, "filled", !item.IsEmpty);
                HudChrome.SetClass(view.Root, "mega-item", !concealedSlot && !item.IsEmpty && ItemCatalog.IsMegaItem(item.Id));
                HudChrome.SetClass(view.Root, "active-item", !concealedSlot && !readOnly && !mutedItem && !duelItemLocked && !item.IsEmpty && ItemCatalog.IsActive(item.Id) && i < ItemCatalog.MainSlotCount);
                HudChrome.SetClass(view.Root, "cooling", cdRem > 0f || duelItemLocked);
                HudChrome.SetClass(view.Root, "silenced", mutedItem);
                HudChrome.SetClass(view.Root, "armed", !readOnly && i < ItemCatalog.MainSlotCount
                    && ((playerInput != null && playerInput.ArmedItemSlot == i) || batRecastReady));
                HudChrome.SetClass(view.Root, "menu-open", !readOnly && contextMenuSlot == i);
                bool itemGrace = disguiseItemSlot && i < ItemCatalog.MainSlotCount && ownHeroIllusionSkillGrace;
                bool itemForbid = disguiseItemSlot && i < ItemCatalog.MainSlotCount && ownHeroIllusionSkillForbid;
                HudChrome.SetClass(view.Root, "illusion-skill-grace", itemGrace);
                HudChrome.SetClass(view.Root, "illusion-skill-forbid", itemForbid);
                uint itemBit = (uint)i < 32u ? (1u << i) : 0u;
                if (itemForbid)
                {
                    float jx = Mathf.Sin(itemNow * 46f + (i + 7) * 2.1f) * 1.45f;
                    float jy = Mathf.Cos(itemNow * 39f + (i + 7) * 1.7f) * 1.05f;
                    view.Root.style.translate = new Translate(jx, jy);
                    itemShakeActiveMask |= itemBit;
                }
                else if (itemBit != 0u && (itemShakeActiveMask & itemBit) != 0u)
                {
                    itemShakeActiveMask &= ~itemBit;
                    view.Root.style.translate = StyleKeyword.Null;
                }
            }

            UpdateItemContextMenu(world, hero, readOnly);

            if (readOnly) return;

            bool anyStash = stashCount > 0;
            shownStashCount = stashCount;
            if (!anyStash) stashOpen = false;
            bool showStash = (stashOpen && anyStash) || (draggingItem && inOwnBase);
            SetDisplay(stashPanel, showStash ? DisplayStyle.Flex : DisplayStyle.None);
            if (!showStash)
            {
                if (hoveredItemSlot >= ItemCatalog.MainSlotCount) HideTooltip();
                if (contextMenuSlot >= ItemCatalog.MainSlotCount) CloseItemContextMenu();
            }

            bool canTransfer = anyStash && inOwnBase;
            int stashUiSig = (stashCount << 3) | (showStash ? 4 : 0) | (inOwnBase ? 2 : 0) | (anyStash ? 1 : 0);
            if (stashUiSig != shownStashUiSig)
            {
                shownStashUiSig = stashUiSig;
                nextStashPulseTime = 0f;
                if (stashToggleBtn != null)
                {
                    stashToggleBtn.SetEnabled(anyStash);
                    HudChrome.SetClass(stashToggleBtn, "has-items", anyStash);
                    HudChrome.SetClass(stashToggleBtn, "open", showStash);
                    HudChrome.SetClass(stashToggleBtn, "can-transfer", canTransfer);
                    stashToggleBtn.tooltip = !anyStash
                        ? (inOwnBase ? "Тайник пуст (на своей базе можно перетащить предмет из инвентаря)" : "Тайник пуст")
                        : showStash ? "Закрыть тайник"
                        : inOwnBase ? $"Открыть тайник (предметов: {stashCount} · можно забрать на базе)"
                        : $"Открыть тайник (предметов: {stashCount} · забрать можно только на своей базе)";
                }
                SetLabelText(stashToggleArrow, showStash ? "‹" : "›");
                SetLabelText(stashToggleCount, anyStash ? FormatWholeInt(stashCount) : "");
            }

            if (stashTabChrome != null)
            {
                stashTabChrome.SetState(anyStash, showStash, canTransfer, stashToggleHovered && anyStash);
                if (!anyStash || showStash)
                {
                    nextStashPulseTime = 0f;
                    stashTabChrome.SetPulse(!anyStash ? 0f : 0.56f);
                }
                else
                {
                    float now = Time.unscaledTime;
                    if (now >= nextStashPulseTime)
                    {
                        nextStashPulseTime = now + (1f / 24f);
                        float glowAlpha = (canTransfer ? 0.56f : 0.44f) + (canTransfer ? 0.44f : 0.50f) * (0.5f + 0.5f * Mathf.Sin(now * 3.5f));
                        glowAlpha = Mathf.Round(glowAlpha * 50f) * 0.02f;
                        stashTabChrome.SetPulse(glowAlpha);
                    }
                }
            }

            int transferState = (canTransfer ? 2 : 0) | (inOwnBase ? 1 : 0);
            if (stashTransferBtn != null && transferState != shownStashTransferState)
            {
                shownStashTransferState = transferState;
                stashTransferBtn.SetEnabled(canTransfer);
                HudChrome.SetClass(stashTransferBtn, "ready", canTransfer);
                stashTransferBtn.text = inOwnBase ? "ЗАБРАТЬ" : "ЗАБРАТЬ (НА БАЗЕ)";
            }

            UpdateStashDockShift(showStash);

            bool canBlackMarket = BlackMarketPanel.CanOwnHeroUse(world, hero);
            HudChrome.SetClass(rightTopActions, "has-market", canBlackMarket);
            if (blackMarketBtn != null)
            {
                HudChrome.SetDisplay(blackMarketBtn, canBlackMarket);
                if (canBlackMarket)
                {
                    bool directDuelBm = world.IsDuelDirectBlackMarketOpen(hero);
                    var bm = world.Rounds.BlackMarket;
                    int bmSec = directDuelBm ? -2 : (bm.Open ? Mathf.Max(0, Mathf.CeilToInt(bm.Remaining)) : 0);
                    bool bmHighlight = directDuelBm || bm.Open;
                    if (bmSec != shownBmSec || bmHighlight != shownBmOpen)
                    {
                        shownBmSec = bmSec;
                        shownBmOpen = bmHighlight;
                        blackMarketBtn.text = directDuelBm ? "Ч. Рынок" : (bm.Open ? $"Рынок {bmSec}с" : "Рынок");
                        blackMarketBtn.tooltip = directDuelBm
                            ? "Чёрный рынок дуэли (Мастер Кирицугу) · прямая покупка без ставок на время выбора"
                            : "Чёрный рынок Кирицугу";
                    }
                    HudChrome.SetClass(blackMarketBtn, "highlight", bmHighlight);
                }
            }

            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            bool hasRelic = relicId != ItemId.None && hero.HasItem(relicId);
            int relicCost = world.GetHeroRelicCost(hero);
            bool hasRelicSlot = relicId != ItemId.None && world.CanReceiveItem(hero, relicId, projected: false, allowStash: inOwnBase);
            bool canBuyRelic = relicId != ItemId.None && !hasRelic && inBaseShop && hero.Gold >= relicCost && hasRelicSlot;

            HudChrome.SetClass(shopToggleBtn, "highlight", canBuyRelic);
            HudChrome.SetClass(shopToggleBtn, "open", shopOpen);

            if (hero.GrailShards != shownGrailShards)
            {
                shownGrailShards = hero.GrailShards;
                if (grailToggleBtn != null)
                    grailToggleBtn.text = hero.GrailShards > 0 ? $"Грааль · {hero.GrailShards}" : "Грааль";
                if (grailShardsLabel != null)
                    grailShardsLabel.text = $"осколки: {hero.GrailShards}";
            }
            HudChrome.SetClass(grailToggleBtn, "highlight", hero.GrailShards > 0);
            HudChrome.SetClass(grailToggleBtn, "open", grailOpen);

            if (talentToggleBtn != null)
            {
                int totalTalentCurrency = TalentCatalog.SpendableTalentCurrency(hero);
                bool talentUnlockable = TalentCatalog.HasAnyUnlockable(world, hero);
                if (totalTalentCurrency != shownTalentCurrency || talentUnlockable != shownTalentUnlockable)
                {
                    shownTalentCurrency = totalTalentCurrency;
                    shownTalentUnlockable = talentUnlockable;
                    talentToggleBtn.text = totalTalentCurrency > 0 ? $"Таланты · {totalTalentCurrency}" : "Таланты";
                    HudChrome.SetClass(talentToggleBtn, "highlight", talentUnlockable);
                }
                HudChrome.SetClass(talentToggleBtn, "open", isTalentTreeOpen?.Invoke() == true);
            }

            SetDisplay(holyGrailBoard, grailOpen ? DisplayStyle.Flex : DisplayStyle.None);
            if (holyGrailBoard != null && grailOpen)
            {
                for (int b = 1; b <= RoundState.GrailBoonCount; b++)
                {
                    var card = grailBoonCards[b - 1];
                    var stateLbl = grailBoonStates[b - 1];
                    if (card == null) continue;
                    bool used = hero.HasGrailBoon(b);
                    bool avail = !used && hero.GrailShards > 0;
                    int stateCode = used ? 2 : avail ? 1 : 0;
                    if (stateCode != shownGrailBoonStates[b - 1])
                    {
                        shownGrailBoonStates[b - 1] = stateCode;
                        HudChrome.SetClass(card, "used", used);
                        HudChrome.SetClass(card, "available", avail);
                        HudChrome.SetClass(card, "locked", !used && !avail);
                        if (stateLbl != null)
                            stateLbl.text = used ? "ВЗЯТО" : avail ? "ВЫБРАТЬ" : "1 ОСК.";
                    }
                }
            }

            SetDisplay(relicShopPanel, shopOpen ? DisplayStyle.Flex : DisplayStyle.None);
            if (relicShopPanel != null && shopOpen)
            {
                int baseHeaderState = inOwnBase ? 2 : inEnemyBase ? 1 : 0;
                if (baseShopHeader != null && baseHeaderState != shownBaseShopHeaderState)
                {
                    shownBaseShopHeaderState = baseHeaderState;
                    baseShopHeader.text = baseHeaderState switch
                    {
                        2 => "на базе — доступна",
                        1 => "чужая база — 1× (без тайника)",
                        _ => "вне базы — расходники ×1.5",
                    };
                    HudChrome.SetClass(baseShopHeader, "in-base", inBaseShop);
                    HudChrome.SetClass(baseShopHeader, "away", !inBaseShop);
                }
                for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
                {
                    var card = baseShopCards[i];
                    if (card == null) continue;
                    var itemId = ItemCatalog.BaseShopItems[i];
                    int itemCost = world.GetBaseShopItemCost(hero, itemId);
                    bool isRemotePrice = !inBaseShop && ItemCatalog.IsBuyableAnywhere(itemId);
                    bool inStock = true;
                    if (ItemCatalog.HasShopStock(itemId))
                    {
                        int stock = world.GetShopItemStock(hero.Team, itemId, out int maxStock, out float restockRem);
                        inStock = stock > 0;
                        int restockSec = stock < maxStock ? Mathf.Max(1, Mathf.CeilToInt(restockRem)) : 0;
                        int stockKey = (itemCost << 13) ^ (stock << 7) ^ (restockSec << 1) ^ (isRemotePrice ? 1 : 0);
                        if (stockKey != shownShopStockKey[i])
                        {
                            shownShopStockKey[i] = stockKey;
                            if (baseShopCostLabels[i] != null)
                            {
                                baseShopCostLabels[i].text = isRemotePrice ? $"{itemCost:N0} ×1.5" : $"{itemCost:N0}";
                                HudChrome.SetClass(baseShopCostLabels[i], "remote-price", isRemotePrice);
                            }
                            var stockLbl = baseShopStockLabels[i];
                            if (stockLbl != null)
                            {
                                stockLbl.text = $"{stock}/{maxStock}";
                                HudChrome.SetDisplay(stockLbl, DisplayStyle.Flex);
                                HudChrome.SetClass(stockLbl, "empty", stock <= 0);
                            }
                            var restockLbl = baseShopRestockLabels[i];
                            if (restockLbl != null)
                            {
                                bool showTimer = restockSec > 0;
                                HudChrome.SetDisplay(restockLbl, showTimer ? DisplayStyle.Flex : DisplayStyle.None);
                                if (showTimer)
                                {
                                    restockLbl.text = $"{restockSec}с";
                                    HudChrome.SetClass(restockLbl, "partial", stock > 0);
                                }
                            }
                        }
                    }
                    else
                    {
                        int costKey = (itemCost << 1) ^ (isRemotePrice ? 1 : 0);
                        if (costKey != shownShopStockKey[i] && baseShopCostLabels[i] != null)
                        {
                            shownShopStockKey[i] = costKey;
                            baseShopCostLabels[i].text = isRemotePrice ? $"{itemCost:N0} ×1.5" : $"{itemCost:N0}";
                            HudChrome.SetClass(baseShopCostLabels[i], "remote-price", isRemotePrice);
                        }
                    }
                    bool hasRoom = world.CanReceiveItem(hero, itemId, projected: false, allowStash: inOwnBase);
                    bool canBuy = inStock && (inBaseShop || ItemCatalog.IsBuyableAnywhere(itemId)) && hero.Gold >= itemCost && hasRoom;
                    HudChrome.SetClass(card, "can-buy", canBuy);
                    HudChrome.SetClass(card, "disabled", !canBuy);
                }
                var shopMaster = world.GetMaster(hero);
                if (masterShopSection != null)
                {
                    SetDisplay(masterShopSection, shopMaster != null ? DisplayStyle.Flex : DisplayStyle.None);
                    if (shopMaster != null)
                    {
                        int sealCost = world.GetMasterSealShopCost(hero);
                        int refreshCost = world.GetMasterRefreshSealsCost(hero);
                        if (sealCost != shownMasterSealCost)
                        {
                            shownMasterSealCost = sealCost;
                            if (masterSealCostLabel != null) masterSealCostLabel.text = $"{sealCost:N0}";
                        }
                        if (refreshCost != shownMasterRefreshCost)
                        {
                            shownMasterRefreshCost = refreshCost;
                            if (masterRefreshCostLabel != null) masterRefreshCostLabel.text = $"{refreshCost:N0}";
                        }
                        bool canBuySeal = inBaseShop && hero.IsAlive && shopMaster.MasterMana < shopMaster.MasterMaxMana && hero.Gold >= sealCost;
                        bool anyMasterCd = Perception.Find(ownHero, PerceptionEffect.Cooldowns) != null;
                        if (!anyMasterCd)
                        {
                            for (int a = 0; a < shopMaster.Abilities.Count; a++)
                            {
                                if (shopMaster.Abilities[a] is MasterAbilityBase seal && seal.IsCommonSeal && seal.CooldownRemaining > 0f)
                                {
                                    anyMasterCd = true;
                                    break;
                                }
                            }
                        }
                        bool canRefreshSeals = inBaseShop && hero.IsAlive && anyMasterCd && hero.Gold >= refreshCost;
                        HudChrome.SetClass(masterSealCard, "can-buy", canBuySeal);
                        HudChrome.SetClass(masterSealCard, "disabled", !canBuySeal);
                        HudChrome.SetClass(masterRefreshCard, "can-buy", canRefreshSeals);
                        HudChrome.SetClass(masterRefreshCard, "disabled", !canRefreshSeals);
                    }
                }
                if (hero.Loadout != shownRelicLoadout || relicCost != shownRelicCost)
                {
                    shownRelicLoadout = hero.Loadout;
                    shownRelicCost = relicCost;
                    var tex = relicId != ItemId.None ? ItemVisual.IconOf(relicId) : ItemVisual.RelicTokenIcon;
                    if (relicOfferIcon != null)
                        relicOfferIcon.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                    if (relicOfferTitle != null)
                        relicOfferTitle.text = relicId != ItemId.None ? ItemVisual.TitleOf(relicId) : "Реликвия героя";
                    if (relicOfferCost != null)
                        relicOfferCost.text = $"{relicCost:N0} зол.";
                }
                if (relicOfferStatus != null)
                {
                    int statusKind = relicId == ItemId.None ? 0
                        : hasRelic ? 1
                        : !inBaseShop ? 2
                        : hero.Gold < relicCost ? 3
                        : !hasRelicSlot ? (inOwnBase ? 4 : 6)
                        : 5;
                    int statusGold = statusKind == 3 ? hero.Gold : -1;
                    int statusCost = statusKind == 3 ? relicCost : -1;
                    if (statusKind != shownRelicStatusKind || statusGold != shownRelicStatusGold || statusCost != shownRelicStatusCost)
                    {
                        shownRelicStatusKind = statusKind;
                        shownRelicStatusGold = statusGold;
                        shownRelicStatusCost = statusCost;
                        relicOfferStatus.text = statusKind switch
                        {
                            0 => "Нет реликвии для этого героя",
                            1 => "Уже куплена",
                            2 => "Подойдите к базе",
                            3 => $"Недостаточно золота ({hero.Gold:N0} / {relicCost:N0})",
                            4 => "Инвентарь и тайник заполнены",
                            6 => "Нет свободного слота в инвентаре",
                            _ => "Готово к покупке",
                        };
                        HudChrome.SetClass(relicOfferStatus, "ready", canBuyRelic);
                    }
                }
                if (buyRelicBtn != null)
                {
                    int buyBtnState = (hasRelic ? 2 : 0) | (canBuyRelic ? 1 : 0);
                    if (buyBtnState != shownBuyRelicBtnState)
                    {
                        shownBuyRelicBtnState = buyBtnState;
                        buyRelicBtn.text = hasRelic ? "КУПЛЕНО" : "КУПИТЬ";
                        buyRelicBtn.SetEnabled(canBuyRelic);
                    }
                }
            }
        }

        void OnStashShiftGeometryChanged(GeometryChangedEvent _) => stashShiftDirty = true;

        void UpdateStashDockShift(bool showStash)
        {
            if (!showStash || bottomDock == null || economyCard == null || hudRoot == null)
            {
                ResetStashDockShift();
                return;
            }
            int sw = Screen.width, sh = Screen.height;
            var settings = GameSettings.Current;
            int styleKey = ((int)settings.UiStyle << 16) ^ Mathf.RoundToInt(settings.UiScale * 1000f);
            if (!stashShiftDirty && sw == lastStashShiftScreenW && sh == lastStashShiftScreenH && styleKey == lastStashShiftStyleKey)
                return;

            var rootBounds = hudRoot.worldBound;
            var econBounds = economyCard.worldBound;
            var dockBounds = bottomDock.worldBound;
            if (rootBounds.width <= 0f || econBounds.width <= 0f) return;

            stashShiftDirty = false;
            lastStashShiftScreenW = sw;
            lastStashShiftScreenH = sh;
            lastStashShiftStyleKey = styleKey;

            float wingWidth = stashDock != null && stashDock.layout.width > 120f ? stashDock.layout.width : 212f;
            float unshiftedRight = econBounds.xMax + appliedStashShiftX + wingWidth;
            float overflow = unshiftedRight - (rootBounds.xMax - 8f);
            float maxLeftShift = Mathf.Max(0f, (dockBounds.xMin + appliedStashShiftX) - (rootBounds.xMin + 8f));
            float nextShift = overflow > 0.5f ? Mathf.Round(Mathf.Min(overflow, maxLeftShift)) : 0f;
            if (Mathf.Abs(nextShift - appliedStashShiftX) <= 2f) return;

            appliedStashShiftX = nextShift;
            bottomDock.style.marginLeft = nextShift > 0.5f ? new StyleLength(-nextShift) : StyleKeyword.Null;
        }

        void ResetStashDockShift()
        {
            stashShiftDirty = true;
            if (appliedStashShiftX <= 0f) return;
            appliedStashShiftX = 0f;
            if (bottomDock != null) bottomDock.style.marginLeft = StyleKeyword.Null;
        }
    }
}
