using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 WC3 camera director for True Tohno Shiki's G ultimate (<c>true_tohno_combo</c>,
    /// WC3 <c>A04R</c> / <c>Trig_YY_GYC</c>, <c>4.20 s</c>).
    /// Converts WC3 <c>(AoA, Dist, Z, hFoV, Rot, Roll)</c> across all 5 cuts
    /// (<c>0.00</c>, <c>1.00</c>, <c>1.74/1.84</c>, <c>2.30</c>, <c>3.20 s</c>) over the live Fuyuki map
    /// (keeping HUD visible, no black backdrop or short far-clip cutoff).
    /// </summary>
    internal sealed class TrueTohnoGComboCam
    {
        const float Wc3ToMeters = TrueTohnoCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        // WC3 CAMERA_FIELD_FIELD_OF_VIEW specifies horizontal FoV on a 4:3 frame; widescreen (16:9) uses Hor+,
        // preserving the 4:3 vertical FoV so characters and floor knockdowns match WC3 vertical framing 1-to-1.
        const float Aspect4x3 = 4f / 3f;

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
            TrueTohnoCombo combo,
            Vector3 groundAnchor,
            Vector3 fwd,
            bool isParticipant,
            bool isSaju = false)
        {
            if (!isParticipant || combo == null || !combo.Active)
                return;

            var stage = combo.Stage;
            float stageElapsed = combo.StageElapsed;
            float total = combo.TotalElapsed;
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);
            Vector3 left = new Vector3(-fwd.z, 0f, fwd.x);
            Vector3 casterRushed = groundAnchor + fwd * (TrueTohnoCombo.RushDistWc3 * Wc3ToMeters);

            float aoaDeg;
            float distWc3;
            float hFovDeg;
            float zWc3;
            float rotOffsetDeg;
            float rollDeg;
            Vector3 anchor;
            int cutId;

            if (stage == TrueTohnoComboStage.Opener)
            {
                // Cut 0 (0.00..1.00 s, war3map.j:60882-60908): looking from in front of caster back at Tohno.
                // Exact WC3 Dist 320, AoA 355°, FoV 70->66°, Rot +180°, Roll +8°; Z adapted +20% for 1.95 m toono_shiki2 height.
                cutId = 0;
                float u = Mathf.Clamp01(stageElapsed / 1.00f);
                anchor = groundAnchor - fwd * (25f * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = 320f;
                hFovDeg = Mathf.Lerp(70f, 66f, u);
                zWc3 = Mathf.Lerp(148f, 185f, u);
                rotOffsetDeg = 180f;
                rollDeg = 8f;
            }
            else if (stage == TrueTohnoComboStage.RushAndSlash1 && (combo.PhaseFlags & TrueTohnoCombo.FlagCut2) == 0)
            {
                // Cut 1 (1.00..1.74 s, war3map.j:60312-60338): Decelerating +198u rush & Slash #1 (leg cut).
                cutId = 1;
                float rushT = Mathf.Clamp01(stageElapsed / TrueTohnoCombo.RushDuration);
                float rushU = 1f - (1f - rushT) * (1f - rushT);
                Vector3 casterNow = groundAnchor + fwd * (TrueTohnoCombo.RushDistWc3 * rushU * Wc3ToMeters);
                anchor = casterNow + fwd * (80f * Wc3ToMeters);
                aoaDeg = 335f;
                distWc3 = 320f;
                hFovDeg = Mathf.Lerp(70f, 90f, Mathf.Clamp01(stageElapsed / 1.00f));
                zWc3 = Mathf.Lerp(145f, 170f, Mathf.Clamp01(stageElapsed / 0.50f));
                rotOffsetDeg = 80f;
                rollDeg = 8f;
            }
            else if (stage == TrueTohnoComboStage.RushAndSlash1 || stage == TrueTohnoComboStage.Slash2AndKnockdown)
            {
                // Cut 2 (1.74..2.30 s, war3map.j:60394-60440): opposite side (Rot +270°), anchor shifts to WC3 -20u at 1.84 s
                // so Shiki, the entire downed victim at caster + 65*left - 85*fwd, and Slash #2 stay cleanly inside frame.
                cutId = 2;
                float t = Mathf.Max(0f, total - 1.74f);
                bool afterSlash2 = stage == TrueTohnoComboStage.Slash2AndKnockdown;
                anchor = afterSlash2
                    ? casterRushed - fwd * (20f * Wc3ToMeters)
                    : casterRushed - fwd * (40f * Wc3ToMeters);
                aoaDeg = 350f;
                distWc3 = 385f;
                hFovDeg = 60f;
                zWc3 = Mathf.Lerp(112f, 124f, Mathf.Clamp01(t / 0.50f));
                rotOffsetDeg = 270f;
                rollDeg = 0f;
            }
            else if (stage == TrueTohnoComboStage.CloseupRaise)
            {
                // Cut 3 (2.30..3.20 s, war3map.j:60511-60539): tight close-up ("This is--") pulling out to overhead knife glint.
                // In 1111_37 (1.46..1.90 s) Satsujinki turns 90° toward -left (Rot +82°..+94°), looking straight into the lens
                // while raising his reverse-grip Geoset_3 knife overhead from his execute position beside the downed victim.
                cutId = 3;
                float u = Mathf.Clamp01(stageElapsed / (isSaju ? 0.42f : 0.75f));
                anchor = isSaju
                    ? casterRushed + fwd * TrueTohnoGComboView.SajuExecuteFwdMeters + left * TrueTohnoGComboView.SajuExecuteLeftMeters
                    : casterRushed - fwd * (3f * Wc3ToMeters);
                aoaDeg = 355f;
                distWc3 = Mathf.Lerp(192f, isSaju ? 272f : 235f, u);
                hFovDeg = Mathf.Lerp(46f, isSaju ? 84f : 80f, u);
                zWc3 = Mathf.Lerp(isSaju ? 214f : 248f, isSaju ? 260f : 290f, u);
                rotOffsetDeg = isSaju ? Mathf.Lerp(82f, 94f, u) : 270f;
                rollDeg = Mathf.Lerp(0f, isSaju ? -7f : 8f, u);
            }
            else
            {
                // Cut 4 (3.20..4.20 s, war3map.j:60574-60595): horizontal execution shot.
                // On Satsujinki (2222_38), Rot +95° places the camera on -left looking across the downed victim directly into
                // Satsujinki's face and his plunging reverse-grip blade driving dead-center into the victim's chest.
                cutId = 4;
                anchor = isSaju
                    ? casterRushed + fwd * 0.42f + left * 0.44f
                    : casterRushed - fwd * (30f * Wc3ToMeters);
                aoaDeg = isSaju ? 352f : 0f;
                distWc3 = isSaju ? 295f : 350f;
                hFovDeg = isSaju ? 86f : 90f;
                zWc3 = isSaju ? 92f : 105f;
                rotOffsetDeg = isSaju ? 95f : 270f;
                rollDeg = 0f;
            }

            float pitchDeg = (360f - aoaDeg) % 360f;
            float pitchRad = pitchDeg * Mathf.Deg2Rad;
            float rotRad = baseAngleRad + rotOffsetDeg * Mathf.Deg2Rad;
            Vector3 lookDir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            float distMeters = distWc3 * Wc3ToMeters;

            float floorY = WorldScale.GroundY(anchor.x, anchor.z);
            Vector3 lookTarget = new Vector3(anchor.x, floorY + zWc3 * Wc3ToMeters, anchor.z);
            Vector3 camPos = lookTarget
                - lookDir * (distMeters * Mathf.Cos(pitchRad))
                + Vector3.up * (distMeters * Mathf.Sin(pitchRad));

            float minY = WorldScale.GroundY(camPos.x, camPos.z) + 0.30f;
            if (camPos.y < minY) camPos.y = minY;

            float vFovDeg = 2f * Mathf.Atan(Mathf.Tan(hFovDeg * 0.5f * Mathf.Deg2Rad) / Aspect4x3) * Mathf.Rad2Deg;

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
                BlackBackdrop = false,
                HideHud = false,
            });
        }
    }
}
