using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Shared pure-Core building-rift geometry and terrain-bypass helpers used by both
    /// Satsujinki's Mystic Eyes (<see cref="TohnoShikiCombo"/>) and the Mansion victory trophy
    /// (<see cref="ItemId.Nanatsuyoru"/> via <see cref="BuildingRiftModifier"/>).
    /// </summary>
    public static class BuildingRiftGeometry
    {
        public const float DefaultRiftDuration = 5.0f;
        public const float DefaultRiftHalfWidth = 115f;

        /// <summary>
        /// Single source of truth for the shared building-rift pool: true when <paramref name="unit"/>
        /// can currently see and traverse ALL open building rifts (either carrying <see cref="ItemId.Nanatsuyoru"/>
        /// or perceiving rifts via an active <see cref="IBuildingRiftAbility"/> such as Satsujinki's Mystic Eyes).
        /// </summary>
        public static bool CanAccessBuildingRifts(Unit unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            if (unit.HasItem(ItemId.Nanatsuyoru)) return true;
            if (BuildingRiftModifier.Of(unit)?.HasActiveRifts == true) return true;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
                if (abs[i] is IBuildingRiftAbility bra && bra.CanPerceiveBuildingRifts(unit))
                    return true;
            return false;
        }

        /// <summary>
        /// Safely ejects any living hero standing inside unwalkable terrain after a shared building rift closes
        /// (or when a unit loses rift access while inside a building).
        /// </summary>
        internal static void EjectStuckUnitsFromClosedRifts(Simulation sim)
        {
            if (sim == null || sim.Nav == null || !sim.Nav.IsLoaded) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Kind != UnitKind.Hero) continue;
                if (u.Dash != null || u.Knockback != null || u.HasFreePathing || u.IsHiddenFromMap) continue;
                if (sim.IsPointInTerrainBypass(u, u.Position)) continue;
                if (sim.Nav.IsWalkablePoint(u.Position.X, u.Position.Y)) continue;
                sim.SettleAfterFreePathing(u);
                u.MoveTarget = null;
                u.moveWaypoints.Clear();
            }
        }

        /// <summary>
        /// True when <paramref name="building"/> is a sliceable Fuyuki arena building
        /// (not a steep multi-terrace cliff retaining structure or out-of-arena boundary).
        /// </summary>
        public static bool CanSliceBuildingDef(Simulation sim, MapBuildingDef building)
        {
            if (sim == null || sim.Nav == null || !sim.Nav.IsLoaded || building == null)
                return false;
            if (building.Zone != MapNavGrid.ZoneArena)
                return false;
            if (building.ApproxRadius < 150f || building.ApproxRadius > 2000f
                || building.EdgeCellCenters == null || building.EdgeCellCenters.Length < 4
                || building.ExitPoints == null || building.ExitPoints.Length == 0)
                return false;

            // Skip steep multi-terrace/cliff retaining structures whose perimeter ground heights vary dramatically.
            float minExitH = float.PositiveInfinity;
            float maxExitH = float.NegativeInfinity;
            for (int i = 0; i < building.ExitPoints.Length; i++)
            {
                var ep = building.ExitPoints[i];
                float h = sim.Nav.GroundHeight(ep.X, ep.Y);
                if (h < minExitH) minExitH = h;
                if (h > maxExitH) maxExitH = h;
            }
            return maxExitH - minExitH <= 180f;
        }

        /// <summary>
        /// Computes a walkable entry-to-exit chord across <paramref name="building"/> through
        /// <paramref name="probePoint"/> along <paramref name="dir"/>.
        /// </summary>
        public static bool TryComputeSlice(
            Simulation sim,
            MapBuildingDef building,
            Vector2 probePoint,
            Vector2 dir,
            float halfWidth,
            out Vector2 entryA,
            out Vector2 exitB,
            out Vector2 cutOrigin,
            out Vector2 cutDir,
            bool relaxProbeTolerance = false)
        {
            entryA = default;
            exitB = default;
            cutOrigin = default;
            cutDir = Vector2.UnitX;

            if (!CanSliceBuildingDef(sim, building))
                return false;

            cutDir = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : Vector2.UnitX;
            var right = new Vector2(-cutDir.Y, cutDir.X);
            float minPerp = float.PositiveInfinity;
            float maxPerp = float.NegativeInfinity;
            for (int i = 0; i < building.EdgeCellCenters.Length; i++)
            {
                float p = Vector2.Dot(building.EdgeCellCenters[i] - building.Center, right);
                if (p < minPerp) minPerp = p;
                if (p > maxPerp) maxPerp = p;
            }
            float spanWidth = maxPerp - minPerp;
            float rawPerp = Vector2.Dot(probePoint - building.Center, right);
            float perpOffset;
            if (spanWidth < halfWidth * 2.0f)
            {
                perpOffset = 0f;
            }
            else
            {
                float margin = MathF.Min(spanWidth * 0.35f, halfWidth * 0.75f);
                perpOffset = Math.Clamp(rawPerp, minPerp + margin, maxPerp - margin);
            }
            if (!relaxProbeTolerance && MathF.Abs(rawPerp - perpOffset) > halfWidth + 72f)
                return false;

            var anchor = building.Center + right * perpOffset;
            float scanMax = building.ApproxRadius + 80f;
            const float ScanStep = 16f;
            float firstHitT = float.PositiveInfinity;
            float lastHitT = float.NegativeInfinity;
            for (float t = -scanMax; t <= scanMax; t += ScanStep)
            {
                var pt = anchor + cutDir * t;
                sim.Nav.CellOf(pt.X, pt.Y, out int col, out int row);
                if (sim.Nav.GetBuildingIdAtCell(col, row) == building.Id)
                {
                    if (t < firstHitT) firstHitT = t;
                    if (t > lastHitT) lastHitT = t;
                }
            }
            if (firstHitT > lastHitT)
                return false;

            bool foundEntry = false, foundExit = false;
            for (float t = firstHitT - ScanStep; t >= firstHitT - 280f; t -= ScanStep)
            {
                var pt = anchor + cutDir * t;
                if (sim.Nav.IsTraversableInZone(pt.X, pt.Y, building.Zone))
                {
                    entryA = pt;
                    var ext = pt - cutDir * 24f;
                    if (sim.Nav.IsTraversableInZone(ext.X, ext.Y, building.Zone))
                        entryA = ext;
                    foundEntry = true;
                    break;
                }
            }
            for (float t = lastHitT + ScanStep; t <= lastHitT + 280f; t += ScanStep)
            {
                var pt = anchor + cutDir * t;
                if (sim.Nav.IsTraversableInZone(pt.X, pt.Y, building.Zone))
                {
                    exitB = pt;
                    var ext = pt + cutDir * 24f;
                    if (sim.Nav.IsTraversableInZone(ext.X, ext.Y, building.Zone))
                        exitB = ext;
                    foundExit = true;
                    break;
                }
            }
            if (!foundEntry || !foundExit)
                return false;

            float chordLen = Vector2.Distance(entryA, exitB);
            if (chordLen < 64f || chordLen > building.ApproxRadius * 2.6f + 420f)
                return false;

            // Both entryA and exitB are verified walkable ZoneArena streets on opposite sides of this building;
            // verify the chord doesn't bridge across a completely different zone or far outside the building footprint.
            int checkSteps = Math.Max(4, (int)MathF.Ceiling(chordLen / 32f));
            const float PadBounds = 260f;
            float bMinX = building.Min.X - PadBounds, bMaxX = building.Max.X + PadBounds;
            float bMinY = building.Min.Y - PadBounds, bMaxY = building.Max.Y + PadBounds;
            for (int s = 1; s < checkSteps; s++)
            {
                var p = Vector2.Lerp(entryA, exitB, s / (float)checkSteps);
                if (p.X < bMinX || p.X > bMaxX || p.Y < bMinY || p.Y > bMaxY)
                    return false;
                byte z = sim.Nav.ZoneId(p.X, p.Y);
                if (z != MapNavGrid.ZoneOutside && z != building.Zone)
                    return false;
            }

            cutOrigin = (entryA + exitB) * 0.5f;
            return true;
        }

        public static bool IsPointInRifts(IReadOnlyList<BuildingRiftViewEntry> rifts, Vector2 point)
        {
            if (rifts == null || rifts.Count == 0) return false;
            for (int i = 0; i < rifts.Count; i++)
            {
                var r = rifts[i];
                float effR = r.HalfWidth + 8f;
                if (DistSqPointToSegment(point, r.EntryA, r.ExitB, out _) <= effR * effR)
                    return true;
            }
            return false;
        }

        public static bool TrySlideAlongRifts(
            IReadOnlyList<BuildingRiftViewEntry> rifts,
            Vector2 from,
            Vector2 goal,
            float budget,
            out Vector2 next,
            MapNavGrid nav = null)
        {
            next = from;
            if (rifts == null || rifts.Count == 0 || budget <= 1e-4f || !IsPointInRifts(rifts, from))
                return false;
            var toGoal = goal - from;
            float goalDistSq = toGoal.LengthSquared();
            if (goalDistSq <= 1e-4f) return false;
            var goalDir = toGoal / MathF.Sqrt(goalDistSq);

            Vector2 bestCand = from;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < rifts.Count; i++)
            {
                var r = rifts[i];
                float passR = r.HalfWidth + 8f;
                if (DistSqPointToSegment(from, r.EntryA, r.ExitB, out var closest) > passR * passR)
                    continue;
                // Prefer sliding toward whichever rift mouth brings us closer to the goal.
                float scoreA = Vector2.Distance(from, r.EntryA) + Vector2.Distance(r.EntryA, goal);
                float scoreB = Vector2.Distance(from, r.ExitB) + Vector2.Distance(r.ExitB, goal);
                var preferredExit = scoreA <= scoreB ? r.EntryA : r.ExitB;
                var toExit = preferredExit - from;
                var slideDir = toExit.LengthSquared() > 16f * 16f
                    ? Vector2.Normalize(toExit)
                    : (Vector2.Dot(goalDir, r.CutDir) >= 0f ? r.CutDir : -r.CutDir);

                var toCenter = closest - from;
                float centerDist = toCenter.Length();
                var moveDir = slideDir;
                if (centerDist > passR * 0.45f)
                    moveDir = Vector2.Normalize(slideDir + (toCenter / centerDist) * 0.55f);
                var cand = from + moveDir * budget;
                bool candOk = IsPointInRifts(rifts, cand) || (nav != null && nav.IsWalkablePoint(cand.X, cand.Y));
                if (!candOk) continue;

                // Score by progress toward preferred exit / goal so diagonal clicks never stall on corridor walls.
                float progress = MathF.Max(Vector2.Dot(cand - from, goalDir), Vector2.Dot(cand - from, slideDir) * 0.5f);
                if (progress > bestScore)
                {
                    bestScore = progress;
                    bestCand = cand;
                }
            }
            if (bestScore <= 1e-3f) return false;
            next = bestCand;
            return true;
        }

        public static bool TryBuildRiftBypassPath(
            Simulation sim,
            IReadOnlyList<BuildingRiftViewEntry> rifts,
            Vector2 from,
            Vector2 goal,
            List<Vector2> outWaypoints)
        {
            if (sim == null || sim.Nav == null || !sim.Nav.IsLoaded || rifts == null || rifts.Count == 0)
                return false;

            float directDist = Vector2.Distance(from, goal);
            if (directDist <= 8f) return false;

            bool fromOnWalkable = sim.Nav.IsWalkablePoint(from.X, from.Y);
            int bestIdx = -1;
            float bestTotal = float.PositiveInfinity;
            Vector2 bestEntry = default, bestExit = default;
            bool bestFromInside = false;
            bool bestGoalInside = false;
            bool bestNeedsNavToEntry = false;

            for (int i = 0; i < rifts.Count; i++)
            {
                var r = rifts[i];
                float passR = r.HalfWidth + 8f;

                float dFromSegSq = DistSqPointToSegment(from, r.EntryA, r.ExitB, out var fromClosest);
                float dGoalSegSq = DistSqPointToSegment(goal, r.EntryA, r.ExitB, out var goalClosest);
                bool fromInsideRift = dFromSegSq <= passR * passR;
                bool goalInsideRift = dGoalSegSq <= passR * passR;

                // Case 1: Physically inside the unwalkable building portion of this rift -> ALWAYS exit toward the best mouth (never U-turn!).
                if (fromInsideRift && !fromOnWalkable)
                {
                    if (goalInsideRift)
                    {
                        outWaypoints.Clear();
                        outWaypoints.Add(goal);
                        return true;
                    }
                    float costViaA = Vector2.Distance(from, r.EntryA) + Vector2.Distance(r.EntryA, goal);
                    float costViaB = Vector2.Distance(from, r.ExitB) + Vector2.Distance(r.ExitB, goal);
                    Vector2 chosenExit = costViaA <= costViaB ? r.EntryA : r.ExitB;
                    float total = MathF.Min(costViaA, costViaB);
                    if (total < bestTotal)
                    {
                        bestTotal = total;
                        bestIdx = i;
                        bestEntry = fromClosest;
                        bestExit = chosenExit;
                        bestFromInside = true;
                        bestGoalInside = false;
                        bestNeedsNavToEntry = false;
                    }
                    continue;
                }

                // Case 2: Goal is inside the rift while hero is outside -> enter via whichever mouth is closer to hero.
                if (goalInsideRift)
                {
                    float dA = Vector2.Distance(from, r.EntryA);
                    float dB = Vector2.Distance(from, r.ExitB);
                    Vector2 entry = dA <= dB ? r.EntryA : r.ExitB;
                    float dEntry = MathF.Min(dA, dB);
                    if (dEntry > 1400f) continue;
                    bool directEntry = dEntry <= passR + 24f || sim.Nav.TraceSegment(from, entry, out _);
                    float total = dEntry + Vector2.Distance(entry, goalClosest);
                    if (total < bestTotal)
                    {
                        bestTotal = total;
                        bestIdx = i;
                        bestEntry = entry;
                        bestExit = goalClosest;
                        bestFromInside = false;
                        bestGoalInside = true;
                        bestNeedsNavToEntry = !directEntry;
                    }
                    continue;
                }

                // Case 3: Both hero and goal are on walkable streets -> test BOTH crossing directions (A->B and B->A)
                // and only pick a rift when it actually crosses from hero's side to goal's side as a real shortcut.
                float through = Vector2.Distance(r.EntryA, r.ExitB);
                float costAB = Vector2.Distance(from, r.EntryA) + through + Vector2.Distance(r.ExitB, goal);
                float costBA = Vector2.Distance(from, r.ExitB) + through + Vector2.Distance(r.EntryA, goal);
                bool useAB = costAB <= costBA;
                Vector2 crossEntry = useAB ? r.EntryA : r.ExitB;
                Vector2 crossExit = useAB ? r.ExitB : r.EntryA;
                float crossTotal = useAB ? costAB : costBA;
                float crossDEntry = Vector2.Distance(from, crossEntry);
                float crossDExit = Vector2.Distance(crossExit, goal);

                if (crossDEntry > 1100f) continue;
                // Guard against routing backwards through a building when hero & goal are already on the same side!
                if (Vector2.Distance(from, crossExit) + 40f < crossDEntry) continue;
                if (Vector2.Distance(crossEntry, goal) + 40f < crossDExit) continue;
                if (crossTotal > directDist * 1.85f + 320f) continue;

                bool entryDirect = crossDEntry <= passR + 24f || sim.Nav.TraceSegment(from, crossEntry, out _);
                if (crossTotal < bestTotal)
                {
                    bestTotal = crossTotal;
                    bestIdx = i;
                    bestEntry = crossEntry;
                    bestExit = crossExit;
                    bestFromInside = false;
                    bestGoalInside = false;
                    bestNeedsNavToEntry = !entryDirect;
                }
            }

            if (bestIdx < 0) return false;
            outWaypoints.Clear();

            // 1. Approach to rift entry (using nav path if around a slight corner).
            if (!bestFromInside)
            {
                if (bestNeedsNavToEntry)
                {
                    var approach = new List<Vector2>(16);
                    if (!sim.TryFindNavPath(from, bestEntry, approach, out var firstApproach))
                        return false;
                    if (Vector2.DistanceSquared(from, firstApproach) > 16f * 16f)
                        outWaypoints.Add(firstApproach);
                    for (int k = 0; k < approach.Count; k++)
                        AppendWaypointIfDistinct(outWaypoints, approach[k]);
                }
                AppendWaypointIfDistinct(outWaypoints, bestEntry);
            }
            else if (Vector2.DistanceSquared(from, bestEntry) > 48f * 48f
                && Vector2.DistanceSquared(bestEntry, bestExit) > 32f * 32f
                && Vector2.Dot(bestEntry - from, bestExit - from) > 0f)
            {
                // Center slightly onto the rift axis only when moving forward toward the exit.
                AppendWaypointIfDistinct(outWaypoints, bestEntry);
            }

            // 2. Straight through the rift to exit.
            AppendWaypointIfDistinct(outWaypoints, bestExit);

            // 3. Continue from exit to final goal (using nav path if another obstacle lies beyond the exit).
            if (bestGoalInside)
            {
                AppendWaypointIfDistinct(outWaypoints, goal);
            }
            else if (Vector2.DistanceSquared(bestExit, goal) > 16f * 16f)
            {
                if (sim.Nav.TraceSegment(bestExit, goal, out _))
                {
                    AppendWaypointIfDistinct(outWaypoints, goal);
                }
                else
                {
                    var tail = new List<Vector2>(16);
                    if (sim.TryFindNavPath(bestExit, goal, tail, out var firstTail))
                    {
                        AppendWaypointIfDistinct(outWaypoints, firstTail);
                        for (int k = 0; k < tail.Count; k++)
                            AppendWaypointIfDistinct(outWaypoints, tail[k]);
                    }
                    else
                    {
                        AppendWaypointIfDistinct(outWaypoints, goal);
                    }
                }
            }

            return outWaypoints.Count > 0;
        }

        static void AppendWaypointIfDistinct(List<Vector2> list, Vector2 pt)
        {
            if (list.Count == 0 || Vector2.DistanceSquared(list[list.Count - 1], pt) > 16f * 16f)
                list.Add(pt);
        }

        public static float DistSqPointToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f) : 0f;
            closest = a + ab * t;
            return Vector2.DistanceSquared(p, closest);
        }
    }
}
