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

        readonly List<(Unit unit, Vector2 at)> hitCandidates = new List<(Unit, Vector2)>();
        readonly List<(float t, int a, int b)> clashes = new List<(float, int, int)>();

        /// <summary>
        /// Lua DashManager:CreateLinear: moves the unit in a straight line to the destination, facing it.
        /// Hits call source.OnDashHit, the end calls source.OnDashFinish.
        /// </summary>
        public void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune = false) =>
            StartDash(unit, source, destination, speed, p, slowImmune, null);

        // Created by ChatGPT/Codex: W's route is serialized with its ability index.
        internal void StartDash(Unit unit, Ability source, Vector2[] waypoints, float speed, DashParams p) =>
            StartDash(unit, source, waypoints[0], speed, p, false, waypoints);

        // Created by ChatGPT/Codex.
        void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune, Vector2[] waypoints)
        {
            if (!unit.IsAlive || speed <= 0f || waypoints == null && Vector2.Distance(unit.Position, destination) <= Epsilon) return;
            // Created by ChatGPT/Codex: the combo charge is anchored and flight owns its own dash.
            if (ZenitsuCombo.Of(unit) is ZenitsuCombo combo && combo.Active && source != combo.DashAbility) return;
            // Created by ChatGPT/Codex: a newer dash releases an older E's movement claim.
            DisplaceUnit(unit, source);
            unit.MoveTarget = null;
            unit.Dash = new DashState(destination, speed, unit.abilities.IndexOf(source), p) { From = unit.Position };
            // Created by ChatGPT/Codex: keep one clock and hit list for the whole route.
            if (waypoints != null)
            {
                unit.Dash.Waypoints = waypoints;
                unit.Dash.Segments = new List<DashSegment>();
                unit.Dash.RouteEndFacing = waypoints[waypoints.Length - 1]
                    - (waypoints.Length > 1 ? waypoints[waypoints.Length - 2] : unit.Position);
            }
            // Created by ChatGPT/Codex: attacks born inside D's radius slow before their first move.
            unit.Dash.Clock = new AttackClock(nextAttackId++, slowImmune);
            TrySlowAttack(unit.Dash.Clock, unit, unit.Position);
            if (!p.KeepFacing) Face(unit, destination - unit.Position, instant: true);
        }

        void BeginDashTick()
        {
            foreach (var u in units)
                if (u.Dash is DashState d)
                {
                    d.From = u.Position;
                    d.Moved = d.Arrived = false;
                    d.PendingEnd = null;
                    d.Segments?.Clear();
                }
        }

        static bool IgnoresTerrainDuringDash(Unit unit, DashState dash) =>
            dash.AbilityIndex >= 0 && unit.abilities[dash.AbilityIndex] is ZenitsuComboDash;

        // Lua MoveDash: one straight step, clipped where the dash's duration runs out.
        void MoveDash(Unit unit, DashState dash, float dt)
        {
            float duration = Math.Min(dt, Math.Max(0f, dash.Params.Duration - dash.Elapsed));
            float step = dash.Speed * duration;
            // Created by ChatGPT/Codex: integrate the linear ramp across tick boundaries on the dash clock.
            float ramp = dash.Params.AccelerationDuration;
            if (ramp > 0f)
            {
                float rampFrom = Math.Min(ramp, dash.Elapsed), rampTo = Math.Min(ramp, dash.Elapsed + duration);
                step -= dash.Speed * (1f - dash.Params.AccelerationStart) * (rampTo - rampFrom) * (1f - (rampFrom + rampTo) / (2f * ramp));
            }
            dash.Elapsed += dt;
            dash.Moved = true;
            // Created by ChatGPT/Codex: spend the rest of the tick after turning at a waypoint.
            if (dash.Waypoints != null)
            {
                MoveRoutedDash(unit, dash, step, dash.Speed * dt);
                return;
            }
            var to = dash.Destination - unit.Position;
            float distance = to.Length();
            // Lua snaps the sub-unit rounding left on the last step onto the destination.
            bool arrived = distance <= step || distance - step < 1f;
            var desired = arrived ? dash.Destination : unit.Position + to / distance * step;
            if (Nav != null && Nav.IsLoaded && !IgnoresTerrainDuringDash(unit, dash)
                && !Nav.TraceSegment(unit.Position, desired, out var safe))
            {
                unit.Position = safe;
                dash.Arrived = true;
                return;
            }
            unit.Position = desired;
            if (arrived) dash.Arrived = true;
        }

        // Created by ChatGPT/Codex.
        void MoveRoutedDash(Unit unit, DashState dash, float remaining, float tickDistance)
        {
            bool checkNav = Nav != null && Nav.IsLoaded && !IgnoresTerrainDuringDash(unit, dash);
            float traveled = 0f, end = 0f;
            while (remaining > 0f && !dash.Arrived)
            {
                var from = unit.Position;
                var delta = dash.Destination - from;
                float distance = delta.Length();
                bool reached = distance - remaining < 1f;
                float step = reached ? distance : remaining;
                var desired = reached ? dash.Destination : (distance > 1e-4f ? from + delta / distance * step : from);
                if (checkNav && !Nav.TraceSegment(from, desired, out var safe))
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

        // Lua CombatColliderManager:Resolve for dash pairs: earliest contact first; equal LVL cancels both,
        // otherwise the lower LVL is cancelled at the contact point.
        // shortcut: clashes are not lag-compensated (both dashers move now); revisit if dash duels feel unfair at high ping.
        void ResolveDashClashes()
        {
            clashes.Clear();
            for (int i = 0; i < units.Count; i++)
            for (int j = i + 1; j < units.Count; j++)
            {
                var a = units[i];
                var b = units[j];
                if (a.Dash == null || b.Dash == null || a.Team == b.Team) continue;
                if (a.Dash.Params.Level <= 0 || b.Dash.Params.Level <= 0) continue;
                float radius = Math.Max(a.Dash.Params.CollisionRadius, b.Dash.Params.CollisionRadius) + HullRadius + 1f;
                if (DashContactTime(a, b, radius) is float t) clashes.Add((t, i, j));
            }
            clashes.Sort((x, y) => x.t != y.t ? x.t.CompareTo(y.t) : x.a != y.a ? x.a.CompareTo(y.a) : x.b.CompareTo(y.b));
            foreach (var (t, i, j) in clashes)
            {
                var a = units[i];
                var b = units[j];
                if (a.Dash == null || b.Dash == null || a.Dash.PendingEnd != null || b.Dash.PendingEnd != null) continue;
                int la = a.Dash.Params.Level, lb = b.Dash.Params.Level;
                // Created by ChatGPT/Codex: a fully charged Zenitsu dash only clashes with its own LVL or higher.
                if ((la < lb && ZenitsuChargedDash.IsFullDash(b)) || (lb < la && ZenitsuChargedDash.IsFullDash(a))) continue;
                // Created by ChatGPT/Codex: book W deflects without losing a clash to a stronger attack.
                // Check higher-LVL Book W first so two clashing Book Ws are symmetric regardless of Unit.Id.
                if (la >= lb ? (BookParry(a, b, t) || BookParry(b, a, t)) : (BookParry(b, a, t) || BookParry(a, b, t))) continue;
                if (la <= lb) CancelAtContact(a, t);
                if (lb <= la) CancelAtContact(b, t);
            }
        }

        // Created by ChatGPT/Codex: the W protection stays until FinishDashes, including an equal-LVL parry.
        bool BookParry(Unit defender, Unit attacker, float t)
        {
            if (!IkkiBookDash.IsBackward(defender)) return false;
            var own = defender.Dash;
            var other = attacker.Dash;
            if (other.Params.Level > own.Params.Level) return !IkkiBookDash.IsBackward(attacker);
            if (other.Parried) return true;
            var attackerAt = DashPositionAt(attacker, t);
            var defenderAt = DashPositionAt(defender, t);
            var heading = other.Destination - attackerAt;
            var normal = DeflectNormal(heading, attackerAt - defenderAt, (Tick + defender.Id) % 2 == 0);
            if (ParryDash(attacker, other, normal, defender))
            {
                if (other.Params.Level == own.Params.Level) own.PendingEnd = DashEnd.Parried;
                return true;
            }
            return other.Params.Level < own.Params.Level;
        }

        static Vector2 DashPositionAt(Unit unit, float t)
        {
            var d = unit.Dash;
            if (d.Segments != null)
                foreach (var segment in d.Segments)
                    if (t <= segment.End) return segment.At(t);
            return d.From + (unit.Position - d.From) * t;
        }

        static void CancelAtContact(Unit unit, float t)
        {
            var d = unit.Dash;
            d.PendingEnd = DashEnd.Collide;
            // Created by ChatGPT/Codex: a clash can stop a routed dash on either side of a turn.
            if (d.Segments != null)
                foreach (var segment in d.Segments)
                    if (t <= segment.End)
                    {
                        unit.Position = segment.At(t);
                        return;
                    }
            unit.Position = d.From + (unit.Position - d.From) * t;
        }

        // Created by ChatGPT/Codex: only compare segments that were traversed at the same time.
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
            foreach (var u in units)
            {
                var d = u.Dash;
                if (d == null || !(d.Moved || d.PendingEnd != null)) continue;
                if (d.PendingEnd is DashEnd end) { EndDash(u, end); continue; }
                // Created by ChatGPT/Codex: each leg has its own heading and jump bonus.
                if (!d.Params.NoUnitHits)
                {
                    if (d.Segments == null) ResolveDashHits(u, d, d.From, u.Position);
                    else
                        foreach (var segment in d.Segments)
                        {
                            if (segment.Index < 0) break;
                            // Created by ChatGPT/Codex: keep the current leg's contacts across simulation ticks.
                            if (d.Params.HitPerPathSegment && d.HitSegmentIndex != segment.Index) d.hitIds.Clear();
                            d.HitSegmentIndex = segment.Index;
                            if (ResolveDashHits(u, d, segment.From, segment.To)) break;
                        }
                }
                if (u.Dash != d) continue;
                if (d.Arrived) EndDash(u, DashEnd.Completed);
                else if (d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Duration);
            }
        }

        // Lua ResolveUnitHits over this tick's segment: nearest along the path first; a defense may block
        // or deflect the dash; StopOnHit ends it at the contact point.
        bool ResolveDashHits(Unit unit, DashState dash, Vector2 from, Vector2 to)
        {
            var p = dash.Params;
            var delta = to - from;
            float lengthSquared = delta.LengthSquared();
            // Lua FindUnitsInLine; its width is taken to reach the target's hull, as Dota's line search does.
            float width = Math.Max(p.HitRadius, p.ForwardRadius) + HullRadius;
            hitCandidates.Clear();
            foreach (var other in units)
            {
                if (other == unit || !other.IsAlive || other.Id == dash.IgnoreId) continue;
                // Created by ChatGPT/Codex: protected casters cannot block, parry or absorb enemy contacts.
                if (other.IsComboProtected) continue;
                // Created by ChatGPT/Codex: book W accepts only effects aimed directly at its unit.
                if (other.IsDirectOnly && !(dash.AbilityIndex >= 0 && unit.abilities[dash.AbilityIndex] is ZenitsuT dance
                    && dance.DirectTargetId == other.Id)) continue;
                if (!dash.Parried && other.Team == unit.Team) continue;
                // Targets where the dasher's player saw them (lag compensation).
                var seen = SeenPosition(unit, other);
                if (DistanceToSegment(seen, from, to) <= width) hitCandidates.Add((other, seen));
            }
            hitCandidates.Sort((x, y) =>
            {
                float px = Progress(x.at), py = Progress(y.at);
                return px != py ? px.CompareTo(py) : x.unit.Id.CompareTo(y.unit.Id);
            });

            foreach (var (target, at) in hitCandidates)
            {
                if ((p.ForwardRadius >= 0f || p.FrontOnly) && ContactDistance(p, from, to, at) == null) continue;
                if (dash.hitIds.Contains(target.Id)) continue;
                dash.hitIds.Add(target.Id);

                var contact = from + delta * Progress(at);
                var result = ResolveDefense(target, p.Level, delta, contact, canParry: true, out var normal, at);
                if (result == DefenseResult.Parried)
                {
                    PlaceAtContact(unit, p, from, to, at);
                    if (ParryDash(unit, dash, normal, target)) return true;
                    result = DefenseResult.Blocked;
                }
                if (result == DefenseResult.Blocked)
                {
                    PlaceAtContact(unit, p, from, to, at);
                    EndDash(unit, DashEnd.Blocked);
                    return true;
                }
                // Before the hit: this step may have carried the dasher past the target.
                if (p.StopOnHit) PlaceAtContact(unit, p, from, to, at);
                if (dash.AbilityIndex >= 0) unit.abilities[dash.AbilityIndex].OnDashHit(this, unit, target);
                if (unit.Dash != dash) return true;
                if (p.StopOnHit) { EndDash(unit, DashEnd.Hit); return true; }
            }
            return false;

            float Progress(Vector2 point) =>
                lengthSquared <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - from, delta) / lengthSquared, 0f, 1f);
        }

        // Lua GetUnitContactDistance: how far along the step the dasher touches the target, or null when the
        // target is outside the hit shape (behind it with FrontOnly, beyond the forward reach).
        internal static float? ContactDistance(DashParams p, Vector2 from, Vector2 to, Vector2 target)
        {
            var delta = to - from;
            float length = delta.Length();
            if (length <= 0.001f) return null;
            var direction = delta / length;
            var toTarget = target - from;
            float along = Vector2.Dot(toTarget, direction);
            if (p.FrontOnly && along < 0f) return null;
            var perpendicular = toTarget - direction * along;
            float combined = p.HitRadius + HullRadius;
            float offsetSquared = combined * combined - perpendicular.LengthSquared();
            float entry = MathF.Sqrt(Math.Max(0f, offsetSquared));
            if (p.ForwardRadius >= 0f)
            {
                if (offsetSquared < 0f) return null;
                float forward = p.ForwardRadius + HullRadius;
                entry = combined > 0f ? entry * forward / combined : forward;
                if (along - entry > length || along + entry < 0f) return null;
            }
            return Math.Clamp(along - entry, 0f, length);
        }

        static void PlaceAtContact(Unit unit, DashParams p, Vector2 from, Vector2 to, Vector2 target)
        {
            if (ContactDistance(p, from, to, target) is float c) unit.Position = from + Vector2.Normalize(to - from) * c;
        }

        // Lua DashManager:Parry: mirrors the rest of the route about the normal through the current position;
        // the dash then hits both teams except its source and the defender.
        bool ParryDash(Unit unit, DashState dash, Vector2 normal, Unit defender)
        {
            if (dash.Arrived) return false;
            var heading = dash.Destination - unit.Position;
            var n = normal.Length() >= 0.001f ? normal : -heading;
            if (n.Length() >= 0.001f && Vector2.Dot(heading, n) < 0f)
            {
                n = Vector2.Normalize(n);
                // Created by ChatGPT/Codex: the reflected W keeps every remaining turn.
                if (dash.Waypoints != null)
                {
                    for (int i = dash.WaypointIndex; i < dash.Waypoints.Length; i++)
                        dash.Waypoints[i] = Reflect(dash.Waypoints[i]);
                    if (dash.RouteEndFacing.LengthSquared() > 1e-6f)
                        dash.RouteEndFacing = dash.RouteEndFacing - n * (2f * Vector2.Dot(dash.RouteEndFacing, n));
                }
                dash.Destination = Reflect(dash.Destination);
            }
            dash.Parried = true;
            dash.IgnoreId = defender.Id;
            Face(unit, dash.Destination - unit.Position, instant: true);
            RecordParry(unit);
            return true;

            // Created by ChatGPT/Codex.
            Vector2 Reflect(Vector2 point)
            {
                var offset = point - unit.Position;
                return unit.Position + offset - n * (2f * Vector2.Dot(offset, n));
            }
        }

        /// <summary>Ends the unit's dash and tells its ability why (Lua on_finish).</summary>
        internal void EndDash(Unit unit, DashEnd reason)
        {
            var dash = unit.Dash;
            if (dash == null) return;
            unit.Dash = null;
            RecordDashEnd(unit, dash.AbilityIndex, reason);
            if (dash.AbilityIndex >= 0) unit.abilities[dash.AbilityIndex].OnDashFinish(this, unit, dash, reason);
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float ls = ab.LengthSquared();
            float t = ls <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - a, ab) / ls, 0f, 1f);
            return Vector2.Distance(point, a + ab * t);
        }
    }
}
