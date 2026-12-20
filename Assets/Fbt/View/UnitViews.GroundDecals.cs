using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Shared terrain-conforming, hero-stencil-masked ground decal pipeline (HoverOutlineRenderFeature Pass 6–7).
        // Drapes cleanly over curbs, sidewalks, stairs, and slopes while keeping opaque heroes crisp on top,
        // and renders before Fog of War Pass 3 so decals obey fog shading automatically.
        const float GroundIndicatorRimNorm = 0.925f;
        const float GroundCorridorRailNorm = 0.88f;
        const float DefaultGroundIndicatorHeight = 3.20f;
        const int MaxTimedGroundDecals = 24;

        struct TimedGroundDecal
        {
            public Vector3 Center;
            public float StartSimRadius;
            public float EndSimRadius;
            public float Height;
            public float YawDeg;
            public float Elapsed;
            public float Duration;
            public int ClockUnitId;
            public Color BaseTint;
            public Color GlowTint;
            public bool Dashed;
            public Texture2D CustomTexture;
        }

        static Texture2D groundAoeZoneTex;
        static Texture2D groundAoeRimTex;
        static Texture2D groundAoeOuterRingTex;
        static Texture2D groundAoePulseFillTex;
        static Texture2D groundCorridorBaseTex;
        static Texture2D groundCorridorGlowTex;
        static Texture2D groundCorridorDashedTex;
        static readonly Dictionary<int, (Texture2D BaseTex, Texture2D GlowTex)> groundConeTexCache =
            new Dictionary<int, (Texture2D, Texture2D)>(4);

        readonly List<HoverOutlineRenderFeature.GroundDecalEntry> groundDecalDrawList =
            new List<HoverOutlineRenderFeature.GroundDecalEntry>(16);
        readonly List<HoverOutlineRenderFeature.GroundDecalOccluderEntry> groundDecalOccluderList =
            new List<HoverOutlineRenderFeature.GroundDecalOccluderEntry>(8);
        readonly List<TimedGroundDecal> timedGroundDecals = new List<TimedGroundDecal>(8);
        bool heroStencilMaskRequested;

        internal void RequestHeroStencilMask() => heroStencilMaskRequested = true;
        internal void QueueGroundDecal(HoverOutlineRenderFeature.GroundDecalEntry entry) => groundDecalDrawList.Add(entry);

        void BeginGroundDecalsFrame()
        {
            groundDecalDrawList.Clear();
            groundDecalOccluderList.Clear();
            heroStencilMaskRequested = false;
        }

        void StepTimedGroundDecals(bool worldPaused)
        {
            if (timedGroundDecals.Count == 0) return;
            EnsureSharedGroundDecalAssets();

            for (int i = timedGroundDecals.Count - 1; i >= 0; i--)
            {
                var item = timedGroundDecals[i];
                if (!worldPaused)
                    item.Elapsed += frameDt * ResolveUnitClock(item.ClockUnitId);
                if (item.Elapsed >= item.Duration || item.Duration <= 1e-4f)
                {
                    timedGroundDecals.RemoveAt(i);
                    continue;
                }
                timedGroundDecals[i] = item;

                float t = Mathf.Clamp01(item.Elapsed / item.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                float fade = (1f - t) * (1f - t);
                float simRadius = Mathf.Lerp(item.StartSimRadius, item.EndSimRadius, easeOut);
                float diameter = SimRadiusToDecalDiameter(simRadius);
                var tex = item.CustomTexture != null
                    ? item.CustomTexture
                    : (item.Dashed ? groundAoeOuterRingTex : groundAoeRimTex);
                if (tex == null || diameter <= 1e-3f) continue;

                if (item.BaseTint.a > 0.002f)
                {
                    var baseCol = item.BaseTint;
                    baseCol.a *= fade;
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = item.Center,
                        Diameter = diameter,
                        Height = item.Height,
                        YawDeg = item.YawDeg,
                        Texture = tex,
                        Tint = baseCol,
                        Additive = false,
                    });
                }
                if (item.GlowTint.a > 0.002f)
                {
                    var glowCol = item.GlowTint;
                    glowCol.a *= fade;
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = item.Center,
                        Diameter = diameter,
                        Height = item.Height,
                        YawDeg = item.YawDeg,
                        Texture = tex,
                        Tint = glowCol,
                        Additive = true,
                    });
                }
            }
        }

        void CommitGroundDecalsFrame()
        {
            if (groundDecalDrawList.Count == 0 && !heroStencilMaskRequested)
            {
                HoverOutlineRenderFeature.ClearGroundDecals();
                return;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Transform == null || e.HiddenByFog || e.MeshHidden || e.UsingTranslucentMaterials
                    || e.Renderers == null || e.Renderers.Length == 0 || !e.Transform.gameObject.activeInHierarchy)
                    continue;
                var pos = e.Transform.position;
                if (heroStencilMaskRequested || IsNearAnyGroundDecal(pos))
                    groundDecalOccluderList.Add(new HoverOutlineRenderFeature.GroundDecalOccluderEntry { Renderers = e.Renderers, Skip = e.Ring });
                if (e.Double != null && e.Double.Visible && e.Double.Renderers != null && e.Double.Renderers.Length > 0
                    && (heroStencilMaskRequested || IsNearAnyGroundDecal(pos + e.Double.Offset)))
                    groundDecalOccluderList.Add(new HoverOutlineRenderFeature.GroundDecalOccluderEntry { Renderers = e.Double.Renderers, Skip = e.Double.Ring });
            }
            HoverOutlineRenderFeature.SetGroundDecals(groundDecalDrawList, groundDecalOccluderList, heroStencilMaskRequested);
        }

        bool IsNearAnyGroundDecal(Vector3 pos)
        {
            for (int d = 0; d < groundDecalDrawList.Count; d++)
            {
                var dec = groundDecalDrawList[d];
                float dx = pos.x - dec.Center.x;
                float dz = pos.z - dec.Center.z;
                float reach = Mathf.Max(dec.Diameter, dec.Length) * 0.5f + 1.4f;
                if (dx * dx + dz * dz <= reach * reach && Mathf.Abs(pos.y - dec.Center.y) <= dec.Height * 0.5f + 2.5f)
                    return true;
            }
            return false;
        }

        void ClearGroundDecals()
        {
            timedGroundDecals.Clear();
            groundDecalDrawList.Clear();
            groundDecalOccluderList.Clear();
            heroStencilMaskRequested = false;
            HoverOutlineRenderFeature.ClearGroundDecals();
        }

        static float SimRadiusToDecalDiameter(float simRadius) =>
            Mathf.Max(0f, simRadius * WorldScale.MetersPerUnit * 2f / GroundIndicatorRimNorm);

        internal static Color PerceptionCircleColor(int seed, int unitId)
        {
            // Random palette per application with a golden-angle step to separate nearby IDs.
            float hue = Mathf.Repeat((seed & 65535) / 65536f + unitId * 0.618034f, 1f);
            return Color.HSVToRGB(hue, 0.90f, 1f);
        }

        void ShowPerceptionCircle(Vector3 center, int seed, int unitId)
        {
            var tint = PerceptionCircleColor(seed, unitId);
            PushAoeZoneDecal(center, 65f, tint, tint);
            tint.a = 0.78f;
            PushAoeFillPulseDecal(center, 65f, 1f, tint);
        }

        internal void PushAoeZoneDecal(Vector3 groundCenter, float simRadius, Color baseTint, Color glowTint,
            float yawDeg = 0f, bool dashed = false, float height = DefaultGroundIndicatorHeight)
        {
            if (simRadius <= 1e-3f) return;
            EnsureSharedGroundDecalAssets();
            float diameter = SimRadiusToDecalDiameter(simRadius);
            var baseTex = dashed ? groundAoeOuterRingTex : groundAoeZoneTex;
            var glowTex = dashed ? groundAoeOuterRingTex : groundAoeRimTex;

            if (baseTex != null && baseTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Height = height,
                    YawDeg = yawDeg,
                    Texture = baseTex,
                    Tint = baseTint,
                    Additive = false,
                });
            }
            if (glowTex != null && glowTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Height = height,
                    YawDeg = yawDeg,
                    Texture = glowTex,
                    Tint = glowTint,
                    Additive = true,
                });
            }
        }

        void PushAoeFillPulseDecal(Vector3 groundCenter, float simRadius, float progress, Color glowTint,
            float yawDeg = 0f, float height = DefaultGroundIndicatorHeight)
        {
            if (simRadius <= 1e-3f || glowTint.a <= 0.002f) return;
            EnsureSharedGroundDecalAssets();
            if (groundAoePulseFillTex == null) return;

            float p = Mathf.Clamp01(progress);
            float scaledRadius = simRadius * Mathf.Lerp(0.14f, 1.0f, p);
            groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
            {
                Center = groundCenter,
                Diameter = SimRadiusToDecalDiameter(scaledRadius),
                Height = height,
                YawDeg = yawDeg,
                Texture = groundAoePulseFillTex,
                Tint = glowTint,
                Additive = true,
            });
        }

        void PushGroundCorridorDecal(Vector3 startGround, Vector3 endGround, float simWidth,
            Color baseTint, Color glowTint, bool dashed = false, float height = DefaultGroundIndicatorHeight)
        {
            var delta = new Vector3(endGround.x - startGround.x, 0f, endGround.z - startGround.z);
            float lenMeters = delta.magnitude;
            if (lenMeters < 0.12f || simWidth <= 1e-2f) return;
            EnsureSharedGroundDecalAssets();

            float widthMeters = Mathf.Max(0.28f, simWidth * WorldScale.MetersPerUnit / GroundCorridorRailNorm);
            float yawDeg = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            var center = (startGround + endGround) * 0.5f;
            float midGroundY = WorldScale.GroundY(center.x, center.z);
            float minY = Mathf.Min(midGroundY, Mathf.Min(startGround.y, endGround.y));
            float maxY = Mathf.Max(midGroundY, Mathf.Max(startGround.y, endGround.y));
            center.y = (minY + maxY) * 0.5f;
            float boxHeight = Mathf.Max(height, (maxY - minY) + 2.4f);

            var baseTex = dashed ? groundCorridorDashedTex : groundCorridorBaseTex;
            var glowTex = dashed ? groundCorridorDashedTex : groundCorridorGlowTex;

            if (baseTex != null && baseTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = widthMeters,
                    Length = lenMeters,
                    Height = boxHeight,
                    YawDeg = yawDeg,
                    Texture = baseTex,
                    Tint = baseTint,
                    Additive = false,
                });
            }
            if (glowTex != null && glowTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = widthMeters,
                    Length = lenMeters,
                    Height = boxHeight,
                    YawDeg = yawDeg,
                    Texture = glowTex,
                    Tint = glowTint,
                    Additive = true,
                });
            }
        }

        internal void PushGroundConeDecal(Vector3 groundCenter, float simRadius, float coneAngleDeg, float yawDeg,
            Color baseTint, Color glowTint, float height = DefaultGroundIndicatorHeight)
        {
            if (simRadius <= 1e-3f || coneAngleDeg <= 1f) return;
            int angleKey = Mathf.Clamp(Mathf.RoundToInt(coneAngleDeg), 10, 360);
            if (!groundConeTexCache.TryGetValue(angleKey, out var pair) || pair.BaseTex == null || pair.GlowTex == null)
            {
                pair = (BuildGroundConeBaseTexture(512, angleKey), BuildGroundConeGlowTexture(512, angleKey));
                groundConeTexCache[angleKey] = pair;
            }

            float diameter = SimRadiusToDecalDiameter(simRadius);
            float boxHeight = Mathf.Max(height, 4.4f);

            if (pair.BaseTex != null && baseTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Length = diameter,
                    Height = boxHeight,
                    YawDeg = yawDeg,
                    Texture = pair.BaseTex,
                    Tint = baseTint,
                    Additive = false,
                });
            }
            if (pair.GlowTex != null && glowTint.a > 0.002f)
            {
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = groundCenter,
                    Diameter = diameter,
                    Length = diameter,
                    Height = boxHeight,
                    YawDeg = yawDeg,
                    Texture = pair.GlowTex,
                    Tint = glowTint,
                    Additive = true,
                });
            }
        }

        void SpawnTimedAoeRingFlash(int clockUnitId, Vector3 groundCenter, float simRadius, float duration,
            Color baseTint, Color glowTint, bool dashed = false, float endScale = 1.04f, float yawDeg = 0f,
            float height = DefaultGroundIndicatorHeight, Texture2D customTexture = null)
        {
            if (simRadius <= 1e-3f || duration <= 1e-4f) return;
            if (timedGroundDecals.Count >= MaxTimedGroundDecals)
                timedGroundDecals.RemoveAt(0);
            timedGroundDecals.Add(new TimedGroundDecal
            {
                Center = groundCenter,
                StartSimRadius = simRadius,
                EndSimRadius = simRadius * Mathf.Max(0.2f, endScale),
                Height = height,
                YawDeg = yawDeg,
                Elapsed = 0f,
                Duration = duration,
                ClockUnitId = clockUnitId,
                BaseTint = baseTint,
                GlowTint = glowTint,
                Dashed = dashed,
                CustomTexture = customTexture,
            });
        }

        static void EnsureSharedGroundDecalAssets()
        {
            if (groundAoeZoneTex == null) groundAoeZoneTex = BuildGroundAoeZoneTexture(256);
            if (groundAoeRimTex == null) groundAoeRimTex = BuildGroundAoeRimTexture(256);
            if (groundAoeOuterRingTex == null) groundAoeOuterRingTex = BuildGroundAoeOuterRingTexture(256);
            if (groundAoePulseFillTex == null) groundAoePulseFillTex = BuildGroundAoePulseFillTexture(256);
            if (groundCorridorBaseTex == null) groundCorridorBaseTex = BuildGroundCorridorBaseTexture(256);
            if (groundCorridorGlowTex == null) groundCorridorGlowTex = BuildGroundCorridorGlowTexture(256);
            if (groundCorridorDashedTex == null) groundCorridorDashedTex = BuildGroundCorridorDashedTexture(256);
        }

        static void DisposeSharedGroundDecalAssets()
        {
            DestroyRuntimeObj(ref groundAoeZoneTex);
            DestroyRuntimeObj(ref groundAoeRimTex);
            DestroyRuntimeObj(ref groundAoeOuterRingTex);
            DestroyRuntimeObj(ref groundAoePulseFillTex);
            DestroyRuntimeObj(ref groundCorridorBaseTex);
            DestroyRuntimeObj(ref groundCorridorGlowTex);
            DestroyRuntimeObj(ref groundCorridorDashedTex);
            foreach (var kv in groundConeTexCache)
            {
                var b = kv.Value.BaseTex;
                var g = kv.Value.GlowTex;
                DestroyRuntimeObj(ref b);
                DestroyRuntimeObj(ref g);
            }
            groundConeTexCache.Clear();
        }

        // HLSL-style smoothstep(edge0, edge1, x): returns 0 at <= edge0, 1 at >= edge1.
        // NOTE: Unity's Mathf.SmoothStep(from, to, t) interpolates values instead of remapping a domain!
        static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static Texture2D CreateDecalTexture(string name, int size, Color[] pixels)
        {
            // mipChain: false preserves crisp ring borders even at grazing side-camera angles (e.g. G combo).
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static float ComputeRimTickMask(float r, float ang)
        {
            // 4 cardinal inward notches + 4 shorter diagonal ticks anchored to the perimeter rim.
            float cardFold = Mathf.Abs(Mathf.Sin(ang * 2f));
            float cardAng = Mathf.Clamp01(1f - cardFold / 0.068f);
            float cardRad = SmoothRange(0.81f, 0.84f, r) * (1f - SmoothRange(GroundIndicatorRimNorm, GroundIndicatorRimNorm + 0.018f, r));

            float diagFold = Mathf.Abs(Mathf.Cos(ang * 2f));
            float diagAng = Mathf.Clamp01(1f - diagFold / 0.050f);
            float diagRad = SmoothRange(0.855f, 0.880f, r) * (1f - SmoothRange(GroundIndicatorRimNorm, GroundIndicatorRimNorm + 0.015f, r));

            return Mathf.Max(cardAng * cardRad, diagAng * diagRad * 0.78f);
        }

        static Texture2D BuildGroundAoeZoneTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = 1f - SmoothRange(0.014f, 0.030f, rimDist);
                float darkFrame = (1f - SmoothRange(0.028f, 0.056f, rimDist)) * (1f - rimCore);
                float innerLine = (1f - SmoothRange(0.006f, 0.016f, Mathf.Abs(r - 0.835f))) * 0.55f;
                float ticks = ComputeRimTickMask(r, ang) * 0.88f;

                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.016f, GroundIndicatorRimNorm + 0.006f, r);
                float radialFill = Mathf.Lerp(0.14f, 0.36f, Mathf.Pow(Mathf.Clamp01(r / GroundIndicatorRimNorm), 1.55f)) * insideMask;

                float brightMask = Mathf.Clamp01(Mathf.Max(rimCore, Mathf.Max(ticks, innerLine)));
                float alpha = Mathf.Clamp01(Mathf.Max(radialFill, Mathf.Max(brightMask, darkFrame * 0.78f)) * edgeClip);
                float lum = Mathf.Lerp(0.84f, 1.0f, brightMask);
                lum = Mathf.Lerp(lum, 0.14f, darkFrame * (1f - brightMask));
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture("GroundAoeZone", size, px);
        }

        static Texture2D BuildGroundAoeRimTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = 1f - SmoothRange(0.012f, 0.026f, rimDist);
                float rimHalo = Mathf.Exp(-Mathf.Pow(rimDist / 0.044f, 2f)) * 0.48f;
                float innerLine = Mathf.Exp(-Mathf.Pow((r - 0.835f) / 0.012f, 2f)) * 0.36f;
                float ticks = ComputeRimTickMask(r, ang) * 0.88f;
                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.01f, GroundIndicatorRimNorm + 0.01f, r);
                float edgeWash = SmoothRange(0.68f, GroundIndicatorRimNorm, r) * insideMask * 0.14f;

                float alpha = Mathf.Clamp01(Mathf.Max(edgeWash, Mathf.Max(rimCore, Mathf.Max(rimHalo, Mathf.Max(innerLine, ticks)))) * edgeClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture("GroundAoeRim", size, px);
        }

        static Texture2D BuildGroundAoeOuterRingTexture(int size)
        {
            const float dashCount = 20f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float dashMask = SmoothRange(-0.20f, 0.12f, Mathf.Cos(ang * dashCount));

                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = (1f - SmoothRange(0.012f, 0.028f, rimDist)) * dashMask;
                float rimHalo = Mathf.Exp(-Mathf.Pow(rimDist / 0.042f, 2f)) * (0.10f + 0.38f * dashMask);

                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.01f, GroundIndicatorRimNorm + 0.008f, r);
                float outerBand = SmoothRange(0.70f, GroundIndicatorRimNorm, r) * insideMask * 0.14f;

                float alpha = Mathf.Clamp01(Mathf.Max(outerBand, Mathf.Max(rimCore, rimHalo)) * edgeClip);
                float lum = Mathf.Lerp(0.84f, 1.0f, rimCore);
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture("GroundAoeOuterRing", size, px);
        }

        static Texture2D BuildGroundAoePulseFillTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float edgeClip = 1f - SmoothRange(0.966f, 0.996f, r);
                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float crest = Mathf.Max(1f - SmoothRange(0.012f, 0.028f, rimDist), Mathf.Exp(-Mathf.Pow(rimDist / 0.044f, 2f)) * 0.48f);
                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.01f, GroundIndicatorRimNorm + 0.01f, r);
                float wake = Mathf.Lerp(0.06f, 0.28f, Mathf.Pow(Mathf.Clamp01(r / GroundIndicatorRimNorm), 2.0f)) * insideMask;

                float alpha = Mathf.Clamp01(Mathf.Max(crest, wake) * edgeClip);
                float lum = Mathf.Lerp(0.86f, 1.0f, crest);
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture("GroundAoePulseFill", size, px);
        }

        static Texture2D BuildGroundCorridorBaseTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = (y + 0.5f) / size;
                if (ax >= 0.995f || v <= 0.004f || v >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float endClip = SmoothRange(0.005f, 0.045f, v) * (1f - SmoothRange(0.962f, 0.995f, v));
                float sideClip = 1f - SmoothRange(0.955f, 0.995f, ax);
                float railDist = Mathf.Abs(ax - GroundCorridorRailNorm);
                float railCore = 1f - SmoothRange(0.022f, 0.048f, railDist);
                float darkFrame = (1f - SmoothRange(0.046f, 0.092f, railDist)) * (1f - railCore);

                float insideX = 1f - SmoothRange(GroundCorridorRailNorm - 0.035f, GroundCorridorRailNorm + 0.015f, ax);
                float tipBar = (1f - SmoothRange(0.010f, 0.024f, Mathf.Abs(v - 0.952f))) * insideX;
                float fill = Mathf.Lerp(0.12f, 0.28f, v) * insideX;

                float brightMask = Mathf.Clamp01(Mathf.Max(railCore, tipBar));
                float alpha = Mathf.Clamp01(Mathf.Max(fill, Mathf.Max(brightMask, darkFrame * 0.78f)) * endClip * sideClip);
                float lum = Mathf.Lerp(0.84f, 1.0f, brightMask);
                lum = Mathf.Lerp(lum, 0.14f, darkFrame * (1f - brightMask));
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture("GroundCorridorBase", size, px);
        }

        static Texture2D BuildGroundCorridorGlowTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = (y + 0.5f) / size;
                if (ax >= 0.995f || v <= 0.004f || v >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float endClip = SmoothRange(0.005f, 0.045f, v) * (1f - SmoothRange(0.964f, 0.996f, v));
                float sideClip = 1f - SmoothRange(0.955f, 0.995f, ax);
                float railDist = Mathf.Abs(ax - GroundCorridorRailNorm);
                float railCore = 1f - SmoothRange(0.018f, 0.042f, railDist);
                float railHalo = Mathf.Exp(-Mathf.Pow(railDist / 0.075f, 2f)) * 0.40f;

                float insideX = 1f - SmoothRange(GroundCorridorRailNorm - 0.035f, GroundCorridorRailNorm + 0.015f, ax);
                float chevInnerX = 1f - SmoothRange(0.56f, 0.76f, ax);
                float tipChevV = 0.960f - ax * 0.095f;
                float tipChev = (1f - SmoothRange(0.010f, 0.025f, Mathf.Abs(v - tipChevV))) * insideX;
                float midChev1 = (1f - SmoothRange(0.009f, 0.021f, Mathf.Abs(v - (0.64f - ax * 0.085f)))) * chevInnerX * 0.72f;
                float midChev2 = (1f - SmoothRange(0.009f, 0.021f, Mathf.Abs(v - (0.34f - ax * 0.085f)))) * chevInnerX * 0.60f;
                float centerLine = (1f - SmoothRange(0.012f, 0.034f, ax)) * 0.16f;

                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(railCore, railHalo), Mathf.Max(tipChev, Mathf.Max(midChev1, Mathf.Max(midChev2, centerLine)))) * endClip * sideClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture("GroundCorridorGlow", size, px);
        }

        static Texture2D BuildGroundCorridorDashedTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                float v = (y + 0.5f) / size;
                if (ax >= 0.995f || v <= 0.004f || v >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float endClip = SmoothRange(0.005f, 0.042f, v) * (1f - SmoothRange(0.964f, 0.996f, v));
                float sideClip = 1f - SmoothRange(0.955f, 0.995f, ax);
                float dashMask = SmoothRange(-0.18f, 0.14f, Mathf.Sin(v * 24f * Mathf.PI));

                float railDist = Mathf.Abs(ax - GroundCorridorRailNorm);
                float railCore = (1f - SmoothRange(0.020f, 0.044f, railDist)) * dashMask;
                float railHalo = Mathf.Exp(-Mathf.Pow(railDist / 0.075f, 2f)) * (0.08f + 0.34f * dashMask);

                float insideX = 1f - SmoothRange(GroundCorridorRailNorm - 0.035f, GroundCorridorRailNorm + 0.015f, ax);
                float tipBar = (1f - SmoothRange(0.010f, 0.024f, Mathf.Abs(v - 0.952f))) * insideX;
                float centerDash = (1f - SmoothRange(0.018f, 0.044f, ax)) * dashMask * 0.42f;

                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(railCore, railHalo), Mathf.Max(tipBar, centerDash)) * endClip * sideClip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture("GroundCorridorDashed", size, px);
        }

        static Texture2D BuildGroundConeBaseTexture(int size, float coneAngleDeg)
        {
            float halfRad = coneAngleDeg * 0.5f * Mathf.Deg2Rad;
            float innerCut = 0.06f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f || r <= innerCut * 0.5f) { px[y * size + x] = Color.clear; continue; }

                // Forward axis in decal space is +v (local +Z).
                float ang = Mathf.Atan2(Mathf.Abs(u), v);
                float sideDist = r * Mathf.Sin(Mathf.Abs(ang - halfRad));
                bool outsideAngle = ang > halfRad;
                float signedSide = outsideAngle ? sideDist : -sideDist;

                float outerClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float innerFade = SmoothRange(innerCut * 0.5f, innerCut * 1.45f, r);
                float angleClip = 1f - SmoothRange(0.022f, 0.048f, signedSide);
                float clip = outerClip * innerFade * angleClip;
                if (clip <= 0.002f) { px[y * size + x] = Color.clear; continue; }

                float insideAngle = 1f - SmoothRange(-0.012f, 0.008f, signedSide);
                float insideR = 1f - SmoothRange(GroundIndicatorRimNorm - 0.012f, GroundIndicatorRimNorm + 0.006f, r);
                float insideSector = insideAngle * insideR;

                float arcDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float arcCore = (1f - SmoothRange(0.010f, 0.022f, arcDist)) * insideAngle;
                float sideCore = (1f - SmoothRange(0.009f, 0.021f, sideDist)) * insideR;
                float rimCore = Mathf.Max(arcCore, sideCore);

                float arcDark = (1f - SmoothRange(0.020f, 0.042f, arcDist)) * (1f - arcCore) * insideAngle;
                float sideDark = (1f - SmoothRange(0.019f, 0.040f, sideDist)) * (1f - sideCore) * insideR;
                float darkFrame = Mathf.Max(arcDark, sideDark) * (1f - rimCore);

                float innerArc = (1f - SmoothRange(0.005f, 0.013f, Mathf.Abs(r - 0.845f))) * insideSector * 0.45f;
                float midArc = (1f - SmoothRange(0.004f, 0.011f, Mathf.Abs(r - 0.52f))) * insideSector * 0.22f;
                float fill = Mathf.Lerp(0.11f, 0.26f, Mathf.Pow(Mathf.Clamp01(r / GroundIndicatorRimNorm), 1.45f)) * insideSector;

                float brightMask = Mathf.Clamp01(Mathf.Max(rimCore, Mathf.Max(innerArc, midArc)));
                float alpha = Mathf.Clamp01(Mathf.Max(fill, Mathf.Max(brightMask, darkFrame * 0.78f)) * clip);
                float lum = Mathf.Lerp(0.84f, 1.0f, brightMask);
                lum = Mathf.Lerp(lum, 0.14f, darkFrame * (1f - brightMask));
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture($"GroundConeBase_{Mathf.RoundToInt(coneAngleDeg)}", size, px);
        }

        static Texture2D BuildGroundConeGlowTexture(int size, float coneAngleDeg)
        {
            float halfRad = coneAngleDeg * 0.5f * Mathf.Deg2Rad;
            float innerCut = 0.06f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f || r <= innerCut * 0.5f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(Mathf.Abs(u), v);
                float sideDist = r * Mathf.Sin(Mathf.Abs(ang - halfRad));
                float signedSide = ang > halfRad ? sideDist : -sideDist;

                float outerClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float innerFade = SmoothRange(innerCut * 0.5f, innerCut * 1.45f, r);
                float angleClip = 1f - SmoothRange(0.022f, 0.048f, signedSide);
                float clip = outerClip * innerFade * angleClip;
                if (clip <= 0.002f) { px[y * size + x] = Color.clear; continue; }

                float insideAngle = 1f - SmoothRange(-0.012f, 0.008f, signedSide);
                float insideR = 1f - SmoothRange(GroundIndicatorRimNorm - 0.010f, GroundIndicatorRimNorm + 0.008f, r);
                float insideSector = insideAngle * insideR;

                float arcDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float arcCore = (1f - SmoothRange(0.009f, 0.020f, arcDist)) * insideAngle;
                float arcHalo = Mathf.Exp(-Mathf.Pow(arcDist / 0.036f, 2f)) * 0.42f * insideAngle;

                float sideCore = (1f - SmoothRange(0.008f, 0.019f, sideDist)) * insideR;
                float sideHalo = Mathf.Exp(-Mathf.Pow(sideDist / 0.034f, 2f)) * 0.38f * insideR;

                float innerArc = Mathf.Exp(-Mathf.Pow((r - 0.845f) / 0.010f, 2f)) * 0.32f * insideSector;
                float midArc = Mathf.Exp(-Mathf.Pow((r - 0.52f) / 0.009f, 2f)) * 0.18f * insideSector;
                float edgeWash = SmoothRange(0.72f, GroundIndicatorRimNorm, r) * insideSector * 0.10f;

                float alpha = Mathf.Clamp01(Mathf.Max(
                    Mathf.Max(arcCore, arcHalo),
                    Mathf.Max(Mathf.Max(sideCore, sideHalo), Mathf.Max(edgeWash, Mathf.Max(innerArc, midArc)))) * clip);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return CreateDecalTexture($"GroundConeGlow_{Mathf.RoundToInt(coneAngleDeg)}", size, px);
        }
    }
}
