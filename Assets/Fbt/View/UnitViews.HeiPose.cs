using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HeiWThrowClipStart = 0.0f;      // f=0 of spell_1 (0 deg seam with stand, avoids CrossFade rewind lag!)
        const float HeiWThrowClipRelease = 0.633f;  // f=19 of spell_1 (full forward throw extension RHand z=+1.44m, Geoset_1 hides)
        const float HeiWTakeoffMorphDuration = 0.30f;
        const float HeiWAirChainDuration = 0.48f;   // weighted, smooth Darker-than-Black mid-air bank-twist & sweep (never twitchy!)
        const float HeiWLandCrouchStart = 0.34f;    // f=10 of spell_4 (entering athletic landing crouch)
        const float HeiWLandCrouchHold = 0.56f;     // f=17 of spell_4 (low ninja crouch-slide)
        const float HeiQPullDuration = 0.58f;       // procedural Q2 tug-of-war two-hand haul + second heave + settle
        const float HeiTowThrowFollowDuration = 0.30f; // post-release hammer-throw whip follow-through
        const float HeiAirQCastDuration = 0.44f;    // seamless Q cable-lance cast blended into W flight / low-pull

        sealed class HeiPoseRig
        {
            public bool Searched;
            public Transform Bip01;
            public Transform Spine;
            public Transform Spine1;
            public Transform Head;
            public Transform LClavicle;
            public Transform RClavicle;
            public Transform RUpperArm;
            public Transform RForearm;
            public Transform RForeTwist;
            public Transform RHand;
            public Transform LUpperArm;
            public Transform LForearm;
            public Transform LForeTwist;
            public Transform LHand;
            public Transform LThigh;
            public Transform LCalf;
            public Transform LFoot;
            public Transform RThigh;
            public Transform RCalf;
            public Transform RFoot;
            public Transform CoatBackRoot;
            public Transform[] CoatBackL;       // Bone06 -> Bone07 -> Bone08
            public Transform[] CoatBackR;       // Bone06(mirrored) -> Bone07(mirrored) -> Bone08(mirrored)
            public Transform[] CoatSideL;       // Bone01(mirrored) -> Bone02(mirrored) -> Bone03(mirrored)
            public Transform[] CoatSideR;       // Bone01(mirrored)(mirrored) -> Bone02... -> Bone03...

            public float CastProgress;          // 0..1 during 0.2s ground castpoint
            public float AimElevDeg;            // upward pitch toward target rooftop/wall
            public float AimElevWeight;         // 0..1 smoothed blend for upper-torso/head aim tilt (fades out cleanly on takeoff)
            public float BiteLean;              // 0..1 pre-launch forward anticipation lean while taut wire bites into wall
            public float ArmAimWeight;          // 0..1 smooth blend aligning outstretched right arm straight along the 3D wire
            public float TakeoffBlend = 1f;     // 0..1 deterministic spell_1(f=19) -> spell_2 takeoff morph weight
            public float TakeoffFromTime = HeiWThrowClipRelease; // actual spell_1 time captured on takeoff (never snaps forward!)
            public float AirTime;               // unit-clocked airborne time for living wind-stream motion
            public float CoatWind;              // 0..1 smoothed airflow intensity driving trenchcoat billow & trailing waves
            public float CoatPhase;             // unit-clocked continuous wave phase for coat tail flutter
            public float GlideBlend;            // 0 during Pulling -> 1 during Gliding (athletic scissor & arm balance)
            public float DescendBlend;          // 0 rising/level -> 1 descending toward touchdown (landing prep)
            public float AirChainElapsed = 99f; // 0..HeiAirChainAnimDuration procedural mid-air re-grapple whip animation
            public float AirChainSide = 1f;     // +1 or -1 roll/twist direction toward the new anchor
            public float AirDaggerThrowElapsed = 99f, AirDaggerThrowSide = 1f;
            public float AirQCastElapsed = 99f; // 0..HeiAirQCastDuration procedural Q cable-lance throw inside W
            public bool AirQUsesLeftHand;       // true when W wire holds right hand (left hand fires Q); false when gliding free
            public Vector3 AirQAimDir = Vector3.forward; // horizontal unit direction of Q cast in W
            public float AirQTowArmBlend;       // 0..1 smooth left-arm tether brace while towing Q victim/prop in W flight
            public float QPullGrabBlend;        // 0..1 tug-of-war forward grip & stance drop during HeiQRecast castpoint
            public float QPullElapsed = 99f;    // 0..HeiQPullDuration full-body tug-of-war haul + second heave + settle
            public bool QPullActiveThisFrame;   // true while ApplyHeiQPullPose drove both hands onto the cable
            public Vector3 QPullCableRearWorld; // right (rear) hand world position along cable
            public Vector3 QPullCableFrontWorld;// left (front) hand world position along cable
            public bool CastingW;
            public bool HoldingShot;            // holding f=19 outstretched throw pose while steel wire streaks to anchor
            public bool CrouchSliding;          // brief ninja crouch-slide (spell_4) on high-speed touchdown
            public bool WasTowSpinning;
            public float TowThrowFollowElapsed = 99f;
            public float TowThrowEndAngle;
            public sbyte TowThrowSign = 1;
            public bool TowThrowWasGround;
            public float QPullExitBlend;        // 1->0 cross-fade weight from QPull/Cast into Spin (zero 1-frame snap!)
            public float QPullExitElapsed = 99f;// frozen QPullElapsed snapshot blended out across start of spin
            public float QPullExitGrab;         // frozen QPullGrabBlend snapshot blended out across start of spin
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
            rig.LClavicle = FindTransformByName(root, "Bip01 L Clavicle");
            rig.RClavicle = FindTransformByName(root, "Bip01 R Clavicle");
            rig.RUpperArm = FindTransformByName(root, "Bip01 R UpperArm");
            rig.RForearm = FindTransformByName(root, "Bip01 R Forearm");
            rig.RForeTwist = FindTransformByName(root, "Bip01 R ForeTwist");
            rig.RHand = FindTransformByName(root, "Bip01 R Hand");
            rig.LUpperArm = FindTransformByName(root, "Bip01 L UpperArm");
            rig.LForearm = FindTransformByName(root, "Bip01 L Forearm");
            rig.LForeTwist = FindTransformByName(root, "Bip01 L ForeTwist");
            rig.LHand = FindTransformByName(root, "Bip01 L Hand");
            rig.LThigh = FindTransformByName(root, "Bip01 L Thigh");
            rig.LCalf = FindTransformByName(root, "Bip01 L Calf");
            rig.LFoot = FindTransformByName(root, "Bip01 L Foot");
            rig.RThigh = FindTransformByName(root, "Bip01 R Thigh");
            rig.RCalf = FindTransformByName(root, "Bip01 R Calf");
            rig.RFoot = FindTransformByName(root, "Bip01 R Foot");

            // Cache trenchcoat tail chains strictly under Bip01 Pelvis (skipping Spine1's Bone01 weapon mount).
            var pelvis = FindTransformByName(root, "Bip01 Pelvis");
            if (pelvis != null)
            {
                rig.CoatBackRoot = pelvis.Find("Bone05");
                if (rig.CoatBackRoot != null)
                {
                    rig.CoatBackL = CollectBoneChain(rig.CoatBackRoot, "Bone06", "Bone07", "Bone08");
                    rig.CoatBackR = CollectBoneChain(rig.CoatBackRoot, "Bone06(mirrored)", "Bone07(mirrored)", "Bone08(mirrored)");
                }
                rig.CoatSideL = CollectBoneChain(pelvis, "Bone01(mirrored)", "Bone02(mirrored)", "Bone03(mirrored)");
                rig.CoatSideR = CollectBoneChain(pelvis, "Bone01(mirrored)(mirrored)", "Bone02(mirrored)(mirrored)", "Bone03(mirrored)(mirrored)");
            }
        }

        static Transform[] CollectBoneChain(Transform parent, string n0, string n1, string n2)
        {
            var b0 = parent != null ? parent.Find(n0) : null;
            if (b0 == null) return null;
            var b1 = b0.Find(n1);
            var b2 = b1 != null ? b1.Find(n2) : null;
            if (b2 != null) return new[] { b0, b1, b2 };
            if (b1 != null) return new[] { b0, b1 };
            return new[] { b0 };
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
            // If free-flight Q cast was occupying the right arm, release it cleanly so right arm immediately chains onto the new W wire.
            if (!rig.AirQUsesLeftHand)
                rig.AirQCastElapsed = 99f;
            // Dip ArmAimWeight softly on re-throw so right arm visibly sweeps onto the new wire instead of snapping!
            rig.ArmAimWeight = Mathf.Min(rig.ArmAimWeight, 0.30f);
        }

        void TriggerHeiAirQCastAnim(Entry e, HeiLoadoutView hv, Unit unit, HeiW w, HeiQ q, Vector3 aimDirHint)
        {
            if (e == null || hv == null || unit == null || w == null) return;
            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;
            if (rig == null) return;

            Vector3 aimDir = aimDirHint;
            aimDir.y = 0f;
            var drawnWorld = boundClient?.World;
            if (drawnWorld != null && q != null)
            {
                int qIdx = IndexOfAbility(unit, q);
                if (qIdx >= 0)
                {
                    var projs = drawnWorld.Projectiles;
                    for (int i = projs.Count - 1; i >= 0; i--)
                    {
                        var p = projs[i];
                        if (p.SourceId == unit.Id && p.AbilityIndex == qIdx && p.Direction.LengthSquared() > 1e-4f)
                        {
                            aimDir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                            break;
                        }
                    }
                }
            }
            if (aimDir.sqrMagnitude < 1e-4f)
            {
                if (unit.Facing.LengthSquared() > 1e-4f)
                    aimDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                else if (e.Transform != null)
                    aimDir = new Vector3(e.Transform.forward.x, 0f, e.Transform.forward.z);
            }
            rig.AirQAimDir = aimDir.sqrMagnitude > 1e-4f ? aimDir.normalized : Vector3.forward;
            rig.AirQUsesLeftHand = w.IsWireAttached || hv.ShowCableThisFrame;
            rig.AirQCastElapsed = 0f;
            rig.AirDaggerThrowElapsed = 99f;
            rig.CoatWind = Mathf.Max(rig.CoatWind, 0.94f);

            Transform hand = rig.AirQUsesLeftHand ? (hv.LeftHandBone ?? hv.HandBone) : hv.HandBone;
            Vector3 handPos = hand != null
                ? hand.position
                : (e.Transform != null ? e.Transform.position + Vector3.up * 1.05f : WorldScale.ToWorld(unit.Position) + Vector3.up * 1.05f);
            SpawnHeiQElectricSnap(handPos, scale: 0.46f, duration: 0.14f, steelRicochet: true);
        }

        static void TriggerHeiQPullAnim(Entry e, HeiLoadoutView hv)
        {
            EnsureHeiPoseBones(e, hv);
            var rig = hv?.PoseRig;
            if (rig == null) return;
            rig.QPullElapsed = 0f;
            rig.QPullGrabBlend = 0f;
            rig.CoatWind = Mathf.Max(rig.CoatWind, 0.72f);
        }

        void UpdateHeiWCastState(Entry e, HeiLoadoutView hv, Unit unit, HeiW w)
        {
            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;
            if (rig == null) return;

            bool castingW = unit != null && unit.IsAlive && w != null && unit.Casting == w;
            bool groundShooting = unit != null && unit.IsAlive && w != null
                && w.State == HeiGrappleState.Shooting && !w.IsFromAirChain;
            bool groundPull = unit != null && unit.IsAlive && w != null && w.IsGroundPulling;
            bool inFlight = unit != null && unit.IsAlive && w != null && w.IsAirborne && !groundShooting && !groundPull;
            float scaledDt = frameDt * Mathf.Max(0.05f, unit != null ? unit.TimeScale : 1f);

            bool castingQPull = unit != null && unit.IsAlive && unit.Casting is HeiQRecast;
            bool groundReel = unit != null && unit.IsAlive && w != null && w.TowSpinReelActive;
            bool spinningNow = unit != null && unit.IsAlive && w != null && w.TowSpinActive && !w.TowSpinReelActive;
            float interpBack = 1f - Mathf.Clamp01(frameInterpT);
            if (castingQPull)
            {
                float castDur = unit.Casting.CastTime;
                float castStep = Simulation.TickDt * unit.TimeScaleFor(TimeChannel.Cast);
                float liveRemain = Mathf.Clamp(unit.CastRemaining + castStep * interpBack, 0f, castDur);
                float castFrac = castDur > 1e-4f ? Mathf.Clamp01(1f - liveRemain / castDur) : 1f;
                rig.QPullGrabBlend = castFrac;
                rig.QPullElapsed = 99f;
                rig.QPullExitBlend = 0f;
            }
            else if (groundReel)
            {
                // Seamless continuation from castpoint (grabW=1 -> yankW=1 over t=0..0.12) with TimeScale-aware sub-tick interp!
                rig.QPullGrabBlend = 0f;
                float reelStep = Simulation.TickDt * unit.TimeScaleFor(TimeChannel.Dash);
                float liveReel = Mathf.Clamp(w.TowSpinReelElapsed - reelStep * interpBack, 0f, w.TowSpinReelDuration);
                float rFrac = w.TowSpinReelDuration > 1e-4f ? Mathf.Clamp01(liveReel / w.TowSpinReelDuration) : 1f;
                rig.QPullElapsed = Mathf.Lerp(0.00f, 0.36f, rFrac);
                rig.QPullExitBlend = 0f;
                rig.CoatWind = Mathf.Max(rig.CoatWind, 0.72f);
            }
            else if (spinningNow)
            {
                if (!rig.WasTowSpinning)
                {
                    // Capture exact outgoing QPull/cast pose and cross-fade it out smoothly instead of snapping to stand!
                    bool hadPull = rig.QPullElapsed < HeiQPullDuration || rig.QPullGrabBlend > 0.01f;
                    rig.QPullExitBlend = hadPull ? 1f : 0f;
                    rig.QPullExitElapsed = rig.QPullElapsed;
                    rig.QPullExitGrab = rig.QPullGrabBlend;
                }
                rig.QPullGrabBlend = 0f;
                rig.QPullElapsed = 99f;
                rig.WasTowSpinning = true;
                rig.TowThrowFollowElapsed = 99f;
                rig.TowThrowEndAngle = w.TowSpinStartAngle + w.TowSpinSign * w.TowSpinTotalArc;
                rig.TowThrowSign = w.TowSpinSign != 0 ? w.TowSpinSign : (sbyte)1;
                rig.TowThrowWasGround = w.TowSpinFromGround;
            }
            else
            {
                rig.QPullExitBlend = 0f;
                if (rig.WasTowSpinning)
                {
                    rig.WasTowSpinning = false;
                    rig.TowThrowFollowElapsed = (unit != null && unit.IsAlive && !unit.IsStunned && unit.Dash == null && unit.Casting == null)
                        ? 0f : 99f;
                }
                else if (!wasWorldPaused && rig.TowThrowFollowElapsed < HeiTowThrowFollowDuration)
                {
                    bool interrupted = unit == null || !unit.IsAlive || unit.IsStunned || unit.Dash != null
                        || unit.Casting != null || (w != null && (w.IsAirComboActive || w.IsWireAttached));
                    if (interrupted)
                        rig.TowThrowFollowElapsed = 99f;
                    else
                        rig.TowThrowFollowElapsed += scaledDt * (unit.MoveTarget.HasValue ? 1.65f : 1.0f);
                }
                if (!wasWorldPaused && rig.QPullGrabBlend > 0f)
                    rig.QPullGrabBlend = Mathf.Max(0f, rig.QPullGrabBlend - scaledDt * 12f);
                if (!wasWorldPaused && rig.QPullElapsed < HeiQPullDuration)
                {
                    bool interrupted = unit == null || !unit.IsAlive || unit.IsStunned || unit.Dash != null
                        || (unit.Casting != null && !(unit.Casting is HeiQRecast)) || inFlight || groundPull;
                    if (interrupted)
                        rig.QPullElapsed = 99f;
                    else
                        rig.QPullElapsed += scaledDt * (unit.MoveTarget.HasValue ? 1.75f : 1.0f);
                }
            }

            if (inFlight)
            {
                if (!wasWorldPaused) rig.AirTime += scaledDt;
                bool diving = w.State == HeiGrappleState.Diving || w.State == HeiGrappleState.AirSlamDive;
                float targetGlide = (w.State == HeiGrappleState.Gliding || diving) ? 1f : 0f;
                float targetDescend = diving
                    ? 1f
                    : (w.State == HeiGrappleState.Gliding
                        ? Mathf.Clamp01((-w.VelZ - 100f) / 620f)
                        : 0f);
                rig.GlideBlend = Mathf.Lerp(rig.GlideBlend, targetGlide, 1f - Mathf.Exp(-6.5f * scaledDt));
                rig.DescendBlend = Mathf.Lerp(rig.DescendBlend, targetDescend, 1f - Mathf.Exp(-(diving ? 16f : 6.0f) * scaledDt));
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
            if (rig.AirDaggerThrowElapsed < 0.28f)
                rig.AirDaggerThrowElapsed = (unit == null || !unit.IsAlive || w == null || !w.IsAirborne) ? 99f : rig.AirDaggerThrowElapsed + (wasWorldPaused ? 0f : scaledDt);

            if (rig.AirQCastElapsed < HeiAirQCastDuration)
            {
                bool qAirValid = unit != null && unit.IsAlive && w != null && w.IsAirborne
                    && !w.IsAirComboActive && !w.TowSpinActive && !w.DaggerDiveActive
                    && w.State != HeiGrappleState.StunFall
                    && (!rig.CrouchSliding || groundPull);
                if (!qAirValid)
                    rig.AirQCastElapsed = 99f;
                else if (!wasWorldPaused)
                    rig.AirQCastElapsed += scaledDt;
            }

            bool airTowBrace = inFlight && w.IsTowing && !w.TowSpinActive && !w.IsAirComboActive
                && !w.IsDiving && !w.DaggerDiveActive && !rig.CrouchSliding && rig.AirQCastElapsed >= HeiAirQCastDuration;
            float towTarget = airTowBrace ? 1f : 0f;
            rig.AirQTowArmBlend = Mathf.Lerp(rig.AirQTowArmBlend, towTarget, 1f - Mathf.Exp(-(airTowBrace ? 10f : 12f) * scaledDt));
            if (rig.AirQTowArmBlend < 0.005f) rig.AirQTowArmBlend = 0f;

            float targetArmAim = 0f;
            if (unit != null && unit.IsAlive && w != null)
            {
                if (w.State == HeiGrappleState.Pulling) targetArmAim = 1f;
                else if (w.State == HeiGrappleState.Shooting)
                    targetArmAim = w.IsFromAirChain ? 0.90f : (w.IsWireBiting ? 0.95f : 0.65f);
            }
            float aimRate = targetArmAim > rig.ArmAimWeight ? 10.5f : 7.5f;
            rig.ArmAimWeight = Mathf.Lerp(rig.ArmAimWeight, targetArmAim, 1f - Mathf.Exp(-aimRate * scaledDt));
            if (rig.ArmAimWeight < 0.005f) rig.ArmAimWeight = 0f;

            // Pre-launch tension lean while taut wire bites into wall; eases out smoothly once airborne.
            float targetBiteLean = groundShooting && w.IsWireBiting ? SmoothStep01(w.WireBiteProgress) : 0f;
            float biteRate = targetBiteLean > rig.BiteLean ? 24f : 9.5f;
            rig.BiteLean = Mathf.Lerp(rig.BiteLean, targetBiteLean, 1f - Mathf.Exp(-biteRate * scaledDt));
            if (rig.BiteLean < 0.005f) rig.BiteLean = 0f;

            // Speed-driven aerodynamic coat flutter (active during flight, bite tension, crouch-slide, and HeiT palm surge).
            float targetCoatWind = 0f;
            if (unit != null && unit.IsAlive)
            {
                if (w != null)
                {
                    if (inFlight)
                    {
                        float spd3 = Mathf.Sqrt(w.VelXY.LengthSquared() + w.VelZ * w.VelZ);
                        targetCoatWind = (w.State == HeiGrappleState.AirCarry || w.State == HeiGrappleState.AirSlash || w.State == HeiGrappleState.AirSlamDive)
                            ? 0.96f
                            : Mathf.Clamp01(0.35f + (spd3 - 400f) / 1400f);
                    }
                    else if (groundPull || w.IsSliding)
                    {
                        targetCoatWind = Mathf.Clamp01(w.VelXY.Length() / 1100f) * (groundPull ? 0.88f : 0.72f);
                    }
                    else if (w.TowSpinActive || rig.TowThrowFollowElapsed < HeiTowThrowFollowDuration)
                    {
                        targetCoatWind = w.TowSpinActive ? 0.90f : 0.72f * (1f - Mathf.Clamp01(rig.TowThrowFollowElapsed / HeiTowThrowFollowDuration));
                    }
                    else if (groundShooting && w.IsWireBiting)
                    {
                        targetCoatWind = 0.28f * w.WireBiteProgress;
                    }
                }
                if (HeiT.Of(unit) is HeiT htCoat)
                {
                    if (htCoat.Holding)
                        targetCoatWind = Mathf.Max(targetCoatWind, Mathf.Lerp(0.65f, 1.0f, htCoat.HoldProgress));
                    else if (unit.Dash != null && unit.Dash.AbilityIndex >= 0
                        && unit.Dash.AbilityIndex < unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] == htCoat)
                        targetCoatWind = Mathf.Max(targetCoatWind, 0.88f);
                }
                if (unit.Casting is HeiR hrEnter && (hrEnter.CastFromW || hrEnter.IsShadowEntering(unit)))
                {
                    targetCoatWind = Mathf.Max(targetCoatWind, 0.98f);
                    SyncHeiShadowEnterClip(e, unit, hrEnter);
                }
            }
            float coatLerp = 1f - Mathf.Exp(-(targetCoatWind > rig.CoatWind ? 8.5f : 6.0f) * scaledDt);
            rig.CoatWind = Mathf.Lerp(rig.CoatWind, targetCoatWind, coatLerp);
            if (rig.CoatWind < 0.005f) rig.CoatWind = 0f;
            if (!wasWorldPaused && rig.CoatWind > 0.005f)
                rig.CoatPhase += scaledDt * (10.5f + 13.5f * rig.CoatWind);

            if (castingW)
            {
                float total = Mathf.Max(0.05f, w.CastTimeFor(unit));
                rig.CastProgress = Mathf.Clamp01(1f - unit.CastRemaining / total);
                rig.TakeoffBlend = 1f;

                Vector3 originW = e.Transform != null ? e.Transform.position + Vector3.up * 1.45f : Vector3.zero;
                float targetZ = unit.CastTarget.IsVector && float.IsFinite(unit.CastTarget.Angle)
                    ? unit.CastTarget.Angle * WorldScale.MetersPerUnit
                    : WorldScale.GroundY(unit.CastTarget.Point.X * WorldScale.MetersPerUnit, unit.CastTarget.Point.Y * WorldScale.MetersPerUnit) + 3.2f;
                Vector3 targetW = new Vector3(
                    unit.CastTarget.Point.X * WorldScale.MetersPerUnit,
                    targetZ,
                    unit.CastTarget.Point.Y * WorldScale.MetersPerUnit);
                rig.AimElevDeg = ComputeHeiAimElevDeg(originW, targetW);
                float targetElevW = SmoothStep01((rig.CastProgress - 0.15f) / 0.70f);
                rig.AimElevWeight = Mathf.Lerp(rig.AimElevWeight, targetElevW, 1f - Mathf.Exp(-14f * scaledDt));

                float throwRate = (HeiWThrowClipRelease - HeiWThrowClipStart) / total;
                float desiredTime = HeiWThrowClipStart + rig.CastProgress * (HeiWThrowClipRelease - HeiWThrowClipStart);
                if (e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (!rig.CastingW || e.Clip != "spell_1")
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        if (!st.enabled) st.weight = 0f;
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.04f, unit.TimeScale));
                        // Set time AFTER CrossFade so Unity never rewinds a disabled state back to 0.
                        st.time = HeiWThrowClipStart;
                        st.speed = throwRate * unit.TimeScale;
                        e.Bodygroups?.ApplyAt(st.clip, HeiWThrowClipStart);
                        e.Clip = "spell_1";
                    }
                    else
                    {
                        // Smoothly steer speed toward simulation CastProgress without ever hard-snapping st.time backward between 60Hz ticks.
                        if (st.time < HeiWThrowClipStart) st.time = HeiWThrowClipStart;
                        if (st.time >= HeiWThrowClipRelease)
                        {
                            st.time = HeiWThrowClipRelease;
                            st.speed = 0f;
                        }
                        else
                        {
                            float drift = desiredTime - st.time;
                            float steeredRate = Mathf.Clamp(throwRate + drift * 4.5f, throwRate * 0.70f, throwRate * 1.45f);
                            st.speed = steeredRate * unit.TimeScale;
                        }
                    }
                }

                rig.CastingW = true;
                rig.HoldingShot = false;
            }
            else if (groundShooting)
            {
                rig.TakeoffBlend = 1f;
                Vector3 originW = e.Transform != null ? e.Transform.position + Vector3.up * 1.45f : Vector3.zero;
                Vector3 anchorW = new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
                rig.AimElevDeg = ComputeHeiAimElevDeg(originW, anchorW);
                rig.AimElevWeight = Mathf.Lerp(rig.AimElevWeight, 1f, 1f - Mathf.Exp(-14f * scaledDt));

                // Smoothly finish into f=19 (never hard-teleporting st.time!) and hold right at f=19 while the steel wire streaks out.
                if (e.Animation != null && e.Animation["spell_1"] is AnimationState st)
                {
                    if (e.Clip != "spell_1")
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        if (!st.enabled) st.weight = 0f;
                        e.Animation.CrossFade("spell_1", ViewClock.ScaledCrossFade(0.04f, unit.TimeScale));
                        st.time = HeiWThrowClipRelease;
                        e.Bodygroups?.ApplyAt(st.clip, HeiWThrowClipRelease);
                        e.Clip = "spell_1";
                    }
                    if (st.time < HeiWThrowClipRelease - 0.002f)
                    {
                        float shootDur = Mathf.Max(0.03f, w.ActiveShootDuration > 0.01f ? w.ActiveShootDuration : w.ShootDuration);
                        float catchupRate = Mathf.Clamp((HeiWThrowClipRelease - st.time) / shootDur, 2.2f, 4.5f);
                        st.speed = catchupRate * unit.TimeScale;
                    }
                    else
                    {
                        st.time = HeiWThrowClipRelease;
                        st.speed = 0f;
                    }
                }

                rig.CastingW = false;
                rig.HoldingShot = true;
                rig.CastProgress = 1f;
            }
            else
            {
                rig.CastingW = false;
                rig.HoldingShot = false;
                if (rig.AimElevWeight > 0f)
                {
                    rig.AimElevWeight = Mathf.Lerp(rig.AimElevWeight, 0f, 1f - Mathf.Exp(-9.5f * scaledDt));
                    if (rig.AimElevWeight < 0.005f) rig.AimElevWeight = 0f;
                }
            }
        }

        static void BeginHeiFlightAnim(Entry e, HeiLoadoutView hv, Unit unit, HeiW w)
        {
            if (e?.Animation == null || !(e.Animation["spell_2"] is AnimationState st2)) return;
            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;

            e.ActionBaseRate = 1f;
            e.ActionRemaining = float.PositiveInfinity;
            e.PlayOutRate = -1f;

            // Deterministic weight-blended takeoff morph from spell_1(f=19) into 1-frame spell_2 so Legacy Animation
            // never snaps when fading off a frozen (speed=0) source into a 0.033s looping pose clip.
            if (!w.IsFromAirChain && e.Clip == "spell_1" && e.Animation["spell_1"] is AnimationState st1 && rig != null)
            {
                foreach (AnimationState other in e.Animation)
                {
                    if (other == st1 || other == st2) continue;
                    other.weight = 0f;
                    other.enabled = false;
                }

                float fromTime = Mathf.Clamp(st1.time, HeiWThrowClipStart, HeiWThrowClipRelease);
                rig.TakeoffFromTime = fromTime;
                st1.blendMode = AnimationBlendMode.Blend;
                st1.layer = 0;
                st1.time = fromTime;
                st1.speed = 0f;
                st1.weight = 1f;
                st1.enabled = true;

                st2.blendMode = AnimationBlendMode.Blend;
                st2.layer = 0;
                st2.time = 0f;
                st2.speed = 1f * unit.TimeScale;
                st2.weight = 0.0001f;
                st2.enabled = true;

                rig.TakeoffBlend = 0f;
                e.Bodygroups?.ApplyAt(st2.clip, 0f);
                e.Clip = "spell_2";
                return;
            }

            if (rig != null) rig.TakeoffBlend = 1f;
            if (!st2.enabled) st2.weight = 0f;
            e.Animation.CrossFade("spell_2", ViewClock.ScaledCrossFade(HeiWTakeoffMorphDuration, unit.TimeScale));
            st2.time = 0f;
            st2.speed = 1f * unit.TimeScale;
            e.Bodygroups?.ApplyAt(st2.clip, 0f);
            e.Clip = "spell_2";
        }

        void StepHeiTakeoffBlend(Entry e, HeiLoadoutView hv, Unit unit, float scaledDt)
        {
            var rig = hv?.PoseRig;
            if (rig == null || rig.TakeoffBlend >= 1f || e?.Animation == null) return;

            if (!wasWorldPaused)
                rig.TakeoffBlend = Mathf.Min(1f, rig.TakeoffBlend + scaledDt / HeiWTakeoffMorphDuration);

            float w2 = SmoothStep01(Mathf.Pow(rig.TakeoffBlend, 1.15f));
            float w1 = 1f - w2;

            if (e.Animation["spell_2"] is AnimationState st2)
            {
                st2.enabled = true;
                st2.speed = 1f * unit.TimeScale;
                st2.weight = rig.TakeoffBlend >= 1f ? 1f : Mathf.Max(0.0001f, w2);
            }
            if (e.Animation["spell_1"] is AnimationState st1)
            {
                if (w1 > 0.001f)
                {
                    if (!wasWorldPaused && rig.TakeoffFromTime < HeiWThrowClipRelease)
                        rig.TakeoffFromTime = Mathf.Min(HeiWThrowClipRelease, rig.TakeoffFromTime + scaledDt * 2.5f);
                    st1.enabled = true;
                    st1.weight = w1;
                    st1.time = rig.TakeoffFromTime;
                    st1.speed = 0f;
                }
                else
                {
                    st1.weight = 0f;
                    st1.enabled = false;
                }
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
            var w = HeiW.Of(e.CurrentUnit);
            bool activeSpinNow = w != null && w.TowSpinActive && !w.TowSpinReelActive;
            bool followSpinNow = !activeSpinNow && rig.TowThrowFollowElapsed < HeiTowThrowFollowDuration && rig.Bip01 != null;
            float followFadeNow = followSpinNow
                ? SmoothStep01(1f - Mathf.Clamp01((Mathf.Clamp01(rig.TowThrowFollowElapsed / HeiTowThrowFollowDuration) - 0.38f) / 0.62f))
                : 0f;
            bool inFlight = w != null && w.IsAirborne && !w.IsGroundPulling && !rig.CastingW && !rig.HoldingShot && !rig.CrouchSliding
                && !activeSpinNow && w.State != HeiGrappleState.AirSlash && w.State != HeiGrappleState.AirSlamDive;
            bool airQActive = w != null && w.IsAirborne && !activeSpinNow && !w.IsAirComboActive && !w.DaggerDiveActive
                && w.State != HeiGrappleState.StunFall && !rig.CastingW && !rig.HoldingShot
                && (inFlight || w.IsGroundPulling) && rig.AirQCastElapsed < HeiAirQCastDuration;
            float airQEnv = airQActive
                ? SmoothStep01(rig.AirQCastElapsed / 0.045f) * (1f - SmoothStep01((rig.AirQCastElapsed - 0.26f) / (HeiAirQCastDuration - 0.26f)))
                : 0f;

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
            float airQBankDeg = (airQActive && inFlight)
                ? -(rig.AirQUsesLeftHand ? -1f : 1f) * 15f * Mathf.Sin(Mathf.Clamp01(rig.AirQCastElapsed / HeiAirQCastDuration) * Mathf.PI)
                : 0f;

            float totalBank = hv.BankAngle + chainBankDeg + airQBankDeg;
            float totalPitch = hv.PitchAngle + 9.5f * rig.BiteLean;
            Quaternion bodyTiltQ = Quaternion.AngleAxis(totalPitch, rRight) * Quaternion.AngleAxis(totalBank, rFwd);
            if (rig.Bip01 != null && (Mathf.Abs(totalBank) > 0.05f || Mathf.Abs(totalPitch) > 0.05f))
                rig.Bip01.rotation = bodyTiltQ * rig.Bip01.rotation;

            // 2. Subtle upward rooftop aim elevation during ground W throw / wire shoot, fading out cleanly on takeoff.
            if (rig.AimElevWeight > 0.005f)
            {
                float upPitch = -Mathf.Clamp(rig.AimElevDeg, -8f, 42f) * rig.AimElevWeight;
                if (Mathf.Abs(upPitch) > 0.1f)
                {
                    RotateBoneInWorldAxis(rig.Spine1, rRight, upPitch * 0.34f);
                    RotateBoneInWorldAxis(rig.Head, rRight, upPitch * 0.36f);
                }
            }

            // 3. Living airborne motion on top of 1-frame spell_2 (OP2 1:13-1:14 leg scissor, weighted re-grapple sweep & landing prep).
            rig.QPullActiveThisFrame = false;
            if (!inFlight && !activeSpinNow && !rig.CastingW && !rig.HoldingShot && !rig.CrouchSliding
                && (HeiT.Of(e.CurrentUnit)?.Holding != true)
                && (rig.QPullGrabBlend > 0.005f || rig.QPullElapsed < HeiQPullDuration))
            {
                ApplyHeiQPullPose(rig, root.position, rRight, rUp, rFwd, rig.QPullGrabBlend, rig.QPullElapsed, 1f);
            }

            if (inFlight && !w.IsDiving && (w.DaggerDiveActive || (!w.IsWireAttached && rig.AirDaggerThrowElapsed < 0.24f)))
                ApplyHeiAirDaggerThrowPose(rig, bodyTiltQ, rRight, rUp);
            else if (inFlight && followFadeNow < 0.995f)
            {
                Vector3 rolledRight = bodyTiltQ * rRight;
                Vector3 rolledUp = bodyTiltQ * rUp;
                float flightPoseWeight = SmoothStep01(rig.TakeoffBlend) * (1f - followFadeNow);
                float flutterA = Mathf.Sin(rig.AirTime * 8.5f);
                float flutterB = Mathf.Cos(rig.AirTime * 6.8f);
                float glide = rig.GlideBlend * (1f - followFadeNow);
                float descend = rig.DescendBlend * (1f - followFadeNow);
                float armFreeWeight = 1f - airQEnv;

                if (w.State == HeiGrappleState.AirCarry)
                {
                    RotateBoneInWorldAxis(rig.Spine1, rolledRight, -11f * flightPoseWeight);
                    RotateBoneInWorldAxis(rig.Head, rolledRight, -8f * flightPoseWeight);
                }

                // Deliberate weighted torso twist & counterbalance arm sweep during mid-air re-grapple.
                if (chainSweepEnv > 0.005f)
                {
                    float torsoYaw = -26f * rig.AirChainSide * chainSweepEnv * armFreeWeight;
                    RotateBoneInWorldAxis(rig.Spine, rolledUp, torsoYaw * 0.45f);
                    RotateBoneInWorldAxis(rig.Spine1, rolledUp, torsoYaw * 0.55f);
                    RotateBoneInWorldAxis(rig.Head, rolledUp, -torsoYaw * 0.70f);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledRight, 34f * chainSweepEnv * armFreeWeight);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledUp, -28f * rig.AirChainSide * chainSweepEnv * armFreeWeight);
                }

                float lThighDeg = (-14f * glide - 24f * descend - 18f * chainTwistEnv + 3.2f * flutterA) * flightPoseWeight;
                float rThighDeg = (16f * glide * (1f - descend) - 18f * descend + 14f * chainTwistEnv - 3.2f * flutterA) * flightPoseWeight;
                float lCalfDeg = (18f * glide + 30f * descend + 24f * chainTwistEnv + 2.8f * flutterB) * flightPoseWeight;
                float rCalfDeg = (12f * glide + 26f * descend + 14f * chainTwistEnv - 2.8f * flutterB) * flightPoseWeight;

                RotateBoneInWorldAxis(rig.LThigh, rolledRight, lThighDeg);
                RotateBoneInWorldAxis(rig.RThigh, rolledRight, rThighDeg);
                RotateBoneInWorldAxis(rig.LCalf, rolledRight, lCalfDeg);
                RotateBoneInWorldAxis(rig.RCalf, rolledRight, rCalfDeg);

                // Subtle living shoulder/counterbalance breath even during Pulling (before Gliding kicks in).
                float pullWeight = (1f - glide) * flightPoseWeight * armFreeWeight;
                if (pullWeight > 0.01f)
                {
                    RotateBoneInWorldAxis(rig.Spine1, rolledRight, (-5.5f + 1.8f * flutterA) * pullWeight);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledRight, (-9f + 3.2f * flutterB) * pullWeight * (1f - rig.AirQTowArmBlend));
                }

                if (glide > 0.01f)
                {
                    float gArm = glide * armFreeWeight;
                    RotateBoneInWorldAxis(rig.Spine1, rolledRight, 8f * descend * armFreeWeight);
                    RotateBoneInWorldAxis(rig.LUpperArm, rolledRight, (-14f * gArm + 2.5f * flutterB * armFreeWeight) * (1f - rig.AirQTowArmBlend));
                    RotateBoneInWorldAxis(rig.LUpperArm, rUp, -hv.BankAngle * 0.45f * gArm * (1f - rig.AirQTowArmBlend));
                    RotateBoneInWorldAxis(rig.RUpperArm, rolledRight, 18f * gArm * (1f - rig.ArmAimWeight));
                    if (rig.RForearm != null && rig.RHand != null && rig.RUpperArm != null && gArm > 0.01f)
                    {
                        Vector3 armDir = (rig.RHand.position - rig.RUpperArm.position).normalized;
                        Vector3 hinge = Vector3.Cross(armDir, rUp);
                        if (hinge.sqrMagnitude < 1e-4f) hinge = rolledRight;
                        else hinge.Normalize();
                        RotateBoneInWorldAxis(rig.RForearm, hinge, -24f * gArm * (1f - rig.ArmAimWeight));
                    }
                }
            }
            else if (w != null && w.IsAirComboTossing)
            {
                // Coiled mid-air pounce crouch right after launching the victim skyward, before the 4 blink slashes.
                Vector3 coilRight = bodyTiltQ * rRight;
                RotateBoneInWorldAxis(rig.Spine1, coilRight, -12f);
                RotateBoneInWorldAxis(rig.Head, coilRight, -10f);
                RotateBoneInWorldAxis(rig.LThigh, coilRight, -20f);
                RotateBoneInWorldAxis(rig.LCalf, coilRight, 28f);
                RotateBoneInWorldAxis(rig.RThigh, coilRight, -14f);
                RotateBoneInWorldAxis(rig.RCalf, coilRight, 24f);
            }

            // 3b. Seamless Q cable-lance throw blended into W flight / low-anchor W pull (and left-arm Q-tether tow brace!).
            if (airQActive && airQEnv > 0.005f)
                ApplyHeiAirQCastPose(owner, e, rig, w, bodyTiltQ, rFwd, rRight, rUp, inFlight, airQEnv);
            else if (inFlight && w != null && w.IsTowing && !w.TowSpinActive && rig.AirQTowArmBlend > 0.005f)
                ApplyHeiAirQTowBracePose(owner, e, rig, w, rRight, rUp, rig.AirQTowArmBlend);

            // 4. Aerodynamic traveling-wave flutter on Hei's trenchcoat tails during flight & crouch-slide.
            if (rig.CoatWind > 0.01f)
            {
                Vector3 coatRight = bodyTiltQ * rRight;
                Vector3 coatUp = bodyTiltQ * rUp;
                float wind = rig.CoatWind;
                float phase = rig.CoatPhase;
                float bankDrag = -totalBank * 0.24f * wind;
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, coatRight, -7.5f * wind + Mathf.Sin(phase * 0.65f) * 3.5f * wind);
                ApplyCoatWave(rig.CoatBackL, coatRight, coatUp, wind, phase, phaseOffset: 0.0f, baseLift: -6.5f, pitchAmp: 9.5f, yawAmp: 5.5f, bankDrag: bankDrag, sideSign: -1f);
                ApplyCoatWave(rig.CoatBackR, coatRight, coatUp, wind, phase, phaseOffset: 1.35f, baseLift: -6.5f, pitchAmp: 9.5f, yawAmp: 5.5f, bankDrag: bankDrag, sideSign: 1f);
                ApplyCoatWave(rig.CoatSideL, coatRight, coatUp, wind, phase, phaseOffset: 2.10f, baseLift: -4.0f, pitchAmp: 7.0f, yawAmp: 4.5f, bankDrag: bankDrag * 0.7f, sideSign: -1f);
                ApplyCoatWave(rig.CoatSideR, coatRight, coatUp, wind, phase, phaseOffset: 3.45f, baseLift: -4.0f, pitchAmp: 7.0f, yawAmp: 4.5f, bankDrag: bankDrag * 0.7f, sideSign: 1f);
            }

            // 5. Align outstretched right arm straight along the 3D steel wire toward AnchorWorld (before cable reads HandBone!).
            if (w != null && w.IsWireAttached && rig.ArmAimWeight > 0.01f && rig.RUpperArm != null && rig.RHand != null)
            {
                Vector3 anchorW = owner.ResolveHeiWAnchorWorld(w, rig.RHand.position);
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

            // 6. Hammer-throw spin pose (both mid-air W and ground Q2) + post-release follow-through whip:
            // sub-tick interpolated at render FPS, cross-faded smoothly out of QPull/cast with zero 1-frame snap,
            // and unwrapped world-quaternion follow-through (+108 deg) with zero +-180 branch-cut flips!
            bool activeSpin = activeSpinNow && rig.Bip01 != null;
            bool followSpin = followSpinNow;
            if (activeSpin)
            {
                float spinStep = Simulation.TickDt * e.CurrentUnit.TimeScaleFor(TimeChannel.Dash);
                float subBack = spinStep * (1f - Mathf.Clamp01(owner.frameInterpT));
                float dur = Mathf.Max(0.05f, w.TowSpinDuration);
                float liveElapsed = Mathf.Clamp(w.TowSpinElapsed - subBack, 0f, dur);
                float u = Mathf.Clamp01(liveElapsed / dur);
                float ease = 0.12f * u + 0.88f * u * u;
                float liveAngle = w.TowSpinStartAngle + w.TowSpinSign * w.TowSpinTotalArc * ease;
                float spinIn = SmoothStep01(u / 0.24f);
                float whipAccel = SmoothStep01((u - 0.62f) / 0.38f);

                // Smoothly cross-fade out the outgoing QPull/cast pose during the first 24% of the spin!
                float pullOutW = rig.QPullExitBlend * (1f - spinIn);
                if (pullOutW > 0.005f && w.TowSpinFromGround)
                {
                    ApplyHeiQPullPose(rig, root.position, rRight, rUp, rFwd, rig.QPullExitGrab, rig.QPullExitElapsed, pullOutW);
                    rig.QPullActiveThisFrame = false; // cable reads final post-spin-yaw, post-IK RHand!
                }

                Vector3 startDir = new Vector3(Mathf.Cos(w.TowSpinStartAngle), 0f, Mathf.Sin(w.TowSpinStartAngle));
                Vector3 spinDir = new Vector3(Mathf.Cos(liveAngle), 0f, Mathf.Sin(liveAngle));
                float startYawDeg = Vector3.SignedAngle(rFwd, startDir, rUp);
                float spinSweepDeg = -(liveAngle - w.TowSpinStartAngle) * Mathf.Rad2Deg;
                float totalYawDeg = startYawDeg * spinIn + spinSweepDeg;

                Vector3 spinSide = Vector3.Cross(rUp, spinDir).normalized;
                RotateBoneInWorldAxis(rig.Bip01, rUp, totalYawDeg);
                float leanDeg = (w.TowSpinFromGround ? -20f : -26f) * spinIn;
                RotateBoneInWorldAxis(rig.Bip01, spinSide, leanDeg);
                float twistDeg = Mathf.Lerp(-22f, 14f, whipAccel) * w.TowSpinSign * spinIn;
                RotateBoneInWorldAxis(rig.Spine1, rUp, twistDeg);
                RotateBoneInWorldAxis(rig.Head, rUp, -twistDeg * 0.55f);

                Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : root.position + rUp * 1.22f;
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 lReach = chest + spinDir * 0.56f - spinSide * (0.06f * w.TowSpinSign) - rUp * 0.04f;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, lReach, -rUp - spinSide * 0.4f, spinIn);
                }
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    Vector3 rReach = chest + spinDir * 0.34f + spinSide * (0.08f * w.TowSpinSign) - rUp * 0.08f;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand, rReach, -rUp + spinSide * 0.4f, spinIn);
                }
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, spinSide, (-22f - 8f * whipAccel) * spinIn);

                if (w.TowSpinFromGround && rig.LFoot != null && rig.RFoot != null)
                {
                    RotateBoneInWorldAxis(rig.LThigh, spinSide, 16f * spinIn);
                    RotateBoneInWorldAxis(rig.LCalf, spinSide, 18f * spinIn);
                    RotateBoneInWorldAxis(rig.RThigh, spinSide, 10f * spinIn);
                    RotateBoneInWorldAxis(rig.RCalf, spinSide, 22f * spinIn);
                    float minFootY = Mathf.Min(rig.LFoot.position.y, rig.RFoot.position.y);
                    float targetFootY = root.position.y + 0.07f;
                    if (minFootY < targetFootY)
                        rig.Bip01.position += rUp * (targetFootY - minFootY);
                }
            }
            else if (followSpin)
            {
                float t = Mathf.Clamp01(rig.TowThrowFollowElapsed / HeiTowThrowFollowDuration);
                float inv = 1f - t;
                float whipProgress = 1f - inv * inv * inv; // rapid whip-through immediately after release
                // Keep full yaw control while sweeping +108 deg onto aimDir, then settle smoothly once aligned (<20 deg)!
                float settleFade = SmoothStep01(1f - Mathf.Clamp01((t - 0.38f) / 0.62f));
                float followAngle = rig.TowThrowEndAngle + rig.TowThrowSign * (1.88f * whipProgress);
                Vector3 followDir = new Vector3(Mathf.Cos(followAngle), 0f, Mathf.Sin(followAngle));
                Vector3 followSide = Vector3.Cross(rUp, followDir).normalized;

                // Branch-cut-free world quaternion rotation (never flips 360 deg across +-180 deg!).
                Quaternion curRootRot = Quaternion.LookRotation(rFwd, rUp);
                Quaternion wantWorldRot = Quaternion.LookRotation(followDir, rUp);
                Quaternion blendedRot = Quaternion.Slerp(curRootRot, wantWorldRot, settleFade);
                Quaternion deltaYawQ = blendedRot * Quaternion.Inverse(curRootRot);
                rig.Bip01.rotation = deltaYawQ * rig.Bip01.rotation;

                // Exact boundary match at whipProgress=0 with activeSpin u=1.0 (zero 1-frame snap on any bone!).
                float followLean = Mathf.Lerp(rig.TowThrowWasGround ? -20f : -26f, 10f, whipProgress) * settleFade;
                RotateBoneInWorldAxis(rig.Bip01, followSide, followLean);
                float followTwist = Mathf.Lerp(14f, 28f, whipProgress) * rig.TowThrowSign * settleFade;
                RotateBoneInWorldAxis(rig.Spine1, rUp, followTwist);
                RotateBoneInWorldAxis(rig.Head, rUp, -followTwist * 0.55f);

                Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : root.position + rUp * 1.22f;
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 lStart = chest + followDir * 0.56f - followSide * (0.06f * rig.TowThrowSign) - rUp * 0.04f;
                    Vector3 lEnd = chest + followDir * 0.62f + rUp * 0.14f;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand,
                        Vector3.Lerp(lStart, lEnd, whipProgress), -rUp - followSide * (0.4f * (1f - whipProgress)), settleFade);
                }
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    Vector3 rStart = chest + followDir * 0.34f + followSide * (0.08f * rig.TowThrowSign) - rUp * 0.08f;
                    Vector3 rEnd = chest + followDir * 0.24f + followSide * (0.30f * rig.TowThrowSign) - rUp * 0.10f;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand,
                        Vector3.Lerp(rStart, rEnd, whipProgress), -rUp + followSide * 0.4f, settleFade);
                }
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, followSide, -30f * settleFade);

                if (rig.TowThrowWasGround && rig.LFoot != null && rig.RFoot != null)
                {
                    float legKeep = (1f - whipProgress) * settleFade;
                    RotateBoneInWorldAxis(rig.LThigh, followSide, 16f * legKeep);
                    RotateBoneInWorldAxis(rig.LCalf, followSide, 18f * legKeep);
                    RotateBoneInWorldAxis(rig.RThigh, followSide, 10f * legKeep);
                    RotateBoneInWorldAxis(rig.RCalf, followSide, 22f * legKeep);
                    float minFootY = Mathf.Min(rig.LFoot.position.y, rig.RFoot.position.y);
                    float targetFootY = root.position.y + 0.07f;
                    if (minFootY < targetFootY)
                        rig.Bip01.position += rUp * ((targetFootY - minFootY) * settleFade);
                }
            }

            // 7. Red 1 airborne W -> R suspended cast & 4+ ground shadow-infiltration sink pose.
            ApplyHeiShadowEnterPose(rig, e.CurrentUnit, rRight, rUp);

            // 8. Yellow 3 airborne W + T charged-palm slam pose (mid-air cock-back -> plunging fist -> palm slammed into ground!).
            ApplyHeiAirTDropPose(rig, hv, e.CurrentUnit, w, root, rFwd, rRight, rUp);
        }

        static void ApplyHeiAirTDropPose(
            HeiPoseRig rig, HeiLoadoutView hv, Unit unit, HeiW w, Transform root, Vector3 rFwd, Vector3 rRight, Vector3 rUp)
        {
            if (rig == null || unit == null || !unit.IsAlive || root == null) return;

            if (w != null && w.IsAirTDropWindup)
            {
                float u = 1f - Mathf.Clamp01(w.AirTDropWindupRemaining / Mathf.Max(0.02f, HeiTalents.AirTDropWindupDuration));
                float weight = SmoothStep01(u / 0.45f);
                RotateBoneInWorldAxis(rig.Spine1, rRight, -18f * weight);
                RotateBoneInWorldAxis(rig.Spine1, rUp, 26f * weight);
                RotateBoneInWorldAxis(rig.Head, rUp, -18f * weight);
                RotateBoneInWorldAxis(rig.Head, rRight, 14f * weight);

                Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : root.position + rUp * 1.22f;
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    Vector3 cockTarget = chest + rUp * 0.62f + rRight * 0.30f - rFwd * 0.20f;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand,
                        cockTarget, rRight * 0.7f - rFwd * 0.5f + rUp * 0.2f, weight);
                }
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 braceTarget = chest + rFwd * 0.36f - rRight * 0.34f - rUp * 0.16f;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand,
                        braceTarget, -rRight * 0.6f - rUp * 0.5f, weight * 0.85f);
                }
                return;
            }

            if (w != null && w.IsAirTDropPlunging)
            {
                RotateBoneInWorldAxis(rig.Spine1, rRight, 20f);
                RotateBoneInWorldAxis(rig.Spine1, rUp, -14f);
                Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : root.position + rUp * 1.22f;
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    Vector3 strikeDown = chest + rFwd * 0.38f + rRight * 0.12f - rUp * 0.56f;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand,
                        strikeDown, rRight * 0.65f + rUp * 0.45f - rFwd * 0.3f, 0.96f);
                }
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 trailBack = chest - rFwd * 0.36f - rRight * 0.32f + rUp * 0.32f;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand,
                        trailBack, -rRight * 0.5f + rUp * 0.6f, 0.85f);
                }
                return;
            }

            float slamRem = hv?.TouchRig != null ? hv.TouchRig.AirDropSlamPoseRemaining : 0f;
            if (slamRem > 0.005f)
            {
                const float total = 0.46f;
                float u = Mathf.Clamp01(slamRem / total);
                float weight = SmoothStep01(u / 0.45f);
                RotateBoneInWorldAxis(rig.Spine1, rRight, 26f * weight);
                RotateBoneInWorldAxis(rig.Spine1, rUp, -16f * weight);
                RotateBoneInWorldAxis(rig.Head, rRight, -18f * weight);
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, rRight, -28f * weight);

                Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : root.position + rUp * 1.05f;
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    // Drive Hei's bare electrified right palm straight into the asphalt right in front of him!
                    Vector3 palmGround = root.position + rFwd * 0.44f + rRight * 0.15f + rUp * 0.08f;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand,
                        palmGround, rRight * 0.55f + rUp * 0.70f - rFwd * 0.25f, weight);
                }
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 balanceBack = chest - rFwd * 0.38f - rRight * 0.38f + rUp * 0.16f;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand,
                        balanceBack, -rRight * 0.6f + rUp * 0.5f, weight * 0.85f);
                }
            }
        }

        static Vector3 ResolveHeiAirQAim3D(UnitViews owner, Entry e, HeiPoseRig rig, Vector3 shoulderPos, Vector3 flatAim, Vector3 rUp, bool inFlight)
        {
            var world = owner?.boundClient?.World;
            var unit = e?.CurrentUnit;
            var q = HeiQ.Of(unit);
            if (world != null && unit != null && q != null)
            {
                int qIdx = IndexOfAbility(unit, q);
                if (qIdx >= 0)
                {
                    var projs = world.Projectiles;
                    for (int i = projs.Count - 1; i >= 0; i--)
                    {
                        var p = projs[i];
                        if (p.SourceId != unit.Id || p.AbilityIndex != qIdx) continue;
                        bool ownProj = owner.boundClient != null && IsLocalOwned(world, unit, owner.boundClient.OwnUnitId);
                        var simPos = owner.SampleTrackedProjectileSimPos(p, world, owner.frameInterpT, ownProj, out _, out _);
                        Vector3 groundTip = WorldScale.ToWorld(simPos) + Vector3.up * 1.05f;
                        Vector3 tipWorld = groundTip;
                        if (shoulderPos.y > groundTip.y + 0.35f)
                            tipWorld.y = Mathf.Lerp(shoulderPos.y, groundTip.y,
                                Mathf.Clamp01(p.Traveled / Mathf.Min(360f, Mathf.Max(140f, q.Range * 0.35f))));
                        Vector3 delta = tipWorld - shoulderPos;
                        if (delta.sqrMagnitude > 0.04f)
                        {
                            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                            float horiz = flat.magnitude;
                            if (horiz > 0.05f)
                            {
                                float pitch = Mathf.Clamp(Mathf.Atan2(delta.y, horiz), -45f * Mathf.Deg2Rad, 22f * Mathf.Deg2Rad);
                                return (flat / horiz) * Mathf.Cos(pitch) + rUp * Mathf.Sin(pitch);
                            }
                        }
                        break;
                    }
                }
            }
            float fallbackPitch = inFlight && world != null && unit != null
                ? -Mathf.Clamp(world.UnitHeight(unit) * 0.055f, 8f, 30f) * Mathf.Deg2Rad
                : 0f;
            return (flatAim * Mathf.Cos(fallbackPitch) + rUp * Mathf.Sin(fallbackPitch)).normalized;
        }

        static void ApplyHeiAirQCastPose(
            UnitViews owner, Entry e, HeiPoseRig rig, HeiW w, Quaternion bodyTiltQ,
            Vector3 rFwd, Vector3 rRight, Vector3 rUp, bool inFlight, float env)
        {
            Vector3 rolledRight = bodyTiltQ * rRight;
            Vector3 rolledUp = bodyTiltQ * rUp;

            Vector3 flatAim = rig.AirQAimDir;
            flatAim.y = 0f;
            if (flatAim.sqrMagnitude < 1e-4f) flatAim = rFwd;
            else flatAim.Normalize();
            Vector3 aimRight = Vector3.Cross(rUp, flatAim).normalized;

            bool useLeft = rig.AirQUsesLeftHand;
            float sideSign = useLeft ? -1f : 1f;
            float whipU = SmoothStep01((rig.AirQCastElapsed - 0.035f) / 0.090f);

            // Dynamic athletic leg scissor impulse during aerial flight (skipped on low-anchor ground crouch-slide!).
            if (inFlight)
            {
                RotateBoneInWorldAxis(rig.LThigh, rolledRight, (-14f - 10f * sideSign) * env);
                RotateBoneInWorldAxis(rig.LCalf, rolledRight, 20f * env);
                RotateBoneInWorldAxis(rig.RThigh, rolledRight, (8f + 10f * sideSign) * env);
                RotateBoneInWorldAxis(rig.RCalf, rolledRight, 16f * env);
            }

            // Upper torso lift & fierce coil-to-whip twist toward the Q shot (tighter yaw cap when right arm stays on W wire!).
            float yawDeg = Vector3.SignedAngle(rFwd, flatAim, rUp);
            float maxBaseYaw = useLeft ? 62f : 80f;
            float maxTotalYaw = useLeft ? 70f : 92f;
            float coilYaw = sideSign * Mathf.Lerp(24f, -18f, whipU);
            float torsoYaw = Mathf.Clamp(Mathf.Clamp(yawDeg, -maxBaseYaw, maxBaseYaw) + coilYaw, -maxTotalYaw, maxTotalYaw) * env;
            float torsoLift = (inFlight ? (-16f + 4f * whipU) : (-8f + 3f * whipU)) * env;
            RotateBoneInWorldAxis(rig.Spine1, rolledRight, torsoLift);
            RotateBoneInWorldAxis(rig.Spine1, rolledUp, torsoYaw);
            RotateBoneInWorldAxis(rig.Head, rolledUp, Mathf.Clamp(yawDeg - torsoYaw, -55f, 55f) * env);
            RotateBoneInWorldAxis(rig.Head, rolledRight, -torsoLift * 0.55f + (inFlight ? 10f : 4f) * env);

            if (useLeft)
            {
                // W grapple wire occupies Right arm (aligned in Step 5 right after); Left arm whips out the Q cable lance!
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 lSh = rig.LUpperArm.position;
                    Vector3 aim3D = ResolveHeiAirQAim3D(owner, e, rig, lSh, flatAim, rUp, inFlight);
                    Vector3 lCoil = lSh - aimRight * 0.20f - flatAim * 0.22f + rUp * 0.24f;
                    Vector3 lExtend = lSh + aim3D * 0.78f;
                    Vector3 lTarget = Vector3.Lerp(lCoil, lExtend, whipU);
                    Vector3 lPoleStart = (-aimRight * 0.65f + rUp * 0.50f - flatAim * 0.25f).normalized;
                    Vector3 lPoleEnd = (-aimRight * 0.72f - rUp * 0.45f - flatAim * 0.20f).normalized;
                    Vector3 lPole = Vector3.Slerp(lPoleStart, lPoleEnd, whipU).normalized;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, lTarget, lPole, env);
                }
            }
            else
            {
                // Free mid-air W glide: iconic spell_1-style Right-arm Q lance throw + swept-back Left-arm counterbalance!
                if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
                {
                    Vector3 rSh = rig.RUpperArm.position;
                    Vector3 aim3D = ResolveHeiAirQAim3D(owner, e, rig, rSh, flatAim, rUp, inFlight);
                    Vector3 rCoil = rSh + aimRight * 0.22f - flatAim * 0.26f + rUp * 0.26f;
                    Vector3 rExtend = rSh + aim3D * 0.80f;
                    Vector3 rTarget = Vector3.Lerp(rCoil, rExtend, whipU);
                    Vector3 rPoleStart = (aimRight * 0.65f + rUp * 0.50f - flatAim * 0.25f).normalized;
                    Vector3 rPoleEnd = (aimRight * 0.76f - rUp * 0.35f - flatAim * 0.20f).normalized;
                    Vector3 rPole = Vector3.Slerp(rPoleStart, rPoleEnd, whipU).normalized;
                    SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand, rTarget, rPole, env);
                }
                if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
                {
                    Vector3 lSh = rig.LUpperArm.position;
                    Vector3 lBal = lSh - flatAim * 0.38f - aimRight * 0.34f + rUp * 0.16f;
                    Vector3 lPole = (-aimRight * 0.70f + rUp * 0.35f - flatAim * 0.30f).normalized;
                    SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, lBal, lPole, env * 0.88f);
                }
            }
        }

        static void ApplyHeiAirQTowBracePose(
            UnitViews owner, Entry e, HeiPoseRig rig, HeiW w, Vector3 rRight, Vector3 rUp, float weight)
        {
            if (rig.LUpperArm == null || rig.LForearm == null || rig.LHand == null || weight <= 0.005f) return;
            Vector3 towedWorld = default;
            bool hasTarget = false;
            if (w.TowTargetId >= 0)
            {
                var victimEntry = owner?.FindUnitEntryById(w.TowTargetId);
                if (victimEntry?.Transform != null)
                {
                    towedWorld = victimEntry.Transform.position + Vector3.up * HeiQTargetChestY;
                    hasTarget = true;
                }
            }
            else if (w.TowPropId >= 0 && owner?.mapPropViews != null
                && owner.mapPropViews.TryGetPropVisual(w.TowPropId, out _, out var propBounds, out _, out _))
            {
                towedWorld = propBounds.center;
                hasTarget = true;
            }
            if (!hasTarget) return;

            Vector3 lSh = rig.LUpperArm.position;
            Vector3 delta = towedWorld - lSh;
            if (delta.sqrMagnitude < 0.04f) return;
            Vector3 dir = delta.normalized;
            Vector3 towTarget = lSh + dir * 0.68f;
            Vector3 towPole = (-rRight * 0.65f - rUp * 0.60f).normalized;
            SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, towTarget, towPole, weight * 0.88f);
        }

        static void ApplyCoatWave(
            Transform[] chain, Vector3 rightAxis, Vector3 upAxis, float wind, float phase,
            float phaseOffset, float baseLift, float pitchAmp, float yawAmp, float bankDrag, float sideSign)
        {
            if (chain == null) return;
            for (int i = 0; i < chain.Length; i++)
            {
                var bone = chain[i];
                if (bone == null) continue;
                float segGain = 0.75f + i * 0.55f;
                float segPhase = phase - i * 1.15f + phaseOffset;
                float pitch = (baseLift + Mathf.Sin(segPhase) * pitchAmp) * wind * segGain;
                float yaw = (bankDrag + sideSign * (2.5f * wind + Mathf.Cos(segPhase * 0.85f) * yawAmp * wind)) * segGain;
                RotateBoneInWorldAxis(bone, rightAxis, pitch);
                RotateBoneInWorldAxis(bone, upAxis, yaw);
            }
        }

        static void ApplyHeiQPullPose(HeiPoseRig rig, Vector3 rootPos, Vector3 rRight, Vector3 rUp, Vector3 rFwd,
            float grabBlendIn, float pullElapsedIn, float weightScale)
        {
            float grabW = SmoothStep01(grabBlendIn);
            float yankW = 0f;
            float heave2 = 0f;
            float strainTremor = 0f;
            float totalW = 0f;
            if (pullElapsedIn < HeiQPullDuration)
            {
                float t = pullElapsedIn;
                if (t < 0.12f)
                {
                    float u = SmoothStep01(t / 0.12f);
                    grabW = 1f - u;
                    yankW = u;
                    totalW = 1f;
                }
                else if (t < 0.38f)
                {
                    yankW = 1f;
                    totalW = 1f;
                    float h = Mathf.Clamp01((t - 0.14f) / 0.24f);
                    heave2 = Mathf.Sin(h * Mathf.PI);
                    strainTremor = Mathf.Sin(t * 60f) * (1f - h * 0.45f);
                }
                else
                {
                    float fade = 1f - SmoothStep01((t - 0.38f) / (HeiQPullDuration - 0.38f));
                    yankW = fade;
                    totalW = fade;
                }
            }
            else
            {
                totalW = grabW;
            }
            grabW *= weightScale;
            yankW *= weightScale;
            totalW *= weightScale;
            if (totalW <= 0.005f) return;

            float g = grabW;
            float y = yankW;
            float h2 = heave2;

            // 1. Shift hips slightly back behind the planted front heel and turn body semi-sideways (left shoulder forward along rope).
            float pelvisLean = 8f * g - (12f + 3f * h2) * y;
            float pelvisYaw = 14f * g + (24f + 4f * h2) * y;
            if (rig.Bip01 != null)
            {
                float shiftBack = 0.02f * g + (0.14f + 0.04f * h2) * y;
                rig.Bip01.position -= rFwd * shiftBack;
                RotateBoneInWorldAxis(rig.Bip01, rRight, pelvisLean);
                RotateBoneInWorldAxis(rig.Bip01, rUp, pelvisYaw);
            }

            // 2. Deep tug-of-war upper-torso counterweight lean-back (Spine1 is above thighs so legs stay planted!).
            float torsoLeanBack = 14f * g - (26f + 6f * h2) * y + strainTremor * 0.9f * y;
            RotateBoneInWorldAxis(rig.Spine1, rRight, torsoLeanBack);
            RotateBoneInWorldAxis(rig.Spine1, rUp, -6f * g + (14f + 4f * h2) * y);

            // Keep head level and eyes locked fiercely forward onto the incoming target/car.
            RotateBoneInWorldAxis(rig.Head, rUp, -8f * g - (34f + 6f * h2) * y);
            RotateBoneInWorldAxis(rig.Head, rRight, -18f * g + (34f + 7f * h2) * y);

            // Load clavicles backward during the heave.
            RotateBoneInWorldAxis(rig.RClavicle, rUp, (12f + 5f * h2) * y);
            RotateBoneInWorldAxis(rig.LClavicle, rUp, -6f * g + 6f * y);

            // 3. Grounded tug-of-war stance (both boots stay planted flush on the asphalt ~60 cm apart!):
            // - Left leg: stiff front strut thrust forward, knee nearly straight, heel digging in.
            // - Right leg: bent rear squat (thigh slightly forward, calf angled back-down) anchoring the low center of mass.
            RotateBoneInWorldAxis(rig.LThigh, rRight, -pelvisLean - 24f * g - (28f + 3f * h2) * y);
            RotateBoneInWorldAxis(rig.LThigh, rUp, -14f * totalW);
            RotateBoneInWorldAxis(rig.LCalf, rRight, 14f * g + 10f * y);
            RotateBoneInWorldAxis(rig.LFoot, rRight, -8f * g - 8f * y);

            RotateBoneInWorldAxis(rig.RThigh, rRight, -pelvisLean - 12f * g - (14f - 2f * h2) * y);
            RotateBoneInWorldAxis(rig.RThigh, rUp, 12f * totalW);
            RotateBoneInWorldAxis(rig.RCalf, rRight, 32f * g + (38f + 4f * h2) * y);
            RotateBoneInWorldAxis(rig.RFoot, rRight, -18f * g - 22f * y);

            // Auto-ground Bip01 vertically so the lowest planted boot sits flush on the asphalt.
            if (rig.Bip01 != null && rig.LFoot != null && rig.RFoot != null)
            {
                float lowestFootY = Mathf.Min(rig.LFoot.position.y, rig.RFoot.position.y);
                float targetFootY = rootPos.y + 0.125f;
                rig.Bip01.position += rUp * ((targetFootY - lowestFootY) * totalW);
            }

            // 4. Analytical 2-bone arm IK anchored relative to live Spine1 chest position so BOTH fists stay well inside
            // reachable bent-elbow range and sit hand-over-hand on the exact same straight rope axis outside the coat!
            float armBlend = Mathf.Clamp01(g + y);
            float mix = armBlend > 1e-4f ? y / armBlend : 0f;
            float heaveSlide = 0.06f * h2 + strainTremor * 0.010f;
            Vector3 chest = rig.Spine1 != null ? rig.Spine1.position : rootPos + rUp * 1.22f;

            Vector3 leftGrabPos = chest + rFwd * 0.46f + rRight * 0.12f - rUp * 0.06f;
            Vector3 leftYankPos = chest + rFwd * (0.34f - heaveSlide) + rRight * 0.17f - rUp * 0.14f;
            Vector3 rightGrabPos = chest + rFwd * 0.22f + rRight * 0.16f - rUp * 0.10f;
            Vector3 rightYankPos = chest + rFwd * (0.04f - heaveSlide) + rRight * 0.23f - rUp * 0.20f;

            Vector3 leftTarget = Vector3.Lerp(leftGrabPos, leftYankPos, mix);
            Vector3 rightTarget = Vector3.Lerp(rightGrabPos, rightYankPos, mix);

            Vector3 leftPole = (-rUp * 0.72f - rRight * 0.64f - rFwd * 0.18f).normalized;
            Vector3 rightPole = (-rUp * 0.56f + rRight * 0.72f - rFwd * 0.40f).normalized;

            SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, leftTarget, leftPole, armBlend);
            SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand, rightTarget, rightPole, armBlend);

            // 5. Whip trenchcoat tails backward from the violent haul impulse.
            float coatWhip = y * (0.85f + 0.35f * h2);
            if (coatWhip > 0.02f)
            {
                if (rig.CoatBackRoot != null)
                    RotateBoneInWorldAxis(rig.CoatBackRoot, rRight, -16f * coatWhip);
                ApplyCoatWave(rig.CoatBackL, rRight, rUp, coatWhip, rig.QPullElapsed * 14f, 0f, -8f, 7f, 4f, -4f, -1f);
                ApplyCoatWave(rig.CoatBackR, rRight, rUp, coatWhip, rig.QPullElapsed * 14f, 1.2f, -8f, 7f, 4f, -4f, 1f);
            }

            if (rig.RHand != null && rig.LHand != null)
            {
                rig.QPullActiveThisFrame = true;
                rig.QPullCableRearWorld = rig.RHand.position;
                rig.QPullCableFrontWorld = rig.LHand.position;
            }
        }

        static void SolveHeiTwoBoneArmIK(
            Transform upper, Transform fore, Transform foreTwist, Transform hand,
            Vector3 targetWorld, Vector3 elbowPoleDir, float weight)
        {
            if (upper == null || fore == null || hand == null || weight <= 0.005f) return;
            Vector3 s = upper.position;
            Vector3 e0 = fore.position;
            Vector3 h0 = hand.position;
            float l1 = Vector3.Distance(s, e0);
            float l2 = Vector3.Distance(e0, h0);
            if (l1 < 1e-4f || l2 < 1e-4f) return;

            Vector3 toTarget = targetWorld - s;
            float d = toTarget.magnitude;
            if (d < 1e-4f) return;
            Vector3 dir = toTarget / d;

            float minD = Mathf.Abs(l1 - l2) + 0.02f;
            float maxD = (l1 + l2) * 0.990f;
            float clampedD = Mathf.Clamp(d, minD, maxD);

            float cosA = Mathf.Clamp((l1 * l1 + clampedD * clampedD - l2 * l2) / (2f * l1 * clampedD), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

            Vector3 bendAxis = elbowPoleDir - dir * Vector3.Dot(elbowPoleDir, dir);
            if (bendAxis.sqrMagnitude < 1e-5f) bendAxis = Vector3.Cross(dir, Vector3.up);
            if (bendAxis.sqrMagnitude < 1e-5f) bendAxis = Vector3.down;
            else bendAxis.Normalize();

            Vector3 desiredElbow = s + (dir * cosA + bendAxis * sinA) * l1;
            AimHeiLimbBone(upper, fore, desiredElbow - s, weight);

            // Mirror forearm rotation onto sibling ForeTwist so the skinned wrist/glove follows Bip01 Hand 1:1!
            Vector3 curFore = hand.position - fore.position;
            Vector3 wantFore = targetWorld - desiredElbow;
            if (curFore.sqrMagnitude > 1e-5f && wantFore.sqrMagnitude > 1e-5f)
            {
                Quaternion delta = Quaternion.FromToRotation(curFore.normalized, wantFore.normalized);
                Quaternion applied = Quaternion.Slerp(Quaternion.identity, delta, Mathf.Clamp01(weight));
                fore.rotation = applied * fore.rotation;
                if (foreTwist != null) foreTwist.rotation = applied * foreTwist.rotation;
            }
        }

        static void AimHeiLimbBone(Transform fromBone, Transform toBone, Vector3 desiredWorldDir, float weight)
        {
            if (fromBone == null || toBone == null || weight <= 0.005f) return;
            Vector3 cur = toBone.position - fromBone.position;
            if (cur.sqrMagnitude < 1e-5f || desiredWorldDir.sqrMagnitude < 1e-5f) return;
            Quaternion delta = Quaternion.FromToRotation(cur.normalized, desiredWorldDir.normalized);
            fromBone.rotation = Quaternion.Slerp(Quaternion.identity, delta, Mathf.Clamp01(weight)) * fromBone.rotation;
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

        static bool TryStepHeiNearGroundLanding(Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, HeiW w)
        {
            if (w.State == HeiGrappleState.AirSlash)
            {
                if (hv.PoseRig != null)
                {
                    hv.PoseRig.TakeoffBlend = 1f;
                    hv.PoseRig.CrouchSliding = false;
                }
                return true;
            }
            if (w.IsAirComboTossing)
            {
                if (hv.PoseRig != null)
                {
                    hv.PoseRig.TakeoffBlend = 1f;
                    hv.PoseRig.CrouchSliding = true;
                }
                if (e.Clip != "spell_4" && e.Animation != null && e.Animation["spell_4"] is AnimationState tossSt)
                {
                    if (!tossSt.enabled) tossSt.weight = 0f;
                    e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.03f, unit.TimeScale));
                    tossSt.time = 0f;
                    tossSt.speed = 1.8f * unit.TimeScale;
                    e.Bodygroups?.ApplyAt(tossSt.clip, 0f);
                    e.Clip = "spell_4";
                }
                return true;
            }
            if (!w.IsDiving && w.DaggerDiveActive) return false;
            if (w.IsAirTDropWindup) return false;
            float aboveGround = drawnWorld != null ? drawnWorld.UnitHeight(unit) : 0f;
            bool airSlam = w.State == HeiGrappleState.AirSlamDive;
            bool descending = w.State == HeiGrappleState.Diving || airSlam
                || (w.State == HeiGrappleState.Gliding && w.VelZ <= -40f);
            bool nearGround = airSlam || (descending && aboveGround <= (w.IsDiving ? 300f : 165f));
            if (!nearGround || e.Animation == null || !(e.Animation["spell_4"] is AnimationState landPre))
                return false;

            if (hv.PoseRig != null)
            {
                hv.PoseRig.TakeoffBlend = 1f;
                hv.PoseRig.CrouchSliding = true;
            }
            if (e.Clip != "spell_4")
            {
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                if (!landPre.enabled) landPre.weight = 0f;
                e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade((w.IsDiving || airSlam) ? 0.04f : 0.09f, unit.TimeScale));
                landPre.time = HeiWLandCrouchStart;
                e.Bodygroups?.ApplyAt(landPre.clip, HeiWLandCrouchStart);
                e.Clip = "spell_4";
            }
            if (landPre.time < HeiWLandCrouchStart) landPre.time = HeiWLandCrouchStart;
            else if (landPre.time > HeiWLandCrouchHold) landPre.time = HeiWLandCrouchHold;
            landPre.speed = landPre.time < HeiWLandCrouchHold ? 1.25f * unit.TimeScale : 0f;
            return true;
        }

        static void PlayHeiSlamLandingAnim(Entry e, Unit unit, float actionRemaining)
        {
            if (e?.Animation == null || !(e.Animation["spell_4"] is AnimationState slamSt)) return;
            bool alreadyInLanding = e.Clip == "spell_4" && slamSt.enabled && slamSt.time >= HeiWLandCrouchStart;
            if (!alreadyInLanding)
            {
                if (!slamSt.enabled) slamSt.weight = 0f;
                e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.05f, unit.TimeScale));
                slamSt.time = HeiWLandCrouchStart;
                e.Bodygroups?.ApplyAt(slamSt.clip, HeiWLandCrouchStart);
                e.Clip = "spell_4";
            }
            slamSt.speed = 1.25f * unit.TimeScale;
            e.ActionRemaining = actionRemaining;
            e.PlayOutRate = -1f;
        }

        static void StepHeiCrouchSlideAnim(Entry e, HeiLoadoutView hv, Unit unit)
        {
            if (e?.Animation == null || !(e.Animation["spell_4"] is AnimationState cst)) return;
            if (hv.PoseRig == null || !hv.PoseRig.CrouchSliding || e.Clip != "spell_4")
            {
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                if (!cst.enabled) cst.weight = 0f;
                e.Animation.CrossFade("spell_4", ViewClock.ScaledCrossFade(0.15f, unit.TimeScale));
                cst.time = HeiWLandCrouchStart;
                cst.speed = 0.85f * unit.TimeScale;
                e.Bodygroups?.ApplyAt(cst.clip, HeiWLandCrouchStart);
                e.Clip = "spell_4";
            }
            if (cst.time < HeiWLandCrouchStart) cst.time = HeiWLandCrouchStart;
            else if (cst.time > HeiWLandCrouchHold) cst.time = HeiWLandCrouchHold;
            cst.speed = cst.time < HeiWLandCrouchHold ? 0.85f * unit.TimeScale : 0f;
        }
    }
}
