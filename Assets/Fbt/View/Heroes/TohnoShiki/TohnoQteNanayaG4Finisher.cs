using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Interactive 4-Act <c>jo_fbt</c> Nanaya G4 (<c>Nanaya·Somyungcham</c> / <c>QY_HPS</c> + <c>QY_HPS2</c>) climax
    /// for <see cref="TohnoQteOpponent.EnemyTohno"/> (Acts 9–12 → <see cref="TohnoQtePhase.OutroWin"/>):
    /// <list type="number">
    /// <item><b>Act 9 <c>[E · OFF]</c> — G4 Flank Shadow Clones</b> (<c>Act1SoloSlashes</c>): real Nanaya hidden in darkness while twin <c>qiye1.fbx</c> clones ambush Tohno from curved flanks with <c>az_dg01_zi.mdx</c> &amp; <c>zhanji-bluex-shu.mdx</c> and streak onto the orbit circle.</item>
    /// <item><b>Act 10 <c>[W · OFF]</c> — G4 Dual Orbit &amp; Asymmetric Scissor-Leap Blood Launch</b> (<c>Act1DualOrbit</c> → <c>Act1LeapAndCross</c>): <c>spell_two</c> twin orbit → <c>spell_throw_four</c> backstep → staggered high/low scissor-leap (zero clone body-fusion!) → <c>Wc3E01FRotation</c> X-crossed <c>coarse slash zi2</c> → authentic <c>jo_fbt</c> crimson blood geyser (<c>!blood-special-2</c> + <c>biaoxue_2</c> + <c>27.mdx</c>) blasting Tohno skyward.</item>
    /// <item><b>Act 11 <c>[Q · OFF]</c> — G4 Aerial Void Barrage</b> (<c>Act2AerialBarrage</c>): high-altitude Blood Moon shot with battered mid-air Tohno tilted backward (<c>stand_hit_1</c> pitched <c>-38°</c>, never upright A-pose!) while clones blink across 4 diagonals carving <c>mr.war3_xz4_zi.mdx</c> (<c>Seq=1</c>).</item>
    /// <item><b>Act 12 <c>[R · FINISHER]</c> — G4 Sky-to-Floor Vertical Bisection → Low-Angle Blood Detonation → Collapsed Ground Slam</b> (<c>Act2Execution</c>): real Nanaya coils above Tohno → broadside <c>+X</c>-facing giant vertical <c>coarse slash zi2</c> (<c>scale 3.6</c>) → hard cut to low-angle foreground turn-away Nanaya while suspended Tohno detonates in crimson blood against the Blood Moon → collapsed hands-and-knees crash onto the mirror floor.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteNanayaG4Finisher
    {
        // Authentic audited jo_fbt G4 MDX VFX
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        const string MdxPurpleSlash = "war3mapimported/az_dg01_zi.mdx";
        const string MdxZhanjiBlue1 = "war3mapimported/zhanji-bluex-shu.mdx";
        const string MdxZhanjiBlue2 = "war3mapimported/zhanji-bluex-shu2.mdx";
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxCrossSlash = "war3mapimported/coarse slash zi2.mdx";
        const string MdxAirSlash = "war3mapimported/mr.war3_xz4_zi.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxRazorFlash = "war3mapimported/metal_bat_gather.mdx";
        const string MdxSonicRing = "war3mapimported/metal_bat_blink.mdx";
        const string MdxFinalBurst = "war3mapimported/supershinythingy.mdx";
        const string MdxKuriyamaMist = "war3mapimported/kuriyamaq.mdx";
        const string MdxExplosionRing = "war3mapimported/e224.mdx";
        const string MdxBloodBurst27 = "war3mapimported/27.mdx";
        const string MdxBloodSpecial2 = "war3mapimported/!blood-special-2.mdx";
        const string MdxBloodSpray = "garena/blood_by_wood_effect_blood_biaoxue_2.mdx";
        const string MdxGroundRing = "war3mapimported/bbb.mdx";

        // Exact WC3 G4 CameraMasks
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";
        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";

        // Authentic jo_fbt G4 Audio (1-to-1 matched with NanayaG4ComboView)
        const string SfxSlashHit1 = "TohnoShiki/YY-W2";
        const string SfxSlashHit2 = "TohnoShiki/QY-W2";
        const string SfxLaunchWhoosh = "TohnoShiki/YY-F2";   // 4.57 s — played ONCE on Act 10 Converge Backstep!
        const string SfxFinishBurst = "TohnoShiki/YY-F3";    // 4.28 s — played ONLY on Act 10 launch & Act 12B blood shatter!
        const string SfxSlashCut = "TohnoShiki/QY-F";
        const string SfxVoiceAerial = "TohnoShiki/QY_YX_HG2"; // 5.30 s — uninterrupted through Act 11 -> Act 12A!
        const string SfxClaHit = "TohnoShiki/QY-ClaHit";
        const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        const string SfxClaHit18 = "TohnoShiki/QY-ClaHit18";
        const string SfxClaHit21 = "TohnoShiki/QY-ClaHit21";
        const string SfxClaHit22 = "TohnoShiki/QY-ClaHit22";
        const string SfxClaHit23 = "TohnoShiki/QY-ClaHit23";
        const string SfxQuickWhoosh = "TohnoShiki/4D-Q";
        const string SfxTouchDown = "TohnoShiki/ZQ";

        const float BulletTimeScale = TohnoQteDirectorView.BulletTimeAnimRate;
        const float DimensionSlashPivotY = TohnoQteChoreographyShared.DimensionSlashPivotY;
        const float SkyAltitudeY = 4.15f;
        const float StageBSuspendedY = 1.90f;
        const float CenterZ = 0.20f;

        static readonly Color NanayaViolet = new Color(0.84f, 0.28f, 1.00f, 1f);
        static readonly Color SlashMagenta = new Color(0.98f, 0.16f, 1.00f, 1f);
        static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.92f, 0.74f, 1.00f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.48f, 0.16f, 0.86f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);

        static readonly Quaternion FaceRight = Quaternion.identity;
        // Exact YZ-screen-plane 86° sky-to-floor counterpart of Beat 10's ±42° beams — faces broadside toward +X camera!
        static readonly Quaternion GiantVerticalCleaveRot = Quaternion.Euler(86f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f);

        TohnoQteActor cloneA;
        TohnoQteActor cloneB;

        bool cue1Done;
        bool cue2Done;
        bool impactDone;
        int execStep;
        int lastCutId;
        float tickTimer;
        int tickCounter;
        float ghostTimer;
        bool outroBurstDone;

        public void OnPauseChanged(bool paused)
        {
            cloneA?.SetPaused(paused);
            cloneB?.SetPaused(paused);
        }

        public void StepClonePoseBlends(float dt)
        {
            cloneA?.StepPoseBlend(dt);
            cloneB?.StepPoseBlend(dt);
        }

        public void SyncExtraVfxClocks(float scale)
        {
            _ = scale;
        }

        public bool TryGetPrimaryCloneAnchor(out Vector3 localPos, out float alpha)
        {
            if (cloneA != null && cloneA.Root != null && cloneA.Root.activeSelf && cloneA.AppliedAlpha > 0.02f)
            {
                localPos = cloneA.LocalPos;
                alpha = cloneA.AppliedAlpha;
                return true;
            }
            localPos = default;
            alpha = 0f;
            return false;
        }

        public void HideClones()
        {
            cloneA?.SetAlpha(0f);
            cloneB?.SetAlpha(0f);
        }

        public void Reset(bool destroyImmediate)
        {
            if (cloneA != null) { cloneA.Dispose(destroyImmediate); cloneA = null; }
            if (cloneB != null) { cloneB.Dispose(destroyImmediate); cloneB = null; }
            cue1Done = cue2Done = impactDone = false;
            execStep = 0;
            lastCutId = -1;
            tickTimer = 0f;
            tickCounter = 0;
            ghostTimer = 0f;
            outroBurstDone = false;
        }

        void EnsureClones(TohnoQteDirectorView dir, UnitViews owner)
        {
            if (cloneA != null && cloneB != null) return;
            var pref = owner.ResolveTohnoShikiModel(1) ?? owner.ResolveTohnoShikiModel(0);
            if (pref == null) return;
            if (cloneA == null)
            {
                cloneA = TohnoQteActor.Spawn(pref, "TohnoQteG4CloneA", TohnoQteRigKind.Nanaya, dir.IsPaused);
                cloneA?.SetAlpha(0f);
            }
            if (cloneB == null)
            {
                cloneB = TohnoQteActor.Spawn(pref, "TohnoQteG4CloneB", TohnoQteRigKind.Nanaya, dir.IsPaused);
                cloneB?.SetAlpha(0f);
            }
        }

        public void OnEnterG4Beat(TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQtePhase phase)
        {
            EnsureClones(dir, owner);
            cue1Done = cue2Done = impactDone = false;
            execStep = 0;
            lastCutId = -1;
            tickTimer = 0.04f;
            tickCounter = 0;
            ghostTimer = 0f;

            switch (phase)
            {
                case TohnoQtePhase.Beat9:
                    // Act 9 [E · OFF]: G4 Act 1 Flank Shadow Clones! (Does NOT interrupt QY_YX_HG1 voice from Act 8!)
                    dir.TohnoActor?.SetAlpha(0f);
                    dir.EnemyActor?.SetAlpha(1f);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.42f, new Vector3(-0.36f, 0.14f, CenterZ - 1.85f), FaceRight, 1.24f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.42f, new Vector3(0.36f, 0.14f, CenterZ + 1.85f), Quaternion.Euler(0f, 180f, 0f), 1.24f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.62f);
                    break;

                case TohnoQtePhase.Beat10:
                    // Act 10 [W · OFF]: G4 Dual Orbit -> Converge Backstep -> Staggered Scissor-Leap & Crimson Blood Launch!
                    dir.TohnoActor?.SetAlpha(0f);
                    dir.EnemyActor?.SetAlpha(1f);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    break;

                case TohnoQtePhase.Beat11:
                    // Act 11 [Q · OFF]: G4 Act 2 Aerial Void Barrage (Y = 4.15 m framed against Blood Moon)!
                    dir.TrimActiveFx(0f);
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.TohnoActor?.SetAlpha(0f);
                    dir.EnemyActor?.SetAlpha(1f);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceAerial, 0.98f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.56f);
                    break;

                case TohnoQtePhase.Beat12:
                    // Act 12 [R · FINISHER]: Real Nanaya materializes HIGH ABOVE Tohno -> Sky-to-Floor Vertical Bisection -> Ground Slam!
                    dir.TrimActiveFx(0f);
                    dir.ClearAfterimages(owner, entryIndex);
                    HideClones();
                    dir.TohnoActor?.SetAlpha(1f);
                    dir.EnemyActor?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.46f, new Vector3(0f, SkyAltitudeY + 1.32f, CenterZ - 0.85f), FaceRight, 1.35f);
                    dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.48f, new Vector3(0f, SkyAltitudeY + 1.45f, CenterZ - 0.85f), FaceRight, 1.18f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.72f);
                    break;
            }
        }

        public void OnG4BeatResolved(TohnoQtePhase phase, bool isHit, bool isPerfect)
        {
            _ = phase;
            _ = isHit;
            _ = isPerfect;
            impactDone = false;
            execStep = 0;
            lastCutId = -1;
            ghostTimer = 0f;
        }

        public void OnEnterOutroWin(TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, bool lastFinisherWasHit, Color branchAccent)
        {
            HideClones();
            outroBurstDone = false;
            dir.GlassesOffActive = true;
            dir.TohnoActor?.SetAlpha(1f);
            dir.EnemyActor?.SetAlpha(1f);

            if (!lastFinisherWasHit)
            {
                dir.ClearAfterimages(owner, entryIndex);
                dir.HitStopRemaining = 0.075f;
                dir.TriggerCrashZoom(-7.0f, 0.24f);
                Vector3 slamWorld = dir.Stage(new Vector3(0f, 0.90f, 1.35f));
                dir.SpawnFxWorld(MdxBloodSpecial2, 1.25f, dir.Stage(new Vector3(0f, 0.10f, 1.35f)), FaceRight, 1.15f);
                dir.SpawnFxWorld(MdxKuriyamaMist, 0.90f, slamWorld, FaceRight, 0.84f);
                dir.SpawnFx(owner, unit, MdxGroundRing, 0.56f, new Vector3(0f, 0.06f, 1.35f), FaceRight, 2.05f, CrimsonDanger);
                dir.SpawnFxWorld(MdxSonicRing, 0.34f, dir.Stage(new Vector3(0f, 0.14f, 1.35f)), Quaternion.Euler(90f, 0f, 0f), 1.35f, NanayaViolet);
                dir.SpawnFxWorld(MdxFinalBurst, 0.36f, slamWorld, FaceRight, 0.38f, NanayaViolet);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.35f), CrimsonDanger, 2.10f);
                dir.PlaySfx2D(SfxFinishBurst, 1.00f);
                dir.PlaySfx2D(SfxClaHit23, 0.96f);
                dir.TriggerFlash(new Color(1.00f, 0.24f, 0.30f, 0.60f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.28f, MaskDreamFilter);
                FollowCamera.Shake(3.20f, 0.24f);
            }
        }

        public bool StepG4Beat(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQteTrial trial,
            float rawDt,
            bool inHitStop,
            bool phaseChanged,
            bool resolvedWasHit,
            bool resolvedWasPerfect,
            float afterVisT,
            Color branchAccent,
            ref TohnoQteFrameCamera fc)
        {
            EnsureClones(dir, owner);
            if (ghostTimer > 0f && rawDt > 0f && !inHitStop)
                ghostTimer = Mathf.Max(0f, ghostTimer - rawDt);

            bool fireMissImpact = false;
            switch (trial.Phase)
            {
                case TohnoQtePhase.Beat9:
                    StepBeat9FlankClones(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged, resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc, out fireMissImpact);
                    break;
                case TohnoQtePhase.Beat10:
                    StepBeat10OrbitAndLaunch(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc, out fireMissImpact);
                    break;
                case TohnoQtePhase.Beat11:
                    StepBeat11AerialBarrage(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged, resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc, out fireMissImpact);
                    break;
                case TohnoQtePhase.Beat12:
                    StepBeat12FinalExecution(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged, resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc, out fireMissImpact);
                    break;
            }
            return fireMissImpact;
        }

        // =========================================================================
        // ACT 9 [E · OFF]: G4 FLANK SHADOW CLONES (Curved Pincer -> Cross-Through Dash into Act 10 Orbit!)
        // =========================================================================

        void StepBeat9FlankClones(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, bool phaseChanged, bool resolvedWasHit, bool resolvedWasPerfect, float afterVisT,
            Color branchAccent, ref TohnoQteFrameCamera fc, out bool fireMissImpact)
        {
            fireMissImpact = false;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.2f, trial.PhaseDuration);

            dir.TohnoActor?.SetAlpha(0f);
            Vector3 victimPos = new Vector3(0f, 0f, CenterZ);

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                float sideCurve = Mathf.Sin(u * Mathf.PI * 0.85f) * 0.36f;
                Vector3 posA = new Vector3(-0.20f - sideCurve, 0f, Mathf.Lerp(CenterZ - 1.92f, CenterZ - 0.80f, u));
                Vector3 posB = new Vector3(0.20f + sideCurve, 0f, Mathf.Lerp(CenterZ + 1.92f, CenterZ + 0.80f, u));
                cloneA?.SetAlpha(0.96f);
                cloneB?.SetAlpha(0.96f);
                cloneA?.SampleChoreoPose(inBT ? "spell_slam_three" : "walk",
                    inBT ? Mathf.Lerp(0.18f, 0.38f, (t - beat.WindowStart) / Mathf.Max(0.1f, beat.WindowEnd - beat.WindowStart)) : visT * 2.1f,
                    posA, victimPos, wrapLoop: !inBT, blendSec: 0.08f);
                cloneB?.SampleChoreoPose(inBT ? "attack_1" : "walk",
                    inBT ? Mathf.Lerp(0.12f, 0.26f, (t - beat.WindowStart) / Mathf.Max(0.1f, beat.WindowEnd - beat.WindowStart)) : visT * 2.1f,
                    posB, victimPos, wrapLoop: !inBT, blendSec: 0.08f);
                enemy?.SampleChoreoPose("spell_channel_four", 0.24f + visT * 0.25f, victimPos, posA, sealsRemoved: true, blendSec: 0.10f);

                if (!inBT && ghostTimer <= 0f)
                {
                    ghostTimer = 0.072f;
                    dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                    dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                }

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimPos + Vector3.up * 1.24f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(-0.22f, 0f, Mathf.Lerp(CenterZ - 0.80f, CenterZ - 0.24f, sU));
                        Vector3 posB = new Vector3(0.22f, 0f, Mathf.Lerp(CenterZ + 0.80f, CenterZ + 0.24f, sU));
                        cloneA?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.38f, 0.60f, sU), posA, victimPos, blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("attack_1", Mathf.Lerp(0.24f, 0.38f, sU), posB, victimPos, blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.03f, victimPos, posA, sealsRemoved: true, blendSec: 0.04f);
                    }
                    else
                    {
                        // Cross-through dash onto opposite sides of Act 10's orbit circle (r = 1.55 m, zero snap!)
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        Vector3 posA = new Vector3(Mathf.Lerp(-0.22f, 0f, fU), 0f, Mathf.Lerp(CenterZ - 0.24f, CenterZ + 1.55f, fU));
                        Vector3 posB = new Vector3(Mathf.Lerp(0.22f, 0f, fU), 0f, Mathf.Lerp(CenterZ + 0.24f, CenterZ - 1.55f, fU));
                        cloneA?.SetAlpha(1f);
                        cloneB?.SetAlpha(1f);
                        if (inHitStop)
                        {
                            cloneA?.SampleChoreoPose("spell_slam_three", 0.60f, new Vector3(-0.22f, 0f, CenterZ - 0.24f), victimPos, blendSec: 0.02f);
                            cloneB?.SampleChoreoPose("attack_1", 0.38f, new Vector3(0.22f, 0f, CenterZ + 0.24f), victimPos, blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.05f, victimPos, posA, sealsRemoved: true, blendSec: 0.02f);
                        }
                        else
                        {
                            cloneA?.SampleChoreoPose("spell_two", fU * 0.45f, posA, victimPos, wrapLoop: true, blendSec: 0.08f);
                            cloneB?.SampleChoreoPose("spell_two", fU * 0.45f, posB, victimPos, wrapLoop: true, blendSec: 0.08f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.06f + (afterVisT - contactDur) * 0.85f, victimPos, posA, sealsRemoved: true, blendSec: 0.06f);
                            if (fU < 0.72f && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.062f;
                                dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.22f);
                                dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.22f);
                            }
                        }

                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 chestW = dir.Stage(victimPos + Vector3.up * 1.14f);
                            Vector3 slashW = dir.Stage(victimPos + Vector3.up * 0.28f);
                            dir.HitStopRemaining = hitStopDur;
                            dir.TriggerCrashZoom(resolvedWasPerfect ? -6.0f : -4.6f, 0.18f);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.34f, slashW + new Vector3(0f, 0f, -0.28f), FaceRight, 0.84f, sequence: 2);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.34f, slashW + new Vector3(0f, 0f, 0.28f), Quaternion.Euler(0f, 180f, 0f), 0.84f, sequence: 0);
                            dir.SpawnFxWorld(MdxZhanjiBlue1, 0.48f, chestW, Quaternion.Euler(32f, 90f, 0f), 1.28f, SlashMagenta);
                            dir.SpawnFxWorld(MdxZhanjiBlue2, 0.44f, chestW, Quaternion.Euler(-28f, 90f, 0f), 1.18f, SlashMagenta);
                            dir.SpawnFxWorld(MdxCutViolet, 0.36f, chestW, Quaternion.Euler(18f, 0f, 0f), 1.28f);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, chestW, FaceRight, 0.56f, NanayaViolet);
                            dir.Arena.TriggerImpactRipple(victimPos, NanayaViolet, resolvedWasPerfect ? 1.80f : 1.40f);
                            dir.PlaySfx2D(SfxSlashHit1, 0.96f);
                            dir.PlaySfx2D(SfxSlashHit2, 0.90f);
                            dir.TriggerFlash(new Color(0.92f, 0.10f, 0.24f, 0.40f), new Color(0f, 0f, 0f, 0f), 0.14f, MaskDiagonalSlash);
                            FollowCamera.Shake(resolvedWasPerfect ? 2.50f : 1.80f, 0.15f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    cloneA?.SetAlpha(1f - fU * 0.7f, NanayaGhostTint);
                    cloneB?.SetAlpha(1f - fU * 0.7f, NanayaGhostTint);
                    enemy?.SampleChoreoPose("spell_three", Mathf.Lerp(0.48f, 0.86f, fU), victimPos, new Vector3(0f, 0f, -2f), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactDone && afterVisT >= contactDur)
                    {
                        impactDone = true;
                        fireMissImpact = true;
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }

            float camU = Mathf.Clamp01(t / (dur * 0.92f));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.95f, 1.80f, -0.95f), new Vector3(4.35f, 2.15f, 0.35f), camU));
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.08f, CenterZ));
            fc.Fov = 43.0f - dir.BulletTimeBlend * 2.8f;
            fc.RollDeg = Mathf.Lerp(-2.4f, 1.4f, camU);
            fc.SmoothRate = dir.IsPaused ? 0f : 12f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonScale = 1.14f;
            _ = rawDt;
        }

        // =========================================================================
        // ACT 10 [W · OFF]: G4 360° DUAL ORBIT -> CONVERGE BACKSTEP -> ASYMMETRIC SCISSOR-LEAP -> CRIMSON BLOOD LAUNCH!
        // =========================================================================

        void StepBeat10OrbitAndLaunch(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, bool resolvedWasHit, bool resolvedWasPerfect, float afterVisT,
            Color branchAccent, ref TohnoQteFrameCamera fc, out bool fireMissImpact)
        {
            fireMissImpact = false;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            dir.TohnoActor?.SetAlpha(0f);
            Vector3 victimGround = new Vector3(0f, 0f, CenterZ);

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                const float orbitEndT = 0.45f;

                if (t < orbitEndT)
                {
                    // Phase 1 (0.00 -> 0.45 s): Seamless 360° twin Nanaya spell_two orbit with zhanji + purple slash storm!
                    float orbU = t / orbitEndT;
                    float angDeg = orbU * 360f;
                    float radA = angDeg * Mathf.Deg2Rad;
                    float radB = (180f + angDeg) * Mathf.Deg2Rad;
                    const float r = 1.55f;
                    Vector3 posA = victimGround + new Vector3(Mathf.Sin(radA) * r, 0f, Mathf.Cos(radA) * r);
                    Vector3 posB = victimGround + new Vector3(Mathf.Sin(radB) * r, 0f, Mathf.Cos(radB) * r);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    cloneA?.SampleChoreoPose("spell_two", 0.45f + t * 1.8f, posA, victimGround, wrapLoop: true, blendSec: 0.06f);
                    cloneB?.SampleChoreoPose("spell_two", 0.45f + t * 1.8f, posB, victimGround, wrapLoop: true, blendSec: 0.06f);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.08f + Mathf.PingPong(t * 1.4f, 0.22f), victimGround, posA, sealsRemoved: true, blendSec: 0.08f);

                    if (rawDt > 0f && !inHitStop)
                    {
                        tickTimer -= rawDt;
                        if (tickTimer <= 0f)
                        {
                            tickTimer = 0.095f;
                            tickCounter++;
                            Vector3 hitW = dir.Stage(victimGround + Vector3.up * (0.30f + (tickCounter % 2 == 0 ? 0.14f : -0.06f)));
                            Vector3 chestW = dir.Stage(victimGround + Vector3.up * 1.08f);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.28f, hitW, Quaternion.Euler(0f, tickCounter * 78f, 0f), 0.82f, sequence: tickCounter % 3);
                            dir.SpawnFxWorld(MdxZhanjiBlue1, 0.36f, chestW, Quaternion.Euler((tickCounter % 2 == 0 ? 34f : -32f), 90f, 0f), 1.05f, SlashMagenta);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.14f, chestW, FaceRight, 0.42f, NanayaViolet);
                            dir.PlaySfx2D(tickCounter % 2 == 0 ? SfxSlashHit1 : SfxSlashHit2, 0.76f);
                        }
                        if (ghostTimer <= 0f)
                        {
                            ghostTimer = 0.056f;
                            dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.24f);
                            dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.24f);
                        }
                    }

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.35f, 2.38f, CenterZ + 0.35f), new Vector3(4.65f, 2.48f, CenterZ - 0.15f), orbU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.02f);
                    fc.Fov = 46.0f;
                    fc.RollDeg = Mathf.Lerp(1.4f, -1.6f, orbU);
                }
                else if (!inBT)
                {
                    // Phase 2 (0.45 -> 0.70 s): Authentic G4 Converge Backstep (YY-F2!)
                    if (!cue1Done)
                    {
                        cue1Done = true;
                        dir.PlaySfx2D(SfxLaunchWhoosh, 0.94f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.38f, new Vector3(0f, 0.14f, CenterZ + 1.55f), Quaternion.Euler(0f, 180f, 0f), 1.08f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.38f, new Vector3(0f, 0.14f, CenterZ - 1.55f), FaceRight, 1.08f);
                    }
                    float backU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01((t - orbitEndT) / Mathf.Max(0.05f, beat.WindowStart - orbitEndT)));
                    Vector3 posA = new Vector3(Mathf.Lerp(0f, -0.28f, backU), 0f, Mathf.Lerp(CenterZ + 1.55f, CenterZ + 2.42f, backU));
                    Vector3 posB = new Vector3(Mathf.Lerp(0f, 0.28f, backU), 0f, Mathf.Lerp(CenterZ - 1.55f, CenterZ - 2.42f, backU));
                    cloneA?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 0.48f, backU), posA, victimGround, blendSec: 0.08f);
                    cloneB?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 0.48f, backU), posB, victimGround, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.16f, victimGround, posB, sealsRemoved: true, blendSec: 0.08f);

                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.058f;
                        dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                        dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                    }

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.65f, 2.48f, CenterZ - 0.15f), new Vector3(4.70f, 2.08f, CenterZ), backU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.24f);
                    fc.Fov = Mathf.Lerp(46.0f, 46.5f, backU);
                    fc.RollDeg = -1.8f;
                }
                else
                {
                    // Phase 3 (0.70 -> 1.28 s, Bullet-Time!): ASYMMETRIC HIGH/LOW SCISSOR-LEAP!
                    //   cloneA (+Z right) leaps HIGH (Y up to 1.88 m, diving down-left), while cloneB (-Z left) blitzes LOW (Y ~ 0.48 m, rising slash)
                    //   so the two clones NEVER overlap into a 4-armed Vitruvian blob!
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    float arcA = Mathf.Lerp(0.14f, 0.48f, btU);
                    float flyYA = 4f * 1.88f * arcA * (1f - arcA);
                    float flyYB = Mathf.Lerp(0.18f, 0.56f, Mathf.Sin(btU * Mathf.PI * 0.65f));

                    Vector3 posA = new Vector3(-0.30f, flyYA, Mathf.Lerp(CenterZ + 2.42f, CenterZ + 0.66f, btU));
                    Vector3 posB = new Vector3(0.32f, flyYB, Mathf.Lerp(CenterZ - 2.42f, CenterZ - 0.68f, btU));
                    cloneA?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.24f, 0.72f, btU), posA, victimGround, pitchDeg: 18f, blendSec: 0.08f);
                    cloneB?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.16f, 0.42f, btU), posB, victimGround, pitchDeg: -8f, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.14f, victimGround, posB, sealsRemoved: true, blendSec: 0.08f);

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.70f, 2.08f, CenterZ), new Vector3(4.35f, 1.88f, CenterZ), btU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.38f);
                    fc.Fov = 46.0f - dir.BulletTimeBlend * 3.0f;
                    fc.RollDeg = -2.4f;
                }

                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonScale = 1.16f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimGround + Vector3.up * 1.42f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.062f;
                const float launchTime = 0.26f;

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        // Clones slice PAST opposite flanks (z = -0.55 for cloneA, z = +0.55 for cloneB) so bodies stay separated on impact!
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(-0.32f, Mathf.Lerp(1.68f, 0.96f, sU), Mathf.Lerp(CenterZ + 0.66f, CenterZ - 0.48f, sU));
                        Vector3 posB = new Vector3(0.32f, Mathf.Lerp(0.52f, 0.22f, sU), Mathf.Lerp(CenterZ - 0.68f, CenterZ + 0.48f, sU));
                        cloneA?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.72f, 1.05f, sU), posA, new Vector3(0f, 0f, -6f), pitchDeg: 22f, blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.42f, 0.68f, sU), posB, new Vector3(0f, 0f, 6f), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.16f, victimGround, new Vector3(0f, 0f, -2f), sealsRemoved: true, blendSec: 0.04f);
                        fc.Position = dir.Stage(new Vector3(4.30f, 1.86f, CenterZ));
                        fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.32f);
                        fc.Fov = 44.0f;
                    }
                    else
                    {
                        // 0.062 s: EXACT G4 CueCrossSlash! Twin X-crossed coarse slash zi2 across Tohno while clones flank outside!
                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 crossW = dir.Stage(victimGround + Vector3.up * 1.24f);
                            dir.HitStopRemaining = 0.065f;
                            dir.TriggerCrashZoom(-6.4f, 0.20f);
                            dir.SpawnFxWorld(MdxCrossSlash, 0.46f, crossW, Quaternion.Euler(42f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1.65f);
                            dir.SpawnFxWorld(MdxCrossSlash, 0.46f, crossW, Quaternion.Euler(-42f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1.65f);
                            dir.SpawnFxWorld(MdxZhanjiBlue1, 0.46f, crossW, Quaternion.Euler(42f, 90f, 0f), 1.35f, SlashMagenta);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, crossW, FaceRight, 0.60f, NanayaViolet);
                            dir.Arena.TriggerImpactRipple(victimGround, NanayaViolet, 1.90f);
                            dir.PlaySfx2D(SfxClaHit, 1.00f);
                            dir.PlaySfx2D(SfxSlashCut, 1.00f);
                            dir.TriggerFlash(new Color(1.00f, 0.94f, 1.00f, 0.56f), new Color(0f, 0f, 0f, 0f), 0.18f);
                            FollowCamera.Shake(2.70f, 0.16f);
                        }

                        // 0.26 s: AUTHENTIC jo_fbt G4 CueAct1BloodLaunch (!blood-special-2 + biaoxue_2 + 27.mdx + e224.mdx) blasting Tohno skyward!
                        if (!cue2Done && afterVisT >= launchTime)
                        {
                            cue2Done = true;
                            Vector3 groundW = dir.Stage(victimGround);
                            Vector3 launchW = groundW + Vector3.up * 1.20f;
                            dir.HitStopRemaining = 0.058f;
                            dir.TriggerCrashZoom(-5.5f, 0.22f);
                            dir.SpawnFxWorld(MdxBloodSpecial2, 1.60f, groundW, FaceRight, 1.18f);
                            dir.SpawnFxWorld(MdxBloodSpray, 1.35f, groundW + Vector3.up * 0.95f, FaceRight, 1.65f);
                            dir.SpawnFxWorld(MdxBloodBurst27, 1.05f, groundW + Vector3.up * 0.35f, FaceRight, 1.35f);
                            dir.SpawnFxWorld(MdxKuriyamaMist, 0.95f, launchW, FaceRight, 0.95f);
                            dir.SpawnFxWorld(MdxExplosionRing, 0.95f, groundW + Vector3.up * 0.65f, FaceRight, 1.45f);
                            dir.SpawnFxWorld(MdxSonicRing, 0.32f, launchW, Quaternion.Euler(90f, 0f, 0f), 1.25f, CrimsonDanger);
                            dir.Arena.TriggerImpactRipple(victimGround, CrimsonDanger, 2.20f);
                            dir.PlaySfx2D(SfxClaHit2, 1.00f);
                            dir.PlaySfx2D(SfxFinishBurst, 0.98f);
                            dir.TriggerFlash(new Color(0.96f, 0.08f, 0.16f, 0.54f), new Color(0f, 0f, 0f, 0f), 0.24f, MaskDreamFilter);
                            FollowCamera.Shake(3.80f, 0.22f);
                        }

                        float flyU = Mathf.Clamp01((afterVisT - contactDur) / (launchTime - contactDur));
                        float cloneYA = Mathf.Lerp(0.96f, 0f, flyU * flyU);
                        float cloneYB = Mathf.Lerp(0.22f, 0f, flyU);
                        float cloneFade = afterVisT < launchTime ? 1f : Mathf.Clamp01(1f - (afterVisT - launchTime) / 0.34f);
                        cloneA?.SetAlpha(cloneFade, cloneFade < 0.99f ? NanayaGhostTint : (Color?)null);
                        cloneB?.SetAlpha(cloneFade, cloneFade < 0.99f ? NanayaGhostTint : (Color?)null);
                        if (cloneFade > 0.01f)
                        {
                            Vector3 posA = new Vector3(Mathf.Lerp(-0.32f, -0.14f, flyU), cloneYA, Mathf.Lerp(CenterZ - 0.48f, CenterZ - 2.35f, flyU));
                            Vector3 posB = new Vector3(Mathf.Lerp(0.32f, 0.14f, flyU), cloneYB, Mathf.Lerp(CenterZ + 0.48f, CenterZ + 2.35f, flyU));
                            string cClip = flyU < 0.55f ? "spell_throw_five" : "spell_throw_six";
                            float cTime = flyU < 0.55f ? Mathf.Lerp(1.05f, 1.32f, flyU / 0.55f) : Mathf.Lerp(0.02f, 0.16f, (flyU - 0.55f) / 0.45f);
                            cloneA?.SampleChoreoPose(cClip, cTime, posA, new Vector3(0f, 0f, -6f), blendSec: 0.05f);
                            cloneB?.SampleChoreoPose("spell_throw_six", Mathf.Lerp(0.02f, 0.16f, flyU), posB, new Vector3(0f, 0f, 6f), blendSec: 0.06f);
                            if (flyU < 0.88f && !inHitStop && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.050f;
                                dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                                dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                            }
                        }

                        // Tohno blasts out of the crimson geyser pitched BACKWARD (-38°) in stand_hit_1 (NEVER upright scarecrow stand_hit_2!)
                        float rawRise = afterVisT < launchTime ? 0f : Mathf.Clamp01((afterVisT - launchTime) / 0.56f);
                        float riseU = TohnoQteDirectorView.EaseOutCubic(rawRise);
                        float enemyY = Mathf.Lerp(0f, SkyAltitudeY, riseU);
                        float enemyPitch = Mathf.Lerp(0f, -38f, riseU);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.14f + riseU * 0.08f, new Vector3(0f, enemyY, CenterZ), new Vector3(0f, enemyY, -2f),
                            pitchDeg: enemyPitch, rollDeg: riseU * 6f, sealsRemoved: true, blendSec: 0.06f);

                        fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.30f, 1.86f, CenterZ), new Vector3(4.05f, 3.85f, CenterZ - 0.42f), riseU));
                        fc.LookTarget = dir.Stage(new Vector3(0f, Mathf.Lerp(1.32f, SkyAltitudeY + 0.72f, riseU), CenterZ));
                        fc.Fov = Mathf.Lerp(44.5f, 46.5f, riseU);
                        fc.RollDeg = Mathf.Lerp(-2.2f, -3.6f, riseU);
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float riseU = fU > 0.48f ? (fU - 0.48f) / 0.52f : 0f;
                    float enemyY = Mathf.Lerp(0f, SkyAltitudeY, riseU);
                    cloneA?.SetAlpha(1f - fU, NanayaGhostTint);
                    cloneB?.SetAlpha(1f - fU, NanayaGhostTint);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.16f, new Vector3(0f, enemyY, CenterZ), new Vector3(0f, enemyY, -2f),
                        pitchDeg: Mathf.Lerp(0f, -34f, riseU), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactDone && afterVisT >= contactDur)
                    {
                        impactDone = true;
                        fireMissImpact = true;
                    }
                    fc.Position = dir.Stage(new Vector3(4.35f, 2.15f + enemyY * 0.45f, CenterZ));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.28f + enemyY * 0.72f, CenterZ));
                    fc.Fov = 45.5f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonScale = 1.18f;
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }
        }

        // =========================================================================
        // ACT 11 [Q · OFF]: G4 AERIAL VOID BARRAGE (Act2AerialBarrage at Y = 4.15 m!)
        // =========================================================================

        void StepBeat11AerialBarrage(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, bool phaseChanged, bool resolvedWasHit, bool resolvedWasPerfect,
            float afterVisT, Color branchAccent, ref TohnoQteFrameCamera fc, out bool fireMissImpact)
        {
            fireMissImpact = false;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.2f, trial.PhaseDuration);

            dir.TohnoActor?.SetAlpha(0f);
            Vector3 victimSky = new Vector3(0f, SkyAltitudeY, CenterZ);

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                if (rawDt > 0f && !inHitStop)
                {
                    tickTimer -= rawDt * (inBT ? BulletTimeScale : 1f);
                    if (tickTimer <= 0f)
                    {
                        tickTimer = 0.125f;
                        tickCounter++;
                        Vector3 slashW = dir.Stage(victimSky + Vector3.up * 0.88f);
                        float pitch = (tickCounter % 3 == 0) ? 125f : ((tickCounter % 3 == 1) ? 45f : 12f);
                        dir.SpawnFxWorld(MdxAirSlash, 0.40f, slashW, Quaternion.Euler(pitch, tickCounter * 68f, 0f), 0.60f, sequence: 1);
                        dir.SpawnFxWorld(MdxZhanjiBlue1, 0.38f, slashW, Quaternion.Euler((tickCounter % 2 == 0 ? 38f : -42f), 90f, 0f), 1.05f, SlashMagenta);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.14f, slashW, FaceRight, 0.42f, NanayaViolet);
                        dir.PlaySfx2D(tickCounter % 2 == 0 ? SfxClaHit21 : SfxClaHit22, 0.52f);

                        float blinkSign = (tickCounter % 2 == 0) ? 1f : -1f;
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.30f, new Vector3(-0.24f, SkyAltitudeY + 0.42f * blinkSign, CenterZ - 1.10f), FaceRight, 0.92f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.30f, new Vector3(0.24f, SkyAltitudeY - 0.42f * blinkSign, CenterZ + 1.10f), Quaternion.Euler(0f, 180f, 0f), 0.92f);
                    }
                    if (!inBT && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.072f;
                        dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.20f);
                        dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.20f);
                    }
                }

                float diagY = (tickCounter % 2 == 0) ? 0.38f : -0.36f;
                Vector3 posA = new Vector3(-0.24f, SkyAltitudeY + diagY, Mathf.Lerp(CenterZ - 1.48f, CenterZ - 0.84f, u));
                Vector3 posB = new Vector3(0.24f, SkyAltitudeY - diagY, Mathf.Lerp(CenterZ + 1.48f, CenterZ + 0.84f, u));
                cloneA?.SetAlpha(0.95f);
                cloneB?.SetAlpha(0.95f);
                cloneA?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.18f, 0.48f, u), posA, victimSky, pitchDeg: diagY > 0f ? 20f : -14f, blendSec: 0.06f);
                cloneB?.SampleChoreoPose("spell_slam_five", Mathf.Lerp(0.14f, 0.38f, u), posB, victimSky, pitchDeg: diagY > 0f ? -14f : 20f, blendSec: 0.06f);
                // Battered weightless mid-air recoil (stand_hit_1 pitched backward -38° + subtle jolt, NEVER upright scarecrow stand_hit_2!)
                float joltPitch = -38f + ((tickCounter % 2 == 0) ? 5f : -4f);
                enemy?.SampleChoreoPose("stand_hit_1", 0.14f + (tickCounter % 3) * 0.04f, victimSky, posA, pitchDeg: joltPitch, rollDeg: 7f, sealsRemoved: true, blendSec: 0.07f);

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimSky + Vector3.up * 0.88f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.062f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(-0.22f, SkyAltitudeY + Mathf.Lerp(0.32f, 0.08f, sU), Mathf.Lerp(CenterZ - 0.84f, CenterZ - 0.24f, sU));
                        Vector3 posB = new Vector3(0.22f, SkyAltitudeY - Mathf.Lerp(0.32f, 0.08f, sU), Mathf.Lerp(CenterZ + 0.84f, CenterZ + 0.24f, sU));
                        cloneA?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.46f, 0.66f, sU), posA, victimSky, pitchDeg: 18f, blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("spell_slam_five", Mathf.Lerp(0.36f, 0.52f, sU), posB, victimSky, pitchDeg: -14f, blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.18f, victimSky, posA, pitchDeg: -40f, rollDeg: 8f, sealsRemoved: true, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float fade = 1f - fU * 0.92f;
                        cloneA?.SetAlpha(fade, NanayaGhostTint);
                        cloneB?.SetAlpha(fade, NanayaGhostTint);
                        Vector3 posA = new Vector3(-0.22f, SkyAltitudeY - fU * 0.42f, Mathf.Lerp(CenterZ - 0.24f, CenterZ + 1.48f, fU));
                        Vector3 posB = new Vector3(0.22f, SkyAltitudeY + fU * 0.42f, Mathf.Lerp(CenterZ + 0.24f, CenterZ - 1.48f, fU));
                        cloneA?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.66f, 0.92f, fU), posA, victimSky, blendSec: 0.06f);
                        cloneB?.SampleChoreoPose("spell_slam_five", Mathf.Lerp(0.52f, 0.68f, fU), posB, victimSky, blendSec: 0.06f);
                        enemy?.SampleChoreoPose("death", Mathf.Lerp(0.14f, 0.24f, fU), victimSky + Vector3.up * (fU * 0.12f), new Vector3(0f, SkyAltitudeY, -2f),
                            pitchDeg: -42f, rollDeg: 6f, sealsRemoved: true, blendSec: 0.07f);

                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 skyHitW = dir.Stage(victimSky + Vector3.up * 0.88f);
                            dir.HitStopRemaining = hitStopDur;
                            dir.TriggerCrashZoom(resolvedWasPerfect ? -6.2f : -4.8f, 0.18f);
                            dir.SpawnFxWorld(MdxAirSlash, 0.44f, skyHitW, Quaternion.Euler(42f, 22f, 0f), 0.66f, sequence: 1);
                            dir.SpawnFxWorld(MdxAirSlash, 0.44f, skyHitW, Quaternion.Euler(128f, 158f, 0f), 0.62f, sequence: 1);
                            dir.SpawnFxWorld(MdxZhanjiBlue1, 0.46f, skyHitW, Quaternion.Euler(36f, 90f, 0f), 1.32f, SlashMagenta);
                            dir.SpawnFxWorld(MdxZhanjiBlue2, 0.44f, skyHitW, Quaternion.Euler(-34f, 90f, 0f), 1.24f, SlashMagenta);
                            dir.SpawnFxWorld(MdxBloodSpray, 0.90f, skyHitW, FaceRight, 1.25f);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, skyHitW, FaceRight, 0.58f, NanayaViolet);
                            dir.PlaySfx2D(SfxClaHit18, 0.98f);
                            dir.PlaySfx2D(SfxSlashCut, 0.92f);
                            dir.TriggerFlash(new Color(0.94f, 0.10f, 0.24f, 0.44f), new Color(0f, 0f, 0f, 0f), 0.16f, MaskDiagonalSlash);
                            FollowCamera.Shake(resolvedWasPerfect ? 2.90f : 2.15f, 0.16f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    cloneA?.SetAlpha(1f - fU, NanayaGhostTint);
                    cloneB?.SetAlpha(1f - fU, NanayaGhostTint);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.18f, victimSky, new Vector3(0f, SkyAltitudeY, -2f), pitchDeg: -36f, sealsRemoved: true, blendSec: 0.06f);
                    if (!impactDone && afterVisT >= contactDur)
                    {
                        impactDone = true;
                        fireMissImpact = true;
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }

            float camU = Mathf.Clamp01(t / (dur * 0.90f));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.85f, SkyAltitudeY + 1.05f, CenterZ - 0.65f), new Vector3(3.75f, SkyAltitudeY + 0.90f, CenterZ + 0.60f), camU));
            fc.LookTarget = dir.Stage(victimSky + Vector3.up * 0.88f);
            fc.Fov = 44.5f - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = -4.0f;
            fc.SmoothRate = dir.IsPaused ? 0f : 11f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonPitchDeg = 2.0f;
            fc.MoonScale = 1.24f;
        }

        // =========================================================================
        // ACT 12 [R · FINISHER]: G4 SKY-TO-FLOOR VERTICAL BISECTION -> LOW-ANGLE BLOOD SHATTER -> COLLAPSED GROUND SLAM!
        // =========================================================================

        void StepBeat12FinalExecution(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, bool phaseChanged, bool resolvedWasHit, bool resolvedWasPerfect,
            float afterVisT, Color branchAccent, ref TohnoQteFrameCamera fc, out bool fireMissImpact)
        {
            fireMissImpact = false;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor; // Real Nanaya!
            var enemy = dir.EnemyActor;  // Suspended Tohno!
            float t = trial.PhaseElapsed;
            float vfxScale = inHitStop ? 0.04f : 1.0f;

            HideClones();
            Vector3 victimSky = new Vector3(0f, SkyAltitudeY, CenterZ + 0.16f);

            if (!trial.PromptResolved)
            {
                // Pre-Resolve: Real Nanaya coils HIGH ABOVE-LEFT of battered suspended Tohno in a razor downward-cleave stance
                //   (spell_three 0.24..0.44 s pitched +32° forward-down — zero awkward belly-flop!), knife gleaming against the Blood Moon!
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                Vector3 pPos = new Vector3(0f, SkyAltitudeY + Mathf.Lerp(1.28f, 0.96f, u), Mathf.Lerp(CenterZ - 0.92f, CenterZ - 0.56f, u));
                player?.SetAlpha(1f);
                player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.24f, 0.44f, u), pPos, victimSky, pitchDeg: 30f, blendSec: 0.08f);
                enemy?.SampleChoreoPose("death", 0.18f, victimSky, pPos, pitchDeg: -40f, rollDeg: 6f, sealsRemoved: true, blendSec: 0.08f);

                if (!cue1Done && inBT)
                {
                    cue1Done = true;
                    Vector3 tipW = player != null ? player.VisualHandWorld : dir.Stage(pPos + new Vector3(0f, 1.15f, -0.25f));
                    dir.SpawnFxWorld(MdxRazorFlash, 0.24f, tipW, FaceRight, 0.42f, NanayaViolet);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.65f, SkyAltitudeY + 1.38f, CenterZ - 0.35f), new Vector3(4.25f, SkyAltitudeY + 1.18f, CenterZ - 0.22f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, SkyAltitudeY + 1.08f, CenterZ - 0.10f));
                fc.Fov = 45.5f - dir.BulletTimeBlend * 3.2f;
                fc.RollDeg = -4.2f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonPitchDeg = 2.0f;
                fc.MoonScale = 1.26f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, SkyAltitudeY + 1.05f, (pPos.z + victimSky.z) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
                return;
            }

            if (!resolvedWasHit)
            {
                float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / 0.70f));
                float yDrop = Mathf.Lerp(SkyAltitudeY, 0f, fU * fU);
                player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.10f, new Vector3(0f, yDrop, -1.15f), new Vector3(0f, yDrop, 1.35f), blendSec: 0.08f);
                enemy?.SampleChoreoPose("attack_alternate", Mathf.Lerp(0.32f, 0.84f, fU), new Vector3(0f, yDrop, 1.35f), new Vector3(0f, yDrop, -1.15f), sealsRemoved: true, blendSec: 0.08f);
                if (execStep < 1 && afterVisT >= 0.085f)
                {
                    execStep = 1;
                    fireMissImpact = true;
                }
                fc.Position = dir.Stage(new Vector3(4.25f, yDrop + 1.30f, 0.10f));
                fc.LookTarget = dir.Stage(new Vector3(0f, yDrop + 1.10f, 0.15f));
                fc.Fov = 44.5f;
                fc.RollDeg = 3.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE A (0.00 -> 0.58 s): TOP-DOWN VERTICAL BISECTION & BROADSIDE GIANT CLEAVE (CueFinalSlash)
            // =========================================================================
            if (afterVisT < 0.58f)
            {
                const float bisectT = 0.068f;
                if (afterVisT < bisectT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(afterVisT / bisectT);
                    Vector3 pPos = new Vector3(0f, Mathf.Lerp(SkyAltitudeY + 0.96f, SkyAltitudeY - 0.38f, u), Mathf.Lerp(CenterZ - 0.56f, CenterZ - 0.06f, u));
                    player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.46f, 0.74f, u), pPos, new Vector3(0f, SkyAltitudeY - 3f, CenterZ + 1.5f), pitchDeg: 38f, blendSec: 0.03f);
                    enemy?.SampleChoreoPose("death", 0.20f, victimSky, new Vector3(0f, SkyAltitudeY, -4f), pitchDeg: -42f, rollDeg: 6f, sealsRemoved: true, blendSec: 0.04f);
                    if (!inHitStop && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.022f;
                        dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.60f, 0.24f);
                    }
                }
                else
                {
                    if (execStep < 1)
                    {
                        execStep = 1;
                        Vector3 cleaveLocal = victimSky + Vector3.up * 0.78f;
                        Vector3 cleaveW = dir.Stage(cleaveLocal);
                        dir.HitStopRemaining = 0.075f;
                        dir.TriggerCrashZoom(-7.2f, 0.24f);
                        // YZ-plane 86° giant vertical coarse slash zi2 centered through Tohno — cleaves from top of sky straight down!
                        const float giantScale = 3.20f;
                        Vector3 giantOrigin = cleaveW + (GiantVerticalCleaveRot * Vector3.forward) * (TohnoQteChoreographyShared.CoarseVioletBeamLead * giantScale * 0.45f);
                        dir.SpawnFxWorld(MdxCrossSlash, 0.52f, giantOrigin, GiantVerticalCleaveRot, giantScale);
                        dir.SpawnFxWorld(MdxCrossSlash, 0.52f, cleaveW, Quaternion.Euler(-86f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 2.65f);
                        dir.SpawnFxWorld(MdxZhanjiBlue1, 0.48f, cleaveW, Quaternion.Euler(86f, 90f, 0f), 1.65f, SlashMagenta);
                        dir.SpawnFxWorld(MdxSonicRing, 0.32f, cleaveW, Quaternion.Euler(0f, 90f, 0f), 1.10f, NanayaViolet);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.20f, cleaveW, FaceRight, 0.68f, NanayaViolet);
                        dir.PlaySfx2D(SfxClaHit, 1.00f);
                        dir.PlaySfx2D(SfxSlashCut, 1.00f);
                        dir.TriggerFlash(new Color(1.00f, 0.16f, 0.26f, 0.58f), new Color(0f, 0f, 0f, 0f), 0.22f, MaskDiagonalSlash);
                        FollowCamera.Shake(3.10f, 0.18f);
                    }

                    // During HitStop freeze right at bisection, keep Nanaya locked mid-cleave across Tohno before plunging to Stage B landing!
                    if (inHitStop)
                    {
                        Vector3 bisectPos = new Vector3(0f, SkyAltitudeY - 0.36f, CenterZ - 0.04f);
                        player?.SampleChoreoPose("spell_three", 0.74f, bisectPos, new Vector3(0f, SkyAltitudeY - 3f, CenterZ + 2f), pitchDeg: 36f, blendSec: 0.02f);
                        enemy?.SampleChoreoPose("death", 0.22f, victimSky, new Vector3(0f, SkyAltitudeY, -4f), pitchDeg: -44f, rollDeg: 8f, sealsRemoved: true, blendSec: 0.02f);
                    }
                    else
                    {
                        float dropU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - bisectT) / 0.44f));
                        Vector3 landPos = Vector3.Lerp(new Vector3(0f, SkyAltitudeY - 0.38f, CenterZ - 0.06f), new Vector3(0f, 0f, -1.15f), dropU);
                        player?.SampleChoreoPose("spell_throw_six", Mathf.Lerp(0.02f, 0.16f, dropU), landPos, new Vector3(0f, 0f, 6f), blendSec: 0.05f);
                        enemy?.SampleChoreoPose("death", 0.24f, victimSky + Vector3.up * 0.10f, new Vector3(0f, SkyAltitudeY, -4f), pitchDeg: -44f, rollDeg: 8f, sealsRemoved: true, blendSec: 0.05f);
                        if (dropU < 0.65f && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.042f;
                            dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.22f);
                        }
                    }
                }

                float holdU = Mathf.Clamp01(afterVisT / 0.58f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.25f, SkyAltitudeY + 1.18f, CenterZ - 0.22f), new Vector3(4.35f, SkyAltitudeY + 0.72f, CenterZ + 0.12f), holdU));
                fc.LookTarget = dir.Stage(victimSky + Vector3.up * 0.82f);
                fc.Fov = Mathf.Lerp(43.0f, 46.5f, holdU);
                fc.RollDeg = -4.2f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonPitchDeg = 2.0f;
                fc.MoonScale = 1.26f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE B (0.58 -> 1.62 s): LOW-ANGLE FOREGROUND HERO TURN-AWAY + SUSPENDED CRIMSON BLOOD DETONATION (CueFinalBlood)
            // =========================================================================
            if (afterVisT < 1.62f)
            {
                bool cutNow = lastCutId != 1;
                if (cutNow)
                {
                    lastCutId = 1;
                    dir.TrimActiveFx(0f);
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.42f, new Vector3(0f, 0.06f, -1.15f), FaceRight, 1.28f, NanayaViolet);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.15f), NanayaViolet, 1.25f);
                    dir.PlaySfx2D(SfxTouchDown, 0.48f);
                }

                Vector3 heroGround = new Vector3(0f, 0f, -1.15f);
                Vector3 suspendedEnemy = new Vector3(0f, StageBSuspendedY, 1.28f);
                // Cold Tsukihime assassin silhouette: Nanaya touches down on one knee, then rises turning 3/4 away toward camera-left!
                Vector3 turnAwayLook = new Vector3(1.55f, 0f, -3.60f);
                if (afterVisT < 0.80f)
                    player?.SampleChoreoPose("spell_throw_six", 0.15f, heroGround, new Vector3(0.4f, 0f, 4f), blendSec: 0.05f);
                else
                    player?.SampleChoreoPose("stand", (afterVisT - 0.80f) * 0.80f, heroGround, turnAwayLook, wrapLoop: true, blendSec: 0.30f);

                // Suspended Tohno arched backward (-44°, death 0.24..0.32 s — NEVER standing upright on an invisible floor!)
                float suspT = afterVisT < 0.80f ? 0.24f : Mathf.Lerp(0.24f, 0.34f, (afterVisT - 0.80f) / 0.82f);
                enemy?.SampleChoreoPose("death", suspT, suspendedEnemy, new Vector3(0f, StageBSuspendedY, -4f),
                    pitchDeg: -44f, rollDeg: 8f, sealsRemoved: true, blendSec: 0.06f);

                if (afterVisT >= 0.80f && execStep < 2)
                {
                    execStep = 2;
                    Vector3 boomBaseW = dir.Stage(suspendedEnemy);
                    Vector3 boomChestW = boomBaseW + Vector3.up * 0.65f;
                    dir.HitStopRemaining = 0.070f;
                    dir.TriggerCrashZoom(-6.8f, 0.24f);
                    // Authentic jo_fbt Act 2 crimson blood eruption (!blood-special-2 + arterial biaoxue_2 + 27.mdx + kuriyamaq + e224 ring)!
                    dir.SpawnFxWorld(MdxBloodSpecial2, 1.80f, boomBaseW, FaceRight, 1.32f);
                    dir.SpawnFxWorld(MdxBloodSpray, 1.50f, boomChestW + Vector3.up * 0.25f, FaceRight, 1.75f);
                    dir.SpawnFxWorld(MdxBloodBurst27, 1.05f, boomChestW, FaceRight, 1.25f);
                    dir.SpawnFxWorld(MdxKuriyamaMist, 0.95f, boomChestW, FaceRight, 0.92f);
                    dir.SpawnFxWorld(MdxExplosionRing, 0.95f, boomChestW, FaceRight, 1.25f);
                    dir.SpawnFxWorld(MdxFinalBurst, 0.36f, boomChestW, FaceRight, 0.36f, CrimsonDanger);
                    dir.SpawnFxWorld(MdxSonicRing, 0.34f, boomChestW, Quaternion.Euler(0f, 90f, 0f), 1.22f, CrimsonDanger);
                    dir.PlaySfx2D(SfxClaHit2, 1.00f);
                    dir.PlaySfx2D(SfxFinishBurst, 1.00f);
                    dir.TriggerFlash(new Color(0.96f, 0.10f, 0.20f, 0.58f), new Color(0f, 0f, 0f, 0f), 0.24f, MaskDreamFilter);
                    FollowCamera.Shake(3.80f, 0.24f);
                }

                float bU = Mathf.Clamp01((afterVisT - 0.58f) / 1.04f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.35f, 0.98f, -0.32f), new Vector3(4.62f, 1.08f, -0.14f), bU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.46f, 0.12f), new Vector3(0f, 1.42f, 0.12f), bU));
                fc.Fov = Mathf.Lerp(48.0f, 49.5f, bU);
                fc.RollDeg = -3.4f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.SnapImmediate = cutNow;
                fc.MoonPitchDeg = 7.2f;
                fc.MoonScale = 1.26f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE C (1.62 -> 3.52 s): GRAVITY GROUND SLAM (Collapsed Hands-and-Knees Impact!) & COLD ASSASSIN SILHOUETTE
            // =========================================================================
            {
                Vector3 heroGround = new Vector3(0f, 0f, -1.15f);
                Vector3 turnAwayLook = new Vector3(1.55f, 0f, -3.60f);
                float fallU = Mathf.Clamp01((afterVisT - 1.62f) / 0.26f);
                float enemyY = Mathf.Lerp(StageBSuspendedY, 0f, fallU * fallU);
                Vector3 enemyPos = new Vector3(0f, enemyY, 1.28f);

                player?.SampleChoreoPose("stand", (afterVisT - 0.80f) * 0.80f, heroGround, turnAwayLook, wrapLoop: true, blendSec: 0.25f);
                // Advance death 0.34 -> 0.58 s during fall so Tohno hits y = 0 ALREADY COLLAPSED ON HANDS & KNEES (zero upright landing!)
                if (afterVisT < 1.88f)
                {
                    enemy?.SampleChoreoPose("death", Mathf.Lerp(0.34f, 0.58f, fallU), enemyPos, new Vector3(0f, enemyY, -4f),
                        pitchDeg: Mathf.Lerp(-44f, 0f, fallU), rollDeg: Mathf.Lerp(8f, 0f, fallU), sealsRemoved: true, blendSec: 0.05f);
                }
                else
                {
                    enemy?.SampleChoreoPose("death", Mathf.Clamp(0.58f + (afterVisT - 1.88f) * 0.50f, 0.58f, 1.12f), enemyPos, new Vector3(0f, 0f, -4f),
                        sealsRemoved: true, blendSec: 0.06f);
                }

                if (afterVisT >= 1.88f && execStep < 3)
                {
                    execStep = 3;
                    Vector3 slamPos = new Vector3(0f, 0f, 1.28f);
                    Vector3 slamW = dir.Stage(slamPos);
                    dir.HitStopRemaining = 0.064f;
                    dir.TriggerCrashZoom(-7.2f, 0.24f);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.58f, new Vector3(0f, 0.06f, 1.28f), FaceRight, 2.20f, CrimsonDanger);
                    dir.SpawnFxWorld(MdxSonicRing, 0.34f, slamW + Vector3.up * 0.14f, Quaternion.Euler(90f, 0f, 0f), 1.45f, NanayaViolet);
                    dir.SpawnFxWorld(MdxBloodBurst27, 0.90f, slamW + Vector3.up * 0.22f, FaceRight, 1.05f);
                    dir.SpawnFxWorld(MdxKuriyamaMist, 0.85f, slamW + Vector3.up * 0.48f, FaceRight, 0.82f);
                    dir.Arena.TriggerImpactRipple(slamPos, CrimsonDanger, 2.20f);
                    dir.PlaySfx2D(SfxClaHit23, 1.00f);
                    dir.TriggerFlash(
                        resolvedWasPerfect ? new Color(1.00f, 0.94f, 1.00f, 0.65f) : new Color(0.96f, 0.14f, 0.28f, 0.56f),
                        new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                        0.26f);
                    FollowCamera.Shake(4.25f, 0.26f);
                }

                float settleU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - 1.62f) / 0.88f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.62f, 1.08f, -0.14f), new Vector3(3.95f, 1.14f, -0.25f), settleU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.42f, 0.12f), new Vector3(0f, 1.08f, -0.05f), settleU));
                fc.Fov = Mathf.Lerp(49.5f, 42.5f, settleU);
                fc.RollDeg = Mathf.Lerp(-3.4f, -1.0f, settleU);
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = Mathf.Lerp(7.2f, 8.0f, settleU);
                fc.MoonScale = 1.22f;
                fc.VfxTimeScale = vfxScale;
                _ = rawDt;
            }
        }

        public void StepOutroWin(
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            float t,
            float dur,
            bool inHitStop,
            bool phaseChanged,
            bool lastFinisherWasHit,
            ref TohnoQteFrameCamera fc)
        {
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float u = Mathf.Clamp01(t / Mathf.Max(0.1f, dur));

            HideClones();
            Vector3 heroGround = new Vector3(0f, 0f, -1.15f);
            Vector3 enemyGround = new Vector3(0f, 0f, 1.28f);
            Vector3 turnAwayLook = new Vector3(1.55f, 0f, -3.60f);

            player?.SetAlpha(1f);
            player?.SampleChoreoPose("stand", (2.60f + t) * 0.80f, heroGround, turnAwayLook, wrapLoop: true, blendSec: 0.20f);
            enemy?.SampleChoreoPose("death", Mathf.Clamp((lastFinisherWasHit ? 0.96f : 0.56f) + t * 0.35f, 0.56f, 1.12f),
                enemyGround, new Vector3(0f, 0f, -4f), sealsRemoved: true, blendSec: 0.08f);

            if (!outroBurstDone && t >= 0.16f)
            {
                outroBurstDone = true;
                dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.90f, new Vector3(0f, 0.55f, 1.28f), FaceRight, 1.45f);
                dir.SpawnFx(owner, unit, MdxBlackBlink, 0.80f, new Vector3(0f, 0.14f, 1.28f), FaceRight, 1.32f);
            }

            float eAlpha = t < 0.08f ? 1f : 1f - Mathf.Clamp01((t - 0.08f) / 0.78f);
            enemy?.SetAlpha(eAlpha, eAlpha < 0.99f ? TohnoGhostTint : (Color?)null);

            float camU = TohnoQteDirectorView.EaseOutCubic(u);
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.95f, 1.14f, -0.25f), new Vector3(4.35f, 1.22f, -0.35f), camU));
            fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.08f, -0.05f), new Vector3(0f, 1.14f, -0.15f), camU));
            fc.Fov = Mathf.Lerp(42.5f, 44.5f, camU);
            fc.RollDeg = Mathf.Lerp(-1.0f, 0f, camU);
            fc.SmoothRate = dir.IsPaused ? 0f : 8f;
            fc.SnapImmediate = !lastFinisherWasHit && phaseChanged;
            fc.MoonPitchDeg = 8.0f;
            fc.MoonScale = 1.20f;
            fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
        }

        static float WarpPreResolveTime(float elapsed, float windowStart) =>
            TohnoQteChoreographyShared.WarpPreResolveTime(elapsed, windowStart);
    }
}
