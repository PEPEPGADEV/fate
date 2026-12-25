using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Procedural, 3-draw-call Christmas &amp; Japanese New Year ("Winter Illumination") decoration rig
    /// for Winter Fuyuki: grand illuminated Christmas trees with tinsel, wrapped gifts &amp; golden stars,
    /// tufted pine &amp; round fairy-light garlands along the riverside promenade, footbridge, crimson arch
    /// bridge (+ icicle curtain lights), shopping arcade, church arch, and avenue streetlamps,
    /// Keyakizaka-style champagne-gold illuminated park/boulevard trees, delicate eaves icicles,
    /// traditional Oshogatsu Kadomatsu, Shimenawa &amp; chochin lanterns at Ryuudou Temple and Emiya
    /// Residence, and snowmen on non-walkable park planters. Zero scene mutation and zero nav interference.
    /// </summary>
    internal static class FuyukiWinterFestiveProps
    {
        static readonly int IdWinterSnowScale = Shader.PropertyToID("_WinterSnowScale");
        static readonly int IdDayIntensity = Shader.PropertyToID("_DayIntensity");
        static readonly int IdNightIntensity = Shader.PropertyToID("_NightIntensity");
        static readonly int IdTwinkleAmp = Shader.PropertyToID("_TwinkleAmp");
        static readonly int IdIsHalo = Shader.PropertyToID("_IsHalo");
        static readonly int IdSrcBlend = Shader.PropertyToID("_SrcBlend");
        static readonly int IdDstBlend = Shader.PropertyToID("_DstBlend");
        static readonly int IdZWrite = Shader.PropertyToID("_ZWrite");

        // Shared sRGB palette colors (converted cleanly via Color.linear at build time).
        static readonly Color PineDeep = new Color(0.05f, 0.21f, 0.11f);
        static readonly Color PineRich = new Color(0.09f, 0.34f, 0.17f);
        static readonly Color PineSnowTip = new Color(0.86f, 0.91f, 0.98f);
        static readonly Color TrunkBrown = new Color(0.24f, 0.14f, 0.08f);
        static readonly Color CableDark = new Color(0.09f, 0.10f, 0.12f);
        static readonly Color RedFestive = new Color(0.88f, 0.11f, 0.14f);
        static readonly Color GoldFestive = new Color(0.96f, 0.76f, 0.22f);
        static readonly Color TinselGold = new Color(1.00f, 0.84f, 0.36f);
        static readonly Color BlueFestive = new Color(0.16f, 0.44f, 0.88f);
        static readonly Color EmeraldFestive = new Color(0.12f, 0.56f, 0.28f);
        static readonly Color CreamRibbon = new Color(0.96f, 0.93f, 0.85f);
        static readonly Color SnowWhite = new Color(0.91f, 0.94f, 0.99f);
        static readonly Color SnowShadow = new Color(0.71f, 0.80f, 0.92f);
        static readonly Color IcicleBase = new Color(0.74f, 0.87f, 0.98f);
        static readonly Color IcicleTip = new Color(0.90f, 0.96f, 1.00f);
        static readonly Color CarrotOrange = new Color(0.96f, 0.44f, 0.09f);
        static readonly Color DaidaiOrange = new Color(0.96f, 0.54f, 0.10f);
        static readonly Color CoalBlack = new Color(0.08f, 0.09f, 0.11f);
        static readonly Color HatCrimson = new Color(0.78f, 0.10f, 0.14f);
        static readonly Color BambooGreen = new Color(0.22f, 0.50f, 0.19f);
        static readonly Color BambooCut = new Color(0.86f, 0.81f, 0.56f);
        static readonly Color StrawWrap = new Color(0.74f, 0.60f, 0.34f);
        static readonly Color ShideWhite = new Color(0.96f, 0.96f, 0.98f);

        // Festive glow linear colors
        static readonly Color GlowWarmGold = new Color(1.00f, 0.76f, 0.34f);
        static readonly Color GlowChampagne = new Color(1.00f, 0.88f, 0.62f);
        static readonly Color GlowRuby = new Color(1.00f, 0.18f, 0.16f);
        static readonly Color GlowIceWhite = new Color(0.74f, 0.90f, 1.00f);
        static readonly Color GlowIceCyan = new Color(0.46f, 0.82f, 1.00f);
        static readonly Color GlowStarGold = new Color(1.00f, 0.86f, 0.36f);
        static readonly Color GlowChochinRed = new Color(1.00f, 0.24f, 0.13f);
        static readonly Color GlowChochinWhite = new Color(0.92f, 0.76f, 0.56f);

        static readonly Color[] GiftBoxColors = { RedFestive, EmeraldFestive, BlueFestive, GoldFestive, new Color(0.64f, 0.18f, 0.68f) };
        static readonly Color[] GiftRibbonColors = { GoldFestive, CreamRibbon, CreamRibbon, RedFestive, GoldFestive };
        static readonly Color[] BaubleColors = { RedFestive, GoldFestive, BlueFestive, CreamRibbon, new Color(0.88f, 0.24f, 0.44f) };
        static readonly Color[] TreeLightPalette = { GlowWarmGold, GlowChampagne, GlowRuby, GlowWarmGold, GlowIceCyan, GlowChampagne };

        sealed class OpaqueMeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(32768);
            public readonly List<Vector3> Normals = new List<Vector3>(32768);
            public readonly List<Vector4> Uv1AlbedoSmooth = new List<Vector4>(32768);
            public readonly List<Vector4> Uv2NightEm = new List<Vector4>(32768);
            public readonly List<int> Tris = new List<int>(65536);

            public int AddVertex(Vector3 pos, Vector3 nrm, Color srgbAlbedo, float smoothness, Color nightEm = default, float dayEmShare = 0f)
            {
                int idx = Verts.Count;
                Verts.Add(pos);
                Normals.Add(nrm.sqrMagnitude > 1e-6f ? nrm.normalized : Vector3.up);
                Color lin = srgbAlbedo.linear;
                Uv1AlbedoSmooth.Add(new Vector4(lin.r, lin.g, lin.b, smoothness));
                Uv2NightEm.Add(new Vector4(nightEm.r, nightEm.g, nightEm.b, dayEmShare));
                return idx;
            }

            public void AddTri(int a, int b, int c) { Tris.Add(a); Tris.Add(b); Tris.Add(c); }

            public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nrm, Color col, float smooth = 0.15f, Color em = default, float dayShare = 0f)
            {
                int i0 = AddVertex(p0, nrm, col, smooth, em, dayShare);
                int i1 = AddVertex(p1, nrm, col, smooth, em, dayShare);
                int i2 = AddVertex(p2, nrm, col, smooth, em, dayShare);
                int i3 = AddVertex(p3, nrm, col, smooth, em, dayShare);
                AddTri(i0, i1, i2);
                AddTri(i0, i2, i3);
            }

            public void AddBox(Vector3 center, Vector3 size, float yawDeg, Color col, float smooth = 0.25f)
            {
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 h = size * 0.5f;
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                Vector3[] ups = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 n = dirs[f];
                    Vector3 u = ups[f];
                    Vector3 r = Vector3.Cross(u, n);
                    Vector3 fc = Vector3.Scale(n, h);
                    Vector3 ru = Vector3.Scale(r, h);
                    Vector3 uu = Vector3.Scale(u, h);
                    Vector3 wn = rot * n;
                    Vector3 p0 = center + rot * (fc - ru - uu);
                    Vector3 p1 = center + rot * (fc - ru + uu);
                    Vector3 p2 = center + rot * (fc + ru + uu);
                    Vector3 p3 = center + rot * (fc + ru - uu);
                    AddQuad(p0, p1, p2, p3, wn, col, smooth);
                }
            }

            public void AddCylinder(Vector3 bottom, Vector3 top, float rBot, float rTop, int segs, Color colBot, Color colTop, float smooth = 0.18f, bool capTop = true, Color nightEm = default, float dayEmShare = 0f)
            {
                Vector3 axis = top - bottom;
                float len = axis.magnitude;
                if (len < 1e-4f) return;
                Vector3 up = axis / len;
                Vector3 refV = Mathf.Abs(up.y) < 0.95f ? Vector3.up : Vector3.right;
                Vector3 right = Vector3.Cross(up, refV).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;

                int start = Verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    Vector3 radial = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    Vector3 nrm = (radial + up * ((rBot - rTop) / Mathf.Max(0.05f, len))).normalized;
                    AddVertex(bottom + radial * rBot, nrm, colBot, smooth, nightEm, dayEmShare);
                    AddVertex(top + radial * rTop, nrm, colTop, smooth, nightEm, dayEmShare);
                }
                for (int i = 0; i < segs; i++)
                {
                    int b0 = start + i * 2;
                    int t0 = b0 + 1;
                    int b1 = b0 + 2;
                    int t1 = b0 + 3;
                    AddTri(b0, t0, b1);
                    AddTri(b1, t0, t1);
                }
                if (capTop && rTop > 0.002f)
                {
                    int cIdx = AddVertex(top, up, colTop, smooth, nightEm, dayEmShare);
                    int ringStart = Verts.Count;
                    for (int i = 0; i <= segs; i++)
                    {
                        float a = (i / (float)segs) * Mathf.PI * 2f;
                        Vector3 radial = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                        AddVertex(top + radial * rTop, up, colTop, smooth, nightEm, dayEmShare);
                    }
                    for (int i = 0; i < segs; i++)
                        AddTri(cIdx, ringStart + i + 1, ringStart + i);
                }
            }

            public void AddSphere(Vector3 center, Vector3 radii, int lonSegs, int latSegs, Color colLow, Color colHigh, float smooth = 0.2f, Color nightEm = default, float dayEmShare = 0f)
            {
                int start = Verts.Count;
                for (int lat = 0; lat <= latSegs; lat++)
                {
                    float v = lat / (float)latSegs;
                    float phi = (v - 0.5f) * Mathf.PI;
                    float cp = Mathf.Cos(phi);
                    float sp = Mathf.Sin(phi);
                    Color c = Color.Lerp(colLow, colHigh, Mathf.Clamp01(v * 1.15f));
                    for (int lon = 0; lon <= lonSegs; lon++)
                    {
                        float u = lon / (float)lonSegs;
                        float theta = u * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(cp * Mathf.Cos(theta), sp, cp * Mathf.Sin(theta));
                        Vector3 p = center + Vector3.Scale(dir, radii);
                        AddVertex(p, dir, c, smooth, nightEm, dayEmShare);
                    }
                }
                int stride = lonSegs + 1;
                for (int lat = 0; lat < latSegs; lat++)
                {
                    for (int lon = 0; lon < lonSegs; lon++)
                    {
                        int a = start + lat * stride + lon;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        AddTri(a, c, b);
                        AddTri(b, c, d);
                    }
                }
            }

            public void AddTorus(Vector3 center, Vector3 forwardAxis, float majorR, float minorR, int majorSegs, int minorSegs, Color colOuter, Color colInner, float smooth = 0.18f, bool frostyTop = false)
            {
                Vector3 fwd = forwardAxis.normalized;
                Vector3 up = Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.forward;
                Vector3 right = Vector3.Cross(up, fwd).normalized;
                up = Vector3.Cross(fwd, right).normalized;

                int start = Verts.Count;
                for (int i = 0; i <= majorSegs; i++)
                {
                    float a = (i / (float)majorSegs) * Mathf.PI * 2f;
                    // Subtle scalloped organic foliage bumpiness around the wreath ring
                    float bump = 1f + 0.11f * Mathf.Sin(a * 9f);
                    Vector3 ringDir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Vector3 ringCenter = center + ringDir * majorR;
                    for (int j = 0; j <= minorSegs; j++)
                    {
                        float b = (j / (float)minorSegs) * Mathf.PI * 2f;
                        Vector3 nrm = (ringDir * Mathf.Cos(b) + fwd * Mathf.Sin(b)).normalized;
                        float topT = Mathf.Clamp01(nrm.y * 0.5f + 0.5f);
                        Color col = Color.Lerp(colInner, colOuter, topT);
                        if (frostyTop && nrm.y > 0.35f)
                            col = Color.Lerp(col, PineSnowTip, (nrm.y - 0.35f) * 0.65f);
                        AddVertex(ringCenter + nrm * (minorR * bump), nrm, col, smooth);
                    }
                }
                int stride = minorSegs + 1;
                for (int i = 0; i < majorSegs; i++)
                {
                    for (int j = 0; j < minorSegs; j++)
                    {
                        int a = start + i * stride + j;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        AddTri(a, b, c);
                        AddTri(b, d, c);
                    }
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                if (Verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(Verts);
                mesh.SetNormals(Normals);
                mesh.SetUVs(1, Uv1AlbedoSmooth);
                mesh.SetUVs(2, Uv2NightEm);
                mesh.SetTriangles(Tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        sealed class GlowMeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(16384);
            public readonly List<Vector2> Uvs = new List<Vector2>(16384);
            public readonly List<Color> Colors = new List<Color>(16384);
            public readonly List<int> Tris = new List<int>(32768);

            public void AddBulb(Vector3 center, float radius, Color glowCol, float phase01, bool smoothClose = false)
            {
                // Rounded glass fairy-light bulb (smooth 8x4 globe for foreground garlands, compact 6x3 for distant bulbs).
                Color c = new Color(glowCol.r, glowCol.g, glowCol.b, phase01);
                int lonSegs = smoothClose ? 8 : 6;
                int latSegs = smoothClose ? 4 : 3;
                int start = Verts.Count;
                for (int lat = 0; lat <= latSegs; lat++)
                {
                    float v = lat / (float)latSegs;
                    float phi = (v - 0.5f) * Mathf.PI;
                    float cp = Mathf.Cos(phi);
                    float sp = Mathf.Sin(phi);
                    for (int lon = 0; lon <= lonSegs; lon++)
                    {
                        float u = lon / (float)lonSegs;
                        float theta = u * Mathf.PI * 2f;
                        // Slightly elongated teardrop fairy-bulb silhouette
                        Vector3 off = new Vector3(cp * Mathf.Cos(theta) * radius, sp * radius * 1.15f, cp * Mathf.Sin(theta) * radius);
                        Verts.Add(center + off);
                        Uvs.Add(new Vector2(u, v));
                        Colors.Add(c);
                    }
                }
                int stride = lonSegs + 1;
                for (int lat = 0; lat < latSegs; lat++)
                {
                    for (int lon = 0; lon < lonSegs; lon++)
                    {
                        int a = start + lat * stride + lon;
                        int b = a + 1;
                        int c0 = a + stride;
                        int d = c0 + 1;
                        Tris.Add(a); Tris.Add(c0); Tris.Add(b);
                        Tris.Add(b); Tris.Add(c0); Tris.Add(d);
                    }
                }
            }

            public void AddLanternBody(Vector3 center, float radiusXZ, float halfH, Color glowCol, float phase01)
            {
                // Rounded Japanese chochin lantern body (10-sided ribbed barrel).
                Color c = new Color(glowCol.r, glowCol.g, glowCol.b, phase01);
                const int segs = 10;
                int s = Verts.Count;
                float[] yRing = { -halfH, -halfH * 0.45f, halfH * 0.45f, halfH };
                float[] rRing = { radiusXZ * 0.48f, radiusXZ, radiusXZ, radiusXZ * 0.48f };
                for (int r = 0; r < 4; r++)
                {
                    for (int i = 0; i <= segs; i++)
                    {
                        float a = (i / (float)segs) * Mathf.PI * 2f;
                        Verts.Add(center + new Vector3(Mathf.Cos(a) * rRing[r], yRing[r], Mathf.Sin(a) * rRing[r]));
                        Uvs.Add(new Vector2(i / (float)segs, r / 3f));
                        Colors.Add(c);
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < 3; r++)
                {
                    for (int i = 0; i < segs; i++)
                    {
                        int a = s + r * stride + i;
                        int b = a + 1;
                        int c0 = a + stride;
                        int d = c0 + 1;
                        Tris.Add(a); Tris.Add(c0); Tris.Add(b);
                        Tris.Add(b); Tris.Add(c0); Tris.Add(d);
                    }
                }
            }

            public void AddStar3D(Vector3 center, float outerR, float innerR, float thickness, float yawDeg, Color glowCol, float phase01)
            {
                Color c = new Color(glowCol.r, glowCol.g, glowCol.b, phase01);
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                const int pts = 10;
                int frontC = Verts.Count;
                Verts.Add(center + rot * new Vector3(0f, 0f, thickness)); Uvs.Add(Vector2.zero); Colors.Add(c);
                int backC = Verts.Count;
                Verts.Add(center + rot * new Vector3(0f, 0f, -thickness)); Uvs.Add(Vector2.zero); Colors.Add(c);
                int rimStart = Verts.Count;
                for (int i = 0; i < pts; i++)
                {
                    float a = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / pts);
                    float r = (i & 1) == 0 ? outerR : innerR;
                    Verts.Add(center + rot * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                    Uvs.Add(Vector2.zero);
                    Colors.Add(c);
                }
                for (int i = 0; i < pts; i++)
                {
                    int n = (i + 1) % pts;
                    Tris.Add(frontC); Tris.Add(rimStart + i); Tris.Add(rimStart + n);
                    Tris.Add(backC); Tris.Add(rimStart + n); Tris.Add(rimStart + i);
                }
            }

            public void AddHalo(Vector3 center, float radius, Color glowCol, float phase01)
            {
                Color c = new Color(glowCol.r, glowCol.g, glowCol.b, phase01);
                int s = Verts.Count;
                for (int i = 0; i < 4; i++) { Verts.Add(center); Colors.Add(c); }
                Uvs.Add(new Vector2(-radius, -radius));
                Uvs.Add(new Vector2(-radius, radius));
                Uvs.Add(new Vector2(radius, radius));
                Uvs.Add(new Vector2(radius, -radius));
                Tris.Add(s); Tris.Add(s + 1); Tris.Add(s + 2);
                Tris.Add(s); Tris.Add(s + 2); Tris.Add(s + 3);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                if (Verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(Verts);
                mesh.SetUVs(0, Uvs);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        sealed class TreeLightSlot
        {
            public Light Light;
            public System.Numerics.Vector2 SimPos;
            public float BaseIntensity;
        }

        static GameObject rootGo;
        static Mesh opaqueMesh;
        static Mesh bulbMesh;
        static Mesh haloMesh;
        static Material opaqueMat;
        static Material bulbMat;
        static Material haloMat;
        static readonly List<TreeLightSlot> treeLights = new List<TreeLightSlot>(8);
        static MapWorld builtForMap;
        static float lightRngPhase;

        public static void Sync(MapWorld map, MapSky sky, bool active)
        {
            if (!active || map == null)
            {
                if (rootGo != null && rootGo.activeSelf)
                    rootGo.SetActive(false);
                return;
            }

            if (rootGo == null || builtForMap != map)
                Build(map);

            if (rootGo != null && !rootGo.activeSelf)
                rootGo.SetActive(true);

            UpdateTreeLights(sky);
        }

        public static void Dispose()
        {
            if (rootGo != null)
            {
                if (Application.isPlaying) Object.Destroy(rootGo);
                else Object.DestroyImmediate(rootGo);
                rootGo = null;
            }
            ViewRuntimeUtils.DestroySafe(ref opaqueMesh);
            ViewRuntimeUtils.DestroySafe(ref bulbMesh);
            ViewRuntimeUtils.DestroySafe(ref haloMesh);
            ViewRuntimeUtils.DestroySafe(ref opaqueMat);
            ViewRuntimeUtils.DestroySafe(ref bulbMat);
            ViewRuntimeUtils.DestroySafe(ref haloMat);
            treeLights.Clear();
            builtForMap = null;
        }

        static void UpdateTreeLights(MapSky sky)
        {
            if (treeLights.Count == 0) return;
            float night = sky != null ? sky.EffectiveNightShare : 0.28f;
            float dayNightScale = Mathf.Lerp(0.32f, 1.0f, night);
            bool useFog = Application.isPlaying && FogOfWarView.IsActive;
            for (int i = 0; i < treeLights.Count; i++)
            {
                var slot = treeLights[i];
                if (slot.Light == null) continue;
                float vis = useFog ? FogOfWarView.SampleSmoothVisibility(slot.SimPos) : 1f;
                float intensity = slot.BaseIntensity * dayNightScale * vis;
                bool en = intensity > 0.04f;
                if (slot.Light.enabled != en) slot.Light.enabled = en;
                if (en) slot.Light.intensity = intensity;
            }
        }

        static void Build(MapWorld map)
        {
            Dispose();
            builtForMap = map;
            lightRngPhase = 0.13f;

            var opaque = new OpaqueMeshBuilder();
            var bulbs = new GlowMeshBuilder();
            var halos = new GlowMeshBuilder();

            rootGo = new GameObject("_FuyukiWinterFestiveProps") { hideFlags = HideFlags.HideAndDontSave };

            // 1. GRAND ILLUMINATED CHRISTMAS TREES (placed strictly on verified blocked fountains & flat terraces — NEVER on stairs!)
            //    - Three Plaza Fountain Trees rising cleanly out of the frozen stone basins + wrapped gifts around the rim:
            AddChristmasTree(opaque, bulbs, halos, new Vector3(-13.41f, 2.88f, 50.56f), height: 5.35f, baseRadius: 2.02f, giftRingRadius: 2.12f, giftBaseY: 2.86f, addLight: true, lightRange: 13.5f, lightIntensity: 5.2f);
            AddChristmasTree(opaque, bulbs, halos, new Vector3(27.40f, 2.88f, -7.10f), height: 5.15f, baseRadius: 1.95f, giftRingRadius: 2.05f, giftBaseY: 2.86f, addLight: true, lightRange: 13.0f, lightIntensity: 5.0f);
            AddChristmasTree(opaque, bulbs, halos, new Vector3(70.08f, 4.16f, 61.28f), height: 4.95f, baseRadius: 1.88f, giftRingRadius: 1.98f, giftBaseY: 4.14f, addLight: true, lightRange: 12.5f, lightIntensity: 4.6f);

            //    - East Riverside Hero Christmas Tree (verified flat blocked wall planter (16.25, 1.28, 7.80), off all stairs!):
            AddChristmasTree(opaque, bulbs, halos, new Vector3(16.25f, 1.28f, 7.80f), height: 3.65f, baseRadius: 1.18f, giftRingRadius: 1.08f, giftBaseY: 1.28f, addLight: true, lightRange: 11.0f, lightIntensity: 4.4f);
            //    - Cozy Lobby Promenade Mini Christmas Tree + gifts framed comfortably inside left third of Lobby Stage (blocked wall edge):
            AddChristmasTree(opaque, bulbs, halos, new Vector3(-4.05f, 1.28f, 5.85f), height: 2.35f, baseRadius: 0.78f, giftRingRadius: 0.70f, giftBaseY: 1.28f, addLight: true, lightRange: 8.0f, lightIntensity: 2.6f);
            //    - Fuyuki Church Christmas Tree (verified flat blocked SW church porch (72.35, 3.84, -3.95), 100% clear of south stairs!):
            AddChristmasTree(opaque, bulbs, halos, new Vector3(72.35f, 3.84f, -3.95f), height: 4.10f, baseRadius: 1.32f, giftRingRadius: 1.05f, giftBaseY: 3.84f, addLight: true, lightRange: 11.5f, lightIntensity: 4.2f);

            // 2. RIVERSIDE PROMENADE & FOOTBRIDGE TUFTED PINE GARLANDS + ICICLES
            BuildRiversidePromenadeGarlands(opaque, bulbs, halos);

            // 3. CRIMSON FUYUKI ARCH BRIDGE WINTER ILLUMINATION + ICICLE CURTAIN LIGHTS + PIER WREATHS
            BuildArchBridgeIllumination(opaque, bulbs, halos);

            // 4. NORTH STONE BRIDGE, MIYAMA SHOPPING ARCADE & CHURCH ENTRY ARCH GARLANDS, WREATHS & ICICLES
            // North stone bridge parapets + eaves icicles
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(8.55f, 2.72f, 47.08f), new Vector3(17.05f, 2.72f, 47.08f), sag: 0.30f, bulbsCount: 14, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.back, closeDetail: false);
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(8.55f, 2.72f, 51.48f), new Vector3(17.05f, 2.72f, 51.48f), sag: 0.30f, bulbsCount: 14, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.forward, closeDetail: false);
            AddIcicleRow(opaque, new Vector3(8.7f, 2.38f, 46.96f), new Vector3(16.9f, 2.38f, 46.96f), count: 22, minLen: 0.14f, maxLen: 0.32f);
            AddIcicleRow(opaque, new Vector3(8.7f, 2.38f, 51.60f), new Vector3(16.9f, 2.38f, 51.60f), count: 22, minLen: 0.14f, maxLen: 0.32f);

            // Miyama shopping arcade sign frame swag + wreath + delicate icicles
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(-35.45f, 5.18f, 17.00f), new Vector3(-27.55f, 5.18f, 17.00f), sag: 0.24f, bulbsCount: 16, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.back, closeDetail: false);
            AddIcicleRow(opaque, new Vector3(-35.35f, 5.18f, 16.82f), new Vector3(-27.65f, 5.18f, 16.82f), count: 24, minLen: 0.14f, maxLen: 0.34f);

            // Church entry archway swag + wreath + crisp stone lintel icicles
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(67.44f, 7.05f, -3.85f), new Vector3(67.44f, 7.05f, 1.05f), sag: 0.34f, bulbsCount: 12, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.left, closeDetail: false);
            AddIcicleRow(opaque, new Vector3(67.30f, 7.08f, -3.85f), new Vector3(67.30f, 7.08f, 1.05f), count: 16, minLen: 0.15f, maxLen: 0.34f);

            // 5. STREETLAMP CHRISTMAS WREATHS & OVERHEAD AVENUE GARLANDS (from live o_light_pole_* positions)
            BuildStreetlampDecorations(map, opaque, bulbs, halos);

            // 6. JAPANESE KEYAKIZAKA WINTER ILLUMINATION — SPARKLING CHAMPAGNE-GOLD PARK & PROMENADE TREES
            BuildIlluminatedTrees(map, bulbs, halos);

            // 7. JAPANESE NEW YEAR (OSHOGATSU) — RYUUDOU TEMPLE, EMIYA RESIDENCE & NORTH PARK PAVILION
            // Paired Kadomatsu flanking Ryuudou Temple Gate AT THE TOP OF THE STAIRS (verified y=7.68, clearly visible past stone lanterns)
            AddKadomatsu(opaque, new Vector3(-73.88f, 7.68f, 26.28f), scale: 1.08f, yawDeg: 90f);
            AddKadomatsu(opaque, new Vector3(-73.88f, 7.68f, 22.02f), scale: 1.08f, yawDeg: 90f);
            // Braided Oshogatsu Shimenawa rope with white zig-zag shide & daidai orange across Ryuudou Gate lintel
            AddShimenawaSpan(opaque, new Vector3(-73.36f, 10.66f, 21.65f), new Vector3(-73.36f, 10.66f, 26.65f), Vector3.right, sag: 0.18f);

            // Symmetrical paired Kadomatsu flanking Emiya Residence Gate outside the doorway (verified y=5.12, blk=True)
            AddKadomatsu(opaque, new Vector3(-66.80f, 5.12f, 62.35f), scale: 0.94f, yawDeg: 90f);
            AddKadomatsu(opaque, new Vector3(-66.80f, 5.12f, 66.65f), scale: 0.94f, yawDeg: 90f);
            // Traditional Oshogatsu Shimenawa wreath centered above Emiya Gate lintel
            AddShimenawaWreath(opaque, new Vector3(-67.14f, 7.36f, 64.50f), Vector3.right, radius: 0.32f);

            // Glowing red-and-white Japanese New Year chochin lanterns across Ryuudou Gate & North Park Pavilion (+ pavilion icicles)
            AddChochinSpan(opaque, bulbs, halos, new Vector3(-73.45f, 10.12f, 21.35f), new Vector3(-73.45f, 10.12f, 26.95f), sag: 0.42f, count: 7);
            AddChochinSpan(opaque, bulbs, halos, new Vector3(1.25f, 4.30f, 67.85f), new Vector3(6.75f, 4.30f, 67.85f), sag: 0.26f, count: 6);
            AddChochinSpan(opaque, bulbs, halos, new Vector3(1.25f, 4.30f, 72.95f), new Vector3(6.75f, 4.30f, 72.95f), sag: 0.26f, count: 6);
            AddIcicleRow(opaque, new Vector3(1.15f, 4.42f, 67.75f), new Vector3(6.85f, 4.42f, 67.75f), count: 18, minLen: 0.12f, maxLen: 0.28f);
            AddIcicleRow(opaque, new Vector3(1.15f, 4.42f, 73.05f), new Vector3(6.85f, 4.42f, 73.05f), count: 18, minLen: 0.12f, maxLen: 0.28f);
            // Subtle warm golden light at Ryuudou Gate
            AddFestiveLight(new Vector3(-73.3f, 8.9f, 24.15f), new Color(1.00f, 0.64f, 0.32f), range: 11f, intensity: 3.4f);

            // 8. CHARMING SNOWMEN (placed strictly on verified blocked planters & corners)
            AddSnowman(opaque, new Vector3(-9.50f, 2.78f, 54.35f), scale: 1.05f, yawDeg: 215f);   // North Park NE flowerbed
            AddSnowman(opaque, new Vector3(-17.35f, 2.78f, 46.75f), scale: 0.96f, yawDeg: 35f);   // North Park SW flowerbed
            AddSnowman(opaque, new Vector3(28.75f, 2.56f, -1.68f), scale: 0.94f, yawDeg: -125f);  // South Playground corner
            AddSnowman(opaque, new Vector3(-4.15f, 1.28f, 4.20f), scale: 0.84f, yawDeg: 135f);    // West Promenade (Lobby Stage buddy beside mini tree!)
            AddSnowman(opaque, new Vector3(13.45f, 1.28f, -3.50f), scale: 0.92f, yawDeg: -85f);   // East Promenade south corner
            AddSnowman(opaque, new Vector3(68.25f, 3.84f, 2.05f), scale: 0.90f, yawDeg: -110f);   // Church Courtyard north parapet corner

            // Build & bind the 3 batched Renderers (1 opaque palette mesh + 1 glowing bulbs/stars mesh + 1 additive halos mesh).
            var buildingShader = Shader.Find("Fbt/Map/FuyukiBuilding");
            var glowRefMat = Resources.Load<Material>("Vfx/FuyukiFestiveGlowRef");
            var glowShader = (glowRefMat != null && glowRefMat.shader != null)
                ? glowRefMat.shader
                : Shader.Find("Fbt/Map/FuyukiFestiveGlow");

            if (buildingShader != null && opaque.Verts.Count > 0)
            {
                opaqueMat = new Material(buildingShader) { name = "FuyukiFestiveOpaqueMat", hideFlags = HideFlags.HideAndDontSave };
                opaqueMat.EnableKeyword("_VERTEX_PALETTE");
                // Keep all hand-authored festive colors (spruce pine, ruby bows, gold tinsel, snowmen, bamboo) 100% crisp & vivid!
                opaqueMat.SetFloat(IdWinterSnowScale, 0.0f);
                opaqueMesh = opaque.ToMesh("FuyukiFestiveOpaqueMesh");
                AttachBatchChild("FestiveOpaqueBatch", opaqueMesh, opaqueMat, ShadowCastingMode.On, receiveShadows: true);
            }

            if (glowShader != null && bulbs.Verts.Count > 0)
            {
                bulbMat = new Material(glowShader) { name = "FuyukiFestiveBulbMat", hideFlags = HideFlags.HideAndDontSave };
                bulbMat.SetFloat(IdDayIntensity, 1.18f);
                bulbMat.SetFloat(IdNightIntensity, 1.92f);
                bulbMat.SetFloat(IdTwinkleAmp, 0.22f);
                bulbMat.SetFloat(IdIsHalo, 0f);
                bulbMat.SetFloat(IdSrcBlend, (float)BlendMode.One);
                bulbMat.SetFloat(IdDstBlend, (float)BlendMode.Zero);
                bulbMat.SetFloat(IdZWrite, 1f);
                bulbMat.renderQueue = (int)RenderQueue.Geometry + 20;
                bulbMesh = bulbs.ToMesh("FuyukiFestiveBulbMesh");
                AttachBatchChild("FestiveBulbBatch", bulbMesh, bulbMat, ShadowCastingMode.Off, receiveShadows: false);
            }

            if (glowShader != null && halos.Verts.Count > 0)
            {
                haloMat = new Material(glowShader) { name = "FuyukiFestiveHaloMat", hideFlags = HideFlags.HideAndDontSave };
                haloMat.SetFloat(IdDayIntensity, 0.40f);
                haloMat.SetFloat(IdNightIntensity, 1.05f);
                haloMat.SetFloat(IdTwinkleAmp, 0.24f);
                haloMat.SetFloat(IdIsHalo, 1f);
                haloMat.SetFloat(IdSrcBlend, (float)BlendMode.One);
                haloMat.SetFloat(IdDstBlend, (float)BlendMode.One);
                haloMat.SetFloat(IdZWrite, 0f);
                haloMat.renderQueue = (int)RenderQueue.Transparent + 4;
                haloMesh = halos.ToMesh("FuyukiFestiveHaloMesh");
                AttachBatchChild("FestiveHaloBatch", haloMesh, haloMat, ShadowCastingMode.Off, receiveShadows: false);
            }
        }

        static void AttachBatchChild(string name, Mesh mesh, Material mat, ShadowCastingMode shadows, bool receiveShadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(rootGo.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows;
            mr.receiveShadows = receiveShadows;
        }

        static void AddFestiveLight(Vector3 worldPos, Color col, float range, float intensity)
        {
            var go = new GameObject("FestiveWarmLight") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(rootGo.transform, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            treeLights.Add(new TreeLightSlot
            {
                Light = l,
                SimPos = WorldScale.ToSim(worldPos),
                BaseIntensity = intensity,
            });
        }

        static float NextPhase()
        {
            lightRngPhase = Mathf.Repeat(lightRngPhase + 0.381966f, 1f);
            return lightRngPhase;
        }

        static void AddChristmasTree(
            OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos,
            Vector3 basePos, float height, float baseRadius, float giftRingRadius, float giftBaseY,
            bool addLight, float lightRange, float lightIntensity)
        {
            bool closeDetail = height < 3.0f;

            // 1. Sturdy trunk + snowy decorative tree skirt
            float trunkH = height * 0.22f;
            opaque.AddCylinder(basePos - Vector3.up * 0.08f, basePos + Vector3.up * trunkH, baseRadius * 0.15f, baseRadius * 0.11f, 8, TrunkBrown, TrunkBrown, 0.10f, capTop: false);
            opaque.AddCylinder(basePos - Vector3.up * 0.02f, basePos + Vector3.up * 0.06f, baseRadius * 0.56f, baseRadius * 0.30f, 12, RedFestive * 0.85f, GoldFestive, 0.22f, capTop: true);

            // 2. Eight lush staggered star-scalloped snowy spruce tiers (14 lobes) for rich silhouette up close & from afar
            int tiers = height > 3.5f ? 8 : 7;
            const int petals = 14;
            float foliageStartY = basePos.y + height * 0.10f;
            float foliageH = height * 0.87f;

            for (int t = 0; t < tiers; t++)
            {
                float frac0 = t / (float)tiers;
                float frac1 = (t + 1.42f) / tiers;
                float tierBotY = foliageStartY + foliageH * frac0 * 0.88f;
                float tierTopY = foliageStartY + foliageH * Mathf.Min(1.0f, frac1);
                float rBot = baseRadius * Mathf.Pow(1f - frac0 * 0.85f, 0.90f);
                float rTop = t == tiers - 1 ? 0.03f : rBot * 0.22f;
                float yawOff = t * 0.41f;

                int ringBot = opaque.Verts.Count;
                for (int i = 0; i <= petals * 2; i++)
                {
                    float a = yawOff + (i / (float)(petals * 2)) * Mathf.PI * 2f;
                    bool outer = (i & 1) == 0;
                    float rad = outer ? rBot : rBot * 0.74f;
                    float droop = outer ? -0.09f * (1f - frac0 * 0.45f) : 0.045f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 nrm = (dir * 0.74f + Vector3.up * 0.67f).normalized;
                    // Deep pine interior, frosted snow-dusted outer branch tips!
                    Color tipCol = outer ? Color.Lerp(PineRich, PineSnowTip, 0.28f + frac0 * 0.26f) : PineDeep;
                    opaque.AddVertex(new Vector3(basePos.x + dir.x * rad, tierBotY + droop, basePos.z + dir.z * rad), nrm, tipCol, 0.12f);
                }
                int ringTop = opaque.Verts.Count;
                for (int i = 0; i <= petals * 2; i++)
                {
                    float a = yawOff + (i / (float)(petals * 2)) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 nrm = (dir * 0.50f + Vector3.up * 0.86f).normalized;
                    Color topCol = Color.Lerp(PineRich, PineSnowTip, 0.58f + frac0 * 0.26f);
                    opaque.AddVertex(new Vector3(basePos.x + dir.x * rTop, tierTopY, basePos.z + dir.z * rTop), nrm, topCol, 0.16f);
                }
                for (int i = 0; i < petals * 2; i++)
                {
                    opaque.AddTri(ringBot + i, ringTop + i, ringBot + i + 1);
                    opaque.AddTri(ringBot + i + 1, ringTop + i, ringTop + i + 1);
                }

                // Glossy festive baubles hanging along the outer bough edge
                int baubleCount = Mathf.Max(4, 11 - t);
                float baubleR = Mathf.Lerp(0.105f, 0.068f, frac0) * (baseRadius / 1.85f);
                for (int b = 0; b < baubleCount; b++)
                {
                    float a = yawOff + (b + 0.5f) * (Mathf.PI * 2f / baubleCount);
                    float bRad = rBot * 0.89f;
                    Vector3 bPos = new Vector3(basePos.x + Mathf.Cos(a) * bRad, tierBotY + 0.03f, basePos.z + Mathf.Sin(a) * bRad);
                    Color bCol = BaubleColors[(t * 3 + b) % BaubleColors.Length];
                    opaque.AddSphere(bPos, Vector3.one * Mathf.Max(0.048f, baubleR), 7, 4, bCol * 0.72f, bCol, 0.88f);
                }
            }

            // 3. Shimmering golden tinsel ribbon spiraling gracefully around the pine boughs
            int tinselSegs = height > 3.5f ? 72 : 44;
            float tinselTurns = 4.4f;
            float tinselR = Mathf.Clamp(height * 0.0085f, 0.022f, 0.042f);
            Vector3 prevT = Vector3.zero;
            for (int i = 0; i <= tinselSegs; i++)
            {
                float u = i / (float)tinselSegs;
                float ang = u * tinselTurns * Mathf.PI * 2f;
                float swoop = Mathf.Sin(u * tinselTurns * 6f * Mathf.PI) * 0.06f * (1f - u * 0.5f);
                float y = foliageStartY + 0.14f + u * (foliageH - 0.24f) + swoop;
                float coneR = baseRadius * Mathf.Pow(1f - u * 0.89f, 0.92f) * 0.93f;
                Vector3 curT = new Vector3(basePos.x + Mathf.Cos(ang) * coneR, y, basePos.z + Mathf.Sin(ang) * coneR);
                if (i > 0)
                    opaque.AddCylinder(prevT, curT, tinselR, tinselR, 4, TinselGold * 0.85f, TinselGold, 0.78f, capTop: false, nightEm: new Color(0.28f, 0.20f, 0.06f), dayEmShare: 0.25f);
                prevT = curT;
            }

            // 4. Spiral twinkling Christmas fairy lights wrapping 5 turns up the tree
            int spiralLights = Mathf.RoundToInt(Mathf.Lerp(36f, 74f, Mathf.InverseLerp(2.0f, 5.4f, height)));
            float turns = 5.0f;
            float bulbR = Mathf.Clamp(height * 0.0135f, 0.034f, 0.062f);
            float haloR = bulbR * 3.8f;
            for (int i = 0; i < spiralLights; i++)
            {
                float u = i / (float)(spiralLights - 1);
                float ang = u * turns * Mathf.PI * 2f + 0.6f;
                float y = foliageStartY + 0.10f + u * (foliageH - 0.18f);
                float coneR = baseRadius * Mathf.Pow(1f - u * 0.89f, 0.93f) * 0.95f;
                Vector3 lp = new Vector3(basePos.x + Mathf.Cos(ang) * coneR, y, basePos.z + Mathf.Sin(ang) * coneR);
                Color lc = TreeLightPalette[i % TreeLightPalette.Length];
                float ph = NextPhase();
                bulbs.AddBulb(lp, bulbR, lc, ph, smoothClose: closeDetail);
                if ((i & 1) == 0)
                    halos.AddHalo(lp, haloR, lc, ph);
            }

            // 5. Crisp radiant 3D Golden Star topper (refined halo — sparkly crystal, never a hazy cloud)
            Vector3 starPos = new Vector3(basePos.x, foliageStartY + foliageH + height * 0.042f, basePos.z);
            float starOuter = Mathf.Clamp(height * 0.082f, 0.20f, 0.40f);
            float starPhase = NextPhase();
            bulbs.AddStar3D(starPos, starOuter, starOuter * 0.40f, starOuter * 0.22f, 0f, GlowStarGold, starPhase);
            bulbs.AddStar3D(starPos, starOuter, starOuter * 0.40f, starOuter * 0.22f, 90f, GlowStarGold, starPhase);
            halos.AddHalo(starPos, starOuter * 2.15f, GlowStarGold, starPhase);

            // 6. Festive wrapped gift boxes clustered around the snowy base
            int gifts = height > 3.5f ? 7 : 4;
            for (int g = 0; g < gifts; g++)
            {
                float a = g * (Mathf.PI * 2f / gifts) + 0.35f;
                float dist = giftRingRadius * (0.86f + 0.15f * ((g * 7) % 3) * 0.5f);
                float gw = Mathf.Lerp(0.30f, 0.48f, ((g * 5) % 4) / 3f) * Mathf.Clamp(height / 4.2f, 0.64f, 1.12f);
                float gh = gw * Mathf.Lerp(0.70f, 1.10f, ((g * 3 + 1) % 4) / 3f);
                float gd = gw * Mathf.Lerp(0.82f, 1.06f, ((g * 2) % 3) / 2f);
                Vector3 gc = new Vector3(basePos.x + Mathf.Cos(a) * dist, giftBaseY + gh * 0.5f, basePos.z + Mathf.Sin(a) * dist);
                float yaw = a * Mathf.Rad2Deg + 18f * g;
                Color boxCol = GiftBoxColors[g % GiftBoxColors.Length];
                Color ribCol = GiftRibbonColors[g % GiftRibbonColors.Length];
                opaque.AddBox(gc, new Vector3(gw, gh, gd), yaw, boxCol, 0.42f);
                opaque.AddBox(gc, new Vector3(gw + 0.022f, gh + 0.022f, gd * 0.17f), yaw, ribCol, 0.65f);
                opaque.AddBox(gc, new Vector3(gw * 0.17f, gh + 0.022f, gd + 0.022f), yaw, ribCol, 0.65f);
                opaque.AddSphere(gc + Vector3.up * (gh * 0.52f), new Vector3(gw * 0.24f, gh * 0.12f, gd * 0.24f), 6, 3, ribCol, ribCol, 0.58f);
            }

            if (addLight)
            {
                AddFestiveLight(
                    new Vector3(basePos.x, foliageStartY + foliageH * 0.52f, basePos.z),
                    new Color(1.00f, 0.78f, 0.44f),
                    lightRange,
                    lightIntensity);
            }
        }

        static void BuildRiversidePromenadeGarlands(OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos)
        {
            // Clean segmented riverside bank spans (split cleanly at the footbridge entrance z=[0.99..4.11] so zero diagonal overlap!)
            Vector3[] westLowerSouth =
            {
                new Vector3(-0.15f, 3.60f, -14.04f),
                new Vector3(-0.15f, 3.60f, -9.60f),
                new Vector3(-0.15f, 3.60f, -1.34f),
                new Vector3(-0.04f, 3.56f, 0.99f),
            };
            Vector3[] westLowerNorth =
            {
                new Vector3(-0.04f, 3.56f, 4.11f),
                new Vector3(-0.15f, 3.60f, 6.38f),
                new Vector3(-0.15f, 3.60f, 14.36f),
            };
            Vector3[] eastLowerSouth =
            {
                new Vector3(12.97f, 3.60f, -14.04f),
                new Vector3(12.97f, 3.60f, -9.60f),
                new Vector3(12.97f, 3.60f, -1.34f),
                new Vector3(13.08f, 3.56f, 0.99f),
            };
            Vector3[] eastLowerNorth =
            {
                new Vector3(13.08f, 3.56f, 4.11f),
                new Vector3(12.97f, 3.60f, 6.38f),
                new Vector3(12.97f, 3.60f, 14.36f),
            };
            Vector3[] westUpper =
            {
                new Vector3(-4.63f, 4.86f, -11.82f),
                new Vector3(-4.63f, 4.86f, -0.48f),
                new Vector3(-4.63f, 4.86f, 5.52f),
                new Vector3(-4.63f, 4.86f, 14.38f),
            };
            Vector3[] eastUpper =
            {
                new Vector3(17.45f, 4.86f, -11.82f),
                new Vector3(17.45f, 4.86f, -0.48f),
                new Vector3(17.45f, 4.86f, 5.52f),
                new Vector3(17.45f, 4.86f, 14.38f),
            };

            ConnectGarlandChain(opaque, bulbs, halos, westLowerSouth, sagPerMeter: 0.080f, withEvergreen: true, closeDetail: true);
            ConnectGarlandChain(opaque, bulbs, halos, westLowerNorth, sagPerMeter: 0.080f, withEvergreen: true, closeDetail: true);
            ConnectGarlandChain(opaque, bulbs, halos, eastLowerSouth, sagPerMeter: 0.080f, withEvergreen: true, closeDetail: false);
            ConnectGarlandChain(opaque, bulbs, halos, eastLowerNorth, sagPerMeter: 0.080f, withEvergreen: true, closeDetail: false);
            ConnectGarlandChain(opaque, bulbs, halos, westUpper, sagPerMeter: 0.070f, withEvergreen: false, closeDetail: true);
            ConnectGarlandChain(opaque, bulbs, halos, eastUpper, sagPerMeter: 0.070f, withEvergreen: false, closeDetail: false);

            // Draped tufted pine garlands across BOTH sides of the South Footbridge + sparkling underside icicles
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(-0.04f, 3.56f, 0.99f), new Vector3(13.08f, 3.56f, 0.99f), sag: 0.68f, bulbsCount: 24, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.back, closeDetail: true);
            AddFestiveSwag(opaque, bulbs, halos, new Vector3(-0.04f, 3.56f, 4.11f), new Vector3(13.08f, 3.56f, 4.11f), sag: 0.68f, bulbsCount: 24, withEvergreen: true, withCenterWreath: true, wreathFacing: Vector3.forward, closeDetail: true);
            AddIcicleRow(opaque, new Vector3(0.05f, 1.32f, 0.96f), new Vector3(12.95f, 1.32f, 0.96f), count: 32, minLen: 0.14f, maxLen: 0.36f);
            AddIcicleRow(opaque, new Vector3(0.05f, 1.32f, 4.00f), new Vector3(12.95f, 1.32f, 4.00f), count: 32, minLen: 0.14f, maxLen: 0.36f);
        }

        static void ConnectGarlandChain(OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos, Vector3[] posts, float sagPerMeter, bool withEvergreen, bool closeDetail)
        {
            for (int i = 0; i < posts.Length - 1; i++)
            {
                float dist = Vector3.Distance(posts[i], posts[i + 1]);
                int bulbCount = Mathf.Clamp(Mathf.RoundToInt(dist * 2.1f), 5, 18);
                float sag = Mathf.Clamp(dist * sagPerMeter, 0.18f, 0.64f);
                AddFestiveSwag(opaque, bulbs, halos, posts[i], posts[i + 1], sag, bulbCount, withEvergreen, withCenterWreath: false, wreathFacing: Vector3.forward, closeDetail: closeDetail);
            }
        }

        static void BuildArchBridgeIllumination(OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos)
        {
            // Exact measured crimson arch rib geometry from o_jp_arch_bridge mesh vertices:
            // Rib span X=[-0.38..19.33] (center 9.475, half-span 9.855), rib center Z=16.92 & 25.36, peak Y=8.97 -> 6.02.
            const float xCenter = 9.475f;
            const float archHalfSpan = 10.45f;
            const float deckHalfSpan = 12.40f;
            float[] archZs = { 16.92f, 25.36f };

            for (int side = 0; side < 2; side++)
            {
                float z = archZs[side];
                float outDir = side == 0 ? -1f : 1f;

                // 1. Champagne-gold Winter Illumination hugging the exact crimson steel arch rib curve tip-to-tip
                const int archBulbs = 32;
                for (int i = 0; i <= archBulbs; i++)
                {
                    float t = (i / (float)archBulbs) * 2f - 1f;
                    float x = xCenter + t * archHalfSpan;
                    float y = 8.96f - 3.32f * t * t;
                    Vector3 p = new Vector3(x, y + 0.04f, z);
                    Color col = (i % 5 == 0) ? GlowWarmGold : GlowChampagne;
                    float ph = NextPhase();
                    bulbs.AddBulb(p, 0.064f, col, ph);
                    if ((i & 1) == 0)
                        halos.AddHalo(p, 0.30f, col, ph);
                }

                // 2. Lower crimson bridge girder chord lights + delicate hanging Icicle Curtain Illumination over the frozen river!
                const int deckBulbs = 30;
                for (int i = 0; i <= deckBulbs; i++)
                {
                    float t = (i / (float)deckBulbs) * 2f - 1f;
                    float x = xCenter + t * deckHalfSpan;
                    float gz = z + outDir * 0.24f;
                    Vector3 p = new Vector3(x, 4.92f, gz);
                    Color col = (i % 4 == 0) ? GlowRuby : GlowWarmGold;
                    float ph = NextPhase();
                    bulbs.AddBulb(p, 0.052f, col, ph);
                    if ((i % 3) == 0)
                        halos.AddHalo(p, 0.24f, col, ph);

                    // Hanging vertical Winter Illumination icicle-light drops beneath the main river span
                    if (Mathf.Abs(t) < 0.78f && (i & 1) == 0)
                    {
                        int dropCount = 2 + (i % 3); // alternating 2, 3, 4 mini-bulbs down
                        for (int d = 1; d <= dropCount; d++)
                        {
                            Vector3 dp = new Vector3(x, 4.46f - d * 0.26f, gz);
                            Color dc = (d == dropCount) ? GlowIceWhite : GlowChampagne;
                            float dph = NextPhase();
                            bulbs.AddBulb(dp, 0.036f, dc, dph);
                            if (d == dropCount)
                                halos.AddHalo(dp, 0.17f, dc, dph);
                        }
                    }
                }

                // 3. Refined Christmas Wreaths with scarlet bows mounted neatly on the 4 bridge entry pier faces (clear of lamp heads)
                Vector3 face = side == 0 ? Vector3.back : Vector3.forward;
                AddWreath(opaque, bulbs, halos, new Vector3(-2.75f, 4.18f, z + outDir * 0.24f), face, radius: 0.26f);
                AddWreath(opaque, bulbs, halos, new Vector3(21.70f, 4.18f, z + outDir * 0.24f), face, radius: 0.26f);
            }
        }

        static void BuildStreetlampDecorations(MapWorld map, OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos)
        {
            if (map.ArenaBase == null) return;
            var poles = new List<(Vector3 basePos, Vector3 topPos)>(32);
            foreach (var r in map.ArenaBase.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || !r.gameObject.name.StartsWith("o_light_pole_", StringComparison.Ordinal))
                    continue;
                var b = r.bounds;
                poles.Add((new Vector3(b.center.x, b.min.y, b.center.z), new Vector3(b.center.x, b.max.y, b.center.z)));
            }

            // 1. Mount a refined, Japanese-boulevard-scale lush evergreen wreath on the pole shaft (well below the lamp head!)
            for (int i = 0; i < poles.Count; i++)
            {
                var (bp, tp) = poles[i];
                float h = tp.y - bp.y;
                Vector3 wreathPos = new Vector3(bp.x, bp.y + Mathf.Clamp(h * 0.62f, 2.0f, 2.55f), bp.z);
                AddWreath(opaque, bulbs, halos, wreathPos, Vector3.forward, radius: 0.22f);
            }

            // 2. Pair opposing boulevard streetlamps across roads (5.5..10.5 m apart), skipping the crimson arch bridge span
            var paired = new HashSet<int>();
            for (int i = 0; i < poles.Count; i++)
            {
                if (paired.Contains(i)) continue;
                var pi = poles[i].topPos;
                if (pi.x > -6f && pi.x < 25f && pi.z > 13.5f && pi.z < 28.5f) continue;

                int best = -1;
                float bestDist = 10.6f;
                for (int j = i + 1; j < poles.Count; j++)
                {
                    if (paired.Contains(j)) continue;
                    var pj = poles[j].topPos;
                    if (pj.x > -6f && pj.x < 25f && pj.z > 13.5f && pj.z < 28.5f) continue;
                    if (Mathf.Abs(pi.y - pj.y) > 0.6f) continue;
                    float d = Vector3.Distance(pi, pj);
                    if (d >= 5.5f && d < bestDist)
                    {
                        bestDist = d;
                        best = j;
                    }
                }
                if (best >= 0)
                {
                    paired.Add(i);
                    paired.Add(best);
                    Vector3 a = poles[i].topPos - Vector3.up * 0.45f;
                    Vector3 b = poles[best].topPos - Vector3.up * 0.45f;
                    AddFestiveSwag(opaque, bulbs, halos, a, b, sag: 0.52f, bulbsCount: 13, withEvergreen: false, withCenterWreath: false, wreathFacing: Vector3.forward, closeDetail: false);
                }
            }
        }

        static void BuildIlluminatedTrees(MapWorld map, GlowMeshBuilder bulbs, GlowMeshBuilder halos)
        {
            // Japanese "Keyakizaka / Roppongi Winter Illumination": wrap prominent snowy trees along the
            // riverside, North Park, South Plaza, and Church approach in twinkling champagne-gold micro-lights!
            if (map.Trees == null) return;
            var chosen = new List<Bounds>(20);
            foreach (var r in map.Trees.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                var b = r.bounds;
                // Pick well-proportioned trees in the central playable districts (promenade, north park, south plaza, church)
                bool inDistrict =
                    (b.center.x > -34f && b.center.x < 34f && b.center.z > -14f && b.center.z < 72f) ||
                    (b.center.x > 64f && b.center.x < 82f && b.center.z > -10f && b.center.z < 6f);
                if (!inDistrict) continue;
                if (b.size.y < 2.2f || b.size.y > 7.5f || b.size.x < 1.3f || b.size.x > 5.5f) continue;

                // Keep comfortable spacing (>= 6.5m) so illumination reads as curated boulevard accents, never clutter
                bool tooClose = false;
                for (int k = 0; k < chosen.Count; k++)
                {
                    float dx = chosen[k].center.x - b.center.x;
                    float dz = chosen[k].center.z - b.center.z;
                    if (dx * dx + dz * dz < 42.25f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                chosen.Add(b);
                if (chosen.Count >= 18) break;
            }

            for (int t = 0; t < chosen.Count; t++)
            {
                var b = chosen[t];
                float rx = Mathf.Clamp(b.extents.x * 0.78f, 0.55f, 1.85f);
                float rz = Mathf.Clamp(b.extents.z * 0.78f, 0.55f, 1.85f);
                float yBot = b.min.y + b.size.y * 0.28f;
                float yTop = b.max.y - b.size.y * 0.14f;
                bool iceAccent = (t % 3 == 0);
                int count = 16;
                for (int i = 0; i < count; i++)
                {
                    float u = (i + 0.5f) / count;
                    float ang = u * 3.6f * Mathf.PI * 2f + t * 1.1f;
                    float dome = Mathf.Sin(u * Mathf.PI);
                    float y = Mathf.Lerp(yBot, yTop, u);
                    Vector3 p = new Vector3(
                        b.center.x + Mathf.Cos(ang) * rx * (0.45f + 0.55f * dome),
                        y,
                        b.center.z + Mathf.Sin(ang) * rz * (0.45f + 0.55f * dome));
                    Color col = (iceAccent && (i % 4 == 0)) ? GlowIceWhite : ((i % 3 == 0) ? GlowWarmGold : GlowChampagne);
                    float ph = NextPhase();
                    bulbs.AddBulb(p, 0.044f, col, ph);
                    if ((i % 3) == 0)
                        halos.AddHalo(p, 0.22f, col, ph);
                }
            }
        }

        static void AddFestiveSwag(
            OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos,
            Vector3 a, Vector3 b, float sag, int bulbsCount, bool withEvergreen, bool withCenterWreath, Vector3 wreathFacing, bool closeDetail)
        {
            int segs = Mathf.Max(12, bulbsCount * 2);
            Vector3 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 cur = SampleCatenary(a, b, sag, t);
                if (withEvergreen)
                {
                    // Sleek fluted evergreen fir garland (continuous scalloped 6-point star cross-section — never sausage beads!)
                    float r0 = (i & 1) == 0 ? 0.048f : 0.036f;
                    float r1 = (i & 1) == 0 ? 0.036f : 0.048f;
                    Color c0 = (i % 3 == 0) ? Color.Lerp(PineRich, PineSnowTip, 0.36f) : PineRich;
                    Color c1 = (i & 1) == 0 ? PineDeep : PineRich;
                    opaque.AddCylinder(prev, cur, r0, r1, 6, c0, c1, 0.14f, capTop: false);
                    // Crisp scarlet & gold ribbon bow bands spaced tastefully along the garland
                    if (i % 6 == 3 && i < segs - 2)
                    {
                        Vector3 mid = (prev + cur) * 0.5f;
                        Color rib = (i % 12 == 3) ? RedFestive : GoldFestive;
                        opaque.AddCylinder(prev, cur, 0.054f, 0.054f, 6, rib, rib * 0.85f, 0.48f, capTop: false);
                        opaque.AddSphere(mid - Vector3.up * 0.045f, new Vector3(0.048f, 0.032f, 0.048f), 5, 3, rib * 0.8f, rib, 0.45f);
                    }
                }
                else
                {
                    opaque.AddCylinder(prev, cur, 0.014f, 0.014f, 4, CableDark, CableDark, 0.25f, capTop: false);
                }
                prev = cur;
            }

            for (int i = 1; i < bulbsCount; i++)
            {
                float t = i / (float)bulbsCount;
                Vector3 p = SampleCatenary(a, b, sag, t) - Vector3.up * (withEvergreen ? 0.068f : 0.042f);
                Color col = (i % 4 == 0) ? GlowRuby : ((i % 2 == 0) ? GlowWarmGold : GlowChampagne);
                float ph = NextPhase();
                bulbs.AddBulb(p, closeDetail ? 0.042f : 0.048f, col, ph, smoothClose: closeDetail);
                if ((i & 1) == 0)
                    halos.AddHalo(p, closeDetail ? 0.21f : 0.24f, col, ph);
            }

            if (withCenterWreath)
            {
                Vector3 mid = SampleCatenary(a, b, sag, 0.5f) - Vector3.up * 0.06f;
                AddWreath(opaque, bulbs, halos, mid, wreathFacing, radius: closeDetail ? 0.30f : 0.28f);
            }
        }

        static void AddWreath(OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos, Vector3 center, Vector3 facing, float radius)
        {
            opaque.AddTorus(center, facing, radius, radius * 0.30f, majorSegs: 14, minorSegs: 6, PineRich, PineDeep, 0.14f, frostyTop: true);
            Vector3 fwd = facing.normalized;
            Vector3 up = Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.forward;
            Vector3 right = Vector3.Cross(up, fwd).normalized;
            up = Vector3.Cross(fwd, right).normalized;

            // Crisp twin-loop scarlet Christmas bow + tails at the bottom of the wreath
            Vector3 bowPos = center - up * (radius * 0.92f) + fwd * (radius * 0.14f);
            opaque.AddSphere(bowPos - right * (radius * 0.22f), new Vector3(radius * 0.24f, radius * 0.16f, radius * 0.14f), 6, 4, RedFestive * 0.78f, RedFestive, 0.35f);
            opaque.AddSphere(bowPos + right * (radius * 0.22f), new Vector3(radius * 0.24f, radius * 0.16f, radius * 0.14f), 6, 4, RedFestive * 0.78f, RedFestive, 0.35f);
            opaque.AddSphere(bowPos, Vector3.one * (radius * 0.14f), 6, 4, GoldFestive * 0.85f, GoldFestive, 0.55f);

            // 6 sparkling warm/ruby fairy lights nestled around the wreath
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f + 0.25f;
                Vector3 lp = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius + fwd * (radius * 0.26f);
                Color col = (i & 1) == 0 ? GlowWarmGold : GlowRuby;
                float ph = NextPhase();
                bulbs.AddBulb(lp, radius * 0.12f, col, ph);
                if ((i & 1) == 0)
                    halos.AddHalo(lp, radius * 0.52f, col, ph);
            }
        }

        static void AddIcicleRow(OpaqueMeshBuilder opaque, Vector3 a, Vector3 b, int count, float minLen, float maxLen)
        {
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                Vector3 top = Vector3.Lerp(a, b, u);
                // Organic rhythmic icicle lengths (tall-short-medium clusters)
                float wave = 0.5f + 0.5f * Mathf.Sin(i * 2.15f + top.x * 0.7f);
                float len = Mathf.Lerp(minLen, maxLen, wave * wave);
                float rTop = Mathf.Clamp(len * 0.16f, 0.020f, 0.046f);
                opaque.AddCylinder(top - Vector3.up * len, top, 0.004f, rTop, 5, IcicleTip, IcicleBase, 0.72f, capTop: false);
            }
        }

        static void AddShimenawaSpan(OpaqueMeshBuilder opaque, Vector3 a, Vector3 b, Vector3 facing, float sag)
        {
            // Traditional Japanese New Year braided rice-straw rope (Shimenawa) thickest in the middle,
            // adorned with crisp white zig-zag paper shide streamers and a central daidai citrus + pine fan.
            const int segs = 14;
            Vector3 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                float t0 = (i - 1) / (float)segs;
                float t1 = i / (float)segs;
                Vector3 cur = SampleCatenary(a, b, sag, t1);
                float r0 = Mathf.Lerp(0.055f, 0.135f, Mathf.Sin(t0 * Mathf.PI));
                float r1 = Mathf.Lerp(0.055f, 0.135f, Mathf.Sin(t1 * Mathf.PI));
                opaque.AddCylinder(prev, cur, r0, r1, 7, StrawWrap * 0.88f, StrawWrap, 0.14f, capTop: false);
                prev = cur;
            }

            Vector3 fwd = facing.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            // Four crisp white zig-zag shide paper streamers hanging below the rope
            float[] shideTs = { 0.22f, 0.40f, 0.60f, 0.78f };
            for (int s = 0; s < shideTs.Length; s++)
            {
                Vector3 anchor = SampleCatenary(a, b, sag, shideTs[s]) - Vector3.up * 0.10f + fwd * 0.06f;
                for (int k = 0; k < 3; k++)
                {
                    float sideOff = (k & 1) == 0 ? 0.035f : -0.035f;
                    Vector3 piece = anchor - Vector3.up * (0.09f + k * 0.13f) + right * sideOff;
                    opaque.AddBox(piece, new Vector3(0.025f, 0.13f, 0.10f), (k & 1) == 0 ? 14f : -14f, ShideWhite, 0.15f);
                }
            }

            // Center pine sprig + golden daidai tangerine emblem
            Vector3 mid = SampleCatenary(a, b, sag, 0.5f) + fwd * 0.12f;
            opaque.AddSphere(mid, new Vector3(0.14f, 0.14f, 0.24f), 6, 4, PineDeep, PineRich, 0.14f);
            opaque.AddSphere(mid + fwd * 0.06f, Vector3.one * 0.11f, 7, 5, DaidaiOrange * 0.85f, DaidaiOrange, 0.55f);
        }

        static void AddShimenawaWreath(OpaqueMeshBuilder opaque, Vector3 center, Vector3 facing, float radius)
        {
            Vector3 fwd = facing.normalized;
            opaque.AddTorus(center, fwd, radius, radius * 0.26f, majorSegs: 12, minorSegs: 5, StrawWrap, StrawWrap * 0.82f, 0.14f);
            opaque.AddSphere(center - Vector3.up * (radius * 0.55f) + fwd * (radius * 0.18f), new Vector3(radius * 0.34f, radius * 0.28f, radius * 0.28f), 6, 4, PineDeep, PineRich, 0.14f);
            opaque.AddSphere(center - Vector3.up * (radius * 0.55f) + fwd * (radius * 0.32f), Vector3.one * (radius * 0.24f), 7, 4, DaidaiOrange * 0.85f, DaidaiOrange, 0.55f);
            // Twin white shide tails
            opaque.AddBox(center - Vector3.up * (radius * 1.15f) + fwd * (radius * 0.12f) + Vector3.forward * (radius * 0.22f), new Vector3(0.02f, radius * 0.52f, radius * 0.20f), 10f, ShideWhite, 0.15f);
            opaque.AddBox(center - Vector3.up * (radius * 1.15f) + fwd * (radius * 0.12f) - Vector3.forward * (radius * 0.22f), new Vector3(0.02f, radius * 0.52f, radius * 0.20f), -10f, ShideWhite, 0.15f);
        }

        static void AddKadomatsu(OpaqueMeshBuilder opaque, Vector3 basePos, float scale, float yawDeg)
        {
            // Traditional Japanese New Year bamboo & pine arrangement (Oshogatsu Kadomatsu)
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            float baseH = 0.48f * scale;
            float baseR = 0.26f * scale;
            opaque.AddCylinder(basePos - Vector3.up * 0.05f, basePos + Vector3.up * baseH, baseR, baseR * 0.96f, 10, StrawWrap * 0.85f, StrawWrap, 0.12f);
            opaque.AddCylinder(basePos + Vector3.up * (baseH * 0.30f), basePos + Vector3.up * (baseH * 0.42f), baseR * 1.03f, baseR * 1.03f, 10, RedFestive, RedFestive, 0.25f, capTop: false);
            opaque.AddCylinder(basePos + Vector3.up * (baseH * 0.64f), basePos + Vector3.up * (baseH * 0.74f), baseR * 1.03f, baseR * 1.03f, 10, GoldFestive, GoldFestive, 0.40f, capTop: false);

            // Pine collar + subtle festive red/white plum blossom dots around the bamboo stalks
            opaque.AddSphere(basePos + Vector3.up * (baseH + 0.14f * scale), new Vector3(0.36f * scale, 0.24f * scale, 0.36f * scale), 8, 5, PineDeep, PineRich, 0.14f);
            opaque.AddSphere(basePos + Vector3.up * (baseH + 0.18f * scale) + rot * (new Vector3(0.24f, 0f, 0.12f) * scale), Vector3.one * (0.065f * scale), 5, 3, RedFestive, RedFestive, 0.3f);
            opaque.AddSphere(basePos + Vector3.up * (baseH + 0.16f * scale) + rot * (new Vector3(-0.22f, 0f, 0.16f) * scale), Vector3.one * (0.060f * scale), 5, 3, CreamRibbon, CreamRibbon, 0.3f);

            // Three staggered green bamboo stalks with pale beveled cut tops
            Vector3[] offsets =
            {
                new Vector3(0f, 0f, -0.05f),
                new Vector3(-0.09f, 0f, 0.06f),
                new Vector3(0.09f, 0f, 0.06f),
            };
            float[] heights = { 1.28f, 1.04f, 0.92f };
            for (int i = 0; i < 3; i++)
            {
                Vector3 bot = basePos + rot * (offsets[i] * scale) + Vector3.up * (baseH * 0.65f);
                Vector3 top = bot + Vector3.up * (heights[i] * scale);
                float r = 0.062f * scale;
                opaque.AddCylinder(bot, top, r, r * 0.96f, 8, BambooGreen * 0.85f, BambooGreen, 0.38f, capTop: false);
                opaque.AddCylinder(top, top + Vector3.up * (0.05f * scale), r * 0.95f, r * 0.72f, 8, BambooCut, BambooCut, 0.25f, capTop: true);
            }
        }

        static void AddChochinSpan(OpaqueMeshBuilder opaque, GlowMeshBuilder bulbs, GlowMeshBuilder halos, Vector3 a, Vector3 b, float sag, int count)
        {
            Vector3 prev = a;
            for (int i = 1; i <= count + 1; i++)
            {
                float t = i / (float)(count + 1);
                Vector3 cur = SampleCatenary(a, b, sag, t);
                opaque.AddCylinder(prev, cur, 0.018f, 0.018f, 4, CableDark, CableDark, 0.20f, capTop: false);
                prev = cur;
            }
            for (int i = 1; i <= count; i++)
            {
                float t = i / (float)(count + 1);
                Vector3 p = SampleCatenary(a, b, sag, t);
                Vector3 bodyCenter = p - Vector3.up * 0.26f;
                bool isRed = (i & 1) == 1;
                Color lCol = isRed ? GlowChochinRed : GlowChochinWhite;
                float ph = NextPhase();
                opaque.AddCylinder(bodyCenter + Vector3.up * 0.17f, bodyCenter + Vector3.up * 0.22f, 0.09f, 0.08f, 8, CoalBlack, CoalBlack, 0.35f);
                opaque.AddCylinder(bodyCenter - Vector3.up * 0.22f, bodyCenter - Vector3.up * 0.17f, 0.08f, 0.09f, 8, CoalBlack, CoalBlack, 0.35f);
                bulbs.AddLanternBody(bodyCenter, radiusXZ: 0.155f, halfH: 0.185f, lCol, ph);
                halos.AddHalo(bodyCenter, 0.48f, lCol, ph);
            }
        }

        static void AddSnowman(OpaqueMeshBuilder opaque, Vector3 basePos, float scale, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;

            float r0 = 0.42f * scale;
            float r1 = 0.31f * scale;
            float r2 = 0.22f * scale;
            Vector3 c0 = basePos + Vector3.up * (r0 * 0.78f);
            Vector3 c1 = c0 + Vector3.up * (r0 * 0.78f + r1 * 0.74f);
            Vector3 c2 = c1 + Vector3.up * (r1 * 0.78f + r2 * 0.76f);

            opaque.AddSphere(c0, new Vector3(r0, r0 * 0.88f, r0), 10, 6, SnowShadow, SnowWhite, 0.14f);
            opaque.AddSphere(c1, new Vector3(r1, r1 * 0.90f, r1), 10, 6, SnowShadow, SnowWhite, 0.14f);
            opaque.AddSphere(c2, new Vector3(r2, r2 * 0.94f, r2), 8, 5, SnowShadow, SnowWhite, 0.15f);

            // Cozy scarlet knit scarf around neck + fluttering tail
            Vector3 neck = c1 + Vector3.up * (r1 * 0.74f);
            opaque.AddTorus(neck, Vector3.up, r2 * 0.88f, 0.062f * scale, 10, 5, RedFestive, RedFestive * 0.75f, 0.12f);
            opaque.AddBox(neck + (fwd * 0.78f + right * 0.42f) * (r2 * 1.05f) - Vector3.up * (0.14f * scale),
                new Vector3(0.09f * scale, 0.28f * scale, 0.04f * scale), yawDeg + 20f, RedFestive, 0.14f);

            // Carrot nose
            Vector3 noseBase = c2 + fwd * (r2 * 0.86f);
            opaque.AddCylinder(noseBase, noseBase + fwd * (0.20f * scale) - Vector3.up * (0.02f * scale),
                0.036f * scale, 0.008f * scale, 6, CarrotOrange, CarrotOrange, 0.25f);

            // Coal eyes & 3 coat buttons
            float eyeR = 0.026f * scale;
            opaque.AddSphere(c2 + fwd * (r2 * 0.84f) + Vector3.up * (r2 * 0.28f) + right * (r2 * 0.34f), Vector3.one * eyeR, 5, 3, CoalBlack, CoalBlack, 0.3f);
            opaque.AddSphere(c2 + fwd * (r2 * 0.84f) + Vector3.up * (r2 * 0.28f) - right * (r2 * 0.34f), Vector3.one * eyeR, 5, 3, CoalBlack, CoalBlack, 0.3f);
            for (int b = -1; b <= 1; b++)
            {
                Vector3 bp = c1 + fwd * (r1 * 0.92f) + Vector3.up * (b * r1 * 0.38f);
                opaque.AddSphere(bp, Vector3.one * (0.028f * scale), 5, 3, CoalBlack, CoalBlack, 0.3f);
            }

            // Twig arms
            opaque.AddCylinder(c1 + right * (r1 * 0.75f), c1 + right * (r1 * 1.95f) + Vector3.up * (0.22f * scale) + fwd * (0.08f * scale),
                0.022f * scale, 0.012f * scale, 5, TrunkBrown, TrunkBrown, 0.12f);
            opaque.AddCylinder(c1 - right * (r1 * 0.75f), c1 - right * (r1 * 1.95f) + Vector3.up * (0.16f * scale) + fwd * (0.10f * scale),
                0.022f * scale, 0.012f * scale, 5, TrunkBrown, TrunkBrown, 0.12f);

            // Classic top hat with crimson festive band
            Vector3 hatBase = c2 + Vector3.up * (r2 * 0.76f);
            opaque.AddCylinder(hatBase, hatBase + Vector3.up * (0.045f * scale), r2 * 1.24f, r2 * 1.22f, 10, CoalBlack, CoalBlack, 0.25f);
            opaque.AddCylinder(hatBase + Vector3.up * (0.04f * scale), hatBase + Vector3.up * (0.12f * scale), r2 * 0.82f, r2 * 0.82f, 10, HatCrimson, HatCrimson, 0.35f, capTop: false);
            opaque.AddCylinder(hatBase + Vector3.up * (0.11f * scale), hatBase + Vector3.up * (0.36f * scale), r2 * 0.81f, r2 * 0.88f, 10, CoalBlack, CoalBlack, 0.28f);
        }

        static Vector3 SampleCatenary(Vector3 a, Vector3 b, float sag, float t)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= sag * 4f * t * (1f - t);
            return p;
        }
    }
}
