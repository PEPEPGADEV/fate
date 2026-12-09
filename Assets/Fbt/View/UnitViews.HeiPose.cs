using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HeiWThrowClipStart = 0.12f;     // f=3.6 of spell_1 (already stepping back into coil)
        const float HeiWThrowClipRelease = 0.633f;  // f=19 of spell_1 (full forward throw extension RHand z=+1.44m, Geoset_1 hides)
        const float HeiWThrowClipHoldMax = 0.648f;
        const float HeiWAirChainDuration = 0.48f;   // weighted, smooth Darker-than-Black mid-air bank-twist & sweep (never twitchy!)
        const float HeiWLandCrouchStart = 0.34f;    // f=10 of spell_4 (entering athletic landing crouch)
        const float HeiWLandCrouchHold = 0.56f;     // f=17 of spell_4 (low ninja crouch-slide)

        sealed class HeiPoseRig
        {
            public bool Searched;
            public Transform Bip01;
            public Transform Spine;
            public Transform Spine1;
            public Transform Head;
            public Transform RUpperArm;
            public Transform RForearm;
            public Transform RHand;
            public Transform LUpperArm;
            public Transform LThigh;
            public Transform LCalf;
            public Transform RThigh;
            public Transform RCalf;

            public float CastProgress;          // 0..1 during 0.2s ground castpoint
            public float AimElevDeg;            // upward pitch toward target rooftop/wall
            public float ArmAimWeight;          // 0..1 smooth blend aligning outstretched right arm straight along the 3D wire
            public float AirTime;               // unit-clocked airborne time for living wind-stream motion
            public float GlideBlend;            // 0 during Pulling -> 1 during Gliding (athletic scissor & arm balance)
            public float DescendBlend;          // 0 rising/level -> 1 descending toward touchdown (landing prep)
            public float AirChainElapsed = 99f; // 0..HeiAirChainAnimDuration procedural mid-air re-grapple whip animation
            public float AirChainSide = 1f;     // +1 or -1 roll/twist direction toward the new anchor
            public bool CastingW;
            public bool HoldingShot;            // holding f=19 outstretched throw pose while steel wire streaks to anchor
            public bool CrouchSliding;          // brief ninja crouch-slide (spell_4) on high-speed touchdown
        }

        static void EnsureHeiPoseBones(Entry e, HeiLoadoutView hv)
        {
            if (hv.PoseRig == null) hv.PoseRig = new HeiPoseRig();
            var rig = hv.PoseRig;
            if (rig.Searched || e?.Transform == null) return;
            rig.Searched = true;

            var root = e.Transform;
            rig.Bip01 = FindTransformByName(root, "Bip01");
            rig.Spine = FindTransformByName(root, "Bip01 Spine");
            rig.Spine1 = FindTransformByName(root, "Bip01 Spine1");
            rig.Head = FindTransformByName(root, "Bip01 Head");
            rig.RUpperArm = FindTransformByName(root, "Bip01 R UpperArm");
            rig.RForearm = FindTransformByName(root, "Bip01 R Forearm");
            rig.RHand = FindTransformByName(root, "Bip01 R Hand");
            rig.LUpperArm = FindTransformByName(root, "Bip01 L UpperArm");
            rig.LThigh = FindTransformByName(root, "Bip01 L Thigh");
            rig.LCalf = FindTransformByName(root, "Bip01 L Calf");
            rig.RThigh = FindTransformByName(root, "Bip01 R Thigh");
            rig.RCalf = FindTransformByName(root, "Bip01 R Calf");
        }

        static void TriggerHeiAirChainAnim(Entry e, HeiLoadoutView hv, Unit unit, HeiW w)
        {
            EnsureHeiPoseBones(e, hv);
            var rig = hv?.PoseRig;
            if (rig == null) return;

            float side = 1f;
            if (unit != null && w != null)
            {
                Vector3 fwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                else fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 toNew = new Vector3(w.AnchorXY.X - unit.Position.X, 0f, w.AnchorXY.Y - unit.Position.Y);
                if (toNew.sqrMagnitude > 16f)
                    side = Vector3.Dot(toNew.normalized, right) >= 0f ? 1f : -1f;
            }
            rig.AirChainSide = side;
            rig.AirChainElapsed = 0f;
            // Dip ArmAimWeight softly on re-throw so right arm visibly sweeps onto the new wire instead of snapping!
            rig.ArmAimWeight = Mathf.Min(rig.ArmAimWeight, 0.30f);
        }

        void UpdateHeiWCastState(Entry e, HeiLoadoutView hv, Unit unit, HeiW w)
        {
            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;
            if (rig == null) return;

            bool castingW = unit != null && unit.IsAlive && w != null && unit.Casting == w;
            bool groundShooting = unit != null && unit.IsAlive && w != null
                && w.State == HeiGrappleState.Shooting && !w.IsFromAirChain;
            bool inFlight = unit != null && unit.IsAlive && w != null && w.IsAirborne && !groundShooting;
            float scaledDt = frameDt * Mathf.Max(0.05f, unit != null ? unit.TimeScale : 1f);

            if (inFlight)
            {
                if (!wasWorldPaused) rig.AirTime += scaledDt;
                float targetGlide = w.State == HeiGrappleState.Gliding ? 1f : 0f;
                float targetDescend = w.State == HeiGrappleState.Gliding
                    ? Mathf.Clamp01((-w.VelZ - 100f) / 620f)
                    : 0f;
                rig.GlideBlend = Mathf.Lerp(rig.GlideBlend, targetGlide, 1f - Mathf.Exp(-6.5f * scaledDt));
                rig.DescendBlend = Mathf.Lerp(rig.DescendBlend, targetDescend, 1f - Mathf.Exp(-6.0f * scaledDt));
            }
            else
            {
                rig.AirTime = 0f;
                rig.GlideBlend = 0f;
                rig.DescendBlend = 0f;
            }

            if (rig.AirChainElapsed < HeiWAirChainDuration)
            {
                if (unit == null || !unit.IsAlive || w == null || !w.IsAirborne)
                    rig.AirChainElapsed = 99f;
                else if (!wasWorldPaused)
                    rig.AirChainElapsed += scaledDt;
            }

            float targetArmAim = 0f;
            if (unit != null && unit.IsAlive && w != null)
            {
                if (w.State == HeiGrappleState.Pulling) targetArmAim = 1f;
                else if (w.State == HeiGrappleState.Shooting) targetArmAim = w.IsFromAirChain ? 0.90f : 0.65f;
            }
            float aimRate = targetArmAim > rig.ArmAimWeight ? 8.5f : 7.5f;
            rig.ArmAimWeight = Mathf.Lerp(rig.ArmAimWeight, targetArmAim, 1f - Mathf.Exp(-aimRate * scaledDt));
            if (rig.ArmAimWeight < 0.005f) rig.ArmAimWeight = 0f;

            if (castingW)
            {
                float total = Mathf.Max(0.05f, w.CastTimeFor(unit));
                rig.CastProgress = Mathf.Clamp01(1f - unit.CastRemaining / total);

                Vector3 originW = e.Transform != null ? e.Transform.position + Vector3.up * 1.45f : Vector3.zero;
                float targetZ = unit.CastTarget.IsVector && float.IsFinite(unit.CastTarget.Angle)
                    ? unit.CastTarget.Angle * WorldScale.MetersPerUnit
                    : WorldScale.GroundY(unit.CastTarget.Point.X * WorldScale.MetersPerUnit, unit.CastTarget.Point.Y * WorldScale.MetersPerUnit) + 3.2f;
                Vector3 targetW = new Vector3(
                    unit.CastTarget.Point.X * WorldScale.MetersPerUnit,
                    targetZ,
                    unit.CastTarget.Point.Y * WorldScale.MetersPerUnit);
                rig.AimElevDeg = ComputeHeiAimElevDeg(originW, targetW);

                float throwRate = (HeiWThrowClipRelease - HeiWThrowClipStart) / total;
                float desiredTime = HeiWThrowClipStart + rig.CastProgress * (HeiWThrowClipRelease - HeiWThrowClipStart);
                if (e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (!rig.CastingW || e.Clip != "spell_1")
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        st.time = HeiWThrowClipStart;
                        st.speed = throwRate * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(st.clip, HeiWThrowClipStart);
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.04f, unit.TimeScale));
                        e.Clip = "spell_1";
                    }
                    else
                    {
                        st.speed = throwRate * unit.TimeScale;
                        if (Mathf.Abs(st.time - desiredTime) > 0.045f)
                            st.time = desiredTime;
                    }
                }

                rig.CastingW = true;
                rig.HoldingShot = false;
            }
            else if (groundShooting)
            {
                Vector3 originW = e.Transform != null ? e.Transform.position + Vector3.up * 1.45f : Vector3.zero;
                Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                rig.AimElevDeg = ComputeHeiAimElevDeg(originW, anchorW);

                // Hold spell_1 right at f=19 (full forward right-arm extension) while the steel wire + dagger streak to the wall!
                if (e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (e.Clip != "spell_1")
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        st.time = HeiWThrowClipRelease;
                        e.Bodygroups?.ApplyAt(st.clip, HeiWThrowClipRelease);
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.03f, unit.TimeScale));
                        e.Clip = "spell_1";
                    }
                    if (st.time < HeiWThrowClipRelease) st.time = HeiWThrowClipRelease;
                    else if (st.time > HeiWThrowClipHoldMax) st.time = HeiWThrowClipHoldMax;
                    st.speed = st.time < HeiWThrowClipHoldMax ? 0.06f * unit.TimeScale : 0f;
                }

                rig.CastingW = false;
                rig.HoldingShot = true;
                rig.CastProgress = 1f;
            }
            else
            {
                rig.CastingW = false;
                rig.HoldingShot = false;
            }
        }

        static float ComputeHeiAimElevDeg(Vector3 originW, Vector3 targetW)
        {
            Vector3 toTarget = targetW - originW;
            float horiz = Mathf.Max(0.5f, Mathf.Sqrt(toTarget.x * toTarget.x + toTarget.z * toTarget.z));
            return Mathf.Clamp(Mathf.Atan2(toTarget.y, horiz) * Mathf.Rad2Deg, -10f, 48f);
        }

        /// <summary>
        /// Applies stateless LateUpdate bone accents on top of the freshly sampled Animation skeleton:
        /// 1) Airborne diagonal pitch/bank &amp; crouch-slide lean on Bip01 (never mutating e.Transform.rotation,
        ///    so slow-motion / 0.25x speed and high framerates never accumulate pitch/roll feedback!).
        /// 2) Living airborne motion on top of 1-frame spell_2 (subtle slipstream breath, athletic mid-air leg
        ///    scissor &amp; arm balance during Gliding, and knee tuck anticipation as Hei descends toward landing).
        /// 3) Subtle upward 3D aim tilt during ground W spell_1 throw &amp; wire flight.
        /// 4) Crisp mid-air re-grapple whip-throw animation (acrobatic torso twist/roll + arm cock-and-whip).
        /// 5) World-space right-arm alignment directly along the 3D wire vector (zero wrist kink).
        /// </summary>
        static void ApplyHeiLatePose(UnitViews owner, Entry e, HeiLoadoutView hv)
        {
            if (owner.wasWorldPaused || e?.Transform == null || e.Animation == null || !e.Animation.enabled || !e.Animation.isPlaying)
                return;
            EnsureHeiPoseBones(e, hv);
            var rig = hv?.PoseRig;
            if (rig == null) return;

            var root = e.Transform;
            Vector3 rRight = root.right;
            Vector3 rUp = root.up;
            Vector3 rFwd = root.forward;

            // 1. Center-of-mass diagonal body pitch, bank & smooth weighted mid-air re-grapple lean (0.48s, never twitchy!).
            float chainBankDeg = 0f;
            float chainTwistEnv = 0f;
            float chainSweepEnv = 0f;
            if (rig.AirChainElapsed < HeiWAirChainDuration && !rig.CastingW && !rig.HoldingShot)
            {
                float u = Mathf.Clamp01(rig.AirChainElapsed / HeiWAirChainDuration);
                // Smooth asymmetric bell: rises gracefully over first 32%, glides back to level over remaining 68%!
                float attack = SmoothStep01(u / 0.32f);
                float release = 1f - SmoothStep01((u - 0.32f) / 0.68f);
                chainSweepEnv = attack * release;
                chainTwistEnv = Mathf.Sin(u * Mathf.PI);
                chainBankDeg = -54f * rig.AirChainSide * chainSweepEnv;
            }

            float totalBank = hv.BankAngle + chainBankDeg;
            Quaternion bodyTiltQ = Quaternion.AngleAxis(hv.PitchAngle, rRight) * Quaternion.AngleAxis(totalBank, rFwd);
            if (rig.Bip01 != null && (Mathf.Abs(totalBank) > 0.05f || Mathf.Abs(hv.PitchAngle) > 0.05f))
                rig.Bip01.rotation = bodyTiltQ * rig.Bip01.rotation;

            // 2. Subtle upward rooftop aim elevation during ground W throw / wire shoot.
            if (rig.CastingW || rig.HoldingShot)
            {
                float aimWeight = rig.HoldingShot ? 1f : SmoothStep01((rig.CastProgress - 0.28f) / 0.56f);
                float upPitch = -Mathf.Clamp(rig.AimElevDeg, -8f, 42f) * aimWeight;
                if (Mathf.Abs(upPitch) > 0.1f)
                {
                    RotateBoneInWorldAxis(rig.Spine1, rRight, upPitch * 0.34f);
                    RotateBoneInWorldAxis(rig.Head, rRight, upPitch * 0.36f);
                }
            }

            // 3. Living airborne motion on top of 1-frame spell_2 (OP2 1:13-1:14 leg scissor, weighted re-grapple sweep & landing prep).
            var w = HeiW.Of(e.CurrentUnit);
            bool inFlight = w != null && w.IsAirborne && !rig.CastingW && !rig.HoldingShot;
            if (inFlight)
            {
                Vector3 rolledRight = bodyTiltQ * rRight;
                Vector3 rolledUp = bodyTiltQ * rUp;
                float flutterA = Mathf.Sin(rig.AirTime * 8.5f);
                float flutterB = Mathf.Cos(rig.AirTime * 6.8f);
                float glide = rig.GlideBlend;
                float descend = rig.DescendBlend;

                // Deliberate weighted torso twist & counterbalance arm sweep during mid-air re-grapple.
                if (chainSweepEnv > 0.005f)
                {
                    float torsoYaw = -26f * rig.AirChainSide * chainSweepEnv;
                    RotateBoneInWorldAxis(rig.Spine, rolledUp, torsoYaw * 0.45f);
                    RotateBoneInWorldAxis(rig.Spine1, rolledUp, torsoYaw * 0.55f);
                    RotateBoneInWorldAxis(rig.Head, rolledUp, -torsoYaw * 0.70f);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledRight, 34f * chainSweepEnv);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledUp, -28f * rig.AirChainSide * chainSweepEnv);
                }

                float lThighDeg = -14f * glide - 24f * descend - 18f * chainTwistEnv + 2.2f * flutterA;
                float rThighDeg = 16f * glide * (1f - descend) - 18f * descend + 14f * chainTwistEnv - 2.2f * flutterA;
                float lCalfDeg = 18f * glide + 30f * descend + 24f * chainTwistEnv + 2.0f * flutterB;
                float rCalfDeg = 12f * glide + 26f * descend + 14f * chainTwistEnv - 2.0f * flutterB;

                RotateBoneInWorldAxis(rig.LThigh, rolledRight, lThighDeg);
                RotateBoneInWorldAxis(rig.RThigh, rolledRight, rThighDeg);
                RotateBoneInWorldAxis(rig.LCalf, rolledRight, lCalfDeg);
                RotateBoneInWorldAxis(rig.RCalf, rolledRight, rCalfDeg);

                if (glide > 0.01f)
                {
                    RotateBoneInWorldAxis(rig.Spine1, rolledRight, 8f * descend);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledRight, -14f * glide + 2.5f * flutterB);
                    RotateBoneInWorldAxis(rig.LUpperArm, rUp, -hv.BankAngle * 0.45f * glide);
                    RotateBoneInWorldAxis(rig.RUpperArm, rolledRight, 18f * glide * (1f - rig.ArmAimWeight));
                    if (rig.RForearm != null && rig.RHand != null && rig.RUpperArm != null)
                    {
                        Vector3 armDir = (rig.RHand.position - rig.RUpperArm.position).normalized;
                        Vector3 hinge = Vector3.Cross(armDir, rUp);
                        if (hinge.sqrMagnitude < 1e-4f) hinge = rolledRight;
                        else hinge.Normalize();
                        RotateBoneInWorldAxis(rig.RForearm, hinge, -24f * glide * (1f - rig.ArmAimWeight));
                    }
                }
            }

            // 4. Align outstretched right arm straight along the 3D steel wire toward AnchorWorld (before cable reads HandBone!).
            if (w != null && w.IsWireAttached && rig.ArmAimWeight > 0.01f && rig.RUpperArm != null && rig.RHand != null)
            {
                Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                Vector3 curArm = rig.RHand.position - rig.RUpperArm.position;
                Vector3 wantArm = anchorW - rig.RUpperArm.position;
                if (curArm.sqrMagnitude > 0.01f && wantArm.sqrMagnitude > 0.04f)
                {
                    Quaternion delta = Quaternion.FromToRotation(curArm.normalized, wantArm.normalized);
                    delta.ToAngleAxis(out float ang, out Vector3 axis);
                    if (ang > 180f) ang -= 360f;
                    float applied = Mathf.Clamp(ang, -88f, 88f) * rig.ArmAimWeight;
                    if (axis.sqrMagnitude > 1e-4f && Mathf.Abs(applied) > 0.1f)
                        rig.RUpperArm.rotation = Quaternion.AngleAxis(applied, axis.normalized) * rig.RUpperArm.rotation;
                }
            }
        }

        static void RotateBoneInWorldAxis(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
