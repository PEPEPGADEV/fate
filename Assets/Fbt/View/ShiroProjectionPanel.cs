using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Shirou's Projection ("Trace On") workshop modal: zero-scroll symmetric item catalog on the left,
    /// procedural Unlimited Blade Works gears &amp; Magic Circuit backdrop, live Command Seal pips in the header,
    /// and a Structural Analysis blueprint inspector on the right with one-click casting.
    /// </summary>
    public sealed class ShiroProjectionPanel
    {
        enum ItemCategory : byte { BaseShop, BlackMarket, Special, Relic }

        sealed class ItemCard
        {
            public ItemId Item;
            public VisualElement Root, ProgressTrack, ProgressFill;
            public Label Cost, ActionLabel;
            public int ShownCost = -1, ShownDone = -1, ShownPlanned = -1, ShownFreeUsed = -1, ShownCastTenths = -1;
            public bool ShownCanCast, ShownActive, ShownInspected;
            public string ShownReject;
        }

        static readonly Color FrameTop = HudTheme.Hex(0x111828);
        static readonly Color FrameBottom = HudTheme.Hex(0x080B13);
        static readonly Color ForgeBorder = HudTheme.Hex(0xD87B32);
        static readonly Color TraceCyan = HudTheme.Hex(0x48DCFF);
        static readonly Color ForgeAmber = HudTheme.Hex(0xF2923C);
        static readonly Color ReadyEmerald = HudTheme.Hex(0x5FE87C);
        static readonly Color BlockedCrimson = HudTheme.Hex(0xE8404B);

        readonly Action<int, ItemId> onSelectProjection;
        readonly VisualElement overlay, groupsHost, activeBanner, activeBannerFill;
        readonly VisualElement bpReticleCanvas, bpIcon, bpProgTrack, bpProgFill;
        readonly SealPipsView sealsPips;
        readonly Label stagePill, discountPill, subtitleLabel, sealsLabel, freeLabel, activeBannerText, feedbackLabel;
        readonly Label bpCategoryLabel, bpTitle, bpPriceVal, bpProgressVal, bpCastVal, bpNote;
        readonly VisualElement bpDescHost;
        readonly ScrollView bpDescScroll;
        readonly List<ItemCard> cards = new List<ItemCard>(18);

        int boundAbilityIndex = 4;
        string builtHeroLoadout, shownBpReject;
        Label bmGroupTitle;
        int shownSubGoldPerMana = -1, shownSubSecTenths = -1, shownSubBmBonus = -1, shownSubMaxFree = -1;
        int shownMasterUpgraded = -1;
        ItemId hoveredItem, lastHoveredItem, shownActiveItem, shownInspectedItem = (ItemId)255;
        float feedbackUntil, bpReticleProgress;
        Simulation currentWorld;
        Unit currentHero, currentMaster;
        Color bpReticleAccent = TraceCyan;
        bool bpReticleActive, shownBpCanCast, shownBpActive;
        int shownMana = -1, shownMaxMana = -1, shownFree = -1, shownMaxFree = -1, shownStage = -1, shownDiscount = -1, shownWtf = -1;
        int shownActiveTenths = -1, shownActiveDone = -1;
        int shownBpCost = -1, shownBpDone = -1, shownBpPlanned = -1, shownBpFreeUsed = -1, shownBpTenths = -1;
        Texture2D idleEmblemTex;

        public bool IsOpen { get; private set; }

        public ShiroProjectionPanel(VisualElement root, GameNet net, Action<int, ItemId> onSelectProjection)
        {
            _ = net;
            this.onSelectProjection = onSelectProjection;

            overlay = El("overlay", "shiro-projection-overlay", ignorePick: false, extraClass: "shiro-overlay");
            overlay.style.display = DisplayStyle.None;
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && e.target == overlay) { e.StopPropagation(); GameAudioManager.PlayUiClick(); Close(); }
            });

            var window = El("shiro-window", "shiro-projection-window", ignorePick: false, extraClass: "chamfer-host");
            window.Insert(0, new ChamferFrame(cut: 12f, border: ForgeBorder, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.06f, top: FrameTop, bottom: FrameBottom));
            var backdropArt = new VisualElement { name = "shiro-backdrop-art", pickingMode = PickingMode.Ignore };
            backdropArt.StretchToParentSize();
            backdropArt.generateVisualContent += DrawWorkshopBackdrop;
            window.Insert(1, backdropArt);

            // Header: Shirou portrait + Trace On title/stage/discount | Seal pips + Close
            var header = El("shiro-header", ignorePick: false);
            var headerLeft = El("shiro-header-left");
            var portrait = El("shiro-portrait");
            var shiroVis = HeroVisual.For(Loadouts.Shiro);
            if (shiroVis?.PortraitTexture != null) portrait.style.backgroundImage = new StyleBackground(shiroVis.PortraitTexture);
            headerLeft.Add(portrait);

            var titleCol = El("shiro-title-col");
            var titleRow = El("shiro-title-row");
            titleRow.Add(Lbl("TRACE ON", "shiro-trace-chip"));
            titleRow.Add(Lbl("ПРОЕКЦИЯ ШИРО", "shiro-title"));
            stagePill = Lbl("ЭТАП 3 / 7", "shiro-stage-pill", "shiro-stage-pill");
            discountPill = Lbl("СКИДКА −25%", "shiro-discount-pill", "shiro-discount-pill");
            titleRow.Add(stagePill);
            titleRow.Add(discountPill);
            subtitleLabel = Lbl("1 000 з. = 1 п. · −5%/этап · ЧР +75% · +1 беспл./раунд (до 3) · прогресс сохраняется", "shiro-subtitle");
            titleCol.Add(titleRow);
            titleCol.Add(subtitleLabel);
            headerLeft.Add(titleCol);

            var headerRight = El("shiro-header-right", ignorePick: false);
            var sealsBox = El("shiro-seals-box");
            sealsLabel = Lbl("Печати: 0 / 3", "shiro-seals-text", "shiro-seals-label");
            sealsPips = new SealPipsView();
            sealsPips.AddToClassList("shiro-seals-pips");
            freeLabel = Lbl("Беспл. проекции: 0 / 3", "shiro-seals-text", "shiro-free-label");
            freeLabel.style.fontSize = 10f;
            freeLabel.style.marginTop = 3f;
            freeLabel.style.marginBottom = 0f;
            sealsBox.Add(sealsLabel);
            sealsBox.Add(sealsPips);
            sealsBox.Add(freeLabel);

            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); Close(); }) { name = "shiro-close-btn", text = "✕", tooltip = "Закрыть (Esc)" };
            closeBtn.AddToClassList("shiro-close-btn");
            headerRight.Add(sealsBox);
            headerRight.Add(closeBtn);
            header.Add(headerLeft);
            header.Add(headerRight);
            window.Add(header);

            activeBanner = El("shiro-active-banner", "shiro-active-banner");
            activeBannerFill = El("shiro-active-fill");
            activeBannerText = Lbl("", "shiro-active-text");
            activeBanner.Add(activeBannerFill);
            activeBanner.Add(activeBannerText);
            activeBanner.Add(Lbl("S — прервать", "shiro-active-hint"));
            window.Add(activeBanner);

            // Split body: Left symmetric item catalog + Right Structural Analysis blueprint inspector
            var body = El("shiro-body", ignorePick: false);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("shiro-catalog-scroll");
            groupsHost = El("shiro-groups-host", "shiro-groups-host", ignorePick: false);
            scroll.Add(groupsHost);
            body.Add(scroll);

            var inspector = El("shiro-inspector", "shiro-inspector", ignorePick: false);
            var bpHead = El("shiro-bp-head");
            bpHead.Add(Lbl("СТРУКТУРНЫЙ АНАЛИЗ", "shiro-bp-eyebrow"));
            bpCategoryLabel = Lbl("TRACE ON", "shiro-bp-cat");
            bpHead.Add(bpCategoryLabel);
            inspector.Add(bpHead);

            var bpStage = El("shiro-bp-stage");
            bpReticleCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            bpReticleCanvas.StretchToParentSize();
            bpReticleCanvas.generateVisualContent += DrawBlueprintReticle;
            bpIcon = El("shiro-bp-icon");
            bpStage.Add(bpReticleCanvas);
            bpStage.Add(bpIcon);
            inspector.Add(bpStage);

            bpTitle = Lbl("Оценка конструкции", "shiro-bp-title");
            inspector.Add(bpTitle);

            var metrics = El("shiro-bp-metrics");
            metrics.Add(BuildMetricRow("Стоимость", out bpPriceVal));
            metrics.Add(BuildMetricRow("Прогресс", out bpProgressVal));
            bpProgTrack = El("shiro-bp-prog-track");
            bpProgFill = El("shiro-bp-prog-fill");
            bpProgTrack.Add(bpProgFill);
            metrics.Add(bpProgTrack);
            metrics.Add(BuildMetricRow("Этот каст", out bpCastVal, isLast: true));
            inspector.Add(metrics);

            bpDescScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
                mouseWheelScrollSize = 28f,
            };
            bpDescScroll.AddToClassList("shiro-bp-desc-scroll");
            bpDescHost = new VisualElement { pickingMode = PickingMode.Ignore };
            bpDescScroll.Add(bpDescHost);
            inspector.Add(bpDescScroll);

            bpNote = Lbl("ЛКМ по карточке — начать проекцию · нельзя продать за золото", "shiro-bp-note");
            inspector.Add(bpNote);

            body.Add(inspector);
            window.Add(body);
            feedbackLabel = Lbl("", "shiro-feedback", "shiro-feedback");
            window.Add(feedbackLabel);
            overlay.Add(window);

            // Insert before #menu so the F10 sandbox drawer stays accessible beside the modal.
            var host = root?.Q("hud-root") ?? root;
            var menuEl = host?.Q("menu");
            if (host != null)
            {
                int idx = menuEl != null ? host.IndexOf(menuEl) : -1;
                if (idx >= 0) host.Insert(idx, overlay);
                else host.Add(overlay);
            }
        }

        public void Open(Unit hero, Unit master, int abilityIndex)
        {
            boundAbilityIndex = abilityIndex;
            currentHero = hero;
            currentMaster = master;
            hoveredItem = lastHoveredItem = ItemId.None;
            feedbackUntil = 0f;
            if (feedbackLabel != null) feedbackLabel.style.display = DisplayStyle.None;
            InvalidateCaches();
            IsOpen = true;
            overlay.style.display = DisplayStyle.Flex;
            if (currentWorld != null) Refresh(currentWorld, hero, master);
        }

        public void Toggle(Unit hero, Unit master, int abilityIndex) { if (IsOpen) Close(); else Open(hero, master, abilityIndex); }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            overlay.style.display = DisplayStyle.None;
            hoveredItem = lastHoveredItem = ItemId.None;
        }

        public void Update(Simulation world, Unit hero, Unit master)
        {
            currentWorld = world;
            currentHero = hero;
            currentMaster = master;
            if (!IsOpen) return;
            if (world == null || hero == null || master == null || ResolveAbility(master) == null) { Close(); return; }
            Refresh(world, hero, master);
        }

        IItemProjectionAbility ResolveAbility(Unit master) =>
            master != null && currentWorld != null && boundAbilityIndex >= 0 && boundAbilityIndex < master.Abilities.Count
                ? (currentWorld.ActiveForm(master, boundAbilityIndex) as IItemProjectionAbility ?? ShiroProjection.Of(master))
                : ShiroProjection.Of(master);

        void InvalidateCaches()
        {
            shownMana = shownMaxMana = shownFree = shownMaxFree = shownStage = shownDiscount = shownWtf = -1;
            shownMasterUpgraded = -1;
            shownActiveTenths = shownActiveDone = shownBpCost = shownBpDone = shownBpPlanned = shownBpFreeUsed = shownBpTenths = -1;
            shownActiveItem = ItemId.None;
            shownInspectedItem = (ItemId)255;
            shownSubGoldPerMana = shownSubSecTenths = shownSubBmBonus = shownSubMaxFree = -1;
            shownBpReject = null;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                c.ShownCost = c.ShownDone = c.ShownPlanned = c.ShownFreeUsed = c.ShownCastTenths = -1;
                c.ShownReject = null;
            }
        }

        void RebuildGroups(Unit hero, IItemProjectionAbility proj)
        {
            builtHeroLoadout = hero?.Loadout ?? "";
            hoveredItem = lastHoveredItem = ItemId.None;
            groupsHost.Clear();
            cards.Clear();

            int bmBonus = proj is ShiroProjection sp ? sp.BlackMarketCostBonusPercent : 75;
            bmGroupTitle = null;
            AddGroup("Лавка базы", ItemCatalog.BaseShopItems, ItemCategory.BaseShop, isFirst: true, headClass: null);
            bmGroupTitle = AddGroup($"Чёрный рынок (+{bmBonus}%)", ItemCatalog.BlackMarketExclusives, ItemCategory.BlackMarket, isFirst: false, headClass: "head-market");

            var relic = hero != null ? ItemCatalog.RelicForHero(hero.Loadout) : ItemId.None;
            if (relic != ItemId.None)
            {
                var combined = new ItemId[ItemCatalog.ProjectionSpecialItems.Length + 1];
                Array.Copy(ItemCatalog.ProjectionSpecialItems, combined, ItemCatalog.ProjectionSpecialItems.Length);
                combined[combined.Length - 1] = relic;
                AddGroup("Особые артефакты и реликвия", combined, ItemCategory.Special, isFirst: false, headClass: "head-special");
            }
            else
            {
                AddGroup("Особые артефакты", ItemCatalog.ProjectionSpecialItems, ItemCategory.Special, isFirst: false, headClass: "head-special");
            }
            InvalidateCaches();
        }

        Label AddGroup(string heading, ItemId[] items, ItemCategory defaultCat, bool isFirst, string headClass)
        {
            var visible = new List<ItemId>(items.Length);
            for (int i = 0; i < items.Length; i++)
                if (!ItemCatalog.IsProjectionForbidden(items[i]))
                    visible.Add(items[i]);
            if (visible.Count == 0) return null;

            var head = El("shiro-group-head");
            if (isFirst) head.AddToClassList("group-first");
            if (headClass != null) head.AddToClassList(headClass);
            var titleLbl = Lbl(heading.ToUpperInvariant(), "shiro-group-title");
            head.Add(titleLbl);
            head.Add(El("shiro-group-line"));
            head.Add(Lbl(visible.Count.ToString(), "shiro-group-count"));
            groupsHost.Add(head);

            bool wide = visible.Count == 2 || visible.Count == 4;
            var grid = El("shiro-grid", ignorePick: false);
            for (int i = 0; i < visible.Count; i++)
            {
                var item = visible[i];
                var cat = ItemCatalog.IsRelic(item) ? ItemCategory.Relic : defaultCat;
                var card = CreateCard(item, cat, wide);
                grid.Add(card.Root);
                cards.Add(card);
            }
            groupsHost.Add(grid);
            return titleLbl;
        }

        ItemCard CreateCard(ItemId item, ItemCategory cat, bool wide)
        {
            var rootEl = El("shiro-card", $"shiro-item-{(int)item}", ignorePick: false, extraClass: wide ? "card-wide" : "card-tri");
            if (cat == ItemCategory.BlackMarket) rootEl.AddToClassList("cat-market");
            else if (cat == ItemCategory.Special) rootEl.AddToClassList("cat-special");
            else if (cat == ItemCategory.Relic) rootEl.AddToClassList("cat-relic");

            var icon = El("shiro-card-icon");
            var tex = ItemVisual.IconOf(item);
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);

            var col = El("shiro-card-col");
            var top = El("shiro-card-top");
            var cost = Lbl("", "shiro-card-cost");
            top.Add(Lbl(ItemVisual.TitleOf(item), "shiro-card-title"));
            top.Add(cost);

            var actionLbl = Lbl("", "shiro-card-action");
            col.Add(top);
            col.Add(actionLbl);

            var progTrack = El("shiro-card-prog-track");
            var progFill = El("shiro-card-prog-fill");
            progTrack.Add(progFill);
            rootEl.Add(icon);
            rootEl.Add(col);
            rootEl.Add(progTrack);

            var card = new ItemCard { Item = item, Root = rootEl, Cost = cost, ActionLabel = actionLbl, ProgressTrack = progTrack, ProgressFill = progFill };
            rootEl.RegisterCallback<PointerEnterEvent>(_ => SetHoveredItem(item));
            rootEl.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredItem == item) SetHoveredItem(ItemId.None); });
            rootEl.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) { e.StopPropagation(); TrySelectItem(item); } });
            return card;
        }

        void SetHoveredItem(ItemId item)
        {
            if (item != ItemId.None) lastHoveredItem = item;
            if (hoveredItem == item) return;
            hoveredItem = item;
            var proj = ResolveAbility(currentMaster);
            var inspected = ResolveInspectedItem(proj, currentMaster);
            for (int i = 0; i < cards.Count; i++)
            {
                bool match = cards[i].Item == inspected;
                if (cards[i].ShownInspected != match)
                {
                    cards[i].ShownInspected = match;
                    cards[i].Root.EnableInClassList("is-inspected", match);
                }
            }
            RefreshDetails(force: false, proj, inspected);
        }

        void TrySelectItem(ItemId item)
        {
            var proj = ResolveAbility(currentMaster);
            if (currentWorld == null || currentMaster == null || proj == null) return;
            if (!proj.CanStartProjection(currentWorld, currentMaster, item, out string reason))
            {
                feedbackLabel.text = reason ?? "НЕДОСТУПНО";
                feedbackLabel.style.display = DisplayStyle.Flex;
                feedbackUntil = Time.unscaledTime + 1.8f;
                return;
            }
            GameAudioManager.PlayUiClick();
            Close();
            onSelectProjection?.Invoke(boundAbilityIndex, item);
        }

        ItemId ResolveInspectedItem(IItemProjectionAbility proj, Unit master)
        {
            if (hoveredItem != ItemId.None) return hoveredItem;
            if (lastHoveredItem != ItemId.None) return lastHoveredItem;
            if (master?.Casting is IItemProjectionAbility active && active.ActiveItem != ItemId.None) return active.ActiveItem;
            if (proj == null) return ItemId.None;

            ItemId bestItem = ItemId.None;
            float bestFrac = 0f;
            for (int i = 0; i < cards.Count; i++)
            {
                var item = cards[i].Item;
                int done = proj.GetProgress(item);
                if (done <= 0) continue;
                float frac = (float)done / Math.Max(1, proj.CostInSeals(item, master));
                if (frac > bestFrac) { bestFrac = frac; bestItem = item; }
            }
            return bestItem;
        }

        void Refresh(Simulation world, Unit hero, Unit master)
        {
            var proj = ResolveAbility(master);
            if (proj == null) return;
            if (hero.Loadout != builtHeroLoadout) RebuildGroups(hero, proj);

            int mana = master.MasterMana, maxMana = Math.Max(1, master.MasterMaxMana);
            int free = proj.FreeProjections, maxFree = Math.Max(0, proj.MaxFreeProjections);
            int discount = proj.DiscountPercent(master), wtfFlag = world.Wtf ? 1 : 0;
            int upgFlag = master.MasterUpgraded ? 1 : 0;
            int stage = ShiroEvolutionModifier.Of(master)?.HighestStage ?? ResolveHighestStage(master);

            bool detailsDirty = false;
            if (upgFlag != shownMasterUpgraded)
            {
                shownMasterUpgraded = upgFlag;
                detailsDirty = true;
                if (bmGroupTitle != null)
                {
                    int bmBonus = proj is ShiroProjection spUpg ? spUpg.BlackMarketCostBonusPercent : 75;
                    bmGroupTitle.text = master.MasterUpgraded
                        ? $"ЧЁРНЫЙ РЫНОК (+{bmBonus}%)"
                        : $"ЧЁРНЫЙ РЫНОК (+{bmBonus}% · НУЖНО УЛУЧШЕНИЕ МАСТЕРА)";
                }
            }
            if (stage != shownStage) { shownStage = stage; stagePill.text = $"ЭТАП {stage} / 7"; }
            if (discount != shownDiscount)
            {
                shownDiscount = discount;
                detailsDirty = true;
                discountPill.style.display = discount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (discount > 0) discountPill.text = $"СКИДКА −{discount}%";
            }
            if (mana != shownMana || maxMana != shownMaxMana || wtfFlag != shownWtf)
            {
                shownMana = mana; shownMaxMana = maxMana; shownWtf = wtfFlag;
                sealsLabel.text = world.Wtf ? $"Печати: {mana} / {maxMana} · WTF" : $"Печати: {mana} / {maxMana}";
                sealsPips.SetSeals(mana, maxMana);
            }
            if (free != shownFree || maxFree != shownMaxFree)
            {
                shownFree = free; shownMaxFree = maxFree;
                detailsDirty = true;
                freeLabel.text = $"Беспл. проекции: {free} / {maxFree}";
                freeLabel.style.color = free > 0 ? TraceCyan : HudTheme.Hex(0x8E9BB0);
            }

            if (proj is ShiroProjection sp)
            {
                int secTenths = Mathf.RoundToInt(sp.SecondsPerMana * 10f);
                if (sp.GoldPerMana != shownSubGoldPerMana || secTenths != shownSubSecTenths
                    || sp.BlackMarketCostBonusPercent != shownSubBmBonus || sp.MaxFreeProjections != shownSubMaxFree)
                {
                    shownSubGoldPerMana = sp.GoldPerMana;
                    shownSubSecTenths = secTenths;
                    shownSubBmBonus = sp.BlackMarketCostBonusPercent;
                    shownSubMaxFree = sp.MaxFreeProjections;
                    subtitleLabel.text = $"{sp.GoldPerMana:N0} з. = 1 п. · {sp.SecondsPerMana:0.#} с/п. · −{ShiroEvolution.StageDiscountPercent}%/этап · ЧР +{sp.BlackMarketCostBonusPercent}% · +1 беспл./раунд (до {sp.MaxFreeProjections})";
                }
            }

            if (feedbackUntil > 0f && Time.unscaledTime >= feedbackUntil)
            {
                feedbackUntil = 0f;
                feedbackLabel.style.display = DisplayStyle.None;
            }

            if (master.Casting is IItemProjectionAbility activeProj && activeProj.ActiveItem != ItemId.None)
            {
                int done = activeProj.GetProgress(activeProj.ActiveItem);
                int total = Math.Max(1, activeProj.CostInSeals(activeProj.ActiveItem, master));
                int tenths = Mathf.RoundToInt(Mathf.Max(0f, master.CastRemaining) * 10f);
                if (activeProj.ActiveItem != shownActiveItem || done != shownActiveDone || tenths != shownActiveTenths)
                {
                    shownActiveItem = activeProj.ActiveItem; shownActiveDone = done; shownActiveTenths = tenths;
                    activeBanner.style.display = DisplayStyle.Flex;
                    activeBannerText.text = $"Идёт проекция: {ItemVisual.TitleOf(activeProj.ActiveItem)} · {done}/{total} п. · осталось {master.CastRemaining:0.0} с";
                    activeBannerFill.style.width = new Length(Mathf.Clamp01((float)done / total) * 100f, LengthUnit.Percent);
                }
            }
            else if (shownActiveItem != ItemId.None || activeBanner.style.display != DisplayStyle.None)
            {
                shownActiveItem = ItemId.None;
                shownActiveDone = shownActiveTenths = -1;
                activeBanner.style.display = DisplayStyle.None;
            }

            var inspected = ResolveInspectedItem(proj, master);
            int availFree = world.Wtf ? 0 : Math.Max(0, proj.FreeProjections);
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                int cost = proj.CostInSeals(c.Item, master), done = proj.GetProgress(c.Item);
                int remaining = Math.Max(0, cost - done), planned = proj.PlannedSeals(world, master, c.Item);
                int freeUsed = Math.Min(planned, availFree);
                bool canCast = proj.CanStartProjection(world, master, c.Item, out string reject);
                bool isActive = proj.ActiveItem == c.Item && master.Casting == (Ability)proj;
                int castTenths = isActive ? Mathf.RoundToInt(Mathf.Max(0f, master.CastRemaining) * 10f) : -1;
                bool isInspected = c.Item == inspected;

                if (cost == c.ShownCost && done == c.ShownDone && planned == c.ShownPlanned && freeUsed == c.ShownFreeUsed
                    && canCast == c.ShownCanCast && isActive == c.ShownActive
                    && castTenths == c.ShownCastTenths && isInspected == c.ShownInspected
                    && string.Equals(reject, c.ShownReject, StringComparison.Ordinal))
                    continue;

                c.ShownCost = cost; c.ShownDone = done; c.ShownPlanned = planned; c.ShownFreeUsed = freeUsed;
                c.ShownCanCast = canCast; c.ShownActive = isActive; c.ShownCastTenths = castTenths;
                c.ShownInspected = isInspected; c.ShownReject = reject;

                bool hasProgress = done > 0, finishes = canCast && planned >= remaining;
                float dur = proj.PlannedDuration(world, master, c.Item);
                int sealsUsed = planned - freeUsed;
                c.Cost.text = hasProgress ? $"{done}/{cost} п." : $"{cost} п.";
                c.ProgressTrack.style.display = hasProgress ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasProgress) c.ProgressFill.style.width = new Length(Mathf.Clamp01((float)done / Math.Max(1, cost)) * 100f, LengthUnit.Percent);

                string spendText = freeUsed <= 0 ? $"{planned} п."
                    : sealsUsed <= 0 ? $"{freeUsed} беспл."
                    : $"{freeUsed}б+{sealsUsed}п";
                c.ActionLabel.text = isActive ? $"Проецируется · {master.CastRemaining:0.0} с"
                    : canCast ? (remaining == 0 ? "Завершить (оплачено)"
                        : finishes ? $"Создать · {spendText} · {dur:0.#} с"
                        : freeUsed > 0 ? $"Влить {spendText} · {dur:0.#} с"
                        : $"Влить {planned}/{remaining} п. · {dur:0.#} с")
                    : (reject ?? "Недоступно");

                c.Root.EnableInClassList("state-active", isActive);
                c.Root.EnableInClassList("state-progress", hasProgress && !isActive);
                c.Root.EnableInClassList("state-complete", !isActive && canCast && finishes);
                c.Root.EnableInClassList("state-infuse", !isActive && canCast && !finishes);
                c.Root.EnableInClassList("state-disabled", !isActive && !canCast);
                c.Root.EnableInClassList("is-inspected", isInspected);
            }

            RefreshDetails(force: detailsDirty, proj, inspected);
        }

        void RefreshDetails(bool force, IItemProjectionAbility proj, ItemId item)
        {

            if (item == ItemId.None || proj == null)
            {
                if (!force && shownInspectedItem == ItemId.None) return;
                shownInspectedItem = ItemId.None;
                bpCategoryLabel.text = "TRACE ON";
                SetCategoryClasses(bpCategoryLabel, ItemCategory.BaseShop);
                bpTitle.text = "Оценка конструкции";
                idleEmblemTex ??= Resources.Load<Texture2D>("Hud/shiro_f");
                bpIcon.style.backgroundImage = new StyleBackground(idleEmblemTex);

                int disc = proj != null ? proj.DiscountPercent(currentMaster) : 0;
                int free = proj != null ? proj.FreeProjections : 0;
                int maxFree = proj != null ? proj.MaxFreeProjections : 3;
                int idleBmBonus = proj is ShiroProjection spIdle ? spIdle.BlackMarketCostBonusPercent : 75;
                bpPriceVal.text = $"1 000 з. = 1 п. (ЧР +{idleBmBonus}%)";
                bpPriceVal.EnableInClassList("val-gold", true);
                bpProgressVal.text = disc > 0 ? $"Скидка −{disc}%" : "Сохраняется";
                SetValClass(bpProgressVal, disc > 0 ? "val-cyan" : null);
                bpProgTrack.style.display = DisplayStyle.None;
                bpCastVal.text = $"Беспл.: {free} / {maxFree}";
                SetValClass(bpCastVal, free > 0 ? "val-cyan" : "val-infuse");
                DescriptionBlocks.Populate(bpDescHost,
                    DescriptionBlocks.Create()
                        .Summary("Наведите на предмет для структурного анализа или нажмите ЛКМ, чтобы Широ появился за спиной героя и влил бесплатные проекции и Командные Печати.")
                        .Stat("Скидка этапов", $"{DescriptionBlocks.Guard("−5%")} за этап {DescriptionBlocks.Muted("(складывается с −25% на 5 этапе)")}")
                        .Stat("Беспл. проекции", $"с 3 этапа: {DescriptionBlocks.Guard("+1")} каждый раунд {DescriptionBlocks.Muted("(до 3, тратятся раньше печатей)")}")
                        .Note($"Предметы Чёрного рынка требуют Улучшения Мастера, стоят на +{idleBmBonus}% дороже, а активные ломаются после 1 использования · прогресс проекции сохраняется.")
                        .ToString(),
                    compact: true);
                bpDescScroll.scrollOffset = Vector2.zero;
                bpNote.text = "ЛКМ по карточке — начать проекцию · Esc — закрыть";
                UpdateBlueprintReticle(TraceCyan, 0f, false);
                return;
            }

            int cost = proj.CostInSeals(item, currentMaster), done = proj.GetProgress(item);
            int remaining = Math.Max(0, cost - done), planned = proj.PlannedSeals(currentWorld, currentMaster, item);
            int availFree = currentWorld != null && currentWorld.Wtf ? 0 : Math.Max(0, proj.FreeProjections);
            int freeUsed = Math.Min(planned, availFree);
            bool canCast = proj.CanStartProjection(currentWorld, currentMaster, item, out string reject);
            bool isActive = proj.ActiveItem == item && currentMaster?.Casting == (Ability)proj;
            int tenths = isActive && currentMaster != null ? Mathf.RoundToInt(Mathf.Max(0f, currentMaster.CastRemaining) * 10f) : -1;

            if (!force && item == shownInspectedItem && cost == shownBpCost && done == shownBpDone
                && planned == shownBpPlanned && freeUsed == shownBpFreeUsed && canCast == shownBpCanCast && isActive == shownBpActive
                && tenths == shownBpTenths && string.Equals(reject, shownBpReject, StringComparison.Ordinal))
                return;

            bool itemChanged = item != shownInspectedItem;
            shownInspectedItem = item; shownBpCost = cost; shownBpDone = done; shownBpPlanned = planned; shownBpFreeUsed = freeUsed;
            shownBpCanCast = canCast; shownBpActive = isActive; shownBpTenths = tenths; shownBpReject = reject;

            var cat = CategoryOf(item);
            bpCategoryLabel.text = cat switch { ItemCategory.BlackMarket => "ЧЁРНЫЙ РЫНОК", ItemCategory.Special => "ОСОБЫЙ", ItemCategory.Relic => "РЕЛИКВИЯ", _ => "ЛАВКА БАЗЫ" };
            SetCategoryClasses(bpCategoryLabel, cat);
            bpTitle.text = ItemVisual.TitleOf(item);
            bpIcon.style.backgroundImage = new StyleBackground(ItemVisual.IconOf(item));

            int effectiveGold = proj.EffectiveGoldCost(item);
            int discount = proj.DiscountPercent(currentMaster);
            int bmBonus = proj is ShiroProjection spBm ? spBm.BlackMarketCostBonusPercent : 75;
            string bmTag = ItemCatalog.IsBlackMarketExclusive(item) && bmBonus > 0 ? $" (+{bmBonus}%)" : "";
            bpPriceVal.text = discount > 0 ? $"{effectiveGold:N0} з.{bmTag} → {cost} п. (−{discount}%)" : $"{effectiveGold:N0} з.{bmTag} → {cost} п.";
            bpPriceVal.EnableInClassList("val-gold", true);

            float frac = Mathf.Clamp01((float)done / Math.Max(1, cost));
            bpProgressVal.text = $"{done} / {cost} п.";
            SetValClass(bpProgressVal, done > 0 ? "val-infuse" : null);
            bpProgTrack.style.display = DisplayStyle.Flex;
            bpProgFill.style.width = new Length(frac * 100f, LengthUnit.Percent);

            bool finishes = canCast && planned >= remaining;
            float dur = proj.PlannedDuration(currentWorld, currentMaster, item);
            int sealsUsed = planned - freeUsed;
            string bpSpend = freeUsed <= 0 ? $"{planned} п."
                : sealsUsed <= 0 ? $"{freeUsed} беспл."
                : $"{freeUsed} беспл. + {sealsUsed} п.";
            if (isActive && currentMaster != null)
            {
                bpCastVal.text = $"Проецируется · {currentMaster.CastRemaining:0.0} с";
                SetValClass(bpCastVal, "val-cyan");
                UpdateBlueprintReticle(TraceCyan, frac, true);
            }
            else if (canCast)
            {
                bpCastVal.text = remaining == 0 ? "Завершить (0.25 с)" : finishes ? $"Создаст: {bpSpend} · {dur:0.#} с" : $"Вольёт: {bpSpend} · {dur:0.#} с";
                SetValClass(bpCastVal, finishes ? "val-complete" : "val-infuse");
                UpdateBlueprintReticle(finishes ? ReadyEmerald : ForgeAmber, frac, false);
            }
            else
            {
                bpCastVal.text = reject ?? "Недоступно";
                SetValClass(bpCastVal, "val-disabled");
                UpdateBlueprintReticle(BlockedCrimson, frac, false);
            }

            if (itemChanged || force)
            {
                string desc = item == ItemId.ZelretchSword
                    ? DescriptionBlocks.Create()
                        .Summary("Воссозданная копия (базовый эффект): сбрасывает перезарядку всех способностей и предметов героя, кроме комбо G.")
                        .Note("1 заряд · исчезает после использования · нельзя продать за золото.")
                        .ToString()
                    : ItemVisual.DescribeItem(item, currentWorld, currentHero);
                if (ItemCatalog.BreaksAfterSingleUseWhenProjected(item))
                    desc = DescriptionBlocks.AppendHint(desc, "Воссозданная копия с Чёрного рынка: 1 использование, затем ломается · требует Улучшения Мастера.");
                DescriptionBlocks.Populate(bpDescHost, desc, compact: true);
                bpDescScroll.scrollOffset = Vector2.zero;
            }
            bpNote.text = canCast ? "ЛКМ по карточке — начать проекцию · нельзя продать за золото" : "Воссозданный предмет нельзя продать за золото";
        }

        void UpdateBlueprintReticle(Color accent, float progress, bool active)
        {
            if (bpReticleAccent == accent && Mathf.Approximately(bpReticleProgress, progress) && bpReticleActive == active) return;
            bpReticleAccent = accent; bpReticleProgress = progress; bpReticleActive = active;
            bpReticleCanvas?.MarkDirtyRepaint();
        }

        void DrawWorkshopBackdrop(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            if (r.width <= 16f || r.height <= 16f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Butt;
            p.lineJoin = LineJoin.Miter;

            DrawGear(p, new Vector2(r.xMax - 68f, r.yMin + 42f), 58f, 44f, 20f, 12, new Color(0.95f, 0.57f, 0.24f, 0.085f), 1.3f);
            DrawGear(p, new Vector2(r.xMax - 154f, r.yMin + 12f), 32f, 24f, 10f, 8, new Color(0.28f, 0.86f, 1f, 0.065f), 1.1f);
            DrawGear(p, new Vector2(r.xMin + 56f, r.yMax - 36f), 46f, 35f, 15f, 10, new Color(0.28f, 0.86f, 1f, 0.055f), 1.2f);

            p.strokeColor = new Color(0.28f, 0.86f, 1f, 0.13f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + 14f, r.yMin + 72f));
            p.LineTo(new Vector2(r.xMin + 14f, r.yMin + 148f));
            p.LineTo(new Vector2(r.xMin + 26f, r.yMin + 160f));
            p.MoveTo(new Vector2(r.xMax - 14f, r.yMax - 20f));
            p.LineTo(new Vector2(r.xMax - 92f, r.yMax - 20f));
            p.LineTo(new Vector2(r.xMax - 108f, r.yMax - 8f));
            p.Stroke();

            DrawDiamondNode(p, new Vector2(r.xMin + 26f, r.yMin + 160f), 3f, new Color(0.28f, 0.86f, 1f, 0.35f));
            DrawDiamondNode(p, new Vector2(r.xMax - 108f, r.yMax - 8f), 3f, new Color(0.95f, 0.57f, 0.24f, 0.35f));
        }

        void DrawBlueprintReticle(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            if (r.width <= 12f || r.height <= 12f) return;
            var p = ctx.painter2D;
            var c = r.center;
            float outerR = Mathf.Min(r.width, r.height) * 0.45f;

            p.strokeColor = new Color(TraceCyan.r, TraceCyan.g, TraceCyan.b, 0.14f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + 8f, c.y)); p.LineTo(new Vector2(c.x - outerR - 4f, c.y));
            p.MoveTo(new Vector2(c.x + outerR + 4f, c.y)); p.LineTo(new Vector2(r.xMax - 8f, c.y));
            p.MoveTo(new Vector2(c.x, r.yMin + 3f)); p.LineTo(new Vector2(c.x, c.y - outerR - 2f));
            p.MoveTo(new Vector2(c.x, c.y + outerR + 2f)); p.LineTo(new Vector2(c.x, r.yMax - 3f));
            p.Stroke();

            p.strokeColor = new Color(bpReticleAccent.r, bpReticleAccent.g, bpReticleAccent.b, 0.26f);
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.Arc(c, outerR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();

            p.strokeColor = new Color(bpReticleAccent.r, bpReticleAccent.g, bpReticleAccent.b, 0.40f);
            p.lineWidth = 1f;
            p.BeginPath();
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.MoveTo(c + dir * (outerR - 3f));
                p.LineTo(c + dir * (outerR + 3f));
            }
            p.Stroke();

            if (bpReticleProgress > 0.001f)
            {
                p.strokeColor = bpReticleActive ? TraceCyan : ForgeAmber;
                p.lineWidth = 2.6f;
                p.BeginPath();
                p.Arc(c, outerR, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * Mathf.Clamp01(bpReticleProgress)));
                p.Stroke();
            }

            const float half = 28f, arm = 7f;
            p.strokeColor = new Color(bpReticleAccent.r, bpReticleAccent.g, bpReticleAccent.b, 0.78f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - half, c.y - half + arm)); p.LineTo(new Vector2(c.x - half, c.y - half)); p.LineTo(new Vector2(c.x - half + arm, c.y - half));
            p.MoveTo(new Vector2(c.x + half - arm, c.y - half)); p.LineTo(new Vector2(c.x + half, c.y - half)); p.LineTo(new Vector2(c.x + half, c.y - half + arm));
            p.MoveTo(new Vector2(c.x + half, c.y + half - arm)); p.LineTo(new Vector2(c.x + half, c.y + half)); p.LineTo(new Vector2(c.x + half - arm, c.y + half));
            p.MoveTo(new Vector2(c.x - half + arm, c.y + half)); p.LineTo(new Vector2(c.x - half, c.y + half)); p.LineTo(new Vector2(c.x - half, c.y + half - arm));
            p.Stroke();
        }

        static void DrawGear(Painter2D p, Vector2 center, float outerR, float innerR, float hubR, int teeth, Color color, float lineWidth)
        {
            p.strokeColor = color;
            p.lineWidth = lineWidth;
            float step = Mathf.PI * 2f / teeth;
            p.BeginPath();
            for (int i = 0; i < teeth; i++)
            {
                float a0 = i * step, a1 = a0 + step * 0.20f, a2 = a0 + step * 0.50f, a3 = a0 + step * 0.70f;
                var p0 = center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * innerR;
                var p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * outerR;
                var p2 = center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * outerR;
                var p3 = center + new Vector2(Mathf.Cos(a3), Mathf.Sin(a3)) * innerR;
                if (i == 0) p.MoveTo(p0); else p.LineTo(p0);
                p.LineTo(p1); p.LineTo(p2); p.LineTo(p3);
            }
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.Arc(center, hubR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }

        static void DrawDiamondNode(Painter2D p, Vector2 c, float r, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - r)); p.LineTo(new Vector2(c.x + r, c.y));
            p.LineTo(new Vector2(c.x, c.y + r)); p.LineTo(new Vector2(c.x - r, c.y));
            p.ClosePath();
            p.Fill();
        }

        static int ResolveHighestStage(Unit master)
        {
            for (int s = 7; s >= 1; s--) if (ShiroEvolution.HasStage(master, s)) return s;
            return 1;
        }

        static ItemCategory CategoryOf(ItemId item)
        {
            if (ItemCatalog.IsRelic(item)) return ItemCategory.Relic;
            if (ItemCatalog.IsBlackMarketExclusive(item)) return ItemCategory.BlackMarket;
            for (int i = 0; i < ItemCatalog.ProjectionSpecialItems.Length; i++) if (ItemCatalog.ProjectionSpecialItems[i] == item) return ItemCategory.Special;
            return ItemCategory.BaseShop;
        }

        static void SetCategoryClasses(VisualElement el, ItemCategory cat)
        {
            el.EnableInClassList("cat-market", cat == ItemCategory.BlackMarket);
            el.EnableInClassList("cat-special", cat == ItemCategory.Special);
            el.EnableInClassList("cat-relic", cat == ItemCategory.Relic);
        }

        static void SetValClass(Label lbl, string active)
        {
            lbl.EnableInClassList("val-complete", active == "val-complete");
            lbl.EnableInClassList("val-infuse", active == "val-infuse");
            lbl.EnableInClassList("val-cyan", active == "val-cyan");
            lbl.EnableInClassList("val-disabled", active == "val-disabled");
        }

        static VisualElement BuildMetricRow(string keyText, out Label valLabel, bool isLast = false)
        {
            var row = El("shiro-bp-row");
            if (isLast) row.AddToClassList("shiro-bp-row-last");
            row.Add(Lbl(keyText, "shiro-bp-key"));
            valLabel = Lbl("—", "shiro-bp-val");
            row.Add(valLabel);
            return row;
        }

        static VisualElement El(string className, string name = null, bool ignorePick = true, string extraClass = null)
        {
            var el = new VisualElement { pickingMode = ignorePick ? PickingMode.Ignore : PickingMode.Position };
            if (name != null) el.name = name;
            el.AddToClassList(className);
            if (extraClass != null) el.AddToClassList(extraClass);
            return el;
        }

        static Label Lbl(string text, string className, string name = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (name != null) l.name = name;
            l.AddToClassList(className);
            return l;
        }
    }
}
