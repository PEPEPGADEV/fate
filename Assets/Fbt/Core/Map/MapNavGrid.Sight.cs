using System;
using System.Numerics;

namespace Fbt.Core
{
    public readonly struct VisionProfile
    {
        public readonly float Radius;
        public readonly float ForwardRadius;
        public readonly Vector2 ForwardDir;
        public readonly float CosInner;
        public readonly float CosOuter;
        public readonly bool Unobstructed;
        public readonly bool HideEnemyCone;

        public VisionProfile(float radius, float forwardRadius = 0f, Vector2 forwardDir = default, float cosInner = 1f, float cosOuter = 1f, bool unobstructed = false, bool hideEnemyCone = false)
        {
            Radius = radius;
            ForwardRadius = forwardRadius;
            ForwardDir = forwardDir;
            CosInner = cosInner;
            CosOuter = cosOuter;
            Unobstructed = unobstructed;
            HideEnemyCone = hideEnemyCone;
        }

        public static VisionProfile Circle(float radius, bool unobstructed = false) =>
            new VisionProfile(MathF.Max(0f, radius), unobstructed: unobstructed);

        public static VisionProfile Directional(float aroundRadius, float forwardRadius, Vector2 forwardDir, float cosInner, float cosOuter, bool unobstructed = false, bool hideEnemyCone = false)
        {
            float around = MathF.Max(0f, aroundRadius);
            float lenSq = forwardDir.LengthSquared();
            if (forwardRadius <= around + 1e-3f || lenSq <= 1e-6f)
                return Circle(around, unobstructed);
            var dir = MathF.Abs(lenSq - 1f) <= 1e-5f ? forwardDir : forwardDir / MathF.Sqrt(lenSq);
            float inner = Math.Clamp(cosInner, -1f, 1f);
            float outer = Math.Clamp(cosOuter, -1f, inner);
            return new VisionProfile(around, forwardRadius, dir, inner, outer, unobstructed, hideEnemyCone);
        }

        public bool IsDirectional => ForwardRadius > Radius + 1e-3f && ForwardDir.LengthSquared() > 1e-6f;
        public float MaxRadius => MathF.Max(Radius, ForwardRadius);

        public float RadiusForDelta(float dx, float dy, float dist)
        {
            if (!IsDirectional || dist <= 1e-5f) return Radius;
            float cosA = (dx * ForwardDir.X + dy * ForwardDir.Y) / dist;
            if (cosA <= CosOuter) return Radius;
            if (cosA >= CosInner || CosInner - CosOuter <= 1e-5f) return ForwardRadius;
            float t = (cosA - CosOuter) / (CosInner - CosOuter);
            float smooth = t * t * (3f - 2f * t);
            return Radius + (ForwardRadius - Radius) * smooth;
        }

        public bool Contains(Vector2 origin, Vector2 point)
        {
            float dx = point.X - origin.X;
            float dy = point.Y - origin.Y;
            float distSq = dx * dx + dy * dy;
            if (!IsDirectional) return Radius > 0f && distSq <= Radius * Radius;
            if (distSq <= Radius * Radius) return true;
            if (distSq > ForwardRadius * ForwardRadius) return false;
            float dist = MathF.Sqrt(distSq);
            float r = RadiusForDelta(dx, dy, dist);
            return dist <= r;
        }

        public void GetWorldBounds(Vector2 origin, out float minX, out float minY, out float maxX, out float maxY)
        {
            float around = MathF.Max(0f, Radius);
            minX = origin.X - around;
            maxX = origin.X + around;
            minY = origin.Y - around;
            maxY = origin.Y + around;
            if (!IsDirectional) return;

            float fwdR = ForwardRadius;
            float fx = ForwardDir.X, fy = ForwardDir.Y;
            float sinOuter = MathF.Sqrt(MathF.Max(0f, 1f - CosOuter * CosOuter));

            float lx = origin.X + (fx * CosOuter - fy * sinOuter) * fwdR;
            float ly = origin.Y + (fx * sinOuter + fy * CosOuter) * fwdR;
            float rx = origin.X + (fx * CosOuter + fy * sinOuter) * fwdR;
            float ry = origin.Y + (-fx * sinOuter + fy * CosOuter) * fwdR;

            if (lx < minX) minX = lx;
            if (lx > maxX) maxX = lx;
            if (ly < minY) minY = ly;
            if (ly > maxY) maxY = ly;
            if (rx < minX) minX = rx;
            if (rx > maxX) maxX = rx;
            if (ry < minY) minY = ry;
            if (ry > maxY) maxY = ry;

            if (fx >= CosOuter) maxX = MathF.Max(maxX, origin.X + fwdR);
            if (-fx >= CosOuter) minX = MathF.Min(minX, origin.X - fwdR);
            if (fy >= CosOuter) maxY = MathF.Max(maxY, origin.Y + fwdR);
            if (-fy >= CosOuter) minY = MathF.Min(minY, origin.Y - fwdR);
        }
    }

