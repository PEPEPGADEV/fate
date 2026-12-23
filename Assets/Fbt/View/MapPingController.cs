using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Num = System.Numerics;

namespace Fbt.View
{
    internal struct ActiveMapPing
    {
        public MapPingKind Kind;
        public Num.Vector2 SimPos;
        public int SenderUnitId;
        public int TargetUnitId;
        public byte Team;
        public float Age;
        public float Duration;

        internal bool WorldCached;
        internal Vector3 GroundWorld;
        internal Vector3 CrossA1, CrossA2, CrossB1, CrossB2;
        internal string CachedCaption;
        internal int CachedCaptionState;
    }

    /// <summary>
    /// Team map/world ping presentation and 4-direction radial ping wheel:
    /// listens to <see cref="GameNet.MapPingReceived"/>, draws terrain-projected expanding ripples and glowing
    /// beacons with floating icon/hero badges, feeds active pings to <see cref="HudMinimap"/>, and handles
    /// quick pings (Alt+LMB, Ctrl+Alt+LMB, Ping key) plus hold-and-drag radial wheel selection.
    /// </summary>
    internal sealed class MapPingController
    {
        public const int MaxActivePings = 12;
        public const float PingDuration = 3.0f;
        const int RingSegments = 20;
        const float StaticAnimInterval = 1f / 60f;
        const float WheelOpenDragPx = 28f;
        const float WheelCenterDeadzonePx = 24f;
        const float WheelRadiusPx = 78f;

        sealed class BadgeView
        {
            public VisualElement Anchor, Card, Emblem;
            public Label Glyph, Caption;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public float ShownOpacity = -1f;
            public float ShownScale = -1f;
            public bool ShownVisible;
            public Color ShownBorder;
            public string ShownGlyph, ShownCaption;
        }

        struct ProjectedSegment
        {
            public int Start, Count;
            public Color Color;
            public float Width;
            public bool Closed;
        }

        struct ProjectedLine
        {
            public Vector2 A, B;
            public Color Color;
            public float Width;
        }

        static readonly MapPingKind[] WheelKinds =
        {
            MapPingKind.Danger,
            MapPingKind.OnMyWay,
            MapPingKind.Assist,
            MapPingKind.Missing,
        };

        readonly GameNet net;
        readonly VisualElement hudRoot;
        readonly VisualElement worldCanvas;
        readonly VisualElement badgeHost;
        readonly VisualElement wheelRoot;
        readonly VisualElement wheelCanvas;
        readonly Label wheelCenterLabel;
        readonly Label[] wheelSectorLabels = new Label[4]; // 0=Up(Danger), 1=Right(OnMyWay), 2=Down(Assist), 3=Left(Missing)
        readonly List<ActiveMapPing> activePings = new List<ActiveMapPing>(MaxActivePings);
        readonly BadgeView[] badgePool = new BadgeView[MaxActivePings];
        readonly List<ProjectedSegment> projectedRings = new List<ProjectedSegment>(MaxActivePings * 4);
        readonly List<Vector2> projectedRingPts = new List<Vector2>(MaxActivePings * 2 * (RingSegments + 1));
        readonly List<ProjectedLine> projectedLines = new List<ProjectedLine>(MaxActivePings * 5);
        readonly HudMeshBuilder worldMesh = new HudMeshBuilder(1024, 3072);

        bool hadWorldGeometry;
        bool worldProjectDirty;
        float lastWorldProjectTime = -1f;
        Matrix4x4 lastCamWorldToCam;
        Matrix4x4 lastCamProj;
        Rect lastViewRect;
        bool gestureActive;
        bool gestureUsesKey;
        InputBind gestureKeyBind;
        bool wheelVisible;
        Vector2 gestureAnchorPanel;
        Vector2 wheelCenterPanel;
        Num.Vector2 gestureSimPos;
        int gestureTargetUnitId = -1;
        MapPingKind wheelSelected = MapPingKind.Normal;
        MapPingKind shownWheelSelected = (MapPingKind)255;
        int prevMatchSeq = -1;
        Simulation lastWorld;

        public IReadOnlyList<ActiveMapPing> ActivePings => activePings;
        public bool IsGestureActive => gestureActive;
        public bool IsWheelOpen => gestureActive && wheelVisible;

