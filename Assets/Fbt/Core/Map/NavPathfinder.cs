using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Per-Simulation zero-allocation binary-heap A* pathfinder with cliff height-step checks
    /// and line-of-sight waypoint smoothing. Kept per Simulation so MapNavGrid stays immutable.
    /// </summary>
    internal sealed class NavPathfinder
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

        int[] stamp = Array.Empty<int>();
        float[] gScore = Array.Empty<float>();
        int[] cameFrom = Array.Empty<int>();
        byte[] closed = Array.Empty<byte>();
        int searchGen;

        readonly List<int> cells = new List<int>(64);
        readonly List<Vector2> rawPoints = new List<Vector2>(64);
        readonly List<Vector2> smoothed = new List<Vector2>(32);

        void EnsureCapacity(int cellCount)
        {
            if (stamp.Length >= cellCount) return;
            stamp = new int[cellCount];
            gScore = new float[cellCount];
            cameFrom = new int[cellCount];
            closed = new byte[cellCount];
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
            searchGen++;
            if (searchGen == int.MaxValue)
            {
                Array.Clear(stamp, 0, stamp.Length);
                searchGen = 1;
            }
            int gen = searchGen;
            var stampArr = stamp;
            var closedArr = closed;
            var gArr = gScore;
            var cameArr = cameFrom;

            stampArr[start] = gen;
            gArr[start] = 0f;
            closedArr[start] = 0;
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
                if (stampArr[node] == gen && closedArr[node] != 0) continue;
                closedArr[node] = 1;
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
                    bool seen = stampArr[nextNode] == gen;
                    if (seen && closedArr[nextNode] != 0) continue;
                    if (!seen || total < gArr[nextNode])
                    {
                        int hdx = Math.Abs(nextCol - goalCol);
                        int hdy = Math.Abs(nextRow - goalRow);
                        float octile = Math.Max(hdx, hdy) + (Sqrt2 - 1f) * Math.Min(hdx, hdy);
                        if (isExterior && total + octile > maxExteriorCost) continue;
                        stampArr[nextNode] = gen;
                        closedArr[nextNode] = 0;
                        gArr[nextNode] = total;
                        cameArr[nextNode] = node;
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
                cur = cameFrom[cur];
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
    }
}
