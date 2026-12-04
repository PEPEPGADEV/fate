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
            ("speed-10", 0.1f),
            ("speed-25", 0.25f),
            ("speed-50", 0.5f),
            ("speed-100", 1f),
        };
        static readonly List<string> DummyDefenseChoices = new List<string> { "Защита: Нет", "Защита: Блок", "Защита: Парирование" };
        static readonly List<string> DummyLevelChoices = new List<string>
        {
            "Уровень защиты: LVL 1", "Уровень защиты: LVL 2", "Уровень защиты: LVL 3", "Уровень защиты: LVL 4", "Уровень защиты: LVL 5",
        };
        static readonly List<string> DummySectorChoices = new List<string> { "Сектор: 180°", "Сектор: 360°" };

        struct HeroButtonCache
        {
            public bool Initialized, Visible, Alive, Selected, IsOwn;
            public string Loadout;
            public int Team;
        }

        VisualElement hostOptions, previewOptions, previewSpeed, testHeroes, testHeroesSection;
        Button restoreHeroesBtn;
        readonly Button[] speedButtons = new Button[SpeedChoices.Length];
        readonly Button[] drawerTabButtons = new Button[3];
        readonly VisualElement[] drawerPanes = new VisualElement[3];
        ScrollView drawerScroll;
        Label diagnostics, speedLabel, activeTargetLabel;
        Toggle wtf, masterUpgraded, sealsEmpowered, noTimeLimit, previewPodium;
        DropdownField testHero, testMaster;
        readonly List<Button> heroButtons = new List<Button>();
        readonly List<HeroButtonCache> heroButtonCaches = new List<HeroButtonCache>();

        Toggle dummyEnabledToggle, dummyInfiniteHpToggle, dummyAutoFaceToggle, dummyAutoHealToggle, showHitboxesToggle;
        DropdownField dummyDefenseDropdown, dummyLevelDropdown, dummySectorDropdown;
        VisualElement dummyDefenseDetails, dummyTelemetryRow;
        Label dummyStatsLabel;

        int activeTab;

        int shownHostStarted = -1, shownCanPreview = -1, shownWtf = -1, shownNoTimeLimit = -1, shownPreviewPodium = -1;
        int shownSpeedHundredths = int.MinValue;

        int shownSelectedHeroId = int.MinValue;
        string shownHeroLoadout, shownMasterLoadout, shownTargetBadgeText;
        int shownMasterUpgraded = -1, shownSealsEmpowered = -1, shownTargetIsEnemy = -1, shownVisibleHeroCount = -1;

        int shownHitboxes = -1, shownDummyEnabled = -1, shownDummyInfiniteHp = -1;
        int shownDummyMode = -1, shownDummyLevel = -1, shownDummySector = -1;
        int shownDummyAutoFace = -1, shownDummyAutoHeal = -1;
        int shownComboHits = -1, shownComboDmg = -1, shownComboDps = -1;

        float nextDiagUpdateTime = -1f;
        int shownDiagHasClient = -1;
        int shownDiagPending = int.MinValue, shownDiagResimHundredths = int.MinValue, shownDiagDelayMs = int.MinValue;

        void InitDrawer(VisualElement root, IReadOnlyList<string> playable, IReadOnlyList<string> masters, Action openSettings)
        {
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            previewSpeed = root.Q("preview-speed");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            activeTargetLabel = root.Q<Label>("drawer-active-target");
            wtf = root.Q<Toggle>("wtf");
            restoreHeroesBtn = root.Q<Button>("restore-heroes");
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
                if (testHero.index >= 0 && testHero.index < playable.Count)
                {
                    GameAudioManager.PlayUiClick();
                    string hl = playable[testHero.index];
                    net.RunSoloTest((sim, u) =>
                    {
                        if (u == null || u.Kind != UnitKind.Hero || u.Loadout == hl) return false;
                        sim.SetHeroLoadout(u, hl);
                        return true;
                    });
                }
            });
            testMaster = HeroPicker(root, "test-master", masters);
            testMaster?.RegisterValueChangedCallback(_ =>
            {
                if (testMaster.index >= 0 && testMaster.index < masters.Count)
                {
                    GameAudioManager.PlayUiClick();
                    string ml = masters[testMaster.index];
                    net.RunSoloTest((sim, u) =>
                    {
                        var m = sim.GetMaster(u);
                        if (m == null || m.Loadout == ml) return false;
                        sim.SetMasterLoadout(m, ml);
                        return true;
                    });
                }
            });
            masterUpgraded = root.Q<Toggle>("master-upgraded");
            masterUpgraded?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net.RunSoloTest((sim, u) =>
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
                net.RunSoloTest((sim, u) =>
                {
                    var m = sim.GetMaster(u);
                    if (m == null || m.MasterEmpowered == e.newValue) return false;
                    m.MasterEmpowered = e.newValue;
                    return true;
                });
            });

            noTimeLimit = root.Q<Toggle>("no-time-limit");
            noTimeLimit?.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.TestNoTimeLimit = e.newValue; });
            previewPodium = root.Q<Toggle>("preview-podium");
            previewPodium?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net.PreviewPodium = e.newValue;
                if (e.newValue) Show(false);
            });
            BindClick(root, "round-end-btn", () => net.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.EndRound(-1); return true; }));
            BindClick(root, "round-restart-btn", () => net.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.RestartRound(); return true; }));
            BindClick(root, "win-blue-btn", () => net.RunSoloTest((sim, _) => sim.Rounds.Enabled && sim.AddRoundWin(0)));
            BindClick(root, "win-red-btn", () => net.RunSoloTest((sim, _) => sim.Rounds.Enabled && sim.AddRoundWin(1)));
            BindClick(root, "give-gold-btn", () => net.RunSoloTest((_, u) => { if (u == null) return false; u.Gold += 10000; return true; }));
            BindClick(root, "give-shard-btn", () => net.RunSoloTest((sim, u) => { if (u == null) return false; sim.AddHolyGrailShards(u, 1); return true; }));
            BindClick(root, "give-relic-btn", () => net.RunSoloTest((sim, u) => u != null && sim.GiveHeroRelic(u)));
            BindClick(root, "give-talent-white-btn", () => net.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.White, 1)));
            BindClick(root, "give-talent-yellow-btn", () => net.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.Yellow, 1)));
            BindClick(root, "give-talent-red-btn", () => net.RunSoloTest((sim, u) => u != null && sim.AddTalentCurrency(u, TalentTier.Red, 1)));
            BindClick(root, "give-talent-all-btn", () => net.RunSoloTest((sim, u) =>
            {
                if (u == null) return false;
                bool w = sim.AddTalentCurrency(u, TalentTier.White, TalentCatalog.WhiteCount);
                bool y = sim.AddTalentCurrency(u, TalentTier.Yellow, TalentCatalog.YellowCount);
                bool r = sim.AddTalentCurrency(u, TalentTier.Red, TalentCatalog.RedCount);
                return w || y || r;
            }));
            BindClick(root, "reset-talents-btn", () => net.RunSoloTest((sim, u) => u != null && sim.ResetTalents(u, refundCurrency: true)));
            BindClick(root, "bm-resolve-btn", () => net.RunSoloTest((sim, _) => { if (!sim.Rounds.BlackMarket.Open) return false; sim.ResolveBlackMarketAuction(); return true; }));
            BindClick(root, "bm-restart-btn", () => net.RunSoloTest((sim, _) => { if (!sim.Rounds.Enabled) return false; sim.StartBlackMarketAuction(); return true; }));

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
                net.RunSoloTest((sim, u) => u != null && sim.GiveBlackMarketLot(u, ItemCatalog.BlackMarketExclusives[idx]));
            });
            BindClick(root, "spawn-test-enemy", () => net.SpawnTestEnemy(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]));
            BindClick(root, "restore-heroes", () => net.RestoreTestHeroes());
            BindClick(root, "open-settings", () => { Show(false); openSettings?.Invoke(); });
            BindClick(root, "disconnect", () => { net.Disconnect(); Show(false); });

            wtf?.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.Wtf = e.newValue; });
            for (int i = 0; i < SpeedChoices.Length; i++)
            {
                var (name, speed) = SpeedChoices[i];
                var btn = root.Q<Button>(name);
                speedButtons[i] = btn;
                if (btn != null) btn.clicked += () => { GameAudioManager.PlayUiClick(); net.PreviewSpeed = speed; };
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
                shownDummyMode = shownDummyLevel = shownDummySector = -1;
                shownDummyAutoFace = shownDummyAutoHeal = -1;
                shownComboHits = shownComboDmg = shownComboDps = -1;
            }
            else if (tab == 2)
            {
                shownNoTimeLimit = -1;
                shownPreviewPodium = -1;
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
                if (previewSpeed != null) previewSpeed.style.display = d;
                if (speedLabel != null) speedLabel.style.display = d;
            }

            SyncToggle(wtf, net.Wtf, ref shownWtf);

            int speedHundredths = Mathf.RoundToInt(net.PreviewSpeed * 100f);
            if (speedHundredths != shownSpeedHundredths)
            {
                shownSpeedHundredths = speedHundredths;
                if (speedLabel != null) speedLabel.text = $"Время · {net.PreviewSpeed:0.##}x";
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
                case 2:
                    SyncToggle(noTimeLimit, net.TestNoTimeLimit, ref shownNoTimeLimit);
                    SyncToggle(previewPodium, net.PreviewPodium, ref shownPreviewPodium);
                    break;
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
                    : $"Выбран: {HeroVisual.For(heroLoadout).ShortName} {(isOwnTarget ? "(свой)" : isEnemyTarget ? "(враг)" : "(союзник)")}";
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

            if (heroLoadout != shownHeroLoadout)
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
                bool selected = unit.Id == selectedId;
                bool isOwn = unit.Id == ownId;
                bool alive = unit.IsAlive;
                string loadout = unit.Loadout;
                int team = unit.Team;
                if (!cache.Initialized || !cache.Visible || cache.Loadout != loadout || cache.Alive != alive
                    || cache.Selected != selected || cache.IsOwn != isOwn || cache.Team != team)
                {
                    var button = heroButtons[i];
                    if (!cache.Initialized || !cache.Visible) button.style.display = DisplayStyle.Flex;
                    string ownTag = isOwn ? " (свой)" : "";
                    string deadSuffix = alive ? "" : " (погиб)";
                    button.text = $"{(selected ? "▶ " : "")}{HeroVisual.For(loadout).ShortName} #{unit.Id + 1} · К{team + 1}{ownTag}{deadSuffix}";
                    button.EnableInClassList("selected", selected);
                    button.EnableInClassList("enemy", ownHero != null && team != ownHero.Team);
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

        void InitDummyDrawerSection(VisualElement pane)
        {
            if (pane == null) return;
            var section = new VisualElement { name = "dummy-hitboxes-section" };
            section.AddToClassList("drawer-section");
            section.AddToClassList("drawer-section-first");
            var title = new Label("УМНЫЙ МАНЕКЕН");
            title.AddToClassList("drawer-title");
            section.Add(title);

            dummyEnabledToggle = CreateDrawerToggle("Умный манекен", false, v => net.SetTestDummyEnabled(v));
            dummyInfiniteHpToggle = CreateDrawerToggle("Бесконечное ХП", true, _ => ApplyDummyConfigFromUi());
            dummyAutoFaceToggle = CreateDrawerToggle("Поворот к игроку", true, _ => ApplyDummyConfigFromUi());
            dummyAutoHealToggle = CreateDrawerToggle("Авто-отхил (2 с)", true, _ => ApplyDummyConfigFromUi());
            dummyDefenseDropdown = CreateDrawerDropdown(DummyDefenseChoices, 0, ApplyDummyConfigFromUi);

            dummyDefenseDetails = new VisualElement { style = { display = DisplayStyle.None } };
            dummyLevelDropdown = CreateDrawerDropdown(DummyLevelChoices, 1, ApplyDummyConfigFromUi);
            dummySectorDropdown = CreateDrawerDropdown(DummySectorChoices, 0, ApplyDummyConfigFromUi);
            dummyDefenseDetails.Add(dummyLevelDropdown);
            dummyDefenseDetails.Add(dummySectorDropdown);

            dummyTelemetryRow = new VisualElement { style = { display = DisplayStyle.None, marginTop = 4, marginBottom = 2 } };
            dummyStatsLabel = new Label("Комбо: 0 уд. · 0 ур. · DPS: 0") { style = { marginBottom = 4 } };
            dummyStatsLabel.AddToClassList("drawer-hint");
            var resetBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RunSoloTest((sim, _) => sim.Dummy.ResetCombo()); }) { text = "СБРОСИТЬ КОМБО" };
            dummyTelemetryRow.Add(dummyStatsLabel);
            dummyTelemetryRow.Add(resetBtn);

            section.Add(dummyEnabledToggle);
            section.Add(dummyInfiniteHpToggle);
            section.Add(dummyAutoFaceToggle);
            section.Add(dummyAutoHealToggle);
            section.Add(dummyDefenseDropdown);
            section.Add(dummyDefenseDetails);
            section.Add(dummyTelemetryRow);
            pane.Add(section);

            var debugSection = new VisualElement();
            debugSection.AddToClassList("drawer-section");
            var debugTitle = new Label("ОТЛАДКА");
            debugTitle.AddToClassList("drawer-title");
            showHitboxesToggle = CreateDrawerToggle("Боевые хитбоксы", false, v => net.ShowHitboxes = v);
            debugSection.Add(debugTitle);
            debugSection.Add(showHitboxesToggle);
            pane.Add(debugSection);
        }

        void ApplyDummyConfigFromUi()
        {
            var mode = dummyDefenseDropdown.index switch { 1 => DummyDefenseMode.Block, 2 => DummyDefenseMode.Parry, _ => DummyDefenseMode.None };
            if (dummyDefenseDetails != null)
                dummyDefenseDetails.style.display = mode != DummyDefenseMode.None ? DisplayStyle.Flex : DisplayStyle.None;
            net.RunSoloTest((sim, _) =>
            {
                sim.Dummy.InfiniteHp = dummyInfiniteHpToggle.value;
                sim.Dummy.DefenseMode = mode;
                sim.Dummy.DefenseLevel = Mathf.Clamp(dummyLevelDropdown.index + 1, 1, 5);
                sim.Dummy.DefenseAngle = dummySectorDropdown.index == 1 ? 360f : 180f;
                sim.Dummy.AutoFace = dummyAutoFaceToggle.value;
                sim.Dummy.AutoHeal = dummyAutoHealToggle.value;
            });
        }

        void UpdateDummyDrawerSection()
        {
            SyncToggle(showHitboxesToggle, net.ShowHitboxes, ref shownHitboxes);
            var dummy = net.TestDummy;
            if (dummy == null) return;

            if (SyncToggle(dummyEnabledToggle, dummy.Enabled, ref shownDummyEnabled) && dummyTelemetryRow != null)
                dummyTelemetryRow.style.display = dummy.Enabled ? DisplayStyle.Flex : DisplayStyle.None;
            SyncToggle(dummyInfiniteHpToggle, dummy.InfiniteHp, ref shownDummyInfiniteHp);

            int modeIdx = dummy.DefenseMode switch { DummyDefenseMode.Block => 1, DummyDefenseMode.Parry => 2, _ => 0 };
            if (SyncDropdownIndex(dummyDefenseDropdown, modeIdx, ref shownDummyMode) && dummyDefenseDetails != null)
                dummyDefenseDetails.style.display = modeIdx != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SyncDropdownIndex(dummyLevelDropdown, Mathf.Clamp(dummy.DefenseLevel - 1, 0, DummyLevelChoices.Count - 1), ref shownDummyLevel);
            SyncDropdownIndex(dummySectorDropdown, dummy.DefenseAngle >= 300f ? 1 : 0, ref shownDummySector);
            SyncToggle(dummyAutoFaceToggle, dummy.AutoFace, ref shownDummyAutoFace);
            SyncToggle(dummyAutoHealToggle, dummy.AutoHeal, ref shownDummyAutoHeal);

            if (dummy.Enabled && dummyStatsLabel != null)
            {
                int hits = dummy.ComboHits;
                int dmg = Mathf.RoundToInt(dummy.ComboDamage);
                int dps = Mathf.RoundToInt(dummy.ComboDps);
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

        static Toggle CreateDrawerToggle(string label, bool initial, Action<bool> onChanged)
        {
            var t = new Toggle { label = label, value = initial };
            t.AddToClassList("settings-toggle");
            t.AddToClassList("drawer-toggle");
            t.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); onChanged?.Invoke(e.newValue); });
            return t;
        }

        static DropdownField CreateDrawerDropdown(List<string> choices, int initialIdx, Action onChanged)
        {
            var dd = new DropdownField(choices, Mathf.Clamp(initialIdx, 0, choices.Count - 1));
            dd.AddToClassList("settings-dropdown");
            dd.AddToClassList("drawer-dropdown");
            dd.RegisterValueChangedCallback(_ => { GameAudioManager.PlayUiClick(); onChanged?.Invoke(); });
            return dd;
        }
    }
}
