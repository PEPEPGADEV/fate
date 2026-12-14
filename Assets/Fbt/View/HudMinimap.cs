using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Bottom-left framed minimap ported from fate-standalone HudMinimap:
    /// Arena/UBW/AOTK zone buttons, baked Fuyuki top-down map with MapNavGrid procedural fallback,
    /// fog-safe unit markers, capture zone ring, camera viewport box,
    /// LMB press/drag camera pan, and RMB move order.
    /// </summary>
    internal sealed class HudMinimap
    {
        internal const float AspectRatio = 300f / 164f;
        internal const float ZonePad = 150f;
        const float FallbackArenaHalf = 3000f;
        const int FogTexWidth = 180;
        const int FogTexHeight = 100;

        static readonly (string Id, string Label)[] ZoneDefs =
        {
            ("arena", "Арена"),
            ("ubw", "UBW"),
            ("aotk", "AOTK"),
        };

        static readonly Color GroundColor = HudTheme.Hex(0x3A4F4A);
        static readonly Color BlockedColor = HudTheme.Hex(0x10161B);
        static readonly Color TreeColor = HudTheme.Hex(0x1F4A2C);
        static readonly Color SelfHalo = HudTheme.Hex(0xF4EFE3);
        static readonly Color CamBoxColor = new Color(0.91f, 0.90f, 0.87f, 0.90f);

        struct Marker
        {
            public Num.Vector2 SimPos;
            public bool IsSelf;
            public byte ColorKind; // 0 = friend green, 1 = spectator team 0 blue, 2 = enemy / team 1 red
            public bool IsHero;
            public bool IsMaster;
        }

        readonly GameNet net;
        readonly PlayerInput playerInput;
        readonly Action<Num.Vector2> onMoveOrder;
        MapPingController pingController;
        readonly VisualElement container;
        readonly VisualElement canvasHost;
        readonly VisualElement mapImage;
        readonly VisualElement fogLayer;
        readonly VisualElement overlay;
        readonly Dictionary<string, Button> zoneButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly Dictionary<string, Rect> zoneWalks = new Dictionary<string, Rect>(StringComparer.Ordinal);
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        readonly List<Texture2D> proceduralTextures = new List<Texture2D>();
        readonly List<Marker> markers = new List<Marker>(16);

        Texture2D fogTex;
        byte[] fogBytes;
        int shownFogVersion = -1;
        Rect shownFogBounds;
        bool hasOverlayHash;
        ulong lastOverlayHash;

        FollowCamera followCam;
        MapWorld boundMap;
        bool initializedMetadata;
        Vector3 lastCamPos = new Vector3(float.NaN, 0f, 0f);
        Quaternion lastCamRot;
        float lastCamFov;
        float lastCamAspect;
        string activeZone = MapWorld.ArenaZone;
        string styledZone = "";
        string shownTexZone = "";
        Rect bounds = new Rect(-FallbackArenaHalf, -FallbackArenaHalf, FallbackArenaHalf * 2f, FallbackArenaHalf * 2f);
        Num.Vector2 camSimPos;
        Vector2 camHalfExtents = new Vector2(1500f, 900f);
        bool hasCaptureZone;
        bool captureZoneActive;
        Num.Vector2 captureZoneCenter;
        float captureZoneRadius;
        Color captureZoneColor;
        bool hasBaseZones;
        bool baseBuyLocked;
        Num.Vector2 ownBaseCenter;
        Num.Vector2 enemyBaseCenter;
        bool dragging;
        int capturedPointerId = -1;
        bool canIssueMoveOrders;
        float nextRefreshTime;

        public VisualElement Root => container;

        internal void SetPingController(MapPingController controller) => pingController = controller;

        internal bool TryScreenToSimPos(Vector2 screenPos, out Num.Vector2 simPos)
        {
            simPos = default;
            if (container == null || container.style.display == DisplayStyle.None || canvasHost?.panel == null)
                return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(canvasHost.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var wb = canvasHost.worldBound;
            if (!wb.Contains(panelPos) || wb.width <= 1f || wb.height <= 1f)
                return false;
            simPos = ToSource(new Vector2(panelPos.x - wb.xMin, panelPos.y - wb.yMin), bounds, wb.size);
            return true;
        }

        public HudMinimap(VisualElement root, GameNet net, PlayerInput playerInput, Action<Num.Vector2> onMoveOrder = null)
        {
            this.net = net;
            this.playerInput = playerInput;
            this.onMoveOrder = onMoveOrder;
            container = root.Q("minimap-panel");
            if (container == null) return;

            ChamferFrame.Attach(container, cut: 9f, border: HudTheme.FrameEdge, accent: HudTheme.Gold, shadow: 5f, sheen: 0.07f);

            var zoneRow = container.Q("minimap-zones");
            if (zoneRow != null)
            {
                for (int i = 0; i < ZoneDefs.Length; i++)
                {
                    string id = ZoneDefs[i].Id;
                    var btn = zoneRow.Q<Button>($"minimap-zone-{id}");
                    if (btn == null) continue;
                    string capturedId = id;
                    btn.clicked += () => OnZoneClicked(capturedId);
                    zoneButtons[capturedId] = btn;
                }
            }

            canvasHost = container.Q("minimap-canvas");
            mapImage = container.Q("minimap-image");
            if (canvasHost != null)
            {
                fogLayer = new VisualElement { pickingMode = PickingMode.Ignore };
                fogLayer.AddToClassList("minimap-image");
                fogLayer.StretchToParentSize();
                fogLayer.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                fogLayer.style.display = DisplayStyle.None;
                canvasHost.Add(fogLayer);

                overlay = new VisualElement { pickingMode = PickingMode.Ignore };
                overlay.StretchToParentSize();
                overlay.generateVisualContent += DrawOverlay;
                canvasHost.Add(overlay);

                canvasHost.RegisterCallback<PointerDownEvent>(OnPointerDown);
                canvasHost.RegisterCallback<PointerMoveEvent>(OnPointerMove);
                canvasHost.RegisterCallback<PointerUpEvent>(OnPointerUp);
                canvasHost.RegisterCallback<PointerCaptureOutEvent>(_ => { dragging = false; capturedPointerId = -1; });
            }
        }

        void ReleaseDragCapture()
        {
            dragging = false;
            int ptrId = capturedPointerId;
            capturedPointerId = -1;
            if (canvasHost != null && ptrId >= 0 && canvasHost.HasPointerCapture(ptrId))
                canvasHost.ReleasePointer(ptrId);
        }

        public void Dispose()
        {
            ReleaseDragCapture();
            for (int i = 0; i < proceduralTextures.Count; i++)
            {
                if (proceduralTextures[i] != null) UnityEngine.Object.Destroy(proceduralTextures[i]);
            }
            proceduralTextures.Clear();
            textures.Clear();
            shownFogVersion = -1;
            shownFogBounds = default;
            hasOverlayHash = false;
            if (fogTex != null)
            {
                UnityEngine.Object.Destroy(fogTex);
                fogTex = null;
                if (fogLayer != null) fogLayer.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            }
        }

        internal static Rect ComputeZoneRect(Rect rawWalk)
        {
            if (rawWalk.width <= 0f || rawWalk.height <= 0f) return default;
            var padded = new Rect(
                rawWalk.xMin - ZonePad,
                rawWalk.yMin - ZonePad,
                rawWalk.width + ZonePad * 2f,
                rawWalk.height + ZonePad * 2f);
            float w = Mathf.Max(padded.width, padded.height * AspectRatio);
            float h = w / AspectRatio;
            var c = padded.center;
            return new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
        }

        internal static Vector2 ToView(Num.Vector2 simPos, Rect mapBounds, Vector2 viewSize)
        {
            if (mapBounds.width <= 0.001f || mapBounds.height <= 0.001f) return Vector2.zero;
            float sx = (simPos.X - mapBounds.xMin) / mapBounds.width;
            float sy = (simPos.Y - mapBounds.yMin) / mapBounds.height;
            return new Vector2(sx * viewSize.x, (1f - sy) * viewSize.y);
        }

        internal static Num.Vector2 ToSource(Vector2 viewPoint, Rect mapBounds, Vector2 viewSize)
        {
            if (viewSize.x <= 0.001f || viewSize.y <= 0.001f) return default;
            float sx = Mathf.Clamp01(viewPoint.x / viewSize.x);
            float sy = Mathf.Clamp01(viewPoint.y / viewSize.y);
            return new Num.Vector2(
                mapBounds.xMin + sx * mapBounds.width,
                mapBounds.yMin + (1f - sy) * mapBounds.height);
        }

        public void Update(Simulation world, Simulation remote, Unit own, bool visible)
        {
            if (container == null) return;
            bool show = visible && world != null;
            HudChrome.SetDisplay(container, show);
            if (!show)
            {
                ReleaseDragCapture();
                canIssueMoveOrders = false;
                hasOverlayHash = false;
                return;
            }
            canIssueMoveOrders = own != null || (playerInput != null && playerInput.CommandHeroId >= 0);

            SyncMapMetadata();

            float now = Time.unscaledTime;
            if (now < nextRefreshTime) return;
            nextRefreshTime = now + (1f / 30f);

            UpdateCameraBox();
            AutoSelectZoneFromCamera();
            UpdateBoundsAndTexture();
            UpdateZoneButtons();
            UpdateFogLayer();

            markers.Clear();
            int ownTeam = own != null ? own.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            int ownId = own?.Id ?? -1;

            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                bool isOwn = predicted.Id == ownId;
                var remoteUnit = !isOwn && remote != null ? remote.GetUnit(predicted.Id) : null;
                var drawnWorld = remoteUnit != null ? remote : world;
                var u = remoteUnit ?? predicted;
                if (u == null || !u.IsAlive) continue;
                if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active) continue;

                bool sameOwnTeam = own != null && u.Team == own.Team;
                if (own != null && !sameOwnTeam && (u.IsHiddenFromMap || drawnWorld.IsCamouflagedFrom(u, own) || !drawnWorld.IsVisibleTo(u, own)))
                    continue;
                if (own == null && u.IsHiddenFromMap)
                    continue;

                HudChrome.ResolveTeamRelation(u, own, out bool isAlly, out bool isTeamColorMode);
                byte colorKind = isTeamColorMode ? (u.Team == 0 ? (byte)1 : (byte)2)
                    : isAlly ? (byte)0
                    : (byte)2;

                markers.Add(new Marker
                {
                    SimPos = u.Position,
                    IsSelf = isOwn,
                    ColorKind = colorKind,
                    IsHero = u.Kind == UnitKind.Hero,
                    IsMaster = u.Kind == UnitKind.Master,
                });
            }

            hasBaseZones = world.Rounds.Enabled && string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            if (hasBaseZones)
            {
                baseBuyLocked = world.Rounds.InBuyPhase;
                ownBaseCenter = world.Rounds.SpawnOf(ownTeam);
                enemyBaseCenter = world.Rounds.SpawnOf(1 - ownTeam);
            }

            hasCaptureZone = world.Rounds.Enabled && world.Rounds.HasCaptureZone;
            if (hasCaptureZone)
            {
                captureZoneActive = world.Rounds.IsCaptureZoneActive;
                captureZoneCenter = world.Rounds.ZoneCenter;
                captureZoneRadius = world.Rounds.ZoneRadius;
                float pAlly = world.Rounds.ZoneProgressOf(ownTeam);
                float pEnemy = world.Rounds.ZoneProgressOf(1 - ownTeam);
                captureZoneColor = !captureZoneActive
                    ? new Color(0.78f, 0.82f, 0.88f, 0.65f)
                    : world.Rounds.ZoneContested
                        ? HudTheme.Gold
                        : pAlly > pEnemy + 0.05f ? HudTheme.Mana
                        : pEnemy > pAlly + 0.05f ? HudTheme.Enemy
                        : new Color(0.88f, 0.80f, 0.56f, 0.85f);
            }

            ulong overlayHash = ComputeOverlayHash();
            if (!hasOverlayHash || overlayHash != lastOverlayHash)
            {
                hasOverlayHash = true;
                lastOverlayHash = overlayHash;
                overlay?.MarkDirtyRepaint();
            }
        }

        ulong ComputeOverlayHash()
        {
            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;
            static ulong Mix(ulong h, int v) => unchecked((h ^ (uint)v) * fnvPrime);
            static ulong MixQ(ulong h, float v) => Mix(h, float.IsNaN(v) ? int.MinValue : Mathf.RoundToInt(v * 2f));

            ulong hash = fnvOffset;
            if (overlay != null)
            {
                var sz = overlay.contentRect.size;
                hash = MixQ(MixQ(hash, sz.x), sz.y);
            }
            hash = MixQ(MixQ(MixQ(MixQ(hash, bounds.xMin), bounds.yMin), bounds.width), bounds.height);
            hash = MixQ(MixQ(hash, camSimPos.X), camSimPos.Y);
            hash = MixQ(MixQ(hash, camHalfExtents.x), camHalfExtents.y);

            hash = Mix(hash, hasBaseZones ? (baseBuyLocked ? 2 : 1) : 0);
            if (hasBaseZones)
            {
                hash = MixQ(MixQ(hash, ownBaseCenter.X), ownBaseCenter.Y);
                hash = MixQ(MixQ(hash, enemyBaseCenter.X), enemyBaseCenter.Y);
            }

            hash = Mix(hash, hasCaptureZone ? (captureZoneActive ? 2 : 1) : 0);
            if (hasCaptureZone)
            {
                Color32 c32 = captureZoneColor;
                hash = MixQ(MixQ(MixQ(hash, captureZoneCenter.X), captureZoneCenter.Y), captureZoneRadius);
                hash = Mix(hash, c32.r | (c32.g << 8) | (c32.b << 16) | (c32.a << 24));
            }

            hash = Mix(hash, markers.Count);
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                int flags = (m.IsSelf ? 1 : 0) | ((m.ColorKind & 3) << 1) | (m.IsHero ? 8 : 0) | (m.IsMaster ? 16 : 0);
                hash = Mix(MixQ(MixQ(hash, m.SimPos.X), m.SimPos.Y), flags);
            }
            var pings = pingController?.ActivePings;
            int pingCount = pings != null ? pings.Count : 0;
            hash = Mix(hash, pingCount);
            for (int i = 0; i < pingCount; i++)
            {
                var ping = pings[i];
                hash = Mix(Mix(MixQ(MixQ(hash, ping.SimPos.X), ping.SimPos.Y), (int)ping.Kind), Mathf.FloorToInt(ping.Age * 24f));
            }
            return hash;
        }

        void SyncMapMetadata()
        {
            var mw = MapWorld.Current;
            if (mw == boundMap && initializedMetadata) return;
            boundMap = mw;
            initializedMetadata = true;
            lastCamPos = new Vector3(float.NaN, 0f, 0f);
            zoneWalks.Clear();
            Dispose();
            shownTexZone = "";

            if (mw != null && mw.Metadata != null)
            {
                if (mw.Metadata.Zones != null)
                {
                    for (int i = 0; i < mw.Metadata.Zones.Length; i++)
                    {
                        var z = mw.Metadata.Zones[i];
                        if (!string.IsNullOrEmpty(z.Name) && z.WalkBounds.width > 0f && z.WalkBounds.height > 0f)
                            zoneWalks[z.Name] = z.WalkBounds;
                    }
                }
                if (!zoneWalks.ContainsKey(MapWorld.ArenaZone) && mw.Metadata.WalkBounds.width > 0f)
                    zoneWalks[MapWorld.ArenaZone] = mw.Metadata.WalkBounds;
            }
            else
            {
                zoneWalks[MapWorld.ArenaZone] = new Rect(-FallbackArenaHalf, -FallbackArenaHalf, FallbackArenaHalf * 2f, FallbackArenaHalf * 2f);
            }

            foreach (var kv in zoneButtons)
            {
                bool present = zoneWalks.ContainsKey(kv.Key);
                HudChrome.SetDisplay(kv.Value, present);
            }
        }

        void UpdateCameraBox()
        {
            var cam = HudChrome.MainCamera;
            if (cam == null) return;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            float fov = cam.fieldOfView;
            float aspect = cam.aspect;
            if (!float.IsNaN(lastCamPos.x)
                && (pos - lastCamPos).sqrMagnitude < 0.0004f
                && Quaternion.Angle(rot, lastCamRot) < 0.05f
                && Mathf.Abs(fov - lastCamFov) < 0.01f
                && Mathf.Abs(aspect - lastCamAspect) < 0.001f)
            {
                return;
            }
            lastCamPos = pos;
            lastCamRot = rot;
            lastCamFov = fov;
            lastCamAspect = aspect;

            var centerRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (TryRayGround(centerRay, out var center))
            {
                camSimPos = center;
                var blRay = cam.ViewportPointToRay(new Vector3(0f, 0f, 0f));
                var trRay = cam.ViewportPointToRay(new Vector3(1f, 1f, 0f));
                if (TryRayGround(blRay, out var bl) && TryRayGround(trRay, out var tr))
                {
                    float hw = Mathf.Clamp(Mathf.Abs(tr.X - bl.X) * 0.5f, 400f, 4500f);
                    float hh = Mathf.Clamp(Mathf.Abs(tr.Y - bl.Y) * 0.5f, 250f, 3000f);
                    camHalfExtents = new Vector2(hw, hh);
                }
            }
        }

        static bool TryRayGround(Ray ray, out Num.Vector2 simPos)
        {
            if (MapWorld.Current != null && MapWorld.Current.RayGround(ray, out simPos))
                return true;
            if (Mathf.Abs(ray.direction.y) < 0.0001f) { simPos = default; return false; }
            float t = -ray.origin.y / ray.direction.y;
            if (t <= 0f) { simPos = default; return false; }
            simPos = WorldScale.ToSim(ray.origin + ray.direction * t);
            return true;
        }

        void AutoSelectZoneFromCamera()
        {
            if (zoneWalks.Count <= 1)
            {
                activeZone = MapWorld.ArenaZone;
                return;
            }
            var pt = new Vector2(camSimPos.X, camSimPos.Y);
            for (int i = 0; i < ZoneDefs.Length; i++)
            {
                string id = ZoneDefs[i].Id;
                if (!zoneWalks.TryGetValue(id, out var raw)) continue;
                var zr = ComputeZoneRect(raw);
                var expanded = new Rect(zr.xMin - 600f, zr.yMin - 600f, zr.width + 1200f, zr.height + 1200f);
                if (expanded.Contains(pt))
                {
                    activeZone = id;
                    return;
                }
            }
        }

        void UpdateBoundsAndTexture()
        {
            if (zoneWalks.TryGetValue(activeZone, out var raw))
                bounds = ComputeZoneRect(raw);
            else
                bounds = ComputeZoneRect(new Rect(-FallbackArenaHalf, -FallbackArenaHalf, FallbackArenaHalf * 2f, FallbackArenaHalf * 2f));

            if (shownTexZone == activeZone || mapImage == null) return;
            shownTexZone = activeZone;
            var tex = ResolveZoneTexture(activeZone);
            mapImage.style.backgroundImage = tex != null
                ? new StyleBackground(tex)
                : new StyleBackground(StyleKeyword.None);
        }

        Texture2D ResolveZoneTexture(string zoneName)
        {
            if (textures.TryGetValue(zoneName, out var cached)) return cached;

            if (boundMap != null)
            {
                var baked = Resources.Load<Texture2D>($"Hud/minimap_{zoneName}");
                if (baked != null)
                {
                    textures[zoneName] = baked;
                    return baked;
                }
            }

            var nav = boundMap != null ? boundMap.Nav : null;
            if (nav != null && nav.IsLoaded && bounds.width > 0f)
            {
                int w = 256;
                int h = Mathf.Max(32, Mathf.RoundToInt(w / AspectRatio));
                var tex = new Texture2D(w, h, TextureFormat.RGB24, mipChain: false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var pixels = new Color32[w * h];
                var cGround = (Color32)GroundColor;
                var cBlocked = (Color32)BlockedColor;
                var cTree = (Color32)TreeColor;
                for (int py = 0; py < h; py++)
                {
                    float simY = bounds.yMin + ((py + 0.5f) / h) * bounds.height;
                    int rowOffset = py * w;
                    for (int px = 0; px < w; px++)
                    {
                        float simX = bounds.xMin + ((px + 0.5f) / w) * bounds.width;
                        pixels[rowOffset + px] = nav.HasTree(simX, simY) ? cTree
                            : nav.IsWalkablePoint(simX, simY) ? cGround
                            : cBlocked;
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                proceduralTextures.Add(tex);
                textures[zoneName] = tex;
                return tex;
            }

            textures[zoneName] = null;
            return null;
        }

        void UpdateZoneButtons()
        {
            if (styledZone == activeZone) return;
            styledZone = activeZone;
            foreach (var kv in zoneButtons)
                HudChrome.SetClass(kv.Value, "active", kv.Key == activeZone);
        }

        void OnZoneClicked(string zoneId)
        {
            GameAudioManager.PlayUiClick();
            activeZone = zoneId;
            if (boundMap != null) boundMap.ShowZone(zoneId);
            UpdateBoundsAndTexture();
            UpdateZoneButtons();
            UpdateFogLayer();
            if (zoneWalks.TryGetValue(zoneId, out var raw))
            {
                var c = raw.center;
                PanCameraTo(new Num.Vector2(c.x, c.y));
            }
        }

        void UpdateFogLayer()
        {
            if (fogLayer == null) return;
            if (!FogOfWarView.IsActive || bounds.width <= 0f || bounds.height <= 0f)
            {
                HudChrome.SetDisplay(fogLayer, DisplayStyle.None);
                shownFogVersion = -1;
                return;
            }

            if (fogTex == null)
            {
                fogTex = new Texture2D(FogTexWidth, FogTexHeight, TextureFormat.RGBA32, mipChain: false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "MinimapFog",
                };
                fogBytes ??= new byte[FogTexWidth * FogTexHeight * 4];
                fogLayer.style.backgroundImage = new StyleBackground(fogTex);
                shownFogVersion = -1;
            }
            HudChrome.SetDisplay(fogLayer, DisplayStyle.Flex);

            int texVer = FogOfWarView.MinimapVersion;
            if (shownFogVersion == texVer && shownFogBounds == bounds)
                return;

            shownFogVersion = texVer;
            shownFogBounds = bounds;
            FogOfWarView.SampleMinimapRect(bounds, FogTexWidth, FogTexHeight, fogBytes);
            fogTex.LoadRawTextureData(fogBytes);
            fogTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        void OnPointerDown(PointerDownEvent e)
        {
            if (canvasHost == null) return;
            var size = canvasHost.contentRect.size;
            var simPos = ToSource(e.localPosition, bounds, size);

            if (e.button == 0)
            {
                e.StopPropagation();
                if (e.altKey && pingController != null)
                {
                    ReleaseDragCapture();
                    if (e.ctrlKey) pingController.SendQuickPing(MapPingKind.Danger, simPos, -1);
                    else pingController.BeginMouseGesture(e.position, simPos, -1);
                    return;
                }
                ReleaseDragCapture();
                dragging = true;
                capturedPointerId = e.pointerId;
                canvasHost.CapturePointer(e.pointerId);
                PanCameraTo(simPos);
            }
            else if (e.button == 1)
            {
                e.StopPropagation();
                bool canMove = canIssueMoveOrders && (playerInput != null ? playerInput.CommandHeroId >= 0 : net?.Client?.OwnUnit != null);
                if (!canMove) return;
                if (playerInput != null)
                    playerInput.QueueCommandOrder(Order.Move(simPos).WithMaster(playerInput.IsCommandingMaster));
                else if (net != null)
                {
                    var move = Order.Move(simPos);
                    if (GameSettings.Current.CancelActionOnlyWithStop) move = move.WithNoCancel();
                    net.QueueOrder(move);
                }
                onMoveOrder?.Invoke(simPos);
            }
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (!dragging || canvasHost == null) return;
            if ((e.pressedButtons & 1) == 0)
            {
                ReleaseDragCapture();
                if (canvasHost.HasPointerCapture(e.pointerId))
                    canvasHost.ReleasePointer(e.pointerId);
                return;
            }
            e.StopPropagation();
            var simPos = ToSource(e.localPosition, bounds, canvasHost.contentRect.size);
            PanCameraTo(simPos);
        }

        void OnPointerUp(PointerUpEvent e)
        {
            if (e.button == 0 || !dragging)
            {
                if (canvasHost != null && canvasHost.HasPointerCapture(e.pointerId))
                    canvasHost.ReleasePointer(e.pointerId);
                if (capturedPointerId == e.pointerId) capturedPointerId = -1;
            }
            if (e.button != 0 || !dragging) return;
            dragging = false;
            e.StopPropagation();
        }

        void PanCameraTo(Num.Vector2 simPos)
        {
            if (followCam == null) followCam = UnityEngine.Object.FindFirstObjectByType<FollowCamera>();
            if (followCam == null) return;
            if (boundMap != null && boundMap.ShownZone != activeZone)
                boundMap.ShowZone(activeZone);
            followCam.CenterOn(WorldScale.ToWorld(simPos));
        }

        void DrawOverlay(MeshGenerationContext ctx)
        {
            var rect = overlay.contentRect;
            if (rect.width <= 4f || rect.height <= 4f || bounds.width <= 0.001f) return;
            var p = ctx.painter2D;

            // 0. Base shop & pre-round barrier rings.
            if (hasBaseZones)
            {
                float baseR = Mathf.Max(4f, (RoundState.BaseShopRadius / bounds.width) * rect.width);
                var ownC = ToView(ownBaseCenter, bounds, rect.size);
                if (rect.Contains(ownC))
                {
                    p.fillColor = baseBuyLocked
                        ? new Color(0.28f, 0.78f, 1f, 0.16f)
                        : new Color(0.95f, 0.78f, 0.36f, 0.13f);
                    p.BeginPath();
                    p.Arc(ownC, baseR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Fill();

                    p.strokeColor = baseBuyLocked
                        ? new Color(0.46f, 0.90f, 1f, 0.92f)
                        : new Color(0.96f, 0.80f, 0.36f, 0.82f);
                    p.lineWidth = baseBuyLocked ? 1.8f : 1.3f;
                    p.BeginPath();
                    p.Arc(ownC, baseR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                }

                var enemyC = ToView(enemyBaseCenter, bounds, rect.size);
                if (rect.Contains(enemyC))
                {
                    p.strokeColor = new Color(0.92f, 0.30f, 0.34f, baseBuyLocked ? 0.62f : 0.44f);
                    p.lineWidth = 1.1f;
                    p.BeginPath();
                    p.Arc(enemyC, baseR, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                }
            }

            // 1. Capture zone ring (dashed muted preview before activation, solid bright when active).
            if (hasCaptureZone)
            {
                var c = ToView(captureZoneCenter, bounds, rect.size);
                if (rect.Contains(c))
                {
                    float rx = Mathf.Max(4f, (captureZoneRadius / bounds.width) * rect.width);
                    p.strokeColor = captureZoneColor;
                    if (captureZoneActive)
                    {
                        p.lineWidth = 1.5f;
                        p.BeginPath();
                        p.Arc(c, rx, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.ClosePath();
                        p.Stroke();
                    }
                    else
                    {
                        p.lineWidth = 1.2f;
                        const int dashes = 16;
                        float stepDeg = 360f / dashes;
                        for (int d = 0; d < dashes; d++)
                        {
                            float a0 = d * stepDeg;
                            p.BeginPath();
                            p.Arc(c, rx, Angle.Degrees(a0), Angle.Degrees(a0 + stepDeg * 0.55f));
                            p.Stroke();
                        }
                    }
                }
            }

            // 2. Alive units.
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                var pt = ToView(m.SimPos, bounds, rect.size);
                if (!rect.Contains(pt)) continue;
                Color dotColor = m.ColorKind == 0 ? HudTheme.Health
                    : m.ColorKind == 1 ? HudTheme.Mana
                    : HudTheme.Enemy;
                if (m.IsSelf)
                {
                    DrawDot(p, pt, 5.5f, SelfHalo);
                    DrawDot(p, pt, 3.5f, dotColor);
                }
                else if (m.IsHero)
                {
                    DrawDot(p, pt, 4.8f, new Color(0f, 0f, 0f, 0.8f));
                    DrawDot(p, pt, 3.8f, dotColor);
                }
                else if (m.IsMaster)
                {
                    DrawDot(p, pt, 3.8f, new Color(0f, 0f, 0f, 0.8f));
                    DrawDot(p, pt, 2.8f, m.ColorKind == 2 ? HudTheme.CrimsonSoft : HudTheme.Mana);
                }
                else
                {
                    DrawDot(p, pt, 2.2f, dotColor);
                }
            }

            // 2.5. Active team map pings.
            var pings = pingController?.ActivePings;
            if (pings != null && pings.Count > 0)
            {
                for (int i = 0; i < pings.Count; i++)
                {
                    var ping = pings[i];
                    var pt = ToView(ping.SimPos, bounds, rect.size);
                    if (!rect.Contains(pt)) continue;
                    float t = Mathf.Clamp01(ping.Age / Mathf.Max(0.01f, ping.Duration));
                    float fade = t > 0.78f ? Mathf.Clamp01((1f - t) / 0.22f) : 1f;
                    var col = MapPingController.ColorOf(ping.Kind);
                    var core = MapPingController.CoreColorOf(ping.Kind);
                    for (int wave = 0; wave < 2; wave++)
                    {
                        if (ping.Age < wave * 0.42f) continue;
                        float cycle = (ping.Age * 1.15f + wave * 0.5f) % 1f;
                        float r = Mathf.Lerp(3f, 22f, 1f - (1f - cycle) * (1f - cycle));
                        float a = (1f - cycle) * fade;
                        if (a <= 0.02f) continue;
                        p.strokeColor = new Color(col.r, col.g, col.b, a * 0.92f);
                        p.lineWidth = 1.6f;
                        p.BeginPath();
                        p.Arc(pt, r, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.ClosePath();
                        p.Stroke();
                    }
                    if (ping.Kind == MapPingKind.Danger)
                    {
                        p.strokeColor = new Color(col.r, col.g, col.b, fade);
                        p.lineWidth = 2.0f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(pt.x - 4.5f, pt.y - 4.5f));
                        p.LineTo(new Vector2(pt.x + 4.5f, pt.y + 4.5f));
                        p.MoveTo(new Vector2(pt.x + 4.5f, pt.y - 4.5f));
                        p.LineTo(new Vector2(pt.x - 4.5f, pt.y + 4.5f));
                        p.Stroke();
                    }
                    else
                    {
                        DrawDot(p, pt, 4.4f, new Color(col.r, col.g, col.b, fade * 0.85f));
                        DrawDot(p, pt, 2.3f, new Color(core.r, core.g, core.b, fade));
                    }
                }
            }

            // 3. Camera frustum rectangle.
            var tl = ToView(new Num.Vector2(camSimPos.X - camHalfExtents.x, camSimPos.Y + camHalfExtents.y), bounds, rect.size);
            var br = ToView(new Num.Vector2(camSimPos.X + camHalfExtents.x, camSimPos.Y - camHalfExtents.y), bounds, rect.size);
            float bw = Mathf.Max(8f, br.x - tl.x);
            float bh = Mathf.Max(6f, br.y - tl.y);
            p.strokeColor = CamBoxColor;
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(tl);
            p.LineTo(new Vector2(tl.x + bw, tl.y));
            p.LineTo(new Vector2(tl.x + bw, tl.y + bh));
            p.LineTo(new Vector2(tl.x, tl.y + bh));
            p.ClosePath();
            p.Stroke();
        }

        static void DrawDot(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }
    }
}
