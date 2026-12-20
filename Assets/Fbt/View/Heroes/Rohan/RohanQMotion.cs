using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    // Local FBX frames at 30 Hz. Drive the lead-in from the simulation, then let the
    // normal action channel play the short, interruptible recovery after the last hit.
    internal static class RohanQMotion
    {
        const float Release = 4f;
        const float Punch = 32f;

        static (string clip, float start, float contact) Stroke(int index) => (index % 3) switch
        {
            0 => ("atk_5l", 0f, 3f),
            1 => ("atk_5m", 2f, 7f),
            _ => ("atk_5h", 11f, 15f),
        };

        static bool Pose(UnitViews.Entry e, Unit unit, string clip, float frame)
        {
            if (e?.Animation?[clip] is not AnimationState state) return false;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
                UnitViews.PlayFromStart(e, clip, 0f, unit.TimeScale, fadeOverride: 0.018f);
            state.speed = 0f;
            state.time = frame / 30f;
            e.Bodygroups?.ApplyAt(state.clip, state.time);
            e.ActionRemaining = 0f;
            e.PlayOutRate = -1f;
            return true;
        }

        internal static bool Sample(UnitViews.Entry e, Unit unit, RohanQ q)
        {
            if (q == null) return false;
            if (unit.Casting == q)
                return Pose(e, unit, "spa_02", Release * q.CastFraction(unit));

            var melee = q.Melee;
            if (unit.Casting == melee)
            {
                float t = melee.CastFraction(unit);
                if (!melee.IsEmpowered)
                    return Pose(e, unit, "atk_5l", Stroke(0).contact * t);
                // Keep the grab, skip the long theatrical pause preceding the fist.
                return t < 0.42f
                    ? Pose(e, unit, "atk_nage_str", 5f * t / 0.42f)
                    : Pose(e, unit, "atk_6nage_hit", Mathf.Lerp(27f, Punch, (t - 0.42f) / 0.58f));
            }

            if (!melee.IsActive) return false;
            if (melee.IsJumping && unit.Dash is DashState dash)
            {
                // The downward strike is frame 5. The rest of the source clip stands back up.
                float t = Mathf.Clamp01(dash.Elapsed / melee.JumpDuration);
                return Pose(e, unit, "atk_s_8h", 5f * t);
            }
            if (melee.IsEmpowered)
            {
                float t = 1f - melee.PhaseRemaining / melee.PunchDuration;
                return Pose(e, unit, "atk_6nage_hit", Mathf.Lerp(Punch, 50f, t));
            }

            float phase = 1f - melee.PhaseRemaining / melee.HitInterval;
            int done = melee.CompletedStrokes;
            if (phase < 0.30f)
            {
                var prev = Stroke(done - 1);
                return Pose(e, unit, prev.clip, prev.contact + 2f * phase / 0.30f);
            }
            var next = Stroke(done);
            return Pose(e, unit, next.clip, Mathf.Lerp(next.start, next.contact, (phase - 0.30f) / 0.70f));
        }

        static void FollowThrough(UnitViews.Entry e, Unit unit, string clip, float contact, float frames, float seconds)
        {
            if (!Pose(e, unit, clip, contact)) return;
            e.ActionBaseRate = frames / (30f * seconds);
            e.ActionRemaining = seconds;
            e.Animation[clip].speed = e.ActionBaseRate * unit.TimeScale;
        }

        internal static void ReleasePaper(UnitViews.Entry e, Unit unit) =>
            FollowThrough(e, unit, "spa_02", Release, 9f, 0.18f);

        internal static void FinishStrike(UnitViews.Entry e, Unit unit, int index, bool punch)
        {
            var stroke = Stroke(index);
            FollowThrough(e, unit, punch ? "atk_6nage_hit" : stroke.clip,
                punch ? Punch : stroke.contact, 5f, 0.14f);
        }
    }
}
