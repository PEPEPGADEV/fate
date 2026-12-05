using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    internal sealed class LiShuwenSlowWalkRig
    {
        public Transform Root;
        public Transform Pelvis;
        public Transform Spine;
        public Transform Spine1;
        public Transform Neck;
        public Transform Head;
        public Transform LThigh, LCalf, LFoot, LToe;
        public Transform RThigh, RCalf, RFoot, RToe;
        public Transform LUpperArm, LForearm, LHand;
        public Transform RUpperArm, RForearm, RHand;
        public Transform[] CoatTails;
        public Transform[] ClothBones;
        public Quaternion[] CalmClothRotations;
        public Transform[] UpperBones;
        public Transform[] LegBones;
        public Transform[] StrollClothBones;
        public Vector3[] WalkLegRel;
        public Quaternion[] WalkLegRot;
        public Vector3[] StandLegRel;
        public Quaternion[] StandLegRot;
        public Quaternion[] WalkClothRot;
        public bool HasCalmClothPose;
        public bool Searched;
    }

    /// <summary>
    /// Procedural slow upright walk for Li Shuwen T (inspired by FGO Old Li Shuwen Extra Attack):
    /// tall commanding posture with purposeful weight shift, lively opposite-leg arm swing,
    /// exact length-preserving FK legs (Pelvis -> Thigh -> Calf -> Foot -> Toe0) so flat WC3 Biped sibling
    /// bones stay 100% locked with zero limb detachment or ground sinking, plus expressive coat billow.
    /// </summary>
    internal static class LiShuwenSlowWalkPose
    {
        public static LiShuwenSlowWalkRig BuildRig(Transform root)
        {
            var rig = new LiShuwenSlowWalkRig { Root = root, Searched = true };
            if (root == null) return rig;

            rig.Pelvis = root.Find("Bip001 Pelvis");
            rig.Spine = root.Find("Bip001 Spine");
            rig.Spine1 = root.Find("Bip001 Spine1");
            rig.Neck = root.Find("Bip001 Neck");
            rig.Head = root.Find("Bip001 Head");

            rig.LThigh = root.Find("Bip001 L Thigh");
            rig.LCalf = root.Find("Bip001 L Calf");
            rig.LFoot = root.Find("Bip001 L Foot");
            rig.LToe = root.Find("Bip001 L Toe0");

            rig.RThigh = root.Find("Bip001 R Thigh");
            rig.RCalf = root.Find("Bip001 R Calf");
            rig.RFoot = root.Find("Bip001 R Foot");
            rig.RToe = root.Find("Bip001 R Toe0");

            rig.LUpperArm = root.Find("Bip001 L UpperArm");
            rig.LForearm = root.Find("Bip001 L Forearm");
            rig.LHand = root.Find("Bip001 L Hand");

            rig.RUpperArm = root.Find("Bip001 R UpperArm");
            rig.RForearm = root.Find("Bip001 R Forearm");
            rig.RHand = root.Find("Bip001 R Hand");

            var coatList = new List<Transform>(16);
            string[] spineCoat = { "Bone008", "Bone012", "Bone012(mirrored)", "Bone016", "Bone016(mirrored)", "Bone020", "Bone020(mirrored)" };
            if (rig.Spine != null)
            {
                for (int i = 0; i < spineCoat.Length; i++)
                {
                    var b = rig.Spine.Find(spineCoat[i]);
                    if (b != null) coatList.Add(b);
                }
            }
            string[] shoulderCoat = { "Bone024", "Bone029", "Bone029(mirrored)", "Bone034", "Bone034(mirrored)" };
            if (rig.Spine1 != null)
            {
                for (int i = 0; i < shoulderCoat.Length; i++)
                {
                    var b = rig.Spine1.Find(shoulderCoat[i]);
                    if (b != null) coatList.Add(b);
                }
            }
            rig.CoatTails = coatList.ToArray();

            var clothSet = new HashSet<Transform>();
            var clothList = new List<Transform>(48);
            var clothParents = new[] { rig.Head, rig.Spine, rig.Spine1 };
            for (int p = 0; p < clothParents.Length; p++)
            {
                var parent = clothParents[p];
                if (parent == null) continue;
                var all = parent.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var tr = all[i];
                    if (tr == parent) continue;
                    string n = tr.name;
                    if (!n.StartsWith("Bone")) continue;
                    if (n == "Bone006" || n == "Bone006(mirrored)") continue;
                    if (clothSet.Add(tr)) clothList.Add(tr);
                }
            }
            rig.ClothBones = clothList.ToArray();
            rig.CalmClothRotations = new Quaternion[rig.ClothBones.Length];

            rig.UpperBones = new[]
            {
                rig.Pelvis, rig.Spine, rig.Spine1, rig.Neck, rig.Head,
                rig.LUpperArm, rig.LForearm, rig.LHand,
                rig.RUpperArm, rig.RForearm, rig.RHand,
            };
            rig.LegBones = new[]
            {
                rig.LThigh, rig.LCalf, rig.LFoot, rig.LToe,
                rig.RThigh, rig.RCalf, rig.RFoot, rig.RToe,
            };
            var strollCloth = new List<Transform>(40);
            for (int i = 0; i < clothList.Count; i++)
                if (rig.Head == null || !clothList[i].IsChildOf(rig.Head))
                    strollCloth.Add(clothList[i]);
            rig.StrollClothBones = strollCloth.ToArray();
            rig.WalkLegRel = new Vector3[8];
            rig.WalkLegRot = new Quaternion[8];
            rig.StandLegRel = new Vector3[8];
            rig.StandLegRot = new Quaternion[8];
            rig.WalkClothRot = new Quaternion[rig.StrollClothBones.Length];
            return rig;
        }

        public static void CaptureCalmClothPose(LiShuwenSlowWalkRig r)
        {
            if (r == null || r.ClothBones == null) return;
            for (int i = 0; i < r.ClothBones.Length; i++)
            {
                var b = r.ClothBones[i];
                r.CalmClothRotations[i] = b != null ? b.localRotation : Quaternion.identity;
            }
            r.HasCalmClothPose = true;
        }

        public static void BlendCalmClothPose(LiShuwenSlowWalkRig r, float calmWeight)
        {
            if (r == null || !r.HasCalmClothPose || r.ClothBones == null) return;
            float w = Mathf.Clamp01(calmWeight);
            if (w <= 0.001f) return;
            for (int i = 0; i < r.ClothBones.Length; i++)
            {
                var b = r.ClothBones[i];
                if (b != null)
                    b.localRotation = Quaternion.Slerp(b.localRotation, r.CalmClothRotations[i], w);
            }
        }

        /// <summary>
        /// Composed upright grandmaster stroll for Harmony Shadow-Walk: preserves the authored
        /// upright torso, head, and hands-behind-back pose from <c>stand</c>, blends length-preserving
        /// articulated legs from <c>walk</c> (with lowest foot planted flush on ground), and blends
        /// all overcoat and hanging-sleeve cloth chains from <c>walk</c> so legs never clip the coat.
        /// </summary>
        public static void ApplyHybridStroll(LiShuwenSlowWalkRig r, Animation anim, float strideWeight, float walkCycleTime)
        {
            if (r == null || r.Root == null || r.Pelvis == null || anim == null) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(strideWeight));
            if (s <= 0.001f) return;
            var walkState = anim["walk"];
            if (walkState == null || walkState.clip == null) return;

            var walkClip = walkState.clip;
            float clipLen = walkClip.length;
            if (clipLen <= 1e-4f) return;
            float tWalk = Mathf.Repeat(walkCycleTime, clipLen);

            var legBones = r.LegBones;
            var upperBones = r.UpperBones;
            var clothBones = r.StrollClothBones;
            for (int k = 0; k < 8; k++)
                if (legBones[k] == null) return;

            // 1. Sample authored walk cycle to capture real hip-relative leg articulation and overcoat flow.
            walkClip.SampleAnimation(r.Root.gameObject, tWalk);
            Vector3 wPelvisP = r.Pelvis.localPosition;
            for (int k = 0; k < 8; k++)
            {
                r.WalkLegRel[k] = legBones[k].localPosition - wPelvisP;
                r.WalkLegRot[k] = legBones[k].localRotation;
            }
            for (int c = 0; c < clothBones.Length; c++)
                r.WalkClothRot[c] = clothBones[c].localRotation;

            // 2. Restore live "stand" clip so upper body & hands-behind-back stay 100% authored.
            anim.Sample();
            Vector3 sPelvisP = r.Pelvis.localPosition;
            for (int k = 0; k < 8; k++)
            {
                r.StandLegRel[k] = legBones[k].localPosition - sPelvisP;
                r.StandLegRot[k] = legBones[k].localRotation;
            }

            // Gently square the angled "stand" torso forward with a calm rhythmic weight transfer.
            float phaseRad = (tWalk / clipLen) * (Mathf.PI * 2f);
            Quaternion sqRot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(3.0f, 14.0f, 0f), s);
            float bobY = 0.020f * Mathf.Abs(Mathf.Sin(phaseRad)) * s;
            Vector3 newPelvisP = sPelvisP + new Vector3(0f, bobY, 0f);
            for (int u = 0; u < upperBones.Length; u++)
            {
                var bone = upperBones[u];
                if (bone == null) continue;
                bone.localPosition = newPelvisP + sqRot * (bone.localPosition - sPelvisP);
                bone.localRotation = sqRot * bone.localRotation;
            }

            // 3. Length-preserving authored leg blend (stand -> walk at composed 0.60 stride).
            float legBlend = 0.60f * s;
            float lowestFoot = float.PositiveInfinity;
            for (int side = 0; side < 2; side++)
            {
                int b = side * 4;
                Vector3 hipP = newPelvisP + Vector3.Lerp(sqRot * r.StandLegRel[b], r.WalkLegRel[b], legBlend);
                legBones[b].localPosition = hipP;
                legBones[b].localRotation = Quaternion.Slerp(sqRot * r.StandLegRot[b], r.WalkLegRot[b], legBlend);

                Vector3 prevP = hipP;
                for (int seg = 1; seg < 4; seg++)
                {
                    Vector3 sDir = sqRot * (r.StandLegRel[b + seg] - r.StandLegRel[b + seg - 1]);
                    Vector3 wDir = r.WalkLegRel[b + seg] - r.WalkLegRel[b + seg - 1];
                    float len = sDir.magnitude;
                    Vector3 dir = len > 1e-5f && wDir.sqrMagnitude > 1e-8f
                        ? Vector3.Slerp(sDir / len, wDir.normalized, legBlend).normalized
                        : (len > 1e-5f ? sDir / len : Vector3.down);
                    Vector3 nextP = prevP + dir * len;
                    legBones[b + seg].localPosition = nextP;
                    legBones[b + seg].localRotation = Quaternion.Slerp(sqRot * r.StandLegRot[b + seg], r.WalkLegRot[b + seg], legBlend);
                    prevP = nextP;
                }
                float footMin = Mathf.Min(legBones[b + 2].localPosition.y - 0.165f, legBones[b + 3].localPosition.y);
                if (footMin < lowestFoot) lowestFoot = footMin;
            }

            // 4. Plant lowest stance foot smoothly on the ground plane without popping at stop.
            if (float.IsFinite(lowestFoot))
            {
                float dy = (0.012f - lowestFoot) * s;
                if (Mathf.Abs(dy) > 1e-4f)
                {
                    var d = new Vector3(0f, dy, 0f);
                    for (int u = 0; u < upperBones.Length; u++) if (upperBones[u] != null) upperBones[u].localPosition += d;
                    for (int k = 0; k < 8; k++) legBones[k].localPosition += d;
                }
            }

            // 5. Blend all overcoat panels & hanging sleeves smoothly so the cloak clears striding legs naturally.
            float clothBlend = 0.44f * s;
            for (int c = 0; c < clothBones.Length; c++)
                clothBones[c].localRotation = Quaternion.Slerp(clothBones[c].localRotation, r.WalkClothRot[c], clothBlend);
        }

        public static void Apply(LiShuwenSlowWalkRig r, float stanceWeight, float strideWeight, float phase, float elapsed)
        {
            if (r == null || r.Root == null || r.Pelvis == null) return;
            if (!float.IsFinite(stanceWeight) || !float.IsFinite(strideWeight)
                || !float.IsFinite(phase) || !float.IsFinite(elapsed))
                return;

            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stanceWeight));
            if (w <= 0.001f) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(strideWeight)) * w;

            // Snapshot ALL original "stand" local positions BEFORE mutating any transform.
            Vector3 pelvisP = r.Pelvis.localPosition;
            Quaternion pelvisQ = r.Pelvis.localRotation;
            Vector3 spineOrigP = r.Spine != null ? r.Spine.localPosition : pelvisP;
            Vector3 spine1OrigP = r.Spine1 != null ? r.Spine1.localPosition : spineOrigP;
            Vector3 neckOrigP = r.Neck != null ? r.Neck.localPosition : spine1OrigP;

            // Expressive stride kinematics: clear vertical weight bob, lateral transfer, hip/shoulder counter-twist.
            float sinP = Mathf.Sin(phase);
            float cosP = Mathf.Cos(phase);
            float bobY = (0.036f * Mathf.Abs(sinP) - 0.014f) * s;
            float swayX = 0.035f * sinP * s;
            float hipYaw = 10.0f * sinP * s;
            float breath = Mathf.Sin(elapsed * 2.4f);

            // Square the slightly angled "stand" body forward (+12 deg yaw) with a composed forward martial lean.
            Quaternion pelvisDelta = Quaternion.Euler(2.5f * s, 12f * w + hipYaw, -2.2f * sinP * s);
            Vector3 pelvisNewP = pelvisP + new Vector3(swayX, bobY, 0.012f * cosP * s);

            r.Pelvis.localPosition = pelvisNewP;
            r.Pelvis.localRotation = pelvisDelta * pelvisQ;

            Quaternion spineDelta = Quaternion.Euler((2.2f + breath * 0.5f) * w + 1.5f * s, 10f * w - hipYaw * 0.45f, 1.4f * sinP * s);
            Vector3 spineNewP = r.Spine != null ? MoveChildInRootSpace(r.Spine, pelvisP, pelvisNewP, pelvisDelta, spineDelta) : pelvisNewP;

            Quaternion chestDelta = Quaternion.Euler((2.8f + breath * 0.7f) * w + 1.8f * s, 8f * w - hipYaw * 0.85f, 1.8f * sinP * s);
            Vector3 spine1NewP = r.Spine1 != null ? MoveChildInRootSpace(r.Spine1, spineOrigP, spineNewP, spineDelta, chestDelta) : spineNewP;

            Quaternion headDelta = Quaternion.Euler((3.5f + breath * 0.4f) * w, 2f * w - hipYaw * 0.15f, -0.8f * sinP * s);
            Vector3 neckNewP = r.Neck != null ? MoveChildInRootSpace(r.Neck, spine1OrigP, spine1NewP, chestDelta, headDelta) : spine1NewP;
            if (r.Head != null)
                MoveChildInRootSpace(r.Head, neckOrigP, neckNewP, headDelta, headDelta);

            // Legs: pure rigid-chain FK (Pelvis -> Thigh -> Calf -> Foot -> Toe0) using clean root-space pitch
            // so mid-shin trouser seams stay 100% locked with zero twist or separation.
            float lFootY = ApplyLeg(
                r.LThigh, r.LCalf, r.LFoot, r.LToe,
                pelvisP, pelvisNewP, pelvisDelta,
                phase, w, s, standNeutralPitchDeg: +4.5f);
            float rFootY = ApplyLeg(
                r.RThigh, r.RCalf, r.RFoot, r.RToe,
                pelvisP, pelvisNewP, pelvisDelta,
                phase + Mathf.PI, w, s, standNeutralPitchDeg: -3.5f);
            float lowestFootY = Mathf.Min(lFootY, rFootY);

            // Arms: smoothly bring from behind-the-back "stand" to hanging calmly at his sides with lively opposite swing.
            ApplyArm(
                r.LUpperArm, r.LForearm, r.LHand,
                spine1OrigP, spine1NewP, chestDelta,
                phase + Mathf.PI, w, s, sideSign: -1f, breath);
            ApplyArm(
                r.RUpperArm, r.RForearm, r.RHand,
                spine1OrigP, spine1NewP, chestDelta,
                phase, w, s, sideSign: +1f, breath);

            // Keep planted stance foot cleanly on the ground plane (y ~ 0.01m), shifting torso, legs AND arms together.
            if (lowestFootY < 0.005f || lowestFootY > 0.040f)
            {
                float clampTarget = Mathf.Clamp(lowestFootY, 0.008f, 0.028f);
                ShiftVertical(r, (clampTarget - lowestFootY) * w);
            }

            // Expressive trailing coat billow synced to his stride.
            if (r.CoatTails != null)
            {
                float coatPitch = (9.5f + 3.0f * Mathf.Abs(sinP)) * s + breath * 1.4f * w;
                float coatSway = 8.5f * sinP * s;
                for (int i = 0; i < r.CoatTails.Length; i++)
                {
                    var bone = r.CoatTails[i];
                    if (bone == null) continue;
                    float side = bone.localPosition.x >= 0f ? 1f : -1f;
                    bone.localRotation *= Quaternion.Euler(coatPitch, coatSway * side, 0f);
                }
            }
        }

        static Vector3 MoveChildInRootSpace(
            Transform child,
            Vector3 parentOrigP,
            Vector3 parentNewP,
            Quaternion parentDelta,
            Quaternion childDelta)
        {
            Vector3 offset = child.localPosition - parentOrigP;
            Vector3 newPos = parentNewP + parentDelta * offset;
            child.localPosition = newPos;
            child.localRotation = childDelta * child.localRotation;
            return newPos;
        }

        static float ApplyLeg(
            Transform thigh, Transform calf, Transform foot, Transform toe,
            Vector3 pelvisOrigP, Vector3 pelvisNewP, Quaternion pelvisDelta,
            float legPhase, float w, float s, float standNeutralPitchDeg)
        {
            if (thigh == null || calf == null || foot == null) return 0.01f;

            Vector3 pThigh0 = thigh.localPosition;
            Vector3 pCalf0 = calf.localPosition;
            Vector3 pFoot0 = foot.localPosition;
            Vector3 pToe0 = toe != null ? toe.localPosition : pFoot0 + new Vector3(0f, -0.17f, 0.19f);

            Quaternion qThigh0 = thigh.localRotation;
            Quaternion qCalf0 = calf.localRotation;
            Quaternion qFoot0 = foot.localRotation;
            Quaternion qToe0 = toe != null ? toe.localRotation : Quaternion.identity;

            Vector3 vThigh = pCalf0 - pThigh0;
            Vector3 vCalf = pFoot0 - pCalf0;
            Vector3 vFoot = pToe0 - pFoot0;

            Vector3 pThighNew = pelvisNewP + pelvisDelta * (pThigh0 - pelvisOrigP);

            // Purposeful, articulated stride readable from top-down camera: sin > 0 = forward swing, cos > 0 = knee lift.
            float sinL = Mathf.Sin(legPhase);
            float cosL = Mathf.Cos(legPhase);
            float swingLift = Mathf.Max(0f, cosL);

            float thighForwardDeg = standNeutralPitchDeg * w + 25.0f * sinL * s;
            float kneeBendDeg = (4.5f + 30.0f * swingLift + 9.0f * Mathf.Max(0f, -sinL)) * s;

            // Pure root-space pitch rotations: zero axial twist between Thigh, Calf, and Foot.
            Quaternion qHip = Quaternion.Euler(-thighForwardDeg, 0f, 0f) * pelvisDelta;
            Quaternion qKnee = Quaternion.Euler(kneeBendDeg, 0f, 0f);
            Quaternion qLower = qKnee * qHip;

            thigh.localPosition = pThighNew;
            thigh.localRotation = qHip * qThigh0;

            Vector3 pCalfNew = pThighNew + qHip * vThigh;
            calf.localPosition = pCalfNew;
            calf.localRotation = qLower * qCalf0;

            Vector3 pFootNew = pCalfNew + qLower * vCalf;
            foot.localPosition = pFootNew;
            foot.localRotation = qLower * qFoot0;

            Vector3 pToeNew = pFootNew + qLower * vFoot;
            if (toe != null)
            {
                toe.localPosition = pToeNew;
                toe.localRotation = qLower * qToe0;
            }

            return Mathf.Min(pFootNew.y - 0.165f, pToeNew.y);
        }

        static void ApplyArm(
            Transform upper, Transform forearm, Transform hand,
            Vector3 spine1OrigP, Vector3 spine1NewP, Quaternion chestDelta,
            float armPhase, float w, float s, float sideSign, float breath)
        {
            if (upper == null || forearm == null || hand == null) return;

            Vector3 pUpper0 = upper.localPosition;
            Vector3 pFore0 = forearm.localPosition;
            Vector3 pHand0 = hand.localPosition;

            Quaternion qUpper0 = upper.localRotation;
            Quaternion qFore0 = forearm.localRotation;
            Quaternion qHand0 = hand.localRotation;

            Vector3 vUpper = pFore0 - pUpper0;
            Vector3 vFore = pHand0 - pFore0;
            if (vUpper.sqrMagnitude < 1e-8f || vFore.sqrMagnitude < 1e-8f) return;

            Vector3 shOffset = pUpper0 - spine1OrigP;
            Vector3 pUpperNew = spine1NewP + chestDelta * shOffset;

            float sinA = Mathf.Sin(armPhase);
            float swingDeg = 17.0f * sinA * s;
            float elbowBendDeg = (14.0f + 8.0f * Mathf.Max(0f, sinA)) * s + 8.0f * w;

            Vector3 targetUpperDir = (Quaternion.Euler(-swingDeg, 0f, sideSign * (8.5f + breath * 1.0f)) * Vector3.down).normalized;
            Vector3 targetForeDir = (Quaternion.Euler(-swingDeg - elbowBendDeg, 0f, sideSign * 3.5f) * Vector3.down).normalized;

            Quaternion rUpperFull = Quaternion.FromToRotation(vUpper.normalized, targetUpperDir);
            Quaternion rUpper = Quaternion.Slerp(Quaternion.identity, rUpperFull, w);

            upper.localPosition = pUpperNew;
            upper.localRotation = rUpper * qUpper0;

            Vector3 pForeNew = pUpperNew + rUpper * vUpper;
            Vector3 vForeCarried = rUpper * vFore;
            Quaternion rForeFull = Quaternion.FromToRotation(vForeCarried.normalized, targetForeDir);
            Quaternion rFore = Quaternion.Slerp(Quaternion.identity, rForeFull, w);

            forearm.localPosition = pForeNew;
            forearm.localRotation = rFore * rUpper * qFore0;

            hand.localPosition = pForeNew + rFore * vForeCarried;
            hand.localRotation = rFore * rUpper * qHand0;
        }

        static void ShiftVertical(LiShuwenSlowWalkRig r, float dy)
        {
            if (!float.IsFinite(dy) || Mathf.Abs(dy) < 1e-4f) return;
            var d = new Vector3(0f, dy, 0f);
            if (r.Pelvis != null) r.Pelvis.localPosition += d;
            if (r.Spine != null) r.Spine.localPosition += d;
            if (r.Spine1 != null) r.Spine1.localPosition += d;
            if (r.Neck != null) r.Neck.localPosition += d;
            if (r.Head != null) r.Head.localPosition += d;
            if (r.LThigh != null) r.LThigh.localPosition += d;
            if (r.LCalf != null) r.LCalf.localPosition += d;
            if (r.LFoot != null) r.LFoot.localPosition += d;
            if (r.LToe != null) r.LToe.localPosition += d;
            if (r.RThigh != null) r.RThigh.localPosition += d;
            if (r.RCalf != null) r.RCalf.localPosition += d;
            if (r.RFoot != null) r.RFoot.localPosition += d;
            if (r.RToe != null) r.RToe.localPosition += d;
            if (r.LUpperArm != null) r.LUpperArm.localPosition += d;
            if (r.LForearm != null) r.LForearm.localPosition += d;
            if (r.LHand != null) r.LHand.localPosition += d;
            if (r.RUpperArm != null) r.RUpperArm.localPosition += d;
            if (r.RForearm != null) r.RForearm.localPosition += d;
            if (r.RHand != null) r.RHand.localPosition += d;
        }
    }
}
