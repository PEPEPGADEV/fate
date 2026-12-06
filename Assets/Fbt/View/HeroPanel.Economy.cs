using Fbt.Core;
using UnityEngine;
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

        void InitEconomyAndPopovers(VisualElement root)
        {
            economyCard = root.Q("economy-card");
            ChamferFrame.Attach(economyCard, cut: 9f, border: HudTheme.FrameEdge, accent: Color.clear, shadow: 5f, sheen: 0.07f);
            itemDragGhost = root.Q("item-drag-ghost");
            InitItemContextMenu(root);

            goldLabel = root.Q<Label>("gold-label");
            shopZoneLabel = root.Q<Label>("shop-zone-label");
            stashPanel = root.Q("stash-panel");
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
                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("shop-item-icon");
                    var tex = ItemVisual.IconOf(itemId);
                    if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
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
                InitMasterShopServices();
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

        void InitMasterShopServices()
        {
            if (baseShopGrid?.parent == null) return;
            masterShopSection = new VisualElement { name = "master-shop-services" };

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("popover-divider");
            masterShopSection.Add(divider);

            var heading = new Label("УСЛУГИ МАСТЕРА") { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("shop-section-title");
            masterShopSection.Add(heading);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.width = 420f;
            row.style.marginBottom = 2f;

            masterSealCard = CreateMasterServiceCard(
                "shop-buy-master-seal", "+1 Командная Печать",
                RoundState.MasterSealShopCost, "Hud/cmd_seal_4",
                isRefresh: false, out masterSealCostLabel);
            masterRefreshCard = CreateMasterServiceCard(
                "shop-refresh-master-seals", "Обновить КД печатей",
                RoundState.MasterRefreshSealsCost, "Hud/master_resonator",
                isRefresh: true, out masterRefreshCostLabel);

            row.Add(masterSealCard);
            row.Add(masterRefreshCard);
            masterShopSection.Add(row);

            int insertIdx = baseShopGrid.parent.IndexOf(baseShopGrid) + 1;
            baseShopGrid.parent.Insert(insertIdx, masterShopSection);
        }

        VisualElement CreateMasterServiceCard(string elementName, string titleText, int baseCost, string iconPath, bool isRefresh, out Label costLabel)
        {
            var card = new VisualElement { name = elementName };
            card.AddToClassList("shop-item-card");
            card.style.flexGrow = 1f;
            card.style.width = StyleKeyword.Auto;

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
                    if (economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty)
                    {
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
                    if (e.shiftKey && economyHero != null && !economyHero.Inventory[slotIndex].IsEmpty)
                    {
                        CloseItemContextMenu();
                        if (world != null && world.GetSellRefund(economyHero, slotIndex) > 0)
                        {
                            GameAudioManager.PlayUiClick();
                            net?.RequestSellItem(slotIndex);
                        }
                        else if (ItemCatalog.IsDroppable(economyHero.Inventory[slotIndex].Id)
                            && (!isStash || (world != null && world.IsInBaseShop(economyHero))))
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
                if ((e.pressedButtons & 1) == 0)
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
                        var tex = ItemVisual.IconOf(economyHero.Inventory[slotIndex].Id);
                        itemDragGhost.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                        itemDragGhost.style.display = DisplayStyle.Flex;
                    }
                    if (stashPanel != null && world != null && economyHero != null && world.IsInBaseShop(economyHero))
                        stashPanel.style.display = DisplayStyle.Flex;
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
                CancelItemDrag(slotRoot, e.pointerId);
                if (wasDragging)
                {
                    if (target >= 0 && target != slotIndex && net != null)
                        net.RequestSwapItemSlots(slotIndex, target);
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
            if (itemDragGhost != null && hudRoot != null)
            {
                var rb = hudRoot.worldBound;
                itemDragGhost.style.left = panelPos.x - rb.xMin - 24f;
                itemDragGhost.style.top = panelPos.y - rb.yMin - 17f;
            }
            int nextTarget = FindItemSlotAt(panelPos);
            if (nextTarget == dragItemSlot) nextTarget = -1;
            if (nextTarget != dropTargetSlot)
            {
                if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
                    itemSlotViews[dropTargetSlot]?.Root.EnableInClassList("drop-hot", false);
                dropTargetSlot = nextTarget;
                if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
                    itemSlotViews[dropTargetSlot]?.Root.EnableInClassList("drop-hot", true);
            }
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
            if (capturer != null && ptrId >= 0 && capturer.HasPointerCapture(ptrId))
                capturer.ReleasePointer(ptrId);
            if (dropTargetSlot >= 0 && dropTargetSlot < itemSlotViews.Length)
                itemSlotViews[dropTargetSlot]?.Root.EnableInClassList("drop-hot", false);
            dropTargetSlot = -1;
            if (itemDragGhost != null) itemDragGhost.style.display = DisplayStyle.None;
        }

        void UpdateEconomy(Simulation world, Unit hero, bool readOnly = false)
        {
            economyHero = hero;
            if (economyCard == null) return;
            if (world == null || hero == null)
            {
                economyCard.style.display = DisplayStyle.None;
                if (grailToggleBtn != null) grailToggleBtn.style.display = DisplayStyle.None;
                if (talentToggleBtn != null) talentToggleBtn.style.display = DisplayStyle.None;
                if (blackMarketBtn != null) blackMarketBtn.style.display = DisplayStyle.None;
                if (holyGrailBoard != null) holyGrailBoard.style.display = DisplayStyle.None;
                if (relicShopPanel != null) relicShopPanel.style.display = DisplayStyle.None;
                shopOpen = false;
                grailOpen = false;
                CloseItemContextMenu();
                ClearItemDragVisuals();
                return;
            }

            economyCard.style.display = DisplayStyle.Flex;
            bool hideEnemyCd = readOnly && ownHero != null && hero.Team != ownHero.Team && !(net != null && net.CanPreview);

            if (readOnly)
            {
                shopOpen = false;
                grailOpen = false;
                CloseItemContextMenu();
                ClearItemDragVisuals();
                if (goldLabel != null) goldLabel.style.display = DisplayStyle.None;
                if (shopZoneLabel != null) shopZoneLabel.style.display = DisplayStyle.None;
                if (shopToggleBtn != null) shopToggleBtn.style.display = DisplayStyle.None;
                if (grailToggleBtn != null) grailToggleBtn.style.display = DisplayStyle.None;
                if (talentToggleBtn != null) talentToggleBtn.style.display = DisplayStyle.None;
                if (blackMarketBtn != null) blackMarketBtn.style.display = DisplayStyle.None;
                if (stashPanel != null) stashPanel.style.display = DisplayStyle.None;
                if (holyGrailBoard != null) holyGrailBoard.style.display = DisplayStyle.None;
                if (relicShopPanel != null) relicShopPanel.style.display = DisplayStyle.None;
            }
            else
            {
                if (goldLabel != null) goldLabel.style.display = DisplayStyle.Flex;
                if (shopZoneLabel != null) shopZoneLabel.style.display = DisplayStyle.Flex;
                if (shopToggleBtn != null) shopToggleBtn.style.display = DisplayStyle.Flex;
                if (grailToggleBtn != null) grailToggleBtn.style.display = DisplayStyle.Flex;
                if (talentToggleBtn != null) talentToggleBtn.style.display = DisplayStyle.Flex;

                if (hero.Gold != shownGold)
                {
                    shownGold = hero.Gold;
                    if (goldLabel != null) goldLabel.text = $"{hero.Gold:N0}";
                }
            }

            bool inBase = !readOnly && world.IsInBaseShop(hero);
            if (!readOnly)
            {
                string zoneTag = world.Rounds.UniversalShop ? "ВСЕ"
                    : inBase ? "БАЗА" : "";
                if (zoneTag != shownShopZone && shopZoneLabel != null)
                {
                    shownShopZone = zoneTag;
                    shopZoneLabel.text = zoneTag;
                }
            }

            bool anyStash = false;
            int slotLimit = readOnly ? ItemCatalog.MainSlotCount : ItemCatalog.TotalSlotCount;
            for (int i = 0; i < slotLimit; i++)
            {
                var view = itemSlotViews[i];
                if (view == null) continue;
                var item = readOnly && inspectedHeroFogged
                    ? (hasSeenInspectHeroData && i < seenInspectInventory.Length ? seenInspectInventory[i] : default)
                    : hero.Inventory[i];
                if (i >= ItemCatalog.MainSlotCount && !item.IsEmpty) anyStash = true;

                if (item.Id != view.ShownId)
                {
                    view.ShownId = item.Id;
                    var tex = ItemVisual.IconOf(item.Id);
                    view.Root.style.backgroundImage = tex != null
                        ? new StyleBackground(tex)
                        : new StyleBackground(StyleKeyword.None);
                    if (hoveredItemSlot == i && item.IsEmpty) HideTooltip();
                }

                if (item.Charges != view.ShownCharges)
                {
                    view.ShownCharges = item.Charges;
                    view.Charges.text = item.Charges > 0 ? FormatWholeInt(item.Charges) : "";
                    view.Charges.style.display = item.Charges > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }

                var batRecast = !hideEnemyCd && item.Id == ItemId.Bat ? BatRecastModifier.Of(hero) : null;
                bool batRecastReady = batRecast != null && batRecast.CanRecastNow;
                float cdRem = item.IsEmpty || hideEnemyCd ? 0f : item.CooldownRemaining;
                float cdTotal = item.IsEmpty ? 0f : ItemCatalog.BaseCooldown(item.Id);
                float cdFrac = cdRem > 0f ? (cdTotal > 0f ? Mathf.Clamp01(cdRem / cdTotal) : 1f) : 0f;
                if (batRecastReady)
                {
                    cdRem = 0f;
                    cdFrac = 0f;
                }
                else if (batRecast != null && batRecast.LockoutRemaining > 0f)
                {
                    cdRem = batRecast.LockoutRemaining;
                    cdFrac = Mathf.Clamp01(batRecast.LockoutRemaining / ItemCatalog.BatGuardRecastLockout);
                }
                view.Progress.SetProgress(cdFrac, -1f, -1f);

                int cdKey = cdRem >= 1f ? 100000 + Mathf.CeilToInt(cdRem)
                    : cdRem > 0f ? Mathf.Max(1, Mathf.RoundToInt(cdRem * 10f)) : 0;
                if (cdKey != view.ShownCdKey)
                {
                    view.ShownCdKey = cdKey;
                    string cdText = cdRem >= 1f ? FormatWholeInt(Mathf.CeilToInt(cdRem))
                        : cdRem > 0f ? FormatTenths(cdRem) : "";
                    if (cdText != view.ShownCd)
                    {
                        view.ShownCd = cdText;
                        view.Cooldown.text = cdText;
                    }
                }

                if (view.Keycap != null && i < ItemCatalog.MainSlotCount)
                    view.Keycap.style.display = readOnly ? DisplayStyle.None : DisplayStyle.Flex;

                view.Root.EnableInClassList("filled", !item.IsEmpty);
                view.Root.EnableInClassList("active-item", !readOnly && !item.IsEmpty && ItemCatalog.IsActive(item.Id) && i < ItemCatalog.MainSlotCount);
                view.Root.EnableInClassList("cooling", cdRem > 0f);
                view.Root.EnableInClassList("armed", !readOnly && i < ItemCatalog.MainSlotCount
                    && ((playerInput != null && playerInput.ArmedItemSlot == i) || batRecastReady));
                view.Root.EnableInClassList("menu-open", !readOnly && contextMenuSlot == i);
            }

            UpdateItemContextMenu(world, hero, readOnly);

            if (readOnly) return;

            if (stashPanel != null) stashPanel.style.display = (anyStash || (draggingItem && inBase)) ? DisplayStyle.Flex : DisplayStyle.None;
            stashTransferBtn?.SetEnabled(anyStash && inBase);

            bool canBlackMarket = BlackMarketPanel.CanOwnHeroUse(world, hero);
            if (blackMarketBtn != null)
            {
                blackMarketBtn.style.display = canBlackMarket ? DisplayStyle.Flex : DisplayStyle.None;
                if (canBlackMarket)
                {
                    var bm = world.Rounds.BlackMarket;
                    int bmSec = bm.Open ? Mathf.Max(0, Mathf.CeilToInt(bm.Remaining)) : 0;
                    if (bmSec != shownBmSec || bm.Open != shownBmOpen)
                    {
                        shownBmSec = bmSec;
                        shownBmOpen = bm.Open;
                        blackMarketBtn.text = bm.Open ? $"Рынок {bmSec}с" : "Рынок";
                    }
                    blackMarketBtn.EnableInClassList("highlight", bm.Open);
                }
            }

            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            bool hasRelic = relicId != ItemId.None && hero.HasItem(relicId);
            int relicCost = world.GetHeroRelicCost(hero);
            bool canBuyRelic = relicId != ItemId.None && !hasRelic && inBase && hero.Gold >= relicCost
                && hero.FindOpenSlot(includeStash: true) >= 0;

            if (shopToggleBtn != null)
            {
                shopToggleBtn.EnableInClassList("highlight", canBuyRelic);
                shopToggleBtn.EnableInClassList("open", shopOpen);
            }

            if (hero.GrailShards != shownGrailShards)
            {
                shownGrailShards = hero.GrailShards;
                if (grailToggleBtn != null)
                    grailToggleBtn.text = hero.GrailShards > 0 ? $"Грааль · {hero.GrailShards}" : "Грааль";
                if (grailShardsLabel != null)
                    grailShardsLabel.text = $"осколки: {hero.GrailShards}";
            }
            if (grailToggleBtn != null)
            {
                grailToggleBtn.EnableInClassList("highlight", hero.GrailShards > 0);
                grailToggleBtn.EnableInClassList("open", grailOpen);
            }

            if (talentToggleBtn != null)
            {
                int totalTalentCurrency = hero.TotalTalentCurrency;
                bool talentUnlockable = TalentCatalog.HasAnyUnlockable(hero);
                if (totalTalentCurrency != shownTalentCurrency || talentUnlockable != shownTalentUnlockable)
                {
                    shownTalentCurrency = totalTalentCurrency;
                    shownTalentUnlockable = talentUnlockable;
                    talentToggleBtn.text = totalTalentCurrency > 0 ? $"Таланты · {totalTalentCurrency}" : "Таланты";
                    talentToggleBtn.EnableInClassList("highlight", talentUnlockable);
                }
                talentToggleBtn.EnableInClassList("open", isTalentTreeOpen?.Invoke() == true);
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
                        card.EnableInClassList("used", used);
                        card.EnableInClassList("available", avail);
                        card.EnableInClassList("locked", !used && !avail);
                        if (stateLbl != null)
                            stateLbl.text = used ? "ВЗЯТО" : avail ? "ВЫБРАТЬ" : "1 ОСК.";
                    }
                }
            }

            SetDisplay(relicShopPanel, shopOpen ? DisplayStyle.Flex : DisplayStyle.None);
            if (relicShopPanel != null && shopOpen)
            {
                int baseHeaderState = inBase ? 1 : 0;
                if (baseShopHeader != null && baseHeaderState != shownBaseShopHeaderState)
                {
                    shownBaseShopHeaderState = baseHeaderState;
                    baseShopHeader.text = inBase ? "на базе — доступна" : "вне базы — варды, даст и пиво";
                    baseShopHeader.EnableInClassList("in-base", inBase);
                }
                bool hasSlot = hero.FindOpenSlot(includeStash: true) >= 0;
                int discountPct = Mathf.RoundToInt(hero.BaseShopDiscountPercent);
                bool discountChanged = discountPct != shownShopDiscountPct;
                if (discountChanged) shownShopDiscountPct = discountPct;
                for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
                {
                    var card = baseShopCards[i];
                    if (card == null) continue;
                    var itemId = ItemCatalog.BaseShopItems[i];
                    int itemCost = world.GetBaseShopItemCost(hero, itemId);
                    bool inStock = true;
                    if (ItemCatalog.HasShopStock(itemId))
                    {
                        int stock = world.GetShopItemStock(hero.Team, itemId, out int maxStock, out float restockRem);
                        inStock = stock > 0;
                        int restockSec = stock < maxStock ? Mathf.Max(1, Mathf.CeilToInt(restockRem)) : 0;
                        int stockKey = (itemCost << 12) ^ (stock << 6) ^ restockSec;
                        if (stockKey != shownShopStockKey[i] && baseShopCostLabels[i] != null)
                        {
                            shownShopStockKey[i] = stockKey;
                            baseShopCostLabels[i].text = restockSec > 0
                                ? $"{itemCost:N0} · {stock}/{maxStock} ({restockSec}с)"
                                : $"{itemCost:N0} · {stock}/{maxStock}";
                        }
                    }
                    else if (discountChanged && baseShopCostLabels[i] != null)
                    {
                        baseShopCostLabels[i].text = $"{itemCost:N0}";
                    }
                    bool canStack = CanStackIntoInventory(hero, itemId);
                    bool canBuy = inStock && (inBase || ItemCatalog.IsBuyableAnywhere(itemId)) && hero.Gold >= itemCost && (hasSlot || canStack);
                    card.EnableInClassList("can-buy", canBuy);
                    card.EnableInClassList("disabled", !canBuy);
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
                        bool canBuySeal = inBase && hero.IsAlive && shopMaster.MasterMana < shopMaster.MasterMaxMana && hero.Gold >= sealCost;
                        bool anyMasterCd = false;
                        for (int a = 0; a < shopMaster.Abilities.Count; a++)
                        {
                            if (shopMaster.Abilities[a] is MasterAbilityBase && shopMaster.Abilities[a].CooldownRemaining > 0f)
                            {
                                anyMasterCd = true;
                                break;
                            }
                        }
                        bool canRefreshSeals = inBase && hero.IsAlive && anyMasterCd && hero.Gold >= refreshCost;
                        if (masterSealCard != null)
                        {
                            masterSealCard.EnableInClassList("can-buy", canBuySeal);
                            masterSealCard.EnableInClassList("disabled", !canBuySeal);
                        }
                        if (masterRefreshCard != null)
                        {
                            masterRefreshCard.EnableInClassList("can-buy", canRefreshSeals);
                            masterRefreshCard.EnableInClassList("disabled", !canRefreshSeals);
                        }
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
                        : !inBase ? 2
                        : hero.Gold < relicCost ? 3
                        : !hasSlot ? 4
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
                            _ => "Готово к покупке",
                        };
                        relicOfferStatus.EnableInClassList("ready", canBuyRelic);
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

        static bool CanStackIntoInventory(Unit hero, ItemId id)
        {
            if (!ItemCatalog.IsStackable(id)) return false;
            ushort maxStack = ItemCatalog.MaxStackCharges(id);
            ushort add = ItemCatalog.InitialCharges(id);
            var inv = hero.Inventory;
            for (int s = 0; s < inv.Length; s++)
                if (inv[s].Id == id && !inv[s].Projected && inv[s].Charges + add <= maxStack) return true;
            return false;
        }
    }
}
