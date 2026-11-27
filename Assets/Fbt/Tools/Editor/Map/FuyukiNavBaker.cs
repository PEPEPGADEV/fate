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
    public static class FuyukiNavBaker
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

        public static bool Bake(MapWorld map, string outPath = DefaultOutPath)
        {
            var sw = Stopwatch.StartNew();
            var meta = map.Metadata;
            if (meta == null)
            {
                Debug.LogError("FuyukiNavBaker: MapWorld.Metadata is missing.");
                return false;
            }

            SyncSpawnsMetadata(map, meta);

            var hdr = meta.NavHeader;
            int navW = hdr.Width > 0 ? hdr.Width : 305;
            int navH = hdr.Height > 0 ? hdr.Height : 308;
            float cell = hdr.Cell > 0f ? hdr.Cell : 64f;
            float ox = hdr.Origin.x;
            float oy = hdr.Origin.y;
            int hw = hdr.HeightWidth > 0 ? hdr.HeightWidth : 610;
            int hh = hdr.HeightHeight > 0 ? hdr.HeightHeight : 616;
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
            var blockedAotk = new byte[ncells];
            var blockedUbw = new byte[ncells];

            var arenaWalkMeshes = new List<MeshEntry>();
            var arenaWaterMeshes = new List<MeshEntry>();
            var arenaBlockMeshes = new List<MeshEntry>();

            CollectArenaBase(map.ArenaBase, arenaWalkMeshes, arenaWaterMeshes, arenaBlockMeshes);
            CollectRelief(map.Relief, arenaWalkMeshes, arenaBlockMeshes);
            CollectRiver(map.River, arenaWalkMeshes, arenaBlockMeshes);
            CollectCityDress(map.CityDress, arenaWalkMeshes, arenaBlockMeshes);

            var nativeRiverStairs = CollectNativeRiverStairCorridors(map.River);

            foreach (var e in arenaWalkMeshes)
                RasterizeHeightsMesh(e.Filter, e.OnlySurface, ox, oy, hw, hh, hcell, e.MinNy, e.MaxSrcZ, hgrid, hhit,
                    e.IsPassage ? passageH : null, e.IsStair ? stairH : null);
            StampAddedStairPassageSubcells(ox, oy, hw, hh, hcell, passageH, nativeRiverStairs);

            var aotkBlock = new List<MeshEntry>();
            var ubwBlock = new List<MeshEntry>();
            if (map.ZonesExtra != null)
            {
                var aotk = map.ZonesExtra.Find("aotk");
                if (aotk != null)
                {
                    foreach (var mf in aotk.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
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

            var addedStairCorridor = BuildAddedStairCorridorMask(ox, oy, navW, navH, cell, nativeRiverStairs);
            foreach (var e in arenaBlockMeshes)
                RasterizeObstacles(e.Filter, e.OnlySurface, e.MinTriH, e.LoPad, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid, blockedArena,
                    e.OnlySurface == -2 ? addedStairCorridor : null);
            foreach (var e in aotkBlock)
                RasterizeObstacles(e.Filter, -1, 0f, ObstacleLow, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid, blockedAotk);
            foreach (var e in ubwBlock)
                RasterizeObstacles(e.Filter, -1, 0f, ObstacleLow, ox, oy, navW, navH, cell, hw, hh, hcell, hgrid, blockedUbw);

            var zones = new byte[ncells];
            var flags = new byte[ncells];

            Vector2 arenaSeed = meta.LeftSpawns != null && meta.LeftSpawns.Length > 0
                ? new Vector2(meta.LeftSpawns[0].x, meta.LeftSpawns[0].y)
                : new Vector2(-5266.7f, 594.7f);

            var arenaCands = BuildCandidates(arenaWalk, blockedArena, waterMask, ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false,
                passageH, stairH, blockBareSlopes: true);
            var arenaIsland = FloodIsland(arenaCands, arenaSeed, ox, oy, navW, navH, cell, hw, hgrid);

            var aotkCands = BuildCandidates(aotkWalk, blockedAotk, Array.Empty<byte>(), ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false);
            var aotkIsland = FloodIsland(aotkCands, new Vector2(288f, -4504f), ox, oy, navW, navH, cell, hw, hgrid);

            var ubwCands = BuildCandidates(ubwWalk, blockedUbw, Array.Empty<byte>(), ox, oy, navW, navH, cell, hw, hgrid, rawHhit, false);
            var ubwIsland = FloodIsland(ubwCands, new Vector2(5926f, -4837f), ox, oy, navW, navH, cell, hw, hgrid);

            var treeMask = BuildTreeMask(map.Trees, ox, oy, navW, navH, cell);

            int arenaCells = 0, aotkCells = 0, ubwCells = 0, treesInArena = 0;
            for (int idx = 0; idx < ncells; idx++)
            {
                if (arenaIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneArena; flags[idx] = MapNavGrid.NavWalkable; arenaCells++; }
                else if (aotkIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneAotk; flags[idx] = MapNavGrid.NavWalkable; aotkCells++; }
                else if (ubwIsland[idx] == 1) { zones[idx] = MapNavGrid.ZoneUbw; flags[idx] = MapNavGrid.NavWalkable; ubwCells++; }
                if (treeMask[idx] == 1)
                {
                    flags[idx] |= MapNavGrid.NavTree;
                    if (zones[idx] == MapNavGrid.ZoneArena) treesInArena++;
                }
            }

            var grid = MapNavGrid.Create(navW, navH, cell, ox, oy, hw, hh, hcell, flags, zones, hgrid);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var fs = File.Create(outPath))
            using (var bw = new BinaryWriter(fs))
                grid.WriteBytes(bw);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            map.NavAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(outPath);
            map.ReloadNav();
            EditorUtility.SetDirty(map);

            Debug.Log($"FuyukiNavBaker: baked {outPath} in {sw.ElapsedMilliseconds} ms | arena={arenaCells} (trees={treesInArena}), aotk={aotkCells}, ubw={ubwCells}");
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

        static void CollectArenaBase(Transform root, List<MeshEntry> walk, List<MeshEntry> water, List<MeshEntry> block)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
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
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = loPad });
                }
            }
        }

        static void CollectRelief(Transform root, List<MeshEntry> walk, List<MeshEntry> block)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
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
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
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
                    if (mf.sharedMesh.subMeshCount > 9)
                        walk.Add(new MeshEntry { Filter = mf, OnlySurface = 9, MinNy = 0.35f, MaxSrcZ = 4000f, IsPassage = true, IsStair = true });
                    if (mf.sharedMesh.subMeshCount > 11)
                        walk.Add(new MeshEntry { Filter = mf, OnlySurface = 11, MinNy = 0.35f, MaxSrcZ = 4000f, IsPassage = true, IsStair = true });
                    block.Add(new MeshEntry { Filter = mf, OnlySurface = -2, MinTriH = 40f, LoPad = ObstacleLow });
                }
            }
        }

        static void CollectCityDress(Transform root, List<MeshEntry> walk, List<MeshEntry> block)
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
                var role = mf.GetComponent<MapSurfaceRole>();
                if (role != null && role.Role != MapSurfaceKind.Auto)
                {
                    AddByRole(mf, role.Role, walk, null, block);
                    continue;
                }
                string nm = mf.gameObject.name;
                if (nm == "poles_and_wires") continue;
                float loPad = nm == "o_jp_ryuudou_gate" ? 24f : ObstacleLow;
                block.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = loPad });
            }
        }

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
                    block?.Add(new MeshEntry { Filter = mf, OnlySurface = -1, LoPad = ObstacleLow });
                    break;
            }
        }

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
                        if (pz > hgrid[idx]) { hgrid[idx] = pz; hhit[idx] = 1; }
                        if (passageH != null) passageH[idx] = 1;
                        if (stairH != null) stairH[idx] = 1;
                    }
                }
            }
            StampVertex(x0, y0, z0, ox, oy, hw, hh, hcell, hgrid, hhit, passageH, stairH);
            StampVertex(x1, y1, z1, ox, oy, hw, hh, hcell, hgrid, hhit, passageH, stairH);
            StampVertex(x2, y2, z2, ox, oy, hw, hh, hcell, hgrid, hhit, passageH, stairH);
        }

        static void StampVertex(float vx, float vy, float vz, float ox, float oy, int hw, int hh, float hcell,
            float[] hgrid, byte[] hhit, byte[] passageH, byte[] stairH)
        {
            int vc = Mathf.FloorToInt((vx - ox) / hcell);
            int vr = Mathf.FloorToInt((vy - oy) / hcell);
            if (vc >= 0 && vc < hw && vr >= 0 && vr < hh)
            {
                int idx = vr * hw + vc;
                if (vz > hgrid[idx]) { hgrid[idx] = vz; hhit[idx] = 1; }
                if (passageH != null) passageH[idx] = 1;
                if (stairH != null) stairH[idx] = 1;
            }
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

        struct NativeStairCorridor
        {
            public Rect PassageXZ;
            public Rect IgnoreXZ;
        }

        static List<NativeStairCorridor> CollectNativeRiverStairCorridors(Transform riverRoot)
        {
            var result = new List<NativeStairCorridor>();
            if (riverRoot == null) return result;

            MeshFilter banksMf = null;
            foreach (var mf in riverRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name == "jp_river_banks")
                {
                    banksMf = mf;
                    break;
                }
            }
            if (banksMf == null || banksMf.sharedMesh == null || !banksMf.sharedMesh.isReadable)
                return result;

            var mesh = banksMf.sharedMesh;
            if (mesh.subMeshCount <= 11) return result;

            var verts = mesh.vertices;
            var xf = banksMf.transform.localToWorldMatrix;
            var tris = mesh.GetTriangles(11);
            var boxes = new List<Rect>();

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = xf.MultiplyPoint3x4(verts[tris[t]]);
                Vector3 b = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                Vector3 c = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                boxes.Add(Rect.MinMaxRect(minX, minZ, maxX, maxZ));
            }

            const float MergeGap = 0.8f;
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < boxes.Count; i++)
                {
                    Rect ri = boxes[i];
                    Rect riPad = Rect.MinMaxRect(ri.xMin - MergeGap, ri.yMin - MergeGap, ri.xMax + MergeGap, ri.yMax + MergeGap);
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        if (!riPad.Overlaps(boxes[j])) continue;
                        boxes[i] = Rect.MinMaxRect(
                            Mathf.Min(ri.xMin, boxes[j].xMin),
                            Mathf.Min(ri.yMin, boxes[j].yMin),
                            Mathf.Max(ri.xMax, boxes[j].xMax),
                            Mathf.Max(ri.yMax, boxes[j].yMax));
                        boxes.RemoveAt(j);
                        merged = true;
                        break;
                    }
                    if (merged) break;
                }
            }

            foreach (var r in boxes)
            {
                bool climbAlongX = r.width >= r.height;
                float passPadX = climbAlongX ? 3.20f : 0.60f;
                float passPadZ = climbAlongX ? 0.60f : 3.20f;
                result.Add(new NativeStairCorridor
                {
                    PassageXZ = Rect.MinMaxRect(r.xMin - passPadX, r.yMin - passPadZ, r.xMax + passPadX, r.yMax + passPadZ),
                    IgnoreXZ = Rect.MinMaxRect(r.xMin - 0.60f, r.yMin - 0.60f, r.xMax + 0.60f, r.yMax + 0.60f),
                });
            }

            return result;
        }

        static void StampAddedStairPassageSubcells(float ox, float oy, int hw, int hh, float hcell, byte[] passageH, List<NativeStairCorridor> nativeStairs)
        {
            float u = WorldScale.MetersPerUnit;
            for (int r = 0; r < hh; r++)
            {
                float wz = (oy + (r + 0.5f) * hcell) * u;
                int rowOff = r * hw;
                for (int c = 0; c < hw; c++)
                {
                    float wx = (ox + (c + 0.5f) * hcell) * u;
                    bool hit = false;
                    foreach (var f in FuyukiStairsBuilder.Flights)
                    {
                        Vector2 dir = f.Dir;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
                        float s = Vector2.Dot(rel, dir);
                        float t = Mathf.Abs(Vector2.Dot(rel, right));
                        if (s >= -0.80f && s <= f.Length + 0.95f && t <= f.Width * 0.5f)
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit && nativeStairs != null)
                    {
                        foreach (var ns in nativeStairs)
                        {
                            if (ns.PassageXZ.Contains(new Vector2(wx, wz)))
                            {
                                hit = true;
                                break;
                            }
                        }
                    }
                    if (hit) passageH[rowOff + c] = 1;
                }
            }
        }

        static byte[] BuildAddedStairCorridorMask(float ox, float oy, int nw, int nh, float cell, List<NativeStairCorridor> nativeStairs)
        {
            var mask = new byte[nw * nh];
            float u = WorldScale.MetersPerUnit;
            for (int r = 0; r < nh; r++)
            {
                float wz = (oy + (r + 0.5f) * cell) * u;
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    float wx = (ox + (c + 0.5f) * cell) * u;
                    bool hit = false;
                    foreach (var f in FuyukiStairsBuilder.Flights)
                    {
                        Vector2 dir = f.Dir;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
                        float s = Vector2.Dot(rel, dir);
                        float t = Mathf.Abs(Vector2.Dot(rel, right));
                        if (s >= -0.90f && s <= f.Length + 0.90f && t <= f.Width * 0.5f)
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit && nativeStairs != null)
                    {
                        foreach (var ns in nativeStairs)
                        {
                            if (ns.IgnoreXZ.Contains(new Vector2(wx, wz)))
                            {
                                hit = true;
                                break;
                            }
                        }
                    }
                    if (hit) mask[rowOff + c] = 1;
                }
            }
            return mask;
        }

        static void RasterizeObstacles(MeshFilter mf, int onlySurf, float minTriH, float loPad,
            float ox, float oy, int nw, int nh, float cell, int hw, int hh, float hcell,
            float[] hgrid, byte[] blocked, byte[] ignoreMask = null)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            float u = WorldScale.MetersPerUnit;

            int realSurf = onlySurf < 0 ? -1 : onlySurf;
            int s0 = realSurf < 0 ? 0 : realSurf;
            int s1 = realSurf < 0 ? mesh.subMeshCount - 1 : realSurf;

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
                        ny = Mathf.Abs(xf.MultiplyVector(norms[i0] + norms[i1] + norms[i2]).normalized.y);
                    }
                    else
                    {
                        Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                        float ln = fn.magnitude;
                        if (ln < 1e-9f) continue;
                        ny = Mathf.Abs(fn.y / ln);
                    }

                    float x0 = w0.x / u, y0 = w0.z / u, z0 = w0.y / u;
                    float x1 = w1.x / u, y1 = w1.z / u, z1 = w1.y / u;
                    float x2 = w2.x / u, y2 = w2.z / u, z2 = w2.y / u;
                    float minz = Mathf.Min(z0, Mathf.Min(z1, z2));
                    float maxz = Mathf.Max(z0, Mathf.Max(z1, z2));
                    if (minTriH > 0f && (ny > 0.35f || (maxz - minz) < minTriH)) continue;

                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));
                    bool flatTri = ny > 0.75f;

                    for (int r = r0; r <= r1; r++)
                    {
                        float cy0 = oy + r * cell;
                        float cy1 = cy0 + cell;
                        int rowOff = r * nw;
                        int hr = Mathf.Clamp(r * 2, 0, hh - 1);
                        int hr1 = Mathf.Min(hr + 1, hh - 1);
                        for (int c = c0; c <= c1; c++)
                        {
                            if (blocked[rowOff + c] != 0 || (ignoreMask != null && ignoreMask[rowOff + c] != 0)) continue;
                            float cx0 = ox + c * cell;
                            float cx1 = cx0 + cell;
                            if (!TriOverlapsRect(x0, y0, x1, y1, x2, y2, cx0, cy0, cx1, cy1)) continue;
                            int hc = Mathf.Clamp(c * 2, 0, hw - 1);
                            int hc1 = Mathf.Min(hc + 1, hw - 1);
                            float g = (hgrid[hr * hw + hc] + hgrid[hr * hw + hc1] + hgrid[hr1 * hw + hc] + hgrid[hr1 * hw + hc1]) * 0.25f;
                            if (minz > g + ObstacleHigh || maxz < g + loPad) continue;
                            if (flatTri && maxz < g + 22f) continue;
                            blocked[rowOff + c] = 1;
                        }
                    }
                }
            }
        }

        static bool TriOverlapsRect(float x0, float y0, float x1, float y1, float x2, float y2,
            float rx0, float ry0, float rx1, float ry1)
        {
            if (Mathf.Max(x0, Mathf.Max(x1, x2)) < rx0 || Mathf.Min(x0, Mathf.Min(x1, x2)) > rx1) return false;
            if (Mathf.Max(y0, Mathf.Max(y1, y2)) < ry0 || Mathf.Min(y0, Mathf.Min(y1, y2)) > ry1) return false;
            if ((x0 >= rx0 && x0 <= rx1 && y0 >= ry0 && y0 <= ry1)
                || (x1 >= rx0 && x1 <= rx1 && y1 >= ry0 && y1 <= ry1)
                || (x2 >= rx0 && x2 <= rx1 && y2 >= ry0 && y2 <= ry1)) return true;

            float cx = (rx0 + rx1) * 0.5f, cy = (ry0 + ry1) * 0.5f;
            if (PointInTri(cx, cy, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx0, ry0, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx1, ry0, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx0, ry1, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx1, ry1, x0, y0, x1, y1, x2, y2)) return true;

            return SegHitsRect(x0, y0, x1, y1, rx0, ry0, rx1, ry1)
                || SegHitsRect(x1, y1, x2, y2, rx0, ry0, rx1, ry1)
                || SegHitsRect(x2, y2, x0, y0, rx0, ry0, rx1, ry1);
        }

        static bool PointInTri(float px, float py, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            float d0 = (px - x1) * (y0 - y1) - (x0 - x1) * (py - y1);
            float d1 = (px - x2) * (y1 - y2) - (x1 - x2) * (py - y2);
            float d2 = (px - x0) * (y2 - y0) - (x2 - x0) * (py - y0);
            bool hasNeg = d0 < 0f || d1 < 0f || d2 < 0f;
            bool hasPos = d0 > 0f || d1 > 0f || d2 > 0f;
            return !(hasNeg && hasPos);
        }

        static bool SegHitsRect(float ax, float ay, float bx, float by, float rx0, float ry0, float rx1, float ry1)
        {
            float dx = bx - ax, dy = by - ay;
            float t0 = 0f, t1 = 1f;
            if (!ClipEdge(-dx, ax - rx0, ref t0, ref t1)) return false;
            if (!ClipEdge(dx, rx1 - ax, ref t0, ref t1)) return false;
            if (!ClipEdge(-dy, ay - ry0, ref t0, ref t1)) return false;
            if (!ClipEdge(dy, ry1 - ay, ref t0, ref t1)) return false;
            return t0 <= t1;
        }

        static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-8f) return q >= 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        static (float avg, float span) CellHeightStats(int col, int row, int hw, float[] hgrid)
        {
            int hc = col * 2, hr = row * 2;
            float h00 = hgrid[hr * hw + hc];
            float h10 = hgrid[hr * hw + hc + 1];
            float h01 = hgrid[(hr + 1) * hw + hc];
            float h11 = hgrid[(hr + 1) * hw + hc + 1];
            float minH = Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11));
            float maxH = Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11));
            return ((h00 + h10 + h01 + h11) * 0.25f, maxH - minH);
        }

        static byte[] BuildCandidates(Rect walk, byte[] blocked, byte[] waterMask, float ox, float oy,
            int nw, int nh, float cell, int hw, float[] hgrid, byte[] rawHhit, bool checkWater,
            byte[] passageH = null, byte[] stairH = null, bool blockBareSlopes = false)
        {
            var cands = new byte[nw * nh];
            bool hasWater = waterMask != null && waterMask.Length > 0;
            for (int r = 0; r < nh; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                if (cy < walk.yMin || cy > walk.yMax) continue;
                int rowOff = r * nw, hr = r * 2;
                for (int c = 0; c < nw; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    if (cx < walk.xMin || cx > walk.xMax) continue;
                    int idx = rowOff + c;
                    if (blocked[idx] != 0) continue;
                    int hc = c * 2;
                    if (rawHhit[hr * hw + hc] == 0 && rawHhit[hr * hw + hc + 1] == 0
                        && rawHhit[(hr + 1) * hw + hc] == 0 && rawHhit[(hr + 1) * hw + hc + 1] == 0) continue;
                    int pSub = 0, sSub = 0;
                    if (passageH != null)
                        pSub = passageH[hr * hw + hc] + passageH[hr * hw + hc + 1] + passageH[(hr + 1) * hw + hc] + passageH[(hr + 1) * hw + hc + 1];
                    if (stairH != null)
                        sSub = stairH[hr * hw + hc] + stairH[hr * hw + hc + 1] + stairH[(hr + 1) * hw + hc] + stairH[(hr + 1) * hw + hc + 1];

                    float maxSpan = sSub >= 2 ? MaxStairSubcellSpan : MaxSubcellSpan;
                    var (avgH, span) = CellHeightStats(c, r, hw, hgrid);
                    if (span > maxSpan) continue;
                    if (blockBareSlopes && pSub < 2 && avgH >= BareSlopeMinHeight)
                    {
                        float offLevel = Mathf.Abs(avgH - Mathf.Round(avgH / 128f) * 128f);
                        if (span > MaxBareTerrainSpan || offLevel > MaxBareTerrainOffLevel) continue;
                    }
                    if (checkWater && hasWater && waterMask[idx] != 0 && avgH < WaterMaxWalkZ) continue;
                    cands[idx] = 1;
                }
            }
            return cands;
        }

        static byte[] FloodIsland(byte[] cands, Vector2 seedSrc, float ox, float oy,
            int nw, int nh, float cell, int hw, float[] hgrid)
        {
            var island = new byte[nw * nh];
            int sc = Mathf.Clamp(Mathf.FloorToInt((seedSrc.x - ox) / cell), 0, nw - 1);
            int sr = Mathf.Clamp(Mathf.FloorToInt((seedSrc.y - oy) / cell), 0, nh - 1);
            int start = sr * nw + sc;
            if (cands[start] == 0)
            {
                int found = -1;
                float bestD = 1e9f;
                for (int dr = -6; dr <= 6; dr++)
                for (int dc = -6; dc <= 6; dc++)
                {
                    int nc = sc + dc, nr = sr + dr;
                    if (nc >= 0 && nr >= 0 && nc < nw && nr < nh)
                    {
                        int ni = nr * nw + nc;
                        if (cands[ni] != 0)
                        {
                            float d = dc * dc + dr * dr;
                            if (d < bestD) { bestD = d; found = ni; }
                        }
                    }
                }
                if (found < 0)
                {
                    Debug.LogWarning($"FuyukiNavBaker: seed ({seedSrc.x}, {seedSrc.y}) has no candidate island.");
                    return island;
                }
                start = found;
            }

            var queue = new int[nw * nh];
            int qh = 0, qt = 0;
            island[start] = 1;
            queue[qt++] = start;
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = queue[qh++];
                int r = cur / nw, c = cur % nw;
                float hCur = CellHeightStats(c, r, hw, hgrid).avg;
                for (int d = 0; d < 4; d++)
                {
                    int nc = c + dx[d], nr = r + dy[d];
                    if (nc < 0 || nr < 0 || nc >= nw || nr >= nh) continue;
                    int ni = nr * nw + nc;
                    if (island[ni] != 0 || cands[ni] == 0) continue;
                    float hNext = CellHeightStats(nc, nr, hw, hgrid).avg;
                    if (Mathf.Abs(hNext - hCur) > MaxNeighborStep) continue;
                    island[ni] = 1;
                    queue[qt++] = ni;
                }
            }
            return island;
        }

        static byte[] BuildTreeMask(Transform treesRoot, float ox, float oy, int nw, int nh, float cell)
        {
            var treeMask = new byte[nw * nh];
            if (treesRoot == null) return treeMask;
            float u = WorldScale.MetersPerUnit;
            var arenaTrees = treesRoot.GetComponentsInChildren<FuyukiTreeInstance>(false);
            foreach (var tree in arenaTrees)
            {
                if (!tree.gameObject.activeInHierarchy) continue;
                var p = tree.transform.position;
                float sx = p.x / u, sy = p.z / u;
                int col = Mathf.RoundToInt((sx - ox) / cell);
                int row = Mathf.RoundToInt((sy - oy) / cell);
                for (int dr = -1; dr <= 0; dr++)
                for (int dc = -1; dc <= 0; dc++)
                {
                    int rr = row + dr, cc = col + dc;
                    if (cc >= 0 && rr >= 0 && cc < nw && rr < nh)
                        treeMask[rr * nw + cc] = 1;
                }
            }
            return treeMask;
        }
    }
}
