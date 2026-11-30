using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Rebuilds the Emiya Residence compound on the 5.12 m NW plateau (X in [-80.40, -67.60], Z in [60.20, 71.20]):
    /// 1. Disables legacy o_jp_emiya in CityDress.prefab and builds a fresh EmiyaResidence hierarchy.
    /// 2. Builds perimeter Tsukiji-hei walls, East Nagayamon gatehouse, South Garden gate aligned with
    ///    Stair_16_NWEmiyaGrove, L-shaped Omo-ya with wrap-around engawa and glowing shoji screens,
    ///    North Kura storehouse, courtyard stone stepping paths, Tsukubai water basin, and stone lanterns.
    /// 3. Updates EmiyaResidenceLights in StreetLamps.prefab and curates EmiyaResidenceTrees in Trees.prefab.
    /// </summary>
    public static class FuyukiEmiyaBuilder
    {
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string EmiyaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiEmiyaMeshes.asset";

        const string StonePlinthMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string StoneCopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string PlasterMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_080.mat";
        const string RoofTileMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_686.mat";
        const string DarkGraniteMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat";
        const string GravelMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_gothic_stone.mat";
        const string EngawaWoodMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_park_wood.mat";
        const string DarkTimberMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_dark_timber.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string WaterMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_water_625.mat";
        const string BambooMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_grave_turf.mat";

        static readonly string[] SakuraTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_02.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_00.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_370_03.prefab",
        };
        static readonly string[] MapleTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_01.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_04.prefab",
        };
        static readonly string[] PineTreePrefabs =
        {
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_372_07.prefab",
            "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_372_06.prefab",
        };

        const float BaseY = 5.12f;
        const float SunkY = 4.60f;
        const float MinX = -80.40f, MaxX = -67.60f;
        const float MinZ = 60.20f, MaxZ = 71.20f;
        const float EastGateZ = 65.18f, SouthGateX = -73.20f;

        struct EmiyaMeshes
        {
            public Mesh WalkStone, WallStone, Plaster, RoofTiles, RidgeGranite;
            public Mesh TimberObs, TimberHigh, EngawaWood, ShojiGlow;
            public Mesh GardenStone, Gravel, Water, Bamboo;
        }

        [MenuItem("Fbt/Map/Rebuild Emiya Residence", priority = 54)]
        public static void RebuildAll()
        {
            var wallStoneMat = AssetDatabase.LoadAssetAtPath<Material>(StonePlinthMatPath);
            var copingStoneMat = AssetDatabase.LoadAssetAtPath<Material>(StoneCopingMatPath);
            var plasterMat = AssetDatabase.LoadAssetAtPath<Material>(PlasterMatPath);
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>(RoofTileMatPath);
            var darkGraniteMat = AssetDatabase.LoadAssetAtPath<Material>(DarkGraniteMatPath);
            var gravelMat = FuyukiDistrictUtils.EnsureMaterial(GravelMatPath, new Color(0.50f, 0.50f, 0.48f), 0.05f, 0.18f);
            var engawaWoodMat = FuyukiDistrictUtils.EnsureMaterial(EngawaWoodMatPath, new Color(0.46f, 0.30f, 0.18f), 0f, 0.25f);
            var darkTimberMat = FuyukiDistrictUtils.EnsureMaterial(DarkTimberMatPath, new Color(0.22f, 0.14f, 0.09f), 0f, 0.22f);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath)
                ?? FuyukiDistrictUtils.EnsureEmissiveMaterial(LanternGlowMatPath, new Color(1.0f, 0.96f, 0.86f), new Color(0.85f, 0.65f, 0.35f), 0.25f);
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            var bambooMat = FuyukiDistrictUtils.EnsureMaterial(BambooMatPath, new Color(0.21f, 0.33f, 0.19f), 0f, 0.08f);

            if (wallStoneMat == null || copingStoneMat == null || plasterMat == null || roofMat == null || darkGraniteMat == null || waterMat == null)
            {
                Debug.LogError("FuyukiEmiyaBuilder: missing required Fuyuki base materials.");
                return;
            }

            var meshes = BuildGeometry();
            FuyukiDistrictUtils.SaveMeshLibrary(
                EmiyaMeshesPath,
                meshes.WalkStone, meshes.WallStone, meshes.Plaster, meshes.RoofTiles, meshes.RidgeGranite,
                meshes.TimberObs, meshes.TimberHigh, meshes.EngawaWood, meshes.ShojiGlow,
                meshes.GardenStone, meshes.Gravel, meshes.Water, meshes.Bamboo);

            WireCityDressPrefab(
                in meshes, copingStoneMat, wallStoneMat, plasterMat, roofMat, darkGraniteMat,
                darkTimberMat, engawaWoodMat, glowMat, gravelMat, waterMat, bambooMat);

            UpdateEmiyaTrees();

            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath,
                "EmiyaResidenceLights",
                "EmiyaLantern",
                new[]
                {
                    new Vector3(-67.15f, BaseY, EastGateZ),
                    new Vector3(-71.80f, BaseY, 64.90f),
                    new Vector3(SouthGateX, BaseY, 60.10f),
                },
                heightOffset: 2.45f,
                color: new Color(1.0f, 0.80f, 0.48f, 1f),
                range: 10.5f,
                maxIntensity: 12.0f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("FuyukiEmiyaBuilder: rebuilt Emiya Residence, courtyard, trees, and night lights.");
        }

        static EmiyaMeshes BuildGeometry()
        {
            MeshGen walkGen = new MeshGen(), wallStoneGen = new MeshGen(), plasterGen = new MeshGen(),
                roofGen = new MeshGen(), ridgeGen = new MeshGen(), timberObsGen = new MeshGen(),
                timberHighGen = new MeshGen(), engawaGen = new MeshGen(), glowGen = new MeshGen(),
                gardenStoneGen = new MeshGen(), gravelGen = new MeshGen(), waterGen = new MeshGen(),
                bambooGen = new MeshGen();

            BuildCompoundWalls(wallStoneGen, plasterGen, timberObsGen, timberHighGen, roofGen, ridgeGen);
            BuildEastNagayamonGate(walkGen, wallStoneGen, plasterGen, timberObsGen, timberHighGen, roofGen, ridgeGen, glowGen);
            BuildSouthGardenGate(walkGen, wallStoneGen, timberObsGen, timberHighGen, roofGen, ridgeGen);
            BuildMainOmoya(wallStoneGen, plasterGen, engawaGen, timberObsGen, timberHighGen, roofGen, ridgeGen, glowGen);
            BuildKuraStorehouse(wallStoneGen, plasterGen, timberObsGen, timberHighGen, roofGen, ridgeGen);
            BuildCourtyardPathsAndGarden(walkGen, gardenStoneGen, gravelGen, waterGen, bambooGen, glowGen);

            return new EmiyaMeshes
            {
                WalkStone = walkGen.ToMesh("emiya_walk_stone"),
                WallStone = wallStoneGen.ToMesh("emiya_wall_stone"),
                Plaster = plasterGen.ToMesh("emiya_plaster_walls"),
                RoofTiles = roofGen.ToMesh("emiya_kawara_roofs"),
                RidgeGranite = ridgeGen.ToMesh("emiya_ridge_tiles"),
                TimberObs = timberObsGen.ToMesh("emiya_timber_obs"),
                TimberHigh = timberHighGen.ToMesh("emiya_timber_high"),
                EngawaWood = engawaGen.ToMesh("emiya_engawa_wood"),
                ShojiGlow = glowGen.ToMesh("emiya_shoji_and_lantern_glow"),
                GardenStone = gardenStoneGen.ToMesh("emiya_garden_stone"),
                Gravel = gravelGen.ToMesh("emiya_gravel"),
                Water = waterGen.ToMesh("emiya_tsukubai_water"),
                Bamboo = bambooGen.ToMesh("emiya_bamboo"),
            };
        }

        static void BuildCompoundWalls(
            MeshGen stoneGen, MeshGen plasterGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen ridgeGen)
        {
            var runs = new (Vector2 a, Vector2 b)[]
            {
                (new Vector2(MinX, MinZ), new Vector2(-74.42f, MinZ)),
                (new Vector2(-71.98f, MinZ), new Vector2(MaxX, MinZ)),
                (new Vector2(MinX, MinZ), new Vector2(MinX, MaxZ)),
                (new Vector2(MinX, MaxZ), new Vector2(MaxX, MaxZ)),
                (new Vector2(MaxX, MaxZ), new Vector2(MaxX, 68.96f)),
                (new Vector2(MaxX, 61.40f), new Vector2(MaxX, MinZ)),
            };

            const float plinthTop = BaseY + 0.54f; // 5.66
            const float wallTop = BaseY + 1.98f;   // 7.10
            const float roofEave = wallTop + 0.04f;
            const float roofRidge = wallTop + 0.44f;

            foreach (var (a, b) in runs)
            {
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.1f) continue;
                Vector2 mid = (a + b) * 0.5f;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

                stoneGen.AddBox(new Vector3(mid.x, (SunkY + plinthTop) * 0.5f, mid.y), new Vector3(0.46f, plinthTop - SunkY, len + 0.24f), yaw);
                timberObsGen.AddBox(new Vector3(mid.x, plinthTop + 0.035f, mid.y), new Vector3(0.42f, 0.07f, len + 0.18f), yaw);
                plasterGen.AddBox(new Vector3(mid.x, (plinthTop + 0.07f + wallTop) * 0.5f, mid.y), new Vector3(0.34f, wallTop - plinthTop - 0.07f, len), yaw);
                timberHighGen.AddBox(new Vector3(mid.x, wallTop + 0.03f, mid.y), new Vector3(0.40f, 0.08f, len + 0.16f), yaw);
                AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(mid.x, 0f, mid.y), 0.94f, len + 0.48f, roofEave, roofRidge, yaw, 0.14f, 0.08f);

                int posts = Mathf.Max(2, Mathf.RoundToInt(len / 2.2f) + 1);
                for (int i = 0; i < posts; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)(posts - 1));
                    timberObsGen.AddBox(new Vector3(p.x, (plinthTop + wallTop) * 0.5f, p.y), new Vector3(0.38f, wallTop - plinthTop, 0.13f), yaw);
                }
            }

            // Solid corner stone & timber piers for clean mitered joints
            foreach (var c in new[]
            {
                new Vector2(MinX, MinZ), new Vector2(MinX, MaxZ),
                new Vector2(MaxX, MaxZ), new Vector2(MaxX, MinZ),
            })
            {
                stoneGen.AddBox(new Vector3(c.x, (SunkY + plinthTop + 0.02f) * 0.5f, c.y), new Vector3(0.52f, plinthTop + 0.02f - SunkY, 0.52f));
                timberObsGen.AddBox(new Vector3(c.x, (plinthTop + wallTop + 0.06f) * 0.5f, c.y), new Vector3(0.44f, wallTop + 0.06f - plinthTop, 0.44f));
            }
        }

        static void BuildEastNagayamonGate(
            MeshGen walkGen, MeshGen stoneGen, MeshGen plasterGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen ridgeGen, MeshGen glowGen)
        {
            // East Nagayamon Gatehouse centered at X = -67.60, Z = 65.18; 2.60 m clear opening Z in [63.88, 66.48]
            const float gx = MaxX - 0.15f; // -67.75 center of 1.20 m deep wings (X in [-68.35, -67.15])
            const float wingPlinthTop = BaseY + 0.44f;
            const float wingTop = BaseY + 2.86f; // 7.98

            // Flush walkable stone threshold across opening
            walkGen.AddBox(new Vector3(MaxX, (BaseY - 0.04f + BaseY + 0.025f) * 0.5f, EastGateZ), new Vector3(1.70f, 0.065f, 2.64f));

            // Flanking Nagayamon wings (South [61.38, 63.78], North [66.58, 68.98])
            foreach (float dir in new[] { -1f, 1f })
            {
                float zMid = EastGateZ + dir * 2.58f;
                const float wingLen = 2.40f;
                stoneGen.AddBox(new Vector3(gx, (SunkY + wingPlinthTop) * 0.5f, zMid), new Vector3(1.24f, wingPlinthTop - SunkY, wingLen + 0.08f));
                timberObsGen.AddBox(new Vector3(gx, wingPlinthTop + 0.40f, zMid), new Vector3(1.16f, 0.80f, wingLen));
                plasterGen.AddBox(new Vector3(gx, (wingPlinthTop + 0.80f + wingTop) * 0.5f, zMid), new Vector3(1.12f, wingTop - wingPlinthTop - 0.80f, wingLen - 0.04f));

                // Corner & mid timber posts on wings
                foreach (float px in new[] { gx - 0.54f, gx + 0.54f })
                foreach (float pz in new[] { zMid - 1.08f, zMid + 1.08f })
                    timberObsGen.AddBox(new Vector3(px, (wingPlinthTop + wingTop) * 0.5f, pz), new Vector3(0.16f, wingTop - wingPlinthTop, 0.16f));

                // Avenue-facing lattice window (East face X = gx + 0.58) with subtle interior glow
                glowGen.AddBox(new Vector3(gx + 0.57f, BaseY + 1.72f, zMid), new Vector3(0.04f, 0.82f, 1.06f));
                timberObsGen.AddBox(new Vector3(gx + 0.60f, BaseY + 1.30f, zMid), new Vector3(0.08f, 0.06f, 1.16f));
                timberObsGen.AddBox(new Vector3(gx + 0.60f, BaseY + 2.14f, zMid), new Vector3(0.08f, 0.06f, 1.16f));
                for (int k = -3; k <= 3; k++)
                    timberObsGen.AddBox(new Vector3(gx + 0.60f, BaseY + 1.72f, zMid + k * 0.16f), new Vector3(0.05f, 0.82f, 0.04f));
            }

            // Main recessed gate posts (inner clear Z in [63.88, 66.48])
            foreach (float pz in new[] { EastGateZ - 1.41f, EastGateZ + 1.41f })
            {
                stoneGen.AddBox(new Vector3(MaxX, (SunkY + BaseY + 0.16f) * 0.5f, pz), new Vector3(0.42f, BaseY + 0.16f - SunkY, 0.34f));
                timberObsGen.AddBox(new Vector3(MaxX, BaseY + 1.50f, pz), new Vector3(0.26f, 2.68f, 0.22f));
            }

            // Overhead lintel, top beam & continuous pitched Nagayamon roof (Z in [61.00, 69.36])
            timberHighGen.AddBox(new Vector3(MaxX, BaseY + 2.38f, EastGateZ), new Vector3(0.32f, 0.22f, 3.10f));
            timberHighGen.AddBox(new Vector3(gx, wingTop + 0.04f, EastGateZ), new Vector3(1.26f, 0.18f, 8.00f));
            AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(gx, 0f, EastGateZ), 2.10f, 8.36f, wingTop + 0.10f, BaseY + 3.85f, 0f, 0.20f, 0.14f);
            foreach (float sz in new[] { -4.10f, 4.10f })
                ridgeGen.AddBox(new Vector3(gx, BaseY + 3.98f, EastGateZ + sz), new Vector3(0.24f, 0.18f, 0.18f));
        }

        static void BuildSouthGardenGate(
            MeshGen walkGen, MeshGen stoneGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen ridgeGen)
        {
            // South Garden Gate at X = -73.20, Z = 60.20; 2.20 m clear opening X in [-74.30, -72.10]
            walkGen.AddBox(new Vector3(SouthGateX, (BaseY - 0.04f + BaseY + 0.025f) * 0.5f, MinZ), new Vector3(2.24f, 0.065f, 1.24f));

            foreach (float px in new[] { SouthGateX - 1.22f, SouthGateX + 1.22f })
            {
                stoneGen.AddBox(new Vector3(px, (SunkY + BaseY + 0.16f) * 0.5f, MinZ), new Vector3(0.34f, BaseY + 0.16f - SunkY, 0.34f));
                timberObsGen.AddBox(new Vector3(px, BaseY + 1.36f, MinZ), new Vector3(0.24f, 2.40f, 0.24f));
                foreach (float dz in new[] { -0.34f, 0.34f })
                {
                    stoneGen.AddBox(new Vector3(px, (SunkY + BaseY + 0.12f) * 0.5f, MinZ + dz), new Vector3(0.24f, BaseY + 0.12f - SunkY, 0.24f));
                    timberObsGen.AddBox(new Vector3(px, BaseY + 1.22f, MinZ + dz), new Vector3(0.14f, 2.20f, 0.14f));
                }
                timberHighGen.AddBox(new Vector3(px, BaseY + 2.34f, MinZ), new Vector3(0.16f, 0.16f, 0.90f));
            }

            timberHighGen.AddBox(new Vector3(SouthGateX, BaseY + 2.32f, MinZ), new Vector3(2.96f, 0.18f, 0.22f));
            timberHighGen.AddBox(new Vector3(SouthGateX, BaseY + 2.54f, MinZ), new Vector3(3.14f, 0.18f, 0.26f));
            AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(SouthGateX, 0f, MinZ), 1.48f, 3.30f, BaseY + 2.60f, BaseY + 3.24f, 90f, 0.16f, 0.10f);
            foreach (float sx in new[] { -1.60f, 1.60f })
                ridgeGen.AddBox(new Vector3(SouthGateX + sx, BaseY + 3.34f, MinZ), new Vector3(0.16f, 0.14f, 0.18f));
        }

        static void BuildMainOmoya(
            MeshGen stoneGen, MeshGen plasterGen, MeshGen engawaGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen ridgeGen, MeshGen glowGen)
        {
            // L-shaped Omo-ya inside X in [-79.20, -72.40], Z in [63.80, 70.20]:
            // North E-W wing: X in [-79.20, -72.70], Z in [66.60, 70.20]
            // SW N-S wing:    X in [-79.20, -75.60], Z in [63.80, 66.60]
            const float floorTop = BaseY + 0.38f; // 5.50
            const float wallTop = BaseY + 2.72f;  // 7.84

            // Raised stone foundation plinth under L footprint
            stoneGen.AddBox(new Vector3(-75.95f, (SunkY + floorTop) * 0.5f, 68.40f), new Vector3(6.46f, floorTop - SunkY, 3.56f));
            stoneGen.AddBox(new Vector3(-77.40f, (SunkY + floorTop) * 0.5f, 65.20f), new Vector3(3.56f, floorTop - SunkY, 2.80f));

            // Structural plaster core & corner posts (outer perimeter + interior backing behind shoji)
            plasterGen.AddBox(new Vector3(-75.95f, (floorTop + wallTop) * 0.5f, 68.40f), new Vector3(6.40f, wallTop - floorTop, 3.50f));
            plasterGen.AddBox(new Vector3(-77.40f, (floorTop + wallTop) * 0.5f, 65.20f), new Vector3(3.50f, wallTop - floorTop, 2.78f));

            // Dark timber wainscoting band around West & North exterior walls + corner posts
            timberObsGen.AddBox(new Vector3(-79.16f, floorTop + 0.36f, 67.00f), new Vector3(0.14f, 0.72f, 6.44f));
            timberObsGen.AddBox(new Vector3(-75.95f, floorTop + 0.36f, 70.16f), new Vector3(6.54f, 0.72f, 0.14f));
            timberHighGen.AddBox(new Vector3(-75.95f, wallTop - 0.06f, 68.40f), new Vector3(6.56f, 0.14f, 3.66f));
            timberHighGen.AddBox(new Vector3(-77.40f, wallTop - 0.06f, 65.20f), new Vector3(3.66f, 0.14f, 2.86f));

            foreach (var p in new[]
            {
                new Vector2(-79.20f, 63.80f), new Vector2(-79.20f, 66.60f), new Vector2(-79.20f, 70.20f),
                new Vector2(-75.95f, 70.20f), new Vector2(-72.70f, 70.20f), new Vector2(-72.70f, 66.60f),
                new Vector2(-75.60f, 66.60f), new Vector2(-75.60f, 63.80f),
            })
                timberObsGen.AddBox(new Vector3(p.x, (floorTop + wallTop) * 0.5f, p.y), new Vector3(0.18f, wallTop - floorTop, 0.18f));

            // Courtyard-facing glowing Shoji bays (South of SW wing, East of SW wing, South of E wing, East of E wing)
            AddShojiBay(timberObsGen, glowGen, new Vector3(-77.40f, floorTop, 63.80f), 3.16f, 1.88f, yawDeg: 0f, panels: 4);
            AddShojiBay(timberObsGen, glowGen, new Vector3(-75.60f, floorTop, 65.20f), 2.36f, 1.88f, yawDeg: 90f, panels: 3);
            AddShojiBay(timberObsGen, glowGen, new Vector3(-74.15f, floorTop, 66.60f), 2.46f, 1.88f, yawDeg: 0f, panels: 3);
            AddShojiBay(timberObsGen, glowGen, new Vector3(-72.70f, floorTop, 68.40f), 3.06f, 1.88f, yawDeg: 90f, panels: 4);

            // Wrap-around wooden Engawa veranda (+0.38 m deck) + veranda edge posts + step stones
            engawaGen.AddBox(new Vector3(-77.05f, floorTop - 0.04f, 63.45f), new Vector3(4.30f, 0.08f, 0.72f)); // South of SW wing
            engawaGen.AddBox(new Vector3(-75.25f, floorTop - 0.04f, 64.95f), new Vector3(0.72f, 0.08f, 3.10f)); // East of SW wing
            engawaGen.AddBox(new Vector3(-73.80f, floorTop - 0.04f, 66.25f), new Vector3(3.40f, 0.08f, 0.72f)); // South of E wing
            engawaGen.AddBox(new Vector3(-72.35f, floorTop - 0.04f, 68.25f), new Vector3(0.72f, 0.08f, 3.80f)); // East of E wing
            stoneGen.AddBox(new Vector3(-77.10f, BaseY + 0.10f, 62.94f), new Vector3(1.10f, 0.22f, 0.38f));    // South step stone
            stoneGen.AddBox(new Vector3(-74.70f, BaseY + 0.10f, 64.95f), new Vector3(0.38f, 0.22f, 1.10f));    // L-corner step stone

            // Veranda support & eave posts
            foreach (var vp in new[]
            {
                new Vector2(-79.10f, 63.16f), new Vector2(-75.00f, 63.16f),
                new Vector2(-75.00f, 66.00f), new Vector2(-72.06f, 66.00f),
                new Vector2(-72.06f, 70.06f),
            })
            {
                stoneGen.AddBox(new Vector3(vp.x, BaseY + 0.16f, vp.y), new Vector3(0.22f, 0.34f, 0.22f));
                timberObsGen.AddBox(new Vector3(vp.x, (BaseY + 0.33f + wallTop - 0.36f) * 0.5f, vp.y), new Vector3(0.11f, wallTop - 0.36f - (BaseY + 0.33f), 0.11f));
            }

            // Lower hisashi pent-roof eave trim & layered overhanging Kawara roofs + white gables + ridge beams
            roofGen.AddBox(new Vector3(-77.05f, wallTop - 0.28f, 63.40f), new Vector3(4.50f, 0.10f, 0.96f), 0f, 14f, 0f);
            roofGen.AddBox(new Vector3(-73.70f, wallTop - 0.28f, 66.20f), new Vector3(3.60f, 0.10f, 0.96f), 0f, 14f, 0f);
            roofGen.AddBox(new Vector3(-72.30f, wallTop - 0.28f, 68.25f), new Vector3(0.96f, 0.10f, 4.00f), 0f, 0f, -14f);

            // North E-W main wing roof (ridge along X at Z = 68.40)
            AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(-75.95f, 0f, 68.40f), 4.70f, 7.60f, wallTop - 0.04f, wallTop + 1.70f, 90f, 0.20f, 0.14f);
            plasterGen.AddBox(new Vector3(-79.22f, wallTop + 0.40f, 68.40f), new Vector3(0.12f, 0.74f, 1.80f));
            plasterGen.AddBox(new Vector3(-72.68f, wallTop + 0.40f, 68.40f), new Vector3(0.12f, 0.74f, 1.80f));
            foreach (float sx in new[] { -3.72f, 3.72f })
                ridgeGen.AddBox(new Vector3(-75.95f + sx, wallTop + 1.84f, 68.40f), new Vector3(0.20f, 0.20f, 0.24f));

            // SW N-S wing roof (ridge along Z at X = -77.40, intersecting cleanly into main wing)
            AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(-77.40f, 0f, 65.80f), 4.60f, 5.40f, wallTop - 0.04f, wallTop + 1.54f, 0f, 0.18f, 0.13f);
            plasterGen.AddBox(new Vector3(-77.40f, wallTop + 0.38f, 63.76f), new Vector3(1.80f, 0.72f, 0.12f));
            ridgeGen.AddBox(new Vector3(-77.40f, wallTop + 1.66f, 63.16f), new Vector3(0.22f, 0.18f, 0.18f));
        }

        static void BuildKuraStorehouse(
            MeshGen stoneGen, MeshGen plasterGen, MeshGen timberObsGen,
            MeshGen timberHighGen, MeshGen roofGen, MeshGen ridgeGen)
        {
            // North Kura storehouse: X in [-71.90, -68.90], Z in [67.90, 70.50] (clear of East Gate & East engawa)
            const float cx = -70.40f, cz = 69.20f;
            const float w = 3.00f, d = 2.60f;
            const float plinthTop = BaseY + 0.34f; // 5.46
            const float wallTop = BaseY + 3.22f;   // 8.34

            stoneGen.AddBox(new Vector3(cx, (SunkY + plinthTop) * 0.5f, cz), new Vector3(w + 0.14f, plinthTop - SunkY, d + 0.14f));
            plasterGen.AddBox(new Vector3(cx, (plinthTop + wallTop) * 0.5f, cz), new Vector3(w, wallTop - plinthTop, d));
            stoneGen.AddBox(new Vector3(cx, BaseY + 0.16f, cz - d * 0.5f - 0.18f), new Vector3(1.48f, 0.34f, 0.40f)); // Front entry step

            // Thick plaster cornice & dark timber corner battens
            plasterGen.AddBox(new Vector3(cx, wallTop - 0.10f, cz), new Vector3(w + 0.14f, 0.20f, d + 0.14f));
            foreach (float sx in new[] { -w * 0.5f, w * 0.5f })
            foreach (float sz in new[] { -d * 0.5f, d * 0.5f })
                timberObsGen.AddBox(new Vector3(cx + sx, (plinthTop + wallTop) * 0.5f, cz + sz), new Vector3(0.14f, wallTop - plinthTop, 0.14f));

            // Recessed dark-timber double doors facing South (Z = cz - d * 0.5f)
            float doorZ = cz - d * 0.5f - 0.03f;
            timberObsGen.AddBox(new Vector3(cx, plinthTop + 1.04f, doorZ), new Vector3(1.24f, 2.08f, 0.10f));
            timberObsGen.AddBox(new Vector3(cx, plinthTop + 2.12f, doorZ - 0.02f), new Vector3(1.44f, 0.14f, 0.14f));
            timberObsGen.AddBox(new Vector3(cx - 0.66f, plinthTop + 1.04f, doorZ - 0.02f), new Vector3(0.12f, 2.10f, 0.14f));
            timberObsGen.AddBox(new Vector3(cx + 0.66f, plinthTop + 1.04f, doorZ - 0.02f), new Vector3(0.12f, 2.10f, 0.14f));
            ridgeGen.AddBox(new Vector3(cx, plinthTop + 1.04f, doorZ - 0.06f), new Vector3(0.04f, 1.98f, 0.03f)); // Center seam bar

            // Pitched Kawara roof with thick ridge beam & white gable accent
            timberHighGen.AddBox(new Vector3(cx, wallTop + 0.04f, cz), new Vector3(w + 0.20f, 0.10f, d + 0.20f));
            AddPitchedRoofWithRidge(roofGen, ridgeGen, new Vector3(cx, 0f, cz), d + 0.90f, w + 0.80f, wallTop + 0.06f, wallTop + 1.10f, 90f, 0.20f, 0.14f);
            foreach (float sx in new[] { -(w * 0.5f + 0.34f), w * 0.5f + 0.34f })
                ridgeGen.AddBox(new Vector3(cx + sx, wallTop + 1.24f, cz), new Vector3(0.18f, 0.18f, 0.22f));
        }

        static void BuildCourtyardPathsAndGarden(
            MeshGen walkGen, MeshGen stoneGen, MeshGen gravelGen, MeshGen waterGen, MeshGen bambooGen, MeshGen glowGen)
        {
            const float slabTop = BaseY + 0.028f;
            const float slabBot = BaseY - 0.03f;
            float slabMidY = (slabBot + slabTop) * 0.5f;
            float slabH = slabTop - slabBot;

            // Main E-W stone path from East Nagayamon Gate (-68.45, 65.18) to L-corner engawa (-74.60, 65.18)
            for (int i = 0; i < 8; i++)
            {
                float x = -68.75f - i * 0.80f;
                float zOff = (i % 2 == 0) ? 0.05f : -0.05f;
                walkGen.AddBox(new Vector3(x, slabMidY, EastGateZ + zOff), new Vector3(0.70f, slabH, 0.96f));
            }

            // North stone branch from main path (-70.40, 65.18) to Kura doors (-70.40, 67.60)
            for (int i = 0; i < 3; i++)
            {
                float z = 66.00f + i * 0.72f;
                walkGen.AddBox(new Vector3(-70.40f + (i % 2 == 0 ? 0.04f : -0.04f), slabMidY, z), new Vector3(0.86f, slabH, 0.62f));
            }

            // South stone branch from main path (-73.20, 65.18) to South Garden Gate (-73.20, 60.80)
            for (int i = 0; i < 6; i++)
            {
                float z = 64.42f - i * 0.72f;
                walkGen.AddBox(new Vector3(SouthGateX + (i % 2 == 0 ? -0.04f : 0.04f), slabMidY, z), new Vector3(0.92f, slabH, 0.62f));
            }

            // West stepping stones from South branch (Z = 62.60) to South engawa step stone (-77.10, 62.85)
            for (int i = 0; i < 4; i++)
            {
                float x = -74.05f - i * 0.82f;
                walkGen.AddBox(new Vector3(x, slabMidY, 62.62f + (i % 2 == 0 ? 0.06f : -0.04f)), new Vector3(0.68f, slabH, 0.64f));
            }

            // Tsukubai water basin + gravel bed + bamboo spout beside South engawa (-76.20, 61.90)
            Vector3 tb = new Vector3(-76.20f, BaseY, 61.85f);
            gravelGen.AddBox(tb + Vector3.up * 0.015f, new Vector3(1.88f, 0.03f, 1.36f));
            stoneGen.AddBox(tb + new Vector3(0f, 0.05f, -0.68f), new Vector3(1.96f, 0.10f, 0.10f));
            stoneGen.AddBox(tb + new Vector3(0f, 0.05f, 0.68f), new Vector3(1.96f, 0.10f, 0.10f));
            stoneGen.AddBox(tb + new Vector3(-0.93f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 1.26f));
            stoneGen.AddBox(tb + new Vector3(0.93f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 1.26f));

            stoneGen.AddTaperedCylinder(tb + new Vector3(0f, 0.02f, 0f), 0.34f, 0.28f, 0.22f, 10);
            stoneGen.AddTaperedCylinder(tb + new Vector3(0f, 0.24f, 0f), 0.38f, 0.42f, 0.24f, 10);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI * 0.25f;
                stoneGen.AddBox(tb + new Vector3(Mathf.Cos(ang) * 0.31f, 0.51f, Mathf.Sin(ang) * 0.31f), new Vector3(0.18f, 0.08f, 0.18f), -ang * Mathf.Rad2Deg);
            }
            waterGen.AddVerticalCylinder(tb + new Vector3(0f, 0.48f, 0f), 0.28f, 0.02f, 10);
            bambooGen.AddVerticalCylinder(tb + new Vector3(-0.46f, 0.02f, 0.32f), 0.035f, 0.68f, 8);
            bambooGen.AddBox(tb + new Vector3(-0.26f, 0.62f, 0.18f), new Vector3(0.045f, 0.045f, 0.52f), yawDeg: 55f, tiltDegX: 12f);

            // Stone lanterns: 2 flanking East Gate, 1 outside South Gate, 2 inside Courtyard (1 Yukimi-doro + 1 Ishi-doro)
            AddIshiDoroLantern(stoneGen, glowGen, new Vector3(-66.40f, BaseY, 63.45f), 0.85f);
            AddIshiDoroLantern(stoneGen, glowGen, new Vector3(-66.40f, BaseY, 66.91f), 0.85f);
            AddIshiDoroLantern(stoneGen, glowGen, new Vector3(-71.45f, BaseY, 59.35f), 0.82f);
            AddIshiDoroLantern(stoneGen, glowGen, new Vector3(-69.10f, BaseY, 66.85f), 0.82f);
            AddYukimiDoroLantern(stoneGen, glowGen, new Vector3(-74.65f, BaseY, 61.90f));
        }

        static void AddShojiBay(MeshGen timberGen, MeshGen glowGen, Vector3 baseCenter, float span, float height, float yawDeg, int panels)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 At(float lx, float ly, float lz) => baseCenter + rot * new Vector3(lx, ly, lz);

            // Recessed glowing shoji paper backing
            glowGen.AddBox(At(0f, height * 0.5f + 0.06f, 0.02f), new Vector3(span - 0.08f, height - 0.08f, 0.04f), yawDeg);
            // Outer sill & head rail
            timberGen.AddBox(At(0f, 0.04f, -0.02f), new Vector3(span, 0.08f, 0.09f), yawDeg);
            timberGen.AddBox(At(0f, height + 0.06f, -0.02f), new Vector3(span, 0.08f, 0.09f), yawDeg);

            float panelW = span / panels;
            for (int i = 0; i <= panels; i++)
            {
                float x = -span * 0.5f + i * panelW;
                timberGen.AddBox(At(x, height * 0.5f + 0.06f, -0.02f), new Vector3(0.06f, height, 0.07f), yawDeg);
            }
            for (int r = 1; r <= 3; r++)
            {
                float y = 0.06f + r * (height / 4f);
                timberGen.AddBox(At(0f, y, -0.01f), new Vector3(span - 0.04f, 0.03f, 0.04f), yawDeg);
            }
        }

        static void AddPitchedRoofWithRidge(
            MeshGen roofGen, MeshGen ridgeGen, Vector3 baseXZ,
            float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg, float ridgeW, float ridgeHSize)
        {
            roofGen.AddPitchedRoof(baseXZ, widthX, depthZ, eaveH, ridgeH, yawDeg);
            ridgeGen.AddBox(baseXZ + Vector3.up * (ridgeH + ridgeHSize * 0.5f), new Vector3(ridgeW, ridgeHSize, depthZ + 0.06f), yawDeg);
        }

        static void AddIshiDoroLantern(MeshGen stoneGen, MeshGen glowGen, Vector3 pos, float scale)
        {
            float s = scale;
            stoneGen.AddBox(pos + Vector3.up * (0.08f * s), new Vector3(0.54f * s, 0.16f * s, 0.54f * s));
            stoneGen.AddBox(pos + Vector3.up * (0.58f * s), new Vector3(0.22f * s, 0.84f * s, 0.22f * s));
            stoneGen.AddBox(pos + Vector3.up * (1.06f * s), new Vector3(0.46f * s, 0.12f * s, 0.46f * s));
            foreach (float sx in new[] { -0.13f * s, 0.13f * s })
            foreach (float sz in new[] { -0.13f * s, 0.13f * s })
                stoneGen.AddBox(pos + new Vector3(sx, 1.28f * s, sz), new Vector3(0.055f * s, 0.32f * s, 0.055f * s));
            glowGen.AddBox(pos + Vector3.up * (1.28f * s), new Vector3(0.22f * s, 0.26f * s, 0.22f * s));
            stoneGen.AddBox(pos + Vector3.up * (1.50f * s), new Vector3(0.64f * s, 0.12f * s, 0.64f * s));
            stoneGen.AddBox(pos + Vector3.up * (1.62f * s), new Vector3(0.38f * s, 0.10f * s, 0.38f * s));
            stoneGen.AddBox(pos + Vector3.up * (1.74f * s), new Vector3(0.13f * s, 0.14f * s, 0.13f * s));
        }

        static void AddYukimiDoroLantern(MeshGen stoneGen, MeshGen glowGen, Vector3 pos)
        {
            foreach (float a in new[] { 30f, 150f, 270f })
            {
                float rad = a * Mathf.Deg2Rad;
                stoneGen.AddBox(pos + new Vector3(Mathf.Cos(rad) * 0.20f, 0.15f, Mathf.Sin(rad) * 0.20f), new Vector3(0.12f, 0.30f, 0.12f));
            }
            stoneGen.AddTaperedCylinder(pos + Vector3.up * 0.28f, 0.28f, 0.32f, 0.10f, 6);
            for (int k = 0; k < 6; k++)
            {
                float rad = k * Mathf.PI / 3f;
                stoneGen.AddBox(pos + new Vector3(Mathf.Cos(rad) * 0.14f, 0.49f, Mathf.Sin(rad) * 0.14f), new Vector3(0.045f, 0.22f, 0.045f));
            }
            glowGen.AddVerticalCylinder(pos + Vector3.up * 0.39f, 0.11f, 0.20f, 6);
            stoneGen.AddTaperedCylinder(pos + Vector3.up * 0.60f, 0.44f, 0.14f, 0.14f, 6);
            stoneGen.AddTaperedCylinder(pos + Vector3.up * 0.74f, 0.09f, 0.04f, 0.10f, 6);
        }

        static void WireCityDressPrefab(
            in EmiyaMeshes m,
            Material walkStoneMat, Material wallStoneMat, Material plasterMat, Material roofMat, Material ridgeMat,
            Material darkTimberMat, Material engawaWoodMat, Material glowMat, Material gravelMat, Material waterMat, Material bambooMat)
        {
            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var legacy = FuyukiDistrictUtils.FindChildByName(root.transform, "o_jp_emiya");
                if (legacy != null) legacy.gameObject.SetActive(false);

                var old = root.transform.Find("EmiyaResidence");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("EmiyaResidence");
                group.transform.SetParent(root.transform, false);

                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaWalkThresholdsAndPaths", m.WalkStone, walkStoneMat, MapSurfaceKind.WalkableGround, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaBuildingsAndWallStone", m.WallStone, wallStoneMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaPlasterWalls", m.Plaster, plasterMat, MapSurfaceKind.Obstacle, true);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaKawaraRoofs", m.RoofTiles, roofMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaRidgeTiles", m.RidgeGranite, ridgeMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaTimberStructure", m.TimberObs, darkTimberMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaTimberBeamsHigh", m.TimberHigh, darkTimberMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaEngawaDeck", m.EngawaWood, engawaWoodMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaShojiAndLanternGlow", m.ShojiGlow, glowMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaCourtyardStone", m.GardenStone, walkStoneMat, MapSurfaceKind.Obstacle, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaTsukubaiGravel", m.Gravel, gravelMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaTsukubaiWater", m.Water, waterMat, MapSurfaceKind.Ignored, false);
                FuyukiDistrictUtils.AddNode(group.transform, "EmiyaTsukubaiBamboo", m.Bamboo, bambooMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateEmiyaTrees()
        {
            var sakPrefabs = LoadPrefabPool(SakuraTreePrefabs);
            var mapPrefabs = LoadPrefabPool(MapleTreePrefabs);
            var pinPrefabs = LoadPrefabPool(PineTreePrefabs);

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("EmiyaResidenceTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    Vector3 p = tr.transform.position;
                    if (p.x >= -82.20f && p.x <= -66.20f && p.z >= 58.80f && p.z <= 73.20f)
                    {
                        if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                    }
                }

                var group = new GameObject("EmiyaResidenceTrees");
                group.transform.SetParent(root.transform, false);

                Color sakuraTint = new Color(1.0f, 0.69f, 0.78f, 0f);
                Color mapleTint = new Color(0.76f, 0.28f, 0.14f, 1f);
                Color greenTint = new Color(0.31f, 0.50f, 0.22f, 1f);
                Color pineTint = new Color(0.18f, 0.36f, 0.23f, 1f);

                // 0=sakura, 1=maple/green, 2=pine
                var specs = new (Vector3 pos, int kind, Color tint, float scale, float yaw)[]
                {
                    (new Vector3(-78.80f, 5.08f, 61.35f), 1, mapleTint,  0.62f,  25f), // Inner SW garden maple
                    (new Vector3(-69.60f, 5.08f, 62.05f), 0, sakuraTint, 0.56f, 115f), // Inner SE garden sakura
                    (new Vector3(-81.35f, 5.08f, 59.55f), 2, pineTint,   0.85f, 200f), // Exterior SW corner pine
                    (new Vector3(-77.20f, 5.08f, 59.10f), 0, sakuraTint, 0.78f,  45f), // Exterior S-W sakura
                    (new Vector3(-69.50f, 5.08f, 59.15f), 1, greenTint,  0.76f, 160f), // Exterior S-E green
                    (new Vector3(-81.65f, 5.08f, 64.20f), 2, pineTint,   0.88f, 285f), // Exterior W-S pine
                    (new Vector3(-81.60f, 5.08f, 69.20f), 0, sakuraTint, 0.84f,  75f), // Exterior W-N sakura
                    (new Vector3(-80.80f, 5.08f, 72.30f), 2, pineTint,   0.90f, 330f), // Exterior NW corner pine
                    (new Vector3(-74.60f, 5.08f, 72.35f), 1, greenTint,  0.82f, 120f), // Exterior N mid green
                    (new Vector3(-68.90f, 5.08f, 72.25f), 0, sakuraTint, 0.80f, 225f), // Exterior N-E sakura
                    (new Vector3(-66.45f, 5.08f, 70.10f), 0, sakuraTint, 0.76f, 310f), // Exterior E-N sakura
                };

                int[] idx = new int[3];
                for (int i = 0; i < specs.Length; i++)
                {
                    var sp = specs[i];
                    var pool = sp.kind == 0 ? sakPrefabs : (sp.kind == 1 ? mapPrefabs : pinPrefabs);
                    var prefab = pool[idx[sp.kind]++ % pool.Length];
                    if (prefab == null) continue;

                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                    inst.name = $"EmiyaResidenceTree_{i:00}";
                    inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                    inst.transform.localScale = Vector3.one * sp.scale;
                    if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree))
                        tree.Tint = sp.tint;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static GameObject[] LoadPrefabPool(string[] paths)
        {
            var pool = new GameObject[paths.Length];
            for (int i = 0; i < paths.Length; i++)
                pool[i] = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            return pool;
        }
    }
}
