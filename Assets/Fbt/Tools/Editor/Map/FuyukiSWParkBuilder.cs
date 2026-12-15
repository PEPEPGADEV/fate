using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Cleans up glitchy Dota foliage/camp artifacts in the SW south pocket (X in [-63, -46], Z in [-18, -10])
    /// and replaces the awkward mound with a flat, walkable Miyama roadside pocket park featuring
    /// a southern stone-and-iron overlook balustrade, corner planters, cedar benches, a notice board kiosk,
    /// River_m372 plinth streetlamps with night lights, framing sakura trees, plus SW road/wire repairs and school campus.
    /// </summary>
    public static partial class FuyukiSWParkBuilder
    {
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string SWParkMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiSWPark_meshes.asset";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string RiverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset";
        public const string CityDressMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/CityDress_meshes.asset";

        internal const string StepsMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_077.mat";
        internal const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        internal const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        internal const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        internal const string GothicStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        internal const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        internal const string ParkWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        internal const string SakuraPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab";

        internal const string RailPostMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_109.mat";
        internal const string RailBarMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_123.mat";
        internal const string HandrailMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_110.mat";
        internal const string WhiteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_buoy_white.mat";
        internal const string CourtMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_school_court.mat";

        internal const float ParkY = 2.83f;
        static readonly Rect SWPocketTrimBox = Rect.MinMaxRect(-63.5f, -18.5f, -45.5f, -10.0f);

        static readonly string[] PropsToDisable =
        {
            "m_creep_camps001_75_-2_-1",
            "m_wood_001a_120_-2_-1",
            "o_harincity_0_45",
            "m_vapor_white_001_29_-2_0",
        };

        static readonly Rect SchoolWestLandingTrimBox = Rect.MinMaxRect(-71.50f, 5.00f, -65.50f, 18.50f);
        internal static readonly Rect KonbiniSlopeTrimBox = Rect.MinMaxRect(-43.60f, 14.40f, -35.40f, 27.60f);

        static readonly string[] FoliageToTrim =
        {
            "m_bush_ti10_01_68_-2_-1",
            "m_bush_ti10_01_fade_125_-2_-1",
            "m_bush_journey_01_66_-2_-1",
            "m_plants_journey_001_94_-2_-1",
            "m_journey_ivy001_85_-2_-1",
            "m_log002_87_-2_0",
            "m_campfire_rocks001_71_-2_0",
        };

        static readonly string[] KonbiniFoliageToTrim =
        {
            "m_bush_ti10_01_68_-1_0",
            "m_bush_ti10_01_fade_124_-1_0",
            "m_bush_ti10_01_fade_124_-2_0",
            "m_bush_ti10_01_fade_125_-1_0",
        };

        internal struct SchoolCampusResult
        {
            public Dictionary<string, Mesh> TrimmedArena;
            public Mesh RetainingWalls;
            public Mesh RetainingCoping;
            public Mesh FrontStairCornerSteps;
            public Mesh FencePlinths;
            public Mesh FenceBars;
            public Mesh Handrails;
            public Mesh CourtSurface;
            public Mesh CourtMarkings;
            public Mesh CourtGoalsAndBars;
            public Mesh CampusWood;
            public Mesh CampusStone;
            public Mesh LampFrames;
            public Mesh LampGlows;
        }

        [MenuItem("Fbt/Map/Rebuild SW Pocket Park")]
        public static void RebuildAll()
        {
            var stepsMat = AssetDatabase.LoadAssetAtPath<Material>(StepsMatPath);
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(GothicStoneMatPath);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);
            var railPostMat = AssetDatabase.LoadAssetAtPath<Material>(RailPostMatPath);
            var railBarMat = AssetDatabase.LoadAssetAtPath<Material>(RailBarMatPath);
            var handrailMat = AssetDatabase.LoadAssetAtPath<Material>(HandrailMatPath);
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>(WhiteMatPath);
            var woodMat = FuyukiDistrictUtils.EnsureMaterial(ParkWoodMatPath, new Color(0.46f, 0.30f, 0.18f), 0f, 0.25f);
            var courtMat = EnsureCourtMaterial();

            if (stepsMat == null || wallMat == null || copingMat == null || ironMat == null || stoneMat == null || glowMat == null
                || railPostMat == null || railBarMat == null || handrailMat == null || whiteMat == null)
            {
                Debug.LogError("FuyukiSWParkBuilder: missing base materials.");
                return;
            }

            // Unified stairs + Relief height shaping pass
            FuyukiStairsBuilder.RebuildAll();

            var lamps = LoadNorthCanalLampTemplates();
            var lightPositions = new List<Vector3>();

            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var ironGen = new MeshGen();
            var stoneGen = new MeshGen();
            var woodGen = new MeshGen();
            var kioskGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();
            var railPostGen = new MeshGen();

            // 1. Continuous U-shaped stone retaining plinth & coping under SW Pocket Park
            wallGen.AddMiteredWallRun(
                new[] { new Vector2(-61.00f, -12.05f), new Vector2(-61.00f, -15.60f), new Vector2(-46.80f, -15.60f), new Vector2(-46.80f, -12.05f) },
                2.30f, ParkY, 0.36f);
            copingGen.AddMiteredCopingRun(
                new[] { new Vector2(-61.00f, -12.30f), new Vector2(-61.00f, -15.60f), new Vector2(-46.80f, -15.60f), new Vector2(-46.80f, -12.30f) },
                ParkY, 0.055f, 0.42f, 0.02f);

            // 2. South overlook balustrade, planters, benches, notice kiosk
            BuildSouthBalustrade(wallGen, copingGen, ironGen, new Vector3(-60.8f, ParkY, -15.6f), new Vector3(-46.8f, ParkY, -15.6f));
            BuildPlanterCurb(stoneGen, new Vector3(-60.2f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);
            BuildPlanterCurb(stoneGen, new Vector3(-47.4f, ParkY, -14.7f), 1.75f, 1.55f, 0.30f);
            FuyukiDistrictUtils.BuildBench(stoneGen, woodGen, new Vector3(-56.6f, ParkY, -14.5f), yawDeg: 0f);
            FuyukiDistrictUtils.BuildBench(stoneGen, woodGen, new Vector3(-51.4f, ParkY, -14.5f), yawDeg: 0f);
            BuildNoticeKiosk(kioskGen, stoneGen, new Vector3(-47.3f, ParkY, -12.3f));

            // 3. Two River_m372 plinth streetlamps flanking the balustrade
            foreach (var lp in new[] { new Vector3(-59.0f, ParkY, -15.35f), new Vector3(-48.6f, ParkY, -15.35f) })
            {
                lamps.Plinth.Stamp(railPostGen, lp, 0f, Vector3.one);
                lamps.Pole.Stamp(lanternFrameGen, lp, 0f, Vector3.one);
                lamps.Globe.Stamp(lanternGlowGen, lp, 0f, Vector3.one);
                lightPositions.Add(lp + Vector3.up * 2.32f);
            }

            var parkMeshes = new List<Mesh>
            {
                wallGen.ToMesh("swpark_wall"),
                copingGen.ToMesh("swpark_coping"),
                ironGen.ToMesh("swpark_iron"),
                stoneGen.ToMesh("swpark_stone"),
                woodGen.ToMesh("swpark_wood"),
                kioskGen.ToMesh("swpark_kiosk"),
                lanternFrameGen.ToMesh("swpark_lantern_frames"),
                lanternGlowGen.ToMesh("swpark_lantern_glow"),
                railPostGen.ToMesh("swpark_rail_plinths"),
            };

            // 4. SW road geometry, utility poles/wires, and school campus & sports court
            // (Vending machines are owned deterministically by FuyukiVendingMachinesBuilder.)
            var roadMeshes = BuildSWCorrectedRoadMeshes(parkMeshes);
            var polesMesh = BuildSWConnectedPolesAndWires(parkMeshes);
            var schoolResult = BuildSchoolCampusAndSportsCourt(parkMeshes, in lamps, lightPositions);
            CollectUniqueSchoolMeshes(parkMeshes, in schoolResult);

            // 5. Wire ArenaBase, CityDress, Relief, Trees, and StreetLamps prefabs
            WireArenaBasePrefab(parkMeshes, roadMeshes, in schoolResult,
                wallMat, copingMat, ironMat, stoneMat, woodMat, glowMat, railPostMat, railBarMat, whiteMat, courtMat);
            WireCityDressPrefab(polesMesh, null);
            FuyukiVendingMachinesBuilder.RebuildAll();
            WireReliefPrefab(in schoolResult, stepsMat, wallMat, copingMat, railPostMat, railBarMat, handrailMat);
            UpdateParkTrees();
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath, "SWParkLights", "SWParkLamp",
                lightPositions, 0f, new Color(1.0f, 0.74f, 0.40f, 1f), 8.5f, 5.0f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiSWParkBuilder: rebuilt SW pocket park, roads, utility wires, and school campus.");
        }

        static void CollectUniqueSchoolMeshes(List<Mesh> parkMeshes, in SchoolCampusResult s)
        {
            void Add(Mesh m) { if (m != null && !parkMeshes.Contains(m)) parkMeshes.Add(m); }
            Add(s.RetainingWalls); Add(s.RetainingCoping); Add(s.FrontStairCornerSteps);
            Add(s.FencePlinths); Add(s.FenceBars); Add(s.Handrails);
            Add(s.CourtSurface); Add(s.CourtMarkings); Add(s.CourtGoalsAndBars);
            Add(s.CampusWood); Add(s.CampusStone);
            Add(s.LampFrames); Add(s.LampGlows);
            if (s.TrimmedArena != null) foreach (var kv in s.TrimmedArena) Add(kv.Value);
        }

        static void WireArenaBasePrefab(
            List<Mesh> parkMeshes, Dictionary<string, Mesh> roadMeshes, in SchoolCampusResult schoolResult,
            Material wallMat, Material copingMat, Material ironMat, Material stoneMat, Material woodMat,
            Material glowMat, Material railPostMat, Material railBarMat, Material whiteMat, Material courtMat)
        {
            var trimmedMeshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var propName in PropsToDisable)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, propName);
                    if (t != null) t.gameObject.SetActive(false);
                }

                var arenaLib = FuyukiDistrictUtils.LoadAssetMeshLookup(ArenaMeshesPath);
                var srLib = FuyukiDistrictUtils.LoadAssetMeshLookup(FuyukiSouthRiverBuilder.SouthRiverMeshesPath);
                var trimBoxes = new[] { SWPocketTrimBox, SchoolFoliageTrimBox, SchoolWestLandingTrimBox, KonbiniSlopeTrimBox };
                var foliageNames = new HashSet<string>(FoliageToTrim, StringComparer.Ordinal);
                if (SchoolFoliageToTrim != null)
                    foreach (var nm in SchoolFoliageToTrim) foliageNames.Add(nm);
                if (KonbiniFoliageToTrim != null)
                    foreach (var nm in KonbiniFoliageToTrim) foliageNames.Add(nm);

                foreach (var foliageName in foliageNames)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, foliageName);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var mf)) continue;
                    Mesh sourceMesh = ResolveFoliageSourceMesh(arenaLib, srLib, mf.sharedMesh, foliageName);
                    if (sourceMesh == null || !sourceMesh.isReadable) continue;
                    string outMeshName = sourceMesh.name.StartsWith("ArenaBase_", StringComparison.Ordinal)
                        ? sourceMesh.name.Replace("_sr_trimmed", "") + "_sw_trimmed"
                        : foliageName + "_sw_trimmed";
                    var trimmed = FuyukiDistrictUtils.TrimMeshOutsideRects(sourceMesh, null, outMeshName, trimBoxes);
                    trimmedMeshes[foliageName] = trimmed;
                    parkMeshes.Add(trimmed);
                }

                if (schoolResult.TrimmedArena != null)
                    foreach (var kv in schoolResult.TrimmedArena)
                        if (!trimmedMeshes.ContainsKey(kv.Key) && kv.Value != null) trimmedMeshes[kv.Key] = kv.Value;

                FuyukiDistrictUtils.SaveMeshLibrary(SWParkMeshesPath, parkMeshes.ToArray());

                void ApplyMeshes(Dictionary<string, Mesh> dict)
                {
                    if (dict == null) return;
                    foreach (var kv in dict)
                    {
                        var t = FuyukiDistrictUtils.FindChildByName(root.transform, kv.Key);
                        if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                    }
                }
                ApplyMeshes(trimmedMeshes);
                ApplyMeshes(roadMeshes);

                var old = root.transform.Find("SWPocketPark");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var container = new GameObject("SWPocketPark");
                container.transform.SetParent(root.transform, false);

                FuyukiDistrictUtils.AddNode(container.transform, "SWParkBalustradeWall", parkMeshes[0], wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkBalustradeCoping", parkMeshes[1], copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkBalustradeIron", parkMeshes[2], ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkStoneDetails", parkMeshes[3], stoneMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkWoodBenches", parkMeshes[4], woodMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkNoticeKiosk", parkMeshes[5], woodMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkLanternFrames", parkMeshes[6], railBarMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWParkLanternGlow", parkMeshes[7], glowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(container.transform, "SWRailPlinths", parkMeshes[8], railPostMat, MapSurfaceKind.Obstacle, false);

                if (schoolResult.CourtSurface != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolAthleticCourtSurface", schoolResult.CourtSurface, courtMat, MapSurfaceKind.WalkableGround, false);
                if (schoolResult.CourtMarkings != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolAthleticCourtMarkings", schoolResult.CourtMarkings, whiteMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.CourtGoalsAndBars != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolAthleticGoalsAndBars", schoolResult.CourtGoalsAndBars, whiteMat, MapSurfaceKind.Obstacle, false);
                if (schoolResult.CampusWood != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolCampusWood", schoolResult.CampusWood, woodMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.CampusStone != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolCampusStone", schoolResult.CampusStone, copingMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.LampFrames != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolCampusLampFrames", schoolResult.LampFrames, railBarMat, MapSurfaceKind.Ignored, false);
                if (schoolResult.LampGlows != null) FuyukiDistrictUtils.AddNode(container.transform, "SchoolCampusLampGlows", schoolResult.LampGlows, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void WireCityDressPrefab(Mesh polesMesh, Mesh vendingMesh)
        {
            if (polesMesh == null && vendingMesh == null) return;
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                bool dirty = false;
                if (polesMesh != null)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, "poles_and_wires");
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) { mf.sharedMesh = polesMesh; dirty = true; }
                }
                if (vendingMesh != null)
                {
                    var t = FuyukiDistrictUtils.FindChildByName(root.transform, "vending_machines");
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) { mf.sharedMesh = vendingMesh; dirty = true; }
                }
                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void WireReliefPrefab(in SchoolCampusResult s, Material stepsMat, Material wallMat, Material copingMat, Material railPostMat, Material railBarMat, Material handrailMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("SchoolRetainingWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("SchoolRetainingWalls");
                group.transform.SetParent(fuyukiRelief, false);
                if (s.RetainingWalls != null) FuyukiDistrictUtils.AddNode(group.transform, "SchoolRetainingWalls", s.RetainingWalls, wallMat, MapSurfaceKind.Obstacle, false);
                if (s.RetainingCoping != null) FuyukiDistrictUtils.AddNode(group.transform, "SchoolRetainingCoping", s.RetainingCoping, copingMat, MapSurfaceKind.Ignored, false);
                if (s.FrontStairCornerSteps != null) FuyukiDistrictUtils.AddNode(group.transform, "steps_school_ne", s.FrontStairCornerSteps, stepsMat, MapSurfaceKind.Auto, false);
                if (s.FencePlinths != null) FuyukiDistrictUtils.AddNode(group.transform, "SchoolFencePlinths", s.FencePlinths, railPostMat, MapSurfaceKind.Obstacle, false);
                if (s.FenceBars != null) FuyukiDistrictUtils.AddNode(group.transform, "SchoolFenceBars", s.FenceBars, railBarMat, MapSurfaceKind.Obstacle, false);
                if (s.Handrails != null) FuyukiDistrictUtils.AddNode(group.transform, "SchoolStairHandrails", s.Handrails, handrailMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Mesh ResolveFoliageSourceMesh(
            Dictionary<string, Mesh> arenaLib,
            Dictionary<string, Mesh> srLib,
            Mesh currentMesh,
            string foliageName)
        {
            if (currentMesh != null)
            {
                string curName = currentMesh.name;
                string baseName = FuyukiDistrictUtils.StripDistrictMeshAffixes(curName);
                if (srLib.TryGetValue(baseName + "_sr_trimmed", out var srMesh))
                    return srMesh;
                if (srLib.TryGetValue(foliageName + "_sr_trimmed", out var srByGo))
                    return srByGo;
                if (curName.EndsWith("_sr_trimmed", StringComparison.Ordinal)
                    && !curName.EndsWith("_sw_trimmed", StringComparison.Ordinal))
                    return currentMesh;
                if (arenaLib.TryGetValue(baseName, out var arenaOrig))
                    return arenaOrig;
            }
            return arenaLib.TryGetValue(foliageName, out var orig) ? orig : currentMesh;
        }

        static void BuildSouthBalustrade(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.30f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.38f, 0.08f, totalLen), yaw);

            const int segs = 4;
            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }
            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f), p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);
                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                    ironGen.AddBox(Vector3.Lerp(p0, p1, k / (float)pickets) + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
            }
        }

        static void BuildPlanterCurb(MeshGen stoneGen, Vector3 center, float sizeX, float sizeZ, float h)
        {
            float t = 0.16f, hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, hz - t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(0f, h * 0.5f, -hz + t * 0.5f), new Vector3(sizeX, h, t));
            stoneGen.AddBox(center + new Vector3(-hx + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
            stoneGen.AddBox(center + new Vector3(hx - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, sizeZ - t * 2f));
        }

        static void BuildNoticeKiosk(MeshGen woodGen, MeshGen stoneGen, Vector3 pos)
        {
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, -0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            stoneGen.AddBox(pos + new Vector3(0f, 0.14f, 0.78f), new Vector3(0.24f, 0.28f, 0.24f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, -0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.15f, 0.78f), new Vector3(0.14f, 1.95f, 0.14f));
            woodGen.AddBox(pos + new Vector3(0f, 1.40f, 0f), new Vector3(0.10f, 0.96f, 1.48f));
            woodGen.AddPitchedRoof(pos, widthX: 0.78f, depthZ: 1.96f, eaveH: 2.08f, ridgeH: 2.42f, yawDeg: 0f);
            stoneGen.AddBox(pos + new Vector3(-0.055f, 1.40f, 0f), new Vector3(0.02f, 0.76f, 1.28f));
        }

        static Material EnsureCourtMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CourtMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, CourtMatPath);
                mat.SetColor("_BaseColor", new Color(0.64f, 0.53f, 0.40f));
                mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.08f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static void UpdateParkTrees()
        {
            var sakuraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SakuraPrefabPath);
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                if (sakuraPrefab != null)
                {
                    var old = root.transform.Find("SWParkTrees");
                    if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var group = new GameObject("SWParkTrees");
                    group.transform.SetParent(root.transform, false);
                    var spots = new (Vector3 pos, float yaw, float scale)[] { (new Vector3(-60.2f, ParkY, -14.7f), 20f, 0.85f), (new Vector3(-47.4f, ParkY, -14.7f), 110f, 0.85f) };
                    Color sakuraTint = new Color(1f, 0.69f, 0.78f, 0f);
                    for (int i = 0; i < spots.Length; i++)
                    {
                        var sp = spots[i];
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(sakuraPrefab, group.transform);
                        inst.name = $"SWParkSakura_{i:00}";
                        inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                        inst.transform.localScale = Vector3.one * sp.scale;
                        if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree)) tree.Tint = sakuraTint;
                    }
                }
                RelocateSchoolTrees(root);
                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
