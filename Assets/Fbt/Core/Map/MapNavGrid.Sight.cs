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

        const float ShadowSlopeEps = 1e-6f;
        const int LocalShadowStackCapacity = 128;

        struct ShadowSpan
        {
            public int Depth;
            public float MinS;
            public float MaxS;
        }

        [ThreadStatic] static ShadowSpan[] shadowOverflowScratch;

        static readonly (int RowDx, int RowDy, int ColDx, int ColDy)[] ShadowOctants =
        {
            ( 0,  1,  1,  0), // +Y, +X
            ( 0,  1, -1,  0), // +Y, -X
            ( 0, -1,  1,  0), // -Y, +X
            ( 0, -1, -1,  0), // -Y, -X
            ( 1,  0,  0,  1), // +X, +Y
            ( 1,  0,  0, -1), // +X, -Y
            (-1,  0,  0,  1), // -X, +Y
            (-1,  0,  0, -1), // -X, -Y
        };

        public bool HasTree(float x, float y)
        {
            if (!IsLoaded) return false;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.HasTree(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 && (flags[idx] & NavTree) != 0;
        }

        public bool HasSightBlocker(float x, float y)
        {
            if (!IsLoaded) return false;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.HasSightBlocker(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            int idx = CellIndex(x, y);
            return idx >= 0 && (flags[idx] & (NavTree | NavSightBlocked)) != 0;
        }

        /// <summary>
        /// True when (<paramref name="x"/>, <paramref name="y"/>) lies inside a solid tall wall or building
        /// (<see cref="NavSightBlocked"/> without <see cref="NavWalkable"/>, <see cref="NavDashPassable"/>, or <see cref="NavTree"/>,
        /// with at least one orthogonally adjacent wall cell or building footprint) —
        /// excluding street props, trees, poles, low obstacles, water, and open map edges.
        /// </summary>
        public bool IsSolidWallAt(float x, float y)
        {
            if (!IsLoaded) return false;
            if (TryGetMansionSubGrid(x, y, out var mSub)) return mSub.IsSolidWallAt(x, y);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(x, y, out float dx)) x += dx;
            CellOf(x, y, out int col, out int row);
            if ((uint)col >= (uint)Width || (uint)row >= (uint)Height) return false;
            int idx = row * Width + col;
            if ((uint)idx < (uint)buildingIdByCell.Length && buildingIdByCell[idx] >= 0)
                return true;
            byte fl = flags[idx];
            if ((fl & NavSightBlocked) == 0 || (fl & (NavWalkable | NavDashPassable | NavTree)) != 0)
                return false;
            return IsRawSolidWallCell(col - 1, row)
                || IsRawSolidWallCell(col + 1, row)
                || IsRawSolidWallCell(col, row - 1)
                || IsRawSolidWallCell(col, row + 1);
        }

        bool IsRawSolidWallCell(int col, int row)
        {
            if ((uint)col >= (uint)Width || (uint)row >= (uint)Height) return false;
            int idx = row * Width + col;
            if ((uint)idx < (uint)buildingIdByCell.Length && buildingIdByCell[idx] >= 0)
                return true;
            byte fl = flags[idx];
            return (fl & NavSightBlocked) != 0 && (fl & (NavWalkable | NavDashPassable | NavTree)) == 0;
        }

        /// <summary>Fast content stamp of dynamic obstacle mutations affecting sight (0 on immutable base grids).</summary>
        public int GetDynamicSightStamp()
        {
            if (overlaySource == null || dirtyWalkCells == null || dirtyWalkCells.Count == 0)
                return 0;
            unchecked
            {
                const byte SightMask = NavTree | NavSightBlocked;
                int hash = 17;
                bool any = false;
                byte[] fl = flags;
                byte[] baseFl = overlaySource.flags;
                int count = dirtyWalkCells.Count;
                for (int i = 0; i < count; i++)
                {
                    int idx = dirtyWalkCells[i];
                    byte curBits = (byte)(fl[idx] & SightMask);
                    if (curBits == (baseFl[idx] & SightMask)) continue;
                    any = true;
                    hash = hash * 31 + idx;
                    hash = hash * 31 + curBits;
                }
                return any ? (hash == 0 ? 1 : hash) : 0;
            }
        }

        public bool HasLineOfSight(Vector2 from, Vector2 to, uint blockedDoorMask = 0u)
        {
            int w = Width, h = Height;
            if (!IsLoaded || cellHeights.Length < w * h) return true;
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to)) return false;

            if (mansionSubGrid != null)
            {
                bool fIn = IsInsideMansionBounds(from.X, from.Y, 512f);
                bool tIn = IsInsideMansionBounds(to.X, to.Y, 512f);
                if (fIn || tIn)
                    return fIn && tIn && mansionSubGrid.HasLineOfSight(from, to, blockedDoorMask);
            }

            if (HasSnowZone)
            {
                int sFrom = SnowArenaSlotOf(from.X, from.Y);
                int sTo = SnowArenaSlotOf(to.X, to.Y);
                if (sFrom > 0 || sTo > 0)
                {
                    if (sFrom != sTo) return false;
                    float dx = SnowSlotOffsetX(sFrom);
                    from = new Vector2(from.X + dx, from.Y);
                    to = new Vector2(to.X + dx, to.Y);
                }
            }

            CellOf(from.X, from.Y, out int col, out int row);
            CellOf(to.X, to.Y, out int endCol, out int endRow);
            if (col < 0 || row < 0 || col >= w || row >= h
                || endCol < 0 || endRow < 0 || endCol >= w || endRow >= h)
                return false;

            byte[] fl = ResolveSightFlags(blockedDoorMask);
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
            return TraceSightCells(fl, from, startCol, startRow, endCol, endRow, to.X - from.X, to.Y - from.Y, maxVisH, closeMelee, startInTree, checkTargetCell: true);
        }

        bool TraceSightCells(byte[] fl, Vector2 origin, int startCol, int startRow, int endCol, int endRow,
            float dx, float dy, float maxVisH, bool closeMelee, bool startInTree, bool checkTargetCell)
        {
            int w = Width;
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

        static void PushSpanOverflow(Span<ShadowSpan> localStack, ref ShadowSpan[] overflow, ref int sp,
            int depth, float minS, float maxS)
        {
            if (overflow == null)
            {
                overflow = shadowOverflowScratch;
                int newCap = Math.Max(256, localStack.Length * 2);
                if (overflow == null || overflow.Length < newCap)
                    shadowOverflowScratch = overflow = new ShadowSpan[newCap];
                localStack.CopyTo(overflow);
            }
            else if (sp >= overflow.Length)
            {
                Array.Resize(ref overflow, overflow.Length * 2);
                shadowOverflowScratch = overflow;
            }
            overflow[sp++] = new ShadowSpan { Depth = depth, MinS = minS, MaxS = maxS };
        }

        static void GetOctantFractionalOrigin(int rowDx, int rowDy, int colDx, int colDy,
            float fx0, float fy0, out float localFx, out float localFy)
        {
            if (rowDx != 0)
            {
                localFy = rowDx > 0 ? fx0 : 1f - fx0;
                localFx = colDy > 0 ? fy0 : 1f - fy0;
            }
            else
            {
                localFy = rowDy > 0 ? fy0 : 1f - fy0;
                localFx = colDx > 0 ? fx0 : 1f - fx0;
            }
        }

        static bool TryInitOctantMaxSlope(byte[] fl, float[] ch, int w, int h,
            int startCol, int startRow, bool startInTree, float maxVisH,
            int rowDx, int rowDy, int colDx, int colDy,
            float localFx, float localFy, out float initMaxS)
        {
            initMaxS = 1f;
            int n0Col = startCol + colDx;
            int n0Row = startRow + colDy;
            if ((uint)n0Col >= (uint)w || (uint)n0Row >= (uint)h)
                return true;

            int n0Idx = n0Row * w + n0Col;
            byte n0Mask = startInTree ? NavSightBlocked : (byte)(NavSightBlocked | NavTree);
            bool n0Blocked = (fl[n0Idx] & n0Mask) != 0 || ch[n0Idx] > maxVisH;
            if (!n0Blocked)
                return true;

            float dy0 = 1f - localFy;
            if (dy0 > 0f)
            {
                float s0 = (1f - localFx) / dy0;
                if (s0 < initMaxS) initMaxS = s0;
                return initMaxS > ShadowSlopeEps;
            }

            if (localFx >= 1f)
            {
                int p1Col = startCol + rowDx;
                int p1Row = startRow + rowDy;
                if ((uint)p1Col < (uint)w && (uint)p1Row < (uint)h)
                {
                    int p1Idx = p1Row * w + p1Col;
                    bool p1Blocked = (fl[p1Idx] & n0Mask) != 0 || ch[p1Idx] > maxVisH;
                    if (p1Blocked) return false;
                }
            }
            return true;
        }

        static bool OctantOverlapsCone(int rowDx, int rowDy, int colDx, int colDy, Vector2 fwd, float cosOuter)
        {
            float fr = fwd.X * rowDx + fwd.Y * rowDy;
            float fc = fwd.X * colDx + fwd.Y * colDy;
            if (fr >= 0f && fc >= 0f && fc <= fr) return true;
            const float InvSqrt2 = 0.70710678f;
            float d0 = fr;
            float d1 = (fr + fc) * InvSqrt2;
            return MathF.Max(d0, d1) > cosOuter - 1e-4f;
        }

        static byte EvaluateDirectionalPeak(float dx, float dy, float distSq,
            float rawAroundR, float aroundRSq, float fwdR, float innerFullSq,
            Vector2 fwd, float cosOuter, float cosInner, float cosSpan,
            float cosOuterSqSafe, float cosOuterSqUpper, float feather)
        {
            if (distSq <= innerFullSq) return 255;

            float dist, effR;
            if (distSq > aroundRSq)
            {
                float dot = dx * fwd.X + dy * fwd.Y;
                if (cosOuter >= 0f)
                {
                    if (dot <= 0f) return 0;
                    if (cosOuter > 0f && dot * dot < cosOuterSqSafe * distSq) return 0;
                }
                else if (dot < 0f && dot * dot > cosOuterSqUpper * distSq)
                {
                    return 0;
                }
                dist = MathF.Sqrt(distSq);
                float cosA = dot / dist;
                if (cosA <= cosOuter) return 0;
                if (cosA >= cosInner || cosSpan <= 1e-5f)
                {
                    effR = fwdR;
                }
                else
                {
                    float t = (cosA - cosOuter) / cosSpan;
                    float smooth = t * t * (3f - 2f * t);
                    effR = rawAroundR + (fwdR - rawAroundR) * smooth;
                }
                if (dist > effR) return 0;
            }
            else
            {
                dist = MathF.Sqrt(distSq);
                if (dist <= 1e-5f)
                {
                    effR = rawAroundR;
                }
                else
                {
                    float cosA = (dx * fwd.X + dy * fwd.Y) / dist;
                    if (cosA <= cosOuter)
                    {
                        effR = rawAroundR;
                    }
                    else if (cosA >= cosInner || cosSpan <= 1e-5f)
                    {
                        effR = fwdR;
                    }
                    else
                    {
                        float t = (cosA - cosOuter) / cosSpan;
                        float smooth = t * t * (3f - 2f * t);
                        effR = rawAroundR + (fwdR - rawAroundR) * smooth;
                    }
                }
            }

            return (feather <= 0f || dist <= effR - feather)
                ? (byte)255
                : (byte)Math.Clamp((int)MathF.Round(255f * (effR - dist) / feather), 0, 255);
        }

        public void StampCircleMask(Vector2 center, float radius, byte[] mask, float featherUnits = 96f)
        {
            StampCircleMaskCore(center, radius, mask, 0, 0, Width, Height, Width, featherUnits);
        }

        public void StampCircleMaskLocal(Vector2 center, float radius, byte[] localMask, int c0, int r0, int bw, int bh, float featherUnits = 96f)
        {
            StampCircleMaskCore(center, radius, localMask, c0, r0, bw, bh, bw, featherUnits);
        }

        public void StampSightMask(Vector2 viewerPos, float radius, byte[] mask, float featherUnits = 96f, uint blockedDoorMask = 0u)
        {
            StampSightCircleCore(viewerPos, radius, mask, 0, 0, Width, Height, Width, featherUnits, blockedDoorMask);
        }

        public void StampSightMask(Vector2 viewerPos, in VisionProfile vision, byte[] mask, float featherUnits = 96f, uint blockedDoorMask = 0u)
        {
            if (!vision.IsDirectional)
            {
                if (vision.Unobstructed) StampCircleMaskCore(viewerPos, vision.Radius, mask, 0, 0, Width, Height, Width, featherUnits);
                else StampSightCircleCore(viewerPos, vision.Radius, mask, 0, 0, Width, Height, Width, featherUnits, blockedDoorMask);
                return;
            }
            StampSightDirectionalCore(viewerPos, in vision, mask, 0, 0, Width, Height, Width, featherUnits, blockedDoorMask);
        }

        public void StampSightMaskLocal(Vector2 viewerPos, in VisionProfile vision, byte[] localMask, int c0, int r0, int bw, int bh, float featherUnits = 96f, uint blockedDoorMask = 0u)
        {
            if (!vision.IsDirectional)
            {
                if (vision.Unobstructed) StampCircleMaskCore(viewerPos, vision.Radius, localMask, c0, r0, bw, bh, bw, featherUnits);
                else StampSightCircleCore(viewerPos, vision.Radius, localMask, c0, r0, bw, bh, bw, featherUnits, blockedDoorMask);
                return;
            }
            StampSightDirectionalCore(viewerPos, in vision, localMask, c0, r0, bw, bh, bw, featherUnits, blockedDoorMask);
        }

        void StampCircleMaskCore(Vector2 center, float radius, byte[] mask,
            int dstC0, int dstR0, int dstW, int dstH, int dstStride, float featherUnits)
        {
            int w = Width, h = Height;
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || dstW <= 0 || dstH <= 0 || dstStride < dstW
                || mask == null || mask.Length < (dstH - 1) * dstStride + dstW
                || !Simulation.IsFinite(center))
                return;

            float ox = OriginX, oy = OriginY, cell = Cell;
            float invCell = 1f / cell;
            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int visC0 = Math.Max(0, (int)MathF.Floor((center.X - radius - ox) / cell));
            int visC1 = Math.Min(w - 1, (int)MathF.Floor((center.X + radius - ox) / cell));
            int visR0 = Math.Max(0, (int)MathF.Floor((center.Y - radius - oy) / cell));
            int visR1 = Math.Min(h - 1, (int)MathF.Floor((center.Y + radius - oy) / cell));
            int loopC0 = Math.Max(visC0, dstC0);
            int loopC1 = Math.Min(visC1, dstC0 + dstW - 1);
            int loopR0 = Math.Max(visR0, dstR0);
            int loopR1 = Math.Min(visR1, dstR0 + dstH - 1);
            if (loopC0 > loopC1 || loopR0 > loopR1) return;

            for (int r = loopR0; r <= loopR1; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                float dy = cy - center.Y;
                float dySq = dy * dy;
                if (dySq > radiusSq) continue;

                float dxMax = MathF.Sqrt(radiusSq - dySq);
                int rowC0 = Math.Max(loopC0, (int)MathF.Floor((center.X - dxMax - ox) * invCell) - 1);
                int rowC1 = Math.Min(loopC1, (int)MathF.Floor((center.X + dxMax - ox) * invCell) + 1);
                int dstRowOff = (r - dstR0) * dstStride - dstC0;
                for (int c = rowC0; c <= rowC1; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    float dx = cx - center.X;
                    float distSq = dx * dx + dySq;
                    if (distSq > radiusSq) continue;

                    int dstIdx = dstRowOff + c;
                    if (mask[dstIdx] == 255) continue;

                    byte val = (feather <= 0f || distSq <= innerRSq)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(distSq)) / feather), 0, 255);

                    if (val > mask[dstIdx]) mask[dstIdx] = val;
                }
            }
        }

        void StampSightCircleCore(Vector2 viewerPos, float radius, byte[] mask,
            int dstC0, int dstR0, int dstW, int dstH, int dstStride, float featherUnits, uint blockedDoorMask)
        {
            int w = Width, h = Height;
            if (!IsLoaded || radius <= 0f || !float.IsFinite(radius)
                || dstW <= 0 || dstH <= 0 || dstStride < dstW
                || mask == null || mask.Length < (dstH - 1) * dstStride + dstW
                || cellHeights.Length < w * h || !Simulation.IsFinite(viewerPos))
                return;

            CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            if (startCol < 0 || startRow < 0 || startCol >= w || startRow >= h)
                return;

            byte[] fl = ResolveSightFlags(blockedDoorMask);
            float[] ch = cellHeights;
            float ox = OriginX, oy = OriginY, cell = Cell;
            float invCell = 1f / cell;
            float viewerH = GroundHeight(viewerPos.X, viewerPos.Y);
            float maxVisH = viewerH + CliffSightHeight;
            int startIdx = startRow * w + startCol;
            bool startInTree = (fl[startIdx] & NavTree) != 0;

            float radiusSq = radius * radius;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerR = feather > 0f ? MathF.Max(0f, radius - feather) : radius;
            float innerRSq = innerR * innerR;

            int visC0 = Math.Max(0, (int)MathF.Floor((viewerPos.X - radius - ox) / cell));
            int visC1 = Math.Min(w - 1, (int)MathF.Floor((viewerPos.X + radius - ox) / cell));
            int visR0 = Math.Max(0, (int)MathF.Floor((viewerPos.Y - radius - oy) / cell));
            int visR1 = Math.Min(h - 1, (int)MathF.Floor((viewerPos.Y + radius - oy) / cell));
            int loopC0 = Math.Max(visC0, dstC0);
            int loopC1 = Math.Min(visC1, dstC0 + dstW - 1);
            int loopR0 = Math.Max(visR0, dstR0);
            int loopR1 = Math.Min(visR1, dstR0 + dstH - 1);
            if (loopC0 > loopC1 || loopR0 > loopR1) return;

            float fx0 = Math.Clamp((viewerPos.X - ox) / cell - startCol, 0f, 1f);
            float fy0 = Math.Clamp((viewerPos.Y - oy) / cell - startRow, 0f, 1f);

            // Stamp viewer's own cell first (if inside destination rect, radius, and not above cliff sight height).
            if (startCol >= loopC0 && startCol <= loopC1 && startRow >= loopR0 && startRow <= loopR1 && ch[startIdx] <= maxVisH)
            {
                float sdx = (0.5f - fx0) * cell;
                float sdy = (0.5f - fy0) * cell;
                float sDistSq = sdx * sdx + sdy * sdy;
                if (sDistSq <= radiusSq)
                {
                    int sDstIdx = (startRow - dstR0) * dstStride + (startCol - dstC0);
                    byte existing = mask[sDstIdx];
                    if (existing < 255)
                    {
                        byte peakVal = (feather <= 0f || sDistSq <= innerRSq)
                            ? (byte)255
                            : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(sDistSq)) / feather), 0, 255);
                        if (peakVal > existing) mask[sDstIdx] = peakVal;
                    }
                }
            }

            Span<ShadowSpan> localStack = stackalloc ShadowSpan[LocalShadowStackCapacity];
            for (int oct = 0; oct < 8; oct++)
            {
                var (rowDx, rowDy, colDx, colDy) = ShadowOctants[oct];
                GetOctantFractionalOrigin(rowDx, rowDy, colDx, colDy, fx0, fy0, out float localFx, out float localFy);
                CastOctantCircle(fl, ch, w, h, cell, invCell,
                    startCol, startRow, startInTree, maxVisH,
                    radius, radiusSq, feather, innerRSq,
                    mask, dstC0, dstR0, dstStride, loopC0, loopC1, loopR0, loopR1,
                    rowDx, rowDy, colDx, colDy, localFx, localFy,
                    localStack);
            }
        }

        static void CastOctantCircle(byte[] fl, float[] ch, int w, int h, float cell, float invCell,
            int startCol, int startRow, bool startInTree, float maxVisH,
            float radius, float radiusSq, float feather, float innerRSq,
            byte[] mask, int dstC0, int dstR0, int dstStride,
            int loopC0, int loopC1, int loopR0, int loopR1,
            int rowDx, int rowDy, int colDx, int colDy, float localFx, float localFy,
            Span<ShadowSpan> localStack)
        {
            ShadowSpan[] overflow = null;
            int gridMaxDepth = rowDx > 0 ? (w - 1 - startCol)
                             : rowDx < 0 ? startCol
                             : rowDy > 0 ? (h - 1 - startRow)
                             : startRow;
            int dstMaxDepth = rowDx > 0 ? (loopC1 - startCol)
                            : rowDx < 0 ? (startCol - loopC0)
                            : rowDy > 0 ? (loopR1 - startRow)
                            : (startRow - loopR0);
            int radMaxDepth = (int)MathF.Floor(radius * invCell + localFy - 0.5f) + 1;
            int maxDepth = Math.Min(Math.Min(gridMaxDepth, dstMaxDepth), radMaxDepth);
            if (maxDepth < 1) return;

            if (!TryInitOctantMaxSlope(fl, ch, w, h, startCol, startRow, startInTree, maxVisH,
                    rowDx, rowDy, colDx, colDy, localFx, localFy, out float initMaxS))
                return;

            int gridMaxCol = colDx > 0 ? (w - 1 - startCol)
                           : colDx < 0 ? startCol
                           : colDy > 0 ? (h - 1 - startRow)
                           : startRow;
            int dstColMin = colDx > 0 ? (loopC0 - startCol)
                          : colDx < 0 ? (startCol - loopC1)
                          : colDy > 0 ? (loopR0 - startRow)
                          : (startRow - loopR1);
            int dstColMax = colDx > 0 ? (loopC1 - startCol)
                          : colDx < 0 ? (startCol - loopC0)
                          : colDy > 0 ? (loopR1 - startRow)
                          : (startRow - loopR0);
            int dstMinDepth = rowDx > 0 ? (loopC0 - startCol)
                            : rowDx < 0 ? (startCol - loopC1)
                            : rowDy > 0 ? (loopR0 - startRow)
                            : (startRow - loopR1);

            int navStep = colDy * w + colDx;
            int dstStep = colDy * dstStride + colDx;
            const byte SightMaskAll = NavSightBlocked | NavTree;
            float invFeather = feather > 0f ? 255f / feather : 0f;

            int sp = 0;
            int r = 1;
            float minS = 0f;
            float maxS = initMaxS;

            while (true)
            {
                while (r <= maxDepth)
                {
                    float dyMidCells = r + 0.5f - localFy;
                    float dy = dyMidCells * cell;
                    float dySq = dy * dy;
                    if (dySq > radiusSq) break;

                    float dyBot = r - localFy;
                    float dyTop = r + 1f - localFy;
                    float invDyTop = 1f / dyTop;
                    float dxMax = MathF.Sqrt(radiusSq - dySq);
                    int circleCMax = (int)MathF.Floor(localFx + dxMax * invCell);

                    int cMin = (int)MathF.Floor(localFx + minS * dyBot);
                    if (cMin < 0) cMin = 0;
                    int cMax = (int)MathF.Floor(localFx + maxS * dyTop);
                    if (cMax > gridMaxCol) cMax = gridMaxCol;
                    if (cMax > circleCMax) cMax = circleCMax;
                    if (cMin > cMax) break;

                    // Precompute exact column ranges for lighting & feather-free interior once per row.
                    int litCMin, litCMax, innerLitCMax;
                    if (r >= dstMinDepth)
                    {
                        litCMin = (int)MathF.Ceiling(localFx - 0.5f + (minS - ShadowSlopeEps) * dyMidCells);
                        if (litCMin < cMin) litCMin = cMin;
                        if (litCMin < dstColMin) litCMin = dstColMin;

                        litCMax = (int)MathF.Floor(localFx - 0.5f + (maxS + ShadowSlopeEps) * dyMidCells);
                        int radLitMax = (int)MathF.Floor(localFx - 0.5f + dxMax * invCell) + 1;
                        if (litCMax > radLitMax) litCMax = radLitMax;
                        if (litCMax > cMax) litCMax = cMax;
                        if (litCMax > dstColMax) litCMax = dstColMax;

                        if (litCMin <= litCMax && dySq <= innerRSq)
                        {
                            float innerDxMax = MathF.Sqrt(innerRSq - dySq);
                            innerLitCMax = (int)MathF.Floor(localFx - 0.5f + innerDxMax * invCell - 1e-4f);
                            if (innerLitCMax > litCMax) innerLitCMax = litCMax;
                        }
                        else
                        {
                            innerLitCMax = -1;
                        }
                    }
                    else
                    {
                        litCMin = 1;
                        litCMax = 0;
                        innerLitCMax = -1;
                    }

                    bool treeExemptRow = startInTree && r == 1;
                    int baseGridCol = startCol + r * rowDx;
                    int baseGridRow = startRow + r * rowDy;
                    int startGC = baseGridCol + cMin * colDx;
                    int startGR = baseGridRow + cMin * colDy;
                    int navIdx = startGR * w + startGC;
                    int dstIdx = (startGR - dstR0) * dstStride + (startGC - dstC0);

                    float curMinS = minS;
                    bool hasNext = false;
                    float nextMinS = 0f, nextMaxS = 0f;

                    for (int c = cMin; c <= cMax; c++, navIdx += navStep, dstIdx += dstStep)
                    {
                        byte f = fl[navIdx];
                        float cellH = ch[navIdx];

                        // Hot path: open ground in full-brightness interior (no feather math, no shadow split).
                        if ((f & SightMaskAll) == 0 && cellH <= maxVisH)
                        {
                            if (c >= litCMin && c <= litCMax)
                            {
                                if (c <= innerLitCMax)
                                {
                                    mask[dstIdx] = 255;
                                }
                                else
                                {
                                    float dx = (c + 0.5f - localFx) * cell;
                                    float distSq = dx * dx + dySq;
                                    if (distSq <= radiusSq)
                                    {
                                        byte existing = mask[dstIdx];
                                        if (existing < 255)
                                        {
                                            byte peakVal = (feather <= 0f || distSq <= innerRSq)
                                                ? (byte)255
                                                : (byte)Math.Clamp((int)MathF.Round((radius - MathF.Sqrt(distSq)) * invFeather), 0, 255);
                                            if (peakVal > existing) mask[dstIdx] = peakVal;
                                        }
                                    }
                                }
                            }
                            continue;
                        }

                        bool cellBlocked = cellH > maxVisH
                            || (f & ((treeExemptRow && c <= 1) ? NavSightBlocked : SightMaskAll)) != 0;

                        if (cellH <= maxVisH && c >= litCMin && c <= litCMax)
                        {
                            if (c <= innerLitCMax)
                            {
                                mask[dstIdx] = 255;
                            }
                            else
                            {
                                float dx = (c + 0.5f - localFx) * cell;
                                float distSq = dx * dx + dySq;
                                if (distSq <= radiusSq)
                                {
                                    byte existing = mask[dstIdx];
                                    if (existing < 255)
                                    {
                                        byte peakVal = (feather <= 0f || distSq <= innerRSq)
                                            ? (byte)255
                                            : (byte)Math.Clamp((int)MathF.Round((radius - MathF.Sqrt(distSq)) * invFeather), 0, 255);
                                        if (peakVal > existing) mask[dstIdx] = peakVal;
                                    }
                                }
                            }
                        }

                        if (cellBlocked)
                        {
                            float leftS = (c - localFx) * invDyTop;
                            if (leftS >= maxS)
                                break;

                            if (leftS > curMinS + ShadowSlopeEps)
                            {
                                if (hasNext)
                                {
                                    if (overflow == null && sp < localStack.Length)
                                        localStack[sp++] = new ShadowSpan { Depth = r + 1, MinS = nextMinS, MaxS = nextMaxS };
                                    else
                                        PushSpanOverflow(localStack, ref overflow, ref sp, r + 1, nextMinS, nextMaxS);
                                }
                                nextMinS = curMinS;
                                nextMaxS = leftS;
                                hasNext = true;
                            }

                            float rightS;
                            if (dyBot > 0f)
                            {
                                rightS = (c + 1f - localFx) / dyBot;
                            }
                            else
                            {
                                rightS = (c + 1f - localFx) > 0f ? 2f : 0f;
                            }

                            if (rightS > curMinS) curMinS = rightS;
                            if (curMinS >= maxS - ShadowSlopeEps)
                                break;
                        }
                    }

                    if (curMinS < maxS - ShadowSlopeEps)
                    {
                        if (hasNext)
                        {
                            if (overflow == null && sp < localStack.Length)
                                localStack[sp++] = new ShadowSpan { Depth = r + 1, MinS = nextMinS, MaxS = nextMaxS };
                            else
                                PushSpanOverflow(localStack, ref overflow, ref sp, r + 1, nextMinS, nextMaxS);
                        }
                        nextMinS = curMinS;
                        nextMaxS = maxS;
                        hasNext = true;
                    }

                    if (!hasNext) break;
                    r++;
                    minS = nextMinS;
                    maxS = nextMaxS;
                }

                if (sp == 0) break;
                var span = overflow == null ? localStack[--sp] : overflow[--sp];
                r = span.Depth;
                minS = span.MinS;
                maxS = span.MaxS;
            }
        }

        void StampSightDirectionalCore(Vector2 viewerPos, in VisionProfile vision, byte[] mask,
            int dstC0, int dstR0, int dstW, int dstH, int dstStride, float featherUnits, uint blockedDoorMask)
        {
            int w = Width, h = Height;
            float maxR = vision.MaxRadius;
            if (!IsLoaded || maxR <= 0f || !float.IsFinite(maxR)
                || dstW <= 0 || dstH <= 0 || dstStride < dstW
                || mask == null || mask.Length < (dstH - 1) * dstStride + dstW
                || (!vision.Unobstructed && cellHeights.Length < w * h) || !Simulation.IsFinite(viewerPos))
                return;

            CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            if (!vision.Unobstructed && (startCol < 0 || startRow < 0 || startCol >= w || startRow >= h))
                return;

            float ox = OriginX, oy = OriginY, cell = Cell;
            float invCell = 1f / cell;
            float rawAroundR = vision.Radius;
            float aroundR = MathF.Max(0f, rawAroundR);
            float aroundRSq = aroundR * aroundR;
            float fwdR = vision.ForwardRadius;
            float maxRSq = maxR * maxR;
            float feather = float.IsFinite(featherUnits) ? featherUnits : 0f;
            float innerFull = feather > 0f ? MathF.Max(0f, aroundR - feather) : aroundR;
            float innerFullSq = (feather <= 0f || innerFull > 0f) ? innerFull * innerFull : -1f;
            var fwd = vision.ForwardDir;
            float cosOuter = vision.CosOuter;
            float cosInner = vision.CosInner;
            float cosSpan = cosInner - cosOuter;
            float cosOuterSqSafe = cosOuter > 0f ? cosOuter * cosOuter * 0.9999f : 0f;
            float cosOuterSqUpper = cosOuter < 0f ? cosOuter * cosOuter * 1.0001f : 0f;

            vision.GetWorldBounds(viewerPos, out float minX, out float minY, out float maxX, out float maxY);
            int visC0 = Math.Max(0, (int)MathF.Floor((minX - ox) / cell));
            int visC1 = Math.Min(w - 1, (int)MathF.Floor((maxX - ox) / cell));
            int visR0 = Math.Max(0, (int)MathF.Floor((minY - oy) / cell));
            int visR1 = Math.Min(h - 1, (int)MathF.Floor((maxY - oy) / cell));
            int loopC0 = Math.Max(visC0, dstC0);
            int loopC1 = Math.Min(visC1, dstC0 + dstW - 1);
            int loopR0 = Math.Max(visR0, dstR0);
            int loopR1 = Math.Min(visR1, dstR0 + dstH - 1);
            if (loopC0 > loopC1 || loopR0 > loopR1) return;

            if (vision.Unobstructed)
            {
                for (int endRow = loopR0; endRow <= loopR1; endRow++)
                {
                    float cy = oy + (endRow + 0.5f) * cell;
                    float dy = cy - viewerPos.Y;
                    float dySq = dy * dy;
                    if (dySq > maxRSq) continue;

                    float dxMax = MathF.Sqrt(maxRSq - dySq);
                    int rowC0 = Math.Max(loopC0, (int)MathF.Floor((viewerPos.X - dxMax - ox) * invCell) - 1);
                    int rowC1 = Math.Min(loopC1, (int)MathF.Floor((viewerPos.X + dxMax - ox) * invCell) + 1);
                    int dstRowOff = (endRow - dstR0) * dstStride - dstC0;

                    for (int endCol = rowC0; endCol <= rowC1; endCol++)
                    {
                        float cx = ox + (endCol + 0.5f) * cell;
                        float dx = cx - viewerPos.X;
                        float distSq = dx * dx + dySq;
                        if (distSq > maxRSq) continue;

                        int dstIdx = dstRowOff + endCol;
                        byte existing = mask[dstIdx];
                        if (existing == 255) continue;

                        byte peakVal = EvaluateDirectionalPeak(dx, dy, distSq,
                            rawAroundR, aroundRSq, fwdR, innerFullSq,
                            fwd, cosOuter, cosInner, cosSpan,
                            cosOuterSqSafe, cosOuterSqUpper, feather);
                        if (peakVal > existing) mask[dstIdx] = peakVal;
                    }
                }
                return;
            }

            byte[] fl = ResolveSightFlags(blockedDoorMask);
            float[] ch = cellHeights;
            float viewerH = GroundHeight(viewerPos.X, viewerPos.Y);
            float maxVisH = viewerH + CliffSightHeight;
            int startIdx = startRow * w + startCol;
            bool startInTree = (fl[startIdx] & NavTree) != 0;
            float fx0 = Math.Clamp((viewerPos.X - ox) / cell - startCol, 0f, 1f);
            float fy0 = Math.Clamp((viewerPos.Y - oy) / cell - startRow, 0f, 1f);

            if (startCol >= loopC0 && startCol <= loopC1 && startRow >= loopR0 && startRow <= loopR1 && ch[startIdx] <= maxVisH)
            {
                float sdx = (0.5f - fx0) * cell;
                float sdy = (0.5f - fy0) * cell;
                float sDistSq = sdx * sdx + sdy * sdy;
                if (sDistSq <= maxRSq)
                {
                    int sDstIdx = (startRow - dstR0) * dstStride + (startCol - dstC0);
                    byte existing = mask[sDstIdx];
                    if (existing < 255)
                    {
                        byte peakVal = EvaluateDirectionalPeak(sdx, sdy, sDistSq,
                            rawAroundR, aroundRSq, fwdR, innerFullSq,
                            fwd, cosOuter, cosInner, cosSpan,
                            cosOuterSqSafe, cosOuterSqUpper, feather);
                        if (peakVal > existing) mask[sDstIdx] = peakVal;
                    }
                }
            }

            Span<ShadowSpan> localStack = stackalloc ShadowSpan[LocalShadowStackCapacity];
            for (int oct = 0; oct < 8; oct++)
            {
                var (rowDx, rowDy, colDx, colDy) = ShadowOctants[oct];
                float octMaxR = OctantOverlapsCone(rowDx, rowDy, colDx, colDy, fwd, cosOuter) ? maxR : aroundR;
                if (octMaxR <= 0f) continue;

                GetOctantFractionalOrigin(rowDx, rowDy, colDx, colDy, fx0, fy0, out float localFx, out float localFy);
                CastOctantDirectional(fl, ch, w, h, cell, invCell,
                    startCol, startRow, startInTree, maxVisH,
                    octMaxR, rawAroundR, aroundRSq, fwdR, innerFullSq,
                    fwd, cosOuter, cosInner, cosSpan, cosOuterSqSafe, cosOuterSqUpper, feather,
                    mask, dstC0, dstR0, dstStride, loopC0, loopC1, loopR0, loopR1,
                    rowDx, rowDy, colDx, colDy, localFx, localFy,
                    localStack);
            }
        }

        static void CastOctantDirectional(byte[] fl, float[] ch, int w, int h, float cell, float invCell,
            int startCol, int startRow, bool startInTree, float maxVisH,
            float octMaxR, float rawAroundR, float aroundRSq, float fwdR, float innerFullSq,
            Vector2 fwd, float cosOuter, float cosInner, float cosSpan,
            float cosOuterSqSafe, float cosOuterSqUpper, float feather,
            byte[] mask, int dstC0, int dstR0, int dstStride,
            int loopC0, int loopC1, int loopR0, int loopR1,
            int rowDx, int rowDy, int colDx, int colDy, float localFx, float localFy,
            Span<ShadowSpan> localStack)
        {
            ShadowSpan[] overflow = null;
            float octMaxRSq = octMaxR * octMaxR;
            int gridMaxDepth = rowDx > 0 ? (w - 1 - startCol)
                             : rowDx < 0 ? startCol
                             : rowDy > 0 ? (h - 1 - startRow)
                             : startRow;
            int dstMaxDepth = rowDx > 0 ? (loopC1 - startCol)
                            : rowDx < 0 ? (startCol - loopC0)
                            : rowDy > 0 ? (loopR1 - startRow)
                            : (startRow - loopR0);
            int radMaxDepth = (int)MathF.Floor(octMaxR * invCell + localFy - 0.5f) + 1;
            int maxDepth = Math.Min(Math.Min(gridMaxDepth, dstMaxDepth), radMaxDepth);
            if (maxDepth < 1) return;

            if (!TryInitOctantMaxSlope(fl, ch, w, h, startCol, startRow, startInTree, maxVisH,
                    rowDx, rowDy, colDx, colDy, localFx, localFy, out float initMaxS))
                return;

            int gridMaxCol = colDx > 0 ? (w - 1 - startCol)
                           : colDx < 0 ? startCol
                           : colDy > 0 ? (h - 1 - startRow)
                           : startRow;
            int dstColMin = colDx > 0 ? (loopC0 - startCol)
                          : colDx < 0 ? (startCol - loopC1)
                          : colDy > 0 ? (loopR0 - startRow)
                          : (startRow - loopR1);
            int dstColMax = colDx > 0 ? (loopC1 - startCol)
                          : colDx < 0 ? (startCol - loopC0)
                          : colDy > 0 ? (loopR1 - startRow)
                          : (startRow - loopR0);
            int dstMinDepth = rowDx > 0 ? (loopC0 - startCol)
                            : rowDx < 0 ? (startCol - loopC1)
                            : rowDy > 0 ? (loopR0 - startRow)
                            : (startRow - loopR1);

            int navStep = colDy * w + colDx;
            int dstStep = colDy * dstStride + colDx;
            const byte SightMaskAll = NavSightBlocked | NavTree;

            int sp = 0;
            int r = 1;
            float minS = 0f;
            float maxS = initMaxS;

            while (true)
            {
                while (r <= maxDepth)
                {
                    float dyMidCells = r + 0.5f - localFy;
                    float dyLocal = dyMidCells * cell;
                    float dySq = dyLocal * dyLocal;
                    if (dySq > octMaxRSq) break;

                    float dyBot = r - localFy;
                    float dyTop = r + 1f - localFy;
                    float invDyTop = 1f / dyTop;
                    float dxMax = MathF.Sqrt(octMaxRSq - dySq);
                    int circleCMax = (int)MathF.Floor(localFx + dxMax * invCell);

                    int cMin = (int)MathF.Floor(localFx + minS * dyBot);
                    if (cMin < 0) cMin = 0;
                    int cMax = (int)MathF.Floor(localFx + maxS * dyTop);
                    if (cMax > gridMaxCol) cMax = gridMaxCol;
                    if (cMax > circleCMax) cMax = circleCMax;
                    if (cMin > cMax) break;

                    int litCMin, litCMax;
                    if (r >= dstMinDepth)
                    {
                        litCMin = (int)MathF.Ceiling(localFx - 0.5f + (minS - ShadowSlopeEps) * dyMidCells);
                        if (litCMin < cMin) litCMin = cMin;
                        if (litCMin < dstColMin) litCMin = dstColMin;

                        litCMax = (int)MathF.Floor(localFx - 0.5f + (maxS + ShadowSlopeEps) * dyMidCells);
                        int radLitMax = (int)MathF.Floor(localFx - 0.5f + dxMax * invCell) + 1;
                        if (litCMax > radLitMax) litCMax = radLitMax;
                        if (litCMax > cMax) litCMax = cMax;
                        if (litCMax > dstColMax) litCMax = dstColMax;
                    }
                    else
                    {
                        litCMin = 1;
                        litCMax = 0;
                    }

                    bool treeExemptRow = startInTree && r == 1;
                    int baseGridCol = startCol + r * rowDx;
                    int baseGridRow = startRow + r * rowDy;
                    int startGC = baseGridCol + cMin * colDx;
                    int startGR = baseGridRow + cMin * colDy;
                    int navIdx = startGR * w + startGC;
                    int dstIdx = (startGR - dstR0) * dstStride + (startGC - dstC0);

                    float curMinS = minS;
                    bool hasNext = false;
                    float nextMinS = 0f, nextMaxS = 0f;

                    for (int c = cMin; c <= cMax; c++, navIdx += navStep, dstIdx += dstStep)
                    {
                        byte f = fl[navIdx];
                        float cellH = ch[navIdx];
                        byte sightMask = (treeExemptRow && c <= 1) ? NavSightBlocked : SightMaskAll;
                        bool cellBlocked = (f & sightMask) != 0 || cellH > maxVisH;

                        if (cellH <= maxVisH && c >= litCMin && c <= litCMax)
                        {
                            float dxLocal = (c + 0.5f - localFx) * cell;
                            float distSq = dxLocal * dxLocal + dySq;
                            if (distSq <= octMaxRSq)
                            {
                                byte existing = mask[dstIdx];
                                if (existing < 255)
                                {
                                    float worldDx = dyLocal * rowDx + dxLocal * colDx;
                                    float worldDy = dyLocal * rowDy + dxLocal * colDy;
                                    byte peakVal = EvaluateDirectionalPeak(worldDx, worldDy, distSq,
                                        rawAroundR, aroundRSq, fwdR, innerFullSq,
                                        fwd, cosOuter, cosInner, cosSpan,
                                        cosOuterSqSafe, cosOuterSqUpper, feather);
                                    if (peakVal > existing) mask[dstIdx] = peakVal;
                                }
                            }
                        }

                        if (cellBlocked)
                        {
                            float leftS = (c - localFx) * invDyTop;
                            if (leftS >= maxS)
                                break;

                            if (leftS > curMinS + ShadowSlopeEps)
                            {
                                if (hasNext)
                                {
                                    if (overflow == null && sp < localStack.Length)
                                        localStack[sp++] = new ShadowSpan { Depth = r + 1, MinS = nextMinS, MaxS = nextMaxS };
                                    else
                                        PushSpanOverflow(localStack, ref overflow, ref sp, r + 1, nextMinS, nextMaxS);
                                }
                                nextMinS = curMinS;
                                nextMaxS = leftS;
                                hasNext = true;
                            }

                            float rightS;
                            if (dyBot > 0f)
                            {
                                rightS = (c + 1f - localFx) / dyBot;
                            }
                            else
                            {
                                rightS = (c + 1f - localFx) > 0f ? 2f : 0f;
                            }

                            if (rightS > curMinS) curMinS = rightS;
                            if (curMinS >= maxS - ShadowSlopeEps)
                                break;
                        }
                    }

                    if (curMinS < maxS - ShadowSlopeEps)
                    {
                        if (hasNext)
                        {
                            if (overflow == null && sp < localStack.Length)
                                localStack[sp++] = new ShadowSpan { Depth = r + 1, MinS = nextMinS, MaxS = nextMaxS };
                            else
                                PushSpanOverflow(localStack, ref overflow, ref sp, r + 1, nextMinS, nextMaxS);
                        }
                        nextMinS = curMinS;
                        nextMaxS = maxS;
                        hasNext = true;
                    }

                    if (!hasNext) break;
                    r++;
                    minS = nextMinS;
                    maxS = nextMaxS;
                }

                if (sp == 0) break;
                var span = overflow == null ? localStack[--sp] : overflow[--sp];
                r = span.Depth;
                minS = span.MinS;
                maxS = span.MaxS;
            }
        }
    }
}
