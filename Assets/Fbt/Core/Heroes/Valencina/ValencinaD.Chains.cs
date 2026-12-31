using System;

namespace Fbt.Core
{
    // The beat between her skills and the rule that one skill drops the open chains of the others.
    public sealed partial class ValencinaD
    {
        /// <summary>Pause after each strike before the next skill may start, in scale seconds: AF shortens it like the rhythm, and it ends before any golden zone opens, so a chain press inside it is a miss.</summary>
        public float SkillBeat { get; private set; } = 0.2f;
        public float BeatRemaining { get; internal set; }

        const int StreakMax = 99;
        /// <summary>Golden presses in a row, the running strike included. A picture for everyone but Contrattempo, which counts by it.</summary>
        public int Streak { get; internal set; }
        /// <summary>Until a streak out of combat ends, as long as Poise waits before it decays.</summary>
        public float StreakRemaining { get; internal set; }

        // A press outside the zone ends it, a late one too.
        void CountStreak(bool golden)
        {
            if (!golden)
            {
                EndStreak();
                return;
            }
            Streak = Math.Min(StreakMax, Streak + 1);
            StreakRemaining = PoiseDecayDelay;
        }

        void EndStreak()
        {
            Streak = 0;
            StreakRemaining = 0f;
        }

        void StepStreak(float dt)
        {
            if (Streak <= 0) return;
            StreakRemaining -= dt;
            if (StreakRemaining <= TimeEps) EndStreak();
        }

        /// <summary>How fast the scale runs: AF speeds it up.</summary>
        public float RhythmRate => 1f + Future * FutureRhythmPct * 0.01f;

        /// <summary>
        /// Window of the next strike of a chain, in scale seconds (it runs at <see cref="RhythmRate"/>): the scale itself, so
        /// there is no late press without a price. In overheat it is the chain's own window, in plain seconds: there is no scale,
        /// or with Candela a scale at its start.
        /// </summary>
        public float ChainSeconds(float overheatWindow) => Overheated ? overheatWindow : RhythmLength + RhythmGrace;

        /// <summary>Extra real seconds kept open on the server for a remote client's in-flight press + jitter headroom (0 on local host).</summary>
        internal float GraceRealSeconds(Unit owner)
        {
            if (NoRhythm || owner == null || !(owner.PressLag > 0f)) return 0f;
            return Math.Min(Simulation.MaxPressLag, owner.PressLag + RhythmGraceJitterTicks) * Simulation.TickDt;
        }

        /// <summary>Opens a window for the next strike: its length for this player's connection (with jitter headroom).</summary>
        internal float OpenWindow(Unit owner, float overheatWindow)
        {
            RhythmGrace = GraceRealSeconds(owner) * RhythmRate;
            return ChainSeconds(overheatWindow);
        }

        internal static float OpenWindowOf(Unit owner, float overheatWindow) => Of(owner)?.OpenWindow(owner, overheatWindow) ?? overheatWindow;

        /// <summary>The share of an open window the player still has, without the grace for the connection; -1 = closed.</summary>
        internal static float WindowFraction(Unit owner, float remaining, float overheatWindow, out float seconds)
        {
            seconds = 0f;
            if (remaining <= 0f) return -1f;
            var d = Of(owner);
            float grace = d == null || d.Overheated ? 0f : d.RhythmGrace;
            seconds = Math.Max(0f, remaining - grace);
            return Math.Clamp(seconds / ((d?.ChainSeconds(overheatWindow) ?? overheatWindow) - grace), 0f, 1f);
        }

        const float MinCompressedWindup = 0.08f;
        const float MaxWindupCompressionShare = 0.50f;

        /// <summary>
        /// Compresses a chain follow-up windup for remote clients to offset the idle gap already spent waiting
        /// for the press packet to arrive. Bounded so opponents always keep >= 50% of the windup (min 0.08 s)
        /// and total strike-to-strike cadence is never faster than a 0-ping local host.
        /// </summary>
        internal static float CompressWindup(Unit caster, float baseWindup)
        {
            if (caster == null || !(caster.PressLag > 0f) || !(baseWindup > 0f)) return baseWindup;
            float effectiveRate = Math.Max(0.01f, CastRate(caster) * caster.TimeScale);
            float realWindup = baseWindup / effectiveRate;
            float minReal = Math.Min(realWindup, Math.Max(MinCompressedWindup, realWindup * (1f - MaxWindupCompressionShare)));
            float shaveReal = Math.Min(caster.PressLag * Simulation.TickDt, Math.Max(0f, realWindup - minReal));
            return Math.Max(0f, baseWindup - shaveReal * effectiveRate);
        }

        internal static float ChainRateOf(Unit owner) => Of(owner)?.RhythmRate ?? 1f;
        /// <summary>The longest window a snapshot may hold.</summary>
        internal static float LongestWindow(Unit owner, float overheatWindow) => Math.Max(overheatWindow, Of(owner) is ValencinaD d ? d.RhythmLength + d.MaxGrace : 0f);

