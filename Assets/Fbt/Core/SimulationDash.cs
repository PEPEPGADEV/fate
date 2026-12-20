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
        readonly List<MovingAttack> clashAttacks = new List<MovingAttack>();
        readonly List<(float t, int lowId, int highId, int a, int b)> clashes = new List<(float, int, int, int, int)>();
        readonly HashSet<int> deflectedDashUnitIds = new HashSet<int>();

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

        readonly struct MovingAttack
        {
            public readonly bool IsProjectile;
            public readonly int Index;
            public readonly Projectile Projectile;
            public readonly int AttackId;
            public readonly int Team;
            public readonly int Level;
            public readonly float CollisionRadius;

            public MovingAttack(bool isProjectile, int index, Projectile projectile, int attackId, int team, int level, float collisionRadius)
            {
                IsProjectile = isProjectile;
                Index = index;
                Projectile = projectile;
                AttackId = attackId;
                Team = team;
                Level = level;
                CollisionRadius = collisionRadius;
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

        void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune, Vector2[] waypoints)
        {
            if (!unit.IsAlive || !(speed > 0f) || float.IsInfinity(speed) || !IsFinite(destination)
                || !float.IsFinite(p.Duration) || (waypoints == null && Vector2.Distance(unit.Position, destination) <= Epsilon)) return;
            if (unit.IsComboAnchored && (source == null || !source.AllowsDashWhileComboAnchored)) return;
            bool rootedCandidate = unit.IsRooted && !unit.IsComboAnchored && !unit.IsComboProtected
                && (source == null || !source.IsCombo);
            if (!rootedCandidate) DisplaceUnit(unit, source);
            if (p.Level == 0 && !p.ClashesAtZeroLevel && source != null && source.HasCombatLevel && unit.CombatLevelBonus < 0)
                p.ClashesAtZeroLevel = true;
            unit.MoveTarget = null;
            unit.Dash = new DashState(destination, speed, unit.abilities.IndexOf(source), p) { From = unit.Position };
            if (Nav != null && Nav.IsLoaded)
            {
                Nav.ResolveZoneAndComponent(unit.Position, out byte startZone, out ushort startComp);
                unit.Dash.StartZone = startZone;
                unit.Dash.StartComponent = startComp;
            }
            if (waypoints != null)
            {
                unit.Dash.Waypoints = waypoints;
                unit.Dash.Segments = new List<DashSegment>();
                unit.Dash.RouteEndFacing = waypoints[waypoints.Length - 1]
                    - (waypoints.Length > 1 ? waypoints[waypoints.Length - 2] : unit.Position);
            }
            unit.Dash.Clock = new AttackClock(nextAttackId++, slowImmune);
            TrySlowAttack(unit.Dash.Clock, unit.Team, unit.Position);
            if (!p.KeepFacing) Face(unit, destination - unit.Position, instant: true);
            if (rootedCandidate && !IsRootImmuneDash(unit, unit.Dash))
                unit.Dash.PendingEnd = DashEnd.Interrupted;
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
        internal static Vector2 SlideStep(MapNavGrid nav, Vector2 pos, Vector2 dir, float step)
        {
            if (step <= 1e-4f || dir.LengthSquared() <= 1e-6f) return pos;
            dir = Vector2.Normalize(dir);
            var desired = pos + dir * step;
            if (nav == null || !nav.IsLoaded || nav.TraceDashSegment(pos, desired, out var safe))
                return desired;

            float moved = Vector2.Distance(pos, safe);
            pos = safe;
            float rem = step - moved;
            if (rem <= 1e-4f) return pos;

            var best = pos;
            float bestDistSq = 0f;
            TryAxis(new Vector2(dir.X * rem, 0f));
            TryAxis(new Vector2(0f, dir.Y * rem));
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

            void TryAxis(Vector2 delta)
            {
                if (delta.LengthSquared() <= 1e-6f) return;
                var cand = pos + delta;
                var end = nav.TraceDashSegment(pos, cand, out var s) ? cand : s;
                float d2 = Vector2.DistanceSquared(pos, end);
                if (d2 > bestDistSq) { bestDistSq = d2; best = end; }
            }

            float Probe(Vector2 probeDir, out Vector2 end)
            {
                float proj = MathF.Max(0f, Vector2.Dot(probeDir, dir));
                var cand = pos + probeDir * (rem * proj);
                end = nav.TraceDashSegment(pos, cand, out var s) ? cand : s;
                return Vector2.DistanceSquared(pos, end);
            }
        }

        // Instance SlideStep / SlidePath: respects both static MapNavGrid and dynamic obstacles (e.g. Rohan's ink walls),
        // letting attack steps whose level exceeds the wall shield shatter it while blocking equal/lower-LVL steps.
        internal Vector2 SlideStep(Unit unit, Vector2 pos, Vector2 dir, float step, int attackLevel = 0, int attackLevelClampDelta = 0)
        {
            if (step <= 1e-4f || dir.LengthSquared() <= 1e-6f) return pos;
            dir = Vector2.Normalize(dir);
            var desired = pos + dir * step;
            float obsRadius = HullRadius * 0.65f;
            if (attackLevel > 0)
                TryBreachDynamicObstacles(unit, pos, desired, obsRadius, attackLevel, attackLevelClampDelta);

            bool hasNav = Nav != null && Nav.IsLoaded && (unit == null || !unit.HasFreePathing);
            Vector2 navSafe = desired;
            bool navBlocked = hasNav && !Nav.TraceDashSegment(pos, desired, out navSafe);
            var navEnd = navBlocked ? navSafe : desired;

            if (TraceDynamicObstacleSegment(unit, pos, navEnd, obsRadius, out var obsSafe, out var obsNormal))
            {
                var rem = navEnd - obsSafe;
                if (rem.LengthSquared() > 1e-4f && obsNormal.LengthSquared() > 1e-6f)
                {
                    var tangent = new Vector2(-obsNormal.Y, obsNormal.X);
                    float slide = Vector2.Dot(rem, tangent);
                    if (MathF.Abs(slide) > 1e-3f)
                    {
                        var slid = obsSafe + tangent * slide;
                        if (hasNav && !Nav.TraceDashSegment(obsSafe, slid, out slid))
                            { }
                        if (TraceDynamicObstacleSegment(unit, obsSafe, slid, obsRadius, out var slideObsSafe, out _))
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

            void TryAxis(Vector2 delta)
            {
                if (delta.LengthSquared() <= 1e-6f) return;
                var cand = pos + delta;
                var end = Nav.TraceDashSegment(pos, cand, out var s) ? cand : s;
                if (TraceDynamicObstacleSegment(unit, pos, end, obsRadius, out var obsEnd, out _))
                    end = obsEnd;
                float d2 = Vector2.DistanceSquared(pos, end);
                if (d2 > bestDistSq) { bestDistSq = d2; best = end; }
            }

            float Probe(Vector2 probeDir, out Vector2 end)
            {
                float proj = MathF.Max(0f, Vector2.Dot(probeDir, dir));
                var cand = pos + probeDir * (remDist * proj);
                end = Nav.TraceDashSegment(pos, cand, out var s) ? cand : s;
                if (TraceDynamicObstacleSegment(unit, pos, end, obsRadius, out var obsEnd, out _))
                    end = obsEnd;
                return Vector2.DistanceSquared(pos, end);
            }
        }

        internal Vector2 SlidePath(Unit unit, Vector2 start, Vector2 dir, float distance, int attackLevel = 0, int attackLevelClampDelta = 0)
        {
            if (distance <= 1e-4f || dir.LengthSquared() <= 1e-6f) return start;
            dir = Vector2.Normalize(dir);
            EnsureAbilityCapabilities();
            if ((Nav == null || !Nav.IsLoaded) && !anyDynamicTerrain) return start + dir * distance;
            const float chunk = 16f;
            var pos = start;
            float remaining = distance;
            while (remaining > 1e-4f)
            {
                float step = MathF.Min(chunk, remaining);
                var next = SlideStep(unit, pos, dir, step, attackLevel, attackLevelClampDelta);
                if (Vector2.DistanceSquared(pos, next) <= 1e-6f) break;
                pos = next;
                remaining -= step;
            }
            return pos;
        }

        internal static Vector2 SlidePath(MapNavGrid nav, Vector2 start, Vector2 dir, float distance)
        {
            if (distance <= 1e-4f || dir.LengthSquared() <= 1e-6f) return start;
            dir = Vector2.Normalize(dir);
            if (nav == null || !nav.IsLoaded) return start + dir * distance;
            const float chunk = 16f;
            var pos = start;
            float remaining = distance;
            while (remaining > 1e-4f)
            {
                float step = MathF.Min(chunk, remaining);
                var next = SlideStep(nav, pos, dir, step);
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
            if (Nav != null && Nav.IsLoaded && !IgnoresTerrainDuringDash(dash)
                && !Nav.TraceDashSegment(unit.Position, desired, out var safe))
            {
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

        // Lua CombatColliderManager:Resolve across all active dashes and attacking projectiles:
        // earliest contact first; Book W deflects equal/lower LVL dashes and projectiles without losing to higher LVL;
        // otherwise equal LVL cancels both and higher LVL cancels only the lower.
        // shortcut: clashes are not lag-compensated (both attacks move now); revisit if duels feel unfair at high ping.
        void ResolveAttackClashes()
        {
            clashAttacks.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                var d = u.Dash;
                if (d != null && (d.Params.Level > 0 || d.Params.ClashesAtZeroLevel) && d.PendingEnd == null
                    && u.IsAlive && !IsEffectivelyStunned(u) && !u.IsHiddenFromMap
                    && (!u.IsComboProtected || AllowsComboDash(u, d)))
                    clashAttacks.Add(new MovingAttack(false, i, null, d.Clock.Id, u.Team, d.Params.Level, d.Params.CollisionRadius));
            }
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.Params.CollideWithAttacks && p.Params.Level >= 0 && p.PendingEnd == null)
                    clashAttacks.Add(new MovingAttack(true, i, p, p.Clock.Id, p.Team, p.Params.Level, p.EffectiveCollisionRadius));
            }

            clashes.Clear();
            for (int i = 0; i < clashAttacks.Count; i++)
            for (int j = i + 1; j < clashAttacks.Count; j++)
            {
                var a = clashAttacks[i];
                var b = clashAttacks[j];
                if (a.Team == b.Team) continue;
                if (IsDashProtectedFrom(a, b) || IsDashProtectedFrom(b, a)) continue;
                if (AttackContactTime(a, b) is float t)
                {
                    int low = Math.Min(a.AttackId, b.AttackId);
                    int high = Math.Max(a.AttackId, b.AttackId);
                    clashes.Add((t, low, high, i, j));
                }
            }
            if (clashes.Count > 1)
                clashes.Sort((x, y) => x.t != y.t ? x.t.CompareTo(y.t) : x.lowId != y.lowId ? x.lowId.CompareTo(y.lowId) : x.highId.CompareTo(y.highId));

            foreach (var (t, _, _, ai, bi) in clashes)
            {
                var a = clashAttacks[ai];
                var b = clashAttacks[bi];
                if (!IsAttackActive(a, out int teamA, out int la) || !IsAttackActive(b, out int teamB, out int lb)) continue;
                if (teamA == teamB) continue;
                if (IsDashProtectedFrom(a, b) || IsDashProtectedFrom(b, a)) continue;
                var ua = a.IsProjectile ? EffectiveProjectileAttacker(a.Projectile, GetUnit(a.Projectile.SourceId)) : units[a.Index];
                var ub = b.IsProjectile ? EffectiveProjectileAttacker(b.Projectile, GetUnit(b.Projectile.SourceId)) : units[b.Index];
                if (IsHarmPrevented(ua, ub) || IsHarmPrevented(ub, ua)) continue;
                la = BoostLevelAgainst(ua, ub, la, a.IsProjectile ? 0 : units[a.Index].Dash.Params.LevelClampDelta, a.IsProjectile ? (a.Projectile.Params.CollideWithAttacks ? 0 : 1) : (units[a.Index].Dash.Params.ClashesAtZeroLevel ? 0 : 1), isItem: a.IsProjectile && a.Projectile.SourceItem != ItemId.None);
                lb = BoostLevelAgainst(ub, ua, lb, b.IsProjectile ? 0 : units[b.Index].Dash.Params.LevelClampDelta, b.IsProjectile ? (b.Projectile.Params.CollideWithAttacks ? 0 : 1) : (units[b.Index].Dash.Params.ClashesAtZeroLevel ? 0 : 1), isItem: b.IsProjectile && b.Projectile.SourceItem != ItemId.None);

                // Full-charge dashes only clash with attacks of their own LVL or higher (unless the lower projectile opts in, e.g. Stage 7 Shirou swords).
                if ((!a.IsProjectile && la > lb && IgnoresLowerClash(units[a.Index]) && !(b.IsProjectile && ProjectileEngagesIgnoringHigherClash(b.Projectile)))
                    || (!b.IsProjectile && lb > la && IgnoresLowerClash(units[b.Index]) && !(a.IsProjectile && ProjectileEngagesIgnoringHigherClash(a.Projectile)))) continue;

                // Deflecting dashes parry dashes and projectiles without losing a clash to a stronger attack.
                if (!a.IsProjectile && !b.IsProjectile)
                {
                    if (la == lb && DeflectsClashes(ua) && DeflectsClashes(ub))
                    {
                        CancelAtContact(ua, t, DashEnd.Parried); CancelAtContact(ub, t, DashEnd.Parried);
                        EmitEvent(ua.Id, SimEventKind.DefenseParried); EmitEvent(ub.Id, SimEventKind.DefenseParried);
                        continue;
                    }
                    if (la >= lb ? (DashDeflectClash(ua, ub, t, la, lb) || DashDeflectClash(ub, ua, t, lb, la)) : (DashDeflectClash(ub, ua, t, lb, la) || DashDeflectClash(ua, ub, t, la, lb))) continue;
                }
                else if (!a.IsProjectile && b.IsProjectile && DashDeflectProjectile(units[a.Index], b.Projectile, t, la, lb)) continue;
                else if (a.IsProjectile && !b.IsProjectile && DashDeflectProjectile(units[b.Index], a.Projectile, t, lb, la)) continue;

                bool silentA = la < lb && a.IsProjectile && NotifyProjectileLostClash(a.Projectile, b.IsProjectile ? b.Projectile : null, b.IsProjectile ? null : units[b.Index], t);
                bool silentB = lb < la && b.IsProjectile && NotifyProjectileLostClash(b.Projectile, a.IsProjectile ? a.Projectile : null, a.IsProjectile ? null : units[a.Index], t);
                if (la <= lb) CancelAttackAtContact(a, t, la == lb, silentA);
                if (lb <= la) CancelAttackAtContact(b, t, la == lb, silentB);
            }
        }

        static bool AllowsComboDash(Unit u, DashState d) =>
            d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].AllowsDashWhileComboAnchored;

        bool IsDashProtectedFrom(MovingAttack dashSide, MovingAttack other) =>
            !dashSide.IsProjectile && units[dashSide.Index].IsProtected
            && !(other.IsProjectile && other.Projectile.Params.BypassInvulnerability && units[dashSide.Index].Kind == UnitKind.Hero);

        static bool IgnoresLowerClash(Unit u) =>
            u.Dash is DashState d && d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].IgnoresLowerLevelClash(u, d);

        static bool DeflectsClashes(Unit u) =>
            u.Dash is DashState d && d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].DeflectsClashingAttacks(u, d);

        bool IsAttackActive(MovingAttack m, out int team, out int level)
        {
            if (m.IsProjectile)
            {
                var p = m.Projectile;
                team = p.Team;
                level = p.Params.Level;
                return p.PendingEnd == null && projectiles.Contains(p);
            }
            var u = units[m.Index];
            team = u.Team;
            level = u.Dash?.Params.Level ?? 0;
            return u.IsAlive && !IsEffectivelyStunned(u) && u.Dash != null && u.Dash.PendingEnd == null
                && !deflectedDashUnitIds.Contains(u.Id);
        }

        float? AttackContactTime(MovingAttack a, MovingAttack b)
        {
            if (!a.IsProjectile && !b.IsProjectile)
                return DashContactTime(units[a.Index], units[b.Index], Math.Max(a.CollisionRadius, b.CollisionRadius) + HullRadius + 1f);
            if (a.IsProjectile && b.IsProjectile)
            {
                var pa = a.Projectile;
                var pb = b.Projectile;
                return ContactTime(pa.From, pa.Position, pb.From, pb.Position, a.CollisionRadius + b.CollisionRadius);
            }
            var dashUnit = a.IsProjectile ? units[b.Index] : units[a.Index];
            var proj = a.IsProjectile ? a.Projectile : b.Projectile;
            // Lua combat_collision.lua: a projectile meets the dashing body, not the dash's wider hit reach.
            return DashProjectileContactTime(dashUnit, proj, proj.EffectiveCollisionRadius + HullRadius + 1f);
        }

        static float? DashProjectileContactTime(Unit dashUnit, Projectile proj, float radius)
        {
            var segments = dashUnit.Dash.Segments;
            if (segments == null || segments.Count == 0)
                return ContactTime(dashUnit.Dash.From, dashUnit.Position, proj.From, proj.Position, radius);
            var pDelta = proj.Position - proj.From;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                var pStart = proj.From + pDelta * seg.Start;
                var pEnd = proj.From + pDelta * seg.End;
                if (ContactTime(seg.From, seg.To, pStart, pEnd, radius) is float t)
                    return seg.Start + (seg.End - seg.Start) * t;
            }
            return null;
        }

        void CancelAttackAtContact(MovingAttack m, float t, bool equalLevel, bool silent = false)
        {
            var kind = equalLevel ? SimEventKind.AttackClash : SimEventKind.DefensePierced;
            if (m.IsProjectile)
            {
                var p = m.Projectile;
                p.PendingEnd = ProjectileEnd.Collide;
                p.Position = p.From + (p.Position - p.From) * t;
                if (!silent) EmitEvent(p.SourceId, kind, position: p.Position);
            }
            else { CancelAtContact(units[m.Index], t); if (!silent) EmitEvent(units[m.Index].Id, kind); }
        }

        bool DashDeflectProjectile(Unit defender, Projectile proj, float t, int defLevel, int projLevel)
        {
            if (!DeflectsClashes(defender)) return false;
            var own = defender.Dash;
            if (projLevel > defLevel) return true;
            var projAt = proj.From + (proj.Position - proj.From) * t;
            var defAt = DashPositionAt(defender, t, out _);
            var normal = DeflectNormal(proj.Direction, projAt - defAt, (Tick + defender.Id) % 2 == 0);
            Unit redirectTarget = null;
            if (own.AbilityIndex >= 0 && own.AbilityIndex < defender.abilities.Count
                && defender.abilities[own.AbilityIndex] is IParryRedirectAbility redirector)
                redirector.TryChooseParryRedirectTarget(this, defender, EffectiveProjectileAttacker(proj, GetUnit(proj.SourceId)), projAt, out redirectTarget);
            proj.Position = projAt;
            if (ParryProjectile(proj, defender.Team, normal, defender, redirectTarget))
            {
                EmitEvent(defender.Id, SimEventKind.DefenseParried);
                if (own.AbilityIndex >= 0)
                {
                    using (BeginAbilityDamageScope(defender, own.AbilityIndex))
                        defender.abilities[own.AbilityIndex].OnDefenseParried(this, defender, proj.Direction);
                }
                if (projLevel == defLevel && own.PendingEnd == null) own.PendingEnd = DashEnd.Parried;
                return true;
            }
            return projLevel < defLevel;
        }

        // Deflect protection stays until FinishDashes, including an equal-LVL parry.
        bool DashDeflectClash(Unit defender, Unit attacker, float t, int defLevel, int atkLevel)
        {
            if (!DeflectsClashes(defender)) return false;
            var own = defender.Dash;
            var other = attacker.Dash;
            if (atkLevel > defLevel) return !DeflectsClashes(attacker);
            if (other.Parried) return true;
            var attackerAt = DashPositionAt(attacker, t, out int segIndex);
            var defenderAt = DashPositionAt(defender, t, out _);
            if (segIndex >= 0 && other.Waypoints != null && segIndex < other.Waypoints.Length)
            {
                other.WaypointIndex = segIndex;
                other.Destination = other.Waypoints[segIndex];
                if (other.Arrived && (segIndex + 1 < other.Waypoints.Length || Vector2.DistanceSquared(attackerAt, other.Destination) > 1f))
                    other.Arrived = false;
            }
            else if (other.Arrived && Vector2.DistanceSquared(attackerAt, other.Destination) > 1f)
            {
                other.Arrived = false;
            }
            var heading = other.Destination - attackerAt;
            if (heading.LengthSquared() < 1e-6f && other.Waypoints != null && other.WaypointIndex + 1 < other.Waypoints.Length)
            {
                other.Destination = other.Waypoints[++other.WaypointIndex];
                heading = other.Destination - attackerAt;
            }
            var normal = DeflectNormal(heading, attackerAt - defenderAt, (Tick + defender.Id) % 2 == 0);
            Unit redirectTarget = null;
            if (own.AbilityIndex >= 0 && own.AbilityIndex < defender.abilities.Count
                && defender.abilities[own.AbilityIndex] is IParryRedirectAbility redirector)
                redirector.TryChooseParryRedirectTarget(this, defender, attacker, attackerAt, out redirectTarget);
            attacker.Position = attackerAt;
            other.From = attackerAt;
            other.Segments?.Clear();
            if (ParryDash(attacker, other, normal, defender, redirectTarget))
            {
                deflectedDashUnitIds.Add(attacker.Id);
                EmitEvent(defender.Id, SimEventKind.DefenseParried);
                if (own.AbilityIndex >= 0)
                {
                    using (BeginAbilityDamageScope(defender, own.AbilityIndex))
                        defender.abilities[own.AbilityIndex].OnDefenseParried(this, defender, heading);
                }
            }
            else
                CancelAtContact(attacker, t);
            if (atkLevel == defLevel && own.PendingEnd == null) own.PendingEnd = DashEnd.Parried;
            return true;
        }

        internal static Vector2 DashPositionAt(Unit unit, float t, out int segmentIndex)
        {
            var d = unit.Dash;
            segmentIndex = -1;
            if (d.Segments != null)
                foreach (var segment in d.Segments)
                    if (t <= segment.End) { segmentIndex = segment.Index; return segment.At(t); }
            return d.From + (unit.Position - d.From) * t;
        }

        static void CancelAtContact(Unit unit, float t, DashEnd reason = DashEnd.Collide)
        {
            unit.Dash.PendingEnd = reason;
            unit.Position = DashPositionAt(unit, t, out _);
        }

        static float? DashContactTime(Unit a, Unit b, float radius)
        {
            var first = a.Dash.Segments;
            var second = b.Dash.Segments;
            int firstCount = first != null && first.Count > 0 ? first.Count : 1;
            int secondCount = second != null && second.Count > 0 ? second.Count : 1;
            if ((first == null || first.Count == 0) && (second == null || second.Count == 0))
                return ContactTime(a.Dash.From, a.Position, b.Dash.From, b.Position, radius);

            int i = 0, j = 0;
            while (i < firstCount && j < secondCount)
            {
                var x = first != null && first.Count > 0 ? first[i] : new DashSegment(a.Dash.From, a.Position, 0f, 1f, 0);
                var y = second != null && second.Count > 0 ? second[j] : new DashSegment(b.Dash.From, b.Position, 0f, 1f, 0);
                float start = Math.Max(x.Start, y.Start), end = Math.Min(x.End, y.End);
                if (ContactTime(x.At(start), x.At(end), y.At(start), y.At(end), radius) is float t)
                    return start + (end - start) * t;
                if (x.End <= y.End) i++;
                if (y.End <= x.End) j++;
            }
            return null;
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
                    if (d.Segments == null) ResolveDashHits(u, d, d.From, u.Position);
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
                    int prevCode = activeDamageAbilityCode;
                    bool prevMaster = activeDamageFromMaster;
                    activeDamageAbilityCode = d.AbilityIndex;
                    activeDamageFromMaster = u.Kind == UnitKind.Master;
                    try { u.abilities[d.AbilityIndex].OnDashStep(this, u, d, d.From, u.Position); }
                    finally { activeDamageAbilityCode = prevCode; activeDamageFromMaster = prevMaster; }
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
            if (Rounds.Duel.IsPreFight) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == unit || !other.IsAlive || other.Id == dash.IgnoreId) continue;
                if (!dash.Parried && other.Team == unit.Team && (dash.AbilityIndex < 0 || !SkillOpponent(unit, other))) continue;
                if (!dash.Parried && IsHarmPrevented(unit, other)) continue;
                if (IsBenchedInDuel(other)) continue;
                // Targets where the dasher's player saw them (lag compensation).
                var seen = SeenPosition(unit, other);
                if (DistanceToSegment(seen, from, to) > baseWidth + other.HullRadius) continue;
                if (!other.IsTargetable || other.IsProtected || other.IsComboProtected) continue;
                if (IsDirectOnlyFrom(other, dash.Parried ? (other.Team == 0 ? 1 : 0) : unit.Team)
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
                    && !deflectedDashUnitIds.Contains(target.Id))
                {
                    int atkLvl = BoostLevelAgainst(unit, target, p.Level, p.LevelClampDelta, minLevel: p.ClashesAtZeroLevel ? 0 : 1);
                    int defLvl = BoostLevelAgainst(target, unit, td.Params.Level, td.Params.LevelClampDelta, minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
                    if (defLvl >= atkLvl && !(defLvl > atkLvl && IgnoresLowerClash(target)))
                    {
                        bool equal = defLvl == atkLvl;
                        PlaceAtContact(unit, p, from, to, at);
                        EndDash(unit, DashEnd.Collide);
                        EmitEvent(unit.Id, equal ? SimEventKind.AttackClash : SimEventKind.DefensePierced);
                        if (equal && target.Dash == td)
                        {
                            EndDash(target, DashEnd.Collide);
                            EmitEvent(target.Id, SimEventKind.AttackClash);
                        }
                        return true;
                    }
                }
                var srcAb = dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.abilities.Count ? unit.abilities[dash.AbilityIndex] : null;
                if (target.SharesOwnerHealth && srcAb != null && srcAb.IgnoresSharedCompanionHit(this, unit))
                    continue;

                dash.hitIds.Add(target.Id);
                if (GetSharedHealthPartner(target) is Unit sharedPartner)
                    dash.hitIds.Add(sharedPartner.Id);

                bool dashTargeted = dash.TargetUnitId >= 0 || (srcAb != null && srcAb.RequiresUnitTarget);
                var result = ResolveDefenseInternal(target, p.Level, travel, contact, canParry: true, isProjectile: false, out var normal, out var resolvedDefense, at, unit, p.LevelClampDelta, zeroLevelBlocked: p.ClashesAtZeroLevel, isUnitTargeted: dashTargeted);
                if (result == DefenseResult.Parried || result == DefenseResult.Blocked)
                    NotifyDefenseBlockedDamage(target, resolvedDefense, srcAb?.EstimateDashHitDamage(this, unit, dash, target) ?? 0f, result == DefenseResult.Parried, srcAb, unit);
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
                // Before the hit: this step may have carried the dasher past the target.
                if (p.StopOnHit) PlaceAtContact(unit, p, from, to, at, target.HullRadius);
                if (srcAb != null)
                {
                    var prevTravel = activeDamageTravelDir;
                    int prevCode = activeDamageAbilityCode;
                    bool prevMaster = activeDamageFromMaster;
                    activeDamageTravelDir = travel;
                    activeDamageAbilityCode = dash.AbilityIndex;
                    activeDamageFromMaster = unit.Kind == UnitKind.Master;
                    try { srcAb.OnDashHit(this, unit, target); }
                    finally
                    {
                        activeDamageTravelDir = prevTravel;
                        activeDamageAbilityCode = prevCode;
                        activeDamageFromMaster = prevMaster;
                    }
                }
                if (unit.Dash != dash) return true;
                if (p.StopOnHit) { EndDash(unit, DashEnd.Hit); return true; }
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
            if (Nav != null && Nav.IsLoaded)
            {
                if (dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle)
                    unit.Position = SettleOnNav(unit.Position, dash.StartZone, dash.StartComponent);
                else if (dash.Params.TerrainMode != DashTerrainMode.PassThrough)
                    unit.Position = Nav.SettleDashPosition(unit.Position, dash.From, dash.StartZone, dash.StartComponent);
            }
            RecordDashEnd(unit, dash.AbilityIndex, reason);
            if (dash.AbilityIndex >= 0)
            {
                int prevCode = activeDamageAbilityCode;
                bool prevMaster = activeDamageFromMaster;
                activeDamageAbilityCode = dash.AbilityIndex;
                activeDamageFromMaster = unit.Kind == UnitKind.Master;
                try { unit.abilities[dash.AbilityIndex].OnDashFinish(this, unit, dash, reason); }
                finally { activeDamageAbilityCode = prevCode; activeDamageFromMaster = prevMaster; }
            }
            if (unit.Dash == null) SettleUnit(unit);
        }

        public bool HasUnitCollision(Unit unit) =>
            unit != null && unit.HasUnitCollision && UnitHeight(unit) <= 1f;

        /// <summary>Lua DashManager:SettleUnit / FindClearSpaceForUnit: keeps free spots untouched, else settles to the nearest clear traversable spot.</summary>
        public Vector2 FindClearSpace(Unit unit, Vector2 desired)
        {
            var pos = SettleOnNav(desired);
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
