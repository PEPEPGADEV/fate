using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Lua DashManager + CombatColliderManager for dashes. Per tick: every dash moves inside its unit's step,
    // then dash-dash clashes resolve, then each moved dash resolves unit hits and ends (RunTick order).
    public sealed partial class Simulation
    {
        /// <summary>Dota DOTA_HULL_SIZE_HERO: every unit here is a hero.</summary>
        public const float HullRadius = 24f;
        const float MaxTrackDashDistanceSq = 2400f * 2400f;

        readonly List<(Unit unit, Vector2 at)> hitCandidates = new List<(Unit, Vector2)>();

        static float HitProgress(Vector2 point, Vector2 from, Vector2 delta, float lengthSq) =>
            lengthSq <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - from, delta) / lengthSq, 0f, 1f);

        static void SortHitCandidates(List<(Unit unit, Vector2 at)> candidates, Vector2 from, Vector2 delta, float lengthSq)
        {
            int count = candidates.Count;
            for (int i = 1; i < count; i++)
            {
                var key = candidates[i];
                float keyP = HitProgress(key.at, from, delta, lengthSq);
                int keyId = key.unit.Id;
                int j = i - 1;
                while (j >= 0)
                {
                    var cur = candidates[j];
                    float curP = HitProgress(cur.at, from, delta, lengthSq);
                    int cmp = curP != keyP ? curP.CompareTo(keyP) : cur.unit.Id.CompareTo(keyId);
                    if (cmp <= 0) break;
                    candidates[j + 1] = cur;
                    j--;
                }
                candidates[j + 1] = key;
            }
        }

        /// <summary>
        /// Lua DashManager:CreateLinear: moves the unit in a straight line to the destination, facing it.
        /// Hits call source.OnDashHit, the end calls source.OnDashFinish.
        /// </summary>
        public void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune = false) =>
            StartDash(unit, source, destination, speed, p, slowImmune, null);

        internal void StartDash(Unit unit, Ability source, Vector2[] waypoints, float speed, DashParams p) =>
            StartDash(unit, source, waypoints[0], speed, p, false, waypoints);

        internal static bool IsRootImmuneDash(Unit unit, DashState dash)
        {
            if (unit == null || dash == null) return false;
            if (unit.IsComboAnchored || unit.IsComboProtected) return true;
            if (dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.abilities.Count)
            {
                var ab = unit.abilities[dash.AbilityIndex];
                if (ab.IsCombo || ab.IgnoresStunDuringDash(unit, dash)) return true;
            }
            return false;
        }

        /// <summary>True when dashes cannot pass through buildings/walls (Round 10 Tohno Mansion event or Mansion interior zone).</summary>
        public bool AreDashesBlockedByBuildings(Unit unit = null) =>
            Rounds.TohnoMansionEvent.Active
            || (unit != null && Nav != null && Nav.IsLoaded && Nav.ZoneId(unit.Position.X, unit.Position.Y) == MapNavGrid.ZoneMansion);

        void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune, Vector2[] waypoints)
        {
            if (!unit.IsAlive || !(speed > 0f) || float.IsInfinity(speed) || !IsFinite(destination)
                || !float.IsFinite(p.Duration) || (waypoints == null && Vector2.Distance(unit.Position, destination) <= Epsilon)) return;
            if (unit.IsComboAnchored && (source == null || !source.AllowsDashWhileComboAnchored)) return;
            if (AreDashesBlockedByBuildings(unit) && (p.TerrainMode == DashTerrainMode.PassThrough || p.TerrainMode == DashTerrainMode.PassThroughAndSettle))
                p.TerrainMode = DashTerrainMode.Stop;
            bool rootedCandidate = unit.IsRooted && !unit.IsComboAnchored && !unit.IsComboProtected
                && (source == null || !source.IsCombo);
            if (!rootedCandidate) DisplaceUnit(unit, source);
            if (p.Level > 0)
            {
                int capped = ClampUnitLevelCap(unit, p.Level);
                if (capped < p.Level) { p.Level = capped; p.LevelClampDelta = 0; }
            }
            if (p.Level == 0 && !p.ClashesAtZeroLevel && source != null && source.HasCombatLevelFor(unit) && unit.CombatLevelBonus < 0)
                p.ClashesAtZeroLevel = true;
            unit.MoveTarget = null;
            int sourceIndex = unit.abilities.IndexOf(source);
            var dash = unit.ObtainDashForLaunch(destination, speed, sourceIndex, p);
            dash.From = unit.Position;
            dash.Cast = CurrentCast(unit, sourceIndex);
            if (Nav != null && Nav.IsLoaded)
            {
                Nav.ResolveZoneAndComponent(unit.Position, out byte startZone, out ushort startComp);
                dash.StartZone = startZone;
                dash.StartComponent = startComp;
            }
            if (waypoints != null)
            {
                dash.Waypoints = waypoints;
                dash.Segments ??= new List<DashSegment>();
                dash.RouteEndFacing = waypoints[waypoints.Length - 1]
                    - (waypoints.Length > 1 ? waypoints[waypoints.Length - 2] : unit.Position);
            }
            if (dash.Clock == null)
                dash.Clock = new AttackClock(nextAttackId++, slowImmune);
            else
                dash.Clock.ResetForLaunch(nextAttackId++, slowImmune);
            unit.Dash = dash;
            TrySlowAttack(dash.Clock, unit.Team, unit.Position, unit.Id);
            if (!p.KeepFacing) Face(unit, destination - unit.Position, instant: true);
            if (rootedCandidate && !IsRootImmuneDash(unit, dash))
                dash.PendingEnd = DashEnd.Interrupted;
        }

        void BeginDashTick()
        {
            deflectedDashUnitIds.Clear();
            foreach (var u in units)
                if (u.Dash is DashState d)
                {
                    d.From = u.Position;
                    d.Moved = d.Arrived = d.HitTerrain = false;
                    d.PendingEnd = null;
                    d.Segments?.Clear();
                }
        }

        static bool IgnoresTerrainDuringDash(DashState dash) =>
            dash.Params.TerrainMode == DashTerrainMode.PassThrough || dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle;

        static bool SlidesAlongTerrainDuringDash(DashState dash) =>
            dash.Params.TerrainMode == DashTerrainMode.Slide;

        // Advances along dir by step, sliding along MapNavGrid walls/corners instead of stopping on contact.
        internal static Vector2 SlideStep(MapNavGrid nav, Vector2 pos, Vector2 dir, float step) =>
            SlideStepCore(sim: null, unit: null, nav: nav, pos: pos, dir: dir, step: step, attackLevel: 0, attackLevelClampDelta: 0);

        // Instance SlideStep / SlidePath: respects both static MapNavGrid and dynamic obstacles (e.g. Rohan's ink walls),
        // letting attack steps whose level exceeds the wall shield shatter it while blocking equal/lower-LVL steps.
        internal Vector2 SlideStep(Unit unit, Vector2 pos, Vector2 dir, float step, int attackLevel = 0, int attackLevelClampDelta = 0) =>
            SlideStepCore(sim: this, unit: unit, nav: Nav, pos: pos, dir: dir, step: step, attackLevel: attackLevel, attackLevelClampDelta: attackLevelClampDelta);

        static Vector2 SlideStepCore(Simulation sim, Unit unit, MapNavGrid nav, Vector2 pos, Vector2 dir, float step, int attackLevel, int attackLevelClampDelta)
        {
            if (step <= 1e-4f || dir.LengthSquared() <= 1e-6f) return pos;
            dir = Vector2.Normalize(dir);
            var desired = pos + dir * step;
            float obsRadius = HullRadius * 0.65f;
            if (sim != null && attackLevel > 0)
                sim.TryBreachDynamicObstacles(unit, pos, desired, obsRadius, attackLevel, attackLevelClampDelta);

            bool hasNav = nav != null && nav.IsLoaded && (unit == null || !unit.HasFreePathing || (sim != null && sim.AreDashesBlockedByBuildings(unit)));
            Vector2 navSafe = desired;
            bool navBlocked = hasNav && !nav.TraceDashSegment(pos, desired, out navSafe);
            var navEnd = navBlocked ? navSafe : desired;

            if (sim != null && sim.TraceDynamicObstacleSegment(unit, pos, navEnd, obsRadius, out var obsSafe, out var obsNormal))
            {
                var rem = navEnd - obsSafe;
                if (rem.LengthSquared() > 1e-4f && obsNormal.LengthSquared() > 1e-6f)
                {
                    var tangent = new Vector2(-obsNormal.Y, obsNormal.X);
                    float slide = Vector2.Dot(rem, tangent);
                    if (MathF.Abs(slide) > 1e-3f)
                    {
                        var slid = obsSafe + tangent * slide;
                        if (hasNav && !nav.TraceDashSegment(obsSafe, slid, out slid))
                            { }
                        if (sim.TraceDynamicObstacleSegment(unit, obsSafe, slid, obsRadius, out var slideObsSafe, out _))
                            slid = slideObsSafe;
                        if (Vector2.DistanceSquared(obsSafe, slid) > 1e-4f)
                            return slid;
                    }
                }
                return obsSafe;
            }

            if (!navBlocked)
                return desired;

            float moved = Vector2.Distance(pos, navSafe);
            pos = navSafe;
            float remDist = step - moved;
            if (remDist <= 1e-4f) return pos;

            var best = pos;
            float bestDistSq = 0f;
            TryAxis(new Vector2(dir.X * remDist, 0f));
            TryAxis(new Vector2(0f, dir.Y * remDist));
            if (bestDistSq > 1e-4f) return best;

            ReadOnlySpan<float> sinVals = stackalloc float[] { 0.5f, 0.70710678f, 0.8660254f };
            ReadOnlySpan<float> cosVals = stackalloc float[] { 0.8660254f, 0.70710678f, 0.5f };
            for (int i = 0; i < sinVals.Length; i++)
            {
                float c = cosVals[i], s = sinVals[i];
                var left = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c);
                var right = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
                float dLeft = Probe(left, out var pLeft);
                float dRight = Probe(right, out var pRight);
                if (dLeft > 1e-4f || dRight > 1e-4f)
                    return dLeft >= dRight ? pLeft : pRight;
            }
            return pos;

            Vector2 TraceStep(Vector2 from, Vector2 to)
            {
                var end = nav.TraceDashSegment(from, to, out var s) ? to : s;
                if (sim != null && sim.TraceDynamicObstacleSegment(unit, from, end, obsRadius, out var obsEnd, out _))
                    end = obsEnd;
                return end;
            }

            void TryAxis(Vector2 delta)
            {
                if (delta.LengthSquared() <= 1e-6f) return;
                var end = TraceStep(pos, pos + delta);
                float d2 = Vector2.DistanceSquared(pos, end);
                if (d2 > bestDistSq) { bestDistSq = d2; best = end; }
            }

            float Probe(Vector2 probeDir, out Vector2 end)
            {
                float proj = MathF.Max(0f, Vector2.Dot(probeDir, dir));
                end = TraceStep(pos, pos + probeDir * (remDist * proj));
                return Vector2.DistanceSquared(pos, end);
            }
        }

        internal Vector2 SlidePath(Unit unit, Vector2 start, Vector2 dir, float distance, int attackLevel = 0, int attackLevelClampDelta = 0)
        {
            EnsureAbilityCapabilities();
            if ((Nav == null || !Nav.IsLoaded) && !anyDynamicTerrain)
                return distance > 1e-4f && dir.LengthSquared() > 1e-6f ? start + Vector2.Normalize(dir) * distance : start;
            return SlidePathCore(sim: this, unit: unit, nav: Nav, start: start, dir: dir, distance: distance, attackLevel: attackLevel, attackLevelClampDelta: attackLevelClampDelta);
        }

        internal static Vector2 SlidePath(MapNavGrid nav, Vector2 start, Vector2 dir, float distance)
        {
            if (nav == null || !nav.IsLoaded)
                return distance > 1e-4f && dir.LengthSquared() > 1e-6f ? start + Vector2.Normalize(dir) * distance : start;
            return SlidePathCore(sim: null, unit: null, nav: nav, start: start, dir: dir, distance: distance, attackLevel: 0, attackLevelClampDelta: 0);
        }

        static Vector2 SlidePathCore(Simulation sim, Unit unit, MapNavGrid nav, Vector2 start, Vector2 dir, float distance, int attackLevel, int attackLevelClampDelta)
        {
            if (distance <= 1e-4f || dir.LengthSquared() <= 1e-6f) return start;
            dir = Vector2.Normalize(dir);
            const float chunk = 16f;
            var pos = start;
            float remaining = distance;
            while (remaining > 1e-4f)
            {
                float step = MathF.Min(chunk, remaining);
                var next = SlideStepCore(sim, unit, nav, pos, dir, step, attackLevel, attackLevelClampDelta);
                if (Vector2.DistanceSquared(pos, next) <= 1e-6f) break;
                pos = next;
                remaining -= step;
            }
            return pos;
        }

        // Lua MoveDash: one straight step, clipped where the dash's duration runs out.
        void MoveDash(Unit unit, DashState dash, float dt)
        {
            float duration = Math.Min(dt, Math.Max(0f, dash.Params.Duration - dash.Elapsed));
            float step = dash.Speed * duration;
            float ramp = dash.Params.AccelerationDuration;
            if (ramp > 0f)
            {
                float rampFrom = Math.Min(ramp, dash.Elapsed), rampTo = Math.Min(ramp, dash.Elapsed + duration);
                step -= dash.Speed * (1f - dash.Params.AccelerationStart) * (rampTo - rampFrom) * (1f - (rampFrom + rampTo) / (2f * ramp));
            }
            dash.Elapsed += dt;
            dash.Moved = true;
            if (dash.Waypoints != null)
            {
                MoveRoutedDash(unit, dash, step, dash.Speed * dt);
                return;
            }
            if (dash.TargetUnitId >= 0)
            {
                var target = GetUnit(dash.TargetUnitId);
                if (target != null && !dash.Parried && IsHarmPrevented(unit, target))
                    dash.TargetUnitId = -1;
            }
            if (dash.TargetUnitId >= 0)
            {
                var target = GetUnit(dash.TargetUnitId);
                float maxDistSq = dash.MaxTrackDistance > 0f ? dash.MaxTrackDistance * dash.MaxTrackDistance : MaxTrackDashDistanceSq;
                if (target != null && target.IsAlive && !target.IsHiddenFromMap && !target.IsComboProtected
                    && Vector2.DistanceSquared(unit.Position, target.Position) <= maxDistSq)
                {
                    if (dash.TargetBehind)
                    {
                        var behindDir = -SafeForward(target);
                        var goal = target.Position + behindDir * dash.TargetStopDistance;
                        if (Nav != null && Nav.IsLoaded && !Nav.TraceDashSegment(target.Position, goal, out var safeBehind))
                            goal = safeBehind;
                        var toGoal = goal - unit.Position;
                        float distToGoal = toGoal.Length();
                        if (distToGoal <= 1f)
                        {
                            dash.Destination = goal;
                            dash.Arrived = true;
                            if (TryDirection(unit.Position, target.Position, out var toFace, out _))
                                Face(unit, toFace, instant: true);
                            return;
                        }
                        dash.Destination = goal;
                        if (!dash.Params.KeepFacing) Face(unit, toGoal / distToGoal, instant: true);
                    }
                    else
                    {
                        var toTarget = target.Position - unit.Position;
                        float distToTarget = toTarget.Length();
                        if (distToTarget <= dash.TargetStopDistance + 1f)
                        {
                            dash.Destination = unit.Position;
                            dash.Arrived = true;
                            return;
                        }
                        var dirToTarget = toTarget / distToTarget;
                        dash.Destination = target.Position - dirToTarget * dash.TargetStopDistance;
                        if (!dash.Params.KeepFacing) Face(unit, dirToTarget, instant: true);
                    }
                }
                else
                {
                    dash.TargetUnitId = -1;
                    dash.TargetBehind = false;
                    dash.MaxTrackDistance = 0f;
                }
            }
            var to = dash.Destination - unit.Position;
            float distance = to.Length();
            // Lua snaps the sub-unit rounding left on the last step onto the destination.
            bool arrived = distance <= step || distance - step < 1f;
            var dir = distance > 1e-4f ? to / distance : (unit.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(unit.Facing) : Vector2.UnitX);
            var desired = arrived ? dash.Destination : unit.Position + dir * step;
            if (!IgnoresTerrainDuringDash(dash)
                && TraceDynamicObstacleSegment(unit, unit.Position, desired, HullRadius * 0.65f, out var obsSafe, out var obsNormal))
            {
                if (SlidesAlongTerrainDuringDash(dash) && obsNormal.LengthSquared() > 1e-6f)
                {
                    var rem = desired - obsSafe;
                    var tangent = new Vector2(-obsNormal.Y, obsNormal.X);
                    var slid = obsSafe + tangent * Vector2.Dot(rem, tangent);
                    if (Nav == null || !Nav.IsLoaded || Nav.TraceDashSegment(obsSafe, slid, out slid))
                    {
                        if (TraceDynamicObstacleSegment(unit, obsSafe, slid, HullRadius * 0.65f, out var slideObsSafe, out _))
                            slid = slideObsSafe;
                        if (Vector2.DistanceSquared(unit.Position, slid) > 1e-4f)
                        {
                            dash.Destination += slid - desired;
                            unit.Position = slid;
                            if (arrived) dash.Arrived = true;
                            return;
                        }
                    }
                }
                unit.Position = obsSafe;
                dash.Arrived = true;
                dash.HitTerrain = true;
                return;
            }
            if (Nav != null && Nav.IsLoaded && !IgnoresTerrainDuringDash(dash))
            {
                bool mansionBlocked = AreDashesBlockedByBuildings(unit);
                bool navClear = mansionBlocked
                    ? Nav.TraceDashSegment(unit.Position, desired, out var safe)
                    : TraceDashSegmentWithTerrainBypass(unit, unit.Position, desired, out safe);
                if (!navClear)
                {
                    if (!mansionBlocked && !SlidesAlongTerrainDuringDash(dash)
                        && TryCarveTerrainBypassOnDash(unit, dash, unit.Position, safe, dir))
                    {
                        if (TraceDashSegmentWithTerrainBypass(unit, unit.Position, desired, out safe))
                        {
                            unit.Position = desired;
                            if (arrived) dash.Arrived = true;
                            return;
                        }
                    }
                    if (SlidesAlongTerrainDuringDash(dash))
                    {
                        var slid = SlideStep(unit, unit.Position, dir, arrived ? distance : step);
                        // Keep the remaining heading constant while counting down the dash distance along walls.
                        dash.Destination += slid - desired;
                        unit.Position = slid;
                        if (arrived) dash.Arrived = true;
                        return;
                    }
                    unit.Position = safe;
                    dash.Arrived = true;
                    dash.HitTerrain = true;
                    return;
                }
            }
            unit.Position = desired;
            if (arrived) dash.Arrived = true;
        }

        void MoveRoutedDash(Unit unit, DashState dash, float remaining, float tickDistance)
        {
            bool checkNav = Nav != null && Nav.IsLoaded && !IgnoresTerrainDuringDash(dash);
            float traveled = 0f, end = 0f;
            while (remaining > 0f && !dash.Arrived)
            {
                var from = unit.Position;
                var delta = dash.Destination - from;
                float distance = delta.Length();
                bool reached = distance - remaining < 1f;
                float step = reached ? distance : remaining;
                var desired = reached ? dash.Destination : (distance > 1e-4f ? from + delta / distance * step : from);
                Vector2 obsSafe = desired;
                bool hitDynObs = !IgnoresTerrainDuringDash(dash)
                    && TraceDynamicObstacleSegment(unit, from, desired, HullRadius * 0.65f, out obsSafe, out _);
                if (hitDynObs)
                {
                    unit.Position = obsSafe;
                    float safeDist = Vector2.Distance(from, obsSafe);
                    float start = end;
                    traveled += safeDist;
                    end = tickDistance > 0f ? Math.Min(1f, traveled / tickDistance) : 1f;
                    dash.Segments.Add(new DashSegment(from, unit.Position, start, end, dash.WaypointIndex));
                    dash.Arrived = true;
                    dash.HitTerrain = true;
                    break;
                }
                if (checkNav && !Nav.TraceDashSegment(from, desired, out var safe))
                {
                    unit.Position = safe;
                    float safeDist = Vector2.Distance(from, safe);
                    float start = end;
                    traveled += safeDist;
                    end = tickDistance > 0f ? Math.Min(1f, traveled / tickDistance) : 1f;
                    dash.Segments.Add(new DashSegment(from, unit.Position, start, end, dash.WaypointIndex));
                    remaining -= Math.Max(safeDist, Epsilon);
                    dash.Arrived = dash.WaypointIndex + 1 == dash.Waypoints.Length;
                    if (dash.Arrived) break;
                    dash.Destination = dash.Waypoints[++dash.WaypointIndex];
                    Face(unit, dash.Destination - unit.Position, instant: true);
                    continue;
                }
                unit.Position = desired;
                float segStart = end;
                traveled += step;
                end = tickDistance > 0f ? Math.Min(1f, traveled / tickDistance) : 1f;
                dash.Segments.Add(new DashSegment(from, unit.Position, segStart, end, dash.WaypointIndex));
                remaining -= step;
                if (!reached) break;
                dash.Arrived = dash.WaypointIndex + 1 == dash.Waypoints.Length;
                if (dash.Arrived) break;
                dash.Destination = dash.Waypoints[++dash.WaypointIndex];
                Face(unit, dash.Destination - unit.Position, instant: true);
            }
            if (end < 1f) dash.Segments.Add(new DashSegment(unit.Position, unit.Position, end, 1f, -1));
        }

        // Lua ContactTime: first t in [0, 1] of this tick's moves at which the two are within radius.
        internal static float? ContactTime(Vector2 aFrom, Vector2 aTo, Vector2 bFrom, Vector2 bTo, float radius)
        {
            var start = aFrom - bFrom;
            var delta = (aTo - aFrom) - (bTo - bFrom);
            float separation = start.LengthSquared() - radius * radius;
            if (separation <= 0f) return 0f;
            float lengthSquared = delta.LengthSquared();
            float dot = Vector2.Dot(start, delta);
            if (lengthSquared == 0f || dot >= 0f) return null;
            float discriminant = dot * dot - lengthSquared * separation;
            if (discriminant < 0f) return null;
            float t = separation / (-dot + MathF.Sqrt(discriminant));
            return t >= 0f && t <= 1f ? t : (float?)null;
        }

        void FinishDashes()
        {
            int count = units.Count;
            for (int i = 0; i < count; i++)
            {
                var u = units[i];
                var d = u.Dash;
                if (d == null) continue;
                if (!u.IsAlive) { EndDash(u, DashEnd.Interrupted); continue; }
                if (!(d.Moved || d.PendingEnd != null)) continue;
                if (d.PendingEnd is DashEnd end) { EndDash(u, end); continue; }
                if (IsEffectivelyStunned(u))
                {
                    if (d.Arrived || d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Stunned);
                    continue;
                }
                if (!d.Params.NoUnitHits)
                {
                    if (!d.IsRouted || d.Segments == null || d.Segments.Count == 0) ResolveDashHits(u, d, d.From, u.Position);
                    else
                        foreach (var segment in d.Segments)
                        {
                            if (segment.Index < 0) break;
                            if (d.Params.HitPerPathSegment && d.HitSegmentIndex != segment.Index) d.hitIds.Clear();
                            d.HitSegmentIndex = segment.Index;
                            if (ResolveDashHits(u, d, segment.From, segment.To, segment.Index)) break;
                        }
                }
                if (u.Dash != d) continue;
                if (!u.IsAlive) { EndDash(u, DashEnd.Interrupted); continue; }
                if (IsEffectivelyStunned(u))
                {
                    if (d.Arrived || d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Stunned);
                    continue;
                }
                if (d.AbilityIndex >= 0 && d.AbilityIndex < u.abilities.Count)
                {
                    using (Acting(u, d.AbilityIndex)) u.abilities[d.AbilityIndex].OnDashStep(this, u, d, d.From, u.Position);
                }
                if (u.Dash != d) continue;
                if (!u.IsAlive) { EndDash(u, DashEnd.Interrupted); continue; }
                if (d.PendingEnd is DashEnd stepEnd) { EndDash(u, stepEnd); continue; }
                if (IsEffectivelyStunned(u))
                {
                    if (d.Arrived || d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Stunned);
                    continue;
                }
                if (d.Arrived) EndDash(u, DashEnd.Completed);
                else if (d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Duration);
            }
        }

        // Lua ResolveUnitHits over this tick's segment: nearest along the path first; a defense may block
        // or deflect the dash; StopOnHit ends it at the contact point.
        bool ResolveDashHits(Unit unit, DashState dash, Vector2 from, Vector2 to, int segmentIndex = -1)
        {
            var p = dash.Params;
            var delta = to - from;
            float lengthSquared = delta.LengthSquared();
            // Lua FindUnitsInLine; its width is taken to reach the target's hull, as Dota's line search does.
            float baseWidth = Math.Max(p.HitRadius, p.ForwardRadius);
            hitCandidates.Clear();
            if (Rounds.Duel.IsPreFight || IsCombatFrozenByRoundEvent) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == unit || !other.IsAlive || other.Id == dash.IgnoreId) continue;
                bool possessedInvolved = unit.PossessedAttackTeam >= 0 || other.PossessedAttackTeam >= 0;
                if (!dash.Parried && (IsFreeForAll || possessedInvolved
                    ? !SkillOpponent(unit, other)
                    : (other.Team == unit.Team && (dash.AbilityIndex < 0 || !SkillOpponent(unit, other))))) continue;
                if (!dash.Parried && IsHarmPrevented(unit, other)) continue;
                if (IsBenchedInDuel(other)) continue;
                // Targets where the dasher's player saw them (lag compensation).
                var seen = SeenPosition(unit, other);
                if (DistanceToSegment(seen, from, to) > baseWidth + other.HullRadius) continue;
                if (!other.IsTargetable || other.IsProtected || other.IsComboProtected) continue;
                if ((IsFreeForAll
                        ? IsDirectOnlyFrom(other, dash.Parried ? null : unit)
                        : IsDirectOnlyFrom(other, dash.Parried ? (other.Team == 0 ? 1 : 0) : unit.EffectiveAttackTeam))
                    && !(dash.AbilityIndex >= 0 && unit.abilities[dash.AbilityIndex].IsDirectDashHitFor(dash, other.Id)))
                    continue;
                hitCandidates.Add((other, seen));
            }
            if (hitCandidates.Count > 1)
                SortHitCandidates(hitCandidates, from, delta, lengthSquared);

            foreach (var (target, at) in hitCandidates)
            {
                if ((p.ForwardRadius >= 0f || p.FrontOnly) && ContactDistance(p, from, to, at, SafeForward(unit), target.HullRadius) == null) continue;
                if (dash.hitIds.Contains(target.Id)) continue;

                var contact = from + delta * HitProgress(at, from, delta, lengthSquared);
                var travel = lengthSquared < 1e-6f ? SafeForward(unit) : delta;
                // Lag-compensated dash hits (SeenPosition) can contact an active clashing dash that missed live ResolveAttackClashes; enforce LVL clash rules before unit damage/stun.
                if ((p.Level > 0 || p.ClashesAtZeroLevel)
                    && target.Dash is DashState td && (td.Params.Level > 0 || td.Params.ClashesAtZeroLevel)
                    && td.PendingEnd == null && target.IsAlive && !IsEffectivelyStunned(target) && !target.IsHiddenFromMap
                    && !deflectedDashUnitIds.Contains(target.Id)
                    && !dash.clashedAttackIds.Contains(td.Clock.Id) && !td.clashedAttackIds.Contains(dash.Clock.Id))
                {
                    int atkLvl = BoostLevelAgainst(unit, target, p.Level, p.LevelClampDelta, minLevel: p.ClashesAtZeroLevel ? 0 : 1);
                    int defLvl = BoostLevelAgainst(target, unit, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                    if (defLvl >= atkLvl && !(defLvl > atkLvl && IgnoresLowerClash(target))
                        && !EvadesClash(unit, atkLvl, target, td.AbilityIndex, td.Cast, td.Clock.Id, defLvl)
                        && !EvadesClash(target, defLvl, unit, dash.AbilityIndex, dash.Cast, dash.Clock.Id, atkLvl))
                    {
                        bool equal = defLvl == atkLvl;
                        bool survives = KeepsUnbreakableDash(unit, lost: !equal, td.Clock.Id, opponentIsCombo: IsMovingAttackCombo(target, td.AbilityIndex));
                        QueueClashOutcome(unit, dash, equal ? ClashOutcome.Tied : ClashOutcome.Lost, target, td, viaDefense: false);
                        if (!survives)
                        {
                            PlaceAtContact(unit, p, from, to, at);
                            EndDash(unit, DashEnd.Collide);
                        }
                        EmitEvent(unit.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                        if (equal && target.Dash == td)
                        {
                            if (!KeepsUnbreakableDash(target, lost: false, dash.Clock.Id, opponentIsCombo: IsMovingAttackCombo(unit, dash.AbilityIndex))) EndDash(target, DashEnd.Collide);
                            EmitEvent(target.Id, SimEventKind.AttackClash);
                        }
                        FlushClashOutcomes();
                        if (!survives || unit.Dash != dash) return true;
                    }
                }
                var srcAb = dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.abilities.Count ? unit.abilities[dash.AbilityIndex] : null;
                if (target.SharesOwnerHealth && srcAb != null && srcAb.IgnoresSharedCompanionHit(this, unit))
                    continue;

                dash.hitIds.Add(target.Id);
                if (GetSharedHealthPartner(target) is Unit sharedPartner)
                    dash.hitIds.Add(sharedPartner.Id);

                bool dashTargeted = dash.TargetUnitId >= 0 || (srcAb != null && srcAb.RequiresUnitTarget);
                var result = ResolveDefenseInternal(target, p.Level, travel, contact, canParry: true, isProjectile: false, out var normal, out var resolvedDefense, at, unit, p.LevelClampDelta, zeroLevelBlocked: p.ClashesAtZeroLevel, isUnitTargeted: dashTargeted, allowDegradedZero: false);
                if (result == DefenseResult.Parried || result == DefenseResult.Blocked)
                    NotifyDefenseBlockedDamage(target, resolvedDefense, srcAb?.EstimateDashHitDamage(this, unit, dash, target) ?? 0f, result == DefenseResult.Parried, srcAb, unit,
                        isProjectile: false, isDash: true, attackLevel: p.Level, attackerAbilityOwner: unit);
                // An unbreakable dash goes on past a defense that beat it, without hitting that defender; an equal LVL costs it nothing.
                bool unbroken = (result == DefenseResult.Parried || result == DefenseResult.Blocked) && KeepsUnbreakableDash(unit,
                    lost: resolvedDefense != null && BoostLevelAgainst(target, unit, resolvedDefense.Level, minLevel: 0, isItem: resolvedDefense.SourceAbility < 0)
                        > BoostLevelAgainst(unit, target, p.Level, p.LevelClampDelta, minLevel: p.ClashesAtZeroLevel ? 0 : 1), -1);
                ReportDefenseClash(target, resolvedDefense, result, unit, dash.AbilityIndex, dash.Cast);
                if (unbroken) continue;
                if (result == DefenseResult.Parried)
                {
                    PlaceAtContact(unit, p, from, to, at, target.HullRadius);
                    if (segmentIndex >= 0 && dash.Waypoints != null && segmentIndex < dash.Waypoints.Length)
                    {
                        dash.WaypointIndex = segmentIndex;
                        dash.Destination = dash.Waypoints[segmentIndex];
                        dash.Arrived = false;
                    }
                    Unit redirectTarget = null;
                    if (resolvedDefense != null && resolvedDefense.SourceAbility >= 0
                        && resolvedDefense.SourceAbility < target.abilities.Count
                        && target.abilities[resolvedDefense.SourceAbility] is IParryRedirectAbility redirector)
                        redirector.TryChooseParryRedirectTarget(this, target, unit, contact, out redirectTarget);
                    if (ParryDash(unit, dash, normal, target, redirectTarget)) return true;
                    result = DefenseResult.Blocked;
                }
                if (result == DefenseResult.Blocked)
                {
                    PlaceAtContact(unit, p, from, to, at, target.HullRadius);
                    EndDash(unit, DashEnd.Blocked);
                    return true;
                }
                bool stops = p.StopOnHit && !(dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.abilities.Count
                    && unit.abilities[dash.AbilityIndex] is IDashStopFilter stopFilter && !stopFilter.DashStopsAt(unit, dash, target));
                // Before the hit: this step may have carried the dasher past the target.
                if (stops) PlaceAtContact(unit, p, from, to, at, target.HullRadius);
                if (srcAb != null)
                {
                    var prevTravel = activeDamageTravelDir;
                    int prevCode = activeDamageAbilityCode;
                    bool prevMaster = activeDamageFromMaster;
                    var prevHit = PushActiveHit(HitVia.Dash, unit.Id, dash.AbilityIndex, p.Level, dash.Cast);
                    activeDamageTravelDir = travel;
                    activeDamageAbilityCode = dash.AbilityIndex;
                    activeDamageFromMaster = unit.Kind == UnitKind.Master;
                    try { srcAb.OnDashHit(this, unit, target); }
                    finally
                    {
                        activeDamageTravelDir = prevTravel;
                        activeDamageAbilityCode = prevCode;
                        activeDamageFromMaster = prevMaster;
                        activeHit = prevHit;
                    }
                }
                if (unit.Dash != dash) return true;
                if (stops) { EndDash(unit, DashEnd.Hit); return true; }
                if (!unit.IsAlive || IsEffectivelyStunned(unit)) return true;
            }
            return false;
        }

        // Lua GetUnitContactDistance: how far along the step the dasher touches the target, or null when the
        // target is outside the hit shape (behind it with FrontOnly, beyond the forward reach).
        internal static float? ContactDistance(DashParams p, Vector2 from, Vector2 to, Vector2 target, Vector2? fallbackForward = null, float targetHullRadius = HullRadius)
        {
            var delta = to - from;
            float length = delta.Length();
            Vector2 direction;
            if (length <= 0.001f)
            {
                if (!fallbackForward.HasValue || fallbackForward.Value.LengthSquared() <= 1e-6f) return null;
                direction = Vector2.Normalize(fallbackForward.Value);
                length = 0f;
            }
            else direction = delta / length;
            var toTarget = target - from;
            float along = Vector2.Dot(toTarget, direction);
            if (p.FrontOnly && along < 0f) return null;
            var perpendicular = toTarget - direction * along;
            if (!TryStepEllipseEntry(p.HitRadius, p.ForwardRadius, along, perpendicular.LengthSquared(), length, out float entry, targetHullRadius))
                return null;
            return Math.Clamp(along - entry, 0f, length);
        }

        internal static bool TryStepEllipseEntry(float hitRadius, float forwardRadius, float along, float perpSq, float stepLength, out float entry, float targetHullRadius = HullRadius)
        {
            float combined = hitRadius + targetHullRadius;
            float offsetSquared = combined * combined - perpSq;
            if (forwardRadius >= 0f)
            {
                if (offsetSquared < 0f) { entry = 0f; return false; }
                float forward = forwardRadius + targetHullRadius;
                entry = combined > 0f ? MathF.Sqrt(offsetSquared) * forward / combined : forward;
                return along - entry <= stepLength && along + entry >= 0f;
            }
            entry = MathF.Sqrt(Math.Max(0f, offsetSquared));
            return true;
        }

        static void PlaceAtContact(Unit unit, DashParams p, Vector2 from, Vector2 to, Vector2 target, float targetHullRadius = HullRadius)
        {
            if (ContactDistance(p, from, to, target, targetHullRadius: targetHullRadius) is float c) unit.Position = from + Vector2.Normalize(to - from) * c;
        }

        // Lua DashManager:Parry: mirrors the rest of the route about the normal through the current position
        // (or redirects straight toward an optional parry-redirect target); the dash then hits both teams except its source and the defender.
        bool ParryDash(Unit unit, DashState dash, Vector2 normal, Unit defender, Unit redirectTarget = null)
        {
            if (dash.Arrived && redirectTarget == null) return false;
            if (redirectTarget != null && redirectTarget != unit && redirectTarget != defender && redirectTarget.IsAlive
                && TryDirection(unit.Position, redirectTarget.Position, out var toTarget, out double distToTarget))
            {
                float remDist = Vector2.Distance(unit.Position, dash.Destination);
                if (dash.Waypoints != null)
                {
                    remDist = 0f;
                    var prev = unit.Position;
                    for (int i = dash.WaypointIndex; i < dash.Waypoints.Length; i++)
                    {
                        remDist += Vector2.Distance(prev, dash.Waypoints[i]);
                        prev = dash.Waypoints[i];
                    }
                }
                float desiredDist = Math.Max(remDist, Math.Min(900f, (float)distToTarget + 100f));
                dash.Waypoints = null;
                dash.Segments?.Clear();
                var newDest = unit.Position + toTarget * desiredDist;
                float neededDur = dash.Speed > 0f ? dash.Elapsed + desiredDist / dash.Speed : dash.Params.Duration;
                dash.RefreshLinear(newDest, neededDur, clearArrived: true);
            }
            else
            {
                if (dash.Arrived) return false;
                var heading = dash.Destination - unit.Position;
                var n = normal.Length() >= 0.001f ? normal : -heading;
                if (n.Length() >= 0.001f && Vector2.Dot(heading, n) < 0f)
                {
                    n = Vector2.Normalize(n);
                    if (dash.Waypoints != null)
                    {
                        for (int i = dash.WaypointIndex; i < dash.Waypoints.Length; i++)
                            dash.Waypoints[i] = Reflect(dash.Waypoints[i]);
                        if (dash.RouteEndFacing.LengthSquared() > 1e-6f)
                            dash.RouteEndFacing = dash.RouteEndFacing - n * (2f * Vector2.Dot(dash.RouteEndFacing, n));
                    }
                    dash.Destination = Reflect(dash.Destination);
                }

                Vector2 Reflect(Vector2 point)
                {
                    var offset = point - unit.Position;
                    return unit.Position + offset - n * (2f * Vector2.Dot(offset, n));
                }
            }
            dash.Parried = true;
            dash.IgnoreId = defender.Id;
            dash.TargetUnitId = -1;
            dash.TargetBehind = false;
            dash.MaxTrackDistance = 0f;
            Face(unit, dash.Destination - unit.Position, instant: true);
            RecordParry(unit);
            return true;
        }

        /// <summary>Ends the unit's dash and tells its ability why (Lua on_finish).</summary>
        internal void EndDash(Unit unit, DashEnd reason)
        {
            var dash = unit.Dash;
            if (dash == null) return;
            unit.Dash = null;
            if (Nav != null && Nav.IsLoaded && (AreDashesBlockedByBuildings(unit) || !IsPointInTerrainBypass(unit, unit.Position)))
            {
                if (dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle)
                    unit.Position = SettleOnNav(unit.Position, dash.StartZone, dash.StartComponent);
                else if (dash.Params.TerrainMode != DashTerrainMode.PassThrough)
                    unit.Position = Nav.SettleDashPosition(unit.Position, dash.From, dash.StartZone, dash.StartComponent);
            }
            RecordDashEnd(unit, dash.AbilityIndex, reason);
            var prevFinishing = unit.finishingDash;
            unit.finishingDash = dash;
            try
            {
                if (dash.AbilityIndex >= 0)
                    using (Acting(unit, dash.AbilityIndex)) unit.abilities[dash.AbilityIndex].OnDashFinish(this, unit, dash, reason);
            }
            finally
            {
                unit.finishingDash = prevFinishing;
            }
            if (unit.Dash == null) SettleUnit(unit);
        }

        public bool HasUnitCollision(Unit unit) =>
            unit != null && unit.HasUnitCollision && UnitHeight(unit) <= 1f;

        /// <summary>Lua DashManager:SettleUnit / FindClearSpaceForUnit: keeps free spots untouched, else settles to the nearest clear traversable spot.</summary>
        public Vector2 FindClearSpace(Unit unit, Vector2 desired)
        {
            var pos = IsPointInTerrainBypass(unit, desired) ? desired : SettleOnNav(desired);
            bool hullOverlap = HasUnitCollision(unit) && HasHullOverlap(unit, pos);
            // Use a tighter core radius so units resting flush against an ink wall after a dash (0.65*HullRadius)
            // are never treated as embedded inside it; only units spawned squarely on top of a wall are nudged out.
            bool dynObsBlocked = IsPointBlockedByDynamicObstacle(unit, pos, HullRadius * 0.40f);
            if (!hullOverlap && !dynObsBlocked) return pos;

            var push = Vector2.Zero;
            if (hullOverlap)
            {
                float minDist = HullRadius * 2f;
                float minDistSq = (minDist - 0.5f) * (minDist - 0.5f);
                for (int i = 0; i < units.Count; i++)
                {
                    var other = units[i];
                    if (other == unit || !HasUnitCollision(other)) continue;
                    var d = pos - other.Position;
                    if (d.LengthSquared() < minDistSq) push += d;
                }
            }
            float baseAngle = push.LengthSquared() > 1e-4f
                ? MathF.Atan2(push.Y, push.X)
                : MathF.Atan2(-unit.Facing.Y, -unit.Facing.X) + (unit.Id % 7) * 0.01f;

            byte zone = Nav != null && Nav.IsLoaded ? Nav.ZoneId(pos.X, pos.Y) : MapNavGrid.ZoneArena;
            ReadOnlySpan<float> radii = stackalloc float[] { 49f, 68f, 96f, 128f, 192f };
            for (int r = 0; r < radii.Length; r++)
            {
                float rad = radii[r];
                for (int step = 0; step < 16; step++)
                {
                    int signed = step == 0 ? 0 : (step % 2 == 1 ? (step + 1) / 2 : -step / 2);
                    float a = baseAngle + signed * (MathF.PI / 8f);
                    var cand = pos + new Vector2(MathF.Cos(a) * rad, MathF.Sin(a) * rad);
                    if (Nav != null && Nav.IsLoaded
                        && (zone == MapNavGrid.ZoneOutside || !Nav.IsTraversableInZone(cand.X, cand.Y, zone) || !Nav.TraceSegment(pos, cand, out _)))
                        continue;
                    if (dynObsBlocked
                        ? IsPointBlockedByDynamicObstacle(unit, cand, HullRadius * 0.72f)
                        : TraceDynamicObstacleSegment(unit, pos, cand, HullRadius * 0.72f, out _, out _))
                        continue;
                    if (!HasUnitCollision(unit) || !HasHullOverlap(unit, cand)) return cand;
                }
            }
            return pos;
        }

        internal void SettleUnit(Unit unit) { if (HasUnitCollision(unit)) unit.Position = FindClearSpace(unit, unit.Position); }

        bool HasHullOverlap(Unit unit, Vector2 pos)
        {
            float minDistSq = (HullRadius * 2f - 0.5f) * (HullRadius * 2f - 0.5f);
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == unit || !HasUnitCollision(other)) continue;
                if (Vector2.DistanceSquared(other.Position, pos) < minDistSq) return true;
            }
            return false;
        }

        internal Vector2 SettleOnNav(Vector2 pos, byte requiredZone = MapNavGrid.ZoneOutside, ushort requiredComponent = 0)
        {
            if (Nav == null || !Nav.IsLoaded) return pos;
            if (requiredZone != MapNavGrid.ZoneOutside)
                return Nav.IsTraversableInZone(pos.X, pos.Y, requiredZone) && (requiredComponent == 0 || Nav.ComponentId(pos.X, pos.Y) == requiredComponent) ? pos : Nav.NearestFree(pos, requiredZone, requiredComponent);
            byte zone = Nav.ZoneId(pos.X, pos.Y);
            return zone != MapNavGrid.ZoneOutside && Nav.IsTraversableInZone(pos.X, pos.Y, zone) ? pos : Nav.NearestFree(pos, zone);
        }

        public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float ls = ab.LengthSquared();
            return Vector2.Distance(point, a + ab * (ls <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - a, ab) / ls, 0f, 1f)));
        }
    }
}
