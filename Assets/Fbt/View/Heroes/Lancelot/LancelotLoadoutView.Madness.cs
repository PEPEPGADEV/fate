using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // G, Madness: Arondight in hand, the roar at the beginning, his own blows and the last one.
    internal sealed partial class LancelotLoadoutView
    {
        const string Roar = "win_01", Spent = "lose_01";
        // The roar of the clip, in seconds inside it: arms drawn in, spread, held.
        const float RoarStart = 1.5f, RoarPeak = 2.55f, SpentStart = 1.0f;
        const float BladeHazeGap = 0.016f, BladeVeinGap = 0.05f, EmberGap = 0.005f, BurnGap = 0.05f, AuraGap = 0.09f, FlameGap = 0.075f, FadingAt = 1.5f;
        // The visor in the space of the head bone cannot be told from the rig, so it is a place next to the head along the look, in metres.
        const float VisorAhead = 0.13f, VisorUp = 0.09f;

        static readonly LancelotFx.Look Arondight = new LancelotFx.Look(LancelotBlow.Cut, 1.45f);

        // Which blow of the row is being swung.
        int rowBlow;
        float bladeHaze, bladeVeins, embers, aura, flames, burning;
        Vector3 gazeAt;
        bool gazes;
        int lastDash = -1;

        static bool IsMadness(Ability ability) => ability is LancelotMadness || ability is LancelotMadnessButton;

        /// <summary>The sword of the model is his real one now, or is being drawn.</summary>
        static bool HoldsArondight(Unit unit) => unit != null && unit.IsAlive
            && (LancelotMadness.FormOf(unit) != null || unit.Casting is LancelotMadness && unit.CastRemaining < unit.Casting.CastTime * 0.7f);

        bool WindUpMadness(UnitViews owner, Entry e, Unit unit, Ability ability, float cast)
        {
            switch (ability)
            {
                case LancelotMadness _:
                    PlayActionClipAt(e, unit, Roar, RoarStart, cast + 0.35f, (RoarPeak - RoarStart) / cast, -1f, fade: 0.10f);
                    return true;
                case LancelotOnslaught row:
                    rowBlow = row.Step;
                    if (rowBlow == 0) Pose(Lash, LashStart, LashHit, 0.24f);
                    else if (rowBlow == 1) Pose(Sweep, SweepStart, SweepHit, 0.26f);
                    else Pose(Cut, SmashStart - 0.05f, SmashHit, 0.40f);
                    return true;
                case LancelotCleave _: return true; // instant, its cue brings the pose
                case LancelotPursuit chase:
                    rowBlow = chase.Step;
                    Pose(Cut, CutStart, CutReady, 0.06f);
                    return true;
                case LancelotBreak _: Pose(Sweep, SweepStart - 0.2f, SweepStart, 0.05f); return true;
                case LancelotShackle _: Pose(Reach, ReachStart, ReachEnd, 0.18f); return true;
                case LancelotOverload _:
                    Pose(Cut, SmashStart - 0.12f, SmashHit, 0.5f);
                    var hand = Hand(e, e.Transform.position);
                    Fx(owner).Gleam(hand + Vector3.up * 0.4f, cast);
                    Fx(owner).Gather(e.Transform.position, 4.5f, cast);
                    PlaySound(e, LancelotStyles.MadCharge, 1f);
                    return true;
                default: return false;
            }

            void Pose(string clip, float from, float hit, float after) =>
                PlayActionClipAt(e, unit, clip, from, cast + after, (hit - from) / cast, -1f, fade: 0.04f);
        }

        void MadnessCue(UnitViews owner, Entry e, Unit unit, Ability ability, int cue, Vector3 at, bool own)
        {
            const float Metre = WorldScale.MetersPerUnit;
            var here = WorldScale.ToWorld(unit.Position);
            var facing = WorldScale.ToRotation(unit.Facing, e.Transform != null ? e.Transform.rotation : Quaternion.identity);
            var ahead = facing * Vector3.forward;
            var effects = Fx(owner);
            var style = LancelotStyles.Arondight;
            switch (cue)
            {
                case LancelotCues.Series: // the roar begins
                    effects.Shroud(here + Vector3.up);
                    effects.Gather(here, 5.5f, ability.CastTimeFor(unit));
                    PlaySound(e, LancelotStyles.MadRise, 1f);
                    PlaySound(e, Voice + "np", 1f);
                    if (own) FollowCamera.Shake(6f, ability.CastTimeFor(unit));
                    return;
                case LancelotCues.Faded:
                    effects.Crumble(Hand(e, here));
                    effects.Shroud(here + Vector3.up);
                    PlayActionClipAt(e, unit, Spent, SpentStart, 1.1f, 1f, -1f, fade: 0.12f);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.8f);
                    return;
                case LancelotCues.Caught:
                    PlayActionClipAt(e, unit, Rise, 0.45f, 0.35f, 1.4f, -1f, fade: 0.02f);
                    effects.Clash(here, facing, caught: true);
                    effects.Uppercut(here, facing, 2.2f, Arondight);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 1f);
                    PlaySound(e, Voice + "catch", 0.9f);
                    if (own) FollowCamera.Shake(10f, 0.2f);
                    return;
                case LancelotCues.Stopped: // a skill he knows by now
                    PlayActionClipAt(e, unit, GuardPose, 0.10f, 0.22f, 1f, -1f, fade: 0.02f);
                    effects.Clash(here, facing, caught: false);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 0.9f);
                    if (own) FollowCamera.Shake(4f, 0.12f);
                    return;
                case LancelotCues.Whiff:
                    PlaySwing(e, style, 0.6f);
                    return;
                case LancelotCues.WallHit:
                    effects.Ruin(at, 2.4f);
                    PlaySound(e, LancelotStyles.GroundSlam, 1f);
                    if (own) FollowCamera.Shake(18f, 0.35f);
                    return;
                case LancelotCues.Hit:
                    HitArondight(owner, e, unit, ability, at, here, ahead, own);
                    return;
            }

            switch (ability)
            {
                case LancelotMadness _:
                    effects.Outbreak(here);
                    effects.Shroud(here + Vector3.up);
                    PlaySound(e, LancelotStyles.MadBurst, 1f);
                    if (own) FollowCamera.Shake(22f, 0.7f);
                    break;
                case LancelotOnslaught row:
                    bool last = cue == LancelotCues.Second;
                    float reach = row.Reach * Metre;
                    if (last)
                    {
                        effects.Execution(here, facing, reach, 1.25f);
                        PlayStrong(e, style);
                        PlaySound(e, LancelotStyles.GroundSlam, 0.8f);
                        if (own) FollowCamera.Shake(18f, 0.32f);
                    }
                    else
                    {
                        effects.Rend(here, facing, reach, row.Angle, rowBlow == 1 ? -1 : 1, rowBlow == 1 ? -12f : 10f, 1f);
                        PlaySwing(e, style);
                        if (own) FollowCamera.Shake(5f, 0.12f);
                    }
                    break;
                case LancelotCleave cleave when cue == LancelotCues.Start:
                    PlayActionClipAt(e, unit, GuardPose, 0.10f, cleave.StanceDuration, 1f, -1f, fade: 0.03f);
                    effects.Guard(here, facing, cleave.StanceAngle, cleave.StanceDuration);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.9f);
                    PlaySwing(e, style, 0.7f);
                    break;
                case LancelotCleave cleave:
                    var enemy = drawn?.GetUnit(cleave.LeapTargetId);
                    float length = enemy != null ? Vector3.Distance(here, WorldScale.ToWorld(enemy.Position)) : 2f;
                    Run(length, cleave.LeapSpeed * Metre, Rush, 0f, bolt: true);
                    PlayStrong(e, style);
                    effects.Wake(here, facing, length, length / (cleave.LeapSpeed * Metre), 1f);
                    if (own) FollowCamera.Shake(9f, 0.18f);
                    break;
                case LancelotPursuit chase:
                    Run(chase.Distance * Metre, chase.Speed * Metre, rowBlow == 1 ? Sweep : rowBlow == 2 ? Rise : Cut, rowBlow == 1 ? SweepStart + 0.1f : rowBlow == 2 ? RiseStart + 0.1f : CutReady, bolt: rowBlow == 2);
                    effects.Shroud(here + Vector3.up);
                    effects.Wake(here, facing, chase.Distance * Metre, chase.Distance / chase.Speed, 0.85f + rowBlow * 0.25f);
                    PlaySound(e, PickRandomNoRepeat(LancelotStyles.MadDashes, ref lastDash), 1f);
                    if (own) FollowCamera.Shake(7f + rowBlow * 3f, 0.16f);
                    break;
                case LancelotBreak rush when cue == LancelotCues.Start:
                    Run(rush.Distance * Metre, rush.Speed * Metre, Rush, 0f, bolt: true);
                    effects.Ram(rush.Distance / rush.Speed);
                    effects.Wake(here, facing, rush.Distance * Metre, rush.Distance / rush.Speed, 1.25f);
                    PlaySound(e, LancelotStyles.MadBreak, 1f);
                    if (own) FollowCamera.Shake(11f, rush.Distance / rush.Speed);
                    break;
                case LancelotBreak _: // a guard has broken
                    effects.Clash(at - ahead * 0.9f, facing, caught: true);
                    effects.Crater(at, 1.5f);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 1f);
                    if (own) FollowCamera.Shake(15f, 0.25f);
                    break;
                case LancelotShackle _ when cue == LancelotCues.Second: // the cables jerk the held one back to him
                    effects.Yank(at, here);
                    effects.Slam(at, 0.8f);
                    PlaySound(e, LancelotStyles.MadYank, 1f);
                    if (own) FollowCamera.Shake(9f, 0.18f);
                    break;
                case LancelotShackle _:
                    effects.Release(here + Vector3.up * 1.4f, facing);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 1f);
                    PlaySwing(e, style, 0.8f);
                    break;
                case LancelotOverload overload:
                    effects.Cataclysm(here, facing, overload.Reach * Metre, overload.Angle);
                    PlaySound(e, LancelotStyles.MadOverload, 1f);
                    PlaySound(e, Voice + "catch", 0.8f);
                    if (own) FollowCamera.Shake(34f, 0.9f);
                    break;
            }

            void Run(float metres, float speed, string clip, float from, bool bolt)
            {
                float seconds = metres / Mathf.Max(1f, speed);
                PlayActionClipAt(e, unit, clip, from, seconds + 0.24f, 1.2f, -1f, fade: 0.02f);
                effects.Lance(here, facing, metres, seconds, bolt, followsHero: true, Arondight);
            }
        }

        void HitArondight(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 at, Vector3 here, Vector3 ahead, bool own)
        {
            var direction = Flat(at - here, ahead);
            bool cable = ability is LancelotShackle;
            float power = ability is LancelotOverload ? 2f : ability is LancelotOnslaught && rowBlow == 2 ? 1.6f : ability is LancelotBreak ? 1.4f : cable ? 0.7f : 1.15f;
            Fx(owner).Hit(at, direction, power, Arondight);
            if (cable)
            {
                Fx(owner).Yank(at, here);
                PlaySound(e, LancelotStyles.WireYank, 0.9f);
            }
            else PlaySound(e, PickRandomNoRepeat(LancelotStyles.Arondight.Hits, ref lastHit), LancelotStyles.Arondight.HitVolume);
            if (power >= 1.4f) PlaySound(e, PickRandomNoRepeat(Heavy, ref lastHeavy), 0.9f);
            if (ability is LancelotCleave) Fx(owner).Slam(at, 0.9f);
            if (own) FollowCamera.Shake(5f * power, 0.16f);
        }

        // The form is seen from afar: the blade smokes and glows red along its whole length, the armour seeps smoke.
        void StepMadness(UnitViews owner, Entry e, Unit unit, float dt, bool visible)
        {
            if (LancelotShackle.HoldOf(unit) != null && !cables.IsGrabbing) cables.Grab();
            bool gazing = gazes;
            gazes = false;
            if (!visible || !HoldsArondight(unit)) return;
            var form = LancelotMadness.FormOf(unit);
            bool fading = form != null && form.Remaining < FadingAt && !(unit.Casting is LancelotOverload);
            for (bladeHaze -= dt; bladeHaze <= 0f; bladeHaze += BladeHazeGap)
                Fx(owner).Haze(hands.SwordPoint(Random.value), Random.Range(0.18f, 0.32f));
            for (bladeVeins -= dt; bladeVeins <= 0f; bladeVeins += fading ? BladeVeinGap * 3f : BladeVeinGap)
                Fx(owner).Veins(hands.SwordPoint(Random.Range(0.25f, 1f)), unit.Casting is LancelotOverload ? 3 : 1);
            for (embers -= dt; embers <= 0f; embers += fading ? EmberGap * 3f : EmberGap)
                Fx(owner).Ember(hands.SwordPoint(Random.Range(0.22f, 1f)), unit.Casting is LancelotOverload ? 0.18f : 0.075f);
            for (aura -= dt; aura <= 0f; aura += AuraGap)
            {
                var side = Random.insideUnitCircle * 0.35f;
                Fx(owner).Haze(e.Transform.position + new Vector3(side.x, Random.Range(0.3f, 1.7f), side.y), 0.3f);
                if (!fading) Fx(owner).Veins(e.Transform.position + Vector3.up * Random.Range(0.6f, 1.7f), 1);
            }
            for (flames -= dt; flames <= 0f; flames += fading ? FlameGap * 3f : FlameGap) Fx(owner).Aura(unit.Casting is LancelotOverload ? 1.5f : 1f);
            // His own life feeds the fire: the less is left, the thicker the embers on the armour.
            float spent = form != null ? 1f - Mathf.Clamp01(unit.Health / Mathf.Max(1f, unit.MaxHealth)) : 0f;
            for (burning -= dt; burning <= 0f; burning += BurnGap / (0.5f + 2.5f * spent))
            {
                var spot = Random.insideUnitCircle * 0.28f;
                if (form != null) Fx(owner).Cinder(e.Transform.position + new Vector3(spot.x, Random.Range(0.3f, 1.75f), spot.y), 0.07f + 0.05f * spent);
            }
            if (hands.Head != null)
            {
                var visor = hands.Head.position + e.Transform.forward * VisorAhead + Vector3.up * VisorUp;
                if (dt > 0f) Fx(owner).Gaze(gazing ? gazeAt : visor, visor);
                gazeAt = visor;
                gazes = true;
            }
            if (DashOf(unit) is LancelotBreak) DragDust(owner, e.Transform.position, e.Transform.forward, dt);
        }
    }
}