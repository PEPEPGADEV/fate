using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    internal enum TreeBarkLodMode
    {
        Full,
        ArenaTrimTwigs,
        OutskirtsTrunkAndLowerLimbs,
    }

    /// <summary>
    /// Deterministic tree-bake geometry helper for <see cref="FuyukiMapOptimizer"/>:
    /// 1. Prunes fine hidden canopy twigs (and upper buried outskirts limbs) from procedural multi-component
    ///    bark meshes while leaving pristine source .asset meshes completely untouched.
    /// 2. Synthesizes lightweight opaque shadow-proxy silhouettes (trunk + fitted conifer cone or multi-lobe
    ///    broadleaf icosphere crown) per unique tree mesh so Arena tree shadows avoid alpha-tested leaf cards.
    /// </summary>
    internal static class FuyukiTreeBakeHelper
    {
        sealed class ShadowTemplate
        {
            public Vector3[] Pos;
            public Vector3[] Nrm;
            public int[] Tris;
        }

        const float Phi = 1.61803398875f;
        static readonly Vector3[] UnitIcoVerts = BuildUnitIcoVerts();
        static readonly int[] UnitIcoTris =
        {
            0, 11, 5,  0, 5, 1,   0, 1, 7,   0, 7, 10,  0, 10, 11,
            1, 5, 9,   5, 11, 4,  11, 10, 2, 10, 7, 6,  7, 1, 8,
            3, 9, 4,   3, 4, 2,   3, 2, 6,   3, 6, 8,   3, 8, 9,
            4, 9, 5,   2, 4, 11,  6, 2, 10,  8, 6, 7,   9, 8, 1,
        };

        static Vector3[] BuildUnitIcoVerts()
        {
            var raw = new[]
            {
                new Vector3(-1f,  Phi, 0f), new Vector3( 1f,  Phi, 0f), new Vector3(-1f, -Phi, 0f), new Vector3( 1f, -Phi, 0f),
                new Vector3(0f, -1f,  Phi), new Vector3(0f,  1f,  Phi), new Vector3(0f, -1f, -Phi), new Vector3(0f,  1f, -Phi),
                new Vector3( Phi, 0f, -1f), new Vector3( Phi, 0f,  1f), new Vector3(-Phi, 0f, -1f), new Vector3(-Phi, 0f,  1f),
            };
            for (int i = 0; i < raw.Length; i++) raw[i] = raw[i].normalized;
            return raw;
        }

        public static int[] GetPrunedBarkTriangles(
            Mesh mesh,
            int barkSubmesh,
            TreeBarkLodMode mode,
            Dictionary<(Mesh mesh, int sub, TreeBarkLodMode mode), int[]> cache)
        {
            var key = (mesh, barkSubmesh, mode);
            if (cache != null && cache.TryGetValue(key, out var cached))
                return cached;

            var tris = mesh.GetTriangles(barkSubmesh);
            if (mode == TreeBarkLodMode.Full || tris.Length / 3 <= 150)
            {
                if (cache != null) cache[key] = tris;
                return tris;
            }

            var verts = mesh.vertices;
            var posToId = new Dictionary<long, int>(verts.Length);
            var parent = new List<int>(verts.Length);

            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }

            int GetPosId(Vector3 v)
            {
                long kx = (long)(Mathf.RoundToInt(v.x * 1000f) + 500000);
                long ky = (long)(Mathf.RoundToInt(v.y * 1000f) + 500000);
                long kz = (long)(Mathf.RoundToInt(v.z * 1000f) + 500000);
                long k = (kx << 40) ^ (ky << 20) ^ kz;
                if (!posToId.TryGetValue(k, out int id))
                {
                    id = parent.Count;
                    parent.Add(id);
                    posToId[k] = id;
                }
                return id;
            }

            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = Find(GetPosId(verts[tris[i]]));
                int b = Find(GetPosId(verts[tris[i + 1]]));
                int c = Find(GetPosId(verts[tris[i + 2]]));
                if (a != b) parent[a] = b;
                a = Find(b);
                if (a != c) parent[a] = c;
            }

            var compTriCount = new Dictionary<int, int>();
            var compMinY = new Dictionary<int, float>();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int root = Find(GetPosId(verts[tris[i]]));
                compTriCount.TryGetValue(root, out int tc);
                compTriCount[root] = tc + 1;

                float y0 = verts[tris[i]].y;
                float y1 = verts[tris[i + 1]].y;
                float y2 = verts[tris[i + 2]].y;
                float minY = Mathf.Min(y0, Mathf.Min(y1, y2));
                if (!compMinY.TryGetValue(root, out float prevY) || minY < prevY)
                    compMinY[root] = minY;
            }

            // Identify main trunk: lowest-Y component (tie-break by highest triangle count).
            int trunkRoot = -1;
            float bestMinY = float.MaxValue;
            int bestTris = -1;
            foreach (var kv in compTriCount)
            {
                float cy = compMinY[kv.Key];
                if (cy < bestMinY - 0.05f || (Mathf.Abs(cy - bestMinY) <= 0.05f && kv.Value > bestTris))
                {
                    bestMinY = cy;
                    bestTris = kv.Value;
                    trunkRoot = kv.Key;
                }
            }

            // Determine foliage floor Y from non-bark submeshes (skipping falling petals custom0.w > 0.5).
            float leafMinY = ComputeCanopyLeafMinY(mesh, barkSubmesh);

            var keepComps = new HashSet<int>();
            var partialLimbComps = new HashSet<int>();

            if (mode == TreeBarkLodMode.ArenaTrimTwigs)
            {
                int majorCount = 0;
                foreach (var kv in compTriCount)
                    if (kv.Value >= 48) majorCount++;

                if (majorCount >= 2)
                {
                    // Broadleaf trees (trunk + primary limbs >= 48 tris); drop fine hidden canopy twigs (12t / 32t).
                    foreach (var kv in compTriCount)
                        if (kv.Key == trunkRoot || kv.Value >= 48) keepComps.Add(kv.Key);
                }
                else
                {
                    // Conifer trees (1 tall trunk + many small radial spokes): keep trunk + every 2nd spoke by height.
                    keepComps.Add(trunkRoot);
                    var spokes = new List<(int id, float minY)>();
                    foreach (var kv in compTriCount)
                        if (kv.Key != trunkRoot) spokes.Add((kv.Key, compMinY[kv.Key]));
                    spokes.Sort((a, b) =>
                    {
                        int c = a.minY.CompareTo(b.minY);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    for (int i = 0; i < spokes.Count; i += 2)
                        keepComps.Add(spokes[i].id);
                }
            }
            else if (mode == TreeBarkLodMode.OutskirtsTrunkAndLowerLimbs)
            {
                // Outskirts high-poly trees: keep full trunk + lower visible Y-fork of primary limbs below canopy.
                keepComps.Add(trunkRoot);
                foreach (var kv in compTriCount)
                {
                    if (kv.Key != trunkRoot && kv.Value >= 40)
                        partialLimbComps.Add(kv.Key);
                }
            }

            float limbCutY = leafMinY < float.MaxValue * 0.5f ? leafMinY + 0.15f : float.MaxValue;
            var filtered = new List<int>(tris.Length / 2);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int root = Find(GetPosId(verts[tris[i]]));
                if (keepComps.Contains(root))
                {
                    filtered.Add(tris[i]);
                    filtered.Add(tris[i + 1]);
                    filtered.Add(tris[i + 2]);
                }
                else if (partialLimbComps.Contains(root))
                {
                    float minTriY = Mathf.Min(verts[tris[i]].y, Mathf.Min(verts[tris[i + 1]].y, verts[tris[i + 2]].y));
                    if (minTriY <= limbCutY)
                    {
                        filtered.Add(tris[i]);
                        filtered.Add(tris[i + 1]);
                        filtered.Add(tris[i + 2]);
                    }
                }
            }

            var result = filtered.Count > 0 ? filtered.ToArray() : tris;
            if (cache != null) cache[key] = result;
            return result;
        }

        public static void AppendTreeShadowProxy(
            Mesh mesh,
            Material[] mats,
            Matrix4x4 xf,
            List<Vector3> outPos,
            List<Vector3> outNrm,
            List<int> outTris,
            Dictionary<Mesh, object> templateCache)
        {
            if (mesh == null) return;
            ShadowTemplate tmpl = null;
            if (templateCache != null && templateCache.TryGetValue(mesh, out var obj))
            {
                tmpl = obj as ShadowTemplate;
            }
            else
            {
                tmpl = BuildShadowTemplate(mesh, mats);
                if (templateCache != null) templateCache[mesh] = tmpl;
            }
            if (tmpl == null || tmpl.Pos.Length == 0) return;

            bool flipWinding = xf.determinant < 0f;
            int vBase = outPos.Count;
            for (int i = 0; i < tmpl.Pos.Length; i++)
            {
                outPos.Add(xf.MultiplyPoint3x4(tmpl.Pos[i]));
                Vector3 wn = xf.MultiplyVector(tmpl.Nrm[i]);
                outNrm.Add(wn.sqrMagnitude > 1e-8f ? wn.normalized : Vector3.up);
            }
            for (int i = 0; i + 2 < tmpl.Tris.Length; i += 3)
            {
                if (flipWinding)
                {
                    outTris.Add(vBase + tmpl.Tris[i]);
                    outTris.Add(vBase + tmpl.Tris[i + 2]);
                    outTris.Add(vBase + tmpl.Tris[i + 1]);
                }
                else
                {
                    outTris.Add(vBase + tmpl.Tris[i]);
                    outTris.Add(vBase + tmpl.Tris[i + 1]);
                    outTris.Add(vBase + tmpl.Tris[i + 2]);
                }
            }
        }

        static float ComputeCanopyLeafMinY(Mesh mesh, int barkSubmesh)
        {
            var verts = mesh.vertices;
            var uv2 = new List<Vector4>();
            mesh.GetUVs(2, uv2);
            bool hasUv2 = uv2.Count == verts.Length;

            float minY = float.MaxValue;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (s == barkSubmesh) continue;
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++)
                {
                    int vi = tris[i];
                    if (hasUv2 && uv2[vi].w > 0.5f) continue;
                    float y = verts[vi].y;
                    if (y < minY) minY = y;
                }
            }
            return minY;
        }

        static ShadowTemplate BuildShadowTemplate(Mesh mesh, Material[] mats)
        {
            var verts = mesh.vertices;
            var uv1 = mesh.uv2;
            var uv2 = new List<Vector4>();
            mesh.GetUVs(2, uv2);
            bool hasUv1 = uv1 != null && uv1.Length == verts.Length;
            bool hasUv2 = uv2.Count == verts.Length;

            float barkMinY = float.MaxValue, barkMaxY = float.MinValue;
            var barkVerts = new List<Vector3>(256);
            var leafCards = new List<(Vector3 pos, float halfSize)>(128);
            var seenLeaf = new HashSet<long>();

            int subCount = Mathf.Min(mesh.subMeshCount, mats != null ? mats.Length : mesh.subMeshCount);
            for (int s = 0; s < subCount; s++)
            {
                bool isLeaf = mats != null && s < mats.Length && mats[s] != null && mats[s].shader != null
                    && mats[s].shader.name == "Fbt/Map/FuyukiLeaf";
                var tris = mesh.GetTriangles(s);
                if (isLeaf)
                {
                    for (int i = 0; i < tris.Length; i++)
                    {
                        int vi = tris[i];
                        if (hasUv2 && uv2[vi].w > 0.5f) continue; // skip falling petals
                        Vector3 p = verts[vi];
                        long key = ((long)(Mathf.RoundToInt(p.x * 200f) + 100000) << 40)
                            ^ ((long)(Mathf.RoundToInt(p.y * 200f) + 100000) << 20)
                            ^ (long)(Mathf.RoundToInt(p.z * 200f) + 100000);
                        if (!seenLeaf.Add(key)) continue;
                        float hs = hasUv1 ? Mathf.Max(Mathf.Abs(uv1[vi].x), Mathf.Abs(uv1[vi].y)) : 0.25f;
                        leafCards.Add((p, Mathf.Clamp(hs, 0.08f, 0.85f)));
                    }
                }
                else
                {
                    for (int i = 0; i < tris.Length; i++)
                    {
                        Vector3 p = verts[tris[i]];
                        if (p.y < barkMinY) barkMinY = p.y;
                        if (p.y > barkMaxY) barkMaxY = p.y;
                        barkVerts.Add(p);
                    }
                }
            }

            var pos = new List<Vector3>(96);
            var nrm = new List<Vector3>(96);
            var trisOut = new List<int>(256);

            if (leafCards.Count == 0)
            {
                if (barkMinY < barkMaxY)
                    AddTaperedPrism(pos, nrm, trisOut, 0f, 0f, barkMinY, barkMaxY, 0.18f, 0.10f, 6);
                return new ShadowTemplate { Pos = pos.ToArray(), Nrm = nrm.ToArray(), Tris = trisOut.ToArray() };
            }

            Vector3 centroid = Vector3.zero;
            float leafMinY = float.MaxValue, leafMaxY = float.MinValue;
            float avgHalfSize = 0f;
            for (int i = 0; i < leafCards.Count; i++)
            {
                var c = leafCards[i];
                centroid += c.pos;
                if (c.pos.y < leafMinY) leafMinY = c.pos.y;
                if (c.pos.y > leafMaxY) leafMaxY = c.pos.y;
                avgHalfSize += c.halfSize;
            }
            centroid /= leafCards.Count;
            avgHalfSize /= leafCards.Count;

            float maxR = 0f;
            for (int i = 0; i < leafCards.Count; i++)
            {
                var c = leafCards[i];
                float dx = c.pos.x - centroid.x, dz = c.pos.z - centroid.z;
                float r = Mathf.Sqrt(dx * dx + dz * dz) + c.halfSize * 0.55f;
                if (r > maxR) maxR = r;
            }
            float canopyHeight = Mathf.Max(0.35f, (leafMaxY - leafMinY) + avgHalfSize * 0.8f);

            // Trunk cylinder up into the bottom of the canopy.
            float trunkBotY = barkMinY < float.MaxValue * 0.5f ? barkMinY : 0f;
            float trunkTopY = Mathf.Max(trunkBotY + 0.3f, leafMinY + 0.25f);
            float trunkR = EstimateTrunkRadius(barkVerts, trunkBotY, leafMinY);
            AddTaperedPrism(pos, nrm, trisOut, 0f, 0f, trunkBotY, trunkTopY, trunkR, trunkR * 0.72f, 6);

            if (canopyHeight > maxR * 1.65f)
            {
                // Tall conifer / cypress spire: 2-tier tapered 7-sided cone fitted to leaf height & lower-skirt radius.
                float baseY = Mathf.Max(trunkBotY + 0.2f, leafMinY - avgHalfSize * 0.25f);
                float topY = leafMaxY + avgHalfSize * 0.35f;
                float midY = Mathf.Lerp(baseY, topY, 0.45f);
                float rBase = Mathf.Max(0.25f, maxR * 0.84f);
                float rMid = rBase * 0.58f;
                AddTwoTierCone(pos, nrm, trisOut, centroid.x, centroid.z, baseY, midY, topY, rBase, rMid, 7);
            }
            else
            {
                // Broadleaf / sakura crown: central icosphere + up to 4 azimuthal quadrant icospheres fitted to leaf clusters.
                float midY = 0.5f * (leafMinY + leafMaxY);
                float halfH = Mathf.Max(0.28f, 0.5f * (leafMaxY - leafMinY) + avgHalfSize * 0.30f);
                // Slightly recessed (~0.80x) so outer sunlit crown cards don't self-shadow harshly while casting a full ground shadow.
                AddEllipsoidIco(pos, nrm, trisOut, new Vector3(centroid.x, midY, centroid.z),
                    new Vector3(maxR * 0.62f, halfH * 0.84f, maxR * 0.62f));

                var qSum = new Vector3[4];
                var qCount = new int[4];
                for (int i = 0; i < leafCards.Count; i++)
                {
                    var p = leafCards[i].pos;
                    int q = (p.x >= centroid.x ? 1 : 0) | (p.z >= centroid.z ? 2 : 0);
                    qSum[q] += p;
                    qCount[q]++;
                }
                for (int q = 0; q < 4; q++)
                {
                    if (qCount[q] < 6) continue;
                    Vector3 qc = qSum[q] / qCount[q];
                    float maxDistXZ = 0f, maxDistY = 0f;
                    for (int i = 0; i < leafCards.Count; i++)
                    {
                        var p = leafCards[i].pos;
                        int pq = (p.x >= centroid.x ? 1 : 0) | (p.z >= centroid.z ? 2 : 0);
                        if (pq != q) continue;
                        float dXZ = Mathf.Sqrt((p.x - qc.x) * (p.x - qc.x) + (p.z - qc.z) * (p.z - qc.z));
                        float dY = Mathf.Abs(p.y - qc.y);
                        if (dXZ > maxDistXZ) maxDistXZ = dXZ;
                        if (dY > maxDistY) maxDistY = dY;
                    }
                    float rXZ = Mathf.Max(0.25f, (maxDistXZ + avgHalfSize * 0.55f) * 0.78f);
                    float rY = Mathf.Max(0.22f, (maxDistY + avgHalfSize * 0.45f) * 0.76f);
                    AddEllipsoidIco(pos, nrm, trisOut, qc, new Vector3(rXZ, rY, rXZ));
                }
            }

            return new ShadowTemplate
            {
                Pos = pos.ToArray(),
                Nrm = nrm.ToArray(),
                Tris = trisOut.ToArray(),
            };
        }

        static float EstimateTrunkRadius(List<Vector3> barkVerts, float barkMinY, float leafMinY)
        {
            if (barkVerts.Count == 0) return 0.16f;
            float cutoffY = barkMinY + Mathf.Clamp((leafMinY - barkMinY) * 0.45f, 0.2f, 1.2f);
            float sumR = 0f;
            int cnt = 0;
            for (int i = 0; i < barkVerts.Count; i++)
            {
                var p = barkVerts[i];
                if (p.y > cutoffY) continue;
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                if (r < 0.6f)
                {
                    sumR += r;
                    cnt++;
                }
            }
            if (cnt == 0) return 0.16f;
            return Mathf.Clamp(sumR / cnt, 0.09f, 0.30f);
        }

        static void AddTaperedPrism(
            List<Vector3> pos, List<Vector3> nrm, List<int> tris,
            float cx, float cz, float y0, float y1, float r0, float r1, int sides)
        {
            int bBase = pos.Count;
            for (int i = 0; i < sides; i++)
            {
                float ang = (i * Mathf.PI * 2f) / sides;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                var n = new Vector3(cs, 0f, sn);
                pos.Add(new Vector3(cx + cs * r0, y0, cz + sn * r0));
                nrm.Add(n);
                pos.Add(new Vector3(cx + cs * r1, y1, cz + sn * r1));
                nrm.Add(n);
            }
            for (int i = 0; i < sides; i++)
            {
                int iNext = (i + 1) % sides;
                int b0 = bBase + i * 2;
                int t0 = b0 + 1;
                int b1 = bBase + iNext * 2;
                int t1 = b1 + 1;
                // Outward-facing CW winding for Unity left-handed coords
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
            }
        }

        static void AddTwoTierCone(
            List<Vector3> pos, List<Vector3> nrm, List<int> tris,
            float cx, float cz, float baseY, float midY, float topY, float rBase, float rMid, int sides)
        {
            int ring0 = pos.Count;
            for (int i = 0; i < sides; i++)
            {
                float ang = (i * Mathf.PI * 2f) / sides;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                pos.Add(new Vector3(cx + cs * rBase, baseY, cz + sn * rBase));
                nrm.Add(new Vector3(cs, 0.25f, sn).normalized);
            }
            int ring1 = pos.Count;
            for (int i = 0; i < sides; i++)
            {
                float ang = (i * Mathf.PI * 2f) / sides;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                pos.Add(new Vector3(cx + cs * rMid, midY, cz + sn * rMid));
                nrm.Add(new Vector3(cs, 0.45f, sn).normalized);
            }
            int apex = pos.Count;
            pos.Add(new Vector3(cx, topY, cz));
            nrm.Add(Vector3.up);

            int botCenter = pos.Count;
            pos.Add(new Vector3(cx, baseY, cz));
            nrm.Add(Vector3.down);

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                // Lower skirt (outward CW)
                tris.Add(ring0 + i); tris.Add(ring1 + i); tris.Add(ring0 + next);
                tris.Add(ring0 + next); tris.Add(ring1 + i); tris.Add(ring1 + next);
                // Upper cone to apex (outward CW)
                tris.Add(ring1 + i); tris.Add(apex); tris.Add(ring1 + next);
                // Bottom cap (downward CW)
                tris.Add(botCenter); tris.Add(ring0 + i); tris.Add(ring0 + next);
            }
        }

        static void AddEllipsoidIco(
            List<Vector3> pos, List<Vector3> nrm, List<int> tris,
            Vector3 center, Vector3 radii)
        {
            int vBase = pos.Count;
            for (int i = 0; i < UnitIcoVerts.Length; i++)
            {
                Vector3 u = UnitIcoVerts[i];
                pos.Add(new Vector3(center.x + u.x * radii.x, center.y + u.y * radii.y, center.z + u.z * radii.z));
                nrm.Add(u);
            }
            for (int i = 0; i + 2 < UnitIcoTris.Length; i += 3)
            {
                // UnitIcoTris is CCW outward in right-handed space; verify outward winding in Unity LH coords.
                int i0 = UnitIcoTris[i], i1 = UnitIcoTris[i + 1], i2 = UnitIcoTris[i + 2];
                Vector3 a = UnitIcoVerts[i0], b = UnitIcoVerts[i1], c = UnitIcoVerts[i2];
                // In Unity left-handed space, cross(b-a, c-a) points in the front-face direction for CW winding.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) >= 0f)
                {
                    tris.Add(vBase + i0); tris.Add(vBase + i1); tris.Add(vBase + i2);
                }
                else
                {
                    tris.Add(vBase + i0); tris.Add(vBase + i2); tris.Add(vBase + i1);
                }
            }
        }
    }
}