        public MapPingController(VisualElement root, GameNet net)
        {
            this.net = net;
            hudRoot = root?.Q("hud-root") ?? root;
            if (hudRoot == null) return;

            worldCanvas = new VisualElement { name = "map-ping-world", pickingMode = PickingMode.Ignore };
            worldCanvas.StretchToParentSize();
            worldCanvas.style.overflow = Overflow.Hidden;
            worldCanvas.generateVisualContent += DrawWorldCanvas;

            badgeHost = new VisualElement { name = "map-ping-badges", pickingMode = PickingMode.Ignore };
            badgeHost.StretchToParentSize();
            badgeHost.style.overflow = Overflow.Hidden;

            // Attach directly above worldOverlay / unit-bars and below modal overlays.
            var unitBars = hudRoot.Q("unit-bars");
            int insertIdx = unitBars != null ? hudRoot.IndexOf(unitBars) + 1 : Math.Min(2, hudRoot.childCount);
            hudRoot.Insert(insertIdx, worldCanvas);
            hudRoot.Insert(insertIdx + 1, badgeHost);

            for (int i = 0; i < MaxActivePings; i++)
            {
                badgePool[i] = CreateBadgeView();
                badgeHost.Add(badgePool[i].Anchor);
            }

            wheelRoot = new VisualElement { name = "map-ping-wheel", pickingMode = PickingMode.Ignore };
            wheelRoot.style.position = Position.Absolute;
            wheelRoot.style.left = 0f;
            wheelRoot.style.top = 0f;
            wheelRoot.style.width = WheelRadiusPx * 2f + 44f;
            wheelRoot.style.height = WheelRadiusPx * 2f + 44f;
            wheelRoot.style.display = DisplayStyle.None;

            wheelCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
            wheelCanvas.StretchToParentSize();
            wheelCanvas.generateVisualContent += DrawWheelCanvas;
            wheelRoot.Add(wheelCanvas);

            wheelCenterLabel = BuildWheelLabel("!", 14f, true);
            wheelCenterLabel.style.left = WheelRadiusPx + 22f - 44f;
            wheelCenterLabel.style.top = WheelRadiusPx + 22f - 10f;
            wheelCenterLabel.style.width = 88f;
            wheelRoot.Add(wheelCenterLabel);

            float cx = WheelRadiusPx + 22f;
            float cy = WheelRadiusPx + 22f;
            float rLabel = WheelRadiusPx * 0.66f;
            (string text, float dx, float dy)[] sectors =
            {
                ("✕\nОпасность", 0f, -rLabel),
                ("»\nИду", rLabel, 0f),
                ("+\nПомощь", 0f, rLabel),
                ("?\nВраг?", -rLabel, 0f),
            };
            for (int i = 0; i < 4; i++)
            {
                var lbl = BuildWheelLabel(sectors[i].text, 10f, true);
                lbl.style.width = 76f;
                lbl.style.left = cx + sectors[i].dx - 38f;
                lbl.style.top = cy + sectors[i].dy - 14f;
                wheelSectorLabels[i] = lbl;
                wheelRoot.Add(lbl);
            }

            var lobbyEl = hudRoot.Q("lobby");
            int wheelIdx = lobbyEl != null ? hudRoot.IndexOf(lobbyEl) : hudRoot.childCount;
            hudRoot.Insert(wheelIdx, wheelRoot);

            if (net != null) net.MapPingReceived += OnPingReceived;
        }

        public void Dispose()
        {
            if (net != null) net.MapPingReceived -= OnPingReceived;
            CancelGesture();
            ClearPings();
            worldCanvas?.RemoveFromHierarchy();
            badgeHost?.RemoveFromHierarchy();
            wheelRoot?.RemoveFromHierarchy();
        }

        public void ClearPings()
        {
            activePings.Clear();
            projectedRings.Clear();
            projectedRingPts.Clear();
            projectedLines.Clear();
            if (hadWorldGeometry)
            {
                hadWorldGeometry = false;
                worldCanvas?.MarkDirtyRepaint();
            }
            worldProjectDirty = true;
            for (int i = 0; i < badgePool.Length; i++)
                SetBadgeVisible(badgePool[i], false);
        }

        public bool CancelGesture()
        {
            bool wasActive = gestureActive;
            gestureActive = false;
            gestureUsesKey = false;
            wheelVisible = false;
            gestureTargetUnitId = -1;
            shownWheelSelected = (MapPingKind)255;
            HudChrome.SetDisplay(wheelRoot, DisplayStyle.None);
            return wasActive;
        }

        bool IsMansionEventActive => (net?.Client?.World ?? lastWorld)?.Rounds.TohnoMansionEvent.Active == true;

        public bool SendQuickPing(MapPingKind kind, Num.Vector2 simPos, int targetUnitId = -1) =>
            !IsMansionEventActive && net != null && net.SendMapPing(kind, simPos, targetUnitId);

