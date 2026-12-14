using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    static partial class MeshBisector
    {
        /// <summary>
        /// Builds a left-handed orthonormal basis on an arbitrary cut plane such that
        /// Cross(axisY, axisX) == planeNormal. For any CCW loop in (axisX, axisY),
        /// Cross(planeNormal, edgeTangent) always points OUTWARD from the body cross-section.
        /// </summary>
        public static void BuildPlaneBasis(Vector3 planeNormal, Vector3 hintDir, out Vector3 nrm, out Vector3 axisX, out Vector3 axisY)
        {
            nrm = planeNormal.sqrMagnitude > 1e-6f ? planeNormal.normalized : Vector3.up;
            Vector3 h = hintDir - nrm * Vector3.Dot(hintDir, nrm);
            if (h.sqrMagnitude < 1e-5f)
            {
                Vector3 fallback = Mathf.Abs(nrm.y) < 0.92f ? Vector3.up : Vector3.forward;
                h = fallback - nrm * Vector3.Dot(fallback, nrm);
            }
            axisY = h.normalized;
            // Unity left-handed: Cross(axisY, axisX) == nrm  =>  axisX = Cross(nrm, axisY)
            axisX = Vector3.Cross(nrm, axisY).normalized;
            axisY = Vector3.Cross(axisX, nrm).normalized;
        }

        /// <summary>
        /// Slices any unit's enabled skinned and static meshes along an arbitrary 3D plane (planeOrigin, planeNormal),
        /// capping solid cross-sections with a caller-supplied material (centered loop UVs + loop radius in color.b)
        /// and returning the exact ordered 3D boundary loops (in planeOrigin-relative coordinates, largest first).
        /// </summary>
        public static bool ExtractPlaneHalves(
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 planeOrigin,
            Vector3 planeNormal,
            Vector3 planeHint,
            Material capMaterial,
            List<BisectPart> negParts,
            List<BisectPart> posParts,
            List<List<Vector3>> outLocalLoops = null,
            Material[][] defaultMaterials = null)
        {
            negParts?.Clear();
            posParts?.Clear();
            outLocalLoops?.Clear();
            if (renderers == null || renderers.Length == 0) return false;

            BuildPlaneBasis(planeNormal, planeHint, out var nrm, out var axisX, out var axisY);
            var baked = new Mesh { name = "TempPlaneSliceBake" };
            var items = new List<BakedData>(renderers.Length);

            try
            {
                CollectBakedRenderers(renderers, skipRenderer, defaultMaterials, baked, items, solidBodyOnly: false);
                if (items.Count == 0) return false;

                var pooledSolidSegs = new List<(Vector3 a, Vector3 b)>(256);
                for (int i = 0; i < items.Count; i++)
                    ClipRendererItem(items[i], planeOrigin, nrm, capMaterial, pooledSolidSegs, negParts, posParts, pruneLowFootChips: false);

                if (pooledSolidSegs.Count >= 3)
                {
                    BuildPooledCaps(pooledSolidSegs, axisX, axisY, nrm, capMaterial, negParts, posParts,
                        filterLowShin: false, centerLoopUvs: true, outLocalLoops: outLocalLoops);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            return (negParts != null && negParts.Count > 0) || (posParts != null && posParts.Count > 0);
        }

        /// <summary>
        /// Lightweight read-only body contour extractor: intersects the character's solid body meshes
        /// with an arbitrary 3D plane (without splitting or allocating half-meshes) and returns clean
        /// closed 3D loops in planeOrigin-relative coordinates, largest enclosed area first.
        /// </summary>
        public static bool ExtractPlaneContours(
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 planeOrigin,
            Vector3 planeNormal,
            Vector3 planeHint,
            List<List<Vector3>> outLocalLoops)
        {
            outLocalLoops.Clear();
            if (renderers == null || renderers.Length == 0) return false;

            BuildPlaneBasis(planeNormal, planeHint, out var nrm, out var axisX, out var axisY);
            var baked = new Mesh { name = "TempContourBake" };
            var items = new List<BakedData>(renderers.Length);

            try
            {
                CollectBakedRenderers(renderers, skipRenderer, null, baked, items, solidBodyOnly: true);
                if (items.Count == 0) return false;

                var segs = new List<(Vector3 a, Vector3 b)>(256);
                for (int idx = 0; idx < items.Count; idx++)
                    CollectPlaneIntersectionSegments(items[idx], planeOrigin, nrm, segs);

                if (segs.Count >= 3)
                {
                    BuildPooledCaps(segs, axisX, axisY, nrm, null, null, null,
                        filterLowShin: false, centerLoopUvs: false, outLocalLoops: outLocalLoops);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            return outLocalLoops.Count > 0;
        }

        /// <summary>
        /// Computes vertical world bounds (minY, maxY) and horizontal centroid of a unit's solid body meshes.
        /// </summary>
        public static bool ComputeBodyBounds(Renderer[] renderers, Renderer skipRenderer, out Vector3 centroid, out float minY, out float maxY)
        {
            centroid = Vector3.zero;
            minY = float.MaxValue;
            maxY = float.MinValue;
            if (renderers == null || renderers.Length == 0) return false;

            var baked = new Mesh { name = "TempBoundsBake" };
            var items = new List<BakedData>(renderers.Length);
            try
            {
                CollectBakedRenderers(renderers, skipRenderer, null, baked, items, solidBodyOnly: true);
                if (items.Count == 0) return false;

                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    var verts = items[i].WorldVerts;
                    int step = verts.Length > 2000 ? 3 : 1;
                    for (int v = 0; v < verts.Length; v += step)
                    {
                        Vector3 p = verts[v];
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                        sum += p;
                        count++;
                    }
                }
                if (count == 0) return false;
                centroid = sum / count;
                return maxY > minY + 0.1f;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        /// <summary>
        /// Projects a 3D guide curve onto the outer visible surface of a unit's real skinned/static body meshes
        /// via ray-triangle intersection (Moller-Trumbore) from the front side, so body zippers drape directly
        /// over coats, chest armor, and cloth folds with zero air-gaps and zero cloak clipping!
        /// </summary>
        public static bool ProjectCurveOntoSurface(
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3[] guidePoints,
            Vector3 rayDir,
            List<Vector3> outPositions,
            List<Vector3> outNormals)
        {
            outPositions.Clear();
            outNormals.Clear();
            if (renderers == null || guidePoints == null || guidePoints.Length < 2) return false;

            Vector3 dir = rayDir.sqrMagnitude > 1e-6f ? rayDir.normalized : Vector3.forward;
            var baked = new Mesh { name = "TempSurfaceProjBake" };
            var items = new List<BakedData>(renderers.Length);

            try
            {
                CollectBakedRenderers(renderers, skipRenderer, null, baked, items, solidBodyOnly: true);
                if (items.Count == 0) return false;

                // Precompute per-renderer world AABB for fast rejection
                var aabbMin = new Vector3[items.Count];
                var aabbMax = new Vector3[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    var verts = items[i].WorldVerts;
                    Vector3 mn = verts[0], mx = verts[0];
                    for (int v = 1; v < verts.Length; v++)
                    {
                        mn = Vector3.Min(mn, verts[v]);
                        mx = Vector3.Max(mx, verts[v]);
                    }
                    aabbMin[i] = mn;
                    aabbMax[i] = mx;
                }

                for (int pIdx = 0; pIdx < guidePoints.Length; pIdx++)
                {
                    // Start ray 1.35m in front of guide point and shoot straight inward along +dir
                    Vector3 rayOrigin = guidePoints[pIdx] - dir * 1.35f;
                    float bestT = float.MaxValue;
                    Vector3 bestN = -dir;
                    bool hit = false;

                    for (int itIdx = 0; itIdx < items.Count; itIdx++)
                    {
                        if (!RayIntersectsAabb(rayOrigin, dir, aabbMin[itIdx], aabbMax[itIdx], bestT)) continue;
                        var it = items[itIdx];
                        var verts = it.WorldVerts;
                        var norms = it.WorldNorms;
                        int subCount = it.SubMeshTris != null ? it.SubMeshTris.Length : 0;

                        for (int s = 0; s < subCount; s++)
                        {
                            var tris = it.SubMeshTris[s];
                            if (tris == null) continue;
                            for (int t = 0; t + 2 < tris.Length; t += 3)
                            {
                                int i0 = tris[t];
                                int i1 = it.FlippedWinding ? tris[t + 2] : tris[t + 1];
                                int i2 = it.FlippedWinding ? tris[t + 1] : tris[t + 2];
                                Vector3 v0 = verts[i0], v1 = verts[i1], v2 = verts[i2];

                                if (RayIntersectsTriangle(rayOrigin, dir, v0, v1, v2, bestT, out float hitT, out float u, out float v))
                                {
                                    bestT = hitT;
                                    float w = 1f - u - v;
                                    Vector3 n = (norms[i0] * w + norms[i1] * u + norms[i2] * v);
                                    if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(v1 - v0, v2 - v0);
                                    n.Normalize();
                                    if (Vector3.Dot(n, dir) > 0f) n = -n; // always face outward toward ray origin
                                    bestN = n;
                                    hit = true;
                                }
                            }
                        }
                    }

                    if (hit && bestT < 2.60f)
                    {
                        outPositions.Add(rayOrigin + dir * bestT);
                        // Blend true surface normal gently with outward ray direction so zippers stay crisp over sharp coat wrinkles
                        outNormals.Add(Vector3.Slerp(bestN, -dir, 0.38f).normalized);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            return outPositions.Count >= 4;
        }

        static bool RayIntersectsAabb(Vector3 orig, Vector3 dir, Vector3 mn, Vector3 mx, float maxT)
        {
            float tmin = 0f, tmax = maxT;
            for (int a = 0; a < 3; a++)
            {
                float d = dir[a];
                if (Mathf.Abs(d) < 1e-6f)
                {
                    if (orig[a] < mn[a] || orig[a] > mx[a]) return false;
                }
                else
                {
                    float inv = 1f / d;
                    float t0 = (mn[a] - orig[a]) * inv;
                    float t1 = (mx[a] - orig[a]) * inv;
                    if (t0 > t1) (t0, t1) = (t1, t0);
                    if (t0 > tmin) tmin = t0;
                    if (t1 < tmax) tmax = t1;
                    if (tmax < tmin) return false;
                }
            }
            return true;
        }

        static bool RayIntersectsTriangle(
            Vector3 orig, Vector3 dir, Vector3 v0, Vector3 v1, Vector3 v2, float maxT,
            out float t, out float u, out float v)
        {
            t = u = v = 0f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 pvec = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, pvec);
            if (Mathf.Abs(det) < 1e-7f) return false;

            float invDet = 1f / det;
            Vector3 tvec = orig - v0;
            u = Vector3.Dot(tvec, pvec) * invDet;
            if (u < 0f || u > 1f) return false;

            Vector3 qvec = Vector3.Cross(tvec, e1);
            v = Vector3.Dot(dir, qvec) * invDet;
            if (v < 0f || u + v > 1f) return false;

            t = Vector3.Dot(e2, qvec) * invDet;
            return t > 0.01f && t < maxT;
        }

        static void CollectBakedRenderers(
            Renderer[] renderers,
            Renderer skipRenderer,
            Material[][] defaultMaterials,
            Mesh baked,
            List<BakedData> items,
            bool solidBodyOnly)
        {
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                var partClass = ClassifyRenderer(rend);
                if (solidBodyOnly && partClass != PartClass.SolidBody) continue;

                int[][] subMeshTris;
                Vector3[] worldVerts;
                Vector3[] worldNorms;
                Vector2[] uvs;
                bool flippedWinding = false;

                if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    baked.Clear();
                    smr.BakeMesh(baked, false);
                    var bv = baked.vertices;
                    if (bv == null || bv.Length < 3) continue;
                    var bn = baked.normals;
                    uvs = baked.uv;
                    if ((uvs == null || uvs.Length != bv.Length) && smr.sharedMesh.isReadable) uvs = smr.sharedMesh.uv;
                    int subCount = baked.subMeshCount;
                    subMeshTris = new int[subCount][];
                    for (int s = 0; s < subCount; s++) subMeshTris[s] = baked.GetTriangles(s);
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
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var srcMesh = mf.sharedMesh;
                    var bv = srcMesh.vertices;
                    if (bv == null || bv.Length < 3) continue;
                    var bn = srcMesh.normals;
                    uvs = srcMesh.uv;
                    int subCount = srcMesh.subMeshCount;
                    subMeshTris = new int[subCount][];
                    for (int s = 0; s < subCount; s++) subMeshTris[s] = srcMesh.GetTriangles(s);
                    bool hasN = bn != null && bn.Length == bv.Length;
                    var tr = mr.transform;
                    flippedWinding = tr.localToWorldMatrix.determinant < 0f;
                    var normalMat = tr.worldToLocalMatrix.transpose;
                    worldVerts = new Vector3[bv.Length];
                    worldNorms = new Vector3[bv.Length];
                    for (int i = 0; i < bv.Length; i++)
                    {
                        worldVerts[i] = tr.TransformPoint(bv[i]);
                        if (hasN)
                        {
                            Vector3 wn = normalMat.MultiplyVector(bn[i]);
                            worldNorms[i] = wn.sqrMagnitude > 1e-10f ? wn.normalized : Vector3.up;
                        }
                        else worldNorms[i] = Vector3.up;
                    }
                }
                else continue;

                var srcMats = defaultMaterials != null && r < defaultMaterials.Length && defaultMaterials[r] != null
                    ? defaultMaterials[r]
                    : rend.sharedMaterials;

                items.Add(new BakedData
                {
                    Rend = rend,
                    SourceMaterials = srcMats,
                    SubMeshTris = subMeshTris,
                    Class = partClass,
                    FlippedWinding = flippedWinding,
                    WorldVerts = worldVerts,
                    WorldNorms = worldNorms,
                    Uvs = uvs,
                });
            }
        }

        static void CollectPlaneIntersectionSegments(
            BakedData it,
            Vector3 origin,
            Vector3 planeNormal,
            List<(Vector3 a, Vector3 b)> segs)
        {
            var worldVerts = it.WorldVerts;
            var dists = new float[worldVerts.Length];
            for (int i = 0; i < worldVerts.Length; i++)
                dists[i] = Vector3.Dot(worldVerts[i] - origin, planeNormal);

            int subCount = it.SubMeshTris != null ? it.SubMeshTris.Length : 0;
            for (int s = 0; s < subCount; s++)
            {
                var tris = it.SubMeshTris[s];
                if (tris == null || tris.Length < 3) continue;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = it.FlippedWinding ? tris[t + 2] : tris[t + 1];
                    int i2 = it.FlippedWinding ? tris[t + 1] : tris[t + 2];
                    bool r0 = dists[i0] >= 0f, r1 = dists[i1] >= 0f, r2 = dists[i2] >= 0f;
                    if ((r0 && r1 && r2) || (!r0 && !r1 && !r2)) continue;

                    int a, b, c;
                    bool aPos;
                    if (r0 != r1 && r0 != r2) { a = i0; b = i1; c = i2; aPos = r0; }
                    else if (r1 != r0 && r1 != r2) { a = i1; b = i2; c = i0; aPos = r1; }
                    else { a = i2; b = i0; c = i1; aPos = r2; }

                    float da = dists[a], db = dists[b], dc = dists[c];
                    float tab = Mathf.Clamp01(da / (da - db));
                    float tac = Mathf.Clamp01(da / (da - dc));
                    Vector3 pab = Vector3.Lerp(worldVerts[a], worldVerts[b], tab) - origin;
                    Vector3 pac = Vector3.Lerp(worldVerts[a], worldVerts[c], tac) - origin;
                    if ((pab - pac).sqrMagnitude > 1e-8f)
                        segs.Add(aPos ? (pab, pac) : (pac, pab));
                }
            }
        }
    }
}
