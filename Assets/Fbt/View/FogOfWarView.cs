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

        struct VisionHeader
        {
            public int OwnTeam;
            public int OwnUnitId;
            public bool IsolatedVision;
            public bool RoundsEnabled;
            public bool HasCaptureZone;
            public int ZoneX, ZoneY, ZoneR;
            public bool HasBaseSpawn;
            public int SpawnX, SpawnY;
            public bool DuelActive;

            public bool Equals(in VisionHeader other) =>
                OwnTeam == other.OwnTeam
                && OwnUnitId == other.OwnUnitId
                && IsolatedVision == other.IsolatedVision
                && RoundsEnabled == other.RoundsEnabled
                && HasCaptureZone == other.HasCaptureZone
                && ZoneX == other.ZoneX
                && ZoneY == other.ZoneY
                && ZoneR == other.ZoneR
                && HasBaseSpawn == other.HasBaseSpawn
                && SpawnX == other.SpawnX
                && SpawnY == other.SpawnY
                && DuelActive == other.DuelActive;
        }

        struct VisionSource
        {
            public int Id;
            public Num.Vector2 Pos;
            public VisionProfile Vision;
            public int Qx, Qy, Qr, Qfr, Qfx, Qfy;
            public bool Unobstructed;
            public bool IsAllied;
        }

        static readonly Color FogColor = new Color(0.008f, 0.014f, 0.030f, 0.78f);
        static readonly Color BlackoutFogColor = new Color(0.004f, 0.007f, 0.018f, 0.90f);
        static readonly Color SnowFogColor = new Color(0.065f, 0.115f, 0.185f, 0.86f);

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
        static bool boundInSnow;
        static int boundRound = -1;
        static bool hasSnapped;
        static bool uploaded;
        static double lastStampTime = -100.0;
        static double lastMinimapBumpTime = -100.0;
        static bool minimapDirty;

        static bool hasPrevVisionSig;
        static VisionHeader prevVisionHeader;
        static readonly List<VisionSource> prevSources = new List<VisionSource>(8);
        static readonly List<VisionSource> curSources = new List<VisionSource>(8);
        static readonly List<AbilityVisionSpot> scratchVisionSpots = new List<AbilityVisionSpot>(16);

        static bool hasPrevStampRect;
        static int prevStampC0, prevStampR0, prevStampC1, prevStampR1;
        static bool isSmoothing;
        static float smoothUploadAccum;
        static int smoothC0, smoothR0, smoothC1, smoothR1;

        static Vector4 lastFowBounds;
        static Vector4 lastFowTexelSize;

        internal static bool IsActive { get; private set; }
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
            boundNav.CellOf(simPos.X, simPos.Y, out int c, out int r);
            int w = boundNav.Width;
            int h = boundNav.Height;
            if ((uint)c >= (uint)w || (uint)r >= (uint)h) return 0f;
            int idx = r * w + c;
            return (uint)idx < (uint)smoothMask.Length ? Mathf.Clamp01(smoothMask[idx]) : 0f;
        }

        internal static void Clear()
        {
            IsActive = false;
            hasSnapped = false;
            uploaded = false;
            boundWorld = null;
            boundNav = null;
            boundTeam = -1;
            boundOwnUnitId = -1;
            boundIsolated = false;
            boundInSnow = false;
            boundRound = -1;
            lastStampTime = -100.0;
            lastMinimapBumpTime = -100.0;
            minimapDirty = false;
            hasPrevVisionSig = false;
            prevSources.Clear();
            curSources.Clear();
            hasPrevStampRect = false;
            isSmoothing = false;
            smoothUploadAccum = 0f;
            lastFowBounds = default;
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

            int ownTeam = ownUnit.Team;
            int ownUnitId = ownUnit.Id;
            bool isolated = world.IsVisionIsolated(ownUnit);
            bool inSnow = nav.ZoneId(ownUnit.Position.X, ownUnit.Position.Y) == MapNavGrid.ZoneSnow
                || (MapWorld.Current != null && MapWorld.Current.ShownZone == MapWorld.SnowZone);
            int roundNumber = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            bool contextChanged = world != boundWorld || nav != boundNav || ownTeam != boundTeam || roundNumber != boundRound;
            bool viewerChanged = ownUnitId != boundOwnUnitId || isolated != boundIsolated || inSnow != boundInSnow;
            bool snap = !Application.isPlaying || !hasSnapped || contextChanged;

            boundWorld = world;
            boundNav = nav;
            boundTeam = ownTeam;
            boundOwnUnitId = ownUnitId;
            boundIsolated = isolated;
            boundInSnow = inSnow;
            boundRound = roundNumber;

            double now = Time.unscaledTimeAsDouble;
            if (snap || viewerChanged || Math.Abs(now - lastStampTime) >= StampInterval)
            {
                lastStampTime = now;
                GatherVisionInputs(world, ownUnit, isolated, views, out var curHeader);
                if (snap || !hasPrevVisionSig || !VisionInputsMatch(in curHeader))
                {
                    SaveVisionInputs(in curHeader);
                    StampTeamVision(world, nav, ownUnit, isolated, ncells, snap);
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
                float dt = world.Paused ? 0f : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.25f);
                if (dt > 0f)
                {
                    smoothUploadAccum += dt;
                    if (smoothUploadAccum >= UploadInterval || !uploaded)
                    {
                        float stepDt = Mathf.Min(smoothUploadAccum, 0.25f);
                        smoothUploadAccum = 0f;
                        float kReveal = 1f - Mathf.Exp(-RevealRate * stepDt);
                        float kClose = 1f - Mathf.Exp(-CloseRate * stepDt);
                        int nextC0 = w, nextR0 = h, nextC1 = -1, nextR1 = -1;
                        if (useR8)
                        {
                            for (int r = smoothR0; r <= smoothR1; r++)
                            {
                                int rowOff = r * w;
                                for (int c = smoothC0; c <= smoothC1; c++)
                                {
                                    int i = rowOff + c;
                                    float target = targetMask[i] * Inv255;
                                    float cur = smoothMask[i];
                                    if (cur == target) continue;
                                    float diff = target - cur;
                                    cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                                    smoothMask[i] = cur;
                                    if (cur != target)
                                    {
                                        if (c < nextC0) nextC0 = c;
                                        if (c > nextC1) nextC1 = c;
                                        if (r < nextR0) nextR0 = r;
                                        if (r > nextR1) nextR1 = r;
                                    }
                                    byte b = (byte)(cur * 255f + 0.5f);
                                    if (uploadBytes[i] != b)
                                    {
                                        uploadBytes[i] = b;
                                        anyByteChanged = true;
                                    }
                                }
                            }
                        }
                        else
                        {
                            for (int r = smoothR0; r <= smoothR1; r++)
                            {
                                int rowOff = r * w;
                                for (int c = smoothC0; c <= smoothC1; c++)
                                {
                                    int i = rowOff + c;
                                    float target = targetMask[i] * Inv255;
                                    float cur = smoothMask[i];
                                    if (cur == target) continue;
                                    float diff = target - cur;
                                    cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                                    smoothMask[i] = cur;
                                    if (cur != target)
                                    {
                                        if (c < nextC0) nextC0 = c;
                                        if (c > nextC1) nextC1 = c;
                                        if (r < nextR0) nextR0 = r;
                                        if (r > nextR1) nextR1 = r;
                                    }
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
                        }

                        if (nextC1 >= nextC0)
                        {
                            smoothC0 = nextC0;
                            smoothR0 = nextR0;
                            smoothC1 = nextC1;
                            smoothR1 = nextR1;
                        }
                        else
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

            var fowBounds = new Vector4(nav.OriginX, nav.OriginY, 1f / (w * nav.Cell), 1f / (h * nav.Cell));
            var fowTexelSize = new Vector4(1f / w, 1f / h, w, h);

            bool becameActive = !IsActive;
            IsActive = true;
            var fogColor = inSnow ? SnowFogColor : (isolated ? BlackoutFogColor : FogColor);
            if (anyByteChanged || becameActive || viewerChanged || fowBounds != lastFowBounds || fowTexelSize != lastFowTexelSize || !HoverOutlineRenderFeature.HasFogOfWar)
            {
                lastFowBounds = fowBounds;
                lastFowTexelSize = fowTexelSize;
                Shader.SetGlobalTexture(IdFowTex, fowTex);
                Shader.SetGlobalVector(IdFowBounds, fowBounds);
                Shader.SetGlobalVector(IdFowTexelSize, fowTexelSize);
                Shader.SetGlobalColor(IdFowColor, fogColor);
                Shader.SetGlobalFloat(IdFowEnabled, 1f);
                HoverOutlineRenderFeature.SetFogOfWar(fowTex, fowBounds, fowTexelSize, fogColor);
            }
            EnemyVisionConeView.Update(world, ownUnit, views, active: true);
        }

        static void GatherVisionInputs(Simulation world, Unit ownUnit, bool isolated, UnitViews views, out VisionHeader header)
        {
            int ownTeam = ownUnit.Team;
            int ownUnitId = ownUnit.Id;
            bool roundsEnabled = world.Rounds.Enabled;
            bool hasZone = !isolated && world.Rounds.IsCaptureZoneActive;
            bool hasSpawn = !isolated && roundsEnabled && (ownTeam == 0 || ownTeam == 1);
            var spawnPos = hasSpawn ? world.Rounds.SpawnOf(ownTeam) : default;

            header = new VisionHeader
            {
                OwnTeam = ownTeam,
                OwnUnitId = ownUnitId,
                IsolatedVision = isolated,
                RoundsEnabled = roundsEnabled,
                HasCaptureZone = hasZone,
                ZoneX = hasZone ? Mathf.RoundToInt(world.Rounds.ZoneCenter.X * 0.5f) : 0,
                ZoneY = hasZone ? Mathf.RoundToInt(world.Rounds.ZoneCenter.Y * 0.5f) : 0,
                ZoneR = hasZone ? Mathf.RoundToInt(world.Rounds.ZoneRadius) : 0,
                HasBaseSpawn = hasSpawn,
                SpawnX = hasSpawn ? Mathf.RoundToInt(spawnPos.X * 0.5f) : 0,
                SpawnY = hasSpawn ? Mathf.RoundToInt(spawnPos.Y * 0.5f) : 0,
                DuelActive = world.Rounds.Duel.IsActive,
            };

            bool enemyFogVision = isolated
                ? ownUnit.IsAlive && ownUnit.GrantsEnemyFogVision
                : world.HasTeamEnemyFogVision(ownTeam);
            curSources.Clear();
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                bool isAllied = u.Team == ownTeam;
                if (isAllied && !isolated)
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
                            var sv = VisionProfile.Circle(sp.Radius, sp.Unobstructed);
                            curSources.Add(new VisionSource
                            {
                                Id = -((u.Id + 1) * 65536 + (sp.Key & 0xFFFF)),
                                Pos = sp.Position,
                                Vision = sv,
                                Qx = Mathf.RoundToInt(sp.Position.X * 0.5f),
                                Qy = Mathf.RoundToInt(sp.Position.Y * 0.5f),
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
                    vision = world.GetUnitVision(u);
                    unobstructed = vision.Unobstructed;
                }
                else
                {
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
                    vision = VisionProfile.Circle(selfRevealed ? 360f : modRevealed ? 140f : EnemyFogRevealRadius);
                    unobstructed = true;
                }
                if (vision.MaxRadius <= 0f) continue;
                var pos = views != null && views.TryGetDrawnSimPosition(u.Id, out var drawnPos) ? drawnPos : u.Position;
                if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y)) continue;
                curSources.Add(new VisionSource
                {
                    Id = u.Id,
                    Pos = pos,
                    Vision = vision,
                    Qx = Mathf.RoundToInt(pos.X * 0.5f),
                    Qy = Mathf.RoundToInt(pos.Y * 0.5f),
                    Qr = Mathf.RoundToInt(vision.Radius),
                    Qfr = vision.IsDirectional ? Mathf.RoundToInt(vision.ForwardRadius) : 0,
                    Qfx = vision.IsDirectional ? Mathf.RoundToInt(vision.ForwardDir.X * 256f) : 0,
                    Qfy = vision.IsDirectional ? Mathf.RoundToInt(vision.ForwardDir.Y * 256f) : 0,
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
                    || a.Qfr != b.Qfr || a.Qfx != b.Qfx || a.Qfy != b.Qfy || a.Unobstructed != b.Unobstructed || a.IsAllied != b.IsAllied)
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

        static void StampTeamVision(Simulation world, MapNavGrid nav, Unit ownUnit, bool isolated, int ncells, bool fullClear)
        {
            int ownTeam = ownUnit.Team;
            int w = nav.Width;
            if (fullClear)
            {
                Array.Clear(targetMask, 0, ncells);
                hasPrevStampRect = false;
                isSmoothing = false;
            }
            else if (hasPrevStampRect)
            {
                int clearWidth = prevStampC1 - prevStampC0 + 1;
                for (int r = prevStampR0; r <= prevStampR1; r++)
                    Array.Clear(targetMask, r * w + prevStampC0, clearWidth);
            }

            bool hasCurRect = false;
            int curC0 = 0, curR0 = 0, curC1 = -1, curR1 = -1;

            if (!isolated && world.Rounds.IsCaptureZoneActive)
            {
                nav.StampCircleMask(world.Rounds.ZoneCenter, world.Rounds.ZoneRadius, targetMask, FeatherUnits);
                ExpandStampBounds(nav, world.Rounds.ZoneCenter, world.Rounds.ZoneRadius, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
            }
            if (!isolated && world.Rounds.Enabled && (ownTeam == 0 || ownTeam == 1))
            {
                var spawn = world.Rounds.SpawnOf(ownTeam);
                nav.StampCircleMask(spawn, RoundState.BaseShopRadius, targetMask, FeatherUnits);
                ExpandStampBounds(nav, spawn, RoundState.BaseShopRadius, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
                if (world.Rounds.Duel.IsActive && (world.Rounds.Duel.IsSelection || ownUnit == null || !world.Rounds.Duel.IsDuelist(ownUnit)))
                {
                    var lobby = MapNavGrid.DuelLobbyCenter(ownTeam);
                    float lobbyR = DuelState.LobbyShopHalfExtent + 128f;
                    nav.StampCircleMask(lobby, lobbyR, targetMask, FeatherUnits);
                    ExpandStampBounds(nav, lobby, lobbyR, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
                }
            }

            for (int i = 0; i < curSources.Count; i++)
            {
                var src = curSources[i];
                if (!src.IsAllied) continue;
                if (src.Unobstructed && !src.Vision.IsDirectional)
                {
                    nav.StampCircleMask(src.Pos, src.Vision.Radius, targetMask, FeatherUnits);
                    ExpandStampBounds(nav, src.Pos, src.Vision.Radius, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
                }
                else
                {
                    nav.StampSightMask(src.Pos, in src.Vision, targetMask, FeatherUnits);
                    ExpandStampBounds(nav, src.Pos, in src.Vision, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
                }
            }
            // Snapshot allied/personal sight before stamping enemy-reveal circles so gameplay VFX/projectile queries match Simulation.HasSightFor.
            Buffer.BlockCopy(targetMask, 0, teamSightMask, 0, ncells);
            for (int i = 0; i < curSources.Count; i++)
            {
                var src = curSources[i];
                if (src.IsAllied) continue;
                nav.StampCircleMask(src.Pos, src.Vision.Radius, targetMask, FeatherUnits);
                ExpandStampBounds(nav, src.Pos, src.Vision.Radius, ref hasCurRect, ref curC0, ref curR0, ref curC1, ref curR1);
            }

            if (!fullClear)
            {
                if (hasPrevStampRect)
                    IncludeRect(ref isSmoothing, ref smoothC0, ref smoothR0, ref smoothC1, ref smoothR1, prevStampC0, prevStampR0, prevStampC1, prevStampR1);
                if (hasCurRect)
                    IncludeRect(ref isSmoothing, ref smoothC0, ref smoothR0, ref smoothC1, ref smoothR1, curC0, curR0, curC1, curR1);
            }

            hasPrevStampRect = hasCurRect;
            prevStampC0 = curC0;
            prevStampR0 = curR0;
            prevStampC1 = curC1;
            prevStampR1 = curR1;
        }

        static void ExpandStampBounds(
            MapNavGrid nav, Num.Vector2 center, float radius,
            ref bool hasRect, ref int minC, ref int minR, ref int maxC, ref int maxR)
        {
            if (radius <= 0f || !float.IsFinite(radius) || !float.IsFinite(center.X) || !float.IsFinite(center.Y)) return;
            int c0 = Math.Max(0, (int)MathF.Floor((center.X - radius - nav.OriginX) / nav.Cell));
            int c1 = Math.Min(nav.Width - 1, (int)MathF.Floor((center.X + radius - nav.OriginX) / nav.Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((center.Y - radius - nav.OriginY) / nav.Cell));
            int r1 = Math.Min(nav.Height - 1, (int)MathF.Floor((center.Y + radius - nav.OriginY) / nav.Cell));
            if (c0 > c1 || r0 > r1) return;
            IncludeRect(ref hasRect, ref minC, ref minR, ref maxC, ref maxR, c0, r0, c1, r1);
        }

        static void ExpandStampBounds(
            MapNavGrid nav, Num.Vector2 center, in VisionProfile vision,
            ref bool hasRect, ref int minC, ref int minR, ref int maxC, ref int maxR)
        {
            if (vision.MaxRadius <= 0f || !float.IsFinite(vision.MaxRadius) || !float.IsFinite(center.X) || !float.IsFinite(center.Y)) return;
            vision.GetWorldBounds(center, out float minX, out float minY, out float maxX, out float maxY);
            int c0 = Math.Max(0, (int)MathF.Floor((minX - nav.OriginX) / nav.Cell));
            int c1 = Math.Min(nav.Width - 1, (int)MathF.Floor((maxX - nav.OriginX) / nav.Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((minY - nav.OriginY) / nav.Cell));
            int r1 = Math.Min(nav.Height - 1, (int)MathF.Floor((maxY - nav.OriginY) / nav.Cell));
            if (c0 > c1 || r0 > r1) return;
            IncludeRect(ref hasRect, ref minC, ref minR, ref maxC, ref maxR, c0, r0, c1, r1);
        }

        static void IncludeRect(
            ref bool hasRect, ref int minC, ref int minR, ref int maxC, ref int maxR,
            int c0, int r0, int c1, int r1)
        {
            if (!hasRect)
            {
                hasRect = true;
                minC = c0;
                minR = r0;
                maxC = c1;
                maxR = r1;
                return;
            }
            if (c0 < minC) minC = c0;
            if (r0 < minR) minR = r0;
            if (c1 > maxC) maxC = c1;
            if (r1 > maxR) maxR = r1;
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
            float startFx = (mapBounds.xMin + 0.5f * stepSimX - boundNav.OriginX) * invCell - 0.5f;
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
