using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Valencina W, Sezionatura di Coniglio: a pass through the target that opens the rhythm window of
    /// <see cref="ValencinaWRecast"/>, the pass back. A successful E read starts the first pass for free.
    /// </summary>
    public sealed class ValencinaW : ValencinaPass
    {
        public const string Name = "valencina_w";

        /// <summary>Window of the pass back in overheat; otherwise it is the scale (<see cref="ValencinaD.ChainSeconds"/>).</summary>
        public float RecastWindow { get; private set; } = 2.5f;
        public float RecastZoneStart { get; private set; } = 0.31f;
        /// <summary>The free pass after a read starts only against an attacker this close (seen or not).</summary>
        public float CounterRange { get; private set; } = 1400f;
        /// <summary>How far the free pass runs past the attacker.</summary>
        public float CounterOvershoot { get; private set; } = 100f;
        /// <summary>The free pass takes no longer than this: a far one flies faster.</summary>
        public float CounterSeconds { get; private set; } = 0.3f;
        public float CounterSpeed { get; private set; } = 2600f;
        /// <summary>The free pass is running: nothing can touch her until it ends.</summary>
        public bool Countering { get; private set; }

        public ValencinaWRecast Recast { get; internal set; }

        public float RecastRemaining { get; internal set; }
        /// <summary>Against the last first pass: the way the pass back runs.</summary>
        public Vector2 ReturnDirection { get; internal set; }

        // Authority only: the attacker read by E, answered on the next step of this ability (never inside its own hit).
        int counterTargetId = -1;

        public static ValencinaW Of(Unit unit) => unit?.FindAbility<ValencinaW>();

        public static ValencinaW FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            var w = new ValencinaW
            {
                RecastWindow = Math.Clamp(Kv1.Float(v, "recast_window", 2.5f), 0.1f, 30f),
                RecastZoneStart = Kv1.Float(v, "recast_zone_start", 0.31f),
                CounterRange = Math.Max(0f, Kv1.Float(v, "counter_range", 1400f)),
                CounterSeconds = Math.Max(0.1f, Kv1.Float(v, "counter_seconds", 0.3f)),
                CounterSpeed = Math.Max(1f, Kv1.Float(v, "counter_speed", 2600f)),
                CounterOvershoot = Math.Max(0f, Kv1.Float(v, "counter_overshoot", 100f)),
            };
            w.LoadPass(kv, v);
            return w;
        }

        private protected override bool Opens => true;
        internal override bool IsComboProtectedActive(Unit caster) => Countering && ValencinaD.IsDashing(caster);
        private protected override DashTerrainMode Terrain => DashTerrainMode.PassThroughAndSettle;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => RecastRemaining > 0f && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            return ValencinaD.WindowFraction(caster, RecastRemaining, RecastWindow, out remainingSeconds);
        }

        // A press inside the pass waits for the way back, whatever the cooldown shows; only in overheat, a scale drops it.
        public override bool CanBypassCooldown(Unit caster) => caster.Dash is DashState dash && dash.AbilityIndex >= 0 && caster.abilities.IndexOf(this) == dash.AbilityIndex;

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _), instant: true);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Begin(sim, caster, Simulation.SafeForward(caster), DashDistance);

        void Begin(Simulation sim, Unit caster, Vector2 dir, float distance, float minSpeed = 0f)
        {
            RecastRemaining = 0f;
            ReturnDirection = -dir;
            ValencinaD.Of(caster)?.StopRhythm(); // a chain open behind the free pass gets its zone back at the end
            if (!StartPass(sim, caster, dir, distance, ValencinaCue.Coniglio1, minSpeed)) ReturnDirection = default;
        }

        // A cancelled pass keeps the chain, like every other strike of hers; only a stun or death drops it.
        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            ClearPass();
            Countering = false;
            var d = ValencinaD.Of(caster);
            if (!caster.IsAlive || reason == DashEnd.Stunned || reason == DashEnd.Interrupted) ReturnDirection = default;
            else
            {
                RecastRemaining = ValencinaD.OpenWindowOf(caster, RecastWindow);
                if (Recast != null) Recast.CooldownRemaining = 0f;
                d?.StartRhythm(sim, caster, ValencinaRhythmChain.W, RecastZoneStart);
            }
            if (caster.IsAlive && reason != DashEnd.Stunned) d?.ResumeChain(sim, caster);
        }

        // ---- The free pass ----

        internal void QueueCounter(Simulation sim, Unit attacker)
        {
            if (sim.IsAuthority && attacker != null) counterTargetId = attacker.Id;
        }

        // Aimed by itself and all the way: at the attacker's true place, seen or not (2026-12-21), through walls like every W.
        void StepCounter(Simulation sim, Unit caster)
        {
            if (counterTargetId < 0) return;
            var target = sim.GetUnit(counterTargetId);
            counterTargetId = -1;
            if (target == null || !target.IsAlive || !Simulation.CanAct(caster) || !sim.CanHitEnemy(caster, target)) return;
            var dir = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _);
            float distance = Vector2.Distance(caster.Position, target.Position);
            if (distance > CounterRange) return;
            LastCastTick = sim.Tick; // a cast of its own: the answer to the previous W does not cover it
            Simulation.Face(caster, dir, instant: true);
            float length = Math.Max(DashDistance, distance + CounterOvershoot);
            Begin(sim, caster, dir, length, Math.Max(CounterSpeed, length / CounterSeconds));
            Countering = ValencinaD.IsDashing(caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Countering && !ValencinaD.IsDashing(caster)) Countering = false; // the pass was cut short from outside
            StepCounter(sim, caster);
            if (RecastRemaining <= 0f || ValencinaD.IsDashing(caster)) return;
            RecastRemaining -= dt * ValencinaD.ChainRateOf(caster);
            if (RecastRemaining <= 1e-4f) CloseRecast();
        }

        internal void CloseRecast()
        {
            RecastRemaining = 0f;
            ReturnDirection = default;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            counterTargetId = -1;
            Countering = false;
            CloseRecast();
            base.CancelActive(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            counterTargetId = -1;
            Countering = false;
            CloseRecast();
            base.OnOwnerKilled(sim, caster);
        }

        internal override bool HasSnapshotState => RecastRemaining > 0f || ReturnDirection != default || Countering || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(RecastRemaining);
            w.Write(ReturnDirection.X);
            w.Write(ReturnDirection.Y);
            w.Write(Countering);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            float remaining = r.ReadSingle();
            var back = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte countering = r.ReadByte();
            if (countering > 1 || !(remaining >= 0f && remaining <= ValencinaD.LongestWindow(caster, RecastWindow) + 1e-3f) || !Simulation.IsFinite(back))
                throw new InvalidDataException("Bad ValencinaW snapshot state.");
            RecastRemaining = remaining;
            ReturnDirection = back;
            Countering = countering != 0;
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            Countering = false;
            CloseRecast();
        }
    }

    /// <summary>Valencina W recast: she turns round and passes back through the target, the cursor steering it; hits set off a Tremor Burst.</summary>
    public sealed class ValencinaWRecast : ValencinaPass
    {
        public const string Name = "valencina_w_recast";

        /// <summary>How far the cursor may turn the pass away from the way back.</summary>
        public float TurnDeg { get; private set; } = 45f;
        public ValencinaW Primary { get; internal set; }

        public static ValencinaWRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            var w = new ValencinaWRecast { TurnDeg = Math.Clamp(Kv1.Float(v, "turn_deg", 45f), 0f, 180f) };
            w.LoadPass(kv, v);
            return w;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => Primary != null && Primary.RecastRemaining > 0f;
        private protected override DashTerrainMode Terrain => DashTerrainMode.PassThroughAndSettle;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            return Primary?.ActiveWindowFraction(sim, caster, out remainingSeconds) ?? -1f;
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target) =>
            Golden = ValencinaD.Of(caster)?.JudgePress(sim, caster, ValencinaRhythmChain.W) ?? false;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var back = Primary != null && Primary.ReturnDirection != default ? Primary.ReturnDirection : Simulation.SafeForward(caster);
            Primary?.CloseRecast();
            caster.CastRemaining = ValencinaD.CompressWindup(caster, caster.CastRemaining);
            var dir = Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var wanted, out _)
                ? ValencinaD.TurnToward(back, wanted, TurnDeg) : back;
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            StartPass(sim, caster, Simulation.SafeForward(caster), DashDistance, ValencinaCue.Coniglio2);
    }
}
