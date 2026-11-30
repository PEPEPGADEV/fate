using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;
using MeshStamp = Fbt.Tools.FuyukiMeshStamp;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds North Central Park (X in [-28.8, -0.6], Z in [42.2, 72.8], Y = 2.56m),
    /// West Canal Bank / Waterfront Overlook (X in [0.4, 8.6], Z in [42.5, 73.8], Y = 1.28m),
    /// and North River Bridges / Water Channel (X in [7.7, 17.9], Z in [68.0, 79.6]).
    /// </summary>
    public static partial class FuyukiNorthParkBuilder
    {
        public const string ReliefPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab";
        public const string RiverPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/River.prefab";
        public const string ArenaBasePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab";
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string OutskirtsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";

        public const string RiverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset";
        public const string ArenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset";
        public const string CityDressMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/CityDress_meshes.asset";
        public const string NorthParkMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiNorthPark_meshes.asset";
        public const string NorthBridgesMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiNorthBridges_meshes.asset";

        const string WallMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string ConcreteMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_103.mat";
        const string BridgeDeckMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_092.mat";
        const string RoofTileMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_686.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string DarkGraniteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat";
        const string ParkWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string DarkTimberMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_dark_timber.mat";
        const string TurfMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_grave_turf.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string PeonyBushMatPath = "Assets/Art/Maps/Fuyuki/Materials/tinted_035.mat";
        const string FernPlantMatPath = "Assets/Art/Maps/Fuyuki/Materials/plants_journey_001_057.mat";
        const string WildflowerMatPath = "Assets/Art/Maps/Fuyuki/Materials/flowers_01_046.mat";
        const string BlossomTexPath = "Assets/Art/Maps/Fuyuki/Textures/tex_046.png";
        const string PlanterBlossomMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_planter_blossom.mat";
        const string WaterFallbackMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_river_024.mat";

        const float ParkY = 2.56f;
        const float BankY = 1.28f;
        static readonly Vector2 FountainCenter = new Vector2(-13.45f, 50.55f);

        static readonly Rect[] RiverBanksTrimRects =
        {
            Rect.MinMaxRect(-29.2f, 63.5f, -0.8f, 73.6f),
            Rect.MinMaxRect(-4.8f, 40.6f, 0.9f, 70.5f),
        };

        [MenuItem("Fbt/Map/Rebuild North Park And Bridges", priority = 57)]
        public static void RebuildAll()
        {
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var concreteMat = AssetDatabase.LoadAssetAtPath<Material>(ConcreteMatPath) ?? wallMat;
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(IronMatPath, new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.42f);
            var graniteMat = AssetDatabase.LoadAssetAtPath<Material>(DarkGraniteMatPath)
                ?? FuyukiDistrictUtils.EnsureTexturedMaterial(DarkGraniteMatPath, wallMat != null ? wallMat.GetTexture("_BaseMap") : null, new Color(0.40f, 0.42f, 0.45f), 0.06f, 0.28f);
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>(ParkWoodMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(ParkWoodMatPath, new Color(0.46f, 0.30f, 0.18f), 0f, 0.25f);
            var darkTimberMat = AssetDatabase.LoadAssetAtPath<Material>(DarkTimberMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(DarkTimberMatPath, new Color(0.22f, 0.14f, 0.09f), 0f, 0.22f);
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>(RoofTileMatPath) ?? darkTimberMat;
            var turfMat = AssetDatabase.LoadAssetAtPath<Material>(TurfMatPath)
                ?? FuyukiDistrictUtils.EnsureMaterial(TurfMatPath, new Color(0.21f, 0.33f, 0.19f), 0f, 0.08f);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath)
                ?? FuyukiDistrictUtils.EnsureEmissiveMaterial(LanternGlowMatPath, new Color(1.0f, 0.96f, 0.86f), new Color(0.85f, 0.65f, 0.35f), 0.25f);
            var bushMat = AssetDatabase.LoadAssetAtPath<Material>(PeonyBushMatPath) ?? turfMat;
            var fernMat = AssetDatabase.LoadAssetAtPath<Material>(FernPlantMatPath) ?? turfMat;
            var wildflowerMat = AssetDatabase.LoadAssetAtPath<Material>(WildflowerMatPath) ?? turfMat;
            var blossomMat = AssetDatabase.LoadAssetAtPath<Material>(PlanterBlossomMatPath)
                ?? FuyukiDistrictUtils.EnsureAlphaCutoutMaterial(PlanterBlossomMatPath, BlossomTexPath, new Color(1.0f, 0.94f, 0.97f, 1f), 0.52f);

            if (wallMat == null || copingMat == null)
            {
                Debug.LogError("FuyukiNorthParkBuilder: missing lit_078 / lit_079 base materials.");
                return;
            }

            // 1. Unified Relief height shaping & stair carve pass
            FuyukiStairsBuilder.RebuildAll();

            // 2. Build NorthParkRedesign geometry for ArenaBase.prefab & trimmed fountain mesh
            var wallGen = new MeshGen();
            var copingGen = new MeshGen();
            var ironGen = new MeshGen();
            var graniteObsGen = new MeshGen();
            var woodGen = new MeshGen();
            var timberObsGen = new MeshGen();
            var timberHighGen = new MeshGen();
            var roofGen = new MeshGen();
            var pavFloorGen = new MeshGen();
            var turfGen = new MeshGen();
            var bushGen = new MeshGen();
            var fernGen = new MeshGen();
            var blossomGen = new MeshGen();
            var wildflowerGen = new MeshGen();
            var lanternFrameGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            BuildRetainingWallsAndBalustrades(wallGen, copingGen, ironGen);
            BuildStairCheeksAndHandrails(wallGen, copingGen, ironGen, graniteObsGen);
            BuildFountainFlowerbeds(graniteObsGen, copingGen, turfGen, bushGen, fernGen, blossomGen, wildflowerGen);
            BuildWisteriaPergola(graniteObsGen, copingGen, timberObsGen, timberHighGen, woodGen, blossomGen);
            BuildWaterfrontTeaPavilion(pavFloorGen, graniteObsGen, copingGen, timberObsGen, timberHighGen, roofGen, woodGen, ironGen);
            var lightPositions = BuildBenchesAndLanterns(graniteObsGen, woodGen, lanternFrameGen, lanternGlowGen);

            var parkMeshes = new[]
            {
                wallGen.ToMesh("np_retaining_walls"),
                copingGen.ToMesh("np_stone_coping"),
                ironGen.ToMesh("np_wrought_iron"),
                graniteObsGen.ToMesh("np_granite_obs"),
                woodGen.ToMesh("np_cedar_wood"),
                timberObsGen.ToMesh("np_dark_timber_obs"),
                timberHighGen.ToMesh("np_dark_timber_high"),
                roofGen.ToMesh("np_kawara_roofs"),
                pavFloorGen.ToMesh("np_pavilion_floor"),
                turfGen.ToMesh("np_flowerbed_turf"),
                bushGen.ToMesh("np_flowerbed_bushes"),
                fernGen.ToMesh("np_flowerbed_ferns"),
                blossomGen.ToMesh("np_blossoms"),
                wildflowerGen.ToMesh("np_wildflowers"),
                lanternFrameGen.ToMesh("np_lantern_frames"),
                lanternGlowGen.ToMesh("np_lantern_glow"),
            };

            var trimmedFountain = BuildTrimmedFountainMesh();
            var savedMeshes = new List<Mesh>(parkMeshes);
            if (trimmedFountain != null) savedMeshes.Add(trimmedFountain);
            FuyukiDistrictUtils.SaveMeshLibrary(NorthParkMeshesPath, savedMeshes.ToArray());

            UpdateCityDressPrefab(trimmedFountain);
            WireArenaBasePrefab(
                parkMeshes,
                wallMat, copingMat, ironMat, graniteMat, woodMat, darkTimberMat,
                roofMat, concreteMat, turfMat, bushMat, fernMat, blossomMat, wildflowerMat, glowMat);

            // 4. Trim jp_river_banks & rebuild Pipe Bridge, North River Road Bridge, and North River Mouth Water
            var bridgeLights = RebuildBridgesAndTrimBanks(wallMat, copingMat, concreteMat, ironMat, glowMat);
            var allLights = new List<Vector3>(lightPositions.Length + bridgeLights.Length);
            allLights.AddRange(lightPositions);
            allLights.AddRange(bridgeLights);

            // 5. Curate trees & wire all 18 NorthParkLights (14 park + 4 north road bridge)
            UpdateNorthParkTrees();
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath, "NorthParkLights", "NorthParkLamp",
                allLights, 2.57f, new Color(1.0f, 0.78f, 0.44f, 1f), 10.5f, 12.5f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiNorthParkBuilder: rebuilt North Central Park, Waterfront Pavilion, Pipe Bridge, and North River Road Bridge.");
        }

        public static void ApplyReliefHeightShaping(float wx, float wz, ref float targetY)
        {
            // 1. North Park plateau (2.56m) + step down to 1.28m north of Z=72.8 & east of X=-0.6 (extended SE wall down to Z=41.0)
            bool inMainPark = wx >= -28.80f && wx <= 0.45f && wz >= 42.20f && wz <= 73.85f;
            bool inSeWallStep = wx >= -3.50f && wx <= 0.45f && wz >= 41.00f && wz < 42.20f;
            if (inMainPark || inSeWallStep)
            {
                if (wx <= -0.85f && wz <= 72.45f)
                    targetY = ParkY;
                else if (wx >= -0.60f || wz >= 72.70f)
                    targetY = BankY;
                else
                {
                    float wxBlend = wx <= -0.85f ? 0f : Mathf.SmoothStep(0f, 1f, (wx + 0.85f) / 0.25f);
                    float wzBlend = wz <= 72.45f ? 0f : Mathf.SmoothStep(0f, 1f, (wz - 72.45f) / 0.25f);
                    targetY = Mathf.Lerp(ParkY, BankY, Mathf.Max(wxBlend, wzBlend));
                }
                return;
            }

            // 2. West Canal Bank / Waterfront Overlook (1.28m)
            if (wx > 0.45f && wx <= 8.60f && wz >= 42.50f && wz <= 73.80f)
            {
                targetY = BankY;
                return;
            }

            // 3. Depress North River Mouth grassy dam (-1.10m) & bridge approach berms (0.18m under coastal road)
            if (wx >= 8.85f && wx <= 16.75f && wz >= 73.40f && wz <= 78.60f)
            {
                float wxW = 1f;
                if (wx < 9.00f) wxW = Mathf.SmoothStep(0f, 1f, (wx - 8.85f) / 0.15f);
                else if (wx > 16.60f) wxW = Mathf.SmoothStep(0f, 1f, (16.75f - wx) / 0.15f);
                float wzW = wz >= 73.60f ? 1f : Mathf.SmoothStep(0f, 1f, (wz - 73.40f) / 0.20f);
                float w = wxW * wzW;
                if (w > 0.001f)
                    targetY = Mathf.Lerp(targetY, -1.10f, w);
                return;
            }
            if (wx >= 4.50f && wx <= 21.50f && wz >= 74.20f && wz <= 79.40f)
            {
                float wzW = wz >= 74.80f ? 1f : Mathf.SmoothStep(0f, 1f, (wz - 74.20f) / 0.60f);
                targetY = Mathf.Min(targetY, Mathf.Lerp(targetY, 0.18f, wzW));
            }
        }

        public static void PostCarveClamp(float wx, float wz, ref float targetY)
        {
            bool inStair20 = wx >= -3.20f && wx <= 0.80f && wz >= 47.00f && wz <= 51.60f;
            bool inStair21 = wx >= -3.20f && wx <= 0.80f && wz >= 67.80f && wz <= 71.80f;

            if (!inStair20 && !inStair21)
            {
                if ((wx >= -28.40f && wx <= -0.90f && wz >= 43.00f && wz <= 72.40f)
                    || (wx >= -3.50f && wx <= -0.90f && wz >= 41.00f && wz < 43.00f))
                {
                    targetY = ParkY;
                    return;
                }
                if ((wx >= -0.56f && wx <= 8.60f && wz >= 42.50f && wz <= 73.80f)
                    || (wx >= -0.56f && wx <= 0.45f && wz >= 41.00f && wz < 42.50f))
                {
                    targetY = BankY;
                    return;
                }
            }

            if (wx >= 9.00f && wx <= 16.60f && wz >= 73.60f && wz <= 78.50f && targetY > -0.95f)
                targetY = -1.10f;
            else if (wx >= 4.50f && wx <= 21.50f && wz >= 74.80f && wz <= 79.40f && targetY > 0.20f)
                targetY = 0.18f;
        }

        static Mesh BuildTrimmedFountainMesh()
        {
            var cityLib = FuyukiDistrictUtils.LoadAssetMeshLookup(CityDressMeshesPath);
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var ftnTf = FuyukiDistrictUtils.FindChildByName(root.transform, "o_jp_fountain_0");
                if (ftnTf == null || !ftnTf.TryGetComponent<MeshFilter>(out var mf))
                    return null;

                Mesh orig = FuyukiDistrictUtils.FindOriginalMesh(
                    cityLib, mf.sharedMesh, CityDressMeshesPath, "CityDress_m514", "_np_trimmed");
                if (orig == null || !orig.isReadable)
                    orig = mf.sharedMesh;
                if (orig == null || !orig.isReadable)
                    return null;

                var dst = UnityEngine.Object.Instantiate(orig);
                dst.name = "o_jp_fountain_0_np_trimmed";
                var verts = dst.vertices;
                for (int s = 0; s < dst.subMeshCount; s++)
                {
                    var tris = dst.GetTriangles(s);
                    var kept = new List<int>(tris.Length);
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        Vector3 c = ftnTf.TransformPoint((verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) * (1f / 3f));
                        float dx = c.x - FountainCenter.x, dz = c.z - FountainCenter.y;
                        float r = Mathf.Sqrt(dx * dx + dz * dz);
                        if (r >= 2.85f)
                        {
                            float ang = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                            if (ang < 0f) ang += 360f;
                            bool isTinyBench = (ang >= 0f && ang <= 32f)
                                || (ang >= 88f && ang <= 122f)
                                || (ang >= 178f && ang <= 212f)
                                || (ang >= 268f && ang <= 302f);
                            if (isTinyBench) continue;
                        }
                        kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                    }
                    dst.SetTriangles(kept, s);
                }
                dst.RecalculateBounds();
                return dst;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void UpdateCityDressPrefab(Mesh trimmedFountain)
        {
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                bool changed = false;
                foreach (var nm in new[] { "o_jp_house_33", "jp_yard_33" })
                {
                    var tf = FuyukiDistrictUtils.FindChildByName(root.transform, nm);
                    if (tf != null && tf.gameObject.activeSelf)
                    {
                        tf.gameObject.SetActive(false);
                        changed = true;
                    }
                }
                if (trimmedFountain != null)
                {
                    var ftnTf = FuyukiDistrictUtils.FindChildByName(root.transform, "o_jp_fountain_0");
                    if (ftnTf != null && ftnTf.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != trimmedFountain)
                    {
                        mf.sharedMesh = trimmedFountain;
                        changed = true;
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void BuildRetainingWallsAndBalustrades(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen)
        {
            const float WallBot = 0.80f, WallTop = ParkY, Thick = 0.48f, CopeW = 0.56f, CopeH = 0.065f;

            // North Bayfront Retaining Wall (Z = 72.60, X in [-28.50, -0.80]) + balustrade with ~4.5m piers
            var northPts = new[] { new Vector2(-28.50f, 72.60f), new Vector2(-0.80f, 72.60f) };
            wallGen.AddMiteredWallRun(northPts, WallBot, WallTop, Thick);
            copingGen.AddMiteredCopingRun(northPts, WallTop, CopeH, CopeW);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-28.50f, ParkY + CopeH, 72.60f), new Vector3(-0.80f, ParkY + CopeH, 72.60f), 6);

            // East Park Retaining Wall (X = -0.80, Z in [41.00, 72.60]) with clean stair openings
            var eastRuns = new[]
            {
                new[] { new Vector2(-0.80f, 41.00f), new Vector2(-0.80f, 47.34f) },
                new[] { new Vector2(-0.80f, 51.26f), new Vector2(-0.80f, 68.04f) },
                new[] { new Vector2(-0.80f, 71.56f), new Vector2(-0.80f, 72.60f) },
            };
            foreach (var run in eastRuns)
            {
                wallGen.AddMiteredWallRun(run, WallBot, WallTop, Thick);
                copingGen.AddMiteredCopingRun(run, WallTop, CopeH, CopeW);
            }

            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-0.80f, ParkY + CopeH, 41.00f), new Vector3(-0.80f, ParkY + CopeH, 47.34f), 2);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-0.80f, ParkY + CopeH, 51.26f), new Vector3(-0.80f, ParkY + CopeH, 68.04f), 4);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-0.80f, ParkY + CopeH, 71.56f), new Vector3(-0.80f, ParkY + CopeH, 72.60f), 1);
        }

        static void BuildStairCheeksAndHandrails(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, MeshGen graniteObsGen)
        {
            var stairs = new (float zc, float halfW)[]
            {
                (49.30f, 1.65f), // Stair_20_ParkBridgeWest (opening Z in [47.54, 51.06])
                (69.80f, 1.45f), // Stair_21_ParkNorthWaterfront (opening Z in [68.24, 71.36])
            };

            foreach (var (zc, halfW) in stairs)
            {
                float czOff = halfW + 0.30f; // Cheek centerline cleanly outside 0.14m stair kerbs
                foreach (float sz in new[] { zc - czOff, zc + czOff })
                {
                    wallGen.AddSlopedWingBlock(new Vector2(0.40f, sz), new Vector2(-2.60f, sz), 0.80f, BankY + 0.06f, ParkY + 0.02f, 0.32f, copingGen);
                    wallGen.AddPier(new Vector2(-2.60f, sz), 0.80f, ParkY + 0.92f, 0.40f, copingGen, capH: 0.07f);
                    wallGen.AddPier(new Vector2(0.40f, sz), 0.80f, BankY + 0.92f, 0.36f, copingGen, capH: 0.07f);
                    AddHandrailSlope(ironGen, new Vector3(0.40f, BankY + 0.06f, sz), new Vector3(-2.60f, ParkY + 0.06f, sz), 0.82f);
                }

                // Center steel handrail + 4 granite bollards at top & bottom stair entrances
                AddHandrailSlope(ironGen, new Vector3(0.40f, BankY, zc), new Vector3(-2.60f, ParkY, zc), 0.80f);
                float bolOff = halfW + 0.32f;
                foreach (float bz in new[] { zc - bolOff, zc + bolOff })
                {
                    AddGraniteBollard(graniteObsGen, copingGen, new Vector3(-2.95f, ParkY, bz));
                    AddGraniteBollard(graniteObsGen, copingGen, new Vector3(0.75f, BankY, bz));
                }
            }
        }

        static void BuildFountainFlowerbeds(
            MeshGen graniteObsGen, MeshGen copingGen, MeshGen turfGen,
            MeshGen bushGen, MeshGen fernGen, MeshGen blossomGen, MeshGen wildflowerGen)
        {
            var flora = LoadBotanicalTemplates();
            const float rIn = 4.25f, rOut = 5.75f, wallH = 0.28f, copeH = 0.055f;
            const int arcSegs = 4;

            for (int q = 0; q < 4; q++)
            {
                float aStart = (q * 90f + 24f) * Mathf.Deg2Rad;
                float aEnd = (q * 90f + 66f) * Mathf.Deg2Rad;
                var innerPts = new Vector2[arcSegs + 1];
                var outerPts = new Vector2[arcSegs + 1];

                for (int i = 0; i <= arcSegs; i++)
                {
                    float a = Mathf.Lerp(aStart, aEnd, i / (float)arcSegs);
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    innerPts[i] = FountainCenter + dir * rIn;
                    outerPts[i] = FountainCenter + dir * rOut;
                }

                graniteObsGen.AddMiteredWallRun(innerPts, ParkY - 0.04f, ParkY + wallH, 0.20f);
                graniteObsGen.AddMiteredWallRun(outerPts, ParkY - 0.04f, ParkY + wallH, 0.20f);
                copingGen.AddMiteredCopingRun(innerPts, ParkY + wallH, copeH, 0.25f);
                copingGen.AddMiteredCopingRun(outerPts, ParkY + wallH, copeH, 0.25f);

                // Radial end caps sealing each curved flowerbed
                foreach (var endPair in new[] { (innerPts[0], outerPts[0]), (innerPts[arcSegs], outerPts[arcSegs]) })
                {
                    graniteObsGen.AddWallSegment(endPair.Item1, endPair.Item2, ParkY - 0.04f, ParkY + wallH, 0.20f);
                    copingGen.AddCopingSegment(endPair.Item1, endPair.Item2, ParkY + wallH, copeH, 0.25f);
                }

                // Turf bed quads & botanical plantings
                float turfY = ParkY + 0.22f;
                for (int i = 0; i < arcSegs; i++)
                {
                    float a0 = Mathf.Lerp(aStart, aEnd, i / (float)arcSegs);
                    float a1 = Mathf.Lerp(aStart, aEnd, (i + 1) / (float)arcSegs);
                    Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                    Vector2 p00 = FountainCenter + d0 * (rIn + 0.06f), p01 = FountainCenter + d0 * (rOut - 0.06f);
                    Vector2 p10 = FountainCenter + d1 * (rIn + 0.06f), p11 = FountainCenter + d1 * (rOut - 0.06f);
                    turfGen.AddQuad(new Vector3(p00.x, turfY, p00.y), new Vector3(p01.x, turfY, p01.y),
                        new Vector3(p11.x, turfY, p11.y), new Vector3(p10.x, turfY, p10.y), Vector3.up);

                    float am = (a0 + a1) * 0.5f;
                    Vector2 dm = new Vector2(Mathf.Cos(am), Mathf.Sin(am));
                    Vector3 spot = new Vector3(FountainCenter.x + dm.x * ((rIn + rOut) * 0.5f), turfY - 0.01f, FountainCenter.y + dm.y * ((rIn + rOut) * 0.5f));
                    float yaw = am * Mathf.Rad2Deg + q * 37f;
                    flora.BushPeony.Stamp(bushGen, spot, yaw, new Vector3(0.55f, 0.88f, 0.55f));
                    flora.FernRosette.Stamp(fernGen, spot + Vector3.up * 0.02f, yaw + 45f, new Vector3(0.42f, 0.65f, 0.42f));
                    var bl = ((i + q) % 2 == 0) ? flora.PinkBlossomA : flora.PinkBlossomB;
                    bl.Stamp(blossomGen, spot + Vector3.up * 0.14f, yaw + 20f, new Vector3(0.54f, 1.30f, 0.54f), 7f);
                    flora.Wildflowers.Stamp(wildflowerGen, spot + Vector3.up * 0.08f, yaw - 50f, new Vector3(0.85f, 1.25f, 0.85f));
                }
            }
        }

        static void BuildWisteriaPergola(
            MeshGen graniteObsGen, MeshGen copingGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen woodGen, MeshGen blossomGen)
        {
            // NW Timber Wisteria Pergola at X in [-23.5, -18.5], Z in [59.0, 63.0], Y = 2.56m
            const float xMin = -23.50f, xMax = -18.50f, zMin = 59.00f, zMax = 63.00f;
            float cx = (xMin + xMax) * 0.5f, cz = (zMin + zMax) * 0.5f;

            copingGen.AddBox(new Vector3(cx, ParkY + 0.02f, cz), new Vector3(5.30f, 0.04f, 4.30f));

            float[] colXs = { -23.25f, -21.00f, -18.75f };
            float[] colZs = { 59.25f, 62.75f };
            foreach (float px in colXs)
            foreach (float pz in colZs)
            {
                graniteObsGen.AddBox(new Vector3(px, ParkY + 0.13f, pz), new Vector3(0.38f, 0.26f, 0.38f));
                timberObsGen.AddBox(new Vector3(px, ParkY + 1.56f, pz), new Vector3(0.20f, 2.60f, 0.20f));
            }

            // Longitudinal header beams + 7 cross rafters + 7 overhead purlin slats + wisteria clusters
            foreach (float pz in colZs)
                timberHighGen.AddBox(new Vector3(cx, ParkY + 2.92f, pz), new Vector3(5.60f, 0.18f, 0.22f));
            for (int i = 0; i < 7; i++)
            {
                float rx = Mathf.Lerp(xMin - 0.25f, xMax + 0.25f, i / 6f);
                timberHighGen.AddBox(new Vector3(rx, ParkY + 3.06f, cz), new Vector3(0.12f, 0.14f, 4.40f));
            }
            for (int k = 0; k < 7; k++)
            {
                float sz = Mathf.Lerp(zMin - 0.10f, zMax + 0.10f, k / 6f);
                woodGen.AddBox(new Vector3(cx, ParkY + 3.16f, sz), new Vector3(5.40f, 0.06f, 0.09f));
                for (int b = 0; b < 4; b++)
                {
                    float bx = Mathf.Lerp(xMin + 0.45f, xMax - 0.45f, b / 3f) + ((k % 2) * 0.22f - 0.11f);
                    blossomGen.AddBox(new Vector3(bx, ParkY + 2.86f, sz), new Vector3(0.22f, 0.46f, 0.22f), yawDeg: (k * 29 + b * 43) % 90);
                }
            }
        }

        static void BuildWaterfrontTeaPavilion(
            MeshGen floorGen, MeshGen graniteObsGen, MeshGen copingGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen woodGen, MeshGen ironGen)
        {
            // Replaces o_jp_house_33 at X in [1.4, 6.6], Z in [68.0, 72.8], Y = 1.28m
            const float xMin = 1.50f, xMax = 6.50f, zMin = 68.20f, zMax = 72.60f;
            float cx = (xMin + xMax) * 0.5f, cz = (zMin + zMax) * 0.5f;
            const float deckY = BankY + 0.28f; // 1.56m

            // Raised stone deck + west (Stair_21) & east (Pipe Bridge) entry steps
            floorGen.AddBox(new Vector3(cx, (BankY + deckY) * 0.5f, cz), new Vector3(xMax - xMin, 0.28f, zMax - zMin));
            floorGen.AddBox(new Vector3(xMin - 0.16f, BankY + 0.07f, cz), new Vector3(0.34f, 0.14f, 2.20f));
            floorGen.AddBox(new Vector3(xMax + 0.16f, BankY + 0.07f, cz), new Vector3(0.34f, 0.14f, 2.20f));
            copingGen.AddBox(new Vector3(cx, deckY + 0.01f, zMin + 0.10f), new Vector3(xMax - xMin + 0.08f, 0.04f, 0.20f));
            copingGen.AddBox(new Vector3(cx, deckY + 0.01f, zMax - 0.10f), new Vector3(xMax - xMin + 0.08f, 0.04f, 0.20f));

            // 4 corner dark timber pillars + perimeter tie beams + kawara pitched roof
            foreach (float px in new[] { xMin + 0.35f, xMax - 0.35f })
            foreach (float pz in new[] { zMin + 0.35f, zMax - 0.35f })
            {
                graniteObsGen.AddBox(new Vector3(px, deckY + 0.12f, pz), new Vector3(0.36f, 0.24f, 0.36f));
                timberObsGen.AddBox(new Vector3(px, deckY + 1.44f, pz), new Vector3(0.22f, 2.40f, 0.22f));
            }
            foreach (float pz in new[] { zMin + 0.35f, zMax - 0.35f })
                timberHighGen.AddBox(new Vector3(cx, deckY + 2.66f, pz), new Vector3(4.70f, 0.20f, 0.22f));
            foreach (float px in new[] { xMin + 0.35f, xMax - 0.35f })
                timberHighGen.AddBox(new Vector3(px, deckY + 2.66f, cz), new Vector3(0.22f, 0.20f, 4.10f));

            roofGen.AddPitchedRoof(new Vector3(cx, deckY, cz), 5.30f, 5.90f, 2.74f, 3.84f, 90f);
            graniteObsGen.AddBox(new Vector3(cx, deckY + 3.86f, cz), new Vector3(5.96f, 0.14f, 0.20f));
            woodGen.AddBox(new Vector3(cx, deckY + 2.52f, cz), new Vector3(0.14f, 0.12f, 3.70f));

            // Bayfront iron railing along Z = 73.50 connecting Stair_21 north edge to Pipe Bridge / West Canal railing
            var railPts = new[] { new Vector2(-0.80f, 72.60f), new Vector2(-0.80f, 73.50f), new Vector2(8.70f, 73.50f) };
            for (int i = 0; i < railPts.Length - 1; i++)
                AddBalustradeRun(graniteObsGen, copingGen, ironGen,
                    new Vector3(railPts[i].x, BankY, railPts[i].y),
                    new Vector3(railPts[i + 1].x, BankY, railPts[i + 1].y), i == 0 ? 1 : 4);
        }

        static Vector3[] BuildBenchesAndLanterns(MeshGen graniteObsGen, MeshGen woodGen, MeshGen frameGen, MeshGen glowGen)
        {
            // 12 cedar benches: bayfront promenade (2, facing bay), pergola (2), tea pavilion (2), fountain alcoves (4), waterfront overlook (2)
            var benchList = new List<(Vector3 pos, float yaw)>
            {
                (new Vector3(-21.55f, ParkY, 69.05f), 0f),
                (new Vector3(-7.70f, ParkY, 69.05f), 0f),
                (new Vector3(-21.00f, ParkY, 59.95f), 0f),
                (new Vector3(-21.00f, ParkY, 62.05f), 180f),
                (new Vector3(4.00f, BankY + 0.28f, 69.20f), 0f),
                (new Vector3(4.00f, BankY + 0.28f, 71.60f), 180f),
                (new Vector3(5.95f, BankY, 54.50f), 90f),
                (new Vector3(5.95f, BankY, 61.50f), 90f),
            };
            foreach (float deg in new[] { 45f, 135f, 225f, 315f })
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(FountainCenter.x + Mathf.Cos(rad) * 3.55f, ParkY, FountainCenter.y + Mathf.Sin(rad) * 3.55f);
                float yaw = Mathf.Atan2(-Mathf.Cos(rad), -Mathf.Sin(rad)) * Mathf.Rad2Deg;
                benchList.Add((pos, yaw));
            }
            foreach (var (pos, yaw) in benchList)
                FuyukiDistrictUtils.BuildBench(graniteObsGen, woodGen, pos, yaw);

            // 14 park stone/iron lanterns (all wired to StreetLamps.prefab so every lantern emits light at night)
            var lanterns = new[]
            {
                new Vector3(-25.80f, ParkY, 71.65f),
                new Vector3(-14.65f, ParkY, 71.65f),
                new Vector3(-3.20f,  ParkY, 71.65f),
                new Vector3(-24.40f, ParkY, 58.60f),
                new Vector3(-17.60f, ParkY, 63.40f),
                new Vector3(-17.76f, ParkY, 54.86f),
                new Vector3(-9.14f,  ParkY, 54.86f),
                new Vector3(-17.76f, ParkY, 46.24f),
                new Vector3(-9.14f,  ParkY, 46.24f),
                new Vector3(-3.20f,  ParkY, 52.00f),
                new Vector3(-3.20f,  ParkY, 67.30f),
                new Vector3(1.10f,   BankY, 67.70f),
                new Vector3(7.10f,   BankY, 72.70f),
                new Vector3(7.10f,   BankY, 51.80f),
            };

            foreach (var pos in lanterns)
                FuyukiDistrictUtils.BuildLanternPost(frameGen, glowGen, pos, compact: false);
            return lanterns;
        }

        static void AddBalustradeRun(MeshGen plinthGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.25f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            plinthGen.AddBox((from + to) * 0.5f + Vector3.up * 0.18f, new Vector3(0.30f, 0.36f, totalLen), yaw);
            copingGen.AddBox((from + to) * 0.5f + Vector3.up * 0.39f, new Vector3(0.36f, 0.06f, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                plinthGen.AddBox(p + Vector3.up * 0.48f, new Vector3(0.40f, 0.96f, 0.40f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.00f, new Vector3(0.48f, 0.08f, 0.48f), yaw);
            }
            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.20f), p1 = from + dir * ((s + 1) * segLen - 0.20f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.16f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.56f, new Vector3(0.045f, 0.045f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.90f, new Vector3(0.055f, 0.050f, span), yaw);
                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.24f));
                for (int k = 1; k < pickets; k++)
                    ironGen.AddBox(Vector3.Lerp(p0, p1, k / (float)pickets) + Vector3.up * 0.68f, new Vector3(0.028f, 0.48f, 0.028f), yaw);
            }
        }

        static void AddHandrailSlope(MeshGen ironGen, Vector3 bot, Vector3 top, float railH)
        {
            for (int i = 0; i <= 3; i++)
                ironGen.AddBox(Vector3.Lerp(bot, top, i / 3f) + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            Vector3 a = bot + Vector3.up * railH, b = top + Vector3.up * railH, d = b - a;
            float len = d.magnitude;
            ironGen.AddBox((a + b) * 0.5f, new Vector3(0.055f, 0.055f, len + 0.08f),
                yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, tiltDegX: -Mathf.Asin(d.y / len) * Mathf.Rad2Deg);
        }

        static void AddGraniteBollard(MeshGen graniteObsGen, MeshGen copingGen, Vector3 pos)
        {
            graniteObsGen.AddBox(pos + Vector3.up * 0.08f, new Vector3(0.36f, 0.16f, 0.36f));
            graniteObsGen.AddVerticalCylinder(pos + Vector3.up * 0.16f, 0.13f, 0.66f, 10);
            copingGen.AddVerticalCylinder(pos + Vector3.up * 0.82f, 0.15f, 0.06f, 10);
        }

        struct BotanicalTemplates
        {
            public MeshStamp BushPeony, FernRosette, PinkBlossomA, PinkBlossomB, Wildflowers;
        }

        static BotanicalTemplates LoadBotanicalTemplates()
        {
            var arenaLib = FuyukiDistrictUtils.LoadAssetMeshLookup(ArenaMeshesPath);
            MeshStamp Extract(string mn, Vector2 pivot, Func<Vector3, Vector3, Vector3, bool> pred) =>
                arenaLib.TryGetValue(mn, out var m) && m != null
                    ? MeshStamp.ExtractNormalizedTriRegion(m, 0, pivot, pred)
                    : default;

            return new BotanicalTemplates
            {
                BushPeony = Extract("ArenaBase_m139", new Vector2(7.97f, 47.67f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 7.10f && mid.x <= 8.80f && mid.z >= 46.85f && mid.z <= 48.45f;
                }),
                FernRosette = Extract("ArenaBase_m260", new Vector2(17.94f, 53.44f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 17.00f && mid.x <= 18.90f && mid.z >= 52.40f && mid.z <= 54.50f;
                }),
                PinkBlossomA = Extract("ArenaBase_m254", new Vector2(15.56f, 67.05f), (a, b, c) =>
                {
                    float mz = (a.z + b.z + c.z) * (1f / 3f);
                    return mz >= 66.35f && mz <= 67.70f;
                }),
                PinkBlossomB = Extract("ArenaBase_m254", new Vector2(15.47f, 68.25f), (a, b, c) =>
                {
                    float mz = (a.z + b.z + c.z) * (1f / 3f);
                    return mz >= 67.80f && mz <= 68.70f;
                }),
                Wildflowers = Extract("ArenaBase_m212", new Vector2(1.24f, 59.25f), (a, b, c) =>
                {
                    Vector3 mid = (a + b + c) * (1f / 3f);
                    return mid.x >= 0.85f && mid.x <= 1.65f && mid.z >= 58.85f && mid.z <= 59.65f;
                }),
            };
        }

        static void WireArenaBasePrefab(
            Mesh[] meshes,
            Material wallMat, Material copingMat, Material ironMat, Material graniteMat,
            Material woodMat, Material darkTimberMat, Material roofMat, Material concreteMat,
            Material turfMat, Material bushMat, Material fernMat, Material blossomMat,
            Material wildflowerMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                var strayBench = FuyukiDistrictUtils.FindChildByName(root.transform, "m_shop_set_seat001_106_-1_1");
                if (strayBench != null) strayBench.gameObject.SetActive(false);

                var old = root.transform.Find("NorthParkRedesign");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var g = new GameObject("NorthParkRedesign");
                g.transform.SetParent(root.transform, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkRetainingWalls", meshes[0], wallMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkStoneCoping", meshes[1], copingMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkWroughtIron", meshes[2], ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkGraniteObs", meshes[3], graniteMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkCedarWood", meshes[4], woodMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkTimberObs", meshes[5], darkTimberMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkTimberHigh", meshes[6], darkTimberMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkKawaraRoofs", meshes[7], roofMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkPavilionFloor", meshes[8], concreteMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkFlowerbedTurf", meshes[9], turfMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkFlowerbedBushes", meshes[10], bushMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkFlowerbedFerns", meshes[11], fernMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkBlossoms", meshes[12], blossomMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkWildflowers", meshes[13], wildflowerMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkLanternFrames", meshes[14], ironMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(g.transform, "NorthParkLanternGlow", meshes[15], glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
