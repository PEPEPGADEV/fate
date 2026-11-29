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
    /// picker) and the in-match F10 drawer with training controls and connection info.
    /// </summary>
    public sealed class MatchMenu
    {
        static readonly (string name, float speed)[] SpeedChoices =
        {
            ("speed-10", 0.1f),
            ("speed-25", 0.25f),
            ("speed-50", 0.5f),
            ("speed-100", 1f),
        };

        readonly GameNet net;
        readonly UnitViews views;
        readonly VisualElement lobby, lobbyPlayPanel, menu, hostOptions, previewOptions, tooltip;
        readonly VisualElement menuPanel, previewSpeed;
        readonly Button menuButton, lobbyModeHost, lobbyModeJoin, lobbyStart;
        readonly Button[] speedButtons = new Button[SpeedChoices.Length];
        readonly Label diagnostics, speedLabel, drawerKey, lobbySummary, lobbyStatus;
        readonly Toggle wtf, masterUpgraded, sealsEmpowered, noTimeLimit;
        readonly DropdownField testMaster;
        readonly TextField address;
        readonly VisualElement testHeroes, testHeroesSection;
        readonly List<Button> heroButtons = new List<Button>();
        readonly List<(string Loadout, Button Card)> lobbyHeroCards = new List<(string, Button)>();
        readonly List<(string Loadout, Button Card)> lobbyMasterCards = new List<(string, Button)>();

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
            || (LobbyShown && address != null && address.panel?.focusController.focusedElement is VisualElement f && address.Contains(f));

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

            InitStartScreen(root, playable, masters, openSettings);

            var enemyHero = HeroPicker(root, "enemy-hero", playable);
            testMaster = HeroPicker(root, "test-master", masters);
            if (testMaster != null)
            {
                testMaster.RegisterValueChangedCallback(_ =>
                {
                    if (testMaster.index >= 0 && testMaster.index < masters.Count)
                    {
                        GameAudioManager.PlayUiClick();
                        net.SetTestMaster(masters[testMaster.index]);
                    }
                });
            }
            masterUpgraded = root.Q<Toggle>("master-upgraded");
            if (masterUpgraded != null)
                masterUpgraded.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.SetTestMasterUpgraded(e.newValue); });
            sealsEmpowered = root.Q<Toggle>("seals-empowered");
            if (sealsEmpowered != null)
                sealsEmpowered.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.SetTestSealsEmpowered(e.newValue); });

            noTimeLimit = root.Q<Toggle>("no-time-limit");
            if (noTimeLimit != null)
                noTimeLimit.RegisterValueChangedCallback(e => { GameAudioManager.PlayUiClick(); net.TestNoTimeLimit = e.newValue; });
            var roundEndBtn = root.Q<Button>("round-end-btn");
            if (roundEndBtn != null) roundEndBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestEndRound(); };
            var roundRestartBtn = root.Q<Button>("round-restart-btn");
            if (roundRestartBtn != null) roundRestartBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestRestartRound(); };
            var winBlueBtn = root.Q<Button>("win-blue-btn");
            if (winBlueBtn != null) winBlueBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestAddRoundWin(0); };
            var winRedBtn = root.Q<Button>("win-red-btn");
            if (winRedBtn != null) winRedBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestAddRoundWin(1); };
            var giveGoldBtn = root.Q<Button>("give-gold-btn");
            if (giveGoldBtn != null) giveGoldBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestGiveGold(10000); };
            var giveShardBtn = root.Q<Button>("give-shard-btn");
            if (giveShardBtn != null) giveShardBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestGiveGrailShard(); };
            var giveRelicBtn = root.Q<Button>("give-relic-btn");
            if (giveRelicBtn != null) giveRelicBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestGiveRelic(); };
            var bmResolveBtn = root.Q<Button>("bm-resolve-btn");
            if (bmResolveBtn != null) bmResolveBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestResolveBlackMarket(); };
            var bmRestartBtn = root.Q<Button>("bm-restart-btn");
            if (bmRestartBtn != null) bmRestartBtn.clicked += () => { GameAudioManager.PlayUiClick(); net.TestRestartBlackMarket(); };
            var bmLotPicker = root.Q<DropdownField>("bm-lot-picker");
            if (bmLotPicker != null)
            {
                var lotChoices = new List<string>(ItemCatalog.BlackMarketExclusives.Length);
                for (int i = 0; i < ItemCatalog.BlackMarketExclusives.Length; i++)
                    lotChoices.Add(ItemVisual.TitleOf(ItemCatalog.BlackMarketExclusives[i]));
                bmLotPicker.choices = lotChoices;
                bmLotPicker.index = 0;
            }
            var bmGiveLotBtn = root.Q<Button>("bm-give-lot-btn");
            if (bmGiveLotBtn != null)
            {
                bmGiveLotBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    int idx = bmLotPicker != null ? Mathf.Clamp(bmLotPicker.index, 0, ItemCatalog.BlackMarketExclusives.Length - 1) : 0;
                    net.TestGiveBlackMarketLot(ItemCatalog.BlackMarketExclusives[idx]);
                };
            }

            root.Q<Button>("spawn-test-enemy").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                net.SpawnTestEnemy(playable[Mathf.Clamp(enemyHero.index, 0, playable.Count - 1)]);
            };

            var restore = root.Q<Button>("restore-heroes");
            if (restore != null) restore.clicked += () => { GameAudioManager.PlayUiClick(); net.RestoreTestHeroes(); };

            var drawerSettings = root.Q<Button>("open-settings");
            if (drawerSettings != null) drawerSettings.clicked += () => { GameAudioManager.PlayUiClick(); Show(false); openSettings?.Invoke(); };
            root.Q<Button>("disconnect").clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                net.Network.ClientManager.StopConnection();
                if (net.Network.ServerManager.Started) net.Network.ServerManager.StopConnection(true);
                net.PreviewSpeed = 1f;
                Show(false);
            };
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

        void InitStartScreen(VisualElement root, IReadOnlyList<string> playable, IReadOnlyList<string> masters, Action openSettings)
        {
            var sceneName = SceneManager.GetActiveScene().name;
            bool isFuyuki = string.Equals(sceneName, "Fuyuki", StringComparison.OrdinalIgnoreCase);
            activeMapLabel = isFuyuki ? "Фуюки" : string.IsNullOrEmpty(sceneName) ? "Арена" : sceneName;

            var mapTitle = root.Q<Label>("lobby-map-name");
            var mapDesc = root.Q<Label>("lobby-map-desc");
            var mapPreview = root.Q("lobby-map-preview");
            if (mapTitle != null) mapTitle.text = activeMapLabel;
            if (mapDesc != null)
                mapDesc.text = isFuyuki ? "арена, Unlimited Blade Works, Army of the King" : "плоская тренировочная арена";
            if (mapPreview != null)
            {
                var tex = Resources.Load<Texture2D>("Hud/minimap_arena");
                if (tex != null) mapPreview.style.backgroundImage = new StyleBackground(tex);
            }

            var navPlay = root.Q<Button>("lobby-nav-play");
            if (navPlay != null)
            {
                navPlay.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    if (lobbyPlayPanel != null) lobbyPlayPanel.style.display = DisplayStyle.Flex;
                };
            }

            var lobbySettings = root.Q<Button>("lobby-settings");
            if (lobbySettings != null)
                lobbySettings.clicked += () => { GameAudioManager.PlayUiClick(); openSettings?.Invoke(); };

            var lobbyQuit = root.Q<Button>("lobby-quit");
            if (lobbyQuit != null)
            {
                lobbyQuit.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                };
            }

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

            if (lobbyStart != null)
                lobbyStart.clicked += OnStartClicked;

            SetStartMode(true);
            ChooseLobbyHero(selectedLobbyHero);
            ChooseLobbyMaster(selectedLobbyMaster);
        }

        static Button CreatePickCard(string loadout, bool isMaster, Action onPick)
        {
            var vis = HeroVisual.For(loadout);
            var card = new Button
            {
                text = "",
                focusable = true,
            };
            card.AddToClassList("lobby-pick-card");
            if (isMaster) card.AddToClassList("master-pick");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("lobby-pick-art");
            if (vis.PortraitTexture != null)
                art.style.backgroundImage = new StyleBackground(vis.PortraitTexture);

            var nameLbl = new Label(vis.Name) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("lobby-pick-name");

            card.Add(art);
            card.Add(nameLbl);
            card.clicked += () =>
            {
                GameAudioManager.PlayUiClick();
                onPick?.Invoke();
            };
            return card;
        }

        void SetStartMode(bool isHost)
        {
            hostMode = isHost;
            lobbyModeHost?.EnableInClassList("active", isHost);
            lobbyModeJoin?.EnableInClassList("active", !isHost);
            address?.SetEnabled(!isHost);
            if (lobbyStart != null) lobbyStart.text = isHost ? "Начать" : "Подключиться";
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
            net.SelectedHero = selectedLobbyHero;
            net.SelectedMaster = selectedLobbyMaster;

            if (hostMode)
            {
                if (net.Network.ServerManager.StartConnection())
                    net.Network.ClientManager.StartConnection();
                else if (lobbyStatus != null)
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
                net.Network.ClientManager.StartConnection(target);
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

        public void Update()
        {
            var nm = net.Network;
            LobbyShown = !(nm.ServerManager.Started || nm.ClientManager.Started);
            lobby.style.display = LobbyShown ? DisplayStyle.Flex : DisplayStyle.None;
            if (menu != null) menu.style.display = LobbyShown ? DisplayStyle.None : DisplayStyle.Flex;
            if (LobbyShown || !IsOpen) return;

            hostOptions.style.display = nm.ServerManager.Started ? DisplayStyle.Flex : DisplayStyle.None;
            var previewDisplay = net.CanPreview ? DisplayStyle.Flex : DisplayStyle.None;
            previewOptions.style.display = previewDisplay;
            previewSpeed.style.display = previewDisplay;
            speedLabel.style.display = previewDisplay;
            wtf.SetValueWithoutNotify(net.Wtf);
            noTimeLimit?.SetValueWithoutNotify(net.TestNoTimeLimit);
            speedLabel.text = $"Время · {net.PreviewSpeed:0.##}x";
            for (int i = 0; i < SpeedChoices.Length; i++)
            {
                if (speedButtons[i] != null)
                    speedButtons[i].EnableInClassList("drawer-accent", Mathf.Approximately(net.PreviewSpeed, SpeedChoices[i].speed));
            }
            if (net.CanPreview) UpdateTestHeroes();
            diagnostics.text = net.Client == null ? "Соединение не установлено" :
                $"Очередь: {net.Client.PendingCount}  ·  Ресимуляция: {net.Client.LastResimMs:0.00} мс\n" +
                $"Задержка отображения: {(views != null ? views.RemoteDelayMs : 0):0} мс";
        }

        void UpdateTestHeroes()
        {
            if (net.Client == null) return;
            var world = net.Client.World;
            var ownHero = world.GetUnit(net.Client.OwnUnitId);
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
    }
}
