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
        Label masterSealCostLabel, masterRefreshCostLabel, masterSealStatusLabel, masterRefreshStatusLabel, masterSectionPill;
        readonly int[] shownShopStockKey = new int[ItemCatalog.BaseShopItems.Length];
        readonly int[] shownShopStateKey = new int[ItemCatalog.BaseShopItems.Length];
        float nextStashPulseTime;
        float suppressShopToggleUntil;
        float suppressBuyRelicUntil;
        bool stashShiftDirty = true;
        const string DefaultShopFooterHint = "ЛКМ / ПКМ — купить · Shift+ЛКМ — быстрая покупка · Ctrl+ЛКМ / перетащить — закрепить";

        internal void ToggleShop()
        {
            if (IsReadOnlyInspect || economyHero == null) return;
            GameAudioManager.PlayUiClick();
            shopOpen = !shopOpen;
            if (shopOpen) grailOpen = false;
            CloseItemContextMenu();
            HideTooltip();
        }

        internal void TryQuickBuyHotkey() => shopQuickBuy?.TryQuickBuyHotkey();

        internal void TryStickyBuyHotkey(int slot) => shopQuickBuy?.TryStickyBuyHotkey(slot);

        void EnsureShopOpenForPin()
        {
            if (IsReadOnlyInspect || economyHero == null) return;
            if (!shopOpen)
            {
                shopOpen = true;
                grailOpen = false;
                CloseItemContextMenu();
                HideTooltip();
            }
            NotifySlotRejected(-1, "Перетащите предмет из лавки на слот или нажмите значок булавки");
        }

        bool IsFpAltFreeCursorActive()
        {
            if (hudRoot == null || !hudRoot.ClassListContains("fp-mode-hud")) return false;
            var bind = GameSettings.Current.GetFirstPersonBind(FirstPersonBinding.FreeCursor);
            return bind.Key == Key.LeftAlt || bind.Key == Key.RightAlt;
        }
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
            shopQuickBuy = new ShopQuickBuyView(
                hudRoot,
                itemDragGhost,
                itemDragHint,
                net,
                OpenQuickBuyEntryTooltip,
                HideTooltip,
                msg => NotifySlotRejected(-1, msg),
                EnsureShopOpenForPin,
                SyncShopCardPinButtons);

            goldLabel = root.Q<Label>("gold-label");
            shopZoneLabel = root.Q<Label>("shop-zone-label");
            shopBarKeyLabel = root.Q<Label>("shop-bar-key");
            var shopBarIcon = root.Q("shop-bar-icon");
            if (shopBarIcon != null && HudStyleEngine.LoadIcon("icon_shop") is VectorImage barShopVi)
                shopBarIcon.style.backgroundImage = new StyleBackground(barShopVi);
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
                shopToggleBtn.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!HudChatAnnouncer.IsAltClick(e) || IsFpAltFreeCursorActive()) return;
                    e.StopPropagation();
                    suppressShopToggleUntil = Time.unscaledTime + 0.2f;
                    var goldHero = economyHero ?? ownHero;
                    bool isEnemy = isInspecting && ownHero != null && goldHero != null && goldHero.IsHostile(ownHero);
                    HudChatAnnouncer.AnnounceGold(net, ownHero, goldHero, isEnemy, net != null && net.CanPreview);
                }, TrickleDown.TrickleDown);
                shopToggleBtn.clicked += () =>
                {
                    if (Time.unscaledTime < suppressShopToggleUntil) return;
                    ToggleShop();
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
                        if (HudChatAnnouncer.IsAltClick(e))
                        {
                            e.StopPropagation();
                            HudChatAnnouncer.AnnounceGrailBoon(this.net, economyHero ?? ownHero, boon);
                            return;
                        }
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
            ChamferFrame.Attach(relicShopPanel, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.08f);
            relicShopPanel?.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            var shopEmblemBox = root.Q("shop-emblem-box");
            if (shopEmblemBox != null)
                shopEmblemBox.Add(HudStyleEngine.CreateIcon("icon_shop", "shop-header-icon"));
            var shopGoldIcon = root.Q("shop-gold-icon");
            if (shopGoldIcon != null && HudStyleEngine.LoadIcon("icon_coin") is VectorImage coinVi)
                shopGoldIcon.style.backgroundImage = new StyleBackground(coinVi);
            var shopHeaderRule = root.Q("shop-header-rule");
            if (shopHeaderRule != null)
                shopHeaderRule.Add(new OrnamentDivider { style = { height = 10f } });
            shopGoldLabel = root.Q<Label>("shop-gold-label");
            shopHeaderKeyLabel = root.Q<Label>("shop-header-key");
            shopZoneDot = root.Q("shop-zone-dot");
            shopFooterHintLabel = root.Q<Label>("shop-footer-hint");
            var shopGoldPill = shopGoldLabel?.parent;
            if (shopGoldPill != null)
            {
                shopGoldPill.pickingMode = PickingMode.Position;
                shopGoldPill.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!HudChatAnnouncer.IsAltClick(e) || IsFpAltFreeCursorActive()) return;
                    e.StopPropagation();
                    var goldHero = economyHero ?? ownHero;
                    bool isEnemy = isInspecting && ownHero != null && goldHero != null && goldHero.IsHostile(ownHero);
                    HudChatAnnouncer.AnnounceGold(net, ownHero, goldHero, isEnemy, net != null && net.CanPreview);
                });
            }
            baseShopHeader = root.Q<Label>("base-shop-header");
            baseShopGrid = root.Q("base-shop-grid");
            if (baseShopGrid != null)
            {
                BuildCategorizedShopGrid();
                InitMasterShopServices(root);
            }
            relicShopSection = root.Q("relic-shop-section");
            relicOffer = root.Q("relic-offer");
            relicOfferIcon = root.Q("relic-offer-icon");
            if (relicOfferIcon != null) HudChrome.AttachSocketOverlay(relicOfferIcon);
            relicOfferTitle = root.Q<Label>("relic-offer-title");
            relicOfferCost = root.Q<Label>("relic-offer-cost");
            relicOfferStatus = root.Q<Label>("relic-offer-status");
            relicProgressTrack = root.Q("relic-progress-track");
            relicProgressFill = root.Q("relic-progress-fill");
            var shopClose = root.Q<Button>("shop-close-btn");
            if (shopClose != null) shopClose.clicked += () => { GameAudioManager.PlayUiClick(); shopOpen = false; HideTooltip(); };
            shopQuickBuyToggleBtn = root.Q<Button>("shop-quickbuy-toggle-btn");
            if (shopQuickBuyToggleBtn != null)
            {
                var qbToggleIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                qbToggleIcon.AddToClassList("shop-qb-toggle-icon");
                if (HudStyleEngine.LoadIcon("icon_pin") is VectorImage pinToggleVi)
                    qbToggleIcon.style.backgroundImage = new StyleBackground(pinToggleVi);
                shopQuickBuyToggleBtn.Add(qbToggleIcon);
                shopQuickBuyToggleBtn.clicked += () => shopQuickBuy?.ToggleBarVisibility();
            }
            buyRelicBtn = root.Q<Button>("buy-relic-btn");
            if (buyRelicBtn != null)
            {
                buyRelicBtn.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!e.altKey && !e.shiftKey && !e.ctrlKey) e.StopPropagation();
                });
                buyRelicBtn.clicked += () =>
                {
                    if (Time.unscaledTime < suppressBuyRelicUntil) return;
                    GameAudioManager.PlayUiClick();
                    if (this.net != null) this.net.RequestBuyRelic();
                };
            }
            relicPinBtn = root.Q<Button>("relic-pin-btn");
            if (relicPinBtn != null)
            {
                SetupPinButtonIcon(relicPinBtn);
                relicPinBtn.RegisterCallback<PointerDownEvent>(e =>
                {
                    e.StopPropagation();
                    suppressBuyRelicUntil = Time.unscaledTime + 0.15f;
                });
                relicPinBtn.clicked += () => shopQuickBuy?.TogglePinFromShop(ShopPinEntry.HeroRelic);
            }
            if (relicOffer != null)
            {
                relicOffer.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (HudChatAnnouncer.IsAltClick(e))
                    {
                        e.StopPropagation();
                        suppressBuyRelicUntil = Time.unscaledTime + 0.2f;
                        HudChatAnnouncer.AnnounceRelicOffer(this.net, world, economyHero ?? ownHero);
                        return;
                    }
                    if (e.button == 0 && e.shiftKey)
                    {
                        e.StopPropagation();
                        suppressBuyRelicUntil = Time.unscaledTime + 0.2f;
                        shopQuickBuy?.EnqueueFromShop(ShopPinEntry.HeroRelic);
                        return;
                    }
                    if (e.button == 0 && e.ctrlKey)
                    {
                        e.StopPropagation();
                        suppressBuyRelicUntil = Time.unscaledTime + 0.2f;
                        shopQuickBuy?.TogglePinFromShop(ShopPinEntry.HeroRelic);
                    }
                }, TrickleDown.TrickleDown);
                shopQuickBuy?.AttachShopSourceDrag(relicOffer, ShopPinEntry.HeroRelic, onShortLeftClick: null);
                relicOffer.RegisterCallback<PointerEnterEvent>(_ => OpenRelicOfferTooltip(relicOffer));
                relicOffer.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredRelicOffer) HideTooltip(); });
            }
            SyncShopCardPinButtons();
        }

        static readonly ItemId[] ShopConsumablesOrder =
        {
            ItemId.PigBrick,
            ItemId.PigBrickPoint,
            ItemId.TeterivBeer,
            ItemId.WardObserver,
            ItemId.WardSentry,
            ItemId.DustOfAppearance,
        };

        static readonly ItemId[] ShopArtifactsOrder =
        {
            ItemId.GuardCharm,
            ItemId.VanishStep,
            ItemId.Kaleidoscope,
            ItemId.DoomShroom,
        };

        static readonly ItemId[] ShopReactionsOrder =
        {
            ItemId.TohsakaTokiomi,
            ItemId.Bat,
            ItemId.Kawarimi,
        };

        static (string shortTitle, string tag, string subtitle) GetShopCardCopy(ItemId id) => id switch
        {
            ItemId.PigBrick => ("Кирпич", "ЦЕЛЬ", null),
            ItemId.PigBrickPoint => ("Кирпич", "ЛИНИЯ", null),
            ItemId.TeterivBeer => ("Пиво", "ХИЛ", null),
            ItemId.WardObserver => ("Observer", null, null),
            ItemId.WardSentry => ("Sentry", null, null),
            ItemId.DustOfAppearance => ("Даст", "ОБЗОР", null),
            ItemId.GuardCharm => ("Оберег защиты", "LVL 1", "Блок урона · 3 с"),
            ItemId.VanishStep => ("Шаг в тень", null, "Неуязвимость · Блинк"),
            ItemId.Kaleidoscope => ("Калейдоскоп", null, "Сброс КД · +15% ур."),
            ItemId.DoomShroom => ("Взрывной гриб", null, "Взрыв при смерти"),
            ItemId.TohsakaTokiomi => ("Тосака", null, "Стан вокруг"),
            ItemId.Bat => ("Лет. мышь", null, "За спину"),
            ItemId.Kawarimi => ("Каварими", null, "Блинк · Инвиз"),
            _ => (ItemVisual.TitleOf(id), null, null),
        };

        void BuildCategorizedShopGrid()
        {
            var placed = new bool[ItemCatalog.BaseShopItems.Length];
            var artifactsExtra = new System.Collections.Generic.List<ItemId>(ShopArtifactsOrder);

            // Ensure any future BaseShopItems entry is never silently omitted.
            for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
            {
                var id = ItemCatalog.BaseShopItems[i];
                if (Array.IndexOf(ShopConsumablesOrder, id) < 0
                    && Array.IndexOf(ShopArtifactsOrder, id) < 0
                    && Array.IndexOf(ShopReactionsOrder, id) < 0)
                    artifactsExtra.Add(id);
            }

            baseShopGrid.Add(BuildShopSection("РАСХОДНИКИ И ОБЗОР", "ДОСТУПНЫ ВЕЗДЕ", ShopConsumablesOrder, cols: 3, wide: false, placed, out shopConsumablesBadge));
            baseShopGrid.Add(BuildShopSection("АРТЕФАКТЫ БАЗЫ", "ЗАЩИТА И СИЛА", artifactsExtra.ToArray(), cols: 2, wide: true, placed, out shopArtifactsBadge));
            baseShopGrid.Add(BuildShopSection("ТАЛИСМАНЫ РЕАКЦИИ", "ОБЩИЙ КД 20 С", ShopReactionsOrder, cols: 3, wide: false, placed, out shopReactionsBadge));
        }

        VisualElement BuildShopSection(string headingText, string pillText, ItemId[] items, int cols, bool wide, bool[] placed, out Label pillLabel)
        {
            var section = new VisualElement();
            section.AddToClassList("shop-section");

            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("shop-section-head");
            var title = new Label(headingText) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shop-section-title");
            pillLabel = new Label(pillText) { pickingMode = PickingMode.Ignore };
            pillLabel.AddToClassList("shop-section-pill");
            head.Add(title);
            head.Add(pillLabel);
            section.Add(head);

            var grid = new VisualElement();
            grid.AddToClassList(cols == 2 ? "shop-grid-2" : "shop-grid-3");

            int totalRows = (items.Length + cols - 1) / cols;
            for (int k = 0; k < items.Length; k++)
            {
                var itemId = items[k];
                int catalogIdx = Array.IndexOf(ItemCatalog.BaseShopItems, itemId);
                if (catalogIdx < 0 || placed[catalogIdx]) continue;
                placed[catalogIdx] = true;

                bool rowEnd = (k % cols) == (cols - 1);
                bool lastRow = (k / cols) == (totalRows - 1);
                var card = CreateBaseShopCard(catalogIdx, itemId, wide, rowEnd, lastRow);
                grid.Add(card);
            }

            section.Add(grid);
            return section;
        }

        VisualElement CreateBaseShopCard(int catalogIdx, ItemId itemId, bool wide, bool rowEnd, bool lastRow)
        {
            var (shortTitle, tagText, subtitle) = GetShopCardCopy(itemId);
            var card = new VisualElement();
            card.AddToClassList("shop-item-card");
            card.AddToClassList(wide ? "card-wide" : "card-compact");
            if (rowEnd) card.AddToClassList("row-end");
            if (lastRow) card.AddToClassList("last-row");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("shop-item-icon");
            var tex = ItemVisual.IconOf(itemId);
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
            HudChrome.AttachSocketOverlay(icon);

            Label stock = null;
            if (ItemCatalog.HasShopStock(itemId))
            {
                var restock = new Label { pickingMode = PickingMode.Ignore };
                restock.AddToClassList("shop-item-restock");
                icon.Add(restock);
                baseShopRestockLabels[catalogIdx] = restock;

                stock = new Label { pickingMode = PickingMode.Ignore };
                stock.AddToClassList("shop-item-stock");
                baseShopStockLabels[catalogIdx] = stock;
            }

            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("shop-item-texts");

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("shop-item-top-row");
            var title = new Label(shortTitle) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shop-item-name");
            topRow.Add(title);
            if (stock != null)
            {
                topRow.Add(stock);
            }
            else if (!string.IsNullOrEmpty(tagText))
            {
                var tag = new Label(tagText) { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("shop-item-tag");
                topRow.Add(tag);
            }
            texts.Add(topRow);

            if (!string.IsNullOrEmpty(subtitle))
            {
                var sub = new Label(subtitle) { pickingMode = PickingMode.Ignore };
                sub.AddToClassList("shop-item-sub");
                texts.Add(sub);
            }

            var cost = new Label($"{ItemCatalog.Cost(itemId):N0}") { pickingMode = PickingMode.Ignore };
            cost.AddToClassList("shop-item-cost");
            texts.Add(cost);

            var pinEntry = ShopPinEntry.FromBaseItem(itemId);
            var pinBtn = CreateCardPinButton(pinEntry);
            baseShopPinBtns[catalogIdx] = pinBtn;

            card.Add(icon);
            card.Add(texts);
            card.Add(pinBtn);
            card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (HudChatAnnouncer.IsAltClick(e))
                {
                    e.StopPropagation();
                    HudChatAnnouncer.AnnounceShopItem(this.net, world, economyHero ?? ownHero, itemId);
                    return;
                }
                if (e.button == 0 && e.shiftKey)
                {
                    e.StopPropagation();
                    shopQuickBuy?.EnqueueFromShop(pinEntry);
                    return;
                }
                if (e.button == 0 && e.ctrlKey)
                {
                    e.StopPropagation();
                    shopQuickBuy?.TogglePinFromShop(pinEntry);
                    return;
                }
                if (e.button == 1)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    if (this.net != null) this.net.RequestBuyShopItem(itemId);
                }
            });
            shopQuickBuy?.AttachShopSourceDrag(card, pinEntry, () =>
            {
                GameAudioManager.PlayUiClick();
                if (this.net != null) this.net.RequestBuyShopItem(itemId);
            });
            card.RegisterCallback<PointerEnterEvent>(_ => OpenShopItemTooltip(itemId, card));
            card.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredShopItem == itemId) HideTooltip(); });

            baseShopCards[catalogIdx] = card;
            baseShopCostLabels[catalogIdx] = cost;
            shownShopStockKey[catalogIdx] = int.MinValue;
            shownShopStateKey[catalogIdx] = int.MinValue;
            return card;
        }

        void InitMasterShopServices(VisualElement root)
        {
            if (baseShopGrid?.parent == null) return;
            var footerRow = root?.Q("shop-footer-row");
            masterShopSection = new VisualElement { name = "master-shop-services" };
            masterShopSection.AddToClassList("shop-section");
            masterShopSection.AddToClassList("shop-master-section");

            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("shop-section-head");
            var heading = new Label("УСЛУГИ МАСТЕРА") { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("shop-section-title");
            masterSectionPill = new Label("КОМАНДНЫЕ ПЕЧАТИ") { pickingMode = PickingMode.Ignore };
            masterSectionPill.AddToClassList("shop-section-pill");
            head.Add(heading);
            head.Add(masterSectionPill);
            masterShopSection.Add(head);

            var row = new VisualElement();
            row.AddToClassList("shop-grid-2");

            masterSealCard = CreateMasterServiceCard(
                "shop-buy-master-seal", "+1 Печать Мастера",
                RoundState.MasterSealShopCost, "Hud/cmd_seal_4",
                isRefresh: false, out masterSealCostLabel, out masterSealStatusLabel);
            masterRefreshCard = CreateMasterServiceCard(
                "shop-refresh-master-seals", "Сброс КД печатей",
                RoundState.MasterRefreshSealsCost, "Hud/master_resonator",
                isRefresh: true, out masterRefreshCostLabel, out masterRefreshStatusLabel);
            masterRefreshCard.AddToClassList("row-end");

            row.Add(masterSealCard);
            row.Add(masterRefreshCard);
            masterShopSection.Add(row);

            if (footerRow != null)
                footerRow.Insert(0, masterShopSection);
            else
                baseShopGrid.parent.Insert(baseShopGrid.parent.IndexOf(baseShopGrid) + 1, masterShopSection);
        }

        VisualElement CreateMasterServiceCard(
            string elementName, string titleText, int baseCost, string iconPath, bool isRefresh,
            out Label costLabel, out Label statusLabel)
        {
            var card = new VisualElement { name = elementName };
            card.AddToClassList("shop-item-card");
            card.AddToClassList("card-service");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("shop-item-icon");
            var tex = HudAssets.LoadTexture(iconPath);
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
            HudChrome.AttachSocketOverlay(icon);

            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("shop-item-texts");
            var title = new Label(titleText) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shop-item-name");

            var bottomRow = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomRow.AddToClassList("shop-item-bottom-row");
            costLabel = new Label($"{baseCost:N0}") { pickingMode = PickingMode.Ignore };
            costLabel.AddToClassList("shop-item-cost");
            statusLabel = new Label("") { pickingMode = PickingMode.Ignore };
            statusLabel.AddToClassList("shop-item-service-status");
            bottomRow.Add(costLabel);
            bottomRow.Add(statusLabel);

            texts.Add(title);
            texts.Add(bottomRow);

            var pinEntry = isRefresh ? ShopPinEntry.MasterRefresh : ShopPinEntry.MasterSeal;
            var pinBtn = CreateCardPinButton(pinEntry);
            if (isRefresh) masterRefreshPinBtn = pinBtn;
            else masterSealPinBtn = pinBtn;

            card.Add(icon);
            card.Add(texts);
            card.Add(pinBtn);

            card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (HudChatAnnouncer.IsAltClick(e))
                {
                    e.StopPropagation();
                    HudChatAnnouncer.AnnounceMasterService(this.net, world, economyHero ?? ownHero, isRefresh);
                    return;
                }
                if (e.button == 0 && e.shiftKey)
                {
                    e.StopPropagation();
                    shopQuickBuy?.EnqueueFromShop(pinEntry);
                    return;
                }
                if (e.button == 0 && e.ctrlKey)
                {
                    e.StopPropagation();
                    shopQuickBuy?.TogglePinFromShop(pinEntry);
                    return;
                }
                if (e.button == 1)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    if (this.net != null)
                    {
                        if (isRefresh) this.net.RequestRefreshMasterSeals();
                        else this.net.RequestBuyMasterSeal();
                    }
                }
            });
            shopQuickBuy?.AttachShopSourceDrag(card, pinEntry, () =>
            {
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

        static void SetupPinButtonIcon(Button btn)
        {
            var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.AddToClassList("shop-pin-btn-icon");
            if (HudStyleEngine.LoadIcon("icon_pin") is VectorImage vi)
                iconEl.style.backgroundImage = new StyleBackground(vi);
            btn.Add(iconEl);
        }

        Button CreateCardPinButton(ShopPinEntry entry)
        {
            var btn = new Button { text = "" };
            btn.AddToClassList("shop-pin-btn");
            SetupPinButtonIcon(btn);
            btn.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            btn.clicked += () => shopQuickBuy?.TogglePinFromShop(entry);
            return btn;
        }

        void SyncShopCardPinButtons()
        {
            if (shopQuickBuy == null) return;
            shownShopPinsVersion = shopQuickBuy.StickyVersion;
            for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
            {
                var btn = baseShopPinBtns[i];
                if (btn == null) continue;
                bool pinned = shopQuickBuy.IsStickyPinned(ShopPinEntry.FromBaseItem(ItemCatalog.BaseShopItems[i]));
                HudChrome.SetClass(btn, "pinned", pinned);
                btn.tooltip = pinned ? "Открепить из быстрого доступа" : "Закрепить в быстром доступе";
            }
            UpdateSinglePinButton(masterSealPinBtn, ShopPinEntry.MasterSeal);
            UpdateSinglePinButton(masterRefreshPinBtn, ShopPinEntry.MasterRefresh);
            UpdateSinglePinButton(relicPinBtn, ShopPinEntry.HeroRelic);
            SyncShopQuickBuyToggleButton();
        }

        void SyncShopQuickBuyToggleButton()
        {
            if (shopQuickBuyToggleBtn == null) return;
            int state = ShopQuickBuyView.IsBarEnabledInSettings ? 1 : 0;
            if (state == shownQuickBuyToggleState) return;
            shownQuickBuyToggleState = state;
            HudChrome.SetClass(shopQuickBuyToggleBtn, "active", state != 0);
            shopQuickBuyToggleBtn.tooltip = state != 0
                ? "Скрыть панель быстрой покупки и закреплённых на HUD"
                : "Показать панель быстрой покупки и закреплённых на HUD";
        }

        void UpdateSinglePinButton(Button btn, ShopPinEntry entry)
        {
            if (btn == null || shopQuickBuy == null) return;
            bool pinned = shopQuickBuy.IsStickyPinned(entry);
            HudChrome.SetClass(btn, "pinned", pinned);
            btn.tooltip = pinned ? "Открепить из быстрого доступа" : "Закрепить в быстром доступе";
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
                if (HudChatAnnouncer.IsAltClick(e))
                {
                    e.StopPropagation();
                    var itemHero = economyHero ?? ownHero;
                    if (itemHero != null && !IsItemConcealed(itemHero, slotIndex))
                    {
                        var shownItem = DisplayedItemSlot(itemHero, slotIndex);
                        if (!shownItem.IsEmpty)
                        {
                            bool isEnemy = isInspecting && ownHero != null && itemHero.IsHostile(ownHero);
                            HudChatAnnouncer.AnnounceItem(
                                net, ownHero, itemHero, shownItem, slotIndex,
                                isEnemy, restrictEnemyItems, net != null && net.CanPreview);
                        }
                    }
                    return;
                }
                if (IsReadOnlyInspect) return;
                bool possessingEconHero = economyHero != null && ownHero != null && economyHero != ownHero && economyHero.PossessedByHeroId == ownHero.Id;
                if (e.button == 0)
                {
                    e.StopPropagation();
                    CloseItemContextMenu();
                    if (possessingEconHero)
                    {
                        if (!isStash && playerInput != null)
                            playerInput.ClickItemSlot(slotIndex);
                        return;
                    }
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
                    if (possessingEconHero) return;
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
                UpdateShopSellDropFeedback(panelPos, allowSell: false);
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
            UpdateShopSellDropFeedback(panelPos, allowSell: nextTarget < 0);
            UpdateAllyDropTarget(panelPos);
        }

        void UpdateShopSellDropFeedback(Vector2 panelPos, bool allowSell)
        {
            if (relicShopPanel == null || shopFooterHintLabel == null) return;
            int refund = allowSell && shopOpen && draggingItem && dragItemSlot >= 0 && world != null && economyHero != null
                ? world.GetSellRefund(economyHero, dragItemSlot)
                : 0;
            bool active = refund > 0;
            bool hot = active && relicShopPanel.worldBound.Contains(panelPos);
            HudChrome.SetClass(relicShopPanel, "sell-drop-active", active);
            HudChrome.SetClass(relicShopPanel, "sell-drop-hot", hot);
            shopFooterHintLabel.text = active
                ? (hot ? $"ОТПУСТИТЕ, ЧТОБЫ ПРОДАТЬ (+{refund:N0} з.)" : $"ПЕРЕТАЩИТЕ СЮДА ДЛЯ ПРОДАЖИ (+{refund:N0} з.)")
                : DefaultShopFooterHint;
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
            HudChrome.SetClass(relicShopPanel, "sell-drop-active", false);
            HudChrome.SetClass(relicShopPanel, "sell-drop-hot", false);
            if (shopFooterHintLabel != null) shopFooterHintLabel.text = DefaultShopFooterHint;
            HudChrome.SetDisplay(itemDragGhost, DisplayStyle.None);
        }

        bool IsItemConcealed(Unit hero, int slot) =>
            slot >= 0 && slot < ItemCatalog.MainSlotCount && HudPerception.InventoryEffect(ownHero, hero) != null;

        void UpdateEconomy(Simulation world, Unit hero, bool readOnly = false, bool showItemKeycaps = false)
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
                shopQuickBuy?.Update(null, null, readOnly: true, shopOpen: false, matchReset: true);
                return;
            }

            HudChrome.SetDisplay(economyCard, DisplayStyle.Flex);
            shopQuickBuy?.Update(world, hero, readOnly, shopOpen: !readOnly && shopOpen, matchReset: false);

            if (readOnly)
            {
                shopOpen = false;
                grailOpen = false;
                stashOpen = false;
                ResetStashDockShift();
                CloseItemContextMenu();
                ClearItemDragVisuals();
                bool showEnemyGold = ownHero != null && ownHero.CanSeeEnemyGold && hero.IsHostile(ownHero);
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
                    string goldText = $"{hero.Gold:N0}";
                    if (goldLabel != null) goldLabel.text = goldText;
                    if (shopGoldLabel != null) shopGoldLabel.text = goldText;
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
                    HudChrome.SetDisplay(view.Keycap, (!readOnly || showItemKeycaps) && !duelItemLocked);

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

            var grailMaster = world.GetMaster(hero);
            bool devoursGrail = grailMaster != null && MasterCore.DevoursOwnGrailShards(grailMaster.Loadout);
            int devouredShards = devoursGrail ? (MasterCoreAbility.Of(grailMaster)?.DevouredGrailShards ?? 0) : 0;
            int grailDisplaySig = devoursGrail ? -(devouredShards + 1) : hero.GrailShards;

            if (grailDisplaySig != shownGrailShards)
            {
                shownGrailShards = grailDisplaySig;
                if (grailToggleBtn != null)
                    grailToggleBtn.text = devoursGrail
                        ? (devouredShards > 0 ? $"Грааль · +{devouredShards}" : "Грааль")
                        : (hero.GrailShards > 0 ? $"Грааль · {hero.GrailShards}" : "Грааль");
                if (grailShardsLabel != null)
                    grailShardsLabel.text = devoursGrail
                        ? $"поглощено: {devouredShards} (+{devouredShards} макс. печ.)"
                        : $"осколки: {hero.GrailShards}";
            }
            HudChrome.SetClass(grailToggleBtn, "highlight", !devoursGrail && hero.GrailShards > 0);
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
                    bool defaultUpg = devoursGrail && b == RoundState.BoonMasterUpgrade && grailMaster.MasterUpgraded;
                    bool used = defaultUpg || hero.HasGrailBoon(b);
                    bool avail = !devoursGrail && !used && hero.GrailShards > 0;
                    int stateCode = defaultUpg ? 3 : devoursGrail ? 4 : used ? 2 : avail ? 1 : 0;
                    if (stateCode != shownGrailBoonStates[b - 1])
                    {
                        shownGrailBoonStates[b - 1] = stateCode;
                        HudChrome.SetClass(card, "used", used);
                        HudChrome.SetClass(card, "available", avail);
                        HudChrome.SetClass(card, "locked", !used && !avail);
                        if (stateLbl != null)
                            stateLbl.text = defaultUpg ? "ПО УМОЛЧ." : devoursGrail ? "ПОГЛОЩЕНО" : used ? "ВЗЯТО" : avail ? "ВЫБРАТЬ" : "1 ОСК.";
                    }
                }
            }

            SetDisplay(relicShopPanel, shopOpen ? DisplayStyle.Flex : DisplayStyle.None);
            if (relicShopPanel != null && shopOpen)
            {
                if (shopQuickBuy != null && shopQuickBuy.StickyVersion != shownShopPinsVersion)
                    SyncShopCardPinButtons();
                SyncShopQuickBuyToggleButton();
                if (shopGoldLabel != null && string.IsNullOrEmpty(shopGoldLabel.text))
                    shopGoldLabel.text = $"{hero.Gold:N0}";
                int baseHeaderState = world.Rounds.UniversalShop ? 3 : inOwnBase ? 2 : inEnemyBase ? 1 : 0;
                if (baseHeaderState != shownBaseShopHeaderState)
                {
                    shownBaseShopHeaderState = baseHeaderState;
                    if (baseShopHeader != null)
                    {
                        baseShopHeader.text = baseHeaderState switch
                        {
                            3 => "ВЕЗДЕ · ЦЕНА 1×",
                            2 => "НА БАЗЕ · ЦЕНА 1×",
                            1 => "ЧУЖАЯ БАЗА · 1× (БЕЗ ТАЙНИКА)",
                            _ => "ВНЕ БАЗЫ · РАСХОДНИКИ ×1.5",
                        };
                        HudChrome.SetClass(baseShopHeader, "universal", baseHeaderState == 3);
                        HudChrome.SetClass(baseShopHeader, "enemy", baseHeaderState == 1);
                        HudChrome.SetClass(baseShopHeader, "remote", baseHeaderState == 0);
                    }
                    if (shopZoneDot != null)
                    {
                        HudChrome.SetClass(shopZoneDot, "universal", baseHeaderState == 3);
                        HudChrome.SetClass(shopZoneDot, "enemy", baseHeaderState == 1);
                        HudChrome.SetClass(shopZoneDot, "remote", baseHeaderState == 0);
                    }
                    bool away = baseHeaderState == 0;
                    if (shopConsumablesBadge != null)
                    {
                        shopConsumablesBadge.text = away ? "ВНЕ БАЗЫ ×1.5" : "ДОСТУПНЫ ВЕЗДЕ";
                        HudChrome.SetClass(shopConsumablesBadge, "remote", away);
                    }
                    if (shopArtifactsBadge != null)
                    {
                        shopArtifactsBadge.text = away ? "ТОЛЬКО НА БАЗЕ" : "ЗАЩИТА И СИЛА";
                        HudChrome.SetClass(shopArtifactsBadge, "locked", away);
                    }
                    if (shopReactionsBadge != null)
                    {
                        shopReactionsBadge.text = away ? "ТОЛЬКО НА БАЗЕ · КД 20 С" : "ОБЩИЙ КД 20 С";
                        HudChrome.SetClass(shopReactionsBadge, "locked", away);
                    }
                    if (masterSectionPill != null)
                    {
                        masterSectionPill.text = away ? "ТОЛЬКО НА БАЗЕ" : "КОМАНДНЫЕ ПЕЧАТИ";
                        HudChrome.SetClass(masterSectionPill, "locked", away);
                    }
                }
                for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
                {
                    var card = baseShopCards[i];
                    if (card == null) continue;
                    var itemId = ItemCatalog.BaseShopItems[i];
                    int itemCost = world.GetBaseShopItemCost(hero, itemId);
                    bool isRemotePrice = !inBaseShop && !world.Rounds.UniversalShop && ItemCatalog.IsBuyableAnywhere(itemId);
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
                    bool locationAllowed = inBaseShop || world.Rounds.UniversalShop || ItemCatalog.IsBuyableAnywhere(itemId);
                    bool affordable = hero.Gold >= itemCost;
                    bool hasRoom = world.CanReceiveItem(hero, itemId, projected: false, allowStash: inOwnBase);
                    int stateCode = !locationAllowed ? 1
                        : !inStock ? 2
                        : !affordable ? 3
                        : !hasRoom ? 4
                        : 5;
                    if (stateCode != shownShopStateKey[i])
                    {
                        shownShopStateKey[i] = stateCode;
                        HudChrome.SetClass(card, "can-buy", stateCode == 5);
                        HudChrome.SetClass(card, "locked-base", stateCode == 1);
                        HudChrome.SetClass(card, "out-of-stock", stateCode == 2);
                        HudChrome.SetClass(card, "unaffordable", stateCode == 3);
                        HudChrome.SetClass(card, "no-room", stateCode == 4);
                    }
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
                        bool canShopMaster = inBaseShop || world.Rounds.UniversalShop;
                        int curSeals = shopMaster.MasterMana;
                        int maxSeals = shopMaster.MasterMaxMana;
                        bool sealsNeedRefill = curSeals < maxSeals;
                        int sealState = !canShopMaster ? 1
                            : !hero.IsAlive ? 2
                            : !sealsNeedRefill ? 3
                            : hero.Gold < sealCost ? 4
                            : 5;
                        int sealSig = (sealState << 12) ^ (curSeals << 6) ^ maxSeals;
                        if (sealSig != shownMasterSealSig)
                        {
                            shownMasterSealSig = sealSig;
                            HudChrome.SetClass(masterSealCard, "can-buy", sealState == 5);
                            HudChrome.SetClass(masterSealCard, "locked-base", sealState == 1);
                            HudChrome.SetClass(masterSealCard, "service-idle", sealState == 2 || sealState == 3);
                            HudChrome.SetClass(masterSealCard, "unaffordable", sealState == 4);
                            if (masterSealStatusLabel != null)
                            {
                                masterSealStatusLabel.text = sealState switch
                                {
                                    1 => "На базе",
                                    2 => "Мёртв",
                                    3 => $"{curSeals}/{maxSeals} макс.",
                                    _ => $"{curSeals}/{maxSeals}",
                                };
                            }
                        }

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
                        int refreshState = !canShopMaster ? 1
                            : !hero.IsAlive ? 2
                            : !anyMasterCd ? 3
                            : hero.Gold < refreshCost ? 4
                            : 5;
                        if (refreshState != shownMasterRefreshSig)
                        {
                            shownMasterRefreshSig = refreshState;
                            HudChrome.SetClass(masterRefreshCard, "can-buy", refreshState == 5);
                            HudChrome.SetClass(masterRefreshCard, "locked-base", refreshState == 1);
                            HudChrome.SetClass(masterRefreshCard, "service-idle", refreshState == 2 || refreshState == 3);
                            HudChrome.SetClass(masterRefreshCard, "unaffordable", refreshState == 4);
                            if (masterRefreshStatusLabel != null)
                            {
                                masterRefreshStatusLabel.text = refreshState switch
                                {
                                    1 => "На базе",
                                    2 => "Мёртв",
                                    3 => "Готовы",
                                    _ => "Сбросить",
                                };
                            }
                        }
                    }
                }
                bool hasHeroRelic = relicId != ItemId.None;
                SetDisplay(relicShopSection, hasHeroRelic ? DisplayStyle.Flex : DisplayStyle.None);
                if (hasHeroRelic)
                {
                    if (hero.Loadout != shownRelicLoadout || relicCost != shownRelicCost)
                    {
                        shownRelicLoadout = hero.Loadout;
                        shownRelicCost = relicCost;
                        var tex = ItemVisual.IconOf(relicId) ?? ItemVisual.RelicTokenIcon;
                        if (relicOfferIcon != null)
                            relicOfferIcon.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                        if (relicOfferTitle != null)
                            relicOfferTitle.text = ItemVisual.TitleOf(relicId);
                        if (relicOfferCost != null)
                            relicOfferCost.text = $"{relicCost:N0} з.";
                    }
                    bool canShopRelicHere = inBaseShop || world.Rounds.UniversalShop;
                    bool canBuyRelicNow = !hasRelic && canShopRelicHere && hero.Gold >= relicCost && hasRelicSlot;
                    HudChrome.SetClass(relicOffer, "owned", hasRelic);
                    HudChrome.SetClass(relicOffer, "can-buy", canBuyRelicNow);
                    HudChrome.SetClass(relicOffer, "locked-base", !hasRelic && !canShopRelicHere);
                    SetDisplay(relicProgressTrack, !hasRelic ? DisplayStyle.Flex : DisplayStyle.None);
                    if (!hasRelic && relicProgressFill != null)
                    {
                        int pct = relicCost > 0 ? Mathf.Clamp(Mathf.RoundToInt(hero.Gold * 100f / relicCost), 0, 100) : 100;
                        if (pct != shownRelicProgressPct)
                        {
                            shownRelicProgressPct = pct;
                            relicProgressFill.style.width = Length.Percent(pct);
                        }
                    }
                    if (relicOfferStatus != null)
                    {
                        int statusKind = hasRelic ? 1
                            : !canShopRelicHere ? 2
                            : hero.Gold < relicCost ? 3
                            : !hasRelicSlot ? (inOwnBase ? 4 : 6)
                            : 5;
                        int missingGold = statusKind == 3 ? Math.Max(0, relicCost - hero.Gold) : -1;
                        if (statusKind != shownRelicStatusKind || missingGold != shownRelicStatusGold || relicCost != shownRelicStatusCost)
                        {
                            shownRelicStatusKind = statusKind;
                            shownRelicStatusGold = missingGold;
                            shownRelicStatusCost = relicCost;
                            relicOfferStatus.text = statusKind switch
                            {
                                1 => "Получена · Комбо G открыто",
                                2 => hero.Gold >= relicCost ? "Золота хватает · Подойдите к базе" : $"На базе · Не хватает {Math.Max(0, relicCost - hero.Gold):N0} з.",
                                3 => $"Не хватает {missingGold:N0} з. ({hero.Gold:N0} / {relicCost:N0})",
                                4 => "Инвентарь и тайник заполнены",
                                6 => "Нужен свободный слот в инвентаре",
                                _ => "Готово к покупке · Открывает комбо G",
                            };
                            HudChrome.SetClass(relicOfferStatus, "ready", canBuyRelicNow);
                        }
                    }
                    if (buyRelicBtn != null)
                    {
                        int buyBtnState = (hasRelic ? 2 : 0) | (canBuyRelicNow ? 1 : 0);
                        if (buyBtnState != shownBuyRelicBtnState)
                        {
                            shownBuyRelicBtnState = buyBtnState;
                            buyRelicBtn.text = hasRelic ? "ПОЛУЧЕНА" : "КУПИТЬ";
                            buyRelicBtn.SetEnabled(canBuyRelicNow);
                        }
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
