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
            int w = Width, h = Height;
            if (!IsLoaded || cellHeights.Length < w * h) return true;
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to)) return false;

            CellOf(from.X, from.Y, out int col, out int row);
            CellOf(to.X, to.Y, out int endCol, out int endRow);
            if (col < 0 || row < 0 || col >= w || row >= h
                || endCol < 0 || endRow < 0 || endCol >= w || endRow >= h)
                return false;

            byte[] fl = flags;
            float[] ch = cellHeights;
            float ox = OriginX, oy = OriginY, cell = Cell;
            float viewerH = GroundHeight(from.X, from.Y);
            float targetH = GroundHeight(to.X, to.Y);
            float maxVisH = viewerH + CliffSightHeight;
            bool closeMelee = Vector2.DistanceSquared(from, to) <= 150f * 150f
                && MathF.Abs(targetH - viewerH) <= CliffSightHeight;

            int targetIdx = endRow * w + endCol;
            if (!closeMelee && (fl[targetIdx] & NavSightBlocked) != 0) return false;
            if (!closeMelee && targetH > maxVisH) return false;
            if (col == endCol && row == endRow) return true;

            int startCol = col, startRow = row;
            bool startInTree = (fl[startRow * w + startCol] & NavTree) != 0;

            float dx = to.X - from.X;
            float dy = to.Y - from.Y;
            int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
            int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (ox + (col + 1) * cell - from.X) / dx)
                : (stepX < 0 ? MathF.Max(0f, (ox + col * cell - from.X) / dx) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(cell / dx) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (oy + (row + 1) * cell - from.Y) / dy)
                : (stepY < 0 ? MathF.Max(0f, (oy + row * cell - from.Y) / dy) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(cell / dy) : float.PositiveInfinity;

            while (col != endCol || row != endRow)
            {
                if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                {
                    int cX = col + stepX;
                    int idxX = row * w + cX;
                    byte fX = fl[idxX];
                    bool blockX = (fX & NavSightBlocked) != 0
                        || (!closeMelee && (ch[idxX] > maxVisH
                            || ((fX & NavTree) != 0 && !(startInTree && Math.Abs(cX - startCol) <= 1 && Math.Abs(row - startRow) <= 1))));
                    if (blockX)
                    {
                        int rY = row + stepY;
                        int idxY = rY * w + col;
                        byte fY = fl[idxY];
                        bool blockY = (fY & NavSightBlocked) != 0
                            || (!closeMelee && (ch[idxY] > maxVisH
                                || ((fY & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(rY - startRow) <= 1))));
                        if (blockY) return false;
                    }
                    col = cX;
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

                int idx = row * w + col;
                byte f = fl[idx];
                if ((f & NavSightBlocked) != 0 && !(col == endCol && row == endRow && closeMelee))
                    return false;
                if (!closeMelee && (ch[idx] > maxVisH
                    || ((f & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(row - startRow) <= 1))))
                    return false;
            }
            return true;
        }

        public void StampCircleMask(Vector2 center, float radius, byte[] mask, float featherUnits = 96f)
        {
            int w = Width, h = Height;
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || mask == null || mask.Length < w * h || !Simulation.IsFinite(center))
                return;

            float ox = OriginX, oy = OriginY, cell = Cell;
            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int c0 = Math.Max(0, (int)MathF.Floor((center.X - radius - ox) / cell));
            int c1 = Math.Min(w - 1, (int)MathF.Floor((center.X + radius - ox) / cell));
            int r0 = Math.Max(0, (int)MathF.Floor((center.Y - radius - oy) / cell));
            int r1 = Math.Min(h - 1, (int)MathF.Floor((center.Y + radius - oy) / cell));

            for (int r = r0; r <= r1; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                float dy = cy - center.Y;
                float dySq = dy * dy;
                int rowOff = r * w;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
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
            int w = Width, h = Height;
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || mask == null || mask.Length < w * h || cellHeights.Length < w * h || !Simulation.IsFinite(viewerPos))
                return;

            CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            if (startCol < 0 || startRow < 0 || startCol >= w || startRow >= h)
                return;

            byte[] fl = flags;
            float[] ch = cellHeights;
            float ox = OriginX, oy = OriginY, cell = Cell;
            float viewerH = GroundHeight(viewerPos.X, viewerPos.Y);
            float maxVisH = viewerH + CliffSightHeight;
            bool startInTree = (fl[startRow * w + startCol] & NavTree) != 0;

            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int c0 = Math.Max(0, (int)MathF.Floor((viewerPos.X - radius - ox) / cell));
            int c1 = Math.Min(w - 1, (int)MathF.Floor((viewerPos.X + radius - ox) / cell));
            int r0 = Math.Max(0, (int)MathF.Floor((viewerPos.Y - radius - oy) / cell));
            int r1 = Math.Min(h - 1, (int)MathF.Floor((viewerPos.Y + radius - oy) / cell));

            int q0MinC = int.MaxValue, q0MaxC = int.MinValue, q0MinR = int.MaxValue, q0MaxR = int.MinValue;
            int q1MinC = int.MaxValue, q1MaxC = int.MinValue, q1MinR = int.MaxValue, q1MaxR = int.MinValue;
            int q2MinC = int.MaxValue, q2MaxC = int.MinValue, q2MinR = int.MaxValue, q2MaxR = int.MinValue;
            int q3MinC = int.MaxValue, q3MaxC = int.MinValue, q3MinR = int.MaxValue, q3MaxR = int.MinValue;

            for (int r = r0; r <= r1; r++)
            {
                int rowOff = r * w;
                bool nearRow = startInTree && Math.Abs(r - startRow) <= 1;
                for (int c = c0; c <= c1; c++)
                {
                    if (c == startCol && r == startRow) continue;
                    int idx = rowOff + c;
                    byte f = fl[idx];
                    bool blocks = (f & NavSightBlocked) != 0
                        || ch[idx] > maxVisH
                        || ((f & NavTree) != 0 && !(nearRow && Math.Abs(c - startCol) <= 1));
                    if (!blocks) continue;

                    if (r >= startRow)
                    {
                        if (c >= startCol)
                        {
                            if (c < q0MinC) q0MinC = c;
                            if (c > q0MaxC) q0MaxC = c;
                            if (r < q0MinR) q0MinR = r;
                            if (r > q0MaxR) q0MaxR = r;
                        }
                        if (c <= startCol)
                        {
                            if (c < q1MinC) q1MinC = c;
                            if (c > q1MaxC) q1MaxC = c;
                            if (r < q1MinR) q1MinR = r;
                            if (r > q1MaxR) q1MaxR = r;
                        }
                    }
                    if (r <= startRow)
                    {
                        if (c >= startCol)
                        {
                            if (c < q2MinC) q2MinC = c;
                            if (c > q2MaxC) q2MaxC = c;
                            if (r < q2MinR) q2MinR = r;
                            if (r > q2MaxR) q2MaxR = r;
                        }
                        if (c <= startCol)
                        {
                            if (c < q3MinC) q3MinC = c;
                            if (c > q3MaxC) q3MaxC = c;
                            if (r < q3MinR) q3MinR = r;
                            if (r > q3MaxR) q3MaxR = r;
                        }
                    }
                }
            }

            for (int endRow = r0; endRow <= r1; endRow++)
            {
                float cy = oy + (endRow + 0.5f) * cell;
                float dy = cy - viewerPos.Y;
                float dySq = dy * dy;
                int rowOff = endRow * w;
                for (int endCol = c0; endCol <= c1; endCol++)
                {
                    float cx = ox + (endCol + 0.5f) * cell;
                    float dx = cx - viewerPos.X;
                    float distSq = dx * dx + dySq;
                    if (distSq > radiusSq) continue;

                    byte peakVal = (feather <= 0f || distSq <= innerRSq)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(distSq)) / feather), 0, 255);

                    int endIdx = rowOff + endCol;
                    if (peakVal <= mask[endIdx]) continue;

                    float targetCellH = ch[endIdx];
                    bool closeMelee = distSq <= 150f * 150f && MathF.Abs(targetCellH - viewerH) <= CliffSightHeight;
                    if (!closeMelee && targetCellH > maxVisH) continue;

                    if (startCol == endCol && startRow == endRow)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    int rayMinC, rayMaxC, rayMinR, rayMaxR;
                    int bMinC, bMaxC, bMinR, bMaxR;
                    if (endRow >= startRow)
                    {
                        rayMinR = startRow;
                        rayMaxR = endRow;
                        if (endCol >= startCol)
                        {
                            rayMinC = startCol; rayMaxC = endCol;
                            bMinC = q0MinC; bMaxC = q0MaxC; bMinR = q0MinR; bMaxR = q0MaxR;
                        }
                        else
                        {
                            rayMinC = endCol; rayMaxC = startCol;
                            bMinC = q1MinC; bMaxC = q1MaxC; bMinR = q1MinR; bMaxR = q1MaxR;
                        }
                    }
                    else
                    {
                        rayMinR = endRow;
                        rayMaxR = startRow;
                        if (endCol >= startCol)
                        {
                            rayMinC = startCol; rayMaxC = endCol;
                            bMinC = q2MinC; bMaxC = q2MaxC; bMinR = q2MinR; bMaxR = q2MaxR;
                        }
                        else
                        {
                            rayMinC = endCol; rayMaxC = startCol;
                            bMinC = q3MinC; bMaxC = q3MaxC; bMinR = q3MinR; bMaxR = q3MaxR;
                        }
                    }

                    if (bMinC > bMaxC || rayMaxC < bMinC || rayMinC > bMaxC || rayMaxR < bMinR || rayMinR > bMaxR)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    int col = startCol, row = startRow;
                    int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
                    int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

                    float tMaxX = stepX > 0 ? MathF.Max(0f, (ox + (col + 1) * cell - viewerPos.X) / dx)
                        : (stepX < 0 ? MathF.Max(0f, (ox + col * cell - viewerPos.X) / dx) : float.PositiveInfinity);
                    float tDeltaX = stepX != 0 ? MathF.Abs(cell / dx) : float.PositiveInfinity;

                    float tMaxY = stepY > 0 ? MathF.Max(0f, (oy + (row + 1) * cell - viewerPos.Y) / dy)
                        : (stepY < 0 ? MathF.Max(0f, (oy + row * cell - viewerPos.Y) / dy) : float.PositiveInfinity);
                    float tDeltaY = stepY != 0 ? MathF.Abs(cell / dy) : float.PositiveInfinity;

                    bool blocked = false;
                    while (col != endCol || row != endRow)
                    {
                        if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                        {
                            int cX = col + stepX;
                            int idxX = row * w + cX;
                            byte fX = fl[idxX];
                            bool blockX = (fX & NavSightBlocked) != 0
                                || (!closeMelee && (ch[idxX] > maxVisH
                                    || ((fX & NavTree) != 0 && !(startInTree && Math.Abs(cX - startCol) <= 1 && Math.Abs(row - startRow) <= 1))));
                            if (blockX)
                            {
                                int rY = row + stepY;
                                int idxY = rY * w + col;
                                byte fY = fl[idxY];
                                bool blockY = (fY & NavSightBlocked) != 0
                                    || (!closeMelee && (ch[idxY] > maxVisH
                                        || ((fY & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(rY - startRow) <= 1))));
                                if (blockY)
                                {
                                    blocked = true;
                                    break;
                                }
                            }
                            col = cX;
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

                        if (col != endCol || row != endRow)
                        {
                            int idx = row * w + col;
                            byte f = fl[idx];
                            if ((f & NavSightBlocked) != 0
                                || (!closeMelee && (ch[idx] > maxVisH
                                    || ((f & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(row - startRow) <= 1)))))
                            {
                                blocked = true;
                                break;
                            }
                        }
                    }

                    if (!blocked)
                        mask[endIdx] = peakVal;
                }
            }
        }
    }
}