        public void BeginMouseGesture(Vector2 anchorPanelPos, Num.Vector2 simPos, int targetUnitId = -1)
        {
            if (IsMansionEventActive) return;
            gestureActive = true;
            gestureUsesKey = false;
            gestureKeyBind = InputBind.Empty;
            wheelVisible = false;
            gestureAnchorPanel = anchorPanelPos;
            gestureSimPos = simPos;
            gestureTargetUnitId = targetUnitId;
            wheelSelected = MapPingKind.Normal;
            shownWheelSelected = (MapPingKind)255;
            HudChrome.SetDisplay(wheelRoot, DisplayStyle.None);
        }

        public void BeginKeyGesture(InputBind bind, Vector2 anchorPanelPos, Num.Vector2 simPos, int targetUnitId = -1)
        {
            if (IsMansionEventActive) return;
            if (bind.UsesWheel)
            {
                SendQuickPing(MapPingKind.Normal, simPos, targetUnitId);
                return;
            }
            gestureActive = true;
            gestureUsesKey = true;
            gestureKeyBind = bind;
            wheelVisible = false;
            gestureAnchorPanel = anchorPanelPos;
            gestureSimPos = simPos;
            gestureTargetUnitId = targetUnitId;
            wheelSelected = MapPingKind.Normal;
            shownWheelSelected = (MapPingKind)255;
            HudChrome.SetDisplay(wheelRoot, DisplayStyle.None);
        }

        public void UpdateInput(Keyboard kb, Mouse mouse, bool blocked)
        {
            if (!gestureActive) return;
            if (blocked || mouse == null || hudRoot?.panel == null)
            {
                CancelGesture();
                return;
            }
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || mouse.rightButton.wasPressedThisFrame)
            {
                CancelGesture();
                return;
            }

            var screenPos = mouse.position.ReadValue();
            var curPanel = RuntimePanelUtils.ScreenToPanel(hudRoot.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var delta = curPanel - gestureAnchorPanel;

            bool stillHeld = gestureUsesKey
                ? !gestureKeyBind.BaseWasReleasedThisFrame(kb, mouse) && IsTriggerBaseHeld(gestureKeyBind, kb, mouse)
                : mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame;

            if (!wheelVisible && delta.sqrMagnitude >= WheelOpenDragPx * WheelOpenDragPx)
            {
                wheelVisible = true;
                var rb = hudRoot.worldBound;
                float half = WheelRadiusPx + 22f;
                float cx = Mathf.Clamp(gestureAnchorPanel.x - rb.xMin, half + 8f, Mathf.Max(half + 8f, rb.width - half - 8f));
                float cy = Mathf.Clamp(gestureAnchorPanel.y - rb.yMin, half + 8f, Mathf.Max(half + 8f, rb.height - half - 8f));
                wheelCenterPanel = new Vector2(rb.xMin + cx, rb.yMin + cy);
                wheelRoot.style.translate = new Translate(cx - half, cy - half);
                HudChrome.SetDisplay(wheelRoot, DisplayStyle.Flex);
            }

            if (wheelVisible)
            {
                wheelSelected = ResolveWheelDirection(curPanel - wheelCenterPanel, WheelCenterDeadzonePx);
                if (wheelSelected != shownWheelSelected)
                {
                    shownWheelSelected = wheelSelected;
                    UpdateWheelLabels();
                    wheelCanvas.MarkDirtyRepaint();
                }
            }

            if (!stillHeld)
            {
                var chosen = wheelVisible ? wheelSelected : MapPingKind.Normal;
                var pos = gestureSimPos;
                int targetId = gestureTargetUnitId;
                CancelGesture();
                SendQuickPing(chosen, pos, targetId);
            }
        }

        public void UpdateAndProject(Camera cam, Simulation world, Simulation remote, Unit own, bool hideWorld)
        {
            if (world == null)
            {
                if (activePings.Count > 0) ClearPings();
                lastWorld = null;
                prevMatchSeq = -1;
                return;
            }
            int matchSeq = world.Rounds.Enabled ? world.Rounds.FreshMatchSeq : -1;
            if (world != lastWorld || (prevMatchSeq >= 0 && matchSeq != prevMatchSeq))
            {
                ClearPings();
                lastWorld = world;
                prevMatchSeq = matchSeq;
            }

            if (world.Rounds.TohnoMansionEvent.Active)
            {
                if (gestureActive) CancelGesture();
                if (activePings.Count > 0 || hadWorldGeometry) ClearPings();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            bool countChanged = false;
            for (int i = activePings.Count - 1; i >= 0; i--)
            {
                var p = activePings[i];
                p.Age += dt;
                if (p.Age >= p.Duration)
                {
                    activePings.RemoveAt(i);
                    countChanged = true;
                }
                else
                {
                    activePings[i] = p;
                }
            }

            if (activePings.Count == 0 || hideWorld || cam == null || worldCanvas?.panel == null)
            {
                if (hadWorldGeometry)
                {
                    projectedRings.Clear();
                    projectedRingPts.Clear();
                    projectedLines.Clear();
                    hadWorldGeometry = false;
                    worldCanvas?.MarkDirtyRepaint();
                }
                worldProjectDirty = true;
                for (int i = 0; i < badgePool.Length; i++)
                    SetBadgeVisible(badgePool[i], false);
                return;
            }

            var panel = worldCanvas.panel;
            var viewRect = worldCanvas.contentRect;
            var camW2C = cam.worldToCameraMatrix;
            var camProj = cam.projectionMatrix;
            float now = Time.unscaledTime;
            bool camOrViewChanged = camW2C != lastCamWorldToCam || camProj != lastCamProj || viewRect != lastViewRect;
            if (!worldProjectDirty && !countChanged && !camOrViewChanged && (now - lastWorldProjectTime) < StaticAnimInterval)
                return;

            worldProjectDirty = false;
            lastWorldProjectTime = now;
            lastCamWorldToCam = camW2C;
            lastCamProj = camProj;
            lastViewRect = viewRect;

            projectedRings.Clear();
            projectedRingPts.Clear();
            projectedLines.Clear();

            float cullMinX = viewRect.xMin - 380f;
            float cullMaxX = viewRect.xMax + 380f;
            float cullMinY = viewRect.yMin - 380f;
            float cullMaxY = viewRect.yMax + 380f;
            float minZ = Mathf.Max(0.35f, cam.nearClipPlane);
            var camPos = cam.transform.position;

            int badgeIdx = 0;
            for (int i = 0; i < activePings.Count; i++)
            {
                var ping = activePings[i];
                if (!ping.WorldCached)
                {
                    ping.GroundWorld = WorldScale.ToWorld(ping.SimPos) + Vector3.up * 0.04f;
                    float markR = ping.Kind == MapPingKind.Danger ? 42f : 32f;
                    var diagA = new Num.Vector2(markR, markR);
                    var diagB = new Num.Vector2(markR, -markR);
                    ping.CrossA1 = WorldScale.ToWorld(ping.SimPos - diagA) + Vector3.up * 0.04f;
                    ping.CrossA2 = WorldScale.ToWorld(ping.SimPos + diagA) + Vector3.up * 0.04f;
                    ping.CrossB1 = WorldScale.ToWorld(ping.SimPos - diagB) + Vector3.up * 0.04f;
                    ping.CrossB2 = WorldScale.ToWorld(ping.SimPos + diagB) + Vector3.up * 0.04f;
                    ping.WorldCached = true;
                    activePings[i] = ping;
                }

                // Quick frustum/distance cull: skip off-screen pings entirely (zero terrain/projection/mesh/badge cost).
                bool hasBase = TryProjectSafe(cam, panel, ping.GroundWorld, minZ, out var basePt);
                if (hasBase)
                {
                    if (basePt.x < cullMinX || basePt.x > cullMaxX || basePt.y < cullMinY || basePt.y > cullMaxY)
                        continue;
                }
                else
                {
                    // Center is behind camera; only project rings if close enough that a 1.75m ring could clip into view.
                    if ((ping.GroundWorld - camPos).sqrMagnitude > 16f)
                        continue;
                }

                float t = Mathf.Clamp01(ping.Age / Mathf.Max(0.01f, ping.Duration));
                float fade = t > 0.78f ? Mathf.Clamp01((1f - t) / 0.22f) : 1f;
                var col = ColorOf(ping.Kind);
                var core = CoreColorOf(ping.Kind);

                // Two staggered terrain-hugging expanding ground ripples (single projection pass shared by outer+inner strokes).
                for (int wave = 0; wave < 2; wave++)
                {
                    if (ping.Age < wave * 0.42f) continue;
                    float cycle = (ping.Age * 1.15f + wave * 0.5f) % 1f;
                    float ease = 1f - (1f - cycle) * (1f - cycle);
                    float radius = Mathf.Lerp(24f, 175f, ease);
                    float waveAlpha = (1f - cycle) * (1f - cycle * 0.25f) * fade;
                    if (waveAlpha <= 0.01f) continue;
                    ProjectGroundRingDual(
                        cam, panel, minZ, ping.SimPos, radius,
                        new Color(col.r, col.g, col.b, waveAlpha * 0.42f), 5.0f,
                        new Color(core.r, core.g, core.b, waveAlpha * 0.92f), 2.1f);
                }

                // Ground center marker + rising vertical light pillar.
                float pillarH = Mathf.Lerp(0.4f, 2.55f, Mathf.Clamp01(ping.Age / 0.14f));
                var topWorld = ping.GroundWorld + Vector3.up * pillarH;

                if (hasBase && TryProjectSafe(cam, panel, topWorld, minZ, out var topPt))
                {
                    float pillarAlpha = fade * (0.76f + 0.24f * Mathf.Sin(ping.Age * 9f));
                    projectedLines.Add(new ProjectedLine { A = basePt, B = topPt, Color = new Color(col.r, col.g, col.b, pillarAlpha * 0.38f), Width = 7.0f });
                    projectedLines.Add(new ProjectedLine { A = basePt, B = topPt, Color = new Color(core.r, core.g, core.b, pillarAlpha * 0.92f), Width = 2.4f });

                    // Crisp ground cross / diamond lines (using cached terrain corners).
                    if (TryProjectSafe(cam, panel, ping.CrossA1, minZ, out var p1)
                        && TryProjectSafe(cam, panel, ping.CrossA2, minZ, out var p2)
                        && TryProjectSafe(cam, panel, ping.CrossB1, minZ, out var p3)
                        && TryProjectSafe(cam, panel, ping.CrossB2, minZ, out var p4))
                    {
                        var crossCol = new Color(col.r, col.g, col.b, fade * 0.95f);
                        float w = ping.Kind == MapPingKind.Danger ? 3.2f : 2.2f;
                        projectedLines.Add(new ProjectedLine { A = p1, B = p2, Color = crossCol, Width = w });
                        projectedLines.Add(new ProjectedLine { A = p3, B = p4, Color = crossCol, Width = w });
                    }

                    // Pooled floating icon + sender/target badge above the beacon (zero Yoga layout dirties via translate).
                    bool badgeInView = topPt.x >= viewRect.xMin - 120f && topPt.x <= viewRect.xMax + 120f
                        && topPt.y >= viewRect.yMin - 60f && topPt.y <= viewRect.yMax + 120f;
                    if (badgeInView && badgeIdx < badgePool.Length)
                    {
                        var bv = badgePool[badgeIdx++];
                        float bob = Mathf.Sin(ping.Age * 6.5f) * 4.5f;
                        float popScale = ping.Age < 0.16f ? Mathf.Lerp(1.35f, 1f, ping.Age / 0.16f) : 1f;
                        float bx = topPt.x;
                        float by = topPt.y - 18f + bob;
                        if (float.IsNaN(bv.ShownPos.x)
                            || Mathf.Abs(bx - bv.ShownPos.x) >= 0.25f
                            || Mathf.Abs(by - bv.ShownPos.y) >= 0.25f)
                        {
                            bv.ShownPos = new Vector2(bx, by);
                            bv.Anchor.style.translate = new Translate(bx, by);
                        }
                        if (Mathf.Abs(fade - bv.ShownOpacity) >= 0.008f || (fade >= 0.999f && bv.ShownOpacity < 1f))
                        {
                            bv.ShownOpacity = fade >= 0.999f ? 1f : fade;
                            bv.Card.style.opacity = bv.ShownOpacity;
                        }
                        float clampedScale = popScale <= 1.001f ? 1f : popScale;
                        if (Mathf.Abs(clampedScale - bv.ShownScale) >= 0.005f)
                        {
                            bv.ShownScale = clampedScale;
                            bv.Card.style.scale = new Scale(new Vector2(clampedScale, clampedScale));
                        }

                        string glyph = GlyphOf(ping.Kind);
                        if (bv.ShownGlyph != glyph) { bv.ShownGlyph = glyph; bv.Glyph.text = glyph; }
                        if (bv.ShownBorder != col)
                        {
                            bv.ShownBorder = col;
                            HudChrome.BorderColor(bv.Emblem, col);
                            bv.Glyph.style.color = core;
                        }
                        string caption = ResolveCachedCaption(world, remote, own, ref ping);
                        activePings[i] = ping;
                        if (bv.ShownCaption != caption) { bv.ShownCaption = caption; bv.Caption.text = caption; }
                        SetBadgeVisible(bv, true);
                    }
                }
            }

            for (int i = badgeIdx; i < badgePool.Length; i++)
                SetBadgeVisible(badgePool[i], false);

            bool hasGeom = projectedRings.Count > 0 || projectedLines.Count > 0;
            if (hasGeom || hadWorldGeometry)
            {
                hadWorldGeometry = hasGeom;
                worldCanvas.MarkDirtyRepaint();
            }
        }

        void OnPingReceived(MapPingBroadcast msg)
        {
            if (IsMansionEventActive) return;
            var kind = msg.Kind <= (byte)MapPingKind.Missing ? (MapPingKind)msg.Kind : MapPingKind.Normal;
            if (activePings.Count >= MaxActivePings)
                activePings.RemoveAt(0);
            activePings.Add(new ActiveMapPing
            {
                Kind = kind,
                SimPos = new Num.Vector2(msg.SimX, msg.SimY),
                SenderUnitId = msg.SenderUnitId,
                TargetUnitId = msg.TargetUnitId,
                Team = msg.Team,
                Age = 0f,
                Duration = PingDuration,
            });
            worldProjectDirty = true;
            GameAudioManager.PlayMapPing(kind);
        }

        bool TryProjectSafe(Camera cam, IPanel panel, Vector3 worldPos, float minZ, out Vector2 local)
        {
            var screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z < minZ)
            {
                local = default;
                return false;
            }
            var panelPt = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            local = worldCanvas.WorldToLocal(panelPt);
            return float.IsFinite(local.x) && float.IsFinite(local.y);
        }

