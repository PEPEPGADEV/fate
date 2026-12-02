using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal const float VespaGuardShieldForwardOffset = -0.05f;
        internal const float VespaGuardShieldHeightOffset = 0.0f;
        internal const float VespaGuardShieldScale = 1.0f;
        const float VespaGuardBlendInTime = 0.09f;
        const float VespaGuardBlendOutTime = 0.13f;

        // Exact native katana-in-scabbard relative transform sampled from vespa.fbx harpoon clips.
        static readonly Vector3 KatanaInScabbardLocalPos = new Vector3(0.2058f, 0.0334f, 0.0376f);
        static readonly Quaternion KatanaInScabbardLocalRot = Quaternion.LookRotation(
            new Vector3(0.050f, -0.662f, -0.747f).normalized,
            new Vector3(0.000f, 0.748f, -0.663f).normalized);

        internal sealed class VespaGuardPoseState
        {
            public float Weight;
            public float Elapsed;
            public float BlockRecoil;

            public void Reset()
            {
                Weight = 0f;
                Elapsed = 0f;
                BlockRecoil = 0f;
            }
        }

        bool ShowVespaGuard(
            Entry e,
            VespaLoadoutView vv,
            Unit unit,
            bool usePredicted,
            bool hidden,
            bool casterVisible,
            Vector3 casterGround,
            Quaternion casterRot)
        {
            var g = VespaGuard.Of(unit);
            bool active = casterVisible && g != null && g.StanceActive && !unit.IsStunned
                && unit.Dash == null && unit.Casting == null
                && VespaCombo.Of(unit)?.Active != true;

            // Snap transform facing to exact guard direction while standing in stance.
            Quaternion shieldRot = casterRot;
            if (active && e.Transform != null)
            {
                var guardDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (guardDir.sqrMagnitude > 1e-6f)
                {
                    shieldRot = Quaternion.LookRotation(guardDir.normalized, Vector3.up);
                    e.Transform.rotation = shieldRot;
                }
            }

            var shieldFwd = shieldRot * Vector3.forward;
            var shieldPos = casterGround + shieldFwd * VespaGuardShieldForwardOffset + Vector3.up * VespaGuardShieldHeightOffset;

            bool spawned = SyncLoopEffect(ref vv.GuardHexShieldFx, active, AbilityVisual.VespaHexShieldMdx, unit.Id,
                shieldPos, shieldRot, destroyOnEnd: hidden || !unit.IsAlive);
            if (vv.GuardHexShieldFx != null && vv.GuardHexShieldFx.IsAlive)
            {
                if (spawned)
                    vv.GuardHexShieldFx.Scale = VespaGuardShieldScale;
                vv.GuardHexShieldFx.SetControlPoint(0, shieldPos, shieldRot);
            }

            if (g != null && NewVespaEvent(g.LastBlockTick, usePredicted, ref vv.SeenGuardBlockTick) && casterVisible)
            {
                vv.GuardPose.BlockRecoil = 1f;
                PlaySound(e, "Vespa/vespa_pierce_1_1", 0.90f);
                SpawnVespaLinearSlash(unit, shieldPos + Vector3.up * 0.45f, shieldRot, 8, 1.15f);
            }

            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;
            if (active)
            {
                vv.GuardPose.Weight = dt > 0f
                    ? Mathf.MoveTowards(vv.GuardPose.Weight, 1f, dt / VespaGuardBlendInTime)
                    : Mathf.Max(vv.GuardPose.Weight, 1f);
                vv.GuardPose.Elapsed += dt;
                if (vv.GuardPose.BlockRecoil > 0f)
                    vv.GuardPose.BlockRecoil = Mathf.Max(0f, vv.GuardPose.BlockRecoil - dt * 5.2f);

                // Keep a calm upright base animation underneath the LateUpdate guard pose.
                if (e.Animation != null)
                {
                    string baseClip = ResolveClip(e.Animation, "lancer2_idle_true") ?? ResolveClip(e.Animation, "lancer2_idle");
                    if (baseClip != null && (e.Clip != baseClip || !e.Animation.IsPlaying(baseClip)))
                    {
                        e.Clip = baseClip;
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                        e.Animation.CrossFade(baseClip, 0.08f, PlayMode.StopAll);
                    }
                    if (baseClip != null && e.Animation[baseClip] is AnimationState st)
                    {
                        st.wrapMode = WrapMode.Loop;
                        st.speed = 0.25f * unit.TimeScale;
                    }
                }
            }
            else
            {
                bool hardCancel = !casterVisible || unit.IsStunned || unit.Dash != null || unit.Casting != null
                    || VespaCombo.Of(unit)?.Active == true;
                if (hardCancel)
                    vv.GuardPose.Reset();
                else if (vv.GuardPose.Weight > 0f)
                {
                    vv.GuardPose.Weight = Mathf.MoveTowards(vv.GuardPose.Weight, 0f, dt / VespaGuardBlendOutTime);
                    vv.GuardPose.BlockRecoil = Mathf.Max(0f, vv.GuardPose.BlockRecoil - dt * 6f);
                }
            }

            return active;
        }

        bool StepVespaGuardPose(Entry e, VespaLoadoutView vv, Unit unit)
        {
            if (vv?.GuardPose == null || vv.GuardPose.Weight <= 0.001f) return false;
            ResolveVespaComboPoseRig(e, vv);
            var rig = vv.ComboPoseRig;
            if (rig == null || rig.Root == null) return false;

            ApplyVespaGuardPose(rig, vv.GuardPose.Weight, vv.GuardPose.Elapsed, vv.GuardPose.BlockRecoil);
            return true;
        }

        /// <summary>
        /// Defensive guard pose for Vespa T (Cautious Movement): upright side-angled stance with left shoulder
        /// leading forward, left arm extended straight ahead gripping the vertical black-and-gold sheathed katana
        /// in front of Vespa as a guard pillar, right arm tucked cleanly at his side, eyes locked straight forward.
        /// </summary>
        internal static void ApplyVespaGuardPose(VespaComboPoseRig r, float weight, float elapsed = 0f, float recoil = 0f)
        {
            if (r == null || r.Root == null) return;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(weight));
            if (w <= 0.001f) return;

            var rr = r.Root.rotation;
            var up = rr * Vector3.up;
            var right = rr * Vector3.right;
            var forward = rr * Vector3.forward;

            // Preserve stowed harpoon locked on Vespa's back in chest space (scabbard moves into Vespa's left hand).
            Transform harpoonAnchor = r.Chest != null ? r.Chest : r.Spine;
            bool hasHarpoonStow = r.Harpoon != null && harpoonAnchor != null;
            Vector3 harpoonLocalPos = default;
            Quaternion harpoonLocalRot = Quaternion.identity;
            if (hasHarpoonStow)
            {
                harpoonLocalPos = harpoonAnchor.InverseTransformPoint(r.Harpoon.position);
                harpoonLocalRot = Quaternion.Inverse(harpoonAnchor.rotation) * r.Harpoon.rotation;
            }

            float breath = Mathf.Sin(elapsed * 2.4f);
            float rec = Mathf.Clamp01(recoil);

            // True sideways fencing/Limbus guard stance matching Image 2:
            // body turned ~76 deg right so chest faces sideways (+X) and left shoulder aims straight at the target (+Z).
            RotateInRootSpace(r.Hips, r.Root, (-1.5f - rec * 3.5f) * w, 64f * w, (2.0f + rec * 2.5f) * w);
            RotateInRootSpace(r.Spine, r.Root, (-1.0f - rec * 2.0f + breath * 0.5f) * w, 6f * w, 0f);
            RotateInRootSpace(r.Chest, r.Root, (-1.0f - rec * 2.0f + breath * 0.7f) * w, 6f * w, 0f);

            // Counter-rotate neck & head back toward +Z so Vespa glares coldly straight over his extended left shoulder.
            RotateInRootSpace(r.Neck, r.Root, 2.0f * w, -28f * w, -1.0f * w);
            RotateInRootSpace(r.Head, r.Root, (4.0f + rec * 2.0f) * w, -46f * w, -2.5f * w);

            // Grounded composed sideways stance legs (left foot slightly forward toward +Z, right foot anchored cleanly).
            RotateInRootSpace(r.UpperLegL, r.Root, -2.5f * w, -10f * w, -2.0f * w);
            RotateInRootSpace(r.LowerLegL, r.Root, 4.0f * w, 0f, 0f);
            RotateInRootSpace(r.UpperLegR, r.Root, 2.5f * w, 8f * w, 2.0f * w);
            RotateInRootSpace(r.LowerLegR, r.Root, 3.0f * w, 0f, 0f);

            // Left arm: extended straight outward from the leading left shoulder directly along +Z toward the threat.
            RotateInRootSpace(r.ShoulderL, r.Root, (-3f - rec * 2f) * w, -6f * w, -3f * w);
            var upperArmLDir = new Vector3(-0.04f, 0.02f + breath * 0.012f, 0.999f).normalized;
            var lowerArmLDir = new Vector3(-0.02f, 0.01f + breath * 0.010f, 0.9997f).normalized;
            var handLDir = new Vector3(0.0f, 0.01f, 0.9999f).normalized;
            AimLeftArmBoneUp(r.UpperArmL, rr * upperArmLDir, w, rr, 1f);
            AimBoneUp(r.LowerArmL, rr * lowerArmLDir, w);
            AimBoneUp(r.HandL, rr * handLDir, w);
            RotateInRootSpace(r.HandL, r.Root, 0f, -6f * w, 0f);
            ApplyLeftHandFist(r, -0.95f * w);

            // Right arm: tucked cleanly down inside the cloak at Vespa's trailing right hip (matching Image 2).
            RotateInRootSpace(r.ShoulderR, r.Root, 2f * w, 6f * w, 0f);
            var upperArmRDir = new Vector3(-0.02f, -0.985f, -0.17f).normalized;
            var lowerArmRDir = new Vector3(-0.08f, -0.985f, -0.15f).normalized;
            AimBoneUp(r.UpperArmR, rr * upperArmRDir, w);
            AimBoneUp(r.LowerArmR, rr * lowerArmRDir, w);
            RotateInRootSpace(r.HandR, r.Root, 0f, -20f * w, 0f);

            // Cloak hangs cleanly back off the sideways silhouette, flaring on block recoil.
            BillowCoat(r, (6f + breath * 1.4f + rec * 18f) * w);

            // Restore stowed harpoon cleanly strapped across Vespa's back.
            if (hasHarpoonStow)
            {
                r.Harpoon.position = harpoonAnchor.TransformPoint(harpoonLocalPos);
                r.Harpoon.rotation = harpoonAnchor.rotation * harpoonLocalRot;
            }

            // Place the sheathed Katana (Mesh_Scabbard + Mesh_Blade seated inside it) squarely inside Vespa's closed
            // left fist, gripped by the scabbard just beneath the golden tsuba (hilt up, ~15 deg forward tilt like Image 2).
            // Verified on vespa.fbx: scabbard local X=0 is the mouth under the tsuba, local -X runs down the sheath to -1.173;
            // hand.L local (-0.005, 0.095, -0.042) is the dead-center of the closed palm/curled fingers.
            if (r.HandL != null && r.Katana != null)
            {
                var bladeDown = (rr * new Vector3(0.03f, -0.966f, 0.256f)).normalized;
                // Center of the cupped palm inside the curled left fingers (between proximal & intermediate knuckles).
                var fistCenter = r.HandL.TransformPoint(new Vector3(-0.006f, 0.068f, -0.014f));

                if (r.Scabbard != null)
                {
                    // scabbard local +X points UP (-bladeDown); orient curve/edge cleanly forward-right like Image 2.
                    var scabRight = -bladeDown;
                    var scabFwd = Vector3.ProjectOnPlane(forward, scabRight);
                    if (scabFwd.sqrMagnitude < 1e-4f) scabFwd = right;
                    else scabFwd.Normalize();
                    var scabUp = Vector3.Cross(scabFwd, scabRight).normalized;
                    // LookRotation(forward=+Z, up=+Y) gives +X = cross(+Y, +Z) = cross(scabUp, scabFwd) = scabRight.
                    var scabRot = Quaternion.LookRotation(scabFwd, scabUp);
                    // Grip on the wrapped scabbard 14 cm below the mouth/tsuba, centered on the scabbard cross-section.
                    var gripOffsetLocal = new Vector3(-0.14f, 0.015f, 0.015f);
                    var scabPos = fistCenter - scabRot * gripOffsetLocal;

                    r.Scabbard.position = Vector3.Lerp(r.Scabbard.position, scabPos, w);
                    r.Scabbard.rotation = Quaternion.Slerp(r.Scabbard.rotation, scabRot, w);

                    var katPos = r.Scabbard.TransformPoint(KatanaInScabbardLocalPos);
                    var katRot = r.Scabbard.rotation * KatanaInScabbardLocalRot;
                    r.Katana.position = Vector3.Lerp(r.Katana.position, katPos, w);
                    r.Katana.rotation = Quaternion.Slerp(r.Katana.rotation, katRot, w);
                }
                else
                {
                    var bladeSide = Vector3.ProjectOnPlane(right, bladeDown);
                    if (bladeSide.sqrMagnitude < 1e-4f) bladeSide = forward;
                    else bladeSide.Normalize();
                    var bladeEdge = Vector3.Cross(bladeSide, bladeDown).normalized;
                    var targetRot = Quaternion.LookRotation(bladeSide, bladeEdge);
                    var gripPos = fistCenter - bladeDown * 0.34f;

                    r.Katana.position = Vector3.Lerp(r.Katana.position, gripPos, w);
                    r.Katana.rotation = Quaternion.Slerp(r.Katana.rotation, targetRot, w);
                }
            }
        }
    }
}
