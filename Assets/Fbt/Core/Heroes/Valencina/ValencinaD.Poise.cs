using System;
using System.Collections.Generic;

namespace Fbt.Core
{
    // Poise: clashes and golden strikes build it, each stack is crit chance for her skill strikes, a crit takes half of it.
    // Gains of golden strikes are predicted with the strike; clashes, the roll and the crit itself are the authority's.
    public sealed partial class ValencinaD
    {
        const int CritSalt = 1;

        public int PoiseMax { get; private set; } = 20;
        public float PoiseCritPct { get; internal set; } = 5f;
        public int PoisePerGolden { get; private set; } = 2;
        /// <summary>For a won or tied clash, a read by E included.</summary>
        public int PoisePerClash { get; private set; } = 2;
        /// <summary>Share of Poise a crit takes, rounded up.</summary>
        public float PoiseCritLossPct { get; private set; } = 50f;
        public float CritDamagePct { get; private set; } = 30f;
        public float PoiseDecayDelay { get; private set; } = 4f;
        public float PoiseDecayInterval { get; private set; } = 1f;

        // ---- Snapshot state ----
        public int Poise { get; internal set; }
        public float PoiseDecayRemaining { get; internal set; }

        public float CritChance => Math.Min(1f, Poise * PoiseCritPct * 0.01f);

        // Authority only: one roll per strike, made by its first hit. A crit that nobody took costs nothing.
        enum CritRoll : byte { None, Plain, Crit, CritPaid }
        CritRoll critRoll;

        void LoadPoise(Dictionary<string, object> v)
        {
            PoiseMax = Math.Clamp((int)Kv1.Float(v, "poise_max", 20f), 1, 200);
            PoiseCritPct = Math.Max(0f, Kv1.Float(v, "poise_crit_pct", 5f));
            PoisePerGolden = Math.Max(0, (int)Kv1.Float(v, "poise_per_golden", 2f));
            PoisePerClash = Math.Max(0, (int)Kv1.Float(v, "poise_per_clash", 2f));
            PoiseCritLossPct = Math.Clamp(Kv1.Float(v, "poise_crit_loss_pct", 50f), 0f, 100f);
            CritDamagePct = Math.Max(0f, Kv1.Float(v, "crit_damage_pct", 30f));
            PoiseDecayDelay = Math.Clamp(Kv1.Float(v, "poise_decay_delay", 4f), 0.1f, 60f);
            PoiseDecayInterval = Math.Clamp(Kv1.Float(v, "poise_decay_interval", 1f), 0.1f, 60f);
        }

        void AddPoise(int stacks)
        {
            if (Streak > 0) StreakRemaining = PoiseDecayDelay;
            if (stacks <= 0) return;
            Poise = Math.Min(PoiseMax, Poise + stacks);
            PoiseDecayRemaining = PoiseDecayDelay;
        }

        /// <summary>
        /// Whether the running strike is a crit on <paramref name="target"/>. Every target of one strike gets the same roll;
        /// the duel target alone is always critted, whichever order the strike meets them in.
        /// </summary>
        bool RollCrit(Simulation sim, Unit owner, Unit target, in Strike strike)
        {
            if (!sim.IsAuthority || owner.ArePassivesDisabled) return false;
            if (critRoll == CritRoll.None) critRoll = sim.Roll(owner, CritSalt) < CritChance ? CritRoll.Crit : CritRoll.Plain;
            return critRoll >= CritRoll.Crit || IsDuelHit(sim, target, strike);
        }

        // Called only for a crit that landed: on a plain roll that is the duel target's own, which pays the same price.
        void LandCrit(Simulation sim, Unit owner, Unit target, in Strike strike)
        {
            if (critRoll != CritRoll.CritPaid)
            {
                if (critRoll == CritRoll.Crit) critRoll = CritRoll.CritPaid;
                Poise = Math.Max(0, Poise - (int)MathF.Ceiling(Poise * PoiseCritLossPct * 0.01f));
                if (strike.Golden && !owner.ArePassivesDisabled && target.IsAlive && ValencinaTalents.Has(owner, ValencinaTalents.Incendiary))
                    StatusEffects.ApplyBurn(sim, owner, target, ValencinaTalents.IncendiaryBurn, Burn, source: this);
            }
            Cue(sim, owner, ValencinaCue.Crit, at: target.Position);
        }

        void StepPoise(float dt)
        {
            if (Poise <= 0)
            {
                PoiseDecayRemaining = 0f;
                return;
            }
            PoiseDecayRemaining -= dt;
            if (PoiseDecayRemaining > TimeEps) return;
            Poise--;
            PoiseDecayRemaining = Poise > 0 ? PoiseDecayInterval : 0f;
        }

        // ---- In combat: any damage, basic attacks and Burn ticks too, holds AF, Poise and the streak ----

        void HoldDecay()
        {
            if (Future > 0) FutureDecayRemaining = FutureDecayDelay;
            if (Poise > 0) PoiseDecayRemaining = PoiseDecayDelay;
            if (Streak > 0) StreakRemaining = PoiseDecayDelay;
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage) => HoldDecay();
        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage) => HoldDecay();
    }
}