        void ProjectGroundRingDual(
            Camera cam, IPanel panel, float minZ, Num.Vector2 center, float radius,
            Color outerColor, float outerWidth, Color innerColor, float innerWidth)
        {
            var unit = HudMeshBuilder.GetUnitCircle(RingSegments);
            int start = projectedRingPts.Count;
            int count = 0;
            for (int k = 0; k <= RingSegments; k++)
            {
                var u = unit[k];
                var simPt = new Num.Vector2(center.X + u.x * radius, center.Y + u.y * radius);
                if (TryProjectSafe(cam, panel, WorldScale.ToWorld(simPt) + Vector3.up * 0.04f, minZ, out var local))
                {
                    projectedRingPts.Add(local);
                    count++;
                }
                else
                {
                    if (count >= 2)
                    {
                        projectedRings.Add(new ProjectedSegment { Start = start, Count = count, Color = outerColor, Width = outerWidth, Closed = false });
                        projectedRings.Add(new ProjectedSegment { Start = start, Count = count, Color = innerColor, Width = innerWidth, Closed = false });
                    }
                    start = projectedRingPts.Count;
                    count = 0;
                }
            }
            if (count >= 2)
            {
                bool closed = count == RingSegments + 1;
                projectedRings.Add(new ProjectedSegment { Start = start, Count = count, Color = outerColor, Width = outerWidth, Closed = closed });
                projectedRings.Add(new ProjectedSegment { Start = start, Count = count, Color = innerColor, Width = innerWidth, Closed = closed });
            }
        }

