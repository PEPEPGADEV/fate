using System.Numerics;

namespace Fbt.Core
{
    public readonly struct CastTarget
    {
        public readonly Vector2 Point;
        public readonly Unit Unit;
        // Created by ChatGPT/Codex.
        public readonly float Angle;

        internal CastTarget(Vector2 point, Unit unit, float angle = 0f)
        {
            Point = point;
            Unit = unit;
            Angle = angle;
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
        // Created by ChatGPT/Codex: passive slots show cooldowns but never accept cast orders.
        public virtual bool IsPassive => false;
        // Created by ChatGPT/Codex: unit-target orders are validated before starting a cast.
        public virtual bool RequiresUnitTarget => false;
        protected internal virtual bool CanTarget(Simulation sim, Unit caster, CastTarget target) => !RequiresUnitTarget || target.Unit != null;
        /// <summary>The slot ability whose order casts this one (a recast, as Ikki E2 through E), or null.</summary>
        public Ability CastFrom { get; internal set; }

        /// <summary>
        /// Ticks after a cast start within which the next start of this ability cannot fall
        /// (cast plus cooldown at this time scale; the cast alone under <see cref="Simulation.Wtf"/>).
        /// A cast event moving by less is the same cast re-predicted on a shifted client timeline.
        /// </summary>
        public long MinRecastTicks(float timeScale, bool wtf = false) =>
            timeScale > 0f ? (long)((MinCastTime + (wtf ? 0f : Cooldown)) / timeScale / Simulation.TickDt) : long.MaxValue;

        /// <summary>Cast time for this caster now (a buff may shorten it, as Ikki F does).</summary>
        public virtual float CastTimeFor(Unit caster) => CastTime;

        /// <summary>The shortest cast time <see cref="CastTimeFor"/> can return.</summary>
        protected virtual float MinCastTime => CastTime;

        /// <summary>The effect, after a cast completes. The cooldown is already running.</summary>
        protected internal abstract void Execute(Simulation sim, Unit caster, CastTarget target);

        /// <summary>The ability an order for this slot casts (Lua Spellbook swaps, as E to its recast while the marker flies).</summary>
        protected internal virtual Ability ActiveForm(Simulation sim, Unit caster) => this;

        /// <summary>Extra cast condition beyond cooldown and control (Lua CaptureCustomCastContext returning nil).</summary>
        protected internal virtual bool CanCast(Simulation sim, Unit caster) => true;

        /// <summary>A dash started by this ability touched an enemy (once per enemy per dash).</summary>
        protected internal virtual void OnDashHit(Simulation sim, Unit caster, Unit target) { }

        /// <summary>A dash started by this ability ended (Lua DashManager on_finish).</summary>
        protected internal virtual void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) { }

        /// <summary>The cast started (Lua OnCustomCastStarted), on both the server and the client mirror.</summary>
        protected internal virtual void OnCastStart(Simulation sim, Unit caster) { }

        /// <summary>A stun ended the cast before completion (Lua OnCustomCastAbort).</summary>
        protected internal virtual void OnCastInterrupted(Simulation sim, Unit caster) { }

        /// <summary>A defense this ability gave its caster parried an attack travelling along <paramref name="travel"/> (Lua on_parry).</summary>
        protected internal virtual void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) { }
    }
}
