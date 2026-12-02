using System;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal enum VespaHarpoonPoseMode : byte
        {
            None = 0,
            Recall = 1,
            Catch = 2,
        }

        internal const float VespaHarpoonCatchDuration = 0.74f;
        internal const float VespaHarpoonClenchTriggerT = 0.38f;
        const int VespaHarpoonHandMoteCount = 6;

        /// <summary>
        /// Continuous pose parameters for Vespa R2 (<see cref="VespaTReturn"/>) Harpoon Recall, Catch,
        /// Impact Recoil, and Recovery-to-Idle animation. Sampled via monotone cubic Hermite (PCHIP)
        /// splines across 7 Recall + 6 Catch/Recovery keyposes.
        /// </summary>
        internal struct VespaHarpoonPose
        {
            public float Time;
            public float ArmLWeight;
            public float ArmRWeight;

            // Additive root-space Euler offsets (x = pitch, y = yaw, z = roll).
            public Vector3 HipsEuler, SpineEuler, ChestEuler, HeadEuler;
            public Vector2 NeckEuler, ShoulderLEuler, ShoulderREuler;

            // Left arm aim directions in root space + wrist twist (x = yaw, y = roll) + finger curl.
            public Vector3 UpperArmLDir, LowerArmLDir, HandLDir;
            public Vector2 HandLEuler;
            public float FingerOpen;

            // Right arm counter-balance aim directions in root space.
            public Vector3 UpperArmRDir, LowerArmRDir;

            // Subtle grounded leg brace (x = upper leg pitch, y = knee bend).
            public Vector2 LegLBend, LegRBend;

            // Harpoon hand-grip blend (1 = locked in HandL, 0 = clip-stowed on back) + recoil/stow tilt (x = pitch, y = yaw).
            public float HarpoonHandWeight;
            public Vector2 HarpoonEuler;

            public float CoatFlare, CoatSweepRoll;

            public static readonly VespaHarpoonPose Neutral = new VespaHarpoonPose
            {
                Time = 0f,
                ArmLWeight = 0f,
                ArmRWeight = 0f,
                UpperArmLDir = new Vector3(-0.34f, -0.88f, 0.32f).normalized,
                LowerArmLDir = new Vector3(-0.24f, -0.78f, 0.58f).normalized,
                HandLDir = new Vector3(-0.20f, -0.70f, 0.68f).normalized,
                UpperArmRDir = new Vector3(0.32f, -0.89f, 0.32f).normalized,
                LowerArmRDir = new Vector3(0.24f, -0.80f, 0.55f).normalized,
            };

            public static VespaHarpoonPose Lerp(in VespaHarpoonPose a, in VespaHarpoonPose b, float t)
            {
                float s = Mathf.Clamp01(t);
                return new VespaHarpoonPose
                {
                    Time = Mathf.Lerp(a.Time, b.Time, s),
                    ArmLWeight = Mathf.Lerp(a.ArmLWeight, b.ArmLWeight, s),
                    ArmRWeight = Mathf.Lerp(a.ArmRWeight, b.ArmRWeight, s),
                    HipsEuler = Vector3.Lerp(a.HipsEuler, b.HipsEuler, s),
                    SpineEuler = Vector3.Lerp(a.SpineEuler, b.SpineEuler, s),
                    ChestEuler = Vector3.Lerp(a.ChestEuler, b.ChestEuler, s),
                    NeckEuler = Vector2.Lerp(a.NeckEuler, b.NeckEuler, s),
                    HeadEuler = Vector3.Lerp(a.HeadEuler, b.HeadEuler, s),
                    ShoulderLEuler = Vector2.Lerp(a.ShoulderLEuler, b.ShoulderLEuler, s),
                    ShoulderREuler = Vector2.Lerp(a.ShoulderREuler, b.ShoulderREuler, s),
                    UpperArmLDir = SafeSlerpDir(a.UpperArmLDir, b.UpperArmLDir, s),
                    LowerArmLDir = SafeSlerpDir(a.LowerArmLDir, b.LowerArmLDir, s),
                    HandLDir = SafeSlerpDir(a.HandLDir, b.HandLDir, s),
                    HandLEuler = Vector2.Lerp(a.HandLEuler, b.HandLEuler, s),
                    FingerOpen = Mathf.Lerp(a.FingerOpen, b.FingerOpen, s),
                    UpperArmRDir = SafeSlerpDir(a.UpperArmRDir, b.UpperArmRDir, s),
                    LowerArmRDir = SafeSlerpDir(a.LowerArmRDir, b.LowerArmRDir, s),
                    LegLBend = Vector2.Lerp(a.LegLBend, b.LegLBend, s),
                    LegRBend = Vector2.Lerp(a.LegRBend, b.LegRBend, s),
                    HarpoonHandWeight = Mathf.Lerp(a.HarpoonHandWeight, b.HarpoonHandWeight, s),
                    HarpoonEuler = Vector2.Lerp(a.HarpoonEuler, b.HarpoonEuler, s),
                    CoatFlare = Mathf.Lerp(a.CoatFlare, b.CoatFlare, s),
                    CoatSweepRoll = Mathf.Lerp(a.CoatSweepRoll, b.CoatSweepRoll, s),
                };
            }
        }

        // 7 Recall keyposes: Neutral -> Elbow-lead Lift -> Open Palm beside face -> Sharp Fist Clench yank ->
        // Wide Leftward Arm Sweep (zero torso clipping!) -> Deep Sideways Pivot -> Ready-to-Receive behind back.
        internal static readonly VespaHarpoonPose[] VespaHarpoonRecallKeys =
        {
            // KF 0 (t = 0.00): Neutral launch (seamless entry from base clip).
            VespaHarpoonPose.Neutral,

            // KF 1 (t = 0.14): Transitional lift — upper arm leads forward-left, wrist trails gracefully, fingers spreading.
            new VespaHarpoonPose
            {
                Time = 0.14f, ArmLWeight = 0.58f,
                HipsEuler = new Vector3(0f, -2f, 0f), SpineEuler = new Vector3(0f, -3f, 0f),
                ChestEuler = new Vector3(-1f, -4f, 0f), NeckEuler = new Vector2(0f, 4f), HeadEuler = new Vector3(-1f, 5f, 0f),
                ShoulderLEuler = new Vector2(-3f, -4f),
                UpperArmLDir = new Vector3(-0.56f, -0.44f, 0.70f).normalized,
                LowerArmLDir = new Vector3(-0.34f, 0.24f, 0.91f).normalized,
                HandLDir = new Vector3(-0.26f, 0.38f, 0.89f).normalized,
                HandLEuler = new Vector2(-20f, 6f), FingerOpen = 0.34f,
                CoatFlare = 5f, CoatSweepRoll = 1.5f,
            },

            // KF 2 (t = 0.28): Iconic Pose 1 — Open palm raised clearly in front-left beside face ("Return to me.").
            new VespaHarpoonPose
            {
                Time = 0.28f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -4f, 0f), SpineEuler = new Vector3(-1f, -6f, 0f),
                ChestEuler = new Vector3(-2f, -8f, 0f), NeckEuler = new Vector2(-1f, 7f), HeadEuler = new Vector3(-2f, 10f, 0f),
                ShoulderLEuler = new Vector2(-5f, -6f),
                UpperArmLDir = new Vector3(-0.64f, -0.10f, 0.76f).normalized,
                LowerArmLDir = new Vector3(-0.28f, 0.72f, 0.63f).normalized,
                HandLDir = new Vector3(-0.20f, 0.78f, 0.59f).normalized,
                HandLEuler = new Vector2(-35f, 10f), FingerOpen = 0.62f,
                CoatFlare = 12f, CoatSweepRoll = 3f,
            },

            // KF 3 (t = 0.44): Iconic Pose 2 — Sharp single fist clench trigger yanking the harpoon!
            new VespaHarpoonPose
            {
                Time = 0.44f, ArmLWeight = 1f,
                HipsEuler = new Vector3(1f, -6f, 0f), SpineEuler = new Vector3(1f, -9f, 0f),
                ChestEuler = new Vector3(-3f, -12f, 0f), NeckEuler = new Vector2(-1f, 11f), HeadEuler = new Vector3(-3f, 16f, 0f),
                ShoulderLEuler = new Vector2(-7f, -10f),
                UpperArmLDir = new Vector3(-0.56f, -0.16f, 0.81f).normalized,
                LowerArmLDir = new Vector3(-0.18f, 0.82f, 0.54f).normalized,
                HandLDir = new Vector3(-0.12f, 0.86f, 0.50f).normalized,
                HandLEuler = new Vector2(-24f, 4f), FingerOpen = -0.38f,
                CoatFlare = 20f, CoatSweepRoll = 5f,
            },

            // KF 4 (t = 0.62): Transitional wide leftward sweep — arm uncoils cleanly outside shoulder (-X) as hips turn.
            new VespaHarpoonPose
            {
                Time = 0.62f, ArmLWeight = 1f,
                HipsEuler = new Vector3(1f, -30f, -1.5f), SpineEuler = new Vector3(0f, -7f, -1f),
                ChestEuler = new Vector3(-2f, -6f, 0f), NeckEuler = new Vector2(-1f, 18f), HeadEuler = new Vector3(-2f, 24f, 1.5f),
                ShoulderLEuler = new Vector2(-3f, -14f),
                UpperArmLDir = new Vector3(-0.96f, -0.04f, 0.26f).normalized,
                LowerArmLDir = new Vector3(-0.88f, 0.40f, -0.26f).normalized,
                HandLDir = new Vector3(-0.86f, 0.34f, -0.38f).normalized,
                HandLEuler = new Vector2(-12f, -6f), FingerOpen = 0.14f,
                CoatFlare = 24f, CoatSweepRoll = 10f,
            },

            // KF 5 (t = 0.80): Transitional deep sideways pivot — arm sweeps back behind flank, palm opening to snare shaft.
            new VespaHarpoonPose
            {
                Time = 0.80f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -56f, -1f), SpineEuler = new Vector3(0f, -3f, 0f),
                ChestEuler = new Vector3(-1.5f, -2f, 0f), NeckEuler = new Vector2(-1f, 25f), HeadEuler = new Vector3(-2f, 34f, 1f),
                ShoulderLEuler = new Vector2(-1f, -10f),
                UpperArmLDir = new Vector3(-0.62f, 0.04f, -0.78f).normalized,
                LowerArmLDir = new Vector3(-0.44f, 0.14f, -0.89f).normalized,
                HandLDir = new Vector3(-0.34f, 0.10f, -0.93f).normalized,
                HandLEuler = new Vector2(-4f, -4f), FingerOpen = 0.32f,
                CoatFlare = 22f, CoatSweepRoll = 6f,
            },

            // KF 6 (t = 1.00): Ready-to-receive sideways stance — seamlessly matches Catch KF 0.
            new VespaHarpoonPose
            {
                Time = 1.00f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -74f, 0f),
                ChestEuler = new Vector3(-1f, 0f, 0f), NeckEuler = new Vector2(-1f, 28f), HeadEuler = new Vector3(-2f, 40f, 0f),
                ShoulderLEuler = new Vector2(0f, -6f),
                UpperArmLDir = new Vector3(-0.18f, 0.05f, -0.98f).normalized,
                LowerArmLDir = new Vector3(-0.10f, 0.04f, -0.99f).normalized,
                HandLDir = new Vector3(-0.04f, 0.02f, -0.999f).normalized,
                FingerOpen = 0.28f,
                CoatFlare = 19f, CoatSweepRoll = 2f,
            },
        };

        // 8 Catch + Recovery keyposes (u in [0, 1] over 0.74s):
        // Contact Snap -> Impact Recoil -> Iconic Pose 3 Hold -> Breath Settle ->
        // Elbow Fold -> Behind-Back Holster Tuck (HandL stays anchored to shaft!) ->
        // Release & Arm Lower -> Full Neutral Rest (zero-pop handoff to Idle).
        internal static readonly VespaHarpoonPose[] VespaHarpoonCatchKeys =
        {
            // Catch KF 0 (u = 0.00): Harpoon slams into outstretched left fist.
            new VespaHarpoonPose
            {
                Time = 0.00f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0.5f, -78f, 0f), SpineEuler = new Vector3(1f, -2f, 0f),
                ChestEuler = new Vector3(0f, -3f, 0f), NeckEuler = new Vector2(-1f, 29f), HeadEuler = new Vector3(-2f, 43f, 0f),
                ShoulderLEuler = new Vector2(0f, -8f),
                UpperArmLDir = new Vector3(-0.12f, 0.02f, -0.99f).normalized,
                LowerArmLDir = new Vector3(-0.05f, 0.00f, -0.998f).normalized,
                HandLDir = Vector3.back, FingerOpen = -0.36f,
                HarpoonHandWeight = 1f, HarpoonEuler = new Vector2(-2f, 4f), CoatFlare = 26f, CoatSweepRoll = -4f,
            },

            // Catch KF 1 (u = 0.08): Impact recoil absorption peak (sells weight & velocity of the returning harpoon).
            new VespaHarpoonPose
            {
                Time = 0.08f, ArmLWeight = 1f,
                HipsEuler = new Vector3(1.5f, -82f, 1.5f), SpineEuler = new Vector3(2f, -4f, 0f),
                ChestEuler = new Vector3(1f, -5f, 0f), NeckEuler = new Vector2(-1.5f, 31f), HeadEuler = new Vector3(-3f, 46f, -1f),
                ShoulderLEuler = new Vector2(2f, -11f),
                UpperArmLDir = new Vector3(-0.18f, -0.02f, -0.98f).normalized,
                LowerArmLDir = new Vector3(-0.08f, -0.03f, -0.996f).normalized,
                HandLDir = new Vector3(-0.02f, -0.03f, -0.999f).normalized, FingerOpen = -0.38f,
                HarpoonHandWeight = 1f, HarpoonEuler = new Vector2(-5f, 6f), CoatFlare = 30f, CoatSweepRoll = -8f,
            },

            // Catch KF 2 (u = 0.20): Iconic Pose 3 — Locked sideways heroic catch hold, blade razor-straight along -Z!
            new VespaHarpoonPose
            {
                Time = 0.20f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -76f, 0f),
                ChestEuler = new Vector3(-1f, 0f, 0f), NeckEuler = new Vector2(-1f, 28f), HeadEuler = new Vector3(-2f, 42f, 0f),
                ShoulderLEuler = new Vector2(0f, -6f),
                UpperArmLDir = new Vector3(-0.08f, 0.04f, -0.99f).normalized,
                LowerArmLDir = new Vector3(-0.03f, 0.02f, -0.998f).normalized,
                HandLDir = Vector3.back, FingerOpen = -0.34f,
                HarpoonHandWeight = 1f, HarpoonEuler = Vector2.zero, CoatFlare = 22f, CoatSweepRoll = -2f,
            },

            // Catch KF 3 (u = 0.42): Calm hold end / subtle breath settle.
            new VespaHarpoonPose
            {
                Time = 0.42f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -74f, 0f), SpineEuler = new Vector3(0f, 1f, 0f),
                ChestEuler = new Vector3(-0.5f, 1f, 0f), NeckEuler = new Vector2(-0.5f, 27f), HeadEuler = new Vector3(-1.5f, 40f, 0f),
                ShoulderLEuler = new Vector2(0f, -4f),
                UpperArmLDir = new Vector3(-0.12f, 0.03f, -0.99f).normalized,
                LowerArmLDir = new Vector3(-0.06f, 0.02f, -0.998f).normalized,
                HandLDir = new Vector3(-0.02f, 0.01f, -1f).normalized, FingerOpen = -0.30f,
                HarpoonHandWeight = 1f, HarpoonEuler = new Vector2(2f, -4f), CoatFlare = 14f, CoatSweepRoll = 0f,
            },

            // Catch KF 4 (u = 0.56): Transitional bend — left elbow begins folding behind back so forearm sweeps cleanly without singularity.
            new VespaHarpoonPose
            {
                Time = 0.56f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -58f, 0f), SpineEuler = new Vector3(0f, 1.5f, 0f),
                ChestEuler = new Vector3(0f, 2f, 0f), NeckEuler = new Vector2(-0.5f, 21f), HeadEuler = new Vector3(-1f, 31f, 0f),
                ShoulderLEuler = new Vector2(1f, -4f),
                UpperArmLDir = new Vector3(-0.26f, -0.46f, -0.85f).normalized,
                LowerArmLDir = new Vector3(0.86f, -0.26f, -0.44f).normalized,
                HandLDir = new Vector3(0.86f, -0.26f, -0.44f).normalized, FingerOpen = -0.28f,
                HarpoonHandWeight = 0.78f, HarpoonEuler = Vector2.zero, CoatFlare = 12f, CoatSweepRoll = 1f,
            },

            // Catch KF 5 (u = 0.72): Behind-back holster tuck — forearm tucked across behind back so HandL physically seats harpoon onto back holster!
            new VespaHarpoonPose
            {
                Time = 0.72f, ArmLWeight = 1f,
                HipsEuler = new Vector3(0f, -38f, 0f), SpineEuler = new Vector3(0f, 2f, 0f),
                ChestEuler = new Vector3(0f, 3f, 0f), NeckEuler = new Vector2(0f, 14f), HeadEuler = new Vector3(-1f, 20f, 0f),
                ShoulderLEuler = new Vector2(2f, -3f),
                UpperArmLDir = new Vector3(-0.32f, -0.78f, -0.54f).normalized,
                LowerArmLDir = new Vector3(0.84f, -0.36f, 0.40f).normalized,
                HandLDir = new Vector3(0.84f, -0.36f, 0.40f).normalized, FingerOpen = -0.22f,
                HarpoonHandWeight = 0.34f, HarpoonEuler = Vector2.zero, CoatFlare = 9f, CoatSweepRoll = 2f,
            },

            // Catch KF 6 (u = 0.86): Release at holster — harpoon seated cleanly on back while HandL releases right beside shaft and lowers to left hip.
            new VespaHarpoonPose
            {
                Time = 0.86f, ArmLWeight = 0.54f,
                HipsEuler = new Vector3(0f, -16f, 0f), SpineEuler = new Vector3(0f, 1.5f, 0f),
                ChestEuler = new Vector3(0f, 1.5f, 0f), NeckEuler = new Vector2(0f, 6f), HeadEuler = new Vector3(-0.5f, 8f, 0f),
                ShoulderLEuler = new Vector2(0f, -1f),
                UpperArmLDir = new Vector3(-0.36f, -0.84f, -0.34f).normalized,
                LowerArmLDir = new Vector3(0.16f, -0.78f, 0.60f).normalized,
                HandLDir = new Vector3(0.12f, -0.78f, 0.61f).normalized, FingerOpen = 0f,
                HarpoonHandWeight = 0f, HarpoonEuler = Vector2.zero, CoatFlare = 4f, CoatSweepRoll = 1f,
            },

            // Catch KF 7 (u = 1.00): Full neutral rest — 100% identical to base clip for seamless CrossFade back to idle.
            new VespaHarpoonPose
            {
                Time = 1.00f, ArmLWeight = 0f,
                UpperArmLDir = new Vector3(-0.34f, -0.88f, 0.32f).normalized,
                LowerArmLDir = new Vector3(-0.24f, -0.78f, 0.58f).normalized,
                HandLDir = new Vector3(-0.20f, -0.70f, 0.68f).normalized,
                HarpoonHandWeight = 0f,
            },
        };

        sealed class VespaHarpoonPoseState
        {
            public VespaHarpoonPoseMode Mode;
            public float Elapsed;
            public float RecallProgress;
            public float CatchRemaining;
            public float CatchBlendDuration;
            public float MoveBlend;
            public Vector3 Facing;
            public bool HasFacing;
            public bool ClenchFxSpawned;
            public bool CatchFxPending;
            public bool HasLastPose;
            public VespaHarpoonPose LastPose;
            public VespaHarpoonPose CatchEntryPose;
            public VespaHarpoonHandRig HandRig;

            public void Reset(bool hideRig)
            {
                Mode = VespaHarpoonPoseMode.None;
                Elapsed = 0f;
                RecallProgress = 0f;
                CatchRemaining = 0f;
                CatchBlendDuration = 0f;
                MoveBlend = 0f;
                HasFacing = false;
                ClenchFxSpawned = false;
                CatchFxPending = false;
                HasLastPose = false;
                if (hideRig) HideVespaHarpoonHandRig(this);
            }
        }

        internal static bool IsVespaSkillBusy(Unit unit)
        {
            if (unit == null) return false;
            if (unit.Casting != null || unit.Dash != null) return true;
            if (VespaGuard.Of(unit)?.StanceActive == true) return true;
            if (VespaHwandoD.Of(unit)?.SpinActive == true) return true;
            if (VespaCombo.Of(unit)?.Active == true) return true;
            if (VespaF.Of(unit)?.FlurryActive == true) return true;
            if (VespaW.Of(unit) is VespaW vw && (vw.PendingStrikeTargetId >= 0 || vw.FlurryActive)) return true;
            return false;
        }

        internal static bool IsVespaSkillActionClip(Unit unit, string activeClip, float actionRemaining)
        {
            if (actionRemaining <= 0f || string.IsNullOrEmpty(activeClip)) return false;
            if (activeClip == "lancer2_slash_attack"
                || activeClip == "lancer2_jump_pierce"
                || activeClip == "lancer2_gae_bolg_cast"
                || activeClip == "lancer2_micro_jump_back"
                || activeClip == "lancer_combo_pose")
                return true;
            if (activeClip == "lancer2_attack_thrash"
                && unit != null && unit.LastDashEndTick >= 0 && unit.LastDashEndTick >= unit.LastAttackTick)
                return true;
            return false;
        }

        internal static bool CanPlayVespaHarpoonPose(Unit unit, bool hidden, string activeClip = null, float actionRemaining = 0f) =>
            !hidden && unit != null && unit.IsAlive && !unit.IsStunned
            && !IsVespaSkillBusy(unit)
            && !IsVespaSkillActionClip(unit, activeClip, actionRemaining);

        internal static VespaHarpoonPose EvaluateVespaHarpoonRecallPose(float progress) =>
            EvaluatePoseSpline(VespaHarpoonRecallKeys, Mathf.Clamp01(progress));

        internal static VespaHarpoonPose EvaluateVespaHarpoonCatchPose(float progress) =>
            EvaluatePoseSpline(VespaHarpoonCatchKeys, Mathf.Clamp01(progress));

        internal static VespaHarpoonPose BlendVespaHarpoonCatchEntry(
            in VespaHarpoonPose entryPose,
            in VespaHarpoonPose targetCatchPose,
            float blendFraction)
        {
            float s = Mathf.Clamp01(blendFraction);
            float ease = s * s * (3f - 2f * s);
            var blended = VespaHarpoonPose.Lerp(entryPose, targetCatchPose, ease);
            // Harpoon is already caught in HandL on frame 0 of Catch; never lerp it in from Vespa's back.
            blended.HarpoonHandWeight = targetCatchPose.HarpoonHandWeight;
            blended.HarpoonEuler = targetCatchPose.HarpoonEuler;
            return blended;
        }

        static VespaHarpoonPose EvaluatePoseSpline(VespaHarpoonPose[] keys, float t)
        {
            int count = keys.Length;
            if (t <= keys[0].Time) return keys[0];
            if (t >= keys[count - 1].Time) return keys[count - 1];

            int seg = 0;
            for (int i = 0; i < count - 1; i++)
            {
                if (t <= keys[i + 1].Time) { seg = i; break; }
            }

            ref readonly var k0 = ref keys[Math.Max(0, seg - 1)];
            ref readonly var k1 = ref keys[seg];
            ref readonly var k2 = ref keys[seg + 1];
            ref readonly var k3 = ref keys[Math.Min(count - 1, seg + 2)];

            float dt0 = k1.Time - k0.Time;
            float dt1 = Mathf.Max(1e-5f, k2.Time - k1.Time);
            float dt2 = k3.Time - k2.Time;
            float u = Mathf.Clamp01((t - k1.Time) / dt1);
            float u2 = u * u, u3 = u2 * u;
            float h00 = 2f * u3 - 3f * u2 + 1f;
            float h10 = u3 - 2f * u2 + u;
            float h01 = -2f * u3 + 3f * u2;
            float h11 = u3 - u2;

            return new VespaHarpoonPose
            {
                Time = t,
                ArmLWeight = Mathf.Clamp01(Pchip(k0.ArmLWeight, k1.ArmLWeight, k2.ArmLWeight, k3.ArmLWeight, dt0, dt1, dt2, h00, h10, h01, h11)),
                ArmRWeight = Mathf.Clamp01(Pchip(k0.ArmRWeight, k1.ArmRWeight, k2.ArmRWeight, k3.ArmRWeight, dt0, dt1, dt2, h00, h10, h01, h11)),
                HipsEuler = Pchip3(k0.HipsEuler, k1.HipsEuler, k2.HipsEuler, k3.HipsEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                SpineEuler = Pchip3(k0.SpineEuler, k1.SpineEuler, k2.SpineEuler, k3.SpineEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                ChestEuler = Pchip3(k0.ChestEuler, k1.ChestEuler, k2.ChestEuler, k3.ChestEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                NeckEuler = Pchip2(k0.NeckEuler, k1.NeckEuler, k2.NeckEuler, k3.NeckEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                HeadEuler = Pchip3(k0.HeadEuler, k1.HeadEuler, k2.HeadEuler, k3.HeadEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                ShoulderLEuler = Pchip2(k0.ShoulderLEuler, k1.ShoulderLEuler, k2.ShoulderLEuler, k3.ShoulderLEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                ShoulderREuler = Pchip2(k0.ShoulderREuler, k1.ShoulderREuler, k2.ShoulderREuler, k3.ShoulderREuler, dt0, dt1, dt2, h00, h10, h01, h11),
                UpperArmLDir = PchipDir(k0.UpperArmLDir, k1.UpperArmLDir, k2.UpperArmLDir, k3.UpperArmLDir, dt0, dt1, dt2, h00, h10, h01, h11),
                LowerArmLDir = PchipDir(k0.LowerArmLDir, k1.LowerArmLDir, k2.LowerArmLDir, k3.LowerArmLDir, dt0, dt1, dt2, h00, h10, h01, h11),
                HandLDir = PchipDir(k0.HandLDir, k1.HandLDir, k2.HandLDir, k3.HandLDir, dt0, dt1, dt2, h00, h10, h01, h11),
                HandLEuler = Pchip2(k0.HandLEuler, k1.HandLEuler, k2.HandLEuler, k3.HandLEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                FingerOpen = Pchip(k0.FingerOpen, k1.FingerOpen, k2.FingerOpen, k3.FingerOpen, dt0, dt1, dt2, h00, h10, h01, h11),
                UpperArmRDir = PchipDir(k0.UpperArmRDir, k1.UpperArmRDir, k2.UpperArmRDir, k3.UpperArmRDir, dt0, dt1, dt2, h00, h10, h01, h11),
                LowerArmRDir = PchipDir(k0.LowerArmRDir, k1.LowerArmRDir, k2.LowerArmRDir, k3.LowerArmRDir, dt0, dt1, dt2, h00, h10, h01, h11),
                LegLBend = Pchip2(k0.LegLBend, k1.LegLBend, k2.LegLBend, k3.LegLBend, dt0, dt1, dt2, h00, h10, h01, h11),
                LegRBend = Pchip2(k0.LegRBend, k1.LegRBend, k2.LegRBend, k3.LegRBend, dt0, dt1, dt2, h00, h10, h01, h11),
                HarpoonHandWeight = Mathf.Clamp01(Pchip(k0.HarpoonHandWeight, k1.HarpoonHandWeight, k2.HarpoonHandWeight, k3.HarpoonHandWeight, dt0, dt1, dt2, h00, h10, h01, h11)),
                HarpoonEuler = Pchip2(k0.HarpoonEuler, k1.HarpoonEuler, k2.HarpoonEuler, k3.HarpoonEuler, dt0, dt1, dt2, h00, h10, h01, h11),
                CoatFlare = Pchip(k0.CoatFlare, k1.CoatFlare, k2.CoatFlare, k3.CoatFlare, dt0, dt1, dt2, h00, h10, h01, h11),
                CoatSweepRoll = Pchip(k0.CoatSweepRoll, k1.CoatSweepRoll, k2.CoatSweepRoll, k3.CoatSweepRoll, dt0, dt1, dt2, h00, h10, h01, h11),
            };
        }

        // Fritsch-Carlson monotone piecewise cubic Hermite interpolation: C1 smooth with zero unwanted overshoot.
        static float Pchip(
            float y0, float y1, float y2, float y3,
            float dt0, float dt1, float dt2,
            float h00, float h10, float h01, float h11)
        {
            float d1 = (y2 - y1) / dt1;
            float m1 = dt0 > 1e-5f
                ? ((y1 - y0) / dt0 is float d0 && d0 * d1 > 0f ? (dt0 + dt1) / ((dt1 / d0) + (dt0 / d1)) : 0f)
                : d1;
            float m2 = dt2 > 1e-5f
                ? ((y3 - y2) / dt2 is float d2 && d1 * d2 > 0f ? (dt1 + dt2) / ((dt2 / d1) + (dt1 / d2)) : 0f)
                : d1;
            return h00 * y1 + h10 * (m1 * dt1) + h01 * y2 + h11 * (m2 * dt1);
        }

        static Vector2 Pchip2(
            Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3,
            float dt0, float dt1, float dt2,
            float h00, float h10, float h01, float h11) => new Vector2(
            Pchip(v0.x, v1.x, v2.x, v3.x, dt0, dt1, dt2, h00, h10, h01, h11),
            Pchip(v0.y, v1.y, v2.y, v3.y, dt0, dt1, dt2, h00, h10, h01, h11));

        static Vector3 Pchip3(
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            float dt0, float dt1, float dt2,
            float h00, float h10, float h01, float h11) => new Vector3(
            Pchip(v0.x, v1.x, v2.x, v3.x, dt0, dt1, dt2, h00, h10, h01, h11),
            Pchip(v0.y, v1.y, v2.y, v3.y, dt0, dt1, dt2, h00, h10, h01, h11),
            Pchip(v0.z, v1.z, v2.z, v3.z, dt0, dt1, dt2, h00, h10, h01, h11));

        static Vector3 PchipDir(
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            float dt0, float dt1, float dt2,
            float h00, float h10, float h01, float h11)
        {
            var r = Pchip3(v0, v1, v2, v3, dt0, dt1, dt2, h00, h10, h01, h11);
            return r.sqrMagnitude > 1e-6f ? r.normalized : v2;
        }

        static Vector3 SafeSlerpDir(Vector3 a, Vector3 b, float t)
        {
            if (a.sqrMagnitude < 1e-6f) return b.sqrMagnitude > 1e-6f ? b.normalized : Vector3.down;
            if (b.sqrMagnitude < 1e-6f) return a.normalized;
            var res = Vector3.Slerp(a.normalized, b.normalized, t);
            return res.sqrMagnitude > 1e-6f ? res.normalized : b.normalized;
        }

        void StepVespaHarpoonReturnPoseAndFx(Entry e, VespaLoadoutView vv, Unit unit)
        {
            var st = vv.HarpoonPose;
            if (st == null || st.Mode == VespaHarpoonPoseMode.None)
            {
                HideVespaHarpoonHandRig(st);
                return;
            }

            ResolveVespaComboPoseRig(e, vv);
            var rig = vv.ComboPoseRig;
            if (rig == null || rig.Root == null)
            {
                HideVespaHarpoonHandRig(st);
                return;
            }

            VespaHarpoonPose pose;
            if (st.Mode == VespaHarpoonPoseMode.Recall)
            {
                pose = EvaluateVespaHarpoonRecallPose(st.RecallProgress);
            }
            else
            {
                float catchU = Mathf.Clamp01(1f - st.CatchRemaining / VespaHarpoonCatchDuration);
                var sampled = EvaluateVespaHarpoonCatchPose(catchU);
                pose = st.CatchBlendDuration > 1e-4f && st.Elapsed < st.CatchBlendDuration
                    ? BlendVespaHarpoonCatchEntry(st.CatchEntryPose, sampled, st.Elapsed / st.CatchBlendDuration)
                    : sampled;
            }

            st.LastPose = pose;
            st.HasLastPose = true;
            ApplyVespaHarpoonPose(rig, in pose, st.MoveBlend);

            // Spawn one-shot fist clench / catch flashes strictly AFTER LateUpdate bone posing so HandL.position is exact!
            bool casterVisible = !e.HiddenByFog && !e.MeshHidden && unit.IsAlive
                && e.Transform != null && e.Transform.gameObject.activeSelf;
            if (casterVisible && rig.HandL != null)
            {
                var handPos = rig.HandL.position;
                var rootRot = rig.Root.rotation;
                if (st.Mode == VespaHarpoonPoseMode.Recall && !st.ClenchFxSpawned && st.RecallProgress >= VespaHarpoonClenchTriggerT)
                {
                    st.ClenchFxSpawned = true;
                    SpawnVespaLinearSlash(unit, handPos, rootRot, 12, 0.78f);
                }
                if (st.Mode == VespaHarpoonPoseMode.Catch && st.CatchFxPending)
                {
                    st.CatchFxPending = false;
                    var fwd = rootRot * Vector3.forward;
                    SpawnVespaLinearSlash(unit, handPos - fwd * 0.10f, Quaternion.LookRotation(-fwd, Vector3.up), 8, 1.35f);
                }
                UpdateVespaHarpoonHandRig(e, st, rig);
            }
            else
            {
                HideVespaHarpoonHandRig(st);
            }
        }

        internal static void ApplyVespaHarpoonPose(VespaComboPoseRig r, in VespaHarpoonPose p, float moveBlend = 0f)
        {
            if (r == null || r.Root == null) return;
            var rr = r.Root.rotation;
            var up = rr * Vector3.up;
            var right = rr * Vector3.right;
            float m = Mathf.Clamp01(moveBlend);

            // Snapshot stowed katana & harpoon in torso space before rotating spine/arms so stowed gear never floats.
            Transform katanaAnchor = null;
            Vector3 katanaLocalPos = default;
            Quaternion katanaLocalRot = Quaternion.identity;
            if (r.HandR != null && r.Katana != null && r.Chest != null
                && Vector3.Distance(r.Katana.position, r.HandR.position) > 0.14f)
            {
                katanaAnchor = r.Scabbard != null ? r.Scabbard : r.Chest;
                katanaLocalPos = katanaAnchor.InverseTransformPoint(r.Katana.position);
                katanaLocalRot = Quaternion.Inverse(katanaAnchor.rotation) * r.Katana.rotation;
            }

            Vector3 harpoonStowLocalPos = default;
            Quaternion harpoonStowLocalRot = Quaternion.identity;
            bool hasHarpoonStow = r.Harpoon != null && r.Chest != null;
            if (hasHarpoonStow)
            {
                harpoonStowLocalPos = r.Chest.InverseTransformPoint(r.Harpoon.position);
                harpoonStowLocalRot = Quaternion.Inverse(r.Chest.rotation) * r.Harpoon.rotation;
            }

            // When moving or attacking (m > 0), keep hips & legs driven by the live base clip while transferring
            // a clean athletic twist to spine/chest and counter-yawing neck/head so Vespa stays looking forward.
            var hipsEuler = p.HipsEuler;
            var legLBend = p.LegLBend;
            var legRBend = p.LegRBend;
            var spineEuler = p.SpineEuler;
            var chestEuler = p.ChestEuler;
            var neckEuler = p.NeckEuler;
            var headEuler = p.HeadEuler;
            var shoulderREuler = p.ShoulderREuler;
            var upperArmLDir = p.UpperArmLDir;
            var lowerArmLDir = p.LowerArmLDir;
            var handLDir = p.HandLDir;
            float coatAngle = p.CoatFlare;
            float coatRoll = p.CoatSweepRoll;

            if (m > 1e-4f)
            {
                float hipsScale = 1f - m;
                float torsoScale = Mathf.Lerp(1f, 0.60f, m);
                float headPitchScale = Mathf.Lerp(1f, 0.50f, m);
                float removedHipsYaw = p.HipsEuler.y * m;
                hipsEuler = p.HipsEuler * hipsScale;
                legLBend = p.LegLBend * hipsScale;
                legRBend = p.LegRBend * hipsScale;
                spineEuler = p.SpineEuler * torsoScale + new Vector3(0f, removedHipsYaw * 0.10f, 0f);
                chestEuler = p.ChestEuler * torsoScale + new Vector3(0f, removedHipsYaw * 0.12f, 0f);

                float baseBodyYaw = p.HipsEuler.y + p.SpineEuler.y + p.ChestEuler.y;
                float newBodyYaw = hipsEuler.y + spineEuler.y + chestEuler.y;
                float yawRatio = Mathf.Abs(baseBodyYaw) > 1e-3f ? Mathf.Clamp01(newBodyYaw / baseBodyYaw) : 1f;
                neckEuler = new Vector2(p.NeckEuler.x * headPitchScale, p.NeckEuler.y * yawRatio);
                headEuler = new Vector3(p.HeadEuler.x * headPitchScale, p.HeadEuler.y * yawRatio, p.HeadEuler.z * headPitchScale);
                shoulderREuler = p.ShoulderREuler * hipsScale;

                float coatScale = Mathf.Lerp(1f, 0.55f, m);
                coatAngle *= coatScale;
                coatRoll *= coatScale;

                // During behind-back holster tuck (LowerArmLDir.x > 0), align tuck arm vectors to the running
                // torso's reduced yaw & forward sprint lean so HandL reaches cleanly across the back holster.
                float tuckWeight = Mathf.Clamp01(p.LowerArmLDir.x * 1.4f) * m;
                if (tuckWeight > 1e-4f)
                {
                    float chestPitch = 0f;
                    if (r.Chest != null)
                    {
                        var chestUpLocal = Quaternion.Inverse(rr) * r.Chest.up;
                        chestPitch = Mathf.Clamp(Mathf.Atan2(chestUpLocal.z, Mathf.Max(0.05f, chestUpLocal.y)) * Mathf.Rad2Deg, 0f, 55f);
                    }
                    float yawDelta = newBodyYaw - baseBodyYaw;
                    var stowAdapt = Quaternion.AngleAxis(chestPitch * tuckWeight, Vector3.right)
                        * Quaternion.AngleAxis(yawDelta * tuckWeight, Vector3.up);
                    upperArmLDir = (stowAdapt * upperArmLDir).normalized;
                    lowerArmLDir = (stowAdapt * lowerArmLDir).normalized;
                    handLDir = (stowAdapt * handLDir).normalized;
                }
            }

            // Apply root-to-leaf additive Euler offsets (PCHIP already eases every offset cleanly to 0 at neutral ends).
            if (hipsEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.Hips, r.Root, hipsEuler.x, hipsEuler.y, hipsEuler.z);
            if (Mathf.Abs(legLBend.x) > 0.01f) RotateInRootSpace(r.UpperLegL, r.Root, legLBend.x, 0f, 0f);
            if (Mathf.Abs(legLBend.y) > 0.01f) RotateInRootSpace(r.LowerLegL, r.Root, legLBend.y, 0f, 0f);
            if (Mathf.Abs(legRBend.x) > 0.01f) RotateInRootSpace(r.UpperLegR, r.Root, legRBend.x, 0f, 0f);
            if (Mathf.Abs(legRBend.y) > 0.01f) RotateInRootSpace(r.LowerLegR, r.Root, legRBend.y, 0f, 0f);
            if (spineEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.Spine, r.Root, spineEuler.x, spineEuler.y, spineEuler.z);
            if (chestEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.Chest, r.Root, chestEuler.x, chestEuler.y, chestEuler.z);
            if (neckEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.Neck, r.Root, neckEuler.x, neckEuler.y, 0f);
            if (headEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.Head, r.Root, headEuler.x, headEuler.y, headEuler.z);
            if (p.ShoulderLEuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.ShoulderL, r.Root, p.ShoulderLEuler.x, p.ShoulderLEuler.y, 0f);
            if (shoulderREuler.sqrMagnitude > 1e-4f) RotateInRootSpace(r.ShoulderR, r.Root, shoulderREuler.x, shoulderREuler.y, 0f);

            float alw = Mathf.Clamp01(p.ArmLWeight);
            if (alw > 0.001f)
            {
                // Stabilize UpperArmL against walk-cycle arm swing (UpperArmLDir.y <= 0.05, always far from +Y pole);
                // LowerArmL and HandL then aim cleanly relative to the stabilized parent with zero 180-deg twist jumps.
                AimLeftArmBoneUp(r.UpperArmL, rr * upperArmLDir, alw, rr, m);
                AimBoneUp(r.LowerArmL, rr * lowerArmLDir, alw);
                AimBoneUp(r.HandL, rr * handLDir, alw);
                if (p.HandLEuler.sqrMagnitude > 1e-4f)
                    RotateInRootSpace(r.HandL, r.Root, 0f, p.HandLEuler.x, p.HandLEuler.y);
            }

            ApplyLeftHandFist(r, p.FingerOpen);

            float arw = Mathf.Clamp01(p.ArmRWeight);
            if (arw > 0.001f)
            {
                AimBoneUp(r.UpperArmR, rr * p.UpperArmRDir, arw);
                AimBoneUp(r.LowerArmR, rr * p.LowerArmRDir, arw);
            }

            if (Mathf.Abs(coatAngle) > 0.01f || Mathf.Abs(coatRoll) > 0.01f)
            {
                RotateInRootSpace(r.CoatL0, r.Root, coatAngle, 0f, -coatAngle * 0.48f + coatRoll);
                RotateInRootSpace(r.CoatL1, r.Root, coatAngle * 0.50f, 0f, -coatAngle * 0.22f + coatRoll * 0.65f);
                RotateInRootSpace(r.CoatL3, r.Root, coatAngle * 0.65f, 0f, -coatAngle * 0.16f + coatRoll * 0.45f);
                RotateInRootSpace(r.CoatR0, r.Root, coatAngle, 0f, coatAngle * 0.48f + coatRoll);
                RotateInRootSpace(r.CoatR1, r.Root, coatAngle * 0.50f, 0f, coatAngle * 0.22f + coatRoll * 0.65f);
                RotateInRootSpace(r.CoatR3, r.Root, coatAngle * 0.65f, 0f, coatAngle * 0.16f + coatRoll * 0.45f);
            }

            if (katanaAnchor != null && r.Katana != null)
            {
                r.Katana.position = katanaAnchor.TransformPoint(katanaLocalPos);
                r.Katana.rotation = katanaAnchor.rotation * katanaLocalRot;
            }

            if (r.Harpoon != null && r.HandL != null && p.HarpoonHandWeight > 0.001f)
            {
                // Blade (+X of vespa.fbx weapon bone) aligns along bladeWorld (straight -Z when HarpoonEuler is zero).
                var bladeLocal = Quaternion.Euler(p.HarpoonEuler.x, p.HarpoonEuler.y, 0f) * Vector3.back;
                var bladeWorld = (rr * bladeLocal).normalized;
                var shaftUp = Vector3.ProjectOnPlane(up, bladeWorld);
                if (shaftUp.sqrMagnitude < 1e-4f) shaftUp = right;
                else shaftUp.Normalize();
                var shaftZ = Vector3.Cross(bladeWorld, shaftUp).normalized;
                var handHarpoonRot = Quaternion.LookRotation(shaftZ, shaftUp);
                var handHarpoonPos = r.HandL.position - bladeWorld * 0.14f - up * 0.025f;

                float hw = Mathf.Clamp01(p.HarpoonHandWeight);
                if (hw >= 0.999f || !hasHarpoonStow)
                {
                    r.Harpoon.position = handHarpoonPos;
                    r.Harpoon.rotation = handHarpoonRot;
                }
                else
                {
                    var stowPos = r.Chest.TransformPoint(harpoonStowLocalPos);
                    var stowRot = r.Chest.rotation * harpoonStowLocalRot;
                    var curRot = Quaternion.Slerp(stowRot, handHarpoonRot, hw);
                    var curBlade = curRot * Vector3.right;
                    // Slide grip point cleanly down the shaft as HandL tucks the harpoon onto the back holster so the spear never floats detached!
                    float gripSlide = Mathf.Lerp(0.52f, 0.14f, hw);
                    var handAnchoredPos = r.HandL.position - curBlade * gripSlide - up * (0.025f * hw);
                    r.Harpoon.position = Vector3.Lerp(stowPos, handAnchoredPos, hw);
                    r.Harpoon.rotation = curRot;
                }
            }
            else if (hasHarpoonStow && r.Harpoon != null && arw > 0.001f)
            {
                r.Harpoon.position = r.Chest.TransformPoint(harpoonStowLocalPos);
                r.Harpoon.rotation = r.Chest.rotation * harpoonStowLocalRot;
            }
        }

        static void ApplyLeftHandFist(VespaComboPoseRig r, float openAmount)
        {
            if (r?.HandL == null || Mathf.Abs(openAmount) < 0.01f) return;
            // Verified on vespa.fbx: +angle around hand.L.right opens the semi-curled idle hand flat,
            // while -angle curls fingers tightly inward into a closed fist.
            var curlAxis = r.HandL.right;
            if (r.LeftFingers != null)
            {
                for (int i = 0; i < r.LeftFingers.Length; i++)
                {
                    var f = r.LeftFingers[i];
                    if (f == null) continue;
                    string n = f.name;
                    float baseDeg = n.Contains("intermediate") ? 88f : (n.Contains("distal") ? 68f : 76f);
                    f.rotation = Quaternion.AngleAxis(baseDeg * openAmount, curlAxis) * f.rotation;
                }
            }
            if (r.LeftThumb != null && openAmount < 0f)
            {
                var thumbAxis = r.HandL.forward;
                for (int i = 0; i < r.LeftThumb.Length; i++)
                {
                    var t = r.LeftThumb[i];
                    if (t != null) t.rotation = Quaternion.AngleAxis(-42f * openAmount, thumbAxis) * t.rotation;
                }
            }
        }

        static readonly Quaternion LeftArmNeutralRefRot = Quaternion.LookRotation(Vector3.left, Vector3.down);

        static void AimLeftArmBoneUp(Transform bone, Vector3 desiredWorldDir, float weight, Quaternion rootRot, float moveBlend)
        {
            if (bone == null || weight <= 0.001f || desiredWorldDir.sqrMagnitude < 1e-6f) return;
            var dir = desiredWorldDir.normalized;
            if (moveBlend <= 1e-4f)
            {
                AimBoneUp(bone, dir, weight);
                return;
            }
            var stableTarget = Quaternion.FromToRotation(rootRot * Vector3.down, dir) * (rootRot * LeftArmNeutralRefRot);
            Quaternion targetRot;
            if (moveBlend >= 0.999f)
            {
                targetRot = stableTarget;
            }
            else
            {
                var deltaTarget = Quaternion.FromToRotation(bone.up, dir) * bone.rotation;
                targetRot = Quaternion.Slerp(deltaTarget, stableTarget, moveBlend);
            }
            bone.rotation = weight < 0.999f ? Quaternion.Slerp(bone.rotation, targetRot, weight) : targetRot;
        }

        static void AimBoneUp(Transform bone, Vector3 desiredWorldDir, float weight)
        {
            if (bone == null || weight <= 0.001f || desiredWorldDir.sqrMagnitude < 1e-6f) return;
            var delta = Quaternion.FromToRotation(bone.up, desiredWorldDir.normalized);
            if (weight < 0.999f) delta = Quaternion.Slerp(Quaternion.identity, delta, weight);
            bone.rotation = delta * bone.rotation;
        }
    }
}
