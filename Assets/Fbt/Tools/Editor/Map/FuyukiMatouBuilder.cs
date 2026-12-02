using System;
using System.Collections.Generic;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using MeshGen = Fbt.Tools.FuyukiMeshGen;

namespace Fbt.Tools
{
    /// <summary>
    /// Builds the canonical Fate/stay night Matou Residence (間桐邸, based on Kobe Kitano's Uroko-no-Ie)
    /// in the Miyama residential pocket (X in [-55.8, -43.68], Z in [19.84, 39.40], Y = 2.56m):
    /// - L-shaped dark-brick Victorian manor nestled cleanly in the NW corner, leaving a wide open
    ///   front court and unobstructed 3.6m main-gate drive from the NE Miyama diagonal road.
    /// - Left (West): circular dark-brick corner turret with pale limestone band, conical slate roof,
    ///   and recessed stone entry steps tucked beside the tower (matching the VN CG).
    /// - Center: steep deep-blue slate pitched roof, sharp pointed roof dormers, tall dark-brick
    ///   chimneys, curved bay window in the inner crook, and barred basement windows along the plinth.
    /// - Right (East): iconic 8-sided glass-roofed conservatory (octagonal winter garden) with
    ///   panoramic clerestory windows, pale blue-white glass pyramid dome framed in steel ribs,
    ///   and creeping dark ivy along its lower brickwork.
    /// - Courtyard: pale limestone tile walkway, olive-green lawn, golden autumn trees, and seamless
    ///   perimeter iron fence tying directly into the existing Homurahara School retaining walls.
    /// </summary>
    public static class FuyukiMatouBuilder
    {
        public const string CityDressPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/CityDress.prefab";
        public const string StreetLampsPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/StreetLamps.prefab";
        public const string TreesPrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Layers/Trees.prefab";
        public const string MatouMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/FuyukiMatou_meshes.asset";
        public const string GroupName = "MatouMansion";

        const string WallStoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_078.mat";
        const string CopingMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_079.mat";
        const string RoofTileMatPath = "Assets/Art/Maps/Fuyuki/Materials/lit_686.mat";
        const string IronMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_wrought_iron.mat";
        const string DarkTimberMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_dark_timber.mat";
        const string LanternGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat";
        const string MapleTreePrefabPath = "Assets/Art/Maps/Fuyuki/Prefabs/Trees/FuyukiTree_tex_371_01.prefab";

        // Canonical Matou materials
        const string MatouBrickMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_plaster.mat";
        const string MatouLimestoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_trim_stone.mat";
        const string MatouRoofMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_roof.mat";
        const string MatouGlassMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_glass.mat";
        const string MatouDomeGlassMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_dome_glass.mat";
        const string MatouIvyMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_ivy.mat";
        const string MatouLawnMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_lawn.mat";
        const string MatouFlagstoneMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_flagstone.mat";
        const string MatouAmberGlowMatPath = "Assets/Art/Maps/Fuyuki/Materials/fuyuki_matou_amber_glow.mat";

        static readonly string[] HousesToDisable =
        {
            "o_jp_house_4",  "jp_yard_4",
            "o_jp_house_5",  "jp_yard_5",
            "o_jp_house_6",  "jp_yard_6",
            "o_jp_house_8",  "jp_yard_8",
            "o_jp_house_27", "jp_yard_27",
        };

        const float BaseY = 2.56f;
        const float SunkY = 2.24f;

        // Estate ties directly into existing SchoolRetainingWalls on South (Z = 19.84) and SE (X = -43.68, Z <= 26.55)
        const float MinX = -56.35f;
        const float MaxX = -43.68f;
        const float MinZ = 19.84f;
        const float MaxZ = 36.35f;
        const float EastRetainingEndZ = 26.55f;
        // Tight NE diagonal edge wrapping ~0.55m outside the North Wing roof eave down to the East Main Gate north pier
        const float DiagTopX = -48.60f;

        [MenuItem("Fbt/Map/Rebuild Matou Mansion")]
        public static void Rebuild()
        {
            var wallStoneMat = AssetDatabase.LoadAssetAtPath<Material>(WallStoneMatPath);
            var copingMat = AssetDatabase.LoadAssetAtPath<Material>(CopingMatPath);
            var roofRefMat = AssetDatabase.LoadAssetAtPath<Material>(RoofTileMatPath);
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
            var darkTimberMat = FuyukiDistrictUtils.EnsureMaterial(DarkTimberMatPath, new Color(0.18f, 0.13f, 0.10f), 0f, 0.24f);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(LanternGlowMatPath);

            if (wallStoneMat == null || copingMat == null || roofRefMat == null || ironMat == null || glowMat == null)
            {
                Debug.LogError("FuyukiMatouBuilder: missing required base Fuyuki materials.");
                return;
            }

            var stoneTex = wallStoneMat.GetTexture("_BaseMap");
            var copingTex = copingMat.GetTexture("_BaseMap");
            var roofTex = roofRefMat.GetTexture("_BaseMap");

            // Canonical Uroko-no-Ie / Matou palette from VN CG:
            // Deep charcoal-plum dark brick, warm pale limestone bands/lintels, rich slate-blue roof,
            // bright pale blue-white conservatory glass dome, olive-green ivy & courtyard lawn, pale tiled path.
            var brickMat = FuyukiDistrictUtils.EnsureTexturedMaterial(
                MatouBrickMatPath, stoneTex, new Color(0.28f, 0.24f, 0.28f), 0.02f, 0.14f);
            brickMat.SetTextureScale("_BaseMap", new Vector2(1.9f, 1.9f));

            var limestoneMat = FuyukiDistrictUtils.EnsureTexturedMaterial(
                MatouLimestoneMatPath, copingTex, new Color(0.84f, 0.80f, 0.72f), 0.02f, 0.18f);
            limestoneMat.SetTextureScale("_BaseMap", new Vector2(1.5f, 1.5f));

            var roofMat = FuyukiDistrictUtils.EnsureTexturedMaterial(
                MatouRoofMatPath, roofTex, new Color(0.23f, 0.27f, 0.42f), 0.10f, 0.36f);
            roofMat.SetTextureScale("_BaseMap", new Vector2(2.6f, 2.6f));

            var darkGlassMat = FuyukiDistrictUtils.EnsureMaterial(
                MatouGlassMatPath, new Color(0.14f, 0.18f, 0.26f), 0.45f, 0.88f);

            var domeGlassMat = FuyukiDistrictUtils.EnsureMaterial(
                MatouDomeGlassMatPath, new Color(0.76f, 0.87f, 0.90f), 0.38f, 0.92f);

            var ivyMat = FuyukiDistrictUtils.EnsureMaterial(
                MatouIvyMatPath, new Color(0.32f, 0.29f, 0.14f), 0f, 0.06f);

            var lawnMat = FuyukiDistrictUtils.EnsureMaterial(
                MatouLawnMatPath, new Color(0.45f, 0.49f, 0.28f), 0f, 0.06f);

            var flagstoneMat = FuyukiDistrictUtils.EnsureTexturedMaterial(
                MatouFlagstoneMatPath, copingTex, new Color(0.78f, 0.77f, 0.75f), 0.02f, 0.16f);
            flagstoneMat.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.4f));

