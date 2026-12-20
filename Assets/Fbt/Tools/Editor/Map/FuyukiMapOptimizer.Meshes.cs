using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    public static partial class FuyukiMapOptimizer
    {
        struct QuantKey : IEquatable<QuantKey>
        {
            public readonly int Px, Py, Pz, Nx, Ny, Nz, U0x, U0y, U1x, U1y, U2x, U2y;
            public QuantKey(Vector3 p, Vector3 n, Vector2 uv0, Vector4 p1, Vector4 p2)
            {
                Px = Mathf.RoundToInt(p.x * 2000f);
                Py = Mathf.RoundToInt(p.y * 2000f);
                Pz = Mathf.RoundToInt(p.z * 2000f);
                Nx = Mathf.RoundToInt(n.x * 256f);
                Ny = Mathf.RoundToInt(n.y * 256f);
                Nz = Mathf.RoundToInt(n.z * 256f);
                U0x = Mathf.RoundToInt(uv0.x * 2048f);
                U0y = Mathf.RoundToInt(uv0.y * 2048f);
                U1x = Mathf.RoundToInt((p1.x * 3f + p1.y * 5f + p1.z * 7f + p1.w * 11f) * 512f);
                U1y = Mathf.RoundToInt(p1.w * 512f);
                U2x = Mathf.RoundToInt((p2.x * 3f + p2.y * 5f + p2.z * 7f) * 256f);
                U2y = Mathf.RoundToInt(p2.w * 512f);
            }

            public bool Equals(QuantKey o) =>
                Px == o.Px && Py == o.Py && Pz == o.Pz
                && Nx == o.Nx && Ny == o.Ny && Nz == o.Nz
                && U0x == o.U0x && U0y == o.U0y
                && U1x == o.U1x && U1y == o.U1y
                && U2x == o.U2x && U2y == o.U2y;

            public override bool Equals(object obj) => obj is QuantKey o && Equals(o);
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Px * 73856093 ^ Py * 19349663 ^ Pz * 83492791;
                    h = (h * 397) ^ (Nx * 31 + Ny * 17 + Nz);
                    h = (h * 397) ^ (U0x * 31 + U0y);
                    h = (h * 397) ^ (U1x * 31 + U2x);
                    return h;
                }
            }
        }

        sealed class SubmeshAccum
        {
            public Material Material;
            public bool IsPalette;
            public readonly List<Vector3> Pos = new List<Vector3>();
            public readonly List<Vector3> Nrm = new List<Vector3>();
            public readonly List<Vector4> Tan = new List<Vector4>();
            public readonly List<Vector2> Uv0 = new List<Vector2>();
            public readonly List<Vector4> Pal1 = new List<Vector4>();
            public readonly List<Vector4> Pal2 = new List<Vector4>();
            public readonly List<int> Tris = new List<int>();
            public readonly Dictionary<QuantKey, int> WeldMap = new Dictionary<QuantKey, int>();

            public int AddWelded(Vector3 p, Vector3 n, Vector4 t, Vector2 uv0, Vector4 pal1, Vector4 pal2)
            {
                var key = new QuantKey(p, n, uv0, pal1, pal2);
                if (WeldMap.TryGetValue(key, out int idx)) return idx;
                idx = Pos.Count;
                Pos.Add(p);
                Nrm.Add(n);
                Tan.Add(t);
                Uv0.Add(uv0);
                if (IsPalette) { Pal1.Add(pal1); Pal2.Add(pal2); }
                WeldMap[key] = idx;
                return idx;
            }
        }

        sealed class TreeSubAccum
        {
            public Material Material;
            public bool IsLeaf;
            public readonly List<Vector3> Pos = new List<Vector3>();
            public readonly List<Vector3> Nrm = new List<Vector3>();
            public readonly List<Vector2> Uv0 = new List<Vector2>();
            public readonly List<Vector2> Uv1 = new List<Vector2>();
            public readonly List<Vector4> Uv2 = new List<Vector4>();
            public readonly List<Vector4> Uv3 = new List<Vector4>();
            public readonly List<Color> Col = new List<Color>();
            public readonly List<int> Tris = new List<int>();
        }

        sealed class CellBucket
        {
            public readonly List<SubmeshAccum> List = new List<SubmeshAccum>();
            public SubmeshAccum PalBack;
            public SubmeshAccum PalTwoSided;
            public readonly Dictionary<Material, SubmeshAccum> ByMat = new Dictionary<Material, SubmeshAccum>();

            public SubmeshAccum GetPalette(bool twoSided, Material paletteMat, Material paletteTwoSidedMat)
            {
                if (twoSided)
                {
                    if (PalTwoSided == null)
                    {
                        PalTwoSided = new SubmeshAccum { Material = paletteTwoSidedMat, IsPalette = true };
                        List.Add(PalTwoSided);
                    }
                    return PalTwoSided;
                }
                if (PalBack == null)
                {
                    PalBack = new SubmeshAccum { Material = paletteMat, IsPalette = true };
                    List.Add(PalBack);
                }
                return PalBack;
            }

            public SubmeshAccum GetMaterial(Material m)
            {
                if (!ByMat.TryGetValue(m, out var acc))
                {
                    acc = new SubmeshAccum { Material = m, IsPalette = false };
                    ByMat[m] = acc;
                    List.Add(acc);
                }
                return acc;
            }
        }

        static void OptimizeLayerBuildingsAndMegaMeshes(
            string prefabPath,
            FuyukiOrigBindings bindings,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Action<Mesh> registerMesh,
            ref int mergedBuildings,
            ref int savedSubmeshes,
            ref int megaChunks,
            ref int shadowProxyChunks,
            ref int shadowSavedSubmeshes)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var chunkRoot = new GameObject($"{root.name}{OptChunkContainerSuffix}");
                chunkRoot.transform.SetParent(root.transform, false);

                var meshCache = new Dictionary<string, (Mesh mesh, Material[] mats)>(StringComparer.Ordinal);
                var recordedBindings = new HashSet<MeshRenderer>();
                var shadowCells = new Dictionary<(int cx, int cz), CellBucket>();
                var staticShadowCells = new Dictionary<(int cx, int cz), CellBucket>();
                var staticNoShadowCells = new Dictionary<(int cx, int cz), CellBucket>();
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);

                foreach (var mr in renderers)
                {
                    if (mr == null || mr.transform.IsChildOf(chunkRoot.transform)) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;

                    string nm = mr.gameObject.name;
                    if (ChunkedMegaMeshNames.Contains(nm))
                    {
                        if (!mr.gameObject.activeInHierarchy) continue;
                        ShadowCastingMode shMode = nm == "poles_and_wires" ? ShadowCastingMode.Off : mr.shadowCastingMode;
                        bool routeShadowsToProxy = shMode == ShadowCastingMode.On && !IsDynamicPropMesh(nm);
                        megaChunks += BuildSpatialChunksForMegaMesh(
                            mr, mf.sharedMesh, chunkRoot.transform, 24f, shMode, glowMap, paletteMat, paletteTwoSidedMat,
                            routeShadowsToProxy ? shadowCells : null, registerMesh, ref shadowSavedSubmeshes);
                        mr.enabled = false;
                        continue;
                    }

                    if (IsStaticSpatialBatchable(root.name, mr))
                    {
                        bindings.Entries.Add(new FuyukiOrigBindings.Entry
                        {
                            PrefabPath = prefabPath,
                            TransformPath = FuyukiDistrictUtils.GetRelativePath(root.transform, mr.transform),
                            OrigMesh = mf.sharedMesh,
                            OrigMaterials = mr.sharedMaterials,
                            OrigShadow = mr.shadowCastingMode,
                        });
                        recordedBindings.Add(mr);

                        bool castsShadow = mr.shadowCastingMode != ShadowCastingMode.Off;
                        AccumRendererIntoCells(
                            mr, mf.sharedMesh, 32f, glowMap, paletteMat, paletteTwoSidedMat,
                            castsShadow ? staticShadowCells : staticNoShadowCells);
                        mr.enabled = false;
                        continue;
                    }

                    var mats = mr.sharedMaterials;
                    if (mats.Length > 1)
                    {
                        int mergeableBack = 0, mergeableTwoSided = 0;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (IsMergeablePaletteMaterial(mats[i], out bool twoSided))
                            {
                                if (twoSided) mergeableTwoSided++;
                                else mergeableBack++;
                            }
                        }

                        var uniqMats = new HashSet<Material>(mats);
                        if (mergeableBack >= 2 || mergeableTwoSided >= 2 || uniqMats.Count < mats.Length)
                        {
                            bindings.Entries.Add(new FuyukiOrigBindings.Entry
                            {
                                PrefabPath = prefabPath,
                                TransformPath = FuyukiDistrictUtils.GetRelativePath(root.transform, mr.transform),
                                OrigMesh = mf.sharedMesh,
                                OrigMaterials = mats,
                                OrigShadow = mr.shadowCastingMode,
                            });
                            recordedBindings.Add(mr);

                            var sigSb = new System.Text.StringBuilder(mf.sharedMesh.name);
                            for (int i = 0; i < mats.Length; i++)
                                sigSb.Append('|').Append(mats[i] != null ? mats[i].GetInstanceID() : 0);
                            string cacheKey = sigSb.ToString();

                            if (!meshCache.TryGetValue(cacheKey, out var built))
                            {
                                built = MergeMeshSubmeshes(mf.sharedMesh, mats, glowMap, paletteMat, paletteTwoSidedMat, $"{mf.sharedMesh.name}__opt");
                                registerMesh(built.mesh);
                                meshCache[cacheKey] = built;
                            }

                            savedSubmeshes += mats.Length - built.mats.Length;
                            mergedBuildings++;
                            mf.sharedMesh = built.mesh;
                            mr.sharedMaterials = built.mats;
                        }
                    }

                    if (CanConsolidateShadowProxy(mr, mf.sharedMesh))
                    {
                        if (!recordedBindings.Contains(mr))
                        {
                            bindings.Entries.Add(new FuyukiOrigBindings.Entry
                            {
                                PrefabPath = prefabPath,
                                TransformPath = FuyukiDistrictUtils.GetRelativePath(root.transform, mr.transform),
                                OrigMesh = mf.sharedMesh,
                                OrigMaterials = mr.sharedMaterials,
                                OrigShadow = mr.shadowCastingMode,
                            });
                            recordedBindings.Add(mr);
                        }
                        AccumShadowProxyIntoCells(mr, mf.sharedMesh, 32f, paletteMat, paletteTwoSidedMat, shadowCells);
                        shadowSavedSubmeshes += mf.sharedMesh.subMeshCount;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }

                megaChunks += EmitStaticBatchChunks(
                    staticNoShadowCells, chunkRoot.transform, $"{root.name}_StaticBatch", ShadowCastingMode.Off,
                    paletteMat, paletteTwoSidedMat, null, registerMesh, ref shadowSavedSubmeshes);
                megaChunks += EmitStaticBatchChunks(
                    staticShadowCells, chunkRoot.transform, $"{root.name}_StaticShadowBatch", ShadowCastingMode.On,
                    paletteMat, paletteTwoSidedMat, shadowCells, registerMesh, ref shadowSavedSubmeshes);
                shadowProxyChunks += EmitShadowProxyChunks(shadowCells, chunkRoot.transform, root.name, registerMesh);

                ApplyChunkOverridesToContainer(root.name, chunkRoot.transform, bindings);

                if (chunkRoot.transform.childCount == 0)
                    UnityEngine.Object.DestroyImmediate(chunkRoot);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static (Mesh mesh, Material[] mats) MergeMeshSubmeshes(
            Mesh src,
            Material[] srcMats,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            Material paletteMat,
            Material paletteTwoSidedMat,
            string outName)
        {
            var srcPos = src.vertices;
            var srcNrm = src.normals;
            var srcTan = src.tangents;
            var srcUv0 = src.uv;
            bool hasNrm = srcNrm != null && srcNrm.Length == srcPos.Length;
            bool hasTan = srcTan != null && srcTan.Length == srcPos.Length;
            bool hasUv0 = srcUv0 != null && srcUv0.Length == srcPos.Length;

            var bucket = new CellBucket();

            int subCount = Mathf.Min(src.subMeshCount, srcMats.Length);
            for (int s = 0; s < subCount; s++)
            {
                var m = srcMats[s];
                if (m == null) continue;
                bool isPal = IsMergeablePaletteMaterial(m, out bool twoSided);
                SubmeshAccum acc;
                Vector4 pal1 = Vector4.zero, pal2 = Vector4.zero;
                if (isPal)
                {
                    GetPaletteVectors(m, glowMap, out pal1, out pal2);
                    acc = bucket.GetPalette(twoSided, paletteMat, paletteTwoSidedMat);
                }
                else
                {
                    acc = bucket.GetMaterial(m);
                }

                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        Vector3 p = srcPos[vi];
                        Vector3 n = hasNrm ? srcNrm[vi] : Vector3.up;
                        Vector4 tg = hasTan ? srcTan[vi] : new Vector4(1f, 0f, 0f, 1f);
                        Vector2 u0 = hasUv0 ? srcUv0[vi] : Vector2.zero;
                        acc.Tris.Add(acc.AddWelded(p, n, tg, u0, pal1, pal2));
                    }
                }
            }

            return PackAccumsToMesh(bucket.List, outName, hasTan);
        }

        static int BuildSpatialChunksForMegaMesh(
            MeshRenderer srcMr,
            Mesh src,
            Transform chunkRoot,
            float cellMeters,
            ShadowCastingMode shadowMode,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Dictionary<(int cx, int cz), CellBucket> shadowCells,
            Action<Mesh> registerMesh,
            ref int shadowSavedSubmeshes)
        {
            var xf = srcMr.transform.localToWorldMatrix;
            var srcPos = src.vertices;
            var srcNrm = src.normals;
            var srcTan = src.tangents;
            var srcUv0 = src.uv;
            var srcUv1 = src.uv2;
            var srcCol = src.colors;

            bool hasNrm = srcNrm != null && srcNrm.Length == srcPos.Length;
            bool hasTan = srcTan != null && srcTan.Length == srcPos.Length;
            bool hasUv0 = srcUv0 != null && srcUv0.Length == srcPos.Length;
            bool hasExtra = (srcUv1 != null && srcUv1.Length == srcPos.Length) || (srcCol != null && srcCol.Length == srcPos.Length);

            var mats = srcMr.sharedMaterials;
            int subCount = Mathf.Min(src.subMeshCount, mats.Length);
            var cellAccums = new Dictionary<(int cx, int cz), CellBucket>();

            for (int s = 0; s < subCount; s++)
            {
                var m = mats[s];
                if (m == null) continue;
                bool twoSided = false;
                bool isPal = !hasExtra && IsMergeablePaletteMaterial(m, out twoSided);
                Vector4 pal1 = Vector4.zero, pal2 = Vector4.zero;
                if (isPal) GetPaletteVectors(m, glowMap, out pal1, out pal2);

                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = xf.MultiplyPoint3x4(srcPos[i0]);
                    Vector3 w1 = xf.MultiplyPoint3x4(srcPos[i1]);
                    Vector3 w2 = xf.MultiplyPoint3x4(srcPos[i2]);
                    Vector3 center = (w0 + w1 + w2) * (1f / 3f);
                    var cellKey = (Mathf.FloorToInt(center.x / cellMeters), Mathf.FloorToInt(center.z / cellMeters));

                    if (!cellAccums.TryGetValue(cellKey, out var bucket))
                        cellAccums[cellKey] = bucket = new CellBucket();

                    SubmeshAccum acc = isPal
                        ? bucket.GetPalette(twoSided, paletteMat, paletteTwoSidedMat)
                        : bucket.GetMaterial(m);

                    int[] idx3 = { i0, i1, i2 };
                    Vector3[] w3 = { w0, w1, w2 };
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = idx3[k];
                        Vector3 wn = hasNrm ? xf.MultiplyVector(srcNrm[vi]).normalized : Vector3.up;
                        Vector4 wtg = hasTan
                            ? new Vector4(xf.MultiplyVector(srcTan[vi]).normalized.x, xf.MultiplyVector(srcTan[vi]).normalized.y, xf.MultiplyVector(srcTan[vi]).normalized.z, srcTan[vi].w)
                            : new Vector4(1f, 0f, 0f, 1f);
                        Vector2 u0 = hasUv0 ? srcUv0[vi] : Vector2.zero;
                        acc.Tris.Add(acc.AddWelded(w3[k], wn, wtg, u0, pal1, pal2));
                    }
                }
            }

            int created = 0;
            foreach (var kv in cellAccums)
            {
                string mName = $"{srcMr.gameObject.name}_c{kv.Key.cx}_{kv.Key.cz}__opt";
                var (mesh, outMats) = PackAccumsToMesh(kv.Value.List, mName, hasTan);
                registerMesh(mesh);

                var go = new GameObject(mName);
                go.transform.SetParent(chunkRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = outMats;
                mr.shadowCastingMode = shadowMode;
                mr.receiveShadows = srcMr.receiveShadows;
                if (shadowCells != null && CanConsolidateShadowProxy(mr, mesh))
                {
                    AccumShadowProxyIntoCells(mr, mesh, 32f, paletteMat, paletteTwoSidedMat, shadowCells);
                    shadowSavedSubmeshes += mesh.subMeshCount;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                var role = go.AddComponent<MapSurfaceRole>();
                role.Role = MapSurfaceKind.Ignored;
                role.IsOccluder = false;
                created++;
            }
            return created;
        }

        static (Mesh mesh, Material[] mats) PackAccumsToMesh(List<SubmeshAccum> accums, string name, bool includeTangents)
        {
            int totalVerts = 0;
            bool anyPal = false;
            foreach (var a in accums)
            {
                totalVerts += a.Pos.Count;
                if (a.IsPalette) anyPal = true;
            }

            var pos = new List<Vector3>(totalVerts);
            var nrm = new List<Vector3>(totalVerts);
            var tan = includeTangents ? new List<Vector4>(totalVerts) : null;
            var uv0 = new List<Vector2>(totalVerts);
            var pal1 = anyPal ? new List<Vector4>(totalVerts) : null;
            var pal2 = anyPal ? new List<Vector4>(totalVerts) : null;
            var outMats = new Material[accums.Count];

            var mesh = new Mesh { name = name };
            if (totalVerts > 65535) mesh.indexFormat = IndexFormat.UInt32;

            var subTris = new int[accums.Count][];
            int vBase = 0;
            for (int s = 0; s < accums.Count; s++)
            {
                var a = accums[s];
                outMats[s] = a.Material;
                int vc = a.Pos.Count;
                pos.AddRange(a.Pos);
                nrm.AddRange(a.Nrm);
                if (includeTangents) tan.AddRange(a.Tan);
                uv0.AddRange(a.Uv0);
                if (anyPal)
                {
                    if (a.IsPalette) { pal1.AddRange(a.Pal1); pal2.AddRange(a.Pal2); }
                    else for (int i = 0; i < vc; i++) { pal1.Add(Vector4.one); pal2.Add(Vector4.zero); }
                }

                var tArr = new int[a.Tris.Count];
                for (int i = 0; i < tArr.Length; i++) tArr[i] = a.Tris[i] + vBase;
                subTris[s] = tArr;
                vBase += vc;
            }

            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            if (includeTangents) mesh.SetTangents(tan);
            mesh.SetUVs(0, uv0);
            if (anyPal) { mesh.SetUVs(1, pal1); mesh.SetUVs(2, pal2); }
            mesh.subMeshCount = accums.Count;
            for (int s = 0; s < accums.Count; s++)
                mesh.SetTriangles(subTris[s], s, calculateBounds: false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return (mesh, outMats);
        }

        static int OptimizeArenaTreesPrefab(
            string prefabPath,
            FuyukiOrigBindings bindings,
            Material barkChunkMat,
            Dictionary<Material, Material> leafChunkMats,
            Material shadowProxyMat,
            Action<Mesh> registerMesh,
            ref int shadowProxyChunks)
        {
            if (!File.Exists(prefabPath)) return 0;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var trees = new List<(MeshRenderer mr, Mesh mesh, Color tint)>();
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    if (!tr.gameObject.activeInHierarchy) continue;
                    var mr = tr.GetComponent<MeshRenderer>();
                    var mf = tr.GetComponent<MeshFilter>();
                    if (mr == null || mf == null || mf.sharedMesh == null) continue;
                    mr.enabled = true;
                    trees.Add((mr, mf.sharedMesh, tr.Tint));
                }

                var chunkRoot = new GameObject($"Trees{OptChunkContainerSuffix}");
                chunkRoot.transform.SetParent(root.transform, false);
                int created = BakeTreeInstancesIntoChunks(
                    trees, chunkRoot.transform, 24f, ShadowCastingMode.Off, "ArenaTrees",
                    TreeBarkLodMode.ArenaTrimTwigs, barkChunkMat, leafChunkMats, shadowProxyMat,
                    registerMesh, ref shadowProxyChunks);

                foreach (var (mr, _, _) in trees)
                {
                    mr.SetPropertyBlock(null);
                    mr.enabled = false;
                }

                ApplyChunkOverridesToContainer(root.name, chunkRoot.transform, bindings);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return created;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static int OptimizeOutskirtsPortPrefab(
            string prefabPath,
            FuyukiOrigBindings bindings,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Material barkChunkMat,
            Dictionary<Material, Material> leafChunkMats,
            Action<Mesh> registerMesh,
            ref int mergedBuildings,
            ref int savedSubmeshes,
            ref int shadowProxyChunks,
            ref int shadowSavedSubmeshes)
        {
            if (!File.Exists(prefabPath)) return 0;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var chunkRoot = new GameObject($"OutskirtsPort{OptChunkContainerSuffix}");
                chunkRoot.transform.SetParent(root.transform, false);
                int created = 0;
                var shadowCells = new Dictionary<(int cx, int cz), CellBucket>();
                var recordedBindings = new HashSet<MeshRenderer>();

                var outTrees = new List<(MeshRenderer mr, Mesh mesh, Color tint)>();
                var disableContainers = new HashSet<GameObject>();
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    if (!tr.gameObject.activeInHierarchy) continue;
                    var mr = tr.GetComponent<MeshRenderer>();
                    var mf = tr.GetComponent<MeshFilter>();
                    if (mr == null || mf == null || mf.sharedMesh == null) continue;

                    bool hasLeaf = false;
                    foreach (var m in mr.sharedMaterials)
                        if (m != null && m.shader != null && m.shader.name == "Fbt/Map/FuyukiLeaf") { hasLeaf = true; break; }

                    if (hasLeaf)
                    {
                        outTrees.Add((mr, mf.sharedMesh, tr.Tint));
                        if (tr.transform.parent != null && tr.transform.parent.name.StartsWith("outskirts_trees_", StringComparison.Ordinal))
                            disableContainers.Add(tr.transform.parent.gameObject);
                    }
                }
                int unusedTreeShadows = 0;
                created += BakeTreeInstancesIntoChunks(
                    outTrees, chunkRoot.transform, 40f, ShadowCastingMode.Off, "OutskirtsTrees",
                    TreeBarkLodMode.OutskirtsTrunkAndLowerLimbs, barkChunkMat, leafChunkMats, shadowProxyMat: null,
                    registerMesh, ref unusedTreeShadows);
                foreach (var go in disableContainers) go.SetActive(false);

                var portGroups = new[] { "Tetrapods", "Containers" };
                var portCellAccums = new Dictionary<(int cx, int cz), CellBucket>();
                foreach (Transform ch in root.GetComponentsInChildren<Transform>(true))
                {
                    if (Array.IndexOf(portGroups, ch.name) < 0) continue;
                    foreach (var mr in ch.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        AccumRendererIntoCells(mr, mf.sharedMesh, 32f, glowMap, paletteMat, paletteTwoSidedMat, portCellAccums);
                    }
                    ch.gameObject.SetActive(false);
                }
                foreach (var kv in portCellAccums)
                {
                    string mName = $"PortInst_c{kv.Key.cx}_{kv.Key.cz}__opt";
                    var (mesh, outMats) = PackAccumsToMesh(kv.Value.List, mName, includeTangents: false);
                    registerMesh(mesh);
                    var go = new GameObject(mName);
                    go.transform.SetParent(chunkRoot.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = outMats;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    if (CanConsolidateShadowProxy(mr, mesh))
                    {
                        AccumShadowProxyIntoCells(mr, mesh, 32f, paletteMat, paletteTwoSidedMat, shadowCells);
                        shadowSavedSubmeshes += mesh.subMeshCount;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var role = go.AddComponent<MapSurfaceRole>();
                    role.Role = MapSurfaceKind.Ignored;
                    role.IsOccluder = false;
                    created++;
                }

                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (mr.transform.IsChildOf(chunkRoot.transform)) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mr.sharedMaterials.Length <= 1) continue;
                    var mats = mr.sharedMaterials;
                    bindings.Entries.Add(new FuyukiOrigBindings.Entry
                    {
                        PrefabPath = prefabPath,
                        TransformPath = FuyukiDistrictUtils.GetRelativePath(root.transform, mr.transform),
                        OrigMesh = mf.sharedMesh,
                        OrigMaterials = mats,
                        OrigShadow = mr.shadowCastingMode,
                    });
                    recordedBindings.Add(mr);
                    var built = MergeMeshSubmeshes(mf.sharedMesh, mats, glowMap, paletteMat, paletteTwoSidedMat, $"{mf.sharedMesh.name}__opt");
                    registerMesh(built.mesh);
                    savedSubmeshes += mats.Length - built.mats.Length;
                    mergedBuildings++;
                    mf.sharedMesh = built.mesh;
                    mr.sharedMaterials = built.mats;

                    if (CanConsolidateShadowProxy(mr, mf.sharedMesh))
                    {
                        AccumShadowProxyIntoCells(mr, mf.sharedMesh, 32f, paletteMat, paletteTwoSidedMat, shadowCells);
                        shadowSavedSubmeshes += mf.sharedMesh.subMeshCount;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }

                shadowProxyChunks += EmitShadowProxyChunks(shadowCells, chunkRoot.transform, root.name, registerMesh);
                ApplyChunkOverridesToContainer(root.name, chunkRoot.transform, bindings);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return created;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AccumRendererIntoCells(
            MeshRenderer mr,
            Mesh src,
            float cellMeters,
            Dictionary<Material, (Color dayLinear, Color nightLinear)> glowMap,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Dictionary<(int cx, int cz), CellBucket> cellAccums)
        {
            var xf = mr.transform.localToWorldMatrix;
            Vector3 wp = xf.MultiplyPoint3x4(src.bounds.center);
            var cellKey = (Mathf.FloorToInt(wp.x / cellMeters), Mathf.FloorToInt(wp.z / cellMeters));
            if (!cellAccums.TryGetValue(cellKey, out var bucket))
                cellAccums[cellKey] = bucket = new CellBucket();

            var srcPos = src.vertices;
            var srcNrm = src.normals;
            var srcUv0 = src.uv;
            bool hasNrm = srcNrm != null && srcNrm.Length == srcPos.Length;
            bool hasUv0 = srcUv0 != null && srcUv0.Length == srcPos.Length;
            var mats = mr.sharedMaterials;
            int subCount = Mathf.Min(src.subMeshCount, mats.Length);

            for (int s = 0; s < subCount; s++)
            {
                var m = mats[s];
                if (m == null) continue;
                bool isPal = IsMergeablePaletteMaterial(m, out bool twoSided);
                Vector4 pal1 = Vector4.zero, pal2 = Vector4.zero;
                SubmeshAccum acc;
                if (isPal)
                {
                    GetPaletteVectors(m, glowMap, out pal1, out pal2);
                    acc = bucket.GetPalette(twoSided, paletteMat, paletteTwoSidedMat);
                }
                else
                {
                    acc = bucket.GetMaterial(m);
                }

                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        Vector3 w = xf.MultiplyPoint3x4(srcPos[vi]);
                        Vector3 wn = hasNrm ? xf.MultiplyVector(srcNrm[vi]).normalized : Vector3.up;
                        Vector2 u0 = hasUv0 ? srcUv0[vi] : Vector2.zero;
                        acc.Tris.Add(acc.AddWelded(w, wn, new Vector4(1f, 0f, 0f, 1f), u0, pal1, pal2));
                    }
                }
            }
        }

        static void AccumShadowProxyIntoCells(
            MeshRenderer mr,
            Mesh src,
            float cellMeters,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Dictionary<(int cx, int cz), CellBucket> shadowCells)
        {
            var xf = mr.transform.localToWorldMatrix;
            Vector3 wp = xf.MultiplyPoint3x4(src.bounds.center);
            var cellKey = (Mathf.FloorToInt(wp.x / cellMeters), Mathf.FloorToInt(wp.z / cellMeters));
            if (!shadowCells.TryGetValue(cellKey, out var bucket))
                shadowCells[cellKey] = bucket = new CellBucket();

            var srcPos = src.vertices;
            var srcNrm = src.normals;
            bool hasNrm = srcNrm != null && srcNrm.Length == srcPos.Length;
            var mats = mr.sharedMaterials;
            int subCount = Mathf.Min(src.subMeshCount, mats.Length);

            for (int s = 0; s < subCount; s++)
            {
                IsMaterialOpaqueShadowSafe(mats[s], out bool twoSided);
                var acc = bucket.GetPalette(twoSided, paletteMat, paletteTwoSidedMat);
                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        Vector3 w = xf.MultiplyPoint3x4(srcPos[vi]);
                        Vector3 wn = hasNrm ? xf.MultiplyVector(srcNrm[vi]).normalized : Vector3.up;
                        acc.Tris.Add(acc.AddWelded(w, wn, new Vector4(1f, 0f, 0f, 1f), Vector2.zero, Vector4.one, Vector4.zero));
                    }
                }
            }
        }

        static int EmitStaticBatchChunks(
            Dictionary<(int cx, int cz), CellBucket> cells,
            Transform chunkRoot,
            string prefix,
            ShadowCastingMode shadowMode,
            Material paletteMat,
            Material paletteTwoSidedMat,
            Dictionary<(int cx, int cz), CellBucket> shadowCells,
            Action<Mesh> registerMesh,
            ref int shadowSavedSubmeshes)
        {
            int created = 0;
            foreach (var kv in cells)
            {
                string mName = $"{prefix}_c{kv.Key.cx}_{kv.Key.cz}__opt";
                var (mesh, outMats) = PackAccumsToMesh(kv.Value.List, mName, includeTangents: false);
                registerMesh(mesh);

                var go = new GameObject(mName);
                go.transform.SetParent(chunkRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = outMats;
                mr.shadowCastingMode = shadowMode;
                if (shadowCells != null && CanConsolidateShadowProxy(mr, mesh))
                {
                    AccumShadowProxyIntoCells(mr, mesh, 32f, paletteMat, paletteTwoSidedMat, shadowCells);
                    shadowSavedSubmeshes += mesh.subMeshCount;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                var role = go.AddComponent<MapSurfaceRole>();
                role.Role = MapSurfaceKind.Ignored;
                role.IsOccluder = false;
                created++;
            }
            return created;
        }

        static int EmitShadowProxyChunks(
            Dictionary<(int cx, int cz), CellBucket> shadowCells,
            Transform chunkRoot,
            string layerName,
            Action<Mesh> registerMesh)
        {
            int created = 0;
            foreach (var kv in shadowCells)
            {
                string mName = $"{layerName}_ShadowProxy_c{kv.Key.cx}_{kv.Key.cz}__opt";
                var (mesh, outMats) = PackAccumsToMesh(kv.Value.List, mName, includeTangents: false);
                registerMesh(mesh);

                var go = new GameObject(mName);
                go.transform.SetParent(chunkRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = outMats;
                mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                mr.receiveShadows = false;
                var role = go.AddComponent<MapSurfaceRole>();
                role.Role = MapSurfaceKind.Ignored;
                role.IsOccluder = false;
                created++;
            }
            return created;
        }

        sealed class TreeShadowCell
        {
            public readonly List<Vector3> Pos = new List<Vector3>(512);
            public readonly List<Vector3> Nrm = new List<Vector3>(512);
            public readonly List<int> Tris = new List<int>(1536);
        }

        static int BakeTreeInstancesIntoChunks(
            List<(MeshRenderer mr, Mesh mesh, Color tint)> instances,
            Transform chunkRoot,
            float cellMeters,
            ShadowCastingMode shadowMode,
            string prefix,
            TreeBarkLodMode barkLodMode,
            Material barkChunkMat,
            Dictionary<Material, Material> leafChunkMats,
            Material shadowProxyMat,
            Action<Mesh> registerMesh,
            ref int shadowProxyChunks)
        {
            var chunks = new Dictionary<(int cx, int cz), Dictionary<Material, TreeSubAccum>>();
            var shadowCells = shadowProxyMat != null ? new Dictionary<(int cx, int cz), TreeShadowCell>() : null;
            var barkPruneCache = new Dictionary<(Mesh mesh, int sub, TreeBarkLodMode mode), int[]>();
            var shadowTemplateCache = shadowProxyMat != null ? new Dictionary<Mesh, object>() : null;
            var sUv2 = new List<Vector4>();
            var vertRemap = new Dictionary<int, int>(256);

            foreach (var (mr, mesh, tint) in instances)
            {
                var xf = mr.transform.localToWorldMatrix;
                Vector3 originWS = mr.transform.position;
                float absScale = Mathf.Max(Mathf.Abs(mr.transform.lossyScale.x), 0.001f);
                Vector4 treeOriginAttr = new Vector4(originWS.x, originWS.y, originWS.z, absScale);

                var cell = (Mathf.FloorToInt(originWS.x / cellMeters), Mathf.FloorToInt(originWS.z / cellMeters));
                if (!chunks.TryGetValue(cell, out var subDict))
                    chunks[cell] = subDict = new Dictionary<Material, TreeSubAccum>();

                var sPos = mesh.vertices;
                var sNrm = mesh.normals;
                var sUv0 = mesh.uv;
                var sUv1 = mesh.uv2;
                sUv2.Clear();
                mesh.GetUVs(2, sUv2);
                bool hasNrm = sNrm != null && sNrm.Length == sPos.Length;
                bool hasUv0 = sUv0 != null && sUv0.Length == sPos.Length;
                bool hasUv1 = sUv1 != null && sUv1.Length == sPos.Length;
                bool hasUv2 = sUv2.Count == sPos.Length;

                var mats = mr.sharedMaterials;
                int subCount = Mathf.Min(mesh.subMeshCount, mats.Length);
                for (int s = 0; s < subCount; s++)
                {
                    var m = mats[s];
                    if (m == null || m.shader == null) continue;
                    bool isLeaf = m.shader.name == "Fbt/Map/FuyukiLeaf";
                    Material targetMat = isLeaf ? GetOrCreateLeafChunkMaterial(m, leafChunkMats) : barkChunkMat;

                    if (!subDict.TryGetValue(targetMat, out var acc))
                        subDict[targetMat] = acc = new TreeSubAccum { Material = targetMat, IsLeaf = isLeaf };

                    var tris = isLeaf
                        ? mesh.GetTriangles(s)
                        : FuyukiTreeBakeHelper.GetPrunedBarkTriangles(mesh, s, barkLodMode, barkPruneCache);
                    if (tris == null || tris.Length == 0) continue;

                    vertRemap.Clear();
                    for (int i = 0; i < tris.Length; i++)
                    {
                        int vi = tris[i];
                        if (!vertRemap.TryGetValue(vi, out int dstIdx))
                        {
                            dstIdx = acc.Pos.Count;
                            vertRemap[vi] = dstIdx;
                            acc.Pos.Add(xf.MultiplyPoint3x4(sPos[vi]));
                            acc.Nrm.Add(hasNrm ? xf.MultiplyVector(sNrm[vi]).normalized : Vector3.up);
                            acc.Uv0.Add(hasUv0 ? sUv0[vi] : Vector2.zero);
                            acc.Uv1.Add(hasUv1 ? sUv1[vi] : Vector2.zero);
                            acc.Uv2.Add(hasUv2 ? sUv2[vi] : Vector4.zero);
                            acc.Uv3.Add(treeOriginAttr);
                            acc.Col.Add(tint);
                        }
                        acc.Tris.Add(dstIdx);
                    }
                }

                if (shadowCells != null)
                {
                    if (!shadowCells.TryGetValue(cell, out var sc))
                        shadowCells[cell] = sc = new TreeShadowCell();
                    FuyukiTreeBakeHelper.AppendTreeShadowProxy(mesh, mats, xf, sc.Pos, sc.Nrm, sc.Tris, shadowTemplateCache);
                }
            }

            int created = 0;
            foreach (var kv in chunks)
            {
                var list = new List<TreeSubAccum>(kv.Value.Values);
                list.Sort((a, b) => a.IsLeaf.CompareTo(b.IsLeaf));

                int totalV = 0;
                foreach (var a in list) totalV += a.Pos.Count;
                if (totalV == 0) continue;

                string mName = $"{prefix}_c{kv.Key.cx}_{kv.Key.cz}__opt";
                var outMesh = new Mesh { name = mName };
                if (totalV > 65535) outMesh.indexFormat = IndexFormat.UInt32;

                var pos = new List<Vector3>(totalV);
                var nrm = new List<Vector3>(totalV);
                var uv0 = new List<Vector2>(totalV);
                var uv1 = new List<Vector2>(totalV);
                var uv2 = new List<Vector4>(totalV);
                var uv3 = new List<Vector4>(totalV);
                var col = new List<Color>(totalV);
                var outMats = new Material[list.Count];
                var subTris = new int[list.Count][];

                int vOff = 0;
                for (int s = 0; s < list.Count; s++)
                {
                    var a = list[s];
                    outMats[s] = a.Material;
                    pos.AddRange(a.Pos);
                    nrm.AddRange(a.Nrm);
                    uv0.AddRange(a.Uv0);
                    uv1.AddRange(a.Uv1);
                    uv2.AddRange(a.Uv2);
                    uv3.AddRange(a.Uv3);
                    col.AddRange(a.Col);
                    var tArr = new int[a.Tris.Count];
                    for (int i = 0; i < tArr.Length; i++) tArr[i] = a.Tris[i] + vOff;
                    subTris[s] = tArr;
                    vOff += a.Pos.Count;
                }

                outMesh.SetVertices(pos);
                outMesh.SetNormals(nrm);
                outMesh.SetUVs(0, uv0);
                outMesh.SetUVs(1, uv1);
                outMesh.SetUVs(2, uv2);
                outMesh.SetUVs(3, uv3);
                outMesh.SetColors(col);
                outMesh.subMeshCount = list.Count;
                for (int s = 0; s < list.Count; s++)
                    outMesh.SetTriangles(subTris[s], s, calculateBounds: false);
                outMesh.RecalculateBounds();
                var b = outMesh.bounds;
                b.Expand(1.6f);
                outMesh.bounds = b;
                outMesh.UploadMeshData(false);
                registerMesh(outMesh);

                var go = new GameObject(mName);
                go.transform.SetParent(chunkRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = outMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = outMats;
                mr.shadowCastingMode = shadowMode;
                var role = go.AddComponent<MapSurfaceRole>();
                role.Role = MapSurfaceKind.Ignored;
                role.IsOccluder = false;
                created++;

                if (shadowCells != null && shadowCells.TryGetValue(kv.Key, out var sc) && sc.Tris.Count > 0)
                {
                    string sName = $"{prefix}_ShadowProxy_c{kv.Key.cx}_{kv.Key.cz}__opt";
                    var sMesh = new Mesh { name = sName };
                    if (sc.Pos.Count > 65535) sMesh.indexFormat = IndexFormat.UInt32;
                    sMesh.SetVertices(sc.Pos);
                    sMesh.SetNormals(sc.Nrm);
                    sMesh.SetTriangles(sc.Tris, 0, calculateBounds: false);
                    sMesh.RecalculateBounds();
                    sMesh.UploadMeshData(false);
                    registerMesh(sMesh);

                    var sGo = new GameObject(sName);
                    sGo.transform.SetParent(chunkRoot, false);
                    sGo.AddComponent<MeshFilter>().sharedMesh = sMesh;
                    var sMr = sGo.AddComponent<MeshRenderer>();
                    sMr.sharedMaterial = shadowProxyMat;
                    sMr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    sMr.receiveShadows = false;
                    var sRole = sGo.AddComponent<MapSurfaceRole>();
                    sRole.Role = MapSurfaceKind.Ignored;
                    sRole.IsOccluder = false;
                    shadowProxyChunks++;
                }
            }
            return created;
        }
    }
}
