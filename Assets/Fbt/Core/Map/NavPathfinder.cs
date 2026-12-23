using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Per-Simulation zero-allocation binary-heap A* pathfinder with cliff height-step checks
    /// and line-of-sight waypoint smoothing. Kept per Simulation so MapNavGrid stays immutable.
    /// </summary>
    public sealed class NavPathfinder
    {
        const float Sqrt2 = 1.4142135623730951f;
        const float HeuristicWeight = 1.002f;
        const int SearchLimit = 65536;
        const int SmoothAhead = 16;

        static readonly int[] StepDx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] StepDy = { 0, 0, 1, -1, 1, -1, 1, -1 };
        static readonly float[] StepCost = { 1f, 1f, 1f, 1f, Sqrt2, Sqrt2, Sqrt2, Sqrt2 };

        int[] heapNode = new int[4096];
        float[] heapCost = new float[4096];
        int heapSize;

        ushort[] stamp = Array.Empty<ushort>();
        float[] gScore = Array.Empty<float>();
        byte[] cameDir = Array.Empty<byte>();
        int searchGen;

        readonly List<int> cells = new List<int>(64);
        readonly List<Vector2> rawPoints = new List<Vector2>(64);
        readonly List<Vector2> smoothed = new List<Vector2>(32);

        /// <summary>
        /// Pre-allocates per-cell A* search buffers for <paramref name="nav"/> so the first mid-combat
        /// pathfind does not trigger LOH allocations.
        /// </summary>
        public void Warmup(MapNavGrid nav)
        {
            if (nav == null || !nav.IsLoaded) return;
            EnsureCapacity(nav.Width * nav.Height);
        }

        void EnsureCapacity(int cellCount)
        {
            if (cellCount <= 0 || stamp.Length >= cellCount) return;
            stamp = new ushort[cellCount];
            gScore = new float[cellCount];
            cameDir = new byte[cellCount];
            searchGen = 0;
        }

        void HeapPush(int node, float cost)
        {
            heapSize++;
            if (heapSize >= heapNode.Length)
            {
                int newSize = heapNode.Length * 2;
                Array.Resize(ref heapNode, newSize);
                Array.Resize(ref heapCost, newSize);
            }
            int at = heapSize;
            while (at > 1)
            {
                int parent = at >> 1;
                if (heapCost[parent] <= cost) break;
                heapNode[at] = heapNode[parent];
                heapCost[at] = heapCost[parent];
                at = parent;
            }
            heapNode[at] = node;
            heapCost[at] = cost;
        }

        int HeapPop()
        {
            int top = heapNode[1];
            int lastNode = heapNode[heapSize];
            float lastCost = heapCost[heapSize];
            heapSize--;
            int at = 1;
            while (heapSize > 0)
            {
                int child = at << 1;
                if (child > heapSize) break;
                if (child < heapSize && heapCost[child + 1] < heapCost[child]) child++;
                if (lastCost <= heapCost[child]) break;
                heapNode[at] = heapNode[child];
                heapCost[at] = heapCost[child];
                at = child;
            }
            if (heapSize > 0)
            {
                heapNode[at] = lastNode;
                heapCost[at] = lastCost;
            }
            return top;
        }

        public bool FindPath(MapNavGrid grid, Vector2 startPos, Vector2 goalPos, List<Vector2> outFollowingWaypoints, out Vector2 firstTarget)
        {
            outFollowingWaypoints.Clear();
            if (grid == null || !grid.IsLoaded)
            {
                firstTarget = goalPos;
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }
            if (grid.TryGetMansionSubGrid(startPos.X, startPos.Y, out var mSub))
                grid = mSub;
            if (grid.HasSnowZone && MapNavGrid.TryGetShiftedSnowOffsetX(startPos.X, startPos.Y, out float dx))
            {
                bool ok = FindPath(grid, new Vector2(startPos.X + dx, startPos.Y), new Vector2(goalPos.X + dx, goalPos.Y),
                    outFollowingWaypoints, out firstTarget);
                firstTarget = new Vector2(firstTarget.X - dx, firstTarget.Y);
                for (int i = 0; i < outFollowingWaypoints.Count; i++)
                    outFollowingWaypoints[i] = new Vector2(outFollowingWaypoints[i].X - dx, outFollowingWaypoints[i].Y);
                return ok;
            }

            byte zone = grid.ZoneId(startPos.X, startPos.Y);
            if (zone == MapNavGrid.ZoneOutside)
            {
                var free = grid.NearestFree(startPos, MapNavGrid.ZoneOutside);
                zone = grid.ZoneId(free.X, free.Y);
            }

            var clampedStart = grid.NearestFree(startPos, zone);
            ushort startComp = grid.ComponentId(clampedStart.X, clampedStart.Y);
            var clampedGoal = grid.ResolveMoveGoal(clampedStart, goalPos, startComp, zone, out bool isExterior);
            return FindPathResolved(grid, startPos, goalPos, clampedStart, clampedGoal, startComp, isExterior, outFollowingWaypoints, out firstTarget);
        }

        internal bool FindPathResolved(MapNavGrid grid, Vector2 startPos, Vector2 goalPos,
            Vector2 clampedStart, Vector2 clampedGoal, ushort startComp, bool isExterior,
            List<Vector2> outFollowingWaypoints, out Vector2 firstTarget)
        {
            outFollowingWaypoints.Clear();
            if (grid == null || !grid.IsLoaded)
            {
                firstTarget = goalPos;
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }
            if (grid.TryGetMansionSubGrid(clampedStart.X, clampedStart.Y, out var mSub))
                grid = mSub;
            if (grid.HasSnowZone && MapNavGrid.TryGetShiftedSnowOffsetX(clampedStart.X, clampedStart.Y, out float dx))
            {
                bool ok = FindPathResolved(grid,
                    new Vector2(startPos.X + dx, startPos.Y),
                    new Vector2(goalPos.X + dx, goalPos.Y),
                    new Vector2(clampedStart.X + dx, clampedStart.Y),
                    new Vector2(clampedGoal.X + dx, clampedGoal.Y),
                    startComp, isExterior, outFollowingWaypoints, out firstTarget);
                firstTarget = new Vector2(firstTarget.X - dx, firstTarget.Y);
                for (int i = 0; i < outFollowingWaypoints.Count; i++)
                    outFollowingWaypoints[i] = new Vector2(outFollowingWaypoints[i].X - dx, outFollowingWaypoints[i].Y);
                return ok;
            }

            if (grid.IsWalkablePoint(startPos.X, startPos.Y) && grid.LineFreeForPath(startPos, clampedGoal))
            {
                firstTarget = clampedGoal;
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }
            if (startComp != 0 && grid.ComponentId(clampedGoal.X, clampedGoal.Y) != startComp)
            {
                grid.TraceSegment(clampedStart, clampedGoal, out firstTarget);
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }

            grid.CellOf(clampedStart.X, clampedStart.Y, out int startCol, out int startRow);
            grid.CellOf(clampedGoal.X, clampedGoal.Y, out int goalCol, out int goalRow);
            int width = grid.Width;
            int height = grid.Height;
            if (startCol < 0 || startRow < 0 || startCol >= width || startRow >= height
                || goalCol < 0 || goalRow < 0 || goalCol >= width || goalRow >= height)
            {
                firstTarget = clampedStart;
                return false;
            }

            int start = startRow * width + startCol;
            int goal = goalRow * width + goalCol;

            EnsureCapacity(width * height);
            if (searchGen >= ushort.MaxValue - 2)
            {
                Array.Clear(stamp, 0, stamp.Length);
                searchGen = 0;
            }
            ushort openGen = (ushort)(searchGen + 1);
            ushort closedGen = (ushort)(searchGen + 2);
            searchGen = closedGen;
            var stampArr = stamp;
            var gArr = gScore;
            var cameDirArr = cameDir;

            stampArr[start] = openGen;
            gArr[start] = 0f;
            heapSize = 0;
            HeapPush(start, 0f);

            int best = start;
            int bestGap = Math.Abs(startCol - goalCol) + Math.Abs(startRow - goalRow);
            int visited = 0;
            float maxExteriorCost = isExterior
                ? Vector2.Distance(clampedStart, clampedGoal) / grid.Cell * 1.5f + 4f
                : float.PositiveInfinity;

            while (heapSize > 0)
            {
                int node = HeapPop();
                if (node == goal)
                {
                    best = goal;
                    break;
                }
                if (stampArr[node] == closedGen) continue;
                stampArr[node] = closedGen;
                visited++;
                if (visited > SearchLimit) break;

                int col = node % width;
                int row = node / width;
                int gap = Math.Abs(col - goalCol) + Math.Abs(row - goalRow);
                if (gap < bestGap)
                {
                    best = node;
                    bestGap = gap;
                }

                float baseG = gArr[node];
                byte mask = grid.CellStepMask(node);
                for (int s = 0; s < 8; s++)
                {
                    if ((mask & (1 << s)) == 0) continue;
                    int nextCol = col + StepDx[s];
                    int nextRow = row + StepDy[s];

                    int nextNode = nextRow * width + nextCol;
                    float total = baseG + StepCost[s];
                    ushort st = stampArr[nextNode];
                    if (st == closedGen) continue;
                    if (st != openGen || total < gArr[nextNode])
                    {
                        int hdx = Math.Abs(nextCol - goalCol);
                        int hdy = Math.Abs(nextRow - goalRow);
                        float octile = Math.Max(hdx, hdy) + (Sqrt2 - 1f) * Math.Min(hdx, hdy);
                        if (isExterior && total + octile > maxExteriorCost) continue;
                        stampArr[nextNode] = openGen;
                        gArr[nextNode] = total;
                        cameDirArr[nextNode] = (byte)s;
                        float h = octile * HeuristicWeight;
                        HeapPush(nextNode, total + h);
                    }
                }
            }

            if (isExterior && (best != goal || gArr[goal] > maxExteriorCost))
            {
                Vector2 traceEnd = goalPos;
                if (Simulation.TryDirection(clampedStart, goalPos, out var rayDir, out double rayDist))
                {
                    float maxRay = (grid.Width + grid.Height) * grid.Cell;
                    if (rayDist > maxRay) traceEnd = clampedStart + rayDir * maxRay;
                }
                grid.TraceSegment(clampedStart, traceEnd, out firstTarget);
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }

            if (best == start)
            {
                grid.TraceSegment(clampedStart, clampedGoal, out firstTarget);
                return Vector2.DistanceSquared(startPos, firstTarget) > 1e-4f;
            }

            cells.Clear();
            int cur = best;
            while (cur != start)
            {
                cells.Add(cur);
                int d = cameDirArr[cur];
                cur -= StepDy[d] * width + StepDx[d];
            }

            rawPoints.Clear();
            var startCenter = grid.CellCenter(startCol, startRow);
            if (Vector2.DistanceSquared(clampedStart, startCenter) > 1e-4f)
                rawPoints.Add(startCenter);

            int runStartIndex = rawPoints.Count;
            int prevCol = startCol, prevRow = startRow;
            int lastDc = int.MinValue, lastDr = int.MinValue;
            for (int i = cells.Count - 1; i >= 0; i--)
            {
                int c = cells[i];
                int col = c % width;
                int row = c / width;
                int dc = col - prevCol;
                int dr = row - prevRow;
                if (rawPoints.Count > runStartIndex && dc == lastDc && dr == lastDr)
                    rawPoints[rawPoints.Count - 1] = grid.CellCenter(col, row);
                else
                {
                    rawPoints.Add(grid.CellCenter(col, row));
                    lastDc = dc;
                    lastDr = dr;
                }
                prevCol = col;
                prevRow = row;
            }

            var finalPoint = best == goal
                ? clampedGoal
                : grid.ClampPointInCell(best % width, best / width, goalPos);
            if (rawPoints.Count == 0 || Vector2.DistanceSquared(rawPoints[rawPoints.Count - 1], finalPoint) > 1e-4f)
                rawPoints.Add(finalPoint);

            // Smooth waypoints by line-of-sight lookahead
            smoothed.Clear();
            var from = clampedStart;
            int at = 0;
            int maxPoints = MapNavGrid.MaxMoveWaypoints + 1;
            while (at < rawPoints.Count && smoothed.Count < maxPoints)
            {
                int far = at;
                int maxProbe = Math.Min(rawPoints.Count - 1, at + SmoothAhead);
                for (int probe = maxProbe; probe > at; probe--)
                {
                    if (grid.LineFreeForPath(from, rawPoints[probe]))
                    {
                        far = probe;
                        break;
                    }
                }
                var chosen = rawPoints[far];
                if (Vector2.DistanceSquared(startPos, chosen) > 1e-4f || smoothed.Count > 0)
                    smoothed.Add(chosen);
                from = chosen;
                at = far + 1;
            }

            if (smoothed.Count == 0)
            {
                firstTarget = clampedStart;
                return false;
            }

            firstTarget = smoothed[0];
            for (int i = 1; i < smoothed.Count; i++)
                outFollowingWaypoints.Add(smoothed[i]);
            return true;
        }

        /// <summary>
        /// Computes the smoothed walkable waypoint sequence from <paramref name="startPos"/> to <paramref name="goalPos"/>
        /// (writing <c>firstTarget</c> followed by remaining waypoints into <paramref name="outPath"/>) for visual path guides.
        /// </summary>
        public bool TryComputeGuidePath(MapNavGrid grid, Vector2 startPos, Vector2 goalPos, List<Vector2> outPath)
        {
            if (outPath == null) throw new ArgumentNullException(nameof(outPath));
            outPath.Clear();
            if (grid == null || !grid.IsLoaded)
                return false;

            if (!FindPath(grid, startPos, goalPos, outPath, out var firstTarget))
                return false;

            outPath.Insert(0, firstTarget);
            return outPath.Count > 0;
        }

        /// <summary>
        /// Evaluates the normalized 2D guide direction from <paramref name="currentPos"/> along a previously computed
        /// smoothed <paramref name="path"/> toward <paramref name="goalPos"/>, advancing past reached waypoints and
        /// unobstructed walking shortcuts (<see cref="MapNavGrid.LineFreeForPath"/>) without cutting through walls.
        /// </summary>
        public static Vector2 SampleGuideDirection(MapNavGrid grid, Vector2 currentPos, Vector2 goalPos, IReadOnlyList<Vector2> path)
        {
            Vector2 target = goalPos;
            if (path != null && path.Count > 0)
            {
                bool hasNav = grid != null && grid.IsLoaded;
                MapNavGrid activeGrid = grid;
                if (hasNav && grid.TryGetMansionSubGrid(currentPos.X, currentPos.Y, out var mSub))
                    activeGrid = mSub;

                Vector2 losOrigin = currentPos;
                if (hasNav && !activeGrid.IsWalkablePoint(losOrigin.X, losOrigin.Y))
                    losOrigin = activeGrid.NearestFree(losOrigin, activeGrid.ZoneId(losOrigin.X, losOrigin.Y));

                const float ArrivalDistSq = 24f * 24f;
                int idx = 0;
                while (idx + 1 < path.Count)
                {
                    if (Vector2.DistanceSquared(currentPos, path[idx]) <= ArrivalDistSq)
                    {
                        idx++;
                        continue;
                    }
                    if (hasNav && activeGrid.LineFreeForPath(losOrigin, path[idx + 1]))
                    {
                        idx++;
                        continue;
                    }
                    break;
                }
                target = path[idx];
            }

            Vector2 delta = target - currentPos;
            float lenSq = delta.LengthSquared();
            if (lenSq <= 1e-6f)
            {
                delta = goalPos - currentPos;
                lenSq = delta.LengthSquared();
            }
            if (lenSq <= 1e-6f) return Vector2.UnitY;
            return delta / MathF.Sqrt(lenSq);
        }
    }
}
