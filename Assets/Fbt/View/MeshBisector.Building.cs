using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    static partial class MeshBisector
    {
        sealed class BuildingHalfBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(512);
            public readonly List<Vector3> Norms = new List<Vector3>(512);
            public readonly List<Vector4> Tangents = new List<Vector4>(512);
            public readonly List<Color32> Colors = new List<Color32>(512);
            public readonly List<Vector4>[] Uvs =
            {
                new List<Vector4>(512),
                new List<Vector4>(512),
                new List<Vector4>(512),
                new List<Vector4>(512),
            };
            public readonly bool[] HasUv = new bool[4];
            public bool HasTangents;
            public bool HasColors;
            public readonly List<int[]> SubTris = new List<int[]>(6);
            public readonly List<Material> SubMats = new List<Material>(6);
            public int TotalTris;

            public void Reset(bool hasTangents, bool hasColors, bool uv0, bool uv1, bool uv2, bool uv3)
            {
                Verts.Clear();
                Norms.Clear();
                Tangents.Clear();
                Colors.Clear();
                for (int ch = 0; ch < 4; ch++) Uvs[ch].Clear();
                HasTangents = hasTangents;
                HasColors = hasColors;
                HasUv[0] = uv0;
                HasUv[1] = uv1;
                HasUv[2] = uv2;
                HasUv[3] = uv3;
                SubTris.Clear();
                SubMats.Clear();
                TotalTris = 0;
            }

            public int AddVert(
                Vector3 pos,
                Vector3 norm,
                Vector4 tangent,
                Color32 color,
                Vector4 uv0,
                Vector4 uv1,
                Vector4 uv2,
                Vector4 uv3)
            {
                int idx = Verts.Count;
                Verts.Add(pos);
                Norms.Add(norm);
                if (HasTangents) Tangents.Add(tangent);
                if (HasColors) Colors.Add(color);
                if (HasUv[0]) Uvs[0].Add(uv0);
                if (HasUv[1]) Uvs[1].Add(uv1);
                if (HasUv[2]) Uvs[2].Add(uv2);
                if (HasUv[3]) Uvs[3].Add(uv3);
                return idx;
            }

            public Mesh BuildMesh(string name)
            {
                if (TotalTris < 3 || Verts.Count < 3 || SubTris.Count == 0) return null;
                var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                if (Verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(Verts);
                m.SetNormals(Norms);
                if (HasTangents && Tangents.Count == Verts.Count) m.SetTangents(Tangents);
                if (HasColors && Colors.Count == Verts.Count) m.SetColors(Colors);
                for (int ch = 0; ch < 4; ch++)
                {
                    if (HasUv[ch] && Uvs[ch].Count == Verts.Count)
                        m.SetUVs(ch, Uvs[ch]);
                }
                m.subMeshCount = SubTris.Count;
                for (int s = 0; s < SubTris.Count; s++)
                    m.SetTriangles(SubTris[s], s, false);
                m.RecalculateBounds();
                return m;
            }
        }

        static BuildingHalfBuilder buildingLeftBuilder;
        static BuildingHalfBuilder buildingRightBuilder;
        static readonly List<Vector4>[] scratchBuildingUvs =
        {
            new List<Vector4>(2048),
            new List<Vector4>(2048),
            new List<Vector4>(2048),
            new List<Vector4>(2048),
        };
        static readonly List<Vector4> scratchBuildingTangents = new List<Vector4>(2048);
        static readonly List<Color32> scratchBuildingColors = new List<Color32>(2048);
        static readonly List<(Vector2 a, Vector2 b)> scratchCapSegs2D = new List<(Vector2, Vector2)>(512);
        static readonly List<float> scratchCapUs = new List<float>(256);

        /// <summary>
        /// Slices a static Fuyuki building's renderers along vertical cut plane (<paramref name="origin"/>, <paramref name="cutRight"/>),
        /// preserving all 4 Vector4 UV channels (for <c>_VERTEX_PALETTE</c> facades &amp; night windows), normals, tangents, and vertex colors,
        /// and emitting solid glowing Death-Line cross-section caps on both halves.
        /// </summary>
        public static bool SliceBuildingRenderers(
            Renderer[] renderers,
            Vector3 origin,
            Vector3 cutFwd,
            Vector3 cutRight,
            Material cutCapMaterial,
            List<BisectPart> leftParts,
            List<BisectPart> rightParts,
            out float minCutU,
            out float maxCutU,
            out float maxCutY,
            float carveHalfGap = 0.42f)
        {
            leftParts.Clear();
            rightParts.Clear();
            minCutU = 0f;
            maxCutU = 0f;
            maxCutY = 0f;
            if (renderers == null || renderers.Length == 0) return false;
            float gap = Mathf.Max(0f, carveHalfGap);

            cutFwd = new Vector3(cutFwd.x, 0f, cutFwd.z);
            cutFwd = cutFwd.sqrMagnitude > 1e-6f ? cutFwd.normalized : Vector3.forward;
            cutRight = new Vector3(cutRight.x, 0f, cutRight.z);
            cutRight = cutRight.sqrMagnitude > 1e-6f ? cutRight.normalized : Vector3.Cross(Vector3.up, cutFwd).normalized;

            buildingLeftBuilder ??= new BuildingHalfBuilder();
            buildingRightBuilder ??= new BuildingHalfBuilder();
            scratchCapSegs2D.Clear();
            var rightCapSegs2D = new List<(Vector2 a, Vector2 b)>(512);

            float globalMinU = float.PositiveInfinity;
            float globalMaxU = float.NegativeInfinity;
            float globalMinY = 0f;
            float globalMaxY = 0f;

            for (int r = 0; r < renderers.Length; r++)
            {
                if (!(renderers[r] is MeshRenderer mr) || mr == null) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var srcMesh = mf.sharedMesh;
                int vCount = srcMesh.vertexCount;
                if (vCount < 3) continue;

                var subTris = GetOrCacheSubMeshTris(srcMesh, null);
                if (subTris == null || subTris.Length == 0) continue;

                scratchVerts.Clear();
                srcMesh.GetVertices(scratchVerts);
                if (scratchVerts.Count != vCount) continue;

                scratchNorms.Clear();
                srcMesh.GetNormals(scratchNorms);
                bool hasNorms = scratchNorms.Count == vCount;

                scratchBuildingTangents.Clear();
                srcMesh.GetTangents(scratchBuildingTangents);
                bool hasTangents = scratchBuildingTangents.Count == vCount;

                scratchBuildingColors.Clear();
                srcMesh.GetColors(scratchBuildingColors);
                bool hasColors = scratchBuildingColors.Count == vCount;

                bool[] hasUv = new bool[4];
                for (int ch = 0; ch < 4; ch++)
                {
                    scratchBuildingUvs[ch].Clear();
                    srcMesh.GetUVs(ch, scratchBuildingUvs[ch]);
                    hasUv[ch] = scratchBuildingUvs[ch].Count == vCount;
                }

                var tr = mr.transform;
                var l2w = tr.localToWorldMatrix;
                bool flipped = l2w.determinant < 0f;
                var normalMat = tr.worldToLocalMatrix.transpose;

                var localPos = new Vector3[vCount];
                var worldNorm = new Vector3[vCount];
                var worldTan = hasTangents ? new Vector4[vCount] : null;
                EnsureScratchLength(ref scratchDists, vCount);
                EnsureScratchLength(ref scratchLeftMap, vCount);
                EnsureScratchLength(ref scratchRightMap, vCount);

                for (int i = 0; i < vCount; i++)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(scratchVerts[i]);
                    Vector3 lp = wp - origin;
                    localPos[i] = lp;
                    scratchDists[i] = Vector3.Dot(lp, cutRight);
                    if (hasNorms)
                    {
                        Vector3 wn = normalMat.MultiplyVector(scratchNorms[i]);
                        worldNorm[i] = wn.sqrMagnitude > 1e-10f ? wn.normalized : Vector3.up;
                    }
                    else
                    {
                        worldNorm[i] = Vector3.up;
                    }
                    if (hasTangents)
                    {
                        Vector4 st = scratchBuildingTangents[i];
                        Vector3 wt = l2w.MultiplyVector(new Vector3(st.x, st.y, st.z));
                        wt = wt.sqrMagnitude > 1e-10f ? wt.normalized : Vector3.right;
                        worldTan[i] = new Vector4(wt.x, wt.y, wt.z, flipped ? -st.w : st.w);
                    }
                }

                var srcMats = mr.sharedMaterials;
                var lb = buildingLeftBuilder;
                var rb = buildingRightBuilder;
                lb.Reset(hasTangents, hasColors, hasUv[0], hasUv[1], hasUv[2], hasUv[3]);
                rb.Reset(hasTangents, hasColors, hasUv[0], hasUv[1], hasUv[2], hasUv[3]);

                for (int i = 0; i < vCount; i++)
                {
                    scratchLeftMap[i] = -1;
                    scratchRightMap[i] = -1;
                }

                int GetCopy(int srcIdx, bool toRight)
                {
                    int[] map = toRight ? scratchRightMap : scratchLeftMap;
                    int cached = map[srcIdx];
                    if (cached >= 0) return cached;
                    var b = toRight ? rb : lb;
                    int id = b.AddVert(
                        localPos[srcIdx],
                        worldNorm[srcIdx],
                        hasTangents ? worldTan[srcIdx] : default,
                        hasColors ? scratchBuildingColors[srcIdx] : default,
                        hasUv[0] ? scratchBuildingUvs[0][srcIdx] : default,
                        hasUv[1] ? scratchBuildingUvs[1][srcIdx] : default,
                        hasUv[2] ? scratchBuildingUvs[2][srcIdx] : default,
                        hasUv[3] ? scratchBuildingUvs[3][srcIdx] : default);
                    map[srcIdx] = id;
                    return id;
                }

                int AddLerp(int iA, int iB, float t, bool toRight, out Vector3 interpPos)
                {
                    var b = toRight ? rb : lb;
                    interpPos = Vector3.Lerp(localPos[iA], localPos[iB], t);
                    Vector3 n = Vector3.Lerp(worldNorm[iA], worldNorm[iB], t);
                    n = n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up;
                    Vector4 tan = default;
                    if (hasTangents)
                    {
                        Vector4 ta = worldTan[iA], tb = worldTan[iB];
                        Vector3 tv = Vector3.Lerp(new Vector3(ta.x, ta.y, ta.z), new Vector3(tb.x, tb.y, tb.z), t);
                        tv = tv.sqrMagnitude > 1e-10f ? tv.normalized : Vector3.right;
                        tan = new Vector4(tv.x, tv.y, tv.z, ta.w);
                    }
                    Color32 col = hasColors ? Color32.Lerp(scratchBuildingColors[iA], scratchBuildingColors[iB], t) : default;
                    return b.AddVert(
                        interpPos,
                        n,
                        tan,
                        col,
                        hasUv[0] ? Vector4.Lerp(scratchBuildingUvs[0][iA], scratchBuildingUvs[0][iB], t) : default,
                        hasUv[1] ? Vector4.Lerp(scratchBuildingUvs[1][iA], scratchBuildingUvs[1][iB], t) : default,
                        hasUv[2] ? Vector4.Lerp(scratchBuildingUvs[2][iA], scratchBuildingUvs[2][iB], t) : default,
                        hasUv[3] ? Vector4.Lerp(scratchBuildingUvs[3][iA], scratchBuildingUvs[3][iB], t) : default);
                }

                for (int s = 0; s < subTris.Length; s++)
                {
                    var tris = subTris[s];
                    if (tris == null || tris.Length < 3) continue;
                    Material mat = srcMats != null && s < srcMats.Length ? srcMats[s] : null;
                    if (mat == null) continue;

                    scratchLTris.Clear();
                    scratchRTris.Clear();

                    void ClipHalfTriangle(int i0, int i1, int i2, float planeOffset, bool keepGreater, List<int> dstTris, List<(Vector2 a, Vector2 b)> dstSegs)
                    {
                        float s0 = scratchDists[i0] - planeOffset;
                        float s1 = scratchDists[i1] - planeOffset;
                        float s2 = scratchDists[i2] - planeOffset;
                        bool k0 = keepGreater ? s0 >= 0f : s0 <= 0f;
                        bool k1 = keepGreater ? s1 >= 0f : s1 <= 0f;
                        bool k2 = keepGreater ? s2 >= 0f : s2 <= 0f;
                        int kept = (k0 ? 1 : 0) + (k1 ? 1 : 0) + (k2 ? 1 : 0);
                        if (kept == 0) return;
                        if (kept == 3)
                        {
                            dstTris.Add(GetCopy(i0, keepGreater));
                            dstTris.Add(GetCopy(i1, keepGreater));
                            dstTris.Add(GetCopy(i2, keepGreater));
                            return;
                        }

                        // Rotate so (ia) is the lone vertex (kept if kept==1, culled if kept==2).
                        bool loneKept = kept == 1;
                        int ia, ib, ic;
                        float da, db, dc;
                        if (k0 == loneKept) { ia = i0; ib = i1; ic = i2; da = s0; db = s1; dc = s2; }
                        else if (k1 == loneKept) { ia = i1; ib = i2; ic = i0; da = s1; db = s2; dc = s0; }
                        else { ia = i2; ib = i0; ic = i1; da = s2; db = s0; dc = s1; }

                        float tab = MathF.Abs(da - db) > 1e-6f ? Mathf.Clamp01(da / (da - db)) : 0.5f;
                        float tac = MathF.Abs(da - dc) > 1e-6f ? Mathf.Clamp01(da / (da - dc)) : 0.5f;
                        int ab = AddLerp(ia, ib, tab, keepGreater, out Vector3 pAb);
                        int ac = AddLerp(ia, ic, tac, keepGreater, out Vector3 pAc);

                        if (loneKept)
                        {
                            dstTris.Add(GetCopy(ia, keepGreater));
                            dstTris.Add(ab);
                            dstTris.Add(ac);
                        }
                        else
                        {
                            int copyB = GetCopy(ib, keepGreater);
                            int copyC = GetCopy(ic, keepGreater);
                            dstTris.Add(copyB);
                            dstTris.Add(copyC);
                            dstTris.Add(ac);
                            dstTris.Add(copyB);
                            dstTris.Add(ac);
                            dstTris.Add(ab);
                        }

                        float uA = Vector3.Dot(pAb, cutFwd);
                        float yA = pAb.y;
                        float uB = Vector3.Dot(pAc, cutFwd);
                        float yB = pAc.y;
                        if ((uA - uB) * (uA - uB) + (yA - yB) * (yA - yB) > 1e-5f)
                        {
                            dstSegs.Add((new Vector2(uA, yA), new Vector2(uB, yB)));
                            if (uA < globalMinU) globalMinU = uA;
                            if (uA > globalMaxU) globalMaxU = uA;
                            if (uB < globalMinU) globalMinU = uB;
                            if (uB > globalMaxU) globalMaxU = uB;
                            if (yA < globalMinY) globalMinY = yA;
                            if (yB < globalMinY) globalMinY = yB;
                            if (yA > globalMaxY) globalMaxY = yA;
                            if (yB > globalMaxY) globalMaxY = yB;
                        }
                    }

                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int i0 = tris[t];
                        int i1 = flipped ? tris[t + 2] : tris[t + 1];
                        int i2 = flipped ? tris[t + 1] : tris[t + 2];

                        ClipHalfTriangle(i0, i1, i2, -gap, keepGreater: false, scratchLTris, scratchCapSegs2D);
                        ClipHalfTriangle(i0, i1, i2, +gap, keepGreater: true, scratchRTris, rightCapSegs2D);
                    }

                    if (scratchLTris.Count >= 3)
                    {
                        lb.SubTris.Add(scratchLTris.ToArray());
                        lb.SubMats.Add(mat);
                        lb.TotalTris += scratchLTris.Count;
                    }
                    if (scratchRTris.Count >= 3)
                    {
                        rb.SubTris.Add(scratchRTris.ToArray());
                        rb.SubMats.Add(mat);
                        rb.TotalTris += scratchRTris.Count;
                    }
                }

                var leftMesh = lb.BuildMesh(mr.name + "_RiftL");
                if (leftMesh != null)
                    leftParts.Add(new BisectPart(leftMesh, lb.SubMats.ToArray(), false, false));

                var rightMesh = rb.BuildMesh(mr.name + "_RiftR");
                if (rightMesh != null)
                    rightParts.Add(new BisectPart(rightMesh, rb.SubMats.ToArray(), false, false));
            }

            if ((scratchCapSegs2D.Count >= 2 || rightCapSegs2D.Count >= 2)
                && globalMaxU > globalMinU + 0.10f && globalMaxY > globalMinY + 0.25f)
            {
                minCutU = globalMinU;
                maxCutU = globalMaxU;
                maxCutY = globalMaxY;
                if (cutCapMaterial != null)
                {
                    float capGroundY = Mathf.Min(globalMinY, 0f);
                    if (scratchCapSegs2D.Count >= 2)
                    {
                        var capL = BuildSingleBuildingSilhouetteCap(
                            scratchCapSegs2D, cutFwd, cutRight, -gap, isRightHalf: false, capGroundY);
                        if (capL != null)
                            leftParts.Add(new BisectPart(capL, new[] { cutCapMaterial }, false, true));
                    }
                    if (rightCapSegs2D.Count >= 2)
                    {
                        var capR = BuildSingleBuildingSilhouetteCap(
                            rightCapSegs2D, cutFwd, cutRight, +gap, isRightHalf: true, capGroundY);
                        if (capR != null)
                            rightParts.Add(new BisectPart(capR, new[] { cutCapMaterial }, false, true));
                    }
                }
            }

            scratchCapSegs2D.Clear();
            return leftParts.Count > 0 && rightParts.Count > 0;
        }

        /// <summary>
        /// Builds a solid, zero-hole vertical cross-section cap on one side of a carved building plane
        /// by sampling the exact upper roofline envelope down to ground level, with continuous glowing
        /// perimeter rim strips on all 4 edges (front wall, roofline, back wall, ground base) for <c>Fbt/BisectionCut</c>.
        /// </summary>
        static Mesh BuildSingleBuildingSilhouetteCap(
            List<(Vector2 a, Vector2 b)> segs,
            Vector3 cutFwd,
            Vector3 cutRight,
            float planeOffset,
            bool isRightHalf,
            float groundY)
        {
            float minU = float.PositiveInfinity;
            float maxU = float.NegativeInfinity;
            scratchCapUs.Clear();
            for (int i = 0; i < segs.Count; i++)
            {
                float ua = segs[i].a.x, ub = segs[i].b.x;
                scratchCapUs.Add(ua);
                scratchCapUs.Add(ub);
                if (ua < minU) minU = ua;
                if (ua > maxU) maxU = ua;
                if (ub < minU) minU = ub;
                if (ub > maxU) maxU = ub;
            }
            float span = maxU - minU;
            if (span < 0.08f) return null;

            int uniformSteps = Mathf.Clamp(Mathf.CeilToInt(span / 0.65f), 4, 48);
            for (int i = 0; i <= uniformSteps; i++)
                scratchCapUs.Add(minU + span * (i / (float)uniformSteps));
            scratchCapUs.Sort();

            // Deduplicate breakpoints within 2 cm.
            int uniqueCount = 0;
            for (int i = 0; i < scratchCapUs.Count; i++)
            {
                float u = scratchCapUs[i];
                if (uniqueCount == 0 || u - scratchCapUs[uniqueCount - 1] > 0.02f)
                    scratchCapUs[uniqueCount++] = u;
            }
            if (uniqueCount < 2) return null;

            bool SampleTopY(float sampleU, out float topY)
            {
                topY = float.NegativeInfinity;
                bool hit = false;
                for (int i = 0; i < segs.Count; i++)
                {
                    Vector2 a = segs[i].a;
                    Vector2 b = segs[i].b;
                    float lo = a.x < b.x ? a.x : b.x;
                    float hi = a.x < b.x ? b.x : a.x;
                    if (sampleU < lo - 0.005f || sampleU > hi + 0.005f) continue;
                    float dx = b.x - a.x;
                    float y = Mathf.Abs(dx) < 1e-4f
                        ? Mathf.Max(a.y, b.y)
                        : Mathf.Lerp(a.y, b.y, Mathf.Clamp01((sampleU - a.x) / dx));
                    if (y > topY) { topY = y; hit = true; }
                }
                return hit && topY > groundY + 0.15f;
            }

            // Gather active spans (skipping empty air gaps between wings).
            var rawSpans = new List<(float uL, float uR, float yL, float yR)>(uniqueCount);
            for (int i = 0; i < uniqueCount - 1; i++)
            {
                float uL = scratchCapUs[i];
                float uR = scratchCapUs[i + 1];
                float w = uR - uL;
                if (w < 0.015f) continue;
                float eps = Mathf.Min(0.01f, w * 0.2f);
                if (!SampleTopY(uL + eps, out float yL) || !SampleTopY(uR - eps, out float yR))
                    continue;
                rawSpans.Add((uL, uR, yL, yR));
            }
            if (rawSpans.Count == 0) return null;

            // Subdivide boundary spans with a smooth 0.36 m perimeter band so BuildingDeathRiftCap.shader can
            // render a surgical ~4 cm razor cut rim + velvet-ink bevel + organic inward fracture teeth on all 4 edges.
            const float RimW = 0.36f;
            const float RimH = 0.36f;
            var spans = new List<(float uL, float uR, float yL, float yR, float facadeL, float facadeR)>(rawSpans.Count + 8);
            float maxCapY = groundY + 0.25f;
            for (int i = 0; i < rawSpans.Count; i++)
            {
                var sp = rawSpans[i];
                if (sp.yL > maxCapY) maxCapY = sp.yL;
                if (sp.yR > maxCapY) maxCapY = sp.yR;
                bool isLeftEdge = i == 0 || (sp.uL - rawSpans[i - 1].uR) > 0.04f;
                bool isRightEdge = i == rawSpans.Count - 1 || (rawSpans[i + 1].uL - sp.uR) > 0.04f;
                float w = sp.uR - sp.uL;

                float curU = sp.uL;
                float curY = sp.yL;
                if (isLeftEdge && w > RimW * 1.35f)
                {
                    float nextU = sp.uL + RimW;
                    float nextY = Mathf.Lerp(sp.yL, sp.yR, RimW / w);
                    spans.Add((curU, nextU, curY, nextY, 1f, 0f));
                    curU = nextU;
                    curY = nextY;
                }
                if (isRightEdge && (sp.uR - curU) > RimW * 1.35f)
                {
                    float splitU = sp.uR - RimW;
                    float splitY = Mathf.Lerp(sp.yL, sp.yR, (splitU - sp.uL) / w);
                    spans.Add((curU, splitU, curY, splitY, isLeftEdge && curU == sp.uL ? 1f : 0f, 0f));
                    spans.Add((splitU, sp.uR, splitY, sp.yR, 0f, 1f));
                }
                else
                {
                    spans.Add((curU, sp.uR, curY, sp.yR,
                        isLeftEdge && curU == sp.uL ? 1f : 0f,
                        isRightEdge ? 1f : 0f));
                }
            }

            Vector3 normal = isRightHalf ? -cutRight : cutRight;
            Vector4 tangent = new Vector4(cutFwd.x, cutFwd.y, cutFwd.z, 1f);
            Vector3 planeBase = cutRight * planeOffset + normal * 0.002f;
            float invSpanU = 1f / Mathf.Max(0.10f, maxU - minU);
            float invSpanY = 1f / Mathf.Max(0.25f, maxCapY - groundY);

            var verts = new List<Vector3>(spans.Count * 12);
            var norms = new List<Vector3>(spans.Count * 12);
            var tans = new List<Vector4>(spans.Count * 12);
            var uv0s = new List<Vector2>(spans.Count * 12);
            var uv1s = new List<Vector2>(spans.Count * 12);
            var cols = new List<Color32>(spans.Count * 12);
            var tris = new List<int>(spans.Count * 24);

            int AddV(float u, float y, float roof01, float ground01, float facade01)
            {
                int id = verts.Count;
                verts.Add(planeBase + cutFwd * u + Vector3.up * y);
                norms.Add(normal);
                tans.Add(tangent);
                uv0s.Add(new Vector2(u, y));
                uv1s.Add(new Vector2(Mathf.Clamp01((u - minU) * invSpanU), Mathf.Clamp01((y - groundY) * invSpanY)));
                float rim01 = Mathf.Max(facade01, Mathf.Max(roof01, ground01));
                cols.Add(new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(rim01) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(roof01) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(ground01) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(facade01) * 255f)));
                return id;
            }

            void EmitQuad(int a, int b, int c, int d)
            {
                if (isRightHalf)
                {
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
                else
                {
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            for (int i = 0; i < spans.Count; i++)
            {
                var sp = spans[i];
                float hL = sp.yL - groundY;
                float hR = sp.yR - groundY;
                float rimBotL = groundY + Mathf.Min(RimH, hL * 0.34f);
                float rimBotR = groundY + Mathf.Min(RimH, hR * 0.34f);
                float rimTopL = sp.yL - Mathf.Min(RimH, hL * 0.34f);
                float rimTopR = sp.yR - Mathf.Min(RimH, hR * 0.34f);
                if (rimTopL < rimBotL) { float mid = 0.5f * (rimTopL + rimBotL); rimTopL = rimBotL = mid; }
                if (rimTopR < rimBotR) { float mid = 0.5f * (rimTopR + rimBotR); rimTopR = rimBotR = mid; }

                int b0 = AddV(sp.uL, groundY, 0f, 1f, sp.facadeL);
                int b1 = AddV(sp.uR, groundY, 0f, 1f, sp.facadeR);
                int m0 = AddV(sp.uL, rimBotL, 0f, 0f, sp.facadeL);
                int m1 = AddV(sp.uR, rimBotR, 0f, 0f, sp.facadeR);
                int t0 = AddV(sp.uL, rimTopL, 0f, 0f, sp.facadeL);
                int t1 = AddV(sp.uR, rimTopR, 0f, 0f, sp.facadeR);
                int top0 = AddV(sp.uL, sp.yL, 1f, 0f, sp.facadeL);
                int top1 = AddV(sp.uR, sp.yR, 1f, 0f, sp.facadeR);

                EmitQuad(b0, b1, m1, m0);
                EmitQuad(m0, m1, t1, t0);
                EmitQuad(t0, t1, top1, top0);
            }

            if (tris.Count < 3) return null;
            var mesh = new Mesh { name = isRightHalf ? "BuildingRiftCapR" : "BuildingRiftCapL", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTangents(tans);
            mesh.SetUVs(0, uv0s);
            mesh.SetUVs(1, uv1s);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
