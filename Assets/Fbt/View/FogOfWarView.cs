using System;
using Fbt.Core;
using UnityEngine;
using Object = UnityEngine.Object;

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
        const float FeatherUnits = 96f;
        const float RevealRate = 16f;
        const float CloseRate = 9f;
        const float Inv255 = 1f / 255f;

        static readonly Color FogColor = new Color(0.008f, 0.014f, 0.030f, 0.78f);

        static readonly int IdFowTex = Shader.PropertyToID("_FbtFowTex");
        static readonly int IdFowBounds = Shader.PropertyToID("_FbtFowBounds");
        static readonly int IdFowTexelSize = Shader.PropertyToID("_FbtFowTexelSize");
        static readonly int IdFowColor = Shader.PropertyToID("_FbtFowColor");
        static readonly int IdFowEnabled = Shader.PropertyToID("_FbtFowEnabled");

        static Texture2D fowTex;
        static bool useR8;
        static byte[] targetMask;
        static float[] smoothMask;
        static byte[] uploadBytes;

        static Simulation boundWorld;
        static MapNavGrid boundNav;
        static int boundTeam = -1;
        static int boundRound = -1;
        static bool hasSnapped;
        static bool uploaded;
        static double lastStampTime = -100.0;

        internal static bool IsActive { get; private set; }

        internal static void SnapNext() => hasSnapped = false;

        internal static void Clear()
        {
            IsActive = false;
            hasSnapped = false;
            uploaded = false;
            boundWorld = null;
            boundNav = null;
            boundTeam = -1;
            boundRound = -1;
            lastStampTime = -100.0;
            HoverOutlineRenderFeature.ClearFogOfWar();
            Shader.SetGlobalFloat(IdFowEnabled, 0f);
        }

        internal static void Dispose()
        {
            Clear();
            DestroyTexture();
            targetMask = null;
            smoothMask = null;
            uploadBytes = null;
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
            if (!active || world == null || ownUnit == null || world.Nav == null || !world.Nav.IsLoaded)
            {
                if (IsActive || boundNav != null) Clear();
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

            bool r8Supported = SystemInfo.SupportsTextureFormat(TextureFormat.R8);
            int requiredUploadBytes = r8Supported ? ncells : ncells * 4;
            if (fowTex == null || fowTex.width != w || fowTex.height != h || useR8 != r8Supported)
            {
                DestroyTexture();
                useR8 = r8Supported;
                fowTex = new Texture2D(w, h, useR8 ? TextureFormat.R8 : TextureFormat.RGBA32, mipChain: false, linear: true)
                {
                    name = "FbtFogOfWar",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                uploaded = false;
                hasSnapped = false;
            }

            if (targetMask == null || targetMask.Length != ncells) targetMask = new byte[ncells];
            if (smoothMask == null || smoothMask.Length != ncells) smoothMask = new float[ncells];
            if (uploadBytes == null || uploadBytes.Length != requiredUploadBytes)
            {
                uploadBytes = new byte[requiredUploadBytes];
                uploaded = false;
            }

            int ownTeam = ownUnit.Team;
            int roundNumber = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            bool contextChanged = world != boundWorld || nav != boundNav || ownTeam != boundTeam || roundNumber != boundRound;
            bool snap = !Application.isPlaying || !hasSnapped || contextChanged;

            boundWorld = world;
            boundNav = nav;
            boundTeam = ownTeam;
            boundRound = roundNumber;

            double now = Time.unscaledTimeAsDouble;
            if (snap || Math.Abs(now - lastStampTime) >= StampInterval)
            {
                lastStampTime = now;
                StampTeamVision(world, nav, ownTeam, views, ncells);
            }

            bool anyByteChanged = !uploaded;
            if (snap)
            {
                hasSnapped = true;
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
            else
            {
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.25f);
                if (dt > 0f)
                {
                    float kReveal = 1f - Mathf.Exp(-RevealRate * dt);
                    float kClose = 1f - Mathf.Exp(-CloseRate * dt);
                    if (useR8)
                    {
                        for (int i = 0; i < ncells; i++)
                        {
                            float target = targetMask[i] * Inv255;
                            float cur = smoothMask[i];
                            if (cur == target) continue;
                            float diff = target - cur;
                            cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                            smoothMask[i] = cur;
                            byte b = (byte)(cur * 255f + 0.5f);
                            if (uploadBytes[i] != b)
                            {
                                uploadBytes[i] = b;
                                anyByteChanged = true;
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < ncells; i++)
                        {
                            float target = targetMask[i] * Inv255;
                            float cur = smoothMask[i];
                            if (cur == target) continue;
                            float diff = target - cur;
                            cur = Mathf.Abs(diff) <= 0.002f ? target : cur + diff * (diff > 0f ? kReveal : kClose);
                            smoothMask[i] = cur;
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
            }

            if (anyByteChanged)
            {
                fowTex.LoadRawTextureData(uploadBytes);
                fowTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                uploaded = true;
            }

            var fowBounds = new Vector4(nav.OriginX, nav.OriginY, 1f / (w * nav.Cell), 1f / (h * nav.Cell));
            var fowTexelSize = new Vector4(1f / w, 1f / h, w, h);

            IsActive = true;
            Shader.SetGlobalTexture(IdFowTex, fowTex);
            Shader.SetGlobalVector(IdFowBounds, fowBounds);
            Shader.SetGlobalVector(IdFowTexelSize, fowTexelSize);
            Shader.SetGlobalColor(IdFowColor, FogColor);
            Shader.SetGlobalFloat(IdFowEnabled, 1f);
            HoverOutlineRenderFeature.SetFogOfWar(fowTex, fowBounds, fowTexelSize, FogColor);
        }

        static void StampTeamVision(Simulation world, MapNavGrid nav, int ownTeam, UnitViews views, int ncells)
        {
            Array.Clear(targetMask, 0, ncells);
            if (world.Rounds.Enabled && world.Rounds.HasCaptureZone)
                nav.StampCircleMask(world.Rounds.ZoneCenter, world.Rounds.ZoneRadius, targetMask, FeatherUnits);
            if (world.Rounds.Enabled && (ownTeam == 0 || ownTeam == 1))
                nav.StampCircleMask(world.Rounds.SpawnOf(ownTeam), RoundState.BaseShopRadius, targetMask, FeatherUnits);

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team != ownTeam || u.IsHiddenByItem) continue;
                float radius = u.Kind switch
                {
                    UnitKind.Hero or UnitKind.Decoy => Simulation.HeroVisionRange,
                    UnitKind.Master when u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand => Simulation.MasterVisionRange,
                    UnitKind.Summon => Simulation.MasterVisionRange,
                    UnitKind.Ward when u.Loadout == Loadouts.WardObserver => Simulation.ObserverWardVisionRange,
                    _ => 0f,
                };
                if (radius <= 0f) continue;
                var pos = views != null && views.TryGetDrawnSimPosition(u.Id, out var drawnPos) ? drawnPos : u.Position;
                nav.StampSightMask(pos, radius, targetMask, FeatherUnits);
            }
        }

        internal static float SampleVisibility(float simX, float simY)
        {
            if (!IsActive || boundNav == null || smoothMask == null) return 1f;
            int w = boundNav.Width;
            int h = boundNav.Height;
            if (w <= 0 || h <= 0 || smoothMask.Length < w * h) return 1f;

            float fx = (simX - boundNav.OriginX) / boundNav.Cell - 0.5f;
            float fy = (simY - boundNav.OriginY) / boundNav.Cell - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1);
            int y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = Mathf.Clamp01(fx - x0);
            float ty = Mathf.Clamp01(fy - y0);

            int r0 = y0 * w;
            int r1 = y1 * w;
            float v0 = Mathf.Lerp(smoothMask[r0 + x0], smoothMask[r0 + x1], tx);
            float v1 = Mathf.Lerp(smoothMask[r1 + x0], smoothMask[r1 + x1], tx);
            float vis = Mathf.Lerp(v0, v1, ty);
            float s = Mathf.Clamp01((vis - 0.08f) * (1f / 0.84f));
            return s * s * (3f - 2f * s);
        }
    }
}