            var amberGlowMat = FuyukiDistrictUtils.EnsureEmissiveMaterial(
                MatouAmberGlowMatPath,
                new Color(0.92f, 0.78f, 0.50f),
                new Color(0.80f, 0.56f, 0.24f) * 0.85f,
                0.28f);

            // Building meshes (main masonry is Obstacle + IsOccluder = true)
            var bldgBrickGen = new MeshGen();
            var bldgLimestoneGen = new MeshGen();
            var bldgRoofGen = new MeshGen();
            var bldgTimberGen = new MeshGen();
            var bldgGlassGen = new MeshGen();
            var bldgDomeGlassGen = new MeshGen();
            var bldgAmberGlowGen = new MeshGen();
            var bldgIronGen = new MeshGen();
            var bldgIvyGen = new MeshGen();

            // Perimeter fence (Obstacle, IsOccluder = false)
            var wallPlinthGen = new MeshGen();
            var wallCopingGen = new MeshGen();
            var fenceIronGen = new MeshGen();

            // Walkable courtyard ground (Ignored)
            var flagstoneGen = new MeshGen();
            var lawnGen = new MeshGen();
            var kerbGen = new MeshGen();

            // Small courtyard props (NavDashPassable via MatouCourtyardObs_* prefix)
            var propStoneGen = new MeshGen();
            var propIronGen = new MeshGen();
            var propTimberGen = new MeshGen();
            var lanternGlowGen = new MeshGen();

            BuildCourtyardGround(flagstoneGen, lawnGen, kerbGen);
            BuildPerimeterWallAndGates(wallPlinthGen, wallCopingGen, fenceIronGen, propIronGen, lanternGlowGen);
            BuildCanonicalMatouMansion(
                bldgBrickGen, bldgLimestoneGen, bldgRoofGen, bldgTimberGen,
                bldgGlassGen, bldgDomeGlassGen, bldgAmberGlowGen, bldgIronGen, bldgIvyGen);
            BuildCourtyardProps(propStoneGen, propIronGen, propTimberGen, lanternGlowGen);

            var meshes = new List<Mesh>
            {
                bldgBrickGen.ToMesh("FuyukiMatou_meshes"),
                bldgLimestoneGen.ToMesh("matou_bldg_limestone"),
                bldgRoofGen.ToMesh("matou_bldg_roof"),
                bldgTimberGen.ToMesh("matou_bldg_timber"),
                bldgGlassGen.ToMesh("matou_bldg_glass"),
                bldgDomeGlassGen.ToMesh("matou_bldg_dome_glass"),
                bldgAmberGlowGen.ToMesh("matou_bldg_amber_glow"),
                bldgIronGen.ToMesh("matou_bldg_iron"),
                bldgIvyGen.ToMesh("matou_bldg_ivy"),
                wallPlinthGen.ToMesh("matou_wall_plinth"),
                wallCopingGen.ToMesh("matou_wall_coping"),
                fenceIronGen.ToMesh("matou_fence_iron"),
                flagstoneGen.ToMesh("matou_flagstone"),
                lawnGen.ToMesh("matou_lawn"),
                kerbGen.ToMesh("matou_kerb"),
                propStoneGen.ToMesh("matou_prop_stone"),
                propIronGen.ToMesh("matou_prop_iron"),
                propTimberGen.ToMesh("matou_prop_timber"),
                lanternGlowGen.ToMesh("matou_lantern_glow"),
            };

            FuyukiDistrictUtils.SaveMeshLibrary(MatouMeshesPath, meshes.ToArray());
            var saved = FuyukiDistrictUtils.LoadAssetMeshLookup(MatouMeshesPath);

