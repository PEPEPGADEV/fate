using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    static partial class MeshBisector
    {
        static int[] pruneParent;
        static readonly Dictionary<long, int> pruneCellRoot = new Dictionary<long, int>(2048);
        static readonly Dictionary<int, int> pruneCompTriCount = new Dictionary<int, int>(16);
        static readonly Dictionary<int, Vector3> pruneCompMin = new Dictionary<int, Vector3>(16);
        static readonly Dictionary<int, Vector3> pruneCompMax = new Dictionary<int, Vector3>(16);
        static readonly HashSet<int> pruneDropRoots = new HashSet<int>();
        static readonly List<int> pruneKept = new List<int>(2048);

        static void PruneTinyFloatingIslands(HalfBuilder b, List<int> singleSidedTris, bool pruneLowFootChips = true)
        {
            int vCount = b.Verts.Count;
            if (vCount < 3 || b.TotalTris < 3) return;

            EnsureScratchLength(ref pruneParent, vCount);
            var parent = pruneParent;
            for (int i = 0; i < vCount; i++) parent[i] = i;

            int Find(int x)
            {
                while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
                return x;
            }
            void Union(int a, int c)
            {
                int ra = Find(a), rc = Find(c);
                if (ra != rc) parent[ra] = rc;
            }

            // Weld nearby vertices (8 mm) so UV-split body pieces stay in one connected component.
            const float weldInv = 125f;
            pruneCellRoot.Clear();
            for (int i = 0; i < vCount; i++)
            {
                Vector3 v = b.Verts[i];
                long key = ((long)Mathf.RoundToInt(v.x * weldInv) & 0x1FFFFFL)
                    | (((long)Mathf.RoundToInt(v.y * weldInv) & 0x1FFFFFL) << 21)
                    | (((long)Mathf.RoundToInt(v.z * weldInv) & 0x1FFFFFL) << 42);
                if (pruneCellRoot.TryGetValue(key, out int prev)) Union(prev, i);
                else pruneCellRoot[key] = i;
            }
            for (int s = 0; s < b.SubTris.Count; s++)
            {
                var tris = b.SubTris[s];
                for (int t = 0; t + 2 < tris.Length; t += 3) { Union(tris[t], tris[t + 1]); Union(tris[t + 1], tris[t + 2]); }
            }

            pruneCompTriCount.Clear();
            pruneCompMin.Clear();
            pruneCompMax.Clear();
            for (int s = 0; s < b.SubTris.Count; s++)
            {
                var tris = b.SubTris[s];
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int root = Find(tris[t]);
                    pruneCompTriCount.TryGetValue(root, out int tc);
                    pruneCompTriCount[root] = tc + 1;
                    Vector3 v0 = b.Verts[tris[t]], v1 = b.Verts[tris[t + 1]], v2 = b.Verts[tris[t + 2]];
                    if (!pruneCompMin.TryGetValue(root, out var mn)) { mn = v0; pruneCompMax[root] = v0; }
                    Vector3 mx = pruneCompMax[root];
                    mn = Vector3.Min(mn, Vector3.Min(v0, Vector3.Min(v1, v2)));
                    mx = Vector3.Max(mx, Vector3.Max(v0, Vector3.Max(v1, v2)));
                    pruneCompMin[root] = mn;
                    pruneCompMax[root] = mx;
                }
            }

            // Drop tiny floating slivers (e.g. stray boot heels, fingertips, toe chips) detached from the main half.
            pruneDropRoots.Clear();
            foreach (var kv in pruneCompTriCount)
            {
                int root = kv.Key, tc = kv.Value;
                Vector3 sz = pruneCompMax[root] - pruneCompMin[root];
                float maxSpan = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                bool lowFootChip = pruneLowFootChips && pruneCompMax[root].y < 0.42f && maxSpan < 0.28f && tc < 120;
                bool tinySliver = pruneLowFootChips
                    ? (maxSpan < 0.20f && tc < 72 && (pruneCompTriCount.Count > 1 || tc < 28))
                    : (maxSpan < 0.08f && tc < 18 && pruneCompTriCount.Count > 1);
                if (tinySliver || lowFootChip)
                    pruneDropRoots.Add(root);
            }
            if (pruneDropRoots.Count == 0) return;

            b.TotalTris = 0;
            for (int s = b.SubTris.Count - 1; s >= 0; s--)
            {
                var src = b.SubTris[s];
                pruneKept.Clear();
                for (int t = 0; t + 2 < src.Length; t += 3)
                {
                    if (pruneDropRoots.Contains(Find(src[t]))) continue;
                    pruneKept.Add(src[t]); pruneKept.Add(src[t + 1]); pruneKept.Add(src[t + 2]);
                }
                if (pruneKept.Count == src.Length) { b.TotalTris += src.Length; }
                else if (pruneKept.Count > 0) { b.SubTris[s] = pruneKept.ToArray(); b.TotalTris += pruneKept.Count; }
                else { b.SubTris.RemoveAt(s); b.SubMats.RemoveAt(s); }
            }
            if (singleSidedTris != null && singleSidedTris.Count >= 3)
            {
                int write = 0;
                for (int t = 0; t + 2 < singleSidedTris.Count; t += 3)
                {
                    if (pruneDropRoots.Contains(Find(singleSidedTris[t]))) continue;
                    singleSidedTris[write++] = singleSidedTris[t];
                    singleSidedTris[write++] = singleSidedTris[t + 1];
                    singleSidedTris[write++] = singleSidedTris[t + 2];
                }
                if (write < singleSidedTris.Count)
                    singleSidedTris.RemoveRange(write, singleSidedTris.Count - write);
            }
        }

        static void BuildPooledCaps(
            List<(Vector3 a, Vector3 b)> directedSegs,
            Vector3 cutFwd,
            Vector3 cutUp,
            Vector3 cutRight,
            Material cutMat,
            List<BisectPart> leftParts,
            List<BisectPart> rightParts,
            bool filterLowShin = true,
            bool centerLoopUvs = false,
            List<List<Vector3>> outLocalLoops = null)
        {
            const float invCell = 400f; // 2.5 mm weld grid
            var pts2D = new List<Vector2>(directedSegs.Count);
            var cellToIdx = new Dictionary<long, int>(directedSegs.Count);
            var outEdges = new List<List<int>>(directedSegs.Count);
            var inCount = new List<int>(directedSegs.Count);
            var dirEdgeSet = new HashSet<long>();
            static long DirKey(int u, int v) => ((long)u << 32) | (uint)v;

            int GetNode(Vector3 p)
            {
                float u = Vector3.Dot(p, cutFwd);
                float v = Vector3.Dot(p, cutUp);
                long key = ((long)Mathf.RoundToInt(u * invCell) << 32) ^ (uint)Mathf.RoundToInt(v * invCell);
                if (cellToIdx.TryGetValue(key, out int existing)) return existing;
                int id = pts2D.Count;
                cellToIdx[key] = id;
                pts2D.Add(new Vector2(u, v));
                outEdges.Add(new List<int>(2));
                inCount.Add(0);
                return id;
            }

            for (int i = 0; i < directedSegs.Count; i++)
            {
                int ia = GetNode(directedSegs[i].a);
                int ib = GetNode(directedSegs[i].b);
                if (ia == ib) continue;
                // Cancel opposite-direction duplicate edges produced by thin double-walled layers.
                if (dirEdgeSet.Remove(DirKey(ib, ia)))
                {
                    outEdges[ib].Remove(ia);
                    inCount[ia] = Math.Max(0, inCount[ia] - 1);
                    continue;
                }
                if (dirEdgeSet.Add(DirKey(ia, ib)))
                {
                    outEdges[ia].Add(ib);
                    inCount[ib]++;
                }
            }

            // Bridge open UV/geoset seams and open jacket/dress hems (sorted nearest-first up to 30 cm).
            var tails = new List<int>(32);
            var heads = new List<int>(32);
            for (int i = 0; i < pts2D.Count; i++)
            {
                if (outEdges[i].Count == 0 && inCount[i] > 0) tails.Add(i);
                else if (inCount[i] == 0 && outEdges[i].Count > 0) heads.Add(i);
            }
            const float maxBridgeDist = 0.30f;
            float maxBridgeD2 = maxBridgeDist * maxBridgeDist;
            var bridgePairs = new List<(float d2, int tail, int head)>(tails.Count * 2);
            for (int i = 0; i < tails.Count; i++)
            {
                int tail = tails[i];
                for (int j = 0; j < heads.Count; j++)
                {
                    int head = heads[j];
                    if (head == tail) continue;
                    float d2 = (pts2D[tail] - pts2D[head]).sqrMagnitude;
                    if (d2 <= maxBridgeD2) bridgePairs.Add((d2, tail, head));
                }
            }
            bridgePairs.Sort((x, y) => x.d2.CompareTo(y.d2));
            for (int i = 0; i < bridgePairs.Count; i++)
            {
                int tail = bridgePairs[i].tail, head = bridgePairs[i].head;
                if (outEdges[tail].Count > 0 || inCount[head] > 0) continue;
                if (dirEdgeSet.Add(DirKey(tail, head)))
                {
                    outEdges[tail].Add(head);
                    inCount[head]++;
                }
            }

            // Extract directed simple loops using sharpest-right-turn selection at junctions.
            var visited = new HashSet<long>();
            var solidLoops = new List<List<int>>(12);
            var reversedLoops = new List<List<int>>(6);
            var chain = new List<int>(128);
            var inChain = new Dictionary<int, int>(128);

            for (int start = 0; start < outEdges.Count; start++)
            {
                for (int e = 0; e < outEdges[start].Count; e++)
                {
                    int next = outEdges[start][e];
                    if (!visited.Add(DirKey(start, next))) continue;
                    chain.Clear();
                    inChain.Clear();
                    chain.Add(start);
                    inChain[start] = 0;
                    int prev = start, curr = next, closeAt = -1;

                    for (int guard = 0; guard < 2048; guard++)
                    {
                        if (inChain.TryGetValue(curr, out int hitIdx))
                        {
                            if (chain.Count - hitIdx >= 3) closeAt = hitIdx;
                            break;
                        }
                        inChain[curr] = chain.Count;
                        chain.Add(curr);

                        var nbrs = outEdges[curr];
                        int picked = -1;
                        if (chain.Count >= 3 && nbrs.Contains(start) && !visited.Contains(DirKey(curr, start)))
                        {
                            visited.Add(DirKey(curr, start));
                            closeAt = 0;
                            break;
                        }
                        if (nbrs.Count == 1)
                        {
                            if (!visited.Contains(DirKey(curr, nbrs[0]))) picked = nbrs[0];
                        }
                        else if (nbrs.Count > 1)
                        {
                            Vector2 inDir = (pts2D[curr] - pts2D[prev]).normalized;
                            float bestTurn = float.MaxValue;
                            for (int k = 0; k < nbrs.Count; k++)
                            {
                                int cand = nbrs[k];
                                if (visited.Contains(DirKey(curr, cand))) continue;
                                Vector2 outDir = (pts2D[cand] - pts2D[curr]).normalized;
                                float ang = Mathf.Atan2(inDir.x * outDir.y - inDir.y * outDir.x, Vector2.Dot(inDir, outDir));
                                if (ang < bestTurn) { bestTurn = ang; picked = cand; }
                            }
                        }

                        if (picked < 0)
                        {
                            if (chain.Count >= 3 && (pts2D[curr] - pts2D[start]).sqrMagnitude <= 0.28f * 0.28f)
                                closeAt = 0;
                            break;
                        }
                        visited.Add(DirKey(curr, picked));
                        prev = curr;
                        curr = picked;
                    }

                    if (closeAt < 0) continue;
                    int len = chain.Count - closeAt;
                    if (len < 3) continue;

                    var clean = SimplifyLoop(pts2D, chain, closeAt, len);
                    if (clean.Count < 3 || clean.Count > 1024) continue;

                    float area2 = SignedArea2(pts2D, clean);
                    if (Mathf.Abs(area2) < 0.0022f) continue;
                    if (filterLowShin)
                    {
                        // Skip tiny stray ankle/shoe/toe cap specks below the shin.
                        float maxV = float.NegativeInfinity;
                        for (int k = 0; k < clean.Count; k++) if (pts2D[clean[k]].y > maxV) maxV = pts2D[clean[k]].y;
                        if (maxV < 0.36f && Mathf.Abs(area2) < 0.018f) continue;
                    }

                    if (area2 < 0f)
                    {
                        clean.Reverse(); // convert CW solid contour to CCW for ear-clipping
                        solidLoops.Add(clean);
                    }
                    else
                    {
                        reversedLoops.Add(clean);
                    }
                }
            }

            var loopsToCap = solidLoops.Count > 0 ? solidLoops : reversedLoops;
            if (loopsToCap.Count == 0) return;

            // Sort largest enclosed area first so index 0 is always the main torso/head/limb contour.
            if (loopsToCap.Count > 1)
                loopsToCap.Sort((a, b) => Mathf.Abs(SignedArea2(pts2D, b)).CompareTo(Mathf.Abs(SignedArea2(pts2D, a))));

            if (outLocalLoops != null)
            {
                for (int l = 0; l < loopsToCap.Count; l++)
                {
                    var loop = loopsToCap[l];
                    var worldLoop = new List<Vector3>(loop.Count);
                    for (int k = 0; k < loop.Count; k++)
                    {
                        Vector2 uv = pts2D[loop[k]];
                        worldLoop.Add(cutFwd * uv.x + cutUp * uv.y);
                    }
                    outLocalLoops.Add(worldLoop);
                }
            }

            if (cutMat == null || leftParts == null || rightParts == null) return;

            var leftCap = scratchLeftBuilder ??= new HalfBuilder();
            var rightCap = scratchRightBuilder ??= new HalfBuilder();
            leftCap.Reset(256);
            rightCap.Reset(256);
            var lCapTris = scratchLTris; lCapTris.Clear();
            var rCapTris = scratchRTris; rCapTris.Clear();

            for (int l = 0; l < loopsToCap.Count; l++)
                EmitSubdividedCapLoop(pts2D, loopsToCap[l], cutFwd, cutUp, cutRight, leftCap, rightCap, lCapTris, rCapTris, centerLoopUvs);

            if (lCapTris.Count > 0)
            {
                leftCap.SubTris.Add(lCapTris.ToArray());
                leftCap.SubMats.Add(cutMat);
                leftCap.TotalTris += lCapTris.Count;
                var lMesh = leftCap.Build("BisectCap_L", out var lMats);
                leftCap.SubTris.Clear();
                leftCap.SubMats.Clear();
                if (lMesh != null) leftParts.Add(new BisectPart(lMesh, lMats, isWeaponOrProp: false, usesCutMaterial: true));
            }
            if (rCapTris.Count > 0)
            {
                rightCap.SubTris.Add(rCapTris.ToArray());
                rightCap.SubMats.Add(cutMat);
                rightCap.TotalTris += rCapTris.Count;
                var rMesh = rightCap.Build("BisectCap_R", out var rMats);
                rightCap.SubTris.Clear();
                rightCap.SubMats.Clear();
                if (rMesh != null) rightParts.Add(new BisectPart(rMesh, rMats, isWeaponOrProp: false, usesCutMaterial: true));
            }
        }

        static List<int> SimplifyLoop(List<Vector2> pts, List<int> chain, int startIdx, int count)
        {
            var raw = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                int id = chain[startIdx + i];
                if (raw.Count == 0 || (pts[id] - pts[raw[raw.Count - 1]]).sqrMagnitude > 0.004f * 0.004f)
                    raw.Add(id);
            }
            if (raw.Count >= 3 && (pts[raw[0]] - pts[raw[raw.Count - 1]]).sqrMagnitude <= 0.004f * 0.004f)
                raw.RemoveAt(raw.Count - 1);
            if (raw.Count < 4) return raw;

            var simplified = new List<int>(raw.Count);
            int n = raw.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pts[raw[(i + n - 1) % n]];
                Vector2 b = pts[raw[i]];
                Vector2 c = pts[raw[(i + 1) % n]];
                Vector2 ab = b - a, bc = c - b;
                float cross = Mathf.Abs(ab.x * bc.y - ab.y * bc.x);
                if (cross > 2e-5f || (c - a).sqrMagnitude > 0.08f * 0.08f)
                    simplified.Add(raw[i]);
            }
            return simplified.Count >= 3 ? simplified : raw;
        }

        static float SignedArea2(List<Vector2> pts, List<int> loop)
        {
            float area2 = 0f;
            int n = loop.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = pts[loop[i]], p1 = pts[loop[(i + 1) % n]];
                area2 += p0.x * p1.y - p1.x * p0.y;
            }
            return area2;
        }

        static void EmitSubdividedCapLoop(
            List<Vector2> allPts,
            List<int> ccwLoop,
            Vector3 cutFwd,
            Vector3 cutUp,
            Vector3 cutRight,
            HalfBuilder leftCap,
            HalfBuilder rightCap,
            List<int> lCapTris,
            List<int> rCapTris,
            bool centerLoopUvs = false)
        {
            var earTris = TriangulateLoop2D(allPts, ccwLoop);
            if (earTris == null || earTris.Count < 3) return;

            int n = ccwLoop.Count;
            var loop2D = new Vector2[n];
            for (int i = 0; i < n; i++) loop2D[i] = allPts[ccwLoop[i]];

            const float rimWidth = 0.042f;
            var local2D = new List<Vector2>(n * 3);
            var localEdgeMask = new List<float>(n * 3);
            for (int i = 0; i < n; i++)
            {
                local2D.Add(loop2D[i]);
                localEdgeMask.Add(1f);
            }

            var midCache = new Dictionary<long, int>(earTris.Count);
            static long EdgePair(int u, int v) => u < v ? ((long)u << 32) | (uint)v : ((long)v << 32) | (uint)u;
            bool IsBoundary(int a, int b) => a < n && b < n && ((a + 1) % n == b || (b + 1) % n == a);

            int GetMidpoint(int a, int b)
            {
                long key = EdgePair(a, b);
                if (midCache.TryGetValue(key, out int idx)) return idx;
                Vector2 mid = (local2D[a] + local2D[b]) * 0.5f;
                float mask = IsBoundary(a, b) ? 1f : Mathf.Clamp01(1f - DistanceToLoop(mid, loop2D) / rimWidth);
                idx = local2D.Count;
                local2D.Add(mid);
                localEdgeMask.Add(mask);
                midCache[key] = idx;
                return idx;
            }

            // Crack-free 1-to-4 uniform edge subdivision creates smooth interior vertices with exact boundary distance.
            var subTris = new List<int>(earTris.Count * 4);
            for (int t = 0; t + 2 < earTris.Count; t += 3)
            {
                int a = earTris[t], b = earTris[t + 1], c = earTris[t + 2];
                int mab = GetMidpoint(a, b);
                int mbc = GetMidpoint(b, c);
                int mca = GetMidpoint(c, a);
                subTris.Add(a); subTris.Add(mab); subTris.Add(mca);
                subTris.Add(mab); subTris.Add(b); subTris.Add(mbc);
                subTris.Add(mca); subTris.Add(mbc); subTris.Add(c);
                subTris.Add(mab); subTris.Add(mbc); subTris.Add(mca);
            }

            // Extra center vertex for any wide sub-triangle still lacking a dark core vertex.
            var finalTris = new List<int>(subTris.Count + 64);
            for (int t = 0; t + 2 < subTris.Count; t += 3)
            {
                int a = subTris[t], b = subTris[t + 1], c = subTris[t + 2];
                Vector2 cent = (local2D[a] + local2D[b] + local2D[c]) / 3f;
                float d = DistanceToLoop(cent, loop2D);
                float centMask = Mathf.Clamp01(1f - d / rimWidth);
                float minCornerMask = Mathf.Min(localEdgeMask[a], Mathf.Min(localEdgeMask[b], localEdgeMask[c]));
                if (d > 0.015f && minCornerMask - centMask > 0.22f)
                {
                    int ci = local2D.Count;
                    local2D.Add(cent);
                    localEdgeMask.Add(centMask);
                    finalTris.Add(a); finalTris.Add(b); finalTris.Add(ci);
                    finalTris.Add(b); finalTris.Add(c); finalTris.Add(ci);
                    finalTris.Add(c); finalTris.Add(a); finalTris.Add(ci);
                }
                else
                {
                    finalTris.Add(a); finalTris.Add(b); finalTris.Add(c);
                }
            }

            Vector2 loopCenter = Vector2.zero;
            float loopRadius = 0.18f;
            if (centerLoopUvs && n > 0)
            {
                for (int i = 0; i < n; i++) loopCenter += loop2D[i];
                loopCenter /= n;
                float maxR2 = 0.04f * 0.04f;
                for (int i = 0; i < n; i++)
                {
                    float d2 = (loop2D[i] - loopCenter).sqrMagnitude;
                    if (d2 > maxR2) maxR2 = d2;
                }
                loopRadius = Mathf.Sqrt(maxR2);
            }
            byte radiusByte = (byte)Mathf.Clamp(Mathf.RoundToInt(loopRadius * 255f), 8, 255);

            int lBase = leftCap.Verts.Count;
            int rBase = rightCap.Verts.Count;
            for (int i = 0; i < local2D.Count; i++)
            {
                Vector2 uv = local2D[i];
                Vector3 p3 = cutFwd * uv.x + cutUp * uv.y;
                Vector2 outUv = centerLoopUvs ? (uv - loopCenter) : uv;
                byte edgeByte = (byte)Mathf.Clamp(Mathf.RoundToInt(localEdgeMask[i] * 255f), 0, 255);
                var col = new Color32(edgeByte, 0, centerLoopUvs ? radiusByte : (byte)0, 255);
                leftCap.AddVert(p3, cutRight, outUv, col, trackColor: true);
                rightCap.AddVert(p3, -cutRight, outUv, col, trackColor: true);
            }

            // Since ccwLoop is CCW in (cutFwd, cutUp), (p1 - p0) x (p2 - p0) points along -cutRight.
            for (int t = 0; t + 2 < finalTris.Count; t += 3)
            {
                int a = finalTris[t], b = finalTris[t + 1], c = finalTris[t + 2];
                lCapTris.Add(lBase + a); lCapTris.Add(lBase + c); lCapTris.Add(lBase + b);
                rCapTris.Add(rBase + a); rCapTris.Add(rBase + b); rCapTris.Add(rBase + c);
            }
        }

        static float DistanceToLoop(Vector2 p, Vector2[] loop)
        {
            float bestD2 = float.MaxValue;
            int n = loop.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = loop[i], b = loop[(i + 1) % n];
                Vector2 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-10f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                float d2 = (p - (a + ab * t)).sqrMagnitude;
                if (d2 < bestD2) bestD2 = d2;
            }
            return Mathf.Sqrt(bestD2);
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
                if (!clipped)
                {
                    int bestI = -1;
                    float bestScore = -1f;
                    for (int i = 0; i < m; i++)
                    {
                        int iPrev = rem[(i + m - 1) % m], iCurr = rem[i], iNext = rem[(i + 1) % m];
                        Vector2 a = pts[ccwLoop[iPrev]], b = pts[ccwLoop[iCurr]], c = pts[ccwLoop[iNext]];
                        float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                        if (cross > 1e-6f && (bestI < 0 || cross < bestScore)) { bestScore = cross; bestI = i; }
                    }
                    if (bestI < 0) break;
                    int bp = rem[(bestI + m - 1) % m], bc = rem[bestI], bn = rem[(bestI + 1) % m];
                    tris.Add(bp); tris.Add(bc); tris.Add(bn);
                    rem.RemoveAt(bestI);
                }
            }
            return tris;
        }

        static bool PointInTri2D(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) >= -1e-6f
            && (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x) >= -1e-6f
            && (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x) >= -1e-6f;
    }
}
