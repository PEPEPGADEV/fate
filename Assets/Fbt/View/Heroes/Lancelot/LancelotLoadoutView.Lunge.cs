using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // Bare E: he runs low on the back cables, knocks the first enemy down, drags them and beats them into the ground.
    internal sealed partial class LancelotLoadoutView
    {
        const string Brake = "dash_end";
        const float BrakeTime = 0.45f, SkidLength = 1.7f, PounceRate = 1.1f, PounceAfter = 0.45f, LungeHazeGap = 0.012f, SlamPower = 1.5f;
        const float LungeVisorAhead = 0.13f, LungeVisorUp = 0.09f;

        Vector3 lungeFrom, lungeGaze;
        float lungeHaze;
        bool lunging, lungeGazes;

        void StartLunge(Entry e, Unit unit, LancelotE lunge, Vector3 here, bool own)
        {
            float run = lunge.DistanceFor(unit) / Mathf.Max(1f, lunge.Speed);
            PlayActionClipAt(e, unit, Rush, 0f, run + 0.08f, 1.4f, -1f, fade: 0.03f);
            PlaySound(e, Sfx + "lunge_run_1", 0.95f);
            lungeFrom = here;
            lunging = false;
            if (own) FollowCamera.Shake(4f, 0.18f);
        }

        void HitLunge(UnitViews owner, Entry e, LancelotE lunge, Vector3 ground)
        {
            if (e.CurrentUnit == null) return;
            // The hand meets the ground at the end of the drag, together with the blow.
            PlayActionClipAt(e, e.CurrentUnit, Pounce, PounceStart - lunge.DragDuration * PounceRate, lunge.DragDuration + PounceAfter, PounceRate, -1f, fade: 0.04f);
            Fx(owner).Slam(ground, 0.6f);
        }

        void LandLunge(UnitViews owner, Entry e, Vector3 at, bool own)
        {
            cables.Release();
            Fx(owner).Crater(at, SlamPower);
            PlaySound(e, Sfx + "lunge_slam_1", 1f);
            if (own) FollowCamera.Shake(13f, 0.26f);
        }

        void MissLunge(UnitViews owner, Entry e, Unit unit, Vector3 here, Quaternion facing)
        {
            PlayActionClipAt(e, unit, Brake, 0f, BrakeTime, 1.2f, -1f, fade: 0.05f);
            Fx(owner).Skid(here, facing, SkidLength, 0.18f);
            PlaySound(e, Sfx + "lunge_skid_1", 0.8f);
        }

        // Before the cables are shaped.
        void StepLunge(UnitViews owner, Entry e, Unit unit, float dt, bool visible)
        {
            var lunge = LancelotE.Of(unit);
            if (lunge != null && lunge.IsDragging && !cables.IsGrabbing) cables.Grab();
            bool runs = visible && lunge != null && unit.IsAlive && DashOf(unit) is LancelotE;
            bool gazed = lungeGazes;
            lungeGazes = false;
            if (!runs)
            {
                lunging = false;
                return;
            }
            var body = e.Transform.position;
            var way = e.Transform.forward;
            if (!lunging) lungeHaze = 0f;
            lunging = true;
            cables.Prowl(body, way, Vector3.Dot(body - lungeFrom, way));
            for (lungeHaze -= dt; lungeHaze <= 0f; lungeHaze += LungeHazeGap)
            {
                var side = Random.insideUnitCircle * 0.6f;
                Fx(owner).Haze(body - way * Random.Range(0f, 0.9f) + new Vector3(side.x, Random.Range(0.1f, 0.7f), side.y), Random.Range(0.3f, 0.55f));
            }
            if (hands.Head == null) return;
            var visor = hands.Head.position + way * LungeVisorAhead + Vector3.up * LungeVisorUp;
            if (dt > 0f) Fx(owner).Gaze(gazed ? lungeGaze : visor, visor);
            lungeGaze = visor;
            lungeGazes = true;
        }

        void ShowPaws(UnitViews owner, Entry e, bool visible)
        {
            if (visible)
                foreach (var step in cables.Steps) Fx(owner).Paw(step, e.Transform.forward);
            cables.Steps.Clear();
        }
    }
}