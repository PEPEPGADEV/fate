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
        public void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p)
        {
            if (!unit.IsAlive || speed <= 0f || Vector2.Distance(unit.Position, destination) <= Epsilon) return;
            unit.MoveTarget = null;
            unit.Dash = new DashState(destination, speed, unit.abilities.IndexOf(source), p) { From = unit.Position };
            Face(unit, destination - unit.Position, instant: true);
        }

        void BeginDashTick()
        {
            foreach (var u in units)
                if (u.Dash is DashState d) { d.From = u.Position; d.Moved = d.Arrived = false; d.PendingEnd = null; }
        }

        // Lua MoveDash: one straight step, clipped where the dash's duration runs out.
        static void MoveDash(Unit unit, DashState dash, float dt)
        {
            float step = dash.Speed * Math.Min(dt, Math.Max(0f, dash.Params.Duration - dash.Elapsed));
            dash.Elapsed += dt;
            dash.Moved = true;
            var to = dash.Destination - unit.Position;
            float distance = to.Length();
            // Lua snaps the sub-unit rounding left on the last step onto the destination.
            if (distance <= step || distance - step < 1f) { unit.Position = dash.Destination; dash.Arrived = true; }
            else unit.Position += to / distance * step;
        }

        // Lua CombatColliderManager:Resolve for dash pairs: earliest contact first; equal LVL cancels both,
        // otherwise the lower LVL is cancelled at the contact point.
        // shortcut: no on_attack_collide hooks yet (book W); add them with the first ability that has one.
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
                if (ContactTime(a.Dash.From, a.Position, b.Dash.From, b.Position, radius) is float t) clashes.Add((t, i, j));
            }
            clashes.Sort((x, y) => x.t != y.t ? x.t.CompareTo(y.t) : x.a != y.a ? x.a.CompareTo(y.a) : x.b.CompareTo(y.b));
            foreach (var (t, i, j) in clashes)
            {
                var a = units[i];
                var b = units[j];
                if (a.Dash == null || b.Dash == null || a.Dash.PendingEnd != null || b.Dash.PendingEnd != null) continue;
                int la = a.Dash.Params.Level, lb = b.Dash.Params.Level;
                if (la <= lb) CancelAtContact(a, t);
                if (lb <= la) CancelAtContact(b, t);
            }
        }

        static void CancelAtContact(Unit unit, float t)
        {
            var d = unit.Dash;
            unit.Position = d.From + (unit.Position - d.From) * t;
            d.PendingEnd = DashEnd.Collide;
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
                ResolveDashHits(u, d);
                if (u.Dash != d) continue;
                if (d.Arrived) EndDash(u, DashEnd.Completed);
                else if (d.Elapsed >= d.Params.Duration - Epsilon) EndDash(u, DashEnd.Duration);
            }
        }

        // Lua ResolveUnitHits over this tick's segment: nearest along the path first; a defense may block
        // or deflect the dash; StopOnHit ends it at the contact point.
        void ResolveDashHits(Unit unit, DashState dash)
        {
            var p = dash.Params;
            var from = dash.From;
            var to = unit.Position;
            var delta = to - from;
            float lengthSquared = delta.LengthSquared();
            // Lua FindUnitsInLine; its width is taken to reach the target's hull, as Dota's line search does.
            float width = Math.Max(p.HitRadius, p.ForwardRadius) + HullRadius;
            hitCandidates.Clear();
            foreach (var other in units)
            {
                if (other == unit || !other.IsAlive || other.Id == dash.IgnoreId) continue;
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

                var result = ResolveDefense(target, p.Level, delta, unit.Position, canParry: true, out var normal, at);
                if (result == DefenseResult.Parried)
                {
                    PlaceAtContact(unit, p, from, to, at);
                    if (ParryDash(unit, dash, normal, target)) return;
                    result = DefenseResult.Blocked;
                }
                if (result == DefenseResult.Blocked)
                {
                    PlaceAtContact(unit, p, from, to, at);
                    EndDash(unit, DashEnd.Blocked);
                    return;
                }
                // Before the hit: this step may have carried the dasher past the target.
                if (p.StopOnHit) PlaceAtContact(unit, p, from, to, at);
                if (dash.AbilityIndex >= 0) unit.abilities[dash.AbilityIndex].OnDashHit(this, unit, target);
                if (unit.Dash != dash) return;
                if (p.StopOnHit) { EndDash(unit, DashEnd.Hit); return; }
            }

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
                var offset = dash.Destination - unit.Position;
                dash.Destination = unit.Position + offset - n * (2f * Vector2.Dot(offset, n));
            }
            dash.Parried = true;
            dash.IgnoreId = defender.Id;
            Face(unit, dash.Destination - unit.Position, instant: true);
            unit.LastParriedTick = Tick;
            return true;
        }

        /// <summary>Ends the unit's dash and tells its ability why (Lua on_finish).</summary>
        void EndDash(Unit unit, DashEnd reason)
        {
            var dash = unit.Dash;
            if (dash == null) return;
            unit.Dash = null;
            unit.LastDashAbility = dash.AbilityIndex;
            unit.LastDashEnd = reason;
            unit.LastDashEndTick = Tick;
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
