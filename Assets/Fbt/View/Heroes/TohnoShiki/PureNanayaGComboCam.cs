using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// WC3-faithful camera director for Pure Nanaya Shiki's G counter combo (<c>pure_nanaya_combo</c>,
    /// WC3 <c>A0AW</c> / <c>Trig_QY_G2_Duang</c>, <c>2.72 s</c> across all 4 WC3 camera cuts).
    /// Runs directly in the live Fuyuki arena with <c>BlackBackdrop = false</c>, <c>FarClipPlane = 0</c>,
    /// and HUD kept visible (matching <see cref="TrueTohnoGComboCam"/> and <see cref="NanayaG4ComboCam"/>).
    /// </summary>
    internal sealed class PureNanayaGComboCam
    {
        const float Wc3ToMeters = PureNanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        // WC3 CAMERA_FIELD_FIELD_OF_VIEW specifies horizontal FoV on a 4:3 frame; widescreen (16:9) uses Hor+,
        // preserving the 4:3 vertical FoV so aerial upside-down Nanaya and VFX match WC3 framing 1-to-1.
        const float Aspect4x3 = 4f / 3f;

        const float Cut1StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowCutRelTicks) * Simulation.TickDt; // 0.817 s (WC3 1.30)
        const float Cut2StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowSetupTicks) * Simulation.TickDt;  // 1.033 s (WC3 1.52)
        const float NeckSnapStartSec = Cut2StartSec + PureNanayaCombo.AerialHoldTicks * Simulation.TickDt;               // 1.717 s
        const float Cut3StartSec = NeckSnapStartSec + PureNanayaCombo.NeckSnapTicks * Simulation.TickDt;                 // 2.117 s
        const float Cut3Duration = PureNanayaCombo.LandFinishTicks * Simulation.TickDt;                                  // 0.600 s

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
            float visualTotal,
            Vector3 groundCaster,
            Vector3 groundVictim,
            Vector3 groundLanding,
            Vector3 fwd,
            bool isParticipant,
            bool isSaju = false)
        {
            if (!isParticipant || combo == null || !combo.IsCutsceneStage)
                return;

            var stage = combo.Stage;
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);

            float aoaDeg;
            float distWc3;
            float hFovDeg;
            float zWc3;
            float rotOffsetDeg;
            float rollDeg;
            float smoothRate = 65f;
            Vector3 anchor;
            int cutId;

            if (stage == PureNanayaComboStage.Opener
                || (stage == PureNanayaComboStage.ThrowSetup && (combo.PhaseFlags & PureNanayaCombo.FlagThrowCut) == 0))
            {
                // Cut 0 (wall 0.00..0.82 s, war3map.j:134859-134887): front-3/4 zoom facing Nanaya as e01N backsteps (-98u) & raises knife.
                // Widened 12° off the caster-victim line (148°) so victim doesn't occlude center while anchor tracks e01N's backstep.
                cutId = 0;
                float u = Mathf.Clamp01(Mathf.Max(0f, visualTotal - 0.02f) / (Cut1StartSec - 0.02f));
                float zoomEase = u * (2f - u);
                float backstepU = Mathf.Clamp01(visualTotal / 0.22f);
                backstepU = backstepU * (2f - backstepU);
                anchor = groundCaster + fwd * (Mathf.Lerp(-8f, -66f, backstepU) * Wc3ToMeters);
                aoaDeg = 346f;
                distWc3 = Mathf.Lerp(465f, 385f, zoomEase);
                hFovDeg = Mathf.Lerp(86f, 76f, zoomEase);
                zWc3 = Mathf.Lerp(172f, 160f, zoomEase);
                rotOffsetDeg = 148f;
                rollDeg = Mathf.Lerp(7f, 0f, zoomEase);
            }
            else if (stage == PureNanayaComboStage.ThrowSetup)
            {
                // Cut 1 (wall 0.82..1.04 s, war3map.j:134897-134903): hard cut behind Nanaya looking toward victim as Clone 2 throws;
                // WC3 only overrides Rotation and ZOffset here, so Dist/FoV/Roll finish Cut 0's 1.00 s lerp smoothly.
                cutId = 1;
                float u0 = Mathf.Clamp01(visualTotal / 1.00f);
                float t = Mathf.Max(0f, visualTotal - Cut1StartSec);
                float u5 = Mathf.Clamp01(t / 5.00f);
                float cut1StartZ = Mathf.Lerp(190f, 155f, Mathf.Clamp01(Cut1StartSec / 1.00f));
                anchor = groundCaster + fwd * (10f * Wc3ToMeters);
                aoaDeg = 345f;
                distWc3 = Mathf.Lerp(500f, 400f, u0);
                hFovDeg = Mathf.Lerp(90f, 82f, u0);
                zWc3 = Mathf.Lerp(cut1StartZ, 135f, u5);
                rotOffsetDeg = Mathf.Lerp(25f, 10f, u5);
                rollDeg = Mathf.Lerp(8f, 0f, u0);
            }
            else if (stage == PureNanayaComboStage.AerialHold || stage == PureNanayaComboStage.NeckSnap)
            {
                // Cut 2 (1.03..2.12 s, war3map.j:134976-135004): starts -245u behind victim and decelerates sharply over 0.21 s
                // matching YDWETimerPatternRushSlide(255, 0.20, 0.03) with crisp zero-lag tracking, plus a tight punch on NeckSnap.
                // Elevated Z (208->195u) keeps upside-down Nanaya's boots uncropped at the top of a 16:9 frame.
                cutId = 2;
                float t = Mathf.Max(0f, visualTotal - Cut2StartSec);
                float rushT = Mathf.Clamp01(t / 0.21f);
                float rushU = 1f - (1f - rushT) * (1f - rushT);
                float u5 = Mathf.Clamp01(t / 5.00f);
                float snapU = stage == PureNanayaComboStage.NeckSnap
                    ? Mathf.Clamp01((visualTotal - NeckSnapStartSec) / 0.12f)
                    : 0f;
                float snapEase = snapU * (2f - snapU);
                anchor = groundVictim + fwd * (Mathf.Lerp(-245f, 24f, rushU) * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = Mathf.Lerp(isSaju ? 585f : 500f, isSaju ? 495f : 400f, u5) - 24f * snapEase;
                hFovDeg = Mathf.Lerp(90f, 82f, u5) - 2.5f * snapEase;
                zWc3 = Mathf.Lerp(isSaju ? 268f : 218f, isSaju ? 254f : 206f, u5);
                rotOffsetDeg = 115f;
                rollDeg = 8f + 2f * snapEase;
                smoothRate = t < 0.25f ? 140f : 80f;
            }
            else
            {
                // Cut 3 (2.12..2.72 s, war3map.j:135166-135186): low hero shot facing kneeling Nanaya after landing +200u past victim;
                // opens slightly wider/higher to give the fading upside-down aerial ghost full headroom, then settles onto WC3's hero pose.
                cutId = 3;
                float u = Mathf.Clamp01((visualTotal - Cut3StartSec) / Mathf.Max(0.01f, Cut3Duration));
                float settle = 1f - (1f - u) * (1f - u);
                anchor = groundLanding - fwd * (30f * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = Mathf.Lerp(436f, 396f, settle);
                hFovDeg = Mathf.Lerp(84f, 79f, settle);
                zWc3 = Mathf.Lerp(162f, 135f, settle);
                rotOffsetDeg = 170f;
                rollDeg = Mathf.Lerp(-8f, -6f, settle);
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

            // Keep lens above local walkable hills without teleporting up onto adjacent raised ledges/bridges.
            float camGroundY = WorldScale.GroundY(camPos.x, camPos.z);
            float minY = (camGroundY > floorY + 1.2f ? floorY : camGroundY) + 0.35f;
            if (camPos.y < minY) camPos.y = minY;

            float vFovDeg = 2f * Mathf.Atan(Mathf.Tan(hFovDeg * 0.5f * Mathf.Deg2Rad) / Aspect4x3) * Mathf.Rad2Deg;

            bool hardCut = cutId != lastCutId;
            lastCutId = cutId;

            owner.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = isPaused ? 0f : smoothRate,
                SnapOnEnter = true,
                SnapImmediate = hardCut,
                FieldOfView = vFovDeg,
                DutchRollDegrees = rollDeg,
                FarClipPlane = 0f,
                BlackBackdrop = false,
                HideHud = false,
            });
        }
    }
}
