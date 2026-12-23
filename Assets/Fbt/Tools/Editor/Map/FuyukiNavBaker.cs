using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Fbt.Tools
{
    /// <summary>
    /// Bakes Assets/Data/Resources/Maps/fuyuki.nav.bytes directly from the edited Unity map scene
    /// (port of fate-standalone/tools/map_bake/bake_nav.gd).
    /// </summary>
    public static partial class FuyukiNavBaker
    {
        public const string DefaultOutPath = "Assets/Data/Resources/Maps/fuyuki.nav.bytes";

        const float Unhit = -1e9f;
        const float WaterMaxWalkZ = 42f;
        const float MaxSubcellSpan = 46f;
        const float MaxStairSubcellSpan = 56f;
        const float MaxNeighborStep = 48f;
        const float BareSlopeMinHeight = 120f;
        const float MaxBareTerrainSpan = 12f;
        const float MaxBareTerrainOffLevel = 20f;
        const float ObstacleLow = 16f;
        const float ObstacleHigh = 96f;

        struct MeshEntry
        {
            public MeshFilter Filter;
            public int OnlySurface;   // -1 = all, -2 = steep faces only (jp_river_banks), >=0 = specific submesh
            public float MinTriH;
            public float LoPad;
            public float MaxSrcZ;
            public float MinNy;
            public bool IsPassage;
            public bool IsStair;
            public bool IsSmallObstacle;
            public bool SplitLowSmallObstacle;
        }

        [MenuItem("Fbt/Map/Bake Nav & Heights from Scene")]
        public static void BakeFromActiveScene()
        {
            var map = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (map == null)
            {
                Debug.LogError("FuyukiNavBaker: no MapWorld found in the active scene.");
                return;
            }
            Bake(map, DefaultOutPath);
        }

        [MenuItem("Fbt/Map/Bake Jump Clearance from Scene")]
        public static void BakeJumpFromActiveScene()
        {
            var map = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (map == null) throw new InvalidOperationException("Open the Fuyuki scene before baking jump clearance.");
            Bake(map, DefaultOutPath, jumpOnly: true);
        }

        public static void BakeJumpBatch()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Fuyuki.unity",
                UnityEditor.SceneManagement.OpenSceneMode.Single);
            BakeJumpFromActiveScene();
        }

        public static bool Bake(MapWorld map, string outPath = DefaultOutPath) => Bake(map, outPath, jumpOnly: false);

        static bool Bake(MapWorld map, string outPath, bool jumpOnly)
        {
            var sw = Stopwatch.StartNew();
            var meta = map.Metadata;
            if (meta == null)
            {
                Debug.LogError("FuyukiNavBaker: MapWorld.Metadata is missing.");
                return false;
            }

            if (!jumpOnly) SyncSpawnsMetadata(map, meta);

            var hdr = meta.NavHeader;
            int navW = hdr.Width > 0 ? hdr.Width : 305;
            int navH = hdr.Height > 0 ? hdr.Height : 360;
            float cell = hdr.Cell > 0f ? hdr.Cell : 64f;
            float ox = hdr.Origin.x;
            float oy = hdr.Origin.y;
            int hw = hdr.HeightWidth > 0 ? hdr.HeightWidth : 610;
            int hh = hdr.HeightHeight > 0 ? hdr.HeightHeight : 720;
            float hcell = hdr.HeightCell > 0f ? hdr.HeightCell : 32f;

            Rect arenaWalk = FindZoneWalk(meta, MapWorld.ArenaZone, meta.WalkBounds);
            Rect aotkWalk = FindZoneWalk(meta, "aotk", new Rect(-1216f, -5376f, 3008f, 1792f));
            Rect ubwWalk = FindZoneWalk(meta, "ubw", new Rect(4736f, -5888f, 2304f, 2304f));

            int hcells = hw * hh;
            var hgrid = new float[hcells];
            Array.Fill(hgrid, Unhit);
            var hhit = new byte[hcells];
            var passageH = new byte[hcells];
            var stairH = new byte[hcells];

            int ncells = navW * navH;
            var waterMask = new byte[ncells];
            var blockedArena = new byte[ncells];
            var smallBlockedArena = new byte[ncells];
            var blockedAotk = new byte[ncells];
            var blockedUbw = new byte[ncells];

            var arenaWalkMeshes = new List<MeshEntry>();
            var arenaWaterMeshes = new List<MeshEntry>();
            var arenaBlockMeshes = new List<MeshEntry>();
            var arenaSightMeshes = new List<MeshFilter>();

            CollectArenaBase(map.ArenaBase, arenaWalkMeshes, arenaWaterMeshes, arenaBlockMeshes, arenaSightMeshes);
            CollectRelief(map.Relief, arenaWalkMeshes, arenaBlockMeshes);
            CollectRiver(map.River, arenaWalkMeshes, arenaBlockMeshes);
            CollectCityDress(map.CityDress, arenaWalkMeshes, arenaBlockMeshes, arenaSightMeshes);

            var nativeRiverStairs = CollectNativeRiverStairCorridors(map.River);

            foreach (var e in arenaWalkMeshes)
                RasterizeHeightsMesh(e.Filter, e.OnlySurface, ox, oy, hw, hh, hcell, e.MinNy, e.MaxSrcZ, hgrid, hhit,
                    e.IsPassage ? passageH : null, e.IsStair ? stairH : null);
            StampAddedStairPassageSubcells(ox, oy, hw, hh, hcell, passageH, nativeRiverStairs);

            if (jumpOnly)
            {
                var existing = new MapNavGrid();
                if (!existing.TryLoadBytes(File.ReadAllBytes(outPath), out string error))
                    throw new InvalidDataException(error);
                if (existing.Width != navW || existing.Height != navH || existing.HeightWidth != hw
                    || existing.HeightHeight != hh || existing.Cell != cell || existing.HeightCell != hcell
                    || existing.OriginX != ox || existing.OriginY != oy)
                    throw new InvalidDataException("Map metadata and baked nav dimensions differ.");
                var jumpStairCorridor = BuildAddedStairCorridorMask(ox, oy, navW, navH, cell, nativeRiverStairs);
                BakeJumpClearance(existing, map, arenaWalk, arenaBlockMeshes, arenaWaterMeshes, hhit, jumpStairCorridor);
                using (var fs = File.Create(outPath))
                using (var bw = new BinaryWriter(fs))
                    existing.WriteBytes(bw);
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
                map.ReloadNav();
                return true;
            }

            var aotkBlock = new List<MeshEntry>();
            var ubwBlock = new List<MeshEntry>();
            var aotkSightMeshes = new List<MeshFilter>();
            var ubwSightMeshes = new List<MeshFilter>();
            if (map.ZonesExtra != null)
            {
                var aotk = map.ZonesExtra.Find("aotk");
                if (aotk != null)
                {
                    foreach (var mf in aotk.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
                        if (IsSightBlockerMesh(mf)) aotkSightMeshes.Add(mf);
                        var role = mf.GetComponent<MapSurfaceRole>();
                        string nm = mf.gameObject.name;
                        if (role != null && role.Role != MapSurfaceKind.Auto)
                        {
                            if (role.Role == MapSurfaceKind.WalkableGround)
                                RasterizeHeightsMesh(mf, -1, ox, oy, hw, hh, hcell, 0.45f, 4000f, hgrid, hhit);
                            else if (role.Role == MapSurfaceKind.Obstacle)
                                aotkBlock.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
                            continue;
                        }
                        if (nm.StartsWith("m_mod_", StringComparison.Ordinal))
                            RasterizeHeightsMesh(mf, -1, ox, oy, hw, hh, hcell, 0.45f, 4000f, hgrid, hhit);
                        else if (nm.StartsWith("o_", StringComparison.Ordinal) && !nm.StartsWith("o_ubw_gear", StringComparison.Ordinal))
                            aotkBlock.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
                    }
                }
                var ubw = map.ZonesExtra.Find("ubw");
                if (ubw != null)
                {
                    foreach (var mf in ubw.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
                        if (IsSightBlockerMesh(mf)) ubwSightMeshes.Add(mf);
                        var role = mf.GetComponent<MapSurfaceRole>();
                        string nm = mf.gameObject.name;
                        if (role != null && role.Role != MapSurfaceKind.Auto)
                        {
                            if (role.Role == MapSurfaceKind.WalkableGround)
                                RasterizeHeightsMesh(mf, -1, ox, oy, hw, hh, hcell, 0.45f, 4000f, hgrid, hhit);
                            else if (role.Role == MapSurfaceKind.Obstacle)
                                ubwBlock.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
                            continue;
                        }
                        if (nm.StartsWith("m_mod_", StringComparison.Ordinal) || nm.StartsWith("m_ubw_", StringComparison.Ordinal))
                            RasterizeHeightsMesh(mf, -1, ox, oy, hw, hh, hcell, 0.45f, 4000f, hgrid, hhit);
                    }
                }
            }

            var rawHhit = (byte[])hhit.Clone();
            FillMissingHeights(hgrid, hhit, hw, hh);
            BridgeSingleCellTrenches(hgrid, hw, hh);

            var addedStairCorridor = BuildAddedStairCorridorMask(ox, oy, navW, navH, cell, nativeRiverStairs);
            foreach (var e in arenaBlockMeshes)
            {
                if (e.OnlySurface != -2)
                    RasterizeObstacles(e.Filter, e.OnlySurface, e.MinTriH, e.LoPad, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid,
                        e.IsSmallObstacle ? smallBlockedArena : blockedArena,
                        lowSmallBlocked: e.SplitLowSmallObstacle ? smallBlockedArena : null);
            }
            foreach (var e in arenaBlockMeshes)
            {
                if (e.OnlySurface == -2)
                    RasterizeObstacles(e.Filter, e.OnlySurface, e.MinTriH, e.LoPad, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid,
                        e.IsSmallObstacle ? smallBlockedArena : blockedArena, addedStairCorridor,
                        lowSmallBlocked: e.SplitLowSmallObstacle ? smallBlockedArena : null);
            }
            var allBlockedArena = new byte[ncells];
            for (int i = 0; i < ncells; i++)
                if (blockedArena[i] != 0 || smallBlockedArena[i] != 0) allBlockedArena[i] = 1;
            foreach (var e in aotkBlock)
                RasterizeObstacles(e.Filter, -1, 0f, ObstacleLow, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid, blockedAotk);
            foreach (var e in ubwBlock)
                RasterizeObstacles(e.Filter, -1, 0f, ObstacleLow, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid, blockedUbw);

            var sightBlockedArena = new byte[ncells];
            var sightBlockedAotk = new byte[ncells];
            var sightBlockedUbw = new byte[ncells];
            var sightCellMask = new ushort[ncells];
            var sightCellMinZ = new float[ncells];
            var sightCellMaxZ = new float[ncells];
            var sightTouched = new List<int>(256);
            foreach (var mf in arenaSightMeshes)
                RasterizeSightBlockers(mf, ox, oy, navW, navH, cell, hw, hh, hgrid, sightBlockedArena, sightCellMask, sightCellMinZ, sightCellMaxZ, sightTouched);
            foreach (var mf in aotkSightMeshes)
                RasterizeSightBlockers(mf, ox, oy, navW, navH, cell, hw, hh, hgrid, sightBlockedAotk, sightCellMask, sightCellMinZ, sightCellMaxZ, sightTouched);
            foreach (var mf in ubwSightMeshes)
                RasterizeSightBlockers(mf, ox, oy, navW, navH, cell, hw, hh, hgrid, sightBlockedUbw, sightCellMask, sightCellMinZ, sightCellMaxZ, sightTouched);

            var zones = new byte[ncells];
            var flags = new byte[ncells];

            Vector2 arenaSeed = meta.LeftSpawns != null && meta.LeftSpawns.Length > 0
                ? new Vector2(meta.LeftSpawns[0].x, meta.LeftSpawns[0].y)
                : new Vector2(-5266.7f, 594.7f);

            var arenaCands = BuildCandidates(arenaWalk, allBlockedArena, waterMask, ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false,
                passageH, stairH, blockBareSlopes: true);
            var arenaIsland = FloodIsland(arenaCands, arenaSeed, ox, oy, navW, navH, cell, hw, hgrid);

            var arenaCandsNoSmall = BuildCandidates(arenaWalk, blockedArena, waterMask, ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false,
                passageH, stairH, blockBareSlopes: true);
            var arenaIslandNoSmall = FloodIsland(arenaCandsNoSmall, arenaSeed, ox, oy, navW, navH, cell, hw, hgrid);

            var aotkCands = BuildCandidates(aotkWalk, blockedAotk, Array.Empty<byte>(), ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false);
            var aotkIsland = FloodIsland(aotkCands, new Vector2(288f, -4504f), ox, oy, navW, navH, cell, hw, hgrid);

            var ubwCands = BuildCandidates(ubwWalk, blockedUbw, Array.Empty<byte>(), ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false);
            var ubwIsland = FloodIsland(ubwCands, new Vector2(5926f, -4837f), ox, oy, navW, navH, cell, hw, hgrid);

            var treeMask = BuildTreeMask(map.Trees, ox, oy, navW, navH, cell);
            var roadMask = new byte[ncells];
            foreach (var e in arenaWalkMeshes)
                if (IsRoadGroundMesh(e.Filter.gameObject.name))
                    RasterizeRoadMask(e.Filter, e.OnlySurface, ox, oy, navW, navH, cell, roadMask);

            int arenaCells = 0, aotkCells = 0, ubwCells = 0, treesInArena = 0, sightBlockedCells = 0, dashPassableCells = 0, roadCells = 0;
            for (int idx = 0; idx < ncells; idx++)
            {
                if (arenaIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneArena; flags[idx] = MapNavGrid.NavWalkable; arenaCells++; }
                else if (aotkIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneAotk; flags[idx] = MapNavGrid.NavWalkable; aotkCells++; }
                else if (ubwIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneUbw; flags[idx] = MapNavGrid.NavWalkable; ubwCells++; }
                if ((flags[idx] & MapNavGrid.NavWalkable) == 0 && arenaIslandNoSmall[idx] == 1)
                {
                    flags[idx] |= MapNavGrid.NavDashPassable;
                    dashPassableCells++;
                }
                if ((flags[idx] & MapNavGrid.NavWalkable) == 0
                    && (sightBlockedArena[idx] == 1 || sightBlockedAotk[idx] == 1 || sightBlockedUbw[idx] == 1))
                {
                    flags[idx] |= MapNavGrid.NavSightBlocked;
                    sightBlockedCells++;
                }
                if (treeMask[idx] == 1)
                {
                    flags[idx] |= MapNavGrid.NavTree;
                    if (zones[idx] == MapNavGrid.ZoneArena) treesInArena++;
                }
                if (roadMask[idx] == 1 && zones[idx] == MapNavGrid.ZoneArena)
                {
                    flags[idx] |= MapNavGrid.NavRoad;
                    roadCells++;
                }
            }

            int snowCells = StampSnowArena(ox, oy, navW, navH, cell, hw, hh, hcell, zones, flags, hgrid);
            int duelCells = StampDuelZone(ox, oy, navW, navH, cell, hw, hh, hcell, zones, flags, hgrid);

            var grid = MapNavGrid.Create(navW, navH, cell, ox, oy, hw, hh, hcell, flags, zones, hgrid);
            BakeJumpClearance(grid, map, arenaWalk, arenaBlockMeshes, arenaWaterMeshes, rawHhit, addedStairCorridor);
            var interactiveProps = ExtractInteractiveProps(map, arenaWalk, grid);
            grid.SetProps(interactiveProps);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var fs = File.Create(outPath))
            using (var bw = new BinaryWriter(fs))
                grid.WriteBytes(bw);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            map.NavAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(outPath);
            map.ReloadNav();
            EditorUtility.SetDirty(map);

            Debug.Log($"FuyukiNavBaker: baked {outPath} in {sw.ElapsedMilliseconds} ms | arena={arenaCells} (trees={treesInArena}, roads={roadCells}, sightBlocked={sightBlockedCells}, dashPassable={dashPassableCells}, props={interactiveProps.Length}), aotk={aotkCells}, ubw={ubwCells}, snow={snowCells}, duel={duelCells}");
            return true;
        }

        static void SyncSpawnsMetadata(MapWorld map, MapMetadata meta)
        {
            if (map.SpawnsRoot == null) return;
            var left = ReadSpawnGroup(map.SpawnsRoot.Find("Left"));
            var right = ReadSpawnGroup(map.SpawnsRoot.Find("Right"));
            if (left.Length > 0) meta.LeftSpawns = left;
            if (right.Length > 0) meta.RightSpawns = right;
            EditorUtility.SetDirty(meta);
        }

        static Vector3[] ReadSpawnGroup(Transform group)
        {
            if (group == null || group.childCount == 0) return Array.Empty<Vector3>();
            var list = new Vector3[group.childCount];
            for (int i = 0; i < group.childCount; i++)
            {
                var p = group.GetChild(i).position / WorldScale.MetersPerUnit;
                list[i] = new Vector3(p.x, p.z, p.y);
            }
            return list;
        }

        static Rect FindZoneWalk(MapMetadata meta, string zoneName, Rect fallback)
        {
            if (meta.Zones != null)
            {
                foreach (var z in meta.Zones)
                {
                    if (string.Equals(z.Name, zoneName, StringComparison.Ordinal))
                        return z.WalkBounds.width > 0f ? z.WalkBounds : fallback;
                }
            }
            return fallback;
        }

        static bool IsActiveUnder(Transform t, Transform root)
        {
            for (var cur = t; cur != null; cur = cur.parent)
            {
                if (!cur.gameObject.activeSelf) return false;
                if (cur == root) return true;
            }
            return true;
        }

        static void CollectArenaBase(Transform root, List<MeshEntry> walk, List<MeshEntry> water, List<MeshEntry> block, List<MeshFilter> sight)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!IsActiveUnder(mf.transform, root) || mf.sharedMesh == null) continue;
                if (IsSightBlockerMesh(mf)) sight.Add(mf);
                var role = mf.GetComponent<MapSurfaceRole>();
                if (role != null && role.Role != MapSurfaceKind.Auto)
                {
                    AddByRole(mf, role.Role, walk, water, block);
                    continue;
                }
                string nm = mf.gameObject.name;
                if (nm.StartsWith("m_water_", StringComparison.Ordinal))
                    water.Add(new MeshEntry { Filter = mf, OnlySurface = -1 });
                else if (IsArenaBaseGround(nm))
                {
                    float maxZ = nm.StartsWith("o_unnamed_7226_7_hammer_mesh_4", StringComparison.Ordinal) ? 400f : 4000f;
                    walk.Add(new MeshEntry { Filter = mf, OnlySurface = -1, MinNy = 0.45f, MaxSrcZ = maxZ, IsPassage = true });
                }
                else if (!IsIgnoredArenaMesh(nm))
                {
                    float loPad = nm.StartsWith("o_unnamed_7226_7_hammer_mesh_2", StringComparison.Ordinal) ? 6f : ObstacleLow;
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = loPad, IsSmallObstacle = IsSmallDashObstacleMesh(nm) });
                }
            }
        }

        static void CollectRelief(Transform root, List<MeshEntry> walk, List<MeshEntry> block)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!IsActiveUnder(mf.transform, root) || mf.sharedMesh == null) continue;
                var role = mf.GetComponent<MapSurfaceRole>();
                if (role != null && role.Role != MapSurfaceKind.Auto)
                {
                    AddByRole(mf, role.Role, walk, null, block);
                    continue;
                }
                string nm = mf.gameObject.name;
                if (nm.StartsWith("relief_", StringComparison.Ordinal))
                    walk.Add(new MeshEntry { Filter = mf, OnlySurface = -1, MinNy = 0.35f, MaxSrcZ = 4000f });
                else if (nm.StartsWith("steps_", StringComparison.Ordinal))
                    walk.Add(new MeshEntry { Filter = mf, OnlySurface = -1, MinNy = 0.35f, MaxSrcZ = 4000f, IsPassage = true, IsStair = true });
                else if (nm == "extra_stairs")
                    walk.Add(new MeshEntry { Filter = mf, OnlySurface = 0, MinNy = 0.45f, MaxSrcZ = 4000f, IsPassage = true, IsStair = true });
                else if (nm.StartsWith("walls_", StringComparison.Ordinal))
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
            }
        }

        static void CollectRiver(Transform root, List<MeshEntry> walk, List<MeshEntry> block)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!IsActiveUnder(mf.transform, root) || mf.sharedMesh == null) continue;
                var role = mf.GetComponent<MapSurfaceRole>();
                if (role != null && role.Role != MapSurfaceKind.Auto)
                {
                    AddByRole(mf, role.Role, walk, null, block);
                    continue;
                }
                string nm = mf.gameObject.name;
                if (nm == "jp_stone_bridge")
                {
                    walk.Add(new MeshEntry { Filter = mf, OnlySurface = 0, MinNy = 0.45f, MaxSrcZ = 400f, IsPassage = true });
                    for (int s = 1; s < mf.sharedMesh.subMeshCount; s++)
                        block.Add(new MeshEntry { Filter = mf, OnlySurface = s, LoPad = ObstacleLow });
                }
                else if (nm == "jp_river_rail")
                {
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
                }
                else if (nm == "jp_river_banks")
                {
                    // Terraced river-bank steps (submeshes 0/3/5), upper west terrace (6/7 flat treads),
                    // and embedded concrete staircases (9/11) are all walkable stair passages.
                    int[] walkSubs = { 0, 3, 5, 6, 7, 9, 11 };
                    foreach (int s in walkSubs)
                    {
                        if (mf.sharedMesh.subMeshCount > s)
                            walk.Add(new MeshEntry { Filter = mf, OnlySurface = s, MinNy = 0.35f, MaxSrcZ = 4000f, IsPassage = true, IsStair = true });
                    }
                    // MinTriH = 50 ignores modular terrace under-skirts & water-edge skirts (46-47 u in submeshes 1/2/7/8)
                    // while keeping all vertical concrete retaining walls (56-253 u in submeshes 12/13/17).
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -2, MinTriH = 50f, LoPad = ObstacleLow });
                }
            }
        }

        static void CollectCityDress(Transform root, List<MeshEntry> walk, List<MeshEntry> block, List<MeshFilter> sight)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!IsActiveUnder(mf.transform, root) || mf.sharedMesh == null) continue;
                if (IsSightBlockerMesh(mf)) sight.Add(mf);
                var role = mf.GetComponent<MapSurfaceRole>();
                if (role != null && role.Role != MapSurfaceKind.Auto)
                {
                    AddByRole(mf, role.Role, walk, null, block);
                    continue;
                }
                string nm = mf.gameObject.name;
                if (nm == "poles_and_wires") continue;
                float loPad = nm == "o_jp_ryuudou_gate" ? 24f : ObstacleLow;
                block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = loPad, IsSmallObstacle = IsSmallDashObstacleMesh(nm) });
            }
        }

        static float WorldBoundsHeightMeters(MeshFilter mf)
        {
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector3 e = b.extents;
            return 2f * (Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z);
        }

        static bool IsSightBlockerMesh(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null) return false;
            if (WorldBoundsHeightMeters(mf) < 2.2f) return false;
            var role = mf.GetComponent<MapSurfaceRole>();
            if (role != null && role.Role != MapSurfaceKind.Auto)
                return role.Role == MapSurfaceKind.Obstacle && role.IsOccluder;
            string nm = mf.gameObject.name;
            return nm.StartsWith("o_", StringComparison.Ordinal) && !IsExcludedSightBlockerName(nm);
        }

        static bool IsExcludedSightBlockerName(string nm) =>
            nm.StartsWith("o_light_pole", StringComparison.Ordinal)
            || nm.StartsWith("o_harincity_", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_fountain", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_arch_bridge", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_ryuudou_gate", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_miyama_arcade", StringComparison.Ordinal)
            || nm.StartsWith("o_ubw_gear", StringComparison.Ordinal)
            || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_2", StringComparison.Ordinal)
            || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_4", StringComparison.Ordinal)
            || nm.StartsWith("jp_", StringComparison.Ordinal);

        static void AddByRole(MeshFilter mf, MapSurfaceKind role, List<MeshEntry> walk, List<MeshEntry> water, List<MeshEntry> block)
        {
            switch (role)
            {
                case MapSurfaceKind.WalkableGround:
                    string nm = mf.gameObject.name;
                    bool isStair = nm.IndexOf("stair", StringComparison.OrdinalIgnoreCase) >= 0
                        || nm.StartsWith("steps_", StringComparison.Ordinal);
                    walk?.Add(new MeshEntry { Filter = mf, OnlySurface = -1, MinNy = 0.35f, MaxSrcZ = 4000f, IsPassage = true, IsStair = isStair });
                    break;
                case MapSurfaceKind.Water:
                    water?.Add(new MeshEntry { Filter = mf, OnlySurface = -1 });
                    break;
                case MapSurfaceKind.Obstacle:
                    string obsName = mf.gameObject.name;
                    block?.Add(new MeshEntry
                    {
                        Filter = mf,
                        OnlySurface = -1,
                        LoPad = ObstacleLow,
                        IsSmallObstacle = IsSmallDashObstacleMesh(obsName),
                        SplitLowSmallObstacle = obsName == "sr_upper_walls" || obsName == "sr_rail_posts",
                    });
                    break;
            }
        }

        static bool IsSmallDashObstacleMesh(string nm) =>
            nm == "vending_machines"
            || nm == "jp_cars"
            || nm.StartsWith("o_harincity_", StringComparison.Ordinal)
            || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_2", StringComparison.Ordinal)
            || nm == "NorthParkGraniteObs"
            || nm == "NorthParkTimberObs"
            || nm == "RyuudouCourtyardGraniteObs"
            || nm == "RyuudouCourtyardStoneObs"
            || nm == "RyuudouCourtyardWoodObs"
            || nm == "RyuudouBronzeAndIron"
            || nm == "GraveyardCentralMemorial"
            || nm == "EmiyaCourtyardStone"
            || nm == "SWRailPlinths"
            || nm == "SchoolAthleticGoalsAndBars"
            || nm == "GraveyardMonuments"
            || nm == "SWParkNoticeKiosk"
            || nm == "NEPortCargoWood"
            || nm == "SouthFountainLampPlinths"
            || nm.StartsWith("MatouCourtyardObs_", StringComparison.Ordinal)
            || nm.StartsWith("SouthPlaygroundObs_", StringComparison.Ordinal)
            || nm == "o_jp_ryuudou_gate"
            || nm == "o_jp_miyama_arcade"
            || nm.StartsWith("m_urn001_", StringComparison.Ordinal)
            || nm.StartsWith("o_statue005_", StringComparison.Ordinal)
            || nm.StartsWith("m_shop_set_seat001_", StringComparison.Ordinal)
            || nm.StartsWith("o_gravestones001_", StringComparison.Ordinal);

        static bool IsRoadGroundMesh(string nm) =>
            nm == "m_road_asphalt"
            || nm == "m_road_asphalt_plain"
            || nm == "NorthRiverRoadBridgeDeck"
            || nm == "FuyukiPipeBridgeDeck"
            || nm == "CastleApproachRoad"
            || nm == "jp_stone_bridge";

        static bool IsArenaBaseGround(string nm) =>
            nm == "m_road_asphalt"
            || nm == "m_road_asphalt_plain"
            || nm == "m_road_walk"
            || nm.StartsWith("m_bridgepavement", StringComparison.Ordinal)
            || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_4", StringComparison.Ordinal)
            || nm.StartsWith("m_ryuu6", StringComparison.Ordinal)
            || nm.StartsWith("m_ryuu7", StringComparison.Ordinal)
            || nm.StartsWith("m_bad_stonefloor", StringComparison.Ordinal)
            || nm.StartsWith("m_stonefloor", StringComparison.Ordinal);

        static bool IsIgnoredArenaMesh(string nm)
        {
            if (nm == "m_road_curb" || nm == "m_road_marking") return true;
            if (nm.StartsWith("o_light_pole", StringComparison.Ordinal) || nm.StartsWith("m_path_border", StringComparison.Ordinal)) return true;
            string[] prefixes =
            {
                "m_petals", "m_leaves", "m_puddle", "m_dust", "m_vapor", "m_light",
                "m_grass", "m_flowers", "m_fern", "m_plants", "m_bush", "m_mushrooms", "m_lily",
                "m_journey_ivy", "m_tree_oak_leaves", "m_tree_pine_frond", "m_log0",
                "m_wood", "m_campfire_rocks", "m_riveredge_rocks_small", "m_merchant_debris"
            };
            foreach (var p in prefixes)
            {
                if (nm.StartsWith(p, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        static void RasterizeHeightsMesh(MeshFilter mf, int onlySurf, float ox, float oy,
            int hw, int hh, float hcell, float minNy, float maxSrcZ, float[] hgrid, byte[] hhit,
            byte[] passageH = null, byte[] stairH = null)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            float u = WorldScale.MetersPerUnit;

            int s0 = onlySurf < 0 ? 0 : onlySurf;
            int s1 = onlySurf < 0 ? mesh.subMeshCount - 1 : onlySurf;
            for (int s = s0; s <= s1 && s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[i0]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[i1]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[i2]);
                    float ny;
                    if (hasNorms)
                    {
                        Vector3 n = xf.MultiplyVector(norms[i0] + norms[i1] + norms[i2]).normalized;
                        ny = n.y;
                    }
                    else
                    {
                        Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                        float ln = fn.magnitude;
                        if (ln < 1e-9f) continue;
                        ny = Mathf.Abs(fn.y / ln);
                    }
                    if (ny < minNy) continue;

                    float x0 = w0.x / u, y0 = w0.z / u, z0 = w0.y / u;
                    float x1 = w1.x / u, y1 = w1.z / u, z1 = w1.y / u;
                    float x2 = w2.x / u, y2 = w2.z / u, z2 = w2.y / u;
                    if (Mathf.Max(z0, Mathf.Max(z1, z2)) > maxSrcZ) continue;
                    StampHeightTri(x0, y0, z0, x1, y1, z1, x2, y2, z2, ox, oy, hw, hh, hcell, hgrid, hhit, passageH, stairH);
                }
            }
        }

        static void StampHeightTri(float x0, float y0, float z0, float x1, float y1, float z1,
            float x2, float y2, float z2, float ox, float oy, int hw, int hh, float hcell,
            float[] hgrid, byte[] hhit, byte[] passageH, byte[] stairH)
        {
            float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
            float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
            float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
            float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
            int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / hcell));
            int c1 = Mathf.Min(hw - 1, Mathf.FloorToInt((maxx - ox) / hcell));
            int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / hcell));
            int r1 = Mathf.Min(hh - 1, Mathf.FloorToInt((maxy - oy) / hcell));

            float den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2);
            if (Mathf.Abs(den) > 1e-6f)
            {
                float invDen = 1f / den;
                for (int r = r0; r <= r1; r++)
                {
                    float py = oy + (r + 0.5f) * hcell;
                    int rowOff = r * hw;
                    for (int c = c0; c <= c1; c++)
                    {
                        float px = ox + (c + 0.5f) * hcell;
                        float l0 = ((y1 - y2) * (px - x2) + (x2 - x1) * (py - y2)) * invDen;
                        if (l0 < -0.02f) continue;
                        float l1 = ((y2 - y0) * (px - x2) + (x0 - x2) * (py - y2)) * invDen;
                        if (l1 < -0.02f) continue;
                        float l2 = 1f - l0 - l1;
                        if (l2 < -0.02f) continue;
                        float pz = z0 * l0 + z1 * l1 + z2 * l2;
                        int idx = rowOff + c;
                        bool exposed = pz >= hgrid[idx] - 16f;
                        if (pz > hgrid[idx]) { hgrid[idx] = pz; hhit[idx] = 1; }
                        if (exposed)
                        {
                            if (passageH != null) passageH[idx] = 1;
                            if (stairH != null) stairH[idx] = 1;
                        }
                    }
                }
            }
            // Center-only sampling avoids 1-cell sawtooth overhang from edge vertices onto lower layers.
        }

        static void FillMissingHeights(float[] hgrid, byte[] hhit, int hw, int hh)
        {
            var queue = new int[hw * hh];
            int qh = 0, qt = 0;
            for (int i = 0; i < hgrid.Length; i++)
                if (hhit[i] != 0) queue[qt++] = i;

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = queue[qh++];
                int r = cur / hw;
                int c = cur % hw;
                float val = hgrid[cur];
                for (int d = 0; d < 4; d++)
                {
                    int nc = c + dx[d], nr = r + dy[d];
                    if (nc < 0 || nr < 0 || nc >= hw || nr >= hh) continue;
                    int ni = nr * hw + nc;
                    if (hhit[ni] == 0) { hhit[ni] = 1; hgrid[ni] = val; queue[qt++] = ni; }
                }
            }
        }

        static void BridgeSingleCellTrenches(float[] hgrid, int hw, int hh)
        {
            var src = (float[])hgrid.Clone();
            for (int r = 1; r < hh - 1; r++)
            {
                int rowOff = r * hw;
                for (int c = 1; c < hw - 1; c++)
                {
                    int idx = rowOff + c;
                    float h = src[idx];
                    float hL = src[idx - 1], hR = src[idx + 1];
                    float hD = src[idx - hw], hU = src[idx + hw];
                    bool dipX = Mathf.Abs(hL - hR) <= 24f && Mathf.Min(hL, hR) - h > 16f;
                    bool dipY = Mathf.Abs(hD - hU) <= 24f && Mathf.Min(hD, hU) - h > 16f;
                    if (!dipX && !dipY) continue;
                    hgrid[idx] = dipX && dipY
                        ? Mathf.Max(0.5f * (hL + hR), 0.5f * (hD + hU))
                        : (dipX ? 0.5f * (hL + hR) : 0.5f * (hD + hU));
                }
            }
        }

        static int StampSnowArena(
            float ox, float oy, int navW, int navH, float cell,
            int hw, int hh, float hcell,
            byte[] zones, byte[] flags, float[] hgrid)
        {
            var center = MapNavGrid.SnowArenaCenter;
            float walkR = MapNavGrid.SnowArenaWalkRadius;
            float walkRSq = walkR * walkR;
            int c0 = Mathf.Max(0, Mathf.FloorToInt((center.X - walkR - ox) / cell));
            int c1 = Mathf.Min(navW - 1, Mathf.CeilToInt((center.X + walkR - ox) / cell));
            int r0 = Mathf.Max(0, Mathf.FloorToInt((center.Y - walkR - oy) / cell));
            int r1 = Mathf.Min(navH - 1, Mathf.CeilToInt((center.Y + walkR - oy) / cell));

            int count = 0;
            for (int r = r0; r <= r1; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                float dy = cy - center.Y;
                int rowOff = r * navW;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    float dx = cx - center.X;
                    if (dx * dx + dy * dy > walkRSq) continue;
                    int idx = rowOff + c;
                    if (zones[idx] != MapNavGrid.ZoneOutside) continue;
                    zones[idx] = MapNavGrid.ZoneSnow;
                    flags[idx] = MapNavGrid.NavWalkable;
                    count++;
                }
            }

            float heightR = walkR + 512f;
            float heightRSq = heightR * heightR;
            int hc0 = Mathf.Max(0, Mathf.FloorToInt((center.X - heightR - ox) / hcell));
            int hc1 = Mathf.Min(hw - 1, Mathf.CeilToInt((center.X + heightR - ox) / hcell));
            int hr0 = Mathf.Max(0, Mathf.FloorToInt((center.Y - heightR - oy) / hcell));
            int hr1 = Mathf.Min(hh - 1, Mathf.CeilToInt((center.Y + heightR - oy) / hcell));
            for (int r = hr0; r <= hr1; r++)
            {
                float hy = oy + (r + 0.5f) * hcell;
                float dy = hy - center.Y;
                int rowOff = r * hw;
                for (int c = hc0; c <= hc1; c++)
                {
                    float hx = ox + (c + 0.5f) * hcell;
                    float dx = hx - center.X;
                    if (dx * dx + dy * dy <= heightRSq)
                        hgrid[rowOff + c] = MapNavGrid.SnowArenaGroundHeight;
                }
            }
            return count;
        }

        static int StampDuelZone(
            float ox, float oy, int navW, int navH, float cell,
            int hw, int hh, float hcell,
            byte[] zones, byte[] flags, float[] hgrid)
        {
            var arenaC = MapNavGrid.DuelArenaCenter;
            float walkRY = MapNavGrid.DuelArenaWalkRadiusY;
            var lobby0 = MapNavGrid.DuelLobby0Center;
            var lobby1 = MapNavGrid.DuelLobby1Center;
            float lobbyHalf = MapNavGrid.DuelLobbyHalfSize;
            float wallHalf = lobbyHalf + cell * 1.5f;

            float pad = cell * 2f;
            int c0 = Mathf.Max(0, Mathf.FloorToInt((lobby0.X - lobbyHalf - pad - ox) / cell));
            int c1 = Mathf.Min(navW - 1, Mathf.CeilToInt((lobby1.X + lobbyHalf + pad - ox) / cell));
            int r0 = Mathf.Max(0, Mathf.FloorToInt((arenaC.Y - walkRY - pad - oy) / cell));
            int r1 = Mathf.Min(navH - 1, Mathf.CeilToInt((arenaC.Y + walkRY + pad - oy) / cell));

            int count = 0;
            for (int r = r0; r <= r1; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                int rowOff = r * navW;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    int idx = rowOff + c;
                    if (zones[idx] != MapNavGrid.ZoneOutside) continue;

                    if (MapNavGrid.IsInsideDuelArena(cx, cy))
                    {
                        zones[idx] = MapNavGrid.ZoneDuel;
                        if (MapNavGrid.IsInsideDuelArenaPillar(cx, cy))
                        {
                            flags[idx] = MapNavGrid.NavSightBlocked;
                        }
                        else
                        {
                            flags[idx] = MapNavGrid.NavWalkable;
                            count++;
                        }
                        continue;
                    }
                    if (Mathf.Abs(cx - lobby0.X) <= lobbyHalf && Mathf.Abs(cy - lobby0.Y) <= lobbyHalf)
                    {
                        zones[idx] = MapNavGrid.ZoneDuelLobby0;
                        if (!MapNavGrid.IsInsideDuelMerchantStall(0, cx, cy))
                        {
                            flags[idx] = MapNavGrid.NavWalkable;
                            count++;
                        }
                        else
                        {
                            flags[idx] = 0;
                        }
                        continue;
                    }
                    if (Mathf.Abs(cx - lobby1.X) <= lobbyHalf && Mathf.Abs(cy - lobby1.Y) <= lobbyHalf)
                    {
                        zones[idx] = MapNavGrid.ZoneDuelLobby1;
                        if (!MapNavGrid.IsInsideDuelMerchantStall(1, cx, cy))
                        {
                            flags[idx] = MapNavGrid.NavWalkable;
                            count++;
                        }
                        else
                        {
                            flags[idx] = 0;
                        }
                        continue;
                    }
                    if ((Mathf.Abs(cx - lobby0.X) <= wallHalf && Mathf.Abs(cy - lobby0.Y) <= wallHalf)
                        || (Mathf.Abs(cx - lobby1.X) <= wallHalf && Mathf.Abs(cy - lobby1.Y) <= wallHalf))
                    {
                        flags[idx] |= MapNavGrid.NavSightBlocked;
                    }
                }
            }

            float hPad = 512f;
            int hc0 = Mathf.Max(0, Mathf.FloorToInt((lobby0.X - lobbyHalf - hPad - ox) / hcell));
            int hc1 = Mathf.Min(hw - 1, Mathf.CeilToInt((lobby1.X + lobbyHalf + hPad - ox) / hcell));
            int hr0 = Mathf.Max(0, Mathf.FloorToInt((arenaC.Y - walkRY - hPad - oy) / hcell));
            int hr1 = Mathf.Min(hh - 1, Mathf.CeilToInt((arenaC.Y + walkRY + hPad - oy) / hcell));
            for (int r = hr0; r <= hr1; r++)
            {
                int rowOff = r * hw;
                for (int c = hc0; c <= hc1; c++)
                    hgrid[rowOff + c] = MapNavGrid.DuelZoneGroundHeight;
            }
            return count;
        }

    }
}
