using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // The world. Everything advances only in Step(), in unit spawn order.
    public sealed partial class Simulation
    {
        // 60 Hz: hero duels need fine timing (parry/combo windows, dash contact); see DECISIONS.md.
        // Durations are in seconds everywhere, so nothing else depends on this number.
        public const int TickRate = 60;
        public const float TickDt = 1f / TickRate;
        // Absorbs float drift when a duration is counted down tick by tick (far below one tick).
        const float Epsilon = 1e-4f;

        readonly List<Unit> units = new List<Unit>();

        public Simulation(bool isAuthority = true)
        {
            IsAuthority = isAuthority;
        }

        /// <summary>False on a client mirror: it predicts motion but never decides damage or modifiers.</summary>
        public bool IsAuthority { get; }
        public long Tick { get; private set; }
        public IReadOnlyList<Unit> Units => units;

        public Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
        {
            var unit = new Unit(units.Count, team, position, maxHealth, moveSpeed, loadout);
            units.Add(unit);
            Loadouts.Apply(unit);
            return unit;
        }

        public Unit GetUnit(int id) => id >= 0 && id < units.Count ? units[id] : null;

        // Entry point for player input, local or from the network.
        public bool Apply(Unit unit, Order order)
        {
            if (!IsFinite(order.Point)) return false;
            switch (order.Kind)
            {
                case OrderKind.Move:
                    return IssueMove(unit, order.Point);
                case OrderKind.Cast:
                    if (order.AbilityIndex < 0 || order.AbilityIndex >= unit.abilities.Count) return false;
                    return IssueCast(unit, unit.abilities[order.AbilityIndex], CastTarget.At(order.Point));
                default:
                    return false;
            }
        }

        public bool IssueMove(Unit unit, Vector2 point)
        {
            // shortcut: orders during a cast or dash are dropped; add the source's two-slot order buffer when a hero needs it.
            if (!CanAct(unit)) return false;
            unit.MoveTarget = point;
            return true;
        }

        public bool IssueCast(Unit unit, Ability ability, CastTarget target)
        {
            if (!CanAct(unit) || !unit.HasAbility(ability) || !ability.IsReady) return false;

            unit.MoveTarget = null;
            if (ability.CastTime <= 0f)
            {
                Complete(unit, ability, target);
                return true;
            }
            unit.Casting = ability;
            unit.CastTarget = target;
            unit.CastRemaining = ability.CastTime;
            return true;
        }

        /// <summary>Moves the unit in a straight line to the destination; hits call source.OnDashHit once per enemy.</summary>
        public void StartDash(Unit unit, Ability source, Vector2 destination, float speed, float hitRadius)
        {
            if (!unit.IsAlive || speed <= 0f || Vector2.Distance(unit.Position, destination) <= Epsilon) return;
            unit.MoveTarget = null;
            unit.Dash = new DashState(destination, speed, hitRadius, unit.abilities.IndexOf(source));
        }

        // Refreshing the same modifier type from the same caster keeps the later deadline.
        public T ApplyModifier<T>(Unit target, Unit caster, float duration) where T : Modifier, new()
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f) return null;
            foreach (var m in target.modifiers)
            {
                if (m is T existing && existing.Caster == caster)
                {
                    existing.Remaining = Math.Max(existing.Remaining, duration);
                    return existing;
                }
            }
            var modifier = new T { Parent = target, Caster = caster, Remaining = duration };
            target.modifiers.Add(modifier);
            return modifier;
        }

        // Returns the damage actually dealt.
        public float ApplyDamage(Unit source, Unit target, float amount)
        {
            if (!IsAuthority || !target.IsAlive || amount <= 0f) return 0f;
            float dealt = Math.Min(amount, target.Health);
            target.Health -= dealt;
            if (!target.IsAlive) Kill(target);
            return dealt;
        }

        public IEnumerable<Unit> UnitsInRadius(Vector2 center, float radius)
        {
            float r2 = radius * radius;
            foreach (var u in units)
                if (u.IsAlive && Vector2.DistanceSquared(u.Position, center) <= r2)
                    yield return u;
        }

        public void Step()
        {
            Tick++;
            foreach (var unit in units)
                if (unit.IsAlive) StepUnit(unit);
        }

        void StepUnit(Unit unit)
        {
            // Every duration runs on the unit's own clock, so a time-scale change never makes it jump.
            float dt = TickDt * unit.TimeScale;

            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
            {
                var m = unit.modifiers[i];
                m.Remaining -= dt;
                if (m.Remaining <= Epsilon) unit.modifiers.RemoveAt(i);
            }
            foreach (var a in unit.abilities)
                if (a.CooldownRemaining > 0f)
                    a.CooldownRemaining = a.CooldownRemaining - dt <= Epsilon ? 0f : a.CooldownRemaining - dt;

            if (unit.IsStunned)
            {
                // Source rule: a stun-interrupted cast still pays its full cooldown.
                if (unit.Casting != null) unit.Casting.CooldownRemaining = unit.Casting.Cooldown;
                unit.Casting = null;
                unit.MoveTarget = null;
                unit.Dash = null;
                return;
            }

            if (unit.Dash != null)
            {
                StepDash(unit, unit.Dash, dt);
                return;
            }

            if (unit.Casting != null)
            {
                unit.CastRemaining -= dt;
                if (unit.CastRemaining <= Epsilon)
                {
                    var ability = unit.Casting;
                    unit.Casting = null;
                    Complete(unit, ability, unit.CastTarget);
                }
                return;
            }

            if (unit.MoveTarget is Vector2 goal && MoveToward(unit, goal, unit.MoveSpeed * dt))
                unit.MoveTarget = null;
        }

        void StepDash(Unit unit, DashState dash, float dt)
        {
            if (MoveToward(unit, dash.Destination, dash.Speed * dt)) unit.Dash = null;
            if (dash.AbilityIndex < 0) return;

            var ability = unit.abilities[dash.AbilityIndex];
            float r2 = dash.HitRadius * dash.HitRadius;
            // shortcut: hits test the end of each step, not the swept segment; fine while speed * dt < 2 * radius.
            foreach (var other in units)
            {
                if (other == unit || !other.IsAlive || other.Team == unit.Team) continue;
                if (dash.hitIds.Contains(other.Id)) continue;
                if (Vector2.DistanceSquared(other.Position, unit.Position) > r2) continue;
                dash.hitIds.Add(other.Id);
                ability.OnDashHit(this, unit, other);
            }
        }

        // Returns true when the unit arrived.
        static bool MoveToward(Unit unit, Vector2 goal, float step)
        {
            var to = goal - unit.Position;
            float dist = to.Length();
            if (dist <= step)
            {
                unit.Position = goal;
                return true;
            }
            unit.Position += to / dist * step;
            return false;
        }

        static bool CanAct(Unit unit) =>
            unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null;

        static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        void Complete(Unit caster, Ability ability, CastTarget target)
        {
            ability.CooldownRemaining = ability.Cooldown;
            ability.Execute(this, caster, target);
        }

        static void Kill(Unit unit)
        {
            unit.modifiers.Clear();
            unit.Casting = null;
            unit.MoveTarget = null;
            unit.Dash = null;
        }
    }
}
