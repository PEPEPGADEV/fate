using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.View;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiNavBaker
    {
        // Jumpable/standable surface clearance constants (Source units; 100 = 1 m).
        const float JumpCoreInset = 6f;
        const float JumpOverheadCutoff = 135f;
        const float JumpMinObstacleRise = 4f;
        const float JumpMaxStepRise = 114f;
        const float JumpMaxRiseAboveArena = 115f;
        const int JumpMaxPropDepth = 4;
        const int JumpMaxCliffCorridor = 3;

        static readonly (int dx, int dy)[] BankAxes = { (1, 0), (0, 1), (1, 1), (1, -1) };

        static void BakeJumpClearance(MapNavGrid grid, MapWorld map, Rect arenaWalk,
            List<MeshEntry> obstacles, List<MeshEntry> waterMeshes, byte[] groundHits, byte[] addedStairCorridor)
        {
            int nw = grid.Width, nh = grid.Height, ncells = nw * nh;
            int hw = grid.HeightWidth, hh = grid.HeightHeight;
            float cell = grid.Cell, ox = grid.OriginX, oy = grid.OriginY;

            // 1. Identify the primary connected component of ZoneArena so isolated 1..37-cell pockets
            //    around trees/fences are never opened as jump corridors or landing banks.
            ushort mainComp = FindPrimaryArenaComponent(grid);
            if (mainComp == 0)
            {
                var empty = new float[ncells];
                Array.Fill(empty, float.PositiveInfinity);
                grid.SetJumpObstacleTops(empty);
                return;
            }

            // 2. Compute distance from mainComp and highest mainComp ground height within Chebyshev radius 3.
            var distMain = new int[ncells];
            var nearbyMainMaxG = new float[ncells];
            Array.Fill(distMain, int.MaxValue);
            Array.Fill(nearbyMainMaxG, float.NegativeInfinity);

            var queue = new int[ncells];
            int qh = 0, qt = 0;
            for (int r = 0; r < nh; r++)
            {
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    int idx = rowOff + c;
                    if (grid.Zones[idx] != MapNavGrid.ZoneArena || !grid.IsCellTraversable(c, r)) continue;
                    var cc = grid.CellCenter(c, r);
                    if (grid.ComponentId(cc.X, cc.Y) != mainComp) continue;
                    distMain[idx] = 0;
                    nearbyMainMaxG[idx] = grid.CellCenterHeight(c, r);
                    queue[qt++] = idx;
                }
            }

            int[] dx4 = { -1, 1, 0, 0 };
            int[] dy4 = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = queue[qh++];
                int d = distMain[cur];
                if (d >= JumpMaxPropDepth + 1) continue;
                int r = cur / nw, c = cur % nw;
                for (int k = 0; k < 4; k++)
                {
                    int nc = c + dx4[k], nr = r + dy4[k];
                    if ((uint)nc >= (uint)nw || (uint)nr >= (uint)nh) continue;
                    int ni = nr * nw + nc;
                    if (distMain[ni] > d + 1)
                    {
                        distMain[ni] = d + 1;
                        queue[qt++] = ni;
                    }
                }
            }

            for (int r = 0; r < nh; r++)
            {
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    int idx = rowOff + c;
                    if (distMain[idx] == 0 || distMain[idx] > JumpMaxPropDepth + 1) continue;
                    float bestG = float.NegativeInfinity;
                    int rMin = Math.Max(0, r - JumpMaxPropDepth), rMax = Math.Min(nh - 1, r + JumpMaxPropDepth);
                    int cMin = Math.Max(0, c - JumpMaxPropDepth), cMax = Math.Min(nw - 1, c + JumpMaxPropDepth);
                    for (int nr = rMin; nr <= rMax; nr++)
                    {
                        int nRow = nr * nw;
                        for (int nc = cMin; nc <= cMax; nc++)
                        {
                            int ni = nRow + nc;
                            if (distMain[ni] == 0 && nearbyMainMaxG[ni] > bestG)
                                bestG = nearbyMainMaxG[ni];
                        }
                    }
                    nearbyMainMaxG[idx] = bestG;
                }
            }

            // 3. Build water exclusion mask so river/canal/ocean cells stay strictly impassable.
            var waterBlocked = new byte[ncells];
            if (waterMeshes != null)
            {
                foreach (var wm in waterMeshes)
                    RasterizeWaterCells(wm.Filter, ox, oy, nw, nh, cell, grid, waterBlocked);
            }

            // 4. Mark eligible ZoneOutside candidate cells (inside arenaWalk, has ground mesh, non-tree, non-water).
            var eligible = new byte[ncells];
            for (int r = 1; r < nh - 1; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                if (cy < arenaWalk.yMin || cy > arenaWalk.yMax) continue;
                int rowOff = r * nw;
                for (int c = 1; c < nw - 1; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    if (cx < arenaWalk.xMin || cx > arenaWalk.xMax) continue;
                    int idx = rowOff + c;
                    if (distMain[idx] == 0 || distMain[idx] > JumpMaxPropDepth) continue;
                    if (grid.Zones[idx] != MapNavGrid.ZoneOutside) continue;
                    if ((grid.Flags[idx] & MapNavGrid.NavTree) != 0 || waterBlocked[idx] != 0) continue;
                    int h = (r * 2) * hw + c * 2;
                    if ((groundHits[h] | groundHits[h + 1] | groundHits[h + hw] | groundHits[h + hw + 1]) == 0) continue;
                    eligible[idx] = 1;
                }
            }

            // 5. Rasterize true physical tops of all obstacle meshes PLUS visual iron fences/balustrades
            //    that sit on top of obstacle walls (skipping overhead roofs/arches/gates above refG + 135 u).
            var coreTop = new float[ncells];
            var fullTop = new float[ncells];
            Array.Fill(coreTop, float.NegativeInfinity);
            Array.Fill(fullTop, float.NegativeInfinity);

            var cellG = new float[ncells];
            var refG = new float[ncells];
            for (int r = 0; r < nh; r++)
            {
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    int idx = rowOff + c;
                    float g = grid.CellCenterHeight(c, r);
                    cellG[idx] = g;
                    refG[idx] = Mathf.Max(g, nearbyMainMaxG[idx]);
                }
            }

            foreach (var e in obstacles)
            {
                byte[] ignore = e.OnlySurface == -2 ? addedStairCorridor : null;
                // Tall (>= 2.2 m) sight-blocking buildings/walls/containers must never become standable rooftops
                // even when an adjacent highground terrace sits near their roof height.
                bool solidRoof = IsSightBlockerMesh(e.Filter);
                RasterizeJumpTops(e.Filter, e.OnlySurface, e.MinTriH, ox, oy, nw, nh, cell,
                    eligible, ignore, cellG, refG, coreTop, fullTop, solidRoofBarrier: solidRoof);
            }

            foreach (var mf in CollectVisualFenceJumpBlockers(map))
            {
                RasterizeJumpTops(mf, -1, 0f, ox, oy, nw, nh, cell,
                    eligible, null, cellG, refG, coreTop, fullTop);
            }

            var rawTop = new float[ncells];
            for (int i = 0; i < ncells; i++)
                rawTop[i] = !float.IsNegativeInfinity(coreTop[i]) ? coreTop[i] : fullTop[i];

            // Precompute which eligible cells sit in a short corridor between two playable mainComp banks
            // (and whether those opposite banks form a height cliff > MaxStepHeight).
            // - Small ground props (top - cellG <= 115 u) allow single-sided adjacency (e.g. a bench/car beside a wall).
            // - Tall retaining walls (top - cellG > 115 u) are ONLY opened when they bridge two playable banks
            //   so Billy can never jump off a temple/cliff retaining wall into a tree forest dead-end.
            // - Hollow flat interiors inside low enclosures (e.g. North Park flowerbeds whose soil mesh is Ignored,
            //   leaving rawTop == -Infinity inside a 28u granite rim) get a standable fill height so Step 6 BFS
            //   opens them if and only if reachable over low walls (never inside tall houses/fences).
            var betweenMainBanks = new byte[ncells];
            var cliffBetweenBanks = new byte[ncells];
            for (int r = 1; r < nh - 1; r++)
            {
                int rowOff = r * nw;
                for (int c = 1; c < nw - 1; c++)
                {
                    int idx = rowOff + c;
                    if (eligible[idx] == 0) continue;
                    for (int d = 0; d < BankAxes.Length; d++)
                    {
                        var (dx, dy) = BankAxes[d];
                        if (FindMainCompBank(grid, c, r, dx, dy, mainComp, out float a)
                            && FindMainCompBank(grid, c, r, -dx, -dy, mainComp, out float b))
                        {
                            betweenMainBanks[idx] = 1;
                            if (Mathf.Abs(a - b) > MapNavGrid.MaxStepHeight)
                                cliffBetweenBanks[idx] = 1;
                        }
                    }
                }
            }

            // Fill hollow flat interior cells (rawTop == -Infinity, not a cliff drop) inside low enclosures
            // (NavDashPassable footprints or flat corridors between mainComp banks). Because Step 6 BFS starts
            // from mainComp and cannot cross walls > JumpMaxStepRise, house/courtyard interiors behind tall walls
            // remain unreachable (+Infinity).
            for (int r = 1; r < nh - 1; r++)
            {
                int rowOff = r * nw;
                for (int c = 1; c < nw - 1; c++)
                {
                    int idx = rowOff + c;
                    if (eligible[idx] == 0 || !float.IsNegativeInfinity(rawTop[idx])) continue;
                    if (cliffBetweenBanks[idx] != 0) continue;
                    bool isHollowPropInterior = (grid.Flags[idx] & MapNavGrid.NavDashPassable) != 0
                        || betweenMainBanks[idx] != 0;
                    if (!isHollowPropInterior) continue;

                    // Match raised soil/fill inside low planters/flowerbeds using the lowest adjacent low rim (-6 u),
                    // falling back to cellG when no low rim touches this cell.
                    float minRim = float.PositiveInfinity;
                    for (int k = 0; k < 4; k++)
                    {
                        int nc = c + dx4[k], nr = r + dy4[k];
                        if ((uint)nc >= (uint)nw || (uint)nr >= (uint)nh) continue;
                        float nt = rawTop[nr * nw + nc];
                        if (float.IsFinite(nt) && nt <= cellG[idx] + 90f && nt < minRim)
                            minRim = nt;
                    }
                    rawTop[idx] = float.IsFinite(minRim)
                        ? Mathf.Max(cellG[idx], minRim - 6f)
                        : cellG[idx];
                }
            }

            // 6. Flood reachable standable/clearable obstacle tops outward from mainComp (depth <= 3).
            //    Every finite topZ must be reachable in a single jump from its neighbor AND stay within
            //    JumpMaxRiseAboveArena of nearby mainComp ground (preventing prop-chaining onto roofs/containers).
            var tops = new float[ncells];
            Array.Fill(tops, float.PositiveInfinity);

            var reachDepth = new int[ncells];
            var reachSupport = new float[ncells];
            Array.Fill(reachDepth, int.MaxValue);
            qh = qt = 0;

            for (int i = 0; i < ncells; i++)
            {
                if (distMain[i] != 0) continue;
                reachDepth[i] = 0;
                reachSupport[i] = cellG[i];
                queue[qt++] = i;
            }

            while (qh < qt)
            {
                int cur = queue[qh++];
                int d = reachDepth[cur];
                if (d >= JumpMaxPropDepth) continue;
                float curSupport = reachSupport[cur];
                int r = cur / nw, c = cur % nw;
                for (int k = 0; k < 4; k++)
                {
                    int nc = c + dx4[k], nr = r + dy4[k];
                    if ((uint)nc >= (uint)nw || (uint)nr >= (uint)nh) continue;
                    int ni = nr * nw + nc;
                    if (eligible[ni] == 0) continue;
                    float top = rawTop[ni];
                    if (!float.IsFinite(top)) continue;
                    if (top > curSupport + JumpMaxStepRise) continue;
                    if (top > nearbyMainMaxG[ni] + JumpMaxRiseAboveArena) continue;
                    if (top - cellG[ni] > JumpMaxRiseAboveArena && betweenMainBanks[ni] == 0) continue;
                    float nextSupport = Mathf.Max(cellG[ni], top);
                    if (float.IsPositiveInfinity(tops[ni]) || nextSupport > reachSupport[ni] + 0.5f)
                    {
                        tops[ni] = top;
                        reachDepth[ni] = Math.Min(reachDepth[ni], d + 1);
                        if (nextSupport > reachSupport[ni]) reachSupport[ni] = nextSupport;
                        queue[qt++] = ni;
                    }
                }
            }

            // 7. Open bare cliff ledges (no obstacle triangles, rawTop == -Infinity) ONLY in short
            //    corridors (1..3 cells) connecting two mainComp banks with a height discontinuity > MaxStepHeight.
            int standableCount = 0, bareLedgeCount = 0;
            for (int r = 1; r < nh - 1; r++)
            {
                int rowOff = r * nw;
                for (int c = 1; c < nw - 1; c++)
                {
                    int idx = rowOff + c;
                    if (!float.IsPositiveInfinity(tops[idx]))
                    {
                        standableCount++;
                        continue;
                    }
                    if (eligible[idx] == 0 || !float.IsNegativeInfinity(rawTop[idx])) continue;
                    if (cliffBetweenBanks[idx] != 0)
                    {
                        tops[idx] = float.NegativeInfinity;
                        bareLedgeCount++;
                    }
                }
            }

            grid.SetJumpObstacleTops(tops);
            Debug.Log($"FuyukiNavBaker: jump clearance baked | mainComp={mainComp}, standableProps={standableCount}, bareCliffLedges={bareLedgeCount}");
        }

        static ushort FindPrimaryArenaComponent(MapNavGrid grid)
        {
            var counts = new Dictionary<ushort, int>();
            int nw = grid.Width, nh = grid.Height;
            for (int r = 0; r < nh; r++)
            {
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    int idx = rowOff + c;
                    if (grid.Zones[idx] != MapNavGrid.ZoneArena || !grid.IsCellTraversable(c, r)) continue;
                    var cc = grid.CellCenter(c, r);
                    ushort cid = grid.ComponentId(cc.X, cc.Y);
                    if (cid == 0) continue;
                    counts.TryGetValue(cid, out int cur);
                    counts[cid] = cur + 1;
                }
            }
            ushort best = 0;
            int bestCount = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > bestCount) { bestCount = kv.Value; best = kv.Key; }
            }
            return best;
        }

        static bool FindMainCompBank(MapNavGrid grid, int c, int r, int dx, int dy, ushort mainComp, out float height)
        {
            for (int i = 1; i <= JumpMaxCliffCorridor; i++)
            {
                int x = c + i * dx, y = r + i * dy;
                if ((uint)x >= (uint)grid.Width || (uint)y >= (uint)grid.Height) break;
                int idx = y * grid.Width + x;
                if (grid.Zones[idx] == MapNavGrid.ZoneOutside) continue;
                if (grid.Zones[idx] != MapNavGrid.ZoneArena || !grid.IsCellTraversable(x, y)) break;
                var cc = grid.CellCenter(x, y);
                if (grid.ComponentId(cc.X, cc.Y) != mainComp) break;
                height = grid.CellCenterHeight(x, y);
                return true;
            }
            height = 0f;
            return false;
        }

        static List<MeshFilter> CollectVisualFenceJumpBlockers(MapWorld map)
        {
            var result = new List<MeshFilter>();
            if (map == null) return result;
            Transform[] roots = { map.ArenaBase, map.Relief, map.River, map.CityDress };
            for (int ri = 0; ri < roots.Length; ri++)
            {
                var root = roots[ri];
                if (root == null) continue;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!IsActiveUnder(mf.transform, root) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var role = mf.GetComponent<MapSurfaceRole>();
                    if (role == null || role.Role != MapSurfaceKind.Ignored) continue;
                    string nm = mf.gameObject.name;
                    if (nm == "ChurchIronFences"
                        || nm == "NorthRiverRoadBridgeIron"
                        || nm == "iron_ne_balustrade"
                        || nm == "NorthParkWroughtIron"
                        || nm == "NWOverlookBalustradeIron"
                        || nm == "SWParkBalustradeIron")
                        result.Add(mf);
                }
            }
            return result;
        }

        static void RasterizeWaterCells(MeshFilter mf, float ox, float oy, int nw, int nh, float cell,
            MapNavGrid grid, byte[] waterBlocked)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            float u = WorldScale.MetersPerUnit;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                    float x0 = w0.x / u, y0 = w0.z / u;
                    float x1 = w1.x / u, y1 = w1.z / u;
                    float x2 = w2.x / u, y2 = w2.z / u;
                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));
                    for (int r = r0; r <= r1; r++)
                    {
                        float cy0 = oy + r * cell, cy1 = cy0 + cell;
                        int rowOff = r * nw;
                        for (int c = c0; c <= c1; c++)
                        {
                            int idx = rowOff + c;
                            if (waterBlocked[idx] != 0) continue;
                            float cx0 = ox + c * cell, cx1 = cx0 + cell;
                            if (!TriOverlapsRect(x0, y0, x1, y1, x2, y2, cx0, cy0, cx1, cy1)) continue;
                            if (grid.CellCenterHeight(c, r) < WaterMaxWalkZ + 6f)
                                waterBlocked[idx] = 1;
                        }
                    }
                }
            }
        }
    }
}
