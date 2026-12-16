using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Clips a unit's enabled skinned and static meshes against an anatomical spine-aligned vertical plane,
    /// keeping held weapons/props intact, pooling directed cross-section contours across multi-geoset bodies,
    /// and emitting seared cross-section caps with rim distance masks plus dark cavity backing for single-sided parts.
    /// </summary>
    static partial class MeshBisector
    {
        public readonly struct BisectPart
        {
            public readonly Mesh Mesh;
            public readonly Material[] Materials;
            public readonly bool IsWeaponOrProp;
            public readonly bool UsesCutMaterial;

            public BisectPart(Mesh mesh, Material[] materials, bool isWeaponOrProp, bool usesCutMaterial)
            {
                Mesh = mesh;
                Materials = materials;
                IsWeaponOrProp = isWeaponOrProp;
                UsesCutMaterial = usesCutMaterial;
            }
        }

        public readonly struct CutFrame
        {
            public readonly Vector3 Origin;
            public readonly Vector3 Fwd;
            public readonly Vector3 Up;
            public readonly Vector3 Right;
            public readonly float MinHeight;
            public readonly float MaxHeight;

            public CutFrame(Vector3 origin, Vector3 fwd, Vector3 up, Vector3 right, float minHeight, float maxHeight)
            {
                Origin = origin;
                Fwd = fwd;
                Up = up;
                Right = right;
                MinHeight = minHeight;
                MaxHeight = maxHeight;
            }
        }

        enum PartClass : byte { SolidBody = 0, ThinSheet = 1, WholeProp = 2 }

        sealed class HalfBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(256);
            public readonly List<Vector3> Norms = new List<Vector3>(256);
            public readonly List<Vector2> Uvs = new List<Vector2>(256);
            public readonly List<Color32> Colors = new List<Color32>(256);
            public readonly List<int[]> SubTris = new List<int[]>(5);
            public readonly List<Material> SubMats = new List<Material>(5);
            public bool HasColors;
            public int TotalTris;

            public int AddVert(Vector3 v, Vector3 n, Vector2 uv, Color32 color = default, bool trackColor = false)
            {
                int idx = Verts.Count;
                Verts.Add(v);
                Norms.Add(n);
                Uvs.Add(uv);
                if (trackColor) HasColors = true;
                Colors.Add(color);
                return idx;
            }

            public void AppendDarkCavityBacking(List<int> singleSidedTris, Material cutMat)
            {
                if (cutMat == null || singleSidedTris == null || singleSidedTris.Count < 3) return;
                var backTris = new List<int>(singleSidedTris.Count);
                var cavityColor = new Color32(0, 255, 0, 255);
                for (int t = 0; t + 2 < singleSidedTris.Count; t += 3)
                {
                    int i0 = singleSidedTris[t], i1 = singleSidedTris[t + 1], i2 = singleSidedTris[t + 2];
                    Vector3 v0 = Verts[i0], v1 = Verts[i1], v2 = Verts[i2];
                    Vector3 fn = Vector3.Cross(v1 - v0, v2 - v0);
                    float mag2 = fn.sqrMagnitude;
                    if (mag2 < 1e-10f) continue;
                    fn /= Mathf.Sqrt(mag2);
                    Vector3 off = -fn * 0.0006f;
                    int b0 = AddVert(v0 + off, -fn, Uvs[i0], cavityColor, trackColor: true);
                    int b1 = AddVert(v1 + off, -fn, Uvs[i1], cavityColor, trackColor: true);
                    int b2 = AddVert(v2 + off, -fn, Uvs[i2], cavityColor, trackColor: true);
                    backTris.Add(b0);
                    backTris.Add(b2);
                    backTris.Add(b1);
                }
                if (backTris.Count > 0)
                {
                    SubTris.Add(backTris.ToArray());
                    SubMats.Add(cutMat);
                    TotalTris += backTris.Count;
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
                if (HasColors) m.SetColors(Colors);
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
            public Material[] SourceMaterials;
            public int[][] SubMeshTris;
            public PartClass Class;
            public bool FlippedWinding;
            public Vector3[] WorldVerts;
            public Vector3[] WorldNorms;
            public Vector2[] Uvs;
        }

        static Material cutMaterial;
        static Vector3[] supportDirections;

        static readonly string[] PropKeywords =
        {
            "gunblade", "harpoon", "scabbard", "holster", "sword", "katana",
            "spear", "weapon", "cigar", "glasses", "badge", "blade"
        };

        static readonly string[] ThinSheetKeywords =
        {
            "hair", "coat", "cape", "cloak", "scarf", "ribbon", "sukato", "eri", "skirt"
        };

        internal static void PrewarmAssets()
        {
            VfxPlayer.EnqueueMaterialWarmup(EnsureCutMaterial());
        }

        static Material EnsureCutMaterial()
        {
            if (cutMaterial != null) return cutMaterial;
            var shader = Resources.Load<Shader>("BisectionCut")
                ?? Shader.Find("Fbt/BisectionCut")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default");
            cutMaterial = new Material(shader) { name = "BisectionSearedCap", hideFlags = HideFlags.HideAndDontSave };
            if (cutMaterial.HasProperty("_Heat")) cutMaterial.SetFloat("_Heat", 1f);
            if (cutMaterial.HasProperty("_BaseColor")) cutMaterial.SetColor("_BaseColor", new Color(0.16f, 0.015f, 0.02f, 1f));
            return cutMaterial;
        }

        public static void DisposeAssets()
        {
            if (cutMaterial == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(cutMaterial);
            else UnityEngine.Object.DestroyImmediate(cutMaterial);
            cutMaterial = null;
        }

        static PartClass ClassifyRenderer(Renderer rend)
        {
            string n = rend != null ? rend.name : "";
            for (int i = 0; i < PropKeywords.Length; i++)
                if (n.IndexOf(PropKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0) return PartClass.WholeProp;
            for (int i = 0; i < ThinSheetKeywords.Length; i++)
                if (n.IndexOf(ThinSheetKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0) return PartClass.ThinSheet;
            return PartClass.SolidBody;
        }

        static bool IsTwoSidedMaterial(Material mat)
        {
            if (mat == null) return false;
            if (mat.shader != null && mat.shader.name.IndexOf("TwoSided", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (mat.HasProperty("_Cull") && mat.GetFloat("_Cull") < 0.5f) return true;
            return false;
        }

        static Transform ResolvePelvisBone(Transform root)
        {
            if (root == null) return null;
            var all = root.GetComponentsInChildren<Transform>(true);
            Transform chestFallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n.IndexOf("ref", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("attach", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("overhead", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.EndsWith("_end", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (n.IndexOf("pelvis", StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(n, "hips", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "hip", StringComparison.OrdinalIgnoreCase))
                    return all[i];
                if (chestFallback == null && (n.IndexOf("spine", StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(n, "chest", StringComparison.OrdinalIgnoreCase)))
                    chestFallback = all[i];
            }
            return chestFallback;
        }

        public static Vector3[] ComputeSupportPoints(List<BisectPart> parts, Vector3 cutRight)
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

            for (int pass = 0; pass < 2 && !any; pass++)
            {
                bool bodyOnly = pass == 0;
                for (int p = 0; p < parts.Count; p++)
                {
                    if (bodyOnly && parts[p].IsWeaponOrProp) continue;
                    var verts = parts[p].Mesh?.vertices;
                    if (verts == null || verts.Length == 0) continue;
                    int step = verts.Length > 2000 ? 3 : 1;
                    for (int i = 0; i < verts.Length; i += step)
                    {
                        Vector3 v = verts[i];
                        if (bodyOnly && (v.y < -0.06f || v.y > 2.25f || Mathf.Abs(Vector3.Dot(v, cutRight)) > 0.58f)) continue;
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
            Transform victimRoot,
            string loadout,
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 groundOrigin,
            Vector3 flatCutFwd,
            out CutFrame frame,
            List<BisectPart> leftParts,
            List<BisectPart> rightParts,
            Material[][] defaultMaterials = null)
        {
            leftParts.Clear();
            rightParts.Clear();
            Vector3 fwd = new Vector3(flatCutFwd.x, 0f, flatCutFwd.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            frame = new CutFrame(groundOrigin, fwd, Vector3.up, right, 0f, 1.7f);
            if (renderers == null || renderers.Length == 0) return false;

            var baked = new Mesh { name = "TempBisectBake" };
            var cutMat = EnsureCutMaterial();
            var items = new List<BakedData>(renderers.Length);

            try
            {
                float groundY = groundOrigin.y;
                float bodyLatSum = 0f;
                int bodyLatCount = 0;
                float minH = float.MaxValue, maxH = 0f;

                for (int r = 0; r < renderers.Length; r++)
                {
                    var rend = renderers[r];
                    if (rend == null || rend == skipRenderer || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                    int[][] subMeshTris;
                    Vector3[] worldVerts;
                    Vector3[] worldNorms;
                    Vector2[] uvs;
                    bool flippedWinding = false;

                    if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        baked.Clear();
                        // Legacy BakeMesh already includes skeleton scale with useScale=false; transform via pos+rot only.
                        // Read UVs and triangles directly from the baked mesh so non-readable sharedMeshes and blendshapes stay valid.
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

                    var partClass = ClassifyRenderer(rend);
                    if (partClass == PartClass.SolidBody)
                    {
                        for (int i = 0; i < worldVerts.Length; i++)
                        {
                            float h = worldVerts[i].y - groundY;
                            if (h < minH) minH = h;
                            if (h > maxH) maxH = h;
                            if (h < 0.40f || h > 1.55f) continue;
                            float lat = Vector3.Dot(worldVerts[i] - groundOrigin, right);
                            if (Mathf.Abs(lat) <= 0.36f) { bodyLatSum += lat; bodyLatCount++; }
                        }
                    }

                    // Prefer original opaque DefaultMaterials over temporary HeroTranslucent instances on stealthed units.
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

                if (items.Count == 0) return false;
                if (minH > maxH) { minH = 0f; maxH = 1.7f; }

                // Build anatomical spine-aligned cut plane passing cleanly through head & torso midline.
                Vector3 cutUp = Vector3.up;
                Vector3 planeAnchor = groundOrigin + Vector3.up * Mathf.Lerp(minH, maxH, 0.55f);
                var headBone = UnitViews.ResolveHeadBone(victimRoot, loadout);
                var pelvisBone = ResolvePelvisBone(victimRoot);
                if (headBone != null && pelvisBone != null && headBone.position.y > pelvisBone.position.y + 0.14f)
                {
                    Vector3 rawSpine = headBone.position - pelvisBone.position;
                    Vector3 projUp = rawSpine - fwd * Vector3.Dot(rawSpine, fwd);
                    if (projUp.sqrMagnitude > 1e-4f)
                    {
                        projUp.Normalize();
                        float tilt = Vector3.Angle(Vector3.up, projUp);
                        cutUp = tilt <= 12f ? projUp : Vector3.Slerp(Vector3.up, projUp, 12f / tilt).normalized;
                    }
                    planeAnchor = (pelvisBone.position + headBone.position) * 0.5f;
                }
                else if (headBone != null && bodyLatCount >= 12)
                {
                    Vector3 bodyMid = groundOrigin + right * Mathf.Clamp(bodyLatSum / bodyLatCount, -0.22f, 0.22f) + Vector3.up * 0.85f;
                    Vector3 rawSpine = headBone.position - bodyMid;
                    Vector3 projUp = rawSpine - fwd * Vector3.Dot(rawSpine, fwd);
                    if (projUp.sqrMagnitude > 1e-4f && headBone.position.y > bodyMid.y + 0.12f)
                    {
                        projUp.Normalize();
                        float tilt = Vector3.Angle(Vector3.up, projUp);
                        cutUp = tilt <= 12f ? projUp : Vector3.Slerp(Vector3.up, projUp, 12f / tilt).normalized;
                    }
                    planeAnchor = (bodyMid + headBone.position) * 0.5f;
                }
                else if (bodyLatCount >= 12)
                {
                    planeAnchor = groundOrigin + right * Mathf.Clamp(bodyLatSum / bodyLatCount, -0.22f, 0.22f) + Vector3.up * 0.9f;
                }

                Vector3 cutRight = Vector3.Cross(cutUp, fwd);
                cutRight = cutRight.sqrMagnitude > 1e-4f ? cutRight.normalized : right;
                cutUp = Vector3.Cross(fwd, cutRight).normalized;

                float tGround = (groundY - planeAnchor.y) / Mathf.Max(0.25f, cutUp.y);
                Vector3 origin = planeAnchor + cutUp * tGround;
                origin.y = groundY;
                frame = new CutFrame(origin, fwd, cutUp, cutRight, Mathf.Max(0f, minH), Mathf.Max(0.9f, maxH));

                var pooledSolidSegs = new List<(Vector3 a, Vector3 b)>(256);
                for (int idx = 0; idx < items.Count; idx++)
                    ClipRendererItem(items[idx], origin, cutRight, cutMat, pooledSolidSegs, leftParts, rightParts);

                if (pooledSolidSegs.Count >= 3 && cutMat != null)
                    BuildPooledCaps(pooledSolidSegs, fwd, cutUp, cutRight, cutMat, leftParts, rightParts);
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
            Vector3 cutRight,
            Material cutMat,
            List<(Vector3 a, Vector3 b)> pooledSolidSegs,
            List<BisectPart> leftParts,
            List<BisectPart> rightParts,
            bool pruneLowFootChips = true)
        {
            var worldVerts = it.WorldVerts;
            var worldNorms = it.WorldNorms;
            var uvs = it.Uvs;
            bool hasUvs = uvs != null && uvs.Length == worldVerts.Length;

            var dists = new float[worldVerts.Length];
            float signedSum = 0f;
            for (int i = 0; i < worldVerts.Length; i++)
            {
                float d = Vector3.Dot(worldVerts[i] - origin, cutRight);
                dists[i] = d;
                signedSum += d;
            }

            // Keep held weapons and rigid accessories intact on the half that holds their majority.
            if (it.Class == PartClass.WholeProp)
            {
                bool toRight = signedSum >= 0f;
                var b = new HalfBuilder();
                var srcMats = it.SourceMaterials;
                int subCount = it.SubMeshTris != null ? it.SubMeshTris.Length : 0;
                for (int i = 0; i < worldVerts.Length; i++)
                    b.AddVert(worldVerts[i] - origin, worldNorms[i], hasUvs ? uvs[i] : Vector2.zero);
                for (int s = 0; s < subCount; s++)
                {
                    var tris = it.SubMeshTris[s];
                    if (tris == null || tris.Length < 3) continue;
                    if (it.FlippedWinding)
                    {
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                            (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
                    }
                    b.SubTris.Add(tris);
                    b.SubMats.Add(srcMats != null && s < srcMats.Length ? srcMats[s] : null);
                    b.TotalTris += tris.Length;
                }
                var propMesh = b.Build($"BisectProp_{it.Rend.name}", out var propMats);
                if (propMesh != null)
                {
                    var part = new BisectPart(propMesh, propMats, isWeaponOrProp: true, usesCutMaterial: false);
                    if (toRight) rightParts.Add(part);
                    else leftParts.Add(part);
                }
                return;
            }

            var leftB = new HalfBuilder();
            var rightB = new HalfBuilder();
            var leftMap = new int[worldVerts.Length];
            var rightMap = new int[worldVerts.Length];
            for (int i = 0; i < worldVerts.Length; i++) leftMap[i] = rightMap[i] = -1;

            List<int> leftSingleSidedTris = null;
            List<int> rightSingleSidedTris = null;
            bool hadCut = false;
            bool emitCaps = it.Class == PartClass.SolidBody;
            var srcMaterials = it.SourceMaterials;
            int subMeshCount = it.SubMeshTris != null ? it.SubMeshTris.Length : 0;

            int MapOrig(HalfBuilder b, int[] map, int vIdx)
            {
                int m = map[vIdx];
                if (m >= 0) return m;
                m = b.AddVert(worldVerts[vIdx] - origin, worldNorms[vIdx], hasUvs ? uvs[vIdx] : Vector2.zero);
                map[vIdx] = m;
                return m;
            }

            for (int s = 0; s < subMeshCount; s++)
            {
                var tris = it.SubMeshTris[s];
                if (tris == null || tris.Length < 3) continue;
                var lTris = new List<int>(tris.Length / 2);
                var rTris = new List<int>(tris.Length / 2);
                var mat = srcMaterials != null && s < srcMaterials.Length ? srcMaterials[s] : null;
                bool needsCavity = it.Class == PartClass.SolidBody && !IsTwoSidedMaterial(mat);

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = it.FlippedWinding ? tris[t + 2] : tris[t + 1];
                    int i2 = it.FlippedWinding ? tris[t + 1] : tris[t + 2];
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
                        hadCut = true;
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

                        if (emitCaps && (pab - pac).sqrMagnitude > 1e-8f)
                        {
                            // Directed Left-cap boundary edge (CW in cut-plane UV for solid cross-sections);
                            // negative-scale winding was already normalized when reading (i0, i1, i2).
                            pooledSolidSegs.Add(aRight ? (pab, pac) : (pac, pab));
                        }
                    }
                }

                if (lTris.Count > 0)
                {
                    leftB.SubTris.Add(lTris.ToArray());
                    leftB.SubMats.Add(mat);
                    leftB.TotalTris += lTris.Count;
                    if (needsCavity) { leftSingleSidedTris ??= new List<int>(lTris.Count); leftSingleSidedTris.AddRange(lTris); }
                }
                if (rTris.Count > 0)
                {
                    rightB.SubTris.Add(rTris.ToArray());
                    rightB.SubMats.Add(mat);
                    rightB.TotalTris += rTris.Count;
                    if (needsCavity) { rightSingleSidedTris ??= new List<int>(rTris.Count); rightSingleSidedTris.AddRange(rTris); }
                }
            }

            // Prune tiny detached floating slivers (e.g. stray boot heels, fingertips, hem chips) before cavity/build.
            if (hadCut)
            {
                PruneTinyFloatingIslands(leftB, ref leftSingleSidedTris, pruneLowFootChips);
                PruneTinyFloatingIslands(rightB, ref rightSingleSidedTris, pruneLowFootChips);
            }

            // Dark shadow cavity backing ONLY for cut single-sided body renderers (never two-sided coats/hair/weapons!).
            bool leftHasCut = false, rightHasCut = false;
            if (hadCut && cutMat != null)
            {
                if (leftSingleSidedTris != null && leftSingleSidedTris.Count >= 3)
                {
                    leftB.AppendDarkCavityBacking(leftSingleSidedTris, cutMat);
                    leftHasCut = true;
                }
                if (rightSingleSidedTris != null && rightSingleSidedTris.Count >= 3)
                {
                    rightB.AppendDarkCavityBacking(rightSingleSidedTris, cutMat);
                    rightHasCut = true;
                }
            }

            var lMesh = leftB.Build($"BisectL_{it.Rend.name}", out var lMats);
            if (lMesh != null) leftParts.Add(new BisectPart(lMesh, lMats, isWeaponOrProp: false, usesCutMaterial: leftHasCut));
            var rMesh = rightB.Build($"BisectR_{it.Rend.name}", out var rMats);
            if (rMesh != null) rightParts.Add(new BisectPart(rMesh, rMats, isWeaponOrProp: false, usesCutMaterial: rightHasCut));
        }
    }
}
