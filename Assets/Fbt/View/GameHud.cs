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
    public sealed class GameHud : MonoBehaviour
    {
        const int RangeCircleSegments = 48;
        const int DefenseArcMaxSegments = 24;

        struct ProjectedChevron
        {
            public Vector2 Left, Tip, Right;
            public Color Color;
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
        VisualElement root, controlsPanel, worldOverlay;
        Label clock, connection, speedBadge, perfStats, controlsAbilities, controlsAttack, controlsSwitch;
        DuelTopBar topBar;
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
        readonly List<ProjectedChevron> projectedChevrons = new List<ProjectedChevron>(8);
        readonly List<ProjectedArc> projectedArcs = new List<ProjectedArc>(8);
        readonly List<Vector2> projectedArcPoints = new List<Vector2>(128);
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
            controlsSwitch = root.Q<Label>("controls-switch");

            var settings = GameSettings.Current;
            settings.ApplyAudio(Application.isFocused);
            settings.ApplyVideo(Camera.main, applyResolution: false);

            settingsMenu = new SettingsMenu(root, settings, Camera.main);
            topBar = new DuelTopBar(root, net);
            menu = new MatchMenu(root, net, views, () =>
            {
                hero?.HideTooltip();
                settingsMenu.Show(true);
            });
            hero = new HeroPanel(root, playerInput);
            bars = new UnitBars(root.Q("unit-bars"), root.Q("combat-text"));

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

        bool TryProjectPoint(Camera cam, Vector3 worldPos, out Vector2 localPoint)
        {
            var screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f)
            {
                localPoint = default;
                return false;
            }
            var panel = RuntimePanelUtils.ScreenToPanel(worldOverlay.panel, new Vector2(screen.x, Screen.height - screen.y));
            localPoint = worldOverlay.WorldToLocal(panel);
            return true;
        }

        void ProjectWorldOverlays(Simulation world, Simulation remote, Unit own)
        {
            if (worldOverlay?.panel == null) return;
            var cam = Camera.main;
            projectedRoutePoints.Clear();
            projectedCirclePoints.Clear();
            projectedCursorPoints.Clear();
            projectedHoverPoints.Clear();
            projectedChevrons.Clear();
            projectedArcs.Clear();
            projectedArcPoints.Clear();

            if (cam != null && !LobbyBlocking)
            {
                if (world != null && views != null && GameSettings.Current.ShowHealthBars)
                    ProjectUnitGroundCues(cam, world, remote, own);

                if (dashRouteSimPoints.Count >= 2)
                {
                    for (int i = 0; i < dashRouteSimPoints.Count; i++)
                    {
                        if (!TryProjectPoint(cam, WorldScale.ToWorld(dashRouteSimPoints[i]), out var pt))
                        {
                            projectedRoutePoints.Clear();
                            break;
                        }
                        projectedRoutePoints.Add(pt);
                    }
                }

                if (hasRangeCircle && rangeCircleRadius > 0f)
                    ProjectCircle(cam, rangeCircleOrigin, rangeCircleRadius, projectedCirclePoints);
                if (hasCursorRing && cursorRingRadius > 0f)
                    ProjectCircle(cam, cursorRingOrigin, cursorRingRadius, projectedCursorPoints);
                if (hasHoverRing && hoverRingRadius > 0f)
                    ProjectCircle(cam, hoverRingOrigin, hoverRingRadius, projectedHoverPoints);
            }

            bool hasOverlay = projectedChevrons.Count > 0
                || projectedArcs.Count > 0
                || projectedRoutePoints.Count >= 2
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
                if (!TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    dest.Clear();
                    return;
                }
                dest.Add(pt);
            }
        }

        void ProjectUnitGroundCues(Camera cam, Simulation world, Simulation remote, Unit own)
        {
            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                bool isOwn = own != null && (predicted.Id == own.Id || world.GetHero(predicted)?.Id == own.Id);
                var unit = isOwn ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
                if (unit == null || !unit.IsTargetable || unit.IsProtected) continue;
                if (!views.TryGetHudAnchor(unit.Id, out var groundPos, out _)) continue;

                var forward = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                else forward.Normalize();
                var right = new Vector3(forward.z, 0f, -forward.x);
                var basePos = groundPos + Vector3.up * 0.02f;

                if (TryProjectPoint(cam, basePos + forward * 0.78f, out var tip)
                    && TryProjectPoint(cam, basePos + forward * 0.56f - right * 0.22f, out var wingL)
                    && TryProjectPoint(cam, basePos + forward * 0.56f + right * 0.22f, out var wingR))
                {
                    bool sameTeam = own != null && unit.Team == own.Team;
                    projectedChevrons.Add(new ProjectedChevron
                    {
                        Left = wingL,
                        Tip = tip,
                        Right = wingR,
                        Color = isOwn ? new Color(0.38f, 0.95f, 0.52f, 0.92f)
                            : sameTeam ? new Color(0.42f, 0.78f, 0.98f, 0.9f)
                            : new Color(0.98f, 0.36f, 0.32f, 0.9f),
                    });
                }

                for (int m = 0; m < unit.Modifiers.Count; m++)
                {
                    if (!(unit.Modifiers[m] is DefenseModifier def)) continue;
                    float arcDeg = Mathf.Clamp(def.Angle, 15f, 360f);
                    int segs = Mathf.Clamp(Mathf.CeilToInt(arcDeg / 360f * DefenseArcMaxSegments), 6, DefenseArcMaxSegments);
                    float centerRad = Mathf.Atan2(forward.z, forward.x);
                    float startRad = centerRad - (arcDeg * 0.5f) * Mathf.Deg2Rad;
                    float stepRad = (arcDeg * Mathf.Deg2Rad) / segs;

                    int startIdx = projectedArcPoints.Count;
                    bool valid = true;
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = startRad + s * stepRad;
                        var ptWorld = basePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.94f;
                        if (!TryProjectPoint(cam, ptWorld, out var ptLocal))
                        {
                            valid = false;
                            break;
                        }
                        projectedArcPoints.Add(ptLocal);
                    }

                    if (!valid)
                    {
                        projectedArcPoints.RemoveRange(startIdx, projectedArcPoints.Count - startIdx);
                        continue;
                    }

                    bool parry = def.Parry != ParryKind.None;
                    projectedArcs.Add(new ProjectedArc
                    {
                        StartIndex = startIdx,
                        PointCount = segs + 1,
                        Color = parry ? new Color(1f, 0.84f, 0.32f, 0.94f) : new Color(0.36f, 0.8f, 1f, 0.92f),
                        Width = 2.2f + Mathf.Clamp(def.Level, 1, 6) * 0.45f,
                    });
                }
            }
        }

        void DrawWorldOverlay(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            for (int i = 0; i < projectedChevrons.Count; i++)
            {
                var c = projectedChevrons[i];
                painter.lineWidth = 2.2f;
                painter.strokeColor = c.Color;
                painter.BeginPath();
                painter.MoveTo(c.Left);
                painter.LineTo(c.Tip);
                painter.LineTo(c.Right);
                painter.Stroke();
            }

            for (int i = 0; i < projectedArcs.Count; i++)
            {
                var arc = projectedArcs[i];
                if (arc.PointCount < 2) continue;
                painter.lineWidth = arc.Width;
                painter.strokeColor = arc.Color;
                painter.BeginPath();
                painter.MoveTo(projectedArcPoints[arc.StartIndex]);
                for (int p = 1; p < arc.PointCount; p++)
                    painter.LineTo(projectedArcPoints[arc.StartIndex + p]);
                painter.Stroke();
            }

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
            if (controlsSwitch != null)
            {
                string sw = settings.GetActionBind(ActionBinding.SwitchControl).FormatShort();
                controlsSwitch.text = $"{(string.IsNullOrEmpty(sw) ? "—" : sw)} — Герой / Мастер";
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

            var world = net.Client?.World;
            var remote = net.Client?.Remote.World;
            long seconds = world != null ? (long)(world.Tick * (double)Simulation.TickDt) : 0;
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            var controlled = playerInput?.ControllingMaster == true && own != null ? world.GetMaster(own) ?? own : own;
            topBar?.Update(world, remote, own);
            hero.Update(world, own, controlled, suppressTooltip: LobbyBlocking);
        }

        void LateUpdate()
        {
            if (root?.panel == null || bars == null) return;
            var world = net.Client?.World;
            var remote = net.Client?.Remote.World;
            var own = world != null ? world.GetUnit(net.Client.OwnUnitId) : null;
            bars.Update(root.panel, world, remote, own, views);
            ProjectWorldOverlays(world, remote, own);
        }
    }
}
