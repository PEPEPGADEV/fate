using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Clips a unit's enabled skinned and static meshes against a vertical world plane, emitting
    /// solid dark-crimson interior lining and seared cross-section caps so neither half turns hollow.
    /// </summary>
    static class MeshBisector
    {
        static Material capMat;
        static Material innerMat;
        static Vector3[] supportDirections;

        sealed class HalfBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(256);
            public readonly List<Vector3> Norms = new List<Vector3>(256);
            public readonly List<Vector2> Uvs = new List<Vector2>(256);
            public readonly List<int[]> SubTris = new List<int[]>(5);
            public readonly List<Material> SubMats = new List<Material>(5);
            public int TotalTris;

            public int AddVert(Vector3 v, Vector3 n, Vector2 uv)
            {
                int idx = Verts.Count;
                Verts.Add(v); Norms.Add(n); Uvs.Add(uv);
                return idx;
            }

            public void AppendInnerLining(Material mat)
            {
                if (mat == null || TotalTris <= 0) return;
                int origCount = Verts.Count;
                var innerTris = new List<int>(TotalTris);
                for (int i = 0; i < origCount; i++)
                {
                    Vector3 n = Norms[i];
                    Verts.Add(Verts[i] - n * 0.0025f);
                    Norms.Add(-n);
                    Uvs.Add(Uvs[i]);
                }
                for (int s = 0; s < SubTris.Count; s++)
                {
                    var src = SubTris[s];
                    for (int t = 0; t + 2 < src.Length; t += 3)
                    {
                        innerTris.Add(origCount + src[t]);
                        innerTris.Add(origCount + src[t + 2]);
                        innerTris.Add(origCount + src[t + 1]);
                    }
                }
                if (innerTris.Count > 0)
                {
                    SubTris.Add(innerTris.ToArray());
                    SubMats.Add(mat);
                    TotalTris += innerTris.Count;
                }
            }

            public Mesh Build(string name, out Material[] materials)
            {
                if (TotalTris <= 0 || Verts.Count < 3) { materials = null; return null; }
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                if (Verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(Verts);
                m.SetNormals(Norms);
                m.SetUVs(0, Uvs);
                m.subMeshCount = SubTris.Count;
                for (int s = 0; s < SubTris.Count; s++) m.SetTriangles(SubTris[s], s);
                m.RecalculateBounds();
                materials = SubMats.ToArray();
                return m;
            }
        }

        struct BakedData
        {
            public Renderer Rend;
            public Mesh SrcMesh;
            public Vector3[] WorldVerts;
            public Vector3[] WorldNorms;
            public Vector2[] Uvs;
        }

        static Shader ResolveLitShader() =>
            Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
            ?? Shader.Find("Sprites/Default");

        static Material EnsureCapMaterial()
        {
            if (capMat != null) return capMat;
            capMat = new Material(ResolveLitShader()) { name = "BisectionSearedCap", hideFlags = HideFlags.HideAndDontSave };
            capMat.SetColor("_BaseColor", new Color(0.24f, 0.02f, 0.03f, 1f));
            capMat.SetFloat("_Cull", 0f);
            capMat.SetFloat("_Smoothness", 0.58f);
            capMat.SetFloat("_Metallic", 0.05f);
            capMat.EnableKeyword("_EMISSION");
            capMat.SetColor("_EmissionColor", new Color(1.45f, 0.14f, 0.07f, 1f));
            return capMat;
        }

        static Material EnsureInnerMaterial()
        {
            if (innerMat != null) return innerMat;
            innerMat = new Material(ResolveLitShader()) { name = "BisectionInnerFlesh", hideFlags = HideFlags.HideAndDontSave };
            innerMat.SetColor("_BaseColor", new Color(0.15f, 0.015f, 0.02f, 1f));
            innerMat.SetFloat("_Smoothness", 0.35f);
            innerMat.EnableKeyword("_EMISSION");
            innerMat.SetColor("_EmissionColor", new Color(0.42f, 0.03f, 0.02f, 1f));
            return innerMat;
        }

        public static void DisposeAssets()
        {
            DestroyMat(ref capMat);
            DestroyMat(ref innerMat);
        }

        static void DestroyMat(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(mat);
            else UnityEngine.Object.DestroyImmediate(mat);
            mat = null;
        }

        public static Vector3[] ComputeSupportPoints(List<Mesh> meshes, Vector3 cutRight)
        {
            if (supportDirections == null)
            {
                var dirs = new List<Vector3>(26);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (x != 0 || y != 0 || z != 0) dirs.Add(new Vector3(x, y, z).normalized);
                supportDirections = dirs.ToArray();
            }

            var bestDots = new float[supportDirections.Length];
            var bestPts = new Vector3[supportDirections.Length];
            for (int d = 0; d < bestDots.Length; d++) bestDots[d] = float.NegativeInfinity;
            bool any = false;

            // Measure torso/limb vertices within +/-0.45 m of the cut plane so long held weapons/spears never float the corpse.
            for (int pass = 0; pass < 2 && !any; pass++)
            {
                bool bodyOnly = pass == 0;
                for (int m = 0; m < meshes.Count; m++)
                {
                    var verts = meshes[m]?.vertices;
                    if (verts == null || verts.Length == 0) continue;
                    int step = verts.Length > 2000 ? 3 : 1;
                    for (int i = 0; i < verts.Length; i += step)
                    {
                        Vector3 v = verts[i];
                        if (bodyOnly && (v.y < -0.05f || v.y > 1.85f || Mathf.Abs(Vector3.Dot(v, cutRight)) > 0.45f)) continue;
                        any = true;
                        for (int d = 0; d < supportDirections.Length; d++)
                        {
                            float dot = Vector3.Dot(v, supportDirections[d]);
                            if (dot > bestDots[d]) { bestDots[d] = dot; bestPts[d] = v; }
                        }
                    }
                }
            }
            return any ? bestPts : Array.Empty<Vector3>();
        }

        public static bool ExtractHalves(
            Renderer[] renderers,
            Renderer skipRenderer,
            ref Vector3 planeOrigin,
            Vector3 cutFwd,
            Vector3 cutRight,
            List<(Mesh mesh, Material[] mats)> leftParts,
            List<(Mesh mesh, Material[] mats)> rightParts)
        {
            leftParts.Clear();
            rightParts.Clear();
            if (renderers == null || renderers.Length == 0) return false;

            var baked = new Mesh { name = "TempBisectBake" };
            var cap = EnsureCapMaterial();
            var inner = EnsureInnerMaterial();
            var items = new List<BakedData>(renderers.Length);

            try
            {
                float torsoOffsetSum = 0f;
                int torsoVertCount = 0;
                float groundY = planeOrigin.y;

                for (int r = 0; r < renderers.Length; r++)
                {
                    var rend = renderers[r];
                    if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                    Mesh srcMesh = null;
                    Vector3[] worldVerts = null;
                    Vector3[] worldNorms = null;
                    Vector2[] uvs = null;

                    if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        srcMesh = smr.sharedMesh;
                        baked.Clear();
                        // Legacy BakeMesh already includes skeleton scale with useScale=false; transform via pos+rot only.
                        smr.BakeMesh(baked, false);
                        var bv = baked.vertices;
                        if (bv == null || bv.Length < 3) continue;
                        var bn = baked.normals;
                        uvs = srcMesh.uv;
                        bool hasN = bn != null && bn.Length == bv.Length;
                        Vector3 p = smr.transform.position;
                        Quaternion q = smr.transform.rotation;
                        worldVerts = new Vector3[bv.Length];
                        worldNorms = new Vector3[bv.Length];
                        for (int i = 0; i < bv.Length; i++)
                        {
                            worldVerts[i] = p + q * bv[i];
                            worldNorms[i] = hasN ? (q * bn[i]).normalized : Vector3.up;
                        }
                    }
                    else if (rend is MeshRenderer mr)
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        srcMesh = mf.sharedMesh;
                        var bv = srcMesh.vertices;
                        if (bv == null || bv.Length < 3) continue;
                        var bn = srcMesh.normals;
                        uvs = srcMesh.uv;
                        bool hasN = bn != null && bn.Length == bv.Length;
                        var tr = mr.transform;
                        worldVerts = new Vector3[bv.Length];
                        worldNorms = new Vector3[bv.Length];
                        for (int i = 0; i < bv.Length; i++)
                        {
                            worldVerts[i] = tr.TransformPoint(bv[i]);
                            worldNorms[i] = hasN ? tr.TransformDirection(bn[i]).normalized : Vector3.up;
                        }
                    }
                    else continue;

                    for (int i = 0; i < worldVerts.Length; i++)
                    {
                        float h = worldVerts[i].y - groundY;
                        if (h < 0.35f || h > 1.55f) continue;
                        float lat = Vector3.Dot(worldVerts[i] - planeOrigin, cutRight);
                        if (Mathf.Abs(lat) <= 0.45f) { torsoOffsetSum += lat; torsoVertCount++; }
                    }

                    items.Add(new BakedData { Rend = rend, SrcMesh = srcMesh, WorldVerts = worldVerts, WorldNorms = worldNorms, Uvs = uvs });
                }

                if (items.Count == 0) return false;
                if (torsoVertCount >= 16)
                    planeOrigin += cutRight * Mathf.Clamp(torsoOffsetSum / torsoVertCount, -0.25f, 0.25f);

                Vector3 origin = planeOrigin;
                for (int idx = 0; idx < items.Count; idx++)
                    ClipRendererItem(items[idx], origin, cutFwd, cutRight, cap, inner, leftParts, rightParts);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            return leftParts.Count > 0 || rightParts.Count > 0;
        }

        static void ClipRendererItem(
            BakedData it,
            Vector3 origin,
            Vector3 cutFwd,
            Vector3 cutRight,
            Material cap,
            Material inner,
            List<(Mesh mesh, Material[] mats)> leftParts,
            List<(Mesh mesh, Material[] mats)> rightParts)
        {
            var worldVerts = it.WorldVerts;
            var worldNorms = it.WorldNorms;
            var uvs = it.Uvs;
            bool hasUvs = uvs != null && uvs.Length == worldVerts.Length;

            var dists = new float[worldVerts.Length];
            for (int i = 0; i < worldVerts.Length; i++)
                dists[i] = Vector3.Dot(worldVerts[i] - origin, cutRight);

            var leftB = new HalfBuilder();
            var rightB = new HalfBuilder();
            var leftMap = new int[worldVerts.Length];
            var rightMap = new int[worldVerts.Length];
            for (int i = 0; i < worldVerts.Length; i++) leftMap[i] = rightMap[i] = -1;

            var cutSegs = new List<(Vector3 a, Vector3 b)>(64);
            var srcMats = it.Rend.sharedMaterials;
            int subCount = it.SrcMesh.subMeshCount;

            int MapOrig(HalfBuilder b, int[] map, int vIdx)
            {
                int m = map[vIdx];
                if (m >= 0) return m;
                m = b.AddVert(worldVerts[vIdx] - origin, worldNorms[vIdx], hasUvs ? uvs[vIdx] : Vector2.zero);
                map[vIdx] = m;
                return m;
            }

            for (int s = 0; s < subCount; s++)
            {
                var tris = it.SrcMesh.GetTriangles(s);
                var lTris = new List<int>(tris.Length / 2);
                var rTris = new List<int>(tris.Length / 2);

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    bool r0 = dists[i0] >= 0f, r1 = dists[i1] >= 0f, r2 = dists[i2] >= 0f;

                    if (r0 && r1 && r2)
                    {
                        rTris.Add(MapOrig(rightB, rightMap, i0));
                        rTris.Add(MapOrig(rightB, rightMap, i1));
                        rTris.Add(MapOrig(rightB, rightMap, i2));
                    }
                    else if (!r0 && !r1 && !r2)
                    {
                        lTris.Add(MapOrig(leftB, leftMap, i0));
                        lTris.Add(MapOrig(leftB, leftMap, i1));
                        lTris.Add(MapOrig(leftB, leftMap, i2));
                    }
                    else
                    {
                        int a, b, c;
                        bool aRight;
                        if (r0 != r1 && r0 != r2) { a = i0; b = i1; c = i2; aRight = r0; }
                        else if (r1 != r0 && r1 != r2) { a = i1; b = i2; c = i0; aRight = r1; }
                        else { a = i2; b = i0; c = i1; aRight = r2; }

                        float da = dists[a], db = dists[b], dc = dists[c];
                        float tab = Mathf.Clamp01(da / (da - db));
                        float tac = Mathf.Clamp01(da / (da - dc));

                        Vector3 pab = Vector3.Lerp(worldVerts[a], worldVerts[b], tab) - origin;
                        Vector3 pac = Vector3.Lerp(worldVerts[a], worldVerts[c], tac) - origin;
                        Vector3 nab = Vector3.Lerp(worldNorms[a], worldNorms[b], tab).normalized;
                        Vector3 nac = Vector3.Lerp(worldNorms[a], worldNorms[c], tac).normalized;
                        Vector2 uvab = hasUvs ? Vector2.Lerp(uvs[a], uvs[b], tab) : Vector2.zero;
                        Vector2 uvac = hasUvs ? Vector2.Lerp(uvs[a], uvs[c], tac) : Vector2.zero;

                        if (aRight)
                        {
                            int ra = MapOrig(rightB, rightMap, a);
                            int rab = rightB.AddVert(pab, nab, uvab);
                            int rac = rightB.AddVert(pac, nac, uvac);
                            rTris.Add(ra); rTris.Add(rab); rTris.Add(rac);

                            int lb = MapOrig(leftB, leftMap, b);
                            int lc = MapOrig(leftB, leftMap, c);
                            int lab = leftB.AddVert(pab, nab, uvab);
                            int lac = leftB.AddVert(pac, nac, uvac);
                            lTris.Add(lab); lTris.Add(lb); lTris.Add(lc);
                            lTris.Add(lab); lTris.Add(lc); lTris.Add(lac);
                        }
                        else
                        {
                            int la = MapOrig(leftB, leftMap, a);
                            int lab = leftB.AddVert(pab, nab, uvab);
                            int lac = leftB.AddVert(pac, nac, uvac);
                            lTris.Add(la); lTris.Add(lab); lTris.Add(lac);

                            int rb = MapOrig(rightB, rightMap, b);
                            int rc = MapOrig(rightB, rightMap, c);
                            int rab = rightB.AddVert(pab, nab, uvab);
                            int rac = rightB.AddVert(pac, nac, uvac);
                            rTris.Add(rab); rTris.Add(rb); rTris.Add(rc);
                            rTris.Add(rab); rTris.Add(rc); rTris.Add(rac);
                        }

                        if ((pab - pac).sqrMagnitude > 1e-7f) cutSegs.Add((pab, pac));
                    }
                }

                var mat = srcMats != null && s < srcMats.Length ? srcMats[s] : null;
                if (lTris.Count > 0) { leftB.SubTris.Add(lTris.ToArray()); leftB.SubMats.Add(mat); leftB.TotalTris += lTris.Count; }
                if (rTris.Count > 0) { rightB.SubTris.Add(rTris.ToArray()); rightB.SubMats.Add(mat); rightB.TotalTris += rTris.Count; }
            }

            // Solid dark-crimson interior lining prevents single-sided meshes (Cull Back) from turning transparent when cut open.
            leftB.AppendInnerLining(inner);
            rightB.AppendInnerLining(inner);

            if (cutSegs.Count >= 3 && cap != null)
                AppendCaps(cutSegs, cutFwd, cutRight, leftB, rightB, cap);

            var lMesh = leftB.Build($"BisectL_{it.Rend.name}", out var lMats);
            if (lMesh != null) leftParts.Add((lMesh, lMats));
            var rMesh = rightB.Build($"BisectR_{it.Rend.name}", out var rMats);
            if (rMesh != null) rightParts.Add((rMesh, rMats));
        }

        static void AppendCaps(List<(Vector3 a, Vector3 b)> segs, Vector3 cutFwd, Vector3 cutRight, HalfBuilder leftB, HalfBuilder rightB, Material cap)
        {
            const float invCell = 125f;
            var pts2D = new List<Vector2>(segs.Count);
            var pts3D = new List<Vector3>(segs.Count);
            var cellToIdx = new Dictionary<long, int>(segs.Count);
            var adj = new List<List<int>>(segs.Count);

            int GetNode(Vector3 p)
            {
                float u = Vector3.Dot(p, cutFwd), v = p.y;
                long key = ((long)Mathf.RoundToInt(u * invCell) << 32) ^ (uint)Mathf.RoundToInt(v * invCell);
                if (cellToIdx.TryGetValue(key, out int existing)) return existing;
                int id = pts2D.Count;
                cellToIdx[key] = id;
                pts2D.Add(new Vector2(u, v));
                pts3D.Add(p);
                adj.Add(new List<int>(4));
                return id;
            }

            for (int i = 0; i < segs.Count; i++)
            {
                int ia = GetNode(segs[i].a), ib = GetNode(segs[i].b);
                if (ia == ib) continue;
                if (!adj[ia].Contains(ib)) adj[ia].Add(ib);
                if (!adj[ib].Contains(ia)) adj[ib].Add(ia);
            }

            var openEnds = new List<int>(16);
            for (int i = 0; i < adj.Count; i++) if (adj[i].Count == 1) openEnds.Add(i);
            for (int i = 0; i < openEnds.Count; i++)
            {
                int a = openEnds[i];
                if (adj[a].Count != 1) continue;
                int best = -1;
                float bestD2 = 0.06f * 0.06f;
                for (int j = i + 1; j < openEnds.Count; j++)
                {
                    int b = openEnds[j];
                    if (adj[b].Count != 1 || adj[a][0] == b) continue;
                    float d2 = (pts2D[a] - pts2D[b]).sqrMagnitude;
                    if (d2 < bestD2) { bestD2 = d2; best = b; }
                }
                if (best >= 0) { adj[a].Add(best); adj[best].Add(a); }
            }

            var visitedEdge = new HashSet<long>();
            var lCapTris = new List<int>(128);
            var rCapTris = new List<int>(128);
            var loop = new List<int>(64);
            var inLoop = new Dictionary<int, int>(64);
            static long EdgeKey(int u, int v) => u < v ? ((long)u << 32) | (uint)v : ((long)v << 32) | (uint)u;

            for (int start = 0; start < adj.Count; start++)
            {
                for (int e = 0; e < adj[start].Count; e++)
                {
                    int next = adj[start][e];
                    if (!visitedEdge.Add(EdgeKey(start, next))) continue;
                    loop.Clear(); inLoop.Clear();
                    loop.Add(start); inLoop[start] = 0;
                    int prev = start, curr = next, closeAt = -1;

                    for (int guard = 0; guard < 1024; guard++)
                    {
                        if (inLoop.TryGetValue(curr, out int hitIdx)) { if (loop.Count - hitIdx >= 3) closeAt = hitIdx; break; }
                        inLoop[curr] = loop.Count;
                        loop.Add(curr);
                        int picked = -1;
                        var nbrs = adj[curr];
                        if (loop.Count >= 3 && nbrs.Contains(start) && !visitedEdge.Contains(EdgeKey(curr, start)))
                        { visitedEdge.Add(EdgeKey(curr, start)); closeAt = 0; break; }
                        for (int k = 0; k < nbrs.Count; k++)
                            if (nbrs[k] != prev && !visitedEdge.Contains(EdgeKey(curr, nbrs[k]))) { picked = nbrs[k]; break; }
                        if (picked < 0)
                        {
                            if (loop.Count >= 3 && (pts2D[curr] - pts2D[start]).sqrMagnitude <= 0.06f * 0.06f) closeAt = 0;
                            break;
                        }
                        visitedEdge.Add(EdgeKey(curr, picked));
                        prev = curr; curr = picked;
                    }

                    if (closeAt < 0) continue;
                    if (closeAt > 0) loop.RemoveRange(0, closeAt);
                    if (loop.Count < 3) continue;

                    var clean = new List<int>(loop.Count);
                    for (int i = 0; i < loop.Count; i++)
                        if (clean.Count == 0 || (pts2D[loop[i]] - pts2D[clean[clean.Count - 1]]).sqrMagnitude > 0.012f * 0.012f)
                            clean.Add(loop[i]);
                    if (clean.Count >= 3 && (pts2D[clean[0]] - pts2D[clean[clean.Count - 1]]).sqrMagnitude <= 0.012f * 0.012f)
                        clean.RemoveAt(clean.Count - 1);
                    if (clean.Count < 3 || clean.Count > 256) continue;

                    float area2 = 0f;
                    for (int i = 0; i < clean.Count; i++)
                    { Vector2 p0 = pts2D[clean[i]], p1 = pts2D[clean[(i + 1) % clean.Count]]; area2 += p0.x * p1.y - p1.x * p0.y; }
                    if (Mathf.Abs(area2) < 0.002f) continue;
                    if (area2 < 0f) clean.Reverse();

                    var earTris = TriangulateLoop2D(pts2D, clean);
                    if (earTris == null || earTris.Count < 3) continue;

                    int lBase = leftB.Verts.Count, rBase = rightB.Verts.Count;
                    for (int i = 0; i < clean.Count; i++)
                    {
                        Vector3 p3 = pts3D[clean[i]];
                        Vector2 uv = pts2D[clean[i]] * 0.5f;
                        leftB.AddVert(p3, cutRight, uv);
                        rightB.AddVert(p3, -cutRight, uv);
                    }

                    Vector3 v0 = pts3D[clean[earTris[0]]], v1 = pts3D[clean[earTris[1]]], v2 = pts3D[clean[earTris[2]]];
                    bool leftFlip = Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), cutRight) < 0f;

                    for (int t = 0; t + 2 < earTris.Count; t += 3)
                    {
                        int a = earTris[t], b = earTris[t + 1], c = earTris[t + 2];
                        if (!leftFlip)
                        {
                            lCapTris.Add(lBase + a); lCapTris.Add(lBase + b); lCapTris.Add(lBase + c);
                            rCapTris.Add(rBase + a); rCapTris.Add(rBase + c); rCapTris.Add(rBase + b);
                        }
                        else
                        {
                            lCapTris.Add(lBase + a); lCapTris.Add(lBase + c); lCapTris.Add(lBase + b);
                            rCapTris.Add(rBase + a); rCapTris.Add(rBase + b); rCapTris.Add(rBase + c);
                        }
                    }
                }
            }

            if (lCapTris.Count > 0) { leftB.SubTris.Add(lCapTris.ToArray()); leftB.SubMats.Add(cap); leftB.TotalTris += lCapTris.Count; }
            if (rCapTris.Count > 0) { rightB.SubTris.Add(rCapTris.ToArray()); rightB.SubMats.Add(cap); rightB.TotalTris += rCapTris.Count; }
        }

        static List<int> TriangulateLoop2D(List<Vector2> pts, List<int> ccwLoop)
        {
            int n = ccwLoop.Count;
            if (n < 3) return null;
            var rem = new List<int>(n);
            for (int i = 0; i < n; i++) rem.Add(i);
            var tris = new List<int>((n - 2) * 3);

            int safety = n * n + 8;
            while (rem.Count > 2 && safety-- > 0)
            {
                bool clipped = false;
                int m = rem.Count;
                for (int i = 0; i < m; i++)
                {
                    int iPrev = rem[(i + m - 1) % m], iCurr = rem[i], iNext = rem[(i + 1) % m];
                    Vector2 a = pts[ccwLoop[iPrev]], b = pts[ccwLoop[iCurr]], c = pts[ccwLoop[iNext]];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-6f) continue;

                    bool anyInside = false;
                    for (int k = 0; k < m; k++)
                    {
                        int rk = rem[k];
                        if (rk != iPrev && rk != iCurr && rk != iNext && PointInTri2D(pts[ccwLoop[rk]], a, b, c))
                        { anyInside = true; break; }
                    }
                    if (anyInside) continue;
                    tris.Add(iPrev); tris.Add(iCurr); tris.Add(iNext);
                    rem.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            return tris;
        }

        static bool PointInTri2D(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) >= -1e-6f
            && (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x) >= -1e-6f
            && (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x) >= -1e-6f;
    }
}
