using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic procedural builder for the expanded full-scale playable 2-story Tsukihime Tohno Mansion
    /// (<c>ZonesExtra/mansion</c>, 115.20 × 79.36 m, <see cref="MapNavGrid.ZoneMansion"/>):
    /// 14+ interconnected rooms across 2 elevations, 5 staircases, 24 articulated swinging double doors
    /// (<see cref="TohnoMansionDoorController"/>), Grand Foyer &amp; 24-step staircase, West Parlor &amp; Sunroom Conservatory,
    /// SW Grand Ballroom with Concert Piano, East Banquet Hall &amp; Great Library, SE Servants' Hall &amp; Kohaku's Tatami Pavilion,
    /// NW Akiha Suites, NE Shiki Bedroom &amp; Guest Suite, South Forecourt, and North Rear Rose Garden with Marble Fountain.
    /// </summary>
    public static partial class FuyukiTohnoMansionBuilder
    {
        public const string ZonesExtraPrefabPath = FuyukiPaths.ZonesExtraPrefab;
        public const string MeshAssetPath = FuyukiPaths.MeshesDir + "/FuyukiTohnoMansion_meshes.asset";

        const string TexRoot = FuyukiPaths.TexturesDir + "/";
        const float S = WorldScale.MetersPerUnit;
        const float DoorHeight = 2.52f;

        struct MansionLightSpec
        {
            public string Name;
            public Vector3 Pos;
            public Color Color;
            public float Range;
            public float Intensity;
        }

        sealed class MansionMeshes
        {
            // 6 spatial chunks (NW, SW, C, N, NE, SE) so URP Forward's per-object point light limit illuminates every room cleanly.
            public readonly FuyukiMeshGen[] Plaster = NewChunkSet();
            public readonly FuyukiMeshGen[] Trim = NewChunkSet();
            public readonly FuyukiMeshGen[] Parquet = NewChunkSet();
            public readonly FuyukiMeshGen[] Mahogany = NewChunkSet();
            public readonly FuyukiMeshGen[] CarpetRed = NewChunkSet();

            public readonly FuyukiMeshGen MahoganyDark = new FuyukiMeshGen();
            public readonly FuyukiMeshGen CarpetGold = new FuyukiMeshGen();
            public readonly FuyukiMeshGen CurtainGreen = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Marble = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Brass = new FuyukiMeshGen();
            public readonly FuyukiMeshGen WindowGlass = new FuyukiMeshGen();
            public readonly FuyukiMeshGen DoorGlass = new FuyukiMeshGen();
            public readonly FuyukiMeshGen BulbGlow = new FuyukiMeshGen();
            public readonly FuyukiMeshGen SunPatch = new FuyukiMeshGen();
            public readonly FuyukiMeshGen CreamFabric = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Terracotta = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Foliage = new FuyukiMeshGen();
            public readonly FuyukiMeshGen FireEmber = new FuyukiMeshGen();
            public readonly FuyukiMeshGen BooksRed = new FuyukiMeshGen();
            public readonly FuyukiMeshGen BooksBlue = new FuyukiMeshGen();
            public readonly FuyukiMeshGen BooksGreen = new FuyukiMeshGen();
            public readonly FuyukiMeshGen PaintingCanvas = new FuyukiMeshGen();
            public readonly FuyukiMeshGen SlateSkirt = new FuyukiMeshGen();
            public readonly FuyukiMeshGen CheckeredMarble = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Tatami = new FuyukiMeshGen();
            public readonly FuyukiMeshGen GardenStone = new FuyukiMeshGen();
            public readonly FuyukiMeshGen GardenLawn = new FuyukiMeshGen();
            public readonly FuyukiMeshGen RoseBush = new FuyukiMeshGen();
            public readonly FuyukiMeshGen FountainWater = new FuyukiMeshGen();
            public readonly FuyukiMeshGen PianoBlack = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ShojiPaper = new FuyukiMeshGen();
            public readonly FuyukiMeshGen KitchenTile = new FuyukiMeshGen();
            public readonly FuyukiMeshGen Gravel = new FuyukiMeshGen();
            public readonly FuyukiMeshGen SlateRoof = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ForestFloor = new FuyukiMeshGen();
            public readonly FuyukiMeshGen WroughtIron = new FuyukiMeshGen();
            // Separate occluder-friendly meshes so each overhead/blocking element dither-fades independently.
            public readonly FuyukiMeshGen ChandelierBrass = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ChandelierBulbs = new FuyukiMeshGen();
            public readonly FuyukiMeshGen PorticoCanopyMarble = new FuyukiMeshGen();
            public readonly FuyukiMeshGen PorticoCanopyBrass = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ArchLintelWPlaster = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ArchLintelWWood = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ArchLintelEPlaster = new FuyukiMeshGen();
            public readonly FuyukiMeshGen ArchLintelEWood = new FuyukiMeshGen();
            // 5 horizontal interior cutaway walls as independent occluders (0=FoyerS, 1=WestS, 2=EastS, 3=WestN, 4=EastN).
            public readonly FuyukiMeshGen[] OccWallPlaster = NewArray(5);
            public readonly FuyukiMeshGen[] OccWallWood = NewArray(5);
            public readonly FuyukiMeshGen OccFoyerFrontTrim = new FuyukiMeshGen();
            public readonly FuyukiMeshGen OccFoyerFrontGlass = new FuyukiMeshGen();
            // 3 independent occluder bays for the towering North Grand Backdrop Wall (0=West, 1=Center Pediment, 2=East)
            // so heroes walking along the South promenade of the North Rose Garden stay 100% readable!
            public readonly FuyukiMeshGen[] OccNorthPlaster = NewArray(3);
            public readonly FuyukiMeshGen[] OccNorthTrim = NewArray(3);
            public readonly FuyukiMeshGen[] OccNorthGlass = NewArray(3);
            public readonly FuyukiMeshGen[] OccNorthWood = NewArray(3);
            public readonly FuyukiMeshGen[] OccNorthBrass = NewArray(3);
            public readonly FuyukiMeshGen[] OccNorthCurtain = NewArray(3);

            static FuyukiMeshGen[] NewChunkSet() => NewArray(6);

            static FuyukiMeshGen[] NewArray(int count)
            {
                var arr = new FuyukiMeshGen[count];
                for (int i = 0; i < arr.Length; i++) arr[i] = new FuyukiMeshGen();
                return arr;
            }

            // Sector index: 0=C (Foyer/Forecourt), 1=N (Rose Garden), 2=NW (West Mid+Upper), 3=SW (Ballroom), 4=NE (East Mid+Upper), 5=SE (Servants+Tatami)
            public static int Sector(float lx, float lz)
            {
                if (lx < -16.2f) return lz < -16.2f ? 3 : 2;
                if (lx > 16.2f) return lz < -16.2f ? 5 : 4;
                return lz > 16.2f ? 1 : 0;
            }

            public FuyukiMeshGen PlasterAt(float lx, float lz) => Plaster[Sector(lx, lz)];
            public FuyukiMeshGen TrimAt(float lx, float lz) => Trim[Sector(lx, lz)];
            public FuyukiMeshGen ParquetAt(float lx, float lz) => Parquet[Sector(lx, lz)];
            public FuyukiMeshGen MahoganyAt(float lx, float lz) => Mahogany[Sector(lx, lz)];
            public FuyukiMeshGen CarpetRedAt(float lx, float lz) => CarpetRed[Sector(lx, lz)];
        }

        [MenuItem("Fbt/Map/Rebuild Tohno Mansion")]
        public static void Rebuild()
        {
            if (!File.Exists(ZonesExtraPrefabPath))
            {
                Debug.LogError($"FuyukiTohnoMansionBuilder: missing {ZonesExtraPrefabPath}.");
                return;
            }

            var mats = BuildMansionMaterials();
            var m = new MansionMeshes();
            var lights = new List<MansionLightSpec>(32);

            float cx = MapNavGrid.MansionCenter.X * S; // 0 m
            float cz = MapNavGrid.MansionCenter.Y * S; // -240 m
            float y0 = MapNavGrid.MansionGroundHeight * S; // 2.56 m
            float y2 = MapNavGrid.MansionUpperHeight * S;  // 5.76 m (+3.20 m rise)

            BuildExteriorEstateGrounds(m, cx, cz, y0);
            BuildGrandFoyerAndMezzanine(m, cx, cz, y0, y2, lights);
            BuildCentralGrandStaircase(m, cx, cz, y0, y2);
            BuildGrandSideArchways(m, cx, cz, y0);
            BuildNorthGrandBackdropWall(m, cx, cz, y0, y2);
            BuildGrandChandelier(m, cx, cz, y2);
            BuildFoyerAlcoveFurniture(m, cx, cz, y0);

            BuildWestMidWings(m, cx, cz, y0, lights);
            BuildEastMidWings(m, cx, cz, y0, lights);
            BuildSouthWings(m, cx, cz, y0, lights);

            BuildSouthForecourt(m, cx, cz, y0, lights);
            BuildNorthRoseGarden(m, cx, cz, y0, lights);
            BuildUpperSuitesAndAllSecondaryStairs(m, cx, cz, y0, y2, lights);

            // Build reusable articulated swinging door leaf meshes (standard white 2.56m, wide white 3.20m, glazed garden French 3.20m, grand mahogany 3.84m).
            BuildDoorLeafMeshes(
                out var whiteStdTrim, out var whiteStdPanel, out var whiteStdBrass,
                out var whiteWideTrim, out var whiteWidePanel, out var whiteWideBrass,
                out var frenchTrim, out var frenchGlass, out var frenchBrass,
                out var grandWood, out var grandDark, out var grandBrass);

            var partsList = new List<(string name, Mesh mesh, Material mat, bool castShadows, bool isOccluder)>();
            string[] secNames = { "c", "n", "nw", "sw", "ne", "se" };
            for (int s = 0; s < 6; s++)
            {
                partsList.Add(($"m_mansion_plaster_{secNames[s]}", m.Plaster[s].ToMesh($"mansion_plaster_{secNames[s]}"), mats.Plaster, true, false));
                partsList.Add(($"m_mansion_trim_{secNames[s]}", m.Trim[s].ToMesh($"mansion_trim_{secNames[s]}"), mats.PlasterTrim, true, false));
                partsList.Add(($"m_mansion_parquet_{secNames[s]}", m.Parquet[s].ToMesh($"mansion_parquet_{secNames[s]}"), mats.Parquet, false, false));
                partsList.Add(($"m_mansion_mahogany_{secNames[s]}", m.Mahogany[s].ToMesh($"mansion_mahogany_{secNames[s]}"), mats.Mahogany, true, false));
                partsList.Add(($"m_mansion_carpet_red_{secNames[s]}", m.CarpetRed[s].ToMesh($"mansion_carpet_red_{secNames[s]}"), mats.CarpetRed, false, false));
            }
            partsList.Add(("m_mansion_mahogany_dark", m.MahoganyDark.ToMesh("mansion_mahogany_dark"), mats.MahoganyDark, true, false));
            partsList.Add(("m_mansion_carpet_gold", m.CarpetGold.ToMesh("mansion_carpet_gold"), mats.CarpetGold, false, false));
            partsList.Add(("m_mansion_curtains", m.CurtainGreen.ToMesh("mansion_curtains"), mats.CurtainGreen, true, false));
            partsList.Add(("m_mansion_marble", m.Marble.ToMesh("mansion_marble"), mats.Marble, true, false));
            partsList.Add(("m_mansion_brass", m.Brass.ToMesh("mansion_brass"), mats.Brass, true, false));
            partsList.Add(("m_mansion_window_glass", m.WindowGlass.ToMesh("mansion_window_glass"), mats.WindowGlass, false, false));
            partsList.Add(("m_mansion_door_glass", m.DoorGlass.ToMesh("mansion_door_glass"), mats.DoorGlass, false, false));
            partsList.Add(("m_mansion_bulbs", m.BulbGlow.ToMesh("mansion_bulbs"), mats.BulbGlow, false, false));
            partsList.Add(("m_mansion_sun_patch", m.SunPatch.ToMesh("mansion_sun_patch"), mats.SunPatch, false, false));
            partsList.Add(("m_mansion_cream_fabric", m.CreamFabric.ToMesh("mansion_cream_fabric"), mats.CreamFabric, true, false));
            partsList.Add(("m_mansion_terracotta", m.Terracotta.ToMesh("mansion_terracotta"), mats.Terracotta, true, false));
            partsList.Add(("m_mansion_foliage", m.Foliage.ToMesh("mansion_foliage"), mats.Foliage, true, false));
            partsList.Add(("m_mansion_fire_ember", m.FireEmber.ToMesh("mansion_fire_ember"), mats.FireEmber, false, false));
            partsList.Add(("m_mansion_books_red", m.BooksRed.ToMesh("mansion_books_red"), mats.BooksRed, true, false));
            partsList.Add(("m_mansion_books_blue", m.BooksBlue.ToMesh("mansion_books_blue"), mats.BooksBlue, true, false));
            partsList.Add(("m_mansion_books_green", m.BooksGreen.ToMesh("mansion_books_green"), mats.BooksGreen, true, false));
            partsList.Add(("m_mansion_paintings", m.PaintingCanvas.ToMesh("mansion_paintings"), mats.PaintingCanvas, false, false));
            partsList.Add(("m_mansion_slate_skirt", m.SlateSkirt.ToMesh("mansion_slate_skirt"), mats.SlateSkirt, false, false));
            partsList.Add(("m_mansion_checker_marble", m.CheckeredMarble.ToMesh("mansion_checker_marble"), mats.CheckeredMarble, false, false));
            partsList.Add(("m_mansion_tatami", m.Tatami.ToMesh("mansion_tatami"), mats.Tatami, false, false));
            partsList.Add(("m_mansion_garden_stone", m.GardenStone.ToMesh("mansion_garden_stone"), mats.GardenStone, false, false));
            partsList.Add(("m_mansion_garden_lawn", m.GardenLawn.ToMesh("mansion_garden_lawn"), mats.GardenLawn, false, false));
            partsList.Add(("m_mansion_rose_bush", m.RoseBush.ToMesh("mansion_rose_bush"), mats.RoseBush, true, false));
            partsList.Add(("m_mansion_fountain_water", m.FountainWater.ToMesh("mansion_fountain_water"), mats.FountainWater, false, false));
            partsList.Add(("m_mansion_piano_black", m.PianoBlack.ToMesh("mansion_piano_black"), mats.PianoBlack, true, false));
            partsList.Add(("m_mansion_shoji_paper", m.ShojiPaper.ToMesh("mansion_shoji_paper"), mats.ShojiPaper, false, false));
            partsList.Add(("m_mansion_kitchen_tile", m.KitchenTile.ToMesh("mansion_kitchen_tile"), mats.KitchenTile, false, false));
            partsList.Add(("m_mansion_gravel", m.Gravel.ToMesh("mansion_gravel"), mats.Gravel, false, false));
            partsList.Add(("m_mansion_slate_roof", m.SlateRoof.ToMesh("mansion_slate_roof"), mats.SlateRoof, true, false));
            partsList.Add(("m_mansion_forest_floor", m.ForestFloor.ToMesh("mansion_forest_floor"), mats.ForestFloor, false, false));
            partsList.Add(("m_mansion_wrought_iron", m.WroughtIron.ToMesh("mansion_wrought_iron"), mats.WroughtIron, true, false));
            // Independent dither-fading occluders: grand chandelier, entrance portico canopy, side archway lintels, South cutaway walls, and 3-bay North Backdrop wall.
            partsList.Add(("m_mansion_chandelier_brass", m.ChandelierBrass.ToMesh("mansion_chandelier_brass"), mats.Brass, false, true));
            partsList.Add(("m_mansion_chandelier_bulbs", m.ChandelierBulbs.ToMesh("mansion_chandelier_bulbs"), mats.BulbGlow, false, true));
            partsList.Add(("m_mansion_occ_portico_marble", m.PorticoCanopyMarble.ToMesh("mansion_occ_portico_marble"), mats.Marble, true, true));
            partsList.Add(("m_mansion_occ_portico_brass", m.PorticoCanopyBrass.ToMesh("mansion_occ_portico_brass"), mats.Brass, false, true));
            partsList.Add(("m_mansion_occ_arch_w_plaster", m.ArchLintelWPlaster.ToMesh("mansion_occ_arch_w_plaster"), mats.Plaster, true, true));
            partsList.Add(("m_mansion_occ_arch_w_wood", m.ArchLintelWWood.ToMesh("mansion_occ_arch_w_wood"), mats.MahoganyDark, true, true));
            partsList.Add(("m_mansion_occ_arch_e_plaster", m.ArchLintelEPlaster.ToMesh("mansion_occ_arch_e_plaster"), mats.Plaster, true, true));
            partsList.Add(("m_mansion_occ_arch_e_wood", m.ArchLintelEWood.ToMesh("mansion_occ_arch_e_wood"), mats.MahoganyDark, true, true));
            string[] occWallNames = { "foyer_s", "west_s", "east_s", "west_n", "east_n" };
            for (int w = 0; w < occWallNames.Length; w++)
            {
                partsList.Add(($"m_mansion_occ_wall_{occWallNames[w]}_plaster", m.OccWallPlaster[w].ToMesh($"mansion_occ_wall_{occWallNames[w]}_plaster"), mats.Plaster, true, true));
                partsList.Add(($"m_mansion_occ_wall_{occWallNames[w]}_wood", m.OccWallWood[w].ToMesh($"mansion_occ_wall_{occWallNames[w]}_wood"), mats.MahoganyDark, true, true));
            }
            partsList.Add(("m_mansion_occ_wall_foyer_s_trim", m.OccFoyerFrontTrim.ToMesh("mansion_occ_wall_foyer_s_trim"), mats.PlasterTrim, true, true));
            partsList.Add(("m_mansion_occ_wall_foyer_s_glass", m.OccFoyerFrontGlass.ToMesh("mansion_occ_wall_foyer_s_glass"), mats.WindowGlass, false, true));
            string[] northBayNames = { "w", "c", "e" };
            for (int b = 0; b < 3; b++)
            {
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_plaster", m.OccNorthPlaster[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_plaster"), mats.Plaster, true, true));
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_trim", m.OccNorthTrim[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_trim"), mats.PlasterTrim, true, true));
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_glass", m.OccNorthGlass[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_glass"), mats.WindowGlass, false, true));
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_wood", m.OccNorthWood[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_wood"), mats.MahoganyDark, true, true));
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_brass", m.OccNorthBrass[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_brass"), mats.Brass, false, true));
                partsList.Add(($"m_mansion_occ_north_{northBayNames[b]}_curtain", m.OccNorthCurtain[b].ToMesh($"mansion_occ_north_{northBayNames[b]}_curtain"), mats.CurtainGreen, true, true));
            }

            var forestChunks = BuildMansionForestChunks(cx, cz, y0, FuyukiMapOptimizer.GetOrCreatePaletteMaterial());

            var extraMeshesList = new List<Mesh>(12 + forestChunks.Count)
            {
                whiteStdTrim, whiteStdPanel, whiteStdBrass,
                whiteWideTrim, whiteWidePanel, whiteWideBrass,
                frenchTrim, frenchGlass, frenchBrass,
                grandWood, grandDark, grandBrass,
            };
            for (int i = 0; i < forestChunks.Count; i++)
                extraMeshesList.Add(forestChunks[i].Mesh);

            SaveMeshesAsset(partsList, extraMeshesList.ToArray());

            FuyukiDistrictUtils.EditPrefab(ZonesExtraPrefabPath, root =>
            {
                var existing = root.transform.Find(MapWorld.MansionZone);
                if (existing != null)
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);

                var mansionGo = new GameObject(MapWorld.MansionZone);
                mansionGo.transform.SetParent(root.transform, false);

                for (int i = 0; i < partsList.Count; i++)
                {
                    var p = partsList[i];
                    if (p.mesh == null || p.mesh.vertexCount == 0) continue;
                    var go = new GameObject(p.name);
                    go.transform.SetParent(mansionGo.transform, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = p.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = p.mat;
                    mr.shadowCastingMode = p.castShadows
                        ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;

                    if (p.isOccluder)
                    {
                        var role = go.AddComponent<MapSurfaceRole>();
                        role.Role = MapSurfaceKind.Ignored;
                        role.IsOccluder = true;
                    }
                }

                // Spawn all 24 articulated swinging double doors & bind TohnoMansionDoorController!
                var doorsRoot = new GameObject("MansionDoors");
                doorsRoot.transform.SetParent(mansionGo.transform, false);
                var doorBindings = new TohnoMansionDoorController.DoorBinding[MapNavGrid.MansionDoors.Length];
                for (int i = 0; i < MapNavGrid.MansionDoors.Length; i++)
                {
                    var d = MapNavGrid.MansionDoors[i];
                    float wx = cx + d.LocalX * S;
                    float wz = cz + d.LocalY * S;
                    float wy = d.ElevationY * S;
                    float halfW = d.Width * S * 0.5f;

                    Mesh leafMain, leafPanel, leafBrass;
                    Material matMain, matPanel;
                    if (d.IsGrandMahogany)
                    {
                        leafMain = grandWood; leafPanel = grandDark; leafBrass = grandBrass;
                        matMain = mats.Mahogany; matPanel = mats.MahoganyDark;
                    }
                    else if (d.Width >= 300f && d.LocalY > 2000f)
                    {
                        // Glazed French garden double doors leading into the North Rose Garden!
                        leafMain = frenchTrim; leafPanel = frenchGlass; leafBrass = frenchBrass;
                        matMain = mats.DoorIvory; matPanel = mats.WindowGlass;
                    }
                    else if (d.Width >= 300f)
                    {
                        leafMain = whiteWideTrim; leafPanel = whiteWidePanel; leafBrass = whiteWideBrass;
                        matMain = mats.DoorIvory; matPanel = mats.DoorPanelShadow;
                    }
                    else
                    {
                        leafMain = whiteStdTrim; leafPanel = whiteStdPanel; leafBrass = whiteStdBrass;
                        matMain = mats.DoorIvory; matPanel = mats.DoorPanelShadow;
                    }

                    Vector3 leftPos = d.AxisIsX ? new Vector3(wx, wy, wz - halfW) : new Vector3(wx - halfW, wy, wz);
                    Vector3 rightPos = d.AxisIsX ? new Vector3(wx, wy, wz + halfW) : new Vector3(wx + halfW, wy, wz);
                    float closedLeft = d.AxisIsX ? -90f : 0f;
                    float closedRight = d.AxisIsX ? 90f : 180f;

                    var leftPivot = CreateDoorLeafObject(doorsRoot.transform, $"Door_{i:00}_L", leftPos, closedLeft,
                        leafMain, matMain, leafPanel, matPanel, leafBrass, mats.Brass);
                    var rightPivot = CreateDoorLeafObject(doorsRoot.transform, $"Door_{i:00}_R", rightPos, closedRight,
                        leafMain, matMain, leafPanel, matPanel, leafBrass, mats.Brass);

                    doorBindings[i] = new TohnoMansionDoorController.DoorBinding
                    {
                        LeftPivot = leftPivot,
                        RightPivot = rightPivot,
                        WorldCenter = new Vector3(wx, wy, wz),
                        PassageAxis = d.AxisIsX ? Vector3.right : Vector3.forward,
                        ClosedYawLeft = closedLeft,
                        ClosedYawRight = closedRight,
                        LeftOpenDir = d.AxisIsX ? 1f : -1f,
                        TriggerRadius = d.IsGrandMahogany ? 5.4f : 4.4f,
                    };
                }

                var doorCtrl = mansionGo.AddComponent<TohnoMansionDoorController>();
                doorCtrl.Configure(doorBindings);

                // Baked real Fuyuki 3D estate & woodland forest chunks (_BAKED_CHUNK + opaque shadow proxies).
                if (forestChunks.Count > 0)
                {
                    var forestRoot = new GameObject("MansionForest");
                    forestRoot.transform.SetParent(mansionGo.transform, false);
                    for (int i = 0; i < forestChunks.Count; i++)
                    {
                        var fc = forestChunks[i];
                        var fgo = new GameObject(fc.Name);
                        fgo.transform.SetParent(forestRoot.transform, false);
                        fgo.AddComponent<MeshFilter>().sharedMesh = fc.Mesh;
                        var fmr = fgo.AddComponent<MeshRenderer>();
                        fmr.sharedMaterials = fc.Materials;
                        fmr.shadowCastingMode = fc.ShadowMode;
                        fmr.receiveShadows = fc.ReceiveShadows;
                        var role = fgo.AddComponent<MapSurfaceRole>();
                        role.Role = MapSurfaceKind.Ignored;
                        role.IsOccluder = false;
                    }
                }

                // Baked interior & courtyard point lights (cost 0 ms outside the mansion because ZonesExtra/mansion is inactive).
                for (int i = 0; i < lights.Count; i++)
                {
                    var ls = lights[i];
                    var lgo = new GameObject(ls.Name);
                    lgo.transform.SetParent(mansionGo.transform, false);
                    lgo.transform.localPosition = ls.Pos;
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = ls.Color;
                    l.range = ls.Range;
                    l.intensity = ls.Intensity;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.Auto;
                }
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"FuyukiTohnoMansionBuilder: rebuilt expanded 115.2×79.4 m ZonesExtra/mansion ({partsList.Count} static parts, {forestChunks.Count} forest chunks, {MapNavGrid.MansionDoors.Length} swinging doors, {lights.Count} lights).");
        }

        // =========================================================================
        // 1. COLOSSAL GRAND FOYER + U-SHAPED MEZZANINE
        // =========================================================================

        static void BuildGrandFoyerAndMezzanine(
            MansionMeshes m, float cx, float cz, float y0, float y2, List<MansionLightSpec> lights)
        {
            // --- Grand Entrance Foyer Parquet Floor (lx ∈ [-16.0, +16.0], lz ∈ [-21.12, +9.60]) ---
            m.Parquet[0].AddBox(new Vector3(cx, y0 - 0.14f, cz - 5.76f), new Vector3(32.80f, 0.28f, 31.20f));

            // Colossal deep burgundy velvet foyer carpet with refined inset antique-gold border + central woven medallion!
            AddInsetFramedCarpet(m.CarpetRed[0], m.CarpetGold, cx, cz, -11.20f, 11.20f, -20.10f, 0.90f, y0, outerRim: 0.28f, goldW: 0.13f);
            AddCarpetMedallion(m.CarpetGold, m.CarpetRed[0], new Vector3(cx, y0, cz - 9.60f), outerRadius: 3.40f);

            // Flanking rectangular carpets in the Left & Right ground bays beside the central grand staircase (Refs 2 & 3!).
            AddInsetFramedCarpet(m.CarpetRed[0], m.CarpetGold, cx, cz, -11.25f, -4.35f, 2.55f, 8.35f, y0, outerRim: 0.18f, goldW: 0.11f);
            AddInsetFramedCarpet(m.CarpetRed[0], m.CarpetGold, cx, cz, 4.35f, 11.25f, 2.55f, 8.35f, y0, outerRim: 0.18f, goldW: 0.11f);

            // Carpet runners cleanly butt-joined from the foyer carpet edge (±11.20 m) through the West & East Grand Side Archways!
            AddRunnerX(m.CarpetRed[0], m.CarpetGold, cx, cz, -16.80f, -11.20f, -10.88f, 3.20f, y0, borderW: 0.13f);
            AddRunnerX(m.CarpetRed[0], m.CarpetGold, cx, cz, 11.20f, 16.80f, -10.88f, 3.20f, y0, borderW: 0.13f);

            // Soft-feathered luminous afternoon window sunbeam cast diagonally across the deep burgundy foyer velvet (Ref 2 — clear of medallion & aligned to SE sun!).
            AddSunWindowPatch(m.SunPatch, cx + 5.75f, y0 + 0.022f, cz - 8.20f, totalW: 5.05f, totalD: 6.30f, skewX: -1.38f, yawDeg: -18f);

            // --- South Foyer Dividing Wall (lz = -21.44 m, cutaway height 3.25 m, independent occluder #0!) ---
            AddSegmentedWallX(m, cx, cz, -16.00f, 16.00f, -21.44f, y0, y0 + 3.25f, new[] { (0f, 3.84f) }, isGrandDoor: true, occWallIndex: 0);
            // Rich interior mahogany wainscot, classical pilasters & wall molding panels on foyer side of South Entrance wall (fades cleanly with wall #0!).
            for (int side = -1; side <= 1; side += 2)
            {
                m.OccWallWood[0].AddBox(new Vector3(cx + side * 7.10f, y0 + 0.56f, cz - 21.10f), new Vector3(10.00f, 1.12f, 0.06f));
                m.OccWallWood[0].AddBox(new Vector3(cx + side * 7.10f, y0 + 1.14f, cz - 21.08f), new Vector3(10.10f, 0.08f, 0.10f));
                m.OccFoyerFrontTrim.AddBox(new Vector3(cx + side * 4.90f, y0 + 2.16f, cz - 21.10f), new Vector3(0.32f, 2.02f, 0.12f));
                m.OccFoyerFrontTrim.AddBox(new Vector3(cx + side * 9.50f, y0 + 2.16f, cz - 21.10f), new Vector3(0.32f, 2.02f, 0.12f));
                m.OccFoyerFrontTrim.AddBox(new Vector3(cx + side * 7.20f, y0 + 2.16f, cz - 21.10f), new Vector3(3.10f, 1.48f, 0.06f));
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 3.15f, y0 + 2.15f, cz - 21.08f), Vector3.forward);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 9.50f, y0 + 2.22f, cz - 21.02f), Vector3.forward);
            }

            // --- 2nd Floor North Central Landing & U-Shaped Mezzanine Balconies (y2 = 5.76 m) ---
            m.Parquet[0].AddBox(new Vector3(cx, y2 - 0.14f, cz + 12.80f), new Vector3(32.40f, 0.28f, 6.60f));
            m.Parquet[0].AddBox(new Vector3(cx - 14.40f, y2 - 0.14f, cz + 1.92f), new Vector3(3.60f, 0.28f, 15.60f));
            m.Parquet[0].AddBox(new Vector3(cx + 14.40f, y2 - 0.14f, cz + 1.92f), new Vector3(3.60f, 0.28f, 15.60f));

            // Seamless, ZERO-OVERLAP burgundy-and-gold runners across the 32 m North Landing, stair landing & Mezzanine Galleries!
            // North Landing main horizontal band spans lz ∈ [11.65, 13.95] (center 12.80, width 2.30, border 0.13).
            float nlS = 11.65f, nlN = 13.95f, nlB = 0.13f;
            m.CarpetRed[0].AddBox(new Vector3(cx, y2 + 0.008f, cz + 12.80f), new Vector3(32.00f, 0.016f, (nlN - nlS) - nlB * 2f));
            m.CarpetGold.AddBox(new Vector3(cx, y2 + 0.008f, cz + nlN - nlB * 0.5f), new Vector3(32.00f, 0.016f, nlB));
            // Interrupt the south gold border cleanly where the Grand Staircase & Side Balcony runners connect!
            AddCarpetStripX(m.CarpetGold, cx, cz, -16.00f, -15.40f, nlS + nlB * 0.5f, nlB, y2);
            AddCarpetStripX(m.CarpetGold, cx, cz, -13.40f, -2.46f, nlS + nlB * 0.5f, nlB, y2);
            AddCarpetStripX(m.CarpetGold, cx, cz, 2.46f, 13.40f, nlS + nlB * 0.5f, nlB, y2);
            AddCarpetStripX(m.CarpetGold, cx, cz, 15.40f, 16.00f, nlS + nlB * 0.5f, nlB, y2);
            // Fill the 3 T-junction south-edge openings with seamless crimson velvet!
            AddCarpetStripX(m.CarpetRed[0], cx, cz, -2.33f, 2.33f, nlS + nlB * 0.5f, nlB, y2);
            AddCarpetStripX(m.CarpetRed[0], cx, cz, -15.27f, -13.53f, nlS + nlB * 0.5f, nlB, y2);
            AddCarpetStripX(m.CarpetRed[0], cx, cz, 13.53f, 15.27f, nlS + nlB * 0.5f, nlB, y2);
            // Central stair top apron (lz ∈ [9.60, 11.65], exact match to stair carpet width ±2.46 m).
            AddRunnerZ(m.CarpetRed[0], m.CarpetGold, cx, cz, 9.60f, nlS, 0f, 4.92f, y2, borderW: 0.13f);
            // West & East Side Mezzanine Gallery runners (lz ∈ [-5.20, 11.65], cleanly butt-joined to North Landing!).
            AddRunnerZ(m.CarpetRed[0], m.CarpetGold, cx, cz, -5.20f, nlS, -14.40f, 2.00f, y2, borderW: 0.13f);
            AddRunnerZ(m.CarpetRed[0], m.CarpetGold, cx, cz, -5.20f, nlS, 14.40f, 2.00f, y2, borderW: 0.13f);

            // --- Mezzanine Balustrades, Columns, Glazed Side Doors & Grand Hall <-> Wing Dividing Walls ---
            float railH = 0.94f;
            float northBalZ = 9.28f;
            float sideBalX = 12.48f;
            float balSouthZ = -5.76f;

            for (int side = -1; side <= 1; side += 2)
            {
                float sx = cx + side * sideBalX;
                float inward = -side;

                // North balcony overhang fascia & turned balustrade between curved stair flare (±4.22 m) and side balcony (±12.48 m).
                float xIn = cx + side * 4.22f;
                float xMid = (xIn + sx) * 0.5f;
                float spanX = Mathf.Abs(sx - xIn);
                m.MahoganyDark.AddBox(new Vector3(xMid, y2 - 0.24f, cz + northBalZ), new Vector3(spanX + 0.36f, 0.44f, 0.40f));
                m.Mahogany[0].AddBox(new Vector3(xMid, y2 - 0.46f, cz + northBalZ), new Vector3(spanX + 0.44f, 0.09f, 0.48f));
                m.Plaster[0].AddBox(new Vector3(xMid, y2 - 0.34f, cz + 12.64f), new Vector3(spanX + 0.32f, 0.16f, 6.72f));

                AddHorizontalBalustrade(m.MahoganyDark, m.Mahogany[0], m.Brass,
                    new Vector3(xIn, y2, cz + northBalZ),
                    new Vector3(sx, y2, cz + northBalZ),
                    railH, placeStartPost: false, placeEndPost: true);

                // Classical columns supporting the North balcony cleanly FLANKING the lower bay windows (±4.85 & ±10.75, NEVER blocking glass at ±7.80!).
                AddClassicalColumn(m.Trim[0], m.MahoganyDark, m.Brass,
                    new Vector3(cx + side * 4.85f, y0, cz + northBalZ), y2 - y0 - 0.44f, radius: 0.12f);
                AddClassicalColumn(m.Trim[0], m.MahoganyDark, m.Brass,
                    new Vector3(cx + side * 10.75f, y0, cz + northBalZ), y2 - y0 - 0.44f, radius: 0.12f);

                // Side Mezzanine Balcony fascia & balustrade running South from +9.28 m to -5.76 m (15.04 m!).
                float zMid = (northBalZ + balSouthZ) * 0.5f;
                float spanZ = northBalZ - balSouthZ;
                m.MahoganyDark.AddBox(new Vector3(sx, y2 - 0.24f, cz + zMid), new Vector3(0.40f, 0.44f, spanZ + 0.36f));
                m.Mahogany[0].AddBox(new Vector3(sx, y2 - 0.46f, cz + zMid), new Vector3(0.48f, 0.09f, spanZ + 0.44f));

                AddHorizontalBalustrade(m.MahoganyDark, m.Mahogany[0], m.Brass,
                    new Vector3(sx, y2, cz + northBalZ),
                    new Vector3(sx, y2, cz + balSouthZ),
                    railH, placeStartPost: false, placeEndPost: true);
                AddHorizontalBalustrade(m.MahoganyDark, m.Mahogany[0], m.Brass,
                    new Vector3(sx, y2, cz + balSouthZ),
                    new Vector3(cx + side * 16.00f, y2, cz + balSouthZ),
                    railH, placeStartPost: false, placeEndPost: true);

                // Subtle brass globe balustrade lamps along the 2nd-floor side rail (NO floating sky beams obstructing the 55° camera!).
                float[] lampZs = { -5.76f, -0.75f, 4.25f, 9.28f };
                for (int c = 0; c < lampZs.Length; c++)
                {
                    Vector3 postTop = new Vector3(sx, y2 + railH + 0.14f, cz + lampZs[c]);
                    m.Brass.AddTaperedCylinder(postTop, 0.075f, 0.04f, 0.24f, 8);
                    AddGlobe(m.BulbGlow, postTop + Vector3.up * 0.32f, 0.105f);
                }

                // Ground-floor dark mahogany glazed French-door wall beneath the West & East Mezzanine Balconies (6 bays per side!).
                float wallCenterX = cx + side * 12.74f;
                float faceX = cx + side * 12.42f;
                m.MahoganyDark.AddBox(new Vector3(wallCenterX, y0 + (y2 - y0) * 0.5f - 0.15f, cz + zMid),
                    new Vector3(0.36f, y2 - y0 - 0.30f, spanZ + 0.10f));
                for (int b = 0; b < 6; b++)
                {
                    float bz = cz - 4.40f + b * 2.48f;
                    AddGlazedMahoganyDoorBay(m.Mahogany[0], m.MahoganyDark, m.DoorGlass, m.Brass,
                        faceX, y0, bz, inward, bayWidth: 1.96f, bayHeight: 2.60f);
                }
                for (int sc = 0; sc < 7; sc++)
                {
                    float scz = cz - 5.64f + sc * 2.48f;
                    AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(faceX + inward * 0.12f, y0 + 2.06f, scz), new Vector3(inward, 0f, 0f));
                }

                // Refined Grand Hall <-> Wing Architectural Piers & Dividing Wall (NO 4.5m-thick ugly brown bunker slabs!):
                // - Pier supporting balcony south end (-7.68..-5.76 m): cleanly framed plaster pier rising to y2 with wainscot & sconces.
                // - South foyer corner architectural alcove wall (-21.12..-14.08 m): refined cutaway height 3.25 m with wainscoting, framed paintings & urn niches!
                float divX = side * 16.32f;
                // Pier between balcony south edge (-5.76) and archway north jamb (-7.68): topped with rich dark mahogany cutaway cap!
                m.Plaster[0].AddBox(new Vector3(cx + side * 14.40f, (y0 + y2) * 0.5f, cz - 6.72f), new Vector3(4.24f, y2 - y0, 1.92f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 14.40f, y2 + 0.05f, cz - 6.72f), new Vector3(4.40f, 0.10f, 2.04f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 12.26f, y0 + 0.56f, cz - 6.72f), new Vector3(0.08f, 1.12f, 1.88f));
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 12.22f, y0 + 2.15f, cz - 6.72f), new Vector3(inward, 0f, 0f));

                // South foyer corner wall blocks (-21.12..-14.08 m): refined 3.25 m cutaway height capped with sleek mahogany trim!
                float cornerH = 3.25f;
                m.Plaster[0].AddBox(new Vector3(cx + side * 14.40f, y0 + cornerH * 0.5f, cz - 17.60f), new Vector3(4.24f, cornerH, 7.04f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 14.40f, y0 + cornerH + 0.05f, cz - 17.60f), new Vector3(4.36f, 0.10f, 7.14f));
                m.MahoganyDark.AddBox(new Vector3(cx + side * 12.26f, y0 + 0.56f, cz - 17.60f), new Vector3(0.08f, 1.12f, 6.96f));
                m.Mahogany[0].AddBox(new Vector3(cx + side * 12.24f, y0 + 1.14f, cz - 17.60f), new Vector3(0.12f, 0.08f, 7.00f));
                AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + side * 12.24f, y0 + 2.18f, cz - 17.60f), new Vector3(inward, 0f, 0f), 2.30f, 1.30f);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 12.22f, y0 + 2.18f, cz - 15.60f), new Vector3(inward, 0f, 0f));
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(cx + side * 12.22f, y0 + 2.18f, cz - 19.60f), new Vector3(inward, 0f, 0f));
                // Decorative classical marble urn standing on the foyer-side corner ledge beside the entrance!
                Vector3 foyerCorner = new Vector3(cx + side * 11.75f, y0, cz - 20.55f);
                m.Marble.AddBox(foyerCorner + Vector3.up * 0.42f, new Vector3(0.62f, 0.84f, 0.62f));
                AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, foyerCorner + Vector3.up * 0.84f);

                // Upper dividing wall from lz = -5.76 m to +16.00 m with SWINGING DOUBLE DOOR at lz = +12.80 m (width 2.56 m), refined cutaway height y2 + 3.05 m!
                AddSegmentedWallZ(m, cx, cz, divX, -5.76f, 16.00f, y0, y2 + 3.05f,
                    new[] { (12.80f, 2.56f) }, doorBaseY: y2);

                // Framed oil paintings & sconces adorning the 2nd-floor balcony gallery wall.
                float[] artZs = { -3.0f, 0.6f, 4.2f, 7.8f };
                for (int a = 0; a < artZs.Length; a++)
                    AddFramedPainting(m.Brass, m.PaintingCanvas, new Vector3(cx + divX + inward * 0.32f, y2 + 1.55f, cz + artZs[a]), new Vector3(inward, 0f, 0f), 1.55f, 1.05f);
                // Ornate Grandfather Clock standing prominently on the 2F North Landing (matching Ref 4!).
                AddGrandfatherClock(m.Mahogany[0], m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx + side * 9.65f, y2, cz + 15.55f));
            }

            // Grand Hall Interior Lighting
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_chandelier_low", Pos = new Vector3(cx, y2 + 1.40f, cz + 2.80f), Color = new Color(1.00f, 0.87f, 0.66f), Range = 24.0f, Intensity = 24.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_chandelier_high", Pos = new Vector3(cx, y2 + 3.60f, cz + 5.20f), Color = new Color(1.00f, 0.90f, 0.72f), Range = 22.0f, Intensity = 18.0f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_north_daylight", Pos = new Vector3(cx, y2 + 2.80f, cz + 12.20f), Color = new Color(0.84f, 0.91f, 1.00f), Range = 19.0f, Intensity = 8.5f });
            lights.Add(new MansionLightSpec { Name = "m_mansion_light_foyer_south", Pos = new Vector3(cx, y0 + 5.20f, cz - 11.50f), Color = new Color(1.00f, 0.94f, 0.82f), Range = 24.0f, Intensity = 18.0f });
            for (int side = -1; side <= 1; side += 2)
                lights.Add(new MansionLightSpec { Name = side < 0 ? "m_mansion_light_foyer_w" : "m_mansion_light_foyer_e", Pos = new Vector3(cx + side * 9.20f, y0 + 3.10f, cz + 3.60f), Color = new Color(1.00f, 0.84f, 0.58f), Range = 14.0f, Intensity = 9.5f });
        }

        // =========================================================================
        // 2. MONUMENTAL 24-STEP CENTRAL GRAND STAIRCASE (6.40 m WIDE, 7.68 m RUN)
        // =========================================================================

        static void BuildCentralGrandStaircase(MansionMeshes m, float cx, float cz, float y0, float y2)
        {
            const int Steps = 24;
            float zStart = 1.92f;
            float zEnd = 9.60f;
            float run = zEnd - zStart; // 7.68 m
            float rise = y2 - y0;      // 3.20 m
            float stepD = run / Steps; // 0.32 m
            float stepH = rise / Steps;// 0.1333 m
            float halfW = 3.20f;       // 6.40 m wide!

            const float rRedHalf = 2.08f;
            const float rGoldOut = 2.46f;
            const float thick = 0.015f;

            for (int i = 0; i < Steps; i++)
            {
                float z0 = zStart + i * stepD;
                float z1 = z0 + stepD;
                float yt = y0 + (i + 1) * stepH;
                float yb = y0 + i * stepH;

                m.Mahogany[0].AddBox(new Vector3(cx, (y0 + yt) * 0.5f, cz + (z0 + z1) * 0.5f), new Vector3(halfW * 2f + 0.08f, yt - y0, stepD + 0.01f));
                m.MahoganyDark.AddBox(new Vector3(cx, yt - 0.018f, cz + z0 - 0.012f), new Vector3(halfW * 2f + 0.06f, 0.036f, 0.034f));

                m.CarpetRed[0].AddBox(new Vector3(cx, yt + thick * 0.5f, cz + (z0 + z1) * 0.5f), new Vector3(rRedHalf * 2f, thick, stepD + 0.018f));
                m.CarpetRed[0].AddBox(new Vector3(cx, (yb + yt) * 0.5f, cz + z0 - thick * 0.5f - 0.008f), new Vector3(rRedHalf * 2f, stepH + thick, thick));

                float goldW = rGoldOut - rRedHalf;
                float goldMid = (rRedHalf + rGoldOut) * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float gx = cx + side * goldMid;
                    m.CarpetGold.AddBox(new Vector3(gx, yt + thick * 0.5f, cz + (z0 + z1) * 0.5f), new Vector3(goldW, thick, stepD + 0.018f));
                    m.CarpetGold.AddBox(new Vector3(gx, (yb + yt) * 0.5f, cz + z0 - thick * 0.5f - 0.008f), new Vector3(goldW, stepH + thick, thick));
                }

                // Polished brass stair carpet rod on every step!
                m.Brass.AddHorizontalCylinderX(new Vector3(cx, yb + 0.022f, cz + z0 - 0.020f), radius: 0.016f, lengthX: rGoldOut * 2f + 0.18f, sides: 8);
                for (int side = -1; side <= 1; side += 2)
                    m.Brass.AddBox(new Vector3(cx + side * (rGoldOut + 0.105f), yb + 0.024f, cz + z0 - 0.020f), new Vector3(0.048f, 0.046f, 0.046f));
            }

            float railX = 3.40f;
            float railH = 0.94f;
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = cx + side * railX;
                m.MahoganyDark.AddSlopedSpandrel(new Vector2(sx, cz + zStart), new Vector2(sx, cz + zEnd),
                    yBot: y0, yTop0: y0 + 0.14f, yTop1: y2 + 0.08f, width: 0.36f, copingGen: m.Mahogany[0], copeH: 0.055f, copeOverhang: 0.025f);
                // Recessed carved mahogany under-stair wainscot trim along the outer stair stringer cheeks!
                for (int p = 0; p < 3; p++)
                {
                    float pz = cz + Mathf.Lerp(zStart + 2.2f, zEnd - 0.85f, p / 2f);
                    float maxH = Mathf.Lerp(0.85f, 2.35f, p / 2f);
                    m.Mahogany[0].AddBox(new Vector3(sx + side * 0.19f, y0 + maxH * 0.5f + 0.10f, pz), new Vector3(0.04f, maxH * 0.72f, 1.25f));
                }
                AddNewelPost(m.MahoganyDark, m.Mahogany[0], m.Brass, new Vector3(sx, y0, cz + zStart - 0.06f), height: 1.28f, width: 0.42f);

                const int StairBalusters = 24;
                for (int k = 1; k <= StairBalusters; k++)
                {
                    float t = k / (float)(StairBalusters + 1);
                    float bz = Mathf.Lerp(zStart + 0.12f, zEnd - 0.45f, t);
                    float by = Mathf.Lerp(y0 + 0.18f, y2 - 0.04f, t);
                    AddTurnedBaluster(m.Mahogany[0], new Vector3(sx, by, cz + bz), railH - 0.08f);
                }

                Vector3 railBot = new Vector3(sx, y0 + 0.18f + railH, cz + zStart + 0.06f);
                float flareZ0 = zEnd - 1.18f; // Sweeps gracefully across the top ~1.18 m into the North Balcony rail (Refs 2 & 3!).
                float flareY0 = Mathf.Lerp(y0 + 0.18f, y2, (flareZ0 - zStart) / (zEnd - zStart));
                Vector3 railKnee = new Vector3(sx, flareY0 + railH, cz + flareZ0);
                AddProfiledHandrailSegment(m.MahoganyDark, m.Mahogany[0], railBot, railKnee, width: 0.16f, height: 0.095f);

                // Sweeping 10-segment quarter-circle handrail flare + curved mahogany fascia skirt matching Ref 2 & Ref 3!
                const int CurveSegs = 10;
                Vector3 prev = railKnee;
                Vector3 prevFascia = new Vector3(sx, flareY0 - 0.22f, cz + flareZ0);
                for (int c = 1; c <= CurveSegs; c++)
                {
                    float u = c / (float)CurveSegs;
                    float ang = u * Mathf.PI * 0.5f;
                    float px = cx + side * (railX + 0.86f * (1f - Mathf.Cos(ang)));
                    float pz = cz + flareZ0 + (9.28f - flareZ0) * Mathf.Sin(ang);
                    float py = Mathf.Lerp(flareY0, y2, Mathf.SmoothStep(0f, 1f, u));
                    Vector3 cur = new Vector3(px, py + railH, pz);
                    Vector3 curFascia = new Vector3(px, py - 0.22f, pz);
                    AddProfiledHandrailSegment(m.MahoganyDark, m.Mahogany[0], prev, cur, width: 0.16f, height: 0.095f);
                    AddProfiledHandrailSegment(m.MahoganyDark, m.Mahogany[0], prevFascia, curFascia, width: 0.36f, height: 0.42f);
                    if (c < CurveSegs) AddTurnedBaluster(m.Mahogany[0], new Vector3(px, py, pz), railH - 0.04f);
                    prev = cur;
                    prevFascia = curFascia;
                }
            }
        }

        // =========================================================================
        // 3. MONUMENTAL 6.40 m GRAND SIDE ARCHWAYS (FOYER <-> WEST PARLOR / EAST DINING)
        // =========================================================================

        static void BuildGrandSideArchways(MansionMeshes m, float cx, float cz, float y0)
        {
            float archMidZ = -10.88f; // spans -14.08..-7.68 m (6.40 m wide!)
            float halfOpen = 3.04f;
            float springY = y0 + 2.30f;
            float archRise = 1.25f;

            for (int side = -1; side <= 1; side += 2)
            {
                var occPlaster = side < 0 ? m.ArchLintelWPlaster : m.ArchLintelEPlaster;
                var occWood = side < 0 ? m.ArchLintelWWood : m.ArchLintelEWood;

                // Two refined slender archway portals (Foyer face ±12.38 m & Wing face ±16.42 m) instead of a 4.5 m solid concrete bunker!
                float[] portalXs = { cx + side * 12.38f, cx + side * 16.42f };
                float portalThick = 0.56f;
                const int ArchSegs = 16;

                for (int p = 0; p < portalXs.Length; p++)
                {
                    float px = portalXs[p];
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float pz = cz + archMidZ + s * (halfOpen + 0.16f);
                        m.MahoganyDark.AddBox(new Vector3(px, y0 + 1.18f, pz), new Vector3(portalThick, 2.36f, 0.34f));
                        m.Mahogany[0].AddBox(new Vector3(px, springY, pz), new Vector3(portalThick + 0.10f, 0.14f, 0.42f));
                        m.Brass.AddBox(new Vector3(px, springY + 0.09f, pz), new Vector3(portalThick + 0.06f, 0.05f, 0.38f));
                    }

                    // Sculpted mahogany arch ring & brass keystone (in occluder mesh so walking under the arch stays 100% readable!).
                    for (int k = 0; k < ArchSegs; k++)
                    {
                        float a0 = k * Mathf.PI / ArchSegs;
                        float a1 = (k + 1) * Mathf.PI / ArchSegs;
                        float z0 = cz + archMidZ - Mathf.Cos(a0) * halfOpen;
                        float z1 = cz + archMidZ - Mathf.Cos(a1) * halfOpen;
                        float ay0 = springY + Mathf.Sin(a0) * archRise;
                        float ay1 = springY + Mathf.Sin(a1) * archRise;
                        float zMid = (z0 + z1) * 0.5f;
                        float yMid = (ay0 + ay1) * 0.5f;
                        float segLen = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (ay1 - ay0) * (ay1 - ay0)) + 0.06f;
                        float tiltX = -Mathf.Atan2(ay1 - ay0, z1 - z0) * Mathf.Rad2Deg;

                        occWood.AddBox(new Vector3(px, yMid + 0.08f, zMid), new Vector3(portalThick + 0.08f, 0.22f, segLen), yawDeg: 0f, tiltDegX: tiltX);
                        float spTop = springY + archRise + 0.38f;
                        float spBot = Mathf.Max(ay0, ay1) + 0.12f;
                        if (spTop - spBot > 0.04f)
                            occPlaster.AddBox(new Vector3(px, (spBot + spTop) * 0.5f, zMid),
                                new Vector3(portalThick - 0.04f, spTop - spBot + 0.06f, Mathf.Abs(z1 - z0) + 0.08f));
                    }
                    // Crown trim & brass keystone atop each slender arch portal.
                    occWood.AddBox(new Vector3(px, springY + archRise + 0.44f, cz + archMidZ), new Vector3(portalThick + 0.14f, 0.12f, halfOpen * 2f + 0.72f));
                    m.Brass.AddBox(new Vector3(px, springY + archRise + 0.14f, cz + archMidZ), new Vector3(portalThick + 0.14f, 0.18f, 0.18f));
                }
                // Delicate coffered mahogany tie-beams uniting the parallel archway portals cleanly (dither-fades with the arch!).
                float tieY = springY + archRise + 0.34f;
                for (int tb = -1; tb <= 1; tb++)
                    occWood.AddBox(new Vector3(cx + side * 14.40f, tieY, cz + archMidZ + tb * 2.15f), new Vector3(3.60f, 0.16f, 0.24f));

                // Refined open-top vestibule sides with folded-open white paneled double doors lining both archway reveals (Ref 2!).
                float doorX = cx + side * 14.40f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float dz = cz + archMidZ + s * (halfOpen - 0.05f);
                    m.Trim[0].AddBox(new Vector3(doorX, y0 + 1.24f, dz), new Vector3(3.40f, 2.48f, 0.10f));
                    m.Plaster[0].AddBox(new Vector3(doorX - 0.78f, y0 + 1.72f, dz - s * 0.055f), new Vector3(1.22f, 0.96f, 0.03f));
                    m.Plaster[0].AddBox(new Vector3(doorX + 0.78f, y0 + 1.72f, dz - s * 0.055f), new Vector3(1.22f, 0.96f, 0.03f));
                    m.Plaster[0].AddBox(new Vector3(doorX - 0.78f, y0 + 0.66f, dz - s * 0.055f), new Vector3(1.22f, 0.68f, 0.03f));
                    m.Plaster[0].AddBox(new Vector3(doorX + 0.78f, y0 + 0.66f, dz - s * 0.055f), new Vector3(1.22f, 0.68f, 0.03f));
                    m.Brass.AddBox(new Vector3(doorX, y0 + 1.06f, dz - s * 0.07f), new Vector3(0.08f, 0.18f, 0.05f));
                }
            }
        }

        // =========================================================================
        // 4. TOWERING NORTH GRAND BACKDROP WALL, CENTRAL ARCHED LUNETTE & BAROQUE PEDIMENT
        // =========================================================================

        static void BuildNorthGrandBackdropWall(MansionMeshes m, float cx, float cz, float y0, float y2)
        {
            // Spans lx ∈ [-19.20, +19.20] at lz = +16.32 m (separates Grand Hall 2F Landing from North Rose Garden!).
            // Built in 3 independent IsOccluder bays (0=West, 1=Center Pediment, 2=East) so heroes walking behind it
            // along the South promenade of the North Rose Garden stay 100% visible via dither-fade, while Foyer view stays 100% solid!
            float northZ = cz + 16.32f;
            float faceZ = cz + 16.00f;
            float sideTopY = y2 + 3.88f;

            // Flanking side wall bays (-19.20..-4.30 -> bay 0, +4.30..+19.20 -> bay 2).
            for (int side = -1; side <= 1; side += 2)
            {
                int bay = side < 0 ? 0 : 2;
                float midX = cx + side * 11.75f;
                m.OccNorthPlaster[bay].AddBox(new Vector3(midX, (y0 + sideTopY) * 0.5f, northZ), new Vector3(14.90f, sideTopY - y0, 0.64f));
                m.OccNorthTrim[bay].AddBox(new Vector3(midX, sideTopY + 0.08f, northZ), new Vector3(15.10f, 0.22f, 0.96f));
                m.OccNorthWood[bay].AddBox(new Vector3(midX, sideTopY + 0.21f, northZ), new Vector3(15.18f, 0.08f, 1.02f));
                m.OccNorthWood[bay].AddBox(new Vector3(midX, y2 + 0.10f, faceZ - 0.03f), new Vector3(14.90f, 0.20f, 0.08f));
                m.OccNorthTrim[bay].AddBox(new Vector3(midX, y2 + 3.74f, faceZ - 0.10f), new Vector3(15.00f, 0.26f, 0.26f));
                m.OccNorthTrim[bay].AddBox(new Vector3(midX, y2 - 0.04f, northZ + 0.36f), new Vector3(14.90f, 0.24f, 0.18f));
            }
            // Central grand wall bay (-4.30..+4.30 -> bay 1) rising cleanly above the arched lunette window!
            float centerWallTop = y2 + 6.72f;
            m.OccNorthPlaster[1].AddBox(new Vector3(cx, (y0 + centerWallTop) * 0.5f, northZ), new Vector3(8.60f, centerWallTop - y0, 0.64f));
            m.OccNorthTrim[1].AddBox(new Vector3(cx, centerWallTop + 0.08f, northZ), new Vector3(9.10f, 0.26f, 1.04f));
            m.OccNorthWood[1].AddBox(new Vector3(cx, y2 + 0.10f, faceZ - 0.03f), new Vector3(8.60f, 0.20f, 0.08f));
            m.OccNorthTrim[1].AddBox(new Vector3(cx, y2 + 3.74f, faceZ - 0.10f), new Vector3(8.80f, 0.26f, 0.26f));
            m.OccNorthTrim[1].AddBox(new Vector3(cx, y2 - 0.04f, northZ + 0.36f), new Vector3(8.60f, 0.24f, 0.18f));
            // Classical Baroque triangular pediment crown above the central arched lunette (matching Ref 1 & Ref 2!).
            for (int side = -1; side <= 1; side += 2)
            {
                float slopeLen = 4.95f;
                float tiltZ = -side * 17.5f;
                m.OccNorthTrim[1].AddBox(new Vector3(cx + side * 2.28f, centerWallTop + 0.88f, northZ), new Vector3(slopeLen, 0.28f, 1.08f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: tiltZ);
                m.OccNorthPlaster[1].AddBox(new Vector3(cx + side * 1.50f, centerWallTop + 0.54f, northZ), new Vector3(3.20f, 0.72f, 0.62f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: tiltZ * 0.55f);
            }
            m.OccNorthBrass[1].AddBox(new Vector3(cx, centerWallTop + 0.72f, faceZ - 0.14f), new Vector3(0.68f, 0.68f, 0.12f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);
            m.OccNorthBrass[1].AddBox(new Vector3(cx, centerWallTop + 0.72f, northZ + 0.36f), new Vector3(0.68f, 0.68f, 0.12f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: 45f);

            // Grand Central Multi-Pane Window + Semicircular Arched Lunette with shallow Baroque arch reveal (bay 1).
            float winW = 5.40f;
            float winBot = y2 + 0.78f;
            float winTop = y2 + 3.58f;
            m.OccNorthTrim[1].AddBox(new Vector3(cx, y2 + 0.42f, faceZ - 0.05f), new Vector3(winW + 0.40f, 0.74f, 0.10f));
            for (int p = -2; p <= 2; p++)
                m.OccNorthPlaster[1].AddBox(new Vector3(cx + p * 1.00f, y2 + 0.42f, faceZ - 0.105f), new Vector3(0.78f, 0.48f, 0.03f));

            AddMultiPaneWindow(m.OccNorthTrim[1], m.OccNorthGlass[1], new Vector3(cx, (winBot + winTop) * 0.5f, faceZ - 0.02f), Vector3.back, winW, winTop - winBot, cols: 10, rows: 6);
            AddArchedLunetteWindow(m.OccNorthTrim[1], m.OccNorthGlass[1], new Vector3(cx, y2 + 3.92f, faceZ - 0.04f), radius: 2.52f);

            const int ArchHoodSegs = 14;
            float hoodR = 3.10f;
            float hoodCY = y2 + 3.90f;
            for (int v = 0; v < ArchHoodSegs; v++)
            {
                float a0 = v * Mathf.PI / ArchHoodSegs;
                float a1 = (v + 1) * Mathf.PI / ArchHoodSegs;
                float x0 = cx - Mathf.Cos(a0) * hoodR;
                float x1 = cx - Mathf.Cos(a1) * hoodR;
                float vy0 = hoodCY + Mathf.Sin(a0) * (hoodR * 0.86f);
                float vy1 = hoodCY + Mathf.Sin(a1) * (hoodR * 0.86f);
                Vector3 segMid = new Vector3((x0 + x1) * 0.5f, (vy0 + vy1) * 0.5f, faceZ - 0.24f);
                float segLen = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (vy1 - vy0) * (vy1 - vy0)) + 0.05f;
                float tiltZ = Mathf.Atan2(vy1 - vy0, x1 - x0) * Mathf.Rad2Deg;
                m.OccNorthTrim[1].AddBox(segMid, new Vector3(segLen, 0.24f, 0.52f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: tiltZ);
            }

            // Flanking 2nd-floor emerald-curtained windows & gilded pilasters across the 32 m North Landing!
            float[] upperWinXs = { -7.40f, -11.90f, 7.40f, 11.90f };
            for (int i = 0; i < upperWinXs.Length; i++)
            {
                int bay = upperWinXs[i] < 0f ? 0 : 2;
                AddCurtainedWindow(m.OccNorthTrim[bay], m.OccNorthGlass[bay], m.OccNorthCurtain[bay], m.OccNorthBrass[bay],
                    new Vector3(cx + upperWinXs[i], y2 + 2.02f, faceZ - 0.02f), Vector3.back, 2.35f, 2.55f);
            }

            float[] pilasterXs = { -14.80f, -9.65f, -4.40f, 4.40f, 9.65f, 14.80f };
            for (int i = 0; i < pilasterXs.Length; i++)
            {
                int bay = pilasterXs[i] < 0f ? 0 : 2;
                float px = cx + pilasterXs[i];
                m.OccNorthTrim[bay].AddBox(new Vector3(px, y2 + 1.88f, faceZ - 0.08f), new Vector3(0.46f, 3.64f, 0.18f));
                m.OccNorthBrass[bay].AddBox(new Vector3(px, y2 + 3.62f, faceZ - 0.12f), new Vector3(0.60f, 0.22f, 0.24f));
                m.OccNorthBrass[bay].AddBox(new Vector3(px, y2 + 0.16f, faceZ - 0.10f), new Vector3(0.54f, 0.14f, 0.18f));
                AddTwinWallSconce(m.OccNorthBrass[bay], m.BulbGlow, new Vector3(px, y2 + 2.74f, faceZ - 0.22f), Vector3.back);
            }

            // Flanking 1st-floor curtained windows beneath the North Landing (at z = +9.56 m, stays non-occluder!).
            float[] lowerWinXs = { -7.80f, 7.80f };
            for (int i = 0; i < lowerWinXs.Length; i++)
            {
                float wx = cx + lowerWinXs[i];
                m.Plaster[0].AddBox(new Vector3(wx, y0 + (y2 - y0) * 0.5f - 0.12f, cz + 9.56f), new Vector3(8.50f, y2 - y0 - 0.24f, 0.38f));
                m.MahoganyDark.AddBox(new Vector3(wx, y0 + 0.12f, cz + 9.36f), new Vector3(8.50f, 0.24f, 0.08f));
                AddCurtainedWindow(m.Trim[0], m.WindowGlass, m.CurtainGreen, m.Brass, new Vector3(wx, y0 + 1.56f, cz + 9.36f), Vector3.back, 2.25f, 2.15f);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(wx - 1.75f, y0 + 2.02f, cz + 9.28f), Vector3.back);
                AddTwinWallSconce(m.Brass, m.BulbGlow, new Vector3(wx + 1.75f, y0 + 2.02f, cz + 9.28f), Vector3.back);
            }

            // Classical exterior mansion rear facade facing the NORTH ROSE GARDEN (fades cleanly with each bay!).
            AddMultiPaneWindow(m.OccNorthTrim[1], m.OccNorthGlass[1], new Vector3(cx, (winBot + winTop) * 0.5f, northZ + 0.34f), Vector3.forward, winW, winTop - winBot, cols: 10, rows: 6);
            AddArchedLunetteWindowNorth(m.OccNorthTrim[1], m.OccNorthGlass[1], new Vector3(cx, y2 + 3.92f, northZ + 0.36f), radius: 2.52f);
            AddMultiPaneWindow(m.OccNorthTrim[1], m.OccNorthGlass[1], new Vector3(cx, y0 + 1.75f, northZ + 0.34f), Vector3.forward, 4.60f, 2.40f, cols: 8, rows: 5);
            for (int i = 0; i < upperWinXs.Length; i++)
            {
                int bay = upperWinXs[i] < 0f ? 0 : 2;
                AddMultiPaneWindow(m.OccNorthTrim[bay], m.OccNorthGlass[bay], new Vector3(cx + upperWinXs[i], y2 + 2.02f, northZ + 0.34f), Vector3.forward, 2.35f, 2.55f, cols: 4, rows: 5);
                AddMultiPaneWindow(m.OccNorthTrim[bay], m.OccNorthGlass[bay], new Vector3(cx + upperWinXs[i], y0 + 1.75f, northZ + 0.34f), Vector3.forward, 2.35f, 2.35f, cols: 4, rows: 5);
            }
            for (int i = 0; i < pilasterXs.Length; i++)
            {
                int bay = pilasterXs[i] < 0f ? 0 : 2;
                m.OccNorthTrim[bay].AddBox(new Vector3(cx + pilasterXs[i], (y0 + sideTopY) * 0.5f, northZ + 0.36f), new Vector3(0.42f, sideTopY - y0, 0.16f));
            }
        }

        // =========================================================================
        // 5. GRAND 2-TIER GOLDEN CHANDELIER & FOYER ALCOVE FURNITURE
        // =========================================================================

        static void BuildGrandChandelier(MansionMeshes m, float cx, float cz, float y2)
        {
            // Trimmed ornate chandelier suspended gracefully over the mid-staircase so the arched lunette shines cleanly behind it!
            AddOrnateChandelier(m.ChandelierBrass, m.ChandelierBulbs, new Vector3(cx, y2 + 2.20f, cz + 2.50f), scale: 1.22f, rodLen: 1.75f);
        }

        static void AddOrnateChandelier(FuyukiMeshGen br, FuyukiMeshGen gl, Vector3 basePos, float scale = 1f, float rodLen = 1.75f)
        {
            float chX = basePos.x, baseY = basePos.y, chZ = basePos.z;
            br.AddVerticalCylinder(new Vector3(chX, baseY + 0.15f * scale, chZ), 0.042f * scale, rodLen, 10);
            // Ornate brass ceiling rosette capping the suspension chain cleanly!
            br.AddTaperedCylinder(new Vector3(chX, baseY + 0.15f * scale + rodLen - 0.10f, chZ), 0.08f * scale, 0.26f * scale, 0.12f, 12);
            br.AddTaperedCylinder(new Vector3(chX, baseY - 0.28f * scale, chZ), 0.03f * scale, 0.16f * scale, 0.28f * scale, 12);
            br.AddTaperedCylinder(new Vector3(chX, baseY, chZ), 0.16f * scale, 0.28f * scale, 0.26f * scale, 12);
            br.AddTaperedCylinder(new Vector3(chX, baseY + 0.26f * scale, chZ), 0.28f * scale, 0.11f * scale, 0.34f * scale, 12);
            br.AddTaperedCylinder(new Vector3(chX, baseY + 0.60f * scale, chZ), 0.11f * scale, 0.22f * scale, 0.22f * scale, 12);
            br.AddTaperedCylinder(new Vector3(chX, baseY + 0.82f * scale, chZ), 0.22f * scale, 0.08f * scale, 0.45f * scale, 12);

            float r1 = 1.48f * scale;
            float yRing1 = baseY + 0.16f * scale;
            AddHorizontalRing(br, new Vector3(chX, yRing1, chZ), r1, 0.15f * scale, 0.09f * scale, 22);
            const int LowerArms = 12;
            for (int i = 0; i < LowerArms; i++)
            {
                float a = i * Mathf.PI * 2f / LowerArms;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector3 hub = new Vector3(chX + ca * 0.18f * scale, yRing1 + 0.28f * scale, chZ + sa * 0.18f * scale);
                Vector3 dip = new Vector3(chX + ca * (r1 * 0.56f), yRing1 - 0.16f * scale, chZ + sa * (r1 * 0.56f));
                Vector3 rim = new Vector3(chX + ca * r1, yRing1 + 0.04f * scale, chZ + sa * r1);
                Vector3 tip = new Vector3(chX + ca * (r1 + 0.28f * scale), yRing1 + 0.10f * scale, chZ + sa * (r1 + 0.28f * scale));
                br.AddRod(hub, dip, 0.025f * scale, 6);
                br.AddRod(dip, rim, 0.026f * scale, 6);
                br.AddRod(rim, tip, 0.021f * scale, 6);
                br.AddTaperedCylinder(tip + Vector3.down * (0.05f * scale), 0.03f * scale, 0.08f * scale, 0.06f * scale, 8);
                AddGlobe(gl, tip + Vector3.up * (0.11f * scale), 0.11f * scale);
                if (i % 2 == 0)
                {
                    Vector3 innerPos = new Vector3(chX + ca * (r1 - 0.16f * scale), yRing1 + 0.24f * scale, chZ + sa * (r1 - 0.16f * scale));
                    br.AddRod(rim, innerPos + Vector3.down * (0.06f * scale), 0.017f * scale, 6);
                    AddGlobe(gl, innerPos + Vector3.up * (0.07f * scale), 0.09f * scale);
                }
            }

            float r2 = 0.88f * scale;
            float yRing2 = baseY + 0.90f * scale;
            AddHorizontalRing(br, new Vector3(chX, yRing2, chZ), r2, 0.11f * scale, 0.07f * scale, 16);
            const int UpperArms = 8;
            for (int i = 0; i < UpperArms; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / UpperArms;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector3 hub = new Vector3(chX + ca * 0.14f * scale, yRing2 + 0.34f * scale, chZ + sa * 0.14f * scale);
                Vector3 rim = new Vector3(chX + ca * r2, yRing2, chZ + sa * r2);
                Vector3 tip = new Vector3(chX + ca * (r2 + 0.24f * scale), yRing2 + 0.08f * scale, chZ + sa * (r2 + 0.24f * scale));
                br.AddRod(hub, rim, 0.021f * scale, 6);
                br.AddRod(rim, tip, 0.019f * scale, 6);
                AddGlobe(gl, tip + Vector3.up * (0.10f * scale), 0.095f * scale);
            }
        }

        static void BuildFoyerAlcoveFurniture(MansionMeshes m, float cx, float cz, float y0)
        {
            // Right Ground-Floor Alcove Lounge (Ref 3 exact spacing — zero sofa/palm/lamp clipping! Inside nav [+9.60..+12.16, +6.40..+8.96]).
            AddParlorSofa(m.Mahogany[0], m.CreamFabric, m.Terracotta, new Vector3(cx + 10.62f, y0, cz + 8.32f), yawDeg: 180f, width: 1.75f);
            AddCoffeeTable(m.Mahogany[0], m.MahoganyDark, m.CreamFabric, m.Brass, new Vector3(cx + 10.62f, y0, cz + 7.12f), 1.05f, 0.65f, 0.48f, addTeaSet: true);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx + 9.48f, y0, cz + 8.15f));
            AddPottedPalm(m.CreamFabric, m.MahoganyDark, m.Foliage, new Vector3(cx + 11.78f, y0, cz + 8.60f));

            // Matching Left Ground-Floor Bay marble console rotated cleanly along North bay wall (NEVER blocking West French doors!).
            Vector3 conPos = new Vector3(cx - 10.85f, y0, cz + 8.62f);
            m.MahoganyDark.AddBox(conPos + Vector3.up * 0.42f, new Vector3(1.50f, 0.84f, 0.52f));
            m.Marble.AddBox(conPos + Vector3.up * 0.86f, new Vector3(1.62f, 0.06f, 0.60f));
            m.CreamFabric.AddTaperedCylinder(conPos + Vector3.up * 0.89f, 0.10f, 0.15f, 0.36f, 8);
            m.Foliage.AddTaperedCylinder(conPos + Vector3.up * 1.25f, 0.06f, 0.25f, 0.34f, 8);
            AddStandingFloorLamp(m.Brass, m.CreamFabric, m.BulbGlow, new Vector3(cx - 11.88f, y0, cz + 8.50f));
        }

        // =========================================================================
        // 6. SEGMENTED WALLS WITH DOORWAY OPENINGS & ARTICULATED SWINGING DOOR LEAVES
        // =========================================================================

        static void AddSegmentedWallX(
            MansionMeshes m, float cx, float cz, float lx0, float lx1, float lzWall,
            float yBot, float yTop, (float centerX, float width)[] doors, float? doorBaseY = null, bool isGrandDoor = false, int occWallIndex = -1)
        {
            float dY = doorBaseY ?? yBot;
            float cur = lx0;
            Array.Sort(doors, (a, b) => a.centerX.CompareTo(b.centerX));

            for (int i = 0; i < doors.Length; i++)
            {
                float d0 = doors[i].centerX - doors[i].width * 0.5f;
                float d1 = doors[i].centerX + doors[i].width * 0.5f;
                if (d0 > cur + 0.05f)
                    AddSolidWallSegmentX(m, cx, cz, cur, d0, lzWall, yBot, yTop, occWallIndex: occWallIndex);

                // Solid wall header above the doorway lintel (and below dY if this is a 2nd-floor doorway — no top cap on floor threshold!).
                if (dY > yBot + 0.05f)
                    AddSolidWallSegmentX(m, cx, cz, d0, d1, lzWall, yBot, dY, addTopCap: false, occWallIndex: occWallIndex);
                float lintelBot = dY + DoorHeight;
                if (yTop > lintelBot + 0.05f)
                    AddSolidWallSegmentX(m, cx, cz, d0, d1, lzWall, lintelBot, yTop, addBaseboard: false, occWallIndex: occWallIndex);

                // Classical door frame casing jambs & lintel pediment on BOTH faces of the doorway!
                AddDoorFrame(m, cx, cz, doors[i].centerX, dY, lzWall, doors[i].width, axisIsX: false, isGrandDoor);
                cur = d1;
            }
            if (lx1 > cur + 0.05f)
                AddSolidWallSegmentX(m, cx, cz, cur, lx1, lzWall, yBot, yTop, occWallIndex: occWallIndex);
        }

        static void AddSolidWallSegmentX(MansionMeshes m, float cx, float cz, float x0, float x1, float lzWall, float yBot, float yTop, bool addTopCap = true, bool addBaseboard = true, int occWallIndex = -1)
        {
            float len = x1 - x0;
            float midX = (x0 + x1) * 0.5f;
            float h = yTop - yBot;
            var plasterGen = occWallIndex >= 0 ? m.OccWallPlaster[occWallIndex] : m.PlasterAt(midX, lzWall);
            var woodGen = occWallIndex >= 0 ? m.OccWallWood[occWallIndex] : m.MahoganyDark;
            plasterGen.AddBox(new Vector3(cx + midX, (yBot + yTop) * 0.5f, cz + lzWall), new Vector3(len, h, 0.60f));
            if (addTopCap)
                woodGen.AddBox(new Vector3(cx + midX, yTop + 0.05f, cz + lzWall), new Vector3(len + 0.06f, 0.10f, 0.70f));
            if (addBaseboard)
                woodGen.AddBox(new Vector3(cx + midX, yBot + 0.10f, cz + lzWall), new Vector3(len, 0.20f, 0.68f));
        }

        static void AddSegmentedWallZ(
            MansionMeshes m, float cx, float cz, float lxWall, float lz0, float lz1,
            float yBot, float yTop, (float centerZ, float width)[] doors, float? doorBaseY = null, bool isGrandDoor = false)
        {
            float dY = doorBaseY ?? yBot;
            float cur = lz0;
            Array.Sort(doors, (a, b) => a.centerZ.CompareTo(b.centerZ));

            for (int i = 0; i < doors.Length; i++)
            {
                float d0 = doors[i].centerZ - doors[i].width * 0.5f;
                float d1 = doors[i].centerZ + doors[i].width * 0.5f;
                if (d0 > cur + 0.05f)
                    AddSolidWallSegmentZ(m, cx, cz, lxWall, cur, d0, yBot, yTop);

                if (dY > yBot + 0.05f)
                    AddSolidWallSegmentZ(m, cx, cz, lxWall, d0, d1, yBot, dY, addTopCap: false);
                float lintelBot = dY + DoorHeight;
                if (yTop > lintelBot + 0.05f)
                    AddSolidWallSegmentZ(m, cx, cz, lxWall, d0, d1, lintelBot, yTop, addBaseboard: false);

                AddDoorFrame(m, cx, cz, lxWall, dY, doors[i].centerZ, doors[i].width, axisIsX: true, isGrandDoor);
                cur = d1;
            }
            if (lz1 > cur + 0.05f)
                AddSolidWallSegmentZ(m, cx, cz, lxWall, cur, lz1, yBot, yTop);
        }

        static void AddSolidWallSegmentZ(MansionMeshes m, float cx, float cz, float lxWall, float z0, float z1, float yBot, float yTop, bool addTopCap = true, bool addBaseboard = true)
        {
            float len = z1 - z0;
            float midZ = (z0 + z1) * 0.5f;
            float h = yTop - yBot;
            m.PlasterAt(lxWall, midZ).AddBox(new Vector3(cx + lxWall, (yBot + yTop) * 0.5f, cz + midZ), new Vector3(0.60f, h, len));
            if (addTopCap)
                m.MahoganyDark.AddBox(new Vector3(cx + lxWall, yTop + 0.05f, cz + midZ), new Vector3(0.70f, 0.10f, len + 0.06f));
            if (addBaseboard)
                m.MahoganyDark.AddBox(new Vector3(cx + lxWall, yBot + 0.10f, cz + midZ), new Vector3(0.68f, 0.20f, len));
        }

        static void AddDoorFrame(MansionMeshes m, float cx, float cz, float lx, float yBase, float lz, float width, bool axisIsX, bool isGrand)
        {
            float yaw = axisIsX ? 90f : 0f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = rot * Vector3.right;
            var frameGen = isGrand ? m.MahoganyDark : m.TrimAt(lx, lz);
            Vector3 c = new Vector3(cx + lx, yBase, cz + lz);

            // Molded door jambs cleanly set outside leaf swing radius (+0.15 m center -> +0.06 m inner clearance) so 88° leaves NEVER clip jambs!
            for (int s = -1; s <= 1; s += 2)
                frameGen.AddBox(c + Vector3.up * (DoorHeight * 0.5f) + right * (s * (width * 0.5f + 0.15f)), new Vector3(0.18f, DoorHeight, 0.72f), yawDeg: yaw);
            frameGen.AddBox(c + Vector3.up * (DoorHeight + 0.11f), new Vector3(width + 0.56f, 0.22f, 0.78f), yawDeg: yaw);
            m.Brass.AddBox(c + Vector3.up * (DoorHeight + 0.24f), new Vector3(width + 0.62f, 0.06f, 0.80f), yawDeg: yaw);
            // Flush mahogany & brass floor threshold plate under every enterable doorway for instant visual readability!
            m.Marble.AddBox(c + Vector3.up * 0.012f, new Vector3(width + 0.10f, 0.024f, 0.70f), yawDeg: yaw);
            m.Brass.AddBox(c + Vector3.up * 0.025f, new Vector3(width + 0.04f, 0.008f, 0.08f), yawDeg: yaw);
        }

        static void BuildDoorLeafMeshes(
            out Mesh whiteStdTrim, out Mesh whiteStdPanel, out Mesh whiteStdBrass,
            out Mesh whiteWideTrim, out Mesh whiteWidePanel, out Mesh whiteWideBrass,
            out Mesh frenchTrim, out Mesh frenchGlass, out Mesh frenchBrass,
            out Mesh grandWood, out Mesh grandDark, out Mesh grandBrass)
        {
            BuildSingleDoorLeafSet("door_leaf_white_std", 1.27f, DoorHeight - 0.03f, out whiteStdTrim, out whiteStdPanel, out whiteStdBrass);
            BuildSingleDoorLeafSet("door_leaf_white_wide", 1.59f, DoorHeight - 0.03f, out whiteWideTrim, out whiteWidePanel, out whiteWideBrass);
            BuildGlazedFrenchDoorLeafSet("door_leaf_french_garden", 1.59f, DoorHeight - 0.03f, out frenchTrim, out frenchGlass, out frenchBrass);
            BuildSingleDoorLeafSet("door_leaf_grand", 1.91f, DoorHeight - 0.03f, out grandWood, out grandDark, out grandBrass);
        }

        static void BuildSingleDoorLeafSet(string prefix, float leafW, float leafH, out Mesh mainMesh, out Mesh panelMesh, out Mesh brassMesh)
        {
            // Pivot sits at local (0, 0, 0) (hinge edge); door extends along +local X from 0..leafW, centered on Z=0.
            var mainGen = new FuyukiMeshGen();
            var panelGen = new FuyukiMeshGen();
            var brassGen = new FuyukiMeshGen();

            mainGen.AddBox(new Vector3(leafW * 0.5f, leafH * 0.5f, 0f), new Vector3(leafW, leafH, 0.085f));
            // Classic sculpted 4-panel recessed molding on BOTH faces (matching User Screenshot Ref 4!).
            float colW = leafW * 0.34f;
            float[] panelXs = { leafW * 0.28f, leafW * 0.72f };
            for (int side = -1; side <= 1; side += 2)
            {
                float zOff = side * 0.048f;
                for (int px = 0; px < 2; px++)
                {
                    panelGen.AddBox(new Vector3(panelXs[px], leafH * 0.69f, zOff), new Vector3(colW, leafH * 0.38f, 0.022f));
                    mainGen.AddBox(new Vector3(panelXs[px], leafH * 0.69f, side * 0.060f), new Vector3(colW * 0.76f, leafH * 0.31f, 0.012f));
                    panelGen.AddBox(new Vector3(panelXs[px], leafH * 0.24f, zOff), new Vector3(colW, leafH * 0.28f, 0.022f));
                    mainGen.AddBox(new Vector3(panelXs[px], leafH * 0.24f, side * 0.060f), new Vector3(colW * 0.76f, leafH * 0.21f, 0.012f));
                }
                // Gleaming brass door knob & escutcheon plate near the latch edge.
                brassGen.AddBox(new Vector3(leafW - 0.13f, 1.04f, side * 0.062f), new Vector3(0.055f, 0.20f, 0.025f));
                AddGlobe(brassGen, new Vector3(leafW - 0.13f, 1.04f, side * 0.105f), 0.042f);
            }
            // Hinges along the pivot spine.
            brassGen.AddVerticalCylinder(new Vector3(0.02f, 0.42f, 0f), 0.025f, 0.14f, 6);
            brassGen.AddVerticalCylinder(new Vector3(0.02f, leafH - 0.52f, 0f), 0.025f, 0.14f, 6);

            mainMesh = mainGen.ToMesh(prefix + "_main");
            panelMesh = panelGen.ToMesh(prefix + "_panel");
            brassMesh = brassGen.ToMesh(prefix + "_brass");
        }

        static void BuildGlazedFrenchDoorLeafSet(string prefix, float leafW, float leafH, out Mesh mainMesh, out Mesh glassMesh, out Mesh brassMesh)
        {
            var mainGen = new FuyukiMeshGen();
            var glassGen = new FuyukiMeshGen();
            var brassGen = new FuyukiMeshGen();

            // Outer frame stiles & lower kick dado.
            float stile = 0.13f;
            float dadoH = 0.78f;
            mainGen.AddBox(new Vector3(leafW * 0.5f, dadoH * 0.5f, 0f), new Vector3(leafW, dadoH, 0.085f));
            mainGen.AddBox(new Vector3(stile * 0.5f, leafH * 0.5f, 0f), new Vector3(stile, leafH, 0.085f));
            mainGen.AddBox(new Vector3(leafW - stile * 0.5f, leafH * 0.5f, 0f), new Vector3(stile, leafH, 0.085f));
            mainGen.AddBox(new Vector3(leafW * 0.5f, leafH - stile * 0.5f, 0f), new Vector3(leafW, stile, 0.085f));

            // Upper glass glazing with crisp 2×3 French muntin grid!
            float gBot = dadoH, gTop = leafH - stile, gH = gTop - gBot, gW = leafW - stile * 2f;
            glassGen.AddBox(new Vector3(leafW * 0.5f, (gBot + gTop) * 0.5f, 0f), new Vector3(gW, gH, 0.03f));
            mainGen.AddBox(new Vector3(leafW * 0.5f, (gBot + gTop) * 0.5f, 0f), new Vector3(0.045f, gH, 0.06f));
            for (int r = 1; r <= 2; r++)
                mainGen.AddBox(new Vector3(leafW * 0.5f, gBot + gH * (r / 3f), 0f), new Vector3(gW, 0.045f, 0.06f));

            for (int side = -1; side <= 1; side += 2)
            {
                brassGen.AddBox(new Vector3(leafW - 0.08f, 1.04f, side * 0.062f), new Vector3(0.05f, 0.20f, 0.025f));
                AddGlobe(brassGen, new Vector3(leafW - 0.08f, 1.04f, side * 0.105f), 0.042f);
            }
            brassGen.AddVerticalCylinder(new Vector3(0.02f, 0.42f, 0f), 0.025f, 0.14f, 6);
            brassGen.AddVerticalCylinder(new Vector3(0.02f, leafH - 0.52f, 0f), 0.025f, 0.14f, 6);

            mainMesh = mainGen.ToMesh(prefix + "_main");
            glassMesh = glassGen.ToMesh(prefix + "_glass");
            brassMesh = brassGen.ToMesh(prefix + "_brass");
        }

        static Transform CreateDoorLeafObject(
            Transform parent, string name, Vector3 pos, float yawDeg,
            Mesh mainMesh, Material mainMat, Mesh panelMesh, Material panelMat, Mesh brassMesh, Material brassMat)
        {
            var pivotGo = new GameObject(name);
            pivotGo.transform.SetParent(parent, false);
            pivotGo.transform.localPosition = pos;
            pivotGo.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            AddChildMesh(pivotGo.transform, "Main", mainMesh, mainMat, castShadows: true);
            AddChildMesh(pivotGo.transform, "Panels", panelMesh, panelMat, castShadows: false);
            AddChildMesh(pivotGo.transform, "Brass", brassMesh, brassMat, castShadows: false);
            return pivotGo.transform;
        }

        static void AddChildMesh(Transform parent, string name, Mesh mesh, Material mat, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // =========================================================================
        // 7. SHARED ARCHITECTURAL PRIMITIVE HELPERS
        // =========================================================================

        static void AddInsetFramedCarpet(FuyukiMeshGen redGen, FuyukiMeshGen goldGen, float cx, float cz, float lx0, float lx1, float lz0, float lz1, float y, float outerRim, float goldW)
        {
            float cy = y + 0.008f, h = 0.016f;
            float w = lx1 - lx0, d = lz1 - lz0;
            float midX = cx + (lx0 + lx1) * 0.5f, midZ = cz + (lz0 + lz1) * 0.5f;
            // Outer burgundy velvet skirt (non-overlapping bands around the inset antique-gold border!).
            redGen.AddBox(new Vector3(midX, cy, cz + lz1 - outerRim * 0.5f), new Vector3(w, h, outerRim));
            redGen.AddBox(new Vector3(midX, cy, cz + lz0 + outerRim * 0.5f), new Vector3(w, h, outerRim));
            float rimInnerD = Mathf.Max(0.1f, d - outerRim * 2f);
            redGen.AddBox(new Vector3(cx + lx0 + outerRim * 0.5f, cy, midZ), new Vector3(outerRim, h, rimInnerD));
            redGen.AddBox(new Vector3(cx + lx1 - outerRim * 0.5f, cy, midZ), new Vector3(outerRim, h, rimInnerD));
            // Inset antique gold frame + central burgundy velvet field.
            AddFramedCarpet(redGen, goldGen, cx, cz, lx0 + outerRim, lx1 - outerRim, lz0 + outerRim, lz1 - outerRim, y, goldW);
        }

        static void AddCarpetStripX(FuyukiMeshGen gen, float cx, float cz, float lx0, float lx1, float lzCenter, float widthZ, float y)
        {
            float len = lx1 - lx0;
            if (len < 0.02f) return;
            gen.AddBox(new Vector3(cx + (lx0 + lx1) * 0.5f, y + 0.008f, cz + lzCenter), new Vector3(len, 0.016f, widthZ));
        }

        static void AddFramedCarpet(FuyukiMeshGen redGen, FuyukiMeshGen goldGen, float cx, float cz, float lx0, float lx1, float lz0, float lz1, float y, float borderW)
        {
            float cy = y + 0.008f, h = 0.016f, w = lx1 - lx0, d = lz1 - lz0;
            float midX = cx + (lx0 + lx1) * 0.5f, midZ = cz + (lz0 + lz1) * 0.5f;
            goldGen.AddBox(new Vector3(midX, cy, cz + lz1 - borderW * 0.5f), new Vector3(w, h, borderW));
            goldGen.AddBox(new Vector3(midX, cy, cz + lz0 + borderW * 0.5f), new Vector3(w, h, borderW));
            float innerD = Mathf.Max(0.1f, d - borderW * 2f);
            goldGen.AddBox(new Vector3(cx + lx0 + borderW * 0.5f, cy, midZ), new Vector3(borderW, h, innerD));
            goldGen.AddBox(new Vector3(cx + lx1 - borderW * 0.5f, cy, midZ), new Vector3(borderW, h, innerD));
            redGen.AddBox(new Vector3(midX, cy, midZ), new Vector3(Mathf.Max(0.1f, w - borderW * 2f), h, innerD));
        }

        static void AddRunnerX(FuyukiMeshGen redGen, FuyukiMeshGen goldGen, float cx, float cz, float lx0, float lx1, float lzCenter, float totalWidth, float y, float borderW)
        {
            float cy = y + 0.008f, h = 0.016f, len = lx1 - lx0, midX = cx + (lx0 + lx1) * 0.5f;
            float innerW = Mathf.Max(0.1f, totalWidth - borderW * 2f), off = innerW * 0.5f + borderW * 0.5f;
            redGen.AddBox(new Vector3(midX, cy, cz + lzCenter), new Vector3(len, h, innerW));
            goldGen.AddBox(new Vector3(midX, cy, cz + lzCenter - off), new Vector3(len, h, borderW));
            goldGen.AddBox(new Vector3(midX, cy, cz + lzCenter + off), new Vector3(len, h, borderW));
        }

        static void AddRunnerZ(FuyukiMeshGen redGen, FuyukiMeshGen goldGen, float cx, float cz, float lz0, float lz1, float lxCenter, float totalWidth, float y, float borderW)
        {
            float cy = y + 0.008f, h = 0.016f, len = lz1 - lz0, midZ = cz + (lz0 + lz1) * 0.5f;
            float innerW = Mathf.Max(0.1f, totalWidth - borderW * 2f), off = innerW * 0.5f + borderW * 0.5f;
            redGen.AddBox(new Vector3(cx + lxCenter, cy, midZ), new Vector3(innerW, h, len));
            goldGen.AddBox(new Vector3(cx + lxCenter - off, cy, midZ), new Vector3(borderW, h, len));
            goldGen.AddBox(new Vector3(cx + lxCenter + off, cy, midZ), new Vector3(borderW, h, len));
        }

        static void AddSunWindowPatch(FuyukiMeshGen gen, float x, float y, float z, float totalW, float totalD, float skewX, float yawDeg)
        {
            // Single soft-feathered skewed parallelogram quad with exact 0..1 UVs matching tohno_sun_patch_alpha.png (Ref 2 sunlight beam!).
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 c = new Vector3(x, y, z);
            float hw = totalW * 0.5f, hd = totalD * 0.5f;
            Vector3 p00 = c + rot * new Vector3(-hw - skewX * 0.5f, 0f, -hd);
            Vector3 p10 = c + rot * new Vector3(hw - skewX * 0.5f, 0f, -hd);
            Vector3 p11 = c + rot * new Vector3(hw + skewX * 0.5f, 0f, hd);
            Vector3 p01 = c + rot * new Vector3(-hw + skewX * 0.5f, 0f, hd);
            Vector3 n = Vector3.up;
            gen.AddRawTri(p00, p01, p11, n, n, n, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f));
            gen.AddRawTri(p00, p11, p10, n, n, n, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0f));
        }

        static void AddCarpetMedallion(FuyukiMeshGen goldGen, FuyukiMeshGen accentGen, Vector3 center, float outerRadius)
        {
            // Refined 32-segment woven antique-gold Baroque rosette medallion & diamond crest (delicate filigree, zero chunky spokes!).
            Vector3 c = center + Vector3.up * 0.017f;
            AddHorizontalRing(goldGen, c, outerRadius, 0.004f, 0.085f, 32);
            AddHorizontalRing(goldGen, c, outerRadius * 0.90f, 0.004f, 0.036f, 32);
            AddHorizontalRing(goldGen, c, outerRadius * 0.52f, 0.004f, 0.055f, 24);
            goldGen.AddBox(c, new Vector3(outerRadius * 0.34f, 0.004f, outerRadius * 0.34f), yawDeg: 45f);
            accentGen.AddBox(c + Vector3.up * 0.001f, new Vector3(outerRadius * 0.24f, 0.004f, outerRadius * 0.24f), yawDeg: 45f);
            goldGen.AddBox(c + Vector3.up * 0.002f, new Vector3(outerRadius * 0.10f, 0.004f, outerRadius * 0.10f), yawDeg: 0f);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                Vector3 petal = c + new Vector3(Mathf.Cos(a) * (outerRadius * 0.71f), 0f, Mathf.Sin(a) * (outerRadius * 0.71f));
                float yaw = Mathf.Atan2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Rad2Deg;
                // Symmetric radially-pointed diamond lozenges (identical crisp compass geometry at all 8 angles!).
                float dOut = outerRadius * 0.135f;
                float dIn = outerRadius * 0.072f;
                goldGen.AddBox(petal, new Vector3(dOut, 0.004f, dOut), yawDeg: yaw + 45f);
                accentGen.AddBox(petal + Vector3.up * 0.001f, new Vector3(dIn, 0.004f, dIn), yawDeg: yaw + 45f);
            }
        }

        static void AddNewelPost(FuyukiMeshGen darkWood, FuyukiMeshGen wood, FuyukiMeshGen brass, Vector3 basePos, float height, float width)
        {
            darkWood.AddBox(basePos + Vector3.up * 0.11f, new Vector3(width + 0.08f, 0.22f, width + 0.08f));
            wood.AddBox(basePos + Vector3.up * (height * 0.5f + 0.04f), new Vector3(width, height - 0.16f, width));
            darkWood.AddBox(basePos + Vector3.up * (height - 0.06f), new Vector3(width + 0.09f, 0.10f, width + 0.09f));
            wood.AddBox(basePos + Vector3.up * (height + 0.03f), new Vector3(width * 0.80f, 0.09f, width * 0.80f));
            brass.AddBox(basePos + Vector3.up * (height + 0.09f), new Vector3(width * 0.42f, 0.06f, width * 0.42f));
        }

        static void AddTurnedBaluster(FuyukiMeshGen wood, Vector3 basePos, float height)
        {
            wood.AddBox(basePos + Vector3.up * 0.06f, new Vector3(0.075f, 0.12f, 0.075f));
            wood.AddTaperedCylinder(basePos + Vector3.up * 0.12f, 0.030f, 0.052f, height * 0.28f, 6);
            wood.AddTaperedCylinder(basePos + Vector3.up * (0.12f + height * 0.28f), 0.052f, 0.026f, height * 0.36f, 6);
            wood.AddTaperedCylinder(basePos + Vector3.up * (0.12f + height * 0.64f), 0.026f, 0.040f, height * 0.22f, 6);
            wood.AddBox(basePos + Vector3.up * (height - 0.04f), new Vector3(0.075f, 0.08f, 0.075f));
        }

        static void AddProfiledHandrailSegment(FuyukiMeshGen darkWood, FuyukiMeshGen wood, Vector3 a, Vector3 b, float width, float height)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float tiltX = -Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 mid = (a + b) * 0.5f;
            darkWood.AddBox(mid, new Vector3(width, height, len + 0.04f), yawDeg: yaw, tiltDegX: tiltX);
            wood.AddBox(mid + Vector3.up * (height * 0.42f), new Vector3(width * 0.78f, height * 0.42f, len + 0.04f), yawDeg: yaw, tiltDegX: tiltX);
        }

        static void AddHorizontalBalustrade(FuyukiMeshGen darkWood, FuyukiMeshGen wood, FuyukiMeshGen brass, Vector3 a, Vector3 b, float railH, bool placeStartPost, bool placeEndPost)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.20f) return;
            Vector3 dir = d / len;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 mid = (a + b) * 0.5f;
            darkWood.AddBox(mid + Vector3.up * 0.045f, new Vector3(0.15f, 0.09f, len + 0.04f), yawDeg: yaw);
            AddProfiledHandrailSegment(darkWood, wood, a + Vector3.up * railH, b + Vector3.up * railH, 0.16f, 0.095f);
            if (placeStartPost) AddNewelPost(darkWood, wood, brass, a, railH + 0.14f, 0.28f);
            if (placeEndPost) AddNewelPost(darkWood, wood, brass, b, railH + 0.14f, 0.28f);
            int count = Mathf.Max(1, Mathf.FloorToInt((len - 0.30f) / 0.28f));
            for (int i = 1; i <= count; i++)
                AddTurnedBaluster(wood, Vector3.Lerp(a, b, i / (float)(count + 1)) + Vector3.up * 0.06f, railH - 0.10f);
        }

        static void AddClassicalColumn(FuyukiMeshGen trim, FuyukiMeshGen darkWood, FuyukiMeshGen brass, Vector3 basePos, float height, float radius)
        {
            darkWood.AddBox(basePos + Vector3.up * 0.10f, new Vector3(radius * 2.8f, 0.20f, radius * 2.8f));
            trim.AddTaperedCylinder(basePos + Vector3.up * 0.20f, radius, radius * 0.90f, Mathf.Max(0.2f, height - 0.40f), 10);
            brass.AddBox(basePos + Vector3.up * (height - 0.12f), new Vector3(radius * 2.9f, 0.14f, radius * 2.9f));
            trim.AddBox(basePos + Vector3.up * (height - 0.03f), new Vector3(radius * 3.2f, 0.08f, radius * 3.2f));
        }

        static void AddGlazedMahoganyDoorBay(FuyukiMeshGen wood, FuyukiMeshGen darkWood, FuyukiMeshGen doorGlass, FuyukiMeshGen brass, float faceX, float y0, float zCenter, float inwardX, float bayWidth, float bayHeight)
        {
            darkWood.AddBox(new Vector3(faceX + inwardX * 0.06f, y0 + bayHeight + 0.08f, zCenter), new Vector3(0.14f, 0.16f, bayWidth + 0.24f));
            for (int s = -1; s <= 1; s += 2)
                darkWood.AddBox(new Vector3(faceX + inwardX * 0.05f, y0 + bayHeight * 0.5f, zCenter + s * (bayWidth * 0.5f + 0.07f)), new Vector3(0.12f, bayHeight, 0.14f));
            wood.AddBox(new Vector3(faceX + inwardX * 0.05f, y0 + bayHeight * 0.5f, zCenter), new Vector3(0.10f, bayHeight, 0.10f));
            wood.AddBox(new Vector3(faceX + inwardX * 0.04f, y0 + 0.38f, zCenter), new Vector3(0.08f, 0.76f, bayWidth));
            darkWood.AddBox(new Vector3(faceX + inwardX * 0.06f, y0 + 0.78f, zCenter), new Vector3(0.10f, 0.08f, bayWidth + 0.04f));
            float gBot = y0 + 0.82f, gTop = y0 + bayHeight - 0.08f, gH = gTop - gBot;
            doorGlass.AddBox(new Vector3(faceX + inwardX * 0.015f, (gBot + gTop) * 0.5f, zCenter), new Vector3(0.03f, gH, bayWidth - 0.08f));
            for (int c = -1; c <= 1; c += 2)
                wood.AddBox(new Vector3(faceX + inwardX * 0.04f, (gBot + gTop) * 0.5f, zCenter + c * (bayWidth * 0.25f)), new Vector3(0.05f, gH, 0.045f));
            for (int r = 1; r <= 3; r++)
                wood.AddBox(new Vector3(faceX + inwardX * 0.04f, gBot + gH * (r / 4f), zCenter), new Vector3(0.05f, 0.045f, bayWidth - 0.04f));
            for (int s = -1; s <= 1; s += 2)
                brass.AddBox(new Vector3(faceX + inwardX * 0.09f, y0 + 1.02f, zCenter + s * 0.11f), new Vector3(0.06f, 0.16f, 0.04f));
        }

        static void AddMultiPaneWindow(FuyukiMeshGen trim, FuyukiMeshGen glass, Vector3 center, Vector3 normal, float width, float height, int cols, int rows)
        {
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            glass.AddBox(center + normal * 0.02f, new Vector3(width - 0.10f, height - 0.10f, 0.04f), yawDeg: yaw);
            float fw = 0.12f;
            trim.AddBox(center + Vector3.up * (height * 0.5f) + normal * 0.07f, new Vector3(width + 0.18f, fw, 0.16f), yawDeg: yaw);
            trim.AddBox(center - Vector3.up * (height * 0.5f) + normal * 0.10f, new Vector3(width + 0.28f, fw + 0.03f, 0.24f), yawDeg: yaw);
            trim.AddBox(center - right * (width * 0.5f) + normal * 0.07f, new Vector3(fw, height + 0.10f, 0.16f), yawDeg: yaw);
            trim.AddBox(center + right * (width * 0.5f) + normal * 0.07f, new Vector3(fw, height + 0.10f, 0.16f), yawDeg: yaw);
            for (int c = 1; c < cols; c++)
                trim.AddBox(center + right * (-width * 0.5f + width * (c / (float)cols)) + normal * 0.055f, new Vector3(0.042f, height - 0.08f, 0.05f), yawDeg: yaw);
            for (int r = 1; r < rows; r++)
                trim.AddBox(center + Vector3.up * (-height * 0.5f + height * (r / (float)rows)) + normal * 0.055f, new Vector3(width - 0.08f, 0.042f, 0.05f), yawDeg: yaw);
        }

        static void AddArchedLunetteWindow(FuyukiMeshGen trim, FuyukiMeshGen glass, Vector3 baseCenter, float radius)
        {
            const int Segs = 16;
            for (int i = 0; i < Segs; i++)
            {
                float a0 = i * Mathf.PI / Segs, a1 = (i + 1) * Mathf.PI / Segs;
                Vector3 p0 = baseCenter + new Vector3(-Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, -0.02f);
                Vector3 p1 = baseCenter + new Vector3(-Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, -0.02f);
                glass.AddTri(baseCenter + new Vector3(0f, 0f, -0.02f), p0, p1, Vector3.back);
                Vector3 mid = (p0 + p1) * 0.5f + new Vector3(0f, 0f, -0.06f);
                trim.AddBox(mid, new Vector3(Vector3.Distance(p0, p1) + 0.05f, 0.16f, 0.18f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg);
            }
            trim.AddBox(baseCenter + new Vector3(0f, 0.04f, -0.07f), new Vector3(radius * 2f + 0.24f, 0.14f, 0.20f));
            for (int c = -3; c <= 3; c++)
            {
                float ox = c * (radius / 4f), mh = Mathf.Sqrt(Mathf.Max(0.01f, radius * radius - ox * ox));
                trim.AddBox(baseCenter + new Vector3(ox, mh * 0.5f, -0.05f), new Vector3(0.045f, mh, 0.06f));
            }
            for (int r = 1; r <= 3; r++)
            {
                float oy = r * (radius / 4f), mw = 2f * Mathf.Sqrt(Mathf.Max(0.01f, radius * radius - oy * oy));
                trim.AddBox(baseCenter + new Vector3(0f, oy, -0.05f), new Vector3(mw, 0.045f, 0.06f));
            }
        }

        static void AddArchedLunetteWindowNorth(FuyukiMeshGen trim, FuyukiMeshGen glass, Vector3 baseCenter, float radius)
        {
            const int Segs = 16;
            for (int i = 0; i < Segs; i++)
            {
                float a0 = i * Mathf.PI / Segs, a1 = (i + 1) * Mathf.PI / Segs;
                Vector3 p0 = baseCenter + new Vector3(-Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0.02f);
                Vector3 p1 = baseCenter + new Vector3(-Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0.02f);
                glass.AddTri(baseCenter + new Vector3(0f, 0f, 0.02f), p1, p0, Vector3.forward);
                Vector3 mid = (p0 + p1) * 0.5f + new Vector3(0f, 0f, 0.06f);
                trim.AddBox(mid, new Vector3(Vector3.Distance(p0, p1) + 0.05f, 0.16f, 0.18f), yawDeg: 0f, tiltDegX: 0f, tiltDegZ: Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg);
            }
            trim.AddBox(baseCenter + new Vector3(0f, 0.04f, 0.07f), new Vector3(radius * 2f + 0.24f, 0.14f, 0.20f));
            for (int c = -3; c <= 3; c++)
            {
                float ox = c * (radius / 4f), mh = Mathf.Sqrt(Mathf.Max(0.01f, radius * radius - ox * ox));
                trim.AddBox(baseCenter + new Vector3(ox, mh * 0.5f, 0.05f), new Vector3(0.045f, mh, 0.06f));
            }
            for (int r = 1; r <= 3; r++)
            {
                float oy = r * (radius / 4f), mw = 2f * Mathf.Sqrt(Mathf.Max(0.01f, radius * radius - oy * oy));
                trim.AddBox(baseCenter + new Vector3(0f, oy, 0.05f), new Vector3(mw, 0.045f, 0.06f));
            }
        }

        static void AddCurtainedWindow(FuyukiMeshGen trim, FuyukiMeshGen glass, FuyukiMeshGen curtain, FuyukiMeshGen brass, Vector3 center, Vector3 normal, float width, float height)
        {
            AddMultiPaneWindow(trim, glass, center, normal, width, height, cols: 4, rows: 5);
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float topY = center.y + height * 0.5f + 0.14f;
            // Slender antique brass curtain pole with decorative sphere finials (Refs 2, 3, 4!).
            brass.AddBox(new Vector3(center.x, topY + 0.05f, center.z) + normal * 0.16f, new Vector3(width + 0.62f, 0.055f, 0.065f), yawDeg: yaw);
            for (int s = -1; s <= 1; s += 2)
            {
                AddGlobe(brass, new Vector3(center.x, topY + 0.05f, center.z) + right * (s * (width * 0.5f + 0.34f)) + normal * 0.16f, 0.055f);
                // Smooth 7-segment overlapping scalloped Baroque valance swag curving continuously right beneath the brass rod!
                const int SwagSegs = 7;
                for (int seg = 0; seg < SwagSegs; seg++)
                {
                    float u = (seg + 0.5f) / SwagSegs;
                    float sx = s * (0.03f + u * (width * 0.50f));
                    float sag = Mathf.Sin(u * Mathf.PI) * 0.24f;
                    float tilt = -s * Mathf.Cos(u * Mathf.PI) * 20f;
                    float segW = (width * 0.52f) / SwagSegs + 0.07f;
                    float segH = 0.20f + sag * 0.75f;
                    Vector3 swPos = new Vector3(center.x, topY - segH * 0.5f + 0.02f, center.z) + right * sx + normal * (0.16f + sag * 0.10f);
                    curtain.AddBox(swPos, new Vector3(segW, segH, 0.11f), yawDeg: yaw, tiltDegX: 0f, tiltDegZ: tilt * 0.35f);
                    brass.AddBox(new Vector3(swPos.x, topY - segH + 0.01f, swPos.z) + normal * 0.01f, new Vector3(segW, 0.024f, 0.12f), yawDeg: yaw, tiltDegX: 0f, tiltDegZ: tilt);
                }
                // Gracefully gathered floor-length forest-emerald velvet drapes tied back with slender gold cord!
                float edgeX = width * 0.5f + 0.10f;
                for (int pleat = -1; pleat <= 1; pleat++)
                {
                    float po = pleat * 0.09f;
                    float pd = pleat == 0 ? 0.17f : 0.13f;
                    // Upper drape tapering inward from pole to tieback waist.
                    curtain.AddBox(new Vector3(center.x, center.y + height * 0.24f, center.z) + right * (s * (edgeX - 0.07f) + po) + normal * pd,
                        new Vector3(0.11f, height * 0.52f, 0.11f), yawDeg: yaw, tiltDegX: 0f, tiltDegZ: -s * 8f);
                    // Lower drape flaring smoothly down past the windowsill.
                    curtain.AddBox(new Vector3(center.x, center.y - height * 0.28f, center.z) + right * (s * (edgeX + 0.04f) + po * 0.85f) + normal * (pd - 0.01f),
                        new Vector3(0.11f, height * 0.52f, 0.10f), yawDeg: yaw, tiltDegX: 0f, tiltDegZ: s * 4f);
                }
                // Delicate antique gold tieback cord & hem trim.
                brass.AddBox(new Vector3(center.x, center.y - height * 0.02f, center.z) + right * (s * (edgeX + 0.03f)) + normal * 0.19f, new Vector3(0.28f, 0.055f, 0.18f), yawDeg: yaw);
                brass.AddBox(new Vector3(center.x, center.y - height * 0.54f, center.z) + right * (s * (edgeX + 0.04f)) + normal * 0.15f, new Vector3(0.32f, 0.032f, 0.14f), yawDeg: yaw);
            }
        }

        static void AddTwinWallSconce(FuyukiMeshGen brass, FuyukiMeshGen bulbs, Vector3 mountPos, Vector3 normal)
        {
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            brass.AddBox(mountPos, new Vector3(0.11f, 0.24f, 0.04f), yawDeg: yaw);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 armEnd = mountPos + normal * 0.18f + right * (s * 0.13f) + Vector3.up * 0.04f;
                brass.AddRod(mountPos + normal * 0.02f, armEnd, 0.015f, 6);
                AddGlobe(bulbs, armEnd + Vector3.up * 0.08f, 0.082f);
            }
        }

        static void AddFramedPainting(FuyukiMeshGen brass, FuyukiMeshGen canvas, Vector3 center, Vector3 normal, float width, float height)
        {
            float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            canvas.AddBox(center + normal * 0.025f, new Vector3(width - 0.14f, height - 0.14f, 0.03f), yawDeg: yaw);
            const float fw = 0.09f;
            brass.AddBox(center + Vector3.up * (height * 0.5f - fw * 0.4f) + normal * 0.04f, new Vector3(width, fw, 0.065f), yawDeg: yaw);
            brass.AddBox(center - Vector3.up * (height * 0.5f - fw * 0.4f) + normal * 0.04f, new Vector3(width, fw, 0.065f), yawDeg: yaw);
            brass.AddBox(center - right * (width * 0.5f - fw * 0.4f) + normal * 0.04f, new Vector3(fw, height, 0.065f), yawDeg: yaw);
            brass.AddBox(center + right * (width * 0.5f - fw * 0.4f) + normal * 0.04f, new Vector3(fw, height, 0.065f), yawDeg: yaw);
        }

        static void AddHorizontalRing(FuyukiMeshGen gen, Vector3 center, float radius, float tubeH, float tubeW, int segs)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs, a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 d = p1 - p0;
                gen.AddBox((p0 + p1) * 0.5f, new Vector3(tubeW, tubeH, d.magnitude + 0.015f), yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            }
        }

        static void AddGlobe(FuyukiMeshGen gen, Vector3 center, float radius)
        {
            const int Sides = 8;
            float[] ys = { -1.0f, -0.62f, 0.0f, 0.62f, 1.0f };
            float[] rs = { 0.001f, 0.78f, 1.0f, 0.78f, 0.001f };
            for (int ring = 0; ring < ys.Length - 1; ring++)
            {
                float y0 = center.y + ys[ring] * radius, y1 = center.y + ys[ring + 1] * radius;
                float r0 = rs[ring] * radius, r1 = rs[ring + 1] * radius;
                for (int s = 0; s < Sides; s++)
                {
                    float a0 = s * Mathf.PI * 2f / Sides, a1 = (s + 1) * Mathf.PI * 2f / Sides;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                    Vector3 b0 = new Vector3(center.x + c0 * r0, y0, center.z + s0 * r0);
                    Vector3 b1 = new Vector3(center.x + c1 * r0, y0, center.z + s1 * r0);
                    Vector3 t0 = new Vector3(center.x + c0 * r1, y1, center.z + s0 * r1);
                    Vector3 t1 = new Vector3(center.x + c1 * r1, y1, center.z + s1 * r1);
                    Vector3 n = ((b0 + b1 + t0 + t1) * 0.25f - center).normalized;
                    if (ring == 0) gen.AddTri(b0, t0, t1, n);
                    else if (ring == ys.Length - 2) gen.AddTri(b0, t0, b1, n);
                    else gen.AddQuad(b0, t0, t1, b1, n);
                }
            }
        }

        static void SaveMeshesAsset(List<(string name, Mesh mesh, Material mat, bool castShadows, bool isOccluder)> parts, Mesh[] extraMeshes)
        {
            if (File.Exists(MeshAssetPath))
                AssetDatabase.DeleteAsset(MeshAssetPath);

            Mesh main = null;
            void Add(Mesh mesh)
            {
                if (mesh == null || mesh.vertexCount == 0) return;
                if (main == null) { main = mesh; AssetDatabase.CreateAsset(main, MeshAssetPath); }
                else AssetDatabase.AddObjectToAsset(mesh, main);
            }
            for (int i = 0; i < parts.Count; i++) Add(parts[i].mesh);
            for (int i = 0; i < extraMeshes.Length; i++) Add(extraMeshes[i]);
            AssetDatabase.SaveAssets();
        }
    }
}
