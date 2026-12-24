using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiW
    {
        public int AnchorUnitId { get; internal set; } = -1;

        public bool CanGrappleUnits(Unit caster) => HeiTalents.HasSkyReaper(caster);

        public bool ResolveUnitAnchor(Simulation sim, Unit caster, Vector2 groundPoint, int hoveredUnitId,
            out int targetUnitId, out Vector2 anchorXY, out float anchorZ)
        {
            targetUnitId = -1;
            anchorXY = default;
            anchorZ = 0f;
            if (sim == null || caster == null || !HeiTalents.HasSkyReaper(caster))
                return false;

            Unit picked = null;
            if (hoveredUnitId >= 0)
            {
                var hovered = sim.GetUnit(hoveredUnitId);
                if (IsValidUnitAnchor(sim, caster, hovered))
                    picked = hovered;
            }

            if (picked == null && Simulation.IsFinite(groundPoint))
            {
                float bestSq = 150f * 150f;
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsValidUnitAnchor(sim, caster, u)) continue;
                    float dSq = Vector2.DistanceSquared(groundPoint, u.Position);
                    if (dSq <= bestSq)
                    {
                        bestSq = dSq;
                        picked = u;
                    }
                }
            }

            if (picked == null) return false;
            targetUnitId = picked.Id;
            anchorXY = picked.Position;
            anchorZ = GroundAt(sim, anchorXY) + sim.UnitHeight(picked) + 105f;
            return true;
        }

        static bool IsSupportedAnchorUnitKind(Unit caster, Unit u) =>
            caster.IsAlly(u)
                ? u.Kind == UnitKind.Hero
                : (u.Kind == UnitKind.Hero
                    || (u.Kind == UnitKind.Master && (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand)));

        bool IsValidUnitAnchor(Simulation sim, Unit caster, Unit u, float minRangeMult = 0.45f, float maxRangeBonus = 0f)
        {
            if (caster == null || u == null || u == caster || !u.IsAlive || u.IsHiddenFromMap) return false;
            if (!IsSupportedAnchorUnitKind(caster, u)) return false;
            bool isEnemy = sim != null ? sim.AreHostile(caster, u) : caster.IsHostile(u);
            if (isEnemy)
            {
                if (!u.IsTargetable || u.IsProtected || u.IsComboProtected) return false;
                if (sim != null && (!sim.IsVisibleTo(u, caster) || sim.IsCamouflagedFrom(u, caster))) return false;
            }
            float dist = Vector2.Distance(caster.Position, u.Position);
            float minDist = isEnemy && !IsAirComboTargetOnCooldown(u.Id) ? 0f : MinRange * minRangeMult;
            return dist >= minDist && dist <= MaxRange + maxRangeBonus;
        }

        bool RefreshUnitAnchor(Simulation sim, Unit caster)
        {
            if (AnchorUnitId < 0) return true;
            var target = sim?.GetUnit(AnchorUnitId);
            float maxFollowDist = MaxRange * 1.75f;
            if (target != null && target.IsAlive && !target.IsHiddenFromMap
                && IsSupportedAnchorUnitKind(caster, target)
                && Vector2.DistanceSquared(caster.Position, target.Position) <= maxFollowDist * maxFollowDist)
            {
                AnchorXY = target.Position;
                AnchorZ = GroundAt(sim, AnchorXY) + sim.UnitHeight(target) + 105f;
                return true;
            }
            AnchorUnitId = -1;
            return false;
        }

        public int GetPriorityAirAnchors(Simulation sim, Unit caster, Span<Vector3> anchors)
        {
            if (sim == null || caster == null || anchors.Length == 0)
                return 0;
            var daggers = HeiDaggerNetwork.Of(caster)?.Daggers;
            if (daggers == null || daggers.Count == 0)
                return 0;

            float minDist = MinRange * 0.35f;
            float maxDist = MaxRange + 85f;
            int count = 0;
            for (int i = 0; i < daggers.Count && count < anchors.Length; i++)
            {
                var d = daggers[i];
                if (!d.IsAirborneAnchor) continue;
                Vector2 pos = d.LaunchDuration > 1e-4f ? d.LaunchEnd : d.Position;
                float dist = Vector2.Distance(caster.Position, pos);
                if (dist < minDist || dist > maxDist) continue;
                float worldZ = GroundAt(sim, pos) + MathF.Max(d.Height, HeiTalents.DaggerAirHoverHeight);
                anchors[count++] = new Vector3(pos.X, pos.Y, worldZ);
            }
            return count;
        }

        bool HasAnyAirDaggerAnchor(Simulation sim, Unit caster)
        {
            Span<Vector3> a = stackalloc Vector3[4];
            return GetPriorityAirAnchors(sim, caster, a) > 0;
        }

        bool HasChargeOrFreeAirDagger(Simulation sim, Unit caster) =>
            Charges > 0 || HasUnlimitedCharges(sim, caster) || HasAnyAirDaggerAnchor(sim, caster);

        public bool OnlyPriorityAirAnchors(Simulation sim, Unit caster) =>
            Charges <= 0 && !HasUnlimitedCharges(sim, caster)
            && State != HeiGrappleState.Pulling && State != HeiGrappleState.Shooting;

        void CompleteWireChargeSpend(Simulation sim, Unit caster, bool isAirDaggerAnchor)
        {
            if (isAirDaggerAnchor)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            else
                SpendCharge(sim, caster);
        }

        void SpendCharge(Simulation sim, Unit caster)
        {
            int cap = EffectiveMaxCharges(caster);
            lastMaxCharges = cap;
            if (HasUnlimitedCharges(sim, caster))
            {
                Charges = cap;
                ChargeRestoreRemaining = 0f;
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return;
            }
            if (Charges > 0) Charges--;
            float restoreTotal = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = restoreTotal;
            if (Charges < cap && ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = restoreTotal;
            CooldownRemaining = EffectiveCooldown(caster);
        }

        bool ResolveAirDaggerAnchor(Simulation sim, Unit caster, Vector2 groundPoint, out Vector2 anchorXY, out float anchorZ, float snapRadius = 225f)
        {
            anchorXY = default;
            anchorZ = 0f;
            if (sim == null || caster == null || !Simulation.IsFinite(groundPoint))
                return false;

            Span<Vector3> airAnchors = stackalloc Vector3[16];
            int count = GetPriorityAirAnchors(sim, caster, airAnchors);
            if (count == 0)
                return false;

            float bestSq = snapRadius * snapRadius;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var a = airAnchors[i];
                var xy = new Vector2(a.X, a.Y);
                float dSq = Vector2.DistanceSquared(groundPoint, xy);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    anchorXY = xy;
                    anchorZ = a.Z;
                    found = true;
                }
            }
            return found;
        }

        bool IsDirectObstacleTarget(Simulation sim, Vector2 point)
        {
            if (sim != null && Simulation.IsFinite(point))
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u != null && HeiW.Of(u) == this)
                    {
                        if (ResolveAirDaggerAnchor(sim, u, point, out _, out _))
                            return true;
                        break;
                    }
                }
            }
            var nav = sim?.Nav;
            if ((nav == null || !nav.IsLoaded) && (sim == null || sim.DynamicProps.Count == 0))
                return false;
            return IsNearObstacleOrProp(sim, nav, point, cellRing: 1, propRadius: 120f);
        }

        bool TryResolveAnchor(Simulation sim, Unit caster, CastTarget target, out Vector2 anchorXY, out float anchorZ, out int anchorUnitId) =>
            TryResolveAnchor(sim, caster, target, out anchorXY, out anchorZ, out anchorUnitId, out _);

        bool TryResolveAnchor(Simulation sim, Unit caster, CastTarget target, out Vector2 anchorXY, out float anchorZ, out int anchorUnitId, out bool isAirDaggerAnchor)
        {
            anchorXY = default;
            anchorZ = 0f;
            anchorUnitId = -1;
            isAirDaggerAnchor = false;
            if (caster == null) return false;

            bool onlyAirDaggers = OnlyPriorityAirAnchors(sim, caster);
            bool wantsUnit = !onlyAirDaggers && target.Unit != null && HeiTalents.HasSkyReaper(caster)
                && IsValidUnitAnchor(sim, caster, target.Unit, minRangeMult: 0.40f, maxRangeBonus: 85f);

            if (!wantsUnit && Simulation.IsFinite(target.Point)
                && ResolveAirDaggerAnchor(sim, caster, target.Point, out var airXY, out float airZ, snapRadius: target.IsVector ? 125f : 225f)
                && (!target.IsVector || !float.IsFinite(target.Angle)
                    || MathF.Abs(target.Angle - airZ) <= 135f
                    || Vector2.DistanceSquared(target.Point, airXY) <= 95f * 95f))
            {
                anchorXY = airXY;
                anchorZ = airZ;
                isAirDaggerAnchor = true;
                return true;
            }

            if (onlyAirDaggers) return false;

            if (wantsUnit)
            {
                anchorUnitId = target.Unit.Id;
                anchorXY = target.Unit.Position;
                anchorZ = GroundAt(sim, anchorXY) + sim.UnitHeight(target.Unit) + 105f;
                return true;
            }

            if (!Simulation.IsFinite(target.Point)) return false;

            if (target.IsVector && float.IsFinite(target.Angle))
            {
                float dist = Vector2.Distance(caster.Position, target.Point);
                if (dist > MaxRange + 85f || dist < MinRange * 0.45f)
                {
                    if (ResolveAirDaggerAnchor(sim, caster, target.Point, out anchorXY, out anchorZ))
                    {
                        isAirDaggerAnchor = true;
                        return true;
                    }
                    if (ResolveFallbackAnchor(sim, caster, target.Point, out anchorXY, out anchorZ))
                        return true;
                    return HeiTalents.HasSkyReaper(caster)
                        && ResolveUnitAnchor(sim, caster, target.Point, hoveredUnitId: -1, out anchorUnitId, out anchorXY, out anchorZ);
                }

                float groundZ = GroundAt(sim, target.Point);
                float clampedZ = Math.Clamp(target.Angle, groundZ + MinAnchorHeightAboveGround, groundZ + MaxAnchorHeightAboveGround);

                if (sim.Nav == null || !sim.Nav.IsLoaded
                    || IsNearObstacleOrProp(sim, sim.Nav, target.Point, cellRing: 2, propRadius: 180f)
                    || clampedZ >= groundZ + 80f)
                {
                    anchorXY = target.Point;
                    anchorZ = clampedZ;
                    return true;
                }
            }

            if (ResolveAirDaggerAnchor(sim, caster, target.Point, out anchorXY, out anchorZ))
            {
                isAirDaggerAnchor = true;
                return true;
            }
            if (ResolveFallbackAnchor(sim, caster, target.Point, out anchorXY, out anchorZ))
                return true;
            return HeiTalents.HasSkyReaper(caster)
                && ResolveUnitAnchor(sim, caster, target.Point, hoveredUnitId: -1, out anchorUnitId, out anchorXY, out anchorZ);
        }

        public bool ResolveFallbackAnchor(Simulation sim, Unit caster, Vector2 groundPoint, out Vector2 anchorXY, out float anchorZ)
        {
            anchorXY = default;
            anchorZ = 0f;
            if (caster == null || !Simulation.IsFinite(groundPoint)) return false;

            if (ResolveAirDaggerAnchor(sim, caster, groundPoint, out anchorXY, out anchorZ))
                return true;
            if (OnlyPriorityAirAnchors(sim, caster))
                return false;

            var nav = sim?.Nav;
            float casterGround = GroundAt(sim, caster.Position);
            float searchSq = ObstacleSearchRadius * ObstacleSearchRadius;
            float minCasterDist = MinRange * 0.5f;

            bool hasBest = false;
            Vector2 bestXY = default;
            float bestZ = float.NegativeInfinity;
            float bestClickDistSq = float.PositiveInfinity;
            int bestStaticIndex = int.MaxValue;

            void ConsiderCandidate(Vector2 candXY, float candZ, float candClickDistSq, int staticIndex = -1)
            {
                if (!hasBest
                    || candZ > bestZ + 1e-2f
                    || (MathF.Abs(candZ - bestZ) <= 1e-2f
                        && (candClickDistSq < bestClickDistSq
                            || (candClickDistSq == bestClickDistSq && staticIndex >= 0 && staticIndex < bestStaticIndex))))
                {
                    hasBest = true;
                    bestXY = candXY;
                    bestZ = candZ;
                    bestClickDistSq = candClickDistSq;
                    bestStaticIndex = staticIndex;
                }
            }

            // 1. Evaluate all dynamic street props within ObstacleSearchRadius.
            if (sim != null)
            {
                var dynProps = sim.DynamicProps;
                for (int i = 0; i < dynProps.Count; i++)
                {
                    var dp = dynProps[i];
                    if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                    float dToCaster = Vector2.Distance(caster.Position, dp.Position);
                    if (dToCaster < minCasterDist || dToCaster > MaxRange) continue;
                    float dClickSq = Vector2.DistanceSquared(groundPoint, dp.Position);
                    if (dClickSq > searchSq) continue;
                    float h = nav != null && nav.IsLoaded && dp.Id >= 0 && dp.Id < nav.PropCount
                        ? nav.Props[dp.Id].Height
                        : MapPropDef.DefaultHeight(dp.Kind);
                    float z = GroundAt(sim, dp.Position) + dp.CurrentHeight + MathF.Max(MinAnchorHeightAboveGround, h);
                    ConsiderCandidate(dp.Position, z, dClickSq);
                }
            }

            if (nav == null || !nav.IsLoaded)
            {
                if (hasBest)
                {
                    anchorXY = bestXY;
                    anchorZ = bestZ;
                    return true;
                }
                if (!Simulation.TryDirection(caster.Position, groundPoint, out var dir, out double dist))
                    return false;
                float clamped = Math.Clamp((float)dist, MinRange, MaxRange);
                anchorXY = caster.Position + dir * clamped;
                anchorZ = casterGround + 420f;
                return true;
            }

            // 2. Evaluate all static street props within ObstacleSearchRadius.
            if (nav.PropCount > 0)
            {
                bool allowClutter = sim == null || sim.HasInteractivePropBatter();
                var props = nav.Props;
                foreach (int i in nav.QueryPropsInRadius(groundPoint, ObstacleSearchRadius))
                {
                    var prop = props[i];
                    float dClickSq = Vector2.DistanceSquared(groundPoint, prop.Position);
                    if (dClickSq > searchSq) continue;
                    float dToCaster = Vector2.Distance(caster.Position, prop.Position);
                    if (dToCaster < minCasterDist || dToCaster > MaxRange) continue;
                    if (MapPropDef.IsProceduralClutterKind(prop.Kind) && !allowClutter) continue;
                    if (sim != null && sim.FindDynamicProp(prop.Id) != null) continue;
                    float z = prop.GroundZ + MathF.Max(MinAnchorHeightAboveGround, prop.Height);
                    ConsiderCandidate(prop.Position, z, dClickSq, i);
                }
            }

            // 3. Evaluate all obstacle / building cells within ObstacleSearchRadius and pick the highest elevation overall.
            float clickDist = Vector2.Distance(caster.Position, groundPoint);
            if (clickDist <= MaxRange + ObstacleSearchRadius)
            {
                if (clickDist >= minCasterDist && clickDist <= MaxRange && IsObstaclePoint(nav, groundPoint))
                {
                    float obsZ = MathF.Max(casterGround + 320f, nav.GroundHeight(groundPoint.X, groundPoint.Y) + 280f);
                    ConsiderCandidate(groundPoint, obsZ, 0f);
                }

                int rings = Math.Max(1, (int)MathF.Ceiling(ObstacleSearchRadius / nav.Cell));
                nav.CellOf(groundPoint.X, groundPoint.Y, out int c0, out int r0);
                for (int dr = -rings; dr <= rings; dr++)
                {
                    for (int dc = -rings; dc <= rings; dc++)
                    {
                        int c = c0 + dc, r = r0 + dr;
                        if (c < 0 || r < 0 || c >= nav.Width || r >= nav.Height) continue;
                        int idx = r * nav.Width + c;
                        if (!IsObstacleCellFlag(nav, idx)) continue;
                        var center = nav.CellCenter(c, r);
                        float dCaster = Vector2.Distance(caster.Position, center);
                        if (dCaster < minCasterDist || dCaster > MaxRange) continue;
                        float dSq = Vector2.DistanceSquared(groundPoint, center);
                        if (dSq > searchSq) continue;
                        float obsZ = MathF.Max(casterGround + 320f, nav.GroundHeight(center.X, center.Y) + 280f);
                        ConsiderCandidate(center, obsZ, dSq);
                    }
                }
            }

            if (!hasBest) return false;
            anchorXY = bestXY;
            anchorZ = bestZ;
            return true;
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

        static bool IsNearObstacleOrProp(Simulation sim, MapNavGrid nav, Vector2 pt, int cellRing, float propRadius)
        {
            if (sim != null)
            {
                var dynProps = sim.DynamicProps;
                for (int i = 0; i < dynProps.Count; i++)
                {
                    var dp = dynProps[i];
                    if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                    float r = MathF.Max(propRadius, dp.Radius + 60f);
                    if (Vector2.DistanceSquared(pt, dp.Position) <= r * r) return true;
                }
            }
            if (nav == null || !nav.IsLoaded) return false;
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
            if (nav.PropCount > 0)
            {
                float propSq = propRadius * propRadius;
                bool allowClutter = sim == null || sim.HasInteractivePropBatter();
                var props = nav.Props;
                foreach (int i in nav.QueryPropsInRadius(pt, propRadius))
                {
                    var p = props[i];
                    if (Vector2.DistanceSquared(pt, p.Position) > propSq) continue;
                    if (MapPropDef.IsProceduralClutterKind(p.Kind) && !allowClutter) continue;
                    if (sim != null && sim.FindDynamicProp(p.Id) != null) continue;
                    return true;
                }
            }
            return false;
        }

        static Vector2 RotateDirectionToward(Vector2 current, Vector2 target, float maxRadians)
        {
            float dot = Math.Clamp(Vector2.Dot(current, target), -1f, 1f);
            float cross = current.X * target.Y - current.Y * target.X;
            float angle = MathF.Atan2(cross, dot);
            if (MathF.Abs(angle) <= maxRadians)
                return target;
            float step = angle >= 0f ? maxRadians : -maxRadians;
            float cos = MathF.Cos(step);
            float sin = MathF.Sin(step);
            return Vector2.Normalize(new Vector2(current.X * cos - current.Y * sin, current.X * sin + current.Y * cos));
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
            if (zone == MapNavGrid.ZoneSnow)
            {
                int slot = MapNavGrid.SnowArenaSlotOf(pt.X, pt.Y);
                if (slot > 0)
                {
                    float shift = MapNavGrid.SnowSlotOffsetX(slot);
                    min.X -= shift;
                    max.X -= shift;
                }
            }
            return pt.X < min.X || pt.X > max.X || pt.Y < min.Y || pt.Y > max.Y;
        }

        Vector2 StepHorizontalMove(Simulation sim, Unit caster, Vector2 from, Vector2 desired, out bool hitMansionWall)
        {
            hitMansionWall = false;
            Vector2 next = ClampInsideZone(sim, from, desired);
            if (sim != null && sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.TraceDashSegment(from, next, out var wallSafe))
            {
                hitMansionWall = true;
                return wallSafe;
            }
            return next;
        }

        Vector2 ClampInsideZone(Simulation sim, Vector2 from, Vector2 desired)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return desired;
            byte zone = ResolveZone(sim, from);
            if (!sim.Nav.TryGetZoneWalkBounds(zone, out var min, out var max))
                return desired;
            if (zone == MapNavGrid.ZoneSnow)
            {
                int slot = MapNavGrid.SnowArenaSlotOf(from.X, from.Y);
                if (slot > 0)
                {
                    float shift = MapNavGrid.SnowSlotOffsetX(slot);
                    min.X -= shift;
                    max.X -= shift;
                }
            }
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
            bool hasThrown = ThrownUnitId >= 0;
            w.Write(hasThrown);
            if (hasThrown)
            {
                w.Write(ThrownUnitId);
                w.Write(ThrownDir.X);
                w.Write(ThrownDir.Y);
                w.Write(ThrownExpectedEnd.X);
                w.Write(ThrownExpectedEnd.Y);
                w.Write(ThrownRemaining);
                w.Write(ThrownStartHeight);
                w.Write(ThrownHitMask);
                byte thrownFlags = (byte)((ThrownHitWall ? 1 : 0) | (ThrownFromGround ? 2 : 0));
                w.Write(thrownFlags);
            }
            int cdCount = Math.Min(airComboTargetCooldowns.Count, 64);
            w.Write((byte)cdCount);
            for (int i = 0; i < cdCount; i++)
            {
                w.Write(airComboTargetCooldowns[i].UnitId);
                w.Write(airComboTargetCooldowns[i].Remaining);
            }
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
            bool hasTow = IsTowing;
            bool hasStopTap = stopTapRemaining > 0f;
            bool hasAnchorUnit = AnchorUnitId >= 0;
            bool hasAirCombo = AirComboTargetId >= 0 || IsAirComboActive;
            bool hasTowSpin = TowSpinActive;
            ushort flags = (ushort)(
                (fromAirChainShoot ? 1 : 0)
                | (hasPostLandMove ? 2 : 0)
                | (hasGlideSteer ? 4 : 0)
                | (hasApproachedAnchor ? 8 : 0)
                | (hasBitten ? 16 : 0)
                | (hasTow ? 32 : 0)
                | (hasStopTap ? 64 : 0)
                | (hasAnchorUnit ? 128 : 0)
                | (AirComboUsedThisFlight ? 256 : 0)
                | (hasAirCombo ? 512 : 0)
                | (hasTowSpin ? 1024 : 0)
                | (isGroundPull ? 2048 : 0)
                | (AirTDropActive ? 4096 : 0));
            w.Write(flags);
            w.Write(reverseWhipSign);
            w.Write(preCastVelXY.X);
            w.Write(preCastVelXY.Y);
            if (hasStopTap)
                w.Write(stopTapRemaining);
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
            if (hasTow)
            {
                w.Write(TowTargetId);
                w.Write(TowPropId);
                w.Write(TowLength);
                w.Write(TowZ);
                w.Write(TowVelXY.X);
                w.Write(TowVelXY.Y);
                w.Write(TowStartZone);
                w.Write(TowStartComponent);
            }
            if (hasTowSpin)
            {
                w.Write(TowSpinElapsed);
                w.Write(TowSpinDuration);
                w.Write(TowSpinStartAngle);
                w.Write(TowSpinTotalArc);
                w.Write(TowSpinStartRadius);
                w.Write(TowSpinAngle);
                w.Write(TowSpinSign);
                w.Write(TowSpinAimDir.X);
                w.Write(TowSpinAimDir.Y);
                w.Write(TowSpinAimPoint.X);
                w.Write(TowSpinAimPoint.Y);
                w.Write(TowSpinReelElapsed);
                w.Write(TowSpinReelDuration);
                w.Write(TowSpinReelStartPos.X);
                w.Write(TowSpinReelStartPos.Y);
                w.Write(TowSpinFromGround);
                w.Write(TowSpinHitWall);
            }
            if (hasAnchorUnit)
                w.Write(AnchorUnitId);
            if (hasAirCombo)
            {
                w.Write(AirComboTargetId);
                w.Write(AirComboTargetXY.X);
                w.Write(AirComboTargetXY.Y);
                w.Write(AirComboTargetZ);
                w.Write(AirComboCarryDir.X);
                w.Write(AirComboCarryDir.Y);
                w.Write(AirComboStartZ);
                w.Write((byte)Math.Clamp(AirComboSlashesDone, 0, byte.MaxValue));
                w.Write(AirComboSlashTimer);
            }
            byte daggerCount = (byte)Math.Clamp(DaggerDiveCount, 0, 12);
            w.Write(daggerCount);
            if (daggerCount > 0)
            {
                w.Write(DaggerDiveWaitRemaining);
                w.Write(DaggerDiveCenter.X);
                w.Write(DaggerDiveCenter.Y);
                w.Write((byte)Math.Clamp(DaggerVolleyThrown, 0, 12));
                w.Write(DaggerVolleyNextIn);
                w.Write(DaggerVolleyBaseAngle);
            }
            if (AirTDropActive)
                w.Write(AirTDropWindupRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawState = r.ReadByte();
            if (rawState > (byte)HeiGrappleState.StunFall)
                throw new InvalidDataException("Bad HeiW state.");
            State = (HeiGrappleState)rawState;
            int maxAllowedCharges = MaxCharges + HeiTalents.ExtraWireBonusWCharges + HeiTalents.SkyReaperBonusWCharges + HeiCombo.BlackoutBonusWCharges + 4;
            int rawCharges = r.ReadByte();
            if (rawCharges > maxAllowedCharges)
                throw new InvalidDataException("Bad HeiW charges.");
            Charges = rawCharges;
            lastMaxCharges = EffectiveMaxCharges(caster);
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
            ChargeRestoreRemaining = r.ReadSingle();
            if (!(ChargeRestoreRemaining >= 0f && ChargeRestoreRemaining <= 60f))
                throw new InvalidDataException("Bad HeiW charge restore.");
            bool hasThrown = r.ReadBoolean();
            if (hasThrown)
            {
                ThrownUnitId = r.ReadInt32();
                ThrownDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                ThrownExpectedEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
                ThrownRemaining = r.ReadSingle();
                ThrownStartHeight = r.ReadSingle();
                ThrownHitMask = r.ReadUInt64();
                byte thrownFlags = r.ReadByte();
                if ((thrownFlags & ~0x03) != 0)
                    throw new InvalidDataException("Bad HeiW thrown flags.");
                ThrownHitWall = (thrownFlags & 1) != 0;
                ThrownFromGround = (thrownFlags & 2) != 0;
                if (ThrownUnitId < 0 || (sim != null && sim.GetUnit(ThrownUnitId) == null)
                    || !Simulation.IsFinite(ThrownDir) || !Simulation.IsFinite(ThrownExpectedEnd)
                    || !(ThrownRemaining >= -1f && ThrownRemaining <= 10f)
                    || !(ThrownStartHeight >= 0f && ThrownStartHeight <= 3000f))
                    throw new InvalidDataException("Bad HeiW thrown state.");
            }
            else
            {
                ClearThrownFields();
            }
            int cdCount = r.ReadByte();
            if (cdCount > 64)
                throw new InvalidDataException("Bad HeiW air combo target cooldown count.");
            airComboTargetCooldowns.Clear();
            for (int i = 0; i < cdCount; i++)
            {
                int uid = r.ReadInt32();
                float rem = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(rem) || rem < 0f || rem > 30f)
                    throw new InvalidDataException("Bad HeiW air combo target cooldown entry.");
                airComboTargetCooldowns.Add(new AirComboTargetCooldown { UnitId = uid, Remaining = rem });
            }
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
            ushort flags = r.ReadUInt16();
            if ((flags & ~0x1FFF) != 0)
                throw new InvalidDataException("Bad HeiW flags.");
            fromAirChainShoot = (flags & 1) != 0;
            hasPostLandMove = (flags & 2) != 0;
            hasGlideSteer = (flags & 4) != 0;
            hasApproachedAnchor = (flags & 8) != 0;
            hasBitten = (flags & 16) != 0;
            bool hasTow = (flags & 32) != 0;
            bool hasStopTap = (flags & 64) != 0;
            bool hasAnchorUnit = (flags & 128) != 0;
            AirComboUsedThisFlight = (flags & 256) != 0;
            bool hasAirCombo = (flags & 512) != 0;
            bool hasTowSpin = (flags & 1024) != 0;
            isGroundPull = (flags & 2048) != 0;
            AirTDropActive = (flags & 4096) != 0;
            reverseWhipSign = r.ReadSByte();
            preCastVelXY = new Vector2(r.ReadSingle(), r.ReadSingle());
            stopTapRemaining = hasStopTap ? r.ReadSingle() : 0f;
            postLandMovePoint = hasPostLandMove ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default;
            glideSteerPoint = hasGlideSteer ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default;

            if (!Simulation.IsFinite(AnchorXY) || !float.IsFinite(AnchorZ)
                || !Simulation.IsFinite(VelXY) || !float.IsFinite(VelZ) || !float.IsFinite(CurZ)
                || !(WireTension >= 0f && WireTension <= 2f)
                || !(PhaseTime >= 0f && PhaseTime <= 60f)
                || !(ActiveShootDuration >= 0f && ActiveShootDuration <= 10f)
                || StartZone > MapNavGrid.MaxZoneId
                || reverseWhipSign < -1 || reverseWhipSign > 1
                || !Simulation.IsFinite(preCastVelXY)
                || !(stopTapRemaining >= 0f && stopTapRemaining <= 10f)
                || !Simulation.IsFinite(postLandMovePoint)
                || !Simulation.IsFinite(glideSteerPoint))
                throw new InvalidDataException("Bad HeiW physics state.");

            if (hasTow)
            {
                TowTargetId = r.ReadInt32();
                TowPropId = r.ReadInt32();
                TowLength = r.ReadSingle();
                TowZ = r.ReadSingle();
                TowVelXY = new Vector2(r.ReadSingle(), r.ReadSingle());
                TowStartZone = r.ReadByte();
                TowStartComponent = r.ReadUInt16();
                if (TowTargetId < -1 || TowPropId < -1 || (TowTargetId < 0 && TowPropId < 0)
                    || (TowTargetId >= 0 && sim != null && sim.GetUnit(TowTargetId) == null)
                    || !(TowLength >= 0f && TowLength <= 10000f)
                    || !float.IsFinite(TowZ) || !Simulation.IsFinite(TowVelXY)
                    || TowStartZone > MapNavGrid.MaxZoneId)
                    throw new InvalidDataException("Bad HeiW tow state.");
            }
            else
            {
                ClearTowFields();
            }

            if (hasTowSpin)
            {
                TowSpinActive = true;
                TowSpinElapsed = r.ReadSingle();
                TowSpinDuration = r.ReadSingle();
                TowSpinStartAngle = r.ReadSingle();
                TowSpinTotalArc = r.ReadSingle();
                TowSpinStartRadius = r.ReadSingle();
                TowSpinAngle = r.ReadSingle();
                TowSpinSign = r.ReadSByte();
                TowSpinAimDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                TowSpinAimPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
                TowSpinReelElapsed = r.ReadSingle();
                TowSpinReelDuration = r.ReadSingle();
                TowSpinReelStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                TowSpinFromGround = r.ReadBoolean();
                TowSpinHitWall = r.ReadBoolean();
                if (!(TowSpinElapsed >= 0f && TowSpinElapsed <= 10f)
                    || !(TowSpinDuration > 0f && TowSpinDuration <= 10f)
                    || !float.IsFinite(TowSpinStartAngle) || !float.IsFinite(TowSpinTotalArc)
                    || !(TowSpinStartRadius >= 0f && TowSpinStartRadius <= 2000f)
                    || !float.IsFinite(TowSpinAngle)
                    || (TowSpinSign != -1 && TowSpinSign != 1)
                    || !Simulation.IsFinite(TowSpinAimDir)
                    || !Simulation.IsFinite(TowSpinAimPoint)
                    || !(TowSpinReelElapsed >= 0f && TowSpinReelElapsed <= 10f)
                    || !(TowSpinReelDuration >= 0f && TowSpinReelDuration <= 10f)
                    || !Simulation.IsFinite(TowSpinReelStartPos))
                    throw new InvalidDataException("Bad HeiW tow spin state.");
            }
            else
            {
                ClearTowSpinFields();
            }

            if (hasAnchorUnit)
            {
                AnchorUnitId = r.ReadInt32();
                if (AnchorUnitId < 0 || (sim != null && sim.GetUnit(AnchorUnitId) == null))
                    throw new InvalidDataException("Bad HeiW anchor unit.");
            }
            else
            {
                AnchorUnitId = -1;
            }

            if (hasAirCombo)
            {
                AirComboTargetId = r.ReadInt32();
                AirComboTargetXY = new Vector2(r.ReadSingle(), r.ReadSingle());
                AirComboTargetZ = r.ReadSingle();
                AirComboCarryDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                AirComboStartZ = r.ReadSingle();
                AirComboSlashesDone = r.ReadByte();
                AirComboSlashTimer = r.ReadSingle();
                if (AirComboTargetId < -1 || (AirComboTargetId >= 0 && sim != null && sim.GetUnit(AirComboTargetId) == null)
                    || !Simulation.IsFinite(AirComboTargetXY) || !float.IsFinite(AirComboTargetZ)
                    || !Simulation.IsFinite(AirComboCarryDir) || !float.IsFinite(AirComboStartZ)
                    || AirComboSlashesDone > HeiTalents.SkyReaperSlashCount + 4
                    || !(AirComboSlashTimer >= -5f && AirComboSlashTimer <= 10f))
                    throw new InvalidDataException("Bad HeiW air combo state.");
            }
            else
            {
                AirComboTargetId = -1;
                AirComboTargetXY = default;
                AirComboTargetZ = 0f;
                AirComboCarryDir = default;
                AirComboStartZ = 0f;
                AirComboSlashesDone = 0;
                AirComboSlashTimer = 0f;
            }
            int daggerCount = r.ReadByte();
            if (daggerCount > 12)
                throw new InvalidDataException("Bad HeiW dagger dive count.");
            if (daggerCount > 0)
            {
                float waitRem = r.ReadSingle();
                var center = new Vector2(r.ReadSingle(), r.ReadSingle());
                int thrown = r.ReadByte();
                float nextIn = r.ReadSingle();
                float baseAngle = r.ReadSingle();
                if (!(waitRem >= 0f && waitRem <= 5f)
                    || !Simulation.IsFinite(center)
                    || thrown > daggerCount
                    || !(nextIn >= -1f && nextIn <= 5f)
                    || !float.IsFinite(baseAngle))
                    throw new InvalidDataException("Bad HeiW dagger dive state.");
                DaggerDiveCount = daggerCount;
                DaggerDiveWaitRemaining = waitRem;
                DaggerDiveCenter = center;
                DaggerVolleyThrown = thrown;
                DaggerVolleyNextIn = nextIn;
                DaggerVolleyBaseAngle = baseAngle;
            }
            else
            {
                ClearDaggerDiveFields();
            }
            if (AirTDropActive)
            {
                float windupRem = r.ReadSingle();
                if (!float.IsFinite(windupRem) || windupRem < 0f || windupRem > 5f)
                    throw new InvalidDataException("Bad HeiW AirTDrop windup state.");
                AirTDropWindupRemaining = windupRem;
            }
            else
            {
                AirTDropWindupRemaining = 0f;
            }
        }

        internal override void ResetSnapshotState()
        {
            State = HeiGrappleState.Idle;
            Charges = MaxCharges;
            lastMaxCharges = MaxCharges;
            lastChargeRestoreTotal = ChargeRestoreTime;
            ChargeRestoreRemaining = 0f;
            airComboTargetCooldowns.Clear();
            ClearThrownFields();
            ResetTransientFields();
        }

        void ResetTransientFields()
        {
            AnchorXY = default;
            AnchorZ = 0f;
            AnchorUnitId = -1;
            VelXY = default;
            VelZ = 0f;
            CurZ = 0f;
            WireTension = 0f;
            PhaseTime = 0f;
            ActiveShootDuration = 0f;
            StartZone = 0;
            StartComponent = 0;
            fromAirChainShoot = false;
            isGroundPull = false;
            hasApproachedAnchor = false;
            hasBitten = false;
            reverseWhipSign = 0;
            hasGlideSteer = false;
            glideSteerPoint = default;
            hasPostLandMove = false;
            postLandMovePoint = default;
            preCastVelXY = default;
            stopTapRemaining = 0f;
            AirTDropActive = false;
            AirTDropWindupRemaining = 0f;
            ClearTowFields();
            ClearTowSpinFields();
            ResetAirComboFields();
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive) return;
            if (!(damage >= HeiTalents.WInterruptMinDamage - 1e-4f) || source == null || source == owner || !sim.AreHostile(owner, source)) return;
            if (State == HeiGrappleState.Idle || State == HeiGrappleState.Sliding
                || State == HeiGrappleState.GroundSpin || State == HeiGrappleState.StunFall)
                return;

            InterruptWithStunFall(sim, owner, source);
        }

        void InterruptWithStunFall(Simulation sim, Unit caster, Unit source)
        {
            float preZ = CurZ;
            byte savedZone = StartZone;
            ushort savedComp = StartComponent;
            Vector2 savedVel = VelXY;
            float savedVelZ = VelZ;
            bool wasAir = !isGroundPull;
            bool wasWireAttached = IsWireAttached;

            if (IsAirComboActive || AirComboTargetId >= 0)
                AbortAirCombo(sim, caster, toGlide: false);
            ReleaseTow(sim, caster, launchBallistic: false);
            AirTDropActive = false;
            AirTDropWindupRemaining = 0f;
            ClearDaggerDiveFields();
            ClearTowSpinFields();

            AnchorUnitId = -1;
            WireTension = 0f;
            fromAirChainShoot = false;
            hasPostLandMove = false;
            hasGlideSteer = false;
            stopTapRemaining = 0f;

            if (wasWireAttached)
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueRelease);
            }

            float groundZ = GroundAt(sim, caster.Position);
            float height = wasAir ? MathF.Max(0f, preZ - groundZ) : 0f;
            if (height > 18f)
            {
                State = HeiGrappleState.StunFall;
                isGroundPull = false;
                StartZone = savedZone;
                StartComponent = savedComp;
                CurZ = preZ;
                VelXY = savedVel * 0.40f;
                VelZ = MathF.Min(savedVelZ, -180f);
                PhaseTime = 0f;
                sim.ApplyModifier<StunModifier>(caster, source, HeiTalents.WInterruptAirStunDuration, isDirect: false);
            }
            else
            {
                State = HeiGrappleState.Idle;
                ResetTransientFields();
                SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
                CurZ = GroundAt(sim, caster.Position);
                sim.ApplyModifier<StunModifier>(caster, source, HeiTalents.WInterruptGroundStunDuration, isDirect: false);
            }
        }

        void StepStunFall(Simulation sim, Unit caster, float dt)
        {
            const float fallGravity = 2600f;
            VelXY *= MathF.Exp(-3.4f * dt);
            VelZ = MathF.Max(-2800f, VelZ - fallGravity * dt);
            Vector2 nextPos = StepHorizontalMove(sim, caster, caster.Position, caster.Position + VelXY * dt, out bool stunWall);
            if (stunWall) VelXY = Vector2.Zero;
            caster.Position = nextPos;
            float gZ = GroundAt(sim, nextPos);
            CurZ += VelZ * dt;
            if (CurZ <= gZ + 1f || PhaseTime >= 1.5f)
            {
                byte savedZone = StartZone;
                ushort savedComp = StartComponent;
                State = HeiGrappleState.Idle;
                ResetTransientFields();
                SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
                CurZ = GroundAt(sim, caster.Position);
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueLand);
            }
        }
    }
}
