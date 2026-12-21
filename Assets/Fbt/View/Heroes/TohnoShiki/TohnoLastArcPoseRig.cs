using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural character-space bone pose rig for <see cref="TohnoLastArcMovieChoreography"/> on
    /// <c>toono_shiki2.fbx</c>. Stock WC3 clips lack clean MBTL <c>0:09</c> knife-sweep, <c>0:10</c>
    /// long-legged diagonal slow-motion leap, and <c>0:12</c> two-footed pass-through runner's lunge
    /// silhouettes; this rig caches the neutral <c>stand@0</c> skeleton once and authors exact
    /// character-space limb, blade-tip, head-gaze, and grounded-foot keyframes with zero per-frame allocations.
    /// </summary>
    internal sealed class TohnoLastArcPoseRig
    {
        // Verified local blade-tip vector on bone46 (right hand, len ~0.38 m) from toono_shiki2.fbx mesh audit.
        static readonly Vector3 BladeLocalOnHand = new Vector3(-0.11f, 0.99f, 0.01f).normalized;

        TohnoQteActor boundActor;
        Transform[] allBones;
        Vector3[] standPos;
        Quaternion[] standRot;
        float baseAlignYaw;
        Vector3 headLocalFwd = Vector3.right;
        Vector3 headLocalUp = Vector3.forward;

        Transform pelvis;
        Transform spine1;
        Transform spine2;
        Transform chest;
        Transform neck;
        Transform head;
        Transform headRef;
        Transform leftUpperArm;
        Transform leftForearm;
        Transform leftHand;
        Transform rightUpperArm;
        Transform rightForearm;
        Transform rightHand;
        Transform rightKnife;
        Transform leftThigh;
        Transform leftKnee;
        Transform leftAnkle;
        Transform leftToe;
        Transform rightThigh;
        Transform rightKnee;
        Transform rightAnkle;
        Transform rightToe;
        Transform coatFront;
        Transform coatRight;
        Transform coatLeft;

        public Vector3 BladeTipWorld { get; private set; }
        public Vector3 RightEyeWorld { get; private set; }

        public bool IsBoundTo(TohnoQteActor actor) => boundActor == actor && pelvis != null;

        public void Reset()
        {
            boundActor = null;
            allBones = null;
            standPos = null;
            standRot = null;
            pelvis = null;
        }

        public bool EnsureBound(TohnoQteActor actor)
        {
            if (actor == null || actor.Root == null || actor.RigKind != TohnoQteRigKind.Tohno)
                return false;
            if (boundActor == actor && pelvis != null)
                return true;

            boundActor = actor;
            allBones = actor.Root.GetComponentsInChildren<Transform>(true);

            // Capture neutral stand@0 bone transforms once with Root at identity rotation so baseAlignYaw is invariant.
            actor.ResetPoseBlend();
            actor.Root.transform.rotation = Quaternion.identity;
            if (actor.Anim != null)
            {
                actor.Anim.enabled = false;
                if (actor.Anim["stand"] is AnimationState st)
                {
                    actor.Anim.Stop();
                    st.enabled = true;
                    st.weight = 1f;
                    st.wrapMode = WrapMode.ClampForever;
                    st.time = 0f;
                    actor.Anim.Sample();
                    st.enabled = false;
                }
            }

            standPos = new Vector3[allBones.Length];
            standRot = new Quaternion[allBones.Length];
            var map = new Dictionary<string, Transform>(allBones.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allBones.Length; i++)
            {
                var tr = allBones[i];
                standPos[i] = tr.localPosition;
                standRot[i] = tr.localRotation;
                if (!map.ContainsKey(tr.name))
                    map[tr.name] = tr;
            }

            map.TryGetValue("bone04_2", out pelvis);
            map.TryGetValue("bone07", out spine1);
            map.TryGetValue("bone08", out spine2);
            map.TryGetValue("bone09", out chest);
            map.TryGetValue("bone10", out neck);
            map.TryGetValue("bone11", out head);
            map.TryGetValue("head ref", out headRef);
            map.TryGetValue("bone12", out leftUpperArm);
            map.TryGetValue("bone13", out leftForearm);
            map.TryGetValue("bone14", out leftHand);
            map.TryGetValue("bone61", out rightUpperArm);
            map.TryGetValue("bone45", out rightForearm);
            map.TryGetValue("bone46", out rightHand);
            map.TryGetValue("bone62", out rightKnife);
            map.TryGetValue("Bone01", out leftThigh);
            map.TryGetValue("Bone02", out leftKnee);
            map.TryGetValue("Bone03", out leftAnkle);
            map.TryGetValue("Bone04", out leftToe);
            map.TryGetValue("Bone07_2", out rightThigh);
            map.TryGetValue("Bone06", out rightKnee);
            map.TryGetValue("Bone08_2", out rightAnkle);
            map.TryGetValue("Bone05", out rightToe);
            map.TryGetValue("bone DR02", out coatFront);
            map.TryGetValue("bone DR05", out coatRight);
            map.TryGetValue("bone DR06", out coatLeft);

            // Compute exact yaw turning stand@0 chest forward onto +Z (screen RIGHT from +X broadside camera),
            // and capture head's exact local face-forward & head-up axes (eliminating bone11's 33-deg baked offset!).
            baseAlignYaw = -77.3f;
            Vector3 chestFwd = new Vector3(0.98f, 0f, 0.22f).normalized;
            if (leftUpperArm != null && rightUpperArm != null)
            {
                Vector3 lToR = rightUpperArm.position - leftUpperArm.position;
                lToR.y = 0f;
                if (lToR.sqrMagnitude > 1e-5f)
                {
                    chestFwd = Vector3.Cross(lToR.normalized, Vector3.up).normalized;
                    baseAlignYaw = Vector3.SignedAngle(chestFwd, Vector3.forward, Vector3.up);
                }
            }
            if (head != null)
            {
                headLocalFwd = head.InverseTransformDirection(chestFwd).normalized;
                headLocalUp = head.InverseTransformDirection(Vector3.up).normalized;
            }

            return pelvis != null;
        }

        /// <summary>
        /// Act 3A–3B (<c>oxp9PqOdFdQ</c>): wide braced front-3/4 stance, left arm across chest guard,
        /// right arm and knife blade thrust straight vertically UP overhead.
        /// </summary>
        public void SampleOverheadCatch(TohnoQteActor actor, Vector3 localPos, float u, bool sealsRemoved = true)
        {
            if (!BeginPose(actor, localPos, extraYawDeg: 34f)) return;

            RotW(chest, Vector3.up, 8f);
            AimHead(new Vector3(0.45f, 0.04f, 0.89f));

            AimLimb(leftThigh, leftKnee, new Vector3(0.06f, -0.84f, 0.54f));
            AimLimb(leftKnee, leftAnkle, new Vector3(0.06f, -0.98f, 0.14f));
            AimLimb(rightThigh, rightKnee, new Vector3(0.18f, -0.88f, -0.44f));
            AimLimb(rightKnee, rightAnkle, new Vector3(0.16f, -0.92f, -0.36f));

            AimLimb(leftUpperArm, leftForearm, new Vector3(0.18f, -0.78f, 0.60f));
            AimLimb(leftForearm, leftHand, new Vector3(0.76f, 0.22f, 0.61f));

            float lift = Mathf.Lerp(0.95f, 1.00f, u);
            AimLimb(rightUpperArm, rightForearm, new Vector3(0.14f, lift, 0.04f));
            AimLimb(rightForearm, rightHand, new Vector3(0.04f, 1.00f, 0.04f));
            AimBlade(new Vector3(0.00f, 1.00f, 0.02f));

            GroundLowestFoot(localPos.y);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Act 4A (MBTL <c>0:09</c> Beat A): fierce upright side profile facing right with front fist raised.
        /// </summary>
        public void SampleSpeedlinesProfile(TohnoQteActor actor, Vector3 localPos, float u, bool sealsRemoved = true)
        {
            if (!BeginPose(actor, localPos, extraYawDeg: 14f)) return;

            RotW(spine1, Vector3.right, Mathf.Lerp(8f, 12f, u));
            RotW(chest, Vector3.right, 6f);
            AimHead(new Vector3(0.28f, -0.02f, 0.96f));

            AimLimb(leftUpperArm, leftForearm, new Vector3(-0.10f, -0.34f, 0.93f));
            AimLimb(leftForearm, leftHand, new Vector3(0.06f, Mathf.Lerp(0.76f, 0.86f, u), 0.56f));

            AimLimb(rightUpperArm, rightForearm, new Vector3(0.18f, -0.82f, -0.54f));
            AimLimb(rightForearm, rightHand, new Vector3(0.14f, -0.84f, -0.52f));
            AimBlade(new Vector3(0.08f, -0.80f, -0.58f));

            GroundLowestFoot(localPos.y);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Act 4B (MBTL <c>0:09</c> Beat B): heroic forward lean, straight swept-back knife arm 100% inside
        /// frame, and dead-level fierce anime profile locked straight right.
        /// </summary>
        public void SampleSpeedlinesKnifeBack(TohnoQteActor actor, Vector3 localPos, float u, bool sealsRemoved = true)
        {
            if (!BeginPose(actor, localPos, extraYawDeg: 18f)) return;

            RotW(spine1, Vector3.right, Mathf.Lerp(14f, 18f, u));
            RotW(spine2, Vector3.right, 10f);
            RotW(chest, Vector3.up, 14f);
            AimHead(new Vector3(0.32f, -0.02f, 0.95f));

            Vector3 rUpper = Vector3.Lerp(new Vector3(0.22f, 0.30f, -0.93f), new Vector3(0.20f, 0.38f, -0.90f), u);
            Vector3 rLower = Vector3.Lerp(new Vector3(0.14f, 0.38f, -0.91f), new Vector3(0.12f, 0.44f, -0.89f), u);
            AimLimb(rightUpperArm, rightForearm, rUpper);
            AimLimb(rightForearm, rightHand, rLower);
            AimBlade(Vector3.Lerp(new Vector3(0.06f, 0.38f, -0.92f), new Vector3(0.04f, 0.44f, -0.90f), u));

            AimLimb(leftUpperArm, leftForearm, new Vector3(-0.18f, -0.72f, 0.67f));
            AimLimb(leftForearm, leftHand, new Vector3(-0.10f, -0.55f, 0.83f));

            GroundLowestFoot(localPos.y);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Act 5 early (MBTL <c>0:10</c> floor launch coil): low crouched takeoff with left hand reaching low
        /// and right arm + knife stretched straight back behind hip.
        /// </summary>
        public void SampleCobaltLaunchCoil(TohnoQteActor actor, Vector3 localPos, float coilU, bool sealsRemoved = true)
        {
            if (!BeginPose(actor, localPos, extraYawDeg: 12f)) return;

            RotW(spine1, Vector3.right, Mathf.Lerp(24f, 28f, coilU));
            RotW(spine2, Vector3.right, 18f);
            AimHead(new Vector3(0.22f, 0.00f, 0.97f));

            AimLimb(leftThigh, leftKnee, new Vector3(-0.08f, -0.34f, 0.93f));
            AimLimb(leftKnee, leftAnkle, new Vector3(-0.08f, -0.96f, -0.18f));
            AimLimb(rightThigh, rightKnee, new Vector3(0.08f, -0.68f, -0.72f));
            AimLimb(rightKnee, rightAnkle, new Vector3(0.08f, -0.64f, -0.76f));

            AimLimb(rightUpperArm, rightForearm, new Vector3(0.18f, Mathf.Lerp(0.22f, 0.14f, coilU), -0.96f));
            AimLimb(rightForearm, rightHand, new Vector3(0.14f, Mathf.Lerp(0.18f, 0.10f, coilU), -0.97f));
            AimBlade(new Vector3(0.06f, Mathf.Lerp(0.14f, 0.06f, coilU), -0.98f));

            AimLimb(leftUpperArm, leftForearm, new Vector3(-0.12f, -0.76f, 0.64f));
            AimLimb(leftForearm, leftHand, new Vector3(-0.08f, -0.84f, 0.54f));
            SweepCoat(-22f);

            GroundLowestFoot(0f);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Act 5 main (MBTL <c>0:10</c> slow-motion aerial leap): sleek 38-degree <c>/</c> diagonal airborne
        /// glide with long straight trailing back leg, knife stretched straight back behind hip, and
        /// graceful rising front guard arm.
        /// </summary>
        public void SampleCobaltSlowMoLeap(TohnoQteActor actor, Vector3 localPos, float jumpU, float groundHeight, bool sealsRemoved = true)
        {
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(jumpU));
            if (!BeginPose(actor, localPos, extraYawDeg: Mathf.Lerp(14f, 18f, e))) return;

            RotW(pelvis, Vector3.right, Mathf.Lerp(22f, 34f, e));
            RotW(spine2, Vector3.right, 8f);
            AimHead(new Vector3(0.24f, -0.02f, 0.97f));

            // Back (right) leg streams LONG & STRAIGHT behind at ~40 deg; front (left) leg glides gracefully ahead.
            AimLimb(rightThigh, rightKnee, Vector3.Lerp(new Vector3(0.08f, -0.72f, -0.69f), new Vector3(0.08f, -0.64f, -0.76f), e));
            AimLimb(rightKnee, rightAnkle, Vector3.Lerp(new Vector3(0.06f, -0.64f, -0.76f), new Vector3(0.06f, -0.56f, -0.82f), e));
            AimLimb(leftThigh, leftKnee, Vector3.Lerp(new Vector3(-0.08f, -0.84f, 0.08f), new Vector3(-0.08f, -0.76f, -0.34f), e));
            AimLimb(leftKnee, leftAnkle, Vector3.Lerp(new Vector3(-0.08f, -0.68f, -0.72f), new Vector3(-0.08f, -0.56f, -0.82f), e));

            // Knife arm & blade stretched razor-straight back behind hip.
            AimLimb(rightUpperArm, rightForearm, new Vector3(0.18f, Mathf.Lerp(0.06f, -0.12f, e), -0.97f));
            AimLimb(rightForearm, rightHand, new Vector3(0.14f, Mathf.Lerp(0.04f, -0.14f, e), -0.98f));
            AimBlade(new Vector3(0.06f, Mathf.Lerp(0.02f, -0.16f, e), -0.98f));

            // Front left arm rises gently from forward reach into curved MBTL Row 3 Col 2-3 guard.
            AimLimb(leftUpperArm, leftForearm, Vector3.Lerp(new Vector3(-0.12f, -0.56f, 0.82f), new Vector3(-0.10f, -0.28f, 0.95f), e));
            AimLimb(leftForearm, leftHand, Vector3.Lerp(new Vector3(-0.06f, -0.16f, 0.98f), new Vector3(-0.04f, 0.56f, 0.82f), e));

            SweepCoat(Mathf.Lerp(-26f, -36f, e));
            GroundLowestFoot(groundHeight);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Acts 6C–7D (MBTL <c>0:12.5–0:16.0</c>): wide two-footed athletic pass-through runner's lunge crouch
        /// (back leg straight behind, front knee bent with flat boot, torso leaned low forward, reversed knife
        /// extended low forward-down, left arm tucked cleanly low at side).
        /// </summary>
        public void SamplePassThroughLunge(TohnoQteActor actor, Vector3 localPos, float skidU, bool sealsRemoved = true)
        {
            float e = Mathf.Clamp01(skidU);
            if (!BeginPose(actor, localPos, extraYawDeg: 18f)) return;

            RotW(spine1, Vector3.right, Mathf.Lerp(20f, 26f, e));
            RotW(spine2, Vector3.right, Mathf.Lerp(14f, 18f, e));
            AimHead(new Vector3(0.28f, -0.12f, 0.95f));

            // Wide grounded two-footed lunge: back (left) leg straight behind, front (right) leg lunged forward.
            AimLimb(leftThigh, leftKnee, new Vector3(-0.08f, -0.66f, -0.74f));
            AimLimb(leftKnee, leftAnkle, new Vector3(-0.08f, -0.68f, -0.73f));
            AimLimb(rightThigh, rightKnee, new Vector3(0.08f, -0.34f, 0.93f));
            AimLimb(rightKnee, rightAnkle, new Vector3(0.08f, -0.96f, 0.24f));
            RotW(rightAnkle, Vector3.right, 14f);

            // Right arm & reversed knife extended cleanly forward-down in slash follow-through; left arm tucked low.
            AimLimb(rightUpperArm, rightForearm, Vector3.Lerp(new Vector3(0.22f, -0.70f, 0.68f), new Vector3(0.22f, -0.76f, 0.60f), e));
            AimLimb(rightForearm, rightHand, Vector3.Lerp(new Vector3(0.14f, -0.44f, 0.88f), new Vector3(0.14f, -0.50f, 0.85f), e));
            AimBlade(new Vector3(0.10f, -0.62f, 0.78f));

            AimLimb(leftUpperArm, leftForearm, new Vector3(-0.22f, -0.74f, -0.63f));
            AimLimb(leftForearm, leftHand, new Vector3(-0.18f, -0.84f, -0.52f));

            SweepCoat(-22f);
            GroundLowestFoot(0f);
            FinishPose(actor, sealsRemoved);
        }

        /// <summary>
        /// Acts 8A–8B (MBTL <c>0:16.5–0:19.0</c>): calm upright front-3/4 protagonist stance with relaxed
        /// lowered knife hand and brief subtle poise settle on the collapse dust beat.
        /// </summary>
        public void SampleCalmFinishStand(TohnoQteActor actor, Vector3 localPos, float settleU, bool sealsRemoved = true)
        {
            float e = Mathf.Clamp01(settleU);
            if (!BeginPose(actor, localPos, extraYawDeg: 126f)) return;

            AimHead(new Vector3(0.88f, -0.05f, -0.46f));

            AimLimb(leftThigh, leftKnee, new Vector3(-0.08f, -0.98f, 0.14f));
            AimLimb(leftKnee, leftAnkle, new Vector3(-0.06f, -0.99f, 0.10f));
            AimLimb(rightThigh, rightKnee, new Vector3(0.06f, -0.98f, -0.14f));
            AimLimb(rightKnee, rightAnkle, new Vector3(0.04f, -0.99f, -0.12f));

            AimLimb(rightUpperArm, rightForearm, new Vector3(0.04f, -0.95f, -0.26f));
            AimLimb(rightForearm, rightHand, new Vector3(0.06f, -0.98f, -0.16f));
            AimBlade(new Vector3(0.10f, -0.92f, -0.38f));

            // Subtle poised left-hand settle right as Nanaya collapses into dust (ref2 Row 4 Col 1 -> Col 2-3).
            float lift = Mathf.Sin(Mathf.Clamp01(e * 2.2f) * Mathf.PI) * 0.45f;
            AimLimb(leftUpperArm, leftForearm, new Vector3(0.10f, -0.96f, 0.24f));
            AimLimb(leftForearm, leftHand, new Vector3(0.14f + lift * 0.35f, -0.96f + lift * 0.70f, 0.22f + lift * 0.25f));

            GroundLowestFoot(0f);
            FinishPose(actor, sealsRemoved);
        }

        bool BeginPose(TohnoQteActor actor, Vector3 localPos, float extraYawDeg)
        {
            if (!EnsureBound(actor)) return false;

            actor.ManualClockMode = true;
            actor.CustomPoseActive = true;
            actor.CurrentClip = "stand";
            actor.HasPoseSampled = true;
            if (actor.Anim != null && actor.Anim.enabled)
                actor.Anim.enabled = false;

            actor.LocalPos = localPos;
            actor.WorldPos = TohnoQteArenaView.StageOrigin + localPos;

            actor.Root.transform.SetPositionAndRotation(actor.WorldPos, Quaternion.identity);
            for (int i = 1; i < allBones.Length; i++)
            {
                var tr = allBones[i];
                if (tr == null) continue;
                tr.localPosition = standPos[i];
                tr.localRotation = standRot[i];
            }

            RotW(pelvis, Vector3.up, baseAlignYaw + extraYawDeg);
            return true;
        }

        void FinishPose(TohnoQteActor actor, bool sealsRemoved)
        {
            actor.ApplyHeadGear(sealsRemoved, allowMorphProp: false);
            actor.RefreshVisualAnchors();

            if (rightHand != null)
            {
                Vector3 bladeDir = rightHand.TransformDirection(BladeLocalOnHand).normalized;
                Vector3 bladeRoot = rightKnife != null ? rightKnife.position : rightHand.position;
                BladeTipWorld = bladeRoot + bladeDir * 0.32f;
            }
            else
            {
                BladeTipWorld = actor.VisualHandWorld;
            }

            if (head != null)
            {
                Vector3 faceFwd = head.TransformDirection(headLocalFwd).normalized;
                Vector3 headUp = head.TransformDirection(headLocalUp).normalized;
                Vector3 headRight = Vector3.Cross(headUp, faceFwd).normalized;
                RightEyeWorld = head.position + headUp * 0.085f + faceFwd * 0.105f + headRight * 0.036f;
            }
            else
            {
                RightEyeWorld = actor.VisualHeadWorld;
            }
        }

        void AimHead(Vector3 desiredFaceDir)
        {
            if (head == null || desiredFaceDir.sqrMagnitude < 1e-5f) return;
            Vector3 curFwd = head.TransformDirection(headLocalFwd).normalized;
            Vector3 curUp = head.TransformDirection(headLocalUp).normalized;
            Quaternion curBasis = Quaternion.LookRotation(curFwd, curUp);
            Quaternion tgtBasis = Quaternion.LookRotation(desiredFaceDir.normalized, Vector3.up);
            head.rotation = tgtBasis * Quaternion.Inverse(curBasis) * head.rotation;
        }

        void AimBlade(Vector3 desiredBladeDir)
        {
            if (rightHand == null || desiredBladeDir.sqrMagnitude < 1e-5f) return;
            Vector3 curBlade = rightHand.TransformDirection(BladeLocalOnHand).normalized;
            rightHand.rotation = Quaternion.FromToRotation(curBlade, desiredBladeDir.normalized) * rightHand.rotation;
        }

        void SweepCoat(float deg)
        {
            RotW(coatFront, Vector3.right, deg);
            RotW(coatRight, Vector3.right, deg);
            RotW(coatLeft, Vector3.right, deg);
        }

        void GroundLowestFoot(float targetGroundLocalY)
        {
            if (pelvis == null) return;
            float minY = float.MaxValue;
            if (leftAnkle != null) minY = Mathf.Min(minY, leftAnkle.position.y - 0.11f);
            if (leftToe != null) minY = Mathf.Min(minY, leftToe.position.y - 0.03f);
            if (rightAnkle != null) minY = Mathf.Min(minY, rightAnkle.position.y - 0.11f);
            if (rightToe != null) minY = Mathf.Min(minY, rightToe.position.y - 0.03f);
            if (minY < float.MaxValue)
            {
                float targetWorldY = TohnoQteArenaView.StageOrigin.y + targetGroundLocalY;
                pelvis.position += new Vector3(0f, targetWorldY - minY, 0f);
            }
        }

        static void RotW(Transform bone, Vector3 worldAxis, float deg)
        {
            if (bone == null || Mathf.Abs(deg) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(deg, worldAxis.normalized) * bone.rotation;
        }

        static void AimLimb(Transform bone, Transform child, Vector3 targetWorldDir)
        {
            if (bone == null || child == null || targetWorldDir.sqrMagnitude < 1e-5f) return;
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, targetWorldDir.normalized) * bone.rotation;
        }
    }
}