            var root = PrefabUtility.LoadPrefabContents(CityDressPrefabPath);
            try
            {
                var housesRoot = root.transform.Find("FuyukiHouses");
                if (housesRoot != null)
                {
                    foreach (var nm in HousesToDisable)
                    {
                        var tf = housesRoot.Find(nm);
                        if (tf != null) tf.gameObject.SetActive(false);
                    }
                }

                var existing = root.transform.Find(GroupName);
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

                var group = new GameObject(GroupName);
                group.transform.SetParent(root.transform, false);

                // Building meshes (Brick & Limestone are solid occluders)
                AddSaved(group.transform, saved, "MatouMansion_Brick", "FuyukiMatou_meshes", brickMat, MapSurfaceKind.Obstacle, occluder: true);
                AddSaved(group.transform, saved, "MatouMansion_Limestone", "matou_bldg_limestone", limestoneMat, MapSurfaceKind.Obstacle, occluder: true);
                AddSaved(group.transform, saved, "MatouMansion_Roof", "matou_bldg_roof", roofMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_Timber", "matou_bldg_timber", darkTimberMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_Glass", "matou_bldg_glass", darkGlassMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_DomeGlass", "matou_bldg_dome_glass", domeGlassMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_AmberGlow", "matou_bldg_amber_glow", amberGlowMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_RoofIron", "matou_bldg_iron", ironMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouMansion_Ivy", "matou_bldg_ivy", ivyMat, MapSurfaceKind.Ignored, occluder: false);

                // Perimeter stone plinth + wrought-iron fence (Obstacle, non-occluding)
                AddSaved(group.transform, saved, "MatouWallPlinth", "matou_wall_plinth", wallStoneMat, MapSurfaceKind.Obstacle, occluder: false);
                AddSaved(group.transform, saved, "MatouWallCoping", "matou_wall_coping", copingMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouFenceIron", "matou_fence_iron", ironMat, MapSurfaceKind.Obstacle, occluder: false);

                // Walkable courtyard ground
                AddSaved(group.transform, saved, "MatouFlagstone", "matou_flagstone", flagstoneMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouLawn", "matou_lawn", lawnMat, MapSurfaceKind.Ignored, occluder: false);
                AddSaved(group.transform, saved, "MatouKerbs", "matou_kerb", limestoneMat, MapSurfaceKind.Ignored, occluder: false);

                // Small courtyard props (NavDashPassable)
                AddSaved(group.transform, saved, "MatouCourtyardObs_Stone", "matou_prop_stone", limestoneMat, MapSurfaceKind.Obstacle, occluder: false);
                AddSaved(group.transform, saved, "MatouCourtyardObs_Iron", "matou_prop_iron", ironMat, MapSurfaceKind.Obstacle, occluder: false);
                AddSaved(group.transform, saved, "MatouCourtyardObs_Timber", "matou_prop_timber", darkTimberMat, MapSurfaceKind.Obstacle, occluder: false);
                AddSaved(group.transform, saved, "MatouLanternGlow", "matou_lantern_glow", glowMat, MapSurfaceKind.Ignored, occluder: false);

                PrefabUtility.SaveAsPrefabAsset(root, CityDressPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            UpdateMatouTrees();

            // 3 warm atmospheric night lights (East Main Gate, Courtyard Lawn, West Gate)
            FuyukiDistrictUtils.UpdateNightLights(
                StreetLampsPrefabPath,
                "MatouMansionLights",
                "MatouLantern",
                new[]
                {
                    new Vector3(-43.68f, BaseY, 29.10f),
                    new Vector3(-49.20f, BaseY, 24.80f),
                    new Vector3(-55.40f, BaseY, 23.20f),
                },
                heightOffset: 2.55f,
                color: new Color(1.0f, 0.84f, 0.58f, 1f),
                range: 9.8f,
                maxIntensity: 5.5f);

            AssetDatabase.SaveAssets();
            Debug.Log("FuyukiMatouBuilder: rebuilt canonical Matou Mansion (Uroko-no-Ie style).");
        }

        static void AddSaved(Transform parent, Dictionary<string, Mesh> saved, string goName, string meshKey, Material mat, MapSurfaceKind role, bool occluder)
        {
            if (saved.TryGetValue(meshKey, out var mesh) && mesh != null && mesh.vertexCount > 0)
                FuyukiDistrictUtils.AddNode(parent, goName, mesh, mat, role, isOccluder: occluder);
        }

        static void BuildCourtyardGround(MeshGen flagstoneGen, MeshGen lawnGen, MeshGen kerbGen)
        {
            float padBot = BaseY - 0.02f;
            float padTop = BaseY + 0.022f;
            float padH = padTop - padBot;
            float padY = (padBot + padTop) * 0.5f;

            // Canonical CG courtyard: wide pale limestone paved promenade on West + South + NE Gate Drive,
            // framing a lush olive-green rectangular front lawn right in front of the conservatory & bay window!
            // 1. Wide pale limestone driveway & promenade spanning West Gate -> South -> East -> Open East Main Gate!
            flagstoneGen.AddBox(new Vector3(-50.00f, padY, 25.40f), new Vector3(12.25f, padH, 10.90f));
            // Wide threshold apron leading from East Main Gate (-43.68, 29.10) out toward the diagonal road sidewalk!
            flagstoneGen.AddBox(new Vector3(-42.55f, padY + 0.002f, 29.10f), new Vector3(2.80f, padH, 3.80f));
            // West Gate threshold apron
            flagstoneGen.AddBox(new Vector3(-56.15f, padY + 0.002f, 23.20f), new Vector3(1.10f, padH, 3.80f));

            // 2. Central olive-green lawn inset (X in [-52.6, -46.8], Z in [23.8, 28.6]) right in front of the house like the VN CG!
            // Walkable (flush 1.2cm raised lawn with low flush stone edging)
            float lawnTop = padTop + 0.012f;
            lawnGen.AddBox(new Vector3(-49.70f, (padBot + lawnTop) * 0.5f, 26.20f), new Vector3(5.80f, lawnTop - padBot, 4.70f));
            AddFlushEdging(kerbGen, new Vector3(-49.70f, BaseY, 26.20f), 5.96f, 4.86f, 0.06f, 0.12f);

            // 3. Soft low border planter strips flush against the existing South school wall & SE retaining wall
            AddFlushEdging(kerbGen, new Vector3(-48.60f, BaseY, 20.65f), 8.20f, 1.25f, 0.12f, 0.12f);
            lawnGen.AddBox(new Vector3(-48.60f, BaseY + 0.05f, 20.65f), new Vector3(8.05f, 0.10f, 1.10f));

            AddFlushEdging(kerbGen, new Vector3(-44.35f, BaseY, 23.80f), 1.05f, 4.80f, 0.12f, 0.12f);
            lawnGen.AddBox(new Vector3(-44.35f, BaseY + 0.05f, 23.80f), new Vector3(0.90f, 0.10f, 4.65f));
        }

        static void AddFlushEdging(MeshGen kerbGen, Vector3 center, float sizeX, float sizeZ, float height, float thick)
        {
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            kerbGen.AddMiteredWallRun(
                new[]
                {
                    new Vector2(center.x - hx, center.z - hz),
                    new Vector2(center.x + hx, center.z - hz),
                    new Vector2(center.x + hx, center.z + hz),
                    new Vector2(center.x - hx, center.z + hz),
                    new Vector2(center.x - hx, center.z - hz),
                },
                BaseY - 0.02f, BaseY + height, thick);
        }

        static void BuildPerimeterWallAndGates(MeshGen plinthGen, MeshGen copingGen, MeshGen fenceIronGen, MeshGen propIronGen, MeshGen lanternGlowGen)
        {
            const float PlinthTop = BaseY + 0.72f;
            const float FenceTop = BaseY + 1.88f;
            const float WallThick = 0.34f;
            const float PierW = 0.58f;
            const float PierTop = BaseY + 2.22f;

            // --- 1. West Wall (X = MinX = -55.80) with 3.6m wide open West Gate at Z in [21.40, 25.00] ---
            AddWallWithIronFence(plinthGen, copingGen, fenceIronGen,
                new Vector2(MinX, MinZ), new Vector2(MinX, 21.40f), PlinthTop, FenceTop, WallThick);
            AddWallWithIronFence(plinthGen, copingGen, fenceIronGen,
                new Vector2(MinX, 25.00f), new Vector2(MinX, MaxZ), PlinthTop, FenceTop, WallThick);

            // --- 2. North Wall (Z = MaxZ = 36.35) snug behind Main North Wing from MinX (-56.35) to DiagTopX (-48.60) ---
            AddWallWithIronFence(plinthGen, copingGen, fenceIronGen,
                new Vector2(MinX, MaxZ), new Vector2(DiagTopX, MaxZ), PlinthTop, FenceTop, WallThick);

            // --- 3. East Wall (X = MaxX = -43.68) with WIDE UNOBSTRUCTED 3.5m Grand Arched Main Gate at Z in [27.35, 30.85]! ---
            // Opens STRAIGHT from the Miyama road/sidewalk into the wide open courtyard (6m+ clear sightline, zero wall behind!)
            Vector2 gateSouth = new Vector2(MaxX, 27.35f);
            Vector2 gateNorth = new Vector2(MaxX, 30.85f);
            AddWallWithIronFence(plinthGen, copingGen, fenceIronGen,
                new Vector2(MaxX, EastRetainingEndZ), gateSouth, PlinthTop, FenceTop, WallThick);

            // --- 4. NE Diagonal Wall ((-48.60, 36.35) -> gateNorth (-43.68, 30.85)): wraps snugly from NE roof corner into Main Gate ---
            Vector2 diagA = new Vector2(DiagTopX, MaxZ);
            AddWallWithIronFence(plinthGen, copingGen, fenceIronGen, diagA, gateNorth, PlinthTop, FenceTop, WallThick);

            // Corner stone piers
            plinthGen.AddPier(new Vector2(MinX, MaxZ), SunkY, BaseY + 2.02f, 0.50f, copingGen, 0.08f);
            plinthGen.AddPier(diagA, SunkY, BaseY + 2.02f, 0.50f, copingGen, 0.08f);
            plinthGen.AddPier(new Vector2(MaxX, EastRetainingEndZ), SunkY, BaseY + 2.02f, 0.50f, copingGen, 0.08f);

            // West Garden Gate piers + lanterns
            plinthGen.AddPier(new Vector2(MinX, 21.40f), SunkY, PierTop, PierW, copingGen, 0.10f);
            plinthGen.AddPier(new Vector2(MinX, 25.00f), SunkY, PierTop, PierW, copingGen, 0.10f);
            AddPierLantern(propIronGen, lanternGlowGen, new Vector3(MinX, PierTop + 0.10f, 21.40f));
            AddPierLantern(propIronGen, lanternGlowGen, new Vector3(MinX, PierTop + 0.10f, 25.00f));

            // Grand East Main Gate piers + lanterns + overhead wrought-iron arch + WIDE-OPEN gate leaves swung inward!
            float mainPierTop = BaseY + 2.65f;
            plinthGen.AddPier(gateNorth, SunkY, mainPierTop, 0.70f, copingGen, 0.12f);
            plinthGen.AddPier(gateSouth, SunkY, mainPierTop, 0.70f, copingGen, 0.12f);
            AddPierLantern(propIronGen, lanternGlowGen, new Vector3(gateNorth.x, mainPierTop + 0.12f, gateNorth.y));
            AddPierLantern(propIronGen, lanternGlowGen, new Vector3(gateSouth.x, mainPierTop + 0.12f, gateSouth.y));
            AddOverheadGateArch(propIronGen, gateNorth, gateSouth, mainPierTop - 0.15f, archRise: 0.90f);

            // Gate leaves folded cleanly 90° inward (pointing West into the open courtyard) so full 3.5m entry is unobstructed!
            AddIronGateLeaf(propIronGen, gateNorth + new Vector2(0f, -0.34f), new Vector2(-0.98f,  0.14f).normalized, 1.25f, BaseY + 0.08f, BaseY + 2.10f);
            AddIronGateLeaf(propIronGen, gateSouth + new Vector2(0f,  0.34f), new Vector2(-0.98f, -0.14f).normalized, 1.25f, BaseY + 0.08f, BaseY + 2.10f);
        }

        static void BuildCanonicalMatouMansion(
            MeshGen brickGen, MeshGen limestoneGen, MeshGen roofGen, MeshGen timberGen,
            MeshGen glassGen, MeshGen domeGlassGen, MeshGen amberGlowGen, MeshGen ironGen, MeshGen ivyGen)
        {
            // =========================================================================
            // CANONICAL L-SHAPED UROKO-NO-IE LAYOUT (clean >= 1.2m clearance inside ALL perimeter fences!)
            //   - Main North Wing: X in [-54.4, -49.2], Z in [31.2, 35.4]  (NE corner -49.2+35.4=-13.8 -> 1.9m inside -11.9 fence!)
            //   - Left Circular Corner Turret: center (-54.25, 30.75), r = 1.32m (edge -55.57 -> 0.78m inside -56.35 fence!)
            //   - Recessed Entry Steps right beside the Circular Turret at (-52.40, 31.20) facing South!
            //   - Curved Bay Window in the inner crook at (-50.65, 31.15), r = 1.05m!
            //   - Right (East) Wing + ICONIC 8-SIDED GLASS CONSERVATORY: center (-48.60, 29.60), r = 1.78m!
            // =========================================================================
            const float BasementH = 0.72f;
            const float Floor1Top = BaseY + 2.65f;
            const float WallTop = BaseY + 4.75f;

            // --- 1. MAIN NORTH WING: X in [-54.40, -49.20], Z in [31.20, 35.40] ---
            float nwCx = -51.80f, nwCz = 33.30f;
            float nwW = 5.20f, nwD = 4.20f;

            brickGen.AddBox(new Vector3(nwCx, (SunkY + WallTop) * 0.5f, nwCz), new Vector3(nwW, WallTop - SunkY, nwD));
            // Pale limestone horizontal stringcourses (basement sill, 2nd-floor band, upper cornice)
            limestoneGen.AddBox(new Vector3(nwCx, BaseY + BasementH, nwCz), new Vector3(nwW + 0.18f, 0.14f, nwD + 0.18f));
            limestoneGen.AddBox(new Vector3(nwCx, Floor1Top, nwCz), new Vector3(nwW + 0.16f, 0.14f, nwD + 0.16f));
            limestoneGen.AddBox(new Vector3(nwCx, WallTop + 0.06f, nwCz), new Vector3(nwW + 0.34f, 0.18f, nwD + 0.34f));

            // Steep deep-blue slate pitched roof (ridge along X) + iron ridge cresting
            roofGen.AddPitchedRoof(new Vector3(nwCx, BaseY, nwCz), nwD + 0.76f, nwW + 0.76f,
                eaveH: 4.72f, ridgeH: 7.20f, yawDeg: 90f);
            ironGen.AddBox(new Vector3(nwCx, BaseY + 7.30f, nwCz), new Vector3(nwW + 0.24f, 0.18f, 0.045f));
            for (float x = nwCx - 2.3f; x <= nwCx + 2.31f; x += 0.38f)
                ironGen.AddTaperedCylinder(new Vector3(x, BaseY + 7.39f, nwCz), 0.026f, 0.003f, 0.16f, 4);

            // Sharp pointed hipped roof dormers on South & North slopes (square-aligned pyramidal roofs, clear of turret cone!)
            AddPointedDormer(brickGen, limestoneGen, roofGen, timberGen, glassGen, amberGlowGen,
                new Vector3(-52.15f, BaseY + 5.05f, 31.65f), yawDeg: 180f, lit: true);
            AddPointedDormer(brickGen, limestoneGen, roofGen, timberGen, glassGen, amberGlowGen,
                new Vector3(-50.45f, BaseY + 5.05f, 31.65f), yawDeg: 180f, lit: false);
            AddPointedDormer(brickGen, limestoneGen, roofGen, timberGen, glassGen, amberGlowGen,
                new Vector3(-51.40f, BaseY + 5.05f, 34.95f), yawDeg: 0f, lit: true);

            // Two tall dark-brick chimneys with pale stone cap bands
            AddTallBrickChimney(brickGen, limestoneGen, new Vector3(-54.20f, BaseY + 5.45f, 33.80f), 0.78f, 0.66f, 3.45f);
            AddTallBrickChimney(brickGen, limestoneGen, new Vector3(-49.85f, BaseY + 5.60f, 33.15f), 0.74f, 0.74f, 3.75f);

            // --- 2. LEFT CIRCULAR CORNER TURRET: center (-54.25, 30.75), r = 1.32m ---
            Vector3 turBase = new Vector3(-54.25f, SunkY, 30.75f);
            float turR = 1.32f;
            float turTopY = BaseY + 5.30f;
            brickGen.AddVerticalCylinder(turBase, turR, turTopY - SunkY, 16);
            limestoneGen.AddVerticalCylinder(new Vector3(turBase.x, BaseY + 4.02f, turBase.z), turR + 0.09f, 0.34f, 16);
            limestoneGen.AddVerticalCylinder(new Vector3(turBase.x, turTopY - 0.14f, turBase.z), turR + 0.14f, 0.18f, 16);
            roofGen.AddTaperedCylinder(new Vector3(turBase.x, turTopY, turBase.z), turR + 0.26f, 0.04f, 2.45f, 16);
            ironGen.AddVerticalCylinder(new Vector3(turBase.x, turTopY + 2.40f, turBase.z), 0.03f, 0.58f, 6);

            foreach (float angDeg in new[] { 150f, 185f, 225f })
            {
                float rad = angDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(turBase.x, BaseY + 4.74f, turBase.z) + dir * (turR + 0.03f), yawDeg: angDeg, w: 0.46f, h: 0.70f, lit: angDeg == 185f);
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(turBase.x, BaseY + 3.12f, turBase.z) + dir * (turR + 0.03f), yawDeg: angDeg, w: 0.42f, h: 1.02f, lit: false);
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(turBase.x, BaseY + 1.54f, turBase.z) + dir * (turR + 0.03f), yawDeg: angDeg, w: 0.42f, h: 0.98f, lit: false);
            }

            // --- 3. RECESSED ENTRY STEPS & DOOR BESIDE TURRET (X = -52.40, Z = 31.20, facing South!) ---
            for (int st = 0; st < 3; st++)
            {
                float sy = BaseY + (st + 1) * 0.14f;
                float sd = 1.02f - st * 0.28f;
                limestoneGen.AddBox(new Vector3(-52.40f, (BaseY + sy) * 0.5f, 31.20f - sd * 0.5f), new Vector3(1.50f, sy - BaseY, sd));
            }
            // Recessed dark-oak door (front face at Z = 31.12) + cleanly offset lit transom (front face at Z = 31.08, ZERO z-fighting!)
            timberGen.AddBox(new Vector3(-52.40f, BaseY + 1.38f, 31.18f), new Vector3(1.10f, 1.72f, 0.12f));
            limestoneGen.AddBox(new Vector3(-52.40f, BaseY + 2.58f, 31.14f), new Vector3(1.36f, 0.18f, 0.22f));
            // Framed transom window above door panel (completely separated in Y from door panel!)
            amberGlowGen.AddBox(new Vector3(-52.40f, BaseY + 2.36f, 31.15f), new Vector3(0.96f, 0.24f, 0.06f));
            timberGen.AddBox(new Vector3(-52.40f, BaseY + 2.24f, 31.12f), new Vector3(1.10f, 0.06f, 0.10f)); // transom bar
            timberGen.AddBox(new Vector3(-52.40f, BaseY + 2.36f, 31.11f), new Vector3(0.05f, 0.24f, 0.05f)); // center mullion
            foreach (float sx in new[] { -0.52f, 0.52f })
                timberGen.AddBox(new Vector3(-52.40f + sx, BaseY + 1.50f, 31.12f), new Vector3(0.08f, 2.04f, 0.10f)); // door jambs

            AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                new Vector3(-52.40f, BaseY + 3.55f, 31.16f), yawDeg: 180f, w: 0.66f, h: 1.16f, lit: true);

