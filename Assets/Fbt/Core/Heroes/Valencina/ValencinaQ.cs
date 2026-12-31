using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Valencina Q, Colpi di Taglio: a step and a saber spin that opens the rhythm window of <see cref="ValencinaQRecast"/>.</summary>
    public sealed class ValencinaQ : Ability
    {
        public const string Name = "valencina_q";

        public int CombatLevel { get; private set; } = 1;
        public float Step { get; private set; } = 120f;
        public float Radius { get; private set; } = 260f;
        public float Angle { get; private set; } = 360f;
        public float DamageMultiplier { get; private set; } = 1.1f;
        /// <summary>Window of the recast in overheat; otherwise it is the scale (<see cref="ValencinaD.ChainSeconds"/>).</summary>
        public float RecastWindow { get; private set; } = 2.5f;
        public float RecastZoneStart { get; private set; } = 0.39f;
        public ValencinaQRecast Recast { get; internal set; }

        public float RecastRemaining { get; internal set; }

        public static ValencinaQ Of(Unit unit) => unit?.FindAbility<ValencinaQ>();

        public static ValencinaQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new ValencinaQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Math.Max(0f, Kv1.Float(v, "windup", 0.23f)),
                Cooldown = Kv1.Float(v, "custom_cooldown", 8f),
                Step = Math.Max(0f, Kv1.Float(v, "step", 120f)),
                Radius = Math.Max(1f, Kv1.Float(v, "radius", 260f)),
                Angle = Math.Clamp(Kv1.Float(v, "angle", 360f), 1f, 360f),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.1f),
                RecastWindow = Math.Clamp(Kv1.Float(v, "recast_window", 2.5f), 0.1f, 30f),
                RecastZoneStart = Kv1.Float(v, "recast_zone_start", 0.39f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => ValencinaD.Of(caster)?.StrikeLevel(caster, CombatLevel, false, out _) ?? CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;
        public override float RangeHint => Radius;
        public override float AreaHint => Radius;
        public override bool AimOnHudClick => true;
        internal override float CastRateMultiplier(Unit caster) => ValencinaD.CastRate(caster);

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => RecastRemaining > 0f && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            return ValencinaD.WindowFraction(caster, RecastRemaining, RecastWindow, out remainingSeconds);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _), instant: true);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = ValencinaD.Of(caster);
            if (d == null) return;
            var dir = Simulation.SafeForward(caster);
            var strike = d.BeginStrike(caster, CombatLevel, golden: false, opener: true);
            MeleeStep.Forward(sim, caster, dir, Step);
            d.Cue(sim, caster, ValencinaCue.Spin);
            d.ExecuteArc(sim, caster, this, dir, Radius, Angle, DamageMultiplier, strike);
            OpenRecast(sim, caster, d);
        }

        // A weakened but unstruck spin must not weaken the next strike.
        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (ValencinaD.Of(caster) is ValencinaD d) d.PendingScale = 1f;
        }

        internal void OpenRecast(Simulation sim, Unit caster, ValencinaD d)
        {
            RecastRemaining = d.OpenWindow(caster, RecastWindow);
            if (Recast != null) Recast.CooldownRemaining = 0f;
            d.StartRhythm(sim, caster, ValencinaRhythmChain.Q, RecastZoneStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining <= 0f || ValencinaD.IsDashing(caster)) return;
            RecastRemaining -= dt * ValencinaD.ChainRateOf(caster);
            if (RecastRemaining <= 1e-4f) RecastRemaining = 0f;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            RecastRemaining = 0f;
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => RecastRemaining = 0f;

        internal override bool HasSnapshotState => RecastRemaining > 0f;
        internal override void WriteState(BinaryWriter w) => w.Write(RecastRemaining);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float remaining = r.ReadSingle();
            if (!(remaining >= 0f && remaining <= ValencinaD.LongestWindow(caster, RecastWindow) + 1e-3f)) throw new InvalidDataException("Bad ValencinaQ snapshot state.");
            RecastRemaining = remaining;
        }
        internal override void ResetSnapshotState() => RecastRemaining = 0f;
    }

    /// <summary>Valencina Q recast, Colpo di Punta: a rapier pass through the target; golden when pressed in the rhythm zone.</summary>
    public sealed class ValencinaQRecast : ValencinaPass
    {
        public const string Name = "valencina_q_recast";

        public ValencinaQ Primary { get; internal set; }

        public static ValencinaQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var q = new ValencinaQRecast();
            q.LoadPass(kv, Kv1.Block(kv, "AbilityValues"));
            return q;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => Primary != null && Primary.RecastRemaining > 0f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            return Primary?.ActiveWindowFraction(sim, caster, out remainingSeconds) ?? -1f;
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target) =>
            Golden = ValencinaD.Of(caster)?.JudgePress(sim, caster, ValencinaRhythmChain.Q) ?? false;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (Primary != null) Primary.RecastRemaining = 0f;
            caster.CastRemaining = ValencinaD.CompressWindup(caster, caster.CastRemaining);
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _), instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            StartPass(sim, caster, Simulation.SafeForward(caster), DashDistance, ValencinaCue.Pierce);
    }
}
