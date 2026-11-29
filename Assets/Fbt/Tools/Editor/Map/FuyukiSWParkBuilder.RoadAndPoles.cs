// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiSWParkBuilder
    {
        internal struct MeshStamp
        {
            public Vector3[] Verts;
            public Vector3[] Norms;
            public Vector2[] UVs;
            public int[] Tris;

            public static MeshStamp ExtractSubmeshRegion(Mesh src, int subMesh, Vector3 pivot, Func<Vector3, Vector3, Vector3, bool> triFilter)
            {
                if (src == null || subMesh < 0 || subMesh >= src.subMeshCount) return default;
                var sv = src.vertices; var sn = src.normals; var suv = src.uv;
                var st = src.GetTriangles(subMesh);
                bool hasNorm = sn != null && sn.Length == sv.Length;
                bool hasUv = suv != null && suv.Length == sv.Length;
                var vOut = new List<Vector3>(); var nOut = new List<Vector3>();
                var uvOut = new List<Vector2>(); var tOut = new List<int>();
                var map = new Dictionary<int, int>();

                int MapVert(int idx)
                {
                    if (map.TryGetValue(idx, out int mapped)) return mapped;
                    mapped = vOut.Count; map[idx] = mapped;
                    vOut.Add(sv[idx] - pivot);
                    nOut.Add(hasNorm ? sn[idx] : Vector3.up);
                    uvOut.Add(hasUv ? suv[idx] : Vector2.zero);
                    return mapped;
                }

                for (int t = 0; t + 2 < st.Length; t += 3)
                {
                    Vector3 a = sv[st[t]], b = sv[st[t + 1]], c = sv[st[t + 2]];
                    if (!triFilter(a, b, c)) continue;
                    tOut.Add(MapVert(st[t])); tOut.Add(MapVert(st[t + 1])); tOut.Add(MapVert(st[t + 2]));
                }
                return new MeshStamp { Verts = vOut.ToArray(), Norms = nOut.ToArray(), UVs = uvOut.ToArray(), Tris = tOut.ToArray() };
            }

            public bool IsValid => Tris != null && Tris.Length >= 3;

            public void Stamp(MeshGen dst, Vector3 pos, float yawDeg, Vector3 scale, float tiltDegX = 0f)
            {
                if (!IsValid) return;
                Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, 0f);
                Vector3 invScale = new Vector3(
                    Mathf.Abs(scale.x) > 1e-4f ? 1f / scale.x : 1f,
                    Mathf.Abs(scale.y) > 1e-4f ? 1f / scale.y : 1f,
                    Mathf.Abs(scale.z) > 1e-4f ? 1f / scale.z : 1f);
                bool flipWinding = (scale.x * scale.y * scale.z) < 0f;

                for (int t = 0; t + 2 < Tris.Length; t += 3)
                {
                    int i0 = Tris[t], i1 = flipWinding ? Tris[t + 2] : Tris[t + 1], i2 = flipWinding ? Tris[t + 1] : Tris[t + 2];
                    dst.AddRawTri(
                        pos + rot * Vector3.Scale(Verts[i0], scale),
                        pos + rot * Vector3.Scale(Verts[i1], scale),
                        pos + rot * Vector3.Scale(Verts[i2], scale),
                        (rot * Vector3.Scale(Norms[i0], invScale)).normalized,
                        (rot * Vector3.Scale(Norms[i1], invScale)).normalized,
                        (rot * Vector3.Scale(Norms[i2], invScale)).normalized,
                        UVs[i0], UVs[i1], UVs[i2]);
                }
            }
        }

        internal struct LampTemplates
        {
            public MeshStamp Pole;
            public MeshStamp Plinth;
            public MeshStamp Globe;
        }

        internal static LampTemplates LoadNorthCanalLampTemplates()
        {
            var riverLib = LoadAssetMeshLookup(RiverMeshesPath);
            if (!riverLib.TryGetValue("River_m372", out var railMesh) || railMesh == null)
            {
                Debug.LogError("FuyukiSWParkBuilder: missing River_m372 in River_meshes.asset.");
                return default;
            }
            var pivot = new Vector3(8.970f, 1.370f, 70.392f);
            var pole = MeshStamp.ExtractSubmeshRegion(railMesh, 0, pivot, (a, b, c) =>
            {
                Vector3 mn = Vector3.Min(a, Vector3.Min(b, c)), mx = Vector3.Max(a, Vector3.Max(b, c));
                return mn.x >= 8.80f && mx.x <= 9.14f && mn.z >= 70.23f && mx.z <= 70.56f && mn.y >= 1.705f && (mx.z - mn.z) < 0.35f;
            });
            var plinth = MeshStamp.ExtractSubmeshRegion(railMesh, 1, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.70f && mid.x <= 9.20f && mid.z >= 70.15f && mid.z <= 70.65f;
            });
            var globe = MeshStamp.ExtractSubmeshRegion(railMesh, 2, pivot, (a, b, c) =>
            {
                Vector3 mid = (a + b + c) * (1f / 3f);
                return mid.x >= 8.80f && mid.x <= 9.15f && mid.z >= 70.20f && mid.z <= 70.58f;
            });
            if (!pole.IsValid || !plinth.IsValid || !globe.IsValid)
                Debug.LogError($"FuyukiSWParkBuilder: River_m372 lamp template incomplete (pole={pole.IsValid}, plinth={plinth.IsValid}, globe={globe.IsValid}).");
            return new LampTemplates { Pole = pole, Plinth = plinth, Globe = globe };
        }

        sealed class RoadMeshBuf
        {
            public readonly string Name;
            public readonly List<Vector3> Verts, Norms;
            public readonly List<Vector2> UVs, UV2s;
            public readonly List<Vector4> Tangs;
            public readonly List<Color> Colors;
            public readonly List<int>[] SubTris;
            readonly bool hasNorm, hasUv, hasTang, hasUv2, hasColor;

            public RoadMeshBuf(Mesh src, string newName)
            {
                Name = newName;
                Verts = new List<Vector3>(src.vertices);
                int n = Verts.Count;
                var sn = src.normals; hasNorm = sn != null && sn.Length == n; Norms = hasNorm ? new List<Vector3>(sn) : new List<Vector3>(n);
                var suv = src.uv; hasUv = suv != null && suv.Length == n; UVs = hasUv ? new List<Vector2>(suv) : new List<Vector2>(n);
                var st = src.tangents; hasTang = st != null && st.Length == n; Tangs = hasTang ? new List<Vector4>(st) : null;
                var suv2 = src.uv2; hasUv2 = suv2 != null && suv2.Length == n; UV2s = hasUv2 ? new List<Vector2>(suv2) : null;
                var sc = src.colors; hasColor = sc != null && sc.Length == n; Colors = hasColor ? new List<Color>(sc) : null;
                SubTris = new List<int>[src.subMeshCount];
                for (int s = 0; s < src.subMeshCount; s++) SubTris[s] = new List<int>(src.GetTriangles(s));
            }

            public readonly struct Plane2D
            {
                public readonly float Nx, Nz, D; // Nx*x + Nz*z + D >= 0 means INSIDE hole
                public Plane2D(float nx, float nz, float d) { Nx = nx; Nz = nz; D = d; }
                public float Eval(Vector3 v) => Nx * v.x + Nz * v.z + D;
            }

            struct ClipVert
            {
                public Vector3 P, N;
                public Vector2 UV, UV2;
                public Vector4 T;
                public Color C;
            }

            ClipVert ReadClipVert(int idx) => new ClipVert
            {
                P = Verts[idx],
                N = hasNorm ? Norms[idx] : Vector3.up,
                UV = hasUv ? UVs[idx] : Vector2.zero,
                UV2 = hasUv2 ? UV2s[idx] : Vector2.zero,
                T = hasTang ? Tangs[idx] : new Vector4(1f, 0f, 0f, 1f),
                C = hasColor ? Colors[idx] : Color.white,
            };

            static ClipVert LerpClipVert(in ClipVert a, in ClipVert b, float t) => new ClipVert
            {
                P = Vector3.Lerp(a.P, b.P, t),
                N = Vector3.Lerp(a.N, b.N, t).normalized,
                UV = Vector2.Lerp(a.UV, b.UV, t),
                UV2 = Vector2.Lerp(a.UV2, b.UV2, t),
                T = Vector4.Lerp(a.T, b.T, t),
                C = Color.Lerp(a.C, b.C, t),
            };

            int AddClipVert(in ClipVert v)
            {
                int idx = Verts.Count;
                Verts.Add(v.P);
                if (hasNorm) Norms.Add(v.N); if (hasUv) UVs.Add(v.UV);
                if (hasTang) Tangs.Add(v.T); if (hasUv2) UV2s.Add(v.UV2); if (hasColor) Colors.Add(v.C);
                return idx;
            }

            // Created by ChatGPT/Codex: Sutherland-Hodgman exact convex-hole subtraction with zero seam gaps.
            public void ClipOutsideConvex(Plane2D[] holePlanes)
            {
                var inside = new List<ClipVert>(8);
                var outside = new List<ClipVert>(8);
                var nextInside = new List<ClipVert>(8);

                void EmitFan(List<ClipVert> poly, List<int> dst)
                {
                    if (poly.Count < 3) return;
                    int i0 = AddClipVert(poly[0]);
                    for (int k = 1; k + 1 < poly.Count; k++)
                    {
                        dst.Add(i0); dst.Add(AddClipVert(poly[k])); dst.Add(AddClipVert(poly[k + 1]));
                    }
                }

                for (int s = 0; s < SubTris.Length; s++)
                {
                    var tris = SubTris[s];
                    int origCount = tris.Count;
                    var kept = new List<int>(origCount);

                    for (int t = 0; t + 2 < origCount; t += 3)
                    {
                        int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                        Vector3 a = Verts[i0], b = Verts[i1], c = Verts[i2];
                        bool strictlyOutsideAny = false;
                        for (int p = 0; p < holePlanes.Length; p++)
                        {
                            if (holePlanes[p].Eval(a) <= 1e-5f && holePlanes[p].Eval(b) <= 1e-5f && holePlanes[p].Eval(c) <= 1e-5f)
                            { strictlyOutsideAny = true; break; }
                        }
                        if (strictlyOutsideAny) { kept.Add(i0); kept.Add(i1); kept.Add(i2); continue; }

                        inside.Clear();
                        inside.Add(ReadClipVert(i0)); inside.Add(ReadClipVert(i1)); inside.Add(ReadClipVert(i2));

                        const float Eps = 1e-5f;
                        for (int p = 0; p < holePlanes.Length && inside.Count >= 3; p++)
                        {
                            var pl = holePlanes[p];
                            outside.Clear(); nextInside.Clear();
                            for (int k = 0; k < inside.Count; k++)
                            {
                                var cur = inside[k];
                                var nxt = inside[(k + 1) % inside.Count];
                                float dc = pl.Eval(cur.P), dn = pl.Eval(nxt.P);
                                if (dc > Eps) nextInside.Add(cur);
                                else if (dc < -Eps) outside.Add(cur);
                                else { nextInside.Add(cur); outside.Add(cur); }

                                if ((dc > Eps && dn < -Eps) || (dc < -Eps && dn > Eps))
                                {
                                    float f = Mathf.Clamp01(dc / (dc - dn));
                                    var inter = LerpClipVert(cur, nxt, f);
                                    nextInside.Add(inter);
                                    outside.Add(inter);
                                }
                            }
                            EmitFan(outside, kept);
                            inside.Clear();
                            inside.AddRange(nextInside);
                        }
                    }
                    SubTris[s] = kept;
                }
            }

            public List<Vector3> CollectRetainedVertsInBox(float minX, float maxX, float minZ, float maxZ)
            {
                var used = new HashSet<int>();
                for (int s = 0; s < SubTris.Length; s++)
                    foreach (int idx in SubTris[s]) used.Add(idx);
                var pts = new List<Vector3>();
                foreach (int idx in used)
                {
                    Vector3 v = Verts[idx];
                    if (v.x >= minX && v.x <= maxX && v.z >= minZ && v.z <= maxZ) pts.Add(v);
                }
                return pts;
            }

            int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
            {
                int idx = Verts.Count;
                Verts.Add(p);
                if (hasNorm) Norms.Add(n); if (hasUv) UVs.Add(uv);
                if (hasTang) Tangs.Add(new Vector4(1f, 0f, 0f, 1f));
                if (hasUv2) UV2s.Add(Vector2.zero); if (hasColor) Colors.Add(Color.white);
                return idx;
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Func<Vector3, Vector2> uvFn)
            {
                AddTri(a, b, c, normal, uvFn);
                AddTri(a, c, d, normal, uvFn);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Func<Vector3, Vector2> uvFn)
            {
                if (SubTris.Length == 0) return;
                int ia = AddVertex(a, normal, uvFn(a)), ib = AddVertex(b, normal, uvFn(b)), ic = AddVertex(c, normal, uvFn(c));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                { SubTris[0].Add(ia); SubTris[0].Add(ic); SubTris[0].Add(ib); }
                else { SubTris[0].Add(ia); SubTris[0].Add(ib); SubTris[0].Add(ic); }
            }

            public Mesh ToMesh()
            {
                var m = new Mesh { name = Name };
                if (Verts.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(Verts);
                if (hasNorm) m.SetNormals(Norms); if (hasUv) m.SetUVs(0, UVs);
                if (hasTang) m.SetTangents(Tangs); if (hasUv2) m.SetUVs(1, UV2s); if (hasColor) m.SetColors(Colors);
                m.subMeshCount = SubTris.Length;
                for (int s = 0; s < SubTris.Length; s++) m.SetTriangles(SubTris[s], s);
                m.RecalculateBounds();
                return m;
            }
        }

        internal static Dictionary<string, Mesh> BuildSWCorrectedRoadMeshes(List<Mesh> allMeshes)
        {
            var result = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var lib = LoadAssetMeshLookup(ArenaMeshesPath);
            if (!lib.TryGetValue("ArenaBase_m50", out var asphSrc) || !lib.TryGetValue("ArenaBase_m51", out var walkSrc)
                || !lib.TryGetValue("ArenaBase_m52", out var curbSrc) || !lib.TryGetValue("ArenaBase_m53", out var markSrc))
            {
                Debug.LogError("FuyukiSWParkBuilder: missing ArenaBase_m50..m53 road meshes in ArenaBase_meshes.asset.");
                return result;
            }

            var asph = new RoadMeshBuf(asphSrc, "m_road_asphalt_sw");
            var walk = new RoadMeshBuf(walkSrc, "m_road_walk_sw");
            var curb = new RoadMeshBuf(curbSrc, "m_road_curb_sw");
            var mark = new RoadMeshBuf(markSrc, "m_road_marking_sw");

            var crosswalkAsphPts = asph.CollectRetainedVertsInBox(-55.5f, -51.0f, -10.5f, -4.0f);
            static RoadMeshBuf.Plane2D[] RectPlanes(float minX, float maxX, float minZ, float maxZ) => new[]
            {
                new RoadMeshBuf.Plane2D(1f, 0f, -minX),
                new RoadMeshBuf.Plane2D(-1f, 0f, maxX),
                new RoadMeshBuf.Plane2D(0f, 1f, -minZ),
                new RoadMeshBuf.Plane2D(0f, -1f, maxZ),
            };
            var region1Planes = RectPlanes(-61.12f, -44.80f, -12.22f, -10.12f);
            var region2Planes = new[]
            {
                new RoadMeshBuf.Plane2D( 1f,  0f,  55.68f), // x >= -55.68 (exact 0.64m grid col)
                new RoadMeshBuf.Plane2D(-1f,  0f, -48.00f), // x <= -48.00 (exact 0.64m grid col, 0.55m west of NE crosswalk)
                new RoadMeshBuf.Plane2D( 0f,  1f,   4.48f), // z >= -4.48  (exact 0.64m grid row)
                new RoadMeshBuf.Plane2D( 0f, -1f,   3.20f), // z <=  3.20
                new RoadMeshBuf.Plane2D(-1f, -1f, -46.20f), // x + z <= -46.20 (perpendicular 45-deg cut, 0.62m SW of NE crosswalk)
            };
            var westCrosswalkClearPlanes = RectPlanes(-53.48f, -49.75f, -10.10f, -4.15f);

            foreach (var buf in new[] { asph, walk, curb, mark })
            {
                buf.ClipOutsideConvex(region1Planes);
                buf.ClipOutsideConvex(region2Planes);
            }
            mark.ClipOutsideConvex(westCrosswalkClearPlanes);

            BuildSouthCurbStraightening(asph, walk, curb, mark);
            BuildNWCorner135(asph, walk, curb, mark);
            BuildWestCrosswalk(mark, crosswalkAsphPts);

            foreach (var (key, buf) in new[] { ("m_road_asphalt", asph), ("m_road_walk", walk), ("m_road_curb", curb), ("m_road_marking", mark) })
            {
                var m = buf.ToMesh();
                result[key] = m;
                allMeshes.Add(m);
            }
            return result;
        }

        static Vector2 AsphUV(Vector3 p) => new Vector2(p.x / 0.64f, -p.z / 0.64f);
        static Vector2 CurbUV(Vector3 p) => new Vector2(p.x / 1.28f, -p.z / 1.28f);
        static Vector2 CurbSideUV(Vector3 p) => new Vector2((p.x + p.z) / 1.28f, p.y / 1.28f);
        static Vector2 WalkUV(Vector3 p) => new Vector2(p.x / 2.56f, -p.z / 2.56f);

        static float SouthCurbZ(float x)
        {
            if (x <= -61.12f) return -10.47f;
            if (x >= -59.52f) return -10.61f;
            return Mathf.Lerp(-10.47f, -10.61f, Mathf.SmoothStep(0f, 1f, (x + 61.12f) / 1.60f));
        }

        static void BuildSouthCurbStraightening(RoadMeshBuf asph, RoadMeshBuf walk, RoadMeshBuf curb, RoadMeshBuf mark)
        {
            const int nSeg = 32;
            const float xStart = -61.12f, xEnd = -44.80f;
            for (int i = 0; i < nSeg; i++)
            {
                float x0 = Mathf.Lerp(xStart, xEnd, i / (float)nSeg), x1 = Mathf.Lerp(xStart, xEnd, (i + 1) / (float)nSeg);
                float cz0 = SouthCurbZ(x0), cz1 = SouthCurbZ(x1);
                asph.AddQuad(new Vector3(x0, 2.60f, cz0), new Vector3(x0, 2.60f, -10.10f), new Vector3(x1, 2.60f, -10.10f), new Vector3(x1, 2.60f, cz1), Vector3.up, AsphUV);
                mark.AddQuad(new Vector3(x0, 2.61f, cz0 + 0.08f), new Vector3(x0, 2.61f, cz0 + 0.20f), new Vector3(x1, 2.61f, cz1 + 0.20f), new Vector3(x1, 2.61f, cz1 + 0.08f), Vector3.up, AsphUV);
                curb.AddQuad(new Vector3(x0, 2.60f, cz0), new Vector3(x0, 2.83f, cz0), new Vector3(x1, 2.83f, cz1), new Vector3(x1, 2.60f, cz1), Vector3.forward, CurbSideUV);
                curb.AddQuad(new Vector3(x0, 2.83f, cz0 - 0.16f), new Vector3(x0, 2.83f, cz0), new Vector3(x1, 2.83f, cz1), new Vector3(x1, 2.83f, cz1 - 0.16f), Vector3.up, CurbUV);
                walk.AddQuad(new Vector3(x0, 2.83f, -12.11f), new Vector3(x0, 2.83f, cz0 - 0.16f), new Vector3(x1, 2.83f, cz1 - 0.16f), new Vector3(x1, 2.83f, -12.11f), Vector3.up, WalkUV);

                if (x0 < -61.00f)
                {
                    float sx1 = Mathf.Min(x1, -61.00f);
                    curb.AddQuad(new Vector3(x0, 2.54f, -12.11f), new Vector3(sx1, 2.54f, -12.11f), new Vector3(sx1, 2.83f, -12.11f), new Vector3(x0, 2.83f, -12.11f), Vector3.back, CurbSideUV);
                }
                if (x1 > -46.80f)
                {
                    float sx0 = Mathf.Max(x0, -46.80f);
                    curb.AddQuad(new Vector3(sx0, 2.54f, -12.11f), new Vector3(x1, 2.54f, -12.11f), new Vector3(x1, 2.83f, -12.11f), new Vector3(sx0, 2.83f, -12.11f), Vector3.back, CurbSideUV);
                }
            }
        }

        static float EvalNWAsphaltY(float x) =>
            Mathf.Lerp(2.60f, 2.65f, Mathf.Clamp01((x + 54.40f) / 3.84f));

        static float EvalNWWalkY(float x, float z) =>
            (x + z > -46.80f) ? 2.876f : EvalNWAsphaltY(x) + 0.23f;

        static void BuildNWCorner135(RoadMeshBuf asph, RoadMeshBuf walk, RoadMeshBuf curb, RoadMeshBuf mark)
        {
            const int count = 25;
            var cPts = new Vector2[count];
            Vector2 p0 = new Vector2(-55.68f, -4.03f), p1 = new Vector2(-54.11f, -4.03f), p2 = new Vector2(-53.00f, -2.92f);
            for (int k = 0; k <= 16; k++)
            {
                float t = k / 16f, u = 1f - t;
                cPts[k] = u * u * p0 + 2f * u * t * p1 + t * t * p2;
            }
            for (int j = 1; j <= 8; j++)
                cPts[16 + j] = Vector2.Lerp(p2, new Vector2(-48.14f, 1.94f), j / 8f);

            var inwardLeftN = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                Vector2 tang = (k == 0 ? cPts[1] - cPts[0] : k == count - 1 ? cPts[k] - cPts[k - 1] : cPts[k + 1] - cPts[k - 1]).normalized;
                inwardLeftN[k] = new Vector2(-tang.y, tang.x);
            }

            var rPts = SamplePolylineByArcLength(new[]
            {
                new Vector2(-55.70f, -4.50f),
                new Vector2(-47.98f, -4.50f),
                new Vector2(-47.98f,  1.80f),
                new Vector2(-48.12f,  1.96f),
            }, count);

            var sPts = SamplePolylineByArcLength(new[]
            {
                new Vector2(-55.70f, -2.53f),
                new Vector2(-55.20f, -2.32f),
                new Vector2(-53.74f, -2.32f),
                new Vector2(-49.22f,  3.02f),
            }, count);

            var ciPts = new Vector2[count];
            var gutterPts = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                ciPts[k] = cPts[k] + inwardLeftN[k] * 0.1414f;
                gutterPts[k] = cPts[k] - inwardLeftN[k] * 0.14f;
            }

            cPts[0].x -= 0.02f; ciPts[0].x -= 0.02f; gutterPts[0].x -= 0.02f;
            cPts[count - 1] += new Vector2(0.015f, 0.015f);
            ciPts[count - 1] += new Vector2(0.015f, 0.015f);
            gutterPts[count - 1] += new Vector2(0.015f, 0.015f);

            var yC = new float[count]; var yR = new float[count]; var yCI = new float[count]; var yS = new float[count];
            for (int k = 0; k < count; k++)
            {
                yC[k] = EvalNWAsphaltY(cPts[k].x);
                yR[k] = EvalNWAsphaltY(rPts[k].x);
                yCI[k] = EvalNWWalkY(ciPts[k].x, ciPts[k].y);
                yS[k] = EvalNWWalkY(sPts[k].x, sPts[k].y);
            }

            for (int k = 0; k < count - 1; k++)
            {
                Vector3 cA = new Vector3(cPts[k].x, yC[k], cPts[k].y), cB = new Vector3(cPts[k + 1].x, yC[k + 1], cPts[k + 1].y);
                Vector3 rA = new Vector3(rPts[k].x, yR[k], rPts[k].y), rB = new Vector3(rPts[k + 1].x, yR[k + 1], rPts[k + 1].y);
                asph.AddQuad(cA, cB, rB, rA, Vector3.up, AsphUV);

                Vector3 gA = new Vector3(gutterPts[k].x, yC[k] + 0.012f, gutterPts[k].y), gB = new Vector3(gutterPts[k + 1].x, yC[k + 1] + 0.012f, gutterPts[k + 1].y);
                mark.AddQuad(new Vector3(cPts[k].x, yC[k] + 0.012f, cPts[k].y), new Vector3(cPts[k + 1].x, yC[k + 1] + 0.012f, cPts[k + 1].y), gB, gA, Vector3.up, AsphUV);

                Vector3 ctA = new Vector3(cPts[k].x, yCI[k], cPts[k].y), ctB = new Vector3(cPts[k + 1].x, yCI[k + 1], cPts[k + 1].y);
                Vector3 cbA = new Vector3(cPts[k].x, 2.56f, cPts[k].y), cbB = new Vector3(cPts[k + 1].x, 2.56f, cPts[k + 1].y);
                Vector3 ciA = new Vector3(ciPts[k].x, yCI[k], ciPts[k].y), ciB = new Vector3(ciPts[k + 1].x, yCI[k + 1], ciPts[k + 1].y);
                curb.AddQuad(cbA, ctA, ctB, cbB, new Vector3(-inwardLeftN[k].x, 0f, -inwardLeftN[k].y), CurbSideUV);
                curb.AddQuad(ciA, ciB, ctB, ctA, Vector3.up, CurbUV);

                Vector3 sTopA = new Vector3(sPts[k].x, yS[k], sPts[k].y), sTopB = new Vector3(sPts[k + 1].x, yS[k + 1], sPts[k + 1].y);
                Vector3 sBotA = new Vector3(sPts[k].x, 2.60f, sPts[k].y), sBotB = new Vector3(sPts[k + 1].x, 2.60f, sPts[k + 1].y);
                walk.AddQuad(sTopA, sTopB, ciB, ciA, Vector3.up, WalkUV);
                curb.AddQuad(sBotB, sTopB, sTopA, sBotA, new Vector3(inwardLeftN[k].x, 0f, inwardLeftN[k].y), CurbSideUV);
            }
        }

        static void BuildWestCrosswalk(RoadMeshBuf mark, List<Vector3> asphPts)
        {
            const float x0 = -53.30f, x1 = -52.00f, halfW = 0.20f;
            float y = EvalNWAsphaltY((x0 + x1) * 0.5f) + 0.012f;
            foreach (float cz in new[] { -9.60f, -8.68f, -7.76f, -6.84f, -5.92f, -5.00f })
                mark.AddQuad(new Vector3(x0, y, cz - halfW), new Vector3(x0, y, cz + halfW), new Vector3(x1, y, cz + halfW), new Vector3(x1, y, cz - halfW), Vector3.up, AsphUV);
        }

        static Vector2[] SamplePolylineByArcLength(Vector2[] pts, int count)
        {
            var cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++) cum[i] = cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            float total = Mathf.Max(1e-5f, cum[pts.Length - 1]);
            var outPts = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                float target = total * (k / (float)(count - 1));
                int seg = 0;
                while (seg < pts.Length - 2 && cum[seg + 1] < target) seg++;
                float t = Mathf.Clamp01((target - cum[seg]) / Mathf.Max(1e-5f, cum[seg + 1] - cum[seg]));
                outPts[k] = Vector2.Lerp(pts[seg], pts[seg + 1], t);
            }
            return outPts;
        }

        static float SampleNearestY(List<Vector3> pts, float x, float z, float fallback, float maxDist)
        {
            float bestD2 = maxDist * maxDist, bestY = fallback;
            bool found = false;
            for (int i = 0; i < pts.Count; i++)
            {
                float dx = pts[i].x - x, dz = pts[i].z - z, d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; bestY = pts[i].y; found = true; }
            }
            return found ? bestY : fallback;
        }

        static float SampleIDWY(List<Vector3> pts, float x, float z, float fallback, float radius)
        {
            float r2 = radius * radius, wSum = 0f, ySum = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                float dx = pts[i].x - x, dz = pts[i].z - z, d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                float w = 1f / (d2 + 0.01f);
                wSum += w; ySum += w * pts[i].y;
            }
            return wSum > 0f ? ySum / wSum : fallback;
        }

        internal static Mesh BuildSWConnectedPolesAndWires(List<Mesh> allMeshes)
        {
            var lib = LoadAssetMeshLookup(CityDressMeshesPath);
            if (!lib.TryGetValue("CityDress_m373", out var src) || src == null)
            {
                Debug.LogError("FuyukiSWParkBuilder: missing CityDress_m373 in CityDress_meshes.asset.");
                return null;
            }

            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = "poles_and_wires_sw";

            var verts = new List<Vector3>(mesh.vertices);
            int origCount = verts.Count;
            var sn = mesh.normals; bool hasNorm = sn != null && sn.Length == origCount; var norms = hasNorm ? new List<Vector3>(sn) : new List<Vector3>(origCount);
            var suv = mesh.uv; bool hasUv = suv != null && suv.Length == origCount; var uvs = hasUv ? new List<Vector2>(suv) : new List<Vector2>(origCount);
            var st = mesh.tangents; bool hasTang = st != null && st.Length == origCount; var tangs = hasTang ? new List<Vector4>(st) : null;
            var suv2 = mesh.uv2; bool hasUv2 = suv2 != null && suv2.Length == origCount; var uv2s = hasUv2 ? new List<Vector2>(suv2) : null;
            var sc = mesh.colors; bool hasColor = sc != null && sc.Length == origCount; var colors = hasColor ? new List<Color>(sc) : null;

            var subTris = new List<int>[mesh.subMeshCount];
            for (int s = 0; s < mesh.subMeshCount; s++) subTris[s] = new List<int>(mesh.GetTriangles(s));

            int AppendClonedVert(int srcIdx, Vector3 pos)
            {
                int idx = verts.Count; verts.Add(pos);
                if (hasNorm) norms.Add(norms[srcIdx]); if (hasUv) uvs.Add(uvs[srcIdx]);
                if (hasTang) tangs.Add(tangs[srcIdx]); if (hasUv2) uv2s.Add(uv2s[srcIdx]); if (hasColor) colors.Add(colors[srcIdx]);
                return idx;
            }

            var srcPolePivot = new Vector3(-38.36f, 0f, -11.83f);
            var dstPolePivot = new Vector3(-53.90f, 0f, -11.83f);
            foreach (int sm in new[] { 0, 1, 2, 3, 4 })
            {
                if (sm >= subTris.Length) continue;
                var tris = subTris[sm];
                int origTriCount = tris.Count;
                var map = new Dictionary<int, int>();
                for (int t = 0; t + 2 < origTriCount; t += 3)
                {
                    Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) * (1f / 3f);
                    if (c.x < -38.90f || c.x > -37.80f || c.z < -12.40f || c.z > -11.20f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        if (!map.TryGetValue(vi, out int ni)) { ni = AppendClonedVert(vi, (verts[vi] - srcPolePivot) + dstPolePivot); map[vi] = ni; }
                        tris.Add(ni);
                    }
                }
            }

            if (subTris.Length > 7)
            {
                var tris7 = subTris[7];
                void AddWire(Vector3 a, Vector3 b, float sag)
                {
                    int before = verts.Count;
                    AppendCatenaryWire(verts, norms, uvs, tris7, a, b, sag);
                    for (int i = before; i < verts.Count; i++)
                    {
                        if (hasTang) tangs.Add(new Vector4(1f, 0f, 0f, 1f));
                        if (hasUv2) uv2s.Add(Vector2.zero);
                        if (hasColor) colors.Add(Color.white);
                    }
                }

                Vector2 s1A = new Vector2(-51.82f, -0.94f), s1B = new Vector2(-43.09f, 7.78f);
                Vector2 s1Dir = (s1B - s1A).normalized, s1Perp = new Vector2(-s1Dir.y, s1Dir.x);
                foreach (float off in new[] { -0.26f, 0f, 0.26f })
                {
                    Vector2 o = s1Perp * off;
                    AddWire(new Vector3(s1A.x + o.x, 6.93f, s1A.y + o.y), new Vector3(s1B.x + o.x, 6.93f, s1B.y + o.y), 0.42f);
                }
                Vector2 s1Low = s1Perp * 0.18f;
                AddWire(new Vector3(s1A.x + s1Low.x, 5.56f, s1A.y + s1Low.y), new Vector3(s1B.x + s1Low.x, 5.52f, s1B.y + s1Low.y), 0.22f);

                foreach (float zOff in new[] { -0.26f, 0f, 0.26f })
                    AddWire(new Vector3(-44.61f, 6.93f, -11.83f + zOff), new Vector3(-53.90f, 6.93f, -11.83f + zOff), 0.38f);
                AddWire(new Vector3(-44.61f, 5.52f, -11.83f + 0.26f), new Vector3(-53.90f, 5.52f, -11.83f + 0.26f), 0.20f);

                foreach (float zOff in new[] { -0.26f, 0f, 0.26f })
                    AddWire(new Vector3(-53.90f, 6.93f, -11.83f + zOff), new Vector3(-63.24f, 6.93f, -11.18f + zOff), 0.38f);
                AddWire(new Vector3(-53.90f, 5.52f, -11.83f + 0.26f), new Vector3(-63.24f, 5.52f, -11.18f + 0.26f), 0.20f);
            }

            if (verts.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            if (hasNorm) mesh.SetNormals(norms); if (hasUv) mesh.SetUVs(0, uvs);
            if (hasTang) mesh.SetTangents(tangs); if (hasUv2) mesh.SetUVs(1, uv2s); if (hasColor) mesh.SetColors(colors);
            for (int s = 0; s < subTris.Length; s++) mesh.SetTriangles(subTris[s], s);
            mesh.RecalculateBounds();
            allMeshes.Add(mesh);
            return mesh;
        }

        static void AppendCatenaryWire(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris7, Vector3 p0, Vector3 p1, float sag, float radius = 0.011f, int segs = 12)
        {
            const int sides = 3;
            var centers = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                centers[i] = Vector3.Lerp(p0, p1, t) - Vector3.up * (4f * sag * t * (1f - t));
            }

            int baseVert = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                Vector3 dir = (centers[Mathf.Min(i + 1, segs)] - centers[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 u = Vector3.Cross(Vector3.up, dir);
                if (u.sqrMagnitude < 1e-5f) u = Vector3.right;
                u.Normalize();
                Vector3 v = Vector3.Cross(dir, u).normalized;
                float uCoord = (i / (float)segs) * 4f;
                for (int k = 0; k < sides; k++)
                {
                    float a = k * (Mathf.PI * 2f / sides);
                    Vector3 n = (u * Mathf.Cos(a) + v * Mathf.Sin(a)).normalized;
                    verts.Add(centers[i] + n * radius);
                    norms.Add(n);
                    uvs.Add(new Vector2(uCoord, k / (float)sides));
                }
            }

            void AddOrientedTri(int ia, int ib, int ic, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(verts[ib] - verts[ia], verts[ic] - verts[ia]), n) < 0f)
                { tris7.Add(ia); tris7.Add(ic); tris7.Add(ib); }
                else { tris7.Add(ia); tris7.Add(ib); tris7.Add(ic); }
            }

            for (int i = 0; i < segs; i++)
            {
                int r0 = baseVert + i * sides, r1 = baseVert + (i + 1) * sides;
                for (int k = 0; k < sides; k++)
                {
                    int kn = (k + 1) % sides;
                    Vector3 n = ((norms[r0 + k] + norms[r0 + kn]) * 0.5f).normalized;
                    AddOrientedTri(r0 + k, r1 + k, r1 + kn, n);
                    AddOrientedTri(r0 + k, r1 + kn, r0 + kn, n);
                }
            }
            AddOrientedTri(baseVert, baseVert + 2, baseVert + 1, -(centers[1] - centers[0]).normalized);
            int lastRing = baseVert + segs * sides;
            AddOrientedTri(lastRing, lastRing + 1, lastRing + 2, (centers[segs] - centers[segs - 1]).normalized);
        }
    }
}
