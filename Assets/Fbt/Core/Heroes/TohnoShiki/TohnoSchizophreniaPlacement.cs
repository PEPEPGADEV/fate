using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Spatial queries, Fog-of-War spawn placement, and proximity helpers used by
    /// <see cref="TohnoSchizophreniaState"/> (Chairs, Fake Gank, Fake Squashes, Invisible Big Bob, Silhouette Gaze).
    /// </summary>
    internal static class TohnoSchizophreniaPlacement
    {
        internal static bool TryFindNearestLivePropOrBuilding(Simulation sim, Vector2 pos, float radius, out Vector2 nearestPos)
        {
            nearestPos = default;
            if (sim == null) return false;
            float bestEdgeDist = float.PositiveInfinity;
            bool found = false;
            float rSq = radius * radius;
            if (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                var enumerator = sim.Nav.QueryPropsInRadius(pos, radius);
                while (enumerator.MoveNext())
                {
                    int id = enumerator.Current;
                    if ((uint)id >= (uint)props.Length) continue;
                    var dp = sim.FindDynamicProp(id);
                    if (dp != null)
                    {
                        if (dp.State == DynamicPropState.Broken || dp.State == DynamicPropState.InFlight)
                            continue;
                        float reach = radius + dp.Radius;
                        float dSq = Vector2.DistanceSquared(pos, dp.Position);
                        if (dSq <= reach * reach)
                        {
                            float edgeDist = MathF.Sqrt(dSq) - dp.Radius;
                            if (edgeDist < bestEdgeDist)
                            {
                                bestEdgeDist = edgeDist;
                                nearestPos = dp.Position;
                                found = true;
                            }
                        }
                        continue;
                    }
                    var p = props[id];
                    if (MapPropDef.IsProceduralClutterKind(p.Kind) && !sim.HasInteractivePropBatter())
                        continue;
                    float pReach = radius + p.SpatialExtent;
                    float pDistSq = Vector2.DistanceSquared(pos, p.Position);
                    if (pDistSq <= pReach * pReach)
                    {
                        float edgeDist = MathF.Sqrt(pDistSq) - p.SpatialExtent;
                        if (edgeDist < bestEdgeDist)
                        {
                            bestEdgeDist = edgeDist;
                            nearestPos = p.Position;
                            found = true;
                        }
                    }
                }
            }
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (!dp.IsTemporary || dp.State == DynamicPropState.Broken || dp.State == DynamicPropState.InFlight)
                    continue;
                float reach = radius + dp.Radius;
                float dSq = Vector2.DistanceSquared(pos, dp.Position);
                if (dSq <= reach * reach)
                {
                    float edgeDist = MathF.Sqrt(dSq) - dp.Radius;
                    if (edgeDist < bestEdgeDist)
                    {
                        bestEdgeDist = edgeDist;
                        nearestPos = dp.Position;
                        found = true;
                    }
                }
            }
            // Buildings also transform into giant chairs during the Chairs vision — check proximity to building walls.
            if (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.BuildingCount > 0)
            {
                byte casterZone = sim.Nav.ZoneId(pos.X, pos.Y);
                float cellHalf = sim.Nav.Cell * 0.5f;
                int bCount = sim.Nav.BuildingCount;
                for (int b = 0; b < bCount; b++)
                {
                    var bldg = sim.Nav.GetBuilding(b);
                    if (bldg == null || bldg.Zone != casterZone) continue;
                    if (bldg.AabbDistanceSq(pos) > rSq) continue;
                    float dSq = bldg.DistanceToEdgeSq(pos, cellHalf, out var wallPoint);
                    if (dSq <= rSq)
                    {
                        float edgeDist = MathF.Sqrt(dSq);
                        if (edgeDist < bestEdgeDist)
                        {
                            bestEdgeDist = edgeDist;
                            nearestPos = wallPoint;
                            found = true;
                        }
                    }
                }
            }
            return found;
        }

        internal static int SpawnFakeSquashesInFog(
            Simulation sim, Unit caster, int desiredCount, int maxActive,
            float minDist, float maxDist, float lifetime, bool forceSandbox)
        {
            int existing = sim.CountActiveHallucinationSquashes(caster.Id, regularOnly: true);
            int room = forceSandbox ? Math.Clamp(desiredCount, 1, 6) : Math.Max(0, maxActive - existing);
            int targetCount = Math.Min(Math.Clamp(desiredCount, 1, 6), room);
            if (targetCount <= 0) return 0;

            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte casterZone = hasNav ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneOutside;
            float visionR = Math.Max(450f, sim.GetUnitVision(caster).MaxRadius);
            float minHeroDist = Math.Max(minDist, ItemCatalog.SquashDetectionRadius + 130f);
            float minHeroDistSq = minHeroDist * minHeroDist;
            const float MinSep = 420f;
            float minSepSq = MinSep * MinSep;

            Span<Vector2> placed = stackalloc Vector2[8];
            int placedCount = 0;
            var fwd = Simulation.SafeForward(caster);
            float fwdAngle = MathF.Atan2(fwd.Y, fwd.X);

            for (int idx = 0; idx < targetCount; idx++)
            {
                float sectorAngle = idx == 0
                    ? fwdAngle
                    : fwdAngle + (idx / (float)targetCount) * (MathF.PI * 2f);

                for (int attempt = 0; attempt < 24; attempt++)
                {
                    bool nearCornerPass = attempt < 12;
                    float jitterRoll = sim.Roll(caster, 730 + idx * 53 + attempt * 2);
                    float distRoll = sim.Roll(caster, 731 + idx * 53 + attempt * 2);

                    float angle = nearCornerPass
                        ? fwdAngle + (jitterRoll * 2f - 1f) * 1.85f + attempt * 0.42f
                        : sectorAngle + (jitterRoll * 2f - 1f) * 0.95f + (attempt - 12) * 0.52f;

                    float dMin, dMax;
                    if (hasNav)
                    {
                        if (nearCornerPass)
                        {
                            dMin = minHeroDist;
                            dMax = Math.Max(visionR + 320f, 1550f);
                        }
                        else
                        {
                            dMin = Math.Max(visionR + 120f, 1180f);
                            dMax = Math.Max(dMin + 650f, maxDist);
                        }
                    }
                    else
                    {
                        dMin = Math.Max(visionR + 140f, minHeroDist);
                        dMax = Math.Max(dMin + 450f, maxDist);
                    }

                    float dist = dMin + distRoll * Math.Max(1f, dMax - dMin);
                    var raw = caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
                    Vector2 cand;
                    if (hasNav)
                    {
                        if (!sim.Nav.IsWalkablePoint(raw.X, raw.Y)) continue;
                        if (casterZone != MapNavGrid.ZoneOutside && sim.Nav.ZoneId(raw.X, raw.Y) != casterZone) continue;
                        if (sim.HasSightFor(caster, raw)) continue;
                        cand = raw;
                    }
                    else
                    {
                        cand = sim.ClampBlink(caster.Position, raw);
                    }

                    if (Vector2.DistanceSquared(caster.Position, cand) < minHeroDistSq)
                        continue;

                    bool crowded = false;
                    for (int p = 0; p < placedCount; p++)
                    {
                        if (Vector2.DistanceSquared(placed[p], cand) < minSepSq)
                        {
                            crowded = true;
                            break;
                        }
                    }
                    if (!crowded)
                    {
                        for (int u = 0; u < sim.Units.Count; u++)
                        {
                            var unit = sim.Units[u];
                            if (!unit.IsAlive || unit.Loadout != Loadouts.Squash) continue;
                            if (Vector2.DistanceSquared(unit.Position, cand) < minSepSq)
                            {
                                crowded = true;
                                break;
                            }
                        }
                    }
                    if (crowded) continue;

                    placed[placedCount++] = cand;
                    break;
                }
            }

            for (int i = 0; i < placedCount; i++)
                sim.SpawnHallucinationSquash(caster, placed[i], lifetime);

            return placedCount;
        }

        internal static Vector2 PickInvisibleBigBobSpawn(Simulation sim, Unit caster, float spawnMinDist, float spawnMaxDist, bool forceSandbox)
        {
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte casterZone = hasNav ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneOutside;
            var fwd = Simulation.SafeForward(caster);
            float backAngle = MathF.Atan2(-fwd.Y, -fwd.X);

            float p1Min = forceSandbox ? 1400f : spawnMinDist;
            float p1Max = forceSandbox ? 2200f : Math.Max(spawnMinDist + 400f, spawnMaxDist);

            for (int pass = 0; pass < 3; pass++)
            {
                bool requireFog = hasNav && pass < 2;
                float dMin = pass == 0
                    ? p1Min
                    : (pass == 1 ? (forceSandbox ? 1000f : MathF.Max(1800f, p1Min * 0.70f))
                        : (forceSandbox ? 850f : MathF.Max(1600f, p1Min * 0.65f)));
                float dMax = pass == 0
                    ? p1Max
                    : (pass == 1 ? (forceSandbox ? 1500f : p1Min)
                        : (forceSandbox ? 1400f : p1Max));

                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float aRoll = sim.Roll(caster, 770 + pass * 53 + attempt * 2);
                    float dRoll = sim.Roll(caster, 771 + pass * 53 + attempt * 2);
                    float angle = attempt < 12
                        ? backAngle + (aRoll * 2f - 1f) * 1.45f
                        : backAngle + (aRoll * 2f - 1f) * MathF.PI;
                    float dist = dMin + dRoll * Math.Max(1f, dMax - dMin);
                    var raw = caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;

                    if (hasNav)
                    {
                        if (!sim.Nav.IsWalkablePoint(raw.X, raw.Y)) continue;
                        if (casterZone != MapNavGrid.ZoneOutside && sim.Nav.ZoneId(raw.X, raw.Y) != casterZone) continue;
                        if (requireFog && sim.HasSightFor(caster, raw)) continue;
                        return raw;
                    }
                    return sim.ClampBlink(caster.Position, raw);
                }
            }

            return TohnoShikiD.SettleLanding(sim, caster.Position - fwd * (forceSandbox ? 1100f : MathF.Max(1800f, p1Min * 0.75f)), caster.Position);
        }

        internal static bool HasOtherHeroWithin(Simulation sim, Unit caster, float radius, bool alliesOnly)
        {
            float rSq = radius * radius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                if (alliesOnly && u.Team != caster.Team) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) <= rSq)
                    return true;
            }
            return false;
        }

        internal static Unit FindNearestAllyHero(Simulation sim, Unit caster, float radius)
        {
            float bestSq = radius * radius;
            Unit best = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Team != caster.Team || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        internal static Unit FindNearestAnyOtherHero(Simulation sim, Unit caster, float radius, bool visibleOnly = false)
        {
            float bestSq = radius * radius;
            Unit best = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u == caster || u.Kind != UnitKind.Hero) continue;
                if (u.IsHiddenFromMap) continue;
                if (visibleOnly && u.Team != caster.Team && !sim.IsVisibleTo(u, caster)) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        internal static Unit PickFakeGankMimic(Simulation sim, Unit caster)
        {
            int hiddenCount = 0;
            int totalCount = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.Team == caster.Team || u.Kind != UnitKind.Hero) continue;
                totalCount++;
                if (!sim.IsVisibleTo(u, caster))
                    hiddenCount++;
            }
            if (totalCount == 0) return null;
            bool preferHidden = hiddenCount > 0;
            int poolCount = preferHidden ? hiddenCount : totalCount;
            int targetIdx = Math.Clamp((int)(sim.Roll(caster, 722) * poolCount), 0, poolCount - 1);
            int seen = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.Team == caster.Team || u.Kind != UnitKind.Hero) continue;
                if (preferHidden && sim.IsVisibleTo(u, caster)) continue;
                if (seen == targetIdx) return u;
                seen++;
            }
            return null;
        }

        internal static Vector2 PickFlankAnchor(Simulation sim, Unit caster, float minDist, float maxDist)
        {
            var fwd = Simulation.SafeForward(caster);
            float dist = minDist + sim.Roll(caster, 723) * Math.Max(1f, maxDist - minDist);
            float horizSide = MathF.Abs(fwd.X) > 0.25f
                ? (fwd.X >= 0f ? 1f : -1f)
                : (sim.Roll(caster, 724) < 0.5f ? -1f : 1f);
            float tilt = (sim.Roll(caster, 725) * 2f - 1f) * 0.48f;
            float angle = (horizSide >= 0f ? 0f : MathF.PI) + tilt;
            return caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
        }

        internal static Vector2 PickFakeGankSpawn(Simulation sim, Unit caster, float minDist, float maxDist, List<Vector2> outWaypoints)
        {
            outWaypoints?.Clear();
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            var fwd = Simulation.SafeForward(caster);
            float fwdAngle = MathF.Atan2(fwd.Y, fwd.X);
            float sideSign = sim.Roll(caster, 726) < 0.5f ? 1f : -1f;

            if (hasNav)
            {
                byte casterZone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
                float sightR = Math.Max(550f, sim.GetUnitVision(caster).MaxRadius);
                var tmpPath = new List<Vector2>(24);

                for (int pass = 0; pass < 2; pass++)
                {
                    bool requireFog = pass == 0;
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        float offset = sideSign * (0.45f + (attempt % 8) * 0.36f) + (attempt >= 8 ? MathF.PI : 0f);
                        float a = fwdAngle + offset;
                        float dist = requireFog
                            ? (attempt < 8 ? Math.Clamp(minDist + (attempt % 4) * 110f, 700f, sightR + 220f) : sightR + 90f + (attempt % 4) * 75f)
                            : (minDist + sim.Roll(caster, 727 + attempt) * Math.Max(1f, maxDist - minDist));
                        var cand = caster.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dist;
                        if (!sim.Nav.IsWalkablePoint(cand.X, cand.Y)) continue;
                        if (sim.Nav.ZoneId(cand.X, cand.Y) != casterZone) continue;
                        bool inFog = !sim.HasSightFor(caster, cand);
                        if (requireFog && !inFog) continue;

                        if (!sim.TryFindNavPath(cand, caster.Position, tmpPath, out var firstWp))
                            continue;
                        tmpPath.Insert(0, firstWp);
                        float pathLen = ComputePathLength(cand, tmpPath, caster.Position);
                        if (pathLen > 1650f) continue;

                        if (outWaypoints != null)
                        {
                            outWaypoints.Clear();
                            outWaypoints.AddRange(tmpPath);
                        }
                        return cand;
                    }
                }
            }

            float baseAngle = fwdAngle + sideSign * (0.65f + sim.Roll(caster, 728) * 1.15f);
            float openDist = minDist + sim.Roll(caster, 727) * Math.Max(1f, maxDist - minDist);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float a = baseAngle + attempt * (MathF.PI / 3f);
                var cand = caster.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * openDist;
                if (hasNav)
                {
                    if (sim.Nav.IsWalkablePoint(cand.X, cand.Y))
                        return cand;
                }
                else
                {
                    return sim.ClampBlink(caster.Position, cand);
                }
            }
            var fallback = caster.Position + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * minDist;
            return TohnoShikiD.SettleLanding(sim, fallback, caster.Position);
        }

        internal static Vector2 PickBlackoutSafeLamp(Simulation sim, Unit caster, float minDist, float maxDist)
        {
            if (sim == null || caster == null) return default;
            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            byte casterZone = hasNav ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneArena;
            float ideal = 0.5f * (minDist + maxDist);

            if (hasNav && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                float bestScore = float.PositiveInfinity;
                Vector2 bestPos = default;
                bool found = false;
                var enumerator = sim.Nav.QueryPropsInRadius(caster.Position, maxDist + 140f);
                while (enumerator.MoveNext())
                {
                    int id = enumerator.Current;
                    if ((uint)id >= (uint)props.Length) continue;
                    var p = props[id];
                    if (p.Kind != MapPropKind.StreetLamp) continue;
                    var dp = sim.FindDynamicProp(id);
                    if (dp != null && (dp.State == DynamicPropState.Broken || dp.State == DynamicPropState.InFlight))
                        continue;
                    float dist = Vector2.Distance(caster.Position, p.Position);
                    if (dist < minDist - 70f || dist > maxDist + 120f) continue;
                    if (sim.Nav.ZoneId(p.Position.X, p.Position.Y) != casterZone) continue;
                    var walkNear = sim.Nav.NearestFree(p.Position, casterZone);
                    if (Vector2.DistanceSquared(walkNear, p.Position) > 130f * 130f) continue;
                    float score = MathF.Abs(dist - ideal);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPos = walkNear;
                        found = true;
                    }
                }
                if (found)
                    return bestPos;
            }

            var fwd = Simulation.SafeForward(caster);
            float baseAngle = MathF.Atan2(fwd.Y, fwd.X) + (sim.Roll(caster, 770) * 2f - 1f) * MathF.PI;
            float targetDist = minDist + sim.Roll(caster, 771) * Math.Max(1f, maxDist - minDist);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float a = baseAngle + attempt * (MathF.PI / 5f);
                var cand = caster.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * targetDist;
                if (hasNav)
                {
                    if (sim.Nav.IsWalkablePoint(cand.X, cand.Y) && sim.Nav.ZoneId(cand.X, cand.Y) == casterZone)
                        return cand;
                }
                else
                {
                    return sim.ClampBlink(caster.Position, cand);
                }
            }
            var fallback = caster.Position + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * minDist;
            return TohnoShikiD.SettleLanding(sim, fallback, caster.Position);
        }

        static float ComputePathLength(Vector2 start, List<Vector2> waypoints, Vector2 fallbackGoal)
        {
            float sum = 0f;
            var cur = start;
            if (waypoints != null && waypoints.Count > 0)
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    sum += Vector2.Distance(cur, waypoints[i]);
                    cur = waypoints[i];
                }
            }
            sum += Vector2.Distance(cur, fallbackGoal);
            return sum;
        }
    }
}
