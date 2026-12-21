using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Result of sampling the playable/standable 3D surface beneath a jumping or elevated unit.</summary>
    public readonly struct JumpSurfaceSample
    {
        public readonly float SupportZ;
        public readonly bool HasWalkableGround;
        public readonly bool HasStandableProp;

        public bool HasSupport => HasWalkableGround || HasStandableProp;

        public JumpSurfaceSample(float supportZ, bool hasWalkableGround, bool hasStandableProp)
        {
            SupportZ = supportZ;
            HasWalkableGround = hasWalkableGround;
            HasStandableProp = hasStandableProp;
        }
    }

    public sealed partial class MapNavGrid
    {
        float[] jumpObstacleTops = Array.Empty<float>();

        // Absolute obstacle top heights (Source units) for 3D jumping and standing on low props.
        // PositiveInfinity = solid wall/void/water/tall barrier; NegativeInfinity = bare cliff drop;
        // finite = standable/clearable obstacle surface reachable from the primary arena component.
        public void SetJumpObstacleTops(float[] tops)
        {
            if (tops == null || tops.Length != Width * Height)
                throw new ArgumentException("Jump obstacle grid size mismatch.", nameof(tops));
            jumpObstacleTops = (float[])tops.Clone();
        }

        public bool CanTraverseJump(Vector2 from, Vector2 to, float feetHeight, byte zone)
        {
            ushort comp = IsWalkablePoint(from.X, from.Y) ? ComponentId(from.X, from.Y) : (ushort)0;
            return TryTraceJumpSegment(from, to, feetHeight, 0f, zone, comp, out _);
        }

        public bool TryTraceJumpSegment(Vector2 from, Vector2 to, float feetHeight, float stepUp,
            byte zone, ushort allowedComponent, out JumpSurfaceSample endSupport)
        {
            endSupport = default;
            if (!IsLoaded)
            {
                endSupport = new JumpSurfaceSample(0f, true, false);
                return true;
            }
            if (!Simulation.IsFinite(from) || !Simulation.IsFinite(to) || zone == ZoneOutside)
                return false;
            if (mansionSubGrid != null && (zone == ZoneMansion || IsInsideMansionBounds(from.X, from.Y, 512f)))
                return mansionSubGrid.TryTraceJumpSegment(from, to, feetHeight, stepUp, zone, allowedComponent, out endSupport);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(from.X, from.Y, out float dx))
                return TryTraceJumpSegment(new Vector2(from.X + dx, from.Y), new Vector2(to.X + dx, to.Y),
                    feetHeight, stepUp, zone, allowedComponent, out endSupport);
            if (CellIndex(from.X, from.Y) < 0 || CellIndex(to.X, to.Y) < 0)
                return false;

            float penFrom = MeasureJumpBlockingPenetration(from, feetHeight, stepUp, zone, allowedComponent, out _);
            bool escapingPenetration = penFrom > 1e-4f;
            float dist = Vector2.Distance(from, to);
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / (Cell * 0.125f)));

            if (!escapingPenetration)
            {
                for (int step = 1; step <= steps; step++)
                {
                    var point = step == steps ? to : Vector2.Lerp(from, to, (float)step / steps);
                    if (!TrySampleJumpPoint(point, feetHeight, stepUp, zone, allowedComponent, out var sample))
                        return false;
                    if (step == steps)
                        endSupport = sample;
                }
                return true;
            }

            // Starting inside a wall's WallMargin (e.g. immediately after descending past a higher ledge/retaining wall):
            // never freeze the unit — allow any move whose center cell stays valid and strictly reduces wall penetration.
            float prevPen = penFrom;
            for (int step = 1; step <= steps; step++)
            {
                var point = step == steps ? to : Vector2.Lerp(from, to, (float)step / steps);
                if (IsJumpCenterCellBlocked(point, feetHeight, stepUp, zone, allowedComponent))
                    return false;
                float pen = MeasureJumpBlockingPenetration(point, feetHeight, stepUp, zone, allowedComponent, out _);
                if (pen > prevPen + 0.05f)
                    return false;
                prevPen = MathF.Min(prevPen, pen);
            }
            float endPen = MeasureJumpBlockingPenetration(to, feetHeight, stepUp, zone, allowedComponent, out _);
            if (endPen > 1e-4f && endPen >= penFrom - 1e-4f)
                return false;

            endSupport = SampleJumpSupportAt(to, feetHeight, stepUp, zone, allowedComponent);
            return true;
        }

        public bool TrySampleJumpPoint(Vector2 point, float feetHeight, float stepUp,
            byte zone, ushort allowedComponent, out JumpSurfaceSample support)
        {
            support = default;
            if (!IsLoaded)
            {
                support = new JumpSurfaceSample(0f, true, false);
                return true;
            }
            if (!Simulation.IsFinite(point) || zone == ZoneOutside)
                return false;
            if (mansionSubGrid != null && (zone == ZoneMansion || IsInsideMansionBounds(point.X, point.Y, 512f)))
                return mansionSubGrid.TrySampleJumpPoint(point, feetHeight, stepUp, zone, allowedComponent, out support);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(point.X, point.Y, out float dx))
                return TrySampleJumpPoint(new Vector2(point.X + dx, point.Y), feetHeight, stepUp, zone, allowedComponent, out support);
            if (CellIndex(point.X, point.Y) < 0)
                return false;

            if (MeasureJumpBlockingPenetration(point, feetHeight, stepUp, zone, allowedComponent, out _) > 0f)
                return false;

            support = SampleJumpSupportAt(point, feetHeight, stepUp, zone, allowedComponent);
            return true;
        }

        public bool TryDepenetrateJumpPoint(Vector2 point, float feetHeight, float stepUp,
            byte zone, ushort allowedComponent, out Vector2 resolved)
        {
            resolved = point;
            if (!IsLoaded) return true;
            if (!Simulation.IsFinite(point) || zone == ZoneOutside)
                return false;
            if (mansionSubGrid != null && (zone == ZoneMansion || IsInsideMansionBounds(point.X, point.Y, 512f)))
                return mansionSubGrid.TryDepenetrateJumpPoint(point, feetHeight, stepUp, zone, allowedComponent, out resolved);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(point.X, point.Y, out float dx))
            {
                bool ok = TryDepenetrateJumpPoint(new Vector2(point.X + dx, point.Y), feetHeight, stepUp, zone, allowedComponent, out var shifted);
                resolved = new Vector2(shifted.X - dx, shifted.Y);
                return ok;
            }
            if (CellIndex(point.X, point.Y) < 0)
                return false;

            Vector2 cur = point;
            float maxShift = WallMargin + 4f;
            for (int iter = 0; iter < 4; iter++)
            {
                float pen = MeasureJumpBlockingPenetration(cur, feetHeight, stepUp, zone, allowedComponent, out var push);
                if (pen <= 1e-3f)
                {
                    resolved = cur;
                    return true;
                }
                if (push.LengthSquared() <= 1e-8f) break;
                var next = cur + push;
                if (Vector2.DistanceSquared(point, next) > maxShift * maxShift)
                {
                    var d = next - point;
                    next = point + Vector2.Normalize(d) * maxShift;
                }
                if (CellIndex(next.X, next.Y) < 0 || IsJumpCenterCellBlocked(next, feetHeight, stepUp, zone, allowedComponent))
                    break;
                cur = next;
            }

            if (MeasureJumpBlockingPenetration(cur, feetHeight, stepUp, zone, allowedComponent, out _) <= 0.05f)
            {
                resolved = cur;
                return true;
            }

            // Fallback radial probe within WallMargin + 2 u (handles concave corners where two walls meet).
            float probeRad = WallMargin + 2f;
            float bestDistSq = float.PositiveInfinity;
            bool found = false;
            for (int a = 0; a < 16; a++)
            {
                float ang = a * (MathF.PI * 0.125f);
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                for (int s = 1; s <= 2; s++)
                {
                    var cand = point + dir * (probeRad * (s * 0.5f));
                    if (!TrySampleJumpPoint(cand, feetHeight, stepUp, zone, allowedComponent, out _))
                        continue;
                    float d2 = Vector2.DistanceSquared(point, cand);
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        resolved = cand;
                        found = true;
                    }
                    break;
                }
            }
            return found;
        }

        bool IsJumpCellBlocked(int c, int r, float qx, float qy, float centerG, float reachZ,
            byte zone, ushort allowedComponent)
        {
            if ((uint)c >= (uint)Width || (uint)r >= (uint)Height) return true;
            int idx = r * Width + c;
            bool walkableMatch = IsCellFlagTraversable(idx) && zones[idx] == zone
                && (allowedComponent == 0 || componentIds[idx] == allowedComponent);
            if (walkableMatch)
            {
                float localG = GroundHeight(qx, qy);
                if (localG > reachZ) return true;
                float cellG = cellHeights[idx];
                if (cellG > centerG + MaxStepHeight && cellG > reachZ)
                    return true;
                return false;
            }

            if (zone == ZoneArena && (zones[idx] == ZoneOutside || zones[idx] == zone)
                && (flags[idx] & NavTree) == 0 && jumpObstacleTops.Length > 0)
            {
                float top = jumpObstacleTops[idx];
                if (float.IsPositiveInfinity(top)) return true;
                if (float.IsNegativeInfinity(top))
                    return GroundHeight(qx, qy) > reachZ;
                return top > reachZ;
            }

            return true;
        }

        bool IsJumpCenterCellBlocked(Vector2 point, float feetHeight, float stepUp, byte zone, ushort allowedComponent)
        {
            CellOf(point.X, point.Y, out int c, out int r);
            if ((uint)c >= (uint)Width || (uint)r >= (uint)Height) return true;
            float centerG = GroundHeight(point.X, point.Y);
            float reachZ = feetHeight + MathF.Max(0f, stepUp) + 0.01f;
            return IsJumpCellBlocked(c, r, point.X, point.Y, centerG, reachZ, zone, allowedComponent);
        }

        float MeasureJumpBlockingPenetration(Vector2 point, float feetHeight, float stepUp,
            byte zone, ushort allowedComponent, out Vector2 pushOut)
        {
            pushOut = Vector2.Zero;
            int centerIdx = CellIndex(point.X, point.Y);
            if (centerIdx < 0) return WallMargin;

            float centerG = GroundHeight(point.X, point.Y);
            float reachZ = feetHeight + MathF.Max(0f, stepUp) + 0.01f;
            float hullRadius = WallMargin - 0.02f;
            float hullRadiusSq = hullRadius * hullRadius;
            float maxPen = 0f;
            float pushXPos = 0f, pushXNeg = 0f, pushYPos = 0f, pushYNeg = 0f;

            CellOf(point.X - hullRadius, point.Y - hullRadius, out int c0, out int r0);
            CellOf(point.X + hullRadius, point.Y + hullRadius, out int c1, out int r1);
            for (int r = r0; r <= r1; r++)
            for (int c = c0; c <= c1; c++)
            {
                float x0 = OriginX + c * Cell, y0 = OriginY + r * Cell;
                float qx = Math.Clamp(point.X, x0, x0 + Cell);
                float qy = Math.Clamp(point.Y, y0, y0 + Cell);
                float dx = point.X - qx, dy = point.Y - qy;
                float d2 = dx * dx + dy * dy;
                if (d2 >= hullRadiusSq) continue;
                if (!IsJumpCellBlocked(c, r, qx, qy, centerG, reachZ, zone, allowedComponent)) continue;

                float dist = MathF.Sqrt(d2);
                float pen = hullRadius - dist;
                if (pen > maxPen) maxPen = pen;

                float nx, ny;
                if (dist > 1e-4f)
                {
                    nx = dx / dist;
                    ny = dy / dist;
                }
                else
                {
                    float cx = x0 + Cell * 0.5f, cy = y0 + Cell * 0.5f;
                    float vx = point.X - cx, vy = point.Y - cy;
                    float vl = MathF.Sqrt(vx * vx + vy * vy);
                    if (vl > 1e-4f) { nx = vx / vl; ny = vy / vl; }
                    else { nx = 1f; ny = 0f; }
                }
                float mag = pen + 0.05f;
                float px = nx * mag, py = ny * mag;
                if (px > pushXPos) pushXPos = px;
                if (px < pushXNeg) pushXNeg = px;
                if (py > pushYPos) pushYPos = py;
                if (py < pushYNeg) pushYNeg = py;
            }

            pushOut = new Vector2(pushXPos + pushXNeg, pushYPos + pushYNeg);
            return maxPen;
        }

        public JumpSurfaceSample SampleJumpSupportAt(Vector2 point, float feetHeight, float stepUp,
            byte zone, ushort allowedComponent)
        {
            if (!IsLoaded) return new JumpSurfaceSample(0f, true, false);
            if (HasSnowZone && TryGetShiftedSnowOffsetX(point.X, point.Y, out float snowDx))
                return SampleJumpSupportAt(new Vector2(point.X + snowDx, point.Y), feetHeight, stepUp, zone, allowedComponent);
            int centerIdx = CellIndex(point.X, point.Y);
            if (centerIdx < 0 || zone == ZoneOutside) return default;

            float centerG = GroundHeight(point.X, point.Y);
            float reachZ = feetHeight + MathF.Max(0f, stepUp) + 0.01f;
            bool hasWalk = IsCellFlagTraversable(centerIdx) && zones[centerIdx] == zone
                && (allowedComponent == 0 || componentIds[centerIdx] == allowedComponent);

            bool hasProp = false;
            float bestPropZ = float.NegativeInfinity;
            if (zone == ZoneArena && jumpObstacleTops.Length > 0)
            {
                float footRadius = Cell * 0.16f;
                float footRadiusSq = footRadius * footRadius;
                CellOf(point.X - footRadius, point.Y - footRadius, out int fc0, out int fr0);
                CellOf(point.X + footRadius, point.Y + footRadius, out int fc1, out int fr1);
                for (int r = fr0; r <= fr1; r++)
                for (int c = fc0; c <= fc1; c++)
                {
                    if ((uint)c >= (uint)Width || (uint)r >= (uint)Height) continue;
                    float x0 = OriginX + c * Cell, y0 = OriginY + r * Cell;
                    float dx = point.X - Math.Clamp(point.X, x0, x0 + Cell);
                    float dy = point.Y - Math.Clamp(point.Y, y0, y0 + Cell);
                    if (dx * dx + dy * dy > footRadiusSq) continue;
                    int idx = r * Width + c;
                    if (IsCellFlagTraversable(idx)
                        || (zones[idx] != ZoneOutside && zones[idx] != zone)
                        || (flags[idx] & NavTree) != 0) continue;
                    float top = jumpObstacleTops[idx];
                    if (!float.IsFinite(top) || top > reachZ) continue;
                    float surfaceZ = MathF.Max(centerG, top);
                    if (surfaceZ > bestPropZ)
                    {
                        bestPropZ = surfaceZ;
                        hasProp = true;
                    }
                }
            }

            float supportZ = hasProp && (!hasWalk || bestPropZ > centerG + 0.5f) ? bestPropZ : centerG;
            return new JumpSurfaceSample(supportZ, hasWalk, hasProp);
        }
    }
}
