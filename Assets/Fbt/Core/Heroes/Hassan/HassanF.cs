using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HassanTrapSurfaceKind : byte
    {
        Wall = 0,
        Building = 1,
        Tree = 2,
    }

    public enum HassanTrapPlacementFailure : byte
    {
        None = 0,
        NoSurface = 1,
        OutOfRange = 2,
        TooCloseToTrap = 3,
    }

    public readonly struct HassanTrapPlacement
    {
        public readonly Vector2 TrapPosition;
        public readonly Vector2 SurfacePosition;
        public readonly Vector2 OutwardNormal;
        public readonly HassanTrapSurfaceKind SurfaceKind;
        public readonly short AttachedPropId;

        public HassanTrapPlacement(
            Vector2 trapPosition,
            Vector2 surfacePosition,
            Vector2 outwardNormal,
            HassanTrapSurfaceKind surfaceKind,
            short attachedPropId)
        {
            TrapPosition = trapPosition;
            SurfacePosition = surfacePosition;
            OutwardNormal = outwardNormal;
            SurfaceKind = surfaceKind;
            AttachedPropId = attachedPropId;
        }
    }

    /// <summary>
    /// Hassan F — Knife Trap («Ловушка с ножами»): mounts a permanent concealed dirk trap onto a nearby
    /// building, tree, or solid wall (never open floor) within <see cref="CastRange"/> (500 u).
    /// Holds <see cref="MaxTraps"/> (5) trap slots: initial placements and relocations of untriggered traps share
    /// a short <c>3 s</c> cast cooldown, while every triggered or destroyed trap puts its own slot on an independent
    /// <see cref="SlotCooldown"/> (<c>15 s</c>) personal cooldown so traps cannot be spammed mid-fight.
    /// Traps cannot be placed within <see cref="MinTrapSpacing"/> of each other, remain visible for
    /// <see cref="VisibleDuration"/> (5 s) before entering normal invisibility, break from any damage (1 HP),
    /// and automatically fire a <see cref="HassanQ"/> dirk at the first poisoned enemy passing within
    /// <see cref="TriggerRadius"/> (500 u) before vanishing.
    /// </summary>
    public sealed class HassanF : Ability, IChargeAbility
    {
        public const string Name = "hassan_f";
        public const int MaxTrackedTraps = 8;
        const int MaxTrackedRootCooldowns = 8;
        const float SurfaceClearanceOffset = 22f;
        const float WallDropTolerance = 24f;

        struct TrapRootCooldownEntry
        {
            public int UnitId;
            public float Remaining;
        }

        // KV-backed tuning
        public float SlotCooldown { get; private set; } = 15.0f;
        public float CastRange { get; private set; } = 500f;
        public float TriggerRadius { get; private set; } = 500f;
        public int MaxTraps { get; private set; } = 5;
        public float MinTrapSpacing { get; private set; } = 350f;
        public float VisibleDuration { get; private set; } = 5.0f;
        public float SurfaceSnapRadius { get; private set; } = 96f;

        // Snapshot-serialized runtime state (chronological oldest -> newest active traps + per-slot recovery timers + per-target root ICDs)
        readonly int[] trapUnitIds = new int[MaxTrackedTraps];
        int trapCount;
        readonly float[] slotCooldowns = new float[MaxTrackedTraps];
        float lastEffectiveSlotCooldown = 15.0f;
        readonly TrapRootCooldownEntry[] rootCooldowns = new TrapRootCooldownEntry[MaxTrackedRootCooldowns];
        int rootCooldownCount;

        public override bool AimOnHudClick => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => CastRange;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool TicksCooldownWhileDead => true;

        internal override bool HasSnapshotState => trapCount > 0 || SlotsOnCooldown > 0 || rootCooldownCount > 0;

        public static HassanF FromData()
        {
            float slotCd = Math.Max(1.0f, HeroData.Value(Name, "slot_cooldown", 15.0f));
            return new HassanF
            {
                CastTime = HeroData.Value(Name, "custom_cast_time", 0.08f),
                Cooldown = HeroData.Value(Name, "custom_cooldown", 3.0f),
                SlotCooldown = slotCd,
                lastEffectiveSlotCooldown = slotCd,
                CastRange = HeroData.Value(Name, "range", 500f),
                TriggerRadius = HeroData.Value(Name, "trigger_radius", 500f),
                MaxTraps = Math.Clamp((int)HeroData.Value(Name, "max_traps", 5f), 1, MaxTrackedTraps),
                MinTrapSpacing = Math.Max(64f, HeroData.Value(Name, "min_trap_spacing", 350f)),
                VisibleDuration = Math.Max(0f, HeroData.Value(Name, "visible_duration", 5.0f)),
                SurfaceSnapRadius = Math.Clamp(HeroData.Value(Name, "surface_snap_radius", 96f), 32f, 180f),
            };
        }

        public static HassanF Of(Unit u) => u?.FindAbility<HassanF>();

        public int ActiveTrapCount => trapCount;

        public int EffectiveMaxTraps(Unit caster) =>
            Math.Min(MaxTrackedTraps, MaxTraps + (HassanTalents.Has(caster, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestExtraTraps : 0));

        public float EffectiveVisibleDuration(Unit caster) =>
            Math.Max(0.5f, VisibleDuration - (HassanTalents.Has(caster, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestTrapStealthGain : 0f));

        public int SlotsOnCooldown
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxTrackedTraps; i++)
                    if (slotCooldowns[i] > Simulation.Epsilon) n++;
                return n;
            }
        }

        public int AvailableSlots => Math.Max(0, MaxTraps - SlotsOnCooldown);

        public int AvailableSlotsFor(Unit caster) => Math.Max(0, EffectiveMaxTraps(caster) - SlotsOnCooldown);

        public float MinSlotCooldownRemaining
        {
            get
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < MaxTrackedTraps; i++)
                {
                    float cd = slotCooldowns[i];
                    if (cd > Simulation.Epsilon && cd < best)
                        best = cd;
                }
                return float.IsPositiveInfinity(best) ? 0f : best;
            }
        }

        public float EffectiveSlotCooldown(Unit caster)
        {
            float baseCd = Math.Max(1.0f, SlotCooldown
                - (HassanTalents.Has(caster, HassanTalents.DesertTempest) ? HassanTalents.DesertTempestTrapSlotCooldownReduction : 0f));
            float scaled = caster != null ? baseCd * caster.CooldownMultiplier : baseCd;
            return Math.Max(0.5f, scaled);
        }

        public override bool IsReadyFor(Unit caster) =>
            CooldownRemaining <= Simulation.Epsilon && AvailableSlotsFor(caster) > 0;

        public override (int current, int max) SlotCounter(Unit caster)
        {
            int max = EffectiveMaxTraps(caster);
            return (Math.Clamp(AvailableSlotsFor(caster), 0, max), max);
        }

        public override (float remaining, float total) ChargeCooldown
        {
            get
            {
                float minRem = MinSlotCooldownRemaining;
                return minRem > 0f
                    ? (minRem, Math.Max(0.5f, lastEffectiveSlotCooldown))
                    : (0f, 0f);
            }
        }

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (AvailableSlotsFor(caster) <= 0)
            {
                total = EffectiveSlotCooldown(caster);
                remaining = Math.Max(CooldownRemaining, MinSlotCooldownRemaining);
                return;
            }
            if (CooldownRemaining > Simulation.Epsilon)
            {
                total = Math.Max(1e-3f, EffectiveCooldown(caster));
                remaining = CooldownRemaining;
                return;
            }
            total = EffectiveCooldown(caster);
            remaining = 0f;
        }

        public float RefillCharges(Unit caster)
        {
            float maxCleared = CooldownRemaining;
            CooldownRemaining = 0f;
            for (int i = 0; i < MaxTrackedTraps; i++)
            {
                if (slotCooldowns[i] > maxCleared) maxCleared = slotCooldowns[i];
                slotCooldowns[i] = 0f;
            }
            return maxCleared;
        }

        public void RefundCooldownSeconds(Unit caster, float seconds)
        {
            if (!(seconds > 0f)) return;
            if (CooldownRemaining > 0f)
                CooldownRemaining = MathF.Max(0f, CooldownRemaining - seconds);
            StepSlotCooldowns(seconds);
        }

        internal void NotifyTrapConsumed(Simulation sim, Unit ownerHero)
        {
            if (sim == null || !sim.IsAuthority) return;
            PruneDeadTraps(sim, ownerHero);
            if (sim.Wtf) return;
            float cd = EffectiveSlotCooldown(ownerHero);
            lastEffectiveSlotCooldown = cd;
            int max = EffectiveMaxTraps(ownerHero);
            for (int i = 0; i < max; i++)
            {
                if (slotCooldowns[i] <= Simulation.Epsilon)
                {
                    slotCooldowns[i] = cd;
                    return;
                }
            }
        }

        internal bool TryConsumeTrapRootCooldown(int targetId)
        {
            if (targetId < 0) return false;
            for (int i = 0; i < rootCooldownCount; i++)
            {
                if (rootCooldowns[i].UnitId == targetId)
                {
                    if (rootCooldowns[i].Remaining > Simulation.Epsilon)
                        return false;
                    rootCooldowns[i] = new TrapRootCooldownEntry { UnitId = targetId, Remaining = HassanTalents.AmbushWebRootTargetCooldown };
                    return true;
                }
            }
            if (rootCooldownCount >= MaxTrackedRootCooldowns)
            {
                for (int i = 1; i < rootCooldownCount; i++)
                    rootCooldowns[i - 1] = rootCooldowns[i];
                rootCooldownCount--;
            }
            rootCooldowns[rootCooldownCount++] = new TrapRootCooldownEntry
            {
                UnitId = targetId,
                Remaining = HassanTalents.AmbushWebRootTargetCooldown,
            };
            return true;
        }

        internal void OnTalentsChanged(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            PruneDeadTraps(sim, caster);
            int max = EffectiveMaxTraps(caster);
            while (trapCount > max && trapCount > 0)
            {
                int oldestId = trapUnitIds[0];
                RemoveTrackedAt(0);
                if (sim.GetUnit(oldestId) is Unit oldest && oldest.IsAlive && oldest.Loadout == Loadouts.KnifeTrap)
                    HassanKnifeTrapAbility.Of(oldest)?.DisarmAndRemove(oldest);
            }
        }

        void StepSlotCooldowns(float dt)
        {
            if (!(dt > 0f)) return;
            for (int i = 0; i < MaxTrackedTraps; i++)
            {
                if (slotCooldowns[i] > 0f)
                    slotCooldowns[i] = slotCooldowns[i] - dt <= Simulation.Epsilon ? 0f : slotCooldowns[i] - dt;
            }
        }

        void StepRootCooldowns(float dt)
        {
            if (!(dt > 0f) || rootCooldownCount <= 0) return;
            int write = 0;
            for (int i = 0; i < rootCooldownCount; i++)
            {
                float rem = rootCooldowns[i].Remaining - dt;
                if (rem > Simulation.Epsilon)
                    rootCooldowns[write++] = new TrapRootCooldownEntry { UnitId = rootCooldowns[i].UnitId, Remaining = rem };
            }
            rootCooldownCount = write;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            TryResolveTrapPlacement(sim, caster, target.Point, out _, out _);

        public bool TryResolveTrapPlacement(
            Simulation sim,
            Unit caster,
            Vector2 cursorPoint,
            out HassanTrapPlacement placement,
            out HassanTrapPlacementFailure failure)
        {
            placement = default;
            failure = HassanTrapPlacementFailure.NoSurface;

            if (sim == null || caster == null || !caster.IsAlive || !Simulation.IsFinite(cursorPoint))
                return false;

            var nav = sim.Nav;
            if (nav == null || !nav.IsLoaded)
                return false;

            Vector2 casterPos = caster.Position;
            byte casterZone = nav.ZoneId(casterPos.X, casterPos.Y);
            float snap = SurfaceSnapRadius;
            float maxRange = CastRange;

            bool foundCandidate = false;
            float bestScore = float.PositiveInfinity;
            HassanTrapPlacement best = default;
            bool sawOutOfRange = false;

            void ConsiderCandidate(
                Vector2 trapPos,
                Vector2 surfacePos,
                Vector2 outwardNormal,
                HassanTrapSurfaceKind kind,
                short propId,
                float score)
            {
                if (!Simulation.IsFinite(trapPos) || !Simulation.IsFinite(surfacePos))
                    return;

                Vector2 norm = outwardNormal.LengthSquared() > 1e-4f
                    ? Vector2.Normalize(outwardNormal)
                    : Simulation.SafeForwardOr(casterPos - surfacePos, caster.Facing);

                if (!nav.IsWalkablePoint(trapPos.X, trapPos.Y))
                {
                    Vector2 nudged = surfacePos + norm * (nav.WallMargin + 8f);
                    if (nav.IsWalkablePoint(nudged.X, nudged.Y))
                        trapPos = nudged;
                    else
                    {
                        Vector2 nearest = nav.NearestFree(nudged, casterZone);
                        if (!nav.IsWalkablePoint(nearest.X, nearest.Y)
                            || Vector2.DistanceSquared(nearest, surfacePos) > (nav.Cell * 1.35f) * (nav.Cell * 1.35f))
                            return;
                        trapPos = nearest;
                    }
                }

                if (casterZone != MapNavGrid.ZoneOutside && nav.ZoneId(trapPos.X, trapPos.Y) != casterZone)
                    return;

                float distToSurface = Vector2.Distance(casterPos, surfacePos);
                float distToTrap = Vector2.Distance(casterPos, trapPos);
                if (MathF.Min(distToSurface, distToTrap) > maxRange + 8f)
                {
                    sawOutOfRange = true;
                    return;
                }

                // Prevent planting traps on the opposite side of a thick building wall through solid stone.
                if (Vector2.DistanceSquared(casterPos, trapPos) > 48f * 48f
                    && !nav.TraceDashSegment(casterPos, trapPos, out _))
                {
                    return;
                }

                if (score < bestScore)
                {
                    foundCandidate = true;
                    bestScore = score;
                    best = new HassanTrapPlacement(trapPos, surfacePos, norm, kind, propId);
                }
            }

            // 1. Trees (static MapPropKind.Tree props respecting displacement).
            if (nav.PropCount > 0)
            {
                float searchR = snap + 72f;
                var props = nav.Props;
                foreach (int propIdx in nav.QueryPropsInBounds(
                    cursorPoint.X - searchR, cursorPoint.Y - searchR,
                    cursorPoint.X + searchR, cursorPoint.Y + searchR))
                {
                    if ((uint)propIdx >= (uint)props.Length) continue;
                    var prop = props[propIdx];
                    if (prop.Kind != MapPropKind.Tree || !sim.IsMapPropAtOrigin(propIdx))
                        continue;

                    float trunkR = Math.Clamp(prop.Radius, 24f, 64f);
                    float centerDist = Vector2.Distance(cursorPoint, prop.Position);
                    float edgeDist = MathF.Max(0f, centerDist - trunkR);
                    if (edgeDist > snap) continue;

                    Vector2 toCaster = Simulation.SafeForwardOr(casterPos - prop.Position, -caster.Facing);
                    Vector2 outNorm = toCaster;
                    if (centerDist > trunkR * 0.55f)
                    {
                        Vector2 toCursor = Vector2.Normalize(cursorPoint - prop.Position);
                        if (Vector2.Dot(toCursor, toCaster) > -0.15f)
                            outNorm = toCursor;
                    }

                    Vector2 surfPos = prop.Position + outNorm * trunkR;
                    Vector2 trapPos = prop.Position + outNorm * (trunkR + SurfaceClearanceOffset);
                    ConsiderCandidate(trapPos, surfPos, outNorm, HassanTrapSurfaceKind.Tree, (short)propIdx, edgeDist);
                }
            }

            // 2. Houses / Buildings (MapBuildingDef).
            if (nav.TryFindBuildingAtOrNear(cursorPoint, snap, out var building)
                && (casterZone == MapNavGrid.ZoneOutside || building.Zone == casterZone))
            {
                float cellHalf = nav.Cell * 0.5f;
                bool cursorInsideBuilding = !nav.IsWalkablePoint(cursorPoint.X, cursorPoint.Y);
                bool resolvedBuilding = false;

                if (cursorInsideBuilding && !nav.TraceDashSegmentWithNormal(casterPos, cursorPoint, out var hitFree, out var hitNorm))
                {
                    float hitEdgeDistSq = building.DistanceToEdgeSq(hitFree, cellHalf, out var hitWallPt);
                    if (hitEdgeDistSq <= (nav.Cell * 1.4f) * (nav.Cell * 1.4f))
                    {
                        Vector2 outNorm = hitNorm.LengthSquared() > 1e-4f
                            ? Vector2.Normalize(hitNorm)
                            : Simulation.SafeForwardOr(hitFree - hitWallPt, casterPos - hitWallPt);
                        ConsiderCandidate(hitFree, hitWallPt, outNorm, HassanTrapSurfaceKind.Building, -1, 0f);
                        resolvedBuilding = true;
                    }
                }

                if (!resolvedBuilding)
                {
                    float d2 = building.DistanceToEdgeSq(cursorPoint, cellHalf, out var wallPt);
                    float edgeDist = MathF.Sqrt(d2);
                    if (edgeDist <= snap)
                    {
                        Vector2 outNorm = cursorInsideBuilding
                            ? Simulation.SafeForwardOr(casterPos - wallPt, wallPt - building.Center)
                            : Simulation.SafeForwardOr(cursorPoint - wallPt, casterPos - wallPt);
                        Vector2 trapPos = wallPt + outNorm * (nav.WallMargin + 8f);
                        if (!nav.IsWalkablePoint(trapPos.X, trapPos.Y)
                            && building.TryFindNearestExit(cursorInsideBuilding ? casterPos : cursorPoint, out var exitPos, out var exitOut))
                        {
                            trapPos = exitPos;
                            building.DistanceToEdgeSq(exitPos, cellHalf, out wallPt);
                            outNorm = Simulation.SafeForwardOr(exitPos - wallPt, exitOut);
                        }
                        ConsiderCandidate(trapPos, wallPt, outNorm, HassanTrapSurfaceKind.Building, -1, edgeDist);
                    }
                }
            }

            // 3. Solid walls / pillars / fences / NavTree cells (never open walkable floor).
            SearchNavWallAndTreeCells(nav, casterPos, cursorPoint, casterZone, snap, ConsiderCandidate);

            if (!foundCandidate)
            {
                failure = sawOutOfRange ? HassanTrapPlacementFailure.OutOfRange : HassanTrapPlacementFailure.NoSurface;
                return false;
            }

            if (IsTooCloseToExistingTrap(sim, caster, best.SurfacePosition, best.TrapPosition))
            {
                failure = HassanTrapPlacementFailure.TooCloseToTrap;
                return false;
            }

            placement = best;
            failure = HassanTrapPlacementFailure.None;
            return true;
        }

        static void SearchNavWallAndTreeCells(
            MapNavGrid nav,
            Vector2 casterPos,
            Vector2 cursorPoint,
            byte casterZone,
            float snapRadius,
            Action<Vector2, Vector2, Vector2, HassanTrapSurfaceKind, short, float> consider)
        {
            float cell = nav.Cell;
            float cellHalf = cell * 0.5f;
            int cellSpan = Math.Max(1, (int)MathF.Ceiling(snapRadius / cell));
            nav.CellOf(cursorPoint.X, cursorPoint.Y, out int centerCol, out int centerRow);

            var navFlags = nav.Flags;
            var navZones = nav.Zones;
            int width = nav.Width;
            int height = nav.Height;
            bool inMansion = casterZone == MapNavGrid.ZoneMansion;

            // For Mansion subgrid or shifted snow arenas, ray-based wall probe handles subgrid coordinates transparently.
            if (inMansion || MapNavGrid.TryGetShiftedSnowOffsetX(casterPos.X, casterPos.Y, out _))
            {
                TryResolveRayWallSurface(nav, casterPos, cursorPoint, snapRadius, consider);
                return;
            }

            if (navFlags.Length != width * height || navZones.Length != width * height)
            {
                TryResolveRayWallSurface(nav, casterPos, cursorPoint, snapRadius, consider);
                return;
            }

            float snapSq = snapRadius * snapRadius;
            for (int r = Math.Max(0, centerRow - cellSpan); r <= Math.Min(height - 1, centerRow + cellSpan); r++)
            {
                int rowOff = r * width;
                for (int c = Math.Max(0, centerCol - cellSpan); c <= Math.Min(width - 1, centerCol + cellSpan); c++)
                {
                    if (nav.IsCellTraversable(c, r))
                        continue;

                    int idx = rowOff + c;
                    byte fl = navFlags[idx];
                    bool isTreeCell = (fl & MapNavGrid.NavTree) != 0;
                    bool isDashProp = (fl & MapNavGrid.NavDashPassable) != 0;
                    if (!isTreeCell && isDashProp)
                        continue;

                    bool isSightWall = (fl & MapNavGrid.NavSightBlocked) != 0;
                    bool isBuildingCell = nav.GetBuildingIdAtCell(c, r) >= 0;

                    Vector2 cellCenter = nav.CellCenter(c, r);
                    float clampedX = Math.Clamp(cursorPoint.X, cellCenter.X - cellHalf, cellCenter.X + cellHalf);
                    float clampedY = Math.Clamp(cursorPoint.Y, cellCenter.Y - cellHalf, cellCenter.Y + cellHalf);
                    float d2 = Vector2.DistanceSquared(cursorPoint, new Vector2(clampedX, clampedY));
                    if (d2 > snapSq)
                        continue;

                    // Pick the best adjacent walkable neighbor cell in the caster's zone facing the caster/cursor.
                    bool hasWalkNeighbor = false;
                    int bestNc = 0, bestNr = 0;
                    float bestNeighborScore = float.PositiveInfinity;
                    float cellH = nav.CellCenterHeight(c, r);

                    for (int d = 0; d < 4; d++)
                    {
                        int nc = c + MapNavGrid.StepDirs[d].Dx;
                        int nr = r + MapNavGrid.StepDirs[d].Dy;
                        if ((uint)nc >= (uint)width || (uint)nr >= (uint)height) continue;
                        if (!nav.IsCellTraversable(nc, nr)) continue;
                        int nIdx = nr * width + nc;
                        if (casterZone != MapNavGrid.ZoneOutside && navZones[nIdx] != casterZone) continue;

                        if (!isTreeCell && !isSightWall && !isBuildingCell)
                        {
                            float neighborH = nav.CellCenterHeight(nc, nr);
                            if (cellH < neighborH - WallDropTolerance)
                                continue;
                        }

                        Vector2 nCenter = nav.CellCenter(nc, nr);
                        float nScore = Vector2.DistanceSquared(nCenter, cursorPoint)
                            + Vector2.DistanceSquared(nCenter, casterPos) * 0.15f;
                        if (nScore < bestNeighborScore)
                        {
                            bestNeighborScore = nScore;
                            bestNc = nc;
                            bestNr = nr;
                            hasWalkNeighbor = true;
                        }
                    }

                    if (!hasWalkNeighbor)
                        continue;

                    Vector2 outNorm = new Vector2(bestNc - c, bestNr - r);
                    Vector2 surfacePt;
                    if (bestNc != c)
                    {
                        float edgeX = cellCenter.X + outNorm.X * cellHalf;
                        float edgeY = Math.Clamp(cursorPoint.Y, cellCenter.Y - cellHalf * 0.85f, cellCenter.Y + cellHalf * 0.85f);
                        surfacePt = new Vector2(edgeX, edgeY);
                    }
                    else
                    {
                        float edgeX = Math.Clamp(cursorPoint.X, cellCenter.X - cellHalf * 0.85f, cellCenter.X + cellHalf * 0.85f);
                        float edgeY = cellCenter.Y + outNorm.Y * cellHalf;
                        surfacePt = new Vector2(edgeX, edgeY);
                    }

                    Vector2 trapPos = surfacePt + outNorm * (nav.WallMargin + 6f);
                    var surfKind = isTreeCell
                        ? HassanTrapSurfaceKind.Tree
                        : (isBuildingCell ? HassanTrapSurfaceKind.Building : HassanTrapSurfaceKind.Wall);
                    float score = MathF.Sqrt(d2) + (isBuildingCell ? 2f : 0f);
                    consider(trapPos, surfacePt, outNorm, surfKind, -1, score);
                }
            }
        }

        static void TryResolveRayWallSurface(
            MapNavGrid nav,
            Vector2 casterPos,
            Vector2 cursorPoint,
            float snapRadius,
            Action<Vector2, Vector2, Vector2, HassanTrapSurfaceKind, short, float> consider)
        {
            if (!nav.IsWalkablePoint(cursorPoint.X, cursorPoint.Y))
            {
                if (!nav.TraceDashSegmentWithNormal(casterPos, cursorPoint, out var hitFree, out var hitNorm))
                {
                    Vector2 outNorm = hitNorm.LengthSquared() > 1e-4f
                        ? Vector2.Normalize(hitNorm)
                        : Simulation.SafeForwardOr(casterPos - hitFree, Vector2.UnitX);
                    Vector2 surfPos = hitFree - outNorm * nav.WallMargin;
                    consider(hitFree, surfPos, outNorm, HassanTrapSurfaceKind.Wall, -1, 0f);
                }
                return;
            }

            const float Diag = 0.70710678f;
            ReadOnlySpan<Vector2> dirs = stackalloc Vector2[8]
            {
                new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
                new Vector2(Diag, Diag), new Vector2(-Diag, Diag), new Vector2(Diag, -Diag), new Vector2(-Diag, -Diag),
            };
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector2 probeEnd = cursorPoint + dirs[i] * snapRadius;
                if (!nav.TraceDashSegmentWithNormal(cursorPoint, probeEnd, out var hitFree, out var hitNorm))
                {
                    Vector2 outNorm = hitNorm.LengthSquared() > 1e-4f ? Vector2.Normalize(hitNorm) : -dirs[i];
                    Vector2 surfPos = hitFree - outNorm * nav.WallMargin;
                    float dist = Vector2.Distance(cursorPoint, surfPos);
                    if (dist <= snapRadius)
                        consider(hitFree, surfPos, outNorm, HassanTrapSurfaceKind.Wall, -1, dist);
                }
            }
        }

        bool IsTooCloseToExistingTrap(Simulation sim, Unit caster, Vector2 surfacePos, Vector2 trapPos)
        {
            float minSq = MinTrapSpacing * MinTrapSpacing;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Kind != UnitKind.Objective || u.Loadout != Loadouts.KnifeTrap)
                    continue;
                if (u.OwnerUnitId != caster.Id)
                    continue;

                var trapAb = HassanKnifeTrapAbility.Of(u);
                Vector2 otherSurf = trapAb != null ? trapAb.SurfacePosition : u.Position;
                if (Vector2.DistanceSquared(surfacePos, otherSurf) < minSq
                    || Vector2.DistanceSquared(trapPos, u.Position) < minSq)
                {
                    return true;
                }
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            if (!TryResolveTrapPlacement(sim, caster, target.Point, out var placement, out _))
                return;

            Vector2 faceDir = Simulation.SafeForwardOr(placement.SurfacePosition - caster.Position, caster.Facing);
            Simulation.Face(caster, faceDir, instant: true);
            EmitCue(sim, caster, HassanCues.TrapPlaced, placement.SurfacePosition);

            if (!sim.IsAuthority) return;

            PruneDeadTraps(sim, caster);
            int cap = AvailableSlotsFor(caster);
            if (cap <= 0) return;
            while (trapCount >= cap && trapCount > 0)
            {
                int oldestId = trapUnitIds[0];
                RemoveTrackedAt(0);
                if (sim.GetUnit(oldestId) is Unit oldest && oldest.IsAlive && oldest.Loadout == Loadouts.KnifeTrap)
                    HassanKnifeTrapAbility.Of(oldest)?.DisarmAndRemove(oldest);
            }

            var trapUnit = sim.SpawnOrReuseObjective(caster, Loadouts.KnifeTrap, placement.TrapPosition, maxHp: 1f);
            if (trapUnit == null) return;

            Simulation.Face(trapUnit, placement.OutwardNormal, instant: true);
            HassanKnifeTrapAbility.Of(trapUnit)?.Arm(
                placement.SurfacePosition,
                placement.OutwardNormal,
                placement.SurfaceKind,
                placement.AttachedPropId,
                TriggerRadius,
                EffectiveVisibleDuration(caster));

            if (trapCount < MaxTrackedTraps)
                trapUnitIds[trapCount++] = trapUnit.Id;
        }

        void PruneDeadTraps(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            int write = 0;
            for (int i = 0; i < trapCount; i++)
            {
                int id = trapUnitIds[i];
                var u = sim.GetUnit(id);
                if (u != null && u.IsAlive && u.Kind == UnitKind.Objective
                    && u.Loadout == Loadouts.KnifeTrap && u.OwnerUnitId == caster.Id)
                {
                    trapUnitIds[write++] = id;
                }
            }
            for (int i = write; i < trapCount; i++)
                trapUnitIds[i] = -1;
            trapCount = write;
        }

        void RemoveTrackedAt(int index)
        {
            if ((uint)index >= (uint)trapCount) return;
            for (int i = index + 1; i < trapCount; i++)
                trapUnitIds[i - 1] = trapUnitIds[i];
            trapCount--;
            trapUnitIds[trapCount] = -1;
        }

        void ClearAllTraps(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && caster != null)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.IsAlive && u.Kind == UnitKind.Objective && u.Loadout == Loadouts.KnifeTrap && u.OwnerUnitId == caster.Id)
                        HassanKnifeTrapAbility.Of(u)?.DisarmAndRemove(u);
                }
            }
            trapCount = 0;
            Array.Fill(trapUnitIds, -1);
        }

        internal void EmitTrapCue(Simulation sim, Unit ownerHero, int cue, Vector2 position) =>
            EmitCue(sim, ownerHero, cue, position);

        internal override void StepAlways(Simulation sim, Unit caster) =>
            PruneDeadTraps(sim, caster);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            lastEffectiveSlotCooldown = EffectiveSlotCooldown(caster);
            StepRootCooldowns(dt);
            if (sim != null && sim.Wtf)
                Array.Clear(slotCooldowns, 0, slotCooldowns.Length);
            else
                StepSlotCooldowns(cdDt);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            lastEffectiveSlotCooldown = EffectiveSlotCooldown(caster);
            StepRootCooldowns(dt);
            if (CooldownRemaining > 0f)
                CooldownRemaining = CooldownRemaining - dt <= Simulation.Epsilon ? 0f : CooldownRemaining - dt;
            if (sim != null && sim.Wtf)
                Array.Clear(slotCooldowns, 0, slotCooldowns.Length);
            else
                StepSlotCooldowns(dt);
        }

        internal override void CancelActive(Simulation sim, Unit caster) =>
            ClearAllTraps(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearAllTraps(sim, caster);
            Array.Clear(slotCooldowns, 0, slotCooldowns.Length);
            rootCooldownCount = 0;
            CooldownRemaining = 0f;
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            trapCount = 0;
            Array.Fill(trapUnitIds, -1);
            Array.Clear(slotCooldowns, 0, slotCooldowns.Length);
            rootCooldownCount = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte count = (byte)Math.Clamp(trapCount, 0, MaxTrackedTraps);
            w.Write(count);
            for (int i = 0; i < count; i++)
                w.Write((short)trapUnitIds[i]);

            byte cdMask = 0;
            for (int i = 0; i < MaxTrackedTraps; i++)
                if (slotCooldowns[i] > Simulation.Epsilon)
                    cdMask |= (byte)(1 << i);
            w.Write(cdMask);
            for (int i = 0; i < MaxTrackedTraps; i++)
                if ((cdMask & (1 << i)) != 0)
                    w.Write(slotCooldowns[i]);

            byte rootCount = (byte)Math.Clamp(rootCooldownCount, 0, MaxTrackedRootCooldowns);
            w.Write(rootCount);
            for (int i = 0; i < rootCount; i++)
            {
                w.Write((short)rootCooldowns[i].UnitId);
                w.Write(rootCooldowns[i].Remaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte count = r.ReadByte();
            if (count > MaxTrackedTraps)
                throw new InvalidDataException("Bad HassanF trap count.");
            trapCount = count;
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt16();
                if (id < 0)
                    throw new InvalidDataException("Bad HassanF trap unit id.");
                trapUnitIds[i] = id;
            }
            for (int i = count; i < MaxTrackedTraps; i++)
                trapUnitIds[i] = -1;

            byte cdMask = r.ReadByte();
            Array.Clear(slotCooldowns, 0, slotCooldowns.Length);
            for (int i = 0; i < MaxTrackedTraps; i++)
            {
                if ((cdMask & (1 << i)) == 0) continue;
                float cd = r.ReadSingle();
                if (!(cd >= 0f && cd <= 120f))
                    throw new InvalidDataException("Bad HassanF slot cooldown.");
                slotCooldowns[i] = cd;
            }

            byte rootCount = r.ReadByte();
            if (rootCount > MaxTrackedRootCooldowns)
                throw new InvalidDataException("Bad HassanF root cooldown count.");
            rootCooldownCount = rootCount;
            for (int i = 0; i < rootCount; i++)
            {
                int uid = r.ReadInt16();
                float rem = r.ReadSingle();
                if (uid < 0 || !(rem >= 0f && rem <= 30f))
                    throw new InvalidDataException("Bad HassanF root cooldown entry.");
                rootCooldowns[i] = new TrapRootCooldownEntry { UnitId = uid, Remaining = rem };
            }
            lastEffectiveSlotCooldown = EffectiveSlotCooldown(caster);
        }
    }

    /// <summary>
    /// Runtime behavior on each mounted <see cref="Loadouts.KnifeTrap"/> objective unit planted by <see cref="HassanF"/>.
    /// Stays visible for <see cref="RevealTotal"/> (5 s), then enters normal invisibility (revealed by True Sight),
    /// shatters from any damage (1 HP), and automatically launches a <see cref="HassanQ"/> dirk at any poisoned
    /// hostile unit passing within <see cref="TriggerRadius"/> (500 u) before disappearing.
    /// </summary>
    public sealed class HassanKnifeTrapAbility : Ability, IPassiveStatsAbility
    {
        public override bool IsPassive => true;

        public bool Armed { get; private set; }
        public float RevealRemaining { get; private set; }
        public float RevealTotal { get; private set; } = 5.0f;
        public float TriggerRadius { get; private set; } = 500f;
        public Vector2 SurfacePosition { get; private set; }
        public Vector2 OutwardNormal { get; private set; } = Vector2.UnitX;
        public HassanTrapSurfaceKind SurfaceKind { get; private set; }
        public short AttachedPropId { get; private set; } = -1;

        public bool IsStealthed => Armed && RevealRemaining <= 0f;

        public bool IsConcealedBySandCloud(Unit owner)
        {
            if (owner == null || !owner.IsAlive || !Armed) return false;
            var ownerHero = owner.ownerSim?.GetHero(owner);
            var ht = HassanT.Of(ownerHero);
            if (ht == null || !ht.CloudActive) return false;
            return ht.IsPointInCloud(owner.Position) || ht.IsPointInCloud(SurfacePosition);
        }

        public bool IsStealthedFor(Unit owner) => IsStealthed || IsConcealedBySandCloud(owner);

        bool IPassiveStatsAbility.GrantsPersistentInvisibility(Unit owner) =>
            owner != null && owner.IsAlive && Armed && (RevealRemaining <= 0f || IsConcealedBySandCloud(owner));

        bool IPassiveStatsAbility.IgnoresTrueSight(Unit owner) =>
            IsConcealedBySandCloud(owner);

        internal override bool HasSnapshotState =>
            Armed || RevealRemaining > 0f || AttachedPropId >= 0;

        public static HassanKnifeTrapAbility Of(Unit u) => u?.FindAbility<HassanKnifeTrapAbility>();

        internal void Arm(
            Vector2 surfacePosition,
            Vector2 outwardNormal,
            HassanTrapSurfaceKind surfaceKind,
            short attachedPropId,
            float triggerRadius,
            float visibleDuration)
        {
            Armed = true;
            SurfacePosition = surfacePosition;
            OutwardNormal = outwardNormal.LengthSquared() > 1e-4f ? Vector2.Normalize(outwardNormal) : Vector2.UnitX;
            SurfaceKind = surfaceKind;
            AttachedPropId = attachedPropId;
            TriggerRadius = Math.Max(50f, triggerRadius);
            RevealTotal = Math.Max(0f, visibleDuration);
            RevealRemaining = RevealTotal;
        }

        internal void DisarmAndRemove(Unit trapUnit)
        {
            Armed = false;
            RevealRemaining = 0f;
            AttachedPropId = -1;
            if (trapUnit != null)
            {
                trapUnit.Health = 0f;
                trapUnit.modifiers.Clear();
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !(damage > 0f)) return;
            // Guarantee any positive damage destroys the trap in one hit.
            if (owner.IsAlive)
                owner.Health = 0f;
            if (Armed)
            {
                Vector2 cuePos = SurfacePosition;
                DisarmAndRemove(owner);
                NotifyConsumedAndEmitDestroyed(sim, owner, cuePos);
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit trapUnit, float dt)
        {
            if (!Armed) return;
            Vector2 cuePos = SurfacePosition;
            Armed = false;
            RevealRemaining = 0f;
            AttachedPropId = -1;
            trapUnit?.modifiers.Clear();
            if (sim != null && sim.IsAuthority && trapUnit != null)
                NotifyConsumedAndEmitDestroyed(sim, trapUnit, cuePos);
        }

        internal override void StepAbility(Simulation sim, Unit trapUnit, float dt, float cdDt)
        {
            if (!Armed || trapUnit == null || !trapUnit.IsAlive) return;

            if (RevealRemaining > 0f)
                RevealRemaining = MathF.Max(0f, RevealRemaining - dt);

            if (sim == null || !sim.IsAuthority) return;

            var ownerHero = sim.GetHero(trapUnit);
            if (ownerHero == null || ownerHero.Loadout != Loadouts.Hassan)
            {
                DisarmAndRemove(trapUnit);
                return;
            }

            if (AttachedPropId >= 0 && !sim.IsMapPropAtOrigin(AttachedPropId))
            {
                Vector2 cuePos = SurfacePosition;
                DisarmAndRemove(trapUnit);
                NotifyConsumedAndEmitDestroyed(sim, trapUnit, cuePos);
                return;
            }

            bool requirePoisoned = !(HassanTalents.Has(ownerHero, HassanTalents.AmbushWeb) && IsStealthedFor(trapUnit));
            Unit victim = FindNearestTargetEnemy(sim, ownerHero, trapUnit.Position, TriggerRadius, requirePoisoned);
            if (victim == null) return;

            Vector2 fireOrigin = trapUnit.Position;
            Vector2 fireDir = Simulation.SafeForwardOr(victim.Position - fireOrigin, OutwardNormal);
            Vector2 cuePos2 = SurfacePosition;

            DisarmAndRemove(trapUnit);

            var hq = HassanQ.Of(ownerHero);
            if (hq != null)
            {
                int qIdx = ownerHero.abilities.IndexOf(hq);
                using (sim.Acting(ownerHero, qIdx))
                    hq.FireTrapDirk(sim, ownerHero, fireOrigin, fireDir);
            }

            var hf = HassanF.Of(ownerHero);
            hf?.NotifyTrapConsumed(sim, ownerHero);
            hf?.EmitTrapCue(sim, ownerHero, HassanCues.TrapTriggered, cuePos2);
        }

        static Unit FindNearestTargetEnemy(Simulation sim, Unit ownerHero, Vector2 trapPos, float radius, bool requirePoisoned)
        {
            float r2 = radius * radius;
            Unit bestHero = null;
            float bestHeroD2 = float.PositiveInfinity;
            Unit bestOther = null;
            float bestOtherD2 = float.PositiveInfinity;

            var units = sim.Units;
            var nav = sim.Nav;
            bool hasNav = nav != null && nav.IsLoaded;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.IgnoresGroundObjectTriggers || u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective) continue;
                if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active) continue;
                if (!sim.CanHitEnemy(ownerHero, u, isDirect: false)) continue;

                if (requirePoisoned)
                {
                    var pm = HassanPoisonModifier.Of(u);
                    if (pm == null || pm.EffectivePoisonedHp <= 0.5f) continue;
                }

                float d2 = Vector2.DistanceSquared(trapPos, u.Position);
                if (d2 > r2) continue;

                // Ensure the trap does not waste its shot straight into a solid wall or building behind it
                // (while never blinding tree-mounted traps on their own NavTree cell or low street props).
                if (hasNav && d2 > 36f * 36f && SegmentHitsSolidWallOrBuilding(nav, trapPos, u.Position))
                    continue;

                if (u.Kind == UnitKind.Hero)
                {
                    if (d2 < bestHeroD2) { bestHeroD2 = d2; bestHero = u; }
                }
                else if (d2 < bestOtherD2)
                {
                    bestOtherD2 = d2;
                    bestOther = u;
                }
            }
            return bestHero ?? bestOther;
        }

        static bool SegmentHitsSolidWallOrBuilding(MapNavGrid nav, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float len = delta.Length();
            if (!(len > 24f)) return false;
            Vector2 dir = delta / len;
            // Skip the first 22 u right at the mounted surface so a wall-flush trap does not self-occlude on its anchor cell.
            const float StartOffset = 22f;
            const float Step = 16f;
            for (float d = StartOffset; d < len - 12f; d += Step)
            {
                Vector2 pt = from + dir * d;
                nav.CellOf(pt.X, pt.Y, out int col, out int row);
                if (nav.GetBuildingIdAtCell(col, row) >= 0 || nav.IsSolidWallAt(pt.X, pt.Y))
                    return true;
            }
            return false;
        }

        void NotifyConsumedAndEmitDestroyed(Simulation sim, Unit trapUnit, Vector2 cuePos)
        {
            var ownerHero = sim.GetHero(trapUnit);
            if (ownerHero != null)
            {
                var hf = HassanF.Of(ownerHero);
                hf?.NotifyTrapConsumed(sim, ownerHero);
                hf?.EmitTrapCue(sim, ownerHero, HassanCues.TrapDestroyed, cuePos);
            }
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            Armed = false;
            RevealRemaining = 0f;
            RevealTotal = 5.0f;
            TriggerRadius = 500f;
            SurfacePosition = default;
            OutwardNormal = Vector2.UnitX;
            SurfaceKind = HassanTrapSurfaceKind.Wall;
            AttachedPropId = -1;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (Armed) flags |= 1 << 0;
            flags |= (byte)(((byte)SurfaceKind & 0x03) << 1);
            w.Write(flags);
            if (!Armed) return;

            w.Write(RevealRemaining);
            w.Write(RevealTotal);
            w.Write(TriggerRadius);
            w.Write(SurfacePosition.X);
            w.Write(SurfacePosition.Y);
            w.Write(OutwardNormal.X);
            w.Write(OutwardNormal.Y);
            w.Write(AttachedPropId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x07) != 0)
                throw new InvalidDataException("Bad HassanKnifeTrapAbility flags.");

            bool armed = (flags & (1 << 0)) != 0;
            byte kindByte = (byte)((flags >> 1) & 0x03);
            if (kindByte > (byte)HassanTrapSurfaceKind.Tree)
                throw new InvalidDataException("Bad HassanKnifeTrapAbility surface kind.");

            if (!armed)
            {
                ResetSnapshotState();
                return;
            }

            float rem = r.ReadSingle();
            float total = r.ReadSingle();
            float trig = r.ReadSingle();
            var surf = new Vector2(r.ReadSingle(), r.ReadSingle());
            var norm = new Vector2(r.ReadSingle(), r.ReadSingle());
            short propId = r.ReadInt16();

            if (!(rem >= 0f && rem <= 60f)
                || !(total >= 0f && total <= 60f)
                || !(trig > 0f && trig <= 5000f)
                || !Simulation.IsFinite(surf)
                || !Simulation.IsFinite(norm)
                || propId < -1)
                throw new InvalidDataException("Bad HassanKnifeTrapAbility state.");

            Armed = true;
            SurfaceKind = (HassanTrapSurfaceKind)kindByte;
            RevealRemaining = rem;
            RevealTotal = total;
            TriggerRadius = trig;
            SurfacePosition = surf;
            OutwardNormal = norm.LengthSquared() > 1e-4f ? Vector2.Normalize(norm) : Vector2.UnitX;
            AttachedPropId = propId;
        }
    }
}
