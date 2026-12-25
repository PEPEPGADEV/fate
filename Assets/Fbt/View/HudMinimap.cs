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
        const string DuelArenaOnlyZone = "duel_arena";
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
            public bool IsObjective;
            public byte ObjectiveStyle; // 1 = Pepsi vending, 2 = Cola vending, 3 = Pepsiman runner, 4 = Finish target
            public byte Team;
            public Num.Vector2 Facing;
            public bool Disguised;
            public Color32 DisguiseColor;
        }

        readonly GameNet net;
        readonly PlayerInput playerInput;
        readonly Action<Num.Vector2> onMoveOrder;
        MapPingController pingController;
        readonly VisualElement container;
        readonly VisualElement zoneRow;
        readonly VisualElement canvasHost;
        readonly VisualElement mapImage;
        readonly VisualElement fogLayer;
        readonly VisualElement overlay;
        readonly Dictionary<string, Button> zoneButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly Dictionary<string, Rect> zoneWalks = new Dictionary<string, Rect>(StringComparer.Ordinal);
        readonly Dictionary<string, Rect> zoneBounds = new Dictionary<string, Rect>(StringComparer.Ordinal);
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        readonly List<Texture2D> proceduralTextures = new List<Texture2D>();
        readonly List<Marker> markers = new List<Marker>(16);
        readonly HudMeshBuilder overlayMesh = new HudMeshBuilder(1024, 3072);
        bool mansionEventActive;
        bool hasMansionFireZone;
        Num.Vector2 mansionSafeCenter;
        float mansionSafeRadius;
        readonly List<Num.Vector2> mansionGuideRoute = new List<Num.Vector2>(24);
        bool hasPepsimanRace;
        readonly List<Num.Vector2> pepsimanRoute0 = new List<Num.Vector2>(32);
        readonly List<Num.Vector2> pepsimanRoute1 = new List<Num.Vector2>(32);

        Texture2D fogTex;
        byte[] fogBytes;
        int shownFogVersion = -1;
        Rect shownFogBounds;
        bool hasOverlayHash;
        ulong lastOverlayHash;

        FollowCamera followCam;
        UnitViews views;
        MapWorld boundMap;
        bool initializedMetadata;
        Vector3 lastCamPos = new Vector3(float.NaN, 0f, 0f);
        Quaternion lastCamRot;
        float lastCamFov;
        float lastCamAspect;
        string activeZone = MapWorld.ArenaZone;
        int activeSnowSlot;
        string styledZone = "";
        string shownTexZone = "";
        FuyukiMapTheme shownArenaTheme = FuyukiMapTheme.Classic;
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

            zoneRow = container.Q("minimap-zones");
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

        static bool TryReadLocalIllusion(Unit own, out LocalIllusionState state)
        {
            if (own != null && own.IsAlive)
            {
                var abs = own.Abilities;
                for (int i = 0; i < abs.Count; i++)
                {
                    if (abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(own, out state) && state.Active)
                        return true;
                }
            }
            state = default;
            return false;
        }

        public void Update(Simulation world, Simulation remote, Unit own, bool visible)
        {
            if (container == null) return;
            bool show = visible && world != null && Perception.Find(own, PerceptionEffect.Health) == null;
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

            mansionEventActive = world.Rounds.Enabled && world.Rounds.TohnoMansionEvent.Active;
            if (zoneRow != null) HudChrome.SetDisplay(zoneRow, !mansionEventActive);

            UpdateCameraBox();
            AutoSelectZoneFromCamera(mansionEventActive);
            UpdateBoundsAndTexture();
            UpdateZoneButtons();
            UpdateFogLayer();

            markers.Clear();
            int ownTeam = own != null ? own.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            int ownId = own?.Id ?? -1;
            var circles = Perception.Find(own, PerceptionEffect.Circles);
            var doubles = Perception.Find(own, PerceptionEffect.Doubles);
            bool hasLocalIllusion = TryReadLocalIllusion(own, out var localIllusion);
            if (doubles != null && views == null)
                views = UnityEngine.Object.FindFirstObjectByType<UnitViews>();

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

                bool isObjective = u.Kind == UnitKind.Objective;
                byte objStyle = 0;
                if (isObjective)
                {
                    if (u.Loadout == Loadouts.PepsiVending) objStyle = 1;
                    else if (u.Loadout == Loadouts.ColaVending) objStyle = 2;
                    else if (u.Loadout == Loadouts.Pepsiman) objStyle = 3;
                    else if (u.Loadout == Loadouts.PepsimanTargetMachine) objStyle = 4;
                }
                bool sameOwnTeam = own != null && drawnWorld.AreAllies(u, own);
                bool alwaysShowObjective = objStyle == 1 || objStyle == 2 || objStyle == 3 || objStyle == 4;
                if (own != null && !isOwn && !alwaysShowObjective)
                {
                    if (sameOwnTeam)
                    {
                        if (drawnWorld.HidesOutOfSightAllies(own) && (u.IsHiddenFromMap || !drawnWorld.IsVisibleTo(u, own)))
                            continue;
                    }
                    else if (u.IsHiddenFromMap || drawnWorld.IsCamouflagedFrom(u, own) || !drawnWorld.IsVisibleTo(u, own))
                    {
                        continue;
                    }
                }
                if (own == null && u.IsHiddenFromMap)
                    continue;

                HudChrome.ResolveTeamRelation(u, own, out bool isAlly, out bool isTeamColorMode);
                byte colorKind = isTeamColorMode ? (u.Team == 0 ? (byte)1 : (byte)2)
                    : isAlly ? (byte)0
                    : (byte)2;
                if (hasLocalIllusion && !isOwn && localIllusion.IsUnitDisguisedAsHostile(own, u))
                    colorKind = 2;
                bool disguised = circles != null && u.Kind != UnitKind.Ward
                    && (u.Kind == UnitKind.Hero || u.Kind == UnitKind.Master || u.Kind == UnitKind.Decoy || u.SharesOwnerHealth);
                Color32 disguiseColor = disguised ? (Color32)UnitViews.PerceptionCircleColor(circles.Seed, u.Id) : default;

                var marker = new Marker
                {
                    SimPos = u.Position,
                    IsSelf = isOwn,
                    ColorKind = colorKind,
                    IsHero = u.Kind == UnitKind.Hero || (u.Kind == UnitKind.Decoy && (u.Loadout == Loadouts.HeroDecoy || u.IsCorruptedHero)),
                    IsMaster = u.Kind == UnitKind.Master,
                    IsObjective = isObjective,
                    ObjectiveStyle = objStyle,
                    Team = (byte)Mathf.Clamp(u.Team, 0, 2),
                    Facing = u.Facing,
                    Disguised = disguised,
                    DisguiseColor = disguiseColor,
                };
                markers.Add(marker);

                if (doubles != null && u.Kind != UnitKind.Ward)
                {
                    Vector3 doubleOffset = default;
                    bool hasDoubleOffset = views != null && views.TryGetDoubleOffset(u.Id, out doubleOffset);
                    if (!hasDoubleOffset && disguised)
                    {
                        doubleOffset = CharacterDouble.Displacement(
                            WorldScale.ToWorld(u.Position), doubles.Seed, u.Id, drawnWorld.Nav, u.Position);
                        hasDoubleOffset = true;
                    }
                    if (hasDoubleOffset)
                    {
                        var doubleMarker = marker;
                        doubleMarker.SimPos = u.Position + WorldScale.ToSim(doubleOffset);
                        markers.Add(doubleMarker);
                    }
                }
            }

            if (hasLocalIllusion && localIllusion.HasPhantomMinimap)
            {
                markers.Add(new Marker
                {
                    SimPos = localIllusion.PhantomMinimapPos,
                    IsSelf = false,
                    ColorKind = 2,
                    IsHero = true,
                    IsMaster = false,
                    Disguised = false,
                    DisguiseColor = default,
                });
            }
            if (views != null && views.IllusionCameraFocus.HasAmbientMinimapGhost)
            {
                markers.Add(new Marker
                {
                    SimPos = views.IllusionCameraFocus.AmbientMinimapGhostPos,
                    IsSelf = false,
                    ColorKind = 2,
                    IsHero = true,
                    IsMaster = false,
                    Disguised = false,
                    DisguiseColor = default,
                });
            }

            hasBaseZones = world.Rounds.Enabled && string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            if (hasBaseZones)
            {
                baseBuyLocked = world.Rounds.InBuyPhase;
                ownBaseCenter = world.Rounds.SpawnOf(ownTeam);
                enemyBaseCenter = world.Rounds.SpawnOf(1 - ownTeam);
            }

            hasCaptureZone = world.Rounds.Enabled && world.Rounds.HasCaptureZone && !world.Rounds.Duel.IsPreFight;
            if (hasCaptureZone)
            {
                captureZoneActive = world.Rounds.IsCaptureZoneActive;
                captureZoneCenter = world.Rounds.ZoneCenter;
                captureZoneRadius = world.Rounds.ZoneRadius;
                float pAlly = world.Rounds.ZoneProgressOf(ownTeam);
                float pEnemy = world.Rounds.ZoneProgressOf(1 - ownTeam);
                captureZoneColor = !captureZoneActive
                    ? new Color(0.84f, 0.88f, 0.94f, 0.82f)
                    : world.Rounds.ZoneContested
                        ? HudTheme.Gold
                        : pAlly > pEnemy + 0.05f ? HudTheme.Mana
                        : pEnemy > pAlly + 0.05f ? HudTheme.Enemy
                        : new Color(0.92f, 0.83f, 0.56f, 0.90f);
            }

            hasMansionFireZone = mansionEventActive
                && world.Rounds.TohnoMansionEvent.FireActive
                && string.Equals(activeZone, MapWorld.MansionZone, StringComparison.Ordinal);
            mansionGuideRoute.Clear();
            if (hasMansionFireZone)
            {
                var mev = world.Rounds.TohnoMansionEvent;
                mansionSafeCenter = mev.SafeZoneCenter;
                mansionSafeRadius = mev.SafeZoneRadius;
                if (own != null && own.IsAlive && TohnoMansionEventView.TryGetSafeArrowPath(out var guideOrigin, out var guidePath))
                {
                    mansionGuideRoute.Add(guideOrigin);
                    for (int g = 0; g < guidePath.Count; g++)
                    {
                        if (g == 0 && Num.Vector2.DistanceSquared(guideOrigin, guidePath[0]) <= 24f * 24f && guidePath.Count > 1)
                            continue;
                        mansionGuideRoute.Add(guidePath[g]);
                    }
                }
            }

            hasPepsimanRace = world.Rounds.Enabled && world.Rounds.PepsimanRace.IsActive
                && string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            if (hasPepsimanRace)
            {
                var race = world.Rounds.PepsimanRace;
                race.EnsureRoutes(world.Nav);
                CopyRoutePoints(race.GetRoute(0), pepsimanRoute0);
                CopyRoutePoints(race.GetRoute(1), pepsimanRoute1);
            }
            else
            {
                pepsimanRoute0.Clear();
                pepsimanRoute1.Clear();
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

            hash = Mix(hash, hasMansionFireZone ? 1 : 0);
            if (hasMansionFireZone)
            {
                hash = MixQ(MixQ(MixQ(hash, mansionSafeCenter.X), mansionSafeCenter.Y), mansionSafeRadius);
                hash = Mix(hash, mansionGuideRoute.Count);
                for (int i = 0; i < mansionGuideRoute.Count; i++)
                    hash = MixQ(MixQ(hash, mansionGuideRoute[i].X), mansionGuideRoute[i].Y);
            }

            hash = Mix(hash, hasPepsimanRace ? 1 : 0);
            if (hasPepsimanRace)
                hash = Mix(hash, Mathf.FloorToInt(Time.unscaledTime * 15f));

            hash = Mix(hash, markers.Count);
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                int flags = (m.IsSelf ? 1 : 0) | ((m.ColorKind & 3) << 1) | (m.IsHero ? 8 : 0) | (m.IsMaster ? 16 : 0) | (m.Disguised ? 32 : 0) | ((m.ObjectiveStyle & 7) << 6) | ((m.Team & 3) << 9);
                hash = Mix(MixQ(MixQ(hash, m.SimPos.X), m.SimPos.Y), flags);
                if (m.ObjectiveStyle == 3)
                    hash = MixQ(MixQ(hash, m.Facing.X), m.Facing.Y);
                if (m.Disguised)
                    hash = Mix(hash, m.DisguiseColor.r | (m.DisguiseColor.g << 8) | (m.DisguiseColor.b << 16));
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
            zoneBounds.Clear();
            Dispose();
            shownTexZone = "";

            if (mw != null && mw.Metadata != null)
            {
                if (mw.Metadata.Zones != null)
                {
                    for (int i = 0; i < mw.Metadata.Zones.Length; i++)
                    {
                        var z = mw.Metadata.Zones[i];
                        if (string.IsNullOrEmpty(z.Name)) continue;
                        if (z.WalkBounds.width > 0f && z.WalkBounds.height > 0f)
                            zoneWalks[z.Name] = z.WalkBounds;
                        if (z.Name != MapWorld.ArenaZone && z.Bounds.width > 0f && z.Bounds.height > 0f)
                            zoneBounds[z.Name] = z.Bounds;
                    }
                }
                if (!zoneWalks.ContainsKey(MapWorld.ArenaZone) && mw.Metadata.WalkBounds.width > 0f)
                    zoneWalks[MapWorld.ArenaZone] = mw.Metadata.WalkBounds;
                if (!zoneWalks.ContainsKey(MapWorld.SnowZone))
                    zoneWalks[MapWorld.SnowZone] = MapWorld.SnowZoneWalkBounds;
                if (!zoneBounds.ContainsKey(MapWorld.SnowZone))
                    zoneBounds[MapWorld.SnowZone] = MapWorld.SnowZoneBounds;
                if (!zoneWalks.ContainsKey(MapWorld.DuelZone))
                    zoneWalks[MapWorld.DuelZone] = MapWorld.DuelZoneWalkBounds;
                if (!zoneBounds.ContainsKey(MapWorld.DuelZone))
                    zoneBounds[MapWorld.DuelZone] = MapWorld.DuelZoneBounds;
                if (!zoneWalks.ContainsKey(MapWorld.MansionZone))
                    zoneWalks[MapWorld.MansionZone] = MapWorld.MansionZoneWalkBounds;
                if (!zoneBounds.ContainsKey(MapWorld.MansionZone))
                    zoneBounds[MapWorld.MansionZone] = MapWorld.MansionZoneBounds;
                zoneWalks[DuelArenaOnlyZone] = MapWorld.DuelArenaOnlyWalkBounds;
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

        internal static string ResolveZoneForPoint(
            Vector2 simPt,
            IReadOnlyDictionary<string, Rect> extraZoneBounds,
            bool duelArenaOnly,
            bool hasDuelArenaOnly)
        {
            if (extraZoneBounds != null)
            {
                if (extraZoneBounds.TryGetValue(MapWorld.MansionZone, out var mansionBounds) && mansionBounds.Contains(simPt))
                    return MapWorld.MansionZone;
                if (extraZoneBounds.TryGetValue(MapWorld.SnowZone, out var snowBounds)
                    && (snowBounds.Contains(simPt) || MapNavGrid.SnowArenaSlotOf(simPt.x, simPt.y) >= 0))
                    return MapWorld.SnowZone;
                if (extraZoneBounds.TryGetValue(MapWorld.DuelZone, out var duelBounds) && duelBounds.Contains(simPt))
                    return duelArenaOnly && hasDuelArenaOnly ? DuelArenaOnlyZone : MapWorld.DuelZone;
                for (int i = 0; i < ZoneDefs.Length; i++)
                {
                    string id = ZoneDefs[i].Id;
                    if (id == MapWorld.ArenaZone) continue;
                    if (extraZoneBounds.TryGetValue(id, out var zb) && zb.Contains(simPt))
                        return id;
                }
            }
            return MapWorld.ArenaZone;
        }

        static string MapZoneFor(string minimapZone) =>
            minimapZone == DuelArenaOnlyZone ? MapWorld.DuelZone : minimapZone;

        void AutoSelectZoneFromCamera(bool forceMansionZone = false)
        {
            // Never swap zones underneath an active minimap drag (keeps bounds stable while panning).
            if (dragging) return;
            if (forceMansionZone && zoneWalks.ContainsKey(MapWorld.MansionZone))
            {
                activeZone = MapWorld.MansionZone;
                activeSnowSlot = 0;
                return;
            }
            if (zoneWalks.Count <= 1)
            {
                activeZone = MapWorld.ArenaZone;
                return;
            }
            // Match MapWorld's exact non-overlapping zone bounds instead of aspect-padded minimap rects
            // (DuelZone's wide aspect rect would otherwise overlap northern Fuyuki and yank camera into the cavern).
            activeZone = ResolveZoneForPoint(
                new Vector2(camSimPos.X, camSimPos.Y),
                zoneBounds,
                MapWorld.DuelArenaOnlyCamera,
                zoneWalks.ContainsKey(DuelArenaOnlyZone));
            if (activeZone == MapWorld.SnowZone)
            {
                int slot = MapNavGrid.SnowArenaSlotOf(camSimPos.X, camSimPos.Y);
                activeSnowSlot = slot >= 0 ? slot : 0;
            }
            else
            {
                activeSnowSlot = 0;
            }
        }

        void UpdateBoundsAndTexture()
        {
            if (activeZone == MapWorld.SnowZone)
                bounds = ComputeZoneRect(MapWorld.SnowZoneWalkBoundsOf(activeSnowSlot));
            else if (zoneWalks.TryGetValue(activeZone, out var raw))
                bounds = ComputeZoneRect(raw);
            else
                bounds = ComputeZoneRect(new Rect(-FallbackArenaHalf, -FallbackArenaHalf, FallbackArenaHalf * 2f, FallbackArenaHalf * 2f));

            var curTheme = net != null ? net.ActiveMapTheme : FuyukiMapTheme.Classic;
            bool themeChanged = activeZone == MapWorld.ArenaZone && curTheme != shownArenaTheme;
            if (shownTexZone == activeZone && !themeChanged || mapImage == null) return;
            shownTexZone = activeZone;
            if (activeZone == MapWorld.ArenaZone) shownArenaTheme = curTheme;
            var tex = ResolveZoneTexture(activeZone, curTheme);
            mapImage.style.backgroundImage = tex != null
                ? new StyleBackground(tex)
                : new StyleBackground(StyleKeyword.None);
        }

        Texture2D ResolveZoneTexture(string zoneName, FuyukiMapTheme theme = FuyukiMapTheme.Classic)
        {
            bool winterArena = zoneName == MapWorld.ArenaZone && theme == FuyukiMapTheme.Winter;
            string cacheKey = winterArena ? "arena_winter" : zoneName;
            if (textures.TryGetValue(cacheKey, out var cached)) return cached;

            if (boundMap != null)
            {
                Texture2D baked = winterArena
                    ? (HudAssets.LoadTexture("Hud/minimap_arena_winter") ?? HudAssets.LoadTexture("Hud/minimap_arena"))
                    : HudAssets.LoadTexture($"Hud/minimap_{zoneName}");
                if (baked != null)
                {
                    textures[cacheKey] = baked;
                    return baked;
                }
            }

            var nav = boundMap != null ? boundMap.Nav : null;
            if (zoneName == MapWorld.MansionZone && nav?.MansionSubGrid != null)
                nav = nav.MansionSubGrid;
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
                bool isSnow = zoneName == MapWorld.SnowZone;
                bool isMansion = zoneName == MapWorld.MansionZone;
                bool isDuelArenaOnly = zoneName == DuelArenaOnlyZone;
                bool isDuel = zoneName == MapWorld.DuelZone || isDuelArenaOnly;
                var cGround = (Color32)(isSnow ? new Color(0.76f, 0.88f, 0.96f, 1f) : isMansion ? new Color(0.48f, 0.14f, 0.17f, 1f) : isDuel ? new Color(0.32f, 0.30f, 0.28f, 1f) : GroundColor);
                var cMansionStair = (Color32)new Color(0.78f, 0.56f, 0.24f, 1f);
                var cMansionUpper = (Color32)new Color(0.72f, 0.29f, 0.29f, 1f);
                var cMansionStone = (Color32)new Color(0.69f, 0.65f, 0.56f, 1f);
                var cMansionMarble = (Color32)new Color(0.55f, 0.54f, 0.58f, 1f);
                var cMansionKitchen = (Color32)new Color(0.59f, 0.54f, 0.47f, 1f);
                var cMansionTatami = (Color32)new Color(0.67f, 0.61f, 0.37f, 1f);
                var cMansionLawn = (Color32)new Color(0.24f, 0.42f, 0.23f, 1f);
                var cMansionHedge = (Color32)new Color(0.13f, 0.29f, 0.14f, 1f);
                var cMansionWater = (Color32)new Color(0.22f, 0.62f, 0.82f, 1f);
                var cMansionDoor = (Color32)new Color(0.95f, 0.86f, 0.56f, 1f);
                var cBlocked = (Color32)(isSnow ? new Color(0.08f, 0.14f, 0.22f, 1f) : isMansion ? new Color(0.10f, 0.08f, 0.07f, 1f) : isDuel ? new Color(0.06f, 0.06f, 0.08f, 1f) : BlockedColor);
                var cTree = (Color32)TreeColor;
                for (int py = 0; py < h; py++)
                {
                    float simY = bounds.yMin + ((py + 0.5f) / h) * bounds.height;
                    int rowOffset = py * w;
                    for (int px = 0; px < w; px++)
                    {
                        float simX = bounds.xMin + ((px + 0.5f) / w) * bounds.width;
                        bool walkable = isDuelArenaOnly
                            ? nav.ZoneId(simX, simY) == MapNavGrid.ZoneDuel && nav.IsWalkablePoint(simX, simY)
                            : nav.IsWalkablePoint(simX, simY);
                        if (isMansion)
                        {
                            float lx = simX - MapNavGrid.MansionCenter.X;
                            float ly = simY - MapNavGrid.MansionCenter.Y;
                            float ax = Mathf.Abs(lx);
                            if (MapNavGrid.IsInsideAnyMansionDoorPublic(lx, ly))
                            {
                                pixels[rowOffset + px] = cMansionDoor;
                            }
                            else if (walkable)
                            {
                                float gh = nav.GroundHeight(simX, simY);
                                if (gh >= 520f)
                                    pixels[rowOffset + px] = cMansionUpper;
                                else if (gh >= 320f)
                                    pixels[rowOffset + px] = cMansionStair;
                                else if (ax < MapNavGrid.MansionBalconyOuterX && ly < MapNavGrid.MansionFoyerSouthY)
                                    pixels[rowOffset + px] = cMansionStone; // South Forecourt
                                else if (ax < MapNavGrid.MansionGardenHalfW && ly > MapNavGrid.MansionNorthLandingTopY + 64f)
                                {
                                    // North Rear Rose Garden: cross-axial stone paths & fountain plaza vs manicured lawn!
                                    bool onPath = Mathf.Abs(ly - 3296f) < 220f || Mathf.Abs(ly - 1960f) < 210f
                                        || ax < 210f || (ax < 580f && Mathf.Abs(ly - 2816f) < 580f);
                                    pixels[rowOffset + px] = onPath ? cMansionStone : cMansionLawn;
                                }
                                else if (ax >= MapNavGrid.MansionGardenHalfW + 64f && ax < MapNavGrid.MansionGardenTerraceOuterX && ly > MapNavGrid.MansionGardenStairSouthY)
                                    pixels[rowOffset + px] = cMansionStone; // Lower Garden Terrace & Stone Stair Foot
                                else if (lx < -MapNavGrid.MansionMidSplitX && ly >= MapNavGrid.MansionSouthWingWallY + 64f && ly < MapNavGrid.MansionNorthWingWallY)
                                    pixels[rowOffset + px] = cMansionStone; // West Glass Conservatory
                                else if (lx < -MapNavGrid.MansionWingInnerX && ly < MapNavGrid.MansionSouthWingWallY)
                                {
                                    bool onBallroomRug = (ly >= -3180f && ly <= -2388f) && ((lx >= -4760f && lx <= -3940f) || (lx >= -3360f && lx <= -2280f));
                                    pixels[rowOffset + px] = onBallroomRug ? cGround : cMansionMarble; // SW Ballroom
                                }
                                else if (lx >= MapNavGrid.MansionWingInnerX && lx < MapNavGrid.MansionTatamiWallX && ly < MapNavGrid.MansionSouthWingWallY)
                                    pixels[rowOffset + px] = cMansionKitchen; // SE Kitchen
                                else if (lx >= MapNavGrid.MansionTatamiWallX + 64f && ly < MapNavGrid.MansionSouthWingWallY)
                                    pixels[rowOffset + px] = cMansionTatami; // Kohaku's Tatami Annex
                                else
                                    pixels[rowOffset + px] = cGround;
                            }
                            else if (ax < MapNavGrid.MansionGardenHalfW && ly > MapNavGrid.MansionNorthLandingTopY + 64f)
                            {
                                float fdx = lx, fdy = ly - 2816f;
                                if (fdx * fdx + fdy * fdy <= 320f * 320f)
                                    pixels[rowOffset + px] = cMansionWater; // Rose Garden Fountain
                                else if (ax >= 832f && ly >= 2336f)
                                    pixels[rowOffset + px] = cMansionHedge; // Rose Parterres & Cypress Trees
                                else
                                    pixels[rowOffset + px] = cBlocked;
                            }
                            else if (ax >= 576f && ax < 1536f && ly < -3712f && ly > -MapNavGrid.MansionInnerHalfD)
                            {
                                pixels[rowOffset + px] = cMansionHedge; // South Forecourt Hedges & Trees
                            }
                            else
                            {
                                pixels[rowOffset + px] = cBlocked;
                            }
                        }
                        else
                        {
                            pixels[rowOffset + px] = nav.HasTree(simX, simY) ? cTree
                                : walkable ? cGround
                                : cBlocked;
                        }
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
            if (mansionEventActive) return;
            GameAudioManager.PlayUiClick();
            activeZone = zoneId;
            if (zoneId != MapWorld.SnowZone) activeSnowSlot = 0;
            if (boundMap != null) boundMap.ShowZone(zoneId);
            UpdateBoundsAndTexture();
            UpdateZoneButtons();
            UpdateFogLayer();
            if (zoneId == MapWorld.SnowZone)
            {
                var c = MapWorld.SnowZoneWalkBoundsOf(activeSnowSlot).center;
                PanCameraTo(new Num.Vector2(c.x, c.y));
            }
            else if (zoneWalks.TryGetValue(zoneId, out var raw))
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
            if (zoneWalks.TryGetValue(activeZone, out var walk) && walk.width > 0f && walk.height > 0f)
            {
                simPos = new Num.Vector2(
                    Mathf.Clamp(simPos.X, walk.xMin, walk.xMax),
                    Mathf.Clamp(simPos.Y, walk.yMin, walk.yMax));
            }
            string mapZone = MapZoneFor(activeZone);
            if (boundMap != null && (boundMap.ShownZone != mapZone || (mapZone == MapWorld.SnowZone && boundMap.ShownSnowSlot != activeSnowSlot)))
                boundMap.ShowZone(mapZone, mapZone == MapWorld.SnowZone ? activeSnowSlot : 0);
            followCam.CenterOn(WorldScale.ToWorld(simPos));
        }

        void DrawOverlay(MeshGenerationContext ctx)
        {
            var rect = overlay.contentRect;
            if (rect.width <= 4f || rect.height <= 4f || bounds.width <= 0.001f) return;
            overlayMesh.Clear();

            // 0. Base shop & pre-round barrier rings.
            if (hasBaseZones)
            {
                float baseR = Mathf.Max(4f, (RoundState.BaseShopRadius / bounds.width) * rect.width);
                var ownC = ToView(ownBaseCenter, bounds, rect.size);
                if (rect.Contains(ownC))
                {
                    overlayMesh.AddDisc(ownC, baseR,
                        baseBuyLocked ? new Color(0.28f, 0.78f, 1f, 0.16f) : new Color(0.95f, 0.78f, 0.36f, 0.13f),
                        segments: 24);
                    overlayMesh.AddRing(ownC, baseR, baseBuyLocked ? 1.8f : 1.3f,
                        baseBuyLocked ? new Color(0.46f, 0.90f, 1f, 0.92f) : new Color(0.96f, 0.80f, 0.36f, 0.82f),
                        segments: 24);
                }

                var enemyC = ToView(enemyBaseCenter, bounds, rect.size);
                if (rect.Contains(enemyC))
                {
                    overlayMesh.AddRing(enemyC, baseR, 1.1f,
                        new Color(0.92f, 0.30f, 0.34f, baseBuyLocked ? 0.62f : 0.44f),
                        segments: 24);
                }
            }

            // 1. Capture zone ring (dashed muted preview before activation, solid bright when active).
            if (hasCaptureZone)
            {
                var c = ToView(captureZoneCenter, bounds, rect.size);
                if (rect.Contains(c))
                {
                    float rx = Mathf.Max(4f, (captureZoneRadius / bounds.width) * rect.width);
                    if (captureZoneActive)
                    {
                        overlayMesh.AddDisc(c, rx, new Color(captureZoneColor.r, captureZoneColor.g, captureZoneColor.b, 0.16f), segments: 32);
                        overlayMesh.AddRing(c, rx, 1.8f, captureZoneColor, segments: 32);
                    }
                    else
                    {
                        const int dashes = 16;
                        float stepDeg = 360f / dashes;
                        for (int d = 0; d < dashes; d++)
                            overlayMesh.AddArc(c, rx, 1.6f, d * stepDeg, stepDeg * 0.58f, captureZoneColor, segments: 2);
                    }
                }
            }

            // 1.25. Tohno Mansion fire safe-zone ring and active escape guide route.
            if (hasMansionFireZone)
            {
                var sc = ToView(mansionSafeCenter, bounds, rect.size);
                if (mansionSafeRadius > 1f)
                {
                    float sr = Mathf.Max(3f, (mansionSafeRadius / bounds.width) * rect.width);
                    overlayMesh.AddDisc(sc, sr, new Color(1.00f, 0.56f, 0.16f, 0.09f), segments: 36);
                    overlayMesh.AddRing(sc, sr, 2.0f, new Color(1.00f, 0.44f, 0.14f, 0.92f), segments: 36);
                }
                if (rect.Contains(sc))
                {
                    overlayMesh.AddDisc(sc, 3.6f, new Color(0.14f, 0.06f, 0.02f, 0.90f), segments: 8);
                    overlayMesh.AddDisc(sc, 2.2f, new Color(1.00f, 0.84f, 0.34f, 0.96f), segments: 8);
                }
                if (mansionGuideRoute.Count >= 2)
                    DrawMinimapRoute(mansionGuideRoute, bounds, rect, new Color(1.00f, 0.80f, 0.28f, 0.82f));
            }

            // 1.5. Pepsiman Race routes on the minimap.
            if (hasPepsimanRace)
            {
                DrawMinimapRoute(pepsimanRoute0, bounds, rect, new Color(0.20f, 0.70f, 1f, 0.55f));
                DrawMinimapRoute(pepsimanRoute1, bounds, rect, new Color(0.98f, 0.30f, 0.32f, 0.55f));
            }

            // 2. Alive units (draw regular units & vending first, then Pepsimen on top so they always stand out).
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                if (m.ObjectiveStyle == 3) continue;
                var pt = ToView(m.SimPos, bounds, rect.size);
                if (!rect.Contains(pt)) continue;
                Color dotColor = m.ColorKind == 0 ? HudTheme.Health
                    : m.ColorKind == 1 ? HudTheme.Mana
                    : HudTheme.Enemy;
                if (m.Disguised)
                {
                    overlayMesh.AddDisc(pt, 4.4f, new Color(0f, 0f, 0f, 0.8f), segments: 12);
                    overlayMesh.AddDisc(pt, 3.4f, m.DisguiseColor, segments: 12);
                }
                else if (m.IsSelf)
                {
                    overlayMesh.AddDisc(pt, 5.5f, SelfHalo, segments: 12);
                    overlayMesh.AddDisc(pt, 3.5f, dotColor, segments: 12);
                }
                else if (m.ObjectiveStyle == 1 || m.ObjectiveStyle == 2)
                {
                    Color vmCol = m.ObjectiveStyle == 1 ? new Color(0.16f, 0.74f, 1f, 1f) : new Color(1f, 0.25f, 0.28f, 1f);
                    overlayMesh.AddRectFilled(pt.x - 4.2f, pt.y - 4.2f, pt.x + 4.2f, pt.y + 4.2f, new Color(0.03f, 0.04f, 0.07f, 0.92f));
                    overlayMesh.AddRectFilled(pt.x - 3.0f, pt.y - 3.0f, pt.x + 3.0f, pt.y + 3.0f, vmCol);
                    overlayMesh.AddRectOutline(new Vector2(pt.x - 3.6f, pt.y - 3.6f), 7.2f, 7.2f, 1.0f, new Color(1f, 1f, 1f, 0.78f));
                }
                else if (m.ObjectiveStyle == 4)
                {
                    Color teamCol = m.Team == 0 ? new Color(0.20f, 0.72f, 1f, 1f) : new Color(0.98f, 0.28f, 0.30f, 1f);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                    overlayMesh.AddRing(pt, 8.2f + pulse * 1.4f, 1.5f, new Color(HudTheme.Gold.r, HudTheme.Gold.g, HudTheme.Gold.b, 0.82f), segments: 16);
                    overlayMesh.AddDisc(pt, 5.6f, new Color(0.04f, 0.05f, 0.08f, 0.92f), segments: 4);
                    overlayMesh.AddDisc(pt, 4.2f, teamCol, segments: 4);
                    overlayMesh.AddDisc(pt, 1.9f, Color.white, segments: 8);
                }
                else if (m.IsHero)
                {
                    overlayMesh.AddDisc(pt, 4.8f, new Color(0f, 0f, 0f, 0.8f), segments: 12);
                    overlayMesh.AddDisc(pt, 3.8f, dotColor, segments: 12);
                }
                else if (m.IsMaster)
                {
                    overlayMesh.AddDisc(pt, 3.8f, new Color(0f, 0f, 0f, 0.8f), segments: 12);
                    overlayMesh.AddDisc(pt, 2.8f, m.ColorKind == 2 ? HudTheme.CrimsonSoft : HudTheme.Mana, segments: 12);
                }
                else
                {
                    overlayMesh.AddDisc(pt, 2.2f, dotColor, segments: 10);
                }
            }

            // 2.2. Pepsiman runners drawn on top with pulsing radar halo, Pepsi-globe emblem, and heading arrow.
            if (hasPepsimanRace)
            {
                float pulseT = (Time.unscaledTime * 1.15f) % 1f;
                for (int i = 0; i < markers.Count; i++)
                {
                    var m = markers[i];
                    if (m.ObjectiveStyle != 3) continue;
                    var pt = ToView(m.SimPos, bounds, rect.size);
                    if (!rect.Contains(pt)) continue;

                    Color teamMain = m.Team == 0 ? new Color(0.14f, 0.62f, 1f, 1f) : new Color(0.96f, 0.20f, 0.24f, 1f);
                    Color teamTop = m.Team == 0 ? new Color(0.94f, 0.22f, 0.28f, 1f) : new Color(1f, 0.82f, 0.26f, 1f);
                    // Expanding radar pulse ring
                    float pulseR = Mathf.Lerp(8.5f, 15.5f, pulseT);
                    overlayMesh.AddRing(pt, pulseR, 1.8f, new Color(teamMain.r, teamMain.g, teamMain.b, (1f - pulseT) * 0.85f), segments: 20);
                    // Direction arrow ahead of runner (note: minimap Y is inverted vs sim Y)
                    Vector2 dir = new Vector2(m.Facing.X, -m.Facing.Y);
                    if (dir.sqrMagnitude < 1e-4f) dir = Vector2.right;
                    else dir.Normalize();
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    Vector2 tip = pt + dir * 13.5f;
                    Vector2 baseL = pt + dir * 7.2f + perp * 4.4f;
                    Vector2 baseR = pt + dir * 7.2f - perp * 4.4f;
                    overlayMesh.AddTriangle(tip, baseL, baseR, Color.white, teamMain, teamMain);
                    // High-contrast medallion + Pepsi globe (top arc, white wave band, bottom team disc)
                    overlayMesh.AddDisc(pt, 8.6f, new Color(0.02f, 0.03f, 0.06f, 0.96f), segments: 18);
                    overlayMesh.AddRing(pt, 7.6f, 1.8f, Color.white, segments: 18);
                    overlayMesh.AddDisc(pt, 6.2f, teamMain, segments: 16);
                    overlayMesh.AddArc(pt, 3.6f, 4.6f, -155f, 130f, teamTop, segments: 10);
                    overlayMesh.AddLine(pt + new Vector2(-5.4f, 1.2f), pt + new Vector2(5.4f, -1.2f), 2.4f, Color.white);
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
                        overlayMesh.AddRing(pt, r, 1.6f, new Color(col.r, col.g, col.b, a * 0.92f), segments: 20);
                    }
                    if (ping.Kind == MapPingKind.Danger)
                    {
                        var crossCol = new Color(col.r, col.g, col.b, fade);
                        overlayMesh.AddLine(new Vector2(pt.x - 4.5f, pt.y - 4.5f), new Vector2(pt.x + 4.5f, pt.y + 4.5f), 2.0f, crossCol);
                        overlayMesh.AddLine(new Vector2(pt.x + 4.5f, pt.y - 4.5f), new Vector2(pt.x - 4.5f, pt.y + 4.5f), 2.0f, crossCol);
                    }
                    else
                    {
                        overlayMesh.AddDisc(pt, 4.4f, new Color(col.r, col.g, col.b, fade * 0.85f), segments: 12);
                        overlayMesh.AddDisc(pt, 2.3f, new Color(core.r, core.g, core.b, fade), segments: 12);
                    }
                }
            }

            // 3. Camera frustum rectangle.
            var tl = ToView(new Num.Vector2(camSimPos.X - camHalfExtents.x, camSimPos.Y + camHalfExtents.y), bounds, rect.size);
            var br = ToView(new Num.Vector2(camSimPos.X + camHalfExtents.x, camSimPos.Y - camHalfExtents.y), bounds, rect.size);
            float bw = Mathf.Max(8f, br.x - tl.x);
            float bh = Mathf.Max(6f, br.y - tl.y);
            overlayMesh.AddRectOutline(tl, bw, bh, 1.2f, CamBoxColor);

            overlayMesh.Flush(ctx);
        }

        static void CopyRoutePoints(IReadOnlyList<Num.Vector2> src, List<Num.Vector2> dst)
        {
            dst.Clear();
            if (src == null) return;
            for (int i = 0; i < src.Count; i++) dst.Add(src[i]);
        }

        void DrawMinimapRoute(List<Num.Vector2> route, Rect bounds, Rect rect, Color color)
        {
            if (route.Count < 2) return;
            for (int i = 0; i + 1 < route.Count; i++)
            {
                var a = ToView(route[i], bounds, rect.size);
                var b = ToView(route[i + 1], bounds, rect.size);
                overlayMesh.AddLine(a, b, 1.8f, color);
            }
        }
    }
}
