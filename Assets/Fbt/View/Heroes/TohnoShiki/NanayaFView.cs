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

        // Crisp Nanaya parkour audio (Dota nanaya_jump whoosh + jo_fbt LTL-SC dash + QY-FKJ / Hit-D2 slice).
        const string SfxHop = "TohnoShiki/nanaya_jump";
        const string SfxWallKick = "TohnoShiki/nanaya_jump";
        const string SfxDashLaunch = "TohnoShiki/LTL-SC";
        const string SfxHitSlice = "TohnoShiki/QY-FKJ";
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

        struct PendingHitExit
        {
            public Vector3 VictimGround;
            public Vector3 DashFwd;
            public float DelayRemaining;
            public bool SpawnClone;
        }

        readonly List<PendingHitExit> pendingHitExits = new List<PendingHitExit>(4);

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
            pendingHitExits.Clear();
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

            // Flush deferred hit-exit shockwaves & clones even if NanayaF just finished on the final dive tick.
            StepPendingHitExits(owner, e, entryIndex, unit, hidden, baseFeetPos, dt);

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
                hasTakeoffPose = false;
                hasSmoothedPose = false;
                hasActivePose = false;
                RestorePoseTransformIfApplied(e, unit);
                return false;
            }

            var fwdRot = FacingRot(unit);
            bool segmentChanged = nf.Phase == NanayaFPhase.Dashing && nf.CurrentSegment != lastDashSegment;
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
                        ring?.SetUniformScale(0.75f);
                        UnitViews.PlaySound(e, SfxHop, 0.55f);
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
                        ring?.SetUniformScale(0.85f);
                        SpawnBurstRing(owner, unit, takeoffPos, takeoffRot, 0.42f, 2.60f);
                        UnitViews.PlaySound(e, SfxHop, 0.62f);
                    }
                    if (own) FollowCamera.Shake(0.38f, 0.05f);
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
                    // Tactile wall-mark feedback on every Q route node placement.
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
                        markRing?.SetUniformScale(0.75f);
                        SpawnBurstRing(owner, unit, nodeWorld, markerRot, 0.38f, 2.80f);
                        if (own) UnitViews.PlaySound(e, SfxPlanMark, 0.42f);
                    }
                    if (own) FollowCamera.Shake(0.24f, 0.04f);
                    break;
                }

                case NanayaF.CueDashSegment:
                {
                    CacheDashTravelDir(nf, unit);
                    float escalate = 1f + nf.BouncesCompleted * 0.14f;
                    if (!hidden)
                    {
                        Vector3 takeoffNormal = nf.BouncesCompleted == 0
                            ? (lastPerchWasWallCling ? lastPerchWallNormal : Vector3.up)
                            : ResolveCurrentWallKickNormal(nf, unit);
                        bool verticalTakeoff = Mathf.Abs(takeoffNormal.y) < 0.5f;
                        Vector3 takeoffPos = verticalTakeoff
                            ? casterWorld - takeoffNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.42f
                            : casterWorld + Vector3.up * 0.06f;
                        SpawnBurstRing(owner, unit, takeoffPos, SurfaceRot(takeoffNormal), 0.45f * escalate, 2.50f);

                        var dashFwd = ResolveDashTravelDir(nf, unit);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 0.30f,
                            casterWorld - dashFwd * 0.65f + Vector3.up * 0.65f, dashRot, destroyImmediate: true);
                        cone?.SetUniformScale(0.95f * escalate);

                        UnitViews.PlaySound(e, SfxDashLaunch, Mathf.Min(0.84f, 0.60f + nf.BouncesCompleted * 0.06f));
                    }
                    if (own) FollowCamera.Shake(0.55f * escalate, 0.06f);
                    break;
                }

                case NanayaF.CueWallKick:
                {
                    var wallWorld = cueGround + Vector3.up * (nf.CasterHeight * WorldScale.MetersPerUnit);
                    var wallNormal = ResolveCurrentWallKickNormal(nf, unit);
                    float escalate = 1f + nf.BouncesCompleted * 0.14f;
                    if (!hidden)
                    {
                        var wallFacePos = wallWorld - wallNormal * WallSurfaceFxInsetMeters + Vector3.up * 0.42f;
                        var wallPlaneRot = SurfaceRot(wallNormal);

                        var impactRing = owner.SpawnTimed(MdxSprintRing, unit, -1, null, 0.36f,
                            wallFacePos, wallPlaneRot, destroyImmediate: true);
                        impactRing?.SetUniformScale(0.92f * escalate);
                        SpawnBurstRing(owner, unit, wallFacePos + wallNormal * 0.04f, wallPlaneRot, 0.50f * escalate, 2.40f);

                        UnitViews.PlaySound(e, SfxWallKick, Mathf.Min(0.82f, 0.62f + nf.BouncesCompleted * 0.05f));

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
                                freezeDuration: 0.08f,
                                startAlpha: 0.60f,
                                fadeDelay: 0.06f,
                                fadeDuration: 0.36f,
                                tint: GhostTint,
                                glow: GhostGlow,
                                hideWithOwner: false);
                        }
                    }
                    if (own) FollowCamera.Shake(0.85f * escalate, 0.08f);
                    break;
                }

                case NanayaF.CueSegmentHit:
                {
                    bool victimIsLocal = hasOwnUnit
                        && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 180f;
                    if (own || victimIsLocal)
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.32f), new Color(1.00f, 1.00f, 1.00f, 0.00f), 0.10f);

                    if (!hidden)
                    {
                        // NanayaF.OnDashHit calls ResetState() immediately after EmitCue(CueFinalStrike), so
                        // nf.SegmentFromPos / nf.Nodes are already cleared here. Derive strike forward from the
                        // post-hit pass-through vector (victim -> caster landing) or unit.Facing (snapped in OnDashHit).
                        Vector3 dashFwd;
                        var passThrough = new Vector3(casterWorld.x - cueGround.x, 0f, casterWorld.z - cueGround.z);
                        if (nf != null && nf.Phase == NanayaFPhase.Dashing)
                            dashFwd = ResolveDashTravelDir(nf, unit);
                        else if (passThrough.sqrMagnitude > 0.04f)
                            dashFwd = passThrough.normalized;
                        else
                            dashFwd = ResolveFacingHorizontal(unit, lastDashTravelDir);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var hitCenter = cueGround + Vector3.up * 0.95f;

                        SpawnHitSlash(owner, unit, nf, casterWorld, cueGround, dashFwd, dashRot);
                        hasLastDashOrigin = false;

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.36f,
                            hitCenter, dashRot, destroyImmediate: true);
                        spark?.SetUniformScale(1.20f);

                        var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.50f,
                            hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                        pa1?.SetUniformScale(0.80f);
                        var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.50f,
                            hitCenter, dashRot, destroyImmediate: true);
                        pa2?.SetUniformScale(0.80f);

                        owner.PlayPositionalSound(SfxHitSlice, hitCenter, unit.TimeScale, unit.Id, 0.90f);

                        if (pendingHitExits.Count < 4)
                        {
                            pendingHitExits.Add(new PendingHitExit
                            {
                                VictimGround = cueGround,
                                DashFwd = dashFwd,
                                DelayRemaining = 0.065f,
                                SpawnClone = e.ModelPrefab != null,
                            });
                        }
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.45f, 0.10f);
                    break;
                }

                case NanayaF.CueFinalStrike:
                {
                    // Tohno-R-style instant flash-through strike on F-W contact: crisp visual/audio crunch + grounded finish pose.
                    hasActivePose = false;
                    hasSmoothedPose = false;
                    hasTakeoffPose = false;
                    RestorePoseTransformIfApplied(e, unit);

                    bool victimIsLocal = hasOwnUnit
                        && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 220f;
                    if (own || victimIsLocal)
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.38f), new Color(1.00f, 1.00f, 1.00f, 0.00f), 0.12f);

                    if (!hidden)
                    {
                        // NanayaF.OnDashHit calls ResetState() immediately after EmitCue(CueFinalStrike), so
                        // nf.SegmentFromPos / nf.Nodes are already cleared here. Derive strike forward from the
                        // post-hit pass-through vector (victim -> caster landing) or unit.Facing (snapped in OnDashHit).
                        Vector3 dashFwd;
                        var passThrough = new Vector3(casterWorld.x - cueGround.x, 0f, casterWorld.z - cueGround.z);
                        if (nf != null && nf.Phase == NanayaFPhase.Dashing)
                            dashFwd = ResolveDashTravelDir(nf, unit);
                        else if (passThrough.sqrMagnitude > 0.04f)
                            dashFwd = passThrough.normalized;
                        else
                            dashFwd = ResolveFacingHorizontal(unit, lastDashTravelDir);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var hitCenter = cueGround + Vector3.up * 0.95f;

                        SpawnHitSlash(owner, unit, nf, casterWorld, cueGround, dashFwd, dashRot);
                        hasLastDashOrigin = false;

                        var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 0.40f,
                            hitCenter, dashRot, destroyImmediate: true);
                        spark?.SetUniformScale(1.35f);

                        var pa1 = owner.SpawnTimed(MdxPaBlood1, unit, -1, null, 0.55f,
                            hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), destroyImmediate: true);
                        pa1?.SetUniformScale(0.92f);
                        var pa2 = owner.SpawnTimed(MdxPaBlood2, unit, -1, null, 0.55f,
                            hitCenter, dashRot, destroyImmediate: true);
                        pa2?.SetUniformScale(0.92f);

                        // Flat magenta crescent cut across victim chest (calibrated Nanaya e_basicstrike_blue).
                        var arc = owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f,
                            cueGround - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot, destroyImmediate: true);
                        if (arc != null)
                        {
                            arc.SetUniformScale(2.65f);
                            arc.SetTint(FinalSlashTint);
                            arc.BindClock(unit.Id, 1.75f);
                            arc.TimeScale = 1.75f;
                            arc.SetSuppressParticles(true);
                        }

                        var stomp = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.78f,
                            cueGround + Vector3.up * 0.04f, Quaternion.identity, destroyImmediate: true);
                        stomp?.SetUniformScale(0.95f);

                        SpawnBurstRing(owner, unit, cueGround + Vector3.up * 0.06f, Quaternion.identity, 1.15f, 1.85f);

                        if (e.ModelPrefab != null)
                        {
                            string cloneClip = PickClip(e.Animation, "spell_throw_six", "spell_six", "spell_four");
                            float cloneTime = cloneClip == "spell_throw_six" ? 0.06f : 0.22f;
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                cueGround + dashFwd * 0.65f,
                                dashRot,
                                cloneClip,
                                cloneTime,
                                ownerEntryIndex: entryIndex,
                                timeScale: unit.TimeScale,
                                animRate: 0f,
                                freezeDuration: 0.06f,
                                startAlpha: 0.60f,
                                fadeDelay: 0.28f,
                                fadeDuration: 0.32f,
                                tint: GhostTint,
                                glow: GhostGlow,
                                hideWithOwner: false);
                        }

                        owner.PlayPositionalSound(SfxHitSlice, hitCenter, unit.TimeScale, unit.Id, 0.96f);
                        owner.PlayPositionalSound(SfxHeavySlam, hitCenter, unit.TimeScale, unit.Id, 0.76f);

                        // Grounded follow-through finish pose right behind the victim (matching Tohno R impact crunch).
                        string finishClip = PickClip(e.Animation, "spell_slam_five", "spell_throw_six", "spell_six");
                        float finishStart = finishClip == "spell_slam_five" ? 0.24f : 0.00f;
                        PlayLandCrossFade(e, unit, finishClip, finishStart, 1.25f, 0.24f, 1.15f, fadeSeconds: 0.04f);
                    }
                    if (own || victimIsLocal) FollowCamera.Shake(1.85f, 0.14f);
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
                    if (own) FollowCamera.Shake(0.95f, 0.08f);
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
                        UnitViews.PlaySound(e, SfxHop, 0.38f);

                        string dropClip = PickClip(e.Animation, "spell_throw_six", "spell_six", "spell_four");
                        float dropStart = dropClip == "spell_throw_six" ? 0.00f : (dropClip == "spell_six" ? 0.20f : 0.28f);
                        PlayLandCrossFade(e, unit, dropClip, dropStart, 1.00f, 0.16f, 1.15f, fadeSeconds: 0.08f);
                    }
                    break;
                }
            }

            return true;
        }

        void StepPendingHitExits(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, bool hidden, Vector3 baseFeetPos, float dt)
        {
            if (pendingHitExits.Count == 0) return;

            for (int i = pendingHitExits.Count - 1; i >= 0; i--)
            {
                var p = pendingHitExits[i];
                p.DelayRemaining -= dt;
                float passedDist = Vector3.Dot(baseFeetPos - p.VictimGround, p.DashFwd);
                if (passedDist < 0.95f && p.DelayRemaining > 0f)
                {
                    pendingHitExits[i] = p;
                    continue;
                }

                pendingHitExits.RemoveAt(i);
                if (hidden || owner == null || unit == null) continue;

                var dashRot = Quaternion.LookRotation(p.DashFwd, Vector3.up);
                SpawnBurstRing(owner, unit, p.VictimGround + p.DashFwd * 1.25f + Vector3.up * 0.06f,
                    Quaternion.identity, 0.85f, 1.80f);

                if (p.SpawnClone && e != null && e.ModelPrefab != null)
                {
                    string cloneClip = PickClip(e.Animation, "spell_throw_six", "spell_four", "spell_six");
                    float cloneTime = cloneClip == "spell_throw_six" ? 0.06f : 0.22f;
                    owner.SpawnIkkiAfterimage(
                        e.ModelPrefab,
                        p.VictimGround + p.DashFwd * 1.35f,
                        dashRot,
                        cloneClip,
                        cloneTime,
                        ownerEntryIndex: entryIndex,
                        timeScale: unit.TimeScale,
                        animRate: 0f,
                        freezeDuration: 0.06f,
                        startAlpha: 0.59f,
                        fadeDelay: 0.30f,
                        fadeDuration: 0.30f,
                        tint: GhostTint,
                        glow: GhostGlow,
                        hideWithOwner: false);
                }
            }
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
                bool hasTakeoffNode = nf.Nodes != null && nf.CurrentSegment >= 0 && nf.CurrentSegment < nf.Nodes.Count;
                var fromSimPos = hasTakeoffNode ? nf.Nodes[nf.CurrentSegment].Pos : nf.SegmentFromPos;
                float fromSimHeight = hasTakeoffNode ? nf.Nodes[nf.CurrentSegment].Height : nf.SegmentFromHeight;
                lastDashOriginWorld = WorldScale.ToWorld(fromSimPos)
                    + Vector3.up * (fromSimHeight * WorldScale.MetersPerUnit);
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

        void SpawnHitSlash(UnitViews owner, Unit unit, NanayaF nf, Vector3 casterWorld, Vector3 victimGround, Vector3 dashFwd, Quaternion dashRot)
        {
            if (owner == null) return;
            var dir = dashFwd.sqrMagnitude > 1e-4f ? dashFwd.normalized : Vector3.forward;
            var victimChest = victimGround + Vector3.up * 1.05f;

            // Align strictly along Nanaya's true 3D dive trajectory from his takeoff perch through the victim
            // (zero lateral cant/twist), with a gentle downward angle floor so even low wall-to-wall hits cut downward.
            // Only read live nf segment/node fields while nf.Phase == Dashing; CueFinalStrike fires right before
            // ResetState() zeroes SegmentFromPos to (0,0), so use cached lastDashOriginWorld in that case.
            float downwardPitchRad = 28f * Mathf.Deg2Rad;
            bool hasOrigin = false;
            Vector3 fromWorld = default;
            if (nf != null && nf.Phase == NanayaFPhase.Dashing)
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
                        downwardPitchRad = Mathf.Clamp(Mathf.Atan2(realDrop, horiz), 22f * Mathf.Deg2Rad, 44f * Mathf.Deg2Rad);
                }
            }

            var diveDir3D = (dir * Mathf.Cos(downwardPitchRad) - Vector3.up * Mathf.Sin(downwardPitchRad)).normalized;
            const float beamLength = 7.4f;
            // Peak radius of test_part_small1 sits at t = 0.533 between CP3 and CP5.
            var startPos = victimChest - diveDir3D * (beamLength * 0.533f);
            var endPos = victimChest + diveDir3D * (beamLength * 0.467f);
            var slashRot = Quaternion.LookRotation(dir, Vector3.up);

            var fx = owner.SpawnTimed(VfxHitSlash, unit, -1, null, 0.55f,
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
                fx.SetUniformScale(scale);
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
