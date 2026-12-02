using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HwandoESwingDuration = 0.16f;
        const float HwandoEHoldDuration = 0.24f;
        const float HwandoEUnwindDuration = 0.16f;
        const float HwandoETotalDuration = HwandoESwingDuration + HwandoEHoldDuration + HwandoEUnwindDuration;

        const float HwandoWEndHoldDuration = 0.14f;
        const float HwandoWUnwindDuration = 0.13f;

        static readonly Color VespaKatanaRibbonGold = new Color(1.00f, 0.82f, 0.14f, 0.72f);

        internal enum VespaHwandoPoseMode : byte
        {
            None = 0,
            ECast = 1,
            ESlash = 2,
            WSlash = 3,
            DCast = 4,
            DSpin = 5,
        }

        internal sealed class VespaHwandoPoseState
        {
            public VespaHwandoPoseMode Mode;
            public float CastProgress;
            public float SlashElapsed;
            public float SlashDuration = HwandoESwingDuration;
            public int WSlashIndex;
            public float Weight;
            public bool RibbonEmitting;
            public bool JustTriggered;

            public bool IsActive => Mode != VespaHwandoPoseMode.None || Weight > 0.001f;

            public void TriggerSlash()
            {
                Mode = VespaHwandoPoseMode.ESlash;
                CastProgress = 1f;
                SlashElapsed = 0f;
                SlashDuration = HwandoESwingDuration;
                Weight = 1f;
                RibbonEmitting = true;
                JustTriggered = true;
            }

            public void TriggerWSlash(int slashIndex, float intervalSeconds)
            {
                Mode = VespaHwandoPoseMode.WSlash;
                WSlashIndex = slashIndex;
                SlashElapsed = 0f;
                SlashDuration = Mathf.Clamp(intervalSeconds * 0.88f, 0.10f, 0.15f);
                Weight = 1f;
                RibbonEmitting = true;
                JustTriggered = true;
            }

            public void TriggerDSpin(float spinDuration)
            {
                Mode = VespaHwandoPoseMode.DSpin;
                CastProgress = 1f;
                SlashElapsed = 0f;
                SlashDuration = Mathf.Clamp(spinDuration, 0.16f, 0.60f);
                Weight = 1f;
                RibbonEmitting = true;
                JustTriggered = true;
            }

            public void Reset()
            {
                Mode = VespaHwandoPoseMode.None;
                CastProgress = 0f;
                SlashElapsed = 0f;
                SlashDuration = HwandoESwingDuration;
                WSlashIndex = 0;
                Weight = 0f;
                RibbonEmitting = false;
                JustTriggered = false;
            }
        }

        bool ShowVespaHwandoEPose(Entry e, VespaLoadoutView vv, Unit unit, bool casterVisible)
        {
            var st = vv.HwandoPose;
            var wAb = VespaW.Of(unit);
            var dAb = VespaHwandoD.Of(unit);
            bool castingHwandoE = casterVisible && unit.Casting is VespaE && VespaTalents.HasHwando(unit) && !unit.IsStunned;
            bool castingHwandoD = casterVisible && unit.Casting is VespaHwandoD && VespaTalents.HasHwando(unit) && !unit.IsStunned;
            bool dSpinActive = casterVisible && dAb != null && dAb.SpinActive && !unit.IsStunned;
            bool wFlurryActive = casterVisible && wAb != null && wAb.FlurryActive && !unit.IsStunned;

            bool blockedByOther = !casterVisible || unit.IsStunned || unit.Dash != null
                || (unit.Casting != null && !(unit.Casting is VespaE) && !(unit.Casting is VespaHwandoD))
                || VespaCombo.Of(unit)?.Active == true
                || VespaGuard.Of(unit)?.StanceActive == true;

            if (blockedByOther)
            {
                st.Reset();
                SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: true);
                return false;
            }

            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;

            // 0a. Hwando D cast windup coil (0.15s) -> anticipation launch into 360-deg spin.
            if (castingHwandoD)
            {
                var dCast = (VespaHwandoD)unit.Casting;
                float total = Mathf.Max(0.05f, dCast.CastTimeFor(unit));
                st.Mode = VespaHwandoPoseMode.DCast;
                st.CastProgress = Mathf.Clamp01(1f - unit.CastRemaining / total);
                st.Weight = dt > 0f ? Mathf.MoveTowards(st.Weight, 1f, dt / 0.05f) : 1f;
                st.RibbonEmitting = st.CastProgress >= 0.82f;
                KeepGroundedHwandoBaseClip(e, unit);
                SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                return true;
            }

            // 0b. Sync mid-spin state if a remote client or fog reveal catches D spin already running.
            if (dSpinActive && st.Mode != VespaHwandoPoseMode.DSpin)
            {
                st.Mode = VespaHwandoPoseMode.DSpin;
                st.CastProgress = 1f;
                st.SlashDuration = Mathf.Clamp(dAb.SpinDuration, 0.16f, 0.60f);
                st.SlashElapsed = Mathf.Clamp(dAb.SpinDuration - dAb.SpinRemaining, 0f, st.SlashDuration);
                st.Weight = 1f;
                st.RibbonEmitting = true;
            }

            // 0c. Hwando D full 360-degree whirlwind katana slash + dramatic follow-through brake hold.
            if (st.Mode == VespaHwandoPoseMode.DSpin)
            {
                float spinDur = Mathf.Max(0.14f, st.SlashDuration);
                if (!dSpinActive && unit.MoveTarget != null && st.SlashElapsed >= spinDur)
                {
                    st.Mode = VespaHwandoPoseMode.None;
                    st.RibbonEmitting = false;
                }
                else
                {
                    if (st.JustTriggered) st.JustTriggered = false;
                    else st.SlashElapsed += dt;
                    if (dSpinActive)
                        st.SlashElapsed = Mathf.Min(st.SlashElapsed, spinDur);

                    float totalDur = spinDur + HwandoDEndHoldDuration + HwandoDUnwindDuration;
                    if (!dSpinActive && st.SlashElapsed >= totalDur)
                    {
                        st.Reset();
                        SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: false);
                        return false;
                    }
                    st.RibbonEmitting = st.SlashElapsed <= spinDur + 0.03f;
                    if (!dSpinActive && st.SlashElapsed > spinDur + HwandoDEndHoldDuration)
                    {
                        float u = (st.SlashElapsed - (spinDur + HwandoDEndHoldDuration)) / HwandoDUnwindDuration;
                        st.Weight = 1f - Mathf.Clamp01(u);
                    }
                    else
                    {
                        st.Weight = 1f;
                    }
                    KeepGroundedHwandoBaseClip(e, unit);
                    SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                    return dSpinActive || st.SlashElapsed < spinDur + HwandoDEndHoldDuration;
                }
            }

            // 1. Hwando E cast windup -> anticipation launch.
            if (castingHwandoE)
            {
                var eAb = (VespaE)unit.Casting;
                float total = Mathf.Max(0.05f, eAb.CastTimeFor(unit));
                st.Mode = VespaHwandoPoseMode.ECast;
                st.CastProgress = Mathf.Clamp01(1f - unit.CastRemaining / total);
                st.Weight = dt > 0f ? Mathf.MoveTowards(st.Weight, 1f, dt / 0.08f) : 1f;
                st.RibbonEmitting = st.CastProgress >= 0.94f;
                KeepGroundedHwandoBaseClip(e, unit);
                SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                return true;
            }

            // 2. Hwando E explosive horizontal cleave + dramatic follow-through hold.
            if (st.Mode == VespaHwandoPoseMode.ESlash)
            {
                if (unit.MoveTarget != null && st.SlashElapsed >= HwandoESwingDuration + 0.10f)
                {
                    st.Mode = VespaHwandoPoseMode.None;
                    st.RibbonEmitting = false;
                }
                else
                {
                    if (st.JustTriggered) st.JustTriggered = false;
                    else st.SlashElapsed += dt;
                    if (st.SlashElapsed >= HwandoETotalDuration)
                    {
                        st.Reset();
                        SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: false);
                        return false;
                    }
                    st.RibbonEmitting = st.SlashElapsed <= HwandoESwingDuration + 0.04f;
                    if (st.SlashElapsed > HwandoESwingDuration + HwandoEHoldDuration)
                    {
                        float u = (st.SlashElapsed - (HwandoESwingDuration + HwandoEHoldDuration)) / HwandoEUnwindDuration;
                        st.Weight = 1f - Mathf.Clamp01(u);
                    }
                    else
                    {
                        st.Weight = 1f;
                    }
                    KeepGroundedHwandoBaseClip(e, unit);
                    SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                    return st.SlashElapsed < HwandoESwingDuration + HwandoEHoldDuration;
                }
            }

            // 3. Hwando W chained multi-slash sword flurry (instant-snap cuts with zero CrossFade mush).
            if (st.Mode == VespaHwandoPoseMode.WSlash)
            {
                if (st.JustTriggered) st.JustTriggered = false;
                else st.SlashElapsed += dt;
                float swingDur = Mathf.Max(0.08f, st.SlashDuration);
                st.RibbonEmitting = st.SlashElapsed <= swingDur + 0.03f;

                if (wFlurryActive)
                {
                    st.Weight = 1f;
                    KeepGroundedHwandoBaseClip(e, unit);
                    SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                    return true;
                }

                // After final slash completes: crisp follow-through hold, then smooth unwind (breakable by Move).
                if (unit.MoveTarget != null && st.SlashElapsed >= swingDur + 0.06f)
                {
                    st.Mode = VespaHwandoPoseMode.None;
                    st.RibbonEmitting = false;
                }
                else
                {
                    float totalDur = swingDur + HwandoWEndHoldDuration + HwandoWUnwindDuration;
                    if (st.SlashElapsed >= totalDur)
                    {
                        st.Reset();
                        SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: false);
                        return false;
                    }
                    if (st.SlashElapsed > swingDur + HwandoWEndHoldDuration)
                    {
                        float u = (st.SlashElapsed - (swingDur + HwandoWEndHoldDuration)) / HwandoWUnwindDuration;
                        st.Weight = 1f - Mathf.Clamp01(u);
                    }
                    else
                    {
                        st.Weight = 1f;
                    }
                    KeepGroundedHwandoBaseClip(e, unit);
                    SyncVespaKatanaRibbon(vv, unit, st.RibbonEmitting, clear: false);
                    return st.SlashElapsed < swingDur + HwandoWEndHoldDuration;
                }
            }

            // 4. Waiting in initial 0.06s beat before W slash #0: drop into coiled ready stance immediately.
            if (wFlurryActive)
            {
                st.CastProgress = 0.84f;
                st.Weight = dt > 0f ? Mathf.MoveTowards(st.Weight, 1f, dt / 0.05f) : 1f;
                KeepGroundedHwandoBaseClip(e, unit);
                SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: false);
                return true;
            }

            // 5. Smooth fade-out after cancellation or move-out.
            st.RibbonEmitting = false;
            if (st.Weight > 0f)
                st.Weight = dt > 0f ? Mathf.MoveTowards(st.Weight, 0f, dt / 0.11f) : 0f;
            SyncVespaKatanaRibbon(vv, unit, emitting: false, clear: false);
            return false;
        }

        static void KeepGroundedHwandoBaseClip(Entry e, Unit unit)
        {
            if (e.Animation == null) return;
            // lancer2_idle_true keeps Vespa centered, upright, grounded, katana in hand.R, and harpoon stowed on back.
            string baseClip = ResolveClip(e.Animation, "lancer2_idle_true") ?? ResolveClip(e.Animation, "lancer2_idle");
            if (baseClip == null) return;
            if (e.Clip != baseClip || !e.Animation.IsPlaying(baseClip))
            {
                e.Clip = baseClip;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                // Instant play (no slow CrossFade) so procedural sword poses read cleanly from frame 1.
                e.Animation.Play(baseClip, PlayMode.StopAll);
            }
            if (e.Animation[baseClip] is AnimationState animState)
            {
                animState.wrapMode = WrapMode.Loop;
                animState.speed = 0.12f * unit.TimeScale;
            }
        }

        static void SyncVespaKatanaRibbon(VespaLoadoutView vv, Unit unit, bool emitting, bool clear)
        {
            if (vv.HwandoBladeRibbon == null) return;
            vv.HwandoBladeRibbon.TimeScale = unit?.TimeScale ?? 1f;
            if (clear)
            {
                vv.HwandoBladeRibbon.Emitting = false;
                vv.HwandoBladeRibbon.Clear();
                return;
            }
            if (emitting && !vv.HwandoBladeRibbon.Emitting)
                vv.HwandoBladeRibbon.BreakStrip();
            vv.HwandoBladeRibbon.Emitting = emitting;
        }

        static void EnsureVespaKatanaRibbon(VespaLoadoutView vv, VespaComboPoseRig rig, Unit unit)
        {
            if (vv.HwandoBladeRibbon != null && vv.HwandoBladeRibbon.IsAlive) return;
            if (rig?.Katana == null) return;
            if (vv.HwandoBladeBase == null)
            {
                var baseGo = new GameObject("HwandoBladeBase");
                baseGo.transform.SetParent(rig.Katana, false);
                baseGo.transform.localPosition = new Vector3(0.55f, 0f, 0.02f);
                vv.HwandoBladeBase = baseGo.transform;
            }
            if (vv.HwandoBladeTip == null)
            {
                var tipGo = new GameObject("HwandoBladeTip");
                tipGo.transform.SetParent(rig.Katana, false);
                tipGo.transform.localPosition = new Vector3(1.38f, 0f, 0.04f);
                vv.HwandoBladeTip = tipGo.transform;
            }
            var ribbon = VfxPlayer.CreateBladeRibbon(
                vv.HwandoBladeBase,
                vv.HwandoBladeTip,
                texturePath: "textures/ribbonblur1",
                lifeSpan: 0.11f,
                emissionRate: 120f,
                alpha: 0.72f,
                baseLerp: 0f,
                tipLerp: 1f);
            if (ribbon != null)
            {
                ribbon.Color = VespaKatanaRibbonGold;
                ribbon.Emitting = vv.HwandoPose.RibbonEmitting;
                ribbon.TimeScale = unit?.TimeScale ?? 1f;
                vv.HwandoBladeRibbon = ribbon;
            }
        }

        bool StepVespaHwandoEPose(Entry e, VespaLoadoutView vv, Unit unit)
        {
            var st = vv?.HwandoPose;
            if (st == null || st.Weight <= 0.001f) return false;
            ResolveVespaComboPoseRig(e, vv);
            var rig = vv.ComboPoseRig;
            if (rig == null || rig.Root == null) return false;

            EnsureVespaKatanaRibbon(vv, rig, unit);

            if (st.Mode == VespaHwandoPoseMode.DCast || st.Mode == VespaHwandoPoseMode.DSpin)
                ApplyVespaHwandoDSpinPose(rig, st);
            else if (st.Mode == VespaHwandoPoseMode.WSlash)
                ApplyVespaHwandoWSlashPose(rig, st);
            else
                ApplyVespaHwandoEPose(rig, st);
            return true;
        }

        /// <summary>
        /// Aims Vespa's actual 1.35m katana blade tip (-hand.R.right) along <paramref name="tipDirWorld"/>
        /// and the sharp cutting edge (+hand.R.up) along <paramref name="edgeDirWorld"/>.
        /// Verified against Mesh_Blade in vespa.fbx (blade runs +X in katana local space = -X in hand.R local space).
        /// </summary>
        static void AimKatanaHand(Transform handR, Vector3 tipDirWorld, Vector3 edgeDirWorld, float weight)
        {
            if (handR == null || weight <= 0.001f || tipDirWorld.sqrMagnitude < 1e-6f) return;
            var tip = tipDirWorld.normalized;
            var edge = Vector3.ProjectOnPlane(edgeDirWorld, tip);
            if (edge.sqrMagnitude < 1e-4f)
                edge = Vector3.ProjectOnPlane(Vector3.up, tip);
            if (edge.sqrMagnitude < 1e-4f)
                edge = Vector3.ProjectOnPlane(Vector3.forward, tip);
            edge.Normalize();
            // Unity left-handed LookRotation(fwd, up) gives right = cross(up, fwd).
            // Setting fwd = cross(-tip, edge) gives right = cross(edge, cross(-tip, edge)) = -tip -> -right = +tip!
            var fwd = Vector3.Cross(-tip, edge);
            if (fwd.sqrMagnitude < 1e-6f) return;
            var targetRot = Quaternion.LookRotation(fwd.normalized, edge);
            handR.rotation = weight >= 0.999f ? targetRot : Quaternion.Slerp(handR.rotation, targetRot, weight);
        }

        static Vector3 SlerpArc3(Vector3 start, Vector3 mid, Vector3 end, float t)
        {
            t = Mathf.Clamp01(t);
            return t <= 0.5f
                ? Vector3.Slerp(start, mid, t * 2f)
                : Vector3.Slerp(mid, end, (t - 0.5f) * 2f);
        }

        static void BeginHwandoHarpoonStow(VespaComboPoseRig r, out Transform anchor, out Vector3 localPos, out Quaternion localRot)
        {
            anchor = r.Chest != null ? r.Chest : r.Spine;
            if (r.Harpoon != null && anchor != null)
            {
                localPos = anchor.InverseTransformPoint(r.Harpoon.position);
                localRot = Quaternion.Inverse(anchor.rotation) * r.Harpoon.rotation;
            }
            else
            {
                anchor = null;
                localPos = default;
                localRot = Quaternion.identity;
            }
        }

        static void EndHwandoHarpoonStow(VespaComboPoseRig r, Transform anchor, Vector3 localPos, Quaternion localRot)
        {
            if (r.Harpoon != null && anchor != null)
            {
                r.Harpoon.position = anchor.TransformPoint(localPos);
                r.Harpoon.rotation = anchor.rotation * localRot;
            }
        }

        /// <summary>
        /// Places Vespa's left hand physically on a world target (e.g. the lower katana tsuka) using
        /// analytical 2-bone arm IK while keeping natural elbow orientation and clean left-arm twist.
        /// </summary>
        static void SolveLeftArmTwoBoneIK(VespaComboPoseRig r, Vector3 targetWorld, Vector3 poleDirWorld, Quaternion rootRot, float weight)
        {
            if (r.UpperArmL == null || r.LowerArmL == null || r.HandL == null || weight <= 0.001f) return;
            Vector3 shoulder = r.UpperArmL.position;
            float len1 = Vector3.Distance(shoulder, r.LowerArmL.position);
            float len2 = Vector3.Distance(r.LowerArmL.position, r.HandL.position);
            if (len1 < 0.01f || len2 < 0.01f) return;

            Vector3 toTarget = targetWorld - shoulder;
            float maxReach = (len1 + len2) * 0.992f;
            float minReach = Mathf.Abs(len1 - len2) + 0.02f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            Vector3 dir = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : rootRot * Vector3.forward;

            Vector3 bendDir = Vector3.ProjectOnPlane(poleDirWorld, dir);
            if (bendDir.sqrMagnitude < 1e-4f)
                bendDir = Vector3.ProjectOnPlane(rootRot * Vector3.down, dir);
            bendDir.Normalize();

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 upperDir = (dir * cosA + bendDir * sinA).normalized;
            Vector3 elbowPos = shoulder + upperDir * len1;
            Vector3 lowerDir = (targetWorld - elbowPos);
            lowerDir = lowerDir.sqrMagnitude > 1e-6f ? lowerDir.normalized : upperDir;

            AimLeftArmBoneUp(r.UpperArmL, upperDir, weight, rootRot, 1f);
            AimBoneUp(r.LowerArmL, lowerDir, weight);
        }

        /// <summary>
        /// Authentic two-handed Hwando / Hasso-no-Kamae master cleave for Hwando E:
        /// 1) Bent-elbow two-handed Hasso-no-Kamae coil — hilt held tightly by right shoulder/collarbone,
        ///    left hand physically gripping the lower tsuka via 2-bone IK, blade angled high-back over right shoulder;
        /// 2) Kinetic-chain launch at 84..100% cast (hips & hands drive forward-down, blade lags slightly then whips);
        /// 3) Explosive two-handed diagonal-to-horizontal power cleave finishing low-left with planted boots and flaring coat.
        /// </summary>
        internal static void ApplyVespaHwandoEPose(VespaComboPoseRig r, VespaHwandoPoseState st)
        {
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st.Weight));
            if (w <= 0.001f) return;

            var rr = r.Root.rotation;
            var up = rr * Vector3.up;
            var forward = rr * Vector3.forward;

            BeginHwandoHarpoonStow(r, out var harpoonAnchor, out var harpoonLocalPos, out var harpoonLocalRot);

            float coilT;
            float swingT;
            float holdDrift = 0f;
            float chargeTremor = 0f;

            if (st.Mode == VespaHwandoPoseMode.ECast || st.Mode == VespaHwandoPoseMode.None)
            {
                float p = Mathf.Clamp01(st.CastProgress);
                if (p < 0.84f)
                {
                    coilT = Mathf.SmoothStep(0f, 1f, p / 0.84f);
                    swingT = 0f;
                    if (p > 0.52f)
                        chargeTremor = Mathf.Sin(p * 65f) * 1.1f * ((p - 0.52f) / 0.32f);
                }
                else
                {
                    // Last 16% of cast initiates the kinetic-chain hip/hand drop into the cleave.
                    coilT = 1f;
                    float pre = (p - 0.84f) / 0.16f;
                    swingT = 0.16f * pre * pre;
                }
            }
            else
            {
                coilT = 1f;
                float raw = Mathf.Clamp01(st.SlashElapsed / HwandoESwingDuration);
                float s = raw * raw * (3f - 2f * raw);
                swingT = Mathf.Lerp(0.16f, 1f, s);
                if (st.SlashElapsed > HwandoESwingDuration)
                {
                    float holdU = Mathf.Clamp01((st.SlashElapsed - HwandoESwingDuration) / HwandoEHoldDuration);
                    holdDrift = Mathf.SmoothStep(0f, 1f, holdU);
                }
            }

            // Grounded sword-master stance: settled center of gravity during Hasso coil, driving forward into the cut.
            float hipsDrop = -(0.11f * coilT + 0.06f * swingT) * w;
            float hipsLunge = (-0.05f * coilT + 0.28f * swingT) * w;
            if (r.Hips != null)
                r.Hips.position += up * hipsDrop + forward * hipsLunge;

            // Balanced kenjutsu torso coil (+70 deg total right) -> explosive full-body cleave (-80 deg total left).
            float hipsYaw = Mathf.Lerp(0f, 38f, coilT) + Mathf.Lerp(0f, -80f, swingT) - 4f * holdDrift;
            float spineYaw = Mathf.Lerp(0f, 14f, coilT) + Mathf.Lerp(0f, -30f, swingT) - 2f * holdDrift;
            float chestYaw = Mathf.Lerp(0f, 18f, coilT) + Mathf.Lerp(0f, -40f, swingT) - 2f * holdDrift;
            float spinePitch = Mathf.Lerp(0f, 8f, coilT) + Mathf.Lerp(0f, 14f, swingT);
            float chestPitch = Mathf.Lerp(0f, 6f, coilT) + Mathf.Lerp(0f, 12f, swingT);
            float hipsRoll = Mathf.Lerp(0f, -5f, coilT) + Mathf.Lerp(0f, 11f, swingT);

            RotateInRootSpace(r.Hips, r.Root, (3f * coilT + 5f * swingT) * w, hipsYaw * w, hipsRoll * w);
            RotateInRootSpace(r.Spine, r.Root, spinePitch * w, spineYaw * w, 0f);
            RotateInRootSpace(r.Chest, r.Root, (chestPitch + chargeTremor * 0.35f) * w, (chestYaw + chargeTremor) * w, 0f);

            // Chin tucked, eyes locked fiercely on target throughout the entire cut.
            float totalYaw = hipsYaw + spineYaw + chestYaw;
            RotateInRootSpace(r.Neck, r.Root, (-6f * coilT - 6f * swingT) * w, -totalYaw * 0.38f * w, 0f);
            RotateInRootSpace(r.Head, r.Root, (-11f * coilT - 15f * swingT) * w, -totalYaw * 0.62f * w, -hipsRoll * 0.45f * w);

            // Grounded lunge legs: both boots planted solidly on the floor.
            float legLPitch = Mathf.Lerp(0f, -24f, coilT) + Mathf.Lerp(0f, -18f, swingT);
            float kneeLPitch = Mathf.Lerp(0f, 32f, coilT) + Mathf.Lerp(0f, 22f, swingT);
            float legRPitch = Mathf.Lerp(0f, 14f, coilT) + Mathf.Lerp(0f, 9f, swingT);
            float kneeRPitch = Mathf.Lerp(0f, 10f, coilT) + Mathf.Lerp(0f, 2f, swingT);
            RotateInRootSpace(r.UpperLegL, r.Root, legLPitch * w, -hipsYaw * 0.50f * w, -5f * w);
            RotateInRootSpace(r.LowerLegL, r.Root, kneeLPitch * w, 0f, 0f);
            RotateInRootSpace(r.UpperLegR, r.Root, legRPitch * w, -hipsYaw * 0.44f * w, 5f * w);
            RotateInRootSpace(r.LowerLegR, r.Root, kneeRPitch * w, 0f, 0f);

            // Right arm: authentic Hasso-no-Kamae guard (hilt cleanly beside right shoulder, face unobstructed)
            // -> athletic two-handed chest-height cleave -> tight two-handed low-left follow-through!
            var armLoad = new Vector3(0.58f, -0.44f, 0.68f).normalized;
            var armMid = new Vector3(0.18f, -0.24f, 0.95f).normalized;
            var armEnd = new Vector3(-0.44f, -0.60f, 0.66f).normalized;

            var foreLoad = new Vector3(0.12f, 0.84f, 0.53f).normalized;
            var foreMid = new Vector3(-0.22f, -0.06f, 0.97f).normalized;
            var foreEnd = new Vector3(-0.62f, -0.34f, 0.71f).normalized;

            // Katana blade: poised high-back over right shoulder (Hasso) -> slicing flat-wide across target -> finished low-left!
            var bladeLoad = new Vector3(0.28f, 0.74f, -0.61f).normalized;
            var bladeMid = new Vector3(-0.10f, -0.04f, 0.994f).normalized;
            var bladeEnd = new Vector3(-0.88f, -0.20f, -0.43f).normalized;

            // Sharp cutting edge leads the cut plane at every single frame.
            var edgeLoad = new Vector3(-0.12f, 0.64f, 0.76f).normalized;
            var edgeMid = new Vector3(-0.99f, -0.10f, -0.08f).normalized;
            var edgeEnd = new Vector3(-0.42f, -0.22f, -0.88f).normalized;

            // Kinetic-chain wrist whip: arms drive slightly ahead of blade tip so the cut snaps with real weight!
            float bladeSwingT = swingT <= 0f ? 0f : Mathf.Pow(swingT, 1.15f);
            Vector3 curUpperR = SlerpArc3(armLoad, armMid, armEnd, swingT);
            Vector3 curLowerR = SlerpArc3(foreLoad, foreMid, foreEnd, swingT);
            Vector3 curBladeTip = SlerpArc3(bladeLoad, bladeMid, bladeEnd, bladeSwingT);
            Vector3 curBladeEdge = SlerpArc3(edgeLoad, edgeMid, edgeEnd, bladeSwingT);

            float armWeight = w * Mathf.Lerp(0.30f, 1.0f, coilT);
            RotateInRootSpace(r.ShoulderR, r.Root, (-6f + 10f * swingT) * w, Mathf.Lerp(10f, -22f, swingT) * w, 0f);
            AimBoneUp(r.UpperArmR, rr * curUpperR, armWeight);
            AimBoneUp(r.LowerArmR, rr * curLowerR, armWeight);
            AimKatanaHand(r.HandR, rr * curBladeTip, rr * curBladeEdge, armWeight);

            // Left arm: genuine two-handed grip on the lower katana tsuka via 2-bone IK throughout coil, cleave, and follow-through!
            RotateInRootSpace(r.ShoulderL, r.Root, (-4f + 8f * swingT) * w, Mathf.Lerp(26f, -10f, swingT) * w, 0f);
            if (r.Katana != null)
            {
                // Lower tsuka pommel sits at katana local (-0.15, 0, 0).
                Vector3 pommelGrip = r.Katana.TransformPoint(new Vector3(-0.14f, 0f, -0.01f));
                Vector3 poleWorld = rr * Vector3.Slerp(new Vector3(-0.62f, -0.74f, 0.26f), new Vector3(-0.78f, -0.58f, -0.22f), swingT);
                SolveLeftArmTwoBoneIK(r, pommelGrip, poleWorld, rr, armWeight);
                if (r.HandL != null)
                {
                    // Orient left palm to wrap cleanly around the tsuka right below HandR.
                    Vector3 bladeAxis = r.Katana.TransformDirection(Vector3.right);
                    Vector3 edgeAxis = r.Katana.TransformDirection(Vector3.forward);
                    Vector3 handLFwd = Vector3.Cross(bladeAxis, edgeAxis);
                    if (handLFwd.sqrMagnitude > 1e-6f)
                    {
                        var targetLRot = Quaternion.LookRotation(handLFwd.normalized, edgeAxis.normalized);
                        r.HandL.rotation = armWeight >= 0.999f ? targetLRot : Quaternion.Slerp(r.HandL.rotation, targetLRot, armWeight);
                    }
                }
            }
            ApplyLeftHandFist(r, -0.95f * w);

            // Coat flares hard on the cleave, settling gently during hold.
            float coatAngle = (12f * coilT + 28f * swingT * (1f - 0.50f * holdDrift)) * w;
            BillowCoat(r, coatAngle);

            EndHwandoHarpoonStow(r, harpoonAnchor, harpoonLocalPos, harpoonLocalRot);
        }

        /// <summary>
        /// Chained 4-cut anime sword flurry for Hwando W:
        /// Slash 0: Forehand horizontal (Right -> Left)
        /// Slash 1: Low-to-high backhand rising diagonal (Left-Low -> Right-High)
        /// Slash 2: High-to-low diagonal chop (Right-High -> Left-Low)
        /// Slash 3: Full-power reverse horizontal finisher (Left -> Far-Right)
        /// Each cut chains directly with grounded stance, bent martial left-arm guard, and crisp katana ribbon.
        /// </summary>
        internal static void ApplyVespaHwandoWSlashPose(VespaComboPoseRig r, VespaHwandoPoseState st)
        {
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st.Weight));
            if (w <= 0.001f) return;

            var rr = r.Root.rotation;
            var up = rr * Vector3.up;
            var forward = rr * Vector3.forward;

            BeginHwandoHarpoonStow(r, out var harpoonAnchor, out var harpoonLocalPos, out var harpoonLocalRot);

            float dur = Mathf.Max(0.08f, st.SlashDuration);
            float raw = Mathf.Clamp01(st.SlashElapsed / dur);
            // Smooth, balanced S-curve so every cut sweeps cleanly across the front with a silky-curved blade ribbon.
            float s = raw * raw * (3f - 2f * raw);
            float u = Mathf.Lerp(raw, s, 0.65f);

            int pattern = st.WSlashIndex & 3;
            float yawStart, yawEnd, pitchStart, pitchEnd, rollStart, rollEnd;
            float dropStart, dropEnd, lungeStart, lungeEnd;
            Vector3 armA, armM, armB;
            Vector3 bladeA, bladeM, bladeB;
            Vector3 edgeA, edgeM, edgeB;
            Vector3 armLA, armLB, foreLA, foreLB;

            switch (pattern)
            {
                case 0: // Forehand horizontal: Right -> Left
                    yawStart = 64f; yawEnd = -62f;
                    pitchStart = 12f; pitchEnd = 22f;
                    rollStart = -8f; rollEnd = 12f;
                    dropStart = -0.14f; dropEnd = -0.17f;
                    lungeStart = 0.02f; lungeEnd = 0.24f;
                    armA = new Vector3(0.86f, 0.14f, -0.49f).normalized;
                    armM = new Vector3(0.08f, 0.00f, 0.996f).normalized;
                    armB = new Vector3(-0.90f, -0.08f, 0.43f).normalized;
                    bladeA = new Vector3(0.90f, 0.16f, -0.40f).normalized;
                    bladeM = new Vector3(-0.04f, -0.02f, 0.999f).normalized;
                    bladeB = new Vector3(-0.88f, 0.04f, -0.47f).normalized;
                    edgeA = new Vector3(0.40f, -0.08f, 0.91f).normalized;
                    edgeM = new Vector3(-0.99f, -0.06f, -0.04f).normalized;
                    edgeB = new Vector3(-0.46f, 0.10f, -0.88f).normalized;
                    armLA = new Vector3(-0.46f, -0.62f, 0.63f).normalized;
                    foreLA = new Vector3(0.36f, -0.18f, 0.91f).normalized;
                    armLB = new Vector3(-0.60f, -0.58f, -0.55f).normalized;
                    foreLB = new Vector3(-0.54f, -0.42f, -0.73f).normalized;
                    break;
                case 1: // Low-to-high backhand rising diagonal: Left-Low -> Right-High
                    yawStart = -62f; yawEnd = 62f;
                    pitchStart = 24f; pitchEnd = 8f;
                    rollStart = 12f; rollEnd = -12f;
                    dropStart = -0.19f; dropEnd = -0.09f;
                    lungeStart = 0.06f; lungeEnd = 0.22f;
                    armA = new Vector3(-0.74f, -0.56f, 0.37f).normalized;
                    armM = new Vector3(-0.04f, -0.04f, 0.998f).normalized;
                    armB = new Vector3(0.84f, 0.36f, 0.40f).normalized;
                    bladeA = new Vector3(-0.76f, -0.60f, 0.24f).normalized;
                    bladeM = new Vector3(0.06f, 0.06f, 0.996f).normalized;
                    bladeB = new Vector3(0.86f, 0.36f, -0.36f).normalized;
                    edgeA = new Vector3(0.42f, 0.56f, 0.71f).normalized;
                    edgeM = new Vector3(0.90f, 0.43f, -0.06f).normalized;
                    edgeB = new Vector3(0.38f, 0.44f, -0.81f).normalized;
                    armLA = new Vector3(-0.58f, -0.56f, -0.59f).normalized;
                    foreLA = new Vector3(-0.50f, -0.42f, -0.76f).normalized;
                    armLB = new Vector3(-0.48f, -0.62f, 0.62f).normalized;
                    foreLB = new Vector3(0.32f, -0.22f, 0.92f).normalized;
                    break;
                case 2: // High-to-low diagonal chop: Right-High -> Left-Low
                    yawStart = 58f; yawEnd = -58f;
                    pitchStart = 6f; pitchEnd = 26f;
                    rollStart = -12f; rollEnd = 14f;
                    dropStart = -0.09f; dropEnd = -0.21f;
                    lungeStart = 0.04f; lungeEnd = 0.26f;
                    armA = new Vector3(0.76f, 0.48f, -0.44f).normalized;
                    armM = new Vector3(0.04f, 0.08f, 0.996f).normalized;
                    armB = new Vector3(-0.78f, -0.50f, 0.38f).normalized;
                    bladeA = new Vector3(0.80f, 0.48f, -0.36f).normalized;
                    bladeM = new Vector3(-0.06f, 0.06f, 0.996f).normalized;
                    bladeB = new Vector3(-0.80f, -0.54f, -0.26f).normalized;
                    edgeA = new Vector3(-0.22f, -0.54f, 0.81f).normalized;
                    edgeM = new Vector3(-0.82f, -0.57f, -0.04f).normalized;
                    edgeB = new Vector3(-0.34f, -0.46f, -0.82f).normalized;
                    armLA = new Vector3(-0.48f, -0.62f, 0.62f).normalized;
                    foreLA = new Vector3(0.36f, -0.18f, 0.91f).normalized;
                    armLB = new Vector3(-0.62f, -0.56f, -0.55f).normalized;
                    foreLB = new Vector3(-0.54f, -0.42f, -0.73f).normalized;
                    break;
                default: // Case 3: Full-power reverse horizontal finisher Left -> Far-Right
                    yawStart = -66f; yawEnd = 74f;
                    pitchStart = 20f; pitchEnd = 14f;
                    rollStart = 12f; rollEnd = -14f;
                    dropStart = -0.18f; dropEnd = -0.14f;
                    lungeStart = 0.04f; lungeEnd = 0.30f;
                    armA = new Vector3(-0.88f, -0.18f, 0.44f).normalized;
                    armM = new Vector3(0.02f, 0.00f, 1.00f).normalized;
                    armB = new Vector3(0.92f, 0.08f, -0.38f).normalized;
                    bladeA = new Vector3(-0.88f, -0.14f, 0.45f).normalized;
                    bladeM = new Vector3(0.06f, 0.02f, 0.998f).normalized;
                    bladeB = new Vector3(0.90f, 0.12f, -0.42f).normalized;
                    edgeA = new Vector3(0.46f, 0.06f, 0.88f).normalized;
                    edgeM = new Vector3(0.99f, 0.06f, -0.06f).normalized;
                    edgeB = new Vector3(0.42f, 0.08f, -0.90f).normalized;
                    armLA = new Vector3(-0.60f, -0.56f, -0.57f).normalized;
                    foreLA = new Vector3(-0.52f, -0.40f, -0.75f).normalized;
                    armLB = new Vector3(-0.48f, -0.62f, 0.62f).normalized;
                    foreLB = new Vector3(0.34f, -0.20f, 0.92f).normalized;
                    break;
            }

            float hipsDrop = Mathf.Lerp(dropStart, dropEnd, u) * w;
            float hipsLunge = Mathf.Lerp(lungeStart, lungeEnd, u) * w;
            if (r.Hips != null)
                r.Hips.position += up * hipsDrop + forward * hipsLunge;

            float hipsYaw = Mathf.Lerp(yawStart, yawEnd, u) * 0.62f;
            float spineYaw = Mathf.Lerp(yawStart, yawEnd, u) * 0.20f;
            float chestYaw = Mathf.Lerp(yawStart, yawEnd, u) * 0.28f;
            float pitch = Mathf.Lerp(pitchStart, pitchEnd, u);
            float roll = Mathf.Lerp(rollStart, rollEnd, u);

            RotateInRootSpace(r.Hips, r.Root, 5f * w, hipsYaw * w, roll * w);
            RotateInRootSpace(r.Spine, r.Root, (pitch * 0.55f) * w, spineYaw * w, 0f);
            RotateInRootSpace(r.Chest, r.Root, (pitch * 0.45f) * w, chestYaw * w, 0f);

            float totalYaw = hipsYaw + spineYaw + chestYaw;
            RotateInRootSpace(r.Neck, r.Root, -8f * w, -totalYaw * 0.36f * w, 0f);
            RotateInRootSpace(r.Head, r.Root, -18f * w, -totalYaw * 0.62f * w, -roll * 0.45f * w);

            // Grounded combat lunge legs: front knee bent, back leg extended cleanly so BOTH boots stay planted on ground.
            RotateInRootSpace(r.UpperLegL, r.Root, -34f * w, -hipsYaw * 0.48f * w, -5f * w);
            RotateInRootSpace(r.LowerLegL, r.Root, 44f * w, 0f, 0f);
            RotateInRootSpace(r.UpperLegR, r.Root, 18f * w, -hipsYaw * 0.42f * w, 5f * w);
            RotateInRootSpace(r.LowerLegR, r.Root, 10f * w, 0f, 0f);

            // Full-extension arm + katana blade sweep!
            Vector3 curArmR = SlerpArc3(armA, armM, armB, u);
            Vector3 curBladeTip = SlerpArc3(bladeA, bladeM, bladeB, u);
            Vector3 curBladeEdge = SlerpArc3(edgeA, edgeM, edgeB, u);

            RotateInRootSpace(r.ShoulderR, r.Root, 4f * w, Mathf.Lerp(yawStart, yawEnd, u) * 0.22f * w, 0f);
            AimBoneUp(r.UpperArmR, rr * curArmR, w);
            AimBoneUp(r.LowerArmR, rr * curArmR, w);
            AimKatanaHand(r.HandR, rr * curBladeTip, rr * curBladeEdge, w);

            Vector3 curArmL = Vector3.Slerp(armLA, armLB, u);
            Vector3 curForeL = Vector3.Slerp(foreLA, foreLB, u);
            RotateInRootSpace(r.ShoulderL, r.Root, 2f * w, -Mathf.Lerp(yawStart, yawEnd, u) * 0.16f * w, 0f);
            AimLeftArmBoneUp(r.UpperArmL, rr * curArmL, w, rr, 1f);
            AimBoneUp(r.LowerArmL, rr * curForeL, w);
            ApplyLeftHandFist(r, -0.80f * w);

            BillowCoat(r, (18f + 14f * Mathf.Sin(u * Mathf.PI)) * w);

            EndHwandoHarpoonStow(r, harpoonAnchor, harpoonLocalPos, harpoonLocalRot);
        }
    }
}
