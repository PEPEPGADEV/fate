using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Immutable footprint of a solid sight-blocking building derived from <see cref="MapNavGrid.NavSightBlocked"/>
    /// connected components at nav load time. Used for building-targeted traps such as Hitogami's Rat.
    /// </summary>
    public sealed class MapBuildingDef
    {
        public readonly int Id;
        public readonly byte Zone;
        public readonly Vector2 Min;
        public readonly Vector2 Max;
        public readonly Vector2 Center;
        public readonly float ApproxRadius;
        public readonly float GroundZ;
        public readonly Vector2[] EdgeCellCenters;
        public readonly Vector2[] ExitPoints;

        public MapBuildingDef(
            int id,
            byte zone,
            Vector2 min,
            Vector2 max,
            Vector2 center,
            float approxRadius,
            float groundZ,
            Vector2[] edgeCellCenters,
            Vector2[] exitPoints)
        {
            Id = id;
            Zone = zone;
            Min = min;
            Max = max;
            Center = center;
            ApproxRadius = approxRadius;
            GroundZ = groundZ;
            EdgeCellCenters = edgeCellCenters;
            ExitPoints = exitPoints;
        }

        /// <summary>Fast lower bound on squared distance from <paramref name="point"/> to the building's AABB.</summary>
        public float AabbDistanceSq(Vector2 point)
        {
            float dx = point.X < Min.X ? Min.X - point.X : (point.X > Max.X ? point.X - Max.X : 0f);
            float dy = point.Y < Min.Y ? Min.Y - point.Y : (point.Y > Max.Y ? point.Y - Max.Y : 0f);
            return dx * dx + dy * dy;
        }

        /// <summary>
        /// Computes exact squared distance from <paramref name="point"/> to the building's exterior wall cells
        /// (union of edge cell squares with half-size <paramref name="cellHalf"/>).
        /// </summary>
        public float DistanceToEdgeSq(Vector2 point, float cellHalf, out Vector2 closestWallPoint)
        {
            closestWallPoint = Center;
            if (EdgeCellCenters == null || EdgeCellCenters.Length == 0)
                return Vector2.DistanceSquared(point, Center);

            float bestD2 = float.PositiveInfinity;
            for (int i = 0; i < EdgeCellCenters.Length; i++)
            {
                var c = EdgeCellCenters[i];
                float cx = Math.Clamp(point.X, c.X - cellHalf, c.X + cellHalf);
                float cy = Math.Clamp(point.Y, c.Y - cellHalf, c.Y + cellHalf);
                float dx = point.X - cx;
                float dy = point.Y - cy;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    closestWallPoint = new Vector2(cx, cy);
                }
            }
            return bestD2;
        }

        /// <summary>
        /// Finds the walkable perimeter exit cell closest to <paramref name="toward"/> and computes
        /// the outward facing direction from the building toward <paramref name="toward"/>.
        /// </summary>
        public bool TryFindNearestExit(Vector2 toward, out Vector2 exitPos, out Vector2 outwardDir)
        {
            if (ExitPoints == null || ExitPoints.Length == 0)
            {
                exitPos = Center;
                outwardDir = Simulation.TryDirection(Center, toward, out var d0, out _) ? d0 : Vector2.UnitX;
                return false;
            }

            int bestIdx = 0;
            float bestD2 = Vector2.DistanceSquared(ExitPoints[0], toward);
            for (int i = 1; i < ExitPoints.Length; i++)
            {
                float d2 = Vector2.DistanceSquared(ExitPoints[i], toward);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    bestIdx = i;
                }
            }

            exitPos = ExitPoints[bestIdx];
            if (!Simulation.TryDirection(exitPos, toward, out outwardDir, out _))
            {
                if (!Simulation.TryDirection(Center, exitPos, out outwardDir, out _))
                    outwardDir = Vector2.UnitX;
            }
            return true;
        }
    }

    public sealed partial class MapNavGrid
    {
        MapBuildingDef[] buildings = Array.Empty<MapBuildingDef>();
        short[] buildingIdByCell = Array.Empty<short>();

        public ReadOnlySpan<MapBuildingDef> Buildings => buildings;
        public int BuildingCount => buildings.Length;

        public MapBuildingDef GetBuilding(int id) =>
            (uint)id < (uint)buildings.Length ? buildings[id] : null;

        public int GetBuildingIdAtCell(int col, int row)
        {
            if ((uint)col >= (uint)Width || (uint)row >= (uint)Height) return -1;
            int idx = row * Width + col;
            return (uint)idx < (uint)buildingIdByCell.Length ? buildingIdByCell[idx] : -1;
        }

        /// <summary>
        /// Resolves the building containing <paramref name="simPoint"/>, or the closest building whose
        /// exterior wall lies within <paramref name="maxDist"/> game units of <paramref name="simPoint"/>.
        /// </summary>
        public bool TryFindBuildingAtOrNear(Vector2 simPoint, float maxDist, out MapBuildingDef building)
        {
            building = null;
            if (!IsLoaded || buildings.Length == 0 || !Simulation.IsFinite(simPoint))
                return false;

            CellOf(simPoint.X, simPoint.Y, out int col, out int row);
            int directId = GetBuildingIdAtCell(col, row);
            if (directId >= 0)
            {
                building = buildings[directId];
                return true;
            }

            if (maxDist <= 0f) return false;
            float maxD2 = maxDist * maxDist;
            float cellHalf = Cell * 0.5f;
            float bestD2 = maxD2;
            MapBuildingDef best = null;
            for (int i = 0; i < buildings.Length; i++)
            {
                var b = buildings[i];
                if (b.AabbDistanceSq(simPoint) > bestD2) continue;
                float d2 = b.DistanceToEdgeSq(simPoint, cellHalf, out _);
                if (d2 <= bestD2)
                {
                    bestD2 = d2;
                    best = b;
                }
            }
            if (best == null) return false;
            building = best;
            return true;
        }

        void BuildBuildingCache()
        {
            int count = Width * Height;
            if (count <= 0)
            {
                buildings = Array.Empty<MapBuildingDef>();
                buildingIdByCell = Array.Empty<short>();
                return;
            }

            buildingIdByCell = new short[count];
            Array.Fill(buildingIdByCell, (short)-1);

            var visited = new byte[count];
            var queue = new int[count];
            var localState = Array.Empty<byte>();
            var localQueue = Array.Empty<int>();
            var compCells = new List<int>(64);
            var edgeCells = new List<Vector2>(32);
            var exitRing1 = new HashSet<int>();
            var exitRing2 = new HashSet<int>();
            var found = new List<MapBuildingDef>(96);
            Span<int> zoneCounts = stackalloc int[MaxZoneId + 1];

            for (int start = 0; start < count; start++)
            {
                if (visited[start] != 0) continue;
                byte fl = flags[start];
                if ((fl & NavSightBlocked) == 0 || (fl & NavWalkable) != 0) continue;

                visited[start] = 1;
                compCells.Clear();
                int qh = 0, qt = 0;
                queue[qt++] = start;
                int minC = int.MaxValue, maxC = int.MinValue;
                int minR = int.MaxValue, maxR = int.MinValue;

                while (qh < qt)
                {
                    int cur = queue[qh++];
                    compCells.Add(cur);
                    int c = cur % Width;
                    int r = cur / Width;
                    if (c < minC) minC = c;
                    if (c > maxC) maxC = c;
                    if (r < minR) minR = r;
                    if (r > maxR) maxR = r;

                    for (int d = 0; d < 4; d++)
                    {
                        int nc = c + StepDirs[d].Dx;
                        int nr = r + StepDirs[d].Dy;
                        if ((uint)nc >= (uint)Width || (uint)nr >= (uint)Height) continue;
                        int ni = nr * Width + nc;
                        if (visited[ni] != 0) continue;
                        byte nfl = flags[ni];
                        if ((nfl & NavSightBlocked) == 0 || (nfl & NavWalkable) != 0) continue;
                        visited[ni] = 1;
                        queue[qt++] = ni;
                    }
                }

                int bw = maxC - minC + 1;
                int bh = maxR - minR + 1;
                // Exclude tiny 1-cell-thin wall strips and stray slivers; keep all real buildings/structures (>= 2x2).
                if (compCells.Count < 4 || bw < 2 || bh < 2) continue;

                // Absorb strictly enclosed unwalkable interior cells (e.g. hollow building shells whose perimeter
                // is NavSightBlocked while interior cells have flags == 0) so buildingIdByCell is solid without
                // altering NavSightBlocked LOS flags or swallowing walkable/tree courtyards.
                int lw = bw + 2;
                int lh = bh + 2;
                int localCount = lw * lh;
                if (localState.Length < localCount) localState = new byte[localCount];
                else Array.Clear(localState, 0, localCount);
                if (localQueue.Length < localCount) localQueue = new int[localCount];

                for (int i = 0; i < compCells.Count; i++)
                {
                    int idx = compCells[i];
                    int lc = (idx % Width) - minC + 1;
                    int lr = (idx / Width) - minR + 1;
                    localState[lr * lw + lc] = 1;
                }

                if (bw >= 3 && bh >= 3)
                {
                    int lqh = 0, lqt = 0;
                    for (int lc = 0; lc < lw; lc++)
                    {
                        int top = lc;
                        int bot = (lh - 1) * lw + lc;
                        localState[top] = 2;
                        localQueue[lqt++] = top;
                        localState[bot] = 2;
                        localQueue[lqt++] = bot;
                    }
                    for (int lr = 1; lr < lh - 1; lr++)
                    {
                        int left = lr * lw;
                        int right = left + (lw - 1);
                        localState[left] = 2;
                        localQueue[lqt++] = left;
                        localState[right] = 2;
                        localQueue[lqt++] = right;
                    }
                    for (int r = minR; r <= maxR; r++)
                    {
                        int rowOff = r * Width;
                        int lRowOff = (r - minR + 1) * lw;
                        for (int c = minC; c <= maxC; c++)
                        {
                            int lIdx = lRowOff + (c - minC + 1);
                            if (localState[lIdx] != 0) continue;
                            byte f = flags[rowOff + c];
                            if ((f & (NavWalkable | NavDashPassable | NavTree)) != 0)
                            {
                                localState[lIdx] = 2;
                                localQueue[lqt++] = lIdx;
                            }
                        }
                    }

                    while (lqh < lqt)
                    {
                        int cur = localQueue[lqh++];
                        int lc = cur % lw;
                        int lr = cur / lw;
                        for (int d = 0; d < 4; d++)
                        {
                            int nlc = lc + StepDirs[d].Dx;
                            int nlr = lr + StepDirs[d].Dy;
                            if ((uint)nlc >= (uint)lw || (uint)nlr >= (uint)lh) continue;
                            int nlIdx = nlr * lw + nlc;
                            if (localState[nlIdx] != 0) continue;
                            localState[nlIdx] = 2;
                            localQueue[lqt++] = nlIdx;
                        }
                    }

                    for (int r = minR; r <= maxR; r++)
                    {
                        int rowOff = r * Width;
                        int lRowOff = (r - minR + 1) * lw;
                        for (int c = minC; c <= maxC; c++)
                        {
                            int lIdx = lRowOff + (c - minC + 1);
                            if (localState[lIdx] != 0) continue;
                            int idx = rowOff + c;
                            if (visited[idx] != 0 || (flags[idx] & (NavWalkable | NavDashPassable | NavTree | NavSightBlocked)) != 0)
                            {
                                localState[lIdx] = 2;
                                continue;
                            }
                            visited[idx] = 1;
                            localState[lIdx] = 1;
                            compCells.Add(idx);
                        }
                    }
                }

                zoneCounts.Clear();
                exitRing1.Clear();
                exitRing2.Clear();
                edgeCells.Clear();

                for (int i = 0; i < compCells.Count; i++)
                {
                    int idx = compCells[i];
                    int c = idx % Width;
                    int r = idx / Width;
                    int lc = c - minC + 1;
                    int lr = r - minR + 1;
                    bool isEdge = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nlc = lc + StepDirs[d].Dx;
                        int nlr = lr + StepDirs[d].Dy;
                        if (localState[nlr * lw + nlc] != 1)
                        {
                            isEdge = true;
                            break;
                        }
                    }
                    if (!isEdge) continue;

                    edgeCells.Add(CellCenter(c, r));
                    for (int dr = -2; dr <= 2; dr++)
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        if (dc == 0 && dr == 0) continue;
                        int nc = c + dc;
                        int nr = r + dr;
                        if ((uint)nc >= (uint)Width || (uint)nr >= (uint)Height) continue;
                        int ni = nr * Width + nc;
                        if (!IsCellFlagTraversable(ni)) continue;
                        byte nz = zones[ni];
                        if (nz == ZoneOutside || nz == ZoneDuelLobby0 || nz == ZoneDuelLobby1 || nz > MaxZoneId)
                            continue;
                        zoneCounts[nz]++;
                        if (Math.Abs(dc) <= 1 && Math.Abs(dr) <= 1)
                            exitRing1.Add(ni);
                        else
                            exitRing2.Add(ni);
                    }
                }

                byte bestZone = ZoneOutside;
                int bestZoneCount = 0;
                for (byte z = 1; z <= MaxZoneId; z++)
                {
                    if (zoneCounts[z] > bestZoneCount)
                    {
                        bestZoneCount = zoneCounts[z];
                        bestZone = z;
                    }
                }
                if (bestZone == ZoneOutside || bestZoneCount == 0 || edgeCells.Count == 0) continue;

                var chosenRing = exitRing1.Count > 0 ? exitRing1 : exitRing2;
                var exits = new List<Vector2>(chosenRing.Count);
                float zSum = 0f;
                foreach (int ei in chosenRing)
                {
                    if (zones[ei] != bestZone) continue;
                    int ec = ei % Width;
                    int er = ei / Width;
                    exits.Add(CellCenter(ec, er));
                    zSum += cellHeights[ei];
                }
                if (exits.Count == 0 && exitRing1.Count > 0 && exitRing2.Count > 0)
                {
                    foreach (int ei in exitRing2)
                    {
                        if (zones[ei] != bestZone) continue;
                        int ec = ei % Width;
                        int er = ei / Width;
                        exits.Add(CellCenter(ec, er));
                        zSum += cellHeights[ei];
                    }
                }
                if (exits.Count == 0) continue;

                int id = found.Count;
                if (id >= short.MaxValue) break;
                for (int i = 0; i < compCells.Count; i++)
                    buildingIdByCell[compCells[i]] = (short)id;

                var min = new Vector2(OriginX + minC * Cell, OriginY + minR * Cell);
                var max = new Vector2(OriginX + (maxC + 1) * Cell, OriginY + (maxR + 1) * Cell);
                var center = (min + max) * 0.5f;
                float halfCell = Cell * 0.5f;
                float maxR2 = 0f;
                for (int i = 0; i < edgeCells.Count; i++)
                {
                    var ec = edgeCells[i];
                    float dx = MathF.Abs(ec.X - center.X) + halfCell;
                    float dy = MathF.Abs(ec.Y - center.Y) + halfCell;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > maxR2) maxR2 = d2;
                }

                found.Add(new MapBuildingDef(
                    id,
                    bestZone,
                    min,
                    max,
                    center,
                    MathF.Sqrt(maxR2),
                    zSum / exits.Count,
                    edgeCells.ToArray(),
                    exits.ToArray()));
            }

            buildings = found.Count > 0 ? found.ToArray() : Array.Empty<MapBuildingDef>();
        }
    }
}
