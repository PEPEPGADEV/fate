using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the Ryuudou Temple Precinct (X in [-94, -60], Z in [-2, 46]):
    /// 1. Safely patches missing 0.32m Relief grid holes in relief_9, relief_18, and relief_27 while
    ///    extending Temp/FuyukiReliefOrigPos.bin instead of deleting it.
    /// 2. Shapes the 7.68m Upper Sacred Precinct, 5.12m Mid Mountain Bastion & stair mid-landings,
    ///    and 2.56m Lower Park forecourts while preserving School & stair carvings.
    /// 3. Builds retaining walls, cheek walls, center handrails, Kidan plinth, front granite steps,
    ///    Sando paving, Tsuijibei walls, Kitamon North Gate, Chozuya, Shoro bell pavilion, Saisenbako,
    ///    Ema rack, corner sakura planters, and 12 Ishi-doro stone lanterns with night lights.
    /// 4. Idempotently trims legacy Relief/extra_stairs/ArenaBase foliage/cauldron rack & shapes OutskirtsPort.
    /// </summary>
    public static partial class FuyukiRyuudouBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string OutskirtsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string ReliefMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/Relief_meshes.asset";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string OutskirtsMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/OutskirtsPort_meshes.asset";
        public const string SouthRiverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSouthRiver_meshes.asset";
        public const string SWParkMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSWPark_meshes.asset";
        public const string NWMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiNWTerraces_meshes.asset";
        public const string RyuudouMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiRyuudou_meshes.asset";
        const string ChurchMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiChurchRedesign_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string GraniteStepMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_077.mat";
        const string PlasterMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_080.mat";
        const string WoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string RoofTileMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_686.mat";
        const string DarkGraniteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string WaterMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_water_625.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string PlanterSoilMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_grave_turf.mat";
        const string PlanterBlossomMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_planter_blossom.mat";
        const string SakuraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab";

        const float TempleY = 7.68f, BastionY = 5.12f, ParkY = 2.56f;

        static readonly Rect RyuudouReliefTrimXZ = Rect.MinMaxRect(-83.80f, 19.80f, -62.50f, 46.20f);
        static readonly Rect NWEmiyaStairTrimXZ = Rect.MinMaxRect(-75.20f, 42.50f, -71.50f, 49.20f);
        static readonly Rect NWEmiyaWallsTrimXZ = Rect.MinMaxRect(-80.50f, 45.50f, -71.90f, 55.00f);
        static readonly Rect NWC01TrimXZ = Rect.MinMaxRect(-41.60f, 45.00f, -37.50f, 49.80f);
        static readonly Rect NWWallsTrimXZ = Rect.MinMaxRect(-50.00f, 44.50f, -29.50f, 67.00f);
        static readonly Rect RyuudouFoliageTrimXZ = Rect.MinMaxRect(-88.50f, -1.80f, -61.50f, 46.20f);
        static readonly Rect RyuudouPetalTrimXZ = Rect.MinMaxRect(-88.50f, 1.20f, -61.50f, 46.20f);
        static readonly Rect EmiyaGroveFoliageTrimXZ = Rect.MinMaxRect(-80.20f, 45.80f, -63.00f, 61.40f);
        static readonly Rect SWGroveClutterTrimXZ = Rect.MinMaxRect(-83.50f, -17.50f, -61.50f, 12.28f);

        static readonly string[] ArenaDisableProps =
        {
            "m_ryuu1_101_-3_0",
            "m_bad_stonefloor001_49_-3_0",
            "m_bad_stonefloor001_49_-2_0",
        };

        static readonly string[] RyuudouFoliagePrefixes =
        {
            "m_petals_plumblossom_00_",
            "m_leaves_fallen_00_",
            "m_wood001_",
            "m_bush_spring_02_67_",
            "m_bush_ti10_01_",
            "m_campfire_rocks001_",
            "m_flowers_00_",
            "m_flowers_01_",
            "m_log002_",
            "m_plants001_",
            "m_tree_oak_leaves_05_",
        };

        [MenuItem("Fbt/Map/Rebuild Ryuudou Temple Precinct")]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var stepMat = AssetDatabase.LoadAssetAtPath<Material>(GraniteStepMatPath);
            var plasterMat = AssetDatabase.LoadAssetAtPath<Material>(PlasterMatPath);
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>(WoodMatPath);
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>(RoofTileMatPath);
            var darkGraniteMat = AssetDatabase.LoadAssetAtPath<Material>(DarkGraniteMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var soilMat = AssetDatabase.LoadAssetAtPath<Material>(PlanterSoilMatPath) ?? darkGraniteMat;
            var blossomMat = AssetDatabase.LoadAssetAtPath<Material>(PlanterBlossomMatPath) ?? soilMat;

            if (wallMat == null || copingMat == null || stepMat == null || plasterMat == null || woodMat == null
                || roofMat == null || darkGraniteMat == null || ironMat == null || waterMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiRyuudouBuilder: missing required Ryuudou materials.");
                return;
            }

            // 1. Safe grid-hole patch (never deletes baseline cache) & unified stairs + elevation shaping
            EnsureReliefHolesPatched();
            FuyukiStairsBuilder.RebuildAll();

            // 2. Build all Ryuudou retaining walls, stairs trim, courtyard architecture & props
            var arch = BuildArchitecture();
            var allMeshes = new List<Mesh>
            {
                arch.RetainingWalls,
                arch.RetainingCoping,
                arch.MidLandings,
                arch.Handrails,
                arch.KidanAndSandoGranite,
                arch.CourtyardGraniteObs,
                arch.SandoAndStepKerbs,
                arch.GraniteSteps,
                arch.TsuijibeiBase,
                arch.TsuijibeiPlaster,
                arch.CourtyardWoodObs,
                arch.CourtyardWoodIgnored,
                arch.TiledRoofs,
                arch.BronzeAndIron,
                arch.ChozuyaWater,
                arch.CourtyardStoneObs,
                arch.LanternGlow,
                arch.PlanterSoil,
                arch.PlanterBlossom,
            };

            // 3. Idempotently trim Relief.prefab legacy stairs/walls/relief_45/extra_stairs
            var trimmedRelief = BuildTrimmedReliefMeshes(allMeshes);

            // 4. Idempotently trim ArenaBase.prefab cauldron rack & overlapping foliage/decal props
            var trimmedArena = BuildTrimmedArenaMeshes(allMeshes);

            // 5. Idempotently clamp OutskirtsPort ground under Ryuudou & lower park
            var outGround = BuildShapedOutskirtsGround(allMeshes);

            FuyukiDistrictUtils.SaveMeshLibrary(RyuudouMeshesPath, allMeshes.ToArray());

            // 6. Wire Relief, ArenaBase, OutskirtsPort, Trees, StreetLamps
            WireReliefPrefab(trimmedRelief, in arch, wallMat, copingMat, stepMat, ironMat);
            WireArenaBasePrefab(trimmedArena, in arch,
                wallMat, copingMat, stepMat, plasterMat, woodMat, roofMat,
                darkGraniteMat, ironMat, waterMat, glowMat, soilMat, blossomMat);
            WireOutskirtsPrefab(outGround);
            UpdateRyuudouTrees();
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath, "RyuudouTempleLights", "RyuudouLantern",
                arch.LightPositions, 0f, new Color(1.0f, 0.80f, 0.48f, 1f), 7.5f, 4.2f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiRyuudouBuilder: rebuilt Ryuudou Temple Precinct, retaining walls, courtyard, trees, and lights.");
        }

        public static void EnsureReliefHolesPatched()
        {
            var patchSpecs = new (string goName, Rect box, float fillY)[]
            {
                ("relief_9",  Rect.MinMaxRect(-88.24f, 15.12f, -67.76f, 18.64f), TempleY),
                ("relief_9",  Rect.MinMaxRect(-81.84f, -1.84f, -67.76f, 15.12f), ParkY),
                ("relief_18", Rect.MinMaxRect(-88.24f, 18.64f, -67.76f, 34.32f), TempleY),
                ("relief_18", Rect.MinMaxRect(-81.84f, 34.32f, -67.76f, 39.12f), BastionY),
                ("relief_27", Rect.MinMaxRect(-81.84f, 39.12f, -67.76f, 56.00f), ParkY),
            };
            FuyukiDistrictUtils.PatchReliefChunks(ReliefPrefabPath, patchSpecs, averageNeighborY: true);
        }

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float y)
        {
            if (IsOutsideRyuudouDomain(wx, wz)) return;
            if (TryEvaluateRyuudouY(wx, wz, out float shaped))
                y = shaped;
        }

        public static void PostCarveClamp(float wx, float wz, ref float y)
        {
            if (IsOutsideRyuudouDomain(wx, wz)) return;

            // Preserve carved stair treads strictly inside flights so boundary lines stay flush
            bool inStair14a = wx > -67.74f && wx < -63.30f && wz >= 21.80f && wz <= 26.36f;
            bool inStair14b = wx > -73.18f && wx < -69.06f && wz >= 21.80f && wz <= 26.36f;
            bool inStair15a = wx >= -79.16f && wx <= -75.56f && wz > 34.02f && wz < 38.14f;
            bool inStair15b = wx >= -79.16f && wx <= -75.56f && wz > 39.78f && wz < 43.90f;
            bool inStair16  = wx >= -74.36f && wx <= -72.04f && wz > 45.54f && wz < 49.66f;
            bool inStair17a = wx >= -79.16f && wx <= -75.56f && wz > 11.30f && wz < 15.42f;
            bool inStair17b = wx >= -79.16f && wx <= -75.56f && wz > 5.54f && wz < 9.66f;
            if (inStair14a || inStair14b || inStair15a || inStair15b || inStair16 || inStair17a || inStair17b)
                return;

            if (TryEvaluateRyuudouY(wx, wz, out float clamped))
                y = clamped;
        }

        static bool IsOutsideRyuudouDomain(float wx, float wz)
        {
            if (wx < -88.30f || wx > -59.60f || wz < -1.80f || wz > 55.00f)
                return true;
            if (wz > 46.20f && (wx < -79.60f || wx > -71.88f))
                return true;
            // Skip School 3.84m plateau & Stair_13_SchoolWestPark
            if ((wx >= -70.50f && wz <= 11.50f && (wx >= -65.96f || wz >= 8.20f)) || (wx >= -65.96f && wz <= 22.60f))
                return true;
            // Preserve outer west skirt outside the 7.68m upper temple precinct
            if (wx <= -81.80f && (wz < 15.12f || wz > 34.32f))
                return true;
            return false;
        }

        static bool TryEvaluateRyuudouY(float wx, float wz, out float targetY)
        {
            // 1. Upper Sacred Precinct (7.68m), including exact East, North & South stair crest boundaries
            bool inEastTop = wx >= -73.32f && wx <= -73.18f && wz >= 21.72f && wz <= 26.44f;
            bool inNorthTop = wx >= -79.28f && wx <= -75.44f && wz >= 33.88f && wz <= 34.02f;
            bool inSouthTop = wx >= -79.28f && wx <= -75.44f && wz >= 15.42f && wz <= 15.56f;
            if ((wx >= -88.30f && wx <= -73.32f && wz >= 15.56f && wz <= 33.88f) || inEastTop || inNorthTop || inSouthTop) { targetY = TempleY; return true; }
            // 2. Depress Relief under monolithic 5.12m granite mid-landings (eliminates cylinder bulge)
            if ((wx >= -69.08f && wx <= -67.72f && wz >= 21.72f && wz <= 26.44f)
                || (wx >= -79.28f && wx <= -75.44f && wz >= 38.12f && wz <= 39.80f)
                || (wx >= -79.28f && wx <= -75.44f && wz >= 9.66f && wz <= 11.30f))
                { targetY = BastionY - 0.38f; return true; }
            // 3. NW Emiya Grove 5.12m Plateau
            if (wx >= -79.44f && wx <= -71.88f && wz >= (wx >= -74.36f ? 49.64f : 48.04f) && wz <= 55.00f) { targetY = BastionY; return true; }
            // 4. Mid Mountain Bastion (5.12m), including Stair_17a southern protrusion inside cheek walls
            if ((wx >= -81.40f && wx <= -67.88f && wz >= 12.36f && wz <= 38.04f)
                || (wx >= -79.28f && wx <= -75.44f && wz >= 11.30f && wz <= 12.36f)) { targetY = BastionY; return true; }
            // 5. Flat Lower Park & Forecourts (2.56m)
            if (wx >= -81.60f && wz >= -1.60f && wz <= 47.80f && !(wx > -71.88f && wz > 46.00f)) { targetY = ParkY; return true; }
            targetY = 0f;
            return false;
        }

        static Dictionary<string, Mesh> BuildTrimmedReliefMeshes(List<Mesh> allMeshes)
        {
            var origRelief = LoadOriginalReliefMeshByGoName();
            var trimmed = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var specs = new (string goName, Rect[] boxes)[]
            {
                ("steps_0",      new[] { NWC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("nosing_0",     new[] { NWC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("kerbs_0",      new[] { NWC01TrimXZ, RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
                ("walls_0",      new[] { NWWallsTrimXZ, RyuudouReliefTrimXZ, NWEmiyaWallsTrimXZ }),
                ("kerbs_1",      new[] { NWWallsTrimXZ, RyuudouReliefTrimXZ, NWEmiyaWallsTrimXZ }),
                ("relief_45",    new[] { NWWallsTrimXZ, RyuudouReliefTrimXZ }),
                ("extra_stairs", new[] { RyuudouReliefTrimXZ, NWEmiyaStairTrimXZ }),
            };

            foreach (var (goName, boxes) in specs)
            {
                if (!origRelief.TryGetValue(goName, out var src) || src == null || !src.isReadable)
                    continue;
                var m = FuyukiDistrictUtils.TrimMeshOutsideRects(src, null, goName + "_ryuudou_trimmed", boxes);
                trimmed[goName] = m;
                allMeshes.Add(m);
            }
            return trimmed;
        }

        static Dictionary<string, Mesh> LoadOriginalReliefMeshByGoName() =>
            FuyukiDistrictUtils.LoadOriginalReliefMeshByGoName(ReliefPrefabPath, ReliefMeshesPath);

        static Dictionary<string, Mesh> BuildTrimmedArenaMeshes(List<Mesh> allMeshes)
        {
            var arenaLib = FuyukiDistrictUtils.LoadAssetMeshLookup(ArenaMeshesPath);
            var swLib = FuyukiDistrictUtils.LoadAssetMeshLookup(SWParkMeshesPath);
            var nwLib = FuyukiDistrictUtils.LoadAssetMeshLookup(NWMeshesPath);
            var srLib = FuyukiDistrictUtils.LoadAssetMeshLookup(SouthRiverMeshesPath);
            var seLib = FuyukiDistrictUtils.LoadAssetMeshLookup(ChurchMeshesPath);

            var trimmed = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var clutterBoxes = new[] { RyuudouFoliageTrimXZ, EmiyaGroveFoliageTrimXZ, SWGroveClutterTrimXZ };
            var petalBoxes = new[] { RyuudouPetalTrimXZ, EmiyaGroveFoliageTrimXZ };

            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                // Trim wooden cauldron rack out of o_ryuu4_0_52 (ArenaBase_m42)
                var ryuu4 = FuyukiDistrictUtils.FindChildByName(root.transform, "o_ryuu4_0_52");
                if (ryuu4 != null && ryuu4.TryGetComponent<MeshFilter>(out var r4mf))
                {
                    if (arenaLib.TryGetValue("ArenaBase_m42", out var src42) && src42.isReadable)
                    {
                        var trimmed42 = TrimCauldronRack(src42, ryuu4, "o_ryuu4_0_52_ryuudou_trimmed");
                        trimmed["o_ryuu4_0_52"] = trimmed42;
                        allMeshes.Add(trimmed42);
                    }
                    else if (r4mf.sharedMesh != null)
                    {
                        Debug.LogWarning("FuyukiRyuudouBuilder: ArenaBase_m42 not found/readable in ArenaBase_meshes.asset.");
                    }
                }

                // Trim all matching foliage/decal/overlay meshes overlapping RyuudouFoliageTrimXZ
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.gameObject.name;
                    if (mf.sharedMesh == null || n.EndsWith("_OptChunks", StringComparison.Ordinal)) continue;
                    if (!IsRyuudouFoliageProp(n)) continue;

                    Mesh src = ResolvePreRyuudouArenaMesh(n, mf.sharedMesh, swLib, nwLib, srLib, seLib, arenaLib);
                    if (src == null || !src.isReadable) continue;
                    var boxes = IsGroundPetalOrFlowerProp(n) ? petalBoxes : clutterBoxes;
                    if (!FuyukiDistrictUtils.HasTrianglesInRects(src, mf.transform, boxes)) continue;

                    string outName = n + "__" + src.name + "_ryuudou_trimmed";
                    var m = FuyukiDistrictUtils.TrimMeshOutsideRects(src, mf.transform, outName, boxes);
                    trimmed[n] = m;
                    allMeshes.Add(m);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return trimmed;
        }

        static Mesh ResolvePreRyuudouArenaMesh(
            string propName, Mesh cur,
            Dictionary<string, Mesh> swLib, Dictionary<string, Mesh> nwLib,
            Dictionary<string, Mesh> srLib, Dictionary<string, Mesh> seLib,
            Dictionary<string, Mesh> arenaLib)
        {
            if (cur == null) return null;
            if (!cur.name.EndsWith("_ryuudou_trimmed", StringComparison.Ordinal))
                return cur;

            // Priority check: latest SW / NW / SR trims by propName, or exact embedded source name
            if (swLib.TryGetValue(propName + "_sw_trimmed", out var swProp)) return swProp;
            if (nwLib.TryGetValue(propName + "_nw_trimmed", out var nwProp)) return nwProp;
            if (srLib.TryGetValue(propName + "_sr_trimmed", out var srProp)) return srProp;
            if (seLib.TryGetValue(propName + "_se_trimmed", out var seProp)) return seProp;

            const string suf = "_ryuudou_trimmed";
            string inner = cur.name.Substring(0, cur.name.Length - suf.Length);
            int sep = inner.IndexOf("__", StringComparison.Ordinal);
            string baseName = sep >= 0 ? inner.Substring(sep + 2) : inner;

            if (swLib.TryGetValue(baseName, out var m)) return m;
            if (nwLib.TryGetValue(baseName, out m)) return m;
            if (srLib.TryGetValue(baseName, out m)) return m;
            if (seLib.TryGetValue(baseName, out m)) return m;
            if (arenaLib.TryGetValue(baseName, out m)) return m;
            return cur;
        }

        static bool IsRyuudouFoliageProp(string n)
        {
            for (int i = 0; i < RyuudouFoliagePrefixes.Length; i++)
                if (n.StartsWith(RyuudouFoliagePrefixes[i], StringComparison.Ordinal))
                    return true;
            return false;
        }

        static bool IsGroundPetalOrFlowerProp(string n) =>
            n.StartsWith("m_petals_plumblossom_00_", StringComparison.Ordinal)
            || n.StartsWith("m_flowers_00_", StringComparison.Ordinal)
            || n.StartsWith("m_flowers_01_", StringComparison.Ordinal);

        static Mesh TrimCauldronRack(Mesh src, Transform xf, string newName)
        {
            var dst = UnityEngine.Object.Instantiate(src);
            dst.name = newName;
            var verts = dst.vertices;
            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = xf.TransformPoint(verts[tris[t]]);
                    Vector3 b = xf.TransformPoint(verts[tris[t + 1]]);
                    Vector3 c = xf.TransformPoint(verts[tris[t + 2]]);
                    float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                    float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                    if (maxX >= -84.20f && maxY <= 9.15f && minZ >= 23.80f && maxZ <= 25.90f) continue;
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }
            dst.RecalculateBounds();
            return dst;
        }

        static Mesh BuildShapedOutskirtsGround(List<Mesh> allMeshes)
        {
            var srLib = FuyukiDistrictUtils.LoadAssetMeshLookup(SouthRiverMeshesPath);
            var outLib = FuyukiDistrictUtils.LoadAssetMeshLookup(OutskirtsMeshesPath);
            Mesh src = srLib.TryGetValue("OutskirtsPort_m532_sr_shaped", out var srMesh)
                ? srMesh : (outLib.TryGetValue("OutskirtsPort_m532", out var origMesh) ? origMesh : null);

            Mesh shaped = null;
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var gt = root.transform.Find("FuyukiOutskirts/outskirts_ground");
                if (gt == null) return null;
                if (gt.TryGetComponent<MeshFilter>(out var gmf)
                    && gmf.sharedMesh != null
                    && string.Equals(gmf.sharedMesh.name, "OutskirtsPort_m532_castle_shaped", StringComparison.Ordinal)
                    && gmf.sharedMesh.isReadable)
                    src = gmf.sharedMesh;
                if (src == null || !src.isReadable) return null;

                shaped = UnityEngine.Object.Instantiate(src);
                shaped.name = "OutskirtsPort_m532_ryuudou_shaped";
                var v = shaped.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 wp = gt.TransformPoint(v[i]);
                    if (wp.x >= -94.6f && wp.x <= -72.8f && wp.z >= 15.0f && wp.z <= 34.4f)
                    {
                        wp.y = Mathf.Min(wp.y, 7.00f);
                        v[i] = gt.InverseTransformPoint(wp);
                    }
                    else if (wp.x >= -81.40f && wp.x <= -61.5f && wp.z >= -1.8f && wp.z <= 46.2f)
                    {
                        wp.y = Mathf.Min(wp.y, 2.15f);
                        v[i] = gt.InverseTransformPoint(wp);
                    }
                }
                shaped.vertices = v;
                shaped.RecalculateNormals();
                shaped.RecalculateBounds();
                allMeshes.Add(shaped);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return shaped;
        }
    }
}
