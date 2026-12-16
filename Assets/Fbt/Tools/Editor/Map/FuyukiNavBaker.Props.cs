using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.View;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.Tools
{
    public static partial class FuyukiNavBaker
    {
        static readonly string[] BenchWoodMeshNames =
        {
            "NorthParkCedarWood",
            "sr_quay_wood",
            "RyuudouCourtyardWoodObs",
            "SchoolCampusWood",
            "MatouCourtyardObs_Timber",
            "NWOverlookBenchWood",
        };

        static readonly string[] CombinedLanternFrameNames =
        {
            "NorthParkLanternFrames",
            "ChurchLanternFrames",
            "NWOverlookLanternFrame",
            "SouthFountainLampPoles",
            "sr_lantern_frames",
            "SchoolCampusLampFrames",
        };

        /// <summary>
        /// Extracts deterministic interactive street props inside/bordering playable ZoneArena
        /// (cars, vending machines, road &amp; park/church/canal lamps, benches, arena trees)
        /// plus contextually placed non-blocking urban clutter (trash bins beside benches/vending machines,
        /// car tires &amp; cones beside parked cars/road curbs, hydrants on road sidewalks, crates against building walls).
        /// </summary>
        internal static MapPropDef[] ExtractInteractiveProps(MapWorld map, Rect arenaWalk, MapNavGrid grid)
        {
            if (map == null) return Array.Empty<MapPropDef>();
            var coreProps = new List<MapPropDef>(256);
            var treeProps = new List<MapPropDef>(256);

            // 1. Cars from optimized jp_cars chunks (preserves Car #04's -0.68m ChunkOverrides placement).
            if (map.CityDress != null)
            {
                var carFilters = new List<MeshFilter>(16);
                foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    if (mf.gameObject.name.StartsWith("jp_cars_c", StringComparison.Ordinal))
                        carFilters.Add(mf);
                }
                if (carFilters.Count == 0)
                {
                    foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && mf.gameObject.name == "jp_cars")
                            carFilters.Add(mf);
                }
                for (int i = 0; i < carFilters.Count; i++)
                    AppendClusteredProps(carFilters[i], MapPropKind.Car, clusterDistMeters: 0.45f, minVerts: 80, arenaWalk, grid, coreProps);

                // 2. Existing vending machines (18 individually stitched machines across 9 pairs under CityDress).
                foreach (var mf in map.CityDress.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh != null && mf.gameObject.activeInHierarchy && mf.gameObject.name == "vending_machines")
                        AppendClusteredProps(mf, MapPropKind.VendingMachine, clusterDistMeters: -1f, minVerts: 12, arenaWalk, grid, coreProps);
                }
            }

            // 3. Road street lamps (o_light_pole_*) & HarinCity traffic signs/barriers (o_harincity_0_*).
            if (map.ArenaBase != null)
            {
                foreach (var mf in map.ArenaBase.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    string nm = mf.gameObject.name;
                    bool isPole = nm.StartsWith("o_light_pole_", StringComparison.Ordinal);
                    bool isSign = nm.StartsWith("o_harincity_0_", StringComparison.Ordinal);
                    if (!isPole && !isSign) continue;

                    var r = mf.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    var b = r.bounds;
                    var simPos = new Num.Vector2(b.center.x / WorldScale.MetersPerUnit, b.center.z / WorldScale.MetersPerUnit);
                    if (!IsNearPlayableArena(arenaWalk, grid, simPos, padCells: 2)) continue;

                    float hl = Mathf.Max(b.extents.x, b.extents.z) / WorldScale.MetersPerUnit;
                    float hw = Mathf.Min(b.extents.x, b.extents.z) / WorldScale.MetersPerUnit;
                    float yaw = b.extents.x >= b.extents.z ? 0f : Mathf.PI * 0.5f;
                    float radius = isSign ? Mathf.Clamp(hl * 0.70f, 44f, 74f) : 48f;
                    coreProps.Add(new MapPropDef(0, MapPropKind.StreetLamp, simPos, b.min.y / WorldScale.MetersPerUnit, yaw, radius, hl, hw, b.size.y / WorldScale.MetersPerUnit));
                }
            }

            // 4. Combined park/church/fountain/canal/school lantern posts.
            ExtractCombinedNamedProps(map, CombinedLanternFrameNames, MapPropKind.StreetLamp, clusterDistMeters: 0.30f, minVerts: 12, arenaWalk, grid, coreProps);

            // 5. Benches across North Park, South River Quay, Ryuudou Grove, School Campus, Matou Mansion, NW Overlook.
            ExtractCombinedNamedProps(map, BenchWoodMeshNames, MapPropKind.Bench, clusterDistMeters: 0.25f, minVerts: 12, arenaWalk, grid, coreProps);

            // 6. Active arena trees (skipping SouthRiverQuayTrees, matching BuildTreeMask).
            if (map.Trees != null)
            {
                float u = WorldScale.MetersPerUnit;
                var arenaTrees = map.Trees.GetComponentsInChildren<FuyukiTreeInstance>(false);
                for (int i = 0; i < arenaTrees.Length; i++)
                {
                    var tree = arenaTrees[i];
                    if (tree == null || !tree.gameObject.activeInHierarchy) continue;
                    if (tree.transform.parent != null && tree.transform.parent.name == "SouthRiverQuayTrees") continue;

                    var p = tree.transform.position;
                    var simPos = new Num.Vector2(p.x / u, p.z / u);
                    if (!IsNearPlayableArena(arenaWalk, grid, simPos, padCells: 2)) continue;

                    float heightU = 520f;
                    float radiusU = 68f;
                    var mf = tree.GetComponentInChildren<MeshFilter>(true);
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var lb = mf.sharedMesh.bounds;
                        var ls = mf.transform.lossyScale;
                        float sy = Mathf.Abs(ls.y);
                        float sxz = Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z));
                        if (lb.size.y * sy > 1f) heightU = Mathf.Clamp((lb.size.y * sy) / u, 240f, 820f);
                        radiusU = Mathf.Clamp((Mathf.Max(lb.extents.x, lb.extents.z) * sxz * 0.42f) / u, 52f, 88f);
                    }
                    float yaw = tree.transform.eulerAngles.y * Mathf.Deg2Rad;
                    treeProps.Add(new MapPropDef(0, MapPropKind.Tree, simPos, p.y / u, yaw, radiusU, radiusU, radiusU, heightU));
                }
            }

            // 7. Contextually placed non-blocking urban clutter (trash bins, tires, crates, fire hydrants, cones)
            // anchored to real sidewalks, building walls, parked cars, benches, and vending machines.
            // Extracted AFTER nav bake so these NEVER block hero movement (and shown only when a prop-batting hero plays).
            AppendNonBlockingUrbanClutter(map, grid, coreProps, treeProps, targetCount: 44);

            // 8. Round 8/16 Duel Arena interactive benches, forged-iron lantern posts, and cavern pillar clutter.
            ExtractDuelArenaProps(map, grid, coreProps);

            // Sort core props and trees deterministically; keep ALL core props + clutter first, then fill up to MaxProps with trees.
            Comparison<MapPropDef> cmp = (a, b) =>
            {
                int c = a.Kind.CompareTo(b.Kind);
                if (c != 0) return c;
                c = a.Position.X.CompareTo(b.Position.X);
                return c != 0 ? c : a.Position.Y.CompareTo(b.Position.Y);
            };
            coreProps.Sort(cmp);
            treeProps.Sort(cmp);

            int maxCore = Math.Min(MapNavGrid.MaxProps, coreProps.Count);
            int maxTrees = Math.Min(MapNavGrid.MaxProps - maxCore, treeProps.Count);
            var merged = new List<MapPropDef>(maxCore + maxTrees);
            for (int i = 0; i < maxCore; i++) merged.Add(coreProps[i]);
            for (int i = 0; i < maxTrees; i++) merged.Add(treeProps[i]);
            merged.Sort(cmp);

            var result = new MapPropDef[merged.Count];
            for (int i = 0; i < merged.Count; i++)
            {
                var p = merged[i];
                result[i] = new MapPropDef((ushort)i, p.Kind, p.Position, p.GroundZ, p.YawRad, p.Radius, p.HalfLength, p.HalfWidth, p.Height);
            }
            return result;
        }

        static void ExtractCombinedNamedProps(
            MapWorld map,
            string[] exactNames,
            MapPropKind kind,
            float clusterDistMeters,
            int minVerts,
            Rect arenaWalk,
            MapNavGrid grid,
            List<MapPropDef> dst)
        {
            var wanted = new HashSet<string>(exactNames, StringComparer.Ordinal);
            Transform[] roots = { map.ArenaBase, map.CityDress, map.River };
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null) continue;
                foreach (var mf in roots[r].GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    if (!wanted.Contains(mf.gameObject.name)) continue;
                    AppendClusteredProps(mf, kind, clusterDistMeters, minVerts, arenaWalk, grid, dst);
                }
            }
        }

        static bool IsNearPlayableArena(Rect arenaWalk, MapNavGrid grid, Num.Vector2 simPos, int padCells)
        {
            if (!arenaWalk.Contains(new Vector2(simPos.X, simPos.Y))) return false;
            if (grid == null || !grid.IsLoaded) return true;
            float cell = grid.Cell;
            for (int dy = -padCells; dy <= padCells; dy++)
            for (int dx = -padCells; dx <= padCells; dx++)
            {
                float sx = simPos.X + dx * cell;
                float sy = simPos.Y + dy * cell;
                if (grid.ZoneId(sx, sy) == MapNavGrid.ZoneArena && grid.IsWalkablePoint(sx, sy))
                    return true;
            }
            return false;
        }

        static void AppendNonBlockingUrbanClutter(
            MapWorld map,
            MapNavGrid grid,
            List<MapPropDef> existingCore,
            List<MapPropDef> existingTrees,
            int targetCount)
        {
            if (grid == null || !grid.IsLoaded || targetCount <= 0) return;

            var avoidPts = new List<Num.Vector2>(existingCore.Count + existingTrees.Count + 32);
            var carPts = new List<Num.Vector2>(16);
            var benchOrVendingPts = new List<Num.Vector2>(48);
            var treePts = new List<Num.Vector2>(existingTrees.Count);
            for (int i = 0; i < existingCore.Count; i++)
            {
                var p = existingCore[i];
                avoidPts.Add(p.Position);
                if (p.Kind == MapPropKind.Car) carPts.Add(p.Position);
                else if (p.Kind == MapPropKind.Bench || p.Kind == MapPropKind.VendingMachine) benchOrVendingPts.Add(p.Position);
            }
            for (int i = 0; i < existingTrees.Count; i++)
            {
                avoidPts.Add(existingTrees[i].Position);
                treePts.Add(existingTrees[i].Position);
            }

            var spawnOrZoneAvoid = new List<Num.Vector2>(32);
            var meta = map.Metadata;
            if (meta != null)
            {
                if (meta.LeftSpawns != null)
                    for (int i = 0; i < meta.LeftSpawns.Length; i++)
                        spawnOrZoneAvoid.Add(new Num.Vector2(meta.LeftSpawns[i].x, meta.LeftSpawns[i].y));
                if (meta.RightSpawns != null)
                    for (int i = 0; i < meta.RightSpawns.Length; i++)
                        spawnOrZoneAvoid.Add(new Num.Vector2(meta.RightSpawns[i].x, meta.RightSpawns[i].y));
                if (meta.CaptureZonePositions != null)
                    for (int i = 0; i < meta.CaptureZonePositions.Length; i++)
                        spawnOrZoneAvoid.Add(new Num.Vector2(meta.CaptureZonePositions[i].x, meta.CaptureZonePositions[i].y));
            }

            // Scan arena walkable sidewalk/alley cells (NEVER middle of roads, NEVER open lawns/plazas!).
            // Classify each spot strictly by its real urban context so every prop belongs where it stands.
            float cell = grid.Cell;
            var candidates = new List<(Num.Vector2 pos, float groundZ, MapPropKind kind, float yaw, int priority, uint hash)>(512);
            for (int r = 3; r < grid.Height - 3; r += 2)
            for (int c = 3; c < grid.Width - 3; c += 2)
            {
                float sx = grid.OriginX + (c + 0.5f) * cell;
                float sy = grid.OriginY + (r + 0.5f) * cell;
                if (grid.ZoneId(sx, sy) != MapNavGrid.ZoneArena || !grid.IsWalkablePoint(sx, sy)) continue;
                // Never drop static clutter in the middle of asphalt driving lanes!
                if (grid.IsRoadPoint(sx, sy)) continue;

                // Require a clean flat 3x3 walkable pad so clutter never embeds in walls or stairs.
                bool padClear = true;
                float h0 = grid.GroundHeight(sx, sy);
                for (int dr = -1; dr <= 1 && padClear; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    float nx = sx + dc * cell;
                    float ny = sy + dr * cell;
                    if (!grid.IsWalkablePoint(nx, ny) || grid.ZoneId(nx, ny) != MapNavGrid.ZoneArena
                        || MathF.Abs(grid.GroundHeight(nx, ny) - h0) > 14f)
                    {
                        padClear = false;
                        break;
                    }
                }
                if (!padClear) continue;

                var pos = new Num.Vector2(sx, sy);

                // Check tight proximity to road curb (1..2 cells to road) and solid building/fence wall (exact 2 cells away).
                bool nearRoad = false;
                float roadDirX = 0f, roadDirY = 0f;
                for (int dr = -2; dr <= 2 && !nearRoad; dr++)
                for (int dc = -2; dc <= 2; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    if (grid.IsRoadPoint(sx + dc * cell, sy + dr * cell))
                    {
                        nearRoad = true;
                        roadDirX = dc;
                        roadDirY = dr;
                        break;
                    }
                }

                bool nearWall = false;
                float wallDirX = 0f, wallDirY = 0f;
                for (int dr = -2; dr <= 2 && !nearWall; dr++)
                for (int dc = -2; dc <= 2; dc++)
                {
                    if (Math.Abs(dr) <= 1 && Math.Abs(dc) <= 1) continue;
                    if (!grid.IsDashTraversablePoint(sx + dc * cell, sy + dr * cell))
                    {
                        nearWall = true;
                        wallDirX = dc;
                        wallDirY = dr;
                        break;
                    }
                }

                bool nearCar = false;
                for (int i = 0; i < carPts.Count; i++)
                {
                    float d2 = Num.Vector2.DistanceSquared(pos, carPts[i]);
                    if (d2 >= 175f * 175f && d2 <= 320f * 320f) { nearCar = true; break; }
                }

                bool nearBenchOrVend = false;
                for (int i = 0; i < benchOrVendingPts.Count; i++)
                {
                    float d2 = Num.Vector2.DistanceSquared(pos, benchOrVendingPts[i]);
                    if (d2 >= 135f * 135f && d2 <= 245f * 245f) { nearBenchOrVend = true; break; }
                }

                bool inTreePark = false;
                for (int i = 0; i < treePts.Count; i++)
                {
                    if (Num.Vector2.DistanceSquared(pos, treePts[i]) <= 360f * 360f) { inTreePark = true; break; }
                }

                uint h = (uint)(c * 73856093) ^ (uint)(r * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;

                // Assign ONLY an organically fitting street object for this exact spot; skip open mid-field squares!
                MapPropKind kind;
                float yaw;
                int priority;
                if (nearCar)
                {
                    // Car tires & occasional road cone right beside parked cars / roadside shoulders.
                    kind = (h % 3u) == 0u ? MapPropKind.Cone : MapPropKind.Tire;
                    yaw = nearRoad ? MathF.Atan2(roadDirY, roadDirX) : ((h & 0x3u) * Mathf.PI * 0.5f);
                    priority = 4;
                }
                else if (nearBenchOrVend)
                {
                    // Trash bins naturally paired next to park benches and Japanese vending machines.
                    kind = MapPropKind.TrashBin;
                    yaw = nearWall ? MathF.Atan2(-wallDirY, -wallDirX) : ((h & 0x3u) * Mathf.PI * 0.5f);
                    priority = 3;
                }
                else if (nearRoad && !inTreePark)
                {
                    // Tightly along asphalt street curbs: fire hydrants, roadside cones, or street tires.
                    kind = (h % 4u) switch
                    {
                        0u => MapPropKind.Hydrant,
                        1u => MapPropKind.Hydrant,
                        2u => MapPropKind.Cone,
                        _ => MapPropKind.Tire,
                    };
                    yaw = MathF.Atan2(roadDirY, roadDirX);
                    priority = 2;
                }
                else if (nearWall && !inTreePark)
                {
                    // Tucked tightly against building walls / back-alleys: cargo crates & spare tires.
                    kind = (h % 3u) == 0u ? MapPropKind.Tire : MapPropKind.Crate;
                    yaw = MathF.Atan2(-wallDirY, -wallDirX);
                    priority = 1;
                }
                else
                {
                    continue;
                }

                candidates.Add((pos, h0, kind, yaw, priority, h));
            }

            // Highest contextual authenticity first, deterministic hash tie-break for balanced map spread.
            candidates.Sort((a, b) =>
            {
                int pr = b.priority.CompareTo(a.priority);
                return pr != 0 ? pr : a.hash.CompareTo(b.hash);
            });

            const float minPropClearSq = 155f * 155f;
            const float minSpawnZoneClearSq = 280f * 280f;
            var placed = new List<Num.Vector2>(targetCount);
            var kindCounts = new Dictionary<MapPropKind, int>();

            int MaxForKind(MapPropKind k) => k switch
            {
                MapPropKind.Tire => 12,
                MapPropKind.TrashBin => 11,
                MapPropKind.Hydrant => 8,
                MapPropKind.Cone => 7,
                MapPropKind.Crate => 6,
                _ => 6,
            };

            int added = 0;
            for (int pass = 0; pass < 2 && added < targetCount; pass++)
            {
                float spacingSq = pass == 0 ? 860f * 860f : 560f * 560f;
                for (int i = 0; i < candidates.Count && added < targetCount; i++)
                {
                    var cand = candidates[i];
                    kindCounts.TryGetValue(cand.kind, out int kc);
                    if (kc >= MaxForKind(cand.kind)) continue;

                    bool tooClose = false;
                    for (int j = 0; j < spawnOrZoneAvoid.Count; j++)
                    {
                        if (Num.Vector2.DistanceSquared(cand.pos, spawnOrZoneAvoid[j]) < minSpawnZoneClearSq)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    for (int j = 0; j < avoidPts.Count; j++)
                    {
                        if (Num.Vector2.DistanceSquared(cand.pos, avoidPts[j]) < minPropClearSq)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    for (int j = 0; j < placed.Count; j++)
                    {
                        if (Num.Vector2.DistanceSquared(cand.pos, placed[j]) < spacingSq)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    float rad = MapPropDef.DefaultRadius(cand.kind);
                    float ht = MapPropDef.DefaultHeight(cand.kind);
                    existingCore.Add(new MapPropDef(0, cand.kind, cand.pos, cand.groundZ, cand.yaw, rad, rad, rad * 0.85f, ht));
                    placed.Add(cand.pos);
                    kindCounts[cand.kind] = kc + 1;
                    added++;
                }
            }
        }

        static void ExtractDuelArenaProps(MapWorld map, MapNavGrid grid, List<MapPropDef> dst)
        {
            var duelRoot = map.ZonesExtra != null ? map.ZonesExtra.Find(MapWorld.DuelZone) : null;
            if (duelRoot != null)
            {
                foreach (var mf in duelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeSelf) continue;
                    string nm = mf.gameObject.name;
                    if (nm == "m_duel_prop_benches")
                        AppendClusteredProps(mf, MapPropKind.Bench, clusterDistMeters: 0.25f, minVerts: 12, default, grid, dst, isDuelZone: true);
                    else if (nm == "m_duel_prop_lamps")
                        AppendClusteredProps(mf, MapPropKind.StreetLamp, clusterDistMeters: 0.30f, minVerts: 12, default, grid, dst, isDuelZone: true);
                }
            }

            // 4 deterministic non-blocking supply crates & iron bins tucked beside the 4 Duel arena pillars.
            float gz = MapNavGrid.DuelZoneGroundHeight;
            var clutterSpecs = new (MapPropKind kind, Num.Vector2 pos, float yaw)[]
            {
                (MapPropKind.Crate,    new Num.Vector2(MapNavGrid.DuelArenaCenter.X - 1500f, MapNavGrid.DuelArenaCenter.Y + 960f), 0.25f),
                (MapPropKind.Crate,    new Num.Vector2(MapNavGrid.DuelArenaCenter.X + 1500f, MapNavGrid.DuelArenaCenter.Y + 960f), -0.25f),
                (MapPropKind.TrashBin, new Num.Vector2(MapNavGrid.DuelArenaCenter.X - 1500f, MapNavGrid.DuelArenaCenter.Y - 960f), 0.15f),
                (MapPropKind.TrashBin, new Num.Vector2(MapNavGrid.DuelArenaCenter.X + 1500f, MapNavGrid.DuelArenaCenter.Y - 960f), -0.15f),
            };
            for (int i = 0; i < clutterSpecs.Length; i++)
            {
                var c = clutterSpecs[i];
                if (!MapNavGrid.IsInsideDuelArena(c.pos.X, c.pos.Y) || MapNavGrid.IsInsideDuelArenaPillar(c.pos.X, c.pos.Y))
                    continue;
                float rad = MapPropDef.DefaultRadius(c.kind);
                float ht = MapPropDef.DefaultHeight(c.kind);
                dst.Add(new MapPropDef(0, c.kind, c.pos, gz, c.yaw, rad, rad, rad * 0.85f, ht));
            }
        }

        static void AppendClusteredProps(
            MeshFilter mf,
            MapPropKind kind,
            float clusterDistMeters,
            int minVerts,
            Rect arenaWalk,
            MapNavGrid grid,
            List<MapPropDef> dst,
            bool isDuelZone = false)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var verts = mesh.vertices;
            if (verts == null || verts.Length == 0) return;

            var l2w = mf.transform.localToWorldMatrix;
            var worldVerts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                worldVerts[i] = l2w.MultiplyPoint3x4(verts[i]);

            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Union(tris[t], tris[t + 1]);
                    Union(tris[t + 1], tris[t + 2]);
                }
            }

            var islands = new Dictionary<int, (Bounds b, int count)>();
            for (int i = 0; i < worldVerts.Length; i++)
            {
                int r = Find(i);
                var wv = worldVerts[i];
                if (islands.TryGetValue(r, out var cur))
                {
                    cur.b.Encapsulate(wv);
                    islands[r] = (cur.b, cur.count + 1);
                }
                else
                {
                    islands[r] = (new Bounds(wv, Vector3.zero), 1);
                }
            }

            var rawList = new List<(Bounds b, int count)>(islands.Values);
            var merged = new bool[rawList.Count];
            for (int i = 0; i < rawList.Count; i++)
            {
                if (merged[i]) continue;
                merged[i] = true;
                var b = rawList[i].b;
                int vCount = rawList[i].count;
                bool grew = clusterDistMeters >= 0f;
                while (grew)
                {
                    grew = false;
                    var expanded = new Bounds(b.center, b.size + new Vector3(clusterDistMeters * 2f, 1.5f, clusterDistMeters * 2f));
                    for (int j = i + 1; j < rawList.Count; j++)
                    {
                        if (merged[j]) continue;
                        if (expanded.Intersects(rawList[j].b))
                        {
                            merged[j] = true;
                            b.Encapsulate(rawList[j].b);
                            vCount += rawList[j].count;
                            grew = true;
                        }
                    }
                }
                if (vCount < minVerts) continue;
                var simPos = new Num.Vector2(b.center.x / WorldScale.MetersPerUnit, b.center.z / WorldScale.MetersPerUnit);
                if (isDuelZone)
                {
                    if (!MapNavGrid.IsInsideDuelArena(simPos.X, simPos.Y)) continue;
                }
                else if (!IsNearPlayableArena(arenaWalk, grid, simPos, padCells: 2))
                {
                    continue;
                }

                float hl = Mathf.Max(b.extents.x, b.extents.z) / WorldScale.MetersPerUnit;
                float hw = Mathf.Min(b.extents.x, b.extents.z) / WorldScale.MetersPerUnit;
                float heightU = b.size.y / WorldScale.MetersPerUnit;
                if (kind == MapPropKind.Bench)
                {
                    // Skip pergola roof rafters, thin posts, and overhead beams sharing the cedar/timber meshes.
                    if (hl > 135f || hw < 14f || heightU > 130f) continue;
                    if (grid != null && grid.IsLoaded && (b.min.y / WorldScale.MetersPerUnit) - grid.GroundHeight(simPos.X, simPos.Y) > 90f)
                        continue;
                }
                float yaw = b.extents.x >= b.extents.z ? 0f : Mathf.PI * 0.5f;
                float radius = kind switch
                {
                    MapPropKind.Car => Math.Max(75f, hl * 0.72f),
                    MapPropKind.Bench => Mathf.Clamp(hl * 0.78f, 48f, 76f),
                    MapPropKind.StreetLamp => Mathf.Clamp(hl * 0.85f, 38f, 54f),
                    _ => Math.Max(38f, hl * 0.95f),
                };
                dst.Add(new MapPropDef(0, kind, simPos, b.min.y / WorldScale.MetersPerUnit, yaw, radius, hl, hw, heightU));
            }
        }
    }
}
