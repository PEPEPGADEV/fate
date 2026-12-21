using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 WC3 camera director for Nanaya Shiki's G4 ultimate (<c>nanaya_combo</c>, <c>QY_HPS</c> + <c>QY_HPS2</c>).
    /// Converts WC3 <c>(AoA, Dist, Z, hFoV, FarZ, Rot, Roll)</c> directly using verified formulas from <c>war3map.j</c>,
    /// with <c>BlackBackdrop</c> + <c>FarClipPlane</c> during <c>0.00–21.90 s</c> and restoring arena view at <c>21.90 s</c>.
    /// </summary>
    internal sealed class NanayaG4ComboCam
    {
        const float Wc3ToMeters = NanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        const float Aspect16x9 = 16f / 9f;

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
            Simulation drawnWorld,
            Unit caster,
            NanayaCombo combo,
            Vector3 groundVictim,
            Vector3 victimCenter,
            Vector3 fwd,
            bool isParticipant)
        {
            if (!isParticipant || combo == null || !combo.Active)
                return;

            var stage = combo.Stage;
            float stageElapsed = combo.StageElapsed;
            float total = combo.TotalElapsed;
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);

            // Exact WC3 camera keyframes (war3map.j:139420–438, 139471–492, 140051–64, 140612–32, 140988–141004)
            // Driven by combo.Stage / PhaseFlags to avoid float-drift mismatches on stage transitions.
            float aoaDeg;
            float distWc3;
            float hFovDeg;
            float zWc3;
            float farZWc3;
            float rotOffsetDeg;
            float rollDeg;
            bool blackBackdrop;
            float farClipMeters;
            Vector3 anchor;
            int cutId;

            bool beforeSoloCamCut = stage == NanayaComboStage.Act1Opener
                || (stage == NanayaComboStage.Act1SoloSlashes && stageElapsed < 0.50f);
            bool inSoloOrOrbitCam = (stage == NanayaComboStage.Act1SoloSlashes && stageElapsed >= 0.50f)
                || stage == NanayaComboStage.Act1DualOrbit;
            bool inLeapOrPrePeakCam = stage == NanayaComboStage.Act1LeapAndCross
                || (stage == NanayaComboStage.Act2AerialBarrage && (combo.PhaseFlags & NanayaCombo.FlagAct2Peak) == 0);
            bool inAerialVoidCam = (stage == NanayaComboStage.Act2AerialBarrage && (combo.PhaseFlags & NanayaCombo.FlagAct2Peak) != 0)
                || (stage == NanayaComboStage.Act2Execution && (combo.PhaseFlags & NanayaCombo.FlagGroundSlamStart) == 0);

            if (beforeSoloCamCut)
            {
                // Act 1 0.02..2.10 s: flat horizontal hero shot inside black void;
                // dummy starts at -70 u, slides +50 u toward C303 (-120 u) over 0.02..0.12 s, snaps to victim at 1.62 s.
                cutId = 0;
                aoaDeg = 0f;
                distWc3 = 700f;
                hFovDeg = 90f;
                zWc3 = 125f;
                farZWc3 = 2000f;
                rotOffsetDeg = 10f;
                rollDeg = 0f;
                blackBackdrop = true;
                farClipMeters = farZWc3 * Wc3ToMeters; // 13.0 m
                if (total < 1.62f)
                {
                    float slideU = Mathf.Clamp01((total - 0.02f) / 0.10f);
                    float offsetWc3 = Mathf.Lerp(70f, 120f, slideU);
                    anchor = groundVictim - fwd * (offsetWc3 * Wc3ToMeters);
                }
                else
                {
                    anchor = groundVictim;
                }
            }
            else if (inSoloOrOrbitCam)
            {
                // Act 1 2.10..11.40 s: AoA 350° (10° down), Dist 500, hFoV 90->99 (5s), Rot +110° -> +80° (6s)
                cutId = 1;
                float t = Mathf.Max(0f, total - 2.10f);
                aoaDeg = 350f;
                distWc3 = 500f;
                hFovDeg = Mathf.Lerp(90f, 99f, Mathf.Clamp01(t / 5.0f));
                zWc3 = 125f;
                farZWc3 = 1300f;
                rotOffsetDeg = Mathf.Lerp(110f, 80f, Mathf.Clamp01(t / 6.0f));
                rollDeg = 0f;
                blackBackdrop = true;
                farClipMeters = farZWc3 * Wc3ToMeters; // 8.45 m
                anchor = groundVictim + fwd * (5f * Wc3ToMeters);
            }
            else if (inLeapOrPrePeakCam)
            {
                // Act 1 11.40..16.00 + Act 2 0.00..1.00 (raw 14.00..): AoA 335° (25° down), Dist->925 (2s), Z->145 (3s), Roll->-2° (5s)
                cutId = 2;
                float t = stage == NanayaComboStage.Act1LeapAndCross ? stageElapsed : (4.60f + stageElapsed);
                aoaDeg = 335f;
                distWc3 = Mathf.Lerp(500f, 925f, Mathf.Clamp01(t / 2.0f));
                hFovDeg = 99f;
                zWc3 = Mathf.Lerp(125f, 145f, Mathf.Clamp01(t / 3.0f));
                farZWc3 = 1500f;
                rotOffsetDeg = 80f;
                rollDeg = Mathf.Lerp(0f, -2f, Mathf.Clamp01(t / 5.0f));
                blackBackdrop = true;
                farClipMeters = farZWc3 * Wc3ToMeters; // 9.75 m (exact jo_fbt FarZ = 1500)
                anchor = groundVictim + fwd * (5f * Wc3ToMeters);
            }
            else if (inAerialVoidCam)
            {
                // Act 2 1.00..5.90 s: AoA 320° (40° down), Dist 800->1000 (5s), hFoV 99°, fixed Z=1350 (1000+350 at t2=1.00, war3map.j:140622), Rot +80°->+100° (5s), Roll -4°
                cutId = 3;
                float t = stage == NanayaComboStage.Act2AerialBarrage
                    ? Mathf.Max(0f, stageElapsed - 1.00f)
                    : (3.00f + stageElapsed);
                aoaDeg = 320f;
                distWc3 = Mathf.Lerp(800f, 1000f, Mathf.Clamp01(t / 5.0f));
                hFovDeg = 99f;
                zWc3 = 1350f;
                farZWc3 = 1500f;
                rotOffsetDeg = Mathf.Lerp(80f, 100f, Mathf.Clamp01(t / 5.0f));
                rollDeg = -4f;
                blackBackdrop = true;
                farClipMeters = farZWc3 * Wc3ToMeters; // 9.75 m (exact jo_fbt FarZ = 1500)
                anchor = groundVictim;
            }
            else
            {
                // Act 2 5.90..7.00 s: dome OFF, BlackBackdrop OFF, arena view restored, AoA 350°, Dist 600, hFoV 90°, Z 100, Roll -8°.
                // At 20.00 s hero teleported +200 u past victim (+fwd), so Angle(hero->victim) = baseAngle + 180° -> Rot = baseAngle + 180° + 320° = baseAngle + 140° (war3map.j:140984, 141000).
                cutId = 4;
                aoaDeg = 350f;
                distWc3 = 600f;
                hFovDeg = 90f;
                zWc3 = 100f;
                rotOffsetDeg = 140f;
                rollDeg = -8f;
                blackBackdrop = false;
                farClipMeters = 0f;
                anchor = groundVictim;
            }

            // WC3 -> Unity conversion (exact formula from verified #27):
            // pitch = (360° - AoA) % 360° (0 = flat horizontal, 10 = looking 10° down, 25 = 25° down, 40 = 40° down)
            float pitchDeg = (360f - aoaDeg) % 360f;
            float pitchRad = pitchDeg * Mathf.Deg2Rad;
            float rotRad = baseAngleRad + rotOffsetDeg * Mathf.Deg2Rad;
            Vector3 lookDir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            float distMeters = distWc3 * Wc3ToMeters;

            // While blackBackdrop is active, the void floor is flattened onto groundVictim.y (ignore hidden Fuyuki terrain hills).
            float floorY = blackBackdrop ? groundVictim.y : WorldScale.GroundY(anchor.x, anchor.z);
            Vector3 lookTarget = new Vector3(anchor.x, floorY + zWc3 * Wc3ToMeters, anchor.z);
            Vector3 camPos = lookTarget
                - lookDir * (distMeters * Mathf.Cos(pitchRad))
                + Vector3.up * (distMeters * Mathf.Sin(pitchRad));

            float minY = (blackBackdrop ? groundVictim.y : WorldScale.GroundY(camPos.x, camPos.z)) + 0.35f;
            if (camPos.y < minY) camPos.y = minY;

            // Convert WC3 horizontal FoV -> Unity 16:9 vertical FoV (90° -> 58.7°, 99° -> 67.4°)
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
                FarClipPlane = farClipMeters,
                BlackBackdrop = blackBackdrop,
                HideHud = false,
            });
        }
    }
}
