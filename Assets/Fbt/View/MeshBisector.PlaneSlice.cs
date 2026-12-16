using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    static partial class MeshBisector
    {
        static readonly Dictionary<int, int[][]> cachedSubMeshTris = new Dictionary<int, int[][]>(64);

        static int[][] GetOrCacheSubMeshTris(Mesh srcMesh, Mesh fallbackBaked)
        {
            if (srcMesh != null)
            {
                bool cacheable = (srcMesh.hideFlags & HideFlags.DontSave) == 0;
                int id = cacheable ? srcMesh.GetInstanceID() : 0;
                if (cacheable && cachedSubMeshTris.TryGetValue(id, out var cached))
                    return cached;
                Mesh reader = srcMesh.isReadable ? srcMesh : fallbackBaked;
                if (reader == null) return null;
                int subCount = reader.subMeshCount;
                var tris = new int[subCount][];
                for (int s = 0; s < subCount; s++) tris[s] = reader.GetTriangles(s);
                if (cacheable) cachedSubMeshTris[id] = tris;
                return tris;
            }
            if (fallbackBaked == null) return null;
            int fbCount = fallbackBaked.subMeshCount;
            var fbTris = new int[fbCount][];
            for (int s = 0; s < fbCount; s++) fbTris[s] = fallbackBaked.GetTriangles(s);
            return fbTris;
        }

        /// <summary>
        /// Reusable snapshot of a unit's solid body renderers baked once per frame/batch.
        /// Keeps local vertices in reusable buffers (zero per-vertex world transforms, zero triangle copies)
        /// so multiple body-zipper slashes drape onto even 100k+ triangle heroes in ~1–2 ms total.
        /// </summary>
        public sealed class BakedBodySurface
        {
            internal sealed class Part
            {
                public readonly List<Vector3> LocalVerts = new List<Vector3>(2048);
                public int[][] SubMeshTris;
                public bool IsSkinned;
                public Vector3 SkinnedPos;
                public Quaternion SkinnedRot;
                public Quaternion SkinnedInvRot;
                public Matrix4x4 LocalToWorld;
                public Matrix4x4 WorldToLocal;
                public Vector3 LocalMin;
                public Vector3 LocalMax;
            }

            internal readonly List<Part> Parts = new List<Part>(8);
            internal int ActivePartCount;
            public Vector3 Centroid;
            public float MinY;
            public float MaxY;
            public bool Valid;

            static Mesh sharedScratchBakeMesh;

            internal static Mesh GetScratchBakeMesh()
            {
                if (sharedScratchBakeMesh == null)
                    sharedScratchBakeMesh = new Mesh { name = "TempSurfaceProjBake", hideFlags = HideFlags.HideAndDontSave };
                return sharedScratchBakeMesh;
            }

            internal static void DisposeScratchBakeMesh()
            {
                if (sharedScratchBakeMesh == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(sharedScratchBakeMesh);
                else UnityEngine.Object.DestroyImmediate(sharedScratchBakeMesh);
                sharedScratchBakeMesh = null;
            }

            public bool Capture(Renderer[] renderers, Renderer skipRenderer)
            {
                ActivePartCount = 0;
                Centroid = Vector3.zero;
                MinY = float.MaxValue;
                MaxY = float.MinValue;
                Valid = false;
                if (renderers == null || renderers.Length == 0) return false;

                var baked = GetScratchBakeMesh();
                Vector3 sum = Vector3.zero;
                int sampleCount = 0;

                for (int r = 0; r < renderers.Length; r++)
                {
                    var rend = renderers[r];
                    if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;
                    if (ClassifyRenderer(rend) != PartClass.SolidBody) continue;

                    Part part;
                    if (ActivePartCount < Parts.Count)
                    {
                        part = Parts[ActivePartCount];
                        part.LocalVerts.Clear();
                    }
                    else
                    {
                        part = new Part();
                        Parts.Add(part);
                    }

                    if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        baked.Clear();
                        smr.BakeMesh(baked, false);
                        baked.GetVertices(part.LocalVerts);
                        int vCount = part.LocalVerts.Count;
                        if (vCount < 3) continue;

                        part.SubMeshTris = GetOrCacheSubMeshTris(smr.sharedMesh, baked);
                        if (part.SubMeshTris == null || part.SubMeshTris.Length == 0) continue;

                        part.IsSkinned = true;
                        part.SkinnedPos = smr.transform.position;
                        part.SkinnedRot = smr.transform.rotation;
                        part.SkinnedInvRot = Quaternion.Inverse(part.SkinnedRot);

                        Vector3 mn = part.LocalVerts[0];
                        Vector3 mx = mn;
                        int step = vCount > 8000 ? 8 : (vCount > 2000 ? 3 : 1);
                        Vector3 p = part.SkinnedPos;
                        Quaternion q = part.SkinnedRot;
                        for (int i = 0; i < vCount; i += step)
                        {
                            Vector3 lv = part.LocalVerts[i];
                            if (lv.x < mn.x) mn.x = lv.x; else if (lv.x > mx.x) mx.x = lv.x;
                            if (lv.y < mn.y) mn.y = lv.y; else if (lv.y > mx.y) mx.y = lv.y;
                            if (lv.z < mn.z) mn.z = lv.z; else if (lv.z > mx.z) mx.z = lv.z;
                            Vector3 wp = p + q * lv;
                            if (wp.y < MinY) MinY = wp.y;
                            if (wp.y > MaxY) MaxY = wp.y;
                            sum += wp;
                            sampleCount++;
                        }
                        // Pad sampled AABB slightly so subsampled vertices never miss a ray near the silhouette edge.
                        Vector3 pad = new Vector3(0.08f, 0.08f, 0.08f);
                        part.LocalMin = mn - pad;
                        part.LocalMax = mx + pad;
                        ActivePartCount++;
                    }
                    else if (rend is MeshRenderer mr)
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                        var srcMesh = mf.sharedMesh;
                        srcMesh.GetVertices(part.LocalVerts);
                        int vCount = part.LocalVerts.Count;
                        if (vCount < 3) continue;

                        part.SubMeshTris = GetOrCacheSubMeshTris(srcMesh, null);
                        if (part.SubMeshTris == null || part.SubMeshTris.Length == 0) continue;

                        part.IsSkinned = false;
                        part.LocalToWorld = mr.transform.localToWorldMatrix;
                        part.WorldToLocal = mr.transform.worldToLocalMatrix;

                        var b = srcMesh.bounds;
                        part.LocalMin = b.min - new Vector3(0.02f, 0.02f, 0.02f);
                        part.LocalMax = b.max + new Vector3(0.02f, 0.02f, 0.02f);

                        int step = vCount > 8000 ? 8 : (vCount > 2000 ? 3 : 1);
                        for (int i = 0; i < vCount; i += step)
                        {
                            Vector3 wp = part.LocalToWorld.MultiplyPoint3x4(part.LocalVerts[i]);
                            if (wp.y < MinY) MinY = wp.y;
                            if (wp.y > MaxY) MaxY = wp.y;
                            sum += wp;
                            sampleCount++;
                        }
                        ActivePartCount++;
                    }
                }

                if (ActivePartCount == 0 || sampleCount == 0 || MaxY <= MinY + 0.1f) return false;
                Centroid = sum / sampleCount;
                Valid = true;
                return true;
            }
        }

        // Scratch arrays for zero-GC 2D strip-filtered surface projection.
        static float[] projVertU = new float[4096];
        static float[] projVertV = new float[4096];
        static byte[] projVertMask = new byte[4096];
        static float[] projGuideU = new float[64];
        static float[] projGuideV = new float[64];
        static float[] projGuideD = new float[64];
        static float[] projBestT = new float[64];
        static Vector3[] projBestN = new Vector3[64];
        static bool[] projHit = new bool[64];
        static Vector3[] projLocalGuides = new Vector3[64];
        static BakedBodySurface sharedSingleCallSurface;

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
            var baked = BakedBodySurface.GetScratchBakeMesh();
            var items = scratchBakedItems;
            items.Clear();
            scratchPooledSegs.Clear();

            try
            {
                CollectBakedRenderers(renderers, skipRenderer, defaultMaterials, baked, items, solidBodyOnly: false);
                if (items.Count == 0) return false;

                for (int i = 0; i < items.Count; i++)
                    ClipRendererItem(items[i], planeOrigin, nrm, capMaterial, scratchPooledSegs, negParts, posParts,
                        pruneLowFootChips: false, pruneFloatingIslands: false, emitCavityBacking: true);

                if (scratchPooledSegs.Count >= 3)
                {
                    BuildPooledCaps(scratchPooledSegs, axisX, axisY, nrm, capMaterial, negParts, posParts,
                        filterLowShin: false, centerLoopUvs: true, outLocalLoops: outLocalLoops);
                }
            }
            finally
            {
                items.Clear();
                scratchPooledSegs.Clear();
            }

            return (negParts != null && negParts.Count > 0) || (posParts != null && posParts.Count > 0);
        }

        /// <summary>
        /// Slices an existing list of procedural <see cref="BisectPart"/> meshes (offset by <paramref name="partsOrigin"/>)
        /// along an arbitrary 3D plane without spawning temporary GameObjects or polluting triangle caches.
        /// </summary>
        internal static bool ExtractPlaneHalvesFromParts(
            List<BisectPart> parts,
            Vector3 partsOrigin,
            Vector3 planeOrigin,
            Vector3 planeNormal,
            Vector3 planeHint,
            Material capMaterial,
            List<BisectPart> negParts,
            List<BisectPart> posParts,
            List<List<Vector3>> outLocalLoops = null)
        {
            negParts?.Clear();
            posParts?.Clear();
            outLocalLoops?.Clear();
            if (parts == null || parts.Count == 0) return false;

            BuildPlaneBasis(planeNormal, planeHint, out var nrm, out var axisX, out var axisY);
            var items = scratchBakedItems;
            items.Clear();
            scratchPooledSegs.Clear();

            try
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    var part = parts[i];
                    var mesh = part.Mesh;
                    if (mesh == null || !mesh.isReadable) continue;

                    scratchVerts.Clear();
                    mesh.GetVertices(scratchVerts);
                    int vCount = scratchVerts.Count;
                    if (vCount < 3) continue;

                    scratchNorms.Clear();
                    mesh.GetNormals(scratchNorms);
                    scratchUvs.Clear();
                    mesh.GetUVs(0, scratchUvs);
                    Vector2[] uvs = scratchUvs.Count == vCount ? scratchUvs.ToArray() : null;

                    int subCount = mesh.subMeshCount;
                    var subMeshTris = new int[subCount][];
                    for (int s = 0; s < subCount; s++) subMeshTris[s] = mesh.GetTriangles(s);

                    bool hasN = scratchNorms.Count == vCount;
                    var worldVerts = new Vector3[vCount];
                    var worldNorms = new Vector3[vCount];
                    for (int v = 0; v < vCount; v++)
                    {
                        worldVerts[v] = partsOrigin + scratchVerts[v];
                        if (hasN)
                        {
                            Vector3 wn = scratchNorms[v];
                            worldNorms[v] = wn.sqrMagnitude > 1e-10f ? wn.normalized : Vector3.up;
                        }
                        else worldNorms[v] = Vector3.up;
                    }

                    items.Add(new BakedData
                    {
                        Name = string.IsNullOrEmpty(mesh.name) ? $"P_{i}" : mesh.name,
                        SourceMaterials = part.Materials,
                        SubMeshTris = subMeshTris,
                        Class = part.IsWeaponOrProp ? PartClass.WholeProp : PartClass.SolidBody,
                        FlippedWinding = false,
                        WorldVerts = worldVerts,
                        WorldNorms = worldNorms,
                        Uvs = uvs,
                    });
                }

                if (items.Count == 0) return false;

                for (int i = 0; i < items.Count; i++)
                    ClipRendererItem(items[i], planeOrigin, nrm, capMaterial, scratchPooledSegs, negParts, posParts,
                        pruneLowFootChips: false, pruneFloatingIslands: false, emitCavityBacking: false);

                if (scratchPooledSegs.Count >= 3)
                {
                    BuildPooledCaps(scratchPooledSegs, axisX, axisY, nrm, capMaterial, negParts, posParts,
                        filterLowShin: false, centerLoopUvs: true, outLocalLoops: outLocalLoops);
                }
            }
            finally
            {
                items.Clear();
                scratchPooledSegs.Clear();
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
            var baked = BakedBodySurface.GetScratchBakeMesh();
            var items = scratchBakedItems;
            items.Clear();
            scratchPooledSegs.Clear();

            try
            {
                CollectBakedRenderers(renderers, skipRenderer, null, baked, items, solidBodyOnly: true);
                if (items.Count == 0) return false;

                for (int idx = 0; idx < items.Count; idx++)
                    CollectPlaneIntersectionSegments(items[idx], planeOrigin, nrm, scratchPooledSegs);

                if (scratchPooledSegs.Count >= 3)
                {
                    BuildPooledCaps(scratchPooledSegs, axisX, axisY, nrm, null, null, null,
                        filterLowShin: false, centerLoopUvs: false, outLocalLoops: outLocalLoops);
                }
            }
            finally
            {
                items.Clear();
                scratchPooledSegs.Clear();
            }

            return outLocalLoops.Count > 0;
        }

        static readonly List<Vector3> boundsScratchVerts = new List<Vector3>(4096);

        /// <summary>
        /// Computes vertical world bounds (minY, maxY) and horizontal centroid of a unit's solid body meshes.
        /// </summary>
        public static bool ComputeBodyBounds(Renderer[] renderers, Renderer skipRenderer, out Vector3 centroid, out float minY, out float maxY)
        {
            centroid = Vector3.zero;
            minY = float.MaxValue;
            maxY = float.MinValue;
            if (renderers == null || renderers.Length == 0) return false;

            var baked = BakedBodySurface.GetScratchBakeMesh();
            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;
                if (ClassifyRenderer(rend) != PartClass.SolidBody) continue;

                boundsScratchVerts.Clear();
                if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    baked.Clear();
                    smr.BakeMesh(baked, false);
                    baked.GetVertices(boundsScratchVerts);
                    int vCount = boundsScratchVerts.Count;
                    if (vCount < 3) continue;
                    Vector3 pos = smr.transform.position;
                    Quaternion rot = smr.transform.rotation;
                    int step = vCount > 8000 ? 8 : (vCount > 2000 ? 3 : 1);
                    for (int v = 0; v < vCount; v += step)
                    {
                        Vector3 p = pos + rot * boundsScratchVerts[v];
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                        sum += p;
                        count++;
                    }
                }
                else if (rend is MeshRenderer mr)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    mf.sharedMesh.GetVertices(boundsScratchVerts);
                    int vCount = boundsScratchVerts.Count;
                    if (vCount < 3) continue;
                    var l2w = mr.transform.localToWorldMatrix;
                    int step = vCount > 8000 ? 8 : (vCount > 2000 ? 3 : 1);
                    for (int v = 0; v < vCount; v += step)
                    {
                        Vector3 p = l2w.MultiplyPoint3x4(boundsScratchVerts[v]);
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                        sum += p;
                        count++;
                    }
                }
            }

            if (count == 0) return false;
            centroid = sum / count;
            return maxY > minY + 0.1f;
        }

        /// <summary>
        /// Projects a 3D guide curve onto the outer visible surface of a unit's real skinned/static body meshes
        /// from the front side, so body zippers drape directly over coats, chest armor, and cloth folds.
        /// </summary>
        public static bool ProjectCurveOntoSurface(
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3[] guidePoints,
            Vector3 rayDir,
            List<Vector3> outPositions,
            List<Vector3> outNormals)
        {
            sharedSingleCallSurface ??= new BakedBodySurface();
            if (!sharedSingleCallSurface.Capture(renderers, skipRenderer))
            {
                outPositions.Clear();
                outNormals.Clear();
                return false;
            }
            return ProjectCurveOntoSurface(sharedSingleCallSurface, guidePoints, rayDir, outPositions, outNormals);
        }

        /// <summary>
        /// Fast O(T) 2D strip-filtered parallel-ray projection against a pre-baked <see cref="BakedBodySurface"/>.
        /// Rejects ~98% of body triangles in one bitwise AND per triangle, eliminating multi-million Möller-Trumbore loops.
        /// </summary>
        public static bool ProjectCurveOntoSurface(
            BakedBodySurface surface,
            Vector3[] guidePoints,
            Vector3 rayDir,
            List<Vector3> outPositions,
            List<Vector3> outNormals)
        {
            outPositions.Clear();
            outNormals.Clear();
            if (surface == null || !surface.Valid || surface.ActivePartCount == 0 || guidePoints == null || guidePoints.Length < 2)
                return false;

            int kCount = guidePoints.Length;
            if (kCount > projGuideU.Length)
            {
                projGuideU = new float[kCount];
                projGuideV = new float[kCount];
                projGuideD = new float[kCount];
                projBestT = new float[kCount];
                projBestN = new Vector3[kCount];
                projHit = new bool[kCount];
                projLocalGuides = new Vector3[kCount];
            }

            Vector3 dir = rayDir.sqrMagnitude > 1e-6f ? rayDir.normalized : Vector3.forward;
            for (int p = 0; p < kCount; p++)
            {
                projBestT[p] = 2.60f;
                projBestN[p] = -dir;
                projHit[p] = false;
            }

            for (int itIdx = 0; itIdx < surface.ActivePartCount; itIdx++)
            {
                var part = surface.Parts[itIdx];
                var verts = part.LocalVerts;
                int vCount = verts.Count;
                if (vCount < 3 || part.SubMeshTris == null) continue;

                // Transform the K guide points and 1 ray direction into renderer-local space (instead of 100k vertices to world space).
                Vector3 lDirRaw;
                if (part.IsSkinned)
                {
                    Vector3 sp = part.SkinnedPos;
                    Quaternion invQ = part.SkinnedInvRot;
                    lDirRaw = invQ * dir;
                    for (int p = 0; p < kCount; p++)
                        projLocalGuides[p] = invQ * (guidePoints[p] - sp);
                }
                else
                {
                    var w2l = part.WorldToLocal;
                    lDirRaw = w2l.MultiplyVector(dir);
                    for (int p = 0; p < kCount; p++)
                        projLocalGuides[p] = w2l.MultiplyPoint3x4(guidePoints[p]);
                }

                float localDirMag = lDirRaw.magnitude;
                if (localDirMag < 1e-6f) continue;
                Vector3 lDir = lDirRaw / localDirMag;
                float worldDistPerLocal = 1f / localDirMag;

                // Quick local AABB reject against the swept bounding box of all rays.
                float backLocal = 1.35f * localDirMag;
                float fwdLocal = 1.25f * localDirMag;
                Vector3 rayMin = projLocalGuides[0];
                Vector3 rayMax = rayMin;
                for (int p = 1; p < kCount; p++)
                {
                    Vector3 gp = projLocalGuides[p];
                    if (gp.x < rayMin.x) rayMin.x = gp.x; else if (gp.x > rayMax.x) rayMax.x = gp.x;
                    if (gp.y < rayMin.y) rayMin.y = gp.y; else if (gp.y > rayMax.y) rayMax.y = gp.y;
                    if (gp.z < rayMin.z) rayMin.z = gp.z; else if (gp.z > rayMax.z) rayMax.z = gp.z;
                }
                Vector3 backOff = -lDir * backLocal;
                Vector3 fwdOff = lDir * fwdLocal;
                Vector3 sweptMin = Vector3.Min(rayMin + backOff, rayMin + fwdOff);
                Vector3 sweptMax = Vector3.Max(rayMax + backOff, rayMax + fwdOff);
                if (sweptMax.x < part.LocalMin.x || sweptMin.x > part.LocalMax.x
                    || sweptMax.y < part.LocalMin.y || sweptMin.y > part.LocalMax.y
                    || sweptMax.z < part.LocalMin.z || sweptMin.z > part.LocalMax.z)
                    continue;

                // Build 2D orthonormal plane (axU, axV) perpendicular to lDir so every parallel ray becomes a 2D point (gU, gV).
                Vector3 span = projLocalGuides[kCount - 1] - projLocalGuides[0];
                Vector3 uVec = span - lDir * Vector3.Dot(span, lDir);
                if (uVec.sqrMagnitude < 1e-6f)
                {
                    Vector3 fb = Mathf.Abs(lDir.y) < 0.9f ? Vector3.up : Vector3.right;
                    uVec = fb - lDir * Vector3.Dot(fb, lDir);
                }
                Vector3 axU = uVec.normalized;
                Vector3 axV = Vector3.Cross(lDir, axU).normalized;
                Vector3 lOrig = projLocalGuides[0];

                float curveUMin = float.MaxValue, curveUMax = float.MinValue;
                float curveVMin = float.MaxValue, curveVMax = float.MinValue;
                for (int p = 0; p < kCount; p++)
                {
                    Vector3 rel = projLocalGuides[p] - lOrig;
                    float gu = Vector3.Dot(rel, axU);
                    float gv = Vector3.Dot(rel, axV);
                    projGuideU[p] = gu;
                    projGuideV[p] = gv;
                    projGuideD[p] = Vector3.Dot(rel, lDir);
                    if (gu < curveUMin) curveUMin = gu;
                    if (gu > curveUMax) curveUMax = gu;
                    if (gv < curveVMin) curveVMin = gv;
                    if (gv > curveVMax) curveVMax = gv;
                }
                curveUMin -= 1e-4f;
                curveUMax += 1e-4f;
                curveVMin -= 1e-4f;
                curveVMax += 1e-4f;

                if (vCount > projVertU.Length)
                {
                    int newLen = Mathf.NextPowerOfTwo(vCount);
                    projVertU = new float[newLen];
                    projVertV = new float[newLen];
                    projVertMask = new byte[newLen];
                }

                float ox = lOrig.x, oy = lOrig.y, oz = lOrig.z;
                float ux = axU.x, uy = axU.y, uz = axU.z;
                float vx = axV.x, vy = axV.y, vz = axV.z;
                float dx = lDir.x, dy = lDir.y, dz = lDir.z;

                for (int i = 0; i < vCount; i++)
                {
                    Vector3 vp = verts[i];
                    float rx = vp.x - ox, ry = vp.y - oy, rz = vp.z - oz;
                    float u = rx * ux + ry * uy + rz * uz;
                    float v = rx * vx + ry * vy + rz * vz;
                    projVertU[i] = u;
                    projVertV[i] = v;
                    byte m = 0;
                    if (v < curveVMin) m = 1;
                    else if (v > curveVMax) m = 2;
                    if (u < curveUMin) m |= 4;
                    else if (u > curveUMax) m |= 8;
                    projVertMask[i] = m;
                }

                int subCount = part.SubMeshTris.Length;
                for (int s = 0; s < subCount; s++)
                {
                    var tris = part.SubMeshTris[s];
                    if (tris == null) continue;
                    int tLen = tris.Length;
                    for (int t = 0; t + 2 < tLen; t += 3)
                    {
                        int i0 = tris[t];
                        int i1 = tris[t + 1];
                        int i2 = tris[t + 2];
                        if ((projVertMask[i0] & projVertMask[i1] & projVertMask[i2]) != 0) continue;

                        float u0 = projVertU[i0], u1 = projVertU[i1], u2 = projVertU[i2];
                        float v0 = projVertV[i0], v1 = projVertV[i1], v2 = projVertV[i2];
                        float du1 = u1 - u0, dv1 = v1 - v0;
                        float du2 = u2 - u0, dv2 = v2 - v0;
                        float det = du1 * dv2 - du2 * dv1;
                        if (det > -1e-10f && det < 1e-10f) continue;

                        float triUMin = u0 < u1 ? (u0 < u2 ? u0 : u2) : (u1 < u2 ? u1 : u2);
                        float triUMax = u0 > u1 ? (u0 > u2 ? u0 : u2) : (u1 > u2 ? u1 : u2);
                        float triVMin = v0 < v1 ? (v0 < v2 ? v0 : v2) : (v1 < v2 ? v1 : v2);
                        float triVMax = v0 > v1 ? (v0 > v2 ? v0 : v2) : (v1 > v2 ? v1 : v2);

                        float invDet = 1f / det;
                        bool computedDepth = false;
                        float d0 = 0f, d1 = 0f, d2 = 0f;

                        for (int p = 0; p < kCount; p++)
                        {
                            float pu = projGuideU[p];
                            if (pu < triUMin || pu > triUMax) continue;
                            float pv = projGuideV[p];
                            if (pv < triVMin || pv > triVMax) continue;

                            float pdu = pu - u0;
                            float pdv = pv - v0;
                            float bu = (pdu * dv2 - du2 * pdv) * invDet;
                            if (bu < -1e-5f || bu > 1.00001f) continue;
                            float bv = (du1 * pdv - pdu * dv1) * invDet;
                            if (bv < -1e-5f || bu + bv > 1.00001f) continue;

                            if (!computedDepth)
                            {
                                Vector3 p0 = verts[i0], p1 = verts[i1], p2 = verts[i2];
                                d0 = (p0.x - ox) * dx + (p0.y - oy) * dy + (p0.z - oz) * dz;
                                d1 = (p1.x - ox) * dx + (p1.y - oy) * dy + (p1.z - oz) * dz;
                                d2 = (p2.x - ox) * dx + (p2.y - oy) * dy + (p2.z - oz) * dz;
                                computedDepth = true;
                            }

                            float bw = 1f - bu - bv;
                            float hitLocalD = d0 * bw + d1 * bu + d2 * bv;
                            float hitT = (hitLocalD - projGuideD[p]) * worldDistPerLocal + 1.35f;
                            if (hitT > 0.01f && hitT < projBestT[p])
                            {
                                projBestT[p] = hitT;
                                Vector3 fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                                Vector3 wn = part.IsSkinned ? (part.SkinnedRot * fn) : part.LocalToWorld.MultiplyVector(fn);
                                if (wn.sqrMagnitude < 1e-10f) wn = -dir;
                                else wn.Normalize();
                                if (Vector3.Dot(wn, dir) > 0f) wn = -wn;
                                projBestN[p] = wn;
                                projHit[p] = true;
                            }
                        }
                    }
                }
            }

            for (int p = 0; p < kCount; p++)
            {
                if (projHit[p] && projBestT[p] < 2.60f)
                {
                    Vector3 rayOrigin = guidePoints[p] - dir * 1.35f;
                    outPositions.Add(rayOrigin + dir * projBestT[p]);
                    outNormals.Add(Vector3.Slerp(projBestN[p], -dir, 0.38f).normalized);
                }
            }

            return outPositions.Count >= 4;
        }

        static void CollectBakedRenderers(
            Renderer[] renderers,
            Renderer skipRenderer,
            Material[][] defaultMaterials,
            Mesh baked,
            List<BakedData> items,
            bool solidBodyOnly)
        {
            bool needShadingData = !solidBodyOnly;
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                var partClass = ClassifyRenderer(rend);
                if (solidBodyOnly && partClass != PartClass.SolidBody) continue;

                int[][] subMeshTris;
                Vector3[] worldVerts;
                Vector3[] worldNorms = null;
                Vector2[] uvs = null;
                bool flippedWinding = false;

                if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    baked.Clear();
                    smr.BakeMesh(baked, false);
                    scratchVerts.Clear();
                    baked.GetVertices(scratchVerts);
                    int vCount = scratchVerts.Count;
                    if (vCount < 3) continue;
                    subMeshTris = GetOrCacheSubMeshTris(smr.sharedMesh, baked);
                    Vector3 p = smr.transform.position;
                    Quaternion q = smr.transform.rotation;
                    worldVerts = new Vector3[vCount];
                    if (needShadingData)
                    {
                        scratchNorms.Clear();
                        baked.GetNormals(scratchNorms);
                        scratchUvs.Clear();
                        baked.GetUVs(0, scratchUvs);
                        if (scratchUvs.Count != vCount && smr.sharedMesh.isReadable)
                        {
                            scratchUvs.Clear();
                            smr.sharedMesh.GetUVs(0, scratchUvs);
                        }
                        uvs = scratchUvs.Count == vCount ? scratchUvs.ToArray() : null;
                        bool hasN = scratchNorms.Count == vCount;
                        worldNorms = new Vector3[vCount];
                        for (int i = 0; i < vCount; i++)
                        {
                            worldVerts[i] = p + q * scratchVerts[i];
                            worldNorms[i] = hasN ? (q * scratchNorms[i]).normalized : Vector3.up;
                        }
                    }
                    else
                    {
                        for (int i = 0; i < vCount; i++)
                            worldVerts[i] = p + q * scratchVerts[i];
                    }
                }
                else if (rend is MeshRenderer mr)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var srcMesh = mf.sharedMesh;
                    scratchVerts.Clear();
                    srcMesh.GetVertices(scratchVerts);
                    int vCount = scratchVerts.Count;
                    if (vCount < 3) continue;
                    var tr = mr.transform;
                    flippedWinding = tr.localToWorldMatrix.determinant < 0f;
                    subMeshTris = GetOrCacheSubMeshTris(srcMesh, null);
                    worldVerts = new Vector3[vCount];
                    if (needShadingData)
                    {
                        scratchNorms.Clear();
                        srcMesh.GetNormals(scratchNorms);
                        scratchUvs.Clear();
                        srcMesh.GetUVs(0, scratchUvs);
                        uvs = scratchUvs.Count == vCount ? scratchUvs.ToArray() : null;
                        bool hasN = scratchNorms.Count == vCount;
                        var normalMat = tr.worldToLocalMatrix.transpose;
                        worldNorms = new Vector3[vCount];
                        for (int i = 0; i < vCount; i++)
                        {
                            worldVerts[i] = tr.TransformPoint(scratchVerts[i]);
                            if (hasN)
                            {
                                Vector3 wn = normalMat.MultiplyVector(scratchNorms[i]);
                                worldNorms[i] = wn.sqrMagnitude > 1e-10f ? wn.normalized : Vector3.up;
                            }
                            else worldNorms[i] = Vector3.up;
                        }
                    }
                    else
                    {
                        for (int i = 0; i < vCount; i++)
                            worldVerts[i] = tr.TransformPoint(scratchVerts[i]);
                    }
                }
                else continue;

                var srcMats = needShadingData
                    ? (defaultMaterials != null && r < defaultMaterials.Length && defaultMaterials[r] != null
                        ? defaultMaterials[r]
                        : rend.sharedMaterials)
                    : null;

                items.Add(new BakedData
                {
                    Name = rend.name,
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
            int vCount = worldVerts.Length;
            EnsureScratchLength(ref scratchDists, vCount);
            var dists = scratchDists;
            for (int i = 0; i < vCount; i++)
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
