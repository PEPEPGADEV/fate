using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class MapNavGrid
    {
        byte[] dashZones = Array.Empty<byte>();
        byte[] dashStepMask = Array.Empty<byte>();

        public bool IsCellDashTraversable(int col, int row) =>
            IsCellTraversableInMode(col, row, forDash: true);

        public bool IsDashTraversable(float x, float y)
        {
            if (!IsLoaded) return false;
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 && dashZones[idx] != ZoneOutside;
        }

        public bool IsDashTraversablePoint(float x, float y) =>
            IsPointTraversableInMode(x, y, ZoneOutside, forDash: true);

        public bool TraceDashSegment(Vector2 from, Vector2 to, out Vector2 lastFree) =>
            TraceSegmentCore(from, to, WallMargin - 0.02f, 0f, forDash: true, out lastFree);

        /// <summary>
        /// Traces a dash segment against buildings/cliffs/borders (passing small props via <c>dashStepMask</c>) and,
        /// on impact, returns the last free point and unit outward surface normal for obstacle ricochets.
        /// </summary>
        public bool TraceDashSegmentWithNormal(Vector2 from, Vector2 to, out Vector2 lastFree, out Vector2 hitNormal)
        {
            hitNormal = default;
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to)) { lastFree = from; return false; }
            if (!IsLoaded) { lastFree = to; return true; }
            if (HasSnowZone && TryGetShiftedSnowOffsetX(from.X, from.Y, out float dx))
            {
                bool okShifted = TraceDashSegmentWithNormal(
                    new Vector2(from.X + dx, from.Y),
                    new Vector2(to.X + dx, to.Y),
                    out var shiftedLast, out hitNormal);
                lastFree = new Vector2(shiftedLast.X - dx, shiftedLast.Y);
                return okShifted;
            }
            var rawDelta = to - from;
            var fallbackNormal = rawDelta.LengthSquared() > 1e-8f ? -Vector2.Normalize(rawDelta) : Vector2.UnitX;

            if (!IsPointTraversableInMode(from.X, from.Y, ZoneOutside, forDash: true))
            {
                CellOf(from.X, from.Y, out int fc, out int fr);
                if (IsCellTraversableInMode(fc, fr, forDash: true))
                    from = ClampPointInCellMode(fc, fr, from, forDash: true);
                else { lastFree = from; hitNormal = fallbackNormal; return false; }
            }
            if (!IsPointTraversableInMode(from.X, from.Y, ZoneOutside, forDash: true))
            { lastFree = from; hitNormal = fallbackNormal; return false; }
            if (!TryClipSegmentToBox(from, to, OriginX - Cell, OriginY - Cell,
                OriginX + (Width + 1) * Cell, OriginY + (Height + 1) * Cell, out _, out to))
            {
                lastFree = from;
                hitNormal = fallbackNormal;
                return false;
            }

            CellOf(from.X, from.Y, out int col, out int row);
            CellOf(to.X, to.Y, out int endCol, out int endRow);
            Vector2 delta = to - from;
            float distSq = delta.LengthSquared();
            if (distSq <= 1e-8f)
            {
                bool ok = ((col == endCol && row == endRow) || CanStepCellsInMode(col, row, endCol, endRow, forDash: true))
                    && IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash: true);
                lastFree = ok ? to : from;
                if (!ok) hitNormal = fallbackNormal;
                return ok;
            }

            float wallMargin = WallMargin - 0.02f;
            float backoffT = MathF.Min(0.5f, 0.005f / MathF.Sqrt(distSq));
            int stepX = delta.X > 1e-7f ? 1 : (delta.X < -1e-7f ? -1 : 0);
            int stepY = delta.Y > 1e-7f ? 1 : (delta.Y < -1e-7f ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - from.X) / delta.X)
                : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - from.X) / delta.X) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(Cell / delta.X) : float.PositiveInfinity;
            float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - from.Y) / delta.Y)
                : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - from.Y) / delta.Y) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(Cell / delta.Y) : float.PositiveInfinity;

            float tEnter = 0f;
            int maxIters = Math.Abs(endCol - col) + Math.Abs(endRow - row) + 8;
            for (int iter = 0; iter < maxIters; iter++)
            {
                bool inEndCell = col == endCol && row == endRow;
                float tNext = MathF.Min(tMaxX, tMaxY);
                float tExit = inEndCell ? 1f : MathF.Min(1f, tNext);
                byte mask = dashStepMask[row * Width + col];

                if (mask != 0xFF && TryClipDashCellWithNormal(
                    col, row, mask, from, delta, distSq, tEnter, tExit, wallMargin, out float hitT, out var cellNormal))
                {
                    lastFree = SafePointAlong(from, delta, tEnter, hitT, backoffT, forDash: true);
                    hitNormal = cellNormal.LengthSquared() > 1e-6f ? Vector2.Normalize(cellNormal) : fallbackNormal;
                    return false;
                }
                if (inEndCell)
                {
                    if (IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash: true)) { lastFree = to; return true; }
                    lastFree = SafePointAlong(from, delta, tEnter, 1f, backoffT, forDash: true);
                    hitNormal = fallbackNormal;
                    return false;
                }
                if (tNext >= 1f)
                {
                    if (CanStepCellsInMode(col, row, endCol, endRow, forDash: true) && IsPointTraversableInMode(to.X, to.Y, ZoneOutside, forDash: true))
                    { lastFree = to; return true; }
                    lastFree = SafePointAlong(from, delta, tEnter, 1f, backoffT, forDash: true);
                    hitNormal = fallbackNormal;
                    return false;
                }

                int nextCol = col, nextRow = row;
                if (stepX != 0 && stepY != 0 && MathF.Abs(tMaxX - tMaxY) <= 1e-6f)
                {
                    nextCol += stepX; nextRow += stepY; tMaxX += tDeltaX; tMaxY += tDeltaY;
                }
                else if (stepX != 0 && (stepY == 0 || tMaxX <= tMaxY))
                {
                    nextCol += stepX; tMaxX += tDeltaX;
                }
                else
                {
                    nextRow += stepY; tMaxY += tDeltaY;
                }

                if (!CanStepCellsInMode(col, row, nextCol, nextRow, forDash: true))
                {
                    lastFree = SafePointAlong(from, delta, tEnter, tNext, backoffT, forDash: true);
                    var stepNorm = new Vector2(col - nextCol, row - nextRow);
                    hitNormal = stepNorm.LengthSquared() > 1e-6f ? Vector2.Normalize(stepNorm) : fallbackNormal;
                    return false;
                }
                col = nextCol; row = nextRow; tEnter = tNext;
            }

            lastFree = SafePointAlong(from, delta, tEnter, tEnter, backoffT, forDash: true);
            hitNormal = fallbackNormal;
            return false;
        }

        bool TryClipDashCellWithNormal(
            int col, int row, byte mask, Vector2 from, Vector2 delta, float distSq,
            float tEnter, float tExit, float wallMargin, out float hitT, out Vector2 normal)
        {
            float cx0 = OriginX + col * Cell, cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell, cy1 = cy0 + Cell;
            float xEnter = from.X + delta.X * tEnter, yEnter = from.Y + delta.Y * tEnter;
            float xExit = from.X + delta.X * tExit, yExit = from.Y + delta.Y * tExit;
            bool clipped = false;
            float bestT = float.PositiveInfinity;
            Vector2 bestNormal = default;

            void Record(float t, Vector2 n)
            {
                if (!clipped || t < bestT - 1e-5f)
                {
                    clipped = true;
                    bestT = t;
                    bestNormal = n;
                }
                else if (MathF.Abs(t - bestT) <= 1e-5f)
                {
                    bestNormal += n;
                }
            }

            void TestSlab(float fromCoord, float deltaCoord, float enterCoord, float exitCoord, float bound, bool isMin, Vector2 n)
            {
                if (isMin ? enterCoord < bound : enterCoord > bound)
                {
                    Record(tEnter, n);
                    return;
                }
                bool crosses = isMin ? (deltaCoord < -1e-9f && exitCoord < bound) : (deltaCoord > 1e-9f && exitCoord > bound);
                if (crosses)
                    Record(Math.Clamp((bound - fromCoord) / deltaCoord, tEnter, tExit), n);
            }

            void TestCorner(float vx, float vy)
            {
                float rSq = wallMargin * wallMargin;
                float fx = from.X - vx, fy = from.Y - vy;
                float ex = fx + delta.X * tEnter, ey = fy + delta.Y * tEnter;
                if (ex * ex + ey * ey < rSq)
                {
                    var n = new Vector2(ex, ey);
                    Record(tEnter, n.LengthSquared() > 1e-6f ? Vector2.Normalize(n) : Vector2.UnitX);
                    return;
                }
                float b = fx * delta.X + fy * delta.Y, c = fx * fx + fy * fy;
                float disc = b * b - distSq * (c - rSq);
                if (disc <= 0f) return;
                float sqrtDisc = MathF.Sqrt(disc);
                float lo = MathF.Max(tEnter, (-b - sqrtDisc) / distSq);
                float hi = MathF.Min(tExit, (-b + sqrtDisc) / distSq);
                if (lo < hi)
                {
                    float mid = 0.5f * (lo + hi);
                    float mx = fx + delta.X * mid, my = fy + delta.Y * mid;
                    if (mx * mx + my * my < rSq)
                    {
                        var n = new Vector2(fx + delta.X * lo, fy + delta.Y * lo);
                        Record(lo, n.LengthSquared() > 1e-6f ? Vector2.Normalize(n) : Vector2.UnitX);
                    }
                }
            }

            if ((mask & (1 << 1)) == 0) TestSlab(from.X, delta.X, xEnter, xExit, cx0 + wallMargin, true, Vector2.UnitX);
            if ((mask & (1 << 0)) == 0) TestSlab(from.X, delta.X, xEnter, xExit, cx1 - wallMargin, false, -Vector2.UnitX);
            if ((mask & (1 << 3)) == 0) TestSlab(from.Y, delta.Y, yEnter, yExit, cy0 + wallMargin, true, Vector2.UnitY);
            if ((mask & (1 << 2)) == 0) TestSlab(from.Y, delta.Y, yEnter, yExit, cy1 - wallMargin, false, -Vector2.UnitY);

            if ((mask & 0x8A) == 0x0A) TestCorner(cx0, cy0);
            if ((mask & 0x29) == 0x09) TestCorner(cx1, cy0);
            if ((mask & 0x46) == 0x06) TestCorner(cx0, cy1);
            if ((mask & 0x15) == 0x05) TestCorner(cx1, cy1);

            hitT = bestT;
            normal = bestNormal;
            return clipped;
        }

        public Vector2 SettleDashPosition(Vector2 pos, Vector2 fallbackFrom, byte requiredZone = ZoneOutside, ushort requiredComponent = 0)
        {
            if (!IsLoaded || !Simulation.IsFinite(pos)) return pos;
            if (HasSnowZone && (TryGetShiftedSnowOffsetX(pos.X, pos.Y, out float dx)
                || (Simulation.IsFinite(fallbackFrom) && TryGetShiftedSnowOffsetX(fallbackFrom.X, fallbackFrom.Y, out dx))))
            {
                var shiftedFallback = Simulation.IsFinite(fallbackFrom)
                    ? new Vector2(fallbackFrom.X + dx, fallbackFrom.Y)
                    : fallbackFrom;
                var settled = SettleDashPositionCore(new Vector2(pos.X + dx, pos.Y), shiftedFallback, requiredZone, requiredComponent);
                return new Vector2(settled.X - dx, settled.Y);
            }
            return SettleDashPositionCore(pos, fallbackFrom, requiredZone, requiredComponent);
        }

        Vector2 SettleDashPositionCore(Vector2 pos, Vector2 fallbackFrom, byte requiredZone, ushort requiredComponent)
        {
            if (IsValidWalkableTarget(pos, requiredZone, requiredComponent))
                return pos;

            var nearest = NearestFree(pos, requiredZone, requiredComponent);
            if (TraceDashSegment(pos, nearest, out _))
                return nearest;

            if (Simulation.IsFinite(fallbackFrom))
            {
                var delta = fallbackFrom - pos;
                float dist = delta.Length();
                if (dist > 1e-4f)
                {
                    float step = Cell * 0.25f;
                    int steps = Math.Min(64, Math.Max(1, (int)MathF.Ceiling(dist / step)));
                    var dir = delta / dist;
                    for (int i = 1; i <= steps; i++)
                    {
                        var pt = pos + dir * MathF.Min(dist, i * step);
                        if (IsValidWalkableTarget(pt, requiredZone, requiredComponent) && TraceDashSegment(pos, pt, out _))
                            return pt;
                    }
                }
                if (IsValidWalkableTarget(fallbackFrom, requiredZone, requiredComponent))
                    return fallbackFrom;
            }
            return nearest;
        }

        bool IsValidWalkableTarget(Vector2 pt, byte requiredZone, ushort requiredComponent) =>
            requiredZone != ZoneOutside
                ? IsTraversableInZone(pt.X, pt.Y, requiredZone) && (requiredComponent == 0 || ComponentId(pt.X, pt.Y) == requiredComponent)
                : IsWalkablePoint(pt.X, pt.Y);

        bool IsCellTraversableInMode(int col, int row, bool forDash)
        {
            if (!IsLoaded || col < 0 || row < 0 || col >= Width || row >= Height) return false;
            int idx = row * Width + col;
            return forDash
                ? dashZones[idx] != ZoneOutside
                : IsCellFlagTraversable(idx) && zones[idx] != ZoneOutside;
        }

        bool CanStepCellsInMode(int fromCol, int fromRow, int toCol, int toRow, bool forDash)
        {
            if (!forDash) return CanStepCells(fromCol, fromRow, toCol, toRow);
            if (!IsLoaded) return true;
            if (fromCol < 0 || fromRow < 0 || fromCol >= Width || fromRow >= Height) return false;
            int dc = toCol - fromCol;
            int dr = toRow - fromRow;
            if (Math.Abs(dc) > 1 || Math.Abs(dr) > 1) return false;
            int idx = fromRow * Width + fromCol;
            if (dc == 0 && dr == 0) return dashZones[idx] != ZoneOutside;
            byte bit = DirBitByOffset[(dc + 1) * 3 + (dr + 1)];
            return (dashStepMask[idx] & bit) != 0;
        }

        bool IsPointTraversableInMode(float x, float y, byte requiredZone, bool forDash)
        {
            if (!IsLoaded) return true;
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            CellOf(x, y, out int col, out int row);
            if (!IsCellTraversableInMode(col, row, forDash)) return false;
            int idx = row * Width + col;
            byte zone = (forDash ? dashZones : zones)[idx];
            if (zone == ZoneOutside) return false;
            if (requiredZone != ZoneOutside && zone != requiredZone) return false;

            float cx0 = OriginX + col * Cell;
            float cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell;
            float cy1 = cy0 + Cell;
            float margin = WallMargin - 0.02f;
            byte mask = (forDash ? dashStepMask : stepMask)[idx];

            if ((mask & (1 << 1)) == 0 && x < cx0 + margin) return false;
            if ((mask & (1 << 0)) == 0 && x > cx1 - margin) return false;
            if ((mask & (1 << 3)) == 0 && y < cy0 + margin) return false;
            if ((mask & (1 << 2)) == 0 && y > cy1 - margin) return false;

            float marginSq = margin * margin;
            if ((mask & (1 << 7)) == 0 && DistSq(x, y, cx0, cy0) < marginSq) return false;
            if ((mask & (1 << 5)) == 0 && DistSq(x, y, cx1, cy0) < marginSq) return false;
            if ((mask & (1 << 6)) == 0 && DistSq(x, y, cx0, cy1) < marginSq) return false;
            if ((mask & (1 << 4)) == 0 && DistSq(x, y, cx1, cy1) < marginSq) return false;
            return true;
        }

        static float DistSq(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx, dy = ay - by;
            return dx * dx + dy * dy;
        }

        // Builds dash-specific traversability so ground dashes pass through small obstacles (poles, vending
        // machines, standalone trees, small street props) while still stopping at buildings, cliffs, and borders.
        void BuildDashNavigationCaches()
        {
            int count = Width * Height;
            dashZones = new byte[count];
            dashStepMask = new byte[count];

            for (int i = 0; i < count; i++)
            {
                if (IsCellFlagTraversable(i) && zones[i] != ZoneOutside)
                    dashZones[i] = zones[i];
            }

            var visited = new byte[count];
            var queue = new int[count];
            var compCells = new List<int>(32);

            // Pass 1: explicit NavDashPassable props (baked from small map props, even when adjacent to a building).
            for (int i = 0; i < count; i++)
            {
                if (dashZones[i] != ZoneOutside || visited[i] != 0 || (flags[i] & NavDashPassable) == 0)
                    continue;

                compCells.Clear();
                int qh = 0, qt = 0;
                visited[i] = 1;
                queue[qt++] = i;
                bool touchesBorder = false;
                byte singleZone = ZoneOutside;
                bool multiZone = false;

                while (qh < qt)
                {
                    int cur = queue[qh++];
                    compCells.Add(cur);
                    int col = cur % Width, row = cur / Width;
                    if (col == 0 || row == 0 || col == Width - 1 || row == Height - 1)
                        touchesBorder = true;

                    for (int d = 0; d < 4; d++)
                    {
                        int nc = col + StepDirs[d].Dx, nr = row + StepDirs[d].Dy;
                        if (nc < 0 || nr < 0 || nc >= Width || nr >= Height) continue;
                        int ni = nr * Width + nc;
                        if (IsCellFlagTraversable(ni) && zones[ni] != ZoneOutside)
                        {
                            byte nz = zones[ni];
                            if (singleZone == ZoneOutside) singleZone = nz;
                            else if (singleZone != nz) multiZone = true;
                        }
                        else if (dashZones[ni] == ZoneOutside && visited[ni] == 0 && (flags[ni] & NavDashPassable) != 0)
                        {
                            visited[ni] = 1;
                            queue[qt++] = ni;
                        }
                    }
                }

                if (!touchesBorder && !multiZone && singleZone != ZoneOutside)
                {
                    for (int k = 0; k < compCells.Count; k++)
                        dashZones[compCells[k]] = singleZone;
                }
            }

            // Pass 2: small isolated interior obstacle islands (trees, curb specks, unflagged tiny props, synthetic grids).
            Array.Clear(visited, 0, count);
            for (int i = 0; i < count; i++)
            {
                if (dashZones[i] != ZoneOutside || visited[i] != 0)
                    continue;

                compCells.Clear();
                int qh = 0, qt = 0;
                visited[i] = 1;
                queue[qt++] = i;

                bool touchesBorder = false;
                byte singleZone = ZoneOutside;
                bool multiZone = false;
                int minC = Width, maxC = 0, minR = Height, maxR = 0;
                int treeCells = 0, sightCells = 0;
                float minWalkH = float.PositiveInfinity, maxWalkH = float.NegativeInfinity;

                while (qh < qt)
                {
                    int cur = queue[qh++];
                    compCells.Add(cur);
                    int col = cur % Width, row = cur / Width;
                    if (col == 0 || row == 0 || col == Width - 1 || row == Height - 1)
                        touchesBorder = true;
                    if (col < minC) minC = col;
                    if (col > maxC) maxC = col;
                    if (row < minR) minR = row;
                    if (row > maxR) maxR = row;
                    byte fl = flags[cur];
                    if ((fl & NavTree) != 0) treeCells++;
                    if ((fl & NavSightBlocked) != 0) sightCells++;

                    for (int d = 0; d < 4; d++)
                    {
                        int nc = col + StepDirs[d].Dx, nr = row + StepDirs[d].Dy;
                        if (nc < 0 || nr < 0 || nc >= Width || nr >= Height) continue;
                        int ni = nr * Width + nc;
                        if (IsCellFlagTraversable(ni) && zones[ni] != ZoneOutside)
                        {
                            byte nz = zones[ni];
                            if (singleZone == ZoneOutside) singleZone = nz;
                            else if (singleZone != nz) multiZone = true;
                            float nh = cellHeights[ni];
                            if (nh < minWalkH) minWalkH = nh;
                            if (nh > maxWalkH) maxWalkH = nh;
                        }
                        else if (dashZones[ni] == ZoneOutside && visited[ni] == 0)
                        {
                            visited[ni] = 1;
                            queue[qt++] = ni;
                        }
                    }
                }

                if (touchesBorder || multiZone || singleZone == ZoneOutside)
                    continue;
                if (maxWalkH - minWalkH > MaxStepHeight)
                    continue;

                int n = compCells.Count;
                int span = Math.Max(maxC - minC + 1, maxR - minR + 1);
                bool allTree = treeCells == n;
                bool isSmall = (allTree && n <= 9 && span <= SmallObstacleMaxSpan)
                    || (n <= SmallObstacleMaxCells && span <= SmallObstacleMaxSpan && (sightCells == 0 || n <= 4));
                if (!isSmall)
                    continue;

                for (int k = 0; k < n; k++)
                    dashZones[compCells[k]] = singleZone;
            }

            // Build 8-direction dashStepMask with identical MaxStepHeight cliff protection as stepMask.
            for (int r = 0; r < Height; r++)
            {
                int rowOff = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    int idx = rowOff + c;
                    byte fromZone = dashZones[idx];
                    if (fromZone == ZoneOutside) continue;

                    byte mask = 0;
                    float hFrom = cellHeights[idx];
                    for (int d = 0; d < StepDirs.Length; d++)
                    {
                        int dc = StepDirs[d].Dx, dr = StepDirs[d].Dy;
                        int nc = c + dc, nr = r + dr;
                        if (nc < 0 || nr < 0 || nc >= Width || nr >= Height) continue;
                        int nIdx = nr * Width + nc;
                        if (dashZones[nIdx] != fromZone) continue;

                        if (dc == 0 || dr == 0)
                        {
                            if (MathF.Abs(cellHeights[nIdx] - hFrom) <= MaxStepHeight)
                                mask |= (byte)(1 << d);
                            continue;
                        }

                        int sideX = r * Width + nc;
                        int sideY = nr * Width + c;
                        if (dashZones[sideX] != fromZone || dashZones[sideY] != fromZone) continue;
                        float hX = cellHeights[sideX], hY = cellHeights[sideY], hTo = cellHeights[nIdx];
                        if (MathF.Abs(hX - hFrom) <= MaxStepHeight
                            && MathF.Abs(hY - hFrom) <= MaxStepHeight
                            && MathF.Abs(hTo - hX) <= MaxStepHeight
                            && MathF.Abs(hTo - hY) <= MaxStepHeight)
                            mask |= (byte)(1 << d);
                    }
                    dashStepMask[idx] = mask;
                }
            }
        }
    }
}
