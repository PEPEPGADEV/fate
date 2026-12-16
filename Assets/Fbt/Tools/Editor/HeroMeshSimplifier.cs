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
    }
}
