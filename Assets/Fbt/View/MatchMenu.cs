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
        readonly GameNet net;
        readonly UnitViews views;
        readonly PlayerInput playerInput;
        readonly Action<string> openTalentPreview;
        readonly Action toggleTalentTree;
        readonly Func<bool> isTalentTreeOpen;
        readonly VisualElement lobby, lobbyPlayPanel, menu, tooltip;
        readonly VisualElement menuPanel;
        readonly Button menuButton, lobbyModeHost, lobbyModeJoin, lobbyStart;
        Button lobbyNavPlay, lobbyNavCodex;
        CodexPanel codexPanel;
        bool codexOpen;
        bool wasShowingRoom;
        readonly Label drawerKey, lobbySummary, lobbyStatus;
        readonly TextField address;
        readonly List<(string Loadout, Button Card)> lobbyHeroCards = new List<(string, Button)>();
        readonly List<(string Loadout, Button Card)> lobbyMasterCards = new List<(string, Button)>();

        string selectedLobbyHero;
        string selectedLobbyMaster;
        string activeMapLabel = "Фуюки";
        bool hostMode = true;
        int shownLobbyDisplay = -1;
        int shownMenuDisplay = -1;

        public bool IsOpen { get; private set; }
        public bool LobbyShown { get; private set; } = true;

        internal VisualElement FocusedPanelElement =>
            IsOpen && menuPanel.panel?.focusController.focusedElement is VisualElement focused && menuPanel.Contains(focused)
                ? focused : null;

        internal bool EditingText =>
            (IsOpen && FocusedPanelElement is TextField)
            || (LobbyShown && IsLobbyTextFieldFocused());

        public MatchMenu(VisualElement root, GameNet net, UnitViews views, Action openSettings, PlayerInput playerInput = null, Action<string> openTalentPreview = null, Action toggleTalentTree = null, Func<bool> isTalentTreeOpen = null)
        {
            this.net = net;
            this.views = views;
            this.playerInput = playerInput;
            this.openTalentPreview = openTalentPreview;
            this.toggleTalentTree = toggleTalentTree;
            this.isTalentTreeOpen = isTalentTreeOpen;
            lobby = root.Q("lobby");
            lobbyPlayPanel = root.Q("lobby-play-panel");
            menu = root.Q("menu");
            menuPanel = root.Q("menu-panel");
            menuButton = root.Q<Button>("menu-button");
            drawerKey = root.Q<Label>(className: "drawer-key");
            menuButton.clicked += () => { GameAudioManager.PlayUiClick(); Show(!IsOpen); };
            tooltip = root.Q("ability-tooltip");
            address = root.Q<TextField>("address");
            lobbySummary = root.Q<Label>("lobby-summary");
            lobbyStatus = root.Q<Label>("lobby-status");
            lobbyModeHost = root.Q<Button>("lobby-mode-host");
            lobbyModeJoin = root.Q<Button>("lobby-mode-join");
            lobbyStart = root.Q<Button>("lobby-start");

            var playable = Loadouts.PlayableHeroes;
            var masters = Loadouts.PlayableMasters;
            selectedLobbyHero = playable.Count > 0 ? playable[0] : "";
            selectedLobbyMaster = masters.Count > 0 ? masters[0] : "";
            selectedDraftHero = selectedLobbyHero;
            selectedDraftMaster = selectedLobbyMaster;

            InitStartScreen(root, playable, masters, openSettings);
            InitLobbyAndDraftUi(playable, masters);
            InitDrawer(root, playable, masters, openSettings);

            RefreshKeyLabels();
            Show(false);
            if (menu != null)
            {
                menu.style.display = DisplayStyle.None;
                shownMenuDisplay = 0;
            }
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
                codexPanel = new CodexPanel(lobbyPlayPanel.parent, openTalentPreview);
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
            if (show) InvalidateDrawerCaches();
        }

        public void Update(bool hideToggle = false)
        {
            var nm = net.Network;
            bool connectedOrStarting = nm.ServerManager.Started || nm.ClientManager.Started || net.HasPendingSessionStart;
            LobbyShown = !connectedOrStarting || net.CurrentLobbyPhase != LobbyPhase.InMatch;

            int lobbyDisp = LobbyShown ? 1 : 0;
            if (lobbyDisp != shownLobbyDisplay)
            {
                shownLobbyDisplay = lobbyDisp;
                lobby.style.display = LobbyShown ? DisplayStyle.Flex : DisplayStyle.None;
            }

            int menuDisp = (LobbyShown || (hideToggle && !IsOpen)) ? 0 : 1;
            if (menu != null && menuDisp != shownMenuDisplay)
            {
                shownMenuDisplay = menuDisp;
                menu.style.display = menuDisp != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (LobbyShown)
            {
                if (IsOpen) Show(false);
                UpdateLobbyOverlay(connectedOrStarting);
                return;
            }

            wasShowingRoom = false;
            if (codexOpen) SetCodexOpen(false);
            if (!IsOpen) return;

            UpdateDrawer(nm.ServerManager.Started);
        }
    }
}
