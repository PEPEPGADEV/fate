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
            Face(unit, point - unit.Position, instant: false);
            return true;
        }

        public bool IssueCast(Unit unit, Ability ability, CastTarget target)
        {
            if (!CanAct(unit) || !unit.HasAbility(ability) || !ability.IsReady) return false;

            unit.MoveTarget = null;
            unit.LastCastAbility = unit.abilities.IndexOf(ability);
            unit.LastCastTick = Tick;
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
            Face(unit, destination - unit.Position, instant: true);
        }

        /// <summary>
        /// Lua ScaledModifier:ApplyKnockback without lift: pushes <paramref name="target"/> along
        /// <paramref name="direction"/> by <paramref name="distance"/> over <paramref name="duration"/>
        /// seconds of <paramref name="caster"/>'s clock. Replaces a running knockback and ends a dash.
        /// </summary>
        public void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration)
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f) return;
            if (direction.LengthSquared() < 1e-12f) direction = target.Facing;
            direction = Vector2.Normalize(direction);
            target.Dash = null;
            target.Knockback = new KnockbackState(target.Position, target.Position + direction * Math.Max(0f, distance), duration, caster?.Id ?? target.Id);
        }

        /// <summary>Lua CustomDefense:Apply: replaces the target's defense with a new one.</summary>
        public DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry)
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f || level <= 0 || !(angle > 0f && angle <= 360f)) return null;
            target.modifiers.RemoveAll(m => m is DefenseModifier);
            var d = new DefenseModifier { Parent = target, Caster = caster, Remaining = duration, Level = Math.Min(level, 6), Angle = angle, Parry = parry };
            target.modifiers.Add(d);
            return d;
        }

        /// <summary>
        /// Lua CustomDefense:ResolveHit for the regular slot: an attack of <paramref name="attackLevel"/>
        /// travelling along <paramref name="travel"/> meets the target's defense. Outside the arc or
        /// without a defense: NoDefense. Level at most the defense's: Blocked, or Parried with the
        /// surface <paramref name="normal"/> when the defense parries and the caller can bounce the
        /// attack. Stronger: Pierced, and the defense is gone. LVL 0 attacks ignore defenses.
        /// </summary>
        public DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal)
        {
            normal = default;
            if (attackLevel <= 0) return DefenseResult.NoDefense;
            DefenseModifier d = null;
            foreach (var m in target.modifiers) if (m is DefenseModifier dm) { d = dm; break; }
            if (d == null) return DefenseResult.NoDefense;
            if (d.Angle < 360f)
            {
                float length = travel.Length() * target.Facing.Length();
                if (length < 1e-6f) return DefenseResult.NoDefense;
                float dot = -Vector2.Dot(target.Facing, travel) / length;
                if (dot < MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) return DefenseResult.NoDefense;
            }
            if (attackLevel > d.Level)
            {
                if (IsAuthority) target.modifiers.Remove(d);
                return DefenseResult.Pierced;
            }
            if (d.Parry == ParryKind.None || !canParry) return DefenseResult.Blocked;
            normal = d.Parry == ParryKind.Deflect
                ? DeflectNormal(travel, attackPosition - target.Position, (Tick + target.Id) % 2 == 0)
                : d.Angle < 360f ? target.Facing : -travel;
            return DefenseResult.Parried;
        }

        /// <summary>
        /// Lua CustomDefense:DeflectNormal: the mirror normal that turns an attack travelling along
        /// <paramref name="direction"/> 90 degrees aside, toward the side <paramref name="offset"/>
        /// (defender to attack) leans to; dead centre (under 1 unit) takes <paramref name="leftWhenCentred"/>.
        /// </summary>
        // shortcut: dead centre picks its side from the tick and unit id instead of Lua's RandomInt, so client and server agree.
        public static Vector2 DeflectNormal(Vector2 direction, Vector2 offset, bool leftWhenCentred)
        {
            if (direction.Length() < 0.001f) return Vector2.Zero;
            var forward = Vector2.Normalize(direction);
            var side = new Vector2(-forward.Y, forward.X);
            float lateral = Vector2.Dot(offset, side);
            if (MathF.Abs(lateral) < 1f) lateral = leftWhenCentred ? 1f : -1f;
            if (lateral < 0f) side = -side;
            return Vector2.Normalize(side - forward);
        }

        /// <summary>Sets where the unit turns to; a dash or a scripted turn faces at once.</summary>
        static void Face(Unit unit, Vector2 direction, bool instant)
        {
            if (direction.LengthSquared() < 1e-6f) return;
            unit.FacingGoal = Vector2.Normalize(direction);
            if (instant) unit.Facing = unit.FacingGoal;
        }

        /// <summary>Turns Facing toward FacingGoal by the Dota turn rate (radians per 0.03 s).</summary>
        static void Turn(Unit unit, float dt)
        {
            float step = unit.TurnRate / 0.03f * dt;
            float current = MathF.Atan2(unit.Facing.Y, unit.Facing.X);
            float goal = MathF.Atan2(unit.FacingGoal.Y, unit.FacingGoal.X);
            float delta = goal - current;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            if (MathF.Abs(delta) <= step) { unit.Facing = unit.FacingGoal; return; }
            float a = current + MathF.Sign(delta) * step;
            unit.Facing = new Vector2(MathF.Cos(a), MathF.Sin(a));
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
            if (unit.LockRemaining > 0f) unit.LockRemaining = unit.LockRemaining - dt <= Epsilon ? 0f : unit.LockRemaining - dt;

            // A knockback moves the unit even while stunned, on its caster's clock.
            bool knocked = unit.Knockback != null;
            if (knocked) StepKnockback(unit, unit.Knockback);

            if (unit.IsStunned)
            {
                // Source rule: a stun-interrupted cast still pays its full cooldown.
                if (unit.Casting != null) unit.Casting.CooldownRemaining = unit.Casting.Cooldown;
                unit.Casting = null;
                unit.MoveTarget = null;
                unit.Dash = null;
                return;
            }

            Turn(unit, dt);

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

            // shortcut: units move while still turning; Dota waits until they face within ~11 degrees.
            if (!knocked && unit.MoveTarget is Vector2 goal)
            {
                Face(unit, goal - unit.Position, instant: false);
                if (MoveToward(unit, goal, unit.MoveSpeed * dt)) unit.MoveTarget = null;
            }
        }

        void StepKnockback(Unit unit, KnockbackState k)
        {
            var owner = GetUnit(k.ClockOwnerId) ?? unit;
            k.Elapsed += TickDt * owner.TimeScale;
            float progress = Math.Min(1f, k.Elapsed / k.Duration);
            unit.Position = k.Start + (k.End - k.Start) * progress;
            if (progress >= 1f - Epsilon) unit.Knockback = null;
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
            unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null && unit.LockRemaining <= 0f;

        static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        void Complete(Unit caster, Ability ability, CastTarget target)
        {
            ability.CooldownRemaining = ability.Cooldown;
            caster.LastExecuteAbility = caster.abilities.IndexOf(ability);
            caster.LastExecuteTick = Tick;
            ability.Execute(this, caster, target);
        }

        static void Kill(Unit unit)
        {
            unit.modifiers.Clear();
            unit.Casting = null;
            unit.MoveTarget = null;
            unit.Dash = null;
            unit.Knockback = null;
            unit.LockRemaining = 0f;
        }
    }

    public enum DefenseResult : byte { NoDefense, Blocked, Parried, Pierced }
}
