using System;
using System.Collections.Generic;
using System.Text;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Open-stage 3D Diorama Start Screen (left architectural editorial blade + live 3D Servant &amp; Master
    /// preview on Fuyuki + Dual Servant &amp; Master Contract Showcase with rich tooltips + Lobby-first launch pod
    /// &amp; compact Sandbox preview strip), pre-match draft room, and the in-match F10 sandbox drawer.
    /// </summary>
    public sealed partial class MatchMenu
    {
        enum LobbySection : byte
        {
            Play = 0,
            Codex = 1,
            Patches = 2,
        }

        static readonly string[] ShowcaseLvlClasses = { "lvl-0", "lvl-1", "lvl-2", "lvl-3", "lvl-4", "lvl-5", "lvl-6" };

        readonly GameNet net;
        readonly UnitViews views;
        readonly PlayerInput playerInput;
        readonly Action<string> openTalentPreview;
        readonly Action toggleTalentTree;
        readonly Func<bool> isTalentTreeOpen;
        readonly Action<RoundEventId> openEventEncyclopedia;
        readonly Action<RoundEventId> previewEventBriefing;
        readonly Action openSettingsAction;
        readonly VisualElement hudRoot, lobby, lobbySidebar, lobbyPlayPanel, menu, tooltip, tooltipMeta, tooltipStructuredBody;
        readonly Label tooltipTitle, tooltipLvl, tooltipKey, tooltipType, tooltipCast, tooltipCd, tooltipBody;
        readonly VisualElement menuPanel;
        readonly Button menuButton, lobbyModeHost, lobbyModeJoin, lobbyStart;
        Button lobbyNavPlay, lobbyNavCodex, lobbyNavPatches, lobbySettingsBtn, lobbyQuitBtn, lobbyReplayIntroBtn;
        CodexPanel codexPanel;
        PatchNotesPanel patchNotesPanel;
        LobbySection activeSection = LobbySection.Play;
        bool wasShowingRoom;
        bool lobbyCleanupPending = true;
        readonly Label drawerKey, lobbySummary, lobbyStatus, addressLabel;
        readonly TextField address;
        readonly List<(string Loadout, Button Card)> lobbyHeroCards = new List<(string, Button)>();
        readonly List<(string Loadout, Button Card)> lobbyMasterCards = new List<(string, Button)>();
        Button archGrimoireBtn, archBladeBtn, archChaldeaBtn;
        VisualElement bladePalettesRow;
        readonly List<(HudVisualStyle Style, Button Pill)> bladePalettePills = new List<(HudVisualStyle, Button)>();
        HudVisualStyle lastBladeStyle = HudVisualStyle.NocturneCrimson;
        Label lobbyStyleTagline;

        Label showcaseHeroName, showcaseHeroRole, showcaseMasterLine, showcaseMasterSealsLbl;
        VisualElement showcaseSkillsRow, showcaseMasterSkillsRow;
        SealPipsView showcaseMasterPips;
        VisualElement hoveredShowcaseTile;
        float lastShowcaseTooltipLeft = float.NaN;
        float lastShowcaseTooltipTop = float.NaN;
        Rect showcaseAnchorBounds;
        Rect showcaseCardBounds;

        readonly LobbyStagePreview stagePreview = new LobbyStagePreview();
        bool stageDragging;
        float lastStageDragX;
        VisualElement stageDragCapturer;
        int capturedPointerId = -1;

        string selectedLobbyHero;
        string selectedLobbyMaster;
        bool isFuyukiScene;
        string activeMapLabel = "Фуюки";
        VisualElement lobbyMapCard, lobbyMapPreview, lobbyMapSeasonRow;
        Label lobbyMapTitle;
        Button lobbyMapClassicBtn, lobbyMapWinterBtn;
        FuyukiMapTheme shownLobbyMapTheme = (FuyukiMapTheme)255;
        bool hostMode = true;
        int shownLobbyDisplay = -1;
        int shownMenuDisplay = -1;
        int appliedBindingsSig = int.MinValue;
        string cachedMenuKeyLabel = "";
        bool lobbyBindingsDirty = true;

        public bool IsOpen { get; private set; }
        public bool LobbyShown { get; private set; } = true;
        internal bool InConnectedRoom => LobbyShown && wasShowingRoom;
        internal bool StageCameraActive => LobbyShown && activeSection == LobbySection.Play;

        internal VisualElement FocusedPanelElement =>
            IsOpen && menuPanel.panel?.focusController.focusedElement is VisualElement focused && menuPanel.Contains(focused)
                ? focused : null;

        internal bool EditingText =>
            (IsOpen && FocusedPanelElement is TextField)
            || (LobbyShown && IsLobbyTextFieldFocused());

        public MatchMenu(VisualElement root, GameNet net, UnitViews views, Action openSettings, PlayerInput playerInput = null, Action<string> openTalentPreview = null, Action toggleTalentTree = null, Func<bool> isTalentTreeOpen = null, Action<RoundEventId> openEventEncyclopedia = null, Action<RoundEventId> previewEventBriefing = null)
        {
            this.net = net;
            this.views = views;
            this.playerInput = playerInput;
            this.openTalentPreview = openTalentPreview;
            this.toggleTalentTree = toggleTalentTree;
            this.isTalentTreeOpen = isTalentTreeOpen;
            this.openEventEncyclopedia = openEventEncyclopedia;
            this.previewEventBriefing = previewEventBriefing;
            openSettingsAction = openSettings;
            hudRoot = root.Q("hud-root") ?? root;
            lobby = root.Q("lobby");
            lobbySidebar = root.Q("lobby-sidebar");
            lobbyPlayPanel = root.Q("lobby-play-panel");
            menu = root.Q("menu");
            menuPanel = root.Q("menu-panel");
            menuButton = root.Q<Button>("menu-button");
            drawerKey = root.Q<Label>(className: "drawer-key");
            menuButton.clicked += () => { GameAudioManager.PlayUiClick(); Show(!IsOpen); };

            tooltip = root.Q("ability-tooltip");
            tooltip?.RegisterCallback<GeometryChangedEvent>(_ => { if (hoveredShowcaseTile != null) PositionShowcaseTooltip(); });
            tooltipMeta = root.Q("tooltip-meta");
            tooltipTitle = root.Q<Label>("tooltip-title");
            tooltipLvl = root.Q<Label>("tooltip-lvl");
            tooltipKey = root.Q<Label>("tooltip-key");
            tooltipType = root.Q<Label>("tooltip-type");
            tooltipCast = root.Q<Label>("tooltip-cast");
            tooltipCd = root.Q<Label>("tooltip-cd");
            tooltipBody = root.Q<Label>("tooltip-body");
            tooltipStructuredBody = DescriptionBlocks.EnsureStructuredHost(tooltip);

            address = root.Q<TextField>("address");
            addressLabel = root.Q<Label>("lobby-address-label");
            lobbySummary = root.Q<Label>("lobby-summary");
            lobbyStatus = root.Q<Label>("lobby-status");
            lobbyModeHost = root.Q<Button>("lobby-mode-host");
            lobbyModeJoin = root.Q<Button>("lobby-mode-join");
            lobbyStart = root.Q<Button>("lobby-start");

            var playable = Loadouts.PlayableHeroes;
            var sandboxHeroes = Loadouts.SandboxHeroes;
            var masters = Loadouts.PlayableMasters;
            selectedLobbyHero = playable.Count > 0 ? playable[0] : "";
            selectedLobbyMaster = masters.Count > 0 ? masters[0] : "";
            selectedDraftHero = selectedLobbyHero;
            selectedDraftMaster = selectedLobbyMaster;

            InitStartScreen(root, sandboxHeroes, masters, openSettings);
            InitLobbyAndDraftUi(playable, masters);
            InitDrawer(root, sandboxHeroes, masters, openSettings);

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
            if (lobby != null)
                lobby.style.backgroundImage = new StyleBackground(HudSurfaceTextures.LobbyBackdropScrim);

            ChamferFrame.Attach(root.Q("lobby-showcase"), cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.05f);
            ChamferFrame.Attach(root.Q("lobby-launch-pod"), cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.05f);

            var brandWrap = root.Q("lobby-brand-wrap");
            brandWrap?.Add(new OrnamentDivider());

            var sceneName = SceneManager.GetActiveScene().name;
            isFuyukiScene = string.Equals(sceneName, "Fuyuki", StringComparison.OrdinalIgnoreCase);
            activeMapLabel = isFuyukiScene ? "Фуюки" : string.IsNullOrEmpty(sceneName) ? "Арена" : sceneName;

            lobbyMapCard = root.Q("lobby-map-card");
            lobbyMapTitle = root.Q<Label>("lobby-map-name");
            var mapDesc = root.Q<Label>("lobby-map-desc");
            lobbyMapPreview = root.Q("lobby-map-preview");
            lobbyMapSeasonRow = root.Q("lobby-map-season-row");
            lobbyMapClassicBtn = root.Q<Button>("lobby-map-classic");
            lobbyMapWinterBtn = root.Q<Button>("lobby-map-winter");
            if (lobbyMapTitle != null) lobbyMapTitle.text = activeMapLabel;
            if (mapDesc != null) mapDesc.text = isFuyukiScene ? "Арена · UBW · AOTK" : "Тренировка";
            if (lobbyMapSeasonRow != null)
                lobbyMapSeasonRow.style.display = isFuyukiScene ? DisplayStyle.Flex : DisplayStyle.None;
            if (lobbyMapClassicBtn != null)
                lobbyMapClassicBtn.clicked += () => { GameAudioManager.PlayUiClick(); SetLobbyMapTheme(FuyukiMapTheme.Classic); };
            if (lobbyMapWinterBtn != null)
                lobbyMapWinterBtn.clicked += () => { GameAudioManager.PlayUiClick(); SetLobbyMapTheme(FuyukiMapTheme.Winter); };
            if (isFuyukiScene && lobbyMapCard != null)
            {
                lobbyMapCard.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    if (e.target is Button) return;
                    GameAudioManager.PlayUiClick();
                    var cur = net != null ? net.ActiveMapTheme : FuyukiMapTheme.Classic;
                    SetLobbyMapTheme(cur == FuyukiMapTheme.Winter ? FuyukiMapTheme.Classic : FuyukiMapTheme.Winter);
                });
            }
            SyncLobbyMapThemeUi(force: true);

            showcaseHeroName = root.Q<Label>("showcase-hero-name");
            showcaseHeroRole = root.Q<Label>("showcase-hero-role");
            showcaseMasterLine = root.Q<Label>("showcase-master-line");
            showcaseMasterSealsLbl = root.Q<Label>("showcase-master-seals-lbl");
            showcaseSkillsRow = root.Q("showcase-skills-row");
            showcaseMasterSkillsRow = root.Q("showcase-master-skills-row");

            var pipsHost = root.Q("showcase-master-pips");
            if (pipsHost != null)
            {
                showcaseMasterPips = new SealPipsView();
                showcaseMasterPips.StretchToParentSize();
                pipsHost.Add(showcaseMasterPips);
            }

            BindClick(root, "showcase-open-codex", () => OpenCodexForHero(selectedLobbyHero));
            BindClick(root, "showcase-open-master-codex", () => OpenCodexForMaster(selectedLobbyMaster));

            BindStageDragHit(root.Q("lobby-stage-hit"));

            lobbyNavPlay = root.Q<Button>("lobby-nav-play");
            lobbyNavCodex = root.Q<Button>("lobby-nav-codex");
            lobbyNavPatches = root.Q<Button>("lobby-nav-patches");
            lobbySettingsBtn = root.Q<Button>("lobby-settings");
            lobbyQuitBtn = root.Q<Button>("lobby-quit");
            lobbyReplayIntroBtn = root.Q<Button>("lobby-replay-intro");
            if (lobbyReplayIntroBtn != null)
            {
                lobbyReplayIntroBtn.style.display = StartupIntroVideo.HasVideoAvailable ? DisplayStyle.Flex : DisplayStyle.None;
                lobbyReplayIntroBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    HideShowcaseTooltip();
                    ReleaseStageDragCapture();
                    lobbyReplayIntroBtn.Blur();
                    StartupIntroVideo.Replay();
                };
            }

            InitLobbyStyleSwitcher(root);

            if (lobbyPlayPanel?.parent != null)
            {
                codexPanel = new CodexPanel(lobbyPlayPanel.parent, openTalentPreview);
                patchNotesPanel = new PatchNotesPanel(lobbyPlayPanel.parent);
            }
            if (lobbyNavPlay != null) lobbyNavPlay.clicked += () => { GameAudioManager.PlayUiClick(); SetLobbySection(LobbySection.Play); };
            if (lobbyNavCodex != null) lobbyNavCodex.clicked += () => { GameAudioManager.PlayUiClick(); SetLobbySection(LobbySection.Codex); };
            if (lobbyNavPatches != null) lobbyNavPatches.clicked += () => { GameAudioManager.PlayUiClick(); SetLobbySection(LobbySection.Patches); };
            BindClick(root, "lobby-settings", () => { HideShowcaseTooltip(); openSettings?.Invoke(); });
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
                    if (Loadouts.IsSandboxOnly(loadout))
                    {
                        var badge = new Label("ПОЛИГОН") { pickingMode = PickingMode.Ignore };
                        badge.AddToClassList("draft-card-badge");
                        card.Add(badge);
                        card.tooltip = $"{HeroVisual.For(loadout).Name} (только полигон)";
                    }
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
            SetLobbySection(LobbySection.Play);
            ChooseLobbyHero(selectedLobbyHero);
            ChooseLobbyMaster(selectedLobbyMaster);
        }

        void OpenCodexForHero(string loadout)
        {
            SetLobbySection(LobbySection.Codex);
            if (codexPanel != null)
            {
                codexPanel.SelectTab(CodexTab.Heroes);
                if (!string.IsNullOrEmpty(loadout) && !Loadouts.IsSandboxOnly(loadout)) codexPanel.SelectHero(loadout);
            }
        }

        void OpenCodexForMaster(string loadout)
        {
            SetLobbySection(LobbySection.Codex);
            if (codexPanel != null)
            {
                codexPanel.SelectTab(CodexTab.Masters);
                if (!string.IsNullOrEmpty(loadout)) codexPanel.SelectMaster(loadout);
            }
        }

        void SetLobbySection(LobbySection section)
        {
            HideShowcaseTooltip();
            if (section != LobbySection.Play) ReleaseStageDragCapture();
            activeSection = section;
            if (section == LobbySection.Codex && codexPanel != null)
            {
                if (!string.IsNullOrEmpty(selectedLobbyHero) && !Loadouts.IsSandboxOnly(selectedLobbyHero)) codexPanel.SelectHero(selectedLobbyHero);
                if (!string.IsNullOrEmpty(selectedLobbyMaster)) codexPanel.SelectMaster(selectedLobbyMaster);
            }
            lobbyNavPlay?.EnableInClassList("nav-active", section == LobbySection.Play);
            lobbyNavCodex?.EnableInClassList("nav-active", section == LobbySection.Codex);
            lobbyNavPatches?.EnableInClassList("nav-active", section == LobbySection.Patches);
        }

        void InitLobbyStyleSwitcher(VisualElement root)
        {
            lobbyStyleTagline = root.Q<Label>("lobby-style-tagline");
            var pillsHost = root.Q("lobby-style-pills");
            bladePalettesRow = root.Q("lobby-blade-palettes");
            if (pillsHost == null) return;
            pillsHost.Clear();
            bladePalettePills.Clear();

            if (HudStyleEngine.IsBlade(GameSettings.Current.UiStyle))
                lastBladeStyle = GameSettings.Current.UiStyle;

            archGrimoireBtn = CreateArchPill("ГРААЛЬ", "Святой Грааль — Готический реликварий", () => ApplyStyleChoice(HudVisualStyle.Grimoire));
            archBladeBtn = CreateArchPill("КЛИНОК", "Клинок Фуюки — Скошенный аниме-файтинг (3 палитры)", () => ApplyStyleChoice(lastBladeStyle));
            archChaldeaBtn = CreateArchPill("АТЛАС", "Атлас Халдеи — Безрамочное стекло и телеметрия", () => ApplyStyleChoice(HudVisualStyle.Chaldea), isLast: true);

            pillsHost.Add(archGrimoireBtn);
            pillsHost.Add(archBladeBtn);
            pillsHost.Add(archChaldeaBtn);

            if (bladePalettesRow != null)
            {
                bladePalettesRow.Clear();
                AddBladePalettePill(HudVisualStyle.Nocturne, "ЛЁД", "blade-pill-ice", "Холодный циан и киноварь");
                AddBladePalettePill(HudVisualStyle.NocturneCrimson, "ЗАТМЕНИЕ", "blade-pill-crimson", "Вулканический обсидиан, алый и золото");
                AddBladePalettePill(HudVisualStyle.NocturneSakura, "САКУРА", "blade-pill-sakura", "Ночной аметист и лепесток сакуры", isLast: true);
            }
            SyncLobbyStylePills();
        }

        static Button CreateArchPill(string text, string tip, Action onClick, bool isLast = false)
        {
            var pill = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = text, tooltip = tip };
            pill.AddToClassList("lobby-style-pill");
            if (isLast) pill.AddToClassList("lobby-style-pill-last");
            return pill;
        }

        void AddBladePalettePill(HudVisualStyle style, string label, string variantClass, string tip, bool isLast = false)
        {
            var pill = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                lastBladeStyle = style;
                ApplyStyleChoice(style);
            })
            {
                text = label,
                tooltip = tip,
            };
            pill.AddToClassList("lobby-blade-pill");
            pill.AddToClassList(variantClass);
            if (isLast) pill.AddToClassList("lobby-style-pill-last");
            bladePalettesRow.Add(pill);
            bladePalettePills.Add((style, pill));
        }

        static void ApplyStyleChoice(HudVisualStyle st)
        {
            GameSettings.Current.UiStyle = st;
            GameSettings.Current.Save();
        }

        void SyncLobbyStylePills()
        {
            var cur = GameSettings.Current.UiStyle;
            bool isBlade = HudStyleEngine.IsBlade(cur);
            if (isBlade) lastBladeStyle = cur;

            archGrimoireBtn?.EnableInClassList("active", cur == HudVisualStyle.Grimoire);
            archBladeBtn?.EnableInClassList("active", isBlade);
            archChaldeaBtn?.EnableInClassList("active", cur == HudVisualStyle.Chaldea);

            if (bladePalettesRow != null)
            {
                bladePalettesRow.style.display = isBlade ? DisplayStyle.Flex : DisplayStyle.None;
                for (int i = 0; i < bladePalettePills.Count; i++)
                    bladePalettePills[i].Pill.EnableInClassList("active", bladePalettePills[i].Style == cur);
            }

            if (lobbyStyleTagline != null)
                lobbyStyleTagline.text = HudStyleEngine.SpecFor(cur).Tagline;

            if (lobbyNavPlay != null) lobbyNavPlay.text = HudStyleEngine.FormatNavBlade(cur, 1, "Играть");
            if (lobbyNavCodex != null) lobbyNavCodex.text = HudStyleEngine.FormatNavBlade(cur, 2, "Справочник");
            if (lobbyNavPatches != null) lobbyNavPatches.text = HudStyleEngine.FormatNavBlade(cur, 3, "Патчи");
            if (lobbySettingsBtn != null) lobbySettingsBtn.text = HudStyleEngine.FormatNavBlade(cur, 4, "Настройки");
            if (lobbyQuitBtn != null) lobbyQuitBtn.text = HudStyleEngine.FormatNavBlade(cur, 5, "Выход");
        }

        static Button CreatePickCard(string loadout, bool isMaster, Action onPick)
        {
            var vis = HeroVisual.For(loadout);
            var card = new Button { text = "", focusable = true };
            card.AddToClassList("lobby-pick-card");
            if (isMaster) card.AddToClassList("master-pick");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("lobby-pick-art");
            if (vis.PortraitTexture != null)
            {
                art.style.backgroundImage = new StyleBackground(vis.PortraitTexture);
            }
            else
            {
                art.Add(new ArcaneCrestElement(alphaScale: 0.78f));
                art.Add(HudStyleEngine.CreateIcon(isMaster ? "icon_seal" : "icon_swords", "empty-art-emblem"));
            }

            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("lobby-pick-scrim");
            scrim.style.backgroundImage = new StyleBackground(HudSurfaceTextures.PortraitScrim);

            var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("lobby-pick-topbar");

            var nameLbl = new Label((vis.ShortName ?? vis.Name).ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("lobby-pick-name");

            card.Add(art);
            card.Add(scrim);
            card.Add(topBar);
            card.Add(nameLbl);
            card.tooltip = vis.Name;
            card.clicked += () => { GameAudioManager.PlayUiClick(); onPick?.Invoke(); };
            return card;
        }

        void SetLobbyMapTheme(FuyukiMapTheme theme)
        {
            if (net != null) net.RequestSetMapTheme(theme);
            SyncLobbyMapThemeUi(force: true);
        }

        void SyncLobbyMapThemeUi(bool force = false)
        {
            var theme = net != null ? net.ActiveMapTheme : FuyukiMapTheme.Classic;
            if (!force && theme == shownLobbyMapTheme) return;
            shownLobbyMapTheme = theme;
            bool isWinter = isFuyukiScene && theme == FuyukiMapTheme.Winter;
            if (isFuyukiScene)
                activeMapLabel = isWinter ? "Фуюки · Зима" : "Фуюки";
            if (lobbyMapTitle != null) lobbyMapTitle.text = activeMapLabel;
            lobbyMapCard?.EnableInClassList("winter-active", isWinter);
            lobbyMapClassicBtn?.EnableInClassList("active", !isWinter);
            lobbyMapWinterBtn?.EnableInClassList("active", isWinter);
            if (lobbyMapPreview != null)
            {
                Texture2D tex = isWinter
                    ? (HudAssets.LoadTexture("Hud/minimap_arena_winter") ?? HudAssets.LoadTexture("Hud/minimap_arena"))
                    : HudAssets.LoadTexture("Hud/minimap_arena");
                if (tex != null)
                    lobbyMapPreview.style.backgroundImage = new StyleBackground(tex);
            }
            preMatchDirty = true;
        }

        void SetStartMode(bool isHost)
        {
            hostMode = isHost;
            lobbyModeHost?.EnableInClassList("active", isHost);
            lobbyModeJoin?.EnableInClassList("active", !isHost);
            address?.SetEnabled(!isHost);
            if (address != null) address.style.display = isHost ? DisplayStyle.None : DisplayStyle.Flex;
            if (addressLabel != null) addressLabel.style.display = isHost ? DisplayStyle.None : DisplayStyle.Flex;
            if (lobbyCreateRoomBtn != null) lobbyCreateRoomBtn.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < lobbyHeroCards.Count; i++)
            {
                if (Loadouts.IsSandboxOnly(lobbyHeroCards[i].Loadout))
                    lobbyHeroCards[i].Card.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!isHost && Loadouts.IsSandboxOnly(selectedLobbyHero) && Loadouts.PlayableHeroes.Count > 0)
                ChooseLobbyHero(Loadouts.PlayableHeroes[0]);
            if (lobbyStart != null)
            {
                lobbyStart.text = isHost ? "ПОЛИГОН" : "ПОДКЛЮЧИТЬСЯ";
                lobbyStart.tooltip = isHost
                    ? "Одиночный тренировочный полигон с манекеном и песочницей (F10)"
                    : "Подключиться к лобби или матчу хоста по IP";
                lobbyStart.EnableInClassList("lobby-sandbox-btn", isHost);
                lobbyStart.EnableInClassList("lobby-start-btn", !isHost);
            }
            RefreshLobbySummary();
        }

        void ChooseLobbyHero(string loadout)
        {
            selectedLobbyHero = loadout;
            if (net != null) net.SelectedHero = loadout;
            for (int i = 0; i < lobbyHeroCards.Count; i++)
                lobbyHeroCards[i].Card.EnableInClassList("active", lobbyHeroCards[i].Loadout == loadout);
            RefreshHeroShowcase();
            RefreshLobbySummary();
        }

        void ChooseLobbyMaster(string loadout)
        {
            selectedLobbyMaster = loadout;
            if (net != null) net.SelectedMaster = loadout;
            for (int i = 0; i < lobbyMasterCards.Count; i++)
                lobbyMasterCards[i].Card.EnableInClassList("active", lobbyMasterCards[i].Loadout == loadout);
            RefreshHeroShowcase();
            RefreshLobbySummary();
        }

        void RefreshHeroShowcase()
        {
            HideShowcaseTooltip();
            if (!string.IsNullOrEmpty(selectedLobbyHero))
            {
                var hVis = HeroVisual.For(selectedLobbyHero);
                if (showcaseHeroName != null)
                    showcaseHeroName.text = (hVis.Name ?? selectedLobbyHero).ToUpperInvariant();
                if (showcaseHeroRole != null)
                    showcaseHeroRole.text = !string.IsNullOrEmpty(hVis.RoleSubtitle) ? hVis.RoleSubtitle : "Боевой Слуга Войны Святого Грааля";

                if (showcaseSkillsRow != null)
                {
                    showcaseSkillsRow.Clear();
                    var hKit = CodexCatalog.BuildHeroKit(selectedLobbyHero, withRelic: false);
                    if (hKit != null)
                    {
                        AppendShowcaseNodes(showcaseSkillsRow, hKit.PrimaryAbilities);
                        AppendShowcaseNodes(showcaseSkillsRow, hKit.SecondaryAbilities);
                    }
                }
            }

            if (!string.IsNullOrEmpty(selectedLobbyMaster))
            {
                var mVis = HeroVisual.For(selectedLobbyMaster);
                int seals = MasterCore.DefaultMaxMana(selectedLobbyMaster);
                if (showcaseMasterLine != null)
                    showcaseMasterLine.text = $"МАСТЕР · {(mVis.Name ?? selectedLobbyMaster).ToUpperInvariant()}";
                if (showcaseMasterSealsLbl != null)
                    showcaseMasterSealsLbl.text = $"{seals} печ.";
                showcaseMasterPips?.SetSeals(seals, seals);

                if (showcaseMasterSkillsRow != null)
                {
                    showcaseMasterSkillsRow.Clear();
                    var mKit = CodexCatalog.BuildMasterKit(selectedLobbyMaster, withUpgrade: false, withEmpowered: false);
                    if (mKit != null)
                    {
                        AppendShowcaseNodes(showcaseMasterSkillsRow, mKit.PrimaryAbilities);
                        if (mKit.SpecialMasterItem != ItemId.None)
                            AppendShowcaseItemTile(showcaseMasterSkillsRow, mKit.SpecialMasterItem, mKit.SpecialMasterItemDescription);
                        AppendShowcaseNodes(showcaseMasterSkillsRow, mKit.SecondaryAbilities);
                    }
                }
            }
        }

        void AppendShowcaseNodes(VisualElement row, IReadOnlyList<CodexAbilityNode> nodes)
        {
            if (nodes == null || row == null) return;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                var tile = new VisualElement();
                tile.AddToClassList("showcase-skill-tile");
                if (n.IsCombo) tile.AddToClassList("is-combo");
                if (n.IsPassive) tile.AddToClassList("is-passive");
                if (n.Visual?.IconTexture is Texture2D tex)
                    tile.style.backgroundImage = new StyleBackground(tex);
                else
                    tile.Add(HudStyleEngine.CreateIcon(n.IsCombo ? "icon_crown" : "icon_swords", "empty-topbar-emblem"));

                HudChrome.AttachSocketOverlay(tile);
                string keyStr = n.IsCombo
                    ? GameSettings.Current.GetSlotBind(7).FormatShort()
                    : !string.IsNullOrEmpty(n.KeyOverride)
                        ? n.KeyOverride
                        : n.SlotIndex >= 0 ? GameSettings.Current.GetSlotBind(n.SlotIndex).FormatShort() : "";
                if (!string.IsNullOrEmpty(keyStr) && !n.IsPassive)
                {
                    var cap = new Label(keyStr) { pickingMode = PickingMode.Ignore };
                    cap.AddToClassList("showcase-skill-key");
                    tile.Add(cap);
                }

                string keyBadge = n.IsPassive ? "ПАССИВ" : !string.IsNullOrEmpty(keyStr) ? keyStr : "НАВЫК";
                tile.RegisterCallback<PointerEnterEvent>(_ => ShowShowcaseNodeTooltip(tile, n, keyBadge));
                tile.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredShowcaseTile == tile) HideShowcaseTooltip(); });
                row.Add(tile);
            }
        }

        void AppendShowcaseItemTile(VisualElement row, ItemId id, string description)
        {
            var tile = new VisualElement();
            tile.AddToClassList("showcase-skill-tile");
            tile.AddToClassList("is-combo");
            if (ItemVisual.IconOf(id) is Texture2D tex)
                tile.style.backgroundImage = new StyleBackground(tex);
            HudChrome.AttachSocketOverlay(tile);
            var cap = new Label("ДАР") { pickingMode = PickingMode.Ignore };
            cap.AddToClassList("showcase-skill-key");
            tile.Add(cap);

            string title = ItemVisual.TitleOf(id);
            tile.RegisterCallback<PointerEnterEvent>(_ =>
                ShowShowcaseCustomTooltip(tile, title, "ДАР МАСТЕРА", 0, "Особый предмет", "", "", description ?? ""));
            tile.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredShowcaseTile == tile) HideShowcaseTooltip(); });
            row.Add(tile);
        }

        void ShowShowcaseNodeTooltip(VisualElement anchor, CodexAbilityNode n, string keyBadge)
        {
            string dmgPill = n.IsPassive ? "Пассивная"
                : n.DamageKind == DamageKind.Pure ? "Чистый урон"
                : n.DamageKind == DamageKind.Magical ? "Магический урон"
                : n.DamageKind == DamageKind.Adaptive ? "Маг. → Чистый"
                : "Тактическая";

            string castMeta = n.SealCost > 0
                ? (n.CastTime > 0f ? $"Печати: {n.SealCost} · Каст: {n.CastTime:0.##} с" : $"Печати: {n.SealCost}")
                : n.CastTime > 0f
                    ? (n.CastCountsUp ? $"Заряд: до {n.CastTime:0.##} с" : $"Каст: {n.CastTime:0.##} с")
                    : "";

            string cdText = n.RequiresRelic ? "Нужна реликвия"
                : n.IsOncePerRound ? "Раз за раунд"
                : n.Cooldown > 0f ? $"КД: {n.Cooldown:0.#} с" : "";

            string bodyText;
            if (DescriptionBlocks.IsStructured(n.Description))
            {
                bodyText = n.Description;
            }
            else
            {
                var sb = new StringBuilder(n.Description ?? "");
                for (int c = 0; c < n.Children.Count; c++)
                {
                    var ch = n.Children[c];
                    if (DescriptionBlocks.IsStructured(ch.Description)) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append("↳ ").Append(ch.Title).Append(": ").Append(ch.Description);
                }
                bodyText = sb.ToString();
            }

            ShowShowcaseCustomTooltip(anchor, n.Title ?? "Умение", keyBadge, n.CombatLevel, dmgPill, castMeta, cdText, bodyText, n.DamageKind, n.HasCombatLevel);
        }

        void ShowShowcaseCustomTooltip(
            VisualElement anchor,
            string title,
            string keyBadge,
            int level,
            string typeLabel,
            string castMeta,
            string cdMeta,
            string body,
            DamageKind dmg = DamageKind.None,
            bool showZeroLevel = false)
        {
            if (tooltip == null || hudRoot == null) return;
            hoveredShowcaseTile = anchor;
            lastShowcaseTooltipLeft = float.NaN;
            lastShowcaseTooltipTop = float.NaN;
            showcaseAnchorBounds = GetUnscaledShowcaseBound(anchor);
            var card = anchor;
            for (var p = anchor?.parent; p != null && p != hudRoot; p = p.parent)
                if (p.ClassListContains("lobby-showcase") || p.ClassListContains("draft-dossier-card")) { card = p; break; }
            showcaseCardBounds = card != null && card.worldBound.width > 0f ? card.worldBound : showcaseAnchorBounds;
            if (tooltipTitle != null) tooltipTitle.text = title;
            if (tooltipKey != null) tooltipKey.text = keyBadge;

            if (tooltipLvl != null)
            {
                for (int i = 0; i < ShowcaseLvlClasses.Length; i++)
                    tooltipLvl.EnableInClassList(ShowcaseLvlClasses[i], false);
                if (level > 0 || (level == 0 && showZeroLevel))
                {
                    int idx = Mathf.Clamp(level, 0, 6);
                    tooltipLvl.EnableInClassList(ShowcaseLvlClasses[idx], true);
                    tooltipLvl.text = level >= 6 ? "LVL ∞" : $"LVL {level}";
                    tooltipLvl.style.display = DisplayStyle.Flex;
                }
                else
                {
                    tooltipLvl.style.display = DisplayStyle.None;
                }
            }

            if (tooltipType != null)
            {
                tooltipType.text = typeLabel;
                tooltipType.EnableInClassList("dmg-magical", dmg == DamageKind.Magical);
                tooltipType.EnableInClassList("dmg-pure", dmg == DamageKind.Pure);
                tooltipType.EnableInClassList("dmg-adaptive", dmg == DamageKind.Adaptive);
            }
            if (tooltipCast != null)
            {
                tooltipCast.text = castMeta;
                tooltipCast.style.display = !string.IsNullOrEmpty(castMeta) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (tooltipCd != null)
            {
                tooltipCd.text = cdMeta;
                tooltipCd.style.display = !string.IsNullOrEmpty(cdMeta) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (tooltipMeta != null) tooltipMeta.style.display = DisplayStyle.Flex;
            DescriptionBlocks.PopulateHost(tooltipStructuredBody, tooltipBody, body, compact: false);

            tooltip.style.display = DisplayStyle.Flex;
            PositionShowcaseTooltip();
        }

        static Rect GetUnscaledShowcaseBound(VisualElement el)
        {
            if (el == null) return default;
            if (el.parent != null && el.layout.width > 0f)
                return el.parent.LocalToWorld(el.layout);
            return el.worldBound;
        }

        void PositionShowcaseTooltip()
        {
            if (hoveredShowcaseTile == null || tooltip == null || hudRoot == null) return;
            var rb = hudRoot.worldBound;
            var ab = showcaseAnchorBounds.width > 0f ? showcaseAnchorBounds : GetUnscaledShowcaseBound(hoveredShowcaseTile);
            if (rb.width <= 0f || ab.width <= 0f) return;

            var cb = showcaseCardBounds.width > 0f ? showcaseCardBounds : ab;

            float w = tooltip.resolvedStyle.width > 10f ? tooltip.resolvedStyle.width : 388f;
            float h = tooltip.resolvedStyle.height > 10f ? tooltip.resolvedStyle.height : 220f;
            float leftOfCard = (cb.xMin - rb.xMin) - w - 14f;
            float left = Mathf.Round(leftOfCard >= 14f
                ? leftOfCard
                : Mathf.Clamp(ab.center.x - rb.xMin - w * 0.5f, 14f, Mathf.Max(14f, rb.width - w - 14f)));
            float top = Mathf.Round(Mathf.Clamp(ab.yMin - rb.yMin - 6f, 14f, Mathf.Max(14f, rb.height - h - 14f)));

            bool writeLeft = float.IsNaN(lastShowcaseTooltipLeft) || Mathf.Abs(left - lastShowcaseTooltipLeft) > 2f;
            bool writeTop = float.IsNaN(lastShowcaseTooltipTop) || Mathf.Abs(top - lastShowcaseTooltipTop) > 2f;
            if (!writeLeft && !writeTop) return;

            if (tooltip.style.bottom.keyword != StyleKeyword.Auto)
                tooltip.style.bottom = StyleKeyword.Auto;
            if (writeLeft)
            {
                lastShowcaseTooltipLeft = left;
                tooltip.style.left = left;
            }
            if (writeTop)
            {
                lastShowcaseTooltipTop = top;
                tooltip.style.top = top;
            }
        }

        internal void HideShowcaseTooltip()
        {
            if (hoveredShowcaseTile == null) return;
            hoveredShowcaseTile = null;
            lastShowcaseTooltipLeft = float.NaN;
            lastShowcaseTooltipTop = float.NaN;
            showcaseAnchorBounds = default;
            showcaseCardBounds = default;
            if (tooltip != null) tooltip.style.display = DisplayStyle.None;
        }

        void RefreshLobbySummary()
        {
            if (lobbySummary == null) return;
            string heroName = !string.IsNullOrEmpty(selectedLobbyHero) ? HeroVisual.For(selectedLobbyHero).ShortName : "—";
            string masterName = !string.IsNullOrEmpty(selectedLobbyMaster) ? HeroVisual.For(selectedLobbyMaster).ShortName : "—";
            if (hostMode)
            {
                lobbySummary.text = Loadouts.IsSandboxOnly(selectedLobbyHero)
                    ? $"Предвыбор: {heroName} + {masterName}  ·  Доступен только в полигоне"
                    : $"Предвыбор: {heroName} + {masterName}  ·  Лобби с драфтом или полигон";
            }
            else
            {
                string where = address != null ? address.value.Trim() : "localhost";
                lobbySummary.text = $"Предвыбор: {heroName} + {masterName}  ·  Подключение: {where}";
            }
        }

        void OnStartClicked()
        {
            GameAudioManager.PlayUiClick();
            HideShowcaseTooltip();
            if (lobbyStatus != null) lobbyStatus.text = "";
            if (net == null) return;

            if (hostMode)
            {
                PrepareLobbySelectionFromMainMenu(allowSandbox: true);
                if (!net.StartQuickPlay() && lobbyStatus != null)
                    lobbyStatus.text = "Не удалось запустить полигон.";
            }
            else
            {
                string target = address != null ? address.value.Trim() : "localhost";
                if (string.IsNullOrEmpty(target))
                {
                    if (lobbyStatus != null) lobbyStatus.text = "Укажите адрес хоста.";
                    return;
                }
                PrepareLobbySelectionFromMainMenu();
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

        static int ComputeBindingsAndStyleSignature()
        {
            var settings = GameSettings.Current;
            unchecked
            {
                int h = (int)settings.UiStyle * 397;
                h = (h * 31) ^ settings.GetActionBind(ActionBinding.MatchMenu).GetHashCode();
                for (int i = 0; i < GameSettings.SlotCount; i++)
                    h = (h * 31) ^ settings.GetSlotBind(i).GetHashCode();
                return h;
            }
        }

        void ApplyLobbyBindingsAndShowcase()
        {
            lobbyBindingsDirty = false;
            SyncLobbyStylePills();
            RefreshHeroShowcase();
            codexPanel?.RefreshKeyLabels();
            draftInspector?.Refresh();
        }

        public void RefreshKeyLabels()
        {
            int sig = ComputeBindingsAndStyleSignature();
            bool changed = sig != appliedBindingsSig;
            appliedBindingsSig = sig;
            cachedMenuKeyLabel = GameSettings.Current.GetActionBind(ActionBinding.MatchMenu).FormatDisplay();
            if (drawerKey != null) drawerKey.text = cachedMenuKeyLabel;
            menuButton.tooltip = IsOpen ? $"Свернуть меню ({cachedMenuKeyLabel})" : $"Открыть меню ({cachedMenuKeyLabel})";
            if (!changed && !lobbyBindingsDirty) return;
            if (LobbyShown) ApplyLobbyBindingsAndShowcase();
            else lobbyBindingsDirty = true;
        }

        public void Show(bool show)
        {
            bool closing = IsOpen && !show;
            if (closing && FocusedPanelElement != null) menuButton.Focus();
            IsOpen = show;
            menu.EnableInClassList("expanded", show);
            menuButton.text = show ? "‹" : "›";
            if (ComputeBindingsAndStyleSignature() != appliedBindingsSig)
                RefreshKeyLabels();
            else
                menuButton.tooltip = show ? $"Свернуть меню ({cachedMenuKeyLabel})" : $"Открыть меню ({cachedMenuKeyLabel})";
            if (LobbyShown) HideShowcaseTooltip();
            else if (tooltip != null) tooltip.style.display = DisplayStyle.None;
            if (show) InvalidateDrawerCaches();
            else voidMapPanel?.Hide();
        }

        internal void DisposeStage(Camera cam)
        {
            ReleaseStageDragCapture();
            stagePreview.Dispose(cam);
        }

        public void Update(bool hideToggle = false)
        {
            bool connectedOrStarting = net != null && net.IsSessionActive;
            LobbyShown = !connectedOrStarting || net.CurrentLobbyPhase != LobbyPhase.InMatch;

            int lobbyDisp = LobbyShown ? 1 : 0;
            if (lobbyDisp != shownLobbyDisplay)
            {
                shownLobbyDisplay = lobbyDisp;
                if (!LobbyShown) ReleaseStageDragCapture();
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
                lobbyCleanupPending = true;
                if (IsOpen) Show(false);
                SyncLobbyMapThemeUi();
                if (lobbyBindingsDirty)
                    ApplyLobbyBindingsAndShowcase();
                else if (showcaseSkillsRow != null && showcaseSkillsRow.childCount == 0 && !string.IsNullOrEmpty(selectedLobbyHero))
                    RefreshHeroShowcase();
                UpdateLobbyOverlay(connectedOrStarting);
                return;
            }

            if (lobbyCleanupPending)
            {
                lobbyCleanupPending = false;
                HideShowcaseTooltip();
                if (wasShowingRoom) ResetRoomSessionState();
                wasShowingRoom = false;
                HudChrome.SetClass(lobby, "room-fullscreen", false);
                HudChrome.SetDisplay(lobbySidebar, DisplayStyle.Flex);
                if (activeSection != LobbySection.Play) SetLobbySection(LobbySection.Play);
                if (codexPanel != null && codexPanel.IsShown) codexPanel.Show(false);
                if (patchNotesPanel != null && patchNotesPanel.IsShown) patchNotesPanel.Show(false);
            }
            if (!IsOpen) return;

            UpdateDrawer(net != null && net.IsHostAuthority);
        }
    }
}