            // --- 4. CURVED INNER BAY WINDOW IN CROOK (center (-50.65, 31.15), r = 1.04m, facing South!) ---
            Vector3 bayC = new Vector3(-50.65f, SunkY, 31.15f);
            float bayR = 1.04f;
            float bayTop = BaseY + 4.42f;
            brickGen.AddVerticalCylinder(bayC, bayR, bayTop - SunkY, 12);
            limestoneGen.AddVerticalCylinder(new Vector3(bayC.x, BaseY + BasementH, bayC.z), bayR + 0.08f, 0.14f, 12);
            limestoneGen.AddVerticalCylinder(new Vector3(bayC.x, Floor1Top, bayC.z), bayR + 0.09f, 0.18f, 12);
            limestoneGen.AddVerticalCylinder(new Vector3(bayC.x, bayTop - 0.12f, bayC.z), bayR + 0.14f, 0.20f, 12);
            roofGen.AddTaperedCylinder(new Vector3(bayC.x, bayTop + 0.06f, bayC.z), bayR + 0.22f, 0.05f, 0.65f, 12);
            foreach (float angDeg in new[] { 152f, 180f, 208f })
            {
                float rad = angDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(bayC.x, BaseY + 3.48f, bayC.z) + dir * (bayR + 0.03f), yawDeg: angDeg, w: 0.54f, h: 1.12f, lit: angDeg == 180f);
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(bayC.x, BaseY + 1.64f, bayC.z) + dir * (bayR + 0.03f), yawDeg: angDeg, w: 0.54f, h: 1.12f, lit: false);
            }

            // --- 5. ICONIC RIGHT (EAST) 8-SIDED GLASS CONSERVATORY / WINTER GARDEN ---
            // Center (-48.65, 29.60), r = 1.76m — clean > 3.1m clear driveway to East Main Gate (-43.68, 29.10)!
            Vector3 conC = new Vector3(-48.65f, BaseY, 29.60f);
            float conR = 1.76f;
            float conBrickTop = BaseY + 3.60f;
            float conClerestoryTop = BaseY + 4.70f;
            float conDomePeakY = BaseY + 6.85f;

            // Connector hall bridging Main North Wing (Z=31.2) cleanly into the Conservatory (Z=29.6)
            brickGen.AddBox(new Vector3(-49.25f, (SunkY + conBrickTop + 0.65f) * 0.5f, 30.95f), new Vector3(2.60f, (conBrickTop + 0.65f) - SunkY, 2.40f));
            roofGen.AddPitchedRoof(new Vector3(-49.25f, BaseY, 30.95f), 2.95f, 2.95f, eaveH: 4.25f, ridgeH: 6.00f, yawDeg: 0f);

            // Octagonal lower dark-brick conservatory body
            brickGen.AddVerticalCylinder(new Vector3(conC.x, SunkY, conC.z), conR, conBrickTop - SunkY, 8);
            limestoneGen.AddVerticalCylinder(new Vector3(conC.x, BaseY + BasementH, conC.z), conR + 0.09f, 0.14f, 8);
            limestoneGen.AddVerticalCylinder(new Vector3(conC.x, conBrickTop - 0.16f, conC.z), conR + 0.14f, 0.24f, 8);

            // Panoramic 2nd-story octagonal clerestory glass band + 8 dark steel mullions
            glassGen.AddVerticalCylinder(new Vector3(conC.x, conBrickTop + 0.06f, conC.z), conR - 0.06f, conClerestoryTop - conBrickTop - 0.06f, 8);
            ironGen.AddVerticalCylinder(new Vector3(conC.x, conClerestoryTop - 0.08f, conC.z), conR + 0.10f, 0.14f, 8);

            // Signature bright pale blue-white 8-SIDED PYRAMIDAL GLASS DOME ROOF + dark steel ribs
            domeGlassGen.AddTaperedCylinder(new Vector3(conC.x, conClerestoryTop, conC.z), conR + 0.08f, 0.05f, conDomePeakY - conClerestoryTop, 8);
            Vector3 domeTip = new Vector3(conC.x, conDomePeakY + 0.02f, conC.z);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 pBot = new Vector3(conC.x, conBrickTop, conC.z) + dir * (conR + 0.02f);
                Vector3 pTop = new Vector3(conC.x, conClerestoryTop + 0.02f, conC.z) + dir * (conR + 0.08f);
                AddRod(ironGen, pBot, pTop, 0.055f, 6);
                AddRod(ironGen, pTop, domeTip, 0.040f, 6);

                float aNext = (i + 1) * Mathf.PI * 2f / 8f;
                Vector3 dirNext = new Vector3(Mathf.Cos(aNext), 0f, Mathf.Sin(aNext));
                Vector3 pTopNext = new Vector3(conC.x, conClerestoryTop + 0.02f, conC.z) + dirNext * (conR + 0.08f);
                AddRod(ironGen, Vector3.Lerp(pTop, domeTip, 0.42f), Vector3.Lerp(pTopNext, domeTip, 0.42f), 0.032f, 6);
            }
            ironGen.AddVerticalCylinder(domeTip, 0.032f, 0.45f, 6);

            // Tall 1st-floor conservatory windows + barred basement windows on outward-facing octagon sides
            for (int i = 0; i < 8; i++)
            {
                float midAng = (i + 0.5f) * 45f;
                float rad = midAng * Mathf.Deg2Rad;
                Vector3 n = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                if (n.x < -0.25f && n.z > 0.25f) continue;

                float yawDeg = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
                float faceDist = conR * Mathf.Cos(Mathf.PI / 8f) + 0.03f;
                AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen,
                    new Vector3(conC.x, BaseY + 2.12f, conC.z) + n * faceDist, yawDeg: yawDeg, w: 0.80f, h: 1.44f, lit: (i % 3 == 0));
                AddBarredBasementWindow(limestoneGen, ironGen, glassGen,
                    new Vector3(conC.x, BaseY + 0.36f, conC.z) + n * faceDist, yawDeg: yawDeg, w: 0.74f, h: 0.50f);
            }

            // Creeping organic ivy tendrils hugging the conservatory brickwork
            AddIvyCluster(ivyGen, new Vector3(-49.65f, BaseY, 28.25f), 2.75f, seed: 1);
            AddIvyCluster(ivyGen, new Vector3(-48.75f, BaseY, 27.90f), 1.85f, seed: 2);
            AddIvyCluster(ivyGen, new Vector3(-47.60f, BaseY, 28.25f), 2.25f, seed: 3);
            AddIvyCluster(ivyGen, new Vector3(-51.60f, BaseY, 30.95f), 1.15f, seed: 4);

            // North Wing facade windows (visible from Miyama road, >= 1.5m inside NE fence!)
            AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen, new Vector3(-50.85f, BaseY + 3.55f, 35.44f), yawDeg: 0f, w: 0.78f, h: 1.30f, lit: true);
            AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen, new Vector3(-52.75f, BaseY + 3.55f, 35.44f), yawDeg: 0f, w: 0.78f, h: 1.30f, lit: false);
            AddMatouWindow(limestoneGen, timberGen, glassGen, amberGlowGen, new Vector3(-50.85f, BaseY + 1.65f, 35.44f), yawDeg: 0f, w: 0.78f, h: 1.24f, lit: false);
            AddBarredBasementWindow(limestoneGen, ironGen, glassGen, new Vector3(-50.85f, BaseY + 0.36f, 35.44f), yawDeg: 0f, w: 0.84f, h: 0.48f);
            AddBarredBasementWindow(limestoneGen, ironGen, glassGen, new Vector3(-52.75f, BaseY + 0.36f, 35.44f), yawDeg: 0f, w: 0.84f, h: 0.48f);
        }

        static void AddTallBrickChimney(MeshGen brickGen, MeshGen limestoneGen, Vector3 baseCenter, float wx, float wz, float height)
        {
            brickGen.AddBox(baseCenter + Vector3.up * (height * 0.5f), new Vector3(wx, height, wz));
            limestoneGen.AddBox(baseCenter + Vector3.up * (height - 0.45f), new Vector3(wx + 0.12f, 0.12f, wz + 0.12f));
            limestoneGen.AddBox(baseCenter + Vector3.up * (height + 0.06f), new Vector3(wx + 0.18f, 0.16f, wz + 0.18f));
        }

        static void AddPointedDormer(MeshGen brickGen, MeshGen limestoneGen, MeshGen roofGen, MeshGen timberGen,
            MeshGen glassGen, MeshGen glowGen, Vector3 basePos, float yawDeg, bool lit)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => basePos + rot * new Vector3(lx, ly, lz);

            float w = 0.96f, h = 0.96f, d = 1.15f;
            brickGen.AddBox(P(0f, h * 0.5f, 0f), new Vector3(w, h, d), yawDeg);
            // Square-aligned hipped pyramid roof (aligned cleanly to dormer walls, NOT rotated 45 degrees!)
            AddSquarePyramidRoof(roofGen, P(0f, h - 0.03f, 0.04f), w + 0.28f, d + 0.28f, 0.88f, yawDeg);
            AddMatouWindow(limestoneGen, timberGen, glassGen, glowGen,
                P(0f, h * 0.45f, d * 0.5f + 0.03f), yawDeg: yawDeg, w: 0.56f, h: 0.64f, lit: lit);
        }

        static void AddSquarePyramidRoof(MeshGen gen, Vector3 baseCenter, float widthX, float depthZ, float height, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            float hx = widthX * 0.5f, hz = depthZ * 0.5f;
            Vector3 fl = baseCenter + rot * new Vector3(-hx, 0f,  hz);
            Vector3 fr = baseCenter + rot * new Vector3( hx, 0f,  hz);
            Vector3 bl = baseCenter + rot * new Vector3(-hx, 0f, -hz);
            Vector3 br = baseCenter + rot * new Vector3( hx, 0f, -hz);
            Vector3 tip = baseCenter + Vector3.up * height;

            void Face(Vector3 a, Vector3 b)
            {
                Vector3 n = Vector3.Cross(b - a, tip - a).normalized;
                if (n.y < 0f) n = -n;
                gen.AddTri(a, b, tip, n);
            }
            Face(fl, fr);
            Face(fr, br);
            Face(br, bl);
            Face(bl, fl);
            gen.AddQuad(bl, fl, fr, br, Vector3.down);
        }

        static void AddMatouWindow(MeshGen limestoneGen, MeshGen timberGen, MeshGen darkGlassGen, MeshGen litGlowGen,
            Vector3 center, float yawDeg, float w, float h, bool lit)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            // Chunky pale limestone lintel + sill (signature Uroko-no-Ie high-contrast stone window headers!)
            limestoneGen.AddBox(P(0f, -h * 0.5f - 0.06f, 0.04f), new Vector3(w + 0.24f, 0.11f, 0.20f), yawDeg);
            limestoneGen.AddBox(P(0f,  h * 0.5f + 0.09f, 0.05f), new Vector3(w + 0.28f, 0.18f, 0.22f), yawDeg);

            foreach (float sx in new[] { -w * 0.5f, w * 0.5f })
                timberGen.AddBox(P(sx, 0f, 0.02f), new Vector3(0.075f, h + 0.04f, 0.10f), yawDeg);

            // Clean Victorian sash crossbars sitting cleanly outside the glass (+Z in window local space)
            timberGen.AddBox(P(0f, 0.02f, 0.035f), new Vector3(w, 0.048f, 0.065f), yawDeg);
            timberGen.AddBox(P(0f, 0f, 0.035f), new Vector3(0.042f, h, 0.065f), yawDeg);

            MeshGen paneGen = lit ? litGlowGen : darkGlassGen;
            paneGen.AddBox(P(0f, 0f, -0.01f), new Vector3(w - 0.06f, h - 0.06f, 0.04f), yawDeg);
        }

        static void AddBarredBasementWindow(MeshGen limestoneGen, MeshGen ironGen, MeshGen darkGlassGen,
            Vector3 center, float yawDeg, float w, float h)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 P(float lx, float ly, float lz) => center + rot * new Vector3(lx, ly, lz);

            limestoneGen.AddBox(P(0f, h * 0.5f + 0.05f, 0.04f), new Vector3(w + 0.16f, 0.10f, 0.16f), yawDeg);
            darkGlassGen.AddBox(P(0f, 0f, -0.01f), new Vector3(w, h, 0.04f), yawDeg);
            // Vertical iron prison bars across basement window
            int bars = 5;
            for (int i = 0; i < bars; i++)
            {
                float lx = Mathf.Lerp(-w * 0.42f, w * 0.42f, i / (float)(bars - 1));
                ironGen.AddBox(P(lx, 0f, 0.035f), new Vector3(0.026f, h, 0.03f), yawDeg);
            }
            ironGen.AddBox(P(0f, 0f, 0.035f), new Vector3(w, 0.026f, 0.03f), yawDeg);
        }

        static void AddIvyCluster(MeshGen ivyGen, Vector3 basePos, float maxHeight, int seed)
        {
            // Organic creeping vine made of overlapping rotated foliage puffs hugging the brick closely
            int puffs = Mathf.Max(6, Mathf.RoundToInt(maxHeight * 4.5f));
            for (int i = 0; i < puffs; i++)
            {
                float t = i / (float)(puffs - 1);
                float h1 = Mathf.Sin(seed * 13.7f + i * 2.3f);
                float h2 = Mathf.Cos(seed * 7.1f + i * 3.1f);
                float spread = (1f - t * 0.55f) * 0.28f;
                float sz = Mathf.Lerp(0.32f, 0.16f, t);
                Vector3 p = basePos + new Vector3(h1 * spread, 0.14f + t * (maxHeight - 0.20f), h2 * 0.08f);
                ivyGen.AddBox(p, new Vector3(sz * 1.15f, sz * 0.90f, sz * 0.65f),
                    yawDeg: h1 * 38f, tiltDegX: h2 * 24f, tiltDegZ: h1 * 28f);
            }
        }

        static void BuildCourtyardProps(MeshGen stoneGen, MeshGen ironGen, MeshGen timberGen, MeshGen lanternGlowGen)
        {
            // Weathered courtyard benches along the south/east border beds (leaving the ENTIRE lawn & gate drive wide open!)
            FuyukiDistrictUtils.BuildBench(stoneGen, timberGen, new Vector3(-48.60f, BaseY, 21.75f), yawDeg: 0f);
            FuyukiDistrictUtils.BuildBench(stoneGen, timberGen, new Vector3(-45.30f, BaseY, 24.40f), yawDeg: -90f);

            // Two gothic courtyard lantern posts flanking the walkway & lawn edge (clear of East Main Gate drive!)
            FuyukiDistrictUtils.BuildLanternPost(ironGen, lanternGlowGen, new Vector3(-52.75f, BaseY, 28.75f), compact: true);
            FuyukiDistrictUtils.BuildLanternPost(ironGen, lanternGlowGen, new Vector3(-46.45f, BaseY, 26.20f), compact: true);
        }

        static void UpdateMatouTrees()
        {
            var maplePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapleTreePrefabPath);
            if (maplePrefab == null) return;

            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                var old = root.transform.Find("MatouMansionTrees");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("MatouMansionTrees");
                group.transform.SetParent(root.transform, false);

                // Canonical golden-amber autumn garden trees framing the conservatory & inner courtyard (just like VN CG!)
                var spots = new (Vector3 pos, float yaw, float scale)[]
                {
                    (new Vector3(-50.10f, BaseY, 28.35f), 25f,  0.66f), // golden tree right beside the curved bay & conservatory!
                    (new Vector3(-46.50f, BaseY, 27.95f), 115f, 0.62f), // golden tree flanking the east side of conservatory!
                    (new Vector3(-51.80f, BaseY, 20.65f), 65f,  0.68f), // golden accent tree by south school wall bed
                };

                Color autumnGold = new Color(1.0f, 0.74f, 0.24f, 1f);
                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(maplePrefab, group.transform);
                    inst.name = $"MatouAutumnTree_{i:00}";
                    inst.transform.SetLocalPositionAndRotation(sp.pos, Quaternion.Euler(0f, sp.yaw, 0f));
                    inst.transform.localScale = Vector3.one * sp.scale;
                    if (inst.TryGetComponent<FuyukiTreeInstance>(out var tree))
                        tree.Tint = autumnGold;
                }

                PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AddOverheadGateArch(MeshGen ironGen, Vector2 a, Vector2 b, float springY, float archRise)
        {
            int segs = 10;
            Vector2 dir = (b - a).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1) / (float)segs;
                float s0 = Mathf.Sin(t0 * Mathf.PI), s1 = Mathf.Sin(t1 * Mathf.PI);
                Vector2 p0 = Vector2.Lerp(a, b, t0), p1 = Vector2.Lerp(a, b, t1);
                Vector3 bot0 = new Vector3(p0.x, springY + s0 * archRise, p0.y);
                Vector3 bot1 = new Vector3(p1.x, springY + s1 * archRise, p1.y);
                Vector3 top0 = bot0 + Vector3.up * 0.26f;
                Vector3 top1 = bot1 + Vector3.up * 0.26f;
                AddRod(ironGen, bot0, bot1, 0.035f, 6);
                AddRod(ironGen, top0, top1, 0.032f, 6);
                if (i > 0) AddRod(ironGen, bot0, top0, 0.020f, 6);
            }
            Vector2 mid = (a + b) * 0.5f;
            float peakY = springY + archRise + 0.26f;
            ironGen.AddBox(new Vector3(mid.x, peakY + 0.18f, mid.y), new Vector3(0.06f, 0.36f, 0.06f), yaw);
            ironGen.AddBox(new Vector3(mid.x, peakY + 0.22f, mid.y), new Vector3(0.05f, 0.05f, 0.32f), yaw);
        }

        static void AddWallWithIronFence(MeshGen plinthGen, MeshGen copingGen, MeshGen ironGen,
            Vector2 a, Vector2 b, float plinthTop, float fenceTop, float thickness)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.25f) return;

            plinthGen.AddWallSegment(a, b, SunkY, plinthTop, thickness);
            copingGen.AddCopingSegment(a, b, plinthTop, 0.06f, thickness + 0.07f, 0.02f);

            Vector2 dir = d / len;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            Vector2 mid = (a + b) * 0.5f;
            float railBotY = plinthTop + 0.14f;
            float railTopY = fenceTop - 0.14f;
            ironGen.AddBox(new Vector3(mid.x, railBotY, mid.y), new Vector3(0.05f, 0.045f, len), yaw);
            ironGen.AddBox(new Vector3(mid.x, railTopY, mid.y), new Vector3(0.05f, 0.045f, len), yaw);

            int bars = Mathf.Max(2, Mathf.FloorToInt(len / 0.22f));
            for (int i = 1; i < bars; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)bars);
                float h = fenceTop - plinthTop;
                ironGen.AddBox(new Vector3(p.x, plinthTop + h * 0.5f, p.y), new Vector3(0.028f, h, 0.028f), yaw);
                ironGen.AddTaperedCylinder(new Vector3(p.x, fenceTop, p.y), 0.024f, 0.002f, 0.09f, 4);
            }
        }

        static void AddIronGateLeaf(MeshGen ironGen, Vector2 hinge, Vector2 leafDir, float width, float yBot, float yTop)
        {
            Vector2 end = hinge + leafDir * width;
            Vector2 mid = (hinge + end) * 0.5f;
            float yaw = Mathf.Atan2(leafDir.x, leafDir.y) * Mathf.Rad2Deg;
            float h = yTop - yBot;

            ironGen.AddBox(new Vector3(mid.x, yBot + 0.05f, mid.y), new Vector3(0.055f, 0.06f, width), yaw);
            ironGen.AddBox(new Vector3(mid.x, yTop - 0.12f, mid.y), new Vector3(0.055f, 0.06f, width), yaw);
            ironGen.AddBox(new Vector3(mid.x, (yBot + yTop) * 0.5f, mid.y), new Vector3(0.045f, 0.05f, width), yaw);
            ironGen.AddBox(new Vector3(hinge.x, yBot + h * 0.5f, hinge.y), new Vector3(0.06f, h, 0.06f), yaw);
            ironGen.AddBox(new Vector3(end.x, yBot + h * 0.5f, end.y), new Vector3(0.06f, h + 0.18f, 0.06f), yaw);

            int bars = 5;
            for (int i = 1; i <= bars; i++)
            {
                float t = i / (float)(bars + 1);
                Vector2 p = Vector2.Lerp(hinge, end, t);
                float barTop = yTop + t * 0.18f;
                float bh = barTop - yBot;
                ironGen.AddBox(new Vector3(p.x, yBot + bh * 0.5f, p.y), new Vector3(0.028f, bh, 0.028f), yaw);
                ironGen.AddTaperedCylinder(new Vector3(p.x, barTop, p.y), 0.026f, 0.002f, 0.10f, 4);
            }
        }

        static void AddPierLantern(MeshGen ironGen, MeshGen glowGen, Vector3 basePos)
        {
            ironGen.AddBox(basePos + Vector3.up * 0.04f, new Vector3(0.24f, 0.08f, 0.24f));
            ironGen.AddBox(basePos + Vector3.up * 0.24f, new Vector3(0.06f, 0.36f, 0.06f));
            ironGen.AddBox(basePos + Vector3.up * 0.43f, new Vector3(0.26f, 0.05f, 0.26f));
            ironGen.AddBox(basePos + Vector3.up * 0.72f, new Vector3(0.30f, 0.06f, 0.30f));
            ironGen.AddTaperedCylinder(basePos + Vector3.up * 0.75f, 0.14f, 0.01f, 0.16f, 4);
            foreach (float sx in new[] { -0.10f, 0.10f })
            foreach (float sz in new[] { -0.10f, 0.10f })
                ironGen.AddBox(basePos + new Vector3(sx, 0.575f, sz), new Vector3(0.025f, 0.26f, 0.025f));
            glowGen.AddBox(basePos + Vector3.up * 0.575f, new Vector3(0.16f, 0.23f, 0.16f));
        }

        static void AddRod(MeshGen gen, Vector3 a, Vector3 b, float radius, int sides = 6)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Vector3 axis = d / len;
            Vector3 refVec = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 u = Vector3.Cross(axis, refVec).normalized * radius;
            Vector3 v = Vector3.Cross(axis, u).normalized * radius;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 o0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
                Vector3 o1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                Vector3 p00 = a + o0, p01 = a + o1;
                Vector3 p10 = b + o0, p11 = b + o1;
                Vector3 n = (o0 + o1).normalized;
                gen.AddQuad(p00, p10, p11, p01, n);
            }
        }
    }
}
