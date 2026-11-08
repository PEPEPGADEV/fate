using System.Numerics;

namespace Fbt.Core
{
    public readonly struct CastTarget
    {
        public readonly Vector2 Point;
        public readonly Unit Unit;

        internal CastTarget(Vector2 point, Unit unit)
        {
            Point = point;
            Unit = unit;
        }

        public static CastTarget None => default;
        public static CastTarget At(Vector2 point) => new CastTarget(point, null);
        public static CastTarget On(Unit unit) => new CastTarget(unit.Position, unit);
    }

    // Numbers come from data; each ability's behavior is a subclass overriding Execute.
    public abstract class Ability
    {
        /// <summary>Simulated seconds on the caster's clock; 0 = instant.</summary>
        public float CastTime { get; set; }
        public float Cooldown { get; set; }
        public float CooldownRemaining { get; internal set; }
        public bool IsReady => CooldownRemaining <= 0f;

        /// <summary>The effect, after a cast completes. The cooldown is already running.</summary>
        protected internal abstract void Execute(Simulation sim, Unit caster, CastTarget target);

        /// <summary>A dash started by this ability touched an enemy (once per enemy per dash).</summary>
        protected internal virtual void OnDashHit(Simulation sim, Unit caster, Unit target) { }
    }
}
