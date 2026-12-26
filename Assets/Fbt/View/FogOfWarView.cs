using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Object = UnityEngine.Object;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Computes, smoothly fades, and uploads the team Fog of War visibility map (<see cref="MapNavGrid"/> cells)
    /// to a bilinear <see cref="Texture2D"/> consumed by <see cref="HoverOutlineRenderFeature"/>,
    /// transparent water shaders (<c>FbtMapCommon.hlsl</c>), and <see cref="HudMinimap"/>.
    /// </summary>
    internal static class FogOfWarView
    {
        const float StampInterval = 1f / 30f;
        const float UploadInterval = 1f / 30f;
        const double MinimapBumpInterval = 0.10;
        const float FeatherUnits = 96f;
        const float EnemyFogRevealRadius = 320f;
        const float RevealRate = 16f;
        const float CloseRate = 9f;
        const float Inv255 = 1f / 255f;
        const int TileShift = 4;
        const int TileSize = 1 << TileShift;
        const int CaptureZoneSourceId = -1;
        const int BaseSpawnSourceId = -2;
        const int DuelLobbySourceId = -3;
        const int CacheEvictStaleStamps = 30;
        const int MaxPooledSourceCaches = 64;
        // 16 u = 1/4 of a 64 u nav cell; smooth with 96 u outer feathering, bilinear FoW texture, and temporal fade.
        const float PosQuantUnits = 16f;
        const float InvPosQuantUnits = 1f / PosQuantUnits;
        const float DirQuantScale = 64f;

        struct VisionHeader
        {
            public int OwnTeam;
            public int OwnUnitId;
            public bool IsolatedVision;
            public bool RoundsEnabled;
            public int DynamicSightStamp;
            public uint BlockedDoorMask;
            public int SnowSlot;
            public bool BloodEclipse;
            public bool TriadHeadConcussed;

            public bool Equals(in VisionHeader other) =>
                OwnTeam == other.OwnTeam
                && OwnUnitId == other.OwnUnitId
                && IsolatedVision == other.IsolatedVision
                && RoundsEnabled == other.RoundsEnabled
                && DynamicSightStamp == other.DynamicSightStamp
                && BlockedDoorMask == other.BlockedDoorMask
                && SnowSlot == other.SnowSlot
                && BloodEclipse == other.BloodEclipse
                && TriadHeadConcussed == other.TriadHeadConcussed;
        }

        struct VisionSource
        {
            public int Id;
            public Num.Vector2 Pos;
            public VisionProfile Vision;
            public int Qx, Qy, Qr, Qfr, Qfx, Qfy, Qci, Qco;
            public bool Unobstructed;
            public bool IsAllied;
        }

        sealed class SourceMaskCache
        {
            public int Id;
            public MapNavGrid Nav;
            public int DynamicVersion;
            public uint BlockedDoorMask;
            public int Qx, Qy, Qr, Qfr, Qfx, Qfy, Qci, Qco;
            public bool Unobstructed;
            public bool IsAllied;

            public bool Valid;
            public int C0, R0, Bw, Bh;
            public byte[] Mask;
            public int LastUsedStamp;
        }

        static readonly Color FogColor = new Color(0.008f, 0.014f, 0.030f, 0.78f);
        static readonly Color BlackoutFogColor = new Color(0.004f, 0.007f, 0.018f, 0.90f);
        static readonly Color SnowFogColor = new Color(0.065f, 0.115f, 0.185f, 0.86f);
        // True opaque Fog of War (alpha = 1.0): completely conceals unseen rooms, corridors, walls & courtyard
        // so players only see drifting nocturnal mist billows outside their personal vision radius / closed doors.
        static readonly Color MansionNightFogColor = new Color(0.005f, 0.008f, 0.017f, 1.00f);
        static readonly Color MansionFireFogColor = new Color(0.024f, 0.007f, 0.005f, 1.00f);

        static readonly int IdFowTex = Shader.PropertyToID("_FbtFowTex");
        static readonly int IdFowBounds = Shader.PropertyToID("_FbtFowBounds");
        static readonly int IdFowTexelSize = Shader.PropertyToID("_FbtFowTexelSize");
        static readonly int IdFowColor = Shader.PropertyToID("_FbtFowColor");
        static readonly int IdFowEnabled = Shader.PropertyToID("_FbtFowEnabled");

        static int cachedR8Support = -1;
        static Texture2D fowTex;
        static bool useR8;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif
        static byte[] targetMask;
        static byte[] teamSightMask;
        static float[] smoothMask;
        static byte[] uploadBytes;

        static Simulation boundWorld;
        static MapNavGrid boundNav;
        static int boundTeam = -1;
        static int boundOwnUnitId = -1;
        static bool boundIsolated;
        static bool boundTriadHeadConcussed;
        static bool boundInSnow;
        static int boundSnowSlot;
        static int boundRound = -1;
        static bool hasSnapped;
        static bool uploaded;
        static double lastStampTime = -100.0;
        static double lastMinimapBumpTime = -100.0;
        static bool minimapDirty;

        static bool hasPrevVisionSig;
        static VisionHeader prevVisionHeader;
        static readonly List<VisionSource> prevSources = new List<VisionSource>(16);
        static readonly List<VisionSource> curSources = new List<VisionSource>(16);
        static readonly List<AbilityVisionSpot> scratchVisionSpots = new List<AbilityVisionSpot>(16);

        static readonly Dictionary<int, SourceMaskCache> sourceCaches = new Dictionary<int, SourceMaskCache>(32);
        static readonly Stack<SourceMaskCache> sourceCachePool = new Stack<SourceMaskCache>(32);
        static readonly List<int> staleCacheKeys = new List<int>(16);
        static int cacheStampGen;

        static int tilesX, tilesY, tileCount;
        static byte[] prevTargetTiles;
        static byte[] curTargetTiles;
        static byte[] prevTeamTiles;
        static byte[] curTeamTiles;
        static byte[] dirtyTiles;
        static byte[] smoothingTiles;
        static bool isSmoothing;
        static float smoothUploadAccum;

        static Vector4 lastFowBounds;
        static Color lastFowColor;
        static Vector4 lastFowTexelSize;

        internal static bool IsActive { get; private set; }
        internal static bool IsTriadHeadConcussed { get; private set; }
        internal static int TextureVersion { get; private set; }
        internal static int MinimapVersion { get; private set; }

        internal static bool TrySampleSimPointVisible(Num.Vector2 simPos, out bool visible, int expectedTeam = -1)
        {
            if (!IsActive || boundNav == null || boundWorld == null || teamSightMask == null)
            {
                visible = false;
                return false;
            }
            if (expectedTeam >= 0 && expectedTeam != boundTeam)
            {
                visible = false;
                return false;
            }
            int curRound = boundWorld.Rounds.Enabled ? boundWorld.Rounds.RoundNumber : 0;
            if (curRound != boundRound)
            {
                visible = false;
                return false;
            }
            var boundViewer = boundOwnUnitId >= 0 ? boundWorld.GetUnit(boundOwnUnitId) : null;
            if (boundIsolated != boundWorld.IsVisionIsolated(boundViewer))
            {
                visible = false;
                return false;
            }
            if (boundSnowSlot > 0)
            {
                if (MapNavGrid.SnowArenaSlotOf(simPos.X, simPos.Y) != boundSnowSlot)
                {
                    visible = false;
                    return true;
                }
                simPos = new Num.Vector2(simPos.X + MapNavGrid.SnowSlotOffsetX(boundSnowSlot), simPos.Y);
            }
            boundNav.CellOf(simPos.X, simPos.Y, out int c, out int r);
            int w = boundNav.Width;
            int h = boundNav.Height;
            if ((uint)c < (uint)w && (uint)r < (uint)h)
            {
                int idx = r * w + c;
                visible = (uint)idx < (uint)teamSightMask.Length && teamSightMask[idx] > 0;
            }
            else
            {
                visible = false;
            }
            return true;
        }

        /// <summary>Returns smoothed [0..1] Fog of War visibility at <paramref name="simPos"/>, or 1 when FoW is inactive.</summary>
        internal static float SampleSmoothVisibility(Num.Vector2 simPos)
        {
            if (!IsActive || boundNav == null || smoothMask == null) return 1f;
            if (boundSnowSlot > 0)
            {
                if (MapNavGrid.SnowArenaSlotOf(simPos.X, simPos.Y) != boundSnowSlot) return 0f;
                simPos = new Num.Vector2(simPos.X + MapNavGrid.SnowSlotOffsetX(boundSnowSlot), simPos.Y);
            }
            boundNav.CellOf(simPos.X, simPos.Y, out int c, out int r);
            int w = boundNav.Width;
            int h = boundNav.Height;
            if ((uint)c >= (uint)w || (uint)r >= (uint)h) return 0f;
            int idx = r * w + c;
            return (uint)idx < (uint)smoothMask.Length ? Mathf.Clamp01(smoothMask[idx]) : 0f;
        }

        static void ReleaseAllSourceCaches()
        {
            foreach (var kv in sourceCaches)
            {
                var entry = kv.Value;
                entry.Valid = false;
                entry.Nav = null;
                if (sourceCachePool.Count < MaxPooledSourceCaches)
                    sourceCachePool.Push(entry);
            }
            sourceCaches.Clear();
            staleCacheKeys.Clear();
            cacheStampGen = 0;
        }

        internal static void Clear()
        {
            IsActive = false;
            IsTriadHeadConcussed = false;
            hasSnapped = false;
            uploaded = false;
            boundSnowSlot = 0;
            boundWorld = null;
            boundNav = null;
            boundTeam = -1;
            boundOwnUnitId = -1;
            boundIsolated = false;
            boundTriadHeadConcussed = false;
            boundInSnow = false;
            boundRound = -1;
            lastStampTime = -100.0;
            lastMinimapBumpTime = -100.0;
            minimapDirty = false;
            hasPrevVisionSig = false;
            prevSources.Clear();
            curSources.Clear();
            ReleaseAllSourceCaches();
            if (prevTargetTiles != null) Array.Clear(prevTargetTiles, 0, prevTargetTiles.Length);
            if (curTargetTiles != null) Array.Clear(curTargetTiles, 0, curTargetTiles.Length);
            if (prevTeamTiles != null) Array.Clear(prevTeamTiles, 0, prevTeamTiles.Length);
            if (curTeamTiles != null) Array.Clear(curTeamTiles, 0, curTeamTiles.Length);
            if (dirtyTiles != null) Array.Clear(dirtyTiles, 0, dirtyTiles.Length);
            if (smoothingTiles != null) Array.Clear(smoothingTiles, 0, smoothingTiles.Length);
            isSmoothing = false;
            smoothUploadAccum = 0f;
            lastFowBounds = default;
            lastFowColor = default;
            lastFowTexelSize = default;
            TextureVersion++;
            MinimapVersion++;
            HoverOutlineRenderFeature.ClearFogOfWar();
            Shader.SetGlobalFloat(IdFowEnabled, 0f);
            EnemyVisionConeView.HideAll();
        }

        internal static void Dispose()
        {
            Clear();
            EnemyVisionConeView.Dispose();
            DestroyTexture();
            targetMask = null;
            teamSightMask = null;
            smoothMask = null;
            uploadBytes = null;
            prevTargetTiles = null;
            curTargetTiles = null;
            prevTeamTiles = null;
            curTeamTiles = null;
            dirtyTiles = null;
            smoothingTiles = null;
            tilesX = tilesY = tileCount = 0;
            sourceCachePool.Clear();
            TextureVersion++;
            MinimapVersion++;
        }

        static void DestroyTexture()
        {
            if (fowTex == null) return;
            if (Application.isPlaying) Object.Destroy(fowTex);
            else Object.DestroyImmediate(fowTex);
            fowTex = null;
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views = null, bool active = true)
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.FoW);
            try { UpdateCore(world, ownUnit, views, active); }
            finally { PerfSpikeTracker.EndScope(PerfScope.FoW, perfTok); }
        }

        static void UpdateCore(Simulation world, Unit ownUnit, UnitViews views, bool active)
        {
            if (views != null && views.ActiveSideCamera.Active && views.ActiveSideCamera.SuppressFogOfWar)
                active = false;
            if (world != null && world.IsDeadMansionSpectator(ownUnit))
                active = false;
            if (!active || world == null || ownUnit == null)
            {
                if (IsActive || boundNav != null) Clear();
                else EnemyVisionConeView.HideAll();
                return;
            }
            if (world.Nav == null || !world.Nav.IsLoaded)
            {
                if (IsActive || boundNav != null) Clear();
                EnemyVisionConeView.Update(world, ownUnit, views, active: true);
                return;
            }

            var nav = world.Nav;
            bool inMansionSubGrid = nav.MansionSubGrid != null
                && ((MapWorld.Current != null && MapWorld.Current.ShownZone == MapWorld.MansionZone)
                    || MapNavGrid.IsInsideMansionBounds(ownUnit.Position.X, ownUnit.Position.Y));
            if (inMansionSubGrid)
                nav = nav.MansionSubGrid;
            int w = nav.Width;
            int h = nav.Height;
            int ncells = w * h;
            if (w <= 0 || h <= 0)
            {
                if (IsActive || boundNav != null) Clear();
                return;
            }

            if (cachedR8Support < 0)
                cachedR8Support = SystemInfo.SupportsTextureFormat(TextureFormat.R8) ? 1 : 0;
            bool r8Supported = cachedR8Support != 0;
            int requiredUploadBytes = r8Supported ? ncells : ncells * 4;
            if (fowTex == null || fowTex.width != w || fowTex.height != h || useR8 != r8Supported)
            {
                DestroyTexture();
#if UNITY_EDITOR
                if (!reloadHooked)
                {
                    reloadHooked = true;
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
                }
#endif
                useR8 = r8Supported;
                fowTex = new Texture2D(w, h, useR8 ? TextureFormat.R8 : TextureFormat.RGBA32, mipChain: false, linear: true)
                {
                    name = "FbtFogOfWar",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                uploaded = false;
                hasSnapped = false;
            }

            if (targetMask == null || targetMask.Length != ncells)
            {
                targetMask = new byte[ncells];
                teamSightMask = new byte[ncells];
                hasSnapped = false;
            }
            else if (teamSightMask == null || teamSightMask.Length != ncells)
            {
                teamSightMask = new byte[ncells];
                hasSnapped = false;
            }
            if (smoothMask == null || smoothMask.Length != ncells)
            {
                smoothMask = new float[ncells];
                hasSnapped = false;
            }
            if (uploadBytes == null || uploadBytes.Length != requiredUploadBytes)
            {
                uploadBytes = new byte[requiredUploadBytes];
                uploaded = false;
            }

            int reqTilesX = (w + TileSize - 1) >> TileShift;
            int reqTilesY = (h + TileSize - 1) >> TileShift;
            int reqTileCount = reqTilesX * reqTilesY;
            if (prevTargetTiles == null || prevTargetTiles.Length != reqTileCount || tilesX != reqTilesX || tilesY != reqTilesY)
            {
                tilesX = reqTilesX;
                tilesY = reqTilesY;
                tileCount = reqTileCount;
                prevTargetTiles = new byte[reqTileCount];
                curTargetTiles = new byte[reqTileCount];
                prevTeamTiles = new byte[reqTileCount];
                curTeamTiles = new byte[reqTileCount];
                dirtyTiles = new byte[reqTileCount];
                smoothingTiles = new byte[reqTileCount];
                hasSnapped = false;
            }

            int ownTeam = ownUnit.Team;
            int ownUnitId = ownUnit.Id;
            bool isolated = world.IsVisionIsolated(ownUnit);
            var localTriadRole = views?.Input != null && views.Input.LocalTriadRole != TriadRole.None
                ? views.Input.LocalTriadRole
                : world.GetTriadRole(ownUnit);
            int localTriadTeam = ownTeam;
            if (views?.Input != null && views.Input.LocalTriadActorHeroId >= 0
                && world.GetUnit(views.Input.LocalTriadActorHeroId) is Unit triadActor
                && (triadActor.Team == 0 || triadActor.Team == 1))
            {
                localTriadTeam = triadActor.Team;
            }
            bool triadHeadConcussed = world.Rounds.Duel.IsTriadArena
                && localTriadRole == TriadRole.Head
                && (localTriadTeam == 0 || localTriadTeam == 1)
                && world.Rounds.Duel.HasTriadMalfunction(localTriadTeam, TriadMalfunction.HeadConcussed);
            bool inSnow = MapWorld.Current != null
                ? MapWorld.Current.ShownZone == MapWorld.SnowZone
                : (ownUnit.IsAlive && nav.ZoneId(ownUnit.Position.X, ownUnit.Position.Y) == MapNavGrid.ZoneSnow);
            int snowSlot = 0;
            if (inSnow)
            {
                if (MapWorld.Current != null)
                    snowSlot = MapWorld.Current.ShownSnowSlot;
                else
                {
                    int unitSlot = MapNavGrid.SnowArenaSlotOf(ownUnit.Position.X, ownUnit.Position.Y);
                    if (unitSlot > 0) snowSlot = unitSlot;
                }
            }
            int roundNumber = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            bool navChanged = nav != boundNav;
            bool navLayoutChanged = boundNav == null || nav.Width != boundNav.Width || nav.Height != boundNav.Height
                || nav.OriginX != boundNav.OriginX || nav.OriginY != boundNav.OriginY || nav.Cell != boundNav.Cell;
            bool snowZoneChanged = inSnow != boundInSnow;
            bool snowSlotChanged = snowSlot != boundSnowSlot;
            bool contextChanged = world != boundWorld || navLayoutChanged || ownTeam != boundTeam || roundNumber != boundRound;
            bool viewerChanged = ownUnitId != boundOwnUnitId || isolated != boundIsolated || triadHeadConcussed != boundTriadHeadConcussed || snowZoneChanged || snowSlotChanged;
            bool snap = !Application.isPlaying || !hasSnapped || contextChanged || snowZoneChanged || snowSlotChanged;

            boundWorld = world;
            boundNav = nav;
            boundTeam = ownTeam;
            boundOwnUnitId = ownUnitId;
            boundIsolated = isolated;
            boundTriadHeadConcussed = triadHeadConcussed;
            IsTriadHeadConcussed = triadHeadConcussed;
            boundInSnow = inSnow;
            boundSnowSlot = snowSlot;
            boundRound = roundNumber;

            bool mansionEvent = world.Rounds.TohnoMansionEvent.Active;
            uint blockedDoorMask = mansionEvent ? world.Rounds.TohnoMansionEvent.BlockedDoorSightMask : 0u;
            bool doorMaskChanged = hasPrevVisionSig && blockedDoorMask != prevVisionHeader.BlockedDoorMask;
            double now = Time.unscaledTimeAsDouble;
            if (snap || viewerChanged || navChanged || doorMaskChanged || Math.Abs(now - lastStampTime) >= StampInterval)
            {
                lastStampTime = now;
                int dynamicSightStamp = nav.GetDynamicSightStamp();
                if (mansionEvent)
                    dynamicSightStamp ^= unchecked((int)(blockedDoorMask * 2654435761u));
                GatherVisionInputs(world, ownUnit, isolated, triadHeadConcussed, localTriadTeam, dynamicSightStamp, blockedDoorMask, snowSlot, views, out var curHeader);
                if (snap || navChanged || !hasPrevVisionSig || !VisionInputsMatch(in curHeader))
                {
                    SaveVisionInputs(in curHeader);
                    StampTeamVision(nav, dynamicSightStamp, blockedDoorMask, ncells, snap);
                }
            }

            bool anyByteChanged = !uploaded;
            if (snap)
            {
                hasSnapped = true;
                isSmoothing = false;
                smoothUploadAccum = 0f;
                if (useR8)
                {
                    for (int i = 0; i < ncells; i++)
                    {
                        byte b = targetMask[i];
                        smoothMask[i] = b * Inv255;
                        uploadBytes[i] = b;
                    }
                }
                else
                {
                    for (int i = 0; i < ncells; i++)
                    {
                        byte b = targetMask[i];
                        smoothMask[i] = b * Inv255;
                        int o = i << 2;
                        uploadBytes[o] = b;
                        uploadBytes[o + 1] = b;
                        uploadBytes[o + 2] = b;
                        uploadBytes[o + 3] = 255;
                    }
                }
                anyByteChanged = true;
            }
            else if (isSmoothing)
            {
                float dt = world.IsSimulationPaused ? 0f : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.25f);
                if (dt > 0f)
                {
                    smoothUploadAccum += dt;
                    if (smoothUploadAccum >= UploadInterval || !uploaded)
                    {
                        float stepDt = Mathf.Min(smoothUploadAccum, 0.25f);
                        smoothUploadAccum = 0f;
                        float kReveal = 1f - Mathf.Exp(-RevealRate * stepDt);
                        float kClose = 1f - Mathf.Exp(-CloseRate * stepDt);
                        bool anyTileStillSmoothing = false;

                        if (useR8)
                        {
                            for (int ty = 0; ty < tilesY; ty++)
                            {
                                int tileRowOff = ty * tilesX;
                                int r0 = ty << TileShift;
                                int r1 = Math.Min(h, r0 + TileSize);
                                for (int tx = 0; tx < tilesX; tx++)
                                {
                                    int t = tileRowOff + tx;
                                    if (smoothingTiles[t] == 0) continue;

                                    int c0 = tx << TileShift;
                                    int c1 = Math.Min(w, c0 + TileSize);
                                    bool tileStillSmoothing = false;
                                    for (int r = r0; r < r1; r++)
                                    {
                                        int rowOff = r * w;
                                        for (int c = c0; c < c1; c++)
                                        {
                                            int i = rowOff + c;
                                            float target = targetMask[i] * Inv255;
                                            float cur = smoothMask[i];
                                            if (cur == target) continue;
                                            float diff = target - cur;
                                            cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                                            smoothMask[i] = cur;
                                            if (cur != target) tileStillSmoothing = true;
                                            byte b = (byte)(cur * 255f + 0.5f);
                                            if (uploadBytes[i] != b)
                                            {
                                                uploadBytes[i] = b;
                                                anyByteChanged = true;
                                            }
                                        }
                                    }

                                    if (tileStillSmoothing) anyTileStillSmoothing = true;
                                    else smoothingTiles[t] = 0;
                                }
                            }
                        }
                        else
                        {
                            for (int ty = 0; ty < tilesY; ty++)
                            {
                                int tileRowOff = ty * tilesX;
                                int r0 = ty << TileShift;
                                int r1 = Math.Min(h, r0 + TileSize);
                                for (int tx = 0; tx < tilesX; tx++)
                                {
                                    int t = tileRowOff + tx;
                                    if (smoothingTiles[t] == 0) continue;

                                    int c0 = tx << TileShift;
                                    int c1 = Math.Min(w, c0 + TileSize);
                                    bool tileStillSmoothing = false;
                                    for (int r = r0; r < r1; r++)
                                    {
                                        int rowOff = r * w;
                                        for (int c = c0; c < c1; c++)
                                        {
                                            int i = rowOff + c;
                                            float target = targetMask[i] * Inv255;
                                            float cur = smoothMask[i];
                                            if (cur == target) continue;
                                            float diff = target - cur;
                                            cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                                            smoothMask[i] = cur;
                                            if (cur != target) tileStillSmoothing = true;
                                            byte b = (byte)(cur * 255f + 0.5f);
                                            int o = i << 2;
                                            if (uploadBytes[o] != b)
                                            {
                                                uploadBytes[o] = b;
                                                uploadBytes[o + 1] = b;
                                                uploadBytes[o + 2] = b;
                                                uploadBytes[o + 3] = 255;
                                                anyByteChanged = true;
                                            }
                                        }
                                    }

                                    if (tileStillSmoothing) anyTileStillSmoothing = true;
                                    else smoothingTiles[t] = 0;
                                }
                            }
                        }

                        if (!anyTileStillSmoothing)
                        {
                            isSmoothing = false;
                            smoothUploadAccum = 0f;
                        }
                    }
                }
            }

            if (anyByteChanged)
            {
                fowTex.LoadRawTextureData(uploadBytes);
                fowTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                uploaded = true;
                TextureVersion++;
                minimapDirty = true;
            }
            if (minimapDirty && (snap || !isSmoothing || Math.Abs(now - lastMinimapBumpTime) >= MinimapBumpInterval))
            {
                minimapDirty = false;
                lastMinimapBumpTime = now;
                MinimapVersion++;
            }

            float snowShiftX = snowSlot > 0 ? MapNavGrid.SnowSlotOffsetX(snowSlot) : 0f;
            var fowBounds = new Vector4(nav.OriginX - snowShiftX, nav.OriginY, 1f / (w * nav.Cell), 1f / (h * nav.Cell));
            var fowTexelSize = new Vector4(1f / w, 1f / h, w, h);

            bool becameActive = !IsActive;
            IsActive = true;
            bool mansionFlashback = views != null && views.IllusionCameraFocus.MansionFlashbackActive
                && MapWorld.Current != null && MapWorld.Current.ShownZone == MapWorld.MansionZone;
            Color fogColor;
            if (inSnow)
            {
                fogColor = SnowFogColor;
            }
            else if (mansionEvent && !mansionFlashback)
            {
                float fireBlend = world.Rounds.TohnoMansionEvent.FireActive
                    ? Mathf.Clamp01(0.28f + world.Rounds.TohnoMansionEvent.FireElapsed / 16f)
                    : 0f;
                fogColor = Color.Lerp(MansionNightFogColor, MansionFireFogColor, fireBlend);
            }
            else
            {
                fogColor = isolated || mansionFlashback || triadHeadConcussed ? BlackoutFogColor : FogColor;
            }
            if (!inSnow && !isolated && !mansionFlashback && !mansionEvent && views != null)
            {
                float madDereal = views.IllusionCameraFocus.WorldDerealization01;
                float madEclipse = views.IllusionCameraFocus.BloodEclipse01;
                if (madDereal > 0.02f)
                    fogColor = Color.Lerp(fogColor, new Color(0.011f, 0.006f, 0.020f, Mathf.Max(fogColor.a, 0.90f)), Mathf.Clamp01(madDereal * 0.94f));
                if (madEclipse > 0.01f)
                    fogColor = Color.Lerp(fogColor, new Color(0.028f, 0.005f, 0.014f, fogColor.a), madEclipse * 0.92f);
            }
            if (anyByteChanged || becameActive || viewerChanged || fowBounds != lastFowBounds || fowTexelSize != lastFowTexelSize || fogColor != lastFowColor || !HoverOutlineRenderFeature.HasFogOfWar)
            {
                lastFowBounds = fowBounds;
                lastFowTexelSize = fowTexelSize;
                lastFowColor = fogColor;
                Shader.SetGlobalTexture(IdFowTex, fowTex);
                Shader.SetGlobalVector(IdFowBounds, fowBounds);
                Shader.SetGlobalVector(IdFowTexelSize, fowTexelSize);
                Shader.SetGlobalColor(IdFowColor, fogColor);
                Shader.SetGlobalFloat(IdFowEnabled, 1f);
                HoverOutlineRenderFeature.SetFogOfWar(fowTex, fowBounds, fowTexelSize, fogColor);
            }
            EnemyVisionConeView.Update(world, ownUnit, views, active: true);
        }

        static void GatherVisionInputs(Simulation world, Unit ownUnit, bool isolated, bool triadHeadConcussed, int triadTeam, int dynamicSightStamp, uint blockedDoorMask, int snowSlot, UnitViews views, out VisionHeader header)
        {
            int ownTeam = ownUnit.Team;
            int ownUnitId = ownUnit.Id;
            bool roundsEnabled = world.Rounds.Enabled;
            bool mansionEvent = world.Rounds.TohnoMansionEvent.Active;
            bool shiftedSnow = snowSlot > 0;
            float snowShiftX = shiftedSnow ? MapNavGrid.SnowSlotOffsetX(snowSlot) : 0f;
            bool hasZone = !isolated && !triadHeadConcussed && !shiftedSnow && world.Rounds.IsCaptureZoneActive;
            bool hasSpawn = !isolated && !triadHeadConcussed && !shiftedSnow && roundsEnabled && (ownTeam == 0 || ownTeam == 1);
            int triadDuelistId = triadHeadConcussed && (triadTeam == 0 || triadTeam == 1)
                ? world.Rounds.Duel.DuelistOf(triadTeam)
                : -1;

            bool bloodEclipse = !isolated && views != null && views.IllusionCameraFocus.BloodEclipseActive;
            header = new VisionHeader
            {
                OwnTeam = ownTeam,
                OwnUnitId = ownUnitId,
                IsolatedVision = isolated,
                RoundsEnabled = roundsEnabled,
                DynamicSightStamp = dynamicSightStamp,
                BlockedDoorMask = blockedDoorMask,
                SnowSlot = snowSlot,
                BloodEclipse = bloodEclipse,
                TriadHeadConcussed = triadHeadConcussed,
            };

            curSources.Clear();
            if (views != null && views.IllusionCameraFocus.MansionFlashbackActive
                && MapWorld.Current != null && MapWorld.Current.ShownZone == MapWorld.MansionZone)
            {
                var mp = views.IllusionCameraFocus.MansionSimPos;
                const float FlashbackRadius = 680f;
                curSources.Add(new VisionSource
                {
                    Id = ownUnitId,
                    Pos = mp,
                    Vision = VisionProfile.Circle(FlashbackRadius, unobstructed: false),
                    Qx = Mathf.RoundToInt(mp.X * InvPosQuantUnits),
                    Qy = Mathf.RoundToInt(mp.Y * InvPosQuantUnits),
                    Qr = Mathf.RoundToInt(FlashbackRadius * InvPosQuantUnits),
                    Unobstructed = false,
                    IsAllied = true,
                });
                return;
            }
            if (hasZone)
            {
                var zonePos = world.Rounds.ZoneCenter;
                float zoneR = world.Rounds.ZoneRadius;
                if (zoneR > 0f && float.IsFinite(zoneR) && float.IsFinite(zonePos.X) && float.IsFinite(zonePos.Y))
                {
                    curSources.Add(new VisionSource
                    {
                        Id = CaptureZoneSourceId,
                        Pos = zonePos,
                        Vision = VisionProfile.Circle(zoneR, unobstructed: true),
                        Qx = Mathf.RoundToInt(zonePos.X * InvPosQuantUnits),
                        Qy = Mathf.RoundToInt(zonePos.Y * InvPosQuantUnits),
                        Qr = Mathf.RoundToInt(zoneR),
                        Unobstructed = true,
                        IsAllied = true,
                    });
                }
            }
            if (hasSpawn)
            {
                var spawnPos = world.Rounds.SpawnOf(ownTeam);
                float baseR = RoundState.BaseShopRadius;
                if (baseR > 0f && float.IsFinite(spawnPos.X) && float.IsFinite(spawnPos.Y))
                {
                    curSources.Add(new VisionSource
                    {
                        Id = BaseSpawnSourceId,
                        Pos = spawnPos,
                        Vision = VisionProfile.Circle(baseR, unobstructed: true),
                        Qx = Mathf.RoundToInt(spawnPos.X * InvPosQuantUnits),
                        Qy = Mathf.RoundToInt(spawnPos.Y * InvPosQuantUnits),
                        Qr = Mathf.RoundToInt(baseR),
                        Unobstructed = true,
                        IsAllied = true,
                    });
                }
                if (world.Rounds.Duel.IsActive && !world.Rounds.Duel.IsTriadArena && (world.Rounds.Duel.IsSelection || ownUnit == null || !world.Rounds.Duel.IsDuelist(ownUnit)))
                {
                    var lobbyPos = MapNavGrid.DuelLobbyCenter(ownTeam);
                    float lobbyR = DuelState.LobbyShopHalfExtent + 128f;
                    if (lobbyR > 0f && float.IsFinite(lobbyPos.X) && float.IsFinite(lobbyPos.Y))
                    {
                        curSources.Add(new VisionSource
                        {
                            Id = DuelLobbySourceId,
                            Pos = lobbyPos,
                            Vision = VisionProfile.Circle(lobbyR, unobstructed: true),
                            Qx = Mathf.RoundToInt(lobbyPos.X * InvPosQuantUnits),
                            Qy = Mathf.RoundToInt(lobbyPos.Y * InvPosQuantUnits),
                            Qr = Mathf.RoundToInt(lobbyR),
                            Unobstructed = true,
                            IsAllied = true,
                        });
                    }
                }
            }

            bool enemyFogVision = isolated
                ? ownUnit.IsAlive && ownUnit.GrantsEnemyFogVision
                : world.HasTeamEnemyFogVision(ownTeam);
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                bool isAllied = triadHeadConcussed ? u.Team == triadTeam : world.AreAllies(u, ownUnit);
                if (isAllied && !isolated && !triadHeadConcussed)
                {
                    var abs = u.Abilities;
                    for (int a = 0; a < abs.Count; a++)
                    {
                        if (!(abs[a] is ITeamVisionSpotsAbility spots)) continue;
                        scratchVisionSpots.Clear();
                        spots.CollectTeamVisionSpots(world, u, scratchVisionSpots);
                        for (int s = 0; s < scratchVisionSpots.Count; s++)
                        {
                            var sp = scratchVisionSpots[s];
                            if (!(sp.Radius > 0f) || !float.IsFinite(sp.Position.X) || !float.IsFinite(sp.Position.Y)) continue;
                            var spPos = sp.Position;
                            if (shiftedSnow)
                            {
                                if (MapNavGrid.SnowArenaSlotOf(spPos.X, spPos.Y) != snowSlot) continue;
                                spPos = new Num.Vector2(spPos.X + snowShiftX, spPos.Y);
                            }
                            var sv = VisionProfile.Circle(sp.Radius, sp.Unobstructed);
                            curSources.Add(new VisionSource
                            {
                                Id = -((u.Id + 1) * 65536 + (sp.Key & 0xFFFF)),
                                Pos = spPos,
                                Vision = sv,
                                Qx = Mathf.RoundToInt(spPos.X * InvPosQuantUnits),
                                Qy = Mathf.RoundToInt(spPos.Y * InvPosQuantUnits),
                                Qr = Mathf.RoundToInt(sp.Radius),
                                Qfr = 0,
                                Qfx = 0,
                                Qfy = 0,
                                Unobstructed = sp.Unobstructed,
                                IsAllied = true,
                            });
                        }
                    }
                }
                if (!u.IsAlive || u.IsHiddenByItem) continue;
                VisionProfile vision;
                bool unobstructed;
                if (isAllied)
                {
                    if (isolated && u.Id != ownUnitId) continue;
                    if (triadHeadConcussed && (triadDuelistId >= 0 ? u.Id != triadDuelistId : u.Id != ownUnitId)) continue;
                    vision = world.GetUnitVision(u);
                    if (triadHeadConcussed)
                        vision = VisionProfile.Circle(Mathf.Min(vision.MaxRadius, DuelState.TriadHeadConcussedVisionRadius), unobstructed: false);
                    else if (bloodEclipse && u.Id == ownUnitId && vision.MaxRadius > 820f)
                        vision = VisionProfile.Circle(820f, vision.Unobstructed);
                    unobstructed = vision.Unobstructed;
                }
                else
                {
                    if (mansionEvent || triadHeadConcussed) continue;
                    if (u.Loadout == Loadouts.StrashilkaMine && StrashilkaMineAbility.Of(u)?.Stage != StrashilkaMineStage.Opening)
                        continue;
                    bool hasTrueSight = isolated ? world.HasTrueSightFor(u, ownUnit) : world.HasTrueSight(u, ownTeam);
                    bool selfRevealed = (u.RevealsOwnerToEnemies && !world.HasLenStealth(u))
                        || (!isolated && world.HasTeamTargetReveal(u, ownTeam));
                    bool modRevealed = world.HasModifierFogReveal(u, ownTeam) && (!u.IsInvisible || hasTrueSight);
                    if (isolated && !selfRevealed && !modRevealed && !enemyFogVision
                        && !world.HasSightFor(ownUnit, u.Position, ignoreWardsAndZone: world.HasUpgradedLenStealth(u))
                        && world.IsVisibleTo(u, ownUnit))
                    {
                        selfRevealed = true;
                    }
                    if (!selfRevealed && !modRevealed && (!enemyFogVision
                        || u.Kind == UnitKind.Ward
                        || (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand)
                        || (u.IsInvisible && !hasTrueSight)))
                        continue;
                    vision = VisionProfile.Circle(selfRevealed ? 360f : modRevealed ? 140f : EnemyFogRevealRadius, unobstructed: true);
                    unobstructed = true;
                }
                if (vision.MaxRadius <= 0f) continue;
                var pos = views != null && views.TryGetDrawnSimPosition(u.Id, out var drawnPos) ? drawnPos : u.Position;
                if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y)) continue;
                if (shiftedSnow)
                {
                    if (MapNavGrid.SnowArenaSlotOf(pos.X, pos.Y) != snowSlot) continue;
                    pos = new Num.Vector2(pos.X + snowShiftX, pos.Y);
                }
                bool directional = vision.IsDirectional;
                curSources.Add(new VisionSource
                {
                    Id = u.Id,
                    Pos = pos,
                    Vision = vision,
                    Qx = Mathf.RoundToInt(pos.X * InvPosQuantUnits),
                    Qy = Mathf.RoundToInt(pos.Y * InvPosQuantUnits),
                    Qr = Mathf.RoundToInt(vision.Radius * InvPosQuantUnits),
                    Qfr = directional ? Mathf.RoundToInt(vision.ForwardRadius * InvPosQuantUnits) : 0,
                    Qfx = directional ? Mathf.RoundToInt(vision.ForwardDir.X * DirQuantScale) : 0,
                    Qfy = directional ? Mathf.RoundToInt(vision.ForwardDir.Y * DirQuantScale) : 0,
                    Qci = directional ? Mathf.RoundToInt(vision.CosInner * 256f) : 0,
                    Qco = directional ? Mathf.RoundToInt(vision.CosOuter * 256f) : 0,
                    Unobstructed = unobstructed,
                    IsAllied = isAllied,
                });
            }
        }

        static bool VisionInputsMatch(in VisionHeader header)
        {
            if (!header.Equals(in prevVisionHeader) || curSources.Count != prevSources.Count)
                return false;
            for (int i = 0; i < curSources.Count; i++)
            {
                var a = curSources[i];
                var b = prevSources[i];
                if (a.Id != b.Id || a.Qx != b.Qx || a.Qy != b.Qy || a.Qr != b.Qr
                    || a.Qfr != b.Qfr || a.Qfx != b.Qfx || a.Qfy != b.Qfy
                    || a.Qci != b.Qci || a.Qco != b.Qco
                    || a.Unobstructed != b.Unobstructed || a.IsAllied != b.IsAllied)
                    return false;
            }
            return true;
        }

        static void SaveVisionInputs(in VisionHeader header)
        {
            hasPrevVisionSig = true;
            prevVisionHeader = header;
            prevSources.Clear();
            for (int i = 0; i < curSources.Count; i++)
                prevSources.Add(curSources[i]);
        }

        static void StampTeamVision(MapNavGrid nav, int dynamicSightStamp, uint blockedDoorMask, int ncells, bool fullClear)
        {
            int w = nav.Width;
            int h = nav.Height;

            int prevStampGen = cacheStampGen;
            cacheStampGen += fullClear ? 2 : 1;
            int curStampGen = cacheStampGen;

            if (fullClear)
            {
                Array.Clear(targetMask, 0, ncells);
                Array.Clear(teamSightMask, 0, ncells);
                Array.Clear(prevTargetTiles, 0, tileCount);
                Array.Clear(curTargetTiles, 0, tileCount);
                Array.Clear(prevTeamTiles, 0, tileCount);
                Array.Clear(curTeamTiles, 0, tileCount);
                Array.Clear(dirtyTiles, 0, tileCount);
                Array.Clear(smoothingTiles, 0, tileCount);
                isSmoothing = false;
            }
            else
            {
                ClearActiveTiles(targetMask, prevTargetTiles, w, h);
                Array.Clear(curTargetTiles, 0, tileCount);
                Array.Clear(curTeamTiles, 0, tileCount);
                Array.Clear(dirtyTiles, 0, tileCount);
            }

            // 1. Allied sources (capture zone, base spawn, allied units) -> targetMask & curTeamTiles.
            for (int i = 0; i < curSources.Count; i++)
            {
                var src = curSources[i];
                if (!src.IsAllied) continue;
                var cache = GetOrUpdateSourceCache(nav, in src, dynamicSightStamp, blockedDoorMask, prevStampGen, curStampGen, fullClear);
                if (cache.Bw > 0 && cache.Bh > 0)
                {
                    CompositeLocalMask(targetMask, w, cache.Mask, cache.C0, cache.R0, cache.Bw, cache.Bh);
                    MarkTiles(curTeamTiles, cache.C0, cache.R0, cache.Bw, cache.Bh);
                    MarkTiles(curTargetTiles, cache.C0, cache.R0, cache.Bw, cache.Bh);
                }
            }

            // Snapshot allied/personal sight before stamping enemy-reveal circles so gameplay VFX/projectile queries match Simulation.HasSightFor.
            SyncTeamSightTiles(targetMask, teamSightMask, curTeamTiles, prevTeamTiles, w, h, fullClear);

            // 2. Enemy reveal circles -> targetMask & curTargetTiles only.
            for (int i = 0; i < curSources.Count; i++)
            {
                var src = curSources[i];
                if (src.IsAllied) continue;
                var cache = GetOrUpdateSourceCache(nav, in src, dynamicSightStamp, blockedDoorMask, prevStampGen, curStampGen, fullClear);
                if (cache.Bw > 0 && cache.Bh > 0)
                {
                    CompositeLocalMask(targetMask, w, cache.Mask, cache.C0, cache.R0, cache.Bw, cache.Bh);
                    MarkTiles(curTargetTiles, cache.C0, cache.R0, cache.Bw, cache.Bh);
                }
            }

            // 3. Mark tiles for sources that disappeared since the previous stamp, and recycle long-stale cache entries.
            staleCacheKeys.Clear();
            foreach (var kv in sourceCaches)
            {
                var entry = kv.Value;
                if (!fullClear && entry.LastUsedStamp == prevStampGen && entry.Valid && entry.Bw > 0 && entry.Bh > 0)
                    MarkTiles(dirtyTiles, entry.C0, entry.R0, entry.Bw, entry.Bh);
                if (curStampGen - entry.LastUsedStamp > CacheEvictStaleStamps)
                    staleCacheKeys.Add(kv.Key);
            }
            for (int i = 0; i < staleCacheKeys.Count; i++)
            {
                int key = staleCacheKeys[i];
                if (sourceCaches.TryGetValue(key, out var entry))
                {
                    sourceCaches.Remove(key);
                    entry.Valid = false;
                    entry.Nav = null;
                    if (sourceCachePool.Count < MaxPooledSourceCaches)
                        sourceCachePool.Push(entry);
                }
            }

            if (!fullClear)
            {
                for (int t = 0; t < tileCount; t++)
                {
                    if (dirtyTiles[t] != 0)
                    {
                        smoothingTiles[t] = 1;
                        isSmoothing = true;
                    }
                }
            }

            (prevTargetTiles, curTargetTiles) = (curTargetTiles, prevTargetTiles);
            (prevTeamTiles, curTeamTiles) = (curTeamTiles, prevTeamTiles);
        }

        static SourceMaskCache GetOrUpdateSourceCache(
            MapNavGrid nav, in VisionSource src, int dynamicSightStamp, uint blockedDoorMask,
            int prevStampGen, int curStampGen, bool fullClear)
        {
            if (!sourceCaches.TryGetValue(src.Id, out var cache))
            {
                cache = sourceCachePool.Count > 0 ? sourceCachePool.Pop() : new SourceMaskCache();
                cache.Id = src.Id;
                cache.Valid = false;
                cache.Nav = null;
                cache.LastUsedStamp = -1;
                sourceCaches[src.Id] = cache;
            }

            bool wasActivePrev = !fullClear && cache.LastUsedStamp == prevStampGen;
            int dynVer = src.Unobstructed ? 0 : dynamicSightStamp;
            uint doorMask = src.Unobstructed ? 0u : blockedDoorMask;
            bool cacheHit = cache.Valid
                && ReferenceEquals(cache.Nav, nav)
                && cache.DynamicVersion == dynVer
                && cache.BlockedDoorMask == doorMask
                && cache.Qx == src.Qx && cache.Qy == src.Qy
                && cache.Qr == src.Qr && cache.Qfr == src.Qfr
                && cache.Qfx == src.Qfx && cache.Qfy == src.Qfy
                && cache.Qci == src.Qci && cache.Qco == src.Qco
                && cache.Unobstructed == src.Unobstructed
                && cache.IsAllied == src.IsAllied;

            if (!cacheHit)
            {
                if (wasActivePrev && cache.Valid && cache.Bw > 0 && cache.Bh > 0)
                    MarkTiles(dirtyTiles, cache.C0, cache.R0, cache.Bw, cache.Bh);

                ComputeSourceBounds(nav, src.Pos, in src.Vision, out int c0, out int r0, out int bw, out int bh);
                if (bw > 0 && bh > 0)
                {
                    int needed = bw * bh;
                    if (cache.Mask == null || cache.Mask.Length < needed)
                    {
                        int alloc = needed + 512;
                        if (cache.Mask != null) alloc = Math.Max(alloc, cache.Mask.Length * 2);
                        cache.Mask = new byte[alloc];
                    }
                    Array.Clear(cache.Mask, 0, needed);
                    if (src.Unobstructed && !src.Vision.IsDirectional)
                        nav.StampCircleMaskLocal(src.Pos, src.Vision.Radius, cache.Mask, c0, r0, bw, bh, FeatherUnits);
                    else
                        nav.StampSightMaskLocal(src.Pos, in src.Vision, cache.Mask, c0, r0, bw, bh, FeatherUnits, doorMask);
                }

                cache.Nav = nav;
                cache.DynamicVersion = dynVer;
                cache.BlockedDoorMask = doorMask;
                cache.Qx = src.Qx;
                cache.Qy = src.Qy;
                cache.Qr = src.Qr;
                cache.Qfr = src.Qfr;
                cache.Qfx = src.Qfx;
                cache.Qfy = src.Qfy;
                cache.Qci = src.Qci;
                cache.Qco = src.Qco;
                cache.Unobstructed = src.Unobstructed;
                cache.IsAllied = src.IsAllied;
                cache.C0 = c0;
                cache.R0 = r0;
                cache.Bw = bw;
                cache.Bh = bh;
                cache.Valid = true;
            }

            if (!fullClear && (!cacheHit || !wasActivePrev) && cache.Bw > 0 && cache.Bh > 0)
                MarkTiles(dirtyTiles, cache.C0, cache.R0, cache.Bw, cache.Bh);

            cache.LastUsedStamp = curStampGen;
            return cache;
        }

        static void ComputeSourceBounds(
            MapNavGrid nav, Num.Vector2 center, in VisionProfile vision,
            out int c0, out int r0, out int bw, out int bh)
        {
            float effMaxR = vision.IsDirectional ? vision.MaxRadius : vision.Radius;
            if (effMaxR <= 0f || !float.IsFinite(effMaxR) || !float.IsFinite(center.X) || !float.IsFinite(center.Y))
            {
                c0 = r0 = bw = bh = 0;
                return;
            }
            int c1, r1;
            if (!vision.IsDirectional)
            {
                float r = vision.Radius;
                c0 = Math.Max(0, (int)MathF.Floor((center.X - r - nav.OriginX) / nav.Cell));
                c1 = Math.Min(nav.Width - 1, (int)MathF.Floor((center.X + r - nav.OriginX) / nav.Cell));
                r0 = Math.Max(0, (int)MathF.Floor((center.Y - r - nav.OriginY) / nav.Cell));
                r1 = Math.Min(nav.Height - 1, (int)MathF.Floor((center.Y + r - nav.OriginY) / nav.Cell));
            }
            else
            {
                vision.GetWorldBounds(center, out float minX, out float minY, out float maxX, out float maxY);
                c0 = Math.Max(0, (int)MathF.Floor((minX - nav.OriginX) / nav.Cell));
                c1 = Math.Min(nav.Width - 1, (int)MathF.Floor((maxX - nav.OriginX) / nav.Cell));
                r0 = Math.Max(0, (int)MathF.Floor((minY - nav.OriginY) / nav.Cell));
                r1 = Math.Min(nav.Height - 1, (int)MathF.Floor((maxY - nav.OriginY) / nav.Cell));
            }
            if (c0 > c1 || r0 > r1)
            {
                c0 = r0 = bw = bh = 0;
                return;
            }
            bw = c1 - c0 + 1;
            bh = r1 - r0 + 1;
        }

        static void CompositeLocalMask(byte[] dst, int navW, byte[] src, int c0, int r0, int bw, int bh)
        {
            for (int lr = 0; lr < bh; lr++)
            {
                int dstRow = (r0 + lr) * navW + c0;
                int srcRow = lr * bw;
                for (int lc = 0; lc < bw; lc++)
                {
                    byte v = src[srcRow + lc];
                    if (v > dst[dstRow + lc])
                        dst[dstRow + lc] = v;
                }
            }
        }

        static void MarkTiles(byte[] tiles, int c0, int r0, int bw, int bh)
        {
            if (bw <= 0 || bh <= 0) return;
            int tx0 = c0 >> TileShift;
            int tx1 = (c0 + bw - 1) >> TileShift;
            int ty0 = r0 >> TileShift;
            int ty1 = (r0 + bh - 1) >> TileShift;
            for (int ty = ty0; ty <= ty1; ty++)
            {
                int rowOff = ty * tilesX;
                for (int tx = tx0; tx <= tx1; tx++)
                    tiles[rowOff + tx] = 1;
            }
        }

        static void ClearActiveTiles(byte[] mask, byte[] activeTiles, int w, int h)
        {
            for (int ty = 0; ty < tilesY; ty++)
            {
                int tileRowOff = ty * tilesX;
                int r0 = ty << TileShift;
                int r1 = Math.Min(h, r0 + TileSize);
                int tx = 0;
                while (tx < tilesX)
                {
                    if (activeTiles[tileRowOff + tx] == 0) { tx++; continue; }
                    int txStart = tx;
                    while (tx < tilesX && activeTiles[tileRowOff + tx] != 0) tx++;
                    int c0 = txStart << TileShift;
                    int c1 = Math.Min(w, tx << TileShift);
                    int len = c1 - c0;
                    for (int r = r0; r < r1; r++)
                        Array.Clear(mask, r * w + c0, len);
                }
            }
        }

        static void SyncTeamSightTiles(byte[] src, byte[] dst, byte[] curTiles, byte[] prevTiles, int w, int h, bool prevCleared)
        {
            for (int ty = 0; ty < tilesY; ty++)
            {
                int tileRowOff = ty * tilesX;
                int r0 = ty << TileShift;
                int r1 = Math.Min(h, r0 + TileSize);

                int tx = 0;
                while (tx < tilesX)
                {
                    if (curTiles[tileRowOff + tx] == 0) { tx++; continue; }
                    int txStart = tx;
                    while (tx < tilesX && curTiles[tileRowOff + tx] != 0) tx++;
                    int c0 = txStart << TileShift;
                    int c1 = Math.Min(w, tx << TileShift);
                    int len = c1 - c0;
                    for (int r = r0; r < r1; r++)
                    {
                        int off = r * w + c0;
                        Buffer.BlockCopy(src, off, dst, off, len);
                    }
                }

                if (prevCleared) continue;

                tx = 0;
                while (tx < tilesX)
                {
                    if (prevTiles[tileRowOff + tx] == 0 || curTiles[tileRowOff + tx] != 0) { tx++; continue; }
                    int txStart = tx;
                    while (tx < tilesX && prevTiles[tileRowOff + tx] != 0 && curTiles[tileRowOff + tx] == 0) tx++;
                    int c0 = txStart << TileShift;
                    int c1 = Math.Min(w, tx << TileShift);
                    int len = c1 - c0;
                    for (int r = r0; r < r1; r++)
                        Array.Clear(dst, r * w + c0, len);
                }
            }
        }

        internal static void SampleMinimapRect(Rect mapBounds, int width, int height, byte[] rgbaOut)
        {
            if (width <= 0 || height <= 0 || rgbaOut == null) return;
            int totalBytes = width * height * 4;
            if (rgbaOut.Length < totalBytes) return;

            if (!IsActive || boundNav == null || smoothMask == null || mapBounds.width <= 0f || mapBounds.height <= 0f)
            {
                Array.Clear(rgbaOut, 0, totalBytes);
                return;
            }

            int navW = boundNav.Width;
            int navH = boundNav.Height;
            float cell = boundNav.Cell;
            if (navW <= 0 || navH <= 0 || cell <= 0f || smoothMask.Length < navW * navH)
            {
                Array.Clear(rgbaOut, 0, totalBytes);
                return;
            }

            float invCell = 1f / cell;
            float stepSimX = mapBounds.width / width;
            float stepSimY = mapBounds.height / height;
            float stepFx = stepSimX * invCell;
            float shiftX = boundSnowSlot > 0 ? MapNavGrid.SnowSlotOffsetX(boundSnowSlot) : 0f;
            float startFx = (mapBounds.xMin + shiftX + 0.5f * stepSimX - boundNav.OriginX) * invCell - 0.5f;
            float startSimY = mapBounds.yMin + 0.5f * stepSimY;
            float originY = boundNav.OriginY;
            int maxCol = navW - 1;
            int maxRow = navH - 1;
            const float invSpan = 1f / 0.84f;
            float[] mask = smoothMask;

            for (int py = 0; py < height; py++)
            {
                float simY = startSimY + py * stepSimY;
                float fy = (simY - originY) * invCell - 0.5f;
                int y0, y1;
                float ty;
                if (fy <= 0f)
                {
                    y0 = 0;
                    y1 = 0;
                    ty = 0f;
                }
                else
                {
                    y0 = (int)fy;
                    if (y0 >= maxRow)
                    {
                        y0 = maxRow;
                        y1 = maxRow;
                        ty = 0f;
                    }
                    else
                    {
                        y1 = y0 + 1;
                        ty = fy - y0;
                    }
                }

                int r0 = y0 * navW;
                int r1 = y1 * navW;
                float fx = startFx;
                int outIdx = py * width * 4;

                for (int px = 0; px < width; px++, fx += stepFx)
                {
                    float rawVis;
                    if (fx <= 0f)
                    {
                        float v0 = mask[r0];
                        rawVis = v0 + (mask[r1] - v0) * ty;
                    }
                    else
                    {
                        int x0 = (int)fx;
                        if (x0 >= maxCol)
                        {
                            float v0 = mask[r0 + maxCol];
                            rawVis = v0 + (mask[r1 + maxCol] - v0) * ty;
                        }
                        else
                        {
                            float tx = fx - x0;
                            int i0 = r0 + x0;
                            int i1 = r1 + x0;
                            float m00 = mask[i0];
                            float v0 = m00 + (mask[i0 + 1] - m00) * tx;
                            float m10 = mask[i1];
                            float v1 = m10 + (mask[i1 + 1] - m10) * tx;
                            rawVis = v0 + (v1 - v0) * ty;
                        }
                    }

                    float s = (rawVis - 0.08f) * invSpan;
                    byte alpha;
                    if (s <= 0f)
                    {
                        alpha = 185;
                    }
                    else if (s >= 1f)
                    {
                        alpha = 0;
                    }
                    else
                    {
                        float vis = s * s * (3f - 2f * s);
                        alpha = (byte)((1f - vis) * 185f + 0.5f);
                    }

                    rgbaOut[outIdx] = 6;
                    rgbaOut[outIdx + 1] = 10;
                    rgbaOut[outIdx + 2] = 18;
                    rgbaOut[outIdx + 3] = alpha;
                    outIdx += 4;
                }
            }
        }
    }
}
