using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural 3D sculpted geometry builders for Sticky Fingers' golden zipper teeth,
    /// circular medallion slider pull tab, cream cloth tape trim, and parallax void cavity.
    /// </summary>
    public sealed partial class BrunoZipperVfx
    {
        struct SpineSample
        {
            public Vector3 Pos;
            public Vector3 Normal;
            public Vector3 Tangent;
            public Vector3 Right;
            public float ArcM;
            public float U;
            public float HalfWidth;
            public float GroundM2;
            public float GroundM1;
            public float Ground0;
            public float GroundP1;
            public float GroundP2;
        }

        // Compact sculpted 3D zipper tooth template (mushroom-peg silhouette matching JoJo manga/anime).
        // Local axes: +X = outward toward jaw center (interlocking tip), +Y = surface normal (up), +Z = along seam.
        struct ToothTemplate
        {
            public Vector3[] Pos;
            public Vector3[] Nrm;
            public Color[] Col;
            public int[] Tris;
        }

        static readonly List<int> EmptyTris = new List<int>(0);
        static ToothTemplate toothTemplate;
        static bool toothTemplateBuilt;
        static Mesh sharedSliderMesh;
        static Mesh sharedBottomStopMesh;
        static Mesh sharedTopStopMesh;
        static Mesh sharedSparkQuadMesh;

        internal static Mesh SharedSliderMesh => sharedSliderMesh;
        internal static Mesh SharedBottomStopMesh => sharedBottomStopMesh;
        internal static Mesh SharedTopStopMesh => sharedTopStopMesh;
        internal static Mesh SharedSparkQuadMesh => sharedSparkQuadMesh;

        static void EnsureGeometryTemplates()
        {
            if (!toothTemplateBuilt)
            {
                toothTemplate = BuildToothTemplate();
                toothTemplateBuilt = true;
            }
            if (sharedSliderMesh == null)
                sharedSliderMesh = BuildStickyFingersSliderMesh();
            if (sharedBottomStopMesh == null)
                sharedBottomStopMesh = BuildZipperBottomStopMesh();
            if (sharedTopStopMesh == null)
                sharedTopStopMesh = BuildZipperTopStopMesh();
            if (sharedSparkQuadMesh == null)
                sharedSparkQuadMesh = BuildUnitQuadMesh();
        }

        static void DisposeSharedGeometryAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedSliderMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedBottomStopMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedTopStopMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSparkQuadMesh);
        }

        static Mesh BuildUnitQuadMesh()
        {
            var m = new Mesh { name = "BrunoSparkQuad", hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        internal static void AddTriOutward(List<int> tris, List<Vector3> verts, int a, int b, int c, Vector3 outwardHint)
        {
            Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (Vector3.Dot(cross, outwardHint) >= 0f)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            else
            {
                tris.Add(a); tris.Add(c); tris.Add(b);
            }
        }

        // Builds one sculpted 3D JoJo zipper tooth (beveled shank + wider rounded interlocking peg head).
        // Normalized around unit scale ~1.0 (scaled at stamp time by toothSize ~ 0.075..0.10m).
        static ToothTemplate BuildToothTemplate()
        {
            var verts = new List<Vector3>(64);
            var nrms = new List<Vector3>(64);
            var cols = new List<Color>(64);
            var tris = new List<int>(96);

            // Extruded beveled prism helper with guaranteed outward winding, per-vertex crease AO (r), and outline weight (b).
            void AddBeveledPrism(Vector2[] profileXZ, float yBot, float yTop, float bevelInset, float bevelH, float baseAo, float outlineWeight)
            {
                int n = profileXZ.Length;
                int start = verts.Count;
                Vector2 cen = Vector2.zero;
                for (int i = 0; i < n; i++) cen += profileXZ[i];
                cen /= n;

                float[] ys = { yBot, yBot + bevelH * 0.35f, yTop - bevelH, yTop };
                float[] ins = { bevelInset * 0.30f, 0f, 0f, bevelInset };
                float[] aos = { baseAo * 0.60f, baseAo * 0.86f, baseAo * 0.96f, 1.0f };

                for (int r = 0; r < 4; r++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 p = Vector2.Lerp(profileXZ[i], cen, ins[r]);
                        Vector2 outDir = (profileXZ[i] - cen).normalized;
                        Vector3 vn = r == 3 ? Vector3.Normalize(new Vector3(outDir.x * 0.45f, 1.0f, outDir.y * 0.45f))
                            : r == 0 ? Vector3.Normalize(new Vector3(outDir.x, -0.35f, outDir.y))
                            : new Vector3(outDir.x, 0.18f * r, outDir.y).normalized;
                        verts.Add(new Vector3(p.x, ys[r], p.y));
                        nrms.Add(vn);
                        cols.Add(new Color(aos[r], 0f, outlineWeight, 1f));
                    }
                }
                int topCenter = verts.Count;
                verts.Add(new Vector3(cen.x, yTop + bevelH * 0.22f, cen.y));
                nrms.Add(Vector3.up);
                cols.Add(new Color(1.0f, 0f, outlineWeight, 1f));

                for (int r = 0; r < 3; r++)
                {
                    int r0 = start + r * n;
                    int r1 = start + (r + 1) * n;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Vector2 midOut = ((profileXZ[i] + profileXZ[j]) * 0.5f - cen).normalized;
                        Vector3 hint = new Vector3(midOut.x, r == 2 ? 0.5f : 0.1f, midOut.y).normalized;
                        AddTriOutward(tris, verts, r0 + i, r1 + i, r1 + j, hint);
                        AddTriOutward(tris, verts, r0 + i, r1 + j, r0 + j, hint);
                    }
                }
                int topRing = start + 3 * n;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    AddTriOutward(tris, verts, topRing + i, topCenter, topRing + j, Vector3.up);
                }
            }

            // Shank anchored at X = -0.58 .. +0.16 (overlaps cleanly into head with zero split seam)
            var shankProfile = new[]
            {
                new Vector2(-0.58f, -0.25f),
                new Vector2( 0.16f, -0.22f),
                new Vector2( 0.16f,  0.22f),
                new Vector2(-0.58f,  0.25f),
            };
            AddBeveledPrism(shankProfile, 0.0f, 0.31f, 0.16f, 0.08f, 0.80f, 0.55f);

            // Signature rounded-bulb interlocking JoJo zipper tooth head protruding toward X = +0.58!
            var headProfile = new[]
            {
                new Vector2(0.02f, -0.28f),
                new Vector2(0.34f, -0.35f),
                new Vector2(0.58f, -0.18f),
                new Vector2(0.58f,  0.18f),
                new Vector2(0.34f,  0.35f),
                new Vector2(0.02f,  0.28f),
            };
            AddBeveledPrism(headProfile, 0.0f, 0.39f, 0.20f, 0.11f, 0.96f, 0.72f);

            return new ToothTemplate
            {
                Pos = verts.ToArray(),
                Nrm = nrms.ToArray(),
                Col = cols.ToArray(),
                Tris = tris.ToArray(),
            };
        }

        // Builds the iconic Sticky Fingers 3D golden slider carriage + bridge arch +
        // teardrop stem + circular medallion ring pull tab (matching both reference images!).
        // Local axes: +Z = forward (unzipping direction), +Y = surface normal (up), +X = right.
        static Mesh BuildStickyFingersSliderMesh()
        {
            var verts = new List<Vector3>(512);
            var nrms = new List<Vector3>(512);
            var uvs = new List<Vector2>(512);
            var cols = new List<Color>(512);
            var tris = new List<int>(1024);

            // Heroic Sticky Fingers proportions so the circular medallion pull reads crisply from MOBA camera too!
            const float S = 1.24f;

            void AddBox(Vector3 center, Vector3 size, Quaternion rot, float aoTop, float aoBot, float outW)
            {
                Vector3 h = size * (0.5f * S);
                Vector3 cen = center * S;
                Vector3[] faceN = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                Vector3[,] faceP =
                {
                    { new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x,  h.y, -h.z) },
                    { new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3( h.x, -h.y, -h.z), new Vector3( h.x, -h.y,  h.z) },
                    { new Vector3( h.x, -h.y, -h.z), new Vector3( h.x,  h.y, -h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x, -h.y,  h.z) },
                    { new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x, -h.y, -h.z) },
                    { new Vector3(-h.x, -h.y,  h.z), new Vector3( h.x, -h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3(-h.x,  h.y,  h.z) },
                    { new Vector3( h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3( h.x,  h.y, -h.z) },
                };
                for (int f = 0; f < 6; f++)
                {
                    int b = verts.Count;
                    Vector3 n = rot * faceN[f];
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 pLocal = faceP[f, k];
                        float ao = pLocal.y >= 0f ? aoTop : aoBot;
                        verts.Add(cen + rot * pLocal);
                        nrms.Add(n);
                        uvs.Add(new Vector2(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f));
                        cols.Add(new Color(ao, 0.5f, outW, 1f));
                    }
                    AddTriOutward(tris, verts, b, b + 1, b + 2, n);
                    AddTriOutward(tris, verts, b, b + 2, b + 3, n);
                }
            }

            void AddPrismXZ(Vector2[] poly, float y0, float y1, Quaternion rot, Vector3 offset, float aoTop, float aoBot, float outW)
            {
                int n = poly.Length;
                Vector3 offS = offset * S;
                float y0S = y0 * S, y1S = y1 * S;
                Vector2 cen = Vector2.zero;
                for (int i = 0; i < n; i++) cen += poly[i];
                cen /= n;

                // Side faces with guaranteed outward-pointing normals and winding!
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Vector2 a = poly[i] * S, b = poly[j] * S;
                    Vector2 edge = b - a;
                    Vector2 midFromCen = (poly[i] + poly[j]) * 0.5f - cen;
                    Vector2 perp2 = new Vector2(edge.y, -edge.x);
                    if (Vector2.Dot(perp2, midFromCen) < 0f) perp2 = -perp2;
                    Vector3 sideN = rot * new Vector3(perp2.x, 0.14f * perp2.magnitude, perp2.y).normalized;

                    int s = verts.Count;
                    verts.Add(offS + rot * new Vector3(a.x, y0S, a.y));
                    verts.Add(offS + rot * new Vector3(a.x, y1S, a.y));
                    verts.Add(offS + rot * new Vector3(b.x, y1S, b.y));
                    verts.Add(offS + rot * new Vector3(b.x, y0S, b.y));
                    for (int k = 0; k < 4; k++)
                    {
                        nrms.Add(sideN);
                        uvs.Add(Vector2.zero);
                        cols.Add(new Color(k == 1 || k == 2 ? aoTop : aoBot, 0.5f, outW, 1f));
                    }
                    AddTriOutward(tris, verts, s, s + 1, s + 2, sideN);
                    AddTriOutward(tris, verts, s, s + 2, s + 3, sideN);
                }

                // Top cap (outward = rot * up)
                Vector3 topN = rot * Vector3.up;
                int tc = verts.Count;
                verts.Add(offS + rot * new Vector3(cen.x * S, y1S + 0.005f * S, cen.y * S));
                nrms.Add(topN); uvs.Add(Vector2.one * 0.5f); cols.Add(new Color(aoTop, 0.5f, outW, 1f));
                for (int i = 0; i < n; i++)
                {
                    verts.Add(offS + rot * new Vector3(poly[i].x * S, y1S, poly[i].y * S));
                    nrms.Add(topN); uvs.Add(Vector2.zero); cols.Add(new Color(aoTop * 0.94f, 0.5f, outW, 1f));
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    AddTriOutward(tris, verts, tc, tc + 1 + i, tc + 1 + j, topN);
                }

                // Bottom cap (outward = rot * down)
                Vector3 botN = rot * Vector3.down;
                int bc = verts.Count;
                verts.Add(offS + rot * new Vector3(cen.x * S, y0S, cen.y * S));
                nrms.Add(botN); uvs.Add(Vector2.one * 0.5f); cols.Add(new Color(aoBot, 0.5f, outW, 1f));
                for (int i = 0; i < n; i++)
                {
                    verts.Add(offS + rot * new Vector3(poly[i].x * S, y0S, poly[i].y * S));
                    nrms.Add(botN); uvs.Add(Vector2.zero); cols.Add(new Color(aoBot, 0.5f, outW, 1f));
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    AddTriOutward(tris, verts, bc, bc + 1 + i, bc + 1 + j, botN);
                }
            }

            // 1) Slider carriage body (chunky trapezoidal JoJo zipper carriage riding over converging teeth)
            var carriageOuter = new[]
            {
                new Vector2(-0.088f, -0.115f),
                new Vector2(-0.068f,  0.108f),
                new Vector2( 0.068f,  0.108f),
                new Vector2( 0.088f, -0.115f),
            };
            AddPrismXZ(carriageOuter, 0.008f, 0.078f, Quaternion.identity, Vector3.zero, 0.98f, 0.58f, 0.92f);
            // Raised beveled cap plate on top of carriage
            var carriageCap = new[]
            {
                new Vector2(-0.072f, -0.094f),
                new Vector2(-0.054f,  0.088f),
                new Vector2( 0.054f,  0.088f),
                new Vector2( 0.072f, -0.094f),
            };
            AddPrismXZ(carriageCap, 0.076f, 0.098f, Quaternion.identity, Vector3.zero, 1.0f, 0.80f, 0.82f);

            // 2) Bridge arch loop on top of slider
            AddBox(new Vector3(0f, 0.118f, 0.005f), new Vector3(0.054f, 0.036f, 0.112f), Quaternion.identity, 1.0f, 0.50f, 0.80f);

            // 3) Pull tab assembly tilted upward (~22 deg) trailing smoothly behind the slider (-Z)!
            Quaternion tabRot = Quaternion.Euler(-22f, 0f, 0f);
            Vector3 hingePivot = new Vector3(0f, 0.116f, -0.045f);

            // Tapered teardrop handle stem extending backward from hinge to medallion ring
            var stemPoly = new[]
            {
                new Vector2(-0.034f,  0.006f),
                new Vector2( 0.034f,  0.006f),
                new Vector2( 0.060f, -0.235f),
                new Vector2(-0.060f, -0.235f),
            };
            AddPrismXZ(stemPoly, -0.016f, 0.022f, tabRot, hingePivot, 1.0f, 0.65f, 0.92f);
            // Decorative recessed slot groove in center of stem (classic Sticky Fingers pull detail)
            AddBox(hingePivot + tabRot * new Vector3(0f, 0.024f, -0.115f), new Vector3(0.022f, 0.008f, 0.110f), tabRot, 0.24f, 0.20f, 0.25f);

            // 4) Iconic Sticky Fingers circular medallion ring disc at tip of pull tab!
            const int segs = 22;
            Vector3 ringCenterLocal = new Vector3(0f, 0.003f, -0.330f) * S;
            float outerR = 0.122f * S;
            float innerR = 0.072f * S;
            float yBotR = -0.020f * S;
            float yTopR = 0.026f * S;
            Vector3 hingeS = hingePivot * S;

            int ringStart = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                Vector3 rad = new Vector3(ca, 0f, sa);

                Vector3[] pSec =
                {
                    ringCenterLocal + rad * outerR + Vector3.up * yBotR,
                    ringCenterLocal + rad * outerR + Vector3.up * yTopR,
                    ringCenterLocal + rad * innerR + Vector3.up * (yTopR + 0.006f * S),
                    ringCenterLocal + rad * innerR + Vector3.up * yBotR,
                };
                Vector3[] nSec =
                {
                    Vector3.Normalize(rad + Vector3.down * 0.45f),
                    Vector3.Normalize(rad * 0.65f + Vector3.up * 0.85f),
                    Vector3.Normalize(-rad * 0.40f + Vector3.up * 0.92f),
                    Vector3.Normalize(-rad + Vector3.down * 0.45f),
                };
                float[] aoSec = { 0.56f, 1.0f, 0.90f, 0.40f };
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(hingeS + tabRot * pSec[k]);
                    nrms.Add(tabRot * nSec[k]);
                    uvs.Add(new Vector2(i / (float)segs, k / 3f));
                    cols.Add(new Color(aoSec[k], 0.5f, 1.05f, 1f));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                int iNext = (i + 1) % segs;
                int a = ringStart + i * 4;
                int b = ringStart + iNext * 4;
                for (int k = 0; k < 4; k++)
                {
                    int kn = (k + 1) % 4;
                    Vector3 avgN = (nrms[a + k] + nrms[b + k] + nrms[b + kn] + nrms[a + kn]).normalized;
                    AddTriOutward(tris, verts, a + k, b + k, b + kn, avgN);
                    AddTriOutward(tris, verts, a + k, b + kn, a + kn, avgN);
                }
            }

            // Recessed dark-bronze medallion coin bowl + gleaming central circular boss (like Image 2!)
            var coinDisc = new Vector2[20];
            for (int i = 0; i < 20; i++)
            {
                float ang = (i / 20f) * Mathf.PI * 2f;
                coinDisc[i] = new Vector2(Mathf.Cos(ang) * 0.080f, -0.330f + Mathf.Sin(ang) * 0.080f);
            }
            AddPrismXZ(coinDisc, -0.012f, 0.008f, tabRot, hingePivot, 0.34f, 0.28f, 0.25f);

            var centerBoss = new Vector2[12];
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f;
                centerBoss[i] = new Vector2(Mathf.Cos(ang) * 0.038f, -0.330f + Mathf.Sin(ang) * 0.038f);
            }
            AddPrismXZ(centerBoss, 0.004f, 0.025f, tabRot, hingePivot, 1.0f, 0.72f, 0.55f);

            var mesh = new Mesh { name = "StickyFingersSlider", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(nrms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, true);
            return mesh;
        }

        // Builds the sculpted 3D golden bottom-stop retainer clasp at the tail end (u = 0) of a zipper:
        // twin side-by-side rounded clamping sleeves gripping the left/right teeth + chunky squared-off
        // retainer box + raised top boss plate (matching manga reference photo!).
        // Local axes: +Z = forward into the zipper teeth, +Y = surface normal, +X = right.
        static Mesh BuildZipperBottomStopMesh()
        {
            var verts = new List<Vector3>(256);
            var nrms = new List<Vector3>(256);
            var uvs = new List<Vector2>(256);
            var cols = new List<Color>(256);
            var tris = new List<int>(512);

            void AddBevelBlock(Vector2[] polyXZ, float y0, float y1, float bevelIn, float bevelH, float aoTop, float aoBot, float outW)
            {
                int n = polyXZ.Length;
                Vector2 cen = Vector2.zero;
                for (int i = 0; i < n; i++) cen += polyXZ[i];
                cen /= n;

                float[] ys = { y0, y1 - bevelH, y1 };
                float[] ins = { 0f, 0f, bevelIn };
                float[] aos = { aoBot, Mathf.Lerp(aoBot, aoTop, 0.78f), aoTop };
                int start = verts.Count;

                for (int r = 0; r < 3; r++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 p = Vector2.Lerp(polyXZ[i], cen, ins[r]);
                        Vector2 out2 = (polyXZ[i] - cen).normalized;
                        Vector3 vn = r == 2 ? new Vector3(out2.x * 0.35f, 1f, out2.y * 0.35f).normalized
                            : new Vector3(out2.x, r == 1 ? 0.25f : -0.15f, out2.y).normalized;
                        verts.Add(new Vector3(p.x, ys[r], p.y));
                        nrms.Add(vn);
                        uvs.Add(Vector2.zero);
                        cols.Add(new Color(aos[r], 0f, outW, 1f));
                    }
                }
                int tc = verts.Count;
                verts.Add(new Vector3(cen.x, y1 + bevelH * 0.15f, cen.y));
                nrms.Add(Vector3.up); uvs.Add(Vector2.one * 0.5f); cols.Add(new Color(aoTop, 0f, outW, 1f));

                for (int r = 0; r < 2; r++)
                {
                    int r0 = start + r * n, r1 = start + (r + 1) * n;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Vector2 mid = ((polyXZ[i] + polyXZ[j]) * 0.5f - cen).normalized;
                        Vector3 hint = new Vector3(mid.x, r == 1 ? 0.5f : 0.05f, mid.y).normalized;
                        AddTriOutward(tris, verts, r0 + i, r1 + i, r1 + j, hint);
                        AddTriOutward(tris, verts, r0 + i, r1 + j, r0 + j, hint);
                    }
                }
                int topRing = start + 2 * n;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    AddTriOutward(tris, verts, topRing + i, tc, topRing + j, Vector3.up);
                }
            }

            // 1) Main squared-off golden bottom-stop retainer box (sits right behind the twin tooth rails)
            var retainerBox = new[]
            {
                new Vector2(-0.088f, -0.095f),
                new Vector2(-0.088f,  0.025f),
                new Vector2( 0.088f,  0.025f),
                new Vector2( 0.088f, -0.095f),
            };
            AddBevelBlock(retainerBox, 0.0f, 0.064f, 0.14f, 0.014f, 0.96f, 0.55f, 0.90f);

            // 2) Raised asymmetric retainer cap plate on top of box (signature L-step highlight from ref!)
            var topPlate = new[]
            {
                new Vector2(-0.058f, -0.078f),
                new Vector2(-0.058f,  0.008f),
                new Vector2( 0.072f,  0.008f),
                new Vector2( 0.072f, -0.078f),
            };
            AddBevelBlock(topPlate, 0.058f, 0.084f, 0.22f, 0.012f, 1.0f, 0.72f, 0.72f);

            // 3) Twin side-by-side rounded golden clamping sleeves gripping the left and right tooth chains!
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * 0.045f;
                var sleeve = new[]
                {
                    new Vector2(cx - 0.036f, 0.014f),
                    new Vector2(cx - 0.032f, 0.106f),
                    new Vector2(cx - 0.014f, 0.122f),
                    new Vector2(cx + 0.014f, 0.122f),
                    new Vector2(cx + 0.032f, 0.106f),
                    new Vector2(cx + 0.036f, 0.014f),
                };
                AddBevelBlock(sleeve, 0.0f, 0.060f, 0.24f, 0.016f, 0.98f, 0.52f, 0.80f);
            }

            // 4) Recessed dark-AO central seam channel between the twin sleeves
            var seamGroove = new[]
            {
                new Vector2(-0.010f, 0.020f),
                new Vector2(-0.010f, 0.108f),
                new Vector2( 0.010f, 0.108f),
                new Vector2( 0.010f, 0.020f),
            };
            AddBevelBlock(seamGroove, 0.0f, 0.036f, 0.10f, 0.006f, 0.28f, 0.22f, 0.25f);

            var mesh = new Mesh { name = "BrunoZipperBottomStop", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(nrms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, true);
            return mesh;
        }

        // Builds twin golden top-stop end cleats capping the far end (u = 1) of a zipper.
        static Mesh BuildZipperTopStopMesh()
        {
            var verts = new List<Vector3>(128);
            var nrms = new List<Vector3>(128);
            var uvs = new List<Vector2>(128);
            var cols = new List<Color>(128);
            var tris = new List<int>(256);

            void AddCleat(float cx, float cz, float hx, float hz, float h)
            {
                Vector2[] poly =
                {
                    new Vector2(cx - hx, cz - hz),
                    new Vector2(cx - hx, cz + hz),
                    new Vector2(cx + hx, cz + hz),
                    new Vector2(cx + hx, cz - hz),
                };
                int n = 4;
                Vector2 cen = new Vector2(cx, cz);
                float[] ys = { 0f, h * 0.72f, h };
                float[] ins = { 0f, 0f, 0.22f };
                float[] aos = { 0.54f, 0.88f, 1.0f };
                int start = verts.Count;
                for (int r = 0; r < 3; r++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 p = Vector2.Lerp(poly[i], cen, ins[r]);
                        Vector2 out2 = (poly[i] - cen).normalized;
                        Vector3 vn = r == 2 ? new Vector3(out2.x * 0.35f, 1f, out2.y * 0.35f).normalized
                            : new Vector3(out2.x, 0.2f * r, out2.y).normalized;
                        verts.Add(new Vector3(p.x, ys[r], p.y));
                        nrms.Add(vn); uvs.Add(Vector2.zero);
                        cols.Add(new Color(aos[r], 1f, 0.80f, 1f));
                    }
                }
                int tc = verts.Count;
                verts.Add(new Vector3(cx, h + 0.004f, cz));
                nrms.Add(Vector3.up); uvs.Add(Vector2.one * 0.5f); cols.Add(new Color(1f, 1f, 0.80f, 1f));
                for (int r = 0; r < 2; r++)
                {
                    int r0 = start + r * n, r1 = start + (r + 1) * n;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Vector2 mid = ((poly[i] + poly[j]) * 0.5f - cen).normalized;
                        Vector3 hint = new Vector3(mid.x, r == 1 ? 0.5f : 0.1f, mid.y).normalized;
                        AddTriOutward(tris, verts, r0 + i, r1 + i, r1 + j, hint);
                        AddTriOutward(tris, verts, r0 + i, r1 + j, r0 + j, hint);
                    }
                }
                int topRing = start + 2 * n;
                for (int i = 0; i < n; i++)
                    AddTriOutward(tris, verts, topRing + i, tc, topRing + (i + 1) % n, Vector3.up);
            }

            // Twin clamped top-stop cleats + slim bridge cap uniting the far end
            AddCleat(-0.044f, -0.020f, 0.036f, 0.044f, 0.052f);
            AddCleat( 0.044f, -0.020f, 0.036f, 0.044f, 0.052f);
            AddCleat( 0.000f,  0.028f, 0.080f, 0.026f, 0.056f);

            var mesh = new Mesh { name = "BrunoZipperTopStop", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(nrms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, true);
            return mesh;
        }

        // Smooth S-curve zipper jaw opening width profile:
        //   u > openFrontU: closed (0)
        //   u < closeTailU: re-closed (0)
        //   between closeTailU .. openFrontU: emerges cleanly from the golden bottom-stop sleeves and opens wide!
        static float EvaluateJawHalfWidth(float u, float openFrontU, float closeTailU, float maxHalfWidth, float totalArc, bool openBothEnds)
        {
            float safeArc = Mathf.Max(0.25f, totalArc);
            float bottomPadU = Mathf.Min(0.055f, 0.14f / safeArc);
            float openMarginU = Mathf.Min(0.035f, 0.085f / safeArc);
            float ampRampU = Mathf.Min(0.10f, 0.25f / safeArc);

            float startU = Mathf.Max(closeTailU, bottomPadU);
            float openAmp = Mathf.Clamp01((openFrontU - startU - openMarginU) / ampRampU);
            if (openAmp <= 0.001f || u > openFrontU || u < startU)
                return 0f;

            float span = Mathf.Max(0.04f, openFrontU - startU);
            float frontTaperU = Mathf.Min(0.28f, Mathf.Min(0.75f / safeArc, span * 0.45f));
            float backTaperU = Mathf.Min(0.24f, Mathf.Min(0.65f / safeArc, span * 0.42f));
            float frontT = Mathf.Clamp01((openFrontU - u) / Mathf.Max(0.01f, frontTaperU));
            float frontSmooth = frontT * frontT * (3f - 2f * frontT);

            float backT = Mathf.Clamp01((u - startU) / Mathf.Max(0.01f, backTaperU));
            float backSmooth = backT * backT * (3f - 2f * backT);
            return maxHalfWidth * openAmp * frontSmooth * backSmooth;
        }

        static float SampleVisualGroundPoint(float x, float z)
        {
            float navY = WorldScale.GroundY(x, z);
            var mw = MapWorld.Current;
            if (mw != null && mw.TrySampleVisualGroundY(x, z, navY, out float visY))
                return visY;
            return navY;
        }

        /// <summary>
        /// Samples local maximum rendered ground height in a tight 11 cm cross footprint (preferring real 3D
        /// road/sidewalk/curb/stair meshes over the coarse nav heightmap) so zipper ribbons &amp; teeth drape
        /// cleanly OVER sidewalk curbs and stair risers without clipping under sharp step edges.
        /// </summary>
        internal static float SampleGroundConformed(float x, float z)
        {
            const float pad = 0.11f;
            float y = SampleVisualGroundPoint(x, z);
            float y1 = SampleVisualGroundPoint(x + pad, z);
            float y2 = SampleVisualGroundPoint(x - pad, z);
            float y3 = SampleVisualGroundPoint(x, z + pad);
            float y4 = SampleVisualGroundPoint(x, z - pad);
            if (y1 > y) y = y1;
            if (y2 > y) y = y2;
            if (y3 > y) y = y3;
            if (y4 > y) y = y4;
            return y;
        }

        static float SampleSpineLateralGround(in SpineSample s, float lateralOffset, float innerW, float outerW)
        {
            if (lateralOffset >= 0f)
            {
                if (lateralOffset <= innerW)
                    return Mathf.Lerp(s.Ground0, s.GroundP1, lateralOffset / Mathf.Max(1e-4f, innerW));
                float span = Mathf.Max(1e-4f, outerW - innerW);
                return Mathf.Lerp(s.GroundP1, s.GroundP2, Mathf.Clamp01((lateralOffset - innerW) / span));
            }
            float absOff = -lateralOffset;
            if (absOff <= innerW)
                return Mathf.Lerp(s.Ground0, s.GroundM1, absOff / Mathf.Max(1e-4f, innerW));
            float spanNeg = Mathf.Max(1e-4f, outerW - innerW);
            return Mathf.Lerp(s.GroundM1, s.GroundM2, Mathf.Clamp01((absOff - innerW) / spanNeg));
        }

        static float ConformCachedVertexY(float baseY, float cachedGroundY, float lift, float spineY)
        {
            if (cachedGroundY <= spineY + 0.55f)
                baseY = Mathf.Max(baseY, cachedGroundY + lift);
            return baseY;
        }

        static Bounds ComputePaddedSpineBounds(ZipperInstance z, float maxHalfWidth, float toothScale)
        {
            float pad = maxHalfWidth + z.TapeWidth * toothScale + 0.35f;
            var sb = z.SpineWorldBounds;
            return new Bounds(sb.center, sb.size + new Vector3(pad * 2f, 0.85f, pad * 2f));
        }

        // Rebuilds dynamic Void, Cloth Tape, and 3D Gold Teeth meshes from spine samples using cached lateral ground heights (0 raycasts/frame).
        static void RebuildLinearZipperMeshes(
            ZipperInstance z,
            List<SpineSample> spine,
            float openFrontU,
            float closeTailU,
            float maxHalfWidth,
            float toothScale,
            float tapeWidth,
            bool openBothEnds)
        {
            int n = spine.Count;
            if (n < 2) return;

            float totalArc = Mathf.Max(0.05f, spine[n - 1].ArcM);
            bool conformGround = z.SampleGround;
            float baseLipLift = (conformGround ? 0.044f : 0.014f) * toothScale;
            float startU = Mathf.Max(closeTailU, Mathf.Min(0.055f, 0.14f / Mathf.Max(0.25f, totalArc)));
            float openSpanU = Mathf.Max(0.04f, openFrontU - startU);
            float mouthHalfLenM = Mathf.Max(0.10f, totalArc * openSpanU * 0.5f);
            float innerProbeW = z.SpineInnerProbeW;
            float outerProbeW = z.SpineOuterProbeW;
            Bounds paddedBounds = ComputePaddedSpineBounds(z, maxHalfWidth, toothScale);

            // Compute mouth half-width at every spine sample
            for (int i = 0; i < n; i++)
            {
                var s = spine[i];
                s.HalfWidth = EvaluateJawHalfWidth(s.U, openFrontU, closeTailU, maxHalfWidth, totalArc, openBothEnds);
                spine[i] = s;
            }

            // 1) VOID CAVITY MESH (5 cross-section columns so ground zippers conform smoothly over curbs/stairs!)
            var vPos = z.ScratchPos; vPos.Clear();
            var vNrm = z.ScratchNrm; vNrm.Clear();
            var vTan = z.ScratchTan; vTan.Clear();
            var vUv0 = z.ScratchUv0; vUv0.Clear();
            var vUv1 = z.ScratchUv1; vUv1.Clear();
            var vCol = z.ScratchCol; vCol.Clear();
            var vTri = z.ScratchTri; vTri.Clear();

            const int cols = 5;
            bool reuseVoidTopo = z.BuiltVoidVertCount == n * cols && z.VoidMesh.vertexCount == n * cols;
            for (int i = 0; i < n; i++)
            {
                var s = spine[i];
                float hw = s.HalfWidth;
                float effHw = hw > 0.003f ? hw + 0.020f * toothScale : 0f;
                float edgeFade = hw > 0.004f ? Mathf.Clamp01(hw / Mathf.Max(0.03f, maxHalfWidth * 0.14f)) : 0f;
                float voidLift = baseLipLift * 0.86f;
                Vector3 meshNrm = conformGround ? Vector3.up : s.Normal;
                Vector3 meshTan = conformGround ? new Vector3(s.Tangent.x, 0f, s.Tangent.z) : s.Tangent;
                meshTan = meshTan.sqrMagnitude > 1e-5f ? meshTan.normalized : Vector3.forward;
                Vector3 upOff = meshNrm * voidLift;
                Vector4 tan4 = new Vector4(meshTan.x, meshTan.y, meshTan.z, 1f);
                float mx = Mathf.Clamp(((s.U - startU) / openSpanU) * 2f - 1f, -1f, 1f);

                for (int k = 0; k < cols; k++)
                {
                    float side = -1f + k * 0.5f; // -1, -0.5, 0, +0.5, +1
                    float latOff = side * effHw;
                    Vector3 vp = s.Pos + upOff + s.Right * latOff;
                    if (conformGround)
                        vp.y = ConformCachedVertexY(vp.y, SampleSpineLateralGround(in s, latOff, innerProbeW, outerProbeW), voidLift, s.Pos.y);
                    vPos.Add(vp);
                    vNrm.Add(meshNrm);
                    vTan.Add(tan4);
                    vUv0.Add(new Vector2(mx, side));
                    vUv1.Add(new Vector2(mouthHalfLenM, Mathf.Max(0.02f, effHw)));
                    vCol.Add(new Color(Mathf.Max(0.05f, maxHalfWidth), 0f, s.U, edgeFade));
                }
                if (!reuseVoidTopo && i + 1 < n)
                {
                    int b0 = i * cols;
                    int b1 = (i + 1) * cols;
                    for (int k = 0; k < cols - 1; k++)
                    {
                        vTri.Add(b0 + k); vTri.Add(b1 + k); vTri.Add(b1 + k + 1);
                        vTri.Add(b0 + k); vTri.Add(b1 + k + 1); vTri.Add(b0 + k + 1);
                    }
                }
            }
            if (reuseVoidTopo)
            {
                z.VoidMesh.SetVertices(vPos);
                z.VoidMesh.SetNormals(vNrm);
                z.VoidMesh.SetTangents(vTan);
                z.VoidMesh.SetUVs(0, vUv0);
                z.VoidMesh.SetUVs(1, vUv1);
                z.VoidMesh.SetColors(vCol);
                z.VoidMesh.bounds = paddedBounds;
            }
            else
            {
                ApplyMeshData(z.VoidMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);
                z.BuiltVoidVertCount = vPos.Count;
            }

            // 2) CLOTH TAPE TRIM MESH (two crisp stitched cream fabric ribbons + squared-off ink-bordered end tabs!)
            vPos.Clear(); vNrm.Clear(); vTan.Clear(); vUv0.Clear(); vUv1.Clear(); vCol.Clear(); vTri.Clear();
            float toothShankHalf = 0.042f * toothScale;
            float tapeW = tapeWidth * toothScale;
            float tailPadM = 0.19f * toothScale; // extends cleanly behind golden bottom-stop clasp!
            float headPadM = 0.13f * toothScale; // extends cleanly past golden top-stop cleats!
            int expectedTapeVerts = 2 * (n + 4) * 2;
            bool reuseTapeTopo = z.BuiltTapeVertCount == expectedTapeVerts && z.TapeMesh.vertexCount == expectedTapeVerts;

            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                int baseOff = vPos.Count;

                // Helper adds one ribbon cross-section (inner edge -> outer edge) using cached ground heights!
                void PushTapeRow(Vector3 pos, Vector3 nrm, Vector3 tan, Vector3 right, float jawOut, float arcM, float endDistM, float groundInY, float groundOutY)
                {
                    float tapeLift = baseLipLift * 1.05f;
                    Vector3 upOff = nrm * tapeLift;
                    Vector4 tan4 = new Vector4(tan.x, tan.y, tan.z, 1f);
                    Vector3 pIn = pos + upOff + right * (side * jawOut);
                    Vector3 pOut = pos + upOff + right * (side * (jawOut + tapeW));
                    if (conformGround)
                    {
                        pIn.y = ConformCachedVertexY(pIn.y, groundInY, tapeLift, pos.y);
                        pOut.y = ConformCachedVertexY(pOut.y, groundOutY, tapeLift, pos.y);
                    }
                    vPos.Add(pIn);
                    vNrm.Add(nrm); vTan.Add(tan4);
                    vUv0.Add(new Vector2(arcM, 0f)); vUv1.Add(new Vector2(endDistM, 0f));
                    vCol.Add(Color.white);

                    vPos.Add(pOut);
                    vNrm.Add(nrm); vTan.Add(tan4);
                    vUv0.Add(new Vector2(arcM, 1f)); vUv1.Add(new Vector2(endDistM, 0f));
                    vCol.Add(Color.white);
                }

                // Squared tail extension tab behind bottom-stop (u = 0)
                var s0 = spine[0];
                Vector3 tailEndPos = s0.Pos - s0.Tangent * tailPadM;
                PushTapeRow(tailEndPos, s0.Normal, s0.Tangent, s0.Right, 0f, -tailPadM, 0f, z.TailExtY0, z.TailExtY0);
                PushTapeRow(s0.Pos - s0.Tangent * (tailPadM * 0.45f), s0.Normal, s0.Tangent, s0.Right, 0f, -tailPadM * 0.45f, tailPadM * 0.55f, z.TailExtY1, z.TailExtY1);

                for (int i = 0; i < n; i++)
                {
                    var s = spine[i];
                    float openShank = Mathf.Clamp01(s.HalfWidth / (0.045f * toothScale));
                    float jawOut = s.HalfWidth + toothShankHalf * openShank;
                    float endDistM = Mathf.Min(s.ArcM + tailPadM, (totalArc - s.ArcM) + headPadM);
                    float gIn = conformGround ? SampleSpineLateralGround(in s, side * jawOut, innerProbeW, outerProbeW) : s.Pos.y;
                    float gOut = conformGround ? SampleSpineLateralGround(in s, side * (jawOut + tapeW), innerProbeW, outerProbeW) : s.Pos.y;
                    PushTapeRow(s.Pos, s.Normal, s.Tangent, s.Right, jawOut, s.ArcM, endDistM, gIn, gOut);
                }

                // Squared head extension tab past top-stop (u = 1)
                var sLast = spine[n - 1];
                Vector3 headEndPos = sLast.Pos + sLast.Tangent * headPadM;
                PushTapeRow(sLast.Pos + sLast.Tangent * (headPadM * 0.45f), sLast.Normal, sLast.Tangent, sLast.Right, 0f, totalArc + headPadM * 0.45f, headPadM * 0.55f, z.HeadExtY0, z.HeadExtY0);
                PushTapeRow(headEndPos, sLast.Normal, sLast.Tangent, sLast.Right, 0f, totalArc + headPadM, 0f, z.HeadExtY1, z.HeadExtY1);

                if (!reuseTapeTopo)
                {
                    int rowCount = n + 4;
                    for (int i = 0; i + 1 < rowCount; i++)
                    {
                        int r0 = baseOff + i * 2;
                        int r1 = baseOff + (i + 1) * 2;
                        if (side > 0f)
                        {
                            vTri.Add(r0); vTri.Add(r1); vTri.Add(r1 + 1);
                            vTri.Add(r0); vTri.Add(r1 + 1); vTri.Add(r0 + 1);
                        }
                        else
                        {
                            vTri.Add(r0); vTri.Add(r1 + 1); vTri.Add(r1);
                            vTri.Add(r0); vTri.Add(r0 + 1); vTri.Add(r1 + 1);
                        }
                    }
                }
            }
            if (reuseTapeTopo)
            {
                z.TapeMesh.SetVertices(vPos);
                z.TapeMesh.SetNormals(vNrm);
                z.TapeMesh.SetTangents(vTan);
                z.TapeMesh.SetUVs(0, vUv0);
                z.TapeMesh.SetUVs(1, vUv1);
                z.TapeMesh.SetColors(vCol);
                z.TapeMesh.bounds = paddedBounds;
            }
            else
            {
                ApplyMeshData(z.TapeMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);
                z.BuiltTapeVertCount = vPos.Count;
            }

            // 3) 3D SCULPTED INTERLOCKING GOLD TEETH MESH (incremental vertex-only updates when spine topology is unchanged!)
            float pitch = 0.068f * toothScale;
            float tSize = 0.080f * toothScale;
            float startGuardM = 0.115f * toothScale;
            float endGuardM = 0.055f * toothScale;
            int countPerSide = Mathf.Clamp(Mathf.FloorToInt(totalArc / pitch), 6, 220);
            int toothVertCount = toothTemplate.Pos.Length;
            bool reuseTeeth = z.TeethTopologyValid
                && z.ToothCachedCurHw.Count > 0
                && z.TeethPos.Count == z.ToothCachedCurHw.Count * toothVertCount
                && z.TeethNrm.Count == z.TeethPos.Count
                && z.TeethMesh.vertexCount == z.TeethPos.Count;

            if (!reuseTeeth)
            {
                z.TeethPos.Clear();
                z.TeethNrm.Clear();
                z.ToothCachedCurHw.Clear();
                z.ToothCachedPrevHw.Clear();
                z.ToothCachedNextHw.Clear();
                vUv0.Clear();
                vCol.Clear();
                vTri.Clear();
            }

            bool anyToothMoved = false;
            int toothIdx = 0;
            float toothLift = baseLipLift * 1.15f;

            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                float stagger = sideIdx == 0 ? 0f : 0.5f;
                int hintCur = 0, hintPrev = 0, hintNext = 0;

                for (int ti = 0; ti < countPerSide; ti++)
                {
                    float arc = (ti + 0.5f + stagger) * pitch;
                    if (arc < startGuardM || arc > totalArc - endGuardM) continue;

                    SampleSpineAtArc(spine, arc, ref hintCur, out var cur);
                    SampleSpineAtArc(spine, Mathf.Max(0f, arc - pitch * 0.5f), ref hintPrev, out var prevS);
                    SampleSpineAtArc(spine, Mathf.Min(totalArc, arc + pitch * 0.5f), ref hintNext, out var nextS);

                    if (reuseTeeth && toothIdx < z.ToothCachedCurHw.Count)
                    {
                        if (Mathf.Abs(cur.HalfWidth - z.ToothCachedCurHw[toothIdx]) <= 1e-4f
                            && Mathf.Abs(prevS.HalfWidth - z.ToothCachedPrevHw[toothIdx]) <= 1e-4f
                            && Mathf.Abs(nextS.HalfWidth - z.ToothCachedNextHw[toothIdx]) <= 1e-4f)
                        {
                            toothIdx++;
                            continue;
                        }
                        z.ToothCachedCurHw[toothIdx] = cur.HalfWidth;
                        z.ToothCachedPrevHw[toothIdx] = prevS.HalfWidth;
                        z.ToothCachedNextHw[toothIdx] = nextS.HalfWidth;
                    }

                    Vector3 pPrev = prevS.Pos + prevS.Right * (side * prevS.HalfWidth);
                    Vector3 pNext = nextS.Pos + nextS.Right * (side * nextS.HalfWidth);
                    Vector3 jawTan = pNext - pPrev;
                    if (conformGround) jawTan.y = 0f;
                    jawTan = jawTan.sqrMagnitude > 1e-6f ? jawTan.normalized : cur.Tangent;
                    Vector3 toothUpY = conformGround ? Vector3.up : cur.Normal;
                    Vector3 jawRight = Vector3.Cross(toothUpY, jawTan);
                    jawRight = jawRight.sqrMagnitude > 1e-6f ? jawRight.normalized : cur.Right;
                    Vector3 toothInwardX = -side * jawRight;
                    Vector3 toothSeamZ = Vector3.Cross(toothInwardX, toothUpY).normalized;
                    if (toothSeamZ.sqrMagnitude < 1e-4f) toothSeamZ = cur.Tangent;
                    toothInwardX = Vector3.Cross(toothUpY, toothSeamZ).normalized;

                    float openBlend = Mathf.Clamp01(cur.HalfWidth / (0.06f * toothScale));
                    float closedShift = Mathf.Lerp(0.008f, 0.036f, openBlend) * toothScale;
                    float latOff = side * (cur.HalfWidth + closedShift);
                    Vector3 toothOrigin = cur.Pos + cur.Right * latOff + toothUpY * toothLift;
                    if (conformGround)
                        toothOrigin.y = ConformCachedVertexY(toothOrigin.y, SampleSpineLateralGround(in cur, latOff, innerProbeW, outerProbeW), toothLift, cur.Pos.y);

                    if (reuseTeeth && toothIdx < z.ToothCachedCurHw.Count)
                    {
                        StampToothInPlace(z.TeethPos, z.TeethNrm, toothIdx * toothVertCount, toothOrigin, toothInwardX, toothUpY, toothSeamZ, tSize);
                        anyToothMoved = true;
                    }
                    else
                    {
                        z.ToothCachedCurHw.Add(cur.HalfWidth);
                        z.ToothCachedPrevHw.Add(prevS.HalfWidth);
                        z.ToothCachedNextHw.Add(nextS.HalfWidth);
                        StampTooth(z.TeethPos, z.TeethNrm, vUv0, vCol, vTri, toothOrigin, toothInwardX, toothUpY, toothSeamZ, tSize, cur.U, 1f);
                    }
                    toothIdx++;
                }
            }

            if (reuseTeeth)
            {
                if (anyToothMoved)
                {
                    z.TeethMesh.SetVertices(z.TeethPos);
                    z.TeethMesh.SetNormals(z.TeethNrm);
                    z.TeethMesh.bounds = paddedBounds;
                }
            }
            else
            {
                ApplyMeshData(z.TeethMesh, z.TeethPos, z.TeethNrm, null, vUv0, null, vCol, vTri);
                z.TeethTopologyValid = z.TeethPos.Count > 0;
            }
        }

        static float SampleCachedRingY(float[] ringY, float ang)
        {
            float u = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f);
            float f = u * CircularSegs;
            int i0 = (int)f;
            if (i0 >= CircularSegs) i0 = 0;
            int i1 = i0 + 1;
            if (i1 >= CircularSegs) i1 = 0;
            return Mathf.Lerp(ringY[i0], ringY[i1], f - i0);
        }

        static float SampleCachedCircularGroundY(ZipperInstance z, float ang, float r, float rIn, float rOut)
        {
            if (r <= 1e-4f) return z.CircularCenterY;
            float yIn = SampleCachedRingY(z.CircularRingInY, ang);
            if (r <= rIn)
                return Mathf.Lerp(z.CircularCenterY, yIn, r / Mathf.Max(1e-4f, rIn));
            float yOut = SampleCachedRingY(z.CircularRingOutY, ang);
            float span = Mathf.Max(1e-4f, rOut - rIn);
            return Mathf.Lerp(yIn, yOut, Mathf.Clamp01((r - rIn) / span));
        }

        // Circular/Oval ring hatch zipper builder (e.g. floor/wall portal where slider orbits 360 deg!).
        static void RebuildCircularZipperMeshes(
            ZipperInstance z,
            Vector3 center,
            Vector3 normal,
            Vector3 forward,
            float radius,
            float openProgress,
            float toothScale,
            float tapeWidth,
            bool sampleGround)
        {
            Vector3 nrm = normal.normalized;
            Vector3 fwd = Vector3.ProjectOnPlane(forward, nrm);
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.ProjectOnPlane(Vector3.forward, nrm);
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.right;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(nrm, fwd).normalized;

            const int segs = CircularSegs;
            float baseLipLift = 0.014f * toothScale;
            float openFrac = Mathf.Clamp01(openProgress);
            float radialOpen = openFrac * openFrac * (3f - 2f * openFrac);
            float tapeW = tapeWidth * toothScale;
            float rIn = radius + 0.024f * toothScale;
            float rOut = rIn + tapeW;

            if (sampleGround && !z.CircularGroundCacheValid)
            {
                z.CircularCenterY = SampleGroundConformed(center.x, center.z);
                for (int i = 0; i < segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    Vector3 dir = fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang);
                    Vector3 pIn = center + dir * rIn;
                    Vector3 pOut = center + dir * rOut;
                    z.CircularRingInY[i] = SampleGroundConformed(pIn.x, pIn.z);
                    z.CircularRingOutY[i] = SampleGroundConformed(pOut.x, pOut.z);
                }
                z.CircularGroundCacheValid = true;
            }

            // Helper to sample perimeter point (reusing cached static ground heights across open/close frames)
            Vector3 RingPos(float ang, float r)
            {
                Vector3 p = center + (fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang)) * r;
                if (sampleGround)
                    p.y = SampleCachedCircularGroundY(z, ang, r, rIn, rOut) + baseLipLift;
                else
                    p += nrm * baseLipLift;
                return p;
            }

            // 1) Smooth full circular iris parallax void (zero sharp Pac-Man pie notch!)
            var vPos = z.ScratchPos; vPos.Clear();
            var vNrm = z.ScratchNrm; vNrm.Clear();
            var vTan = z.ScratchTan; vTan.Clear();
            var vUv0 = z.ScratchUv0; vUv0.Clear();
            var vUv1 = z.ScratchUv1; vUv1.Clear();
            var vCol = z.ScratchCol; vCol.Clear();
            var vTri = z.ScratchTri; vTri.Clear();

            Vector3 cPos = sampleGround
                ? new Vector3(center.x, z.CircularCenterY + baseLipLift * 0.7f, center.z)
                : center + nrm * (baseLipLift * 0.7f);
            Vector4 tan4 = new Vector4(fwd.x, fwd.y, fwd.z, 1f);

            if (openFrac > 0.02f)
            {
                float discR = radius * Mathf.Lerp(0.18f, 1.02f, radialOpen);
                float voidAlpha = Mathf.Clamp01(openFrac * 2.4f);
                // Seamless Cartesian (cos, sin) cavity coordinates -> ZERO UV wrap seam on 360-deg portal!
                vPos.Add(cPos); vNrm.Add(nrm); vTan.Add(tan4);
                vUv0.Add(Vector2.zero);
                vUv1.Add(new Vector2(discR, discR));
                vCol.Add(new Color(discR, 1f, openFrac, voidAlpha));

                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 rp = RingPos(ang, discR);
                    vPos.Add(rp); vNrm.Add(nrm); vTan.Add(tan4);
                    vUv0.Add(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)));
                    vUv1.Add(new Vector2(discR, discR));
                    vCol.Add(new Color(discR, 1f, u, voidAlpha));
                    if (i < segs)
                    {
                        vTri.Add(0); vTri.Add(1 + i + 1); vTri.Add(1 + i);
                    }
                }
            }
            ApplyMeshData(z.VoidMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);

            // 2) Circular outer cloth tape trim (full rim appears cleanly as slider zips around; static once rimVis reaches 1)
            float circ = Mathf.PI * 2f * radius;
            float rimVis = Mathf.Clamp01(openFrac * 3.0f);
            if (Mathf.Abs(rimVis - z.BuiltCircularRimVis) > 0.001f || z.TapeMesh.vertexCount == 0)
            {
                vPos.Clear(); vNrm.Clear(); vTan.Clear(); vUv0.Clear(); vUv1.Clear(); vCol.Clear(); vTri.Clear();

                for (int i = 0; i <= segs; i++)
                {
                    int idx = i == segs ? 0 : i;
                    float u = i / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    float arcM = u * circ;
                    Vector3 dir = fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang);
                    Vector3 pIn = center + dir * rIn;
                    Vector3 pOut = center + dir * rOut;
                    if (sampleGround)
                    {
                        pIn.y = z.CircularRingInY[idx] + baseLipLift;
                        pOut.y = z.CircularRingOutY[idx] + baseLipLift;
                    }
                    else
                    {
                        pIn += nrm * baseLipLift;
                        pOut += nrm * baseLipLift;
                    }
                    vPos.Add(pIn); vNrm.Add(nrm); vTan.Add(tan4);
                    vUv0.Add(new Vector2(arcM, 0f)); vUv1.Add(new Vector2(1.0f, 0f));
                    vCol.Add(new Color(1f, 1f, 1f, rimVis));

                    vPos.Add(pOut); vNrm.Add(nrm); vTan.Add(tan4);
                    vUv0.Add(new Vector2(arcM, 1f)); vUv1.Add(new Vector2(1.0f, 0f));
                    vCol.Add(new Color(1f, 1f, 1f, rimVis));

                    if (i < segs)
                    {
                        int b0 = i * 2, b1 = (i + 1) * 2;
                        vTri.Add(b0); vTri.Add(b0 + 1); vTri.Add(b1 + 1);
                        vTri.Add(b0); vTri.Add(b1 + 1); vTri.Add(b1);
                    }
                }
                ApplyMeshData(z.TapeMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);
                z.BuiltCircularRimVis = rimVis;
            }

            // 3) Tightly packed 3D Gold teeth around the full circular hatch rim
            vPos.Clear(); vNrm.Clear(); vUv0.Clear(); vCol.Clear(); vTri.Clear();
            float pitch = 0.070f * toothScale;
            float tSize = 0.080f * toothScale;
            int toothCount = Mathf.Clamp(Mathf.FloorToInt(circ / pitch), 16, 160);
            for (int i = 0; i < toothCount; i++)
            {
                float u = (i + 0.5f) / toothCount;
                float ang = u * Mathf.PI * 2f;
                Vector3 radDir = (fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang)).normalized;
                Vector3 tanDir = (-fwd * Mathf.Sin(ang) + right * Mathf.Cos(ang)).normalized;
                Vector3 pos = RingPos(ang, radius + 0.032f * toothScale);
                float pop = u <= openFrac + 0.08f ? 1f : 0.72f;
                StampTooth(vPos, vNrm, vUv0, vCol, vTri, pos, -radDir, nrm, tanDir, tSize * pop, u, 1f);
            }
            ApplyMeshData(z.TeethMesh, vPos, vNrm, null, vUv0, null, vCol, vTri);

            // Position orbiting slider right at openFrac around the circle!
            float sAng = openFrac * Mathf.PI * 2f;
            Vector3 sPos = RingPos(sAng, radius + 0.020f * toothScale);
            Vector3 sTan = (-fwd * Mathf.Sin(sAng) + right * Mathf.Cos(sAng)).normalized;
            z.SliderWorldPos = sPos;
            z.SliderWorldRot = Quaternion.LookRotation(sTan, nrm);
        }

        internal static void StampTooth(
            List<Vector3> dstPos, List<Vector3> dstNrm, List<Vector2> dstUv, List<Color> dstCol, List<int> dstTri,
            Vector3 origin, Vector3 axisX, Vector3 axisY, Vector3 axisZ, float scale, float seamU, float alpha)
        {
            var t = toothTemplate;
            int baseV = dstPos.Count;
            int vCount = t.Pos.Length;
            for (int i = 0; i < vCount; i++)
            {
                Vector3 lp = t.Pos[i] * scale;
                Vector3 ln = t.Nrm[i];
                dstPos.Add(origin + axisX * lp.x + axisY * lp.y + axisZ * lp.z);
                dstNrm.Add(Vector3.Normalize(axisX * ln.x + axisY * ln.y + axisZ * ln.z));
                dstUv.Add(Vector2.zero);
                var c = t.Col[i];
                dstCol.Add(new Color(c.r, seamU, c.b, alpha));
            }
            var tTris = t.Tris;
            for (int i = 0; i < tTris.Length; i++)
                dstTri.Add(baseV + tTris[i]);
        }

        internal static int ToothTemplateVertexCount => toothTemplate.Pos != null ? toothTemplate.Pos.Length : 0;

        internal static void StampToothInPlace(
            List<Vector3> dstPos, List<Vector3> dstNrm, int baseV,
            Vector3 origin, Vector3 axisX, Vector3 axisY, Vector3 axisZ, float scale)
        {
            var t = toothTemplate;
            var tPos = t.Pos;
            var tNrm = t.Nrm;
            int vCount = tPos.Length;
            for (int i = 0; i < vCount; i++)
            {
                Vector3 lp = tPos[i] * scale;
                Vector3 ln = tNrm[i];
                dstPos[baseV + i] = origin + axisX * lp.x + axisY * lp.y + axisZ * lp.z;
                dstNrm[baseV + i] = Vector3.Normalize(axisX * ln.x + axisY * ln.y + axisZ * ln.z);
            }
        }

        static Vector3 LerpUnitFast(Vector3 a, Vector3 b, float t)
        {
            Vector3 v = Vector3.LerpUnclamped(a, b, t);
            float sq = v.sqrMagnitude;
            return sq > 1e-8f ? v * (1f / Mathf.Sqrt(sq)) : a;
        }

        static void SampleSpineAtArc(List<SpineSample> spine, float arc, out SpineSample result)
        {
            int n = spine.Count;
            if (arc <= spine[0].ArcM) { result = spine[0]; return; }
            if (arc >= spine[n - 1].ArcM) { result = spine[n - 1]; return; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (spine[mid].ArcM <= arc) lo = mid;
                else hi = mid;
            }
            InterpolateSpineSample(spine[lo], spine[hi], arc, out result);
        }

        static void SampleSpineAtArc(List<SpineSample> spine, float arc, ref int hintIdx, out SpineSample result)
        {
            int n = spine.Count;
            if (arc <= spine[0].ArcM) { hintIdx = 0; result = spine[0]; return; }
            if (arc >= spine[n - 1].ArcM) { hintIdx = n - 2; result = spine[n - 1]; return; }
            int lo = hintIdx;
            if (lo < 0 || lo >= n - 1 || spine[lo].ArcM > arc) lo = 0;
            while (lo + 1 < n - 1 && spine[lo + 1].ArcM <= arc) lo++;
            hintIdx = lo;
            InterpolateSpineSample(spine[lo], spine[lo + 1], arc, out result);
        }

        static void InterpolateSpineSample(in SpineSample a, in SpineSample b, float arc, out SpineSample result)
        {
            float span = Mathf.Max(1e-5f, b.ArcM - a.ArcM);
            float t = Mathf.Clamp01((arc - a.ArcM) / span);
            result = new SpineSample
            {
                Pos = Vector3.LerpUnclamped(a.Pos, b.Pos, t),
                Normal = LerpUnitFast(a.Normal, b.Normal, t),
                Tangent = LerpUnitFast(a.Tangent, b.Tangent, t),
                Right = LerpUnitFast(a.Right, b.Right, t),
                ArcM = arc,
                U = Mathf.LerpUnclamped(a.U, b.U, t),
                HalfWidth = Mathf.LerpUnclamped(a.HalfWidth, b.HalfWidth, t),
                GroundM2 = Mathf.LerpUnclamped(a.GroundM2, b.GroundM2, t),
                GroundM1 = Mathf.LerpUnclamped(a.GroundM1, b.GroundM1, t),
                Ground0 = Mathf.LerpUnclamped(a.Ground0, b.Ground0, t),
                GroundP1 = Mathf.LerpUnclamped(a.GroundP1, b.GroundP1, t),
                GroundP2 = Mathf.LerpUnclamped(a.GroundP2, b.GroundP2, t),
            };
        }

        internal static void ApplyMeshData(
            Mesh mesh,
            List<Vector3> pos, List<Vector3> nrm, List<Vector4> tan,
            List<Vector2> uv0, List<Vector2> uv1, List<Color> col, List<int> tri)
        {
            int vCount = pos.Count;
            if (vCount == 0 || tri.Count == 0)
            {
                if (mesh.vertexCount > 0) mesh.Clear(true);
                return;
            }
            if (vCount < mesh.vertexCount)
                mesh.SetTriangles(EmptyTris, 0, false);
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            if (tan != null && tan.Count == vCount) mesh.SetTangents(tan);
            if (uv0 != null && uv0.Count == vCount) mesh.SetUVs(0, uv0);
            if (uv1 != null && uv1.Count == vCount) mesh.SetUVs(1, uv1);
            if (col != null && col.Count == vCount) mesh.SetColors(col);
            mesh.SetTriangles(tri, 0, true);
        }
    }
}