        // Any strike refills the beat while it runs, so it counts from the strike's end.
        void StepBeat(Unit caster, float dt)
        {
            // A running scale = no strike of a skill: the slash after a read must not hold the press it stood in the way of.
            bool striking = Rhythm == ValencinaRhythmChain.None && (caster.Casting != null || IsDashing(caster)
                || Stage == ValencinaCervoStage.Lunge || Stage == ValencinaCervoStage.Windup);
            if (striking) BeatRemaining = SkillBeat;
            else if (BeatRemaining > 0f)
            {
                BeatRemaining -= dt * RhythmRate;
                if (BeatRemaining <= TimeEps) BeatRemaining = 0f;
            }
        }

        // E answers an enemy skill, so it never waits, except where it is a chain press itself (Contrappunto). While a strike runs the usual busy rules apply.
        internal override bool DelaysCast(Unit caster, Ability cast) =>
            BeatRemaining > 0f && !(cast is ValencinaE && CounterpointChain(caster) == ValencinaRhythmChain.None) && caster.Casting == null && caster.Dash == null
            && (Stage == ValencinaCervoStage.None || Stage == ValencinaCervoStage.Open);

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target) => OnSkillStart(sim, caster, this);

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other) => OnSkillStart(sim, caster, other);

        /// <summary>A started skill drops every chain it does not continue and the presses queued behind it; a read (E) keeps them all.</summary>
        void OnSkillStart(Simulation sim, Unit caster, Ability cast)
        {
            if (cast is ValencinaE) return;
            for (int i = caster.bufferedOrders.Count - 1; i >= 0; i--)
            {
                var o = caster.bufferedOrders[i];
                if (o.Kind == OrderKind.Cast
                    && !(o.AbilityIndex >= 0 && o.AbilityIndex < caster.abilities.Count && caster.abilities[o.AbilityIndex] is ValencinaE))
                    caster.RemoveBufferedOrderAt(i);
            }
            if (cast != this && Stage == ValencinaCervoStage.Open) EndCervo(sim, caster);
            foreach (var ability in caster.abilities)
            {
                switch (ability)
                {
                    case ValencinaQ q when cast != q.Recast:
                        q.RecastRemaining = 0f;
                        DropRhythm(ValencinaRhythmChain.Q);
                        break;
                    case ValencinaW w when cast != w.Recast:
                        w.CloseRecast();
                        DropRhythm(ValencinaRhythmChain.W);
                        break;
                    case ValencinaSeries series when (cast as ValencinaSeriesStrike)?.Series != series:
                        series.DropSeries(sim, caster);
                        DropRhythm(series.Chain);
                        break;
                }
            }
        }

        /// <summary>A stun drops every open follow-up, except that of a series whose strikes no stun breaks (R, G).</summary>
        void DropStunnedChains(Simulation sim, Unit caster)
        {
            foreach (var ability in caster.abilities)
            {
                switch (ability)
                {
                    case ValencinaQ q when q.RecastRemaining > 0f:
                        q.RecastRemaining = 0f;
                        DropRhythm(ValencinaRhythmChain.Q);
                        break;
                    case ValencinaW w when w.RecastRemaining > 0f:
                        w.CloseRecast();
                        DropRhythm(ValencinaRhythmChain.W);
                        break;
                    case ValencinaSeries series when series.RecastRemaining > 0f && !series.AlwaysUnbreakable:
                        series.DropSeries(sim, caster);
                        DropRhythm(series.Chain);
                        break;
                }
            }
        }

        internal void DropRhythm(ValencinaRhythmChain chain)
        {
            if (RhythmSecond == chain)
            {
                RhythmSecond = ValencinaRhythmChain.None;
                RhythmSecondStart = 0f;
            }
            if (Rhythm != chain) return;
            if (RhythmSecond == ValencinaRhythmChain.None)
            {
                StopRhythm();
                return;
            }
            Rhythm = RhythmSecond;
            RhythmZoneStart = RhythmSecondStart;
            RhythmSecond = ValencinaRhythmChain.None;
            RhythmSecondStart = 0f;
        }

        // ---- The free pass of E through an open chain ----

        /// <summary>She is in one of her dashes. The window of a chain left open behind it does not run meanwhile.</summary>
        internal static bool IsDashing(Unit caster) => caster.Dash != null && caster.Dash.AbilityIndex >= 0;

        /// <summary>
        /// The free pass has ended: the chain left open behind it starts its window and its zone anew, beside those of the
        /// pass back, so the player picks which one to press. Every other skill has dropped the open chains by its start.
        /// </summary>
        internal void ResumeChain(Unit caster) => ResumeChain(caster?.ownerSim, caster);

        internal void ResumeChain(Simulation sim, Unit caster)
        {
            if (Stage == ValencinaCervoStage.Open)
            {
                StageRemaining = OpenWindow(caster, ChainWindow);
                AddRhythm(sim, caster, ValencinaRhythmChain.Cervo, hitZoneStart[CervoHit - 1]);
                return;
            }
            foreach (var ability in caster.abilities)
            {
                switch (ability)
                {
                    case ValencinaQ q when q.RecastRemaining > 0f:
                        q.RecastRemaining = OpenWindow(caster, q.RecastWindow);
                        AddRhythm(sim, caster, ValencinaRhythmChain.Q, q.RecastZoneStart);
                        return;
                    case ValencinaSeries series when series.RecastRemaining > 0f:
                        series.RecastRemaining = OpenWindow(caster, series.RecastWindow);
                        AddRhythm(sim, caster, series.Chain, series.NextZoneStart);
                        return;
                }
            }
        }
    }
}
