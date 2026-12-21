using System;
using System.Collections.Generic;

namespace Fbt.Core
{
    // Foresight: a second D press early in the lunge burns eye, and until Cervo's stance she slips past enemy skills no
    // stronger than her strike. Nobody is cancelled: the skill goes on and so does she, which is what sets her apart from
    // the LVL duelists. Every slip costs eye again and adds to her last hit.
    public sealed partial class ValencinaD : IClashEvader
    {
        public float ForesightWindow { get; private set; } = 0.25f;
        public int ForesightEye { get; private set; } = 5;
        public int SlipEye { get; private set; } = 2;
        public int SlipMax { get; private set; } = 3;
        /// <summary>Damage of the last Cervo hit for every slip.</summary>
        public float SlipDamagePct { get; private set; } = 20f;

        public bool Foreseeing { get; internal set; }
        /// <summary>Enemy skills slipped past in this series, 0..<see cref="SlipMax"/>.</summary>
        public int Slips { get; internal set; }
        float SlipDamageScale => 1f + Slips * SlipDamagePct * 0.01f;

        void LoadForesight(Dictionary<string, object> v)
        {
            ForesightWindow = Math.Max(0f, Kv1.Float(v, "foresight_window", 0.25f));
            ForesightEye = Math.Max(0, (int)Kv1.Float(v, "foresight_eye", 5f));
            SlipEye = Math.Max(0, (int)Kv1.Float(v, "slip_eye", 2f));
            SlipMax = Math.Clamp((int)Kv1.Float(v, "slip_max", 3f), 0, 100);
            SlipDamagePct = Math.Max(0f, Kv1.Float(v, "slip_damage_pct", 20f));
        }

        // Judged by the frame the player saw: on the server the lunge may already be over.
        bool CanForesee(Unit caster) => (Stage == ValencinaCervoStage.Lunge || (Stage == ValencinaCervoStage.Open && CervoHit == 1 && RhythmElapsed - LagSeconds(caster) < -TimeEps))
            && !Foreseeing && !Overheated && Eye > 0 && CervoElapsed - caster.PressLag * Simulation.TickDt <= ForesightWindow + TimeEps;

        void Foresee(Simulation sim, Unit caster)
        {
            Foreseeing = true;
            LoseEyeInFight(sim, caster, ForesightEye);
            Cue(sim, caster, ValencinaCue.Foresight);
        }

        // The stance after the last hit stays open to a punish, and a burnt-out eye foresees nothing.
        bool CanSlip(Unit owner) => Foreseeing && Slips < SlipMax && Eye > 0 && Stage != ValencinaCervoStage.Stance
            && !owner.ArePassivesDisabled && !Simulation.IsEffectivelyStunned(owner);

        static bool IsComboAttack(Unit opponent, int opponentAbility) =>
            opponent != null && opponentAbility >= 0 && opponentAbility < opponent.abilities.Count
            && opponent.abilities[opponentAbility].IsComboFor(opponent);

        bool TrySlip(Simulation sim, Unit owner, Unit attacker, int level)
        {
            if (!CanSlip(owner) || level >= UnreadableLevel) return false;
            int own = StrikeLevel(owner, HitLevel(CervoHit), PressGolden, out int clampDelta);
            // IncomingHit.Level is already boosted by DescribeIncomingHit.
            if (Simulation.BoostLevelAgainst(owner, attacker, own, clampDelta) < level) return false;
            Slip(sim, owner);
            return true;
        }

        void Slip(Simulation sim, Unit owner)
        {
            Slips++;
            if (ValencinaTalents.Has(owner, ValencinaTalents.BorrowedBeat)) Drum = Math.Min(DrumMax, Drum + 1);
            LoseEye(sim, owner, SlipEye);
            Cue(sim, owner, ValencinaCue.Slip);
        }

        bool IClashEvader.EvadesClash(Simulation sim, Unit owner, int ownLevel, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentLevel)
        {
            if (opponent == null || opponent.Kind == UnitKind.Master || IsComboAttack(opponent, opponentAbility)) return false;
            int known = FindJudged(sim, opponent, opponentAbility, opponentCast);
            // One cast has one outcome: a dash that E has read does not meet the free pass that answers it.
            if (known >= 0 && judged[known].Verdict == Verdict.Read) return true;
            if (known < 0 && ReadsClash(sim, owner, opponent, opponentAbility, in opponentCast, opponentLevel)) return true;
            if (!Foreseeing || owner.Dash?.AbilityIndex != owner.abilities.IndexOf(this)) return false;
            if (known >= 0) return judged[known].Verdict == Verdict.Slipped;
            if (ownLevel < opponentLevel || !CanSlip(owner)) return false;
            Slip(sim, owner);
            Remember(sim, opponent.Id, opponentAbility, opponentCast, Verdict.Slipped);
            return true;
        }
    }
}