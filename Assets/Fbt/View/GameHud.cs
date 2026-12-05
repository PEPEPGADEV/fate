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
        const int MaxGroundClicks = 8;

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
        PanelSettings runtimePanelSettings;
        UnitViews views;
        PlayerInput playerInput;
        VisualElement root, hudRootEl, duelHeader, sessionBar, controlsPanel, worldOverlay, screenFlash, roundZoneBar, matchVictory, bottomDock;
        Label clock, roundLabel, phaseLabel, goalLabel, zoneAlly, zoneEnemy, roundCountdown, victoryTitle, victoryScore;
        Label connection, speedBadge, perfStats, controlsAbilities, controlsAttack, controlsSwitch;
        DuelTopBar topBar;
        HudMinimap minimap;
        MatchMenu menu;
        SettingsMenu settingsMenu;
        HeroPanel hero;
        BlackMarketPanel blackMarket;
        ShiroProjectionPanel shiroProjection;
        TalentTreePanel talentTree;
        ScoreboardPanel scoreboard;
        UnitBars bars;
        MapSky mapSky;

        long shownSeconds = -1;
        int shownConnectionState = -1, shownClientCount = -1, shownSpeedHundredths = -1;
        int lastSkyRound, shownRoundNumber = -1, shownPhaseKind = -1, shownZonePctAlly = -1, shownZonePctEnemy = -1;
        int shownDefeatSec = -1, shownDefeatTeam = -1, shownZoneOwnTeam = -1;
        bool shownNoTimeLimit, shownZoneContested, victoryShown, shownMatchMode, shownMinimalHud;
        float shownDockLeft = float.NaN;
        float fpsTimer;
        int fpsFrames;

        readonly List<System.Numerics.Vector2> dashRouteSimPoints = new List<System.Numerics.Vector2>();
        readonly List<Vector2> projectedRoutePoints = new List<Vector2>();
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
            worldOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            worldOverlay.StretchToParentSize();
            worldOverlay.style.overflow = Overflow.Hidden;
            worldOverlay.generateVisualContent += DrawWorldOverlay;
            hudRoot.Insert(0, worldOverlay);

            screenFlash = new VisualElement { pickingMode = PickingMode.Ignore };
            screenFlash.StretchToParentSize();
            screenFlash.style.display = DisplayStyle.None;
            hudRoot.Insert(1, screenFlash);
            activeHud = this;

            duelHeader = root.Q("duel-header");
            sessionBar = root.Q(className: "session");
            shownMinimalHud = false;
            clock = root.Q<Label>("clock");
            roundLabel = root.Q<Label>("round-label");
            phaseLabel = root.Q<Label>("phase-label");
            goalLabel = root.Q<Label>("goal-label");
            roundZoneBar = root.Q("round-zone-bar");
            zoneAlly = root.Q<Label>("zone-ally");
            zoneEnemy = root.Q<Label>("zone-enemy");
            roundCountdown = root.Q<Label>("round-countdown");
            matchVictory = root.Q("match-victory");
            victoryTitle = root.Q<Label>("victory-title");
            victoryScore = root.Q<Label>("victory-score");
            connection = root.Q<Label>("connection");
            speedBadge = root.Q<Label>("speed-badge");
            perfStats = root.Q<Label>("perf-stats");
            controlsPanel = root.Q("controls-panel");
            controlsAbilities = root.Q<Label>("controls-abilities");
            controlsAttack = root.Q<Label>("controls-attack");
            controlsSwitch = root.Q<Label>("controls-switch");
            bottomDock = root.Q("bottom-dock");

            ChamferFrame.Attach(root.Q("duel-frame"), cut: 12f, border: HudTheme.FrameEdge, accent: HudTheme.Gold, shadow: 5f, sheen: 0.07f);

            var settings = GameSettings.Current;
            settings.ApplyAudio(Application.isFocused);
            settings.ApplyVideo(Camera.main, applyResolution: !Application.isEditor);

            settingsMenu = new SettingsMenu(root, settings, Camera.main);
            topBar = new DuelTopBar(root, net, playerInput);
            minimap = new HudMinimap(root, net, playerInput, simPos => ShowGroundClick(simPos, GroundClickKind.Move, 1f));
            talentTree = new TalentTreePanel(root, net);
            void ToggleTalentTreePanel()
            {
                if (talentTree == null) return;
                if (!talentTree.IsOpen) { blackMarket?.Close(); shiroProjection?.Close(); hero?.ClosePopovers(); hero?.HideTooltip(); }
                talentTree.Toggle();
            }
            bool IsTalentTreeOpen() => talentTree?.IsOpen == true;

            menu = new MatchMenu(root, net, views, () =>
            {
                hero?.HideTooltip();
                settingsMenu.Show(true);
            }, playerInput, openTalentPreview: loadout =>
            {
                hero?.HideTooltip();
                talentTree?.OpenPreview(loadout);
            }, toggleTalentTree: ToggleTalentTreePanel, isTalentTreeOpen: IsTalentTreeOpen);
            if (bmThemeSource == null)
            {
                bmThemeSource = gameObject.AddComponent<AudioSource>();
                bmThemeSource.spatialBlend = 0f;
                bmThemeSource.playOnAwake = false;
            }
            if (bmSfxSource == null)
            {
                bmSfxSource = gameObject.AddComponent<AudioSource>();
                bmSfxSource.spatialBlend = 0f;
                bmSfxSource.playOnAwake = false;
            }
            blackMarket = new BlackMarketPanel(root, net, bmThemeSource, bmSfxSource);
            shiroProjection = new ShiroProjectionPanel(root, net, (abilityIndex, item) => playerInput?.QueueMasterProjectionCast(abilityIndex, item));
            hero = new HeroPanel(
                root,
                playerInput,
                net,
                toggleBlackMarket: () =>
                {
                    if (blackMarket == null) return;
                    if (!blackMarket.IsOpen) { talentTree?.Close(); shiroProjection?.Close(); }
                    blackMarket.Toggle();
                },
                toggleTalentTree: ToggleTalentTreePanel,
                isTalentTreeOpen: IsTalentTreeOpen);
            scoreboard = new ScoreboardPanel(root, net);
            bars = new UnitBars(root.Q("unit-bars"), root.Q("combat-text"));

            var victoryLobby = root.Q<Button>("victory-lobby");
            if (victoryLobby != null)
            {
                victoryLobby.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    net.Network.ClientManager.StopConnection();
                    if (net.Network.ServerManager.Started) net.Network.ServerManager.StopConnection(true);
                    net.PreviewSpeed = 1f;
                    menu.Show(false);
                };
            }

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

            root.RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            root.RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
            if (root.panel != null) RegisterPanelNavigation(root.panel);
        }

        void OnDisable()
        {
            if (activeHud == this) activeHud = null;
            flashDuration = 0f;
            GameSettings.Current.Changed -= OnSettingsChanged;
            if (root != null)
            {
                root.UnregisterCallback<AttachToPanelEvent>(OnAttachToPanel);
                root.UnregisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
                if (root.panel != null) UnregisterPanelNavigation(root.panel);
            }
            if (document != null) document.enabled = false;
        }

        void OnDestroy()
        {
            minimap?.Dispose();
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

        internal void NotifySlotRejected(int slot, string reason) => hero?.NotifySlotRejected(slot, reason);

        internal void ToggleItemProjection(Unit heroUnit, Unit masterUnit, int abilityIndex)
        {
            if (shiroProjection == null) return;
            if (!shiroProjection.IsOpen) { blackMarket?.Close(); talentTree?.Close(); hero?.ClosePopovers(); hero?.HideTooltip(); }
            shiroProjection.Toggle(heroUnit, masterUnit, abilityIndex);
        }

        internal void ShowDashRoute(System.Numerics.Vector2 origin, System.ReadOnlySpan<System.Numerics.Vector2> route)
        {
            dashRouteSimPoints.Clear();
            dashRouteSimPoints.Add(origin);
            for (int i = 0; i < route.Length; i++) dashRouteSimPoints.Add(route[i]);
        }

        internal void ClearDashRoute() => dashRouteSimPoints.Clear();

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

        internal void ClearCursorRing() => hasCursorRing = false;

        internal void ShowHoverRing(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasHoverRing = radius > 0f;
            hoverRingOrigin = origin;
            hoverRingRadius = radius;
            hoverRingColor = color;
        }

        internal void ClearHoverRing() => hasHoverRing = false;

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


        void OnApplicationFocus(bool hasFocus)
        {
            GameSettings.Current.ApplyAudio(hasFocus);
        }

        void OnSettingsChanged()
        {
            var settings = GameSettings.Current;
            ApplyUiScale(settings);
            hero?.RefreshKeyLabels();
            menu?.RefreshKeyLabels();
            if (controlsPanel != null)
                controlsPanel.style.display = settings.ShowControlsHint ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (perfStats != null)
                perfStats.style.display = (!shownMinimalHud && settings.ShowPerformanceStats) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void ApplyMinimalHud(bool minimal)
        {
            if (minimal == shownMinimalHud) return;
            shownMinimalHud = minimal;
            var chrome = minimal ? DisplayStyle.None : DisplayStyle.Flex;
            if (duelHeader != null) duelHeader.style.display = chrome;
            if (sessionBar != null) sessionBar.style.display = chrome;
            if (speedBadge != null) speedBadge.style.display = chrome;
            if (perfStats != null)
                perfStats.style.display = (!minimal && GameSettings.Current.ShowPerformanceStats) ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (settingsMenu.IsCapturingKey)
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
            if (settingsMenu.IsCapturingKey || (!menu.LobbyShown && !settingsMenu.IsOpen && menu.FocusedPanelElement == null))
            {
                root.focusController.IgnoreEvent(e);
                e.StopPropagation();
            }
        }

        internal bool IsPointerCaptured => isActiveAndEnabled && root?.panel?.GetCapturingElement(PointerId.mousePointerId) != null;

        /// <summary>True when the screen point is over the HUD, an active pointer capture exists, or a modal is open.</summary>
        public bool BlocksWorldInput(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || root?.panel == null) return false;
            if (menu.LobbyShown || settingsMenu.IsOpen || blackMarket?.IsOpen == true || shiroProjection?.IsOpen == true || talentTree?.IsOpen == true || scoreboard?.IsOpen == true || victoryShown) return true;
            if (root.panel.GetCapturingElement(PointerId.mousePointerId) != null) return true;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root;
        }

        internal bool LobbyBlocking => menu?.LobbyShown == true || settingsMenu?.IsOpen == true || blackMarket?.IsOpen == true || shiroProjection?.IsOpen == true || talentTree?.IsOpen == true || victoryShown;
        internal bool EditingMenuText => menu?.EditingText == true || settingsMenu?.EditingText == true;
        internal bool SuppressCombatInput => settingsMenu?.IsOpen == true || blackMarket?.IsOpen == true || shiroProjection?.IsOpen == true || talentTree?.IsOpen == true || EditingMenuText;

        void Update()
        {
            ConsumedWheelThisFrame = false;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var settings = GameSettings.Current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (blackMarket?.IsOpen == true)
                {
                    blackMarket.Close();
                }
                else if (shiroProjection?.IsOpen == true)
                {
                    shiroProjection.Close();
                }
                else if (talentTree?.IsOpen == true)
                {
                    talentTree.Close();
                }
                else if (scoreboard?.Close() == true)
                {
                }
                else if (!settingsMenu.HandleEscape()
                    && !(hero?.ClosePopovers() == true)
                    && !(playerInput != null && playerInput.TryCancelArmedOrder())
                    && !(playerInput != null && playerInput.TryClearInspect()))
                {
                    hero?.HideTooltip();
                    settingsMenu.Show(true);
                }
            }
            else if (!settingsMenu.IsOpen && !EditingMenuText && !victoryShown && blackMarket?.IsOpen != true)
            {
                var matchMenuBind = settings.GetActionBind(ActionBinding.MatchMenu);
                if (matchMenuBind.WasPressedThisFrame(kb, mouse))
                {
                    if (matchMenuBind.UsesWheel) ConsumedWheelThisFrame = true;
                    menu.Show(!menu.IsOpen);
                }
            }
            settingsMenu.Update();

            var nm = net.Network;
            var world = net.Client?.World;
            var remote = net.Client?.RemoteWorld;
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            bool minimalHud = world != null && own != null && world.HidesHud(own);
            if (minimalHud && blackMarket?.IsOpen == true) blackMarket.Close();
            if (minimalHud && shiroProjection?.IsOpen == true) shiroProjection.Close();
            if (minimalHud && talentTree?.IsOpen == true) talentTree.Close();
            ApplyMinimalHud(minimalHud);
            menu.Update(hideToggle: minimalHud);
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.SetMatchActive(net.Client != null);

            int connState = nm.IsHostStarted ? 3 : nm.ClientManager.Started ? 2 : nm.ServerManager.Started ? 1 : 0;
            int clientCount = connState == 3 ? nm.ServerManager.Clients.Count : 0;
            if (connState != shownConnectionState || clientCount != shownClientCount)
            {
                shownConnectionState = connState;
                shownClientCount = clientCount;
                connection.text = connState == 3 ? $"HOST · {clientCount} ИГР."
                    : connState == 2 ? "ПОДКЛЮЧЕНО"
                    : connState == 1 ? "ПОДКЛЮЧЕНИЕ…"
                    : "НЕ В СЕТИ";
            }

            int speedHundredths = Mathf.RoundToInt(net.PreviewSpeed * 100f);
            if (speedHundredths != shownSpeedHundredths)
            {
                shownSpeedHundredths = speedHundredths;
                speedBadge.text = speedHundredths == 100 ? "" : $"ПРОСМОТР  {net.PreviewSpeed:0.##}x";
            }

            if (settings.ShowPerformanceStats && perfStats != null)
            {
                fpsFrames++;
                fpsTimer += Time.unscaledDeltaTime;
                if (fpsTimer >= 0.5f)
                {
                    int fps = Mathf.RoundToInt(fpsFrames / fpsTimer);
                    double delay = views != null ? views.RemoteDelayMs : 0d;
                    perfStats.text = net.Client != null ? $"FPS {fps}  ·  {delay:0} мс" : $"FPS {fps}";
                    fpsFrames = 0;
                    fpsTimer = 0f;
                }
            }

            var controlled = !minimalHud && playerInput != null && playerInput.ControllingMaster && own != null ? world.GetMaster(own) ?? own : own;
            Unit inspected = null;
            Simulation inspectedSim = world;
            bool inspectedVisible = true;
            int inspId = !minimalHud && playerInput != null ? playerInput.InspectedUnitId : -1;
            if (inspId >= 0 && world != null && own != null)
            {
                inspectedSim = remote ?? world;
                var cand = inspectedSim.GetUnit(inspId);
                if (cand != null)
                {
                    inspected = cand;
                    inspectedVisible = cand.Team == own.Team || inspectedSim.IsVisibleToTeam(cand, own.Team) || net.CanPreview;
                }
            }
            bool inspecting = inspected != null;
            bool canCommandInspected = inspecting && playerInput != null && playerInput.CanCommandInspected;
            UpdateRoundHud(world, own);
            topBar?.Update(world, remote, own);
            minimap?.Update(world, remote, own, visible: !LobbyBlocking && !minimalHud);
            hero.Update(inspecting ? inspectedSim : world, own, inspecting ? inspected : controlled,
                suppressTooltip: LobbyBlocking, inspecting: inspecting, inspectedVisible: inspectedVisible,
                canCommandInspected: canCommandInspected);
            blackMarket?.Update(world, own);
            var projHero = canCommandInspected && inspected != null
                ? (inspected.Kind == UnitKind.Hero ? inspected : world?.GetHero(inspected) ?? own)
                : own;
            shiroProjection?.Update(world, projHero, world?.GetMaster(projHero));
            talentTree?.Update(world, projHero, lobbyHidden: menu?.LobbyShown == true);
            if (scoreboard != null)
            {
                scoreboard.SetMinimalHud(minimalHud);
                scoreboard.SetDrawerOpen(menu?.IsOpen == true);
                scoreboard.Update(world, remote, own, SuppressCombatInput ? null : kb, SuppressCombatInput ? null : mouse, menu?.LobbyShown == true || victoryShown, out bool sbWheel);
                if (sbWheel) ConsumedWheelThisFrame = true;
            }
            AdjustBottomDockLayout();
        }

        void AdjustBottomDockLayout()
        {
            if (bottomDock == null || root == null) return;
            if (hudRootEl == null || hudRootEl.panel == null)
            {
                hudRootEl = root.Q("hud-root") ?? root;
                bottomDock.style.translate = new Translate(0f, 0f);
                shownDockLeft = float.NaN;
            }
            var hudRect = hudRootEl.contentRect;
            float dockW = bottomDock.resolvedStyle.width;
            if (hudRect.width <= 0f || dockW <= 0f || float.IsNaN(dockW)) return;

            float centeredX = (hudRect.width - dockW) * 0.5f;
            float minLeft = 16f;
            var mapEl = minimap?.Root;
            if (mapEl != null && mapEl.style.display != DisplayStyle.None)
            {
                float mapW = mapEl.resolvedStyle.width;
                if (!float.IsNaN(mapW) && mapW > 0f)
                    minLeft = Mathf.Max(minLeft, 16f + mapW + 12f);
            }

            float maxLeft = Mathf.Max(16f, hudRect.width - dockW - 16f);
            float targetX = Mathf.Round(centeredX < minLeft ? Mathf.Min(minLeft, maxLeft) : centeredX);
            if (targetX != shownDockLeft)
            {
                shownDockLeft = targetX;
                bottomDock.style.left = targetX;
            }
        }

        void UpdateRoundHud(Simulation world, Unit own)
        {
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
                    if (goalLabel != null) goalLabel.style.display = DisplayStyle.None;
                }
                if (roundZoneBar != null) roundZoneBar.style.display = DisplayStyle.None;
                if (roundCountdown != null) roundCountdown.style.display = DisplayStyle.None;
                if (matchVictory != null) matchVictory.style.display = DisplayStyle.None;
                victoryShown = false;
                lastSkyRound = 0;
                return;
            }

            var rounds = world.Rounds;
            int ownTeam = own?.Team ?? 0;

            int phaseKind = world.Paused ? 3 : rounds.MatchEnded ? 2 : rounds.InBuyPhase ? 1 : 0;
            if (rounds.RoundNumber != shownRoundNumber || phaseKind != shownPhaseKind || !shownMatchMode)
            {
                shownRoundNumber = rounds.RoundNumber;
                shownPhaseKind = phaseKind;
                shownMatchMode = true;
                if (roundLabel != null) roundLabel.text = $"РАУНД {rounds.RoundNumber}";
                if (phaseLabel != null)
                {
                    phaseLabel.text = phaseKind == 3 ? "ПАУЗА"
                        : phaseKind == 2 ? "КОНЕЦ МАТЧА"
                        : phaseKind == 1 ? "ЗАКУПКА"
                        : "БОЙ";
                }
                if (goalLabel != null)
                {
                    goalLabel.text = $"победа — {RoundState.RoundWinTarget} очков";
                    goalLabel.style.display = DisplayStyle.Flex;
                }
            }

            if (rounds.RoundNumber > 0 && rounds.RoundNumber != lastSkyRound)
            {
                lastSkyRound = rounds.RoundNumber;
                if (mapSky == null) mapSky = FindFirstObjectByType<MapSky>();
                if (mapSky != null) mapSky.Apply(MapSky.PresetForRound(lastSkyRound), 2f);
            }

            long remSec = rounds.InBuyPhase
                ? Mathf.CeilToInt(Mathf.Max(0f, rounds.BuyTimeRemaining))
                : rounds.NoTimeLimit ? -2 : Mathf.CeilToInt(Mathf.Max(0f, rounds.Remaining));
            if (remSec != shownSeconds || rounds.NoTimeLimit != shownNoTimeLimit)
            {
                shownSeconds = remSec;
                shownNoTimeLimit = rounds.NoTimeLimit;
                clock.text = !rounds.InBuyPhase && rounds.NoTimeLimit ? "∞" : $"{remSec / 60}:{remSec % 60:00}";
            }

            if (roundZoneBar != null)
            {
                bool showZone = rounds.HasCaptureZone;
                roundZoneBar.style.display = showZone ? DisplayStyle.Flex : DisplayStyle.None;
                if (showZone)
                {
                    int pctAlly = Mathf.Clamp(Mathf.FloorToInt(rounds.ZoneProgressOf(ownTeam) / RoundState.ZoneCaptureTime * 100f), 0, 100);
                    int pctEnemy = Mathf.Clamp(Mathf.FloorToInt(rounds.ZoneProgressOf(1 - ownTeam) / RoundState.ZoneCaptureTime * 100f), 0, 100);
                    if (pctAlly != shownZonePctAlly || pctEnemy != shownZonePctEnemy || ownTeam != shownZoneOwnTeam)
                    {
                        shownZonePctAlly = pctAlly;
                        shownZonePctEnemy = pctEnemy;
                        shownZoneOwnTeam = ownTeam;
                        if (zoneAlly != null) zoneAlly.text = $"{(ownTeam == 0 ? "Синие" : "Красные")}: {pctAlly}%";
                        if (zoneEnemy != null) zoneEnemy.text = $"{(ownTeam == 0 ? "Красные" : "Синие")}: {pctEnemy}%";
                    }
                    if (rounds.ZoneContested != shownZoneContested)
                    {
                        shownZoneContested = rounds.ZoneContested;
                        roundZoneBar.EnableInClassList("contested", shownZoneContested);
                    }
                }
            }

            if (roundCountdown != null)
            {
                if (rounds.TryGetActiveDefeatCountdown(out int losingTeam, out float defeatRem))
                {
                    int sec = Mathf.Max(1, Mathf.CeilToInt(defeatRem));
                    roundCountdown.style.display = DisplayStyle.Flex;
                    if (sec != shownDefeatSec || losingTeam != shownDefeatTeam)
                    {
                        shownDefeatSec = sec;
                        shownDefeatTeam = losingTeam;
                        roundCountdown.text = losingTeam == 0 ? $"ПОРАЖЕНИЕ СИНИХ: {sec}" : $"ПОРАЖЕНИЕ КРАСНЫХ: {sec}";
                    }
                }
                else
                {
                    roundCountdown.style.display = DisplayStyle.None;
                    shownDefeatSec = -1;
                }
            }

            victoryShown = rounds.MatchEnded;
            if (matchVictory != null)
            {
                matchVictory.style.display = victoryShown ? DisplayStyle.Flex : DisplayStyle.None;
                if (victoryShown)
                {
                    if (victoryTitle != null)
                        victoryTitle.text = rounds.MatchWinner == ownTeam ? "ПОБЕДА" : "ПОРАЖЕНИЕ";
                    if (victoryScore != null)
                        victoryScore.text = $"{rounds.ScoreOf(ownTeam)} : {rounds.ScoreOf(1 - ownTeam)}";
                }
            }
        }

        void LateUpdate()
        {
            if (root?.panel == null || bars == null) return;
            var world = net.Client?.World;
            var remote = net.Client?.RemoteWorld;
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            var controlled = playerInput != null && playerInput.ControllingMaster && own != null ? world.GetMaster(own) ?? own : own;
            bars.Update(root.panel, world, remote, own, views, controlled, lobbyHidden: menu?.LobbyShown == true);
            ProjectWorldOverlays(world, remote, own);
            UpdateScreenFlash();
        }
    }
}
