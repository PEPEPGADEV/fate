using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Start screen (fate-standalone MainMenu style: left navigation sidebar + right map/mode/Servant/Master
    /// picker, pre-match lobby &amp; draft room) and the in-match F10 drawer with training controls and connection info.
    /// </summary>
    public sealed partial class MatchMenu
    {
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

        readonly GameNet net;
        readonly UnitViews views;
        readonly VisualElement lobby, lobbyPlayPanel, menu, hostOptions, previewOptions, tooltip;
        readonly VisualElement menuPanel, previewSpeed;
        readonly Button menuButton, lobbyModeHost, lobbyModeJoin, lobbyStart;
        Button lobbyNavPlay, lobbyNavCodex;
        CodexPanel codexPanel;
        bool codexOpen;
        bool wasShowingRoom;
        readonly Button[] speedButtons = new Button[SpeedChoices.Length];
        readonly Label diagnostics, speedLabel, drawerKey, lobbySummary, lobbyStatus;
        readonly Toggle wtf, masterUpgraded, sealsEmpowered, noTimeLimit;
        readonly DropdownField testHero, testMaster;
        readonly TextField address;
        readonly VisualElement testHeroes, testHeroesSection;
        readonly List<Button> heroButtons = new List<Button>();
        readonly List<(string Loadout, Button Card)> lobbyHeroCards = new List<(string, Button)>();
        readonly List<(string Loadout, Button Card)> lobbyMasterCards = new List<(string, Button)>();

        Toggle dummyEnabledToggle, dummyAutoFaceToggle, dummyAutoHealToggle, showHitboxesToggle;
        DropdownField dummyDefenseDropdown, dummyLevelDropdown, dummySectorDropdown;
        VisualElement dummyTelemetryRow;
        Label dummyStatsLabel;

        string selectedLobbyHero;
        string selectedLobbyMaster;
        string activeMapLabel = "Фуюки";
        bool hostMode = true;

        public bool IsOpen { get; private set; }
        public bool LobbyShown { get; private set; } = true;

        internal VisualElement FocusedPanelElement =>
            IsOpen && menuPanel.panel?.focusController.focusedElement is VisualElement focused && menuPanel.Contains(focused)
                ? focused : null;

        internal bool EditingText =>
            (IsOpen && FocusedPanelElement is TextField)
            || (LobbyShown && IsLobbyTextFieldFocused());

        public MatchMenu(VisualElement root, GameNet net, UnitViews views, Action openSettings)
        {
            this.net = net;
            this.views = views;
            lobby = root.Q("lobby");
            lobbyPlayPanel = root.Q("lobby-play-panel");
            menu = root.Q("menu");
            menuPanel = root.Q("menu-panel");
            menuButton = root.Q<Button>("menu-button");
            drawerKey = root.Q<Label>(className: "drawer-key");
            previewSpeed = root.Q("preview-speed");
            menuButton.clicked += () => { GameAudioManager.PlayUiClick(); Show(!IsOpen); };
            menuPanel.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (IsOpen && e.newRect.height > 0f) menuButton.style.top = e.newRect.height * 0.5f;
            });
            hostOptions = root.Q("host-options");
            previewOptions = root.Q("preview-options");
            tooltip = root.Q("ability-tooltip");
            diagnostics = root.Q<Label>("diagnostics");
            speedLabel = root.Q<Label>("speed-label");
            wtf = root.Q<Toggle>("wtf");
            address = root.Q<TextField>("address");
            lobbySummary = root.Q<Label>("lobby-summary");
            lobbyStatus = root.Q<Label>("lobby-status");
            lobbyModeHost = root.Q<Button>("lobby-mode-host");
            lobbyModeJoin = root.Q<Button>("lobby-mode-join");
            lobbyStart = root.Q<Button>("lobby-start");
            testHeroes = root.Q("test-heroes");
            testHeroesSection = root.Q("test-heroes-section");
            if (testHeroesSection != null) testHeroesSection.style.display = DisplayStyle.None;

            var playable = Loadouts.PlayableHeroes;
            var masters = Loadouts.PlayableMasters;
            selectedLobbyHero = playable.Count > 0 ? playable[0] : "";
            selectedLobbyMaster = masters.Count > 0 ? masters[0] : "";
            selectedDraftHero = selectedLobbyHero;
            selectedDraftMaster = selectedLobbyMaster;

            InitStartScreen(root, playable, masters, openSettings);
            InitLobbyAndDraftUi(playable, masters);
            InitDummyDrawerSection();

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

            wtf.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.Wtf = e.newValue; });
            for (int i = 0; i < SpeedChoices.Length; i++)
            {
                var (name, speed) = SpeedChoices[i];
                var btn = root.Q<Button>(name);
                speedButtons[i] = btn;
                if (btn != null) btn.clicked += () => { GameAudioManager.PlayUiClick(); net.PreviewSpeed = speed; };
            }
            RefreshKeyLabels();
            Show(false);
            if (menu != null) menu.style.display = DisplayStyle.None;
        }

        static void BindClick(VisualElement root, string name, Action action)
        {
            var btn = root.Q<Button>(name);
            if (btn != null) btn.clicked += () => { GameAudioManager.PlayUiClick(); action(); };
        }

        void InitStartScreen(VisualElement root, IReadOnlyList<string> playable, IReadOnlyList<string> masters, Action openSettings)
        {
            var sceneName = SceneManager.GetActiveScene().name;
            bool isFuyuki = string.Equals(sceneName, "Fuyuki", StringComparison.OrdinalIgnoreCase);
            activeMapLabel = isFuyuki ? "Фуюки" : string.IsNullOrEmpty(sceneName) ? "Арена" : sceneName;

            var mapTitle = root.Q<Label>("lobby-map-name");
            var mapDesc = root.Q<Label>("lobby-map-desc");
            var mapPreview = root.Q("lobby-map-preview");
            if (mapTitle != null) mapTitle.text = activeMapLabel;
            if (mapDesc != null) mapDesc.text = isFuyuki ? "арена, Unlimited Blade Works, Army of the King" : "плоская тренировочная арена";
            if (mapPreview != null && Resources.Load<Texture2D>("Hud/minimap_arena") is Texture2D tex)
                mapPreview.style.backgroundImage = new StyleBackground(tex);

            lobbyNavPlay = root.Q<Button>("lobby-nav-play");
            lobbyNavCodex = root.Q<Button>("lobby-nav-codex");
            if (lobbyPlayPanel?.parent != null)
                codexPanel = new CodexPanel(lobbyPlayPanel.parent);
            if (lobbyNavPlay != null) lobbyNavPlay.clicked += () => { GameAudioManager.PlayUiClick(); SetCodexOpen(false); };
            if (lobbyNavCodex != null) lobbyNavCodex.clicked += () => { GameAudioManager.PlayUiClick(); SetCodexOpen(true); };
            BindClick(root, "lobby-settings", () => openSettings?.Invoke());
            BindClick(root, "lobby-quit", () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });

            if (lobbyModeHost != null) lobbyModeHost.clicked += () => { GameAudioManager.PlayUiClick(); SetStartMode(true); };
            if (lobbyModeJoin != null) lobbyModeJoin.clicked += () => { GameAudioManager.PlayUiClick(); SetStartMode(false); };
            address?.RegisterValueChangedCallback(_ => RefreshLobbySummary());

            var heroesGrid = root.Q("lobby-heroes-grid");
            if (heroesGrid != null)
            {
                heroesGrid.Clear();
                for (int i = 0; i < playable.Count; i++)
                {
                    string loadout = playable[i];
                    var card = CreatePickCard(loadout, isMaster: false, () => ChooseLobbyHero(loadout));
                    lobbyHeroCards.Add((loadout, card));
                    heroesGrid.Add(card);
                }
            }

            var mastersGrid = root.Q("lobby-masters-grid");
            if (mastersGrid != null)
            {
                mastersGrid.Clear();
                for (int i = 0; i < masters.Count; i++)
                {
                    string loadout = masters[i];
                    var card = CreatePickCard(loadout, isMaster: true, () => ChooseLobbyMaster(loadout));
                    lobbyMasterCards.Add((loadout, card));
                    mastersGrid.Add(card);
                }
            }

            if (lobbyStart != null) lobbyStart.clicked += OnStartClicked;
            SetStartMode(true);
            SetCodexOpen(false);
            ChooseLobbyHero(selectedLobbyHero);
            ChooseLobbyMaster(selectedLobbyMaster);
        }

        void SetCodexOpen(bool open)
        {
            codexOpen = open;
            if (open && codexPanel != null && codexPanel.ActiveTab == CodexTab.Heroes && !string.IsNullOrEmpty(selectedLobbyHero))
                codexPanel.SelectHero(selectedLobbyHero);
            lobbyNavPlay?.EnableInClassList("nav-active", !open);
            lobbyNavCodex?.EnableInClassList("nav-active", open);
        }

        static Button CreatePickCard(string loadout, bool isMaster, Action onPick)
        {
            var vis = HeroVisual.For(loadout);
            var card = new Button { text = "", focusable = true };
            card.AddToClassList("lobby-pick-card");
            if (isMaster) card.AddToClassList("master-pick");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("lobby-pick-art");
            if (vis.PortraitTexture != null) art.style.backgroundImage = new StyleBackground(vis.PortraitTexture);

            var nameLbl = new Label(vis.Name) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("lobby-pick-name");

            card.Add(art);
            card.Add(nameLbl);
            card.clicked += () => { GameAudioManager.PlayUiClick(); onPick?.Invoke(); };
            return card;
        }

        void SetStartMode(bool isHost)
        {
            hostMode = isHost;
            lobbyModeHost?.EnableInClassList("active", isHost);
            lobbyModeJoin?.EnableInClassList("active", !isHost);
            address?.SetEnabled(!isHost);
            if (lobbyCreateRoomBtn != null) lobbyCreateRoomBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            if (lobbyStart != null) lobbyStart.text = isHost ? "Быстрый бой" : "Подключиться";
            RefreshLobbySummary();
        }

        void ChooseLobbyHero(string loadout)
        {
            selectedLobbyHero = loadout;
            for (int i = 0; i < lobbyHeroCards.Count; i++)
                lobbyHeroCards[i].Card.EnableInClassList("active", lobbyHeroCards[i].Loadout == loadout);
            RefreshLobbySummary();
        }

        void ChooseLobbyMaster(string loadout)
        {
            selectedLobbyMaster = loadout;
            for (int i = 0; i < lobbyMasterCards.Count; i++)
                lobbyMasterCards[i].Card.EnableInClassList("active", lobbyMasterCards[i].Loadout == loadout);
            RefreshLobbySummary();
        }

        void RefreshLobbySummary()
        {
            if (lobbySummary == null) return;
            string heroName = !string.IsNullOrEmpty(selectedLobbyHero) ? HeroVisual.For(selectedLobbyHero).Name : "—";
            string masterName = !string.IsNullOrEmpty(selectedLobbyMaster) ? HeroVisual.For(selectedLobbyMaster).ShortName : "—";
            string where = hostMode ? "хост на этом ПК" : (address != null ? address.value.Trim() : "localhost");
            lobbySummary.text = $"{heroName}  ·  {masterName}  ·  {activeMapLabel}  ·  {where}";
        }

        void OnStartClicked()
        {
            GameAudioManager.PlayUiClick();
            if (lobbyStatus != null) lobbyStatus.text = "";
            if (net == null) return;
            SyncPlayerNameToNet();
            net.SelectedHero = selectedLobbyHero;
            net.SelectedMaster = selectedLobbyMaster;

            if (hostMode)
            {
                if (!net.StartQuickPlay() && lobbyStatus != null)
                    lobbyStatus.text = "Не удалось запустить локальный сервер.";
            }
            else
            {
                string target = address != null ? address.value.Trim() : "localhost";
                if (string.IsNullOrEmpty(target))
                {
                    if (lobbyStatus != null) lobbyStatus.text = "Укажите адрес хоста.";
                    return;
                }
                if (!net.Join(target) && lobbyStatus != null)
                    lobbyStatus.text = "Не удалось начать подключение.";
            }
        }

        static DropdownField HeroPicker(VisualElement root, string name, IReadOnlyList<string> heroes)
        {
            var field = root.Q<DropdownField>(name);
            if (field == null) return null;
            var choices = new List<string>(heroes.Count);
            for (int i = 0; i < heroes.Count; i++) choices.Add(HeroVisual.For(heroes[i]).Name);
            field.choices = choices;
            field.index = 0;
            return field;
        }

        public void RefreshKeyLabels()
        {
            var key = GameSettings.Current.GetActionBind(ActionBinding.MatchMenu).FormatDisplay();
            if (drawerKey != null) drawerKey.text = key;
            menuButton.tooltip = IsOpen ? $"Свернуть меню ({key})" : $"Открыть меню ({key})";
            codexPanel?.RefreshKeyLabels();
            draftInspector?.Refresh();
        }

        public void Show(bool show)
        {
            bool closing = IsOpen && !show;
            if (closing && FocusedPanelElement != null) menuButton.Focus();
            IsOpen = show;
            menu.EnableInClassList("expanded", show);
            menuButton.text = show ? "‹" : "›";
            RefreshKeyLabels();
            if (tooltip != null) tooltip.style.display = DisplayStyle.None;
        }

        public void Update(bool hideToggle = false)
        {
            var nm = net.Network;
            bool connectedOrStarting = nm.ServerManager.Started || nm.ClientManager.Started || net.HasPendingSessionStart;
            LobbyShown = !connectedOrStarting || net.CurrentLobbyPhase != LobbyPhase.InMatch;
            lobby.style.display = LobbyShown ? DisplayStyle.Flex : DisplayStyle.None;
            if (menu != null) menu.style.display = (LobbyShown || (hideToggle && !IsOpen)) ? DisplayStyle.None : DisplayStyle.Flex;
            if (LobbyShown)
            {
                if (IsOpen) Show(false);
                UpdateLobbyOverlay(connectedOrStarting);
                return;
            }
            wasShowingRoom = false;
            if (codexOpen) SetCodexOpen(false);
            if (!IsOpen) return;

            hostOptions.style.display = nm.ServerManager.Started ? DisplayStyle.Flex : DisplayStyle.None;
            var previewDisplay = net.CanPreview ? DisplayStyle.Flex : DisplayStyle.None;
            previewOptions.style.display = previewDisplay;
            previewSpeed.style.display = previewDisplay;
            speedLabel.style.display = previewDisplay;
            wtf.SetValueWithoutNotify(net.Wtf);
            noTimeLimit?.SetValueWithoutNotify(net.TestNoTimeLimit);
            speedLabel.text = $"Время · {net.PreviewSpeed:0.##}x";
            for (int i = 0; i < SpeedChoices.Length; i++)
                speedButtons[i]?.EnableInClassList("drawer-accent", Mathf.Approximately(net.PreviewSpeed, SpeedChoices[i].speed));

            if (net.CanPreview)
            {
                UpdateTestHeroes();
                UpdateDummyDrawerSection();
            }
            diagnostics.text = net.Client == null ? "Соединение не установлено" :
                $"Очередь: {net.Client.PendingCount}  ·  Ресимуляция: {net.Client.LastResimMs:0.00} мс\n" +
                $"Задержка отображения: {(views != null ? views.RemoteDelayMs : 0):0} мс";
        }

        void UpdateTestHeroes()
        {
            if (net.Client == null) return;
            var world = net.Client.World;
            var ownHero = world.GetUnit(net.Client.OwnUnitId);
            if (ownHero != null && testHero != null)
            {
                var heroes = Loadouts.PlayableHeroes;
                int hIdx = -1;
                for (int i = 0; i < heroes.Count; i++)
                    if (heroes[i] == ownHero.Loadout) { hIdx = i; break; }
                if (hIdx >= 0 && hIdx < testHero.choices.Count)
                    testHero.SetValueWithoutNotify(testHero.choices[hIdx]);
            }
            var ownMaster = world.GetMaster(ownHero);
            if (ownMaster != null)
            {
                var masters = Loadouts.PlayableMasters;
                int mIdx = -1;
                for (int i = 0; i < masters.Count; i++)
                    if (masters[i] == ownMaster.Loadout) { mIdx = i; break; }
                if (testMaster != null && mIdx >= 0 && mIdx < testMaster.choices.Count)
                    testMaster.SetValueWithoutNotify(testMaster.choices[mIdx]);
                masterUpgraded?.SetValueWithoutNotify(ownMaster.MasterUpgraded);
                sealsEmpowered?.SetValueWithoutNotify(ownMaster.MasterEmpowered);
            }
            while (heroButtons.Count < world.Units.Count)
            {
                int id = heroButtons.Count;
                var button = new Button(() => net.SelectTestHero(id));
                heroButtons.Add(button);
                testHeroes.Add(button);
            }
            int visibleHeroes = 0;
            for (int i = 0; i < heroButtons.Count; i++)
            {
                var unit = world.GetUnit(i);
                var button = heroButtons[i];
                bool show = unit != null && unit.Kind == UnitKind.Hero;
                button.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                visibleHeroes++;
                bool selected = unit.Id == net.Client.OwnUnitId;
                string deadSuffix = unit.IsAlive ? "" : " (погиб)";
                button.text = $"{(selected ? "▶ " : "")}{HeroVisual.For(unit.Loadout).ShortName} #{unit.Id + 1} · К{unit.Team + 1}{deadSuffix}";
                button.EnableInClassList("selected", selected);
                button.SetEnabled(unit.IsAlive && !selected);
            }
            if (testHeroesSection != null)
                testHeroesSection.style.display = visibleHeroes > 1 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void InitDummyDrawerSection()
        {
            if (previewOptions == null) return;
            var section = new VisualElement { name = "dummy-hitboxes-section" };
            section.AddToClassList("drawer-section");
            var title = new Label("МАНЕКЕН И ХИТБОКСЫ");
            title.AddToClassList("drawer-title");
            section.Add(title);

            dummyEnabledToggle = CreateDrawerToggle("Включить умный манекен", false, v => net.SetTestDummyEnabled(v));
            dummyDefenseDropdown = CreateDrawerDropdown(DummyDefenseChoices, 0, ApplyDummyConfigFromUi);
            dummyLevelDropdown = CreateDrawerDropdown(DummyLevelChoices, 1, ApplyDummyConfigFromUi);
            dummySectorDropdown = CreateDrawerDropdown(DummySectorChoices, 0, ApplyDummyConfigFromUi);
            dummyAutoFaceToggle = CreateDrawerToggle("Поворот к игроку", true, _ => ApplyDummyConfigFromUi());
            dummyAutoHealToggle = CreateDrawerToggle("Авто-отхил (2 с)", true, _ => ApplyDummyConfigFromUi());

            dummyTelemetryRow = new VisualElement { style = { marginTop = 4, marginBottom = 4 } };
            dummyStatsLabel = new Label("Комбо: 0 уд. · 0 ур. · DPS: 0") { style = { marginBottom = 4 } };
            dummyStatsLabel.AddToClassList("drawer-hint");
            var resetBtn = new Button(() => { GameAudioManager.PlayUiClick(); net.RunSoloTest((sim, _) => sim.Dummy.ResetCombo()); }) { text = "СБРОСИТЬ КОМБО" };
            dummyTelemetryRow.Add(dummyStatsLabel);
            dummyTelemetryRow.Add(resetBtn);

            showHitboxesToggle = CreateDrawerToggle("Показать боевые хитбоксы", false, v => net.ShowHitboxes = v);

            section.Add(dummyEnabledToggle);
            section.Add(dummyDefenseDropdown);
            section.Add(dummyLevelDropdown);
            section.Add(dummySectorDropdown);
            section.Add(dummyAutoFaceToggle);
            section.Add(dummyAutoHealToggle);
            section.Add(dummyTelemetryRow);
            section.Add(showHitboxesToggle);
            previewOptions.Add(section);
        }

        void ApplyDummyConfigFromUi()
        {
            var mode = dummyDefenseDropdown.index switch { 1 => DummyDefenseMode.Block, 2 => DummyDefenseMode.Parry, _ => DummyDefenseMode.None };
            net.RunSoloTest((sim, _) =>
            {
                sim.Dummy.DefenseMode = mode;
                sim.Dummy.DefenseLevel = Mathf.Clamp(dummyLevelDropdown.index + 1, 1, 5);
                sim.Dummy.DefenseAngle = dummySectorDropdown.index == 1 ? 360f : 180f;
                sim.Dummy.AutoFace = dummyAutoFaceToggle.value;
                sim.Dummy.AutoHeal = dummyAutoHealToggle.value;
            });
        }

        void UpdateDummyDrawerSection()
        {
            showHitboxesToggle?.SetValueWithoutNotify(net.ShowHitboxes);
            var dummy = net.TestDummy;
            if (dummy == null) return;
            dummyEnabledToggle?.SetValueWithoutNotify(dummy.Enabled);
            int modeIdx = dummy.DefenseMode switch { DummyDefenseMode.Block => 1, DummyDefenseMode.Parry => 2, _ => 0 };
            if (dummyDefenseDropdown != null && modeIdx < dummyDefenseDropdown.choices.Count)
                dummyDefenseDropdown.SetValueWithoutNotify(dummyDefenseDropdown.choices[modeIdx]);
            int lvlIdx = Mathf.Clamp(dummy.DefenseLevel - 1, 0, DummyLevelChoices.Count - 1);
            if (dummyLevelDropdown != null && lvlIdx < dummyLevelDropdown.choices.Count)
                dummyLevelDropdown.SetValueWithoutNotify(dummyLevelDropdown.choices[lvlIdx]);
            int secIdx = dummy.DefenseAngle >= 300f ? 1 : 0;
            if (dummySectorDropdown != null && secIdx < dummySectorDropdown.choices.Count)
                dummySectorDropdown.SetValueWithoutNotify(dummySectorDropdown.choices[secIdx]);
            dummyAutoFaceToggle?.SetValueWithoutNotify(dummy.AutoFace);
            dummyAutoHealToggle?.SetValueWithoutNotify(dummy.AutoHeal);
            if (dummyTelemetryRow != null) dummyTelemetryRow.style.display = dummy.Enabled ? DisplayStyle.Flex : DisplayStyle.None;
            if (dummyStatsLabel != null && dummy.Enabled)
                dummyStatsLabel.text = $"Комбо: {dummy.ComboHits} уд. · {dummy.ComboDamage:0} ур. · DPS: {dummy.ComboDps:0}";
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
            dd.style.width = Length.Percent(100);
            dd.style.minHeight = 28;
            dd.style.marginBottom = 4;
            var inp = dd.Q(className: "unity-base-popup-field__input");
            if (inp != null) inp.style.height = 28;
            dd.RegisterValueChangedCallback(_ => { GameAudioManager.PlayUiClick(); onChanged?.Invoke(); });
            return dd;
        }
    }
}
