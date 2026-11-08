using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // An active dash: plain data so it survives a snapshot and replays the same way.
    public sealed class DashState
    {
        internal readonly List<int> hitIds = new List<int>();

        internal DashState(Vector2 destination, float speed, float hitRadius, int abilityIndex)
        {
            Destination = destination;
            Speed = speed;
            HitRadius = hitRadius;
            AbilityIndex = abilityIndex;
        }

        public Vector2 Destination { get; }
        /// <summary>Distance per simulated second, on the unit's clock.</summary>
        public float Speed { get; }
        public float HitRadius { get; }
        /// <summary>Index of the ability that receives hits, or -1.</summary>
        public int AbilityIndex { get; }
        public IReadOnlyList<int> HitIds => hitIds;
    }

    /// <summary>Instant dash toward the target point, capped at Range; damages each enemy it passes once.</summary>
    public sealed class LinearDash : Ability
    {
        public float Speed { get; set; } = 1200f;
        public float Range { get; set; } = 600f;
        public float HitRadius { get; set; } = 120f;
        public float Damage { get; set; } = 100f;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var offset = target.Point - caster.Position;
            float dist = offset.Length();
            if (dist <= 0f) return;
            var destination = dist > Range ? caster.Position + offset / dist * Range : target.Point;
            sim.StartDash(caster, this, destination, Speed, HitRadius);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            sim.ApplyDamage(caster, target, Damage);
    }
}
