using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Standalone presentation helper for <see cref="NanayaF"/> (Сэнса — Цепь рикошетов), designed
    /// for Pure Nanaya (<c>qiye1.fbx</c>) with safe clip fallbacks on other rigs.
    /// Strict 1-to-1 <c>jo_fbt</c> 25+ stack <c>QY_F3</c> / <c>QY_F3_Duang</c> / <c>QY_F3_Duang2</c>
    /// animations and VFX: <c>[21] spell_throw_five</c> leaps with pure-white translucent afterimages
    /// (zero extra ribbons/trails), grounded roof crouches (<c>spell_throw_six @ 0.06s</c>), ~64°
    /// vertical wall-stands (<c>spell_six @ 0.22s</c>), Dota <c>test_part_small1.vpcf</c> hit slash +
    /// <c>QQQQQ</c> + <c>bbb</c> + <c>spell_throw_six</c> exit clone + <c>QY-FKJ</c> enemy hits, and
    /// <c>bbb</c> + <c>spell_throw_six</c> landings.
    /// </summary>
    internal sealed class NanayaFView
    {
        // jo_fbt QY_F3 / QY_F3_Duang / QY_F3_Duang2 MDX palette + Dota Nanaya F2 slash (test_part_small1.vpcf).
        const string MdxSprintRing = "war3mapimported/sprint_cast_base.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx";
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";
        const string VfxHitSlash = "particles/main/heroes/nanaya/nanaya_f2/test_part_small1.vpcf";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";

        // Crisp Nanaya parkour audio: short percussive cues on rapid bounces (ZQ / 4D-Q / 214-KJ)
        // reserving long heavy signatures (LTL-SC / QY-FKJ / Hit-D2) for initial launch & final finisher.
        const string SfxHop = "TohnoShiki/nanaya_jump";
        const string SfxWallKick = "TohnoShiki/ZQ";
        const string SfxDashLaunch = "TohnoShiki/LTL-SC";
        const string SfxDashRebound = "TohnoShiki/4D-Q";
        const string SfxPassSlice = "TohnoShiki/214-KJ";
        const string SfxFinalSlice = "TohnoShiki/QY-FKJ";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxPlanMark = "TohnoShiki/YY-EXG";

        static readonly Color FinalSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);

        // Exterior wall-cling/wall-kick sim positions sit 42u (0.42 m) outside the real 3D facade/balcony;
        // shifting boots 0.33 m back toward the facade kisses the exterior concrete cleanly (~9 cm clearance)
        // with zero toe poke while the perpendicular ~64 deg crouch projects torso & knife out over the street.
        const float WallBootInsetMeters = 0.33f;
        const float WallSurfaceFxInsetMeters = 0.34f;
        const float FirstGhostTravelMeters = 0.45f;

        // Pure jo_fbt QY_F3 white translucent afterimage tone (Ghost_Red/Green/Blue=255, alpha=125/255, fade=0.35s).
        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.32f, 0.36f, 0.44f, 1f);

        bool hasLastGhostPos;
        bool spawnedFirstPhaseGhost;
        Vector3 lastGhostPos;
        float perchSettleTimer;
        float phaseBreathTime;
        float smoothPhaseTimer;
        float smoothedFlightPitchDeg;
        Vector3 smoothedWallFacing = Vector3.forward;
        bool hasSmoothedWallFacing;
        Vector3 smoothedRoofFacing = Vector3.forward;
        bool hasSmoothedRoofFacing;
        Vector3 lastDashTravelDir = Vector3.forward;
        Vector3 lastDashOriginWorld;
        bool hasLastDashOrigin;
        Vector3 prevFeetPos;
        bool hasPrevFeetPos;
        NanayaFPhase lastPhase;
        int lastDashSegment = -1;
        bool lastDashStrikePlunge;
        float hitSfxCooldown;
        float hitShakeCooldown;
        float wallKickSfxCooldown;
        float dashSfxCooldown;

        // Cached takeoff perch surface so CueVault / CueDashSegment[0] orient takeoff rings to the roof/wall being left.
        bool lastPerchWasWallCling;
        Vector3 lastPerchWallNormal = Vector3.up;

        // Continuous pose blending across all parkour phase transitions (zero 64-degree rotation or boot-inset snaps).
        Vector3 takeoffPoseOffset;
        Quaternion takeoffPoseRot = Quaternion.identity;
        bool hasTakeoffPose;
        Vector3 smoothedPoseOffset;
        Quaternion smoothedPoseRot = Quaternion.identity;
        bool hasSmoothedPose;

        // Procedural pose applied cleanly in OnLateUpdate (preserving ground selection ring) and zeroed on exit.
        bool hasActivePose;
        bool appliedPoseTransform;
        Vector3 poseBasePos;
        Vector3 poseOffset;
        Quaternion poseRotation = Quaternion.identity;

        public void Reset(UnitViews.Entry e = null)
        {
            hasLastGhostPos = false;
            spawnedFirstPhaseGhost = false;
            lastGhostPos = Vector3.zero;
            perchSettleTimer = 0f;
            phaseBreathTime = 0f;
            smoothPhaseTimer = 0f;
            smoothedFlightPitchDeg = 0f;
            smoothedWallFacing = Vector3.forward;
            hasSmoothedWallFacing = false;
            smoothedRoofFacing = Vector3.forward;
            hasSmoothedRoofFacing = false;
            lastDashTravelDir = Vector3.forward;
            lastDashOriginWorld = Vector3.zero;
            hasLastDashOrigin = false;
            prevFeetPos = Vector3.zero;
            hasPrevFeetPos = false;
            lastPhase = NanayaFPhase.None;
            lastDashSegment = -1;
            lastDashStrikePlunge = false;
            hitSfxCooldown = 0f;
            hitShakeCooldown = 0f;
            wallKickSfxCooldown = 0f;
            dashSfxCooldown = 0f;
            lastPerchWasWallCling = false;
            lastPerchWallNormal = Vector3.up;
            takeoffPoseOffset = Vector3.zero;
            takeoffPoseRot = Quaternion.identity;
            hasTakeoffPose = false;
            smoothedPoseOffset = Vector3.zero;
            smoothedPoseRot = Quaternion.identity;
            hasSmoothedPose = false;
            hasActivePose = false;
            poseOffset = Vector3.zero;
            poseRotation = Quaternion.identity;
            RestorePoseTransformIfApplied(e, e?.CurrentUnit);
        }

        public bool Step(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, bool own, bool hidden, float unitDt)
        {
            var nf = NanayaF.Of(unit);
            var baseFeetPos = e.Transform != null ? e.Transform.position : (unit != null ? WorldScale.ToWorld(unit.Position) : Vector3.zero);
            float dt = Mathf.Clamp(unitDt, 0f, 0.10f);

            if (hitSfxCooldown > 0f) hitSfxCooldown = Mathf.Max(0f, hitSfxCooldown - dt);
            if (hitShakeCooldown > 0f) hitShakeCooldown = Mathf.Max(0f, hitShakeCooldown - dt);
            if (wallKickSfxCooldown > 0f) wallKickSfxCooldown = Mathf.Max(0f, wallKickSfxCooldown - dt);
            if (dashSfxCooldown > 0f) dashSfxCooldown = Mathf.Max(0f, dashSfxCooldown - dt);

            bool active = nf != null && nf.IsActive && unit != null && unit.IsAlive;
            if (!active)
            {
                hasLastGhostPos = false;
                spawnedFirstPhaseGhost = false;
                perchSettleTimer = 0f;
                phaseBreathTime = 0f;
                smoothPhaseTimer = 0f;
                smoothedFlightPitchDeg = 0f;
                hasSmoothedWallFacing = false;
                hasSmoothedRoofFacing = false;
                hasPrevFeetPos = false;
                lastPhase = NanayaFPhase.None;
                lastDashSegment = -1;
                lastDashStrikePlunge = false;
                hasTakeoffPose = false;
                hasSmoothedPose = false;
                hasActivePose = false;
                RestorePoseTransformIfApplied(e, unit);
                return false;
            }

            var fwdRot = FacingRot(unit);
            bool segmentChanged = nf.Phase == NanayaFPhase.Dashing
                && (nf.CurrentSegment != lastDashSegment || nf.IsCurrentSegmentStrikePlunge != lastDashStrikePlunge);
            bool enteredPhase = nf.Phase != lastPhase || segmentChanged;
            if (enteredPhase)
            {
                if (hasSmoothedPose)
                {
                    takeoffPoseOffset = smoothedPoseOffset;
                    takeoffPoseRot = smoothedPoseRot;
                    hasTakeoffPose = true;
                }
                else
                {
                    takeoffPoseOffset = Vector3.zero;
                    takeoffPoseRot = fwdRot;
                    hasTakeoffPose = false;
                }

                hasLastGhostPos = false;
                spawnedFirstPhaseGhost = false;
                perchSettleTimer = nf.Phase == NanayaFPhase.Planning ? 0.16f : 0f;
                phaseBreathTime = 0f;
                smoothPhaseTimer = nf.Phase == NanayaFPhase.Dashing ? nf.SegmentElapsed : nf.Timer;
                if (nf.Phase != NanayaFPhase.Planning)
                {
                    hasSmoothedWallFacing = false;
                    hasSmoothedRoofFacing = false;
                }
                lastPhase = nf.Phase;
                lastDashSegment = nf.Phase == NanayaFPhase.Dashing ? nf.CurrentSegment : -1;
                lastDashStrikePlunge = nf.Phase == NanayaFPhase.Dashing && nf.IsCurrentSegmentStrikePlunge;
            }
            else
            {
                // Advance phase clock smoothly at render framerate and gently reconcile with 60 Hz sim state.
                float simClock = nf.Phase == NanayaFPhase.Dashing ? nf.SegmentElapsed : nf.Timer;
                smoothPhaseTimer += dt;
                float clockDiff = simClock - smoothPhaseTimer;
                if (Mathf.Abs(clockDiff) > 0.08f)
                    smoothPhaseTimer = simClock;
                else if (dt > 0f)
                    smoothPhaseTimer += clockDiff * (1f - Mathf.Exp(-24f * dt));
            }
            phaseBreathTime += dt;

            // Update live 3D flight velocity pitch (smoothed) for natural parkour leaps and street swoops.
            if (hasPrevFeetPos && dt > 1e-4f)
            {
                var vel = (baseFeetPos - prevFeetPos) / dt;
                float horizSpeed = Mathf.Sqrt(vel.x * vel.x + vel.z * vel.z);
                float rawPitch = horizSpeed > 1.25f
                    ? Mathf.Clamp(-Mathf.Atan2(vel.y, horizSpeed) * Mathf.Rad2Deg * 0.42f, -15f, 16f)
                    : 0f;
                smoothedFlightPitchDeg = Mathf.Lerp(smoothedFlightPitchDeg, rawPitch, 1f - Mathf.Exp(-14f * dt));
            }
            else
            {
                smoothedFlightPitchDeg = 0f;
            }
            prevFeetPos = baseFeetPos;
            hasPrevFeetPos = true;

            if (nf.Phase == NanayaFPhase.Planning)
            {
                lastPerchWasWallCling = nf.PerchIsWallCling;
                lastPerchWallNormal = nf.PerchIsWallCling
                    ? ResolveWallNormalWorld(nf.PerchNormal, unit)
                    : Vector3.up;
                lastDashOriginWorld = WorldScale.ToWorld(nf.PerchPos)
                    + Vector3.up * (nf.PerchHeight * WorldScale.MetersPerUnit);
                hasLastDashOrigin = true;
            }

            if (nf.Phase == NanayaFPhase.Dashing)
                CacheDashTravelDir(nf, unit);

            if (own && owner != null)
            {
                if (nf.Phase == NanayaFPhase.Planning || nf.Phase == NanayaFPhase.Vaulting)
                    owner.ApplyFlightZoomBoost(0.14f);
                else if (nf.Phase == NanayaFPhase.Dashing || nf.Phase == NanayaFPhase.WallKickPause)
                    owner.ApplyFlightZoomBoost(0.09f);
            }

            e.ActionRemaining = 0f;
            e.PlayOutRate = -1f;

            Vector3 targetOffset = Vector3.zero;
            Quaternion targetRot = fwdRot;

            switch (nf.Phase)
            {
                case NanayaFPhase.Climbing:
                {
                    float climbDur = Mathf.Max(0.08f, nf.SegmentDuration > 1e-4f ? nf.SegmentDuration : nf.ClimbDuration);
                    float u = Mathf.Clamp01(smoothPhaseTimer / climbDur);
                    PlayLeapClip(e, unit, u, climbDur, enteredPhase, fadeSeconds: 0.09f);

                    ComputeClimbPose(nf, unit, fwdRot, u, out targetOffset, out targetRot);
                    break;
                }

                case NanayaFPhase.Vaulting:
                {
                    float vaultDur = Mathf.Max(0.08f, nf.SegmentDuration > 1e-4f ? nf.SegmentDuration : nf.VaultDuration);
                    float u = Mathf.Clamp01(smoothPhaseTimer / vaultDur);
                    PlayLeapClip(e, unit, u, vaultDur, enteredPhase, fadeSeconds: 0.09f);

                    ComputeVaultPose(nf, unit, fwdRot, u, out targetOffset, out targetRot);
                    break;
                }

                case NanayaFPhase.Planning:
                {
                    if (perchSettleTimer > 0f)
                        perchSettleTimer = Mathf.Max(0f, perchSettleTimer - dt);
                    float settle01 = Mathf.Clamp01(perchSettleTimer / 0.16f);
                    bool throwingR = unit.Casting is NanayaR || NanayaR.Of(unit)?.Phase == NanayaRPhase.KnifeFlight;

                    if (nf.PerchIsWallCling)
                    {
                        if (!throwingR)
                        {
                            // Approved ~64 deg perpendicular vertical wall-stand (spell_six @ 0.22s, 0.33m boot inset).
                            string wallClip = PickClip(e.Animation, "spell_six", "spell_four");
                            float holdT = wallClip == "spell_six" ? 0.22f : 0.30f;
                            float startT = wallClip == "spell_six" ? 0.12f : 0.20f;
                            EnsureCrossFadeToHold(e, unit, wallClip, startTime: startT, holdTime: holdT, rate: 1.20f,
                                forceRestart: enteredPhase, fadeSeconds: 0.10f);
                        }

                        var wallNormal = ResolveWallNormalWorld(nf.PerchNormal, unit);
                        var flatFacing = UpdateSmoothedWallFacing(unit, wallNormal, dt, snap: enteredPhase || throwingR);
                        float breathDeg = throwingR ? 0f : (Mathf.Sin(phaseBreathTime * 3.1f) * 1.2f + settle01 * 2.5f);
                        ComputePerpendicularWallStandPose(wallNormal, flatFacing, breathDeg, out targetOffset, out targetRot);
                    }
                    else
                    {
                        if (!throwingR)
                        {
                            // Grounded one-knee rooftop stalker crouch (spell_throw_six @ 0.06s).
                            string roofClip = PickClip(e.Animation, "spell_throw_six", "spell_four", "spell_six");
                            float holdT = roofClip == "spell_throw_six" ? 0.06f : (roofClip == "spell_four" ? 0.30f : 0.22f);
                            float startT = roofClip == "spell_throw_six" ? 0.00f : 0.16f;
                            EnsureCrossFadeToHold(e, unit, roofClip, startTime: startT, holdTime: holdT, rate: 1.00f,
                                forceRestart: enteredPhase, fadeSeconds: 0.10f);
                        }

                        var roofFacing = UpdateSmoothedRoofFacing(unit, dt, snap: enteredPhase || throwingR);
                        var roofRot = Quaternion.LookRotation(roofFacing, Vector3.up);
                        float breathDeg = throwingR ? 0f : (Mathf.Sin(phaseBreathTime * 3.0f) * 1.5f + settle01 * 3.2f);
                        targetRot = roofRot * Quaternion.Euler(breathDeg, 0f, 0f);
                    }
                    break;
                }

                case NanayaFPhase.WallKickPause:
                {
                    // Approved ~64 deg perpendicular wall-stand crouch braced onto CurrentWallKickNormal.
                    string kickClip = PickClip(e.Animation, "spell_six", "spell_four");
                    float holdT = kickClip == "spell_six" ? 0.22f : 0.30f;
                    float startT = kickClip == "spell_six" ? 0.14f : 0.20f;
                    EnsureCrossFadeToHold(e, unit, kickClip, startTime: startT, holdTime: holdT, rate: 1.35f,
                        forceRestart: enteredPhase, fadeSeconds: 0.06f);

                    var wallNormal = ResolveCurrentWallKickNormal(nf, unit);
                    var outFacing = ResolveFacingHorizontal(unit, wallNormal);
                    float kickProgress = Mathf.Clamp01(smoothPhaseTimer / Mathf.Max(0.04f, nf.WallKickPauseDuration));
                    float pushTilt = Mathf.Lerp(3.5f, -3.5f, Mathf.SmoothStep(0f, 1f, kickProgress));
                    ComputePerpendicularWallStandPose(wallNormal, outFacing, pushTilt, out targetOffset, out targetRot);
                    break;
                }

                case NanayaFPhase.Dashing:
                {
                    float dashDur = Mathf.Max(0.08f, nf.SegmentDuration);
                    float u = ComputeRenderedSegmentProgress(nf, baseFeetPos, smoothPhaseTimer, dashDur);
                    PlayLeapClip(e, unit, u, dashDur, enteredPhase, fadeSeconds: nf.BouncesCompleted == 0 ? 0.08f : 0.07f);

                    ComputeDashPose(nf, unit, u, out targetOffset, out targetRot);
                    break;
                }
            }

            if (!hasSmoothedPose || dt <= 0f)
            {
                smoothedPoseOffset = targetOffset;
                smoothedPoseRot = targetRot;
                hasSmoothedPose = true;
            }
            else
            {
                float posRate = nf.Phase == NanayaFPhase.Planning ? 22f : 30f;
                float rotRate = nf.Phase == NanayaFPhase.Planning ? 18f : 24f;
                smoothedPoseOffset = Vector3.Lerp(smoothedPoseOffset, targetOffset, 1f - Mathf.Exp(-posRate * dt));
                smoothedPoseRot = Quaternion.Slerp(smoothedPoseRot, targetRot, 1f - Mathf.Exp(-rotRate * dt));
            }

            if (nf.Phase == NanayaFPhase.Climbing || nf.Phase == NanayaFPhase.Vaulting)
            {
                SpawnLivePoseGhostDistance(owner, e, entryIndex, unit, hidden,
                    baseFeetPos + smoothedPoseOffset, smoothedPoseRot,
                    spacingMeters: 1.35f, startAlpha: 0.50f, fadeDelay: 0.06f, fadeDuration: 0.34f);
            }
            else if (nf.Phase == NanayaFPhase.Dashing)
            {
                // Tighten afterimage streak as multi-bounce chain escalates (1.25m -> 0.75m).
                float ghostSpacing = Mathf.Max(0.75f, 1.25f - nf.BouncesCompleted * 0.13f);
                float ghostAlpha = Mathf.Min(0.68f, 0.54f + nf.BouncesCompleted * 0.035f);
                SpawnLivePoseGhostDistance(owner, e, entryIndex, unit, hidden,
                    baseFeetPos + smoothedPoseOffset, smoothedPoseRot,
                    spacingMeters: ghostSpacing, startAlpha: ghostAlpha, fadeDelay: 0.06f, fadeDuration: 0.36f);
            }

            poseBasePos = baseFeetPos;
            poseOffset = smoothedPoseOffset;
            poseRotation = smoothedPoseRot;
            hasActivePose = true;

            return true;
        }

        public void OnLateUpdate(UnitViews.Entry e)
        {
            if (e == null || e.Transform == null)
                return;

            var unit = e.CurrentUnit;
            var nf = unit != null ? NanayaF.Of(unit) : null;
            if (!hasActivePose || nf == null || !nf.IsActive || !unit.IsAlive)
            {
                hasActivePose = false;
                RestorePoseTransformIfApplied(e, unit);
                return;
            }

            ApplyPoseTransformPreservingRing(e, poseBasePos + poseOffset, poseRotation);
            appliedPoseTransform = true;
        }

        public bool OnAbilityCue(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, Ability ab, in SimEvent ev,
            bool own, bool hidden, bool hasOwnUnit, System.Numerics.Vector2 lastOwnUnitPos)
        {
            if (!(ab is NanayaF nf)) return false;

            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var cueGround = ev.Position != default ? WorldScale.ToWorld(ev.Position) : casterWorld;

            switch (ev.SecondaryId)
            {
                case NanayaF.CueClimb:
                {
                    if (!hidden)
                    {
                        // jo_fbt QY_F3 takeoff circle (L133038 sprint_cast_base.mdx).
                        var ring = owner.SpawnTimed(MdxSprintRing, unit, -1, null, 0.36f,
                            casterWorld + Vector3.up * 0.06f, Quaternion.identity, destroyImmediate: true);
                        if (ring != null) ring.Scale = 0.75f;
                        UnitViews.PlaySound(e, SfxHop, 0.50f);
                    }
                    break;
                }

                case NanayaF.CueVault:
                {
                    if (!hidden)
                    {
                        Vector3 takeoffPos;
                        Quaternion takeoffRot;
                        if (lastPerchWasWallCling)
                        {
                            takeoffPos = casterWorld - lastPerchWallNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.38f;
                            takeoffRot = SurfaceRot(lastPerchWallNormal);
                        }
                        else
                        {
                            takeoffPos = casterWorld + Vector3.up * 0.06f;
                            takeoffRot = Quaternion.identity;
                        }

                        var ring = owner.SpawnTimed(MdxSprintRing, unit, -1, null, 0.34f,
                            takeoffPos, takeoffRot, destroyImmediate: true);
                        if (ring != null) ring.Scale = 0.85f;
                        SpawnBurstRing(owner, unit, takeoffPos, takeoffRot, 0.42f, 2.60f);
                        UnitViews.PlaySound(e, SfxHop, 0.54f);
                    }
                    if (own) FollowCamera.Shake(0.30f, 0.045f);
                    break;
                }

                case NanayaF.CuePerchReady:
                {
                    lastPerchWasWallCling = nf.PerchIsWallCling;
                    lastPerchWallNormal = nf.PerchIsWallCling
                        ? ResolveWallNormalWorld(nf.PerchNormal, unit)
                        : Vector3.up;

                    if (!hidden)
                    {
                        if (nf.PerchIsWallCling)
                        {
                            var wallFacePos = casterWorld - lastPerchWallNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.35f;
                            SpawnBurstRing(owner, unit, wallFacePos, SurfaceRot(lastPerchWallNormal), 0.36f, 2.80f);
                        }
                        else
                        {
                            SpawnBurstRing(owner, unit, casterWorld + Vector3.up * 0.06f, Quaternion.identity, 0.36f, 2.80f);
                        }
                    }
                    break;
                }

                case NanayaF.CuePlanNode:
                {
                    // Tactile wall-mark feedback on every Q route node placement (rising chime per node).
                    if (!hidden && nf.Nodes != null && nf.Nodes.Count >= 2)
                    {
                        var lastNode = nf.Nodes[nf.Nodes.Count - 1];
                        var nodeWorld = WorldScale.ToWorld(lastNode.Pos) + Vector3.up * (lastNode.Height * WorldScale.MetersPerUnit);
                        Quaternion markerRot = Quaternion.identity;
                        if (lastNode.IsWall && lastNode.Normal.LengthSquared() > 1e-4f)
                        {
                            var nWorld = new Vector3(lastNode.Normal.X, 0f, lastNode.Normal.Y).normalized;
                            markerRot = SurfaceRot(nWorld);
                            nodeWorld -= nWorld * WallSurfaceFxInsetMeters;
                        }
                        else
                        {
                            nodeWorld += Vector3.up * 0.06f;
                        }

                        var markRing = owner.SpawnTimed(MdxSprintRing, unit, -1, null, 0.34f,
                            nodeWorld, markerRot, destroyImmediate: true);
                        if (markRing != null) markRing.Scale = 0.75f;
                        SpawnBurstRing(owner, unit, nodeWorld, markerRot, 0.38f, 2.80f);
                        if (own)
                        {
                            float nodePitch = 1.00f + Mathf.Min(3, Mathf.Max(0, nf.Nodes.Count - 2)) * 0.06f;
                            owner.PlayPositionalSound(SfxPlanMark, nodeWorld, unit.TimeScale, unit.Id,
                                volumeScale: 0.34f, spatial: false, pitchScale: nodePitch);
                        }
                    }
                    if (own) FollowCamera.Shake(0.18f, 0.035f);
                    break;
                }

                case NanayaF.CueDashSegment:
                {
                    CacheDashTravelDir(nf, unit);
                    int bounces = nf.BouncesCompleted;
                    float escalate = 1f + bounces * 0.08f;
                    if (!hidden)
                    {
                        // Spawn takeoff burst ring only on the initial perch launch (subsequent wall kicks already
                        // fired sprint_cast_base + bbb on that exact facade 0.08 s earlier in CueWallKick).
                        if (bounces == 0)
                        {
                            Vector3 takeoffNormal = lastPerchWasWallCling ? lastPerchWallNormal : Vector3.up;
                            bool verticalTakeoff = Mathf.Abs(takeoffNormal.y) < 0.5f;
                            Vector3 takeoffPos = verticalTakeoff
                                ? casterWorld - takeoffNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.42f
                                : casterWorld + Vector3.up * 0.06f;
                            SpawnBurstRing(owner, unit, takeoffPos, SurfaceRot(takeoffNormal), 0.45f, 2.50f);
                        }

                        var dashFwd = ResolveDashTravelDir(nf, unit);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        // Spawn sonic cone slightly forward into open street air (never buried behind the wall face).
                        var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.26f,
                            casterWorld + dashFwd * 0.18f + Vector3.up * 0.55f, dashRot, destroyImmediate: true);
                        if (cone != null) cone.Scale = 0.78f * escalate;

                        if (dashSfxCooldown <= 0f)
                        {
                            if (bounces == 0)
                            {
                                owner.PlayPositionalSound(SfxDashLaunch, casterWorld, unit.TimeScale, unit.Id, volumeScale: 0.48f);
                            }
                            else
                            {
                                float pitch = 1.00f + Mathf.Min(4, bounces) * 0.05f;
                                owner.PlayPositionalSound(SfxDashRebound, casterWorld, unit.TimeScale, unit.Id,
                                    volumeScale: Mathf.Min(0.44f, 0.34f + bounces * 0.025f), pitchScale: pitch);
                            }
                            dashSfxCooldown = 0.09f;
                        }
                    }
                    if (own) FollowCamera.Shake(0.22f * escalate, 0.04f);
                    break;
                }

                case NanayaF.CueWallKick:
                {
                    var wallWorld = cueGround + Vector3.up * (nf.CasterHeight * WorldScale.MetersPerUnit);
                    var wallNormal = ResolveCurrentWallKickNormal(nf, unit);
                    int bounces = nf.BouncesCompleted;
                    float escalate = 1f + bounces * 0.08f;
                    if (!hidden)
                    {
                        var wallFacePos = wallWorld - wallNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.42f;
                        var wallPlaneRot = SurfaceRot(wallNormal);

                        var impactRing = owner.SpawnTimed(MdxSprintRing, unit, -1, null, 0.32f,
                            wallFacePos, wallPlaneRot, destroyImmediate: true);
                        if (impactRing != null) impactRing.Scale = 0.84f * escalate;
                        SpawnBurstRing(owner, unit, wallFacePos + wallNormal * 0.04f, wallPlaneRot, 0.44f * escalate, 2.50f);

                        if (wallKickSfxCooldown <= 0f)
                        {
                            float kickPitch = 1.02f + Mathf.Min(4, bounces) * 0.05f;
                            owner.PlayPositionalSound(SfxWallKick, wallFacePos, unit.TimeScale, unit.Id,
                                volumeScale: Mathf.Min(0.54f, 0.42f + bounces * 0.03f), pitchScale: kickPitch);
                            wallKickSfxCooldown = 0.09f;
                        }

                        if (e.ModelPrefab != null && owner != null)
                        {
                            var outFacing = ResolveFacingHorizontal(unit, wallNormal);
                            ComputePerpendicularWallStandPose(wallNormal, outFacing, 2.0f, out var kickOffset, out var kickRot);
                            string kickClip = PickClip(e.Animation, "spell_six", "spell_four");
                            float kickTime = kickClip == "spell_six" ? 0.22f : 0.30f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                wallWorld + kickOffset,
                                kickRot,
                                kickClip,
                                kickTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.06f,
                                startAlpha: 0.56f,
                                fadeDelay: 0.04f,
                                fadeDuration: 0.28f,
                                tint: GhostTint,
                                glow: GhostGlow,
                                hideWithOwner: false);
                        }
                    }
                    if (own) FollowCamera.Shake(0.38f * escalate, 0.05f);
                    break;
                }

                case NanayaF.CueSegmentHit:
                {
                    bool victimIsLocal = hasOwnUnit
                        && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 180f;

                    // No full-screen white strobe on mid-chain bounce strikes (reserved strictly for CueFinalStrike).
                    if (!hidden)
                    {
                        var dashFwd = ResolveStrikeForward(nf, unit, casterWorld, cueGround);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var hitCenter = cueGround + Vector3.up * 0.95f;

                        SpawnHitSlash(owner, unit, nf, cueGround, dashFwd, isFinal: false);

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.32f,
                            hitCenter, dashRot, destroyImmediate: true);
                        if (spark != null) spark.Scale = 1.05f;

                        var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.44f,
                            hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                        if (pa1 != null) pa1.Scale = 0.72f;

                        // Crisp frozen crouch afterimage right at the strike point as Nanaya rebounds up to the next wall.
                        if (e.ModelPrefab != null && owner != null)
                        {
                            string hitCloneClip = PickClip(e.Animation, "spell_throw_six", "spell_four", "spell_six");
                            float hitCloneTime = hitCloneClip == "spell_throw_six" ? 0.06f : 0.22f;
                            var clonePos = cueGround - dashFwd * 0.30f;
                            clonePos.y = WorldScale.GroundY(clonePos.x, clonePos.z);
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                clonePos,
                                dashRot,
                                hitCloneClip,
                                hitCloneTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.05f,
                                startAlpha: 0.54f,
                                fadeDelay: 0.08f,
                                fadeDuration: 0.26f,
                                tint: GhostTint,
                                glow: GhostGlow,
                                hideWithOwner: false);
                        }

                        if (hitSfxCooldown <= 0f)
                        {
                            int bIdx = nf != null ? nf.LastStrikeBounceIndex : 0;
                            float pitch = 1.00f + Mathf.Min(4, bIdx) * 0.055f;
                            owner.PlayPositionalSound(SfxPassSlice, hitCenter, unit.TimeScale, unit.Id,
                                volumeScale: 0.52f, pitchScale: pitch);
                            hitSfxCooldown = 0.11f;
                        }
                    }
                    if ((own || victimIsLocal) && hitShakeCooldown <= 0f)
                    {
                        FollowCamera.Shake(0.48f, 0.055f);
                        hitShakeCooldown = 0.11f;
                    }
                    break;
                }

                case NanayaF.CueFinalStrike:
                {
                    // Tohno-R-style instant flash-through strike on F-W contact: single decisive flash/audio crunch + grounded finish pose.
                    hasActivePose = false;
                    hasSmoothedPose = false;
                    hasTakeoffPose = false;
                    RestorePoseTransformIfApplied(e, unit);

                    bool victimIsLocal = hasOwnUnit
                        && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 220f;
                    if (own || victimIsLocal)
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.24f), new Color(1.00f, 1.00f, 1.00f, 0.00f), 0.10f);

                    if (!hidden)
                    {
                        var dashFwd = ResolveStrikeForward(nf, unit, casterWorld, cueGround);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var hitCenter = cueGround + Vector3.up * 0.95f;

                        SpawnHitSlash(owner, unit, nf, cueGround, dashFwd, isFinal: true);
                        hasLastDashOrigin = false;

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.38f,
                            hitCenter, dashRot, destroyImmediate: true);
                        if (spark != null) spark.Scale = 1.30f;

                        var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.52f,
                            hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                        if (pa1 != null) pa1.Scale = 0.88f;
                        var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.52f,
                            hitCenter, dashRot, destroyImmediate: true);
                        if (pa2 != null) pa2.Scale = 0.88f;

                        // Flat magenta crescent cut across victim chest (calibrated Nanaya e_basicstrike_blue).
                        var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f,
                            cueGround - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot, destroyImmediate: true);
                        if (arc != null)
                        {
                            arc.Scale = 2.65f;
                            arc.SetTint(FinalSlashTint);
                            arc.BindClock(unit.Id, 1.75f);
                            arc.TimeScale = 1.75f;
                            arc.SetSuppressParticles(true);
                        }

                        var stomp = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.72f,
                            cueGround + Vector3.up * 0.04f, Quaternion.identity, destroyImmediate: true);
                        if (stomp != null) stomp.Scale = 0.92f;

                        SpawnBurstRing(owner, unit, cueGround + Vector3.up * 0.06f, Quaternion.identity, 1.10f, 1.85f);

                        if (e.ModelPrefab != null)
                        {
                            // Place exit clone strictly on walkable ground between victim and Nanaya's settled landing
                            // position so it never clips into a nearby building wall.
                            Vector3 toLand = new Vector3(casterWorld.x - cueGround.x, 0f, casterWorld.z - cueGround.z);
                            Vector3 clonePos = toLand.sqrMagnitude > 0.16f
                                ? cueGround + toLand.normalized * Mathf.Min(0.65f, toLand.magnitude * 0.50f)
                                : cueGround + dashFwd * 0.55f;
                            clonePos.y = WorldScale.GroundY(clonePos.x, clonePos.z);

                            string cloneClip = PickClip(e.Animation, "spell_throw_six", "spell_six", "spell_four");
                            float cloneTime = cloneClip == "spell_throw_six" ? 0.06f : 0.22f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                clonePos,
                                dashRot,
                                cloneClip,
                                cloneTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.06f,
                                startAlpha: 0.58f,
                                fadeDelay: 0.26f,
                                fadeDuration: 0.30f,
                                tint: GhostTint,
                                glow: GhostGlow,
                                hideWithOwner: false);
                        }

                        owner.PlayPositionalSound(SfxFinalSlice, hitCenter, unit.TimeScale, unit.Id, volumeScale: 0.78f);
                        owner.PlayPositionalSound(SfxHeavySlam, hitCenter, unit.TimeScale, unit.Id, volumeScale: 0.46f);
                        hitSfxCooldown = 0.14f;

                        // Grounded follow-through finish pose right behind the victim (matching Tohno R impact crunch).
                        string finishClip = PickClip(e.Animation, "spell_slam_five", "spell_throw_six", "spell_six");
                        float finishStart = finishClip == "spell_slam_five" ? 0.24f : 0.00f;
                        PlayLandCrossFade(e, unit, finishClip, finishStart, 1.25f, 0.24f, 1.15f, fadeSeconds: 0.04f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.25f, 0.11f);
                    break;
                }

                case NanayaF.CueLandFinish:
                {
                    hasActivePose = false;
                    hasSmoothedPose = false;
                    hasTakeoffPose = false;
                    RestorePoseTransformIfApplied(e, unit);

                    if (!hidden)
                    {
                        // Exact jo_fbt QY_F3_Duang2 L133417 bbb.mdx (scale 1.15) + [22] spell_throw_six landing crouch (no extra ZQ thud).
                        SpawnBurstRing(owner, unit, cueGround + Vector3.up * 0.06f, Quaternion.identity, 1.15f, 1.80f);

                        string landClip = PickClip(e.Animation, "spell_throw_six", "spell_six", "spell_four");
                        float landStart = landClip == "spell_throw_six" ? 0.00f : (landClip == "spell_six" ? 0.20f : 0.28f);
                        PlayLandCrossFade(e, unit, landClip, landStart, 0.85f, 0.20f, 1.00f, fadeSeconds: 0.08f);
                    }
                    if (own) FollowCamera.Shake(0.62f, 0.07f);
                    break;
                }

                case NanayaF.CueCancelDrop:
                {
                    hasActivePose = false;
                    hasSmoothedPose = false;
                    hasTakeoffPose = false;
                    RestorePoseTransformIfApplied(e, unit);

                    if (!hidden)
                    {
                        SpawnBurstRing(owner, unit, cueGround + Vector3.up * 0.06f, Quaternion.identity, 0.42f, 2.60f);
                        UnitViews.PlaySound(e, SfxHop, 0.36f);

                        string dropClip = PickClip(e.Animation, "spell_throw_six", "spell_six", "spell_four");
                        float dropStart = dropClip == "spell_throw_six" ? 0.00f : (dropClip == "spell_six" ? 0.20f : 0.28f);
                        PlayLandCrossFade(e, unit, dropClip, dropStart, 1.00f, 0.16f, 1.15f, fadeSeconds: 0.08f);
                    }
                    break;
                }
            }

            return true;
        }

        static void PlayLeapClip(UnitViews.Entry e, Unit unit, float progress01, float phaseDuration, bool enteredPhase, float fadeSeconds)
        {
            if (e.Animation == null) return;
            string clip = PickClip(e.Animation, "spell_throw_five", "spell_three_alternate", "spell_throw_four");
            if (!(e.Animation[clip] is AnimationState st)) return;

            float maxT = Mathf.Max(0.05f, st.length - 0.01f);
            float startT = clip == "spell_throw_five" ? Mathf.Min(0.45f, maxT) : 0.05f;
            float endT = clip == "spell_throw_five" ? Mathf.Min(1.34f, maxT) : maxT;
            float clampedProgress = Mathf.Clamp01(progress01);
            float targetT = Mathf.Lerp(startT, endT, clampedProgress);
            float baseRate = Mathf.Clamp((endT - startT) / Mathf.Max(0.10f, phaseDuration), 0.35f, 3.20f);

            st.wrapMode = WrapMode.ClampForever;
            if (enteredPhase || e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                bool alreadyPlayingSame = e.Clip == clip && e.Animation.IsPlaying(clip);
                st.time = Mathf.Clamp(targetT, 0f, maxT);
                st.speed = baseRate * unit.TimeScale;
                if (!alreadyPlayingSame)
                {
                    float fade = ViewClock.ScaledCrossFade(fadeSeconds, unit.TimeScale);
                    if (fade > 0f)
                        e.Animation.CrossFade(clip, fade, PlayMode.StopSameLayer);
                    else
                        e.Animation.Play(clip, PlayMode.StopSameLayer);
                }
                e.Clip = clip;
                e.ActionBaseRate = baseRate;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
            }
            else
            {
                float err = targetT - st.time;
                float trackedRate = clampedProgress >= 0.99f && st.time >= endT - 0.01f
                    ? 0f
                    : Mathf.Clamp(baseRate + err * 6.0f, 0.20f, 3.60f);
                st.speed = trackedRate * unit.TimeScale;
                e.ActionBaseRate = trackedRate;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
            }
            e.Bodygroups?.ApplyAt(st.clip, st.time);
        }

        void ComputeClimbPose(NanayaF nf, Unit unit, Quaternion fwdRot, float u, out Vector3 offset, out Quaternion rot)
        {
            float pitchWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.66f) / 0.34f)));
            offset = Vector3.zero;
            rot = fwdRot * Quaternion.Euler(smoothedFlightPitchDeg * pitchWeight, 0f, 0f);

            if (nf.PerchIsWallCling && u > 0.66f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, (u - 0.66f) / 0.34f);
                var wallNormal = ResolveWallNormalWorld(nf.PerchNormal, unit);
                ComputePerpendicularWallStandPose(wallNormal, wallNormal, 0f, out var wallOffset, out var wallRot);
                offset = Vector3.Lerp(offset, wallOffset, blend);
                rot = Quaternion.Slerp(rot, wallRot, blend);
            }
        }

        void ComputeVaultPose(NanayaF nf, Unit unit, Quaternion fwdRot, float u, out Vector3 offset, out Quaternion rot)
        {
            float pitchWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.20f))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.66f) / 0.34f)));
            offset = Vector3.zero;
            rot = fwdRot * Quaternion.Euler(smoothedFlightPitchDeg * pitchWeight, 0f, 0f);

            if (hasTakeoffPose && u < 0.24f)
            {
                float tOut = Mathf.SmoothStep(0f, 1f, u / 0.24f);
                offset = Vector3.Lerp(takeoffPoseOffset, offset, tOut);
                rot = Quaternion.Slerp(takeoffPoseRot, rot, tOut);
            }

            if (nf.PerchIsWallCling && u > 0.66f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, (u - 0.66f) / 0.34f);
                var wallNormal = ResolveWallNormalWorld(nf.PerchNormal, unit);
                ComputePerpendicularWallStandPose(wallNormal, wallNormal, 0f, out var wallOffset, out var wallRot);
                offset = Vector3.Lerp(offset, wallOffset, blend);
                rot = Quaternion.Slerp(rot, wallRot, blend);
            }
        }

        void ComputeDashPose(NanayaF nf, Unit unit, float u, out Vector3 offset, out Quaternion rot)
        {
            var travelDir = ResolveDashTravelDir(nf, unit);
            var dashFwdRot = Quaternion.LookRotation(travelDir, Vector3.up);
            float pitchWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.70f) / 0.30f)));
            offset = Vector3.zero;
            rot = dashFwdRot * Quaternion.Euler(smoothedFlightPitchDeg * pitchWeight, 0f, 0f);

            if (hasTakeoffPose && u < 0.22f)
            {
                float tOut = Mathf.SmoothStep(0f, 1f, u / 0.22f);
                offset = Vector3.Lerp(takeoffPoseOffset, offset, tOut);
                rot = Quaternion.Slerp(takeoffPoseRot, rot, tOut);
            }

            if (nf.CurrentSegmentToWall && u > 0.70f)
            {
                float blend = Mathf.SmoothStep(0f, 1f, (u - 0.70f) / 0.30f);
                var nextWallNormal = ResolveIncomingWallNormal(nf, unit, -travelDir);
                ComputePerpendicularWallStandPose(nextWallNormal, nextWallNormal, 0f, out var wallOffset, out var wallRot);
                offset = Vector3.Lerp(offset, wallOffset, blend);
                rot = Quaternion.Slerp(rot, wallRot, blend);
            }
        }

        static float ComputeRenderedSegmentProgress(NanayaF nf, Vector3 baseFeetPos, float smoothTimer, float segDur)
        {
            var segDelta = nf.SegmentToPos - nf.SegmentFromPos;
            float lenSq = segDelta.LengthSquared();
            if (lenSq > 1e-2f)
            {
                var curSim = WorldScale.ToSim(baseFeetPos);
                float proj = System.Numerics.Vector2.Dot(curSim - nf.SegmentFromPos, segDelta) / lenSq;
                return Mathf.Clamp01(proj);
            }
            return segDur > 1e-4f ? Mathf.Clamp01(smoothTimer / segDur) : 1f;
        }

        void CacheDashTravelDir(NanayaF nf, Unit unit)
        {
            if (nf != null && nf.Phase == NanayaFPhase.Dashing)
            {
                lastDashOriginWorld = WorldScale.ToWorld(nf.SegmentFromPos)
                    + Vector3.up * (nf.SegmentFromHeight * WorldScale.MetersPerUnit);
                hasLastDashOrigin = true;
            }
            var delta = nf.SegmentToPos - nf.SegmentFromPos;
            if (delta.LengthSquared() > 1e-4f)
            {
                var d = new Vector3(delta.X, 0f, delta.Y);
                if (d.sqrMagnitude > 1e-6f)
                {
                    lastDashTravelDir = d.normalized;
                    return;
                }
            }
            lastDashTravelDir = ResolveFacingHorizontal(unit, lastDashTravelDir);
        }

        Vector3 ResolveDashTravelDir(NanayaF nf, Unit unit)
        {
            if (nf != null)
            {
                var delta = nf.SegmentToPos - nf.SegmentFromPos;
                if (delta.LengthSquared() > 1e-4f)
                {
                    var d = new Vector3(delta.X, 0f, delta.Y);
                    if (d.sqrMagnitude > 1e-6f)
                        return d.normalized;
                }
            }
            if (lastDashTravelDir.sqrMagnitude > 1e-4f)
                return lastDashTravelDir.normalized;
            return ResolveFacingHorizontal(unit, Vector3.forward);
        }

        static Vector3 ResolveIncomingWallNormal(NanayaF nf, Unit unit, Vector3 fallback)
        {
            if (nf != null && nf.Nodes != null)
            {
                int nextIdx = nf.CurrentSegment + 1;
                if (nextIdx >= 0 && nextIdx < nf.Nodes.Count && nf.Nodes[nextIdx].Normal.LengthSquared() > 1e-4f)
                {
                    var n = nf.Nodes[nextIdx].Normal;
                    return new Vector3(n.X, 0f, n.Y).normalized;
                }
            }
            return fallback.sqrMagnitude > 1e-4f ? fallback.normalized : ResolveFacingHorizontal(unit, Vector3.forward);
        }

        Vector3 UpdateSmoothedWallFacing(Unit unit, Vector3 wallNormal, float dt, bool snap)
        {
            var target = ResolveFacingHorizontal(unit, wallNormal);
            if (!hasSmoothedWallFacing || snap || dt <= 0f)
            {
                smoothedWallFacing = target;
                hasSmoothedWallFacing = true;
                return smoothedWallFacing;
            }
            float k = 1f - Mathf.Exp(-14f * dt);
            var blended = Vector3.Lerp(smoothedWallFacing, target, k);
            smoothedWallFacing = blended.sqrMagnitude > 1e-4f ? blended.normalized : target;
            return smoothedWallFacing;
        }

        Vector3 UpdateSmoothedRoofFacing(Unit unit, float dt, bool snap)
        {
            var target = ResolveFacingHorizontal(unit, Vector3.forward);
            if (!hasSmoothedRoofFacing || snap || dt <= 0f)
            {
                smoothedRoofFacing = target;
                hasSmoothedRoofFacing = true;
                return smoothedRoofFacing;
            }
            float k = 1f - Mathf.Exp(-16f * dt);
            var blended = Vector3.Slerp(smoothedRoofFacing, target, k);
            smoothedRoofFacing = blended.sqrMagnitude > 1e-4f ? blended.normalized : target;
            return smoothedRoofFacing;
        }

        static void ComputePerpendicularWallStandPose(Vector3 wallNormal, Vector3 flatFacing, float breathPitchDeg,
            out Vector3 offset, out Quaternion rot)
        {
            // True ~64 deg perpendicular wall-stand: boots plant directly onto the vertical facade (-wallNormal * 0.33m)
            // while Nanaya's deep spell_six crouch projects cleanly outward into the street, readable on ALL 4 wall faces.
            var wallUp = (wallNormal * 0.90f + Vector3.up * 0.44f).normalized;
            var rawFwd = Vector3.down * 0.72f + flatFacing * 0.68f;
            var wallFwd = Vector3.ProjectOnPlane(rawFwd, wallUp);
            if (wallFwd.sqrMagnitude < 1e-4f)
                wallFwd = Vector3.ProjectOnPlane(Vector3.down, wallUp);
            if (wallFwd.sqrMagnitude < 1e-4f)
                wallFwd = Vector3.Cross(wallUp, Vector3.right);
            wallFwd.Normalize();

            offset = -wallNormal * WallBootInsetMeters;
            var baseRot = Quaternion.LookRotation(wallFwd, wallUp);
            rot = Mathf.Abs(breathPitchDeg) > 1e-3f
                ? baseRot * Quaternion.Euler(breathPitchDeg, 0f, 0f)
                : baseRot;
        }

        static Vector3 ResolveFacingHorizontal(Unit unit, Vector3 fallback)
        {
            if (unit != null && unit.Facing.LengthSquared() > 1e-6f)
                return new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized;
            return fallback.sqrMagnitude > 1e-4f ? fallback.normalized : Vector3.forward;
        }

        static Vector3 ResolveWallNormalWorld(System.Numerics.Vector2 simNormal, Unit unit)
        {
            if (simNormal.LengthSquared() > 1e-4f)
                return new Vector3(simNormal.X, 0f, simNormal.Y).normalized;
            return ResolveFacingHorizontal(unit, Vector3.forward);
        }

        static Vector3 ResolveCurrentWallKickNormal(NanayaF nf, Unit unit)
        {
            if (nf != null)
            {
                if (nf.CurrentWallKickNormal.LengthSquared() > 1e-4f)
                    return new Vector3(nf.CurrentWallKickNormal.X, 0f, nf.CurrentWallKickNormal.Y).normalized;
                int reachedIdx = nf.CurrentSegment + 1;
                if (nf.Nodes != null && reachedIdx >= 0 && reachedIdx < nf.Nodes.Count
                    && nf.Nodes[reachedIdx].Normal.LengthSquared() > 1e-4f)
                {
                    var n = nf.Nodes[reachedIdx].Normal;
                    return new Vector3(n.X, 0f, n.Y).normalized;
                }
            }
            return ResolveWallNormalWorld(default, unit);
        }

        static Quaternion SurfaceRot(Vector3 outwardNormal)
        {
            if (outwardNormal.sqrMagnitude < 1e-4f) return Quaternion.identity;
            return Quaternion.FromToRotation(Vector3.up, outwardNormal.normalized);
        }

        void RestorePoseTransformIfApplied(UnitViews.Entry e, Unit unit)
        {
            if (!appliedPoseTransform) return;
            appliedPoseTransform = false;
            if (e == null || e.Transform == null) return;

            Quaternion uprightRot;
            if (unit != null && unit.Facing.LengthSquared() > 1e-6f)
            {
                uprightRot = FacingRot(unit);
            }
            else
            {
                var flatFwd = Vector3.ProjectOnPlane(e.Transform.forward, Vector3.up);
                uprightRot = flatFwd.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(flatFwd.normalized, Vector3.up)
                    : Quaternion.identity;
            }
            ApplyPoseTransformPreservingRing(e, e.Transform.position, uprightRot);
        }

        static void ApplyPoseTransformPreservingRing(UnitViews.Entry e, Vector3 worldPos, Quaternion worldRot)
        {
            var ringTr = e.Ring != null ? e.Ring.transform : null;
            Vector3 savedRingPos = default;
            Quaternion savedRingRot = default;
            if (ringTr != null)
            {
                savedRingPos = ringTr.position;
                savedRingRot = ringTr.rotation;
            }

            e.Transform.SetPositionAndRotation(worldPos, worldRot);

            if (ringTr != null)
                ringTr.SetPositionAndRotation(savedRingPos, savedRingRot);
        }

        void SpawnLivePoseGhostDistance(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, bool hidden,
            Vector3 worldPos, Quaternion worldRot, float spacingMeters, float startAlpha, float fadeDelay, float fadeDuration)
        {
            if (hidden || e.Transform == null || e.ModelPrefab == null || owner == null) return;
            if (!hasLastGhostPos)
            {
                lastGhostPos = worldPos;
                hasLastGhostPos = true;
                spawnedFirstPhaseGhost = false;
                return;
            }

            float dist = Vector3.Distance(lastGhostPos, worldPos);
            if (dist > 10f)
            {
                lastGhostPos = worldPos;
                return;
            }

            float threshold = spawnedFirstPhaseGhost ? spacingMeters : FirstGhostTravelMeters;
            if (dist < threshold) return;

            lastGhostPos = worldPos;
            spawnedFirstPhaseGhost = true;

            string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
            float clipTime = e.Animation != null && e.Animation[clip] is AnimationState st ? st.time : 0f;
            owner.SpawnIkkiAfterimage(
                e.ModelPrefab,
                worldPos,
                worldRot,
                clip,
                clipTime,
                ownerEntryIndex: entryIndex,
                timeScale: unit.TimeScale,
                animRate: 0f,
                freezeDuration: 0.03f,
                startAlpha: startAlpha,
                fadeDelay: fadeDelay,
                fadeDuration: fadeDuration,
                tint: GhostTint,
                glow: GhostGlow,
                hideWithOwner: false);
        }

        Vector3 ResolveStrikeForward(NanayaF nf, Unit unit, Vector3 casterWorld, Vector3 victimGround)
        {
            // Prefer exact strike direction recorded atomically in Core's OnDashHit (never stale/reversed/wall-clamped).
            if (nf != null && nf.LastStrikeDir.LengthSquared() > 1e-4f)
            {
                var d = new Vector3(nf.LastStrikeDir.X, 0f, nf.LastStrikeDir.Y);
                if (d.sqrMagnitude > 1e-6f)
                    return d.normalized;
            }
            if (nf != null && nf.Phase == NanayaFPhase.Dashing)
                return ResolveDashTravelDir(nf, unit);
            var passThrough = new Vector3(casterWorld.x - victimGround.x, 0f, casterWorld.z - victimGround.z);
            if (passThrough.sqrMagnitude > 0.04f)
                return passThrough.normalized;
            return ResolveFacingHorizontal(unit, lastDashTravelDir);
        }

        void SpawnHitSlash(UnitViews owner, Unit unit, NanayaF nf, Vector3 victimGround, Vector3 dashFwd, bool isFinal)
        {
            if (owner == null) return;
            var dir = dashFwd.sqrMagnitude > 1e-4f ? dashFwd.normalized : Vector3.forward;
            var victimChest = victimGround + Vector3.up * 1.05f;

            // Align STRICTLY along Nanaya's true 3D top-to-bottom dive trajectory from the elevated wall/roof perch
            // straight down through the victim's chest (zero sideways yaw cant, zero upward tilt, zero horizontal bend).
            bool hasOrigin = false;
            Vector3 fromWorld = default;
            if (nf != null && nf.LastStrikeDir.LengthSquared() > 1e-4f)
            {
                fromWorld = WorldScale.ToWorld(nf.LastStrikeFromPos)
                    + Vector3.up * (nf.LastStrikeFromHeight * WorldScale.MetersPerUnit);
                hasOrigin = true;
            }
            else if (nf != null && nf.Phase == NanayaFPhase.Dashing)
            {
                bool hasTakeoffNode = nf.Nodes != null && nf.CurrentSegment >= 0 && nf.CurrentSegment < nf.Nodes.Count;
                var fromSimPos = hasTakeoffNode ? nf.Nodes[nf.CurrentSegment].Pos : nf.SegmentFromPos;
                float fromSimHeight = hasTakeoffNode ? nf.Nodes[nf.CurrentSegment].Height : nf.SegmentFromHeight;
                fromWorld = WorldScale.ToWorld(fromSimPos)
                    + Vector3.up * (fromSimHeight * WorldScale.MetersPerUnit);
                hasOrigin = true;
            }
            else if (hasLastDashOrigin)
            {
                fromWorld = lastDashOriginWorld;
                hasOrigin = true;
            }

            float downwardPitchRad = (isFinal ? 36f : 34f) * Mathf.Deg2Rad;
            if (hasOrigin)
            {
                var fromToVictim = victimChest - fromWorld;
                float horiz = Mathf.Sqrt(fromToVictim.x * fromToVictim.x + fromToVictim.z * fromToVictim.z);
                if (horiz > 0.25f && horiz < 24f)
                {
                    var candDir = new Vector3(fromToVictim.x / horiz, 0f, fromToVictim.z / horiz);
                    if (Vector3.Dot(candDir, dir) > 0.35f)
                        dir = candDir;
                    float realDrop = fromWorld.y - victimChest.y;
                    if (realDrop > 0f)
                    {
                        float minPitch = (isFinal ? 30f : 28f) * Mathf.Deg2Rad;
                        downwardPitchRad = Mathf.Clamp(Mathf.Atan2(realDrop, horiz), minPitch, 54f * Mathf.Deg2Rad);
                    }
                }
            }

            var diveDir3D = (dir * Mathf.Cos(downwardPitchRad) - Vector3.up * Mathf.Sin(downwardPitchRad)).normalized;
            float beamLength = isFinal ? 7.4f : 6.2f;
            // Peak radius of test_part_small1 sits at t = 0.533 between CP3 and CP5.
            var startPos = victimChest - diveDir3D * (beamLength * 0.533f);
            var endPos = victimChest + diveDir3D * (beamLength * 0.467f);
            var slashRot = Quaternion.LookRotation(dir, Vector3.up);

            float fxDuration = isFinal ? 0.52f : 0.40f;
            var fx = owner.SpawnTimed(VfxHitSlash, unit, -1, null, fxDuration,
                victimChest, slashRot, destroyImmediate: false);
            if (fx != null)
            {
                fx.SetControlPoint(3, startPos, slashRot);
                fx.SetControlPoint(5, endPos, slashRot);
            }
        }

        static void SpawnBurstRing(UnitViews owner, Unit unit, Vector3 pos, Quaternion rot, float scale, float rate)
        {
            if (owner == null) return;
            var fx = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.36f, pos, rot, destroyImmediate: true);
            if (fx != null)
            {
                fx.Scale = scale;
                fx.BindClock(unit.Id, rate);
                fx.TimeScale = rate;
            }
        }

        static string PickClip(Animation anim, string preferred, string fallback1 = null, string fallback2 = null)
        {
            if (anim == null) return preferred;
            if (!string.IsNullOrEmpty(preferred) && anim[preferred] != null) return preferred;
            if (!string.IsNullOrEmpty(fallback1) && anim[fallback1] != null) return fallback1;
            if (!string.IsNullOrEmpty(fallback2) && anim[fallback2] != null) return fallback2;
            return preferred;
        }

        static void PlayLandCrossFade(UnitViews.Entry e, Unit unit, string clip, float startTime, float rate,
            float holdSeconds, float playOutRate, float fadeSeconds, WrapMode wrap = WrapMode.ClampForever)
        {
            if (e.Animation == null || !(e.Animation[clip] is AnimationState st)) return;
            e.PlayOutRate = -1f;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
            st.wrapMode = wrap;
            st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
            st.speed = rate * unit.TimeScale;
            float fade = ViewClock.ScaledCrossFade(fadeSeconds, unit.TimeScale);
            if (fade > 0f && e.Clip != clip)
                e.Animation.CrossFade(clip, fade, PlayMode.StopSameLayer);
            else
                e.Animation.Play(clip, PlayMode.StopSameLayer);
            e.Bodygroups?.ApplyAt(st.clip, st.time);
            e.Clip = clip;
            e.ActionBaseRate = rate;
            e.ActionRemaining = holdSeconds;
            e.PlayOutRate = playOutRate;
        }

        static void EnsureCrossFadeToHold(UnitViews.Entry e, Unit unit, string clip, float startTime, float holdTime, float rate,
            bool forceRestart, float fadeSeconds)
        {
            if (e.Animation == null || !(e.Animation[clip] is AnimationState st)) return;
            if (forceRestart || e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                st.wrapMode = WrapMode.ClampForever;
                st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                st.speed = rate * unit.TimeScale;
                float fade = ViewClock.ScaledCrossFade(fadeSeconds, unit.TimeScale);
                if (fade > 0f && e.Clip != clip)
                    e.Animation.CrossFade(clip, fade, PlayMode.StopSameLayer);
                else
                    e.Animation.Play(clip, PlayMode.StopSameLayer);
                e.Bodygroups?.ApplyAt(st.clip, st.time);
                e.Clip = clip;
                e.ActionBaseRate = rate;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                return;
            }
            float clampedHold = Mathf.Clamp(holdTime, 0f, Mathf.Max(0f, st.length - 0.01f));
            if (st.time >= clampedHold)
            {
                st.time = clampedHold;
                st.speed = 0f;
                e.ActionBaseRate = 0f;
            }
            else
            {
                st.speed = rate * unit.TimeScale;
                e.ActionBaseRate = rate;
            }
            e.Bodygroups?.ApplyAt(st.clip, st.time);
        }

        static Quaternion FacingRot(Unit unit)
        {
            var f = unit.Facing;
            if (f.LengthSquared() < 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(new Vector3(f.X, 0f, f.Y), Vector3.up);
        }
    }
}
