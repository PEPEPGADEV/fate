using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// R (Skill 6 L58-134): the saber to the floor, the thrust through, the turn into the chain and the heavy low wheel.
    /// The match plays four pieces of one clip. The round of the first three goes off in the target and drives it ahead,
    /// the round of the last one throws her into the cut.
    /// </summary>
    sealed partial class ValencinaFx
    {
        /// <summary>Size of the cross for the four lunges.</summary>
        public static readonly float[] ElefantePower = { 1f, 1.15f, 1.2f, 1.6f };

        /// <summary>Clip times: where each piece is entered, where its blow lands, and where the shot after it starts.</summary>
        public static readonly float[] ElefanteStart = { 0.17f, 0.53f, 1.50f, 2.12f }, ElefanteHit = { 0.33f, 0.63f, 1.98f, 3.13f }, ElefanteShot = { 0.33f, 0.80f, 1.98f };

        static readonly Cue[][] Elefante =
        {
            new[]
            {
                new Cue(0.171f, fx => fx.Pass(false)),
                new Cue(0.172f, fx => fx.Powder(new Vector3(-0.05f, 1.10f, -0.30f), 1f, false)),
                new Cue(0.173f, fx => fx.Swing("r_rapier_1", 0.6f, Faint, 18f)),
                new Cue(0.183f, fx => fx.Swing("r_saber_1a", 0.5f, Windup)),
                new Cue(0.268f, fx => fx.Swing("r_saber_1", 1.1f, longest: Ring)),
            },
            new[]
            {
                new Cue(0.538f, fx => fx.Swing("r_saber_2", 0.9f, Faint, 18f)),
                new Cue(0.595f, fx => fx.Pass(true)),
                new Cue(0.610f, fx => fx.Pierce(1.1f)),
            },
            new[]
            {
                new Cue(1.550f, fx => fx.Powder(new Vector3(-0.05f, 1.00f, -0.35f), 1f, false)),
                new Cue(1.684f, fx => fx.Slide("r_saber_3a")),
                new Cue(1.686f, fx => fx.Slide("r_rapier_3a")),
                new Cue(1.840f, fx => fx.Slide("r_saber_3b")),
                new Cue(1.841f, fx => fx.Pass(false)),
                new Cue(1.937f, fx => fx.Swing("r_saber_3", 1.2f, longest: Ring)),
                new Cue(1.940f, fx => fx.Swing("r_rapier_3", 1f)),
            },
            // The rest of the chain fits into the windup: rings without gold, they are no blows.
            new[]
            {
                new Cue(2.217f, fx => fx.Slide("r_saber_4a")),
                new Cue(2.256f, fx => fx.Slide("r_rapier_4a")),
                new Cue(2.565f, fx => fx.Slide("r_saber_4b")),
                new Cue(2.585f, fx => fx.Slide("r_rapier_4b")),
                new Cue(2.936f, fx => fx.Pass(false)),
                new Cue(2.937f, fx => fx.Slide("r_saber_4c")),
                new Cue(3.030f, fx => fx.PressPowder(new Vector3(-0.05f, 0.95f, -0.35f), 1.5f)),
                // This piece runs at more than twice the speed of the clip, hence the long hold.
                new Cue(3.087f, fx => fx.Swing("r_saber_4", 1.7f, longest: Ring, hold: 0.55f, size: 1.15f)),
                new Cue(3.090f, fx => fx.Swing("r_rapier_4", 1.5f, hold: 0.55f, size: 1.5f)),
            },
        };

        static readonly Cue[][] ElefanteShots =
        {
            new[] { new Cue(0.331f, fx => fx.PressPowder(new Vector3(-0.05f, 1.00f, -0.35f), 1.2f)) },
            new[]
            {
                new Cue(0.801f, fx => fx.PressPowder(new Vector3(-0.05f, 1.10f, -0.35f), 1.3f)),
                new Cue(0.815f, fx => { if (fx.castSpendsRound) fx.Shot(1.2f, true, false); }),
            },
            new[] { new Cue(1.981f, fx => fx.PressPowder(new Vector3(-0.05f, 0.95f, -0.35f), 1.3f)) },
        };

        /// <summary>R, a lunge (1-4). Call before she turns: what is already cut stays where it was.</summary>
        public void PlayElefante(int strikeNumber, ValencinaStrike strike, bool spendsRound)
        {
            int i = Mathf.Clamp(strikeNumber, 1, 4) - 1;
            layer.Detach(heroPosition, heroRotation);
            Begin(Elefante[i], strike, spendsRound, ElefanteStart[i]);
        }

        /// <summary>
        /// R, the first three lunges: they met the target or ran out, the round goes off. A lunge that met it early has not
        /// drawn its blow yet: the rest of the piece is shown at once, as her pose jumps to the blow too.
        /// </summary>
        public void PlayElefanteShot(int strikeNumber, ValencinaStrike strike, bool spentRound)
        {
            int i = Mathf.Clamp(strikeNumber, 1, 3) - 1;
            Settle(strike, spentRound);
            stepTime = 0f;
            castTime = ElefanteHit[i];
            while (cast == Elefante[i] && nextCue < cast.Length) cast[nextCue++].Run(this);
            Begin(ElefanteShots[i], strike, spentRound, ElefanteShot[i]);
            castIsShot = true;
            hitScratch = false; // the floor line of the dash already runs to the target
        }
    }
}