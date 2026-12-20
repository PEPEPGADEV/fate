using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// D, the lunge and three blows on further presses (Skill 4 L29-118). Her pose is driven by the stages of the series,
    /// so trails follow the clip time she is posed at while their colours live in real seconds.
    /// </summary>
    sealed partial class ValencinaFx
    {
        /// <summary>Size of the cross for the lunge and the three blows: the series grows, the last one is the heavy one.</summary>
        public static readonly float[] CervoPower = { 0.9f, 1f, 1.1f, 1.4f };

        const float LungeEnd = 0.35f, HeavyHold = 0.10f, HeavySize = 1.35f;

        static readonly AnimationCurve TrackAge = Line(0f, 0.45f, 0.15f, 0.62f, 0.60f, 0.80f, 1.00f, 1f), TrackErode = Line(0f, 0f, 0.55f, 0.10f, 1.00f, 0.95f);

        // Clip times of the parts the match really shows: 0.20-0.34, 0.60-0.88, 0.93-1.38, 1.84-2.10.
        static readonly Cue[] Cervo =
        {
            new Cue(0.200f, fx => fx.Track()),
            new Cue(0.201f, fx => fx.Powder(new Vector3(-0.05f, 1.10f, -0.30f), 1f)),
            new Cue(0.218f, fx => fx.Swing("d_saber_1", 0.8f)),
            new Cue(0.226f, fx => fx.Swing("d_rapier_1", 0.7f)),

            new Cue(0.605f, fx => fx.PressPowder(new Vector3(-0.05f, 1.00f, -0.35f), 0.9f)),
            new Cue(0.641f, fx => fx.Swing("d_saber_2a", 0.4f, Windup)),
            new Cue(0.737f, fx => fx.Swing("d_saber_2", 1f, longest: Ring)),
            new Cue(0.740f, fx => fx.Swing("d_rapier_2", 0.8f)),

            new Cue(0.940f, fx => fx.PressPowder(new Vector3(-0.05f, 1.00f, -0.35f), 0.9f)),
            new Cue(1.055f, fx => fx.Swing("d_rapier_3", 0.9f, longest: Ring)),
            new Cue(1.083f, fx => fx.Swing("d_saber_3", 1.1f, longest: Ring)),

            new Cue(1.842f, fx => fx.Swing("d_saber_4a", 0.4f, Windup)),
            new Cue(1.885f, fx => fx.Powder(new Vector3(-0.05f, 0.95f, -0.35f), 1.15f)),
            new Cue(1.937f, fx => fx.Swing("d_saber_4", 1.4f, longest: Ring, hold: HeavyHold, size: HeavySize)),
            new Cue(1.940f, fx => fx.Swing("d_rapier_4", 1.2f, hold: HeavyHold, size: HeavySize)),
        };

        /// <summary>D, the lunge. Then every frame <see cref="PoseCervo"/>, and <see cref="Settle"/> on each press with the look of that blow.</summary>
        public void PlayCervo(ValencinaStrike strike, bool spendsRound)
        {
            Begin(Cervo, strike, spendsRound);
            poseTime = 0f;
            hitScratch = false; // one floor line for the whole series
        }

        /// <summary>
        /// The clip time she is posed at this frame, before <see cref="Step"/>. Picks the series up from its pose when its start was
        /// not shown (a lunge in the fog) or another strike came between the blows (the free pass of a read).
        /// </summary>
        public void PoseCervo(float clipTime)
        {
            // Within one series the pose only goes forward: an earlier one belongs to the next series.
            if (poseTime < 0f || clipTime < poseTime - 0.05f)
            {
                // The lunge has its own call; the strike in between draws its cues first.
                if (clipTime < LungeEnd || (poseTime < 0f && cast != null)) return;
                Begin(Cervo, castStrike, castSpendsRound, clipTime - 0.04f); // older cues are skipped, the one of this very frame is not
                hitScratch = false;
            }
            poseTime = clipTime;
        }

        /// <summary>A spent round flashes; without one these blows have not even the wind.</summary>
        void PressPowder(Vector3 local, float power)
        {
            if (castSpendsRound) Powder(local, power);
        }

        void Track()
        {
            var line = layer.Ribbon(FloorLineMesh(), SkillFxLayer.Anchor.World, 1.00f);
            Needle(line, heroPosition + Vector3.up * 0.045f, 0.3f);
            line.AgeCurve = TrackAge;
            line.ErodeCurve = TrackErode;
            line.Cover = 0.9f;
        }
    }
}