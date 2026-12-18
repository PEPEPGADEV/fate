using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    /// <summary>
    /// Lossless SkinnedMeshRenderer merger used by <see cref="HeroModelPostprocessor"/> during Unity FBX import.
    /// Consolidates multi-geoset hero models (e.g. WC3-derived Li Shuwen with 89 SMRs on 7 materials) into 1
    /// multi-submesh SMR grouped by material while preserving exact vertices, normals, UVs, bone weights,
    /// bindposes, and separately controlled accessory SMRs.
    /// </summary>
    internal static class HeroMeshSimplifier
    {
        /// <summary>
        /// Losslessly merges all SkinnedMeshRenderers on <paramref name="root"/> except those in
        /// <paramref name="keepSeparateNames"/> into a single multi-submesh SkinnedMeshRenderer (grouped by material),
        /// mutating the target SMR's existing imported Mesh in-place so Unity's subasset tracking stays intact.
        /// </summary>
        public static int MergeSkinnedMeshRenderers(
            GameObject root,
            HashSet<string> keepSeparateNames,
            out int mergedCount,
            out int outSubmeshes)
        {
            mergedCount = 0;
            outSubmeshes = 0;
            if (root == null) return 0;

            var allSmrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var mergeList = new List<SkinnedMeshRenderer>(allSmrs.Length);
            for (int i = 0; i < allSmrs.Length; i++)
            {
                var s = allSmrs[i];
                if (s == null || s.sharedMesh == null) continue;
                if (keepSeparateNames != null && keepSeparateNames.Contains(s.name)) continue;
                if (s.sharedMesh.blendShapeCount > 0) continue;
                mergeList.Add(s);
            }
            if (mergeList.Count <= 1) return allSmrs.Length;

            var targetSmr = mergeList[0];
            var targetMesh = targetSmr.sharedMesh;
            var targetW2L = targetSmr.transform.worldToLocalMatrix;

            var bones = new List<Transform>(128);
            var bindposes = new List<Matrix4x4>(128);
            var boneLookup = new Dictionary<Transform, List<int>>(128);

            int GetOrAddBone(Transform bone, Matrix4x4 bp)
            {
                if (bone != null && boneLookup.TryGetValue(bone, out var indices))
                {
                    for (int k = 0; k < indices.Count; k++)
                    {
                        if (MatrixApproxEqual(bindposes[indices[k]], bp))
                            return indices[k];
                    }
                }
                int idx = bones.Count;
                bones.Add(bone);
                bindposes.Add(bp);
                if (bone != null)
                {
                    if (!boneLookup.TryGetValue(bone, out var list))
                        boneLookup[bone] = list = new List<int>(1);
                    list.Add(idx);
                }
                return idx;
            }

            var matOrder = new List<Material>(16);
            var matToSub = new Dictionary<Material, int>(16);
            var subTris = new List<List<int>>(16);

            var outPos = new List<Vector3>(16384);
            var outNrm = new List<Vector3>(16384);
            var outTan = new List<Vector4>(16384);
            var outUv0 = new List<Vector2>(16384);
            var outUv1 = new List<Vector2>();
            var outColors = new List<Color32>();
            var outWeights = new List<BoneWeight>(16384);

            bool anyNrm = false, anyTan = false, anyUv0 = false, anyUv1 = false, anyCol = false;
            for (int i = 0; i < mergeList.Count; i++)
            {
                var m = mergeList[i].sharedMesh;
                int vc = m.vertexCount;
                if (m.normals != null && m.normals.Length == vc) anyNrm = true;
                if (m.tangents != null && m.tangents.Length == vc) anyTan = true;
                if (m.uv != null && m.uv.Length == vc) anyUv0 = true;
                if (m.uv2 != null && m.uv2.Length == vc) anyUv1 = true;
                if (m.colors32 != null && m.colors32.Length == vc) anyCol = true;
            }

            for (int i = 0; i < mergeList.Count; i++)
            {
                var smr = mergeList[i];
                var m = smr.sharedMesh;
                int vc = m.vertexCount;
                if (vc == 0) continue;

                Matrix4x4 toTarget = targetW2L * smr.transform.localToWorldMatrix;
                Matrix4x4 toTargetInv = toTarget.inverse;
                Matrix4x4 normalMat = toTargetInv.transpose;

                var srcBones = smr.bones;
                var srcBps = m.bindposes;
                var boneRemap = new int[srcBones != null ? srcBones.Length : 0];
                for (int b = 0; b < boneRemap.Length; b++)
                {
                    Matrix4x4 bp = (srcBps != null && b < srcBps.Length) ? srcBps[b] : Matrix4x4.identity;
                    boneRemap[b] = GetOrAddBone(srcBones[b], bp * toTargetInv);
                }

                var sPos = m.vertices;
                var sNrm = m.normals;
                var sTan = m.tangents;
                var sUv0 = m.uv;
                var sUv1 = m.uv2;
                var sCol = m.colors32;
                var sBw = m.boneWeights;
                bool hasN = sNrm != null && sNrm.Length == vc;
                bool hasT = sTan != null && sTan.Length == vc;
                bool hasU0 = sUv0 != null && sUv0.Length == vc;
                bool hasU1 = sUv1 != null && sUv1.Length == vc;
                bool hasC = sCol != null && sCol.Length == vc;
                bool hasBw = sBw != null && sBw.Length == vc;

                int fallbackBone = boneRemap.Length > 0 ? boneRemap[0] : GetOrAddBone(smr.transform, toTargetInv);

                int vBase = outPos.Count;
                for (int v = 0; v < vc; v++)
                {
                    outPos.Add(toTarget.MultiplyPoint3x4(sPos[v]));
                    if (anyNrm)
                    {
                        Vector3 n = hasN ? normalMat.MultiplyVector(sNrm[v]) : Vector3.up;
                        outNrm.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                    }
                    if (anyTan)
                    {
                        if (hasT)
                        {
                            var tg = sTan[v];
                            Vector3 wt = toTarget.MultiplyVector(new Vector3(tg.x, tg.y, tg.z));
                            wt = wt.sqrMagnitude > 1e-8f ? wt.normalized : Vector3.right;
                            outTan.Add(new Vector4(wt.x, wt.y, wt.z, tg.w));
                        }
                        else outTan.Add(new Vector4(1f, 0f, 0f, 1f));
                    }
                    if (anyUv0) outUv0.Add(hasU0 ? sUv0[v] : Vector2.zero);
                    if (anyUv1) outUv1.Add(hasU1 ? sUv1[v] : Vector2.zero);
                    if (anyCol) outColors.Add(hasC ? sCol[v] : new Color32(255, 255, 255, 255));

                    if (hasBw && boneRemap.Length > 0)
                    {
                        var bw = sBw[v];
                        bw.boneIndex0 = RemapBoneIdx(bw.boneIndex0, bw.weight0, boneRemap, fallbackBone);
                        bw.boneIndex1 = RemapBoneIdx(bw.boneIndex1, bw.weight1, boneRemap, fallbackBone);
                        bw.boneIndex2 = RemapBoneIdx(bw.boneIndex2, bw.weight2, boneRemap, fallbackBone);
                        bw.boneIndex3 = RemapBoneIdx(bw.boneIndex3, bw.weight3, boneRemap, fallbackBone);
                        outWeights.Add(bw);
                    }
                    else
                    {
                        outWeights.Add(new BoneWeight { boneIndex0 = fallbackBone, weight0 = 1f });
                    }
                }

                var mats = smr.sharedMaterials;
                int subCount = Mathf.Min(m.subMeshCount, mats != null ? mats.Length : 0);
                for (int s = 0; s < subCount; s++)
                {
                    var mat = mats[s];
                    if (mat == null) continue;
                    if (!matToSub.TryGetValue(mat, out int dstSub))
                    {
                        dstSub = matOrder.Count;
                        matOrder.Add(mat);
                        matToSub[mat] = dstSub;
                        subTris.Add(new List<int>(1024));
                    }
                    var tris = m.GetTriangles(s);
                    var dstList = subTris[dstSub];
                    for (int t = 0; t < tris.Length; t++)
                        dstList.Add(vBase + tris[t]);
                }
            }

            if (outPos.Count == 0 || matOrder.Count == 0) return allSmrs.Length;

            targetMesh.Clear();
            if (outPos.Count > 65535) targetMesh.indexFormat = IndexFormat.UInt32;
            targetMesh.SetVertices(outPos);
            if (anyNrm) targetMesh.SetNormals(outNrm);
            if (anyTan) targetMesh.SetTangents(outTan);
            if (anyUv0) targetMesh.SetUVs(0, outUv0);
            if (anyUv1) targetMesh.SetUVs(1, outUv1);
            if (anyCol) targetMesh.SetColors(outColors);
            targetMesh.boneWeights = outWeights.ToArray();
            targetMesh.bindposes = bindposes.ToArray();
            targetMesh.subMeshCount = matOrder.Count;
            for (int s = 0; s < matOrder.Count; s++)
                targetMesh.SetTriangles(subTris[s], s, calculateBounds: false);
            targetMesh.RecalculateBounds();

            targetSmr.bones = bones.ToArray();
            targetSmr.sharedMaterials = matOrder.ToArray();
            Transform bestRoot = FindBestRootBone(root.transform, bones);
            if (bestRoot != null)
            {
                targetSmr.rootBone = bestRoot;
                // Express merged bounds in bestRoot's local space with generous margin for animation swing & HoverOutline scissor.
                var b = TransformBounds(bestRoot.worldToLocalMatrix * targetSmr.transform.localToWorldMatrix, targetMesh.bounds);
                b.Expand(b.size * 0.5f + Vector3.one * 0.5f);
                targetSmr.localBounds = b;
            }
            else
            {
                targetSmr.localBounds = targetMesh.bounds;
            }

            // Remove only the redundant SkinnedMeshRenderer components (keep transforms intact for animation paths).
            for (int i = 1; i < mergeList.Count; i++)
                UnityEngine.Object.DestroyImmediate(mergeList[i]);

            mergedCount = mergeList.Count;
            outSubmeshes = matOrder.Count;
            return allSmrs.Length - mergeList.Count + 1;
        }

        static Transform FindBestRootBone(Transform modelRoot, List<Transform> bones)
        {
            string[] preferred = { "Bip001 Pelvis", "Pelvis", "Hips", "mixamorig:Hips", "Bip001", "Root" };
            for (int p = 0; p < preferred.Length; p++)
            {
                for (int i = 0; i < bones.Count; i++)
                {
                    if (bones[i] != null && string.Equals(bones[i].name, preferred[p], StringComparison.OrdinalIgnoreCase))
                        return bones[i];
                }
            }
            return modelRoot;
        }

        static Bounds TransformBounds(Matrix4x4 xf, Bounds b)
        {
            Vector3 c = b.center, e = b.extents;
            Vector3 wc = xf.MultiplyPoint3x4(c);
            Vector3 ax = xf.MultiplyVector(new Vector3(e.x, 0f, 0f));
            Vector3 ay = xf.MultiplyVector(new Vector3(0f, e.y, 0f));
            Vector3 az = xf.MultiplyVector(new Vector3(0f, 0f, e.z));
            Vector3 we = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(wc, we * 2f);
        }

        static int RemapBoneIdx(int idx, float weight, int[] remap, int fallback) =>
            weight > 0f && idx >= 0 && idx < remap.Length ? remap[idx] : fallback;

        static bool MatrixApproxEqual(in Matrix4x4 a, in Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (Mathf.Abs(a[i] - b[i]) > 1e-3f) return false;
            return true;
        }

        /// <summary>
        /// Repairs mixed triangle winding and recomputes position-welded smooth normals on a named
        /// <see cref="SkinnedMeshRenderer"/> whose source WC3 MDX duplicated opposite-winding triangles
        /// (e.g. Tohno Shiki / Qiye hands where FBX deduplication kept ~50% front- and ~50% back-facing
        /// polygons, causing broken normals and VFACE backface darkening in <c>HeroLitTwoSided</c>).
        /// Leaves unaffected components untouched and preserves vertices, UVs, bone weights, and bindposes.
        /// </summary>
        public static int RepairMixedWinding(GameObject root, string targetRendererName)
        {
            if (root == null || string.IsNullOrEmpty(targetRendererName)) return 0;

            SkinnedMeshRenderer targetSmr = null;
            var allSmrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < allSmrs.Length; i++)
            {
                if (allSmrs[i] != null && string.Equals(allSmrs[i].name, targetRendererName, StringComparison.Ordinal))
                {
                    targetSmr = allSmrs[i];
                    break;
                }
            }
            if (targetSmr == null || targetSmr.sharedMesh == null || targetSmr.sharedMesh.subMeshCount != 1)
                return 0;

            var mesh = targetSmr.sharedMesh;
            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(0);
            int triCount = tris.Length / 3;
            if (verts.Length == 0 || triCount == 0) return 0;

            // Group split seam vertices by exact local position so winding and smooth normals cross UV seams.
            var posId = new Dictionary<Vector3, int>(verts.Length);
            var vPosId = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                if (!posId.TryGetValue(verts[i], out int id))
                {
                    id = posId.Count;
                    posId[verts[i]] = id;
                }
                vPosId[i] = id;
            }

            // Undirected position edge -> signed triangle incidence (+(t+1) if a<b, -(t+1) if a>b).
            var edgeTris = new Dictionary<long, List<int>>(triCount * 2);
            for (int t = 0; t < triCount; t++)
            {
                int p0 = vPosId[tris[t * 3]];
                int p1 = vPosId[tris[t * 3 + 1]];
                int p2 = vPosId[tris[t * 3 + 2]];
                AddEdge(edgeTris, p0, p1, t);
                AddEdge(edgeTris, p1, p2, t);
                AddEdge(edgeTris, p2, p0, t);
            }

            var triAdj = new List<int>[triCount];
            for (int i = 0; i < triCount; i++) triAdj[i] = new List<int>(3);
            foreach (var kv in edgeTris)
            {
                var list = kv.Value;
                if (list.Count != 2) continue;
                int t0 = Math.Abs(list[0]) - 1;
                int t1 = Math.Abs(list[1]) - 1;
                if (t0 == t1) continue;
                // Same edge traversal direction means adjacent triangles have opposite winding.
                bool oppositeWinding = (list[0] > 0) == (list[1] > 0);
                triAdj[t0].Add(oppositeWinding ? -(t1 + 1) : (t1 + 1));
                triAdj[t1].Add(oppositeWinding ? -(t0 + 1) : (t0 + 1));
            }

            var comp = new int[triCount];
            for (int i = 0; i < triCount; i++) comp[i] = -1;
            var side = new int[triCount];
            var triFixed = new bool[triCount];
            var fixedPosSet = new HashSet<int>();
            var shellNormals = new Vector3[posId.Count];
            var queue = new Queue<int>(256);
            var members = new List<int>(256);
            int flippedCount = 0;

            // Pass 1: consistently orient each conflict-free manifold component that has mixed winding,
            // choosing outward orientation via centroid-relative signed volume (positive in Unity LH coords).
            for (int i = 0; i < triCount; i++)
            {
                if (comp[i] != -1) continue;
                members.Clear();
                queue.Clear();
                queue.Enqueue(i);
                comp[i] = i;
                side[i] = 1;
                int minusCount = 0;
                int conflicts = 0;

                while (queue.Count > 0)
                {
                    int u = queue.Dequeue();
                    members.Add(u);
                    if (side[u] < 0) minusCount++;
                    var adj = triAdj[u];
                    for (int k = 0; k < adj.Count; k++)
                    {
                        int enc = adj[k];
                        int v = Math.Abs(enc) - 1;
                        int expected = enc > 0 ? side[u] : -side[u];
                        if (comp[v] == -1)
                        {
                            comp[v] = i;
                            side[v] = expected;
                            queue.Enqueue(v);
                        }
                        else if (side[v] != expected)
                        {
                            conflicts++;
                        }
                    }
                }

                if (minusCount == 0 || conflicts > 0) continue;

                Vector3 centroid = Vector3.zero;
                for (int m = 0; m < members.Count; m++)
                {
                    int u = members[m];
                    centroid += (verts[tris[u * 3]] + verts[tris[u * 3 + 1]] + verts[tris[u * 3 + 2]]) * (1f / 3f);
                }
                centroid /= members.Count;

                double signedVol = 0.0;
                for (int m = 0; m < members.Count; m++)
                {
                    int u = members[m];
                    Vector3 a = verts[tris[u * 3]] - centroid;
                    Vector3 b = verts[tris[u * 3 + (side[u] > 0 ? 1 : 2)]] - centroid;
                    Vector3 c = verts[tris[u * 3 + (side[u] > 0 ? 2 : 1)]] - centroid;
                    signedVol += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
                }

                int desiredSide = signedVol >= 0.0 ? 1 : -1;
                for (int m = 0; m < members.Count; m++)
                {
                    int u = members[m];
                    triFixed[u] = true;
                    if (side[u] != desiredSide)
                    {
                        int tmp = tris[u * 3 + 1];
                        tris[u * 3 + 1] = tris[u * 3 + 2];
                        tris[u * 3 + 2] = tmp;
                        flippedCount++;
                    }
                    int i0 = tris[u * 3], i1 = tris[u * 3 + 1], i2 = tris[u * 3 + 2];
                    int p0 = vPosId[i0], p1 = vPosId[i1], p2 = vPosId[i2];
                    fixedPosSet.Add(p0);
                    fixedPosSet.Add(p1);
                    fixedPosSet.Add(p2);
                    Vector3 fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                    shellNormals[p0] += fn;
                    shellNormals[p1] += fn;
                    shellNormals[p2] += fn;
                }
            }

            if (fixedPosSet.Count == 0) return 0;

            // Pass 2: align tiny non-manifold knuckle/joint strips touching repaired shells with the outward shell normal
            // so Cull Off VFACE normal-flipping does not shade them dark.
            for (int t = 0; t < triCount; t++)
            {
                if (triFixed[t]) continue;
                int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
                int p0 = vPosId[i0], p1 = vPosId[i1], p2 = vPosId[i2];
                if (!fixedPosSet.Contains(p0) && !fixedPosSet.Contains(p1) && !fixedPosSet.Contains(p2))
                    continue;
                Vector3 refN = shellNormals[p0] + shellNormals[p1] + shellNormals[p2];
                if (refN.sqrMagnitude < 1e-12f) continue;
                Vector3 fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                if (Vector3.Dot(fn, refN) < 0f)
                {
                    tris[t * 3 + 1] = i2;
                    tris[t * 3 + 2] = i1;
                    flippedCount++;
                }
                fixedPosSet.Add(p0);
                fixedPosSet.Add(p1);
                fixedPosSet.Add(p2);
            }

            // Recompute area-weighted smooth normals across shared positions for repaired vertices only.
            var smoothNormals = new Vector3[posId.Count];
            for (int t = 0; t < triCount; t++)
            {
                int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
                int p0 = vPosId[i0], p1 = vPosId[i1], p2 = vPosId[i2];
                if (!fixedPosSet.Contains(p0) && !fixedPosSet.Contains(p1) && !fixedPosSet.Contains(p2))
                    continue;
                Vector3 fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                smoothNormals[p0] += fn;
                smoothNormals[p1] += fn;
                smoothNormals[p2] += fn;
            }

            var normals = mesh.normals;
            if (normals == null || normals.Length != verts.Length)
                normals = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                int pid = vPosId[i];
                if (!fixedPosSet.Contains(pid)) continue;
                Vector3 n = smoothNormals[pid];
                if (n.sqrMagnitude > 1e-12f) normals[i] = n.normalized;
            }

            mesh.SetTriangles(tris, 0, calculateBounds: false);
            mesh.normals = normals;
            if (mesh.tangents != null && mesh.tangents.Length == verts.Length)
                mesh.RecalculateTangents();
            return flippedCount;
        }

        static void AddEdge(Dictionary<long, List<int>> edgeTris, int a, int b, int triIndex)
        {
            if (a == b) return;
            long key = ((long)Math.Min(a, b) << 20) | (uint)Math.Max(a, b);
            if (!edgeTris.TryGetValue(key, out var list))
            {
                list = new List<int>(2);
                edgeTris[key] = list;
            }
            list.Add(a < b ? (triIndex + 1) : -(triIndex + 1));
        }
    }
}
