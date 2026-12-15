using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic builder for Fuyuki's 9 Japanese street vending machine pairs (18 machines total).
    /// Replaces the tiny legacy Godot boxes (0.74m tall, 64x128 front texture) with full-scale
    /// (0.90 x 1.58 x 0.58m) sculpted 3D models from FuyukiVendingMachine.fbx, 2K PBR/Normal/Metallic/Emission
    /// materials, clearance-adjusted placements, stitched per-machine islands for MapPropViews/FuyukiNavBaker,
    /// and day/night MapSky glow registration.
    /// </summary>
    public static class FuyukiVendingMachinesBuilder
    {
        public const string FbxPath = "Assets/Art/Maps/Fuyuki/Models/FuyukiVendingMachine.fbx";
        public const string TexDir = "Assets/Art/Maps/Fuyuki/Textures";
        public const string CabinetMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_vending_cabinet.mat";
        public const string DrinksMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_vending_drinks.mat";
        public const string LegacyVendingFrontMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_135.mat";
        public const string OutputMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiVendingMachines_meshes.asset";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string MapPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/FuyukiMap.prefab";
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";

        const float MachineWidth = 0.90f;
        const float PairGap = 0.08f; // Clean 8cm street gap between two adjacent machines

        static readonly Color CabinetDayEmission = new Color(0.42f, 0.42f, 0.46f, 1f);
        static readonly Color CabinetNightEmission = new Color(2.05f, 2.10f, 2.25f, 1f);
        static readonly Color DrinksDayEmission = new Color(0.55f, 0.58f, 0.64f, 1f);
        static readonly Color DrinksNightEmission = new Color(2.20f, 2.30f, 2.48f, 1f);

        enum VendingTheme
        {
            White = 0, // SUNTORY
            Red = 1,   // FUYUKI COLA
            Blue = 2,  // AQUA ION
            Green = 3, // 冬木茶園
            Yellow = 4 // VITAMIN C+
        }

        readonly struct PairPlacement
        {
            public readonly string Label;
            public readonly Vector3 BaseCenter;
            public readonly Vector2 FrontXZ;
            public readonly float ShiftForward;
            public readonly float ShiftRight; // Right = Cross(Up, Front) = viewer's LEFT when facing front
            public readonly VendingTheme LeftTheme;
            public readonly VendingTheme RightTheme;
            public readonly bool SnapToRelief;

            public PairPlacement(
                string label,
                Vector3 baseCenter,
                Vector2 frontXZ,
                float shiftForward,
                float shiftRight,
                VendingTheme leftTheme,
                VendingTheme rightTheme,
                bool snapToRelief = true)
            {
                Label = label;
                BaseCenter = baseCenter;
                FrontXZ = frontXZ.normalized;
                ShiftForward = shiftForward;
                ShiftRight = shiftRight;
                LeftTheme = leftTheme;
                RightTheme = rightTheme;
                SnapToRelief = snapToRelief;
            }
        }

        // All 9 Fuyuki street pairs: original landmark positions adjusted for full 0.90x1.58x0.58m footprint
        // with verified clearance from sidewalk curbs, buildings, fences, and utility poles.
        static readonly PairPlacement[] Pairs =
        {
            // P0: SW Konbini 3.84m plaza against north school fence (clear of fence & stair pillar)
            new PairPlacement("SW_Konbini",   new Vector3(-44.95f, 3.84f, 19.09f), new Vector2( 0.00f, -1.00f), +0.16f, +0.25f, VendingTheme.White,  VendingTheme.Blue,   snapToRelief: false),
            // P1: Matou NE corner along sidewalk (shifted past utility pole at r=+0.03 onto open grass strip)
            new PairPlacement("Matou_NE",     new Vector3(-43.27f, 2.58f, 33.30f), new Vector2( 0.71f,  0.71f), -0.22f, -1.70f, VendingTheme.Red,    VendingTheme.White,  snapToRelief: true),
            // P2: NW Sakura park edge along sidewalk
            new PairPlacement("NW_Sakura",    new Vector3(-54.29f, 2.58f, 44.34f), new Vector2( 0.71f,  0.71f), -0.22f,  0.00f, VendingTheme.Blue,   VendingTheme.Green,  snapToRelief: true),
            // P3: Gas station sidewalk (all 4 feet seated solidly on the 2.83m sidewalk cleanly in front of the white shed)
            new PairPlacement("GasStation",   new Vector3(-28.08f, 2.83f, 31.63f), new Vector2(-0.88f, -0.48f), +0.52f, -0.50f, VendingTheme.Green,  VendingTheme.Yellow, snapToRelief: false),
            // P4: East Konbini plaza (shifted right of utility pole onto flat tiled plaza beside Konbini, clear of bridge ramp)
            new PairPlacement("East_Konbini", new Vector3( 27.68f, 2.58f, 26.45f), new Vector2( 0.05f, -1.00f), -0.26f, -1.65f, VendingTheme.Yellow, VendingTheme.Red,    snapToRelief: true),
            // P5: North plaza (keeps x=30.40 blocked for walking & dash-passable for DashSmallObstacleTests)
            new PairPlacement("North_Plaza",  new Vector3( 30.32f, 2.56f, 55.17f), new Vector2(-0.15f, -0.99f), -0.20f,  0.00f, VendingTheme.White,  VendingTheme.Green,  snapToRelief: true),
            // P6: Downtown Mahjong street (clear of sidewalk curb & o_jp_mansion_15 corner)
            new PairPlacement("Downtown_NE",  new Vector3( 42.57f, 2.56f, 42.30f), new Vector2(-0.93f, -0.36f), -0.22f, -0.22f, VendingTheme.Red,    VendingTheme.White,  snapToRelief: true),
            // P7: NE park wall corner (grounded cleanly to 2.56m plaza, fixing legacy 15cm hover)
            new PairPlacement("NE_Wall",      new Vector3( 52.79f, 2.56f, 58.08f), new Vector2(-0.71f, -0.71f), -0.22f,  0.00f, VendingTheme.Blue,   VendingTheme.White,  snapToRelief: true),
            // P8: East apartment sidewalk strip (centered cleanly between o_jp_zakkyo_48 behind & sidewalk curb)
            new PairPlacement("East_Apts",    new Vector3( 63.79f, 2.59f, 22.83f), new Vector2(-1.00f,  0.00f), -0.22f,  0.00f, VendingTheme.Green,  VendingTheme.Blue,   snapToRelief: true),
        };

        [MenuItem("Fbt/Map/Rebuild Vending Machines", priority = 57)]
        public static void RebuildAll()
        {
            ConfigureSourceImporters();
            var (cabMat, drkMat) = EnsureMaterials();
            if (cabMat == null || drkMat == null)
            {
                Debug.LogError("FuyukiVendingMachinesBuilder: failed to create/load vending materials.");
                return;
            }

            var variants = LoadVariantMeshes();
            if (variants.Count < 5)
            {
                Debug.LogError($"FuyukiVendingMachinesBuilder: expected 5 variant meshes in {FbxPath}, found {variants.Count}.");
                return;
            }

            var reliefSampler = LoadReliefGroundSamples();
            var combined = BuildCombinedMesh(variants, reliefSampler);
            var savedMesh = SaveMeshInPlace(OutputMeshesPath, combined);
            if (savedMesh == null)
            {
                Debug.LogError($"FuyukiVendingMachinesBuilder: failed to save/reload mesh at {OutputMeshesPath}.");
                return;
            }

            WireCityDressPrefab(savedMesh, cabMat, drkMat);
            ConfigureSkyGlow(cabMat, drkMat, savedMesh);
            ClearStaleSceneVendingOverride(savedMesh);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"FuyukiVendingMachinesBuilder: rebuilt {Pairs.Length * 2} vending machines ({savedMesh.vertexCount} verts, {savedMesh.subMeshCount} submeshes).");
        }

        internal static void ConfigureSkyGlow()
        {
            var cabMat = AssetDatabase.LoadAssetAtPath<Material>(CabinetMatPath);
            var drkMat = AssetDatabase.LoadAssetAtPath<Material>(DrinksMatPath);
            if (cabMat != null && drkMat != null)
                ConfigureSkyGlow(cabMat, drkMat);
        }

        static void ConfigureSourceImporters()
        {
            string[] prefixes = { "fuyuki_vending_cabinet", "fuyuki_vending_drinks" };
            string[] suffixes = { "albedo", "emission", "normal", "metallic" };
            for (int p = 0; p < prefixes.Length; p++)
            {
                for (int s = 0; s < suffixes.Length; s++)
                {
                    string path = $"{TexDir}/{prefixes[p]}_{suffixes[s]}.png";
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;

                    bool isNormal = suffixes[s] == "normal";
                    bool isMetallic = suffixes[s] == "metallic";
                    var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool targetSrgb = !isNormal && !isMetallic;

                    bool dirty = ti.maxTextureSize != 2048
                        || ti.anisoLevel != 8
                        || !ti.mipmapEnabled
                        || ti.filterMode != FilterMode.Trilinear
                        || ti.wrapMode != TextureWrapMode.Clamp
                        || ti.textureCompression != TextureImporterCompression.CompressedHQ
                        || ti.textureType != targetType
                        || ti.sRGBTexture != targetSrgb
                        || (isMetallic && ti.alphaIsTransparency);

                    if (!dirty) continue;
                    ti.maxTextureSize = 2048;
                    ti.anisoLevel = 8;
                    ti.mipmapEnabled = true;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.textureType = targetType;
                    ti.sRGBTexture = targetSrgb;
                    if (isMetallic) ti.alphaIsTransparency = false;
                    ti.SaveAndReimport();
                }
            }

            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (mi != null)
            {
                bool dirty = !mi.isReadable
                    || mi.importCameras
                    || mi.importLights
                    || mi.importAnimation
                    || mi.importBlendShapes
                    || mi.materialImportMode != ModelImporterMaterialImportMode.None
                    || mi.importTangents != ModelImporterTangents.CalculateMikk;
                if (dirty)
                {
                    mi.isReadable = true;
                    mi.importCameras = false;
                    mi.importLights = false;
                    mi.importAnimation = false;
                    mi.importBlendShapes = false;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.importTangents = ModelImporterTangents.CalculateMikk;
                    mi.SaveAndReimport();
                }
            }
        }

        static (Material cab, Material drk) EnsureMaterials()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return (null, null);

            var cab = EnsurePbrMaterial(CabinetMatPath, urpLit, "fuyuki_vending_cabinet", 1.0f, CabinetDayEmission);
            var drk = EnsurePbrMaterial(DrinksMatPath, urpLit, "fuyuki_vending_drinks", 0.75f, DrinksDayEmission);
            return (cab, drk);
        }

        static Material EnsurePbrMaterial(string matPath, Shader shader, string texPrefix, float bumpScale, Color dayEmission)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_albedo.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_normal.png"));
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_metallic.png"));
            mat.SetFloat("_Metallic", 1.0f);
            mat.SetFloat("_Smoothness", 1.0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_emission.png"));
            mat.SetColor("_EmissionColor", dayEmission);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Dictionary<VendingTheme, Mesh> LoadVariantMeshes()
        {
            var map = new Dictionary<VendingTheme, Mesh>();
            var assets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is not Mesh m) continue;
                switch (m.name)
                {
                    case "Vending_White": map[VendingTheme.White] = m; break;
                    case "Vending_Red": map[VendingTheme.Red] = m; break;
                    case "Vending_Blue": map[VendingTheme.Blue] = m; break;
                    case "Vending_Green": map[VendingTheme.Green] = m; break;
                    case "Vending_Yellow": map[VendingTheme.Yellow] = m; break;
                }
            }
            return map;
        }

        static List<Vector3> LoadReliefGroundSamples()
        {
            var pts = new List<Vector3>(8192);
            if (!File.Exists(ReliefPrefabPath)) return pts;
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.activeInHierarchy || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    if (!mf.gameObject.name.StartsWith("relief_", StringComparison.Ordinal)) continue;
                    var verts = mf.sharedMesh.vertices;
                    var l2w = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                        pts.Add(l2w.MultiplyPoint3x4(verts[i]));
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return pts;
        }

        static float SampleReliefY(List<Vector3> reliefPts, float x, float z, float fallbackY)
        {
            if (reliefPts == null || reliefPts.Count == 0) return fallbackY;
            float bestD2 = 0.65f * 0.65f;
            float bestY = fallbackY;
            for (int i = 0; i < reliefPts.Count; i++)
            {
                var p = reliefPts[i];
                float dx = p.x - x;
                float dz = p.z - z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2 && Mathf.Abs(p.y - fallbackY) < 0.45f)
                {
                    bestD2 = d2;
                    bestY = p.y;
                }
            }
            return bestY;
        }

        static Mesh BuildCombinedMesh(Dictionary<VendingTheme, Mesh> variants, List<Vector3> reliefPts)
        {
            var allVerts = new List<Vector3>(60000);
            var allNorms = new List<Vector3>(60000);
            var allTangs = new List<Vector4>(60000);
            var allUvs = new List<Vector2>(60000);
            var sub0Tris = new List<int>(60000);
            var sub1Tris = new List<int>(90000);

            float halfSep = (MachineWidth + PairGap) * 0.5f;

            for (int p = 0; p < Pairs.Length; p++)
            {
                var spec = Pairs[p];
                var fwd = new Vector3(spec.FrontXZ.x, 0f, spec.FrontXZ.y).normalized;
                var right = Vector3.Cross(Vector3.up, fwd).normalized;
                var pairMid = spec.BaseCenter + fwd * spec.ShiftForward + right * spec.ShiftRight;
                var rot = Quaternion.LookRotation(fwd, Vector3.up);

                // Two individual machines per pair: left (+halfSep along right) and right (-halfSep along right)
                for (int side = 0; side < 2; side++)
                {
                    float offset = side == 0 ? +halfSep : -halfSep;
                    var theme = side == 0 ? spec.LeftTheme : spec.RightTheme;
                    var src = variants[theme];
                    var pos = pairMid + right * offset;
                    pos.y = spec.SnapToRelief
                        ? SampleReliefY(reliefPts, pos.x, pos.z, spec.BaseCenter.y)
                        : spec.BaseCenter.y;

                    AppendMachineInstance(src, pos, rot, allVerts, allNorms, allTangs, allUvs, sub0Tris, sub1Tris);
                }
            }

            var mesh = new Mesh
            {
                name = "vending_machines_hq",
                indexFormat = allVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(allVerts);
            mesh.SetNormals(allNorms);
            mesh.SetTangents(allTangs);
            mesh.SetUVs(0, allUvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sub0Tris, 0);
            mesh.SetTriangles(sub1Tris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AppendMachineInstance(
            Mesh src,
            Vector3 worldPos,
            Quaternion worldRot,
            List<Vector3> dstVerts,
            List<Vector3> dstNorms,
            List<Vector4> dstTangs,
            List<Vector2> dstUvs,
            List<int> dstSub0,
            List<int> dstSub1)
        {
            int vBase = dstVerts.Count;
            var sv = src.vertices;
            var sn = src.normals;
            var st = src.tangents;
            var su = src.uv;
            bool hasNorm = sn != null && sn.Length == sv.Length;
            bool hasTang = st != null && st.Length == sv.Length;
            bool hasUv = su != null && su.Length == sv.Length;

            for (int i = 0; i < sv.Length; i++)
            {
                dstVerts.Add(worldPos + worldRot * sv[i]);
                dstNorms.Add(hasNorm ? (worldRot * sn[i]).normalized : Vector3.up);
                if (hasTang)
                {
                    var tv = worldRot * new Vector3(st[i].x, st[i].y, st[i].z);
                    dstTangs.Add(new Vector4(tv.x, tv.y, tv.z, st[i].w));
                }
                else
                {
                    dstTangs.Add(new Vector4(1f, 0f, 0f, 1f));
                }
                dstUvs.Add(hasUv ? su[i] : Vector2.zero);
            }

            // Copy submeshes and compute connected islands within this single machine so we can stitch
            // all its sub-parts (cabinet, bottles, buttons, flap) into ONE connected vertex island.
            int n = sv.Length;
            var uf = new int[n];
            for (int i = 0; i < n; i++) uf[i] = i;
            int Find(int x) { while (uf[x] != x) { uf[x] = uf[uf[x]]; x = uf[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) uf[a] = b; }

            var t0 = src.GetTriangles(0);
            for (int t = 0; t + 2 < t0.Length; t += 3)
            {
                int a = t0[t], b = t0[t + 1], c = t0[t + 2];
                dstSub0.Add(vBase + a);
                dstSub0.Add(vBase + b);
                dstSub0.Add(vBase + c);
                Union(a, b);
                Union(b, c);
            }

            if (src.subMeshCount > 1)
            {
                var t1 = src.GetTriangles(1);
                for (int t = 0; t + 2 < t1.Length; t += 3)
                {
                    int a = t1[t], b = t1[t + 1], c = t1[t + 2];
                    dstSub1.Add(vBase + a);
                    dstSub1.Add(vBase + b);
                    dstSub1.Add(vBase + c);
                    Union(a, b);
                    Union(b, c);
                }
            }

            // Emit zero-area degenerate stitch triangles (vRoot, vRoot, vIsland) in subMesh 0
            // so Union-Find in FuyukiNavBaker/MapPropViews treats every single machine as 1 clean island
            // even when rotated 45 deg right next to its 8cm-gapped neighbor!
            int anchorRoot = Find(0);
            for (int i = 1; i < n; i++)
            {
                int r = Find(i);
                if (r != anchorRoot)
                {
                    Union(anchorRoot, r);
                    anchorRoot = Find(0);
                    dstSub0.Add(vBase);
                    dstSub0.Add(vBase);
                    dstSub0.Add(vBase + i);
                }
            }
        }

        static Mesh SaveMeshInPlace(string assetPath, Mesh src)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                existing.Clear();
                existing.indexFormat = src.indexFormat;
                existing.SetVertices(src.vertices);
                existing.SetNormals(src.normals);
                existing.SetTangents(src.tangents);
                existing.SetUVs(0, src.uv);
                existing.subMeshCount = src.subMeshCount;
                for (int s = 0; s < src.subMeshCount; s++)
                    existing.SetTriangles(src.GetTriangles(s), s);
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(src);
                AssetDatabase.SaveAssets();
                return existing;
            }

            FuyukiDistrictUtils.SaveMeshLibrary(assetPath, src);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        static void StripVendingComponentOverrides(Transform vendingTransform, Mesh expectedMesh)
        {
            if (vendingTransform == null) return;
            if (vendingTransform.TryGetComponent<MeshFilter>(out var mf) && PrefabUtility.IsPartOfPrefabInstance(mf))
            {
                if (expectedMesh != null) mf.sharedMesh = expectedMesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                var so = new SerializedObject(mf);
                var meshProp = so.FindProperty("m_Mesh");
                if (meshProp != null && meshProp.prefabOverride)
                    PrefabUtility.RevertPropertyOverride(meshProp, InteractionMode.AutomatedAction);
                if (expectedMesh != null && mf.sharedMesh == null) mf.sharedMesh = expectedMesh;
            }
            if (vendingTransform.TryGetComponent<MeshRenderer>(out var mr) && PrefabUtility.IsPartOfPrefabInstance(mr))
            {
                var so = new SerializedObject(mr);
                string[] props = { "m_Materials", "m_CastShadows", "m_ReceiveShadows" };
                for (int i = 0; i < props.Length; i++)
                {
                    var p = so.FindProperty(props[i]);
                    if (p != null && p.prefabOverride)
                        PrefabUtility.RevertPropertyOverride(p, InteractionMode.AutomatedAction);
                }
            }
        }

        static void WireCityDressPrefab(Mesh mesh, Material cabMat, Material drkMat)
        {
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var t = FuyukiDistrictUtils.FindChildByName(root.transform, "vending_machines");
                if (t == null)
                {
                    Debug.LogError("FuyukiVendingMachinesBuilder: 'vending_machines' child not found in CityDress.prefab.");
                    return;
                }
                if (t.TryGetComponent<MeshFilter>(out var mf))
                    mf.sharedMesh = mesh;
                if (t.TryGetComponent<MeshRenderer>(out var mr))
                {
                    mr.sharedMaterials = new[] { cabMat, drkMat };
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
                PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void ConfigureSkyGlow(Material cabMat, Material drkMat, Mesh expectedMesh = null)
        {
            var legacyMat = AssetDatabase.LoadAssetAtPath<Material>(LegacyVendingFrontMatPath);
            var mapRoot = PrefabUtility.LoadPrefabContents(MapPrefabPath);
            try
            {
                // Strip any stale nested-prefab MeshFilter/MeshRenderer overrides on vending_machines
                // so FuyukiMap.prefab always inherits CityDress.prefab's live mesh & materials cleanly.
                var vt = FuyukiDistrictUtils.FindChildByName(mapRoot.transform, "vending_machines");
                StripVendingComponentOverrides(vt, expectedMesh);

                var sky = mapRoot.GetComponent<MapSky>();
                if (sky == null) return;

                var so = new SerializedObject(sky);
                var arr = so.FindProperty("glowEntries");
                if (arr != null && arr.isArray)
                {
                    // Remove broken legacy lit_135 black-emission entry if still present
                    if (legacyMat != null)
                    {
                        for (int i = arr.arraySize - 1; i >= 0; i--)
                        {
                            var el = arr.GetArrayElementAtIndex(i);
                            if (el.FindPropertyRelative("Material").objectReferenceValue == legacyMat)
                                arr.DeleteArrayElementAtIndex(i);
                        }
                    }

                    UpsertGlowEntry(arr, cabMat, CabinetDayEmission, CabinetNightEmission);
                    UpsertGlowEntry(arr, drkMat, DrinksDayEmission, DrinksNightEmission);

                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(sky);
                    PrefabUtility.SaveAsPrefabAsset(mapRoot, MapPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(mapRoot);
            }
        }

        static void ClearStaleSceneVendingOverride(Mesh expectedMesh)
        {
            var mw = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mw == null || mw.CityDress == null) return;
            var vt = FuyukiDistrictUtils.FindChildByName(mw.CityDress, "vending_machines");
            StripVendingComponentOverrides(vt, expectedMesh);
        }

        static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color dayEmission, Color nightEmission)
        {
            int idx = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                if (el.FindPropertyRelative("Material").objectReferenceValue == mat)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                idx = arr.arraySize;
                arr.arraySize++;
            }
            var entry = arr.GetArrayElementAtIndex(idx);
            entry.FindPropertyRelative("Material").objectReferenceValue = mat;
            entry.FindPropertyRelative("UseShaderGlow").boolValue = false;
            entry.FindPropertyRelative("DayEmission").colorValue = dayEmission;
            entry.FindPropertyRelative("NightEmission").colorValue = nightEmission;
            entry.FindPropertyRelative("DayGlow").floatValue = 0f;
            entry.FindPropertyRelative("NightGlow").floatValue = 0f;
        }
    }
}
