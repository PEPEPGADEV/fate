using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal enum CodexTab : byte
    {
        Heroes = 0,
        Masters = 1,
        Items = 2,
    }

    internal enum CodexItemsSubTab : byte
    {
        BaseShop = 0,
        BlackMarket = 1,
        RelicsAndGrail = 2,
    }

    /// <summary>
    /// Full-panel encyclopedia ("Справочник") hosted in the Main Menu right pane:
    /// unified Servant &amp; Master character selector bar so both Hero skills and Master skills
    /// can be read side-by-side on the same screen, plus Items (Base Shop, Black Market, Relics/Grail).
    /// </summary>
    internal sealed partial class CodexPanel
    {
        readonly VisualElement root;
        readonly Button tabHeroesBtn, tabMastersBtn, tabItemsBtn;
        readonly VisualElement rosterBar, heroesView, mastersView, itemsView;
        readonly KitInspectorView heroInspector, masterInspector;
        readonly List<(string Loadout, Button Card)> heroCards = new List<(string, Button)>();
        readonly List<(string Loadout, Button Card)> masterCards = new List<(string, Button)>();

        CodexTab activeTab = CodexTab.Heroes;
        CodexItemsSubTab activeItemsSubTab = CodexItemsSubTab.BaseShop;
        string selectedHero;
        string selectedMaster;
        bool heroesDirty = true;
        bool mastersDirty = true;
        bool itemsDirty = true;

        public VisualElement Root => root;
        public bool IsShown => root.style.display != DisplayStyle.None;
        public CodexTab ActiveTab => activeTab;
        public CodexItemsSubTab ActiveItemsSubTab => activeItemsSubTab;

        public CodexPanel(VisualElement parent, Action<string> onOpenTalents = null)
        {
            root = new VisualElement { name = "lobby-codex-panel", style = { display = DisplayStyle.None } };
            root.AddToClassList("lobby-play-panel");
            root.AddToClassList("codex-panel");
            root.AddToClassList("chamfer-host");
            ChamferFrame.Attach(root, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.06f);

            var header = new VisualElement();
            header.AddToClassList("codex-header");

            var titleCol = new VisualElement();
            var heading = new Label("СПРАВОЧНИК") { style = { marginBottom = 2 } };
            heading.AddToClassList("lobby-heading");
            var sub = new Label("Умения и таланты Слуг, навыки и командные печати Мастеров, лавка и Чёрный рынок") { style = { fontSize = 12, color = HudTheme.Muted } };
            titleCol.Add(heading);
            titleCol.Add(sub);

            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("codex-tabs");
            tabHeroesBtn = CreateTabButton("codex-tab-heroes", "Слуги", PatchNotesPanel.HasRecentHeroPatch, () => SelectTab(CodexTab.Heroes));
            tabMastersBtn = CreateTabButton("codex-tab-masters", "Мастера", PatchNotesPanel.HasRecentMasterPatch, () => SelectTab(CodexTab.Masters));
            tabItemsBtn = CreateTabButton("codex-tab-items", "Предметы", PatchNotesPanel.HasRecentItemPatch, () => SelectTab(CodexTab.Items));
            tabsRow.Add(tabHeroesBtn);
            tabsRow.Add(tabMastersBtn);
            tabsRow.Add(tabItemsBtn);

            header.Add(titleCol);
            header.Add(tabsRow);
            root.Add(header);

            var playable = Loadouts.PlayableHeroes;
            var masters = Loadouts.PlayableMasters;
            selectedHero = playable.Count > 0 ? playable[0] : "";
            selectedMaster = masters.Count > 0 ? masters[0] : "";

            // Unified Dual Roster Strip (Слуги + Мастера visible together on the same screen!)
            rosterBar = new VisualElement { name = "codex-dual-roster" };
            rosterBar.AddToClassList("codex-dual-roster");

            var heroGroup = new VisualElement();
            heroGroup.AddToClassList("codex-roster-group");
            var heroGroupCap = new Label("СЛУГИ");
            heroGroupCap.AddToClassList("codex-roster-caption");
            var heroStrip = new VisualElement();
            heroStrip.AddToClassList("codex-selector-strip");
            for (int i = 0; i < playable.Count; i++)
            {
                string loadout = playable[i];
                var card = CreateSelectorCard(loadout, null, isMaster: false, () =>
                {
                    SelectTab(CodexTab.Heroes);
                    SelectHero(loadout);
                });
                heroCards.Add((loadout, card));
                heroStrip.Add(card);
            }
            heroGroup.Add(heroGroupCap);
            heroGroup.Add(heroStrip);

            var groupSep = new VisualElement { pickingMode = PickingMode.Ignore };
            groupSep.AddToClassList("codex-roster-sep");

            var masterGroup = new VisualElement();
            masterGroup.AddToClassList("codex-roster-group");
            var masterGroupCap = new Label("МАСТЕРА И ПЕЧАТИ");
            masterGroupCap.AddToClassList("codex-roster-caption");
            var masterStrip = new VisualElement();
            masterStrip.AddToClassList("codex-selector-strip");
            for (int i = 0; i < masters.Count; i++)
            {
                string loadout = masters[i];
                string sealHint = $"{MasterCore.DefaultMaxMana(loadout)} печ.";
                var card = CreateSelectorCard(loadout, sealHint, isMaster: true, () =>
                {
                    SelectTab(CodexTab.Masters);
                    SelectMaster(loadout);
                });
                masterCards.Add((loadout, card));
                masterStrip.Add(card);
            }
            masterGroup.Add(masterGroupCap);
            masterGroup.Add(masterStrip);

            rosterBar.Add(heroGroup);
            rosterBar.Add(groupSep);
            rosterBar.Add(masterGroup);
            root.Add(rosterBar);

            // 1. Heroes view
            heroesView = new VisualElement { name = "codex-heroes-view" };
            heroesView.AddToClassList("codex-tab-body");
            heroInspector = new KitInspectorView(compact: false, onOpenTalents: onOpenTalents);
            heroesView.Add(heroInspector.Root);

            // 2. Masters view
            mastersView = new VisualElement { name = "codex-masters-view", style = { display = DisplayStyle.None } };
            mastersView.AddToClassList("codex-tab-body");
            masterInspector = new KitInspectorView(compact: false);
            mastersView.Add(masterInspector.Root);

            // 3. Items view
            itemsView = BuildItemsView();

            root.Add(heroesView);
            root.Add(mastersView);
            root.Add(itemsView);

            parent?.Add(root);
            SyncTabButtons();
        }

        static Button CreateTabButton(string name, string text, bool hasNewBadge, Action onClick)
        {
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { name = name, text = "" };
            btn.AddToClassList("codex-tab-btn");
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("codex-tab-label");
            btn.Add(lbl);
            if (hasNewBadge)
                btn.Add(CreateNewBadge());
            return btn;
        }

        internal static Label CreateNewBadge(bool floating = false)
        {
            var badge = new Label("НОВОЕ") { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("codex-new-badge");
            if (floating) badge.AddToClassList("codex-new-badge-corner");
            return badge;
        }

        static Button CreateSelectorCard(string loadout, string badgeText, bool isMaster, Action onClick)
        {
            var vis = HeroVisual.For(loadout);
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = "" };
            btn.AddToClassList("codex-select-card");
            if (isMaster) btn.AddToClassList("master-card-chip");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("codex-select-art");
            if (vis.PortraitTexture != null)
                art.style.backgroundImage = new StyleBackground(vis.PortraitTexture);
            else
                art.Add(HudStyleEngine.CreateIcon(isMaster ? "icon_seal" : "icon_swords", "empty-topbar-emblem"));

            var texts = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var nameLbl = new Label(vis.ShortName ?? vis.Name) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("codex-select-name");
            texts.Add(nameLbl);

            string subText = !string.IsNullOrEmpty(badgeText) ? badgeText : vis.RoleSubtitle;
            if (!string.IsNullOrEmpty(subText))
            {
                var subLbl = new Label(subText) { pickingMode = PickingMode.Ignore };
                subLbl.AddToClassList("codex-select-sub");
                texts.Add(subLbl);
            }

            btn.Add(art);
            btn.Add(texts);
            if (PatchNotesPanel.HasRecentPatchForLoadout(loadout))
            {
                btn.AddToClassList("has-new-patch");
                btn.Add(CreateNewBadge(floating: true));
            }
            btn.tooltip = vis.Name;
            return btn;
        }

        public void Show(bool show)
        {
            if (IsShown == show)
            {
                if (show) RenderActiveTabIfDirty();
                return;
            }
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) RenderActiveTabIfDirty();
        }

        public void SelectTab(CodexTab tab)
        {
            activeTab = tab;
            SyncTabButtons();
            RenderActiveTabIfDirty();
        }

        public void SelectHero(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return;
            selectedHero = loadout;
            heroesDirty = true;
            SyncRosterCardHighlights();
            if (IsShown && activeTab == CodexTab.Heroes)
                RenderActiveTabIfDirty();
        }

        public void SelectMaster(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return;
            selectedMaster = loadout;
            mastersDirty = true;
            SyncRosterCardHighlights();
            if (IsShown && activeTab == CodexTab.Masters)
                RenderActiveTabIfDirty();
        }

        public void RefreshKeyLabels()
        {
            heroesDirty = true;
            mastersDirty = true;
            if (!IsShown) return;
            RenderActiveTabIfDirty();
        }

        void SyncRosterCardHighlights()
        {
            bool onHero = activeTab == CodexTab.Heroes;
            bool onMaster = activeTab == CodexTab.Masters;
            for (int i = 0; i < heroCards.Count; i++)
                heroCards[i].Card.EnableInClassList("active", onHero && heroCards[i].Loadout == selectedHero);
            for (int i = 0; i < masterCards.Count; i++)
                masterCards[i].Card.EnableInClassList("active", onMaster && masterCards[i].Loadout == selectedMaster);
        }

        void SyncTabButtons()
        {
            tabHeroesBtn.EnableInClassList("active", activeTab == CodexTab.Heroes);
            tabMastersBtn.EnableInClassList("active", activeTab == CodexTab.Masters);
            tabItemsBtn.EnableInClassList("active", activeTab == CodexTab.Items);

            if (rosterBar != null)
                rosterBar.style.display = activeTab != CodexTab.Items ? DisplayStyle.Flex : DisplayStyle.None;

            heroesView.style.display = activeTab == CodexTab.Heroes ? DisplayStyle.Flex : DisplayStyle.None;
            mastersView.style.display = activeTab == CodexTab.Masters ? DisplayStyle.Flex : DisplayStyle.None;
            itemsView.style.display = activeTab == CodexTab.Items ? DisplayStyle.Flex : DisplayStyle.None;
            SyncRosterCardHighlights();
        }

        void RenderActiveTabIfDirty()
        {
            SyncRosterCardHighlights();
            switch (activeTab)
            {
                case CodexTab.Heroes:
                    if (heroesDirty)
                    {
                        heroesDirty = false;
                        heroInspector.ShowHero(selectedHero);
                    }
                    break;
                case CodexTab.Masters:
                    if (mastersDirty)
                    {
                        mastersDirty = false;
                        masterInspector.ShowMaster(selectedMaster);
                    }
                    break;
                case CodexTab.Items:
                    if (itemsDirty)
                    {
                        itemsDirty = false;
                        RenderItemsSubTab();
                    }
                    break;
            }
        }
    }
}
