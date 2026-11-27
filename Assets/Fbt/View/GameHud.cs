using System.Collections.Generic;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The UI Toolkit HUD (layout and styles in Resources/Hud): owns the document and the top row, drives
    /// <see cref="MatchMenu"/>, <see cref="SettingsMenu"/>, and <see cref="HeroPanel"/> in <see cref="Update"/>,
    /// and projects world-space overlays (<see cref="UnitBars"/>, dash routes, ground range/AoE/hover rings)
    /// in <see cref="LateUpdate"/> after <see cref="FollowCamera"/> has moved the camera.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class GameHud : MonoBehaviour
    {
        const int RangeCircleSegments = 48;

        [SerializeField] GameNet net;
        UIDocument document;
        PanelSettings runtimePanelSettings;
        UnitViews views;
        PlayerInput playerInput;
        VisualElement root, controlsPanel, worldOverlay;
        Label clock, connection, speedBadge, perfStats, controlsAbilities, controlsAttack;
        MatchMenu menu;
        SettingsMenu settingsMenu;
        HeroPanel hero;
        UnitBars bars;

        long shownSeconds = -1;
        int shownConnectionState = -1, shownClientCount = -1, shownSpeedHundredths = -1;
        float fpsTimer;
        int fpsFrames;

        readonly List<System.Numerics.Vector2> dashRouteSimPoints = new List<System.Numerics.Vector2>();
        readonly List<Vector2> projectedRoutePoints = new List<Vector2>();
        readonly List<Vector2> projectedCirclePoints = new List<Vector2>(RangeCircleSegments + 1);
        readonly List<Vector2> projectedCursorPoints = new List<Vector2>(RangeCircleSegments + 1);
        readonly List<Vector2> projectedHoverPoints = new List<Vector2>(RangeCircleSegments + 1);

        bool hasRangeCircle;
        System.Numerics.Vector2 rangeCircleOrigin;
        float rangeCircleRadius;
        Color rangeCircleColor;

        bool hasCursorRing;
        System.Numerics.Vector2 cursorRingOrigin;
        float cursorRingRadius;
        Color cursorRingColor;

        bool hasHoverRing;
        System.Numerics.Vector2 hoverRingOrigin;
        float hoverRingRadius;
        Color hoverRingColor;

        bool hasAimReticle;
        Vector2 aimReticleScreen;

        bool hadProjectedOverlay;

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

            worldOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            worldOverlay.StretchToParentSize();
            worldOverlay.style.overflow = Overflow.Hidden;
            worldOverlay.generateVisualContent += DrawWorldOverlay;
            root.Q("hud-root").Insert(0, worldOverlay);

            clock = root.Q<Label>("clock");
            connection = root.Q<Label>("connection");
            speedBadge = root.Q<Label>("speed-badge");
            perfStats = root.Q<Label>("perf-stats");
            controlsPanel = root.Q("controls-panel");
            controlsAbilities = root.Q<Label>("controls-abilities");
            controlsAttack = root.Q<Label>("controls-attack");

            var settings = GameSettings.Current;
            settings.ApplyAudio(Application.isFocused);
            settings.ApplyVideo(Camera.main, applyResolution: false);

            settingsMenu = new SettingsMenu(root, settings, Camera.main);
            menu = new MatchMenu(root, net, views, () =>
            {
                hero?.HideTooltip();
                settingsMenu.Show(true);
            });
            hero = new HeroPanel(root, playerInput);
            bars = new UnitBars(root.Q("unit-bars"));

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

        internal void ShowDashRoute(System.Numerics.Vector2 origin, System.ReadOnlySpan<System.Numerics.Vector2> route)
        {
            dashRouteSimPoints.Clear();
            dashRouteSimPoints.Add(origin);
            for (int i = 0; i < route.Length; i++) dashRouteSimPoints.Add(route[i]);
        }

        internal void ClearDashRoute() => dashRouteSimPoints.Clear();

        internal void ShowRangeCircle(System.Numerics.Vector2 origin, float radius, Color color)
        {
            hasRangeCircle = radius > 0f;
            rangeCircleOrigin = origin;
            rangeCircleRadius = radius;
            rangeCircleColor = color;
        }

        internal void ClearRangeCircle() => hasRangeCircle = false;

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

        internal void ShowAimReticle(Vector2 screenPos)
        {
            hasAimReticle = true;
            aimReticleScreen = screenPos;
        }

        internal void ClearAimReticle() => hasAimReticle = false;

        void ProjectWorldOverlays()
        {
            if (worldOverlay?.panel == null) return;
            var cam = Camera.main;
            projectedRoutePoints.Clear();
            projectedCirclePoints.Clear();
            projectedCursorPoints.Clear();
            projectedHoverPoints.Clear();

            if (cam != null && !LobbyBlocking)
            {
                if (dashRouteSimPoints.Count >= 2)
                {
                    for (int i = 0; i < dashRouteSimPoints.Count; i++)
                    {
                        var screen = cam.WorldToScreenPoint(WorldScale.ToWorld(dashRouteSimPoints[i]));
                        if (screen.z <= 0f) { projectedRoutePoints.Clear(); break; }
                        var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(screen.x, Screen.height - screen.y));
                        projectedRoutePoints.Add(worldOverlay.WorldToLocal(panel));
                    }
                }

                if (hasRangeCircle && rangeCircleRadius > 0f)
                    ProjectCircle(cam, rangeCircleOrigin, rangeCircleRadius, projectedCirclePoints);
                if (hasCursorRing && cursorRingRadius > 0f)
                    ProjectCircle(cam, cursorRingOrigin, cursorRingRadius, projectedCursorPoints);
                if (hasHoverRing && hoverRingRadius > 0f)
                    ProjectCircle(cam, hoverRingOrigin, hoverRingRadius, projectedHoverPoints);
            }

            bool hasOverlay = projectedRoutePoints.Count >= 2
                || projectedCirclePoints.Count >= 3
                || projectedCursorPoints.Count >= 3
                || projectedHoverPoints.Count >= 3
                || (hasAimReticle && !LobbyBlocking);
            if (hasOverlay || hadProjectedOverlay)
            {
                hadProjectedOverlay = hasOverlay;
                worldOverlay.MarkDirtyRepaint();
            }
        }

        void ProjectCircle(Camera cam, System.Numerics.Vector2 origin, float radius, List<Vector2> dest)
        {
            float step = Mathf.PI * 2f / RangeCircleSegments;
            for (int i = 0; i <= RangeCircleSegments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                var screen = cam.WorldToScreenPoint(WorldScale.ToWorld(simPt));
                if (screen.z <= 0f) { dest.Clear(); return; }
                var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(screen.x, Screen.height - screen.y));
                dest.Add(worldOverlay.WorldToLocal(panel));
            }
        }

        void DrawWorldOverlay(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            DrawPolyline(painter, projectedHoverPoints, hoverRingColor, 2.0f);
            DrawPolyline(painter, projectedCirclePoints, rangeCircleColor, 1.8f);
            DrawPolyline(painter, projectedCursorPoints, cursorRingColor, 2.0f);
            DrawPolyline(painter, projectedRoutePoints, new Color(1f, 0.82f, 0.28f, 0.88f), 2.6f);

            if (hasAimReticle && worldOverlay?.panel != null && !LobbyBlocking)
            {
                var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(aimReticleScreen.x, Screen.height - aimReticleScreen.y));
                var center = worldOverlay.WorldToLocal(panel);
                painter.lineWidth = 2.0f;
                painter.strokeColor = new Color(0.95f, 0.82f, 0.45f, 0.92f);
                painter.BeginPath();
                painter.Arc(center, 14f, 0f, 360f);
                painter.Stroke();
            }
        }

        static void DrawPolyline(Painter2D painter, List<Vector2> pts, Color color, float width)
        {
            if (pts.Count < 2) return;
            painter.lineWidth = width;
            painter.lineJoin = LineJoin.Round;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++)
                painter.LineTo(pts[i]);
            painter.Stroke();
        }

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
                controlsAttack.text = $"{(string.IsNullOrEmpty(atk) ? "—" : atk)} + ЛКМ — Атака / Блинк";
            }
            if (perfStats != null)
                perfStats.style.display = settings.ShowPerformanceStats ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void ApplyUiScale(GameSettings settings)
        {
            if (runtimePanelSettings == null) return;
            float scale = Mathf.Clamp(settings.UiScale, 0.7f, 1.5f);
            runtimePanelSettings.referenceResolution = new Vector2Int(
                Mathf.Max(320, Mathf.RoundToInt(1600f / scale)),
                Mathf.Max(240, Mathf.RoundToInt(900f / scale)));
        }

        // UI Toolkit's WASD navigation would open tooltips during combat; menus and Tab keep it.
        void OnNavigationMove(NavigationMoveEvent e)
        {
            if (settingsMenu.IsCapturingKey)
            {
                root.focusController.IgnoreEvent(e);
                e.StopPropagation();
                return;
            }
            if (menu.LobbyShown || settingsMenu.IsOpen || menu.FocusedPanelElement != null
                || e.direction == NavigationMoveEvent.Direction.Next
                || e.direction == NavigationMoveEvent.Direction.Previous) return;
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

        /// <summary>True when the screen point is over the HUD, an active pointer capture exists, or a modal is open.</summary>
        public bool BlocksWorldInput(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || root?.panel == null) return false;
            if (menu.LobbyShown || settingsMenu.IsOpen) return true;
            if (root.panel.GetCapturingElement(PointerId.mousePointerId) != null) return true;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root;
        }

        internal bool LobbyBlocking => menu?.LobbyShown == true || settingsMenu?.IsOpen == true;
        internal bool EditingMenuText => menu?.EditingText == true || settingsMenu?.EditingText == true;
        internal bool SuppressCombatInput => settingsMenu?.IsOpen == true || EditingMenuText;

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var settings = GameSettings.Current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (!settingsMenu.HandleEscape() && !(playerInput?.TryCancelArmedOrder() == true))
                    {
                        hero?.HideTooltip();
                        settingsMenu.Show(true);
                    }
                }
                else if (!settingsMenu.IsOpen && !EditingMenuText
                    && settings.GetActionBind(ActionBinding.MatchMenu).WasPressedThisFrame(kb, mouse))
                {
                    menu.Show(!menu.IsOpen);
                }
            }
            settingsMenu.Update();

            var nm = net.Network;
            menu.Update();
            GameAudioManager.Instance?.SetMatchActive(net.Client != null);

            int connState = nm.IsHostStarted ? 3 : nm.ClientManager.Started ? 2 : nm.ServerManager.Started ? 1 : 0;
            int clientCount = connState == 3 ? nm.ServerManager.Clients.Count : 0;
            if (connState != shownConnectionState || clientCount != shownClientCount)
            {
                shownConnectionState = connState;
                shownClientCount = clientCount;
                connection.text = connState == 3 ? $"HOST  /  {clientCount} ИГР."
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

            var world = net.Client?.World;
            long seconds = world != null ? (long)(world.Tick * (double)Fbt.Core.Simulation.TickDt) : 0;
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            hero.Update(world, own, suppressTooltip: LobbyBlocking);
        }

        void LateUpdate()
        {
            if (root?.panel == null || bars == null) return;
            var world = net.Client?.World;
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            bars.Update(root.panel, world, net.Client?.Remote.World, own, views);
            ProjectWorldOverlays();
        }
    }
}
