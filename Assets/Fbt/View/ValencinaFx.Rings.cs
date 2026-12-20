using UnityEngine;

namespace Fbt.View
{
    /// <summary>W, two passes: rings of both blades on the way out, the rapier on the way back (Skill 7 L19-94).</summary>
    sealed partial class ValencinaFx
    {
        // The first ring is only a windup in the kit: dimmer than the one that cuts.
        static readonly AnimationCurve Windup = Line(0f, 0.75f, 0.10f, 0.65f, 0.20f, 0.45f, 1f, 0.45f);

        // A whole turn of a blade tip is 12 m: the rings of this skill almost close.
        const float Ring = 11.4f;

        /// <summary>The second pass may enter the clip anywhere before its first cue, on the held low pose.</summary>
        public const float WReturnStart = 1.15f;

        static readonly Cue[] W =
        {
            new Cue(0.250f, fx => fx.Swing("w_rapier_1", 0.5f, Windup, longest: Ring)),
            new Cue(0.262f, fx => fx.Swing("w_saber_1", 0.6f, Windup, longest: Ring)),
            new Cue(0.530f, fx => fx.Powder(new Vector3(-0.05f, 1.00f, -0.35f), 0.9f)),
            new Cue(0.633f, fx => fx.Swing("w_saber_2", 1.15f, longest: Ring)),
            new Cue(0.650f, fx => fx.Swing("w_rapier_2", 1f, longest: Ring)),
        };

        static readonly Cue[] WReturn =
        {
            new Cue(1.165f, fx => fx.Powder(new Vector3(-0.05f, 0.85f, -0.30f), 1f)),
            new Cue(1.205f, fx => fx.Pass(false)),
            new Cue(1.233f, fx => fx.Swing("w_saber_3", 0.9f, Faint, 18f)),
            new Cue(1.285f, fx => fx.Pierce(1.1f)),
        };

        /// <summary>W, the pass out: a windup ring, then the low double ring that travels with her and lands near 0.68.</summary>
        /// <param name="clipTime">Where the cast enters the clip; cues before it are skipped.</param>
        public void PlayW(ValencinaStrike strike, bool spendsRound, float clipTime = 0f) => Begin(W, strike, spendsRound, clipTime);

        /// <summary>W, the pass back, lands at 1.30. Call before she turns round: the rings of the first pass stay where they were cut.</summary>
        public void PlayWReturn(ValencinaStrike strike, bool spendsRound, float clipTime = WReturnStart)
        {
            layer.Detach(heroPosition, heroRotation);
            Begin(WReturn, strike, spendsRound, clipTime);
        }
    }
}