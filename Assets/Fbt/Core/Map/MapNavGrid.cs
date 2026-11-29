using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;

namespace Fbt.Core
{
    /// <summary>
    /// Navigation and ground-height grid read from FNAV v1 binary assets (nav.bin / fuyuki.nav.bytes).
    /// Coordinates are in game units (Source units, 100 = 1 m in Unity view).
    /// </summary>
    public sealed partial class MapNavGrid
    {
        public const int HeaderSize = 40;
        public const byte NavWalkable = 1;
        public const byte NavTree = 2;
        public const byte NavSightBlocked = 4;
        public const byte ZoneOutside = 0;
        public const byte ZoneArena = 1;
        public const byte ZoneAotk = 2;
        public const byte ZoneUbw = 3;
        // Created by ChatGPT/Codex: maximum height delta between neighboring cell centers (stairs <= 48, cliffs >= 72).
        public const float MaxStepHeight = 48f;
        public const int MaxMoveWaypoints = 64;

        // Direction bit order matches NavPathfinder.Steps: E, W, N, S, NE, SE, NW, SW.
        internal static readonly (int Dx, int Dy)[] StepDirs =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1),
            (1, 1), (1, -1), (-1, 1), (-1, -1),
        };

        static readonly byte[] DirBitByOffset =
        {
            1 << 7, // (-1, -1)
            1 << 1, // (-1,  0)
            1 << 6, // (-1, +1)
            1 << 3, // ( 0, -1)
            0,      // ( 0,  0)
            1 << 2, // ( 0, +1)
            1 << 5, // (+1, -1)
            1 << 0, // (+1,  0)
            1 << 4, // (+1, +1)
        };

        struct CellBounds
        {
            public bool Valid;
            public int MinCol, MaxCol, MinRow, MaxRow;
            public Vector2 WorldMin, WorldMax;

            public void Include(int col, int row, float originX, float originY, float cell)
            {
                float x0 = originX + col * cell, y0 = originY + row * cell;
                float x1 = x0 + cell, y1 = y0 + cell;
                if (!Valid)
                {
                    Valid = true;
                    MinCol = MaxCol = col;
                    MinRow = MaxRow = row;
                    WorldMin = new Vector2(x0, y0);
                    WorldMax = new Vector2(x1, y1);
                }
                else
                {
                    if (col < MinCol) MinCol = col;
                    if (col > MaxCol) MaxCol = col;
                    if (row < MinRow) MinRow = row;
                    if (row > MaxRow) MaxRow = row;
                    WorldMin = Vector2.Min(WorldMin, new Vector2(x0, y0));
                    WorldMax = Vector2.Max(WorldMax, new Vector2(x1, y1));
                }
            }
        }

        public bool IsLoaded { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public float Cell { get; private set; } = 64f;
        public float OriginX { get; private set; }
        public float OriginY { get; private set; }
        public int HeightWidth { get; private set; }
        public int HeightHeight { get; private set; }
        public float HeightCell { get; private set; } = 32f;
        public float WallMargin => Cell * 0.25f;

        byte[] flags = Array.Empty<byte>();
        byte[] zones = Array.Empty<byte>();
        float[] heights = Array.Empty<float>();
        byte[] stepMask = Array.Empty<byte>();
        byte[] exteriorMask = Array.Empty<byte>();
        ushort[] componentIds = Array.Empty<ushort>();
        readonly CellBounds[] zoneBounds = new CellBounds[4];
        CellBounds allWalkBounds;
        CellBounds[] compBounds = Array.Empty<CellBounds>();

        public ReadOnlySpan<byte> Flags => flags;
        public ReadOnlySpan<byte> Zones => zones;
        public ReadOnlySpan<float> Heights => heights;


        public bool TryGetZoneWalkBounds(byte zoneId, out Vector2 min, out Vector2 max)
        {
            if (IsLoaded && zoneId < zoneBounds.Length && zoneBounds[zoneId].Valid)
            {
                min = zoneBounds[zoneId].WorldMin;
                max = zoneBounds[zoneId].WorldMax;
                return true;
            }
            min = default;
            max = default;
            return false;
        }

        public ushort ComponentId(float x, float y)
        {
            if (!IsLoaded) return 1;
            int idx = CellIndex(x, y);
            return idx >= 0 ? componentIds[idx] : (ushort)0;
        }

        internal byte CellStepMask(int cellIndex) => stepMask[cellIndex];


        public int CellIndex(float x, float y)
        {
            if (!IsLoaded) return -1;
            int col = (int)MathF.Floor((x - OriginX) / Cell);
            int row = (int)MathF.Floor((y - OriginY) / Cell);
            if (col < 0 || row < 0 || col >= Width || row >= Height) return -1;
            return row * Width + col;
        }

        public void CellOf(float x, float y, out int col, out int row)
        {
            if (!IsLoaded) { col = 0; row = 0; return; }
            col = (int)MathF.Floor((x - OriginX) / Cell);
            row = (int)MathF.Floor((y - OriginY) / Cell);
        }

        public Vector2 CellCenter(int col, int row) =>
            new Vector2(OriginX + (col + 0.5f) * Cell, OriginY + (row + 0.5f) * Cell);

        bool IsCellFlagTraversable(int idx) =>
            (flags[idx] & NavWalkable) != 0 && (flags[idx] & NavTree) == 0;

        public bool IsCellTraversable(int col, int row) =>
            IsLoaded && col >= 0 && row >= 0 && col < Width && row < Height && IsCellFlagTraversable(row * Width + col);

        public float CellCenterHeight(int col, int row) =>
            GroundHeight(OriginX + (col + 0.5f) * Cell, OriginY + (row + 0.5f) * Cell);

        // Created by ChatGPT/Codex: O(1) lookup against precomputed neighbor step bitmasks.
        public bool CanStepCells(int fromCol, int fromRow, int toCol, int toRow)
        {
            if (!IsLoaded) return true;
            if (fromCol < 0 || fromRow < 0 || fromCol >= Width || fromRow >= Height) return false;
            int dc = toCol - fromCol;
            int dr = toRow - fromRow;
            if (Math.Abs(dc) > 1 || Math.Abs(dr) > 1) return false;
            int idx = fromRow * Width + fromCol;
            if (dc == 0 && dr == 0) return IsCellFlagTraversable(idx) && zones[idx] != ZoneOutside;
            byte bit = DirBitByOffset[(dc + 1) * 3 + (dr + 1)];
            return (stepMask[idx] & bit) != 0;
        }

        bool ComputeCanStepCells(int fromCol, int fromRow, int toCol, int toRow)
        {
            if (!IsCellTraversable(fromCol, fromRow) || !IsCellTraversable(toCol, toRow)) return false;
            int dc = toCol - fromCol;
            int dr = toRow - fromRow;
            if (Math.Abs(dc) > 1 || Math.Abs(dr) > 1) return false;

            byte fromZone = zones[fromRow * Width + fromCol];
            byte toZone = zones[toRow * Width + toCol];
            if (fromZone == ZoneOutside || fromZone != toZone) return false;
            if (dc == 0 && dr == 0) return true;

            float hFrom = CellCenterHeight(fromCol, fromRow);
            if (dc == 0 || dr == 0)
                return MathF.Abs(CellCenterHeight(toCol, toRow) - hFrom) <= MaxStepHeight;

            if (!IsCellTraversable(fromCol + dc, fromRow) || !IsCellTraversable(fromCol, fromRow + dr)) return false;
            if (zones[fromRow * Width + (fromCol + dc)] != fromZone || zones[(fromRow + dr) * Width + fromCol] != fromZone) return false;

            float hSideX = CellCenterHeight(fromCol + dc, fromRow);
            float hSideY = CellCenterHeight(fromCol, fromRow + dr);
            float hTo = CellCenterHeight(toCol, toRow);
            return MathF.Abs(hSideX - hFrom) <= MaxStepHeight
                && MathF.Abs(hSideY - hFrom) <= MaxStepHeight
                && MathF.Abs(hTo - hSideX) <= MaxStepHeight
                && MathF.Abs(hTo - hSideY) <= MaxStepHeight;
        }

        public bool IsTraversable(float x, float y)
        {
            if (!IsLoaded) return true;
            int idx = CellIndex(x, y);
            return idx >= 0 && IsCellFlagTraversable(idx);
        }

        public bool IsWalkablePoint(float x, float y) => IsTraversableInZone(x, y, ZoneOutside);

        public bool IsTraversableInZone(float x, float y, byte requiredZone)
        {
            if (!IsLoaded) return true;
            CellOf(x, y, out int col, out int row);
            if (!IsCellTraversable(col, row)) return false;
            int idx = row * Width + col;
            byte zone = zones[idx];
            if (zone == ZoneOutside) return false;
            if (requiredZone != ZoneOutside && zone != requiredZone) return false;

            float cx0 = OriginX + col * Cell;
            float cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell;
            float cy1 = cy0 + Cell;
            float margin = WallMargin - 1e-3f;
            byte mask = stepMask[idx];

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

        public Vector2 ClampPointInCell(int col, int row, Vector2 pos)
        {
            if (!IsLoaded) return pos;
            float cx0 = OriginX + col * Cell;
            float cy0 = OriginY + row * Cell;
            float cx1 = cx0 + Cell;
            float cy1 = cy0 + Cell;
            float m = WallMargin;
            byte mask = stepMask[row * Width + col];

            float xMin = (mask & (1 << 1)) != 0 ? cx0 : cx0 + m;
            float xMax = (mask & (1 << 0)) != 0 ? cx1 : cx1 - m;
            float yMin = (mask & (1 << 3)) != 0 ? cy0 : cy0 + m;
            float yMax = (mask & (1 << 2)) != 0 ? cy1 : cy1 - m;

            float x = Math.Clamp(pos.X, xMin, xMax);
            float y = Math.Clamp(pos.Y, yMin, yMax);
            float pushRadius = m + 0.01f;
            float pushRadiusSq = pushRadius * pushRadius;
            var center = CellCenter(col, row);

            if ((mask & (1 << 7)) == 0) PushCorner(ref x, ref y, cx0, cy0, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 5)) == 0) PushCorner(ref x, ref y, cx1, cy0, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 6)) == 0) PushCorner(ref x, ref y, cx0, cy1, center, pushRadius, pushRadiusSq);
            if ((mask & (1 << 4)) == 0) PushCorner(ref x, ref y, cx1, cy1, center, pushRadius, pushRadiusSq);

            return new Vector2(Math.Clamp(x, xMin, xMax), Math.Clamp(y, yMin, yMax));
        }

        static void PushCorner(ref float x, ref float y, float vx, float vy, Vector2 center, float pushRadius, float pushRadiusSq)
        {
            float dx = x - vx, dy = y - vy;
            float d2 = dx * dx + dy * dy;
            if (d2 >= pushRadiusSq) return;
            if (d2 < 1e-6f) { dx = center.X - vx; dy = center.Y - vy; d2 = dx * dx + dy * dy; }
            float inv = pushRadius / MathF.Sqrt(d2);
            x = vx + dx * inv;
            y = vy + dy * inv;
        }

        public Vector2 NearestFree(Vector2 pos, byte requiredZone = ZoneOutside) =>
            FindNearestCell(pos, requiredComponent: 0, requiredZone: requiredZone);

        public Vector2 NearestFreeInComponent(Vector2 pos, ushort requiredComponent, byte fallbackZone = ZoneOutside)
        {
            if (!IsLoaded) return pos;
            if (requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid)
                return FindNearestCell(pos, requiredComponent: requiredComponent, requiredZone: fallbackZone);
            return NearestFree(pos, fallbackZone);
        }

        public bool IsExterior(float x, float y, byte zone)
        {
            if (!IsLoaded || zone == ZoneOutside || zone >= zoneBounds.Length || !zoneBounds[zone].Valid)
                return false;
            int idx = CellIndex(x, y);
            if (idx < 0) return true;
            return (exteriorMask[idx] & (1 << zone)) != 0;
        }

        public Vector2 ResolveMoveGoal(Vector2 start, Vector2 desired, ushort requiredComponent, byte zone, out bool isExterior)
        {
            isExterior = false;
            if (!IsLoaded) return desired;
            if (IsTraversableInZone(desired.X, desired.Y, zone)
                && (requiredComponent == 0 || ComponentId(desired.X, desired.Y) == requiredComponent))
                return desired;
            if (zone != ZoneOutside && IsExterior(desired.X, desired.Y, zone))
            {
                isExterior = true;
                return RayToBoundary(start, desired, requiredComponent, zone);
            }
            return requiredComponent != 0
                ? NearestFreeInComponent(desired, requiredComponent, zone)
                : NearestFree(desired, zone);
        }

        Vector2 RayToBoundary(Vector2 start, Vector2 goal, ushort requiredComponent, byte zone)
        {
            double ddx = (double)goal.X - start.X;
            double ddy = (double)goal.Y - start.Y;
            double totalDistD = Math.Sqrt(ddx * ddx + ddy * ddy);
            if (!double.IsFinite(totalDistD) || totalDistD <= 1e-4) return start;

            float dirX = (float)(ddx / totalDistD);
            float dirY = (float)(ddy / totalDistD);

            CellBounds bounds = requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid
                ? compBounds[requiredComponent]
                : zoneBounds[zone];
            if (!bounds.Valid) return start;

            float tx = dirX > 1e-6f ? (bounds.WorldMax.X + Cell - start.X) / dirX
                : (dirX < -1e-6f ? (bounds.WorldMin.X - Cell - start.X) / dirX : float.PositiveInfinity);
            float ty = dirY > 1e-6f ? (bounds.WorldMax.Y + Cell - start.Y) / dirY
                : (dirY < -1e-6f ? (bounds.WorldMin.Y - Cell - start.Y) / dirY : float.PositiveInfinity);
            float maxDist = MathF.Min((float)Math.Min(totalDistD, (double)float.MaxValue), MathF.Max(0f, MathF.Min(tx, ty)));

            CellOf(start.X, start.Y, out int col, out int row);
            if (col < 0 || row < 0 || col >= Width || row >= Height) return start;

            int stepX = dirX > 1e-6f ? 1 : (dirX < -1e-6f ? -1 : 0);
            int stepY = dirY > 1e-6f ? 1 : (dirY < -1e-6f ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - start.X) / dirX)
                : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - start.X) / dirX) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(Cell / dirX) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - start.Y) / dirY)
                : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - start.Y) / dirY) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(Cell / dirY) : float.PositiveInfinity;

            byte extBit = (byte)(1 << zone);
            int lastCol = col, lastRow = row;
            float lastTExit = 0f;

            for (int iter = 0; iter < Width + Height + 4; iter++)
            {
                float tNext = MathF.Min(tMaxX, tMaxY);
                float tCellExit = MathF.Min(tNext, maxDist);
                int idx = row * Width + col;
                if (requiredComponent != 0 ? componentIds[idx] == requiredComponent : (IsCellFlagTraversable(idx) && zones[idx] == zone))
                {
                    lastCol = col;
                    lastRow = row;
                    lastTExit = tCellExit;
                }
                if (tNext >= maxDist) break;

                if (tMaxX <= tMaxY)
                {
                    tMaxX += tDeltaX;
                    col += stepX;
                }
                else
                {
                    tMaxY += tDeltaY;
                    row += stepY;
                }

                if (col < 0 || row < 0 || col >= Width || row >= Height) break;
                if ((exteriorMask[row * Width + col] & extBit) != 0) break;
            }

            return ClampPointInCell(lastCol, lastRow, new Vector2(start.X + dirX * lastTExit, start.Y + dirY * lastTExit));
        }

        // Created by ChatGPT/Codex: AABB-projected O(R) perimeter search so far/unreachable clicks never scan O(R^3) grids.
        Vector2 FindNearestCell(Vector2 pos, ushort requiredComponent, byte requiredZone)
        {
            if (!IsLoaded) return pos;
            if (IsTraversableInZone(pos.X, pos.Y, requiredZone))
            {
                if (requiredComponent == 0 || ComponentId(pos.X, pos.Y) == requiredComponent)
                    return pos;
            }

            CellOf(pos.X, pos.Y, out int rawCol, out int rawRow);
            if (rawCol >= 0 && rawRow >= 0 && rawCol < Width && rawRow < Height && CellMatches(rawCol, rawRow))
                return ClampPointInCell(rawCol, rawRow, pos);

            CellBounds bounds;
            if (requiredComponent > 0 && requiredComponent < compBounds.Length && compBounds[requiredComponent].Valid)
                bounds = compBounds[requiredComponent];
            else if (requiredZone != ZoneOutside && requiredZone < zoneBounds.Length && zoneBounds[requiredZone].Valid)
                bounds = zoneBounds[requiredZone];
            else
                bounds = allWalkBounds;

            if (!bounds.Valid)
            {
                if (requiredComponent != 0) return FindNearestCell(pos, 0, requiredZone);
                return requiredZone != ZoneOutside ? FindNearestCell(pos, 0, ZoneOutside) : pos;
            }

            Vector2 q = Vector2.Clamp(pos, bounds.WorldMin, bounds.WorldMax);
            float baseDistSq = Vector2.DistanceSquared(pos, q);
            CellOf(q.X, q.Y, out int qCol, out int qRow);
            int centerCol = Math.Clamp(qCol, bounds.MinCol, bounds.MaxCol);
            int centerRow = Math.Clamp(qRow, bounds.MinRow, bounds.MaxRow);

            int maxRing = Math.Max(
                Math.Max(centerCol - bounds.MinCol, bounds.MaxCol - centerCol),
                Math.Max(centerRow - bounds.MinRow, bounds.MaxRow - centerRow));

            bool found = false;
            float bestDistSq = float.MaxValue;
            Vector2 best = pos;

            for (int ring = 0; ring <= maxRing; ring++)
            {
                if (found && ring >= 2)
                {
                    float minOffset = (ring - 1) * Cell;
                    if (baseDistSq + minOffset * minOffset >= bestDistSq) break;
                }

                if (ring == 0)
                {
                    ConsiderCell(centerCol, centerRow);
                    continue;
                }

                int cMin = Math.Max(bounds.MinCol, centerCol - ring);
                int cMax = Math.Min(bounds.MaxCol, centerCol + ring);
                int rowTop = centerRow - ring;
                int rowBot = centerRow + ring;
                if (rowTop >= bounds.MinRow && rowTop <= bounds.MaxRow)
                    for (int c = cMin; c <= cMax; c++) ConsiderCell(c, rowTop);
                if (rowBot >= bounds.MinRow && rowBot <= bounds.MaxRow)
                    for (int c = cMin; c <= cMax; c++) ConsiderCell(c, rowBot);

                int rMidMin = Math.Max(bounds.MinRow, centerRow - ring + 1);
                int rMidMax = Math.Min(bounds.MaxRow, centerRow + ring - 1);
                int colLeft = centerCol - ring;
                int colRight = centerCol + ring;
                if (colLeft >= bounds.MinCol && colLeft <= bounds.MaxCol)
                    for (int r = rMidMin; r <= rMidMax; r++) ConsiderCell(colLeft, r);
                if (colRight >= bounds.MinCol && colRight <= bounds.MaxCol)
                    for (int r = rMidMin; r <= rMidMax; r++) ConsiderCell(colRight, r);
            }

            if (found) return best;
            if (requiredComponent != 0) return FindNearestCell(pos, 0, requiredZone);
            return requiredZone != ZoneOutside ? FindNearestCell(pos, 0, ZoneOutside) : pos;

            bool CellMatches(int c, int r)
            {
                int idx = r * Width + c;
                if (!IsCellFlagTraversable(idx)) return false;
                byte z = zones[idx];
                if (z == ZoneOutside) return false;
                if (requiredComponent != 0) return componentIds[idx] == requiredComponent;
                return requiredZone == ZoneOutside || z == requiredZone;
            }

            void ConsiderCell(int c, int r)
            {
                if (!CellMatches(c, r)) return;
                float cx0 = OriginX + c * Cell, cy0 = OriginY + r * Cell;
                float dx = pos.X < cx0 ? cx0 - pos.X : (pos.X > cx0 + Cell ? pos.X - (cx0 + Cell) : 0f);
                float dy = pos.Y < cy0 ? cy0 - pos.Y : (pos.Y > cy0 + Cell ? pos.Y - (cy0 + Cell) : 0f);
                if (dx * dx + dy * dy >= bestDistSq) return;
                var cand = ClampPointInCell(c, r, pos);
                float gap = Vector2.DistanceSquared(cand, pos);
                if (gap < bestDistSq)
                {
                    found = true;
                    bestDistSq = gap;
                    best = cand;
                }
            }
        }

        public bool TraceSegment(Vector2 from, Vector2 to, out Vector2 lastFree)
        {
            if (!IsLoaded)
            {
                lastFree = to;
                return true;
            }
            if (!IsWalkablePoint(from.X, from.Y))
            {
                CellOf(from.X, from.Y, out int fc, out int fr);
                if (IsCellTraversable(fc, fr) && zones[fr * Width + fc] != ZoneOutside)
                    from = ClampPointInCell(fc, fr, from);
                else
                {
                    lastFree = from;
                    return false;
                }
            }
            if (!IsWalkablePoint(from.X, from.Y))
            {
                lastFree = from;
                return false;
            }

            CellOf(from.X, from.Y, out int prevCol, out int prevRow);
            Vector2 delta = to - from;
            float dist = delta.Length();
            if (dist <= 1e-4f)
            {
                if (IsValidStep(prevCol, prevRow, to, out _, out _))
                {
                    lastFree = to;
                    return true;
                }
                lastFree = from;
                return false;
            }

            float stepSize = Cell * 0.25f;
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / stepSize));
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector2 cur = from + delta * t;
                if (!IsValidStep(prevCol, prevRow, cur, out int curCol, out int curRow))
                {
                    float loT = (float)(i - 1) / steps;
                    float hiT = t;
                    for (int b = 0; b < 6; b++)
                    {
                        float midT = (loT + hiT) * 0.5f;
                        if (IsValidStep(prevCol, prevRow, from + delta * midT, out _, out _))
                            loT = midT;
                        else
                            hiT = midT;
                    }
                    lastFree = from + delta * loT;
                    return false;
                }
                prevCol = curCol;
                prevRow = curRow;
            }

            lastFree = to;
            return true;
        }

        bool IsValidStep(int prevCol, int prevRow, Vector2 p, out int curCol, out int curRow)
        {
            CellOf(p.X, p.Y, out curCol, out curRow);
            if (Math.Abs(curCol - prevCol) > 1 || Math.Abs(curRow - prevRow) > 1) return false;
            if ((curCol != prevCol || curRow != prevRow) && !CanStepCells(prevCol, prevRow, curCol, curRow)) return false;
            // Interior cell with all 8 neighbors open has zero wall or corner margins anywhere inside it.
            if ((uint)curCol < (uint)Width && (uint)curRow < (uint)Height && stepMask[curRow * Width + curCol] == 0xFF)
                return true;
            return IsWalkablePoint(p.X, p.Y);
        }

        public bool LineFree(Vector2 from, Vector2 to) => TraceSegment(from, to, out _);

        public Vector2 ClampBlink(Vector2 from, Vector2 desired)
        {
            if (!IsLoaded) return desired;
            byte zone = ZoneId(from.X, from.Y);
            if (zone == ZoneOutside)
            {
                var startFree = NearestFree(from, ZoneOutside);
                zone = ZoneId(startFree.X, startFree.Y);
            }
            if (IsTraversableInZone(desired.X, desired.Y, zone)) return desired;

            Vector2 delta = from - desired;
            float dist = delta.Length();
            if (dist > 1e-4f)
            {
                float stepSize = Cell * 0.125f;
                int steps = Math.Max(1, (int)MathF.Ceiling(dist / stepSize));
                Vector2 dir = delta / dist;
                for (int i = 1; i <= steps; i++)
                {
                    Vector2 pt = desired + dir * Math.Min(dist, i * stepSize);
                    if (IsTraversableInZone(pt.X, pt.Y, zone)) return pt;
                }
            }
            return NearestFree(from, zone);
        }

        public bool IsBlocked(float x, float y) => !IsTraversable(x, y);

        public bool HasTree(float x, float y)
        {
            if (!IsLoaded) return false;
            int idx = CellIndex(x, y);
            return idx >= 0 && (flags[idx] & NavTree) != 0;
        }

        public bool HasSightBlocker(float x, float y) =>
            IsLoaded && CellIndex(x, y) is int idx && idx >= 0 && (flags[idx] & (NavTree | NavSightBlocked)) != 0;

        public bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            if (!IsLoaded) return true;
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to)) return false;

            CellOf(from.X, from.Y, out int col, out int row);
            CellOf(to.X, to.Y, out int endCol, out int endRow);
            if (col < 0 || row < 0 || col >= Width || row >= Height
                || endCol < 0 || endRow < 0 || endCol >= Width || endRow >= Height)
                return false;

            float viewerH = GroundHeight(from.X, from.Y);
            float targetH = GroundHeight(to.X, to.Y);
            int targetIdx = endRow * Width + endCol;
            if ((flags[targetIdx] & NavSightBlocked) != 0) return false;

            bool closeMelee = Vector2.DistanceSquared(from, to) <= 150f * 150f
                && MathF.Abs(targetH - viewerH) <= MaxStepHeight;
            if (!closeMelee && targetH > viewerH + MaxStepHeight) return false;
            if (col == endCol && row == endRow) return true;

            float dx = to.X - from.X;
            float dy = to.Y - from.Y;
            int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
            int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - from.X) / dx)
                : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - from.X) / dx) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(Cell / dx) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - from.Y) / dy)
                : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - from.Y) / dy) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(Cell / dy) : float.PositiveInfinity;

            while (col != endCol || row != endRow)
            {
                if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                {
                    if (BlocksRayCell(col + stepX, row) && BlocksRayCell(col, row + stepY))
                        return false;
                    col += stepX;
                    row += stepY;
                    tMaxX += tDeltaX;
                    tMaxY += tDeltaY;
                }
                else if (col != endCol && (row == endRow || tMaxX <= tMaxY))
                {
                    col += stepX;
                    tMaxX += tDeltaX;
                }
                else
                {
                    row += stepY;
                    tMaxY += tDeltaY;
                }

                if (BlocksRayCell(col, row)) return false;
            }
            return true;

            bool BlocksRayCell(int c, int r)
            {
                if (c < 0 || r < 0 || c >= Width || r >= Height) return true;
                int idx = r * Width + c;
                if ((flags[idx] & NavSightBlocked) != 0) return true;
                if (closeMelee) return false;
                if ((flags[idx] & NavTree) != 0) return true;
                return CellCenterHeight(c, r) > viewerH + MaxStepHeight;
            }
        }

        public byte ZoneId(float x, float y)
        {
            if (!IsLoaded) return ZoneArena;
            int idx = CellIndex(x, y);
            return idx >= 0 ? zones[idx] : ZoneOutside;
        }

        public float GroundHeight(float x, float y)
        {
            if (!IsLoaded || HeightWidth < 1 || HeightHeight < 1 || heights.Length != HeightWidth * HeightHeight)
                return 0f;

            float fx = (x - OriginX) / HeightCell - 0.5f;
            float fy = (y - OriginY) / HeightCell - 0.5f;
            int col = Math.Clamp((int)MathF.Floor(fx), 0, Math.Max(0, HeightWidth - 2));
            int row = Math.Clamp((int)MathF.Floor(fy), 0, Math.Max(0, HeightHeight - 2));
            if (HeightWidth == 1 || HeightHeight == 1)
                return heights[row * HeightWidth + col];

            float tx = Math.Clamp(fx - col, 0f, 1f);
            float ty = Math.Clamp(fy - row, 0f, 1f);
            int at = row * HeightWidth + col;
            float low = heights[at] * (1f - tx) + heights[at + 1] * tx;
            float high = heights[at + HeightWidth] * (1f - tx) + heights[at + HeightWidth + 1] * tx;
            return low * (1f - ty) + high * ty;
        }
    }
}
