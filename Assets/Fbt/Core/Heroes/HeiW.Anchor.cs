using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiW
    {
        bool IsDirectObstacleTarget(Simulation sim, Vector2 point)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded) return false;
            return IsNearObstacleOrProp(nav, point, cellRing: 1, propRadius: 120f);
        }

        bool TryResolveAnchor(Simulation sim, Unit caster, CastTarget target, out Vector2 anchorXY, out float anchorZ)
        {
            anchorXY = default;
            anchorZ = 0f;
            if (caster == null || !Simulation.IsFinite(target.Point)) return false;

            if (target.IsVector && float.IsFinite(target.Angle))
            {
                float dist = Vector2.Distance(caster.Position, target.Point);
                if (dist > MaxRange + 85f || dist < MinRange * 0.45f)
                    return ResolveFallbackAnchor(sim, caster, target.Point, out anchorXY, out anchorZ);

                float groundZ = GroundAt(sim, target.Point);
                float clampedZ = Math.Clamp(target.Angle, groundZ + MinAnchorHeightAboveGround, groundZ + MaxAnchorHeightAboveGround);

                if (sim.Nav == null || !sim.Nav.IsLoaded
                    || IsNearObstacleOrProp(sim.Nav, target.Point, cellRing: 2, propRadius: 180f)
                    || clampedZ >= groundZ + 80f)
                {
                    anchorXY = target.Point;
                    anchorZ = clampedZ;
                    return true;
                }
            }

            return ResolveFallbackAnchor(sim, caster, target.Point, out anchorXY, out anchorZ);
        }

        public bool ResolveFallbackAnchor(Simulation sim, Unit caster, Vector2 groundPoint, out Vector2 anchorXY, out float anchorZ)
        {
            anchorXY = default;
            anchorZ = 0f;
            if (caster == null || !Simulation.IsFinite(groundPoint)) return false;

            var nav = sim?.Nav;
            float casterGround = GroundAt(sim, caster.Position);
            if (nav == null || !nav.IsLoaded)
            {
                if (!Simulation.TryDirection(caster.Position, groundPoint, out var dir, out double dist))
                    return false;
                float clamped = Math.Clamp((float)dist, MinRange, MaxRange);
                anchorXY = caster.Position + dir * clamped;
                anchorZ = casterGround + 420f;
                return true;
            }

            // 1. Check nearby street props right around the click.
            float bestPropDistSq = ObstacleSearchRadius * ObstacleSearchRadius;
            bool foundProp = false;
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var prop = props[i];
                float dToCaster = Vector2.Distance(caster.Position, prop.Position);
                if (dToCaster < MinRange * 0.5f || dToCaster > MaxRange) continue;
                float dClickSq = Vector2.DistanceSquared(groundPoint, prop.Position);
                if (dClickSq < bestPropDistSq)
                {
                    bestPropDistSq = dClickSq;
                    anchorXY = prop.Position;
                    anchorZ = prop.GroundZ + MathF.Max(160f, prop.Height);
                    foundProp = true;
                }
            }
            if (foundProp) return true;

            // 2. Check if clicked point (or immediate obstacle perimeter within search radius) is an obstacle cell.
            float clickDist = Vector2.Distance(caster.Position, groundPoint);
            if (clickDist >= MinRange * 0.5f && clickDist <= MaxRange)
            {
                if (TryFindNearestObstacleCell(nav, caster.Position, groundPoint, ObstacleSearchRadius, out var obsPt, out float obsZ))
                {
                    anchorXY = obsPt;
                    anchorZ = obsZ;
                    return true;
                }
            }

            return false;
        }

        bool TryFindNearestObstacleCell(MapNavGrid nav, Vector2 casterPos, Vector2 clickPt, float searchRadius, out Vector2 anchorXY, out float anchorZ)
        {
            anchorXY = default;
            anchorZ = 0f;
            float casterGround = nav.GroundHeight(casterPos.X, casterPos.Y);
            if (IsObstaclePoint(nav, clickPt))
            {
                anchorXY = clickPt;
                anchorZ = MathF.Max(casterGround + 320f, nav.GroundHeight(clickPt.X, clickPt.Y) + 280f);
                return true;
            }

            int rings = Math.Max(1, (int)MathF.Ceiling(searchRadius / nav.Cell));
            nav.CellOf(clickPt.X, clickPt.Y, out int c0, out int r0);
            float bestSq = searchRadius * searchRadius;
            bool found = false;
            for (int dr = -rings; dr <= rings; dr++)
            {
                for (int dc = -rings; dc <= rings; dc++)
                {
                    int c = c0 + dc, r = r0 + dr;
                    if (c < 0 || r < 0 || c >= nav.Width || r >= nav.Height) continue;
                    int idx = r * nav.Width + c;
                    if (!IsObstacleCellFlag(nav, idx)) continue;
                    var center = nav.CellCenter(c, r);
                    float dCaster = Vector2.Distance(casterPos, center);
                    if (dCaster < MinRange * 0.5f || dCaster > MaxRange) continue;
                    float dSq = Vector2.DistanceSquared(clickPt, center);
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        anchorXY = center;
                        anchorZ = MathF.Max(casterGround + 320f, nav.GroundHeight(center.X, center.Y) + 280f);
                        found = true;
                    }
                }
            }
            return found;
        }

        static bool IsObstacleCellFlag(MapNavGrid nav, int idx)
        {
            byte fl = nav.Flags[idx];
            return (fl & MapNavGrid.NavWalkable) == 0 || (fl & MapNavGrid.NavTree) != 0 || (fl & MapNavGrid.NavSightBlocked) != 0;
        }

        static bool IsObstaclePoint(MapNavGrid nav, Vector2 pt)
        {
            int idx = nav.CellIndex(pt.X, pt.Y);
            return idx >= 0 && IsObstacleCellFlag(nav, idx);
        }

        static bool IsNearObstacleOrProp(MapNavGrid nav, Vector2 pt, int cellRing, float propRadius)
        {
            if (IsObstaclePoint(nav, pt)) return true;
            nav.CellOf(pt.X, pt.Y, out int c0, out int r0);
            for (int dr = -cellRing; dr <= cellRing; dr++)
            {
                for (int dc = -cellRing; dc <= cellRing; dc++)
                {
                    int c = c0 + dc, r = r0 + dr;
                    if (c < 0 || r < 0 || c >= nav.Width || r >= nav.Height) continue;
                    if (IsObstacleCellFlag(nav, r * nav.Width + c)) return true;
                }
            }
            float propSq = propRadius * propRadius;
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
                if (Vector2.DistanceSquared(pt, props[i].Position) <= propSq) return true;
            return false;
        }

        static float GroundAt(Simulation sim, Vector2 pos) =>
            sim?.Nav != null && sim.Nav.IsLoaded ? sim.Nav.GroundHeight(pos.X, pos.Y) : 0f;

        byte ResolveZone(Simulation sim, Vector2 pos)
        {
            if (StartZone != MapNavGrid.ZoneOutside) return StartZone;
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            return z != MapNavGrid.ZoneOutside ? z : MapNavGrid.ZoneArena;
        }

        bool IsOutsideZoneBounds(Simulation sim, Vector2 pt, byte zone)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return false;
            if (!sim.Nav.TryGetZoneWalkBounds(zone, out var min, out var max))
                return false;
            return pt.X < min.X || pt.X > max.X || pt.Y < min.Y || pt.Y > max.Y;
        }

        Vector2 ClampInsideZone(Simulation sim, Vector2 from, Vector2 desired)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return desired;
            byte zone = ResolveZone(sim, from);
            if (!sim.Nav.TryGetZoneWalkBounds(zone, out var min, out var max))
                return desired;
            return new Vector2(
                Math.Clamp(desired.X, min.X, max.X),
                Math.Clamp(desired.Y, min.Y, max.Y));
        }

        Vector2 SlideGroundPosition(Simulation sim, Vector2 from, Vector2 delta)
        {
            Vector2 desired = from + delta;
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return desired;
            if (sim.Nav.IsWalkablePoint(desired.X, desired.Y)) return desired;
            var candX = new Vector2(desired.X, from.Y);
            if (sim.Nav.IsWalkablePoint(candX.X, candX.Y)) return candX;
            var candY = new Vector2(from.X, desired.Y);
            if (sim.Nav.IsWalkablePoint(candY.X, candY.Y)) return candY;
            return from;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)State);
            w.Write((byte)Math.Clamp(Charges, 0, byte.MaxValue));
            w.Write(ChargeRestoreRemaining);
            if (State == HeiGrappleState.Idle) return;
            w.Write(AnchorXY.X);
            w.Write(AnchorXY.Y);
            w.Write(AnchorZ);
            w.Write(VelXY.X);
            w.Write(VelXY.Y);
            w.Write(VelZ);
            w.Write(CurZ);
            w.Write(WireTension);
            w.Write(PhaseTime);
            w.Write(ActiveShootDuration);
            w.Write(StartZone);
            w.Write(StartComponent);
            byte flags = (byte)(
                (fromAirChainShoot ? 1 : 0)
                | (hasPostLandMove ? 2 : 0)
                | (hasGlideSteer ? 4 : 0)
                | (hasApproachedAnchor ? 8 : 0));
            w.Write(flags);
            w.Write(reverseWhipSign);
            w.Write(preCastVelXY.X);
            w.Write(preCastVelXY.Y);
            if (hasPostLandMove)
            {
                w.Write(postLandMovePoint.X);
                w.Write(postLandMovePoint.Y);
            }
            if (hasGlideSteer)
            {
                w.Write(glideSteerPoint.X);
                w.Write(glideSteerPoint.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            State = (HeiGrappleState)r.ReadByte();
            Charges = Math.Clamp((int)r.ReadByte(), 0, MaxCharges);
            ChargeRestoreRemaining = MathF.Max(0f, r.ReadSingle());
            if (State == HeiGrappleState.Idle)
            {
                ResetTransientFields();
                return;
            }
            AnchorXY = new Vector2(r.ReadSingle(), r.ReadSingle());
            AnchorZ = r.ReadSingle();
            VelXY = new Vector2(r.ReadSingle(), r.ReadSingle());
            VelZ = r.ReadSingle();
            CurZ = r.ReadSingle();
            WireTension = r.ReadSingle();
            PhaseTime = r.ReadSingle();
            ActiveShootDuration = r.ReadSingle();
            StartZone = r.ReadByte();
            StartComponent = r.ReadUInt16();
            byte flags = r.ReadByte();
            fromAirChainShoot = (flags & 1) != 0;
            hasPostLandMove = (flags & 2) != 0;
            hasGlideSteer = (flags & 4) != 0;
            hasApproachedAnchor = (flags & 8) != 0;
            reverseWhipSign = r.ReadSByte();
            preCastVelXY = new Vector2(r.ReadSingle(), r.ReadSingle());
            postLandMovePoint = hasPostLandMove ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default;
            glideSteerPoint = hasGlideSteer ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default;
        }

        internal override void ResetSnapshotState()
        {
            State = HeiGrappleState.Idle;
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            ResetTransientFields();
        }

        void ResetTransientFields()
        {
            AnchorXY = default;
            AnchorZ = 0f;
            VelXY = default;
            VelZ = 0f;
            CurZ = 0f;
            WireTension = 0f;
            PhaseTime = 0f;
            ActiveShootDuration = 0f;
            StartZone = 0;
            StartComponent = 0;
            fromAirChainShoot = false;
            hasApproachedAnchor = false;
            reverseWhipSign = 0;
            hasGlideSteer = false;
            glideSteerPoint = default;
            hasPostLandMove = false;
            postLandMovePoint = default;
            preCastVelXY = default;
        }
    }
}
