using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal sealed partial class CodexPanel
    {
        static readonly string[] LvlClasses = { "lvl-1", "lvl-2", "lvl-3", "lvl-4", "lvl-5", "lvl-6" };

        Button itemsShopBtn, itemsMarketBtn, itemsRelicsBtn;
        ScrollView itemsScroll;
        VisualElement itemsContent;

        VisualElement BuildItemsView()
        {
            var view = new VisualElement { name = "codex-items-view", style = { display = DisplayStyle.None } };
            view.AddToClassList("codex-tab-body");

            var subBar = new VisualElement();
            subBar.AddToClassList("codex-items-subtabs");

            itemsShopBtn = CreateSubTabButton("codex-items-tab-shop", "Лавка базы", PatchNotesPanel.HasRecentBaseShopPatch, () => SelectItemsSubTab(CodexItemsSubTab.BaseShop));
            itemsMarketBtn = CreateSubTabButton("codex-items-tab-market", "Чёрный рынок", PatchNotesPanel.HasRecentBlackMarketPatch, () => SelectItemsSubTab(CodexItemsSubTab.BlackMarket));
            itemsRelicsBtn = CreateSubTabButton("codex-items-tab-relics", "Реликвии и Грааль", PatchNotesPanel.HasRecentRelicOrGrailPatch, () => SelectItemsSubTab(CodexItemsSubTab.RelicsAndGrail));

            subBar.Add(itemsShopBtn);
            subBar.Add(itemsMarketBtn);
            subBar.Add(itemsRelicsBtn);
            view.Add(subBar);

            itemsScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "codex-items-scroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            itemsScroll.AddToClassList("kit-scroll");

            itemsContent = new VisualElement();
            itemsContent.AddToClassList("kit-body");
            itemsScroll.Add(itemsContent);
            view.Add(itemsScroll);

            SyncItemsSubTabButtons();
            return view;
        }

        static Button CreateSubTabButton(string name, string text, bool hasNewBadge, System.Action onClick)
        {
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { name = name, text = "" };
            btn.AddToClassList("codex-subtab-btn");
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("codex-tab-label");
            btn.Add(lbl);
            if (hasNewBadge)
                btn.Add(CreateNewBadge());
            return btn;
        }

        public void SelectItemsSubTab(CodexItemsSubTab subTab)
        {
            activeItemsSubTab = subTab;
            itemsDirty = true;
            SyncItemsSubTabButtons();
            if (IsShown && activeTab == CodexTab.Items)
                RenderActiveTabIfDirty();
        }

        void SyncItemsSubTabButtons()
        {
            itemsShopBtn?.EnableInClassList("active", activeItemsSubTab == CodexItemsSubTab.BaseShop);
            itemsMarketBtn?.EnableInClassList("active", activeItemsSubTab == CodexItemsSubTab.BlackMarket);
            itemsRelicsBtn?.EnableInClassList("active", activeItemsSubTab == CodexItemsSubTab.RelicsAndGrail);
        }

        void RenderItemsSubTab()
        {
            itemsContent.Clear();
            SyncItemsSubTabButtons();

            switch (activeItemsSubTab)
            {
                case CodexItemsSubTab.BaseShop:
                    RenderItemGroups(CodexCatalog.GetBaseShopGroups(), blackMarketStyle: false);
                    break;
                case CodexItemsSubTab.BlackMarket:
                    RenderBlackMarketBanner();
                    RenderItemGroups(CodexCatalog.GetBlackMarketGroups(), blackMarketStyle: true);
                    break;
                case CodexItemsSubTab.RelicsAndGrail:
                    RenderRelicsAndGrail();
                    break;
            }
            itemsScroll.scrollOffset = Vector2.zero;
        }

        void RenderBlackMarketBanner()
        {
            var banner = new VisualElement();
            banner.AddToClassList("bm-banner");
            var title = new Label("ЧЁРНЫЙ РЫНОК КИРИЦУГУ");
            title.AddToClassList("bm-banner-title");
            var body = new Label(
                $"Доступен команде при выборе Улучшения Мастера у Кирицугу (через осколок Грааля). " +
                $"Каждый раунд запускается аукцион длительностью {BlackMarketState.AuctionDuration:0} с до {BlackMarketState.MaxLots} лотов: " +
                $"шаг ставки — {BlackMarketState.BidStep} зол., перебитая ставка сразу возвращается игроку.");
            body.AddToClassList("bm-banner-body");
            banner.Add(title);
            banner.Add(body);
            itemsContent.Add(banner);
        }

        void RenderItemGroups(IReadOnlyList<CodexItemGroup> groups, bool blackMarketStyle)
        {
            for (int g = 0; g < groups.Count; g++)
            {
                var grp = groups[g];
                AddItemSectionHead(grp.Title, grp.Subtitle);
                var grid = new VisualElement();
                grid.AddToClassList("codex-items-grid");
                for (int i = 0; i < grp.Items.Count; i++)
                    grid.Add(BuildItemCard(grp.Items[i], blackMarketStyle));
                itemsContent.Add(grid);
            }
        }

        void RenderRelicsAndGrail()
        {
            AddItemSectionHead("РЕЛИКВИИ ГЕРОЕВ", $"{ItemCatalog.RelicCost:N0} золота в лавке на базе · открывают усиления и Комбо G");
            var relicGrid = new VisualElement();
            relicGrid.AddToClassList("codex-items-grid");
            var relics = CodexCatalog.GetRelicItems();
            for (int i = 0; i < relics.Count; i++)
                relicGrid.Add(BuildItemCard(relics[i], blackMarketStyle: false));
            itemsContent.Add(relicGrid);

            AddItemSectionHead("ОСОБЫЕ ПРЕДМЕТЫ", "Выдаются Мастером или даром Святого Грааля");
            var specialGrid = new VisualElement();
            specialGrid.AddToClassList("codex-items-grid");
            var specials = CodexCatalog.GetSpecialItems();
            for (int i = 0; i < specials.Count; i++)
                specialGrid.Add(BuildItemCard(specials[i], blackMarketStyle: false));
            itemsContent.Add(specialGrid);

            AddItemSectionHead("СИНТЕЗ ШИРО · МЕГА-ПРЕДМЕТЫ", "Объединение двух предметов в инвентаре при Мастере Эмия Широ (перетаскиванием, ПКМ или в окне R)");
            var megaGrid = new VisualElement();
            megaGrid.AddToClassList("codex-items-grid");
            var megas = CodexCatalog.GetMegaItems();
            for (int i = 0; i < megas.Count; i++)
                megaGrid.Add(BuildItemCard(megas[i], blackMarketStyle: false));
            itemsContent.Add(megaGrid);

            AddItemSectionHead("ДАРЫ СВЯТОГО ГРААЛЯ", $"Осколки Грааля выдаются начиная с {RoundState.GrailGrantRound}-го раунда (1 осколок = 1 дар)");
            var grailGrid = new VisualElement();
            grailGrid.AddToClassList("codex-items-grid");
            var boons = CodexCatalog.GetGrailBoons();
            for (int i = 0; i < boons.Count; i++)
                grailGrid.Add(BuildGrailBoonCard(boons[i]));
            itemsContent.Add(grailGrid);
        }

        void AddItemSectionHead(string title, string hint)
        {
            var head = new VisualElement();
            head.AddToClassList("kit-section-head");
            var titleLbl = new Label(title);
            titleLbl.AddToClassList("kit-section-title");
            head.Add(titleLbl);
            if (!string.IsNullOrEmpty(hint))
            {
                var hintLbl = new Label(hint);
                hintLbl.AddToClassList("kit-section-hint");
                head.Add(hintLbl);
            }
            itemsContent.Add(head);
        }

        static VisualElement BuildItemCard(CodexItemEntry item, bool blackMarketStyle)
        {
            bool hasNewPatch = PatchNotesPanel.HasRecentPatchForItem(item.Id);
            var card = new VisualElement();
            card.AddToClassList("codex-item-card");
            if (blackMarketStyle && item.Tier.HasValue)
                card.AddToClassList(TierClass(item.Tier.Value));
            if (item.IsRelic) card.AddToClassList("is-relic");
            if (hasNewPatch) card.AddToClassList("has-new-patch");

            var head = new VisualElement();
            head.AddToClassList("codex-item-head");

            var icon = new VisualElement();
            icon.AddToClassList("codex-item-icon");
            if (item.Icon != null) icon.style.backgroundImage = new StyleBackground(item.Icon);

            var titleWrap = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            var title = new Label(item.Title);
            title.AddToClassList("kit-card-title");
            titleRow.Add(title);
            if (hasNewPatch) titleRow.Add(CreateNewBadge());
            titleWrap.Add(titleRow);

            var metaLine = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, marginTop = 2 } };
            if (item.CombatLevel > 0)
            {
                var lvl = new Label(item.CombatLevel >= 6 ? "LVL ∞" : $"LVL {item.CombatLevel}");
                lvl.AddToClassList("tooltip-lvl");
                lvl.style.display = DisplayStyle.Flex;
                lvl.AddToClassList(LvlClasses[Mathf.Clamp(item.CombatLevel, 1, 6) - 1]);
                metaLine.Add(lvl);
            }
            if (item.InitialCharges > 0) AddMiniMeta(metaLine, $"Заряды: {item.InitialCharges}");
            if (item.Cooldown > 0f) AddMiniMeta(metaLine, $"КД: {item.Cooldown:0.#} с");
            if (item.CastRange > 0f) AddMiniMeta(metaLine, $"Дист.: {item.CastRange:0}");
            titleWrap.Add(metaLine);

            var priceCol = new VisualElement { style = { alignItems = Align.FlexEnd, flexShrink = 0, marginLeft = 6 } };
            if (blackMarketStyle && item.Tier.HasValue && item.AuctionStartPrice > 0 && item.AuctionStartPrice != item.Cost)
            {
                string baseLabel = ItemCatalog.IsBaseShopItem(item.Id) ? $"лавка {item.Cost:N0}" : $"цена {item.Cost:N0}";
                var oldCost = new Label(baseLabel);
                oldCost.AddToClassList("codex-item-old-cost");
                var startCost = new Label($"старт {item.AuctionStartPrice:N0} з.");
                startCost.AddToClassList("codex-item-cost");
                priceCol.Add(oldCost);
                priceCol.Add(startCost);
            }
            else if (item.Cost > 0)
            {
                var costLbl = new Label($"{item.Cost:N0} з.");
                costLbl.AddToClassList("codex-item-cost");
                priceCol.Add(costLbl);
            }
            else
            {
                var freeLbl = new Label("От Мастера / Грааля");
                freeLbl.AddToClassList("codex-item-source");
                priceCol.Add(freeLbl);
            }

            head.Add(icon);
            head.Add(titleWrap);
            head.Add(priceCol);
            card.Add(head);

            if (!string.IsNullOrEmpty(item.Description))
            {
                if (DescriptionBlocks.IsStructured(item.Description))
                {
                    card.Add(DescriptionBlocks.Build(item.Description, compact: true));
                }
                else
                {
                    var desc = new Label(item.Description);
                    desc.AddToClassList("kit-card-desc");
                    card.Add(desc);
                }
            }

            if (item.Tags.Count > 0)
            {
                var tags = new VisualElement();
                tags.AddToClassList("kit-tags-row");
                for (int i = 0; i < item.Tags.Count; i++)
                    tags.Add(KitInspectorView.CreateTagChip(item.Tags[i]));
                card.Add(tags);
            }

            return card;
        }

        static VisualElement BuildGrailBoonCard(CodexGrailBoonEntry boon)
        {
            var card = new VisualElement();
            card.AddToClassList("codex-item-card");
            card.AddToClassList("is-grail");

            var head = new VisualElement();
            head.AddToClassList("codex-item-head");

            var icon = new VisualElement();
            icon.AddToClassList("codex-item-icon");
            if (boon.Icon != null) icon.style.backgroundImage = new StyleBackground(boon.Icon);

            var title = new Label(boon.Title) { style = { flexGrow = 1, flexShrink = 1 } };
            title.AddToClassList("kit-card-title");

            var cost = new Label("1 ОСКОЛОК");
            cost.AddToClassList("codex-item-cost");

            head.Add(icon);
            head.Add(title);
            head.Add(cost);
            card.Add(head);

            if (DescriptionBlocks.IsStructured(boon.Description))
            {
                card.Add(DescriptionBlocks.Build(boon.Description, compact: true));
            }
            else
            {
                var desc = new Label(boon.Description);
                desc.AddToClassList("kit-card-desc");
                card.Add(desc);
            }
            return card;
        }

        static void AddMiniMeta(VisualElement parent, string text)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("kit-meta-item");
            parent.Add(lbl);
        }

        static string TierClass(BlackMarketTier tier) => tier switch
        {
            BlackMarketTier.Red => "bm-tier-red",
            BlackMarketTier.Purple => "bm-tier-purple",
            BlackMarketTier.Blue => "bm-tier-blue",
            _ => "bm-tier-green",
        };
    }
}
