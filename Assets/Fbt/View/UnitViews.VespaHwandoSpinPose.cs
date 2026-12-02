using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HwandoDSpinDefaultDuration = 0.28f;
        const float HwandoDEndHoldDuration = 0.18f;
        const float HwandoDUnwindDuration = 0.14f;

        static void RotateInFrame(Transform bone, Quaternion frameRot, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (bone == null) return;
            var delta = Quaternion.AngleAxis(yawDeg, frameRot * Vector3.up)
                      * Quaternion.AngleAxis(pitchDeg, frameRot * Vector3.right)
                      * Quaternion.AngleAxis(rollDeg, frameRot * Vector3.forward);
            bone.rotation = delta * bone.rotation;
        }

        static void BillowCoatInFrame(VespaComboPoseRig r, Quaternion frameRot, float angle)
        {
            if (r == null || Mathf.Abs(angle) < 0.01f) return;
            RotateInFrame(r.CoatL0, frameRot, angle, 0f, -angle * 0.28f);
            RotateInFrame(r.CoatL1, frameRot, angle * 0.50f, 0f, 0f);
            RotateInFrame(r.CoatL3, frameRot, angle * 0.70f, 0f, -angle * 0.18f);
            RotateInFrame(r.CoatR0, frameRot, angle, 0f, angle * 0.28f);
            RotateInFrame(r.CoatR1, frameRot, angle * 0.50f, 0f, 0f);
            RotateInFrame(r.CoatR3, frameRot, angle * 0.70f, 0f, angle * 0.18f);
        }

        /// <summary>
        /// High-readability top-down clockwise iaido 360-degree whirlwind katana slash for Hwando D (Whirling Deflect),
        /// synced directly with the clockwise sweep of <c>vespa_hwando_d_spin_yellow.mdx</c> (Front -> Right -> Back -> Left -> Front):
        /// 1) DCast (0.15s): deep low iai coil to the left (-68 deg hips, katana drawn across the left hip/side) launching at 82..100%;
        /// 2) DSpin (0.28s): full clockwise spin (-24 -> +366 deg) whipping outward from left -> front -> right -> back -> left -> front
        ///    with right arm & 1.35m katana extended radially outward + live golden blade ribbon + centrifugal coat flare;
        /// 3) Brake & Hold (0.18s): blade cuts cleanly across the front into a stylish right-side follow-through hold with head
        ///    spotting straight forward, then cleanly unwinds only the wrapped +6 deg delta (zero backward unspin).
        /// </summary>
        internal static void ApplyVespaHwandoDSpinPose(VespaComboPoseRig r, VespaHwandoPoseState st)
        {
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st.Weight));
            if (w <= 0.001f) return;

            var rr = r.Root.rotation;
            var up = rr * Vector3.up;

            BeginHwandoHarpoonStow(r, out var harpoonAnchor, out var harpoonLocalPos, out var harpoonLocalRot);

            float spinDur = Mathf.Max(0.14f, st.SlashDuration);
            float hipsYaw;
            float spineYaw;
            float chestYaw;
            float crouch;
            float spinActivity;
            float brakeT;
            float holdDrift = 0f;
            float headSpotT;
            float bladeWaveY = 0f;

            if (st.Mode == VespaHwandoPoseMode.DCast)
            {
                float p = Mathf.Clamp01(st.CastProgress);
                if (p < 0.82f)
                {
                    // Iai draw coil to the left (scabbard side): negative hips/torso yaw, katana tucked across left-back.
                    float coil = Mathf.SmoothStep(0f, 1f, p / 0.82f);
                    hipsYaw = -68f * coil;
                    spineYaw = -18f * coil;
                    chestYaw = -24f * coil;
                    crouch = coil;
                    spinActivity = 0f;
                    brakeT = 0f;
                    headSpotT = 1f;
                }
                else
                {
                    // Pre-launch clockwise snap (positive yaw) into the outward sweep.
                    float pre = (p - 0.82f) / 0.18f;
                    float preSq = pre * pre;
                    hipsYaw = Mathf.Lerp(-68f, -24f, preSq);
                    spineYaw = Mathf.Lerp(-18f, 8f, preSq);
                    chestYaw = Mathf.Lerp(-24f, 14f, preSq);
                    crouch = 1f;
                    spinActivity = preSq * 0.5f;
                    brakeT = 0f;
                    headSpotT = 1f - preSq * 0.35f;
                }
            }
            else
            {
                float raw = Mathf.Clamp01(st.SlashElapsed / spinDur);
                // Balanced S-ease-out curve so the katana tip rides the clockwise VFX wave smoothly through all 4 quadrants.
                float sCurve = raw * raw * (3f - 2f * raw);
                float easeOut = 1f - (1f - raw) * (1f - raw);
                float spinU = Mathf.Lerp(sCurve, easeOut, 0.45f);

                hipsYaw = Mathf.Lerp(-24f, 366f, spinU);
                if (st.SlashElapsed >= spinDur)
                {
                    float holdU = Mathf.Clamp01((st.SlashElapsed - spinDur) / HwandoDEndHoldDuration);
                    holdDrift = Mathf.SmoothStep(0f, 1f, holdU);
                    // Wrap +366 deg -> +6 deg once spin finishes so weight unwind never spins Vespa backwards!
                    hipsYaw = Mathf.DeltaAngle(0f, hipsYaw) + 6f * holdDrift;
                }

                // Peak centrifugal lean/torque during the active whirl, settling smoothly into the stylish right-side brake finish.
                spinActivity = raw < 1f ? Mathf.Sin(Mathf.Clamp01(raw) * Mathf.PI) : 0f;
                brakeT = raw <= 0.55f ? 0f : Mathf.SmoothStep(0f, 1f, (raw - 0.55f) / 0.45f);
                spineYaw = Mathf.Lerp(14f, 24f, brakeT) + 3f * holdDrift;
                chestYaw = Mathf.Lerp(20f, 34f, brakeT) + 4f * holdDrift;
                crouch = 1f - 0.12f * holdDrift;
                headSpotT = raw < 0.62f ? 0f : Mathf.SmoothStep(0f, 1f, (raw - 0.62f) / 0.38f);
                bladeWaveY = Mathf.Sin(raw * Mathf.PI * 2f) * 0.07f * (1f - brakeT);
            }

            // 1. Rotate hips clockwise in root space around vertical axis, then drive all limbs in that spinning hips frame.
            float appliedHipsYaw = hipsYaw * w;
            Quaternion spinRot = rr * Quaternion.AngleAxis(appliedHipsYaw, Vector3.up);

            float hipsDrop = -0.14f * crouch * w;
            if (r.Hips != null)
                r.Hips.position += up * hipsDrop;

            float hipsPitch = (11f * crouch + 5f * spinActivity) * w;
            float hipsRoll = (11f * spinActivity - 10f * brakeT) * w;
            RotateInRootSpace(r.Hips, r.Root, 0f, appliedHipsYaw, 0f);
            RotateInFrame(r.Hips, spinRot, hipsPitch, 0f, hipsRoll);
            RotateInFrame(r.Spine, spinRot, (9f * crouch + 4f * spinActivity) * w, spineYaw * w, (4f * spinActivity) * w);
            RotateInFrame(r.Chest, spinRot, (8f * crouch + 4f * spinActivity) * w, chestYaw * w, (4f * spinActivity) * w);

            // 2. Head spotting: leads clockwise mid-spin, then locks straight forward (+Z) during the brake & hold.
            float wrappedTotalYaw = Mathf.DeltaAngle(0f, appliedHipsYaw + (spineYaw + chestYaw) * w);
            float counterNeckYaw = -wrappedTotalYaw * 0.36f * headSpotT;
            float counterHeadYaw = -wrappedTotalYaw * 0.62f * headSpotT + (14f * (1f - headSpotT) * spinActivity * w);
            RotateInFrame(r.Neck, spinRot, (-7f * crouch) * w, counterNeckYaw, 0f);
            RotateInFrame(r.Head, spinRot, (-15f * crouch) * w, counterHeadYaw, -hipsRoll * 0.45f);

            // 3. Athletic crouched pivot legs driven in spinRot (right leg leads clockwise spin, left leg braces).
            RotateInFrame(r.UpperLegR, spinRot, (-34f * crouch) * w, 0f, (9f * crouch) * w);
            RotateInFrame(r.LowerLegR, spinRot, (42f * crouch) * w, 0f, 0f);
            RotateInFrame(r.UpperLegL, spinRot, (24f * crouch) * w, 0f, (-9f * crouch) * w);
            RotateInFrame(r.LowerLegL, spinRot, (34f * crouch) * w, 0f, 0f);

            // 4. Right arm + 1.35m katana: iaido coil across left side in DCast -> whips outward clockwise (inside-out)
            //    with blade extended radially out to the front-right -> stylish far-right follow-through brake!
            Vector3 armDirLocal;
            Vector3 bladeTipLocal;
            if (st.Mode == VespaHwandoPoseMode.DCast)
            {
                float launchT = st.CastProgress <= 0.82f ? 0f : Mathf.Clamp01((st.CastProgress - 0.82f) / 0.18f);
                launchT *= launchT;
                // Drawn across left hip (inside) -> whipping outward toward front-left/front on launch!
                var armCoil = new Vector3(-0.62f, -0.08f, 0.78f).normalized;
                var armSpin = new Vector3(0.18f, -0.10f, 0.98f).normalized;
                var tipCoil = new Vector3(-0.88f, -0.06f, 0.47f).normalized;
                var tipSpin = new Vector3(0.24f, -0.08f, 0.97f).normalized;
                armDirLocal = Vector3.Slerp(armCoil, armSpin, launchT);
                bladeTipLocal = Vector3.Slerp(tipCoil, tipSpin, launchT);
            }
            else
            {
                // Outward clockwise sweep: front -> wide right -> far back-right dramatic iaido brake!
                var armSpin = new Vector3(0.22f, -0.10f, 0.97f).normalized;
                var armMid = new Vector3(0.92f, -0.10f, 0.38f).normalized;
                var armBrake = new Vector3(0.88f, -0.10f, -0.46f).normalized;
                var tipSpin = new Vector3(0.28f, -0.08f + bladeWaveY, 0.96f).normalized;
                var tipMid = new Vector3(0.96f, -0.08f, 0.26f).normalized;
                var tipBrake = new Vector3(0.88f, -0.04f, -0.47f).normalized;
                armDirLocal = SlerpArc3(armSpin, armMid, armBrake, brakeT);
                bladeTipLocal = SlerpArc3(tipSpin, tipMid, tipBrake, brakeT);
            }

            // Sharp cutting edge leads straight into the CLOCKWISE spin tangent (+tip.z, -0.06, -tip.x)!
            var bladeEdgeLocal = new Vector3(bladeTipLocal.z, -0.06f, -bladeTipLocal.x);
            if (bladeEdgeLocal.sqrMagnitude < 1e-4f) bladeEdgeLocal = Vector3.right;
            bladeEdgeLocal.Normalize();

            float armWeight = st.Mode == VespaHwandoPoseMode.DCast ? w * Mathf.Lerp(0.35f, 1f, crouch) : w;
            RotateInFrame(r.ShoulderR, spinRot, (4f * spinActivity) * w, Mathf.Lerp(-12f, 24f, brakeT) * w, 0f);
            AimBoneUp(r.UpperArmR, spinRot * armDirLocal, armWeight);
            AimBoneUp(r.LowerArmR, spinRot * armDirLocal, armWeight);
            AimKatanaHand(r.HandR, spinRot * bladeTipLocal, spinRot * bladeEdgeLocal, armWeight);

            // 5. Left arm counterweight: near scabbard during iai coil, swings far out to left-back opposite the blade during spin!
            Vector3 armLLocal;
            if (st.Mode == VespaHwandoPoseMode.DCast)
                armLLocal = new Vector3(-0.72f, -0.22f, -0.66f).normalized;
            else
            {
                var armLSpin = new Vector3(-0.78f, -0.14f, -0.61f).normalized;
                var armLBrake = new Vector3(-0.84f, -0.18f, 0.51f).normalized;
                armLLocal = Vector3.Slerp(armLSpin, armLBrake, brakeT);
            }
            RotateInFrame(r.ShoulderL, spinRot, 2f * w, (12f - 24f * brakeT) * w, 0f);
            AimLeftArmBoneUp(r.UpperArmL, spinRot * armLLocal, armWeight, spinRot, 1f);
            AimBoneUp(r.LowerArmL, spinRot * armLLocal, armWeight);
            ApplyLeftHandFist(r, -0.80f * w);

            // 6. Wide centrifugal coat flare during spin, settling cleanly during follow-through hold.
            float coatAngle = (14f * crouch + 30f * spinActivity + 14f * brakeT * (1f - 0.55f * holdDrift)) * w;
            BillowCoatInFrame(r, spinRot, coatAngle);

            EndHwandoHarpoonStow(r, harpoonAnchor, harpoonLocalPos, harpoonLocalRot);
        }
    }
}
