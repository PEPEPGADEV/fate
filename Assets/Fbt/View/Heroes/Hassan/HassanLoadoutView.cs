using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Standalone View presentation controller for Hassan of the Cursed Arm (<see cref="Loadouts.Hassan"/>):
    /// 3 runtime forms (<c>s01</c> Cloaked / <c>s02</c> Uncloaked / <c>s03</c> Shaytan), authentic clip mapping,
    /// Cursed Transplant unseal, claw carving, left-hand 3-dirk shotgun &amp; Ragged Stitch finisher (<c>E</c>),
    /// elongated Shaytan grasp (<c>T</c>), and Zabaniya stretched-arm capture + pulsing Ethereal Mirror-Heart (<c>R</c> / <c>G</c>).
    /// </summary>
    internal sealed class HassanLoadoutView : IUnitLoadoutView
    {
        internal const string MdxHitBlood = "war3mapimported/phantomassassin_c1.mdx";
        internal const string MdxPoisonSplash = "abilities/spells/other/acidbomb/bottleimpact.mdx";
        internal const string MdxZabaniyaUnseal = "file00005577.mdx";
        internal const string MdxCloakAirBreak = "war3mapimported/cf2.mdx";
        internal const string MdxHeartCrushBurst = "war3mapimported/kuriyamaq.mdx";
        internal const string MdxSandVortex = "war3mapimported/hassan_sand_vortex.mdx";
        internal const float SandVortexMetersPerUnitScale = 13.0f;
        internal const string VpcfWindVortex = "particles/units/heroes/hero_windrunner/windrunner_windrun.vpcf";
        internal const string VpcfCrimsonCharge = "particles/custom/li_shuwen/li_shuwen_t_crimson_charge.vpcf";
        internal const string VpcfCrushBlood = "particles/okada/okada_combo_blood.vpcf";
        internal const string VpcfCrushBloodMist = "particles/okada/okada_combo_blood_mist.vpcf";

        const string UpperQClipOverhand = "hassan_q_upper_overhand";
        const string UpperQClipLowFlick = "hassan_q_upper_flick";
        const string UpperQClipShotgunAlt = "hassan_q_upper_q02";
        const string UpperUnsealClip = "hassan_e_upper_unseal";
        const string ShaytanBackhandClip = "hassan_shaytan_backhand";
        const float UpperQFadeIn = 0.035f;
        const float UpperQFadeOut = 0.095f;
        const float UpperQMaxTwistDeg = 105f;

        struct ActiveDirkTrail
        {
            public int ProjectileId;
            public Vector3 Pos;
            public Quaternion Rot;
            public bool Boosted;
            public float TraveledMeters;
        }

        readonly HassanWorldVfx.InstanceRig worldRig = new HassanWorldVfx.InstanceRig();
        readonly HassanZabaniyaFx.ZabaniyaRig zabaniyaRig = new HassanZabaniyaFx.ZabaniyaRig();
        readonly HassanZabaniyaFx.ArmBoneCache zabaniyaArmBones = new HassanZabaniyaFx.ArmBoneCache();
        readonly HassanZabaniyaFx.VictimRingInfo[] zabaniyaVictimRings = new HassanZabaniyaFx.VictimRingInfo[4];
        readonly System.Collections.Generic.List<ActiveDirkTrail> dirkTrailsToDraw = new System.Collections.Generic.List<ActiveDirkTrail>(8);
        readonly HassanAudio audio = new HassanAudio();
        HassanDirkFx.TrailController dirkTrails;
        VfxPlayer.Effect sandCloudFx;
        byte sandCloudFxSeq;
        VfxPlayer.Effect leapWindLoopFx;
        VfxPlayer.Effect zabaniyaWindupMdx;
        VfxPlayer.Effect zabaniyaCrushVictimFx;
        GameObject prewarmedAfterimagePrefab;
        float delusionFinaleCamSideSign = 1f;
        int delusionFinaleCamTargetId = -1;
        bool delusionStraightPierceNow;
        bool delusionDrawPiercedHeartNow;
        Vector3 delusionPiercedHeartPos;
        Quaternion delusionPiercedHeartRot;
        float delusionPiercedHeartSqueeze;
        HassanDelusionFx.FinaleBeatTracker delusionBeatTracker;

        Transform cachedModelRoot;
        Transform cursedArmAttachment;
        Transform cursedForearmBone;
        Transform weaponBaseAttachment;
        Transform leftHandAttachment;
        Transform upperBodyBone;
        Transform chestBone;
        Animation upperClipsAnim;

        const float WallPerchCloakOutsetMeters = 0.28f;
        const float WallPerchBodyOutsetMeters = 0.14f;
        const float WallPerchPitchDeg = -16f;

        bool qThrowToggle;
        bool upperThrowActive;
        bool upperThrowFromCast;
        bool upperThrowExecuted;
        string upperThrowClip;
        float upperThrowElapsed;
        float upperThrowHoldDuration;
        float upperThrowRate;
        float upperThrowClipTime;
        Vector3 upperThrowAimDirWorld;
        bool wasW1Dashing;
        bool wasW2Dashing;
        bool wasWallPerching;
        bool leapFlightActiveNow;
        bool leapFlightIsReboundNow;
        string leapActiveClip;
        float leapActiveClipTime;
        bool hasPrevLeapPos;
        Vector3 prevLeapPos;
        float leapEmitAccumDist;
        int leapPulseIndex;
        Vector3 lastWallNormal;
        bool wasTransplantBackhopping;
        bool lastShaytanBackhand;
        bool pendingSwingBackhand;
        float pendingSwingWhooshRemaining;
        float clawSwingTrailRemaining;
        bool hasPrevClawSwingPos;
        Vector3 prevClawSwingPos;
        float unsealAnimHoldRemaining;
        float suppressStitchClipRemaining;
        float wallFallHeightMeters;
        float wallFallVelocity;
        bool lastUnitVisible;
        float fxClock;
        float desiredPitchDeg;
        bool desiredWallPerchPose;
        bool desiredWallPerchCloaked;
        Vector3 desiredWallNormal;
        Vector3 desiredWallFacing;

        // Per-frame desired LateUpdate state (populated in StepHeroView, sampled post-animation in OnLateUpdate)
        bool transplantAuraActiveNow;
        bool transplantSprintingNow;
        float transplantAuraEmitTimer;
        int transplantAuraPulseTick;
        bool drawTetherOrArmNow;
        bool tetherIsZabaniya;
        int tetherTargetUnitId = -1;
        Vector3 armTipWorldPos;
        float zabaniyaUrgency01;
        float zabaniyaSqueeze01;
        bool zabaniyaDetonatingNow;
        bool drawEtherealHeartNow;
        bool zabaniyaWindupNow;
        Vector3 zabaniyaWindupDir;
        float zabaniyaWindupRangeMeters;
        float zabaniyaWindupHalfWidthMeters;
        float zabaniyaWindupFrac01;
        float zabaniyaWindupEmitTimer;
        int zabaniyaWindupPulseIdx;
        float zabaniyaCrushCasterEmitTimer;
        int zabaniyaCrushCasterPulseIdx;
        int zabaniyaCrushCasterBeatStage;
        float zabaniyaCrushVictimEmitTimer;
        int zabaniyaCrushVictimPulseIdx;
        int zabaniyaCrushVictimBeatStage;
        bool zabaniyaStretchArmNow;
        bool zabaniyaMiasmaOnlyNow;
        bool zabaniyaStretchRetracting;
        bool zabaniyaStretchStoleHeart;
        float zabaniyaRetractFrac01;
        Vector3 zabaniyaArmTipWorldPos;
        int zabaniyaVictimRingCount;
        bool drawDroppedCloakNow;
        Vector3 cloakWorldPos;
        Quaternion cloakWorldRot;
        float cloakElapsed;
        float cloakRemaining;
        float cloakTotalDuration;
        bool cloakHiding;
        bool cloakEmpowered;
        bool cloakShowAllyRing;
        float cloakRingRadiusMeters;
        bool drawSandCloudRingNow;
        Vector3 sandCloudWorldPos;
        float sandCloudRadiusMeters;
        float sandCloudRemaining;
        float sandCloudTotalDuration;
        bool sandCloudAllyViewer;

        public bool PreserveAcrossModelSwap => true;

        public bool TryGetDissolveVisual(Unit unit, out float alpha, out Color tint)
        {
            if (HassanD.Of(unit) is HassanD hd && hd.HidingInCloak)
            {
                alpha = 0.24f;
                tint = new Color(0.68f, 0.88f, 1.00f, 1f);
                return true;
            }
            alpha = 1f;
            tint = Color.white;
            return false;
        }

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            if (unit == null) return null;
            var form = HassanD.CurrentForm(unit);
            return owner.ResolveHassanModel((int)form);
        }

        public void OnModelSwapped(UnitViews owner, Entry prev, Entry next)
        {
            cachedModelRoot = null;
            cursedArmAttachment = null;
            cursedForearmBone = null;
            weaponBaseAttachment = null;
            leftHandAttachment = null;
            upperBodyBone = null;
            chestBone = null;
            upperClipsAnim = null;
            zabaniyaArmBones.Clear();

            // Preserve active action clip seamlessly across s01 <-> s02 <-> s03 form swaps (identical skeleton & frames)
            if (prev?.Animation != null && next?.Animation != null && !string.IsNullOrEmpty(prev.Clip) && prev.ActionRemaining > 0.02f)
            {
                EnsureShaytanBackhandClip(next.Animation);
                var prevState = prev.Animation[prev.Clip];
                if (prevState != null && next.Animation[prev.Clip] != null)
                {
                    var u = next.CurrentUnit ?? prev.CurrentUnit;
                    if (u != null)
                    {
                        PlayActionClipAt(
                            next, u, prev.Clip, prevState.time,
                            prev.ActionRemaining, prev.ActionBaseRate, prev.PlayOutRate,
                            prev.ActionIgnoresStun, prev.ActionIgnoresInterrupt);
                    }
                }
            }

            if (upperThrowActive && next?.Animation != null && !string.IsNullOrEmpty(upperThrowClip) && EnsureUpperQClips(next))
            {
                var st = next.Animation[upperThrowClip];
                if (st != null)
                {
                    var u = next.CurrentUnit ?? prev?.CurrentUnit;
                    st.layer = 1;
                    st.blendMode = AnimationBlendMode.Blend;
                    st.wrapMode = WrapMode.ClampForever;
                    st.time = Mathf.Clamp(upperThrowClipTime, 0f, st.length);
                    st.speed = upperThrowRate * (u != null ? Mathf.Max(0f, u.TimeScale) : 1f);
                    st.weight = EvaluateUpperThrowWeight(upperThrowElapsed, upperThrowHoldDuration);
                    st.enabled = st.weight > 0.001f;
                }
            }
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            audio.MarkSeen(drawnWorld, unit, resetActive);
            if (!resetActive) return;
            StopLoops();
            StopUpperQThrow(e?.Animation);
            worldRig.HideAll();
            zabaniyaRig.HideAll();
            zabaniyaArmBones.Restore();
            dirkTrails?.Clear();
            dirkTrailsToDraw.Clear();
            ClearFrameVisualFlags();
            wasW1Dashing = false;
            wasW2Dashing = false;
            wasWallPerching = false;
            hasPrevLeapPos = false;
            leapEmitAccumDist = 0f;
            lastWallNormal = Vector3.zero;
            wasTransplantBackhopping = false;
            unsealAnimHoldRemaining = 0f;
            suppressStitchClipRemaining = 0f;
            pendingSwingWhooshRemaining = 0f;
            clawSwingTrailRemaining = 0f;
            hasPrevClawSwingPos = false;
            transplantAuraEmitTimer = 0f;
            delusionBeatTracker.Reset();
            ResetZabaniyaFxTimers();
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            audio.Cleanup(e);
            StopLoops();
            StopUpperQThrow(e?.Animation);
            ClearFrameVisualFlags();
            delusionBeatTracker.Reset();
            dirkTrailsToDraw.Clear();
            cachedModelRoot = null;
            cursedArmAttachment = null;
            cursedForearmBone = null;
            weaponBaseAttachment = null;
            leftHandAttachment = null;
            upperBodyBone = null;
            chestBone = null;
            upperClipsAnim = null;
            zabaniyaArmBones.Clear();
            wasW1Dashing = false;
            wasW2Dashing = false;
            wasWallPerching = false;
            hasPrevLeapPos = false;
            leapEmitAccumDist = 0f;
            lastWallNormal = Vector3.zero;
            wasTransplantBackhopping = false;
            unsealAnimHoldRemaining = 0f;
            suppressStitchClipRemaining = 0f;
            pendingSwingWhooshRemaining = 0f;
            clawSwingTrailRemaining = 0f;
            hasPrevClawSwingPos = false;
            transplantAuraEmitTimer = 0f;
            delusionBeatTracker.Reset();
            ResetZabaniyaFxTimers();
            if (owner != null && entryIndex >= 0)
                owner.HideIkkiAfterimagesFor(entryIndex);
            prewarmedAfterimagePrefab = null;
            if (dropTimed)
            {
                worldRig.Dispose();
                zabaniyaRig.Dispose();
                dirkTrails?.Dispose();
                dirkTrails = null;
            }
            else
            {
                worldRig.HideAll();
                zabaniyaRig.HideAll();
                dirkTrails?.Clear();
            }
        }

        HassanDirkFx.TrailController DirkTrails(UnitViews owner)
        {
            if (dirkTrails != null && !dirkTrails.IsValid)
            {
                dirkTrails.Dispose();
                dirkTrails = null;
            }
            return dirkTrails ??= new HassanDirkFx.TrailController(owner != null ? owner.transform : null);
        }

        void StopLoops(bool includeSandCloud = true)
        {
            if (leapWindLoopFx != null) { leapWindLoopFx.Destroy(); leapWindLoopFx = null; }
            if (zabaniyaWindupMdx != null) { zabaniyaWindupMdx.Destroy(); zabaniyaWindupMdx = null; }
            if (zabaniyaCrushVictimFx != null) { zabaniyaCrushVictimFx.Destroy(); zabaniyaCrushVictimFx = null; }
            if (includeSandCloud && sandCloudFx != null)
            {
                sandCloudFx.Destroy();
                sandCloudFx = null;
                sandCloudFxSeq = 0;
            }
        }

        void ResetZabaniyaFxTimers()
        {
            zabaniyaWindupEmitTimer = 0f;
            zabaniyaWindupPulseIdx = 0;
            zabaniyaCrushCasterEmitTimer = 0f;
            zabaniyaCrushCasterPulseIdx = 0;
            zabaniyaCrushCasterBeatStage = 0;
            zabaniyaCrushVictimEmitTimer = 0f;
            zabaniyaCrushVictimPulseIdx = 0;
            zabaniyaCrushVictimBeatStage = 0;
        }

        void ClearFrameVisualFlags()
        {
            transplantAuraActiveNow = false;
            transplantSprintingNow = false;
            leapFlightActiveNow = false;
            leapFlightIsReboundNow = false;
            drawTetherOrArmNow = false;
            tetherIsZabaniya = false;
            tetherTargetUnitId = -1;
            drawEtherealHeartNow = false;
            zabaniyaWindupNow = false;
            zabaniyaStretchArmNow = false;
            zabaniyaMiasmaOnlyNow = false;
            zabaniyaStretchRetracting = false;
            zabaniyaStretchStoleHeart = false;
            zabaniyaRetractFrac01 = 0f;
            zabaniyaVictimRingCount = 0;
            drawDroppedCloakNow = false;
            cloakHiding = false;
            cloakEmpowered = false;
            cloakShowAllyRing = false;
            drawSandCloudRingNow = false;
            sandCloudAllyViewer = false;
            zabaniyaUrgency01 = 0f;
            zabaniyaSqueeze01 = 0f;
            zabaniyaDetonatingNow = false;
            delusionStraightPierceNow = false;
            delusionDrawPiercedHeartNow = false;
            delusionPiercedHeartSqueeze = 0f;
            desiredPitchDeg = 0f;
            desiredWallPerchPose = false;
        }

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
        {
            if (unit == null) return "idle";
            return HassanD.CurrentForm(unit) switch
            {
                HassanForm.Shaytan => "snt",
                HassanForm.Uncloaked => "idle_off",
                _ => "idle",
            };
        }

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            speedMult = 1f;
            if (unit == null) return "move";
            bool fast = unit.Dash != null
                || unit.MoveSpeed >= 435f
                || HassanDelusionStalkModifier.Of(unit) != null
                || HassanWindCloakModifier.Of(unit) != null
                || HassanE.Of(unit)?.IsTransplantActive == true;
            if (fast && anim != null && anim["dash_run"] != null)
            {
                speedMult = Mathf.Clamp(unit.MoveSpeed / 440f, 0.90f, 1.45f);
                return "dash_run";
            }
            speedMult = Mathf.Clamp(unit.MoveSpeed / 355f, 0.82f, 1.35f);
            return "move";
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            bool transplant = unit != null && HassanE.Of(unit)?.IsTransplantActive == true;
            bool shaytan = transplant || (unit != null && HassanD.CurrentForm(unit) == HassanForm.Shaytan);
            if (shaytan)
            {
                EnsureShaytanBackhandClip(anim);
                // atk_b02 holds TWO sequential Shaytan claw sweeps:
                // - toggle==true  (variant 0): Forehand right->left rip (0.54s @ 1.42x -> 0.881s exact hit at 0.24s/pace)
                // - toggle==false (variant 1): Backhand left->right rising rip (0.96s @ 1.50x -> 1.320s exact hit at 0.24s/pace)
                bool forehand = toggle || anim == null || anim[ShaytanBackhandClip] == null;
                clip = forehand ? "atk_b02" : ShaytanBackhandClip;
                rate = forehand ? 1.42f : 1.50f;
                duration = forehand ? 0.34f : 0.36f;
            }
            else
            {
                clip = toggle ? "atk_a01" : "atk_a02";
                rate = toggle ? 1.54f : 1.50f;
                duration = 0.36f;
            }
            return anim != null && anim[clip] != null;
        }

        public void OnPauseChanged(UnitViews owner, Entry e, bool paused) => audio.OnPauseChanged(paused);

        public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden) =>
            audio.OnSimEvent(owner, e, unit, in ev, hidden);

        public void OnAttackStart(UnitViews owner, Unit unit, int variant, float pace)
        {
            audio.OnAttackStart(owner, unit, variant);
            if (owner == null || unit == null || (uint)unit.Id >= (uint)owner.entries.Count) return;
            var e = owner.entries[unit.Id];
            if (e?.Animation == null || string.IsNullOrEmpty(e.Clip)) return;
            var st = e.Animation[e.Clip];
            if (st == null) return;

            if (upperThrowActive)
                StopUpperQThrow(e.Animation);

            bool transplant = HassanE.Of(unit)?.IsTransplantActive == true;
            bool shaytan = transplant || HassanD.CurrentForm(unit) == HassanForm.Shaytan;
            bool backhand = variant != 0;
            float startSec = shaytan
                ? (backhand ? 0.96f : 0.54f)
                : (backhand ? 0.38f : 0.08f);

            st.time = Mathf.Clamp(startSec, 0f, Mathf.Max(0f, st.length - 1e-3f));
            e.PlayOutRate = 1.15f;
            e.Bodygroups?.ApplyAt(st.clip, st.time);
            e.Animation.Sample();

            if (shaytan)
            {
                float safePace = Mathf.Max(0.25f, pace);
                lastShaytanBackhand = backhand;
                pendingSwingBackhand = backhand;
                pendingSwingWhooshRemaining = 0.11f / safePace;
                clawSwingTrailRemaining = Mathf.Max(clawSwingTrailRemaining, 0.28f / safePace);
                hasPrevClawSwingPos = false;
            }
        }

        static void EnsureShaytanBackhandClip(Animation anim)
        {
            if (anim == null || anim[ShaytanBackhandClip] != null) return;
            var src = anim["atk_b02"];
            if (src == null || src.clip == null) return;
            anim.AddClip(src.clip, ShaytanBackhandClip);
            var st = anim[ShaytanBackhandClip];
            if (st != null)
            {
                st.layer = 0;
                st.wrapMode = WrapMode.Once;
            }
        }

        public bool StepHeroView(
            UnitViews owner,
            Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit,
            Unit ownUnit,
            float unitSpeed)
        {
            ClearFrameVisualFlags();
            dirkTrailsToDraw.Clear();
            lastUnitVisible = !hidden;
            if (owner != null)
            {
                var s01 = owner.ResolveHassanModel(0);
                HassanDirkFx.EnsureAssets(s01);
                HassanCloakFx.EnsureAssets(s01);
                HassanZabaniyaFx.EnsureAssets(s01);
                HassanTransplantFx.EnsureAssets();
            }
            if (owner != null && e?.ModelPrefab != null && prewarmedAfterimagePrefab != e.ModelPrefab)
            {
                prewarmedAfterimagePrefab = e.ModelPrefab;
                owner.PrewarmAfterimageSlots(e.ModelPrefab, 6);
            }

            // Collect victim-side Zabaniya heart-mark & post-detonation cardiac curse rings strictly gated on each victim's FoW visibility
            // (runs even if Hassan is fogged or dead so cursed victims keep their visual aura!).
            if (unit != null && drawnWorld != null && owner != null)
                zabaniyaVictimRingCount = HassanZabaniyaFx.CollectVictimRings(owner, drawnWorld, unit, zabaniyaVictimRings);

            // Sync persistent T Sand Vortex Field (persists even if Hassan dies or is fogged; FoW-gated across cloud footprint).
            if (unit != null && drawnWorld != null)
                SyncSandCloudEffect(drawnWorld, unit, ownHeroUnit, ownUnit);

            audio.Step(owner, e, drawnWorld, unit, hidden);

            if (unit == null || !unit.IsAlive || drawnWorld == null)
            {
                StopLoops(includeSandCloud: false);
                StopUpperQThrow(e?.Animation);
                if (!drawSandCloudRingNow) worldRig.HideAll();
                else
                {
                    worldRig.UpdateArmOrTether(false, Vector3.zero, Vector3.zero, false, fxClock, 0f);
                    worldRig.UpdateCloakRing(false, Vector3.zero, 0f, false, false, fxClock);
                    worldRig.UpdateCloakTimer(false, Vector3.zero, 0f, 0f, fxClock);
                }
                if (zabaniyaVictimRingCount == 0) zabaniyaRig.HideAll();
                zabaniyaArmBones.Restore();
                wasW1Dashing = false;
                wasW2Dashing = false;
                wasWallPerching = false;
                hasPrevLeapPos = false;
                leapEmitAccumDist = 0f;
                lastWallNormal = Vector3.zero;
                wasTransplantBackhopping = false;
                unsealAnimHoldRemaining = 0f;
                suppressStitchClipRemaining = 0f;
                pendingSwingWhooshRemaining = 0f;
                clawSwingTrailRemaining = 0f;
                hasPrevClawSwingPos = false;
                return false;
            }

            if (upperThrowActive)
            {
                bool blockedByMajorFullClip = e.ActionRemaining > 0.02f
                    && (e.Clip == "noble_mot" || e.Clip == "noble_st" || e.Clip == "atk_sp01" || e.Clip == "atk_mj_sp01" || e.Clip == "atk_ex01");
                bool castCancelled = upperThrowFromCast && !upperThrowExecuted && unit.Casting == null && upperThrowElapsed > 0.11f;
                if (Simulation.IsEffectivelyStunned(unit) || blockedByMajorFullClip || castCancelled)
                    StopUpperQThrow(e.Animation);
            }

            // Collect visible HassanQ dirk projectiles for clean slipstream trails (FoW-gated & concealed in Hassan's sand cloud)
            var projs = drawnWorld.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.SourceId != unit.Id || p.SourceItem != ItemId.None) continue;
                if ((uint)p.AbilityIndex >= (uint)unit.Abilities.Count) continue;
                if (!(unit.Abilities[p.AbilityIndex] is HassanQ hqProj)) continue;
                bool projIsEnemy = ownUnit != null && drawnWorld.IsProjectileHostileTo(p, ownUnit);
                if (projIsEnemy && hqProj.IsProjectileHiddenFromEnemies(drawnWorld, unit, p, p.Position))
                {
                    dirkTrails?.SuppressProjectileTrail(p.Id);
                    continue;
                }
                if (!IsSimPointVisible(drawnWorld, unit, ownUnit, p.Position)) continue;

                float groundY = SampleGroundY(p.Position, p.Direction);
                Vector3 pos = WorldScale.ToWorldFlat(p.Position) + Vector3.up * (groundY + 115f * WorldScale.MetersPerUnit);
                Vector3 d3 = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                Quaternion rot = d3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d3, Vector3.up) : Quaternion.identity;
                HassanDirkFx.ApplyDirkTrajectory(ref pos, ref rot, p);
                dirkTrailsToDraw.Add(new ActiveDirkTrail
                {
                    ProjectileId = p.Id,
                    Pos = pos,
                    Rot = rot,
                    Boosted = HassanQ.IsShotgunVariant(p.Variant),
                    TraveledMeters = p.Traveled * WorldScale.MetersPerUnit,
                });
            }

            // Smoothly cancel finished basic-attack or leap-landing follow-through when running
            if (unitSpeed > RunThreshold && unit.Casting == null && unit.Dash == null && unit.AttackSwingRemaining <= 0f && unit.LockRemaining <= 0f
                && unsealAnimHoldRemaining <= 0f
                && (e.Clip == "atk_a01" || e.Clip == "atk_a02" || e.Clip == "atk_b01" || e.Clip == "atk_b02" || e.Clip == ShaytanBackhandClip
                    || e.Clip == "dash_end" || e.Clip == "step_l"))
            {
                e.ActionRemaining = 0f;
            }

            bool heroActing = false;

            // 1. W Leap (W1 horizontal wind-glide -> crouched landing; W2 predatory dirk lunge off wall) & Wall Perch crouch
            var hw = HassanW.Of(unit);
            var perch = HassanWallPerchModifier.Of(unit);
            bool isW2Rebound = false;
            float leapT = 0f;
            bool wLeaping = hw != null && hw.TryGetLeapProgress(unit, out isW2Rebound, out leapT);
            bool w1Dashing = wLeaping && !isW2Rebound;
            bool w2Dashing = wLeaping && isW2Rebound;

            if (w1Dashing && !hidden)
            {
                float clipT = Mathf.Lerp(0.12f, 0.48f, leapT);
                PlayPinnedPose(e, unit, "dash_end", clipT, fade: wasW1Dashing ? 0f : 0.04f);
                desiredPitchDeg = Mathf.Lerp(-13f, 16f, leapT);
                leapFlightActiveNow = !e.MeshHidden;
                leapFlightIsReboundNow = false;
                leapActiveClip = "dash_end";
                leapActiveClipTime = clipT;
                heroActing = true;
            }
            else if (w2Dashing && !hidden)
            {
                float clipT = Mathf.Lerp(0.22f, 0.56f, leapT);
                PlayPinnedPose(e, unit, "step_l", clipT, fade: wasW2Dashing ? 0f : 0.04f);
                desiredPitchDeg = Mathf.Lerp(-4f, 15f, leapT);
                leapFlightActiveNow = !e.MeshHidden;
                leapFlightIsReboundNow = true;
                leapActiveClip = "step_l";
                leapActiveClipTime = clipT;
                heroActing = true;
            }
            else if (perch != null && !hidden)
            {
                // Low assassin crouch perched back-to-wall: white skull mask, cloak silhouette, and limbs read clearly
                // from the 55 deg game camera while upper-body Q throws layer cleanly on top.
                PlayPinnedPose(e, unit, "dash_end", 0.25f, fade: 0.06f);
                Vector3 wallNorm = hw != null && hw.WallNormal.LengthSquared() > 1e-4f
                    ? new Vector3(hw.WallNormal.X, 0f, hw.WallNormal.Y).normalized
                    : new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized;
                if (wallNorm.sqrMagnitude < 1e-4f) wallNorm = Vector3.forward;
                Vector3 rawFace = unit.Facing.LengthSquared() > 1e-4f
                    ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                    : wallNorm;
                // Keep facing in the outward cone of the building wall so back/cloak never clips into the facade during Q throws.
                if (Vector3.Dot(rawFace, wallNorm) < 0.45f)
                {
                    Vector3 tangent = rawFace - wallNorm * Vector3.Dot(rawFace, wallNorm);
                    rawFace = tangent.sqrMagnitude > 1e-4f
                        ? (wallNorm * 0.45f + tangent.normalized * 0.893f).normalized
                        : wallNorm;
                }
                desiredWallPerchPose = true;
                desiredWallPerchCloaked = HassanD.CurrentForm(unit) == HassanForm.Cloaked;
                desiredWallNormal = wallNorm;
                lastWallNormal = wallNorm;
                desiredWallFacing = rawFace;
                wallFallHeightMeters = perch.PerchHeight * WorldScale.MetersPerUnit;
                wallFallVelocity = 0f;
                heroActing = true;
            }
            else if (!hidden)
            {
                if (wasWallPerching)
                {
                    if (e.Animation != null && e.Animation["dash_end"] != null)
                        e.Animation["dash_end"].wrapMode = WrapMode.Once;
                    if (e.Clip == "dash_end")
                    {
                        e.ActionRemaining = 0f;
                        e.ActionBaseRate = 0f;
                    }
                    // When dropped off a wall without a W jump (e.g. stunned or perch expired), let LateUpdate drop smoothly under gravity.
                    if (w1Dashing || w2Dashing)
                    {
                        wallFallHeightMeters = 0f;
                        wallFallVelocity = 0f;
                    }
                }
                // Play smooth crouched landing recovery when touching down on ground after W1 or W2 (skipped on wall perch or cloak fan).
                if (wasW1Dashing && e.Clip != "atk_ex01")
                {
                    if (e.Animation != null && e.Animation["dash_end"] != null)
                        e.Animation["dash_end"].wrapMode = WrapMode.Once;
                    PlayActionClipAt(e, unit, "dash_end", startSec: 0.48f, duration: 0.22f, rate: 1.25f, playOutRate: 1.10f,
                        ignoresStun: false, ignoresInterrupt: false, fade: 0.04f);
                    if (!e.MeshHidden)
                        HassanLeapFx.EmitLeapLanding(owner, unit, DirkTrails(owner).Layer, WorldScale.ToWorld(unit.Position), e.Transform.forward, wasRebound: false);
                }
                else if (wasW2Dashing && e.Clip != "atk_ex01")
                {
                    if (e.Animation != null && e.Animation["step_l"] != null)
                        e.Animation["step_l"].wrapMode = WrapMode.Once;
                    PlayActionClipAt(e, unit, "step_l", startSec: 0.56f, duration: 0.22f, rate: 1.25f, playOutRate: 1.10f,
                        ignoresStun: false, ignoresInterrupt: false, fade: 0.04f);
                    if (!e.MeshHidden)
                        HassanLeapFx.EmitLeapLanding(owner, unit, DirkTrails(owner).Layer, WorldScale.ToWorld(unit.Position), e.Transform.forward, wasRebound: true);
                }
            }
            wasW1Dashing = w1Dashing;
            wasW2Dashing = w2Dashing;
            wasWallPerching = perch != null;
            if (w1Dashing || w2Dashing || !unit.IsAlive)
            {
                wallFallHeightMeters = 0f;
                wallFallVelocity = 0f;
            }

            // 2. E Body Reconstruction: Cursed Transplant (active Shaytan arm aura, E2 overhead slam & synced acrobatic backhop)
            var he = HassanE.Of(unit);
            bool transplantActive = he != null && he.IsTransplantActive && he.TransplantRemaining > 1e-3f;
            transplantAuraActiveNow = transplantActive && !hidden && !e.MeshHidden;
            transplantSprintingNow = transplantAuraActiveNow && (unitSpeed > RunThreshold * 1.1f || unit.Dash != null);

            float backhopT = 0f;
            bool backhopping = he != null && he.TryGetBackhopProgress(unit, out backhopT);
            if (unit.Casting is HassanERecast erCast)
            {
                float castFrac = Mathf.Clamp01(erCast.CastFraction(unit));
                if (!hidden)
                {
                    StopUpperQThrow(e.Animation);
                    // First 42% of 0.15s windup coils claw to overhead peak (atk_ex01 0.56->0.94s, wrist_r.y=2.69);
                    // final 58% drives the downward guillotine cleave onto pavement (0.94->1.15s, wrist_r.y=0.68) BEFORE backhopping!
                    float clipSec;
                    if (castFrac <= 0.42f)
                    {
                        float t0 = castFrac / 0.42f;
                        clipSec = Mathf.Lerp(0.56f, 0.94f, t0);
                        desiredPitchDeg = Mathf.Lerp(-4f, -11f, t0);
                    }
                    else
                    {
                        float t1 = (castFrac - 0.42f) / 0.58f;
                        clipSec = Mathf.Lerp(0.94f, 1.15f, t1);
                        desiredPitchDeg = Mathf.Lerp(-11f, 13f, t1);
                    }
                    PlayPinnedPose(e, unit, "atk_ex01", clipSec, fade: castFrac < 0.15f ? 0.03f : 0f);
                    clawSwingTrailRemaining = Mathf.Max(clawSwingTrailRemaining, 0.08f);
                    heroActing = true;
                }
            }
            else if (backhopping && !hidden)
            {
                // Authoritative 1:1 backhop progression (0.20s): crisp backward vault after the claw slam has already struck!
                PlayPinnedPose(e, unit, "step_l", Mathf.Lerp(0.12f, 0.58f, backhopT), fade: wasTransplantBackhopping ? 0f : 0.03f);
                desiredPitchDeg = Mathf.Lerp(-13f, 5f, backhopT);
                heroActing = true;
            }
            else if (!hidden && wasTransplantBackhopping && !w1Dashing && !w2Dashing && perch == null)
            {
                if (e.Animation != null && e.Animation["step_l"] != null)
                    e.Animation["step_l"].wrapMode = WrapMode.Once;
                suppressStitchClipRemaining = 0.22f;
                PlayActionClipAt(e, unit, "step_l", startSec: 0.58f, duration: 0.18f, rate: 1.35f, playOutRate: 1.10f,
                    ignoresStun: false, ignoresInterrupt: false, fade: 0.03f);
            }
            wasTransplantBackhopping = backhopping;

            // 2b. D Dropped 3D Cloak on ground (strictly gated on Fog of War at CloakPosition; ally-only hide/empower cues)
            var hd = HassanD.Of(unit);
            if (hd != null && hd.CloakDropped && hd.CloakRemaining > 1e-3f
                && IsSimPointVisible(drawnWorld, unit, ownUnit, hd.CloakPosition))
            {
                drawDroppedCloakNow = true;
                cloakWorldPos = WorldScale.ToWorld(hd.CloakPosition);
                Vector3 fwd3 = new Vector3(hd.CloakFacing.X, 0f, hd.CloakFacing.Y);
                cloakWorldRot = fwd3.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(fwd3, Vector3.up) : Quaternion.identity;
                cloakElapsed = hd.CloakElapsed;
                cloakRemaining = hd.CloakRemaining;
                cloakTotalDuration = Mathf.Max(0.1f, hd.CloakDuration);
                bool allyViewer = ownHeroUnit || ownUnit == null || drawnWorld.AreAllies(unit, ownUnit);
                cloakHiding = allyViewer && hd.HidingInCloak;
                cloakEmpowered = allyViewer && hd.IsCloakEmpowered(unit);
                cloakShowAllyRing = allyViewer;
                cloakRingRadiusMeters = hd.HidingInCloak
                    ? 1.32f
                    : (hd.CloakElapsed >= hd.RecastWindow
                        ? hd.CloakEmpowerRadius * WorldScale.MetersPerUnit
                        : HassanW.CloakDiveSnapRadius * WorldScale.MetersPerUnit);
            }

            // 3. G Delusional Illusion Phase 3 cinematic (behind-the-back shadow emergence + Shaytan heart-pierce + camera)
            var hg = HassanCombo.Of(unit);
            var hr = HassanR.Of(unit);
            bool gFinaleActive = hg != null && hg.Stage == HassanComboStage.Finale && hg.TargetUnitId >= 0;
            if (gFinaleActive)
            {
                heroActing |= StepDelusionFinaleView(owner, e, drawnWorld, unit, hg, ownUnit, hidden);
            }
            else
            {
                delusionFinaleCamTargetId = -1;
            }

            // 4. R Zabaniya: steerable unwrap windup -> real 3D stretched arm projectile -> retract -> pulsing Ethereal Heart
            bool rCasting = !gFinaleActive && hr != null && unit.Casting == hr;
            Projectile rProj = null;
            if (!gFinaleActive && hr != null && hr.ActiveProjectileId >= 0)
            {
                for (int i = 0; i < projs.Count; i++)
                {
                    if (projs[i].Id == hr.ActiveProjectileId)
                    {
                        rProj = projs[i];
                        break;
                    }
                }
            }
            bool rRetracting = !gFinaleActive && hr != null && rProj == null && hr.ArmRetracting && hr.ArmRetractRemaining > 1e-3f;
            bool rDetonating = !gFinaleActive && hr != null && (hr.Detonating || (hr.Recast != null && unit.Casting == hr.Recast));
            bool rHeartHeld = !gFinaleActive && hr != null && hr.HasHeldHeart;

            if (!rCasting && rProj == null && zabaniyaWindupMdx != null)
            {
                if (zabaniyaWindupMdx.IsAlive) zabaniyaWindupMdx.Stop();
                zabaniyaWindupMdx = null;
            }
            if (!rDetonating && zabaniyaCrushVictimFx != null)
            {
                if (zabaniyaCrushVictimFx.IsAlive) zabaniyaCrushVictimFx.Destroy();
                zabaniyaCrushVictimFx = null;
            }

            if (rCasting)
            {
                float castFrac = Mathf.Clamp01(hr.CastFraction(unit));
                if (!hidden)
                {
                    // Dramatic arm-unwrap windup: raise & coil right arm overhead ("noble_mot" t=4.20..6.35 s)
                    PlayPinnedPose(e, unit, "noble_mot", Mathf.Lerp(4.20f, 6.35f, castFrac), fade: castFrac < 0.08f ? 0.05f : 0f);
                    heroActing = true;

                    Vector3 aimDir = ResolveAimDirWorld(e, unit);
                    zabaniyaWindupNow = true;
                    zabaniyaWindupDir = aimDir;
                    zabaniyaWindupRangeMeters = hr.EffectiveRange(unit) * WorldScale.MetersPerUnit;
                    zabaniyaWindupHalfWidthMeters = hr.ProjectileRadius * WorldScale.MetersPerUnit;
                    zabaniyaWindupFrac01 = castFrac;

                    if ((zabaniyaWindupMdx == null || !zabaniyaWindupMdx.IsAlive) && castFrac < 0.75f)
                    {
                        Vector3 vortexPos = e.Transform.position + Vector3.up * 0.48f;
                        zabaniyaWindupMdx = owner != null
                            ? owner.SpawnTimed(MdxZabaniyaUnseal, unit, -1, null, 0.56f, vortexPos, e.Transform.rotation, clockMultiplier: 1.05f)
                            : VfxPlayer.Play(MdxZabaniyaUnseal, vortexPos, e.Transform.rotation);
                        if (zabaniyaWindupMdx != null)
                        {
                            zabaniyaWindupMdx.SetUniformScale(0.62f);
                            if (owner == null) zabaniyaWindupMdx.BindClock(unit.Id, 1.05f);
                        }
                    }
                }
            }
            else if (rProj != null)
            {
                bool tipVis = !hidden || IsSimPointVisible(drawnWorld, unit, ownUnit, rProj.Position);
                if (!hidden && unitSpeed <= RunThreshold * 1.4f && unit.Dash == null)
                {
                    PlayPinnedPose(e, unit, "noble_mot", 7.45f, fade: 0.03f);
                    heroActing = true;
                }
                if (tipVis)
                {
                    float tipGroundY = SampleGroundY(rProj.Position, rProj.Direction);
                    zabaniyaStretchRetracting = false;
                    zabaniyaStretchStoleHeart = false;
                    zabaniyaArmTipWorldPos = WorldScale.ToWorldFlat(rProj.Position) + Vector3.up * (tipGroundY + 1.15f);
                    if (!e.MeshHidden) zabaniyaStretchArmNow = true;
                    else zabaniyaMiasmaOnlyNow = true;
                }
            }
            else if (rRetracting)
            {
                float totalDur = hr.ArmRetractStoleHeart ? HassanR.ArmRetractDuration : HassanR.ArmRetractDuration * 0.85f;
                float frac = 1f - Mathf.Clamp01(hr.ArmRetractRemaining / Mathf.Max(0.05f, totalDur));
                // Smooth cubic ease-in snap back to Hassan's hand
                float ease = frac * frac * (3f - 2f * frac);
                Vector3 originW = WorldScale.ToWorld(hr.ArmRetractOrigin) + Vector3.up * 1.12f;
                Vector3 returnTargetW = e.Transform.position + Vector3.up * 1.18f + e.Transform.forward * 0.55f;
                Vector3 curTipW = Vector3.Lerp(originW, returnTargetW, ease);
                bool tipVis = !hidden || IsSimPointVisible(drawnWorld, unit, ownUnit, hr.ArmRetractOrigin);

                if (!hidden && unitSpeed <= RunThreshold * 1.4f && unit.Dash == null)
                {
                    // Clenched hand pulling the molded crimson heart back (t=8.65 s), or open snap-back on miss (t=7.45 s)
                    PlayPinnedPose(e, unit, "noble_mot", hr.ArmRetractStoleHeart ? 8.65f : 7.45f, fade: 0.03f);
                    heroActing = true;
                }
                if (tipVis)
                {
                    zabaniyaStretchRetracting = true;
                    zabaniyaStretchStoleHeart = hr.ArmRetractStoleHeart;
                    zabaniyaRetractFrac01 = ease;
                    zabaniyaArmTipWorldPos = curTipW;
                    if (!e.MeshHidden) zabaniyaStretchArmNow = true;
                    else zabaniyaMiasmaOnlyNow = true;
                }
            }
            else if (rDetonating)
            {
                // Dramatic 0.42 s heart-crushing buildup: raise & violently clench claws around the cracking anatomical heart!
                float crushWindup = hr.EffectiveCrushWindup(unit);
                float sq = hr.Recast != null && unit.Casting == hr.Recast && crushWindup > 1e-4f
                    ? Mathf.Clamp01(1f - unit.CastRemaining / crushWindup)
                    : (crushWindup > 1e-4f ? Mathf.Clamp01(1f - hr.DetonateRemaining / crushWindup) : hr.DetonateProgress01);
                if (!hidden && (unit.Casting == null || unit.Casting == hr.Recast) && unit.Dash == null)
                {
                    PlayPinnedPose(e, unit, "noble_mot", Mathf.Lerp(10.22f, 11.08f, sq), fade: sq < 0.10f ? 0.04f : 0f);
                    heroActing = true;
                }
                zabaniyaUrgency01 = 1.0f;
                zabaniyaSqueeze01 = sq;
                zabaniyaDetonatingNow = true;
                drawEtherealHeartNow = !hidden && !e.MeshHidden;
            }
            else if (rHeartHeld)
            {
                int targetId = hr.MarkedTargetId;
                var targetUnit = drawnWorld.GetUnit(targetId);

                if (targetUnit != null && targetUnit.IsAlive)
                {
                    zabaniyaUrgency01 = hr.IsRecastReady
                        ? 1.0f
                        : Mathf.Lerp(0.12f, 0.62f, 1f - Mathf.Clamp01(hr.ArmingRemaining / Mathf.Max(0.05f, hr.ArmDelay)));

                    drawEtherealHeartNow = !hidden && !e.MeshHidden;
                }
            }
            if (!drawTetherOrArmNow && !cloakShowAllyRing && !drawDroppedCloakNow && !drawSandCloudRingNow)
                worldRig.HideAll();

            return heroActing;
        }

        void SyncSandCloudEffect(Simulation drawnWorld, Unit unit, bool ownHeroUnit, Unit ownUnit)
        {
            var ht = HassanT.Of(unit);
            if (ht == null || !ht.CloudActive || ht.CloudRemaining <= 1e-4f || ht.CloudRadius <= 1f)
            {
                if (sandCloudFx != null)
                {
                    sandCloudFx.Stop();
                    sandCloudFx = null;
                    sandCloudFxSeq = 0;
                }
                return;
            }

            bool allyViewer = ownHeroUnit || ownUnit == null || drawnWorld.AreAllies(unit, ownUnit);
            bool cloudVisible = allyViewer || IsCloudVisibleInFog(drawnWorld, unit, ownUnit, ht.CloudCenter, ht.CloudRadius);
            Vector3 cloudPos = WorldScale.ToWorld(ht.CloudCenter);
            float radiusM = ht.CloudRadius * WorldScale.MetersPerUnit;

            if (sandCloudFx == null || !sandCloudFx.IsAlive || sandCloudFxSeq != ht.CloudSeq)
            {
                if (sandCloudFx != null)
                    sandCloudFx.Destroy();
                sandCloudFx = VfxPlayer.Play(MdxSandVortex, cloudPos, Quaternion.identity);
                if (sandCloudFx != null)
                {
                    sandCloudFx.Scale = Mathf.Max(0.15f, radiusM / SandVortexMetersPerUnitScale);
                    sandCloudFx.BindClock(unit.Id, 1f);
                }
                sandCloudFxSeq = ht.CloudSeq;
            }

            if (sandCloudFx != null && sandCloudFx.IsAlive)
            {
                sandCloudFx.Hidden = !cloudVisible;
                sandCloudFx.Scale = Mathf.Max(0.15f, radiusM / SandVortexMetersPerUnitScale);
                float fadeOut = Mathf.Clamp01(ht.CloudRemaining / 0.80f);
                sandCloudFx.SetTint(new Color(1f, 1f, 1f, fadeOut));
            }

            if (cloudVisible)
            {
                drawSandCloudRingNow = true;
                sandCloudWorldPos = cloudPos;
                sandCloudRadiusMeters = radiusM;
                sandCloudRemaining = ht.CloudRemaining;
                sandCloudTotalDuration = Mathf.Max(0.1f, ht.CloudTotalDuration);
                sandCloudAllyViewer = allyViewer;
            }
        }

        static bool IsCloudVisibleInFog(Simulation world, Unit caster, Unit ownUnit, System.Numerics.Vector2 center, float radius)
        {
            if (IsSimPointVisible(world, caster, ownUnit, center))
                return true;
            float probe = radius * 0.72f;
            return IsSimPointVisible(world, caster, ownUnit, new System.Numerics.Vector2(center.X + probe, center.Y))
                || IsSimPointVisible(world, caster, ownUnit, new System.Numerics.Vector2(center.X - probe, center.Y))
                || IsSimPointVisible(world, caster, ownUnit, new System.Numerics.Vector2(center.X, center.Y + probe))
                || IsSimPointVisible(world, caster, ownUnit, new System.Numerics.Vector2(center.X, center.Y - probe));
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            if (e == null || e.Transform == null)
            {
                worldRig.HideAll();
                return;
            }

            float baseDt = owner != null ? (owner.wasWorldPaused ? 0f : owner.frameDt) : Time.deltaTime;
            float clockScale = Mathf.Max(0f, e.CurrentUnit != null ? e.CurrentUnit.TimeScale : ViewClock.GlobalTimeScale);
            float dt = baseDt * clockScale;
            fxClock += dt;
            if (unsealAnimHoldRemaining > 0f) unsealAnimHoldRemaining = Mathf.Max(0f, unsealAnimHoldRemaining - dt);
            if (suppressStitchClipRemaining > 0f) suppressStitchClipRemaining = Mathf.Max(0f, suppressStitchClipRemaining - dt);
            if (clawSwingTrailRemaining > 0f) clawSwingTrailRemaining = Mathf.Max(0f, clawSwingTrailRemaining - dt);

            if (desiredWallPerchPose)
            {
                float breathDeg = Mathf.Sin(fxClock * 2.8f) * 1.4f;
                ComputeWallPerchPose(desiredWallNormal, desiredWallFacing, desiredWallPerchCloaked, breathDeg, out Vector3 wallOffset, out Quaternion wallRot);
                e.Transform.position += wallOffset;
                e.Transform.rotation = wallRot;
                desiredWallPerchPose = false;
            }
            else
            {
                if (wallFallHeightMeters > 0.005f)
                {
                    wallFallVelocity += 52f * dt;
                    wallFallHeightMeters = Mathf.Max(0f, wallFallHeightMeters - wallFallVelocity * dt);
                    e.Transform.position += Vector3.up * wallFallHeightMeters;
                }
                if (Mathf.Abs(desiredPitchDeg) > 0.1f)
                {
                    Vector3 flatFwd = e.Transform.forward;
                    flatFwd.y = 0f;
                    if (flatFwd.sqrMagnitude > 1e-4f)
                        e.Transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up) * Quaternion.Euler(desiredPitchDeg, 0f, 0f);
                }
            }

            StepUpperQThrowLate(e, dt, clockScale);

            bool heroVisibleNow = !e.HiddenByFog && !e.MeshHidden;
            if (pendingSwingWhooshRemaining > 0f)
            {
                var u = e.CurrentUnit;
                if (u == null || !u.IsAlive || u.Casting != null || Simulation.IsEffectivelyStunned(u))
                {
                    pendingSwingWhooshRemaining = 0f;
                }
                else
                {
                    pendingSwingWhooshRemaining -= dt;
                    if (pendingSwingWhooshRemaining <= 0f)
                    {
                        pendingSwingWhooshRemaining = 0f;
                        if (heroVisibleNow)
                        {
                            HassanTransplantFx.EmitShaytanSwingWhoosh(
                                DirkTrails(owner).Layer,
                                e.Transform.position,
                                GetCursedArmWorldPos(e),
                                e.Transform.forward,
                                pendingSwingBackhand);
                        }
                    }
                }
            }

            if (transplantAuraActiveNow && heroVisibleNow)
            {
                HassanTransplantFx.StepActiveArmAura(
                    DirkTrails(owner).Layer,
                    GetCursedForearmWorldPos(e),
                    GetCursedArmWorldPos(e),
                    e.Transform.forward,
                    transplantSprintingNow,
                    dt,
                    ref transplantAuraEmitTimer,
                    ref transplantAuraPulseTick);
            }
            else
            {
                transplantAuraEmitTimer = 0f;
            }

            HassanTransplantFx.StepLiveClawSwing(
                DirkTrails(owner).Layer,
                GetCursedArmWorldPos(e),
                e.Transform.right,
                active: clawSwingTrailRemaining > 0f && heroVisibleNow,
                dt,
                ref hasPrevClawSwingPos,
                ref prevClawSwingPos);

            bool leapVis = leapFlightActiveNow && heroVisibleNow;
            if (leapVis || leapWindLoopFx != null || hasPrevLeapPos)
            {
                HassanLeapFx.StepLeapFlight(
                    owner,
                    e,
                    e.CurrentUnit,
                    entryIndex,
                    leapVis ? DirkTrails(owner).Layer : dirkTrails?.Layer,
                    ref leapWindLoopFx,
                    e.Transform.position,
                    e.Transform.rotation,
                    leapActiveClip ?? "dash_end",
                    leapActiveClipTime,
                    active: leapVis,
                    isRebound: leapFlightIsReboundNow,
                    dt,
                    ref hasPrevLeapPos,
                    ref prevLeapPos,
                    ref leapEmitAccumDist,
                    ref leapPulseIndex);
            }

            // Live R1 Zabaniya windup charge wisps & priming flare (runs before dirkTrails.Step so EmitOnce renders same frame!)
            if (zabaniyaWindupNow && heroVisibleNow)
            {
                HassanZabaniyaFx.StepWindupCharge(
                    DirkTrails(owner).Layer,
                    e.Transform.position,
                    GetCursedArmWorldPos(e),
                    zabaniyaWindupDir,
                    zabaniyaWindupFrac01,
                    dt,
                    ref zabaniyaWindupEmitTimer,
                    ref zabaniyaWindupPulseIdx);
            }
            else
            {
                zabaniyaWindupEmitTimer = 0f;
                zabaniyaWindupPulseIdx = 0;
            }

            // Live R2 Zabaniya crush cardiac pressure buildup on Hassan's clenching palm & moving victim's chest
            if (zabaniyaDetonatingNow && heroVisibleNow)
            {
                Vector3 palmPosHeart = GetCursedArmWorldPos(e);
                Vector3 heartFocus = palmPosHeart + Vector3.up * 0.11f + e.Transform.forward * 0.05f;
                HassanZabaniyaFx.StepCrushBuildup(
                    DirkTrails(owner).Layer,
                    heartFocus,
                    isVictimCenter: false,
                    zabaniyaSqueeze01,
                    dt,
                    ref zabaniyaCrushCasterEmitTimer,
                    ref zabaniyaCrushCasterPulseIdx,
                    ref zabaniyaCrushCasterBeatStage);
            }
            else
            {
                zabaniyaCrushCasterEmitTimer = 0f;
                zabaniyaCrushCasterPulseIdx = 0;
                zabaniyaCrushCasterBeatStage = 0;
            }

            bool anyVisibleDetonatingVictim = false;
            for (int i = 0; i < zabaniyaVictimRingCount; i++)
            {
                var v = zabaniyaVictimRings[i];
                if (!v.IsDetonating) continue;
                anyVisibleDetonatingVictim = true;
                Vector3 victimChest = v.WorldPos + Vector3.up * 1.05f;
                HassanZabaniyaFx.StepCrushBuildup(
                    DirkTrails(owner).Layer,
                    victimChest,
                    isVictimCenter: true,
                    v.DetonateFrac01,
                    dt,
                    ref zabaniyaCrushVictimEmitTimer,
                    ref zabaniyaCrushVictimPulseIdx,
                    ref zabaniyaCrushVictimBeatStage);
                if ((zabaniyaCrushVictimFx == null || !zabaniyaCrushVictimFx.IsAlive) && v.DetonateFrac01 < 0.85f && e.CurrentUnit != null)
                {
                    zabaniyaCrushVictimFx = owner != null
                        ? owner.SpawnTimed(VpcfCrimsonCharge, e.CurrentUnit, -1, null, 1.15f, victimChest, Quaternion.identity, clockMultiplier: 0.70f)
                        : VfxPlayer.Play(VpcfCrimsonCharge, victimChest, Quaternion.identity);
                    if (zabaniyaCrushVictimFx != null && owner == null)
                        zabaniyaCrushVictimFx.BindClock(e.CurrentUnit.Id, 0.70f);
                }
                if (zabaniyaCrushVictimFx != null && zabaniyaCrushVictimFx.IsAlive)
                {
                    zabaniyaCrushVictimFx.Hidden = false;
                    zabaniyaCrushVictimFx.SetControlPoint(0, victimChest, Quaternion.identity);
                }
                break;
            }
            if (!anyVisibleDetonatingVictim)
            {
                zabaniyaCrushVictimEmitTimer = 0f;
                zabaniyaCrushVictimPulseIdx = 0;
                zabaniyaCrushVictimBeatStage = 0;
                if (zabaniyaCrushVictimFx != null && zabaniyaCrushVictimFx.IsAlive)
                    zabaniyaCrushVictimFx.Hidden = true;
            }

            if (dirkTrailsToDraw.Count > 0)
            {
                var tc = DirkTrails(owner);
                for (int i = 0; i < dirkTrailsToDraw.Count; i++)
                {
                    var d = dirkTrailsToDraw[i];
                    tc.UpdateDirkTrail(d.ProjectileId, d.Pos, d.Rot, d.Boosted, d.TraveledMeters);
                }
            }
            if (dirkTrails != null)
            {
                if (!dirkTrails.IsValid)
                {
                    dirkTrails.Dispose();
                    dirkTrails = null;
                }
                else
                {
                    bool showTrails = lastUnitVisible || anyVisibleDetonatingVictim || dirkTrailsToDraw.Count > 0 || !dirkTrails.IsIdle;
                    dirkTrails.Step(dt, e.Transform.position, e.Transform.rotation, Camera.main, showTrails);
                }
            }

            worldRig.UpdateCloakRing(cloakShowAllyRing, cloakWorldPos, cloakRingRadiusMeters, cloakHiding, cloakEmpowered, fxClock);
            worldRig.UpdateSandCloudRing(drawSandCloudRingNow, sandCloudWorldPos, sandCloudRadiusMeters, sandCloudRemaining, sandCloudTotalDuration, sandCloudAllyViewer, fxClock);
            worldRig.UpdateCloakTimer(drawDroppedCloakNow, cloakWorldPos, cloakRemaining, cloakTotalDuration, fxClock);
            if (drawDroppedCloakNow)
                HassanCloakFx.DrawDroppedCloak(cloakWorldPos, cloakWorldRot, cloakElapsed, cloakHiding, fxClock);

            // Real 3D Skinned Shaytan Arm Stretching (runs post-Animation in LateUpdate!)
            if (zabaniyaStretchArmNow)
            {
                zabaniyaArmBones.Bind(e.Transform);
                HassanZabaniyaFx.ApplyStretchedArmPose(
                    zabaniyaArmBones, zabaniyaArmTipWorldPos, fxClock, zabaniyaStretchRetracting, zabaniyaRetractFrac01, delusionStraightPierceNow);

                Vector3 shoulderPos = zabaniyaArmBones.ArmR != null ? zabaniyaArmBones.ArmR.position : GetCursedArmWorldPos(e);
                zabaniyaRig.UpdateArmMiasma(true, shoulderPos, zabaniyaArmTipWorldPos, fxClock);

                if (zabaniyaStretchRetracting && zabaniyaStretchStoleHeart && zabaniyaArmBones.WristR != null)
                    HassanWorldVfx.DrawEtherealHeart(zabaniyaArmBones.WristR.position, e.Transform.rotation, fxClock, urgency01: 0.45f);
            }
            else if (zabaniyaMiasmaOnlyNow)
            {
                zabaniyaArmBones.Restore();
                Vector3 shoulderPos = e.Transform.position + Vector3.up * 1.18f + e.Transform.forward * 0.35f;
                zabaniyaRig.UpdateArmMiasma(true, shoulderPos, zabaniyaArmTipWorldPos, fxClock);
                if (zabaniyaStretchRetracting && zabaniyaStretchStoleHeart)
                    HassanWorldVfx.DrawEtherealHeart(zabaniyaArmTipWorldPos, e.Transform.rotation, fxClock, urgency01: 0.45f);
            }
            else
            {
                zabaniyaArmBones.Restore();
                zabaniyaRig.UpdateArmMiasma(false, Vector3.zero, Vector3.zero, fxClock);
            }

            // Steerable Zabaniya textured ground aim corridor, plus victim cardiac omen/curse rings
            zabaniyaRig.UpdateWindup(
                zabaniyaWindupNow,
                e.Transform.position,
                zabaniyaWindupDir,
                zabaniyaWindupRangeMeters,
                zabaniyaWindupHalfWidthMeters,
                zabaniyaWindupFrac01,
                fxClock);
            zabaniyaRig.UpdateVictimRings(
                new System.ReadOnlySpan<HassanZabaniyaFx.VictimRingInfo>(zabaniyaVictimRings, 0, zabaniyaVictimRingCount),
                fxClock);

            // Clean anatomical heart mark hovering above marked enemies (no tether line!)
            for (int i = 0; i < zabaniyaVictimRingCount; i++)
            {
                var v = zabaniyaVictimRings[i];
                if (v.IsCurseOnly) continue;
                Vector3 markPos = v.WorldPos + Vector3.up * 2.22f;
                float urg = v.IsDetonating ? 1.0f : (v.IsArmedHeart ? 0.95f : 0.40f);
                HassanWorldVfx.DrawEtherealHeart(
                    markPos, v.WorldRot, fxClock, urg,
                    cam: null,
                    squeeze01: v.IsDetonating ? v.DetonateFrac01 : 0f,
                    scaleMult: v.IsDetonating ? Mathf.Lerp(1.46f, 1.75f, v.DetonateFrac01) : 1.38f);
            }

            if (delusionDrawPiercedHeartNow)
            {
                Vector3 heartPos = zabaniyaStretchArmNow && zabaniyaArmBones.WristR != null
                    ? zabaniyaArmBones.WristR.position + e.Transform.forward * 0.06f
                    : delusionPiercedHeartPos;
                HassanWorldVfx.DrawEtherealHeart(
                    heartPos, delusionPiercedHeartRot, fxClock, urgency01: 1.0f,
                    cam: null,
                    squeeze01: delusionPiercedHeartSqueeze,
                    scaleMult: Mathf.Lerp(1.00f, 1.28f, delusionPiercedHeartSqueeze));
            }

            if (drawEtherealHeartNow)
            {
                Vector3 palmPosHeart = GetCursedArmWorldPos(e);
                Vector3 heartPos = palmPosHeart + Vector3.up * 0.11f + e.Transform.forward * 0.05f;
                HassanWorldVfx.DrawEtherealHeart(
                    heartPos, e.Transform.rotation, fxClock, zabaniyaUrgency01,
                    cam: null,
                    squeeze01: zabaniyaSqueeze01,
                    scaleMult: zabaniyaSqueeze01 > 0.01f ? Mathf.Lerp(1.0f, 1.15f, zabaniyaSqueeze01) : 1.0f);
            }

            if (!drawTetherOrArmNow)
            {
                worldRig.UpdateArmOrTether(false, Vector3.zero, Vector3.zero, false, fxClock, 0f);
                return;
            }

            Vector3 palmPos = GetCursedArmWorldPos(e);
            Vector3 endPos = armTipWorldPos;
            if (tetherIsZabaniya)
            {
                if ((uint)tetherTargetUnitId >= (uint)owner.entries.Count || owner.entries[tetherTargetUnitId]?.Transform == null)
                {
                    worldRig.UpdateArmOrTether(false, Vector3.zero, Vector3.zero, true, fxClock, 0f);
                    return;
                }
                endPos = HitPos(owner.entries[tetherTargetUnitId], 1.05f);
            }

            worldRig.UpdateArmOrTether(true, palmPos, endPos, tetherIsZabaniya, fxClock, zabaniyaUrgency01);
        }

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || e == null || unit == null || !unit.IsAlive) return;
            if ((uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];

            if (ab is HassanERecast)
            {
                StopUpperQThrow(e.Animation);
                Vector3 aimDirE = ResolveAimDirWorld(e, unit);
                HassanTransplantFx.EmitFinisherCoilFlash(DirkTrails(owner).Layer, GetCursedArmWorldPos(e), aimDirE);
                clawSwingTrailRemaining = Mathf.Max(clawSwingTrailRemaining, 0.22f);
                hasPrevClawSwingPos = false;
                return;
            }

            if (!(ab is HassanQ)) return;
            if (HassanD.Of(unit)?.IsCloakEmpowered(unit) == true) return;

            Vector3 aimDir = ResolveAimDirWorld(e, unit);
            bool shotgun = HassanE.Of(unit)?.IsTransplantActive == true;
            StartUpperQThrow(e, unit, aimDir, fromCastStart: true, shotgunLeftHand: shotgun);
        }

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null || e == null) return;
            var world = owner.net?.Client?.World;
            var ownUnit = world != null && owner.net.Client.OwnUnitId >= 0 ? world.GetUnit(owner.net.Client.OwnUnitId) : null;
            bool cuePosVisible = !hidden || (world != null && IsSimPointVisible(world, unit, ownUnit, ev.Position));
            Vector3 cueWorld = WorldScale.ToWorld(ev.Position);

            switch (ev.SecondaryId)
            {
                case HassanCues.EnterStealth:
                case HassanCues.BreakStealth:
                    if (!hidden)
                        HassanCloakFx.EmitStealthShiftFx(DirkTrails(owner).Layer, e.Transform.position, entering: ev.SecondaryId == HassanCues.EnterStealth);
                    break;

                case HassanCues.DropCloak:
                case HassanCues.FormDropCloak:
                    if (!hidden && ev.SecondaryId == HassanCues.DropCloak)
                        PlayClipAction(e, unit, "step_l", rate: 1.95f, duration: 0.28f, playOutRate: 1.10f);
                    if (cuePosVisible)
                    {
                        var hd = HassanD.Of(unit);
                        Vector3 dashDir = hd != null && hd.CloakFacing.LengthSquared() > 1e-4f
                            ? new Vector3(hd.CloakFacing.X, 0f, hd.CloakFacing.Y)
                            : e.Transform.forward;
                        if (ev.SecondaryId == HassanCues.FormDropCloak)
                        {
                            // Dense dark-cloth shroud masking the s01 -> s03 transformation while the 3D cloak billows down!
                            HassanCloakFx.EmitFormShiftCloakVeil(DirkTrails(owner).Layer, cueWorld, dashDir);
                        }
                        else
                        {
                            HassanCloakFx.EmitCloakDropFx(DirkTrails(owner).Layer, cueWorld, dashDir);
                        }
                        Quaternion airRot = dashDir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dashDir, Vector3.up) : Quaternion.identity;
                        Vector3 airPos = cueWorld + Vector3.up * 0.72f + dashDir.normalized * 0.45f;
                        var airBreak = owner != null
                            ? owner.SpawnTimed(MdxCloakAirBreak, unit, -1, null, 1.1f, airPos, airRot)
                            : VfxPlayer.Play(MdxCloakAirBreak, airPos, airRot);
                        if (airBreak != null)
                        {
                            airBreak.Scale = 0.58f;
                            airBreak.SetTint(new Color(0.78f, 0.84f, 0.94f, 1f));
                            if (owner == null) airBreak.BindClock(unit.Id, 1f);
                        }
                    }
                    break;

                case HassanCues.HideInCloak:
                    if (own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit)))
                        HassanCloakFx.EmitCloakHideFx(DirkTrails(owner).Layer, cueWorld);
                    break;

                case HassanCues.DirkFanThrow:
                    if (!hidden)
                    {
                        StopUpperQThrow(e.Animation);
                        PlayClipAction(e, unit, "atk_ex01", rate: 2.25f, duration: 0.46f, playOutRate: 1.15f);
                        Vector3 handPos = GetWeaponBaseWorldPos(e);
                        DirkTrails(owner).PlayThrowSnap(handPos, e.Transform.forward);
                        HassanCloakFx.EmitFanBurstFx(DirkTrails(owner).Layer, e.Transform.position);
                    }
                    break;

                case HassanCues.ShadowThrowFlash:
                case HassanCues.DirkThrow:
                {
                    if (!hidden)
                    {
                        Vector3 aimDir = ResolveThrowDirFromProjectilesOrCast(world, e, unit);
                        bool shotgun = HassanE.Of(unit)?.IsTransplantActive == true;
                        if (upperThrowActive && upperThrowFromCast && !upperThrowExecuted && upperThrowElapsed <= 0.16f)
                        {
                            upperThrowExecuted = true;
                            upperThrowAimDirWorld = aimDir;
                        }
                        else
                        {
                            StartUpperQThrow(e, unit, aimDir, fromCastStart: false, shotgunLeftHand: shotgun);
                        }
                        Vector3 handPos = GetWeaponBaseWorldPos(e);
                        DirkTrails(owner).PlayThrowSnap(handPos, aimDir);
                        if (ev.SecondaryId == HassanCues.ShadowThrowFlash)
                            HassanCloakFx.EmitStealthShiftFx(DirkTrails(owner).Layer, e.Transform.position, entering: false);
                    }
                    break;
                }

                case HassanCues.TransplantUnseal:
                {
                    if (!hidden)
                    {
                        clawSwingTrailRemaining = Mathf.Max(clawSwingTrailRemaining, 0.24f);
                        hasPrevClawSwingPos = false;
                        bool movingOnCast = unit.MoveTarget.HasValue || unit.Dash != null;
                        if (movingOnCast && StartUpperUnsealWhip(e, unit))
                        {
                            // PreservesMoveOnCast: upperbody_jo whips atk_b01 (0.11..0.39s) while dash_run legs keep sprinting cleanly!
                            unsealAnimHoldRemaining = 0f;
                        }
                        else
                        {
                            StopUpperQThrow(e.Animation);
                            unsealAnimHoldRemaining = 0.24f;
                            PlayActionClipAt(e, unit, "atk_b01", startSec: 0.11f, duration: 0.26f, rate: 1.65f, playOutRate: 1.20f,
                                ignoresStun: false, ignoresInterrupt: false, fade: 0.03f);
                        }
                    }
                    if (cuePosVisible)
                    {
                        float radiusM = (HassanE.Of(unit)?.UnsealRadius ?? 265f) * WorldScale.MetersPerUnit;
                        HassanTransplantFx.EmitTransplantUnseal(
                            DirkTrails(owner).Layer, cueWorld, GetCursedArmWorldPos(e), e.Transform.forward, radiusM);
                    }
                    if (own) FollowCamera.Shake(1.7f, 0.14f);
                    break;
                }

                case HassanCues.TransplantShotgunThrow:
                {
                    if (!hidden)
                    {
                        Vector3 aimDir = ResolveThrowDirFromProjectilesOrCast(world, e, unit);
                        if (upperThrowActive && upperThrowFromCast && !upperThrowExecuted && upperThrowElapsed <= 0.18f)
                        {
                            upperThrowExecuted = true;
                            upperThrowAimDirWorld = aimDir;
                        }
                        else
                        {
                            StartUpperQThrow(e, unit, aimDir, fromCastStart: false, shotgunLeftHand: true);
                        }
                        Vector3 leftHand = GetLeftHandWorldPos(e);
                        HassanTransplantFx.EmitTransplantShotgunThrow(DirkTrails(owner).Layer, leftHand, aimDir);
                        DirkTrails(owner).PlayThrowSnap(leftHand, aimDir);
                    }
                    break;
                }

                case HassanCues.TransplantClawCarve:
                {
                    if (cuePosVisible)
                    {
                        Vector3 victimChest = cueWorld + Vector3.up * 1.02f;
                        HassanTransplantFx.EmitTransplantClawCarve(
                            DirkTrails(owner).Layer,
                            victimChest,
                            GetCursedArmWorldPos(e),
                            hassanVisible: !hidden && !e.MeshHidden);
                        SpawnWorldMdx(owner, MdxHitBlood, unit, victimChest, 1.08f);
                        SpawnWorldMdx(owner, MdxPoisonSplash, unit, victimChest, 0.65f);
                    }
                    if (own) FollowCamera.Shake(1.7f, 0.14f);
                    break;
                }

                case HassanCues.TransplantFinisherSlash:
                {
                    if (!hidden)
                    {
                        StopUpperQThrow(e.Animation);
                        pendingSwingWhooshRemaining = 0f;
                        if (HassanE.Of(unit)?.IsBackhopping != true)
                        {
                            PlayActionClipAt(e, unit, "atk_ex01", startSec: 1.10f, duration: 0.16f, rate: 1.65f, playOutRate: 1.20f,
                                ignoresStun: false, ignoresInterrupt: false, fade: 0.02f);
                        }
                    }
                    if (cuePosVisible)
                    {
                        Vector3 toImpact = cueWorld - e.Transform.position;
                        toImpact.y = 0f;
                        Vector3 fwd = toImpact.sqrMagnitude > 1e-4f ? toImpact.normalized : e.Transform.forward;
                        HassanTransplantFx.EmitTransplantFinisherSlash(
                            DirkTrails(owner).Layer, e.Transform.position, cueWorld, fwd);
                        SpawnWorldMdx(owner, MdxHeartCrushBurst, unit, cueWorld + Vector3.up * 0.82f, 0.58f);
                        SpawnWorldMdx(owner, MdxHitBlood, unit, cueWorld + Vector3.up * 0.86f, 1.05f);
                    }
                    if (own) FollowCamera.Shake(3.1f, 0.20f);
                    break;
                }

                case HassanCues.TransplantStitchEnd:
                {
                    if (!hidden && !e.MeshHidden)
                    {
                        if (suppressStitchClipRemaining <= 0.005f
                            && unit.Casting == null && unit.Dash == null && unit.AttackSwingRemaining <= 0f)
                        {
                            PlayActionClipAt(e, unit, "skl", startSec: 0.08f, duration: 0.24f, rate: 2.30f, playOutRate: 1.15f,
                                ignoresStun: false, ignoresInterrupt: false, fade: 0.05f);
                        }
                        HassanTransplantFx.EmitTransplantStitchEnd(
                            DirkTrails(owner).Layer, e.Transform.position, GetCursedArmWorldPos(e), e.Transform.rotation);
                    }
                    break;
                }

                case HassanCues.DirkHit:
                case HassanCues.DirkBackstabHit:
                {
                    if (cuePosVisible)
                    {
                        bool backstab = ev.SecondaryId == HassanCues.DirkBackstabHit;
                        Vector3 hitPos = cueWorld + Vector3.up * 0.95f;
                        DirkTrails(owner).PlayDirkHit(hitPos, backstab);
                        if (backstab)
                            SpawnWorldMdx(owner, MdxHitBlood, unit, hitPos, 0.92f);
                    }
                    break;
                }

                case HassanCues.LeapStart:
                    if (!hidden && !e.MeshHidden)
                    {
                        Vector3 leapDir = unit.Facing.LengthSquared() > 1e-4f
                            ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y)
                            : e.Transform.forward;
                        hasPrevLeapPos = false;
                        leapEmitAccumDist = 0f;
                        HassanLeapFx.EmitLeapTakeoff(owner, e, unit, unit.Id, DirkTrails(owner).Layer, cueWorld, leapDir);
                    }
                    break;

                case HassanCues.WallPerch:
                    if (!hidden && !e.MeshHidden)
                    {
                        var hwPerch = HassanW.Of(unit);
                        Vector3 wallNorm = hwPerch != null && hwPerch.WallNormal.LengthSquared() > 1e-4f
                            ? new Vector3(hwPerch.WallNormal.X, 0f, hwPerch.WallNormal.Y).normalized
                            : (lastWallNormal.sqrMagnitude > 1e-4f ? lastWallNormal : e.Transform.forward);
                        lastWallNormal = wallNorm;
                        float perchH = (hwPerch?.WallPerchHeight ?? 240f) * WorldScale.MetersPerUnit;
                        Vector3 perchWorld = cueWorld + Vector3.up * (perchH * 0.78f);
                        HassanLeapFx.EmitWallPerch(owner, unit, DirkTrails(owner).Layer, perchWorld, wallNorm);
                    }
                    break;

                case HassanCues.ReboundLeap:
                    if (!hidden && !e.MeshHidden)
                    {
                        var hwReb = HassanW.Of(unit);
                        Vector3 launchDir = unit.Facing.LengthSquared() > 1e-4f
                            ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y)
                            : e.Transform.forward;
                        Vector3 wallNorm = lastWallNormal.sqrMagnitude > 1e-4f ? lastWallNormal : launchDir;
                        float perchH = (hwReb?.WallPerchHeight ?? 240f) * WorldScale.MetersPerUnit;
                        Vector3 wallKickWorld = cueWorld + Vector3.up * (perchH * 0.85f);
                        hasPrevLeapPos = false;
                        leapEmitAccumDist = 0f;
                        HassanLeapFx.EmitWallRebound(owner, e, unit, unit.Id, DirkTrails(owner).Layer, wallKickWorld, launchDir, wallNorm);
                    }
                    break;

                case HassanCues.ReboundSlashHit:
                {
                    if (!hidden)
                    {
                        Vector3 toTarget = cueWorld - e.Transform.position;
                        toTarget.y = 0f;
                        Vector3 slashDir = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : e.Transform.forward;
                        StartUpperQThrow(e, unit, slashDir, fromCastStart: false);
                        DirkTrails(owner).PlayThrowSnap(GetWeaponBaseWorldPos(e), slashDir);
                    }
                    if (cuePosVisible)
                    {
                        Vector3 hitPos = cueWorld + Vector3.up * 0.95f;
                        DirkTrails(owner).PlayDirkHit(hitPos, backstab: true);
                        SpawnWorldMdx(owner, MdxHitBlood, unit, hitPos, 0.85f);
                        SpawnWorldMdx(owner, MdxPoisonSplash, unit, hitPos, 0.68f);
                    }
                    break;
                }

                case HassanCues.ReclaimCloak:
                    if (!hidden && HassanD.CurrentForm(unit) == HassanForm.Cloaked)
                    {
                        string stepClip = qThrowToggle ? "step_r" : "step_l";
                        PlayClipAction(e, unit, stepClip, rate: 1.85f, duration: 0.34f, playOutRate: 1.10f);
                        HassanCloakFx.EmitCloakReclaimFx(DirkTrails(owner).Layer, e.Transform.position, e.Transform.forward);
                    }
                    break;

                case HassanCues.DecoyPoisonBurst:
                {
                    if (cuePosVisible)
                    {
                        HassanCloakFx.EmitFanBurstFx(DirkTrails(owner).Layer, cueWorld);
                        SpawnWorldMdx(owner, MdxPoisonSplash, unit, cueWorld + Vector3.up * 0.95f, 1.12f);
                    }
                    break;
                }

                case HassanCues.TrapPlaced:
                {
                    if (!hidden)
                    {
                        qThrowToggle = !qThrowToggle;
                        string qClip = qThrowToggle ? "atk_q01" : "atk_q02";
                        PlayClipAction(e, unit, qClip, rate: 2.0f, duration: 0.30f, playOutRate: 1.15f);
                    }
                    if (cuePosVisible)
                    {
                        Vector3 plantPos = cueWorld + Vector3.up * 1.15f;
                        DirkTrails(owner).PlayThrowSnap(plantPos, (plantPos - e.Transform.position).normalized);
                    }
                    break;
                }

                case HassanCues.TrapTriggered:
                {
                    bool concealedFromViewer = world != null && ownUnit != null && !world.AreAllies(unit, ownUnit)
                        && HassanT.IsPointInOwnerCloud(unit, ev.Position);
                    if (cuePosVisible && !concealedFromViewer)
                    {
                        Vector3 trigPos = cueWorld + Vector3.up * 1.15f;
                        DirkTrails(owner).PlayDirkHit(trigPos, backstab: false);
                    }
                    break;
                }

                case HassanCues.TrapDestroyed:
                {
                    bool concealedFromViewer = world != null && ownUnit != null && !world.AreAllies(unit, ownUnit)
                        && HassanT.IsPointInOwnerCloud(unit, ev.Position);
                    if (cuePosVisible && !concealedFromViewer)
                    {
                        Vector3 breakPos = cueWorld + Vector3.up * 1.15f;
                        DirkTrails(owner).PlayDirkHit(breakPos, backstab: false);
                    }
                    break;
                }

                case HassanCues.ShaytanClawHit:
                    if (cuePosVisible)
                    {
                        pendingSwingWhooshRemaining = 0f;
                        Vector3 hitPos = cueWorld + Vector3.up * 1.0f;
                        HassanTransplantFx.EmitShaytanClawSlash(
                            DirkTrails(owner).Layer, e.Transform.position, GetCursedArmWorldPos(e), hitPos, lastShaytanBackhand);
                        SpawnWorldMdx(owner, MdxHitBlood, unit, hitPos, 0.95f);
                        SpawnWorldMdx(owner, MdxPoisonSplash, unit, hitPos, 0.68f);
                    }
                    break;

                case HassanCues.SandCloudCast:
                {
                    if (!hidden)
                        PlayClipAction(e, unit, "skl", rate: 2.15f, duration: 0.42f, playOutRate: 1.10f);
                    break;
                }

                case HassanCues.ZabaniyaCastStart:
                {
                    if (!hidden)
                    {
                        Vector3 armPos = GetCursedArmWorldPos(e);
                        HassanZabaniyaFx.EmitUnwrapBandageBurst(DirkTrails(owner).Layer, e.Transform.position, armPos, e.Transform.rotation);
                        if (zabaniyaWindupMdx != null) { zabaniyaWindupMdx.Destroy(); zabaniyaWindupMdx = null; }
                        Vector3 vortexPos = e.Transform.position + Vector3.up * 0.48f;
                        zabaniyaWindupMdx = owner != null
                            ? owner.SpawnTimed(MdxZabaniyaUnseal, unit, -1, null, 0.56f, vortexPos, e.Transform.rotation, clockMultiplier: 1.05f)
                            : VfxPlayer.Play(MdxZabaniyaUnseal, vortexPos, e.Transform.rotation);
                        if (zabaniyaWindupMdx != null)
                        {
                            zabaniyaWindupMdx.SetUniformScale(0.62f);
                            if (owner == null) zabaniyaWindupMdx.BindClock(unit.Id, 1.05f);
                        }
                    }
                    break;
                }

                case HassanCues.ZabaniyaLash:
                {
                    if (!hidden)
                    {
                        Vector3 aimDir = ResolveAimDirWorld(e, unit);
                        Vector3 shoulder = GetCursedArmWorldPos(e);
                        HassanZabaniyaFx.EmitArmLaunchBurst(DirkTrails(owner).Layer, shoulder, aimDir);
                    }
                    break;
                }

                case HassanCues.ZabaniyaArmMiss:
                    break;

                case HassanCues.ZabaniyaLinkMolded:
                {
                    if (cuePosVisible)
                    {
                        Vector3 chest = cueWorld + Vector3.up * 1.05f;
                        HassanZabaniyaFx.EmitHeartMoldedFlash(DirkTrails(owner).Layer, chest);
                    }
                    if (own) FollowCamera.Shake(1.8f, 0.14f);
                    break;
                }

                case HassanCues.ZabaniyaHeartReady:
                {
                    if (!hidden)
                    {
                        Vector3 palm = GetCursedArmWorldPos(e);
                        HassanZabaniyaFx.EmitHeartArmedFlare(DirkTrails(owner).Layer, palm);
                    }
                    break;
                }

                case HassanCues.DelusionPossessStart:
                {
                    bool allyViewer = own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit));
                    if (allyViewer)
                        HassanCloakFx.EmitCloakHideFx(DirkTrails(owner).Layer, cueWorld);
                    break;
                }

                case HassanCues.DelusionFinaleStart:
                {
                    var hgFin = HassanCombo.Of(unit);
                    bool isVictim = ownUnit != null && hgFin != null && ownUnit.Id == hgFin.TargetUnitId;
                    if (!hidden || isVictim)
                    {
                        StopUpperQThrow(e.Animation);
                        Vector3 hassanWorld = e.Transform != null ? e.Transform.position : cueWorld;
                        Vector3 fwd = e.Transform != null ? e.Transform.forward : Vector3.forward;
                        HassanCloakFx.EmitFormShiftCloakVeil(DirkTrails(owner).Layer, hassanWorld, fwd);
                        HassanZabaniyaFx.EmitUnwrapBandageBurst(DirkTrails(owner).Layer, hassanWorld, GetCursedArmWorldPos(e), e.Transform.rotation);
                        var veilMdx = owner != null
                            ? owner.SpawnTimed(MdxZabaniyaUnseal, unit, -1, null, 0.72f, hassanWorld + Vector3.up * 0.55f, e.Transform.rotation, clockMultiplier: 1.05f)
                            : VfxPlayer.Play(MdxZabaniyaUnseal, hassanWorld + Vector3.up * 0.55f, e.Transform.rotation);
                        if (veilMdx != null)
                        {
                            veilMdx.SetUniformScale(0.68f);
                            if (owner == null) veilMdx.BindClock(unit.Id, 1.05f);
                        }
                    }
                    if (own || isVictim)
                        FollowCamera.Shake(2.6f, 0.22f);
                    break;
                }

                case HassanCues.ZabaniyaLinkBroken:
                    if (zabaniyaCrushVictimFx != null) { zabaniyaCrushVictimFx.Destroy(); zabaniyaCrushVictimFx = null; }
                    if (!hidden)
                        HassanZabaniyaFx.EmitLinkBrokenDissipate(DirkTrails(owner).Layer, GetCursedArmWorldPos(e));
                    break;

                case HassanCues.ZabaniyaCrushStart:
                {
                    if (!hidden)
                    {
                        Vector3 palm = GetCursedArmWorldPos(e);
                        HassanZabaniyaFx.EmitCrushCastSnap(DirkTrails(owner).Layer, palm, isVictimCenter: false);
                    }
                    if (cuePosVisible)
                    {
                        Vector3 victimChest = cueWorld + Vector3.up * 1.05f;
                        HassanZabaniyaFx.EmitCrushCastSnap(DirkTrails(owner).Layer, victimChest, isVictimCenter: true);
                        var lockSwirl = owner != null
                            ? owner.SpawnTimed(MdxZabaniyaUnseal, unit, -1, null, 0.52f, victimChest, Quaternion.identity, clockMultiplier: 0.90f)
                            : VfxPlayer.Play(MdxZabaniyaUnseal, victimChest, Quaternion.identity);
                        if (lockSwirl != null)
                        {
                            lockSwirl.SetUniformScale(0.42f);
                            if (owner == null) lockSwirl.BindClock(unit.Id, 0.90f);
                        }
                        if (zabaniyaCrushVictimFx != null) { zabaniyaCrushVictimFx.Destroy(); zabaniyaCrushVictimFx = null; }
                        zabaniyaCrushVictimFx = owner != null
                            ? owner.SpawnTimed(VpcfCrimsonCharge, unit, -1, null, 1.15f, victimChest, Quaternion.identity, clockMultiplier: 0.70f)
                            : VfxPlayer.Play(VpcfCrimsonCharge, victimChest, Quaternion.identity);
                        if (zabaniyaCrushVictimFx != null && owner == null)
                            zabaniyaCrushVictimFx.BindClock(unit.Id, 0.70f);
                    }
                    if (own || (cuePosVisible && ownUnit != null && System.Numerics.Vector2.DistanceSquared(ev.Position, ownUnit.Position) <= 260f * 260f))
                        FollowCamera.Shake(1.8f, 0.25f);
                    break;
                }

                case HassanCues.ZabaniyaCrush:
                case HassanCues.ZabaniyaExecute:
                case HassanCues.DelusionHeartPierce:
                {
                    bool isDelusionPierce = ev.SecondaryId == HassanCues.DelusionHeartPierce;
                    bool grandCombo = isDelusionPierce || ev.SecondaryId == HassanCues.ZabaniyaExecute;
                    var hgPierce = isDelusionPierce ? HassanCombo.Of(unit) : null;
                    bool isPierceVictim = isDelusionPierce && ownUnit != null && hgPierce != null && ownUnit.Id == hgPierce.TargetUnitId;
                    if (!hidden && !isDelusionPierce)
                    {
                        // Violent fist-clench follow-through ("noble_mot" t=11.08..12.25 s) right as the heart shatters!
                        PlayActionClipAt(e, unit, "noble_mot", startSec: 11.08f, duration: 0.80f, rate: 1.85f, playOutRate: 1.20f,
                            ignoresStun: false, ignoresInterrupt: false, fade: 0.03f);
                        Vector3 palm = GetCursedArmWorldPos(e);
                        HassanZabaniyaFx.EmitHeartExplosionBurst(DirkTrails(owner).Layer, palm, isVictimCenter: false, executed: grandCombo);
                        SpawnWorldMdx(owner, MdxHeartCrushBurst, unit, palm, grandCombo ? 1.20f : 0.95f);
                    }
                    if (cuePosVisible || isPierceVictim)
                    {
                        if (isDelusionPierce && hgPierce != null)
                        {
                            var vUnit = world.GetUnit(hgPierce.TargetUnitId);
                            var vEntry = (uint)hgPierce.TargetUnitId < (uint)owner.entries.Count ? owner.entries[hgPierce.TargetUnitId] : null;
                            Vector3 vPos = vEntry?.Transform != null ? vEntry.Transform.position : cueWorld;
                            Vector3 vFwd = new Vector3(hgPierce.FinaleVictimFacing.X, 0f, hgPierce.FinaleVictimFacing.Y);
                            vFwd = vFwd.sqrMagnitude > 1e-4f ? vFwd.normalized : (e.Transform != null ? e.Transform.forward : Vector3.forward);
                            float vHeadH = HassanDelusionFx.ResolveVictimTrueHeadMeters(vUnit, vEntry);
                            HassanDelusionFx.EmitHeartPierceGoreBurst(owner, DirkTrails(owner).Layer, unit, vPos, vFwd, vHeadH);
                        }
                        else
                        {
                            Vector3 victimChest = cueWorld + Vector3.up * 1.05f;
                            HassanZabaniyaFx.EmitHeartExplosionBurst(DirkTrails(owner).Layer, victimChest, isVictimCenter: true, executed: grandCombo);
                            SpawnWorldMdx(owner, MdxHeartCrushBurst, unit, victimChest, grandCombo ? 1.70f : 1.38f);
                            SpawnWorldVpcf(owner, VpcfCrushBlood, unit, victimChest);
                            SpawnWorldVpcf(owner, VpcfCrushBloodMist, unit, victimChest);
                        }
                    }
                    if (own || isPierceVictim || (cuePosVisible && ownUnit != null && System.Numerics.Vector2.DistanceSquared(ev.Position, ownUnit.Position) <= 260f * 260f))
                        FollowCamera.Shake(isDelusionPierce ? 9.8f : (grandCombo ? 8.2f : 6.2f), isDelusionPierce ? 0.48f : (grandCombo ? 0.42f : 0.34f));
                    break;
                }

                case HassanCues.DelusionStalkStart:
                {
                    bool allyViewer = own || (world != null && ownUnit != null && world.AreAllies(unit, ownUnit));
                    if (allyViewer && !hidden)
                        HassanCloakFx.EmitStealthShiftFx(DirkTrails(owner).Layer, e.Transform.position, entering: true);
                    break;
                }
            }

            audio.OnAbilityCue(owner, e, world, unit, ownUnit, in ev, own, hidden, cuePosVisible, cueWorld);
        }

        bool StepDelusionFinaleView(
            UnitViews owner,
            Entry e,
            Simulation drawnWorld,
            Unit unit,
            HassanCombo hg,
            Unit ownUnit,
            bool hidden)
        {
            var res = HassanDelusionFx.StepFinalePresentation(
                ref delusionBeatTracker,
                ref delusionFinaleCamTargetId,
                ref delusionFinaleCamSideSign,
                owner,
                e,
                DirkTrails(owner).Layer,
                drawnWorld,
                unit,
                hg,
                ownUnit,
                hidden);

            if (res.HasPose)
            {
                StopUpperQThrow(e.Animation);
                PlayPinnedPose(e, unit, "noble_mot", res.PoseTimeSec, fade: res.PoseFadeSec);
            }
            if (res.Arm.StretchArm)
            {
                zabaniyaStretchArmNow = true;
                delusionStraightPierceNow = true;
                zabaniyaStretchRetracting = res.Arm.Retracting;
                zabaniyaStretchStoleHeart = false;
                zabaniyaRetractFrac01 = res.Arm.RetractFrac01;
                zabaniyaArmTipWorldPos = res.Arm.ArmTipWorldPos;
            }
            if (res.Arm.DrawPiercedHeart)
            {
                delusionDrawPiercedHeartNow = true;
                delusionPiercedHeartPos = res.Arm.PiercedHeartPos;
                delusionPiercedHeartRot = res.Arm.PiercedHeartRot;
                delusionPiercedHeartSqueeze = res.Arm.PiercedHeartSqueeze;
            }
            return res.HasPose;
        }

        static void PlayClipAction(Entry e, Unit unit, string clip, float rate, float duration, float playOutRate)
        {
            if (e?.Animation == null || unit == null || e.Animation[clip] == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = duration;
            e.PlayOutRate = playOutRate;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
            PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
        }

        static void ComputeWallPerchPose(
            Vector3 wallNormal, Vector3 flatFacing, bool cloaked, float breathPitchDeg,
            out Vector3 offset, out Quaternion rot)
        {
            Vector3 fwd = flatFacing.sqrMagnitude > 1e-4f ? flatFacing.normalized : wallNormal;
            offset = wallNormal * (cloaked ? WallPerchCloakOutsetMeters : WallPerchBodyOutsetMeters);
            rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(WallPerchPitchDeg + breathPitchDeg, 0f, 0f);
        }

        static void PlayPinnedPose(Entry e, Unit unit, string clip, float clipTime, float fade = 0.04f)
        {
            if (e?.Animation == null || unit == null) return;
            var st = e.Animation[clip];
            if (st == null) return;
            float clamped = Mathf.Clamp(clipTime, 0f, Mathf.Max(0f, st.length - 1e-3f));
            st.wrapMode = WrapMode.ClampForever;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                if (fade > 0f) e.Animation.CrossFade(clip, fade, PlayMode.StopSameLayer);
                else e.Animation.Play(clip, PlayMode.StopSameLayer);
                e.Clip = clip;
            }
            st.time = clamped;
            st.speed = 0f;
            e.Animation.Sample();
            e.ActionBaseRate = 0f;
            e.ActionRemaining = 0.08f;
            e.PlayOutRate = 1.0f;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
        }

        static void SpawnWorldMdx(UnitViews owner, string path, Unit caster, Vector3 worldPos, float mdxScale, float lifetimeSec = 1.6f)
        {
            // WC3 acidbomb/bottleimpact.mdx has a looping green Stand sequence and plays its burst on Death (EndCap):
            // trigger Stop() immediately like WC3 DestroyEffect(AddSpecialEffect) + cap lifetime via SpawnTimed so it NEVER lingers!
            bool endCapImmediately = string.Equals(path, MdxPoisonSplash, System.StringComparison.Ordinal);
            var fx = owner != null
                ? owner.SpawnTimed(path, caster, -1, null, endCapImmediately ? 1.4f : lifetimeSec, worldPos, Quaternion.identity, destroyImmediate: endCapImmediately)
                : VfxPlayer.Play(path, worldPos, Quaternion.identity);
            if (fx == null) return;
            if (mdxScale > 0f && Mathf.Abs(mdxScale - 1f) > 1e-3f)
                fx.Scale = mdxScale; // Always fx.Scale for WC3 MDX (never SetUniformScale)
            if (owner == null && caster != null)
                fx.BindClock(caster.Id, 1f);
            if (endCapImmediately)
                fx.Stop();
        }

        static void SpawnWorldVpcf(UnitViews owner, string path, Unit caster, Vector3 worldPos, float lifetimeSec = 2.0f)
        {
            var fx = owner != null
                ? owner.SpawnTimed(path, caster, -1, null, lifetimeSec, worldPos, Quaternion.identity)
                : VfxPlayer.Play(path, worldPos, Quaternion.identity);
            if (fx == null) return;
            if (owner == null && caster != null)
                fx.BindClock(caster.Id, 1f);
        }

        static bool IsSimPointVisible(Simulation world, Unit caster, Unit ownUnit, System.Numerics.Vector2 simPos)
        {
            if (world == null || ownUnit == null) return true;
            if (caster != null && world.AreAllies(caster, ownUnit)) return true;
            if (FogOfWarView.TrySampleSimPointVisible(simPos, out bool vis, ownUnit.Team))
                return vis;
            return world.HasSightFor(ownUnit, simPos);
        }

        Vector3 GetCursedArmWorldPos(Entry e)
        {
            if (e?.Transform == null) return Vector3.zero;
            EnsureAttachments(e.Transform);
            if (cursedArmAttachment != null) return cursedArmAttachment.position;
            return HitPos(e, 1.15f);
        }

        Vector3 GetCursedForearmWorldPos(Entry e)
        {
            if (e?.Transform == null) return Vector3.zero;
            EnsureAttachments(e.Transform);
            if (cursedForearmBone != null) return cursedForearmBone.position;
            return GetCursedArmWorldPos(e);
        }

        Vector3 GetWeaponBaseWorldPos(Entry e)
        {
            if (e?.Transform == null) return Vector3.zero;
            EnsureAttachments(e.Transform);
            if (weaponBaseAttachment != null) return weaponBaseAttachment.position;
            return HitPos(e, 1.12f) + e.Transform.forward * 0.28f;
        }

        Vector3 GetLeftHandWorldPos(Entry e)
        {
            if (e?.Transform == null) return Vector3.zero;
            EnsureAttachments(e.Transform);
            if (leftHandAttachment != null) return leftHandAttachment.position;
            if (weaponBaseAttachment != null) return weaponBaseAttachment.position;
            return HitPos(e, 1.10f) - e.Transform.right * 0.24f + e.Transform.forward * 0.30f;
        }

        void EnsureAttachments(Transform root)
        {
            if (root == null || cachedModelRoot == root) return;
            cachedModelRoot = root;
            cursedArmAttachment = FindDescendant(root, "attach_cursed_arm") ?? FindDescendant(root, "wrist_r");
            cursedForearmBone = FindDescendant(root, "forearm_r") ?? cursedArmAttachment;
            weaponBaseAttachment = FindDescendant(root, "attach_weapon_base") ?? FindDescendant(root, "dirk_a");
            leftHandAttachment = FindDescendant(root, "wrist_l") ?? FindDescendant(root, "hand_l");
            upperBodyBone = FindDescendant(root, "upperbody_jo");
            chestBone = FindDescendant(root, "chest");
        }

        bool EnsureUpperQClips(Entry e)
        {
            if (e?.Animation == null || e.Transform == null) return false;
            EnsureAttachments(e.Transform);
            if (upperBodyBone == null) return false;
            if (upperClipsAnim == e.Animation)
                return e.Animation[UpperQClipOverhand] != null || e.Animation[UpperQClipLowFlick] != null;

            upperClipsAnim = e.Animation;
            RegisterUpperClip(e.Animation, "atk_q01", UpperQClipOverhand, upperBodyBone);
            RegisterUpperClip(e.Animation, "atk_a02", UpperQClipLowFlick, upperBodyBone);
            RegisterUpperClip(e.Animation, "atk_q02", UpperQClipShotgunAlt, upperBodyBone);
            RegisterUpperClip(e.Animation, "atk_b01", UpperUnsealClip, upperBodyBone);
            return e.Animation[UpperQClipOverhand] != null || e.Animation[UpperQClipLowFlick] != null;
        }

        static void RegisterUpperClip(Animation anim, string sourceClip, string alias, Transform mixRoot)
        {
            var src = anim[sourceClip];
            if (src == null || src.clip == null) return;
            if (anim[alias] == null)
                anim.AddClip(src.clip, alias);
            var st = anim[alias];
            if (st == null) return;
            st.layer = 1;
            st.blendMode = AnimationBlendMode.Blend;
            st.wrapMode = WrapMode.ClampForever;
            st.AddMixingTransform(mixRoot, true);
            st.weight = 0f;
            st.enabled = false;
        }

        bool StartUpperUnsealWhip(Entry e, Unit unit)
        {
            if (e?.Animation == null || unit == null || !EnsureUpperQClips(e)) return false;
            var st = e.Animation[UpperUnsealClip];
            if (st == null) return false;

            DisableUpperState(e.Animation, UpperQClipOverhand);
            DisableUpperState(e.Animation, UpperQClipLowFlick);
            DisableUpperState(e.Animation, UpperQClipShotgunAlt);
            DisableUpperState(e.Animation, UpperUnsealClip);

            const float startSec = 0.11f;
            const float rate = 1.65f;
            const float holdDur = 0.22f;

            st.layer = 1;
            st.blendMode = AnimationBlendMode.Blend;
            st.wrapMode = WrapMode.ClampForever;
            st.time = Mathf.Clamp(startSec, 0f, st.length);
            st.speed = rate * Mathf.Max(0f, unit.TimeScale) * unit.GetChannelMultiplier(TimeChannel.Animation);
            st.weight = 0.01f;
            st.enabled = true;

            upperThrowActive = true;
            upperThrowFromCast = false;
            upperThrowExecuted = true;
            upperThrowClip = UpperUnsealClip;
            upperThrowElapsed = 0f;
            upperThrowHoldDuration = holdDur;
            upperThrowRate = rate;
            upperThrowClipTime = st.time;
            upperThrowAimDirWorld = Vector3.zero;
            return true;
        }

        void StartUpperQThrow(Entry e, Unit unit, Vector3 aimDirWorld, bool fromCastStart, bool shotgunLeftHand = false)
        {
            if (e?.Animation == null || unit == null) return;
            // Clear finished basic-attack recovery so kiting / weaving Q after a claw hit never locks legs!
            if (unit.AttackSwingRemaining <= 0f
                && (e.Clip == "atk_a01" || e.Clip == "atk_a02" || e.Clip == "atk_b01" || e.Clip == "atk_b02" || e.Clip == ShaytanBackhandClip))
            {
                e.ActionRemaining = 0f;
            }

            qThrowToggle = !qThrowToggle;
            bool overhand = qThrowToggle;
            if (!EnsureUpperQClips(e))
            {
                string rawClip = shotgunLeftHand && !overhand && e.Animation["atk_q02"] != null ? "atk_q02" : "atk_q01";
                float rawStart = rawClip == "atk_q02" ? (fromCastStart ? 0.18f : 0.34f) : (fromCastStart ? 0.24f : 0.36f);
                float rawRate = rawClip == "atk_q02" ? 2.35f : 1.90f;
                PlayActionClipAt(e, unit, rawClip, startSec: rawStart, duration: 0.22f,
                    rate: rawRate, playOutRate: 1.15f, fade: 0.04f);
                return;
            }

            string secondaryAlias = shotgunLeftHand && e.Animation[UpperQClipShotgunAlt] != null
                ? UpperQClipShotgunAlt
                : UpperQClipLowFlick;
            string clipAlias = overhand ? UpperQClipOverhand : secondaryAlias;
            string otherAlias = overhand ? secondaryAlias : UpperQClipOverhand;
            if (e.Animation[clipAlias] == null)
            {
                clipAlias = otherAlias;
                otherAlias = overhand ? UpperQClipOverhand : secondaryAlias;
                overhand = !overhand;
            }
            var st = e.Animation[clipAlias];
            if (st == null) return;

            DisableUpperState(e.Animation, UpperQClipOverhand);
            DisableUpperState(e.Animation, UpperQClipLowFlick);
            DisableUpperState(e.Animation, UpperQClipShotgunAlt);
            DisableUpperState(e.Animation, UpperUnsealClip);

            // Exact 0.08s cast-release calibration:
            // - atk_q01: 0.24s @ 1.90x -> 0.392s release
            // - atk_q02: 0.18s @ 2.35x -> 0.368s wide left-arm horizontal shotgun sweep (+0.86 -> -1.33 X)
            // - atk_a02: 0.56s @ 2.15x -> 0.732s low forward flick apex
            bool isShotgunQ02 = clipAlias == UpperQClipShotgunAlt;
            float startSec = overhand
                ? (fromCastStart ? 0.24f : 0.36f)
                : (isShotgunQ02 ? (fromCastStart ? 0.18f : 0.34f) : (fromCastStart ? 0.56f : 0.70f));
            float rate = overhand ? 1.90f : (isShotgunQ02 ? 2.35f : 2.15f);
            float holdDur = overhand
                ? (fromCastStart ? 0.22f : 0.16f)
                : (fromCastStart ? 0.21f : 0.15f);

            st.layer = 1;
            st.blendMode = AnimationBlendMode.Blend;
            st.wrapMode = WrapMode.ClampForever;
            st.time = Mathf.Clamp(startSec, 0f, st.length);
            st.speed = rate * Mathf.Max(0f, unit.TimeScale) * unit.GetChannelMultiplier(TimeChannel.Animation);
            st.weight = 0.01f;
            st.enabled = true;

            upperThrowActive = true;
            upperThrowFromCast = fromCastStart;
            upperThrowExecuted = !fromCastStart;
            upperThrowClip = clipAlias;
            upperThrowElapsed = 0f;
            upperThrowHoldDuration = holdDur;
            upperThrowRate = rate;
            upperThrowClipTime = st.time;
            upperThrowAimDirWorld = aimDirWorld;
        }

        void StopUpperQThrow(Animation anim)
        {
            upperThrowActive = false;
            upperThrowFromCast = false;
            upperThrowExecuted = false;
            upperThrowClip = null;
            upperThrowElapsed = 0f;
            if (anim == null) return;
            DisableUpperState(anim, UpperQClipOverhand);
            DisableUpperState(anim, UpperQClipLowFlick);
            DisableUpperState(anim, UpperQClipShotgunAlt);
            DisableUpperState(anim, UpperUnsealClip);
        }

        static void DisableUpperState(Animation anim, string alias)
        {
            var st = anim[alias];
            if (st == null) return;
            st.weight = 0f;
            st.enabled = false;
        }

        static float EvaluateUpperThrowWeight(float elapsed, float holdDuration)
        {
            float fadeIn = Mathf.Clamp01(elapsed / UpperQFadeIn);
            if (elapsed <= holdDuration) return fadeIn;
            float outT = 1f - Mathf.Clamp01((elapsed - holdDuration) / UpperQFadeOut);
            return fadeIn * outT * outT * (3f - 2f * outT);
        }

        void StepUpperQThrowLate(Entry e, float dt, float clockScale)
        {
            if (!upperThrowActive) return;
            var anim = e.Animation;
            if (anim == null || string.IsNullOrEmpty(upperThrowClip) || anim[upperThrowClip] == null)
            {
                StopUpperQThrow(anim);
                return;
            }

            upperThrowElapsed += dt;
            float totalDur = upperThrowHoldDuration + UpperQFadeOut;
            if (upperThrowElapsed >= totalDur)
            {
                StopUpperQThrow(anim);
                return;
            }

            var st = anim[upperThrowClip];
            float weight = EvaluateUpperThrowWeight(upperThrowElapsed, upperThrowHoldDuration);
            float animMult = e.CurrentUnit != null ? e.CurrentUnit.GetChannelMultiplier(TimeChannel.Animation) : 1f;
            st.layer = 1;
            st.weight = weight;
            st.speed = upperThrowRate * Mathf.Max(0f, clockScale) * animMult;
            st.enabled = weight > 0.001f;
            upperThrowClipTime = st.time;

            // Smooth post-animation torso twist toward throw aim while running/kiting (stateless per-frame; skipped when frozen).
            if (dt > 0f && anim.enabled && weight > 0.01f && upperBodyBone != null && chestBone != null && upperThrowAimDirWorld.sqrMagnitude > 1e-4f)
            {
                Vector3 bodyFwd = e.Transform.forward;
                bodyFwd.y = 0f;
                if (bodyFwd.sqrMagnitude > 1e-4f)
                {
                    float deltaYaw = Vector3.SignedAngle(bodyFwd.normalized, upperThrowAimDirWorld, Vector3.up);
                    float twistDeg = Mathf.Clamp(deltaYaw, -UpperQMaxTwistDeg, UpperQMaxTwistDeg) * weight;
                    if (Mathf.Abs(twistDeg) > 0.25f)
                    {
                        upperBodyBone.rotation = Quaternion.AngleAxis(twistDeg * 0.55f, Vector3.up) * upperBodyBone.rotation;
                        chestBone.rotation = Quaternion.AngleAxis(twistDeg * 0.45f, Vector3.up) * chestBone.rotation;
                    }
                }
            }
        }

        static Vector3 ResolveAimDirWorld(Entry e, Unit unit)
        {
            if (unit != null)
            {
                var delta = unit.CastTarget.Point - unit.Position;
                if (delta.LengthSquared() > 1e-4f)
                {
                    Vector3 d = new Vector3(delta.X, 0f, delta.Y);
                    if (d.sqrMagnitude > 1e-6f) return d.normalized;
                }
            }
            if (e?.Transform != null)
            {
                Vector3 f = e.Transform.forward;
                f.y = 0f;
                if (f.sqrMagnitude > 1e-6f) return f.normalized;
            }
            return Vector3.forward;
        }

        static Vector3 ResolveThrowDirFromProjectilesOrCast(Simulation world, Entry e, Unit unit)
        {
            if (world != null && unit != null)
            {
                var projs = world.Projectiles;
                Projectile newest = null;
                for (int i = projs.Count - 1; i >= 0; i--)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.SourceItem != ItemId.None) continue;
                    if ((uint)p.AbilityIndex >= (uint)unit.Abilities.Count) continue;
                    if (!(unit.Abilities[p.AbilityIndex] is HassanQ)) continue;
                    if (newest == null || p.Elapsed < newest.Elapsed)
                        newest = p;
                }
                if (newest != null && newest.Elapsed <= 0.12f)
                {
                    Vector3 d = new Vector3(newest.Direction.X, 0f, newest.Direction.Y);
                    if (d.sqrMagnitude > 1e-6f) return d.normalized;
                }
            }
            return ResolveAimDirWorld(e, unit);
        }

        static Transform FindDescendant(Transform parent, string exactName)
        {
            if (parent == null) return null;
            if (string.Equals(parent.name, exactName, System.StringComparison.Ordinal))
                return parent;
            int childCount = parent.childCount;
            for (int i = 0; i < childCount; i++)
            {
                var found = FindDescendant(parent.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
