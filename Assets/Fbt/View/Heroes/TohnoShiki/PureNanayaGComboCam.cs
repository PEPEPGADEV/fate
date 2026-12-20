using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 WC3 camera director for Pure Nanaya Shiki's G counter combo (<c>pure_nanaya_combo</c>,
    /// WC3 <c>A0AW</c> / <c>Trig_QY_G2_Duang</c>, <c>2.72 s</c> wall-clock across all 4 WC3 camera cuts).
    /// Runs directly in the live Fuyuki arena with <c>BlackBackdrop = false</c> and <c>FarClipPlane = 0</c>
    /// (no black screen per design), hiding HUD cleanly for participants during the execution.
    /// </summary>
    internal sealed class PureNanayaGComboCam
    {
        const float Wc3ToMeters = PureNanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        const float Aspect16x9 = 16f / 9f;

        const float Cut1StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowCutRelTicks) * Simulation.TickDt; // 0.817 s (WC3 1.30)
        const float Cut2StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowSetupTicks) * Simulation.TickDt;  // 1.033 s (WC3 1.52)

        int lastCutId = -1;
        bool isPaused;

        public void Reset()
        {
            lastCutId = -1;
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
        }

        public void QueueCamera(
            UnitViews owner,
            PureNanayaCombo combo,
            Vector3 groundCaster,
            Vector3 groundVictim,
            Vector3 groundLanding,
            Vector3 fwd,
            bool isParticipant)
        {
            if (!isParticipant || combo == null || !combo.IsCutsceneStage)
                return;

            var stage = combo.Stage;
            float total = combo.TotalElapsed;
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);

            float aoaDeg;
            float distWc3;
            float hFovDeg;
            float zWc3;
            float rotOffsetDeg;
            float rollDeg;
            Vector3 anchor;
            int cutId;

            if (stage == PureNanayaComboStage.Opener
                || (stage == PureNanayaComboStage.ThrowSetup && (combo.PhaseFlags & PureNanayaCombo.FlagThrowCut) == 0))
            {
                // Cut 0 (wall 0.00..0.82 s, war3map.j:134859-134887): facing Nanaya's front as he spins & raises knife.
                cutId = 0;
                float u = Mathf.Clamp01(total / 1.00f);
                anchor = groundCaster + fwd * (10f * Wc3ToMeters);
                aoaDeg = 345f;
                distWc3 = Mathf.Lerp(500f, 400f, u);
                hFovDeg = Mathf.Lerp(90f, 82f, u);
                zWc3 = Mathf.Lerp(190f, 155f, u);
                rotOffsetDeg = 160f;
                rollDeg = Mathf.Lerp(8f, 0f, u);
            }
            else if (stage == PureNanayaComboStage.ThrowSetup)
            {
                // Cut 1 (wall 0.82..1.04 s, war3map.j:134897-134903): hard cut behind Nanaya looking toward victim as Clone 2 throws.
                cutId = 1;
                float t = Mathf.Max(0f, total - Cut1StartSec);
                float u5 = Mathf.Clamp01(t / 5.00f);
                anchor = groundCaster + fwd * (10f * Wc3ToMeters);
                aoaDeg = 345f;
                distWc3 = 400f;
                hFovDeg = 82f;
                zWc3 = Mathf.Lerp(155f, 135f, u5);
                rotOffsetDeg = Mathf.Lerp(25f, 10f, u5);
                rollDeg = 0f;
            }
            else if (stage == PureNanayaComboStage.AerialHold || stage == PureNanayaComboStage.NeckSnap)
            {
                // Cut 2 (wall 1.04..2.12 s, war3map.j:134976-135004): starts -245u behind victim and rushes +255u over 0.20 s.
                cutId = 2;
                float t = Mathf.Max(0f, total - Cut2StartSec);
                float rushU = Mathf.Clamp01(t / 0.20f);
                float u5 = Mathf.Clamp01(t / 5.00f);
                anchor = groundVictim + fwd * (Mathf.Lerp(-245f, 10f, rushU) * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = Mathf.Lerp(500f, 400f, u5);
                hFovDeg = Mathf.Lerp(90f, 82f, u5);
                zWc3 = Mathf.Lerp(190f, 175f, u5);
                rotOffsetDeg = 115f;
                rollDeg = 8f;
            }
            else
            {
                // Cut 3 (wall 2.12..2.72 s, war3map.j:135166-135186): low hero shot facing kneeling Nanaya after landing +200u past victim.
                cutId = 3;
                anchor = groundLanding - fwd * (30f * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = 400f;
                hFovDeg = 80f;
                zWc3 = 135f;
                rotOffsetDeg = 170f;
                rollDeg = -8f;
            }

            float pitchDeg = (360f - aoaDeg) % 360f;
            float pitchRad = pitchDeg * Mathf.Deg2Rad;
            float rotRad = baseAngleRad + rotOffsetDeg * Mathf.Deg2Rad;
            Vector3 lookDir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            float distMeters = distWc3 * Wc3ToMeters;

            float floorY = anchor.y;
            Vector3 lookTarget = new Vector3(anchor.x, floorY + zWc3 * Wc3ToMeters, anchor.z);
            Vector3 camPos = lookTarget
                - lookDir * (distMeters * Mathf.Cos(pitchRad))
                + Vector3.up * (distMeters * Mathf.Sin(pitchRad));

            float minY = WorldScale.GroundY(camPos.x, camPos.z) + 0.35f;
            if (camPos.y < minY) camPos.y = minY;

            float vFovDeg = 2f * Mathf.Atan(Mathf.Tan(hFovDeg * 0.5f * Mathf.Deg2Rad) / Aspect16x9) * Mathf.Rad2Deg;

            bool hardCut = cutId != lastCutId;
            lastCutId = cutId;

            owner.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = isPaused ? 0f : 30f,
                SnapOnEnter = true,
                SnapImmediate = hardCut,
                FieldOfView = vFovDeg,
                DutchRollDegrees = rollDeg,
                FarClipPlane = 0f,
                BlackBackdrop = false,
                HideHud = true,
            });
        }
    }
}
