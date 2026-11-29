using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class MapNavGrid
    {
        // Just below Fuyuki/Dota's 128-unit elevation tier so 128u cliffs block upward sight while ramps/bridges stay clear.
        public const float CliffSightHeight = 118f;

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
            bool closeMelee = Vector2.DistanceSquared(from, to) <= 150f * 150f
                && MathF.Abs(targetH - viewerH) <= CliffSightHeight;

            int targetIdx = endRow * Width + endCol;
            if (!closeMelee && (flags[targetIdx] & NavSightBlocked) != 0) return false;
            if (!closeMelee && targetH > viewerH + CliffSightHeight) return false;
            if (col == endCol && row == endRow) return true;

            int startCol = col, startRow = row;
            bool startInTree = (flags[startRow * Width + startCol] & NavTree) != 0;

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
                if ((flags[idx] & NavSightBlocked) != 0 && !(c == endCol && r == endRow && closeMelee))
                    return true;
                if (closeMelee) return false;
                if ((flags[idx] & NavTree) != 0 && !(startInTree && Math.Abs(c - startCol) <= 1 && Math.Abs(r - startRow) <= 1))
                    return true;
                return CellCenterHeight(c, r) > viewerH + CliffSightHeight;
            }
        }

        public void StampCircleMask(Vector2 center, float radius, byte[] mask, float featherUnits = 96f)
        {
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || mask == null || mask.Length < Width * Height || !Simulation.IsFinite(center))
                return;

            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int c0 = Math.Max(0, (int)MathF.Floor((center.X - radius - OriginX) / Cell));
            int c1 = Math.Min(Width - 1, (int)MathF.Floor((center.X + radius - OriginX) / Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((center.Y - radius - OriginY) / Cell));
            int r1 = Math.Min(Height - 1, (int)MathF.Floor((center.Y + radius - OriginY) / Cell));

            for (int r = r0; r <= r1; r++)
            {
                float cy = OriginY + (r + 0.5f) * Cell;
                float dy = cy - center.Y;
                float dySq = dy * dy;
                int rowOff = r * Width;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = OriginX + (c + 0.5f) * Cell;
                    float dx = cx - center.X;
                    float distSq = dx * dx + dySq;
                    if (distSq > radiusSq) continue;

                    byte val = (feather <= 0f || distSq <= innerRSq)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(distSq)) / feather), 0, 255);

                    int idx = rowOff + c;
                    if (val > mask[idx]) mask[idx] = val;
                }
            }
        }

        public void StampSightMask(Vector2 viewerPos, float radius, byte[] mask, float featherUnits = 96f)
        {
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || mask == null || mask.Length < Width * Height || !Simulation.IsFinite(viewerPos))
                return;

            CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            if (startCol < 0 || startRow < 0 || startCol >= Width || startRow >= Height)
                return;

            float viewerH = GroundHeight(viewerPos.X, viewerPos.Y);
            bool startInTree = (flags[startRow * Width + startCol] & NavTree) != 0;

            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int c0 = Math.Max(0, (int)MathF.Floor((viewerPos.X - radius - OriginX) / Cell));
            int c1 = Math.Min(Width - 1, (int)MathF.Floor((viewerPos.X + radius - OriginX) / Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((viewerPos.Y - radius - OriginY) / Cell));
            int r1 = Math.Min(Height - 1, (int)MathF.Floor((viewerPos.Y + radius - OriginY) / Cell));

            for (int endRow = r0; endRow <= r1; endRow++)
            {
                float cy = OriginY + (endRow + 0.5f) * Cell;
                float dy = cy - viewerPos.Y;
                float dySq = dy * dy;
                int rowOff = endRow * Width;
                for (int endCol = c0; endCol <= c1; endCol++)
                {
                    float cx = OriginX + (endCol + 0.5f) * Cell;
                    float dx = cx - viewerPos.X;
                    float distSq = dx * dx + dySq;
                    if (distSq > radiusSq) continue;

                    byte peakVal = (feather <= 0f || distSq <= innerRSq)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(distSq)) / feather), 0, 255);

                    int endIdx = rowOff + endCol;
                    if (peakVal <= mask[endIdx]) continue;

                    float targetCellH = CellCenterHeight(endCol, endRow);
                    bool closeMelee = distSq <= 150f * 150f && MathF.Abs(targetCellH - viewerH) <= CliffSightHeight;
                    if (!closeMelee && targetCellH > viewerH + CliffSightHeight) continue;

                    if (startCol == endCol && startRow == endRow)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    int col = startCol, row = startRow;
                    int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
                    int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

                    float tMaxX = stepX > 0 ? MathF.Max(0f, (OriginX + (col + 1) * Cell - viewerPos.X) / dx)
                        : (stepX < 0 ? MathF.Max(0f, (OriginX + col * Cell - viewerPos.X) / dx) : float.PositiveInfinity);
                    float tDeltaX = stepX != 0 ? MathF.Abs(Cell / dx) : float.PositiveInfinity;

                    float tMaxY = stepY > 0 ? MathF.Max(0f, (OriginY + (row + 1) * Cell - viewerPos.Y) / dy)
                        : (stepY < 0 ? MathF.Max(0f, (OriginY + row * Cell - viewerPos.Y) / dy) : float.PositiveInfinity);
                    float tDeltaY = stepY != 0 ? MathF.Abs(Cell / dy) : float.PositiveInfinity;

                    bool blocked = false;
                    while (col != endCol || row != endRow)
                    {
                        if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                        {
                            if (BlocksIntermediate(col + stepX, row, closeMelee) && BlocksIntermediate(col, row + stepY, closeMelee))
                            {
                                blocked = true;
                                break;
                            }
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

                        if ((col != endCol || row != endRow) && BlocksIntermediate(col, row, closeMelee))
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (!blocked)
                        mask[endIdx] = peakVal;
                }
            }

            bool BlocksIntermediate(int c, int r, bool closeMelee)
            {
                if (c < 0 || r < 0 || c >= Width || r >= Height) return true;
                int idx = r * Width + c;
                if ((flags[idx] & NavSightBlocked) != 0) return true;
                if (closeMelee) return false;
                if ((flags[idx] & NavTree) != 0 && !(startInTree && Math.Abs(c - startCol) <= 1 && Math.Abs(r - startRow) <= 1))
                    return true;
                return CellCenterHeight(c, r) > viewerH + CliffSightHeight;
            }
        }
    }
}
