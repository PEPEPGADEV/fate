using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The UI Toolkit HUD (layout and styles in Resources/Hud): owns the document and the duel top header,
    /// drives <see cref="DuelTopBar"/>, <see cref="MatchMenu"/>, <see cref="SettingsMenu"/>, and <see cref="HeroPanel"/>
    /// in <see cref="Update"/>, and projects world-space overlays (<see cref="UnitBars"/>, ground facing/defense arcs,
    /// dash routes, ground range/AoE/hover rings) in <see cref="LateUpdate"/> after <see cref="FollowCamera"/> has moved the camera.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed partial class GameHud : MonoBehaviour
    {
        const int RangeCircleSegments = 48;
        const int DefenseArcMaxSegments = 24;
        const int GroundClickRingSegments = 24;
        const int MaxGroundClicks = 8 * CursorIllusions.Count;

        internal enum GroundClickKind : byte
        {
            Move,
            AttackMove,
        }

        struct GroundClickPulse
        {
            public System.Numerics.Vector2 SimPos;
            public float Age;
            public float Duration;
            public float Scale;
            public GroundClickKind Kind;
        }

        struct ProjectedClickDot
        {
            public Vector2 Center;
            public float Radius;
            public Color Color;
        }

        struct ProjectedChevron
        {
            public Vector2 Left, Tip, Right;
            public Color Color;
            public float Width;
        }

        struct ProjectedArc
        {
            public int StartIndex, PointCount;
            public Color Color;
            public float Width;
        }

        [SerializeField] GameNet net;
        UIDocument document;
        internal readonly CursorIllusions cursorIllusions = new CursorIllusions();
        readonly PhantomSounds phantomSounds = new PhantomSounds();
        PanelSettings runtimePanelSettings;
        PanelTextSettings runtimeTextSettings;
        Font cjkFallbackOsFont;
        UnityEngine.TextCore.Text.FontAsset cjkFallbackFontAsset;
        UnitViews views;
        PlayerInput playerInput;
        VisualElement root, hudRootEl, duelHeader, clockBox, sessionBar, controlsPanel, worldStaticOverlay, worldOverlay, screenFlash, memeFlashOverlay, roundZoneBar, overtimeWick, overtimeWickFill, bottomDock, spectatorColorBar, storyDrawBanner;
        Label storyDrawLabel;
        string shownStoryDrawText;
        int shownStoryDrawBrush = int.MinValue;
        InputBind shownStoryDrawBind;
        bool shownStoryDrawBindSet;
        Button specTeamAllBtn, specTeamBlueBtn, specTeamRedBtn;
        int shownSpectatorTeam = int.MinValue;
        Label clock, roundLabel, phaseLabel, goalLabel, zonePending, zoneAlly, zoneDivider, zoneEnemy, roundCountdown;
        Label connection, speedBadge, perfStats, controlsAbilities, controlsAttack, controlsSwitch, controlsShop;
        DuelTopBar topBar;
        HudMinimap minimap;
        MapPingController pingController;
        GameChatPanel chatPanel;
        MatchMenu menu;
        SettingsMenu settingsMenu;
        HeroPanel hero;
        BlackMarketPanel blackMarket;
        DuelMerchantPanel duelMerchant;
        TriadRolePanel triadRolePanel;
        TriadScopeOverlay triadScopeOverlay;
        TriadRepairBookPanel triadRepairBook;
        DuelVoidMirrorHud duelVoidMirror;
        EventBriefingPanel eventBriefing;
        EventEncyclopediaPanel eventEncyclopedia;
        ShiroProjectionPanel shiroProjection;
        ContractTargetPanel contractPicker;
        StrictRulesPanel strictRules;
        CommandBookPanel commandBook;
        MasterRoutePanel masterRoute;
        TalentTreePanel talentTree;
        IHudModal[] transientModals;
        ScoreboardPanel scoreboard;
        DeathRecapPanel deathRecap;
        MatchPodiumOverlay podiumOverlay;
        FirstPersonAimOverlay firstPersonOverlay;
        CutInOverlay cutInOverlay;
        QteTrialOverlay qteTrialOverlay;
        StandoffDuelOverlay standoffDuelOverlay;
        PepsimanRaceOverlayView pepsimanOverlay;
        AngraCinematicOverlay angraOverlay;
        DarkSakuraCorpsePromptOverlay sakuraCorpsePrompts;
        LocalIllusionOverlay localIllusionOverlay;
        MansionHeartbeatEdgeOverlay mansionHeartbeatEdgeOverlay;
        UnitBars bars;
        PerfSpikeOverlay perfOverlay;
        MapSky mapSky;

        long shownSeconds = -1;
        int shownConnectionState = -1, shownClientCount = -1, shownSpeedHundredths = -1;
        int lastSkyRound, shownRoundNumber = -1, shownPhaseKind = -1, shownZonePctAlly = -1, shownZonePctEnemy = -1;
        bool lastForcedNight;
        bool lastNightLightsDisabled;
        bool lastDuelCavernSky;
        bool lastMansionSky;
        bool lastVoidMansionSky;
        bool lastAbandonedMansionSky;
        int shownDefeatSec = -1, shownDefeatTeam = -1, shownOvertimePct = -1, shownOvertimeGraceTenths = -1, shownOvertimeWickHalfPct = -1, shownZoneOwnTeam = -1, shownZoneActSec = -1, shownZoneMode = -1;
        string shownDuelBannerText;
        int shownDuelBannerKind; // 0 = none, 1 = selection, 2 = fight intrusion, 3 = result
        int shownDuelSelRound = -1;
        int shownDuelSelOwnTeam = -2;
        int shownDuelSelCand0 = -2, shownDuelSelCand1 = -2;
        string shownDuelSelLoadout0, shownDuelSelLoadout1;
        int shownDuelIntrusionTenths = -1;
        byte seenDuelResultSeq;
        float duelResultBannerUntil;
        string duelResultBannerText;
        bool lastActiveDuelWasTriad;
        bool shownNoTimeLimit, shownOvertimeActive, shownClockGlitch, shownZoneContested, victoryShown, realMatchEnded, shownMatchMode, shownMinimalHud, shownCinematicHideHud, shownFpModeHud;
        int shownMansionFireMeters = -1, shownGoalKind = -1, shownGoalColorMode = -1;
        long shownMansionGoalSec = -1;
        bool shownPhaseFireStyle, shownGoalWrap;
        float shownDockLeft = float.NaN, shownDockWidth = float.NaN, shownDockHudWidth = float.NaN, shownDockMinLeft = float.NaN;
        bool dockLayoutDirty = true;
        int lastDockScreenW, lastDockScreenH, lastDockStyleKey;
        bool lastDockMapVisible;
        float fpsTimer;
        int fpsFrames;

        readonly List<System.Numerics.Vector2> dashRouteSimPoints = new List<System.Numerics.Vector2>();
        readonly List<Vector2> projectedRoutePoints = new List<Vector2>();
        internal struct ElevatedStrikeLock
        {
            public System.Numerics.Vector2 SimPos;
            public bool IsFinal;
            public bool IsPreview;
        }
        // UnityEngine.Vector4 avoids Mono x64 JIT ABI corruption when passing System.Numerics.Vector4 by value on the stack.
        readonly List<Vector4> elevatedRouteNodes = new List<Vector4>(8);
        readonly List<ElevatedStrikeLock> elevatedStrikeLocks = new List<ElevatedStrikeLock>(8);
        readonly Vector4[] elevatedSegFromScratch = new Vector4[8];
        readonly Vector4[] elevatedSegToScratch = new Vector4[8];
        bool hasElevatedPreview;
        Vector4 elevatedPreviewTarget;
        Color elevatedPreviewColor;

        internal struct BuildingHighlight
        {
            public System.Numerics.Vector2 Min;
            public System.Numerics.Vector2 Max;
            public Bounds WorldBounds;
            public System.Numerics.Vector2 MarkerPos;
            public System.Numerics.Vector2 MarkerNormal;
            public float MarkerHeight;
            public Color Color;
            public float Width;
            public bool HasWorldBounds;
            public bool IsHovered;
            public bool ShowMarker;
            public bool MarkerIsWallCling;
        }
        readonly List<BuildingHighlight> buildingHighlights = new List<BuildingHighlight>(32);

        struct ProjectedRouteMarker
        {
            public Vector2 Center;
            public float Radius;
            public float Width;
            public Color Color;
            public Color CoreColor;
            public bool IsDiamond;
            public int StepNumber;
            public bool IsActiveOrigin;
            public bool IsPreview;
        }
        readonly List<ProjectedRouteMarker> projectedRouteMarkers = new List<ProjectedRouteMarker>(16);
        readonly Vector2[] diamondScratch = new Vector2[4];
        readonly List<Vector2> projectedCirclePoints = new List<Vector2>(RangeCircleSegments + 1);
        readonly List<Vector2> projectedCursorPoints = new List<Vector2>(RangeCircleSegments + 1);
        readonly List<Vector2> projectedHoverPoints = new List<Vector2>(RangeCircleSegments + 1);
        readonly List<ProjectedChevron> projectedChevrons = new List<ProjectedChevron>(8);
        readonly List<ProjectedArc> projectedArcs = new List<ProjectedArc>(8);
        readonly List<Vector2> projectedArcPoints = new List<Vector2>(128);
        readonly List<ProjectedArc> projectedZoneArcs = new List<ProjectedArc>(8);
        readonly List<Vector2> projectedZonePoints = new List<Vector2>(160);
        readonly List<GroundClickPulse> groundClicks = new List<GroundClickPulse>(MaxGroundClicks);
        readonly List<ProjectedArc> projectedClickRings = new List<ProjectedArc>(MaxGroundClicks * 2);
        readonly List<Vector2> projectedClickRingPoints = new List<Vector2>(MaxGroundClicks * (GroundClickRingSegments + 1));
        readonly List<ProjectedChevron> projectedClickArrows = new List<ProjectedChevron>(MaxGroundClicks * 8);
        readonly List<ProjectedClickDot> projectedClickDots = new List<ProjectedClickDot>(MaxGroundClicks);
        bool hasRangeCircle;
        System.Numerics.Vector2 rangeCircleOrigin;
        float rangeCircleRadius, rangeOuterRadius;
        Color rangeCircleColor, rangeOuterColor;

        bool hasCursorRing;
        System.Numerics.Vector2 cursorRingOrigin;
        float cursorRingRadius;
        Color cursorRingColor;

        bool hasHoverRing;
        System.Numerics.Vector2 hoverRingOrigin;
        float hoverRingRadius;
        Color hoverRingColor;

        AudioSource bmThemeSource, bmSfxSource;

        bool hadProjectedOverlay;
        int cachedPickFrame = -1;
        Vector2 cachedPickScreenPos;
        bool cachedPickHit;
        internal bool ConsumedWheelThisFrame { get; private set; }

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            views = FindFirstObjectByType<UnitViews>();
            playerInput = FindFirstObjectByType<PlayerInput>();
            GameAudioManager.Ensure(gameObject);
            document = gameObject.AddComponent<UIDocument>();
            var basePanel = Resources.Load<PanelSettings>("Hud/Panel");
            if (basePanel != null)
            {
                runtimePanelSettings = Instantiate(basePanel);
                runtimePanelSettings.name = "RuntimeHudPanel";
                AttachCjkFallbackFont(runtimePanelSettings);
                document.panelSettings = runtimePanelSettings;
            }
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("Hud/GameHud");
        }

        void OnEnable()
        {
            document.enabled = true;
            root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            var hudRoot = root.Q("hud-root");
            hudRootEl = hudRoot ?? root;
            dockLayoutDirty = true;
            cachedPickFrame = -1;
            shownDockLeft = shownDockWidth = shownDockHudWidth = shownDockMinLeft = float.NaN;
            worldStaticOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            worldStaticOverlay.StretchToParentSize();
            worldStaticOverlay.generateVisualContent += DrawStaticWorldOverlay;
            hudRoot.Insert(0, worldStaticOverlay);

            worldOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            worldOverlay.StretchToParentSize();
            worldOverlay.generateVisualContent += DrawWorldOverlay;
            hudRoot.Insert(1, worldOverlay);

            screenFlash = new VisualElement { pickingMode = PickingMode.Ignore };
            screenFlash.usageHints |= UsageHints.DynamicColor;
            screenFlash.StretchToParentSize();
            screenFlash.style.display = DisplayStyle.None;
            hudRoot.Insert(2, screenFlash);

            memeFlashOverlay = new VisualElement { name = "meme-flash-overlay", pickingMode = PickingMode.Ignore };
            memeFlashOverlay.usageHints |= UsageHints.DynamicColor | UsageHints.DynamicTransform;
            memeFlashOverlay.StretchToParentSize();
            memeFlashOverlay.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            memeFlashOverlay.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            memeFlashOverlay.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            memeFlashOverlay.style.display = DisplayStyle.None;
            hudRoot.Add(memeFlashOverlay);

            glassShatterOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            glassShatterOverlay.StretchToParentSize();
            glassShatterOverlay.style.overflow = Overflow.Hidden;
            glassShatterOverlay.style.display = DisplayStyle.None;
            glassShatterOverlay.generateVisualContent += DrawGlassShatter;
            hudRoot.Insert(3, glassShatterOverlay);

            cutInOverlay = new CutInOverlay(hudRoot);
            activeHud = this;

            duelHeader = root.Q("duel-header");
            clockBox = root.Q("clock-box");
            if (clockBox != null)
            {
                clockBox.pickingMode = PickingMode.Position;
                clockBox.RegisterCallback<PointerDownEvent>(OnClockBoxPointerDown);
            }
            sessionBar = root.Q(className: "session");
            shownMinimalHud = false;
            shownCinematicHideHud = false;
            shownSpeedHundredths = -1;
            clock = root.Q<Label>("clock");
            roundLabel = root.Q<Label>("round-label");
            phaseLabel = root.Q<Label>("phase-label");
            goalLabel = root.Q<Label>("goal-label");
            roundZoneBar = root.Q("round-zone-bar");
            zonePending = root.Q<Label>("zone-pending");
            zoneAlly = root.Q<Label>("zone-ally");
            zoneDivider = root.Q<Label>("zone-divider");
            zoneEnemy = root.Q<Label>("zone-enemy");
            roundCountdown = root.Q<Label>("round-countdown");
            overtimeWick = root.Q("overtime-wick");
            overtimeWickFill = root.Q("overtime-wick-fill");
            connection = root.Q<Label>("connection");
            speedBadge = root.Q<Label>("speed-badge");
            perfStats = root.Q<Label>("perf-stats");
            controlsPanel = root.Q("controls-panel");
            controlsAbilities = root.Q<Label>("controls-abilities");
            controlsAttack = root.Q<Label>("controls-attack");
            controlsSwitch = root.Q<Label>("controls-switch");
            controlsShop = root.Q<Label>("controls-shop");
            bottomDock = root.Q("bottom-dock");
            if (bottomDock != null) bottomDock.style.translate = new Translate(0f, 0f);
            BuildSpectatorColorBar();

            DuelHeaderChrome.Attach(root.Q("duel-frame"));
            ChamferFrame.Attach(root.Q("settings-window"), cut: 13f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 12f, sheen: 0.06f);

            var settings = GameSettings.Current;
            settings.ApplyAudio(Application.isFocused);
            settings.ApplyVideo(HudChrome.MainCamera, applyResolution: !Application.isEditor);

            settingsMenu = new SettingsMenu(root, settings, HudChrome.MainCamera,
                isInMatch: () => net != null && net.Client != null && menu?.LobbyShown != true,
                leaveMatch: () =>
                {
                    settingsMenu?.Show(false);
                    menu?.Show(false);
                    net?.Disconnect();
                });
            topBar = new DuelTopBar(root, net, playerInput);
            minimap = new HudMinimap(root, net, playerInput, simPos => ShowGroundClick(simPos, GroundClickKind.Move, 1f));
            pingController = new MapPingController(root, net);
            minimap?.SetPingController(pingController);
            chatPanel = new GameChatPanel(root, net);
            hudRootEl?.RegisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            bottomDock?.RegisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            minimap?.Root?.RegisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            talentTree = new TalentTreePanel(root, net);

            void ToggleTalentTreePanel()
            {
                if (talentTree == null) return;
                if (!talentTree.IsOpen)
                {
                    CloseTransientModals(except: talentTree, closeBriefingPreview: true);
                    hero?.ClosePopovers();
                    hero?.HideTooltip();
                }
                talentTree.Toggle();
            }
            bool IsTalentTreeOpen() => talentTree?.IsOpen == true;

            menu = new MatchMenu(root, net, views, () =>
            {
                hero?.HideTooltip();
                menu?.HideShowcaseTooltip();
                settingsMenu.Show(true);
            }, playerInput, openTalentPreview: loadout =>
            {
                hero?.HideTooltip();
                menu?.HideShowcaseTooltip();
                talentTree?.OpenPreview(loadout);
            }, toggleTalentTree: ToggleTalentTreePanel, isTalentTreeOpen: IsTalentTreeOpen,
                openEventEncyclopedia: eventId =>
                {
                    hero?.HideTooltip();
                    menu?.HideShowcaseTooltip();
                    eventEncyclopedia?.Open(eventId);
                },
                previewEventBriefing: eventId =>
                {
                    hero?.HideTooltip();
                    menu?.HideShowcaseTooltip();
                    CloseTransientModals(closeBriefingPreview: true);
                    eventBriefing?.OpenPreview(eventId);
                });
            if (bmThemeSource == null)
            {
                bmThemeSource = GameAudioManager.Instance != null
                    ? GameAudioManager.Instance.CreateMatch2DSource()
                    : CreateFallback2DSource(gameObject);
            }
            if (bmSfxSource == null)
            {
                bmSfxSource = GameAudioManager.Instance != null
                    ? GameAudioManager.Instance.CreateMatch2DSource()
                    : CreateFallback2DSource(gameObject);
            }
            blackMarket = new BlackMarketPanel(root, net, bmThemeSource, bmSfxSource);
            duelMerchant = new DuelMerchantPanel(root, net);
            triadRolePanel = new TriadRolePanel(root, net, playerInput);
            triadScopeOverlay = new TriadScopeOverlay(hudRootEl);
            triadRepairBook = new TriadRepairBookPanel(root, net);
            duelVoidMirror = new DuelVoidMirrorHud(root, () => playerInput?.WalkToDuelVoidMirror());
            eventEncyclopedia = new EventEncyclopediaPanel(root, onBeforeOpen: () =>
            {
                hero?.ClosePopovers();
                hero?.HideTooltip();
                CloseTransientModals(except: eventEncyclopedia, closeBriefingPreview: true);
            });
            eventBriefing = new EventBriefingPanel(root, net);
            shiroProjection = new ShiroProjectionPanel(root, net, (abilityIndex, item) => playerInput?.QueueMasterProjectionCast(abilityIndex, item));
            contractPicker = new ContractTargetPanel(
                root,
                (slot, targetUnitId) => playerInput?.QueueContractTarget(slot, targetUnitId));
            strictRules = new StrictRulesPanel(root, net);
            commandBook = new CommandBookPanel(root, net);
            masterRoute = new MasterRoutePanel(root, net);
            transientModals = new IHudModal[]
            {
                eventEncyclopedia,
                blackMarket,
                duelMerchant,
                shiroProjection,
                contractPicker,
                strictRules,
                commandBook,
                triadRepairBook,
                masterRoute,
                talentTree,
            };
            hero = new HeroPanel(
                root,
                playerInput,
                net,
                toggleBlackMarket: () =>
                {
                    if (blackMarket == null) return;
                    if (!blackMarket.IsOpen) CloseTransientModals(except: blackMarket, closeBriefingPreview: true);
                    blackMarket.Toggle();
                },
                toggleTalentTree: ToggleTalentTreePanel,
                isTalentTreeOpen: IsTalentTreeOpen);
            hero.SetTopBar(topBar);
            scoreboard = new ScoreboardPanel(root, net);
            deathRecap = new DeathRecapPanel(root);
            shownFpModeHud = false;
            podiumOverlay = new MatchPodiumOverlay(
                root,
                net,
                toggleScoreboard: () => scoreboard?.Toggle(),
                returnToLobby: () =>
                {
                    net?.Disconnect();
                    menu?.Show(false);
                });
            bars = new UnitBars(root.Q("unit-bars"), root.Q("combat-text"));
            perfOverlay = new PerfSpikeOverlay(root);
            firstPersonOverlay = new FirstPersonAimOverlay(root);
            BuildStoryDrawBanner();
            qteTrialOverlay = new QteTrialOverlay(root, settings);
            standoffDuelOverlay = new StandoffDuelOverlay(root);
            pepsimanOverlay = new PepsimanRaceOverlayView(root);
            angraOverlay = new AngraCinematicOverlay(root);
            sakuraCorpsePrompts = new DarkSakuraCorpsePromptOverlay(root);
            localIllusionOverlay = new LocalIllusionOverlay(root, settings);
            mansionHeartbeatEdgeOverlay = new MansionHeartbeatEdgeOverlay(root);

            var topSettings = root.Q<Button>("settings-button");
            if (topSettings != null)
            {
                topSettings.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    hero?.HideTooltip();
                    settingsMenu.Show(!settingsMenu.IsOpen);
                };
            }

            settings.Changed += OnSettingsChanged;
            OnSettingsChanged();

            HudChrome.AllowModifierClicks(root);
            root.RegisterCallback<PointerDownEvent>(OnRootModifierPointerDown, TrickleDown.TrickleDown);
            root.RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            root.RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
            if (root.panel != null) RegisterPanelNavigation(root.panel);
        }

        void BuildStoryDrawBanner()
        {
            var host = hudRootEl ?? root;
            if (host == null) return;
            storyDrawBanner = new VisualElement { name = "story-draw-banner", pickingMode = PickingMode.Ignore };
            storyDrawBanner.style.position = Position.Absolute;
            storyDrawBanner.style.bottom = 186f;
            storyDrawBanner.style.left = Length.Percent(50f);
            storyDrawBanner.style.translate = new Translate(Length.Percent(-50f), 0f);
            storyDrawBanner.style.paddingLeft = 16f;
            storyDrawBanner.style.paddingRight = 16f;
            storyDrawBanner.style.paddingTop = 6f;
            storyDrawBanner.style.paddingBottom = 6f;
            storyDrawBanner.style.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 0.90f);
            storyDrawBanner.style.borderTopWidth = 1.5f;
            storyDrawBanner.style.borderBottomWidth = 1.5f;
            storyDrawBanner.style.borderLeftWidth = 1.5f;
            storyDrawBanner.style.borderRightWidth = 1.5f;
            var border = new Color(0.86f, 0.72f, 0.34f, 0.88f);
            storyDrawBanner.style.borderTopColor = border;
            storyDrawBanner.style.borderBottomColor = border;
            storyDrawBanner.style.borderLeftColor = border;
            storyDrawBanner.style.borderRightColor = border;
            storyDrawBanner.style.borderTopLeftRadius = 6f;
            storyDrawBanner.style.borderTopRightRadius = 6f;
            storyDrawBanner.style.borderBottomLeftRadius = 6f;
            storyDrawBanner.style.borderBottomRightRadius = 6f;
            storyDrawBanner.style.display = DisplayStyle.None;

            storyDrawLabel = new Label { pickingMode = PickingMode.Ignore };
            storyDrawLabel.style.color = new Color(0.96f, 0.94f, 0.88f, 1f);
            storyDrawLabel.style.fontSize = 13f;
            storyDrawLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            storyDrawBanner.Add(storyDrawLabel);
            host.Add(storyDrawBanner);
            shownStoryDrawText = null;
            shownStoryDrawBrush = int.MinValue;
            shownStoryDrawBindSet = false;
        }

        void UpdateStoryDrawBanner(GameSettings settings, bool visible)
        {
            if (storyDrawBanner == null) return;
            bool show = visible && playerInput != null && playerInput.IsStoryDrawingActive;
            HudChrome.SetDisplay(storyDrawBanner, show ? DisplayStyle.Flex : DisplayStyle.None);
            if (!show) return;
            int brush = playerInput.ActiveStoryBrush;
            var bind = settings.GetActionBind(ActionBinding.DrawStory);
            if (brush != shownStoryDrawBrush || !shownStoryDrawBindSet || bind != shownStoryDrawBind)
            {
                bool borderChanged = shownStoryDrawBrush == int.MinValue || (brush == 2) != (shownStoryDrawBrush == 2);
                shownStoryDrawBrush = brush;
                shownStoryDrawBind = bind;
                shownStoryDrawBindSet = true;
                string modeTag = brush == 1 ? "ТУШЬ (СТЕНА)" : brush == 2 ? "ЛАСТИК (ПРОХОД)" : "ГОТОВ";
                string key = bind.FormatShort();
                string text = $"✎ НАПИСАТЬ ИСТОРИЮ · {modeTag}  |  ЛКМ — стена (6 с)  ·  ПКМ — ластик  ·  [{key}] / ESC — выход";
                if (text != shownStoryDrawText)
                {
                    shownStoryDrawText = text;
                    storyDrawLabel.text = text;
                }
                if (borderChanged)
                {
                    var border = brush == 2
                        ? new Color(0.94f, 0.90f, 0.78f, 0.92f)
                        : new Color(0.86f, 0.72f, 0.34f, 0.88f);
                    HudChrome.BorderColor(storyDrawBanner, border);
                }
            }
        }

        void BuildSpectatorColorBar()
        {
            if (duelHeader == null) return;
            spectatorColorBar = duelHeader.Q("spectator-color-bar");
            if (spectatorColorBar != null) spectatorColorBar.RemoveFromHierarchy();

            spectatorColorBar = new VisualElement { name = "spectator-color-bar" };
            spectatorColorBar.style.flexDirection = FlexDirection.Row;
            spectatorColorBar.style.alignItems = Align.Center;
            spectatorColorBar.style.justifyContent = Justify.Center;
            spectatorColorBar.style.marginTop = 6f;
            spectatorColorBar.style.paddingLeft = 10f;
            spectatorColorBar.style.paddingRight = 6f;
            spectatorColorBar.style.paddingTop = 3f;
            spectatorColorBar.style.paddingBottom = 3f;
            spectatorColorBar.style.backgroundColor = new Color(0.035f, 0.047f, 0.078f, 0.90f);
            HudChrome.Border(spectatorColorBar, 1f, HudTheme.GoldLine, 4f);
            spectatorColorBar.style.display = DisplayStyle.None;

            var lbl = HudChrome.AddLabel(spectatorColorBar, "ЦВЕТА:", 10f, HudTheme.Muted, bold: true, spacing: 1.0f);
            lbl.style.marginRight = 6f;

            Button MakeSpecBtn(string text, int teamValue, string tip)
            {
                var btn = new Button(() =>
                {
                    GameAudioManager.PlayUiClick();
                    HudChrome.SpectatorTeam = teamValue;
                    SyncSpectatorButtons();
                }) { text = text, tooltip = tip };
                btn.style.height = 20f;
                btn.style.fontSize = 10f;
                btn.style.paddingLeft = 8f;
                btn.style.paddingRight = 8f;
                btn.style.marginRight = 4f;
                btn.style.borderTopLeftRadius = btn.style.borderBottomLeftRadius = btn.style.borderTopRightRadius = btn.style.borderBottomRightRadius = 3f;
                return btn;
            }

            specTeamAllBtn = MakeSpecBtn("КОМАНДЫ", -1, "Синие — синим, Красные — красным");
            specTeamBlueBtn = MakeSpecBtn("ЗА СИНИХ", 0, "Синие — зелёным (союзники), Красные — красным (враги)");
            specTeamRedBtn = MakeSpecBtn("ЗА КРАСНЫХ", 1, "Красные — зелёным (союзники), Синие — красным (враги)");
            specTeamRedBtn.style.marginRight = 0f;

            spectatorColorBar.Add(specTeamAllBtn);
            spectatorColorBar.Add(specTeamBlueBtn);
            spectatorColorBar.Add(specTeamRedBtn);
            duelHeader.Add(spectatorColorBar);
            SyncSpectatorButtons();
        }

        void UpdateSpectatorColorBar(Simulation world, Unit own, bool hideBar)
        {
            if (own != null && HudChrome.SpectatorTeam != -1)
                HudChrome.SpectatorTeam = -1;
            bool show = world != null && own == null && !hideBar;
            HudChrome.SetDisplay(spectatorColorBar, show);
            if (show && shownSpectatorTeam != HudChrome.SpectatorTeam)
                SyncSpectatorButtons();
        }

        void SyncSpectatorButtons()
        {
            shownSpectatorTeam = HudChrome.SpectatorTeam;
            StyleSpecBtn(specTeamAllBtn, shownSpectatorTeam == -1, HudTheme.Gold, HudTheme.GoldBright, HudTheme.GoldDark);
            StyleSpecBtn(specTeamBlueBtn, shownSpectatorTeam == 0, HudTheme.Mana, HudTheme.ManaSoft, HudTheme.ManaDark);
            StyleSpecBtn(specTeamRedBtn, shownSpectatorTeam == 1, HudTheme.Crimson, HudTheme.CrimsonSoft, HudTheme.CrimsonDark);
        }

        static void StyleSpecBtn(Button btn, bool active, Color border, Color text, Color activeBg)
        {
            if (btn == null) return;
            btn.style.backgroundColor = active ? activeBg : new Color(0.08f, 0.10f, 0.15f, 0.85f);
            HudChrome.BorderColor(btn, active ? border : HudTheme.Line);
            btn.style.color = active ? text : HudTheme.Muted;
        }

        void OnDisable()
        {
            cursorIllusions.Clear();
            phantomSounds.Stop();
            cachedPickFrame = -1;
            HudChrome.SpectatorTeam = -1;
            shownSpectatorTeam = int.MinValue;
            hudRootEl?.UnregisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            bottomDock?.UnregisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            minimap?.Root?.UnregisterCallback<GeometryChangedEvent>(OnDockGeometryChanged);
            clockBox?.UnregisterCallback<PointerDownEvent>(OnClockBoxPointerDown);
            clockBox = null;
            if (worldStaticOverlay != null) worldStaticOverlay.generateVisualContent -= DrawStaticWorldOverlay;
            if (worldOverlay != null) worldOverlay.generateVisualContent -= DrawWorldOverlay;
            if (glassShatterOverlay != null) glassShatterOverlay.generateVisualContent -= DrawGlassShatter;
            worldStaticOverlay = null;
            worldOverlay = null;
            glassShatterOverlay = null;
            transientModals = null;
            ResetWorldOverlayState();
            hudRootEl = null;
            shownFpModeHud = false;
            dockLayoutDirty = true;
            minimap?.Dispose();
            minimap = null;
            pingController?.Dispose();
            pingController = null;
            chatPanel?.Dispose();
            chatPanel = null;
            podiumOverlay?.Dispose(HudChrome.MainCamera);
            qteTrialOverlay?.Dispose();
            qteTrialOverlay = null;
            standoffDuelOverlay?.Dispose();
            standoffDuelOverlay = null;
            pepsimanOverlay?.Dispose();
            pepsimanOverlay = null;
            angraOverlay = null;
            sakuraCorpsePrompts?.Dispose();
            sakuraCorpsePrompts = null;
            localIllusionOverlay?.Dispose();
            localIllusionOverlay = null;
            mansionHeartbeatEdgeOverlay?.Dispose();
            mansionHeartbeatEdgeOverlay = null;
            triadScopeOverlay?.Dispose();
            triadScopeOverlay = null;
            menu?.DisposeStage(HudChrome.MainCamera);
            cutInOverlay?.Dispose();
            cutInOverlay = null;
            bars?.Clear();
            bars = null;
            ResetDuelBannerCache();
            if (activeHud == this) activeHud = null;
            lastForcedNight = false;
            lastSkyRound = 0;
            flashDuration = 0f;
            GameSettings.Current.Changed -= OnSettingsChanged;
            if (root != null)
            {
                root.UnregisterCallback<PointerDownEvent>(OnRootModifierPointerDown, TrickleDown.TrickleDown);
                root.UnregisterCallback<AttachToPanelEvent>(OnAttachToPanel);
                root.UnregisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
                if (root.panel != null) UnregisterPanelNavigation(root.panel);
            }
            if (document != null) document.enabled = false;
        }

        void OnClockBoxPointerDown(PointerDownEvent e)
        {
            if (!HudChatAnnouncer.IsAltClick(e)) return;
            e.StopPropagation();
            HudChatAnnouncer.AnnounceClock(net, net?.Client?.World);
        }

        static void OnRootModifierPointerDown(PointerDownEvent e)
        {
            if (e.button == 0 && (e.altKey || e.ctrlKey || e.shiftKey))
                HudChrome.AllowModifierClicksOnAncestorButton(e.target as VisualElement);
        }

        void AttachCjkFallbackFont(PanelSettings panel)
        {
            if (panel == null) return;
            cjkFallbackOsFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "SimSun", "Noto Sans CJK SC", "PingFang SC" }, 16);
            if (cjkFallbackOsFont == null) return;
            cjkFallbackFontAsset = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(cjkFallbackOsFont);
            if (cjkFallbackFontAsset == null) return;
            runtimeTextSettings = panel.textSettings != null
                ? Instantiate(panel.textSettings)
                : ScriptableObject.CreateInstance<PanelTextSettings>();
            var list = runtimeTextSettings.fallbackFontAssets ?? new List<UnityEngine.TextCore.Text.FontAsset>();
            list.Add(cjkFallbackFontAsset);
            runtimeTextSettings.fallbackFontAssets = list;
            panel.textSettings = runtimeTextSettings;
        }

        void OnDestroy()
        {
            minimap?.Dispose();
            pingController?.Dispose();
            chatPanel?.Dispose();
            if (cjkFallbackFontAsset != null) Destroy(cjkFallbackFontAsset);
            if (cjkFallbackOsFont != null) Destroy(cjkFallbackOsFont);
            if (runtimeTextSettings != null) Destroy(runtimeTextSettings);
            if (runtimePanelSettings != null)
                Destroy(runtimePanelSettings);
        }

        void OnAttachToPanel(AttachToPanelEvent e) => RegisterPanelNavigation(e.destinationPanel);
        void OnDetachFromPanel(DetachFromPanelEvent e) => UnregisterPanelNavigation(e.originPanel);

        void RegisterPanelNavigation(IPanel panel)
        {
            if (panel?.visualTree == null) return;
            panel.visualTree.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            panel.visualTree.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
        }

        void UnregisterPanelNavigation(IPanel panel)
        {
            if (panel?.visualTree == null) return;
            panel.visualTree.UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            panel.visualTree.UnregisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
        }

        internal void NotifySlotRejected(int slot, string reason)
        {
            hero?.NotifySlotRejected(slot, reason);
            firstPersonOverlay?.ShowRejectionPrompt(reason);
        }

        bool AnyTransientModalOpen()
        {
            if (transientModals == null) return false;
            for (int i = 0; i < transientModals.Length; i++)
                if (transientModals[i]?.IsOpen == true) return true;
            return false;
        }

        void CloseTransientModals(IHudModal except = null, bool closeBriefingPreview = false)
        {
            if (transientModals != null)
            {
                for (int i = 0; i < transientModals.Length; i++)
                {
                    var modal = transientModals[i];
                    if (modal != null && !ReferenceEquals(modal, except) && modal.IsOpen)
                        modal.Close();
                }
            }
            if (closeBriefingPreview && eventBriefing?.IsOpen == true && !eventBriefing.IsAuthoritativePause)
                eventBriefing.ClosePreview();
        }

        bool TryCloseTopTransientModalOnEscape()
        {
            if (eventBriefing?.IsOpen == true && !eventBriefing.IsAuthoritativePause)
            {
                eventBriefing.ClosePreview();
                return true;
            }
            if (transientModals != null)
            {
                for (int i = 0; i < transientModals.Length; i++)
                {
                    var modal = transientModals[i];
                    if (modal == null) continue;
                    if (ReferenceEquals(modal, commandBook))
                    {
                        if (commandBook.ConsumeEscape()) return true;
                        continue;
                    }
                    if (modal.IsOpen)
                    {
                        modal.Close();
                        return true;
                    }
                }
            }
            return false;
        }

        internal void ToggleItemProjection(Unit heroUnit, Unit masterUnit, int abilityIndex)
        {
            if (shiroProjection == null) return;
            if (!shiroProjection.IsOpen)
            {
                CloseTransientModals(except: shiroProjection, closeBriefingPreview: true);
                hero?.ClosePopovers();
                hero?.HideTooltip();
            }
            shiroProjection.Toggle(heroUnit, masterUnit, abilityIndex);
        }

        internal void ToggleContractPicker(Unit heroUnit, int slot)
        {
            if (contractPicker == null) return;
            if (!contractPicker.IsOpen)
            {
                CloseTransientModals(except: contractPicker, closeBriefingPreview: true);
                hero?.ClosePopovers();
                hero?.HideTooltip();
            }
            contractPicker.Toggle(heroUnit, slot);
        }

        internal bool IsCommandBookOpen => commandBook?.IsOpen == true;
        internal bool IsTriadRepairBookOpen => triadRepairBook?.IsOpen == true;
        internal int HoveredTopBarUnitId => topBar != null ? topBar.HoveredUnitId : -1;
        internal void ToggleCommandBook(Simulation world, Unit heroUnit)
        {
            if (commandBook == null) return;
            if (!commandBook.IsOpen)
            {
                CloseTransientModals(except: commandBook, closeBriefingPreview: true);
                hero?.ClosePopovers();
                hero?.HideTooltip();
            }
            commandBook.Toggle(world, heroUnit);
        }

        internal void ToggleTriadRepairBook(Simulation world, Unit actorHero)
        {
            if (triadRepairBook == null) return;
            if (!triadRepairBook.IsOpen)
            {
                CloseTransientModals(except: triadRepairBook, closeBriefingPreview: true);
                hero?.ClosePopovers();
                hero?.HideTooltip();
            }
            triadRepairBook.Toggle(world, actorHero);
        }

        internal void ShowDashRoute(System.Numerics.Vector2 origin, System.ReadOnlySpan<System.Numerics.Vector2> route)
        {
            dashRouteSimPoints.Clear();
            dashRouteSimPoints.Add(origin);
            for (int i = 0; i < route.Length; i++) dashRouteSimPoints.Add(route[i]);
        }

        internal void ClearDashRoute() => dashRouteSimPoints.Clear();

        internal void ShowElevatedRoute(
            System.ReadOnlySpan<System.Numerics.Vector4> committedNodes,
            bool hasPreview = false,
            Vector4 previewTarget = default,
            Color previewColor = default,
            System.ReadOnlySpan<ElevatedStrikeLock> strikeLocks = default)
        {
            elevatedRouteNodes.Clear();
            elevatedStrikeLocks.Clear();
            for (int i = 0; i < committedNodes.Length; i++)
            {
                var n = committedNodes[i];
                elevatedRouteNodes.Add(new Vector4(n.X, n.Y, n.Z, n.W));
            }
            for (int i = 0; i < strikeLocks.Length; i++)
                elevatedStrikeLocks.Add(strikeLocks[i]);
            hasElevatedPreview = hasPreview && committedNodes.Length > 0;
            elevatedPreviewTarget = previewTarget;
            elevatedPreviewColor = previewColor;
        }

        internal void ClearElevatedRoute()
        {
            elevatedRouteNodes.Clear();
            elevatedStrikeLocks.Clear();
            hasElevatedPreview = false;
        }

        internal void ClearBuildingHighlights() => buildingHighlights.Clear();

        internal void AddBuildingHighlight(
            System.Numerics.Vector2 min,
            System.Numerics.Vector2 max,
            Color color,
            float width = 2.0f,
            bool hasWorldBounds = false,
            Bounds worldBounds = default,
            bool isHovered = false,
            bool showMarker = false,
            System.Numerics.Vector2 markerPos = default,
            float markerHeight = 0f,
            bool markerIsWallCling = false,
            System.Numerics.Vector2 markerNormal = default)
        {
            if (buildingHighlights.Count >= 32) return;
            buildingHighlights.Add(new BuildingHighlight
            {
                Min = min,
                Max = max,
                WorldBounds = worldBounds,
                Color = color,
                Width = width,
                HasWorldBounds = hasWorldBounds,
                IsHovered = isHovered,
                ShowMarker = showMarker,
                MarkerPos = markerPos,
                MarkerNormal = markerNormal,
                MarkerHeight = markerHeight,
                MarkerIsWallCling = markerIsWallCling,
            });
        }

        internal void ShowRangeCircle(System.Numerics.Vector2 origin, float radius, Color color, float outerRadius = 0f, Color outerColor = default)
        {
            hasRangeCircle = radius > 0f || outerRadius > 0f;
            rangeCircleOrigin = origin;
            rangeCircleRadius = radius;
            rangeCircleColor = color;
            rangeOuterRadius = outerRadius;
            rangeOuterColor = outerColor;
        }

        internal void ClearRangeCircle() { hasRangeCircle = false; rangeOuterRadius = 0f; }

        internal void ShowCursorRing(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasCursorRing = radius > 0f;
            cursorRingOrigin = origin;
            cursorRingRadius = radius;
            cursorRingColor = color;
        }

        internal void ClearCursorRing() { hasCursorRing = false; hasOuterCursorRing = false; }

        internal void ShowHoverRing(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasHoverRing = radius > 0f;
            hoverRingOrigin = origin;
            hoverRingRadius = radius;
            hoverRingColor = color;
        }

        internal void ClearHoverRing() => hasHoverRing = false;

        internal void ClearAimOverlays()
        {
            ClearDashRoute();
            ClearElevatedRoute();
            ClearBuildingHighlights();
            ClearRangeCircle();
            ClearInnerRangeCircle();
            ClearCursorRing();
            ClearAimCone();
            ClearVectorFanPreview();
            ClearPlacementLinkCircles();
            ClearHoverRing();
        }

        internal void ShowGroundClick(System.Numerics.Vector2 simPos, GroundClickKind kind, float scale = 1f)
        {
            if (groundClicks.Count >= MaxGroundClicks)
                groundClicks.RemoveAt(0);
            groundClicks.Add(new GroundClickPulse
            {
                SimPos = simPos,
                Age = 0f,
                Duration = kind == GroundClickKind.AttackMove ? 0.48f : 0.42f,
                Scale = Mathf.Clamp(scale, 0.5f, 1.5f),
                Kind = kind,
            });
        }

        internal void ClearGroundClicks() => groundClicks.Clear();

        internal bool IsPingGestureActive => pingController?.IsGestureActive == true;

        internal bool TryMinimapScreenToSimPos(Vector2 screenPos, out System.Numerics.Vector2 simPos)
        {
            if (minimap != null) return minimap.TryScreenToSimPos(screenPos, out simPos);
            simPos = default;
            return false;
        }

        internal void SendQuickMapPing(MapPingKind kind, System.Numerics.Vector2 simPos, int targetUnitId = -1)
        {
            if (net?.Client?.World?.Rounds.TohnoMansionEvent.Active == true) return;
            pingController?.SendQuickPing(kind, simPos, targetUnitId);
        }

        internal void BeginMapPingMouseGesture(Vector2 screenPos, System.Numerics.Vector2 simPos, int targetUnitId = -1)
        {
            if (pingController == null || root?.panel == null) return;
            if (net?.Client?.World?.Rounds.TohnoMansionEvent.Active == true) return;
            var panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            pingController.BeginMouseGesture(panelPos, simPos, targetUnitId);
        }

        internal void BeginMapPingKeyGesture(InputBind bind, Vector2 screenPos, System.Numerics.Vector2 simPos, int targetUnitId = -1)
        {
            if (pingController == null || root?.panel == null) return;
            if (net?.Client?.World?.Rounds.TohnoMansionEvent.Active == true) return;
            var panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            pingController.BeginKeyGesture(bind, panelPos, simPos, targetUnitId);
        }


        void OnApplicationFocus(bool hasFocus)
        {
            GameSettings.Current.ApplyAudio(hasFocus);
        }

        void OnSettingsChanged()
        {
            var settings = GameSettings.Current;
            HudStyleEngine.ApplyStyle(root?.Q("hud-root") ?? root, settings.UiStyle);
            ApplyUiScale(settings);
            dockLayoutDirty = true;
            hero?.RefreshKeyLabels();
            menu?.RefreshKeyLabels();
            HudChrome.SetDisplay(controlsPanel, settings.ShowControlsHint && !(hero != null && hero.IsShopOpen));
            if (controlsAbilities != null)
            {
                var parts = new string[GameSettings.SlotCount];
                for (int i = 0; i < GameSettings.SlotCount; i++)
                {
                    string s = settings.GetSlotBind(i).FormatShort();
                    parts[i] = string.IsNullOrEmpty(s) ? "—" : s;
                }
                controlsAbilities.text = string.Join(" ", parts) + " — Способности";
            }
            if (controlsAttack != null)
            {
                string atk = settings.GetActionBind(ActionBinding.AttackMove).FormatShort();
                string atkStr = string.IsNullOrEmpty(atk) ? "—" : atk;
                controlsAttack.text = settings.GetEffectiveAttackMoveCastMode() == CastMode.Normal
                    ? $"{atkStr} + ЛКМ — Атака / Блинк"
                    : $"{atkStr} — Атака / Блинк";
            }
            if (controlsSwitch != null)
            {
                string sw = settings.GetActionBind(ActionBinding.SwitchControl).FormatShort();
                string heroKey = settings.GetActionBind(ActionBinding.SelectHero).FormatShort();
                string masterKey = settings.GetActionBind(ActionBinding.SelectMaster).FormatShort();
                if (!string.IsNullOrEmpty(heroKey) || !string.IsNullOrEmpty(masterKey))
                {
                    string h = string.IsNullOrEmpty(heroKey) ? "—" : heroKey;
                    string m = string.IsNullOrEmpty(masterKey) ? "—" : masterKey;
                    controlsSwitch.text = string.IsNullOrEmpty(sw)
                        ? $"{h} / {m} — Герой / Мастер"
                        : $"{h}/{m} ({sw}) — Герой / Мастер";
                }
                else
                {
                    controlsSwitch.text = $"{(string.IsNullOrEmpty(sw) ? "—" : sw)} — Герой / Мастер";
                }
            }
            if (controlsShop != null)
            {
                string shopKey = settings.GetActionBind(ActionBinding.Shop).FormatShort();
                controlsShop.text = $"{(string.IsNullOrEmpty(shopKey) ? "—" : shopKey)} — Лавка";
            }
            HudChrome.SetDisplay(perfStats, !shownMinimalHud && settings.ShowPerformanceStats);
        }

        void ApplyMinimalHud(bool minimal)
        {
            if (minimal == shownMinimalHud) return;
            shownMinimalHud = minimal;
            var chrome = minimal ? DisplayStyle.None : DisplayStyle.Flex;
            HudChrome.SetDisplay(duelHeader, chrome);
            HudChrome.SetDisplay(sessionBar, chrome);
            SyncSpeedBadge();
            HudChrome.SetDisplay(perfStats, !minimal && GameSettings.Current.ShowPerformanceStats);
        }

        void SyncSpeedBadge()
        {
            if (speedBadge == null) return;
            bool show = !shownMinimalHud && shownSpeedHundredths > 0 && shownSpeedHundredths != 100;
            HudChrome.SetDisplay(speedBadge, show);
        }

        void ApplyUiScale(GameSettings settings)
        {
            if (runtimePanelSettings == null) return;
            float scale = Mathf.Clamp(settings.UiScale, 0.7f, 1.5f);
            runtimePanelSettings.referenceResolution = new Vector2Int(
                Mathf.Max(320, Mathf.RoundToInt(1600f / scale)),
                Mathf.Max(240, Mathf.RoundToInt(900f / scale)));
        }

        // UI Toolkit's WASD/Tab navigation would steal focus during combat; menus keep it.
        void OnNavigationMove(NavigationMoveEvent e)
        {
            if (settingsMenu.IsCapturingKey || chatPanel?.IsInputOpen == true)
            {
                root.focusController.IgnoreEvent(e);
                e.StopPropagation();
                return;
            }
            if (menu.LobbyShown || settingsMenu.IsOpen || menu.FocusedPanelElement != null) return;
            root.focusController.IgnoreEvent(e);
            e.StopPropagation();
        }

        void OnNavigationSubmit(NavigationSubmitEvent e)
        {
            if (settingsMenu.IsCapturingKey || chatPanel?.IsInputOpen == true || (!menu.LobbyShown && !settingsMenu.IsOpen && menu.FocusedPanelElement == null))
            {
                root.focusController.IgnoreEvent(e);
                e.StopPropagation();
            }
        }

        internal bool IsPointerCaptured => isActiveAndEnabled && root?.panel?.GetCapturingElement(PointerId.mousePointerId) != null;

        internal void OpenDuelMerchant()
        {
            if (duelMerchant == null) return;
            CloseTransientModals(except: duelMerchant, closeBriefingPreview: true);
            hero?.ClosePopovers();
            hero?.HideTooltip();
            duelMerchant.Open();
        }

        internal void ToggleDuelVoidMirrorMap() => duelVoidMirror?.ToggleFromMirrorClick();

        internal void OpenDuelVoidMirrorMapIfNear() => duelVoidMirror?.OpenIfNear();

        /// <summary>True when the screen point is over the HUD, an active pointer capture exists, or a modal is open.</summary>
        public bool BlocksWorldInput(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || root?.panel == null) return false;
            if (menu.LobbyShown || settingsMenu.IsOpen || eventBriefing?.IsOpen == true || AnyTransientModalOpen() || scoreboard?.IsOpen == true || victoryShown || pingController?.IsWheelOpen == true) return true;
            if (root.panel.GetCapturingElement(PointerId.mousePointerId) != null) return true;
            int frame = Time.frameCount;
            if (cachedPickFrame == frame
                && cachedPickScreenPos.x == screenPosition.x
                && cachedPickScreenPos.y == screenPosition.y)
                return cachedPickHit;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(point);
            cachedPickFrame = frame;
            cachedPickScreenPos = screenPosition;
            cachedPickHit = picked != null && picked != root;
            return cachedPickHit;
        }

        internal bool LobbyBlocking => menu?.LobbyShown == true || settingsMenu?.IsOpen == true || eventBriefing?.IsOpen == true || AnyTransientModalOpen() || victoryShown;
        internal bool IsStageCameraActive => (menu != null && menu.StageCameraActive) || victoryShown;
        internal bool EditingMenuText => menu?.EditingText == true || settingsMenu?.EditingText == true || chatPanel?.IsInputOpen == true;
        internal bool SuppressCombatInput => settingsMenu?.IsOpen == true || eventBriefing?.IsOpen == true || AnyTransientModalOpen() || EditingMenuText;
        internal bool HasOpenHudPopover =>
            (hero != null && hero.HasOpenPopover)
            || topBar?.HasOpenPopover == true
            || menu?.IsOpen == true
            || scoreboard?.IsOpen == true
            || deathRecap?.IsOpen == true
            || chatPanel?.IsInputOpen == true;
        internal bool FreeCursorActive
        {
            get
            {
                if (HasOpenHudPopover) return true;
                var world = net?.Client?.World;
                var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
                if (world != null && own != null && world.IsInVoidTrial(own)) return false;
                return GameSettings.Current.GetFirstPersonBind(FirstPersonBinding.FreeCursor).IsHeldRaw(Keyboard.current, Mouse.current);
            }
        }

        void Update()
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Hud);
            try { UpdateCore(); }
            finally { PerfSpikeTracker.EndScope(PerfScope.Hud, perfTok); }
        }

        void UpdateCore()
        {
            ConsumedWheelThisFrame = false;
            var kb = Keyboard.current;
            perfOverlay?.HandleInput(kb, EditingMenuText);
            var mouse = Mouse.current;
            var settings = GameSettings.Current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !StartupIntroVideo.IsPlaying)
            {
                if (chatPanel?.HandledEscapeThisFrame == true || chatPanel?.TryCloseInput() == true) { }
                else if (pingController?.CancelGesture() == true) { }
                else if (TryCloseTopTransientModalOnEscape()) { }
                else if (scoreboard?.Close() == true) { }
                else if (deathRecap?.Close() == true) { }
                else if (duelVoidMirror?.TryCloseOnEscape() == true) { }
                else if (victoryShown && !realMatchEnded && net != null && net.PreviewPodium) net.PreviewPodium = false;
                else if (!settingsMenu.HandleEscape()
                    && !(topBar?.ClosePopover() == true)
                    && !(hero?.ClosePopovers() == true)
                    && !(playerInput != null && playerInput.CancelStoryDrawingMode())
                    && !(playerInput != null && playerInput.TryCancelArmedOrder())
                    && !(playerInput != null && playerInput.TryClearInspect()))
                {
                    hero?.HideTooltip();
                    menu?.HideShowcaseTooltip();
                    settingsMenu.Show(true);
                }
            }
            else if (commandBook?.CanCloseByKeyNow == true && !EditingMenuText
                && settings.GetSlotBind(3).WasPressedThisFrame(kb, mouse))
            {
                GameAudioManager.PlayUiClick();
                commandBook.Close();
            }
            else if (triadRepairBook?.CanCloseByKeyNow == true && !EditingMenuText
                && settings.GetSlotBind(7).WasPressedThisFrame(kb, mouse))
            {
                GameAudioManager.PlayUiClick();
                triadRepairBook.Close();
            }
            else if (!settingsMenu.IsOpen && !EditingMenuText && !realMatchEnded && blackMarket?.IsOpen != true
                && qteTrialOverlay?.IsActive != true
                && net != null && net.CanPreview)
            {
                var matchMenuBind = settings.GetActionBind(ActionBinding.MatchMenu);
                if (matchMenuBind.WasPressedThisFrame(kb, mouse))
                {
                    if (matchMenuBind.UsesWheel) ConsumedWheelThisFrame = true;
                    menu.Show(!menu.IsOpen);
                }
            }
            settingsMenu.Update();

            if (net == null) return;
            var nm = net.Network;
            var world = net.Client?.World;
            var remote = net.Client?.RemoteWorld;
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            realMatchEnded = world != null && world.Rounds.Enabled && world.Rounds.MatchEnded;
            bool ownInVoidTrial = world != null && own != null && world.IsInVoidTrial(own);
            bool ownInMansionEvent = world != null && world.Rounds.TohnoMansionEvent.Active;
            bool minimalHud = world != null && own != null && world.HidesHud(own);
            bool sideCamHideHud = views != null && views.SideCamera.Active && views.SideCamera.HideHud;
            bool ownHeroHideAllHud = views != null && views.OwnHidesAllHud;
            bool tiltHideAllHud = views != null && views.GameplayCameraTilt.HideAllHud;
            bool hideHudChrome = minimalHud || sideCamHideHud || ownInVoidTrial || ownHeroHideAllHud || tiltHideAllHud;
            if (hideHudChrome) CloseTransientModals(closeBriefingPreview: true);
            bool allowSandboxDrawer = net.CanPreview;
            if (!allowSandboxDrawer && menu.IsOpen) menu.Show(false);
            menu.Update(hideToggle: hideHudChrome || realMatchEnded || !allowSandboxDrawer);
            bool lobbyOpen = menu?.LobbyShown == true;
            if (lobbyOpen) CloseTransientModals(except: talentTree?.IsPreviewMode == true ? talentTree : null, closeBriefingPreview: true);
            victoryShown = !lobbyOpen && world != null && (realMatchEnded || (net.CanPreview && net.PreviewPodium));
            bool prevCinematicHideHud = shownCinematicHideHud;
            bool cinematicHideHud = !lobbyOpen && !victoryShown && (sideCamHideHud || ownInVoidTrial || ownHeroHideAllHud || tiltHideAllHud);
            shownCinematicHideHud = cinematicHideHud;
            if (cinematicHideHud)
            {
                if (!prevCinematicHideHud && menu?.IsOpen == true) menu.Show(false);
                hero?.ClosePopovers();
                hero?.HideTooltip();
                if (scoreboard?.IsOpen == true) scoreboard.Close();
                deathRecap?.Close();
            }
            if (victoryShown)
            {
                CloseTransientModals(closeBriefingPreview: true);
                if (realMatchEnded && menu.IsOpen) menu.Show(false);
            }
            bool briefingActive = !lobbyOpen && world != null && world.IsEventBriefingPaused;
            if (briefingActive) CloseTransientModals(closeBriefingPreview: false);
            ApplyMinimalHud(hideHudChrome || victoryShown);
            pingController?.UpdateInput(SuppressCombatInput ? null : kb, mouse, blocked: LobbyBlocking || SuppressCombatInput || hideHudChrome || ownInMansionEvent);
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.SetMatchActive(net.Client != null);

            int connState = net.IsSoloSandbox ? 4
                : nm == null ? 0
                : nm.IsHostStarted ? (net.IsMultiplayerTestMode ? 6 : 3)
                : nm.ClientManager.Started ? (net.IsMultiplayerTestMode ? 5 : 2)
                : nm.ServerManager.Started ? 1
                : 0;
            int clientCount = (connState == 3 || connState == 6) ? nm.ServerManager.Clients.Count : 0;
            if (connState != shownConnectionState || clientCount != shownClientCount)
            {
                shownConnectionState = connState;
                shownClientCount = clientCount;
                connection.text = connState == 4 ? "ПОЛИГОН"
                    : connState == 6 ? $"ТЕСТ-МОД · {clientCount} ИГР."
                    : connState == 5 ? "ТЕСТ-МОД · В СЕТИ"
                    : connState == 3 ? $"HOST · {clientCount} ИГР."
                    : connState == 2 ? "ПОДКЛЮЧЕНО"
                    : connState == 1 ? "ПОДКЛЮЧЕНИЕ…"
                    : "НЕ В СЕТИ";
            }

            int speedHundredths = Mathf.RoundToInt(net.PreviewSpeed * 100f);
            if (speedHundredths != shownSpeedHundredths)
            {
                shownSpeedHundredths = speedHundredths;
                if (speedBadge != null)
                    speedBadge.text = speedHundredths == 100 ? "" : $"ПРОСМОТР  {net.PreviewSpeed:0.##}x";
                SyncSpeedBadge();
            }

            if (settings.ShowPerformanceStats && perfStats != null)
            {
                fpsFrames++;
                fpsTimer += Time.unscaledDeltaTime;
                if (fpsTimer >= 0.5f)
                {
                    int fps = Mathf.RoundToInt(fpsFrames / fpsTimer);
                    if (net.Client == null)
                    {
                        perfStats.text = $"FPS {fps}";
                    }
                    else
                    {
                        double pingMs = net.PingMs;
                        bool remoteClient = !net.Client.IsLocalHost && !net.IsHostAuthority;
                        if (remoteClient)
                        {
                            double delayMs = views != null ? views.RemoteDelayMs : 0d;
                            perfStats.text = $"FPS {fps}  ·  {pingMs:0} мс  ·  буф {delayMs:0} мс";
                        }
                        else
                        {
                            perfStats.text = $"FPS {fps}  ·  {pingMs:0} мс";
                        }
                    }
                    fpsFrames = 0;
                    fpsTimer = 0f;
                }
            }

            var possessedUnit = own != null ? world?.GetPossessedUnit(own) : null;
            var drivenVehicle = possessedUnit == null && own != null ? world?.GetDrivenVehicle(own) : null;
            var controlled = possessedUnit != null ? possessedUnit
                : drivenVehicle != null ? drivenVehicle
                : !minimalHud && playerInput != null && playerInput.ControllingCompanion && own != null ? world.GetControlledCompanion(own) ?? own
                : !minimalHud && playerInput != null && playerInput.ControllingMaster && own != null ? world.GetMaster(own) ?? own : own;
            Unit inspected = null;
            Simulation inspectedSim = world;
            bool inspectedVisible = true;
            int inspId = !minimalHud && playerInput != null ? playerInput.InspectedUnitId : -1;
            if (inspId >= 0 && world != null)
            {
                inspectedSim = remote ?? world;
                var cand = inspectedSim.GetUnit(inspId);
                if (cand != null)
                {
                    var visUnit = cand;
                    if (cand.Kind == UnitKind.Decoy && cand.Loadout == Loadouts.HeroDecoy)
                    {
                        var decoyOwner = inspectedSim.GetMasterTargetHero(cand);
                        if (decoyOwner != null)
                        {
                            inspected = decoyOwner;
                            if (!cand.IsAlive && decoyOwner.IsAlive)
                                visUnit = decoyOwner;
                        }
                        else
                        {
                            inspected = cand;
                        }
                    }
                    else
                    {
                        inspected = cand;
                    }
                    bool sameInspectedAlly = own != null && inspectedSim.AreAllies(visUnit, own);
                    bool hideInspectedAlly = sameInspectedAlly && visUnit.Id != own.Id
                        && visUnit.Id != inspectedSim.GetMaster(own)?.Id && inspectedSim.HidesOutOfSightAllies(own);
                    inspectedVisible = own == null || (sameInspectedAlly && !hideInspectedAlly) || inspectedSim.IsVisibleTo(visUnit, own);
                }
            }
            bool inspecting = inspected != null;
            bool canCommandInspected = inspecting && playerInput != null && playerInput.CanCommandInspected;
            var commandHero = canCommandInspected
                ? ((inspected.Kind == UnitKind.Hero ? inspected : inspectedSim?.GetHero(inspected)) ?? own)
                : own;
            var commandSim = canCommandInspected ? inspectedSim : world;
            var hudClassTarget = hudRootEl ?? root;
            bool fpMasterAllowed = settings.FirstPersonMaster && playerInput != null && playerInput.ControllingMaster && !playerInput.CanCommandInspected;
            bool triadArenaOwn = world != null && world.Rounds.Duel.IsTriadArena && own != null && (own.Team == 0 || own.Team == 1);
            var triadActorHero = triadArenaOwn && playerInput != null && playerInput.LocalTriadActorHeroId >= 0
                ? (world.GetUnit(playerInput.LocalTriadActorHeroId) ?? own)
                : commandHero;
            var triadRole = triadArenaOwn && playerInput != null ? playerInput.LocalTriadRole
                : (triadArenaOwn ? world.GetTriadRole(triadActorHero ?? own) : TriadRole.None);
            var triadDuelist = triadArenaOwn ? world.GetTriadControlledHero(triadActorHero ?? own) : null;
            var triadMaster = triadArenaOwn ? world.GetTriadControlledMaster(triadActorHero ?? own) : null;

            bool fpModeHud = !lobbyOpen && !victoryShown && !hideHudChrome && !triadArenaOwn
                && own != null && Simulation.HasFirstPersonMode(own)
                && (playerInput == null || (!playerInput.CanCommandInspected && !playerInput.ControllingCompanion))
                && (playerInput == null || !playerInput.ControllingMaster || settings.FirstPersonMaster);
            bool hideTopHud = views != null && views.GameplayCameraTilt.HideTopHud;
            HudChrome.SetClass(hudClassTarget, "lobby-open", lobbyOpen);
            HudChrome.SetClass(hudClassTarget, "podium-open", victoryShown);
            HudChrome.SetClass(hudClassTarget, "podium-ended", victoryShown && realMatchEnded);
            HudChrome.SetClass(hudClassTarget, "cinematic-hide-hud", cinematicHideHud);
            HudChrome.SetClass(hudClassTarget, "hide-top-hud", hideTopHud);
            HudChrome.SetClass(hudClassTarget, "fp-mode-hud", fpModeHud);
            HudChrome.SetClass(hudClassTarget, "fp-minimap-bottom", fpModeHud && settings.FirstPersonMinimapBottom);
            UpdateStoryDrawBanner(settings, !lobbyOpen && !victoryShown && !hideHudChrome);
            if (fpModeHud != shownFpModeHud)
            {
                shownFpModeHud = fpModeHud;
                dockLayoutDirty = true;
                shownDockLeft = shownDockWidth = shownDockHudWidth = shownDockMinLeft = float.NaN;
                if (fpModeHud && bottomDock != null)
                {
                    bottomDock.style.left = StyleKeyword.Null;
                    bottomDock.style.marginLeft = StyleKeyword.Null;
                }
            }
            UpdateRoundHud(world, own);
            UpdateSpectatorColorBar(world, own, hideBar: LobbyBlocking || hideHudChrome);
            podiumOverlay?.UpdateUi(world, own, victoryShown, realMatchEnded);
            pepsimanOverlay?.Update(world, own, suppressHud: LobbyBlocking || hideHudChrome || hideTopHud || victoryShown);
            angraOverlay?.Update(LobbyBlocking || victoryShown ? null : world);
            qteTrialOverlay?.Update(world, own, suppress: LobbyBlocking || victoryShown);
            standoffDuelOverlay?.Update(world, own, suppress: LobbyBlocking || victoryShown || qteTrialOverlay?.IsActive == true);
            localIllusionOverlay?.Update(world, own, suppress: LobbyBlocking || victoryShown || sideCamHideHud || qteTrialOverlay?.IsActive == true);
            mansionHeartbeatEdgeOverlay?.Update(world, own, suppress: LobbyBlocking || victoryShown || sideCamHideHud || qteTrialOverlay?.IsActive == true);
            if (qteTrialOverlay?.IsActive == true)
            {
                if (menu?.IsOpen == true) menu.Show(false);
                CloseTransientModals(closeBriefingPreview: true);
                if (scoreboard?.IsOpen == true) scoreboard.Close();
                deathRecap?.Close();
                hero?.ClosePopovers();
                hero?.HideTooltip();
            }
            bool suppressFpOverlay = LobbyBlocking || victoryShown || cinematicHideHud || SuppressCombatInput
                || qteTrialOverlay?.IsActive == true
                || (playerInput != null && (playerInput.CanCommandInspected || (playerInput.ControllingMaster && !settings.FirstPersonMaster)));
            int fpLockedTargetId = playerInput != null ? playerInput.FirstPersonLockedTargetId : -1;
            bool fpLockedInRange = playerInput != null && playerInput.FirstPersonLockedTargetInItemRange;
            var fpControlledMaster = fpMasterAllowed && own != null ? world?.GetMaster(own) : null;
            firstPersonOverlay?.Update(world, own, views, suppress: suppressFpOverlay, freeCursor: FreeCursorActive,
                lockedTargetId: fpLockedTargetId, lockedTargetInRange: fpLockedInRange,
                controlledMaster: fpControlledMaster);
            if (!LobbyBlocking && !hideHudChrome && !hideTopHud)
                topBar?.Update(world, remote, own, commandHero);
            else if (hideTopHud)
                topBar?.HideFloatingBanners();
            else
                topBar?.ClosePopover();
            bool illusionHideMinimap = views != null && views.IllusionCameraFocus.HideMinimap;
            bool mansionFinale = ownInMansionEvent && world.Rounds.TohnoMansionEvent.FinaleActive;
            bool triadHandsScopeHud = triadArenaOwn && triadRole == TriadRole.Hands
                && !LobbyBlocking && !victoryShown && !hideHudChrome && qteTrialOverlay?.IsActive != true;
            int triadTeamHud = triadActorHero != null ? triadActorHero.Team : (own != null ? own.Team : -1);
            bool triadHandsGunDamaged = triadHandsScopeHud && (triadTeamHud == 0 || triadTeamHud == 1)
                && world.Rounds.Duel.HasTriadMalfunction(triadTeamHud, TriadMalfunction.HandsGunDamaged);
            triadScopeOverlay?.Update(
                world,
                triadDuelist,
                views,
                active: triadHandsScopeHud,
                isTargetLocked: playerInput != null && playerInput.TriadHandsScopeTargetLocked,
                isFreeCursor: FreeCursorActive,
                zoomPercent: playerInput != null ? playerInput.TriadHandsScopeZoomPercent : 72f,
                isGunDamaged: triadHandsGunDamaged);
            minimap?.Update(world, remote, own, visible: !LobbyBlocking && !hideHudChrome && !ownInVoidTrial && !illusionHideMinimap && !mansionFinale && !triadHandsScopeHud);
            if (!StartupIntroVideo.IsPlaying && !LobbyBlocking && !EditingMenuText
                && !hideHudChrome && !cinematicHideHud && !realMatchEnded
                && qteTrialOverlay?.IsActive != true && own != null)
            {
                var shopBind = settings.GetActionBind(ActionBinding.Shop);
                if (settings.IsBindPressed(shopBind, kb, mouse))
                {
                    if (shopBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (inspecting && !canCommandInspected && playerInput != null && playerInput.TryClearInspect())
                        inspecting = false;
                    hero?.ToggleShop();
                }
                var quickBuyBind = settings.GetActionBind(ActionBinding.QuickBuy);
                if (settings.IsBindPressed(quickBuyBind, kb, mouse))
                {
                    if (quickBuyBind.UsesWheel) ConsumedWheelThisFrame = true;
                    hero?.TryQuickBuyHotkey();
                }
                for (int i = 0; i < GameSettings.ShopPinnedSlotCount; i++)
                {
                    var stickyBuyBind = settings.GetActionBind(GameSettings.GetStickyBuyAction(i));
                    if (settings.IsBindPressed(stickyBuyBind, kb, mouse))
                    {
                        if (stickyBuyBind.UsesWheel) ConsumedWheelThisFrame = true;
                        hero?.TryStickyBuyHotkey(i);
                    }
                }
            }
            bool inspectingEnemyInTriad = triadArenaOwn && inspecting && inspected != null && inspected.Team != own.Team;
            if (triadArenaOwn && !inspectingEnemyInTriad && triadDuelist != null)
            {
                var triadDisplayed = triadRole == TriadRole.Hands && playerInput != null && playerInput.ControllingMaster && triadMaster != null
                    ? triadMaster
                    : triadDuelist;
                hero.Update(world, triadDuelist, triadDisplayed,
                    suppressTooltip: LobbyBlocking || cinematicHideHud, inspecting: false, inspectedVisible: true,
                    canCommandInspected: false, triadArenaActive: true, triadRole: triadRole);
            }
            else
            {
                hero.Update(inspecting ? inspectedSim : world, own, inspecting ? inspected : controlled,
                    suppressTooltip: LobbyBlocking || cinematicHideHud, inspecting: inspecting, inspectedVisible: inspectedVisible,
                    canCommandInspected: canCommandInspected, triadArenaActive: triadArenaOwn, triadRole: triadRole);
            }
            HudChrome.SetDisplay(controlsPanel, settings.ShowControlsHint && !hero.IsShopOpen);
            blackMarket?.Update(commandSim, commandHero);
            duelMerchant?.Update(commandSim, commandHero);
            triadRolePanel?.Update(world, own, triadActorHero ?? commandHero, suppress: LobbyBlocking || hideHudChrome || victoryShown);
            duelVoidMirror?.Update(
                commandSim,
                commandHero,
                suppressed: LobbyBlocking || SuppressCombatInput || hideHudChrome || menu?.IsOpen == true
                    || scoreboard?.IsOpen == true || deathRecap?.IsOpen == true
                    || qteTrialOverlay?.IsActive == true || HasOpenHudPopover || victoryShown);
            eventBriefing?.Update(lobbyOpen ? null : world, own, suppressPreview: lobbyOpen || victoryShown || hideHudChrome);
            float perfWidth = perfStats != null && !float.IsNaN(perfStats.resolvedStyle.width) ? perfStats.resolvedStyle.width : 0f;
            eventEncyclopedia?.Update(
                hideTopLeftButton: lobbyOpen || victoryShown || hideHudChrome || briefingActive,
                drawerOpen: menu?.IsOpen == true,
                fpModeHud: fpModeHud,
                fpBottomMinimap: settings.FirstPersonMinimapBottom,
                perfStatsVisible: settings.ShowPerformanceStats,
                perfStatsWidth: perfWidth);
            shiroProjection?.Update(commandSim, commandHero, commandSim?.GetMaster(commandHero));
            contractPicker?.Update(commandSim, commandHero);
            strictRules?.Update(world, own, commandHero, suppressHud: lobbyOpen || victoryShown || hideHudChrome);
            commandBook?.Update(world, own, commandHero, suppressHud: lobbyOpen || victoryShown || hideHudChrome);
            triadRepairBook?.Update(world, triadActorHero ?? commandHero, triadRole, suppressHud: lobbyOpen || victoryShown || hideHudChrome);
            // Master route choice modal temporarily disabled while ShiroEvolution.RoutesEnabled == false (kept for future return).
            // masterRoute?.Update(commandSim, commandHero, suppressHud: lobbyOpen || victoryShown || hideHudChrome);
            talentTree?.Update(commandSim, commandHero, lobbyHidden: lobbyOpen);
            if (scoreboard != null)
            {
                scoreboard.SetMinimalHud(hideHudChrome);
                scoreboard.SetSuppressWorldChrome(victoryShown || ownInVoidTrial || ownHeroHideAllHud);
                scoreboard.SetDrawerOpen(menu?.IsOpen == true);
                scoreboard.SetFirstPersonHud(fpModeHud);
                bool blockScoreboardInput = SuppressCombatInput || ownInVoidTrial || ownHeroHideAllHud;
                scoreboard.Update(world, remote, own, blockScoreboardInput ? null : kb, blockScoreboardInput ? null : mouse, lobbyOpen || ownInVoidTrial || ownHeroHideAllHud, out bool sbWheel, commandHero);
                if (sbWheel) ConsumedWheelThisFrame = true;
            }
            deathRecap?.Update(
                world,
                own,
                suppress: LobbyBlocking || victoryShown || hideHudChrome || scoreboard?.IsOpen == true || (views != null && views.SuppressesDeathRecap),
                drawerOpen: menu?.IsOpen == true,
                fpTopMinimap: fpModeHud && !settings.FirstPersonMinimapBottom);
            bool inLobbyRoom = menu?.InConnectedRoom == true && menu.StageCameraActive;
            bool chatVisible = !settingsMenu.IsOpen
                && !hideHudChrome
                && qteTrialOverlay?.IsActive != true
                && ((!lobbyOpen && net.Client != null) || inLobbyRoom);
            bool canOpenChat = chatVisible
                && !StartupIntroVideo.IsPlaying
                && eventBriefing?.IsOpen != true
                && !AnyTransientModalOpen()
                && menu?.EditingText != true
                && settingsMenu?.EditingText != true;
            var chatMode = inLobbyRoom
                ? (net.CurrentLobbyPhase == LobbyPhase.PreMatch ? ChatPlacementMode.LobbyPreMatch : ChatPlacementMode.LobbyDraft)
                : victoryShown
                    ? ChatPlacementMode.Podium
                    : ChatPlacementMode.Match;
            bool chatWheel = false;
            if (chatPanel != null)
            {
                chatPanel.Update(
                    world,
                    own,
                    kb,
                    mouse,
                    visible: chatVisible,
                    canOpenInput: canOpenChat,
                    drawerOpen: menu?.IsOpen == true,
                    mode: chatMode,
                    out chatWheel);
            }
            if (chatWheel) ConsumedWheelThisFrame = true;
            AdjustBottomDockLayout();
        }

        void OnDockGeometryChanged(GeometryChangedEvent e)
        {
            if (Mathf.Abs(e.newRect.width - e.oldRect.width) > 0.5f
                || Mathf.Abs(e.newRect.height - e.oldRect.height) > 0.5f)
            {
                dockLayoutDirty = true;
            }
        }

        void AdjustBottomDockLayout()
        {
            if (bottomDock == null || root == null) return;
            if (shownFpModeHud)
            {
                if (bottomDock.style.left.keyword != StyleKeyword.Null)
                    bottomDock.style.left = StyleKeyword.Null;
                if (bottomDock.style.marginLeft.keyword != StyleKeyword.Null)
                    bottomDock.style.marginLeft = StyleKeyword.Null;
                return;
            }
            if (hudRootEl == null || hudRootEl.panel == null)
            {
                hudRootEl = root.Q("hud-root") ?? root;
                bottomDock.style.translate = new Translate(0f, 0f);
                shownDockLeft = shownDockWidth = shownDockHudWidth = shownDockMinLeft = float.NaN;
                dockLayoutDirty = true;
            }

            var mapEl = minimap?.Root;
            bool mapVisible = mapEl != null && mapEl.style.display != DisplayStyle.None;
            int sw = Screen.width, sh = Screen.height;
            var settings = GameSettings.Current;
            int styleKey = ((int)settings.UiStyle << 16) ^ Mathf.RoundToInt(settings.UiScale * 1000f);
            if (!dockLayoutDirty && !float.IsNaN(shownDockLeft)
                && sw == lastDockScreenW && sh == lastDockScreenH
                && styleKey == lastDockStyleKey && mapVisible == lastDockMapVisible)
                return;

            float hudW = hudRootEl.contentRect.width;
            float dockW = bottomDock.resolvedStyle.width;
            if (hudW <= 0f || dockW <= 0f || float.IsNaN(dockW)) return;

            dockLayoutDirty = false;
            lastDockScreenW = sw;
            lastDockScreenH = sh;
            lastDockStyleKey = styleKey;
            lastDockMapVisible = mapVisible;

            float minLeft = 16f;
            if (mapVisible)
            {
                float mapW = mapEl.resolvedStyle.width;
                if (!float.IsNaN(mapW) && mapW > 0f)
                    minLeft = Mathf.Max(minLeft, 16f + mapW + 12f);
            }

            // Yoga pixel-snaps left and right edges independently at fractional PanelSettings scales,
            // so changing style.left can shift resolvedStyle.width by ±1 physical pixel and cause a 60 Hz 1px loop.
            if (!float.IsNaN(shownDockLeft)
                && Mathf.Abs(hudW - shownDockHudWidth) < 0.5f
                && Mathf.Abs(minLeft - shownDockMinLeft) < 0.5f
                && Mathf.Abs(dockW - shownDockWidth) <= 2.0f)
                return;

            float centeredX = (hudW - dockW) * 0.5f;
            float maxLeft = Mathf.Max(16f, hudW - dockW - 16f);
            float targetX = Mathf.Round(centeredX < minLeft ? Mathf.Min(minLeft, maxLeft) : centeredX);
            shownDockHudWidth = hudW;
            shownDockMinLeft = minLeft;
            shownDockWidth = dockW;
            if (targetX != shownDockLeft)
            {
                shownDockLeft = targetX;
                bottomDock.style.left = targetX;
            }
        }

        void UpdateMapSky(Simulation world)
        {
            bool roundsEnabled = world != null && world.Rounds.Enabled;
            int roundNumber = roundsEnabled ? world.Rounds.RoundNumber : 0;
            if (!roundsEnabled) lastSkyRound = 0;

            bool forcedNight = world != null && world.IsNightForced;
            bool nightLightsDisabled = world != null && world.AreNightLightsDisabled;
            bool duelCavernSky = MapWorld.Current != null
                ? string.Equals(MapWorld.Current.ShownZone, MapWorld.DuelZone, System.StringComparison.Ordinal)
                : (roundsEnabled && world.Rounds.Duel.IsActive);
            bool mansionSky = MapWorld.Current != null
                && string.Equals(MapWorld.Current.ShownZone, MapWorld.MansionZone, System.StringComparison.Ordinal);
            bool voidMansionSky = mansionSky && views != null && views.VoidMansionModeActive;
            bool abandonedMansionSky = mansionSky && !voidMansionSky && world != null && world.Rounds.TohnoMansionEvent.Active;
            bool roundChanged = roundsEnabled && roundNumber > 0 && roundNumber != lastSkyRound;
            if (forcedNight != lastForcedNight || nightLightsDisabled != lastNightLightsDisabled || duelCavernSky != lastDuelCavernSky || mansionSky != lastMansionSky || voidMansionSky != lastVoidMansionSky || abandonedMansionSky != lastAbandonedMansionSky || roundChanged)
            {
                bool lightsOnlyChange = forcedNight == lastForcedNight && duelCavernSky == lastDuelCavernSky && mansionSky == lastMansionSky && voidMansionSky == lastVoidMansionSky && abandonedMansionSky == lastAbandonedMansionSky && !roundChanged && nightLightsDisabled != lastNightLightsDisabled;
                lastForcedNight = forcedNight;
                lastNightLightsDisabled = nightLightsDisabled;
                lastDuelCavernSky = duelCavernSky;
                lastMansionSky = mansionSky;
                lastVoidMansionSky = voidMansionSky;
                lastAbandonedMansionSky = abandonedMansionSky;
                if (roundNumber > 0) lastSkyRound = roundNumber;
                if (mapSky == null) mapSky = FindFirstObjectByType<MapSky>();
                if (mapSky != null)
                {
                    float lampScale = nightLightsDisabled ? 0f : (forcedNight ? 0.28f : 1f);
                    float lampFade = nightLightsDisabled ? 0.25f : 1.5f;
                    if (voidMansionSky)
                    {
                        mapSky.SetNightLampScale(0f, 0f);
                        mapSky.Apply("void_mansion", 0f);
                    }
                    else if (abandonedMansionSky)
                    {
                        mapSky.SetNightLampScale(0f, 0f);
                        mapSky.Apply("abandoned_mansion", 0f);
                    }
                    else if (mansionSky)
                    {
                        mapSky.SetNightLampScale(0f, 0.35f);
                        mapSky.Apply("mansion", 0.45f);
                    }
                    else if (duelCavernSky)
                    {
                        mapSky.SetNightLampScale(0f, 0.35f);
                        mapSky.Apply("cavern", 0.65f);
                    }
                    else if (lightsOnlyChange)
                    {
                        mapSky.SetNightLampScale(lampScale, lampFade);
                    }
                    else if (forcedNight)
                    {
                        mapSky.SetNightLampScale(lampScale, lampFade);
                        mapSky.Apply("night", 1.5f);
                    }
                    else if (roundsEnabled && lastSkyRound > 0)
                    {
                        mapSky.SetNightLampScale(lampScale, nightLightsDisabled ? 0.25f : 2f);
                        mapSky.Apply(MapSky.PresetForRound(lastSkyRound), 2f);
                    }
                    else
                    {
                        mapSky.SetNightLampScale(lampScale, lampFade);
                        mapSky.Apply("day", 1.5f);
                    }
                }
            }
        }

        void UpdateRoundHud(Simulation world, Unit own)
        {
            UpdateMapSky(world);
            if (world == null || !world.Rounds.Enabled)
            {
                long seconds = world != null ? (long)(world.Tick * (double)Simulation.TickDt) : 0;
                if (seconds != shownSeconds || shownRoundNumber != 0 || shownNoTimeLimit || shownMatchMode)
                {
                    shownSeconds = seconds;
                    shownRoundNumber = 0;
                    shownNoTimeLimit = false;
                    shownMatchMode = false;
                    clock.text = $"{seconds / 60}:{seconds % 60:00}";
                    if (roundLabel != null) roundLabel.text = "МАТЧ";
                    if (phaseLabel != null) phaseLabel.text = "ДУЭЛЬ";
                    HudChrome.SetDisplay(goalLabel, DisplayStyle.None);
                }
                HudChrome.SetDisplay(roundZoneBar, DisplayStyle.None);
                HudChrome.SetDisplay(roundCountdown, DisplayStyle.None);
                HideOvertimeWick();
                shownZoneMode = -1;
                shownZoneActSec = -1;
                shownOvertimeActive = false;
                shownOvertimePct = -1;
                shownOvertimeGraceTenths = -1;
                shownMansionFireMeters = -1;
                shownGoalKind = -1;
                shownMansionGoalSec = -1;
                if (shownPhaseFireStyle && phaseLabel != null)
                {
                    shownPhaseFireStyle = false;
                    phaseLabel.style.color = StyleKeyword.Null;
                }
                if (shownGoalColorMode != 0 && goalLabel != null)
                {
                    shownGoalColorMode = 0;
                    goalLabel.style.color = StyleKeyword.Null;
                }
                if (shownGoalWrap && goalLabel != null)
                {
                    shownGoalWrap = false;
                    goalLabel.style.whiteSpace = StyleKeyword.Null;
                }
                return;
            }

            var rounds = world.Rounds;
            var duel = rounds.Duel;
            var mansion = rounds.TohnoMansionEvent;
            bool mansionActive = mansion.Active;
            bool mansionFire = mansionActive && mansion.FireActive && !rounds.InBuyPhase;
            int ownTeam = own != null ? own.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);

            if (duel.IsActive)
                lastActiveDuelWasTriad = duel.IsTriad;

            if (duel.ResultSeq != seenDuelResultSeq)
            {
                bool firstSeen = seenDuelResultSeq == 0 && rounds.RoundNumber == 0;
                seenDuelResultSeq = duel.ResultSeq;
                if (!firstSeen && duel.ResultSeq != 0)
                {
                    var winUnit = duel.LastWinnerDuelistId >= 0 ? world.GetUnit(duel.LastWinnerDuelistId) : null;
                    string winName = winUnit != null ? (HeroVisual.For(winUnit.Loadout).Name ?? winUnit.Loadout) : null;
                    duelResultBannerText = !string.IsNullOrEmpty(winName)
                        ? (lastActiveDuelWasTriad
                            ? $"ПОБЕДА ТРИУМВИРАТА: {winName.ToUpperInvariant()} · +1 ЖЁЛТЫЙ ТАЛАНТ"
                            : $"ПОБЕДИТЕЛЬ ДУЭЛИ: {winName.ToUpperInvariant()} · +1 ЖЁЛТЫЙ ТАЛАНТ")
                        : "ДУЭЛЬ ЗАВЕРШИЛАСЬ ВНИЧЬЮ";
                    duelResultBannerUntil = Time.unscaledTime + 5.5f;
                    lastActiveDuelWasTriad = false;
                }
            }

            int phaseKind = world.IsEventBriefingPaused ? 9
                : world.Paused ? 3
                : rounds.MatchEnded ? 2
                : duel.IsSelection ? (duel.IsTriad ? 13 : 5)
                : duel.IsIntro ? (duel.IsTriad ? 14 : 8)
                : duel.IsVoidEscapeHold ? 12
                : duel.IsFighting ? (rounds.OvertimeActive ? (duel.IsTriad ? 16 : 7) : (duel.IsTriad ? 15 : 6))
                : rounds.InBuyPhase ? 1
                : mansionActive ? (mansion.FireActive ? 11 : 10)
                : rounds.OvertimeActive ? 4 : 0;
            if (rounds.RoundNumber != shownRoundNumber || phaseKind != shownPhaseKind || !shownMatchMode)
            {
                shownRoundNumber = rounds.RoundNumber;
                shownPhaseKind = phaseKind;
                shownMatchMode = true;
                if (roundLabel != null) roundLabel.text = $"РАУНД {rounds.RoundNumber}";
                if (phaseLabel != null)
                {
                    phaseLabel.text = phaseKind == 9 ? "ИВЕНТ · БРИФИНГ"
                        : phaseKind == 3 ? "ПАУЗА"
                        : phaseKind == 2 ? "КОНЕЦ МАТЧА"
                        : phaseKind == 13 ? "ТРИУМВИРАТ · РОЛИ"
                        : phaseKind == 14 ? "ТРИУМВИРАТ · СТАРТ"
                        : phaseKind == 15 ? "ТРИУМВИРАТ 3 В 1"
                        : phaseKind == 16 ? "ТРИУМВИРАТ · ОВЕРТАЙМ"
                        : phaseKind == 5 ? "ДУЭЛЬ · ВЫБОР"
                        : phaseKind == 8 ? "ДУЭЛЬ · СТАРТ"
                        : phaseKind == 12 ? "ДУЭЛЬ · ФИНАЛ"
                        : phaseKind == 6 ? "ДУЭЛЬ 1×1"
                        : phaseKind == 7 ? "ДУЭЛЬ · ОВЕРТАЙМ"
                        : phaseKind == 1 ? "ЗАКУПКА"
                        : phaseKind == 10 ? "ПОМЕСТЬЕ ТОНО · ФФА"
                        : phaseKind == 11 ? "ПОМЕСТЬЕ В ОГНЕ · ФФА"
                        : phaseKind == 4 ? "ОВЕРТАЙМ"
                        : "БОЙ";
                }
            }

            bool phaseFireStyle = phaseKind == 11;
            if (phaseFireStyle != shownPhaseFireStyle && phaseLabel != null)
            {
                shownPhaseFireStyle = phaseFireStyle;
                phaseLabel.style.color = phaseFireStyle
                    ? new StyleColor(new Color(1f, 0.44f, 0.34f, 1f))
                    : StyleKeyword.Null;
            }

            if (goalLabel != null)
            {
                if (mansionActive != shownGoalWrap)
                {
                    shownGoalWrap = mansionActive;
                    goalLabel.style.whiteSpace = mansionActive ? new StyleEnum<WhiteSpace>(WhiteSpace.Normal) : StyleKeyword.Null;
                }

                int goalKind;
                int goalColorMode = 0;
                long fireRemSec = -1;
                if (mansionActive)
                {
                    if (rounds.InBuyPhase)
                    {
                        goalKind = 2;
                    }
                    else if (!mansion.FireActive)
                    {
                        fireRemSec = Mathf.CeilToInt(Mathf.Max(0f, rounds.Remaining));
                        if (fireRemSec <= 15)
                        {
                            goalKind = 7;
                            goalColorMode = 3;
                        }
                        else
                        {
                            goalKind = 1;
                        }
                    }
                    else if (own != null && own.IsAlive)
                    {
                        float distSq = System.Numerics.Vector2.DistanceSquared(own.Position, mansion.SafeZoneCenter);
                        bool outside = mansion.SafeZoneRadius <= 1f || distSq > mansion.SafeZoneRadius * mansion.SafeZoneRadius;
                        if (outside)
                        {
                            goalKind = 3;
                            goalColorMode = 1;
                        }
                        else if (distSq <= TohnoMansionEventState.FireMinRadius * TohnoMansionEventState.FireMinRadius)
                        {
                            goalKind = 4;
                            goalColorMode = 2;
                        }
                        else
                        {
                            goalKind = 5;
                            goalColorMode = 3;
                        }
                    }
                    else
                    {
                        goalKind = 5;
                        goalColorMode = 3;
                    }
                }
                else
                {
                    goalKind = duel.IsVoidEscapeHold ? 8 : (duel.IsActive ? 6 : 0);
                }

                bool ownIsMansionTrigger = mansionActive && own != null && own.Id == mansion.TriggerUnitId;
                int chanceTenths = ownIsMansionTrigger ? Mathf.RoundToInt(Mathf.Clamp(mansion.RolledChancePercent, 0f, 100f) * 10f) : 0;
                int goalKey = goalKind + (ownIsMansionTrigger ? 100 + chanceTenths * 1000 : 0);
                if (goalKey != shownGoalKind || ((goalKind == 1 || goalKind == 7) && fireRemSec != shownMansionGoalSec))
                {
                    shownGoalKind = goalKey;
                    shownMansionGoalSec = fireRemSec;
                    string chanceStr = (chanceTenths % 10 == 0)
                        ? $"{chanceTenths / 10}%"
                        : $"{(chanceTenths * 0.1f):0.#}%";
                    string ffaHint = ownIsMansionTrigger ? $"ШАНС САЦУ {chanceStr} (+5%/УБ.)" : "ВСЕ ПРОТИВ ВСЕХ · ОСТАНОВИ ТОНО";
                    goalLabel.text = goalKind == 1 ? $"{ffaHint} · ПОЖАР {fireRemSec / 60:00}:{fireRemSec % 60:00}"
                        : goalKind == 7 ? $"ОСОБНЯК ГОРИТ · {fireRemSec / 60:00}:{fireRemSec % 60:00}"
                        : goalKind == 2 ? $"Поместье Тоно (ФФА) · {ffaHint}"
                        : goalKind == 3 ? "ВНЕ БЕЗОПАСНОГО КРУГА — ГОРЕНИЕ!"
                        : goalKind == 4 ? (ownIsMansionTrigger ? $"В БЕЗОПАСНОМ КРУГЕ · САЦУ {chanceStr}" : "В БЕЗОПАСНОМ КРУГЕ · ФФА")
                        : goalKind == 5 ? "СЛЕДУЙ ПО СТРЕЛКЕ К БЕЗОПАСНОМУ КРУГУ"
                        : goalKind == 8 ? "Завершение раунда"
                        : goalKind == 6 ? "+1 жёлтый талант"
                        : $"победа — {RoundState.RoundWinTarget} очков";
                }
                if (goalColorMode != shownGoalColorMode)
                {
                    shownGoalColorMode = goalColorMode;
                    goalLabel.style.color = goalColorMode == 1 ? new StyleColor(new Color(1f, 0.36f, 0.32f, 1f))
                        : goalColorMode == 2 ? new StyleColor(new Color(0.68f, 0.94f, 0.76f, 1f))
                        : goalColorMode == 3 ? new StyleColor(new Color(1f, 0.80f, 0.46f, 1f))
                        : StyleKeyword.Null;
                }
                HudChrome.SetDisplay(goalLabel, DisplayStyle.Flex);
            }

            bool inOvertime = !rounds.InBuyPhase && !duel.IsIntro && !duel.IsVoidEscapeHold && !rounds.NoTimeLimit && !mansionActive && rounds.OvertimeActive;
            long remSec = duel.IsSelection
                ? Mathf.CeilToInt(Mathf.Max(0f, duel.SelectionRemaining))
                : duel.IsIntro
                    ? Mathf.CeilToInt(Mathf.Max(0f, duel.IntroRemaining))
                : duel.IsVoidEscapeHold
                    ? Mathf.CeilToInt(Mathf.Max(0f, duel.VoidHoldRemaining))
                : rounds.InBuyPhase
                    ? Mathf.CeilToInt(Mathf.Max(0f, rounds.BuyTimeRemaining))
                    : rounds.NoTimeLimit ? -2
                    : inOvertime ? Mathf.FloorToInt(Mathf.Max(0f, rounds.OvertimeElapsed))
                    : Mathf.CeilToInt(Mathf.Max(0f, rounds.Remaining));
            bool clockGlitch = LocalIllusionOverlay.IsClockGlitchActive;
            if (mansionFire)
            {
                int safeMeters = Mathf.CeilToInt(Mathf.Max(0f, mansion.SafeZoneRadius * 0.01f));
                if (safeMeters != shownMansionFireMeters || clockGlitch != shownClockGlitch)
                {
                    shownMansionFireMeters = safeMeters;
                    shownSeconds = -999;
                    shownClockGlitch = clockGlitch;
                    clock.text = clockGlitch ? "17:17" : $"{safeMeters} м";
                }
            }
            else
            {
                if (shownMansionFireMeters != -1) shownMansionFireMeters = -1;
                if (remSec != shownSeconds || rounds.NoTimeLimit != shownNoTimeLimit || inOvertime != shownOvertimeActive || clockGlitch != shownClockGlitch)
                {
                    shownSeconds = remSec;
                    shownNoTimeLimit = rounds.NoTimeLimit;
                    shownOvertimeActive = inOvertime;
                    shownClockGlitch = clockGlitch;
                    clock.text = clockGlitch ? "17:17"
                        : !rounds.InBuyPhase && !duel.IsSelection && !duel.IsIntro && !duel.IsVoidEscapeHold && rounds.NoTimeLimit ? "∞"
                        : inOvertime ? $"+{remSec / 60}:{remSec % 60:00}"
                        : $"{remSec / 60}:{remSec % 60:00}";
                }
            }

            UpdateRoundZoneBar(rounds, ownTeam);

            if (roundCountdown != null)
            {
                if (rounds.TryGetActiveDefeatCountdown(out int losingTeam, out float defeatRem))
                {
                    int sec = Mathf.Max(1, Mathf.CeilToInt(defeatRem));
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.Flex);
                    HudChrome.SetClass(roundCountdown, "overtime", false);
                    HideOvertimeWick();
                    if (sec != shownDefeatSec || losingTeam != shownDefeatTeam || shownOvertimePct >= 0 || shownDuelBannerKind != 0)
                    {
                        shownDefeatSec = sec;
                        shownDefeatTeam = losingTeam;
                        shownOvertimePct = -1;
                        shownOvertimeGraceTenths = -1;
                        ResetDuelBannerCache();
                        roundCountdown.text = losingTeam == 0 ? $"ПОРАЖЕНИЕ СИНИХ: {sec}" : $"ПОРАЖЕНИЕ КРАСНЫХ: {sec}";
                    }
                }
                else if (rounds.OvertimeActive && rounds.Active && !rounds.MatchEnded)
                {
                    int bonusPct = rounds.OvertimeDamageBonusPercent;
                    bool burning = rounds.IsOvertimeGraceBurning;
                    int maxTenths = Mathf.CeilToInt(RoundState.OvertimeGraceDuration * 10f);
                    int graceTenths = burning ? Mathf.Clamp(Mathf.CeilToInt(rounds.OvertimeGraceRemaining * 10f), 0, maxTenths) : -1;
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.Flex);
                    HudChrome.SetClass(roundCountdown, "overtime", true);
                    HudChrome.SetClass(roundCountdown, "overtime-burning", burning);
                    if (burning)
                    {
                        HudChrome.SetDisplay(overtimeWick, DisplayStyle.Flex);
                        int halfPct = Mathf.Clamp(Mathf.RoundToInt(rounds.OvertimeGraceFraction * 200f), 0, 200);
                        if (overtimeWickFill != null)
                        {
                            if (halfPct != shownOvertimeWickHalfPct)
                            {
                                shownOvertimeWickHalfPct = halfPct;
                                overtimeWickFill.style.width = Length.Percent(halfPct * 0.5f);
                            }
                            HudChrome.SetClass(overtimeWickFill, "urgent", rounds.OvertimeGraceRemaining <= 1.25f);
                        }
                    }
                    else
                    {
                        HideOvertimeWick();
                    }
                    if (bonusPct != shownOvertimePct || graceTenths != shownOvertimeGraceTenths || shownDefeatSec >= 0 || shownDuelBannerKind != 0)
                    {
                        shownOvertimePct = bonusPct;
                        shownOvertimeGraceTenths = graceTenths;
                        shownDefeatSec = -1;
                        ResetDuelBannerCache();
                        if (burning)
                        {
                            string timerText = (graceTenths * 0.1f).ToString("0.0");
                            roundCountdown.text = bonusPct > 0
                                ? $"ОВЕРТАЙМ · {timerText} с · УРОН +{bonusPct}%"
                                : $"ОВЕРТАЙМ · {timerText} с";
                        }
                        else
                        {
                            roundCountdown.text = bonusPct > 0
                                ? $"ОВЕРТАЙМ · УРОН +{bonusPct}%"
                                : "ОВЕРТАЙМ · КОНТЕСТ ЗОНЫ";
                        }
                    }
                }
                else if (duel.IsSelection && rounds.Active && !rounds.MatchEnded)
                {
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.Flex);
                    HudChrome.SetClass(roundCountdown, "overtime", true);
                    HideOvertimeWick();
                    int selOwnTeam = own != null ? own.Team : -1;
                    int selRound = own == null ? rounds.RoundNumber : 0;
                    int selC0 = own == null ? duel.Candidate0Id : duel.CandidateOf(own.Team);
                    int selC1 = own == null ? duel.Candidate1Id : -1;
                    string selL0 = selC0 >= 0 ? world.GetUnit(selC0)?.Loadout : null;
                    string selL1 = selC1 >= 0 ? world.GetUnit(selC1)?.Loadout : null;
                    if (shownDuelBannerKind != 1
                        || shownDefeatSec >= 0 || shownOvertimePct >= 0
                        || shownDuelSelOwnTeam != selOwnTeam
                        || shownDuelSelRound != selRound
                        || shownDuelSelCand0 != selC0
                        || shownDuelSelCand1 != selC1
                        || !string.Equals(shownDuelSelLoadout0, selL0, System.StringComparison.Ordinal)
                        || !string.Equals(shownDuelSelLoadout1, selL1, System.StringComparison.Ordinal))
                    {
                        shownDefeatSec = -1;
                        shownOvertimePct = -1;
                        shownOvertimeGraceTenths = -1;
                        shownDuelIntrusionTenths = -1;
                        shownDuelBannerKind = 1;
                        shownDuelSelOwnTeam = selOwnTeam;
                        shownDuelSelRound = selRound;
                        shownDuelSelCand0 = selC0;
                        shownDuelSelCand1 = selC1;
                        shownDuelSelLoadout0 = selL0;
                        shownDuelSelLoadout1 = selL1;
                        string banner = BuildDuelSelectionBanner(world, own);
                        if (banner != shownDuelBannerText)
                        {
                            shownDuelBannerText = banner;
                            roundCountdown.text = banner;
                        }
                    }
                }
                else if (duel.IsIntro && rounds.Active && !rounds.MatchEnded)
                {
                    // Handled cleanly by ScoreboardPanel's "ДУЭЛЬ 1×1 · СТАРТ ЧЕРЕЗ X с" banner (matching Buy Phase).
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.None);
                    HudChrome.SetClass(roundCountdown, "overtime", false);
                    HideOvertimeWick();
                    shownDefeatSec = -1;
                    shownOvertimePct = -1;
                    shownOvertimeGraceTenths = -1;
                    ResetDuelBannerCache();
                }
                else if (scoreboard != null && scoreboard.IsBannerActive)
                {
                    // Never overlap ScoreboardPanel center banners (e.g. "ДУЭЛЬ 1×1 — БОЙ!" or round-end banner).
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.None);
                    HudChrome.SetClass(roundCountdown, "overtime", false);
                    HideOvertimeWick();
                    shownDefeatSec = -1;
                    shownOvertimePct = -1;
                    shownOvertimeGraceTenths = -1;
                    ResetDuelBannerCache();
                }
                else if (duel.IsFighting && rounds.Active && !rounds.MatchEnded)
                {
                    HideOvertimeWick();
                    var intr = own != null ? DuelIntrusionModifier.Of(own) : null;
                    if (intr != null)
                    {
                        HudChrome.SetDisplay(roundCountdown, DisplayStyle.Flex);
                        HudChrome.SetClass(roundCountdown, "overtime", true);
                        int tenths = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0.1f, intr.Remaining) * 10f));
                        if (shownDuelBannerKind != 2 || shownDuelIntrusionTenths != tenths || shownDefeatSec >= 0 || shownOvertimePct >= 0)
                        {
                            shownDefeatSec = -1;
                            shownOvertimePct = -1;
                            shownOvertimeGraceTenths = -1;
                            shownDuelBannerKind = 2;
                            shownDuelIntrusionTenths = tenths;
                            string banner = BuildDuelFightBanner(tenths);
                            if (banner != shownDuelBannerText)
                            {
                                shownDuelBannerText = banner;
                                roundCountdown.text = banner;
                            }
                        }
                    }
                    else
                    {
                        HudChrome.SetDisplay(roundCountdown, DisplayStyle.None);
                        HudChrome.SetClass(roundCountdown, "overtime", false);
                        shownDefeatSec = -1;
                        shownOvertimePct = -1;
                        shownOvertimeGraceTenths = -1;
                        ResetDuelBannerCache();
                    }
                }
                else if (!string.IsNullOrEmpty(duelResultBannerText) && Time.unscaledTime < duelResultBannerUntil)
                {
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.Flex);
                    HudChrome.SetClass(roundCountdown, "overtime", true);
                    HideOvertimeWick();
                    if (shownDuelBannerKind != 3 || duelResultBannerText != shownDuelBannerText || shownDefeatSec >= 0 || shownOvertimePct >= 0)
                    {
                        shownDefeatSec = -1;
                        shownOvertimePct = -1;
                        shownOvertimeGraceTenths = -1;
                        shownDuelIntrusionTenths = -1;
                        shownDuelBannerKind = 3;
                        shownDuelBannerText = duelResultBannerText;
                        roundCountdown.text = duelResultBannerText;
                    }
                }
                else
                {
                    HudChrome.SetDisplay(roundCountdown, DisplayStyle.None);
                    HudChrome.SetClass(roundCountdown, "overtime", false);
                    HideOvertimeWick();
                    shownDefeatSec = -1;
                    shownOvertimePct = -1;
                    shownOvertimeGraceTenths = -1;
                    ResetDuelBannerCache();
                }
            }
        }

        void HideOvertimeWick()
        {
            HudChrome.SetClass(roundCountdown, "overtime-burning", false);
            HudChrome.SetDisplay(overtimeWick, DisplayStyle.None);
            shownOvertimeWickHalfPct = -1;
        }

        void ResetDuelBannerCache()
        {
            shownDuelBannerKind = 0;
            shownDuelBannerText = null;
            shownDuelSelRound = -1;
            shownDuelSelOwnTeam = -2;
            shownDuelSelCand0 = -2;
            shownDuelSelCand1 = -2;
            shownDuelSelLoadout0 = null;
            shownDuelSelLoadout1 = null;
            shownDuelIntrusionTenths = -1;
        }

        static string DuelHeroLabel(Simulation world, int unitId)
        {
            if (unitId < 0 || world == null) return null;
            var u = world.GetUnit(unitId);
            if (u == null) return null;
            var vis = HeroVisual.For(u.Loadout);
            return (vis.ShortName ?? vis.Name ?? u.Loadout ?? "ГЕРОЙ").ToUpperInvariant();
        }

        static string BuildDuelSelectionBanner(Simulation world, Unit own)
        {
            var duel = world.Rounds.Duel;
            if (own == null)
            {
                string c0 = DuelHeroLabel(world, duel.Candidate0Id) ?? "СЛУЧАЙНО";
                string c1 = DuelHeroLabel(world, duel.Candidate1Id) ?? "СЛУЧАЙНО";
                return duel.IsTriad
                    ? $"ТРИУМВИРАТ {world.Rounds.RoundNumber} РАУНДА · СИНИЕ: {c0}  ·  КРАСНЫЕ: {c1}"
                    : $"ДУЭЛЬ {world.Rounds.RoundNumber} РАУНДА · СИНИЕ: {c0}  ·  КРАСНЫЕ: {c1}";
            }
            string cand = DuelHeroLabel(world, duel.CandidateOf(own.Team));
            if (duel.IsTriad)
            {
                return !string.IsNullOrEmpty(cand)
                    ? $"ТРИУМВИРАТ · НА ПЕЧАТИ: {cand}"
                    : "ТРИУМВИРАТ · ВЫБЕРИТЕ РОЛЬ И ВСТАНЬТЕ НА ПЕЧАТЬ ВХОДА";
            }
            return !string.IsNullOrEmpty(cand)
                ? $"НА ПЕЧАТИ: {cand}"
                : "ВСТАНЬТЕ НА ПЕЧАТЬ ВХОДА (ИНАЧЕ СЛУЧАЙНЫЙ ВЫБОР)";
        }

        static string BuildDuelFightBanner(int remainingTenths) =>
            $"ВРЫВ НА АРЕНУ! ОСТАЛОСЬ {HudFormat.Tenth(remainingTenths * 0.1f)} С";

        void LateUpdate()
        {
            Simulation world = null;
            bool inLobby = menu?.LobbyShown == true;
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Hud);
            try
            {
                if (root?.panel == null || bars == null)
                {
                    cursorIllusions.Clear();
                    phantomSounds.Stop();
                    return;
                }
                var mainCam = HudChrome.MainCamera;
                // Always release inactive 3D stages before activating another so camera FOV/pose handoffs never capture an overridden stage camera.
                bool menuStageActive = menu != null && menu.StageCameraActive;
                if (!victoryShown) podiumOverlay?.UpdateStage(mainCam, views, false);
                if (!menuStageActive) menu?.UpdateStage(mainCam);
                if (menuStageActive) menu?.UpdateStage(mainCam);
                if (victoryShown) podiumOverlay?.UpdateStage(mainCam, views, true);
                if (mapSky == null) mapSky = FindFirstObjectByType<MapSky>();
                bool winterMap = net != null && net.ActiveMapTheme == FuyukiMapTheme.Winter;
                FuyukiWinterTheme.Sync(MapWorld.Current, mapSky, winterMap, Time.unscaledDeltaTime,
                    allowSnowParticles: !StartupIntroVideo.SuppressBackgroundWork);
                world = net != null ? net.Client?.World : null;
                var remote = net != null ? net.Client?.RemoteWorld : null;
                var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
                var controlled = playerInput != null && playerInput.ControllingCompanion && own != null
                    ? world.GetControlledCompanion(own) ?? own
                    : (playerInput != null && playerInput.ControllingMaster && own != null ? world.GetMaster(own) ?? own : own);
                var viewer = inLobby || victoryShown ? null : own;
                phantomSounds.Update(gameObject, world, viewer);
                bars.Update(root.panel, world, remote, own, views, controlled, lobbyHidden: inLobby || victoryShown || shownCinematicHideHud);
                sakuraCorpsePrompts?.Update(root.panel, mainCam, world, own, views, hidden: inLobby || victoryShown || shownCinematicHideHud || shownMinimalHud);
                firstPersonOverlay?.RefreshTargetLockProjection(world, views);
                ProjectWorldOverlays(world, remote, own);
                pingController?.UpdateAndProject(mainCam, world, remote, own, hideWorld: LobbyBlocking || victoryShown || shownMinimalHud || shownCinematicHideHud || (world != null && world.Rounds.TohnoMansionEvent.Active));
                UpdateScreenFlash();
                cutInOverlay?.Update(inLobby || victoryShown);
                UpdateMemeFlash();
                UpdateGlassShatter();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.Hud, perfTok);
                perfOverlay?.EndFrame(net, world, inLobby);
            }
        }

        static AudioSource CreateFallback2DSource(GameObject host)
        {
            var src = host.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            return src;
        }
    }
}
