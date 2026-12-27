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

        VisualElement hostOptions, previewOptions, previewSpeedRow, previewKillRow, testHeroes, testHeroesSection;
        Button restoreHeroesBtn, killSelectedBtn, openTalentTreeBtn;
        readonly Button[] speedButtons = new Button[SpeedChoices.Length];
        readonly Button[] drawerTabButtons = new Button[4];
        readonly VisualElement[] drawerPanes = new VisualElement[4];
        ScrollView drawerScroll;
        Label diagnostics, speedLabel, activeTargetLabel, talentSummaryLabel, matchTargetLabel, eventDuelStatusLabel, eventTriadStatusLabel;
        Button eventDuelSkipBtn;
        Toggle wtf, masterUpgraded, sealsEmpowered, noTimeLimit, previewPodium, winterMapToggle;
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

        VisualElement heroSandboxCard, heroSandboxGrid;
        Label heroSandboxTitle;
        readonly List<Button> heroSandboxButtons = new List<Button>(12);
        readonly List<int> heroSandboxPresetIds = new List<int>(12);
        readonly SandboxPresetInfo[] sandboxPresetBuf = new SandboxPresetInfo[16];
        int shownSandboxPresetCount = -1;
        string shownSandboxTitle;
        int shownSandboxActiveMask = int.MinValue;
        int shownSandboxSolo = -1;

        VisualElement heroExtraSandboxCard, heroExtraSandboxChoiceRow, heroExtraSandboxGrid;
        Label heroExtraSandboxTitle, heroExtraSandboxStatus;
        DropdownField heroExtraSandboxDropdown;
        Button heroExtraSandboxRunBtn;
        readonly List<Button> heroExtraSandboxButtons = new List<Button>(4);
        readonly List<int> heroExtraChoicePresetIndices = new List<int>(16);
        readonly List<string> heroExtraChoiceTooltips = new List<string>(16);
        readonly List<int> heroExtraActionPresetIndices = new List<int>(4);
        readonly SandboxPresetInfo[] extraSandboxPresetBuf = new SandboxPresetInfo[20];
        int shownExtraSandboxCount = -1;
        string shownExtraSandboxTitle;
        int shownExtraSandboxActiveMask = int.MinValue;
        int shownExtraSandboxChoiceCount = -1;
        VoidMansionMapPanel voidMapPanel;

        int activeTab, dummyModeIndex, dummySectorIndex;
        int dummyLevelValue = 2;

        int shownHostStarted = -1, shownCanPreview = -1, shownWtf = -1, shownNoTimeLimit = -1, shownPreviewPodium = -1, shownWinterMap = -1;
        int shownSpeedHundredths = int.MinValue;
        int shownKillUnitId = int.MinValue, shownKillUnitEnabled = -1;
        string shownKillUnitText;

        int shownSelectedHeroId = int.MinValue;
        string shownHeroLoadout, shownMasterLoadout, shownTargetBadgeText, shownMatchTargetText, shownEventDuelStatus, shownEventTriadStatus, shownEventPepsiStatus, shownEventMansionStatus, shownEventAngraStatus;
        Label eventPepsiStatusLabel, eventMansionStatusLabel, eventAngraStatusLabel;
        Button eventPepsiSkipBtn, eventMansionSkipBtn, eventAngraSkipBtn;
        VisualElement eventMansionCard;
        int shownEventMansionVisible = -1;
        int shownEventDuelSkipEnabled = -1, shownEventPepsiSkipEnabled = -1, shownEventMansionSkipEnabled = -1, shownEventAngraSkipEnabled = -1;
        int shownMasterUpgraded = -1, shownSealsEmpowered = -1, shownTargetIsEnemy = -1, shownMatchTargetIsEnemy = -1, shownVisibleHeroCount = -1;
        int shownTalentMask = -1, shownTalentWhite = -1, shownTalentYellow = -1, shownTalentRed = -1;
        int shownTalentUnlockable = -1, shownTalentTreeOpen = -1;

        int shownHitboxes = -1, shownDummyEnabled = -1, shownDummyInfiniteHp = -1;
        int shownDummyCombatLevel = -1, shownDummyMode = -1, shownDummyLevel = -1, shownDummySector = -1;
        int shownDummyAutoFace = -1, shownDummyAutoHeal = -1;
        int shownComboHits = -1, shownComboDmg = -1, shownComboDps = -1;

        float nextDiagUpdateTime = -1f;
        int shownDiagHasClient = -1;
        int shownDiagPending = int.MinValue, shownDiagPingMs = int.MinValue, shownDiagDelayMs = int.MinValue;

        void InitDrawer(VisualElement root, IReadOnlyList<string> playable, IReadOnlyList<string> masters, Action openSettings)
        {
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            previewSpeedRow = root.Q("preview-speed-row");
            previewKillRow = root.Q("preview-kill-row");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            activeTargetLabel = root.Q<Label>("drawer-active-target");
            talentSummaryLabel = root.Q<Label>("drawer-talent-summary");
            matchTargetLabel = root.Q<Label>("drawer-match-target");
            eventDuelStatusLabel = root.Q<Label>("event-duel-status");
            eventTriadStatusLabel = root.Q<Label>("event-triad-status");
            eventDuelSkipBtn = root.Q<Button>("event-duel-skip-btn");
            eventPepsiStatusLabel = root.Q<Label>("event-pepsi-status");
            eventPepsiSkipBtn = root.Q<Button>("event-pepsi-skip-btn");
            eventMansionCard = root.Q("event-mansion-card");
            eventMansionStatusLabel = root.Q<Label>("event-mansion-status");
            eventMansionSkipBtn = root.Q<Button>("event-mansion-skip-btn");
            eventAngraStatusLabel = root.Q<Label>("event-angra-status");
            eventAngraSkipBtn = root.Q<Button>("event-angra-skip-btn");
            wtf = root.Q<Toggle>("wtf");
            restoreHeroesBtn = root.Q<Button>("restore-heroes");
            killSelectedBtn = root.Q<Button>("kill-selected-unit");
            openTalentTreeBtn = root.Q<Button>("open-talent-tree-btn");
            testHeroes = root.Q("test-heroes");
            testHeroesSection = root.Q("test-heroes-section");
            if (testHeroesSection != null) testHeroesSection.style.display = DisplayStyle.None;

            drawerScroll = root.Q<ScrollView>("drawer-scroll");
            drawerTabButtons[0] = root.Q<Button>("drawer-tab-heroes");
            drawerTabButtons[1] = root.Q<Button>("drawer-tab-dummy");
            drawerTabButtons[2] = root.Q<Button>("drawer-tab-match");
            drawerTabButtons[3] = root.Q<Button>("drawer-tab-events");
            drawerPanes[0] = root.Q("drawer-pane-heroes");
            drawerPanes[1] = root.Q("drawer-pane-dummy");
            drawerPanes[2] = root.Q("drawer-pane-match");
            drawerPanes[3] = root.Q("drawer-pane-events");
            for (int i = 0; i < drawerTabButtons.Length; i++)
            {
                int tabIndex = i;
                if (drawerTabButtons[i] != null)
                    drawerTabButtons[i].clicked += () => { GameAudioManager.PlayUiClick(); SelectDrawerTab(tabIndex); };
            }

            InitHeroSandboxSection(drawerPanes[0]);
            InitHeroExtraSandboxSection(drawerPanes[0]);
            voidMapPanel = new VoidMansionMapPanel(root, drawerPanes[3]);
            InitDummyDrawerSection(drawerPanes[1]);

            var enemyHero = HeroPicker(root, "enemy-hero", playable);
            testHero = HeroPicker(root, "test-hero", playable);
            testHero?.RegisterValueChangedCallback(_ =>
            {
                if (testHero.index < 0 || testHero.index >= playable.Count) return;
                GameAudioManager.PlayUiClick();
                net?.RequestTestAction(TestActionKind.SetHero, targetUnitId: CurrentDrawerTargetHeroId(), strArg: playable[testHero.index]);
            });
            testMaster = HeroPicker(root, "test-master", masters);
            testMaster?.RegisterValueChangedCallback(_ =>
            {
                if (testMaster.index < 0 || testMaster.index >= masters.Count) return;
                GameAudioManager.PlayUiClick();
                net?.RequestTestAction(TestActionKind.SetMaster, targetUnitId: CurrentDrawerTargetHeroId(), strArg: masters[testMaster.index]);
            });
            masterUpgraded = root.Q<Toggle>("master-upgraded");
            masterUpgraded?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net?.RequestTestAction(TestActionKind.SetMasterUpgraded, targetUnitId: CurrentDrawerTargetHeroId(), arg0: e.newValue ? 1 : 0);
            });
            sealsEmpowered = root.Q<Toggle>("seals-empowered");
            sealsEmpowered?.RegisterValueChangedCallback(e =>
            {
                GameAudioManager.PlayUiClick();
                net?.RequestTestAction(TestActionKind.SetSealsEmpowered, targetUnitId: CurrentDrawerTargetHeroId(), arg0: e.newValue ? 1 : 0);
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
            winterMapToggle = root.Q<Toggle>("winter-map");
            if (winterMapToggle != null)
            {
                winterMapToggle.style.display = isFuyukiScene ? DisplayStyle.Flex : DisplayStyle.None;
                winterMapToggle.RegisterValueChangedCallback(e =>
                {
                    GameAudioManager.PlayUiClick();
                    net?.RequestSetMapTheme(e.newValue ? FuyukiMapTheme.Winter : FuyukiMapTheme.Classic);
                });
            }
            BindClick(root, "round-end-btn", () => net?.RequestTestAction(TestActionKind.EndRound));
            BindClick(root, "round-restart-btn", () => net?.RequestTestAction(TestActionKind.RestartRound));
            BindClick(root, "event-duel-start-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartDuelBriefing);
            });
            BindClick(root, "event-duel-quick-btn", () => net?.RequestTestAction(TestActionKind.StartDuelQuick));
            BindClick(root, "event-duel-skip-btn", () => net?.RequestTestAction(TestActionKind.SkipDuelTimer));
            BindClick(root, "event-duel-gold-btn", () => net?.RequestTestAction(TestActionKind.DuelGold20kAll));
            BindClick(root, "event-duel-briefing-btn", () => { Show(false); previewEventBriefing?.Invoke(RoundEventId.Round8Duel); });
            BindClick(root, "event-duel-encyclopedia-btn", () => { Show(false); openEventEncyclopedia?.Invoke(RoundEventId.Round8Duel); });
            BindClick(root, "event-triad-start-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartTriadDuelBriefing);
            });
            BindClick(root, "event-triad-quick-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartTriadDuelQuick);
            });
            BindClick(root, "event-triad-briefing-btn", () => { Show(false); previewEventBriefing?.Invoke(RoundEventId.Round16TriadDuel); });
            BindClick(root, "event-triad-encyclopedia-btn", () => { Show(false); openEventEncyclopedia?.Invoke(RoundEventId.Round16TriadDuel); });
            BindClick(root, "event-pepsi-start-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartPepsimanBriefing);
            });
            BindClick(root, "event-pepsi-quick-btn", () => net?.RequestTestAction(TestActionKind.StartPepsimanQuick));
            BindClick(root, "event-pepsi-skip-btn", () => net?.RequestTestAction(TestActionKind.SkipPepsimanDelay));
            BindClick(root, "event-pepsi-bigcan-btn", () => net?.RequestTestAction(TestActionKind.GiveBigPepsiCan, targetUnitId: CurrentDrawerTargetHeroId()));
            BindClick(root, "event-pepsi-briefing-btn", () => { Show(false); previewEventBriefing?.Invoke(RoundEventId.Round12Pepsiman); });
            BindClick(root, "event-pepsi-encyclopedia-btn", () => { Show(false); openEventEncyclopedia?.Invoke(RoundEventId.Round12Pepsiman); });
            BindClick(root, "event-mansion-start-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartMansionBriefing);
            });
            BindClick(root, "event-mansion-quick-btn", () => net?.RequestTestAction(TestActionKind.StartMansionQuick));
            BindClick(root, "event-mansion-skip-btn", () => net?.RequestTestAction(TestActionKind.SkipMansionTimer));
            BindClick(root, "event-mansion-briefing-btn", () => { Show(false); previewEventBriefing?.Invoke(RoundEventId.Round10TohnoMansion); });
            BindClick(root, "event-mansion-encyclopedia-btn", () => { Show(false); openEventEncyclopedia?.Invoke(RoundEventId.Round10TohnoMansion); });
            BindClick(root, "event-angra-start-btn", () =>
            {
                Show(false);
                net?.RequestTestAction(TestActionKind.StartAngraBriefing);
            });
            BindClick(root, "event-angra-quick-btn", () => net?.RequestTestAction(TestActionKind.StartAngraQuick));
            BindClick(root, "event-angra-skip-btn", () => net?.RequestTestAction(TestActionKind.SkipAngraPhase));
            BindClick(root, "event-angra-dmg-btn", () => net?.RequestTestAction(TestActionKind.AddSakuraStageDamage, arg0: 0));
            BindClick(root, "event-angra-briefing-btn", () => { Show(false); previewEventBriefing?.Invoke(RoundEventId.AngraMainyu); });
            BindClick(root, "event-angra-encyclopedia-btn", () => { Show(false); openEventEncyclopedia?.Invoke(RoundEventId.AngraMainyu); });
            BindClick(root, "win-blue-btn", () => net?.RequestTestAction(TestActionKind.AddRoundWin, arg0: 0));
            BindClick(root, "win-red-btn", () => net?.RequestTestAction(TestActionKind.AddRoundWin, arg0: 1));
            BindClick(root, "give-gold-btn", () => net?.RequestTestAction(TestActionKind.GiveGold10k, targetUnitId: CurrentDrawerTargetHeroId()));
            BindClick(root, "give-shard-btn", () => net?.RequestTestAction(TestActionKind.GiveGrailShard, targetUnitId: CurrentDrawerTargetHeroId()));
            BindClick(root, "give-relic-btn", () => net?.RequestTestAction(TestActionKind.GiveRelic, targetUnitId: CurrentDrawerTargetHeroId()));
            BindClick(root, "give-talent-white-btn", () => net?.RequestTestAction(TestActionKind.GiveTalent, targetUnitId: CurrentDrawerTargetHeroId(), arg0: (int)TalentTier.White));
            BindClick(root, "give-talent-yellow-btn", () => net?.RequestTestAction(TestActionKind.GiveTalent, targetUnitId: CurrentDrawerTargetHeroId(), arg0: (int)TalentTier.Yellow));
            BindClick(root, "give-talent-red-btn", () => net?.RequestTestAction(TestActionKind.GiveTalent, targetUnitId: CurrentDrawerTargetHeroId(), arg0: (int)TalentTier.Red));
            BindClick(root, "give-talent-all-btn", () => net?.RequestTestAction(TestActionKind.GiveAllTalents, targetUnitId: CurrentDrawerTargetHeroId()));
            BindClick(root, "reset-talents-btn", () => net?.RequestTestAction(TestActionKind.ResetTalents, targetUnitId: CurrentDrawerTargetHeroId()));
            if (openTalentTreeBtn != null) openTalentTreeBtn.clicked += () => { GameAudioManager.PlayUiClick(); toggleTalentTree?.Invoke(); };
            BindClick(root, "bm-resolve-btn", () => net?.RequestTestAction(TestActionKind.BmResolve));
            BindClick(root, "bm-restart-btn", () => net?.RequestTestAction(TestActionKind.BmRestart));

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
                net?.RequestTestAction(TestActionKind.BmGiveLot, targetUnitId: CurrentDrawerTargetHeroId(), arg0: idx);
            });
            BindClick(root, "spawn-test-ally", () => net?.SpawnTestAlly(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]));
            BindClick(root, "spawn-test-enemy", () => net?.SpawnTestEnemy(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]));
            BindClick(root, "restore-heroes", () => net?.RestoreTestHeroes());
            BindClick(root, "kill-selected-unit", () => net?.RequestTestAction(TestActionKind.KillUnit, targetUnitId: CurrentDrawerKillUnitId()));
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
            shownKillUnitId = int.MinValue;
            shownKillUnitEnabled = -1;
            shownKillUnitText = null;
            InvalidateTabCaches(0);
            InvalidateTabCaches(1);
            InvalidateTabCaches(2);
            InvalidateTabCaches(3);
            nextDiagUpdateTime = -1f;
            shownDiagHasClient = -1;
            shownDiagPending = shownDiagPingMs = shownDiagDelayMs = int.MinValue;
            voidMapPanel?.InvalidateCaches();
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
                shownSandboxPresetCount = -1;
                shownSandboxTitle = null;
                shownSandboxActiveMask = int.MinValue;
                shownExtraSandboxCount = -1;
                shownExtraSandboxTitle = null;
                shownExtraSandboxActiveMask = int.MinValue;
                shownExtraSandboxChoiceCount = -1;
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
                shownNoTimeLimit = shownPreviewPodium = shownWinterMap = shownMatchTargetIsEnemy = -1;
                shownMatchTargetText = null;
            }
            else if (tab == 3)
            {
                shownEventDuelStatus = null;
                shownEventTriadStatus = null;
                shownEventDuelSkipEnabled = -1;
            }
        }

        void UpdateDrawer(bool serverStarted)
        {
            int hostStarted = (serverStarted || net.IsMultiplayerTestMode) ? 1 : 0;
            if (hostStarted != shownHostStarted)
            {
                shownHostStarted = hostStarted;
                if (hostOptions != null) hostOptions.style.display = hostStarted != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            int canPreview = net.CanPreview ? 1 : 0;
            int canSpeed = net.CanAdjustPreviewSpeed ? 1 : 0;
            int previewSig = canPreview | (canSpeed << 1);
            if (previewSig != shownCanPreview)
            {
                shownCanPreview = previewSig;
                var d = canPreview != 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (previewOptions != null) previewOptions.style.display = d;
                if (restoreHeroesBtn != null) restoreHeroesBtn.style.display = d;
                if (previewKillRow != null) previewKillRow.style.display = d;
                if (previewSpeedRow != null) previewSpeedRow.style.display = canSpeed != 0 ? DisplayStyle.Flex : DisplayStyle.None;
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

            if (canPreview != 0)
            {
                UpdateKillSelectedUnitButton();
                UpdateActiveTab();
                if (net.Client != null)
                {
                    var world = net.Client.World;
                    int ownId = net.Client.OwnUnitId;
                    var mapTarget = world.GetUnit(ResolveSelectedHeroId(world, ownId)) ?? world.GetUnit(ownId);
                    voidMapPanel?.Update(world, mapTarget, IsOpen);
                }
                else
                {
                    voidMapPanel?.Hide();
                }
            }
            else
            {
                voidMapPanel?.Hide();
            }
            UpdateDiagnostics();
        }

        void UpdateActiveTab()
        {
            switch (activeTab)
            {
                case 0: UpdateTestHeroes(); break;
                case 1: UpdateDummyDrawerSection(); break;
                case 2: UpdateMatchDrawerSection(); break;
                case 3: UpdateEventsDrawerSection(); break;
            }
        }

        int CurrentDrawerKillUnitId()
        {
            if (net?.Client == null) return -1;
            return ResolveSelectedKillableUnitId(net.Client.World, net.Client.OwnUnitId);
        }

        int ResolveSelectedKillableUnitId(Simulation world, int ownId)
        {
            if (world == null) return -1;
            if (playerInput != null)
            {
                int inspId = playerInput.InspectedUnitId;
                if (inspId >= 0 && world.GetUnit(inspId) != null) return inspId;
                var own = world.GetUnit(ownId);
                if (playerInput.IsCommandingCompanion && own != null
                    && world.GetControlledCompanion(own) is Unit comp)
                    return comp.Id;
                if (playerInput.ControllingMaster && own != null
                    && world.GetMaster(own) is Unit ownMaster)
                    return ownMaster.Id;
            }
            return ResolveSelectedHeroId(world, ownId);
        }

        void UpdateKillSelectedUnitButton()
        {
            if (killSelectedBtn == null || net?.Client == null) return;
            var world = net.Client.World;
            int ownId = net.Client.OwnUnitId;
            var ownHero = world.GetUnit(ownId);
            int killId = ResolveSelectedKillableUnitId(world, ownId);
            var target = world.GetUnit(killId);
            bool canKill = target != null && (target.Kind == UnitKind.Master ? target.MasterState != MasterState.Downed : target.IsAlive);
            int enabledFlag = canKill ? 1 : 0;
            string text = FormatKillTargetLabel(world, target, ownHero, ownId, canKill);

            if (killId != shownKillUnitId || enabledFlag != shownKillUnitEnabled || text != shownKillUnitText)
            {
                shownKillUnitId = killId;
                shownKillUnitEnabled = enabledFlag;
                shownKillUnitText = text;
                killSelectedBtn.text = text;
                killSelectedBtn.SetEnabled(canKill);
            }
        }

        static string FormatKillTargetLabel(Simulation world, Unit target, Unit ownHero, int ownId, bool canKill)
        {
            if (target == null) return "УБИТЬ ВЫДЕЛЕННОГО";
            string name = null;
            if (!string.IsNullOrEmpty(target.Loadout))
            {
                var hv = HeroVisual.For(target, world);
                if (hv != null && !ReferenceEquals(hv, HeroVisual.For((string)null)))
                    name = !string.IsNullOrEmpty(hv.ShortName) ? hv.ShortName : hv.Name;
            }
            if (string.IsNullOrEmpty(name))
            {
                name = target.Kind switch
                {
                    UnitKind.Ward => "Вард",
                    UnitKind.Objective => "Объект",
                    UnitKind.Decoy => "Приманка",
                    UnitKind.Summon => "Призыв",
                    UnitKind.Master => "Мастер",
                    _ => $"Юнит #{target.Id + 1}",
                };
            }
            string role = target.Id == ownId ? "свой"
                : target.Kind == UnitKind.Objective ? "объект"
                : ownHero != null && target.Team != ownHero.Team ? "враг"
                : target.Kind == UnitKind.Master ? "мастер"
                : "союз";
            return canKill ? $"УБИТЬ: {name} · {role}" : $"УБИТЬ: {name} · мёртв";
        }

        int CurrentDrawerTargetHeroId()
        {
            if (net?.Client == null) return -1;
            return ResolveSelectedHeroId(net.Client.World, net.Client.OwnUnitId);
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
                SyncLoadoutDropdown(testHero, Loadouts.SandboxHeroes, heroLoadout);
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
                        int variant = TalentCatalog.ResolveTreeVariant(targetHero);
                        int unlocked = TalentCatalog.CountUnlockedTotal(targetHero.TalentMask, targetHero.Loadout, variant);
                        int total = TalentCatalog.CountVisibleNodes(targetHero.Loadout, variant);
                        talentSummaryLabel.text = TalentCatalog.UsesManualCurrency(targetHero.Loadout)
                            ? $"{unlocked}/{total} · Б:{tw} Ж:{ty} К:{tr}"
                            : $"{unlocked}/{total} · АВТО";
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

            UpdateHeroSandboxSection(targetHero);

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
            SyncToggle(winterMapToggle, net.ActiveMapTheme == FuyukiMapTheme.Winter, ref shownWinterMap);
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

        void UpdateEventsDrawerSection()
        {
            if (net.Client == null) return;
            var world = net.Client.World;
            var rounds = world.Rounds;
            var duel = rounds.Duel;
            string briefingSummary = rounds.EventBriefing.SkipVoteCount > 0
                ? $"БРИФИНГ {rounds.EventBriefing.DecidedCount}/{rounds.EventBriefing.RequiredCount} · ПРОПУСК {rounds.EventBriefing.SkipVoteCount}/{rounds.EventBriefing.SkipVoteThreshold}"
                : $"БРИФИНГ {rounds.EventBriefing.DecidedCount}/{rounds.EventBriefing.RequiredCount}";
            string status = !rounds.Enabled ? "РАУНДЫ ВЫКЛ."
                : rounds.EventBriefing.IsActive ? briefingSummary
                : duel.IsSelection ? $"ВЫБОР · {Mathf.CeilToInt(Mathf.Max(0f, duel.SelectionRemaining))} С"
                : duel.IsIntro ? $"СТАРТ · {Mathf.CeilToInt(Mathf.Max(0f, duel.IntroRemaining))} С"
                : duel.IsVoidEscapeHold ? $"ПУСТОТА · {Mathf.CeilToInt(Mathf.Max(0f, duel.VoidHoldRemaining))} С"
                : duel.IsFighting ? (rounds.ZoneActivationRemaining > 0f ? $"БОЙ · КРУГ ЧЕРЕЗ {Mathf.CeilToInt(rounds.ZoneActivationRemaining)} С" : "БОЙ 1×1")
                : $"РАУНД {rounds.RoundNumber}";
            if (status != shownEventDuelStatus)
            {
                shownEventDuelStatus = status;
                if (eventDuelStatusLabel != null) eventDuelStatusLabel.text = status;
            }

            string triadStatus = !rounds.Enabled ? "РАУНДЫ ВЫКЛ."
                : !duel.IsTriad ? "НЕ АКТИВЕН"
                : rounds.EventBriefing.IsActive ? briefingSummary
                : duel.IsSelection ? $"РОЛИ · {Mathf.CeilToInt(Mathf.Max(0f, duel.SelectionRemaining))} С"
                : duel.IsIntro ? $"СТАРТ · {Mathf.CeilToInt(Mathf.Max(0f, duel.IntroRemaining))} С"
                : duel.IsFighting ? "БОЙ 3 В 1" : "НЕ АКТИВЕН";
            if (triadStatus != shownEventTriadStatus)
            {
                shownEventTriadStatus = triadStatus;
                if (eventTriadStatusLabel != null) eventTriadStatusLabel.text = triadStatus;
            }

            int canSkip = rounds.Enabled && rounds.Active && (rounds.EventBriefing.IsActive
                || duel.IsSelection
                || duel.IsIntro
                || duel.IsVoidEscapeHold
                || (duel.IsFighting && rounds.ZoneActivationRemaining > 0f)) ? 1 : 0;
            if (canSkip != shownEventDuelSkipEnabled)
            {
                shownEventDuelSkipEnabled = canSkip;
                eventDuelSkipBtn?.SetEnabled(canSkip != 0);
            }

            var pepsi = rounds.PepsimanRace;
            string pepsiStatus = !rounds.Enabled ? "РАУНДЫ ВЫКЛ."
                : !pepsi.IsActive ? "НЕ АКТИВЕН"
                : !pepsi.HasBreached ? $"ВЫХОД · {Mathf.CeilToInt(Mathf.Max(0f, pepsi.StartDelayRemaining))} С"
                : pepsi.IsDrinking ? $"ПЬЁТ · {pepsi.DrinkRemaining:0.0} С"
                : pepsi.IsEnraged ? "ЯРОСТЬ КОЛЫ"
                : "ОХОТА";
            if (pepsiStatus != shownEventPepsiStatus)
            {
                shownEventPepsiStatus = pepsiStatus;
                if (eventPepsiStatusLabel != null) eventPepsiStatusLabel.text = pepsiStatus;
            }
            int canSkipPepsi = rounds.Enabled && pepsi.IsActive && !pepsi.HasBreached ? 1 : 0;
            if (canSkipPepsi != shownEventPepsiSkipEnabled)
            {
                shownEventPepsiSkipEnabled = canSkipPepsi;
                eventPepsiSkipBtn?.SetEnabled(canSkipPepsi != 0);
            }

            var angra = rounds.AngraMainyu;
            string angraStatus = angra.Active
                ? (rounds.EventBriefing.IsActive ? briefingSummary
                    : !angra.BossAlive ? "ГРААЛЬ УНИЧТОЖЕН"
                    : angra.IntroRemaining > 0f ? $"ПРОБУЖДЕНИЕ · {Mathf.CeilToInt(angra.IntroRemaining)} С"
                    : angra.Phase3 ? "ФАЗА 3 · ПОЖИРАНИЕ ФУЮКИ"
                    : angra.Phase2 ? $"ФАЗА 2 · ОХОТА (ТЕЛА {angra.SharedDevouredCorpses}/50)"
                    : $"ФАЗА 1 · ПРОРЫВ (ТЕЛА {angra.SharedDevouredCorpses}/25)")
                : (angra.EventPending ? $"СТАДИЯ 5/5 · СЛЕД. РАУНД"
                    : angra.SakuraStage >= AngraMainyuEventState.MaxStage
                        ? $"СТАДИЯ 5/5 · ТЕЛА {angra.SharedDevouredCorpses}"
                        : $"СТАДИЯ {angra.SakuraStage}/5 · {Mathf.RoundToInt(angra.SharedSakuraDamage):N0} / {Mathf.RoundToInt(angra.NextStageThreshold):N0}");
            if (angraStatus != shownEventAngraStatus)
            {
                shownEventAngraStatus = angraStatus;
                if (eventAngraStatusLabel != null) eventAngraStatusLabel.text = angraStatus;
            }
            int canSkipAngra = (rounds.EventBriefing.IsActive && rounds.EventBriefing.EventId == RoundEventId.AngraMainyu)
                || (angra.Active && angra.BossAlive && (rounds.InBuyPhase || angra.IntroRemaining > 0f || !angra.Phase3)) ? 1 : 0;
            if (canSkipAngra != shownEventAngraSkipEnabled)
            {
                shownEventAngraSkipEnabled = canSkipAngra;
                eventAngraSkipBtn?.SetEnabled(canSkipAngra != 0);
            }

            int mansionVisible = (net != null && net.IsSoloSandbox && !Simulation.AllowSoloSecretShowcase) ? 0 : 1;
            if (mansionVisible != shownEventMansionVisible)
            {
                shownEventMansionVisible = mansionVisible;
                if (eventMansionCard != null)
                    eventMansionCard.style.display = mansionVisible != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (mansionVisible == 0) return;

            var mansion = rounds.TohnoMansionEvent;
            string mansionStatus = !rounds.Enabled ? "РАУНДЫ ВЫКЛ."
                : !mansion.Active ? "НЕ АКТИВЕН"
                : rounds.EventBriefing.IsActive ? briefingSummary
                : mansion.FinaleActive ? (mansion.FinaleIsVictory ? "ФИНАЛ · САЦУ" : "ФИНАЛ · НАНАЯ")
                : rounds.InBuyPhase ? $"ЗАКУПКА · {Mathf.CeilToInt(Mathf.Max(0f, rounds.BuyTimeRemaining))} С"
                : mansion.FireActive ? $"ПОЖАР · {Mathf.CeilToInt(Mathf.Max(0f, mansion.SafeZoneRadius * 0.01f))} М"
                : $"ТУМАН · {Mathf.CeilToInt(Mathf.Max(0f, rounds.Remaining))} С";
            if (mansionStatus != shownEventMansionStatus)
            {
                shownEventMansionStatus = mansionStatus;
                if (eventMansionStatusLabel != null) eventMansionStatusLabel.text = mansionStatus;
            }
            int canSkipMansion = rounds.Enabled && rounds.Active && (rounds.EventBriefing.IsActive
                || (mansion.Active && (mansion.FinaleActive || rounds.InBuyPhase || !mansion.FireActive))) ? 1 : 0;
            if (canSkipMansion != shownEventMansionSkipEnabled)
            {
                shownEventMansionSkipEnabled = canSkipMansion;
                eventMansionSkipBtn?.SetEnabled(canSkipMansion != 0);
            }
        }

        void InitHeroSandboxSection(VisualElement pane)
        {
            if (pane == null) return;
            heroSandboxCard = MakeBox(null, "drawer-card");
            heroSandboxCard.style.display = DisplayStyle.None;

            heroSandboxTitle = new Label("СОСТОЯНИЕ ГЕРОЯ");
            heroSandboxTitle.AddToClassList("drawer-title");
            heroSandboxCard.Add(heroSandboxTitle);

            heroSandboxGrid = MakeBox(null, "drawer-btn-row");
            heroSandboxGrid.style.flexWrap = Wrap.Wrap;
            heroSandboxCard.Add(heroSandboxGrid);

            pane.Add(heroSandboxCard);
        }

        void InitHeroExtraSandboxSection(VisualElement heroesPane)
        {
            if (heroesPane == null) return;
            heroExtraSandboxCard = MakeBox(null, "drawer-card");
            heroExtraSandboxCard.style.display = DisplayStyle.None;

            var head = MakeBox(null, "drawer-card-head");
            heroExtraSandboxTitle = new Label("ИВЕНТЫ ГЕРОЯ");
            heroExtraSandboxTitle.AddToClassList("drawer-title");
            head.Add(heroExtraSandboxTitle);
            heroExtraSandboxStatus = new Label("");
            heroExtraSandboxStatus.AddToClassList("drawer-meta-pill");
            heroExtraSandboxStatus.style.display = DisplayStyle.None;
            head.Add(heroExtraSandboxStatus);
            heroExtraSandboxCard.Add(head);

            heroExtraSandboxChoiceRow = MakeBox(null, "drawer-create");
            heroExtraSandboxChoiceRow.style.marginBottom = 5f;
            heroExtraSandboxChoiceRow.style.display = DisplayStyle.None;
            heroExtraSandboxDropdown = new DropdownField();
            heroExtraSandboxDropdown.AddToClassList("drawer-dropdown");
            heroExtraSandboxDropdown.style.marginTop = 0f;
            heroExtraSandboxDropdown.style.marginBottom = 0f;
            heroExtraSandboxDropdown.style.marginLeft = 0f;
            heroExtraSandboxDropdown.style.marginRight = 0f;
            heroExtraSandboxDropdown.style.minWidth = 0f;
            heroExtraSandboxDropdown.style.height = 24f;
            heroExtraSandboxDropdown.style.minHeight = 24f;
            heroExtraSandboxDropdown.style.flexBasis = 0f;
            heroExtraSandboxDropdown.style.flexGrow = 1f;
            heroExtraSandboxDropdown.style.flexShrink = 1f;
            heroExtraSandboxDropdown.RegisterValueChangedCallback(_ =>
            {
                int idx = heroExtraSandboxDropdown.index;
                heroExtraSandboxDropdown.tooltip = idx >= 0 && idx < heroExtraChoiceTooltips.Count
                    ? heroExtraChoiceTooltips[idx]
                    : string.Empty;
            });
            heroExtraSandboxChoiceRow.Add(heroExtraSandboxDropdown);

            heroExtraSandboxRunBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                int idx = heroExtraSandboxDropdown != null ? heroExtraSandboxDropdown.index : -1;
                if (idx >= 0 && idx < heroExtraChoicePresetIndices.Count)
                    net?.RequestTestAction(TestActionKind.ApplyHeroSandboxExtraPreset, targetUnitId: CurrentDrawerTargetHeroId(), arg0: heroExtraChoicePresetIndices[idx]);
            })
            {
                text = "ЗАПУСТИТЬ",
                tooltip = "Запустить выбранный эффект из списка",
            };
            heroExtraSandboxRunBtn.AddToClassList("drawer-btn");
            heroExtraSandboxRunBtn.AddToClassList("drawer-accent");
            heroExtraSandboxRunBtn.style.width = 76f;
            heroExtraSandboxRunBtn.style.height = 24f;
            heroExtraSandboxRunBtn.style.marginLeft = 5f;
            heroExtraSandboxRunBtn.style.marginRight = 0f;
            heroExtraSandboxRunBtn.style.marginTop = 0f;
            heroExtraSandboxRunBtn.style.marginBottom = 0f;
            heroExtraSandboxRunBtn.style.flexShrink = 0f;
            heroExtraSandboxRunBtn.style.fontSize = 10f;
            heroExtraSandboxChoiceRow.Add(heroExtraSandboxRunBtn);
            heroExtraSandboxCard.Add(heroExtraSandboxChoiceRow);

            heroExtraSandboxGrid = MakeBox(null, "drawer-btn-row", "drawer-btn-row-last");
            heroExtraSandboxGrid.style.flexWrap = Wrap.Wrap;
            heroExtraSandboxCard.Add(heroExtraSandboxGrid);

            heroesPane.Add(heroExtraSandboxCard);
        }

        void UpdateHeroSandboxSection(Unit targetHero)
        {
            if (heroSandboxCard == null) return;

            ISandboxPresetAbility presetAb = null;
            if (targetHero != null)
            {
                for (int i = 0; i < targetHero.Abilities.Count; i++)
                {
                    if (targetHero.Abilities[i] is ISandboxPresetAbility ab)
                    {
                        presetAb = ab;
                        break;
                    }
                }
            }

            if (presetAb == null)
            {
                if (shownSandboxPresetCount != 0)
                {
                    shownSandboxPresetCount = 0;
                    shownSandboxTitle = null;
                    shownSandboxActiveMask = int.MinValue;
                    heroSandboxCard.style.display = DisplayStyle.None;
                }
                UpdateHeroExtraSandboxSection(null, null);
                return;
            }

            bool soloSandbox = net != null && net.IsSoloSandbox && !Simulation.AllowSoloSecretShowcase;
            UpdateHeroExtraSandboxSection(presetAb, targetHero, soloSandbox);

            int count = presetAb.GetSandboxPresets(targetHero, sandboxPresetBuf, soloSandbox);
            if (count <= 0)
            {
                if (shownSandboxPresetCount != 0)
                {
                    shownSandboxPresetCount = 0;
                    shownSandboxSolo = soloSandbox ? 1 : 0;
                    heroSandboxCard.style.display = DisplayStyle.None;
                }
                return;
            }

            int activeMask = 0;
            for (int i = 0; i < count; i++)
                if (sandboxPresetBuf[i].IsActive) activeMask |= 1 << i;

            int soloFlag = soloSandbox ? 1 : 0;
            string title = presetAb.SandboxSectionTitle ?? "СОСТОЯНИЕ ГЕРОЯ";
            if (count == shownSandboxPresetCount && title == shownSandboxTitle && activeMask == shownSandboxActiveMask && soloFlag == shownSandboxSolo)
                return;

            shownSandboxPresetCount = count;
            shownSandboxTitle = title;
            shownSandboxActiveMask = activeMask;
            shownSandboxSolo = soloFlag;

            heroSandboxCard.style.display = DisplayStyle.Flex;
            if (heroSandboxTitle != null) heroSandboxTitle.text = title;

            while (heroSandboxButtons.Count < count)
            {
                int idx = heroSandboxButtons.Count;
                heroSandboxPresetIds.Add(idx);
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    int presetId = idx < heroSandboxPresetIds.Count ? heroSandboxPresetIds[idx] : idx;
                    net?.RequestTestAction(TestActionKind.ApplyHeroSandboxPreset, targetUnitId: CurrentDrawerTargetHeroId(), arg0: presetId);
                });
                btn.AddToClassList("drawer-btn");
                btn.style.flexGrow = 1;
                btn.style.flexBasis = new Length(46f, LengthUnit.Percent);
                btn.style.marginBottom = 4f;
                heroSandboxButtons.Add(btn);
                heroSandboxGrid.Add(btn);
            }

            for (int i = 0; i < heroSandboxButtons.Count; i++)
            {
                var btn = heroSandboxButtons[i];
                bool vis = i < count;
                btn.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
                if (!vis) continue;
                var info = sandboxPresetBuf[i];
                heroSandboxPresetIds[i] = info.PresetId >= 0 ? info.PresetId : i;
                btn.text = info.Label;
                btn.tooltip = info.Tooltip;
                btn.EnableInClassList("drawer-accent", info.IsActive);
            }
        }

        void UpdateHeroExtraSandboxSection(ISandboxPresetAbility presetAb, Unit targetHero, bool soloSandbox = false)
        {
            if (heroExtraSandboxCard == null) return;
            int count = presetAb != null && targetHero != null
                ? presetAb.GetSandboxExtraPresets(targetHero, extraSandboxPresetBuf, soloSandbox)
                : 0;
            if (count <= 0)
            {
                if (shownExtraSandboxCount != 0)
                {
                    shownExtraSandboxCount = 0;
                    shownExtraSandboxTitle = null;
                    shownExtraSandboxActiveMask = int.MinValue;
                    shownExtraSandboxChoiceCount = -1;
                    heroExtraSandboxCard.style.display = DisplayStyle.None;
                }
                return;
            }

            int activeMask = 0;
            for (int i = 0; i < count; i++)
                if (extraSandboxPresetBuf[i].IsActive) activeMask |= 1 << i;

            string title = presetAb.SandboxExtraSectionTitle ?? "ИВЕНТЫ ГЕРОЯ";
            if (count == shownExtraSandboxCount && title == shownExtraSandboxTitle && activeMask == shownExtraSandboxActiveMask)
                return;

            bool structureChanged = count != shownExtraSandboxCount || title != shownExtraSandboxTitle;
            shownExtraSandboxCount = count;
            shownExtraSandboxTitle = title;
            shownExtraSandboxActiveMask = activeMask;

            heroExtraSandboxCard.style.display = DisplayStyle.Flex;
            if (heroExtraSandboxTitle != null) heroExtraSandboxTitle.text = title;

            heroExtraChoicePresetIndices.Clear();
            heroExtraChoiceTooltips.Clear();
            heroExtraActionPresetIndices.Clear();

            string activeChoiceLabel = null;
            int activeChoiceCount = 0;
            for (int i = 0; i < count; i++)
            {
                var info = extraSandboxPresetBuf[i];
                if (info.IsChoice)
                {
                    heroExtraChoicePresetIndices.Add(i);
                    heroExtraChoiceTooltips.Add(info.Tooltip ?? string.Empty);
                    if (info.IsActive)
                    {
                        activeChoiceCount++;
                        if (activeChoiceLabel == null) activeChoiceLabel = info.Label;
                    }
                }
                else
                {
                    heroExtraActionPresetIndices.Add(i);
                }
            }

            int choiceCount = heroExtraChoicePresetIndices.Count;
            int actionCount = heroExtraActionPresetIndices.Count;

            if (heroExtraSandboxStatus != null)
            {
                if (activeChoiceCount > 0)
                {
                    heroExtraSandboxStatus.style.display = DisplayStyle.Flex;
                    heroExtraSandboxStatus.text = activeChoiceCount == 1 ? activeChoiceLabel : $"{activeChoiceCount} АКТ.";
                }
                else
                {
                    heroExtraSandboxStatus.style.display = DisplayStyle.None;
                }
            }

            if (heroExtraSandboxChoiceRow != null && heroExtraSandboxDropdown != null)
            {
                if (choiceCount > 0)
                {
                    heroExtraSandboxChoiceRow.style.display = DisplayStyle.Flex;
                    heroExtraSandboxChoiceRow.style.marginBottom = actionCount > 0 ? 5f : 0f;
                    if (structureChanged || choiceCount != shownExtraSandboxChoiceCount)
                    {
                        shownExtraSandboxChoiceCount = choiceCount;
                        int prevIdx = heroExtraSandboxDropdown.index;
                        var labels = new List<string>(choiceCount);
                        for (int i = 0; i < choiceCount; i++)
                            labels.Add(extraSandboxPresetBuf[heroExtraChoicePresetIndices[i]].Label);
                        heroExtraSandboxDropdown.choices = labels;
                        int nextIdx = prevIdx >= 0 && prevIdx < choiceCount ? prevIdx : 0;
                        heroExtraSandboxDropdown.SetValueWithoutNotify(labels[nextIdx]);
                        heroExtraSandboxDropdown.tooltip = heroExtraChoiceTooltips[nextIdx];
                    }
                }
                else
                {
                    shownExtraSandboxChoiceCount = 0;
                    heroExtraSandboxChoiceRow.style.display = DisplayStyle.None;
                }
            }

            if (heroExtraSandboxGrid != null)
            {
                heroExtraSandboxGrid.style.display = actionCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                while (heroExtraSandboxButtons.Count < actionCount)
                {
                    int slotIdx = heroExtraSandboxButtons.Count;
                    var btn = new Button(() =>
                    {
                        GameAudioManager.PlayUiClick();
                        if (slotIdx >= 0 && slotIdx < heroExtraActionPresetIndices.Count)
                            net?.RequestTestAction(TestActionKind.ApplyHeroSandboxExtraPreset, targetUnitId: CurrentDrawerTargetHeroId(), arg0: heroExtraActionPresetIndices[slotIdx]);
                    });
                    btn.AddToClassList("drawer-btn");
                    btn.style.flexGrow = 1;
                    btn.style.flexBasis = new Length(46f, LengthUnit.Percent);
                    heroExtraSandboxButtons.Add(btn);
                    heroExtraSandboxGrid.Add(btn);
                }

                for (int i = 0; i < heroExtraSandboxButtons.Count; i++)
                {
                    var btn = heroExtraSandboxButtons[i];
                    bool vis = i < actionCount;
                    btn.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!vis) continue;
                    var info = extraSandboxPresetBuf[heroExtraActionPresetIndices[i]];
                    btn.text = info.Label;
                    btn.tooltip = info.Tooltip;
                    btn.EnableInClassList("drawer-accent", info.IsActive);
                }
            }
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
            var resetBtn = new Button(() => { GameAudioManager.PlayUiClick(); net?.RequestTestAction(TestActionKind.ResetDummyCombo); })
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
            int packed = GameNet.PackDummyConfig(
                dummyInfiniteHpToggle.value,
                dummyAutoFaceToggle.value,
                dummyAutoHealToggle.value,
                combatLevel,
                mode,
                Mathf.Clamp(dummyLevelValue, 1, 5),
                dummySectorIndex == 1);
            net?.RequestTestAction(TestActionKind.SetDummyConfig, arg0: packed);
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
            int pingMs = hasClient != 0 ? (int)Math.Round(net.PingMs) : 0;
            int delayMs = views != null ? (int)Math.Round(views.RemoteDelayMs) : 0;

            if (hasClient == shownDiagHasClient && pending == shownDiagPending
                && pingMs == shownDiagPingMs && delayMs == shownDiagDelayMs)
                return;

            shownDiagHasClient = hasClient;
            shownDiagPending = pending;
            shownDiagPingMs = pingMs;
            shownDiagDelayMs = delayMs;

            diagnostics.text = hasClient == 0
                ? "Нет соединения"
                : $"Пинг: {pingMs} мс · Буфер: {delayMs} мс · Очередь: {pending}";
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
