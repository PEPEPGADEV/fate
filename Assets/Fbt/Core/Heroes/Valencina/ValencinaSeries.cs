using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// First strike of a series of passes on one key (F, R, G): it opens a window, each further press makes the next
    /// <see cref="ValencinaSeriesStrike"/>, always forward from her facing. The whole state of the series lives here.
    /// </summary>
    public abstract class ValencinaSeries : ValencinaPass
    {
        /// <summary>Window of each later strike in overheat; otherwise it is the scale (<see cref="ValencinaD.ChainSeconds"/>).</summary>
        public float RecastWindow { get; private protected set; } = 1.5f;
        /// <summary>How far a later strike may turn from her facing toward the nearest enemy in reach, else the cursor.</summary>
        public float TurnDeg { get; private set; } = 30f;

        readonly List<ValencinaSeriesStrike> followUps = new List<ValencinaSeriesStrike>();
        public int StrikeCount => followUps.Count + 1;

        public float RecastRemaining { get; internal set; }
        /// <summary>The strike the next press makes, 2..<see cref="StrikeCount"/>; 0 = the series is closed.</summary>
        public int NextStrike { get; internal set; }
        public float NextZoneStart => NextStrike >= 2 && NextStrike <= StrikeCount ? followUps[NextStrike - 2].ZoneStart : 0f;

        internal abstract ValencinaRhythmChain Chain { get; }
        /// <summary>Cue of the first strike; the later ones follow it in the enum.</summary>
        internal abstract ValencinaCue FirstCue { get; }
        /// <summary>A first strike that met nobody ends the series.</summary>
        private protected abstract bool EndsOnMiss { get; }

        // ---- What one series may do differently (G) ----

        /// <summary>The strikes stop only in a hero and fly through everyone else they hit.</summary>
        internal virtual bool HeroesOnly => false;
        /// <summary>The next strike may be pressed under a stun or a silence, for less damage.</summary>
        internal virtual bool CastsThroughControl(Unit caster) => false;
        private protected virtual bool MetSomeone(Simulation sim, DashState dash) => dash.hitIds.Count > 0;
        private protected virtual void OnMiss(Unit caster) { }
        internal virtual float DamageOf(ValencinaPass strike, float multiplier, Unit caster, Unit target) => multiplier;
        /// <summary>The control of a strike that hit; true = done here, not by the numbers of the pass.</summary>
        internal virtual bool OnStrikeLanded(Simulation sim, Unit caster, Unit target, ValencinaPass strike) => false;
        /// <summary>The last strike is done, the window ran out, or something cut the series. May come twice.</summary>
        internal virtual void OnSeriesEnd(Simulation sim, Unit caster) { }

        private protected sealed override ValencinaSeries OwnSeries => this;
        private protected sealed override bool Opens => true;

        /// <summary>Cast and dash of a later strike at its slowest.</summary>
        private protected float FollowUpSeconds(int strike)
        {
            var next = followUps[strike - 2];
            return next.CastTime + next.DashDistance / next.DashSpeed;
        }

        private protected void LoadSeries(Dictionary<string, object> kv, Dictionary<string, object> v)
        {
            LoadPass(kv, v);
            RecastWindow = Math.Clamp(Kv1.Float(v, "recast_window", RecastWindow), 0.1f, 30f);
            TurnDeg = Math.Clamp(Kv1.Float(v, "turn_deg", TurnDeg), 0f, 180f);
        }

        /// <summary>Adds the later strikes to the unit as hidden recasts, in order.</summary>
        private protected void AddStrikes(Unit unit, params string[] names)
        {
            foreach (string name in names)
                followUps.Add(unit.AddAbility(ValencinaSeriesStrike.FromData(name, this, followUps.Count + 2)));
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastRemaining > 0f && NextStrike >= 2 && NextStrike <= StrikeCount ? followUps[NextStrike - 2] : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            return ValencinaD.WindowFraction(caster, RecastRemaining, RecastWindow, out remainingSeconds);
        }

        // A press inside a strike waits for the next one, whatever the cooldown shows; only in overheat, a scale drops it.
        public override bool CanBypassCooldown(Unit caster) => caster.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < caster.abilities.Count
            && (caster.abilities[dash.AbilityIndex] == this || (caster.abilities[dash.AbilityIndex] is ValencinaSeriesStrike strike && strike.Series == this && strike.Number < StrikeCount));

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _), instant: true);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!StartPass(sim, caster, Simulation.SafeForward(caster), DashDistance, FirstCue)) OnSeriesEnd(sim, caster);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            ClearPass();
            // Run out = nobody met. A clash or a block is a meeting too.
            bool missed = EndsOnMiss && (reason == DashEnd.Completed || reason == DashEnd.Duration) && !MetSomeone(sim, dash);
            if (missed && caster.IsAlive) OnMiss(caster);
            if (missed || !OpenStrike(sim, caster, 2, reason)) OnSeriesEnd(sim, caster);
        }

        /// <summary>Opens the next strike of the series; false after the last one, a stun or death.</summary>
        internal virtual bool OpenStrike(Simulation sim, Unit caster, int strike, DashEnd reason)
        {
            if (strike > StrikeCount || !caster.IsAlive || reason == DashEnd.Stunned || reason == DashEnd.Interrupted) return false;
            NextStrike = strike;
            RecastRemaining = ValencinaD.OpenWindowOf(caster, RecastWindow);
            var next = followUps[strike - 2];
            next.CooldownRemaining = 0f;
            ValencinaD.Of(caster)?.StartRhythm(caster, Chain, next.ZoneStart);
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining <= 0f || ValencinaD.IsDashing(caster)) return;
            RecastRemaining -= dt * ValencinaD.ChainRateOf(caster);
            if (RecastRemaining <= 1e-4f) DropSeries(sim, caster, lapsed: true);
        }

        /// <summary>A later strike of this series is in its windup or its dash.</summary>
        internal bool IsStriking(Unit caster) =>
            IsOwnStrike(caster.Casting) || (ValencinaD.IsDashing(caster) && caster.Dash.AbilityIndex < caster.abilities.Count && IsOwnStrike(caster.abilities[caster.Dash.AbilityIndex]));
        bool IsOwnStrike(Ability ability) => ability is ValencinaSeriesStrike strike && strike.Series == this;

        /// <summary>Closes the window of the next strike and with it the series.</summary>
        internal void DropSeries(Simulation sim, Unit caster, bool lapsed = false)
        {
            if (RecastRemaining <= 0f && !lapsed) return;
            CloseRecast();
            OnSeriesEnd(sim, caster);
        }

        internal void CloseRecast()
        {
            RecastRemaining = 0f;
            NextStrike = 0;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            CloseRecast();
            base.CancelActive(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CloseRecast();
            base.OnOwnerKilled(sim, caster);
        }

        internal override bool HasSnapshotState => RecastRemaining > 0f || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(RecastRemaining);
            w.Write((byte)NextStrike);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            float remaining = r.ReadSingle();
            byte next = r.ReadByte();
            if (!(remaining >= 0f && remaining <= ValencinaD.LongestWindow(caster, RecastWindow) + 1e-3f) || (remaining > 0f ? next < 2 || next > StrikeCount : next != 0))
                throw new InvalidDataException("Bad Valencina series snapshot state.");
            RecastRemaining = remaining;
            NextStrike = next;
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            CloseRecast();
        }
    }

    /// <summary>A later strike of a <see cref="ValencinaSeries"/>; what it does is data.</summary>
    public sealed class ValencinaSeriesStrike : ValencinaPass, ICastsThroughControl
    {
        public ValencinaSeries Series { get; private set; }
        /// <summary>Place in the series, 2 and up.</summary>
        public int Number { get; private set; }
        /// <summary>Start of the golden zone on the scale that waits for this strike.</summary>
        public float ZoneStart { get; private set; } = 0.31f;
        /// <summary>The low stance after the strike, in which she can be punished.</summary>
        public float StanceDuration { get; private set; }

        internal static ValencinaSeriesStrike FromData(string name, ValencinaSeries series, int number)
        {
            var kv = HeroData.Ability(name);
            var v = Kv1.Block(kv, "AbilityValues");
            var strike = new ValencinaSeriesStrike
            {
                Series = series, Number = number, CastFrom = series,
                ZoneStart = Kv1.Float(v, "zone_start", 0.31f),
                StanceDuration = Math.Clamp(Kv1.Float(v, "stance_duration", 0f), 0f, 10f),
            };
            strike.LoadPass(kv, v);
            return strike;
        }

        private protected override ValencinaSeries OwnSeries => Series;
        public override bool IsCombo => Series.IsCombo;

        protected internal override bool CanCast(Simulation sim, Unit caster) => Series.RecastRemaining > 0f && Series.NextStrike == Number;

        // The series is already running: only its first windup can be stunned.
        internal override bool IgnoresStunDuringCast(Unit caster) => AlwaysUnbreakable;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds) =>
            Series.ActiveWindowFraction(sim, caster, out remainingSeconds);

        bool ICastsThroughControl.CastsThroughControl(Unit caster) => Series.CastsThroughControl(caster);

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (!(ValencinaD.Of(caster) is ValencinaD d)) return;
            Golden = d.JudgePress(caster, Series.Chain);
            // Pressed under control = struck like a lost clash, once: a clash lost on top of it takes nothing more.
            if (caster.IsStunned || caster.IsSilenced) d.WeakenNextStrike();
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            base.OnCastInterrupted(sim, caster);
            if (ValencinaD.Of(caster) is ValencinaD d)
            {
                d.PendingScale = 1f;
                d.TakeCut(); // the series ends here anyway: no cut may wait for a later strike
            }
            Series.CloseRecast();
            Series.OnSeriesEnd(sim, caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Series.CloseRecast();
            float reach = DashDistance + HitRadius + Simulation.HullRadius;
            Simulation.Face(caster, ValencinaD.AimAhead(sim, caster, caster.CastTarget.Point, reach, Series.TurnDeg, Series.HeroesOnly), instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!StartPass(sim, caster, Simulation.SafeForward(caster), DashDistance, (ValencinaCue)((int)Series.FirstCue + Number - 1)))
                Series.OnSeriesEnd(sim, caster);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            bool bows = !(Golden && ValencinaTalents.Has(caster, ValencinaTalents.NoBow)); // golden to the last: a miss would have ended it
            ClearPass();
            if (bows && caster.IsAlive && StanceDuration > 0f) caster.LockRemaining = Math.Max(caster.LockRemaining, StanceDuration);
            var d = ValencinaD.Of(caster);
            bool cut = d?.TakeCut() == true; // a read that read nothing
            cut |= d?.PayMiss(sim, caster) == true;
            if (cut || !Series.OpenStrike(sim, caster, Number + 1, reason)) Series.OnSeriesEnd(sim, caster);
        }
    }
}