    public sealed partial class MapNavGrid
    {
        // Just below Fuyuki/Dota's 128-unit elevation tier so 128u cliffs block upward sight while ramps/bridges stay clear.
        public const float CliffSightHeight = 118f;

        [ThreadStatic] static byte[] sightBlockedScratch;
        [ThreadStatic] static int[] sightPrefixScratch;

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
            return TraceSightCells(from, startCol, startRow, endCol, endRow, to.X - from.X, to.Y - from.Y, maxVisH, closeMelee, startInTree, checkTargetCell: true);
        }

        bool TraceSightCells(Vector2 origin, int startCol, int startRow, int endCol, int endRow,
            float dx, float dy, float maxVisH, bool closeMelee, bool startInTree, bool checkTargetCell)
        {
            int w = Width;
            byte[] fl = flags;
            float[] ch = cellHeights;
            float ox = OriginX, oy = OriginY, cell = Cell;
            int col = startCol, row = startRow;
            int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
            int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (ox + (col + 1) * cell - origin.X) / dx)
                : (stepX < 0 ? MathF.Max(0f, (ox + col * cell - origin.X) / dx) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(cell / dx) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (oy + (row + 1) * cell - origin.Y) / dy)
                : (stepY < 0 ? MathF.Max(0f, (oy + row * cell - origin.Y) / dy) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(cell / dy) : float.PositiveInfinity;

            while (col != endCol || row != endRow)
            {
                if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                {
                    int cX = col + stepX;
                    int idxX = row * w + cX;
                    byte fX = fl[idxX];
                    bool blockX = (fX & NavSightBlocked) != 0
                        || ch[idxX] > maxVisH
                        || ((fX & NavTree) != 0 && !(startInTree && Math.Abs(cX - startCol) <= 1 && Math.Abs(row - startRow) <= 1));
                    if (blockX)
                    {
                        int rY = row + stepY;
                        int idxY = rY * w + col;
                        byte fY = fl[idxY];
                        bool blockY = (fY & NavSightBlocked) != 0
                            || ch[idxY] > maxVisH
                            || ((fY & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(rY - startRow) <= 1));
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

                bool atEnd = col == endCol && row == endRow;
                if (atEnd && (!checkTargetCell || closeMelee)) break;
                int idx = row * w + col;
                byte f = fl[idx];
                if ((f & NavSightBlocked) != 0 || ch[idx] > maxVisH
                    || ((f & NavTree) != 0 && !(startInTree && Math.Abs(col - startCol) <= 1 && Math.Abs(row - startRow) <= 1)))
                    return false;
            }
            return true;
        }

        void BuildSightPrefixTable(int startCol, int startRow, bool startInTree, float maxVisH,
            int winC0, int winR0, int bw, int bh, out byte[] blocked, out int[] ps, out int totalBlockers)
        {
            int w = Width;
            byte[] fl = flags;
            float[] ch = cellHeights;

            int cellCount = bw * bh;
            blocked = sightBlockedScratch;
            if (blocked == null || blocked.Length < cellCount)
                sightBlockedScratch = blocked = new byte[cellCount];

            int psStride = bw + 1;
            int psCount = (bh + 1) * psStride;
            ps = sightPrefixScratch;
            if (ps == null || ps.Length < psCount)
                sightPrefixScratch = ps = new int[psCount];

            Array.Clear(ps, 0, psStride);
            for (int lr = 0; lr < bh; lr++)
            {
                int r = winR0 + lr;
                int rowOff = r * w;
                int blkRowOff = lr * bw;
                int psRowOff = (lr + 1) * psStride;
                int psPrevOff = lr * psStride;
                ps[psRowOff] = 0;
                bool nearRow = startInTree && Math.Abs(r - startRow) <= 1;
                int rowSum = 0;
                for (int lc = 0; lc < bw; lc++)
                {
                    int c = winC0 + lc;
                    byte b = 0;
                    if (c != startCol || r != startRow)
                    {
                        int idx = rowOff + c;
                        byte f = fl[idx];
                        if ((f & NavSightBlocked) != 0
                            || ch[idx] > maxVisH
                            || ((f & NavTree) != 0 && !(nearRow && Math.Abs(c - startCol) <= 1)))
                        {
                            b = 1;
                        }
                    }
                    blocked[blkRowOff + lc] = b;
                    rowSum += b;
                    ps[psRowOff + lc + 1] = ps[psPrevOff + lc + 1] + rowSum;
                }
            }
            totalBlockers = ps[bh * psStride + bw];
        }

        bool TraceSightCellsCached(Vector2 origin, int startCol, int startRow, int endCol, int endRow,
            float dx, float dy, byte[] blocked, int winC0, int winR0, int bw)
        {
            float ox = OriginX, oy = OriginY, cell = Cell;
            int col = startCol, row = startRow;
            int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
            int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);

            float tMaxX = stepX > 0 ? MathF.Max(0f, (ox + (col + 1) * cell - origin.X) / dx)
                : (stepX < 0 ? MathF.Max(0f, (ox + col * cell - origin.X) / dx) : float.PositiveInfinity);
            float tDeltaX = stepX != 0 ? MathF.Abs(cell / dx) : float.PositiveInfinity;

            float tMaxY = stepY > 0 ? MathF.Max(0f, (oy + (row + 1) * cell - origin.Y) / dy)
                : (stepY < 0 ? MathF.Max(0f, (oy + row * cell - origin.Y) / dy) : float.PositiveInfinity);
            float tDeltaY = stepY != 0 ? MathF.Abs(cell / dy) : float.PositiveInfinity;

            int localIdx = (row - winR0) * bw + (col - winC0);
            int rowStep = stepY * bw;

            while (col != endCol || row != endRow)
            {
                if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                {
                    if (blocked[localIdx + stepX] != 0 && blocked[localIdx + rowStep] != 0)
                        return false;
                    col += stepX;
                    row += stepY;
                    localIdx += stepX + rowStep;
                    tMaxX += tDeltaX;
                    tMaxY += tDeltaY;
                }
                else if (col != endCol && (row == endRow || tMaxX <= tMaxY))
                {
                    col += stepX;
                    localIdx += stepX;
                    tMaxX += tDeltaX;
                }
                else
                {
                    row += stepY;
                    localIdx += rowStep;
                    tMaxY += tDeltaY;
                }

                if (col == endCol && row == endRow) break;
                if (blocked[localIdx] != 0) return false;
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
            if (c0 > c1 || r0 > r1) return;

            int winC0 = Math.Min(c0, startCol);
            int winC1 = Math.Max(c1, startCol);
            int winR0 = Math.Min(r0, startRow);
            int winR1 = Math.Max(r1, startRow);
            int bw = winC1 - winC0 + 1;
            int bh = winR1 - winR0 + 1;
            int psStride = bw + 1;
            int startLC = startCol - winC0;
            int startLR = startRow - winR0;
            BuildSightPrefixTable(startCol, startRow, startInTree, maxVisH, winC0, winR0, bw, bh,
                out byte[] blocked, out int[] ps, out int totalBlockers);

            for (int endRow = r0; endRow <= r1; endRow++)
            {
                float cy = oy + (endRow + 0.5f) * cell;
                float dy = cy - viewerPos.Y;
                float dySq = dy * dy;
                int rowOff = endRow * w;
                int endLR = endRow - winR0;
                int minLR = endLR < startLR ? endLR : startLR;
                int maxLR = endLR > startLR ? endLR : startLR;
                int psMinRowOff = minLR * psStride;
                int psMaxRowOff = (maxLR + 1) * psStride;
                int endBlkRowOff = endLR * bw;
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

                    if (totalBlockers == 0 || (startCol == endCol && startRow == endRow))
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    int endLC = endCol - winC0;
                    int minLC = endLC < startLC ? endLC : startLC;
                    int maxLC = endLC > startLC ? endLC : startLC;
                    int blockersInRect =
                        ps[psMaxRowOff + maxLC + 1]
                      - ps[psMinRowOff + maxLC + 1]
                      - ps[psMaxRowOff + minLC]
                      + ps[psMinRowOff + minLC];
                    if (blockersInRect - blocked[endBlkRowOff + endLC] == 0)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }
                    if (endRow == startRow || endCol == startCol) continue;

                    if (TraceSightCellsCached(viewerPos, startCol, startRow, endCol, endRow, dx, dy, blocked, winC0, winR0, bw))
                        mask[endIdx] = peakVal;
                }
            }
        }

