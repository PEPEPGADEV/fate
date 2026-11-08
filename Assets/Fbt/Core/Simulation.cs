using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Server-authoritative world. Everything advances only in Step(), in unit spawn order.
    public sealed class Simulation
    {
        public const int TickRate = 30;
        public const float TickDt = 1f / TickRate;
        // Absorbs float drift when a duration is counted down tick by tick (far below one tick).
        const float Epsilon = 1e-4f;

        readonly List<Unit> units = new List<Unit>();

        public long Tick { get; private set; }
        public IReadOnlyList<Unit> Units => units;

        public Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed)
        {
            var unit = new Unit(units.Count, team, position, maxHealth, moveSpeed);
            units.Add(unit);
            return unit;
        }

        public void IssueMove(Unit unit, Vector2 point)
        {
            // shortcut: orders during a cast are dropped; add the source's two-slot order buffer when a hero needs it.
            if (!unit.IsAlive || unit.IsStunned || unit.Casting != null) return;
            unit.MoveTarget = point;
        }

        public bool IssueCast(Unit unit, Ability ability, CastTarget target)
        {
            if (!unit.IsAlive || unit.IsStunned || unit.Casting != null) return false;
            if (!unit.HasAbility(ability) || !ability.IsReady) return false;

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

        // Refreshing the same modifier type from the same caster keeps the later deadline.
        public T ApplyModifier<T>(Unit target, Unit caster, float duration) where T : Modifier, new()
        {
            if (!target.IsAlive || duration <= 0f) return null;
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
            if (!target.IsAlive || amount <= 0f) return 0f;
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

            if (unit.MoveTarget is Vector2 goal)
            {
                var to = goal - unit.Position;
                float dist = to.Length();
                float step = unit.MoveSpeed * dt;
                if (dist <= step)
                {
                    unit.Position = goal;
                    unit.MoveTarget = null;
                }
                else unit.Position += to / dist * step;
            }
        }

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
        }
    }
}
