using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class MatchMenu
    {
        const float DiagUpdateInterval = 0.25f;

        static readonly (string name, float speed)[] SpeedChoices =
        {
            ("speed-10", 0.1f), ("speed-25", 0.25f), ("speed-50", 0.5f), ("speed-100", 1f),
        };
        static readonly List<string> DummyCombatLevelChoices = new List<string>
        {
            "Авто", "LVL 1", "LVL 2", "LVL 3", "LVL 4", "LVL 5", "+1", "+2", "+3", "+4",
        };
        static readonly string[] DummyDefenseLabels = { "Нет", "Блок", "Парир." };
        static readonly string[] DummyLevelLabels = { "1", "2", "3", "4", "5" };
        static readonly string[] DummySectorLabels = { "180°", "360°" };

        struct HeroButtonCache
        {
            public bool Initialized, Visible, Alive, Selected, IsOwn;
            public string Loadout;
            public int Team;
        }

        VisualElement hostOptions, previewOptions, previewSpeedRow, testHeroes, testHeroesSection;
        Button restoreHeroesBtn, openTalentTreeBtn;
        readonly Button[] speedButtons = new Button[SpeedChoices.Length];
        readonly Button[] drawerTabButtons = new Button[3];
        readonly VisualElement[] drawerPanes = new VisualElement[3];
        ScrollView drawerScroll;
        Label diagnostics, speedLabel, activeTargetLabel, talentSummaryLabel, matchTargetLabel;
        Toggle wtf, masterUpgraded, sealsEmpowered, noTimeLimit, previewPodium;
        DropdownField testHero, testMaster;
        readonly List<Button> heroButtons = new List<Button>();
        readonly List<HeroButtonCache> heroButtonCaches = new List<HeroButtonCache>();

        VisualElement dummyCard, dummyBody, dummyDefenseDetails, dummyTelemetryRow;
        Toggle dummyEnabledToggle, dummyInfiniteHpToggle, dummyAutoFaceToggle, dummyAutoHealToggle, showHitboxesToggle;
        DropdownField dummyCombatLevelDropdown;
        readonly Button[] dummyDefenseButtons = new Button[DummyDefenseLabels.Length];
        readonly Button[] dummyLevelButtons = new Button[DummyLevelLabels.Length];
        readonly Button[] dummySectorButtons = new Button[DummySectorLabels.Length];
        Label dummyStatsLabel;

        int activeTab, dummyModeIndex, dummySectorIndex;
        int dummyLevelValue = 2;

        int shownHostStarted = -1, shownCanPreview = -1, shownWtf = -1, shownNoTimeLimit = -1, shownPreviewPodium = -1;
        int shownSpeedHundredths = int.MinValue;

        int shownSelectedHeroId = int.MinValue;
        string shownHeroLoadout, shownMasterLoadout, shownTargetBadgeText, shownMatchTargetText;
        int shownMasterUpgraded = -1, shownSealsEmpowered = -1, shownTargetIsEnemy = -1, shownMatchTargetIsEnemy = -1, shownVisibleHeroCount = -1;
        int shownTalentMask = -1, shownTalentWhite = -1, shownTalentYellow = -1, shownTalentRed = -1;
        int shownTalentUnlockable = -1, shownTalentTreeOpen = -1;

        int shownHitboxes = -1, shownDummyEnabled = -1, shownDummyInfiniteHp = -1;
        int shownDummyCombatLevel = -1, shownDummyMode = -1, shownDummyLevel = -1, shownDummySector = -1;
        int shownDummyAutoFace = -1, shownDummyAutoHeal = -1;
        int shownComboHits = -1, shownComboDmg = -1, shownComboDps = -1;

        float nextDiagUpdateTime = -1f;
        int shownDiagHasClient = -1;
        int shownDiagPending = int.MinValue, shownDiagResimHundredths = int.MinValue, shownDiagDelayMs = int.MinValue;

        void InitDrawer(VisualElement root, IReadOnlyList<string> playable, IReadOnlyList<string> masters, Action openSettings)
        {
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            previewSpeedRow = root.Q("preview-speed-row");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            activeTargetLabel = root.Q<Label>("drawer-active-target");
            talentSummaryLabel = root.Q<Label>("drawer-talent-summary");
            matchTargetLabel = root.Q<Label>("drawer-match-target");
            wtf = root.Q<Toggle>("wtf");
            restoreHeroesBtn = root.Q<Button>("restore-heroes");
            openTalentTreeBtn = root.Q<Button>("open-talent-tree-btn");
            testHeroes = root.Q("test-heroes");
            testHeroesSection = root.Q("test-heroes-section");
            if (testHeroesSection != null) testHeroesSection.style.display = DisplayStyle.None;

            drawerScroll = root.Q<ScrollView>("drawer-scroll");
            drawerTabButtons[0] = root.Q<Button>("drawer-tab-heroes");
            drawerTabButtons[1] = root.Q<Button>("drawer-tab-dummy");
            drawerTabButtons[2] = root.Q<Button>("drawer-tab-match");
            drawerPanes[0] = root.Q("drawer-pane-heroes");
            drawerPanes[1] = root.Q("drawer-pane-dummy");
            drawerPanes[2] = root.Q("drawer-pane-match");
            for (int i = 0; i < drawerTabButtons.Length; i++)
            {
                int tabIndex = i;
                if (drawerTabButtons[i] != null)
                    drawerTabButtons[i].clicked += () => { GameAudioManager.PlayUiClick(); SelectDrawerTab(tabIndex); };
            }

            InitDummyDrawerSection(drawerPanes[1]);

            var enemyHero = HeroPicker(root, "enemy-hero", playable);
            testHero = HeroPicker(root, "test-hero", playable);
            testHero?.RegisterValueChangedCallback(_ =>
            {
                if (testHero.index < 0 || testHero.index >= playable.Count) return;
                GameAudioManager.PlayUiClick();
                string hl = playable[testHero.index];
                net?.RunSoloTest((sim, u) =>
                {
                    if (u == null || u.Kind != UnitKind.Hero || u.Loadout == hl) return false;
                    sim.SetHeroLoadout(u, hl);
                    return true;
                });
            });
            testMaster = HeroPicker(root, "test-master", masters);
            testMaster?.RegisterValueChangedCallback(_ =>
            {
                if (testMaster.index < 0 || testMaster.index >= masters.Count) return;
                GameAudioManager.PlayUiClick();
                string ml = masters[testMaster.index];
                net?.RunSoloTest((sim, u) =>
                {
                    var m = sim.GetMaster(u);
                    if (m == null || m.Loadout == ml) return false;
                    sim.SetMasterLoadout(m, ml);
                    return true;
                });
            });
            masterUpgraded = root.Q<Toggle>("master-upgraded");
            masterUpgraded?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net?.RunSoloTest((sim, u) =>
                {
                    var m = sim.GetMaster(u);
                    if (m == null || m.MasterUpgraded == e.newValue) return false;
                    m.MasterUpgraded = e.newValue;
                    return true;
                });
            });
            sealsEmpowered = root.Q<Toggle>("seals-empowered");
            sealsEmpowered?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net?.RunSoloTest((sim, u) =>
                {
                    var m = sim.GetMaster(u);
                    if (m == null || m.MasterEmpowered == e.newValue) return false;
                    m.MasterEmpowered = e.newValue;
                    return true;
                });
            });

            noTimeLimit = root.Q<Toggle>("no-time-limit");
            noTimeLimit?.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); if (net != null) net.TestNoTimeLimit = e.newValue; });
            previewPodium = root.Q<Toggle>("preview-podium");
            previewPodium?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                if (net != null) net.PreviewPodium = e.newValue;
                if (e.newValue) Show(false);
            });
            BindClick(root, "round-end-btn", () => net?.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.EndRound(-1); return true; }));
            BindClick(root, "round-restart-btn", () => net?.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.RestartRound(); return true; }));
            BindClick(root, "win-blue-btn", () => net?.RunSoloTest((sim, _) => sim.Rounds.Enabled && sim.AddRoundWin(0)));
            BindClick(root, "win-red-btn", () => net?.RunSoloTest((sim, _) => sim.Rounds.Enabled && sim.AddRoundWin(1)));
            BindClick(root, "give-gold-btn", () => net?.RunSoloTest((_, u) => { if (u == null) return false; u.Gold += 10000; return true; }));
            BindClick(root, "give-shard-btn", () => net?.RunSoloTest((sim, u) => { if (u == null) return false; sim.AddHolyGrailShards(u, 1); return true; }));
            BindClick(root, "give-relic-btn", () => net?.RunSoloTest((sim, u) => u != null && sim.GiveHeroRelic(u)));
            BindClick(root, "give-talent-white-btn", () => net?.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.White, 1)));
            BindClick(root, "give-talent-yellow-btn", () => net?.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.Yellow, 1)));
            BindClick(root, "give-talent-red-btn", () => net?.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.Red, 1)));
            BindClick(root, "give-talent-all-btn", () => net?.RunSoloTest((sim, u) =>
                u != null && (sim.AddTalentCurrency(u, TalentTier.White, TalentCatalog.WhiteCount)
                    | sim.AddTalentCurrency(u, TalentTier.Yellow, TalentCatalog.YellowCount)
                    | sim.AddTalentCurrency(u, TalentTier.Red, TalentCatalog.RedCount))));
            BindClick(root, "reset-talents-btn", () => net?.RunSoloTest((sim, u) => u != null && sim.ResetTalents(u, refundCurrency: true)));
            if (openTalentTreeBtn != null) openTalentTreeBtn.clicked += () => { GameAudioManager.PlayUiClick(); toggleTalentTree?.Invoke(); };
            BindClick(root, "bm-resolve-btn", () => net?.RunSoloTest((sim, _) => { if (!sim.Rounds.BlackMarket.Open) return false; sim.ResolveBlackMarketAuction(); return true; }));
            BindClick(root, "bm-restart-btn", () => net?.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.StartBlackMarketAuction(); return true; }));

            var bmLotPicker = root.Q<DropdownField>("bm-lot-picker");
            if (bmLotPicker != null)
            {
                var lotChoices = new List<string>(ItemCatalog.BlackMarketExclusives.Length);
                for (int i = 0; i < ItemCatalog.BlackMarketExclusives.Length; i++)
                    lotChoices.Add(ItemVisual.TitleOf(ItemCatalog.BlackMarketExclusives[i]));
                bmLotPicker.choices = lotChoices;
                bmLotPicker.index = 0;
            }
            BindClick(root, "bm-give-lot-btn", () =>
            {
                int idx = bmLotPicker != null ? Mathf.Clamp(bmLotPicker.index, 0, ItemCatalog.BlackMarketExclusives.Length - 1) : 0;
                net?.RunSoloTest((sim, u) => u != null && sim.GiveBlackMarketLot(u, ItemCatalog.BlackMarketExclusives[idx]));
            });
            BindClick(root, "spawn-test-ally", () => net?.SpawnTestAlly(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]));
            BindClick(root, "spawn-test-enemy", () => net?.SpawnTestEnemy(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]));
            BindClick(root, "restore-heroes", () => net?.RestoreTestHeroes());
            BindClick(root, "open-settings", () => { Show(false); openSettings?.Invoke(); });
            BindClick(root, "disconnect", () => { net?.Disconnect(); Show(false); });

            wtf?.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); if (net != null) net.Wtf = e.newValue; });
            for (int i = 0; i < SpeedChoices.Length; i++)
            {
                var (name, speed) = SpeedChoices[i];
                var btn = root.Q<Button>(name);
                speedButtons[i] = btn;
                if (btn != null) btn.clicked += () => { GameAudioManager.PlayUiClick(); if (net != null) net.PreviewSpeed = speed; };
            }

            SelectDrawerTab(0);
        }

        void SelectDrawerTab(int tab)
        {
            if (tab < 0 || tab >= drawerPanes.Length) return;
            activeTab = tab;
            for (int i = 0; i < drawerPanes.Length; i++)
            {
                drawerTabButtons[i]?.EnableInClassList("active", i == tab);
                if (drawerPanes[i] != null)
                    drawerPanes[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (drawerScroll != null) drawerScroll.scrollOffset = Vector2.zero;
            InvalidateTabCaches(tab);
            if (IsOpen && net != null && net.CanPreview) UpdateActiveTab();
        }

        void InvalidateDrawerCaches()
        {
            shownHostStarted = shownCanPreview = shownWtf = -1;
            shownSpeedHundredths = int.MinValue;
            InvalidateTabCaches(0);
            InvalidateTabCaches(1);
            InvalidateTabCaches(2);
            nextDiagUpdateTime = -1f;
            shownDiagHasClient = -1;
            shownDiagPending = shownDiagResimHundredths = shownDiagDelayMs = int.MinValue;
        }

        void InvalidateTabCaches(int tab)
        {
            if (tab == 0)
            {
                shownSelectedHeroId = int.MinValue;
                shownHeroLoadout = shownMasterLoadout = shownTargetBadgeText = null;
                shownMasterUpgraded = shownSealsEmpowered = shownTargetIsEnemy = shownVisibleHeroCount = -1;
                shownTalentMask = shownTalentWhite = shownTalentYellow = shownTalentRed = -1;
                shownTalentUnlockable = shownTalentTreeOpen = -1;
                for (int i = 0; i < heroButtonCaches.Count; i++)
                {
                    var c = heroButtonCaches[i];
                    c.Initialized = false;
                    heroButtonCaches[i] = c;
                }
            }
            else if (tab == 1)
            {
                shownHitboxes = shownDummyEnabled = shownDummyInfiniteHp = -1;
                shownDummyCombatLevel = shownDummyMode = shownDummyLevel = shownDummySector = -1;
                shownDummyAutoFace = shownDummyAutoHeal = -1;
                shownComboHits = shownComboDmg = shownComboDps = -1;
            }
            else if (tab == 2)
            {
                shownNoTimeLimit = shownPreviewPodium = shownMatchTargetIsEnemy = -1;
                shownMatchTargetText = null;
            }
        }

        void UpdateDrawer(bool serverStarted)
        {
            int hostStarted = serverStarted ? 1 : 0;
            if (hostStarted != shownHostStarted)
            {
                shownHostStarted = hostStarted;
                if (hostOptions != null) hostOptions.style.display = hostStarted != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            int canPreview = net.CanPreview ? 1 : 0;
            if (canPreview != shownCanPreview)
            {
                shownCanPreview = canPreview;
                var d = canPreview != 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (previewOptions != null) previewOptions.style.display = d;
                if (restoreHeroesBtn != null) restoreHeroesBtn.style.display = d;
                if (previewSpeedRow != null) previewSpeedRow.style.display = d;
                if (wtf != null)
                {
                    wtf.EnableInClassList("wtf-full", canPreview == 0);
                    wtf.label = canPreview != 0 ? "WTF" : "WTF — без КД";
                }
            }

            SyncToggle(wtf, net.Wtf, ref shownWtf);

            int speedHundredths = Mathf.RoundToInt(net.PreviewSpeed * 100f);
            if (speedHundredths != shownSpeedHundredths)
            {
                shownSpeedHundredths = speedHundredths;
                if (speedLabel != null) speedLabel.tooltip = $"Скорость времени: {net.PreviewSpeed:0.##}x";
                for (int i = 0; i < SpeedChoices.Length; i++)
                    speedButtons[i]?.EnableInClassList("drawer-accent", Mathf.Approximately(net.PreviewSpeed, SpeedChoices[i].speed));
            }

            if (canPreview != 0) UpdateActiveTab();
            UpdateDiagnostics();
        }

        void UpdateActiveTab()
        {
            switch (activeTab)
            {
                case 0: UpdateTestHeroes(); break;
                case 1: UpdateDummyDrawerSection(); break;
                case 2: UpdateMatchDrawerSection(); break;
            }
        }

        int ResolveSelectedHeroId(Simulation world, int ownId)
        {
            int id = playerInput != null ? playerInput.CommandHeroId : -1;
            if (id >= 0 && world.GetUnit(id) is Unit cmd && cmd.Kind == UnitKind.Hero) return id;
            int testId = net.SelectedTestUnitId;
            if (testId >= 0 && world.GetUnit(testId) is Unit sel && sel.Kind == UnitKind.Hero) return testId;
            return ownId;
        }

        void UpdateTestHeroes()
        {
            if (net.Client == null) return;
            var world = net.Client.World;
            int ownId = net.Client.OwnUnitId;
            var ownHero = world.GetUnit(ownId);
            int selectedId = ResolveSelectedHeroId(world, ownId);
            var targetHero = world.GetUnit(selectedId) ?? ownHero;
            string heroLoadout = targetHero?.Loadout;
            bool isOwnTarget = targetHero != null && targetHero.Id == ownId;
            bool isEnemyTarget = targetHero != null && ownHero != null && targetHero.Team != ownHero.Team;
            int enemyFlag = isEnemyTarget ? 1 : 0;

            if (selectedId != shownSelectedHeroId || heroLoadout != shownHeroLoadout || enemyFlag != shownTargetIsEnemy || shownTargetBadgeText == null)
            {
                string badgeText = targetHero == null || string.IsNullOrEmpty(heroLoadout)
                    ? "Выбран: —"
                    : $"Выбран: {HeroVisual.For(heroLoadout).ShortName} {(isOwnTarget ? "· свой" : isEnemyTarget ? "· враг" : "· союз")}";
                if (badgeText != shownTargetBadgeText)
                {
                    shownTargetBadgeText = badgeText;
                    if (activeTargetLabel != null) activeTargetLabel.text = badgeText;
                }
                if (enemyFlag != shownTargetIsEnemy)
                {
                    shownTargetIsEnemy = enemyFlag;
                    activeTargetLabel?.EnableInClassList("target-enemy", isEnemyTarget);
                }
            }

            bool loadoutChanged = heroLoadout != shownHeroLoadout;
            if (loadoutChanged)
            {
                shownHeroLoadout = heroLoadout;
                SyncLoadoutDropdown(testHero, Loadouts.PlayableHeroes, heroLoadout);
            }
            shownSelectedHeroId = selectedId;

            var targetMaster = world.GetMaster(targetHero);
            if (targetMaster != null)
            {
                if (targetMaster.Loadout != shownMasterLoadout)
                {
                    shownMasterLoadout = targetMaster.Loadout;
                    SyncLoadoutDropdown(testMaster, Loadouts.PlayableMasters, targetMaster.Loadout);
                }
                SyncToggle(masterUpgraded, targetMaster.MasterUpgraded, ref shownMasterUpgraded);
                SyncToggle(sealsEmpowered, targetMaster.MasterEmpowered, ref shownSealsEmpowered);
            }

            if (targetHero != null)
            {
                int mask = targetHero.TalentMask;
                int tw = targetHero.WhiteTalentCurrency, ty = targetHero.YellowTalentCurrency, tr = targetHero.RedTalentCurrency;
                if (loadoutChanged || mask != shownTalentMask || tw != shownTalentWhite || ty != shownTalentYellow || tr != shownTalentRed)
                {
                    shownTalentMask = mask;
                    shownTalentWhite = tw;
                    shownTalentYellow = ty;
                    shownTalentRed = tr;
                    if (talentSummaryLabel != null)
                    {
                        int unlocked = TalentCatalog.CountUnlockedTotal(targetHero.TalentMask, targetHero.Loadout);
                        talentSummaryLabel.text = $"{unlocked}/{TalentCatalog.TotalCount} · Б:{tw} Ж:{ty} К:{tr}";
                    }
                }
                int unlockable = TalentCatalog.HasAnyUnlockable(targetHero) ? 1 : 0;
                if (unlockable != shownTalentUnlockable)
                {
                    shownTalentUnlockable = unlockable;
                    openTalentTreeBtn?.EnableInClassList("has-points", unlockable != 0);
                }
            }
            int treeOpen = isTalentTreeOpen?.Invoke() == true ? 1 : 0;
            if (treeOpen != shownTalentTreeOpen)
            {
                shownTalentTreeOpen = treeOpen;
                openTalentTreeBtn?.EnableInClassList("active", treeOpen != 0);
            }

            while (heroButtons.Count < world.Units.Count)
            {
                int id = heroButtons.Count;
                var button = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    if (playerInput != null) playerInput.InspectUnit(id);
                    else net.SelectTestHero(id);
                });
                heroButtons.Add(button);
                heroButtonCaches.Add(default);
                testHeroes?.Add(button);
            }

            int visibleHeroes = 0;
            for (int i = 0; i < heroButtons.Count; i++)
            {
                var unit = world.GetUnit(i);
                bool show = unit != null && unit.Kind == UnitKind.Hero;
                var cache = heroButtonCaches[i];
                if (!show)
                {
                    if (!cache.Initialized || cache.Visible)
                    {
                        heroButtons[i].style.display = DisplayStyle.None;
                        heroButtonCaches[i] = new HeroButtonCache { Initialized = true, Visible = false };
                    }
                    continue;
                }

                visibleHeroes++;
                bool selected = unit.Id == selectedId, isOwn = unit.Id == ownId, alive = unit.IsAlive;
                string loadout = unit.Loadout;
                int team = unit.Team;
                bool isEnemy = ownHero != null && team != ownHero.Team;
                if (!cache.Initialized || !cache.Visible || cache.Loadout != loadout || cache.Alive != alive
                    || cache.Selected != selected || cache.IsOwn != isOwn || cache.Team != team)
                {
                    var button = heroButtons[i];
                    if (!cache.Initialized || !cache.Visible) button.style.display = DisplayStyle.Flex;
                    var hv = HeroVisual.For(loadout);
                    string deadSuffix = alive ? "" : " (×)";
                    button.text = isOwn
                        ? $"{(selected ? "▶ " : "")}{hv.ShortName} · свой{deadSuffix}"
                        : $"{(selected ? "▶ " : "")}{hv.ShortName} #{unit.Id + 1}{deadSuffix}";
                    button.tooltip = $"{hv.Name} #{unit.Id + 1} · К{team + 1}{(isOwn ? " (свой)" : isEnemy ? " (враг)" : " (союзник)")}{(alive ? "" : " · погиб")}";
                    button.EnableInClassList("selected", selected);
                    button.EnableInClassList("enemy", isEnemy);
                    button.SetEnabled(!selected && (alive || isOwn));
                    heroButtonCaches[i] = new HeroButtonCache
                    {
                        Initialized = true, Visible = true, Loadout = loadout, Alive = alive,
                        Selected = selected, IsOwn = isOwn, Team = team,
                    };
                }
            }

            int showSection = visibleHeroes > 1 ? 1 : 0;
            if (showSection != shownVisibleHeroCount)
            {
                shownVisibleHeroCount = showSection;
                if (testHeroesSection != null)
                    testHeroesSection.style.display = showSection != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        void UpdateMatchDrawerSection()
        {
            SyncToggle(noTimeLimit, net.TestNoTimeLimit, ref shownNoTimeLimit);
            SyncToggle(previewPodium, net.PreviewPodium, ref shownPreviewPodium);
            if (net.Client == null || matchTargetLabel == null) return;
            var world = net.Client.World;
            int ownId = net.Client.OwnUnitId;
            var ownHero = world.GetUnit(ownId);
            var targetHero = world.GetUnit(ResolveSelectedHeroId(world, ownId)) ?? ownHero;
            bool isOwn = targetHero != null && targetHero.Id == ownId;
            bool isEnemy = targetHero != null && ownHero != null && targetHero.Team != ownHero.Team;
            string text = targetHero == null || string.IsNullOrEmpty(targetHero.Loadout)
                ? "→ —"
                : $"→ {HeroVisual.For(targetHero.Loadout).ShortName} {(isOwn ? "(свой)" : isEnemy ? "(враг)" : "(союз)")}";
            if (text != shownMatchTargetText) { shownMatchTargetText = text; matchTargetLabel.text = text; }
            int enemyFlag = isEnemy ? 1 : 0;
            if (enemyFlag != shownMatchTargetIsEnemy) { shownMatchTargetIsEnemy = enemyFlag; matchTargetLabel.EnableInClassList("target-enemy", isEnemy); }
        }

        void InitDummyDrawerSection(VisualElement pane)
        {
            if (pane == null) return;

            dummyCard = MakeBox("dummy-hitboxes-section", "drawer-card", "drawer-card-first", "drawer-dummy-card");
            dummyEnabledToggle = CreateDrawerToggle("УМНЫЙ МАНЕКЕН", false, "drawer-master-toggle", "Включить режим тренировочного манекена для врагов", v => net?.SetTestDummyEnabled(v));
            dummyCard.Add(dummyEnabledToggle);

            dummyBody = MakeBox(null, "drawer-dummy-body");
            dummyInfiniteHpToggle = CreateDrawerToggle("Бесконечное ХП", true, "drawer-toggle", "Враг не умирает ниже 1 ХП, но весь урон засчитывается", _ => ApplyDummyConfigFromUi());
            dummyBody.Add(dummyInfiniteHpToggle);

            var behaviorRow = MakeBox(null, "drawer-chip-row");
            dummyAutoFaceToggle = CreateDrawerToggle("Поворот", true, "drawer-toggle-chip", "Автоповорот манекена к игроку", _ => ApplyDummyConfigFromUi());
            dummyAutoHealToggle = CreateDrawerToggle("Отхил 2 с", true, "drawer-toggle-chip", "Автоматический отхил через 2 с без оглушения", _ => ApplyDummyConfigFromUi());
            behaviorRow.Add(dummyAutoFaceToggle);
            behaviorRow.Add(dummyAutoHealToggle);
            dummyBody.Add(behaviorRow);
            dummyBody.Add(MakeBox(null, "drawer-sub-divider"));

            dummyBody.Add(BuildSegmentedRow("Защита", DummyDefenseLabels, dummyDefenseButtons, 0, idx =>
            {
                dummyModeIndex = shownDummyMode = idx;
                HighlightSegment(dummyDefenseButtons, idx);
                if (dummyDefenseDetails != null) dummyDefenseDetails.style.display = idx != 0 ? DisplayStyle.Flex : DisplayStyle.None;
                ApplyDummyConfigFromUi();
            }, isLast: false));

            dummyDefenseDetails = MakeBox(null, "drawer-defense-details");
            dummyDefenseDetails.style.display = DisplayStyle.None;
            dummyDefenseDetails.Add(BuildSegmentedRow("Уровень", DummyLevelLabels, dummyLevelButtons, dummyLevelValue - 1, idx =>
            {
                dummyLevelValue = shownDummyLevel = idx + 1;
                HighlightSegment(dummyLevelButtons, idx);
                ApplyDummyConfigFromUi();
            }, isLast: false));
            dummyDefenseDetails.Add(BuildSegmentedRow("Сектор", DummySectorLabels, dummySectorButtons, dummySectorIndex, idx =>
            {
                dummySectorIndex = shownDummySector = idx;
                HighlightSegment(dummySectorButtons, idx);
                ApplyDummyConfigFromUi();
            }, isLast: true));
            dummyBody.Add(dummyDefenseDetails);

            dummyTelemetryRow = MakeBox(null, "drawer-telemetry-row");
            dummyTelemetryRow.style.display = DisplayStyle.None;
            dummyStatsLabel = new Label("Комбо: 0 уд. · 0 ур. · DPS: 0");
            dummyStatsLabel.AddToClassList("drawer-telemetry-stats");
            var resetBtn = new Button(() => { GameAudioManager.PlayUiClick(); net?.RunSoloTest((sim, _) => sim.Dummy.ResetCombo()); })
            {
                text = "СБРОС", tooltip = "Сбросить счётчик серии и DPS",
            };
            resetBtn.AddToClassList("drawer-telemetry-reset");
            dummyTelemetryRow.Add(dummyStatsLabel);
            dummyTelemetryRow.Add(resetBtn);
            dummyBody.Add(dummyTelemetryRow);
            dummyCard.Add(dummyBody);
            pane.Add(dummyCard);

            var debugCard = MakeBox(null, "drawer-card");
            var debugTitle = new Label("ВРАГ И ОТЛАДКА");
            debugTitle.AddToClassList("drawer-title");
            debugCard.Add(debugTitle);

            var lvlRow = MakeBox(null, "drawer-field-row");
            var lvlLbl = new Label("LVL врага");
            lvlLbl.AddToClassList("drawer-field-label");
            dummyCombatLevelDropdown = CreateDrawerDropdown(DummyCombatLevelChoices, 0, ApplyDummyConfigFromUi);
            dummyCombatLevelDropdown.tooltip = "Переопределение или бонус LVL атак и активных защит способностей врага (1–5)";
            lvlRow.Add(lvlLbl);
            lvlRow.Add(dummyCombatLevelDropdown);
            debugCard.Add(lvlRow);

            showHitboxesToggle = CreateDrawerToggle("Боевые хитбоксы", false, "drawer-toggle", "Отображать боевые хитбоксы рывков, снарядов и ударов", v => { if (net != null) net.ShowHitboxes = v; });
            showHitboxesToggle.AddToClassList("drawer-toggle-last");
            debugCard.Add(showHitboxesToggle);
            pane.Add(debugCard);
        }

        void ApplyDummyConfigFromUi()
        {
            var mode = dummyModeIndex switch { 1 => DummyDefenseMode.Block, 2 => DummyDefenseMode.Parry, _ => DummyDefenseMode.None };
            if (dummyDefenseDetails != null)
                dummyDefenseDetails.style.display = mode != DummyDefenseMode.None ? DisplayStyle.Flex : DisplayStyle.None;
            var combatLevel = (TrainingLevelMode)Mathf.Clamp(dummyCombatLevelDropdown.index, 0, (int)TrainingLevelMode.Bonus4);
            net?.RunSoloTest((sim, _) =>
            {
                sim.Dummy.InfiniteHp = dummyInfiniteHpToggle.value;
                sim.Dummy.EnemyCombatLevel = combatLevel;
                sim.Dummy.DefenseMode = mode;
                sim.Dummy.DefenseLevel = Mathf.Clamp(dummyLevelValue, 1, 5);
                sim.Dummy.DefenseAngle = dummySectorIndex == 1 ? 360f : 180f;
                sim.Dummy.AutoFace = dummyAutoFaceToggle.value;
                sim.Dummy.AutoHeal = dummyAutoHealToggle.value;
                sim.Dummy.SyncEnemyCombatLevels(sim);
            });
        }

        void UpdateDummyDrawerSection()
        {
            SyncToggle(showHitboxesToggle, net.ShowHitboxes, ref shownHitboxes);
            var dummy = net.TestDummy;
            if (dummy == null) return;

            if (SyncToggle(dummyEnabledToggle, dummy.Enabled, ref shownDummyEnabled))
            {
                dummyCard?.EnableInClassList("is-active", dummy.Enabled);
                dummyBody?.EnableInClassList("is-muted", !dummy.Enabled);
                if (dummyTelemetryRow != null)
                    dummyTelemetryRow.style.display = dummy.Enabled ? DisplayStyle.Flex : DisplayStyle.None;
            }
            SyncToggle(dummyInfiniteHpToggle, dummy.InfiniteHp, ref shownDummyInfiniteHp);
            SyncDropdownIndex(dummyCombatLevelDropdown, Mathf.Clamp((int)dummy.EnemyCombatLevel, 0, DummyCombatLevelChoices.Count - 1), ref shownDummyCombatLevel);

            int modeIdx = dummy.DefenseMode switch { DummyDefenseMode.Block => 1, DummyDefenseMode.Parry => 2, _ => 0 };
            if (modeIdx != shownDummyMode)
            {
                shownDummyMode = dummyModeIndex = modeIdx;
                HighlightSegment(dummyDefenseButtons, modeIdx);
                if (dummyDefenseDetails != null)
                    dummyDefenseDetails.style.display = modeIdx != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            int lvlVal = Mathf.Clamp(dummy.DefenseLevel, 1, 5);
            if (lvlVal != shownDummyLevel)
            {
                shownDummyLevel = dummyLevelValue = lvlVal;
                HighlightSegment(dummyLevelButtons, lvlVal - 1);
            }
            int sectorIdx = dummy.DefenseAngle >= 300f ? 1 : 0;
            if (sectorIdx != shownDummySector)
            {
                shownDummySector = dummySectorIndex = sectorIdx;
                HighlightSegment(dummySectorButtons, sectorIdx);
            }
            SyncToggle(dummyAutoFaceToggle, dummy.AutoFace, ref shownDummyAutoFace);
            SyncToggle(dummyAutoHealToggle, dummy.AutoHeal, ref shownDummyAutoHeal);

            if (dummy.Enabled && dummyStatsLabel != null)
            {
                int hits = dummy.ComboHits, dmg = Mathf.RoundToInt(dummy.ComboDamage), dps = Mathf.RoundToInt(dummy.ComboDps);
                if (hits != shownComboHits || dmg != shownComboDmg || dps != shownComboDps)
                {
                    shownComboHits = hits;
                    shownComboDmg = dmg;
                    shownComboDps = dps;
                    dummyStatsLabel.text = $"Комбо: {hits} уд. · {dmg} ур. · DPS: {dps}";
                }
            }
        }

        void UpdateDiagnostics()
        {
            if (diagnostics == null) return;
            float now = Time.unscaledTime;
            if (nextDiagUpdateTime >= 0f && now < nextDiagUpdateTime) return;
            nextDiagUpdateTime = now + DiagUpdateInterval;

            var client = net.Client;
            int hasClient = client != null ? 1 : 0;
            int pending = client != null ? client.PendingCount : 0;
            int resimH = client != null ? (int)Math.Round(client.LastResimMs * 100.0) : 0;
            int delayMs = views != null ? (int)Math.Round(views.RemoteDelayMs) : 0;

            if (hasClient == shownDiagHasClient && pending == shownDiagPending
                && resimH == shownDiagResimHundredths && delayMs == shownDiagDelayMs)
                return;

            shownDiagHasClient = hasClient;
            shownDiagPending = pending;
            shownDiagResimHundredths = resimH;
            shownDiagDelayMs = delayMs;

            diagnostics.text = hasClient == 0
                ? "Нет соединения"
                : $"Очередь: {pending} · Ресим: {resimH * 0.01:0.00} мс · Задержка: {delayMs} мс";
        }

        static VisualElement MakeBox(string name, params string[] classes)
        {
            var el = new VisualElement();
            if (!string.IsNullOrEmpty(name)) el.name = name;
            for (int i = 0; i < classes.Length; i++) el.AddToClassList(classes[i]);
            return el;
        }

        static VisualElement BuildSegmentedRow(string labelText, string[] options, Button[] outButtons, int initialIndex, Action<int> onSelect, bool isLast)
        {
            var row = MakeBox(null, isLast ? new[] { "drawer-field-row", "drawer-field-row-last" } : new[] { "drawer-field-row" });
            var lbl = new Label(labelText);
            lbl.AddToClassList("drawer-field-label");
            row.Add(lbl);

            var group = MakeBox(null, "drawer-seg-group");
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var btn = new Button(() => { GameAudioManager.PlayUiClick(); onSelect?.Invoke(idx); }) { text = options[i] };
                btn.AddToClassList("drawer-seg-btn");
                if (i == initialIndex) btn.AddToClassList("drawer-accent");
                outButtons[i] = btn;
                group.Add(btn);
            }
            row.Add(group);
            return row;
        }

        static void HighlightSegment(Button[] buttons, int activeIndex)
        {
            for (int i = 0; i < buttons.Length; i++)
                buttons[i]?.EnableInClassList("drawer-accent", i == activeIndex);
        }

        static bool SyncToggle(Toggle toggle, bool value, ref int cached)
        {
            int next = value ? 1 : 0;
            if (next == cached) return false;
            cached = next;
            toggle?.SetValueWithoutNotify(value);
            return true;
        }

        static bool SyncDropdownIndex(DropdownField dropdown, int index, ref int cached)
        {
            if (index == cached) return false;
            cached = index;
            if (dropdown != null && index >= 0 && index < dropdown.choices.Count)
                dropdown.SetValueWithoutNotify(dropdown.choices[index]);
            return true;
        }

        static void SyncLoadoutDropdown(DropdownField dropdown, IReadOnlyList<string> loadouts, string target)
        {
            if (dropdown == null || target == null) return;
            for (int i = 0; i < loadouts.Count; i++)
            {
                if (loadouts[i] == target && i < dropdown.choices.Count)
                {
                    dropdown.SetValueWithoutNotify(dropdown.choices[i]);
                    return;
                }
            }
        }

        static Toggle CreateDrawerToggle(string label, bool initial, string styleClass, string tooltip, Action<bool> onChanged)
        {
            var t = new Toggle { label = label, value = initial, tooltip = tooltip };
            t.AddToClassList("settings-toggle");
            t.AddToClassList(styleClass);
            t.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); onChanged?.Invoke(e.newValue); });
            return t;
        }

        static DropdownField CreateDrawerDropdown(List<string> choices, int initialIdx, Action onChanged)
        {
            var dd = new DropdownField(choices, Mathf.Clamp(initialIdx, 0, choices.Count - 1));
            dd.AddToClassList("drawer-dropdown");
            dd.AddToClassList("drawer-field-dd");
            dd.RegisterValueChangedCallback(_ => { GameAudioManager.PlayUiClick(); onChanged?.Invoke(); });
            return dd;
        }
    }
}