        public void StampSightMask(Vector2 viewerPos, in VisionProfile vision, byte[] mask, float featherUnits = 96f)
        {
            if (!vision.IsDirectional)
            {
                if (vision.Unobstructed) StampCircleMask(viewerPos, vision.Radius, mask, featherUnits);
                else StampSightMask(viewerPos, vision.Radius, mask, featherUnits);
                return;
            }

            int w = Width, h = Height;
            float maxR = vision.MaxRadius;
            if (!IsLoaded || maxR <= 0f || !float.IsFinite(maxR)
                || mask == null || mask.Length < w * h || (!vision.Unobstructed && cellHeights.Length < w * h) || !Simulation.IsFinite(viewerPos))
                return;

            CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            if (!vision.Unobstructed && (startCol < 0 || startRow < 0 || startCol >= w || startRow >= h))
                return;

            byte[] fl = flags;
            float[] ch = cellHeights;
            float ox = OriginX, oy = OriginY, cell = Cell;
            bool unobstructed = vision.Unobstructed;
            float viewerH = unobstructed ? 0f : GroundHeight(viewerPos.X, viewerPos.Y);
            float maxVisH = viewerH + CliffSightHeight;
            bool startInTree = !unobstructed && (fl[startRow * w + startCol] & NavTree) != 0;

            float aroundR = MathF.Max(0f, vision.Radius);
            float aroundRSq = aroundR * aroundR;
            float maxRSq = maxR * maxR;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerFull = feather > 0f ? MathF.Max(0f, aroundR - feather) : aroundR;
            float innerFullSq = (feather <= 0f || innerFull > 0f) ? innerFull * innerFull : -1f;
            var fwd = vision.ForwardDir;
            float cosOuter = vision.CosOuter;

            vision.GetWorldBounds(viewerPos, out float minX, out float minY, out float maxX, out float maxY);
            int c0 = Math.Max(0, (int)MathF.Floor((minX - ox) / cell));
            int c1 = Math.Min(w - 1, (int)MathF.Floor((maxX - ox) / cell));
            int r0 = Math.Max(0, (int)MathF.Floor((minY - oy) / cell));
            int r1 = Math.Min(h - 1, (int)MathF.Floor((maxY - oy) / cell));
            if (c0 > c1 || r0 > r1) return;

            int winC0 = 0, winR0 = 0, bw = 0, psStride = 0, startLC = 0, startLR = 0, totalBlockers = 0;
            byte[] blocked = null;
            int[] ps = null;
            if (!unobstructed)
            {
                winC0 = Math.Min(c0, startCol);
                int winC1 = Math.Max(c1, startCol);
                winR0 = Math.Min(r0, startRow);
                int winR1 = Math.Max(r1, startRow);
                bw = winC1 - winC0 + 1;
                int bh = winR1 - winR0 + 1;
                psStride = bw + 1;
                startLC = startCol - winC0;
                startLR = startRow - winR0;
                BuildSightPrefixTable(startCol, startRow, startInTree, maxVisH, winC0, winR0, bw, bh,
                    out blocked, out ps, out totalBlockers);
            }

            for (int endRow = r0; endRow <= r1; endRow++)
            {
                float cy = oy + (endRow + 0.5f) * cell;
                float dy = cy - viewerPos.Y;
                float dySq = dy * dy;
                int rowOff = endRow * w;
                int endLR = endRow - winR0;
                int minLR = endLR < startLR ? endLR : startLR;
                int maxLR = endLR > startLR ? endLR : startLR;
                int psMinRowOff = minLR * psStride;
                int psMaxRowOff = (maxLR + 1) * psStride;
                int endBlkRowOff = endLR * bw;
                for (int endCol = c0; endCol <= c1; endCol++)
                {
                    float cx = ox + (endCol + 0.5f) * cell;
                    float dx = cx - viewerPos.X;
                    float distSq = dx * dx + dySq;
                    if (distSq > maxRSq) continue;

                    byte peakVal;
                    int endIdx;
                    if (distSq <= innerFullSq)
                    {
                        endIdx = rowOff + endCol;
                        if (unobstructed)
                        {
                            mask[endIdx] = 255;
                            continue;
                        }
                        peakVal = 255;
                    }
                    else
                    {
                        float dist, effR;
                        if (distSq > aroundRSq)
                        {
                            float dot = dx * fwd.X + dy * fwd.Y;
                            if (cosOuter >= 0f && dot <= 0f) continue;
                            dist = MathF.Sqrt(distSq);
                            if (dot / dist <= cosOuter) continue;
                            effR = vision.RadiusForDelta(dx, dy, dist);
                            if (dist > effR) continue;
                        }
                        else
                        {
                            dist = MathF.Sqrt(distSq);
                            effR = vision.RadiusForDelta(dx, dy, dist);
                        }

                        endIdx = rowOff + endCol;
                        peakVal = (feather <= 0f || dist <= effR - feather)
                            ? (byte)255
                            : (byte)Math.Clamp((int)MathF.Round(255f * (effR - dist) / feather), 0, 255);
                    }

                    if (peakVal <= mask[endIdx]) continue;
                    if (unobstructed)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    float targetCellH = ch[endIdx];
                    bool closeMelee = distSq <= 150f * 150f && MathF.Abs(targetCellH - viewerH) <= CliffSightHeight;
                    if (!closeMelee && targetCellH > maxVisH) continue;

                    if (totalBlockers == 0 || (startCol == endCol && startRow == endRow))
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }

                    int endLC = endCol - winC0;
                    int minLC = endLC < startLC ? endLC : startLC;
                    int maxLC = endLC > startLC ? endLC : startLC;
                    int blockersInRect =
                        ps[psMaxRowOff + maxLC + 1]
                      - ps[psMinRowOff + maxLC + 1]
                      - ps[psMaxRowOff + minLC]
                      + ps[psMinRowOff + minLC];
                    if (blockersInRect - blocked[endBlkRowOff + endLC] == 0)
                    {
                        mask[endIdx] = peakVal;
                        continue;
                    }
                    if (endRow == startRow || endCol == startCol) continue;

                    if (TraceSightCellsCached(viewerPos, startCol, startRow, endCol, endRow, dx, dy, blocked, winC0, winR0, bw))
                        mask[endIdx] = peakVal;
                }
            }
        }
    }
}