        void DrawWorldCanvas(MeshGenerationContext ctx)
        {
            if (projectedRings.Count == 0 && projectedLines.Count == 0) return;
            worldMesh.Clear();
            for (int i = 0; i < projectedRings.Count; i++)
            {
                var seg = projectedRings[i];
                if (seg.Count < 2) continue;
                worldMesh.AddPolyline(projectedRingPts, seg.Start, seg.Count, seg.Width, seg.Color, seg.Closed);
            }
            for (int i = 0; i < projectedLines.Count; i++)
            {
                var ln = projectedLines[i];
                worldMesh.AddLine(ln.A, ln.B, ln.Width, ln.Color);
            }
            worldMesh.Flush(ctx);
        }

        void DrawWheelCanvas(MeshGenerationContext ctx)
        {
            var rect = wheelCanvas.contentRect;
            if (rect.width <= 4f || rect.height <= 4f) return;
            var p = ctx.painter2D;
            var c = rect.center;
            float outerR = WheelRadiusPx;
            float innerR = WheelCenterDeadzonePx;

            // Translucent dark backdrop disc.
            p.fillColor = new Color(0.04f, 0.06f, 0.10f, 0.86f);
            p.BeginPath();
            p.Arc(c, outerR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();

            // Highlight active sector wedge (or center disc for Normal).
            if (wheelSelected != MapPingKind.Normal)
            {
                float startDeg = wheelSelected switch
                {
                    MapPingKind.Danger => -135f,
                    MapPingKind.OnMyWay => -45f,
                    MapPingKind.Assist => 45f,
                    MapPingKind.Missing => 135f,
                    _ => -135f,
                };
                var col = ColorOf(wheelSelected);
                p.fillColor = new Color(col.r, col.g, col.b, 0.34f);
                p.BeginPath();
                p.MoveTo(c);
                p.Arc(c, outerR - 1f, Angle.Degrees(startDeg), Angle.Degrees(startDeg + 90f));
                p.ClosePath();
                p.Fill();

                p.strokeColor = col;
                p.lineWidth = 2.6f;
                p.BeginPath();
                p.Arc(c, outerR - 1f, Angle.Degrees(startDeg), Angle.Degrees(startDeg + 90f));
                p.Stroke();
            }

            // Diagonal sector dividers.
            p.strokeColor = new Color(0.68f, 0.72f, 0.80f, 0.28f);
            p.lineWidth = 1.2f;
            for (int i = 0; i < 4; i++)
            {
                float rad = (45f + i * 90f) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                p.BeginPath();
                p.MoveTo(c + dir * innerR);
                p.LineTo(c + dir * outerR);
                p.Stroke();
            }

            // Outer rim.
            p.strokeColor = HudTheme.GoldLine;
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.Arc(c, outerR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Stroke();

            // Center disc.
            var centerCol = ColorOf(MapPingKind.Normal);
            bool centerHot = wheelSelected == MapPingKind.Normal;
            p.fillColor = centerHot
                ? new Color(centerCol.r, centerCol.g, centerCol.b, 0.36f)
                : new Color(0.06f, 0.08f, 0.12f, 0.96f);
            p.BeginPath();
            p.Arc(c, innerR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();

            p.strokeColor = centerHot ? centerCol : HudTheme.LineStrong;
            p.lineWidth = centerHot ? 2.2f : 1.4f;
            p.BeginPath();
            p.Arc(c, innerR, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Stroke();
        }

        void UpdateWheelLabels()
        {
            wheelCenterLabel.style.color = wheelSelected == MapPingKind.Normal ? CoreColorOf(MapPingKind.Normal) : HudTheme.Muted;
            for (int i = 0; i < 4; i++)
            {
                bool active = wheelSelected == WheelKinds[i];
                wheelSectorLabels[i].style.color = active ? CoreColorOf(WheelKinds[i]) : HudTheme.Muted;
            }
        }

        static void SetBadgeVisible(BadgeView bv, bool visible)
        {
            if (bv?.Anchor == null || bv.ShownVisible == visible) return;
            bv.ShownVisible = visible;
            bv.Anchor.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        static BadgeView CreateBadgeView()
        {
            // Outer anchor moves purely via transform translate (zero Yoga layout dirties), matching UnitBars;
            // inner card keeps (-50%, -100%) bottom-center pivot + opacity + pop scale.
            var anchor = new VisualElement { pickingMode = PickingMode.Ignore };
            anchor.style.position = Position.Absolute;
            anchor.style.left = 0f;
            anchor.style.top = 0f;
            anchor.style.visibility = Visibility.Hidden;

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            card.style.alignItems = Align.Center;
            card.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-100f));

            var emblem = new VisualElement { pickingMode = PickingMode.Ignore };
            emblem.style.width = 28f;
            emblem.style.height = 28f;
            emblem.style.alignItems = Align.Center;
            emblem.style.justifyContent = Justify.Center;
            emblem.style.backgroundColor = new Color(0.05f, 0.07f, 0.11f, 0.90f);
            HudChrome.Border(emblem, 2f, HudTheme.Gold, 14f);

            var glyph = HudChrome.AddLabel(emblem, "!", 15f, HudTheme.GoldBright, bold: true, center: true);

            var caption = new Label { pickingMode = PickingMode.Ignore };
            caption.style.marginTop = 2f;
            caption.style.paddingLeft = caption.style.paddingRight = 6f;
            caption.style.paddingTop = caption.style.paddingBottom = 1f;
            caption.style.backgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.84f);
            caption.style.fontSize = 10f;
            caption.style.unityFontStyleAndWeight = FontStyle.Bold;
            caption.style.color = HudTheme.Text;
            caption.style.whiteSpace = WhiteSpace.NoWrap;
            HudChrome.Border(caption, 1f, HudTheme.LineStrong, 3f);

            card.Add(emblem);
            card.Add(caption);
            anchor.Add(card);
            return new BadgeView { Anchor = anchor, Card = card, Emblem = emblem, Glyph = glyph, Caption = caption };
        }

        static Label BuildWheelLabel(string text, float fontSize, bool bold)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.fontSize = fontSize;
            lbl.style.color = HudTheme.Muted;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            if (bold) lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            return lbl;
        }

        static string ResolveCachedCaption(Simulation world, Simulation remote, Unit own, ref ActiveMapPing ping)
        {
            int state = 0;
            Unit visibleTarget = null;
            if (ping.TargetUnitId >= 0)
            {
                var rawTarget = (remote ?? world).GetUnit(ping.TargetUnitId) ?? world.GetUnit(ping.TargetUnitId);
                if (rawTarget != null && !string.IsNullOrEmpty(rawTarget.Loadout)
                    && (own == null || rawTarget.Team == own.Team || (remote ?? world).IsVisibleTo(rawTarget, own)))
                {
                    state = 1;
                    visibleTarget = rawTarget;
                }
            }
            if (ping.CachedCaption != null && ping.CachedCaptionState == state)
                return ping.CachedCaption;

            ping.CachedCaptionState = state;
            string label = LabelOf(ping.Kind);
            if (visibleTarget != null)
            {
                string targetName = HeroVisual.For(visibleTarget.Loadout).ShortName;
                ping.CachedCaption = !string.IsNullOrEmpty(targetName) ? $"{label}: {targetName}" : label;
                return ping.CachedCaption;
            }
            var sender = ping.SenderUnitId >= 0 ? world.GetUnit(ping.SenderUnitId) : null;
            string senderName = sender != null && !string.IsNullOrEmpty(sender.Loadout)
                ? HeroVisual.For(sender.Loadout).ShortName
                : "";
            ping.CachedCaption = !string.IsNullOrEmpty(senderName) ? $"{label} · {senderName}" : label;
            return ping.CachedCaption;
        }

        static bool IsTriggerBaseHeld(InputBind bind, Keyboard kb, Mouse mouse)
        {
            if (bind.IsEmpty || bind.UsesWheel) return false;
            if (bind.Mouse != BindMouseButton.None)
            {
                if (mouse == null) return false;
                return bind.Mouse switch
                {
                    BindMouseButton.Left => mouse.leftButton.isPressed,
                    BindMouseButton.Right => mouse.rightButton.isPressed,
                    BindMouseButton.Middle => mouse.middleButton.isPressed,
                    BindMouseButton.Back => mouse.backButton.isPressed,
                    BindMouseButton.Forward => mouse.forwardButton.isPressed,
                    _ => false,
                };
            }
            if (kb == null || bind.Key == Key.None) return false;
            var ctrl = kb[bind.Key];
            return ctrl != null && ctrl.isPressed;
        }

        internal static MapPingKind ResolveWheelDirection(Vector2 deltaPanel, float deadzonePx = WheelCenterDeadzonePx)
        {
            if (deltaPanel.sqrMagnitude < deadzonePx * deadzonePx)
                return MapPingKind.Normal;
            if (Mathf.Abs(deltaPanel.y) >= Mathf.Abs(deltaPanel.x))
                return deltaPanel.y < 0f ? MapPingKind.Danger : MapPingKind.Assist;
            return deltaPanel.x > 0f ? MapPingKind.OnMyWay : MapPingKind.Missing;
        }

        internal static Color ColorOf(MapPingKind kind) => kind switch
        {
            MapPingKind.Danger => HudTheme.Hex(0xFF3B44),
            MapPingKind.OnMyWay => HudTheme.Hex(0x4AE678),
            MapPingKind.Assist => HudTheme.Hex(0x4DA8FF),
            MapPingKind.Missing => HudTheme.Hex(0xF5B841),
            _ => HudTheme.Hex(0x54E0FF),
        };

        internal static Color CoreColorOf(MapPingKind kind) => kind switch
        {
            MapPingKind.Danger => HudTheme.Hex(0xFFD6D8),
            MapPingKind.OnMyWay => HudTheme.Hex(0xD8FFE4),
            MapPingKind.Assist => HudTheme.Hex(0xDCEEFF),
            MapPingKind.Missing => HudTheme.Hex(0xFFF2C6),
            _ => HudTheme.Hex(0xFFF4C8),
        };

        internal static string GlyphOf(MapPingKind kind) => kind switch
        {
            MapPingKind.Danger => "✕",
            MapPingKind.OnMyWay => "»",
            MapPingKind.Assist => "+",
            MapPingKind.Missing => "?",
            _ => "!",
        };

        internal static string LabelOf(MapPingKind kind) => kind switch
        {
            MapPingKind.Danger => "Опасность",
            MapPingKind.OnMyWay => "Иду",
            MapPingKind.Assist => "Помощь",
            MapPingKind.Missing => "Враг?",
            _ => "Внимание",
        };
    }
}
