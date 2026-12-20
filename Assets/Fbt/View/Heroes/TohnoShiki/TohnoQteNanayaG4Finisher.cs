using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Interactive 4-Act <c>jo_fbt</c> Nanaya G4 (<c>Nanaya·Somyungcham</c> / <c>QY_HPS</c> + <c>QY_HPS2</c>) climax
    /// for <see cref="TohnoQteOpponent.EnemyTohno"/> (Acts 9–12 → <see cref="TohnoQtePhase.OutroWin"/>):
    /// <list type="number">
    /// <item><b>Act 9 <c>[E · OFF]</c> — G4 Flank Shadow Clones</b> (<c>Act1SoloSlashes</c>): real Nanaya hidden in shadows while twin <c>qiye1.fbx</c> clones cleave Tohno from both flanks with <c>az_dg01_zi.mdx</c>.</item>
    /// <item><b>Act 10 <c>[W · OFF]</c> — G4 Dual Orbit &amp; Converging Cross-Leap Launch</b> (<c>Act1DualOrbit</c> → <c>Act1LeapAndCross</c>): <c>spell_two</c> twin orbit → <c>spell_throw_four</c> backstep → parabolic <c>Ctf_Pak</c> <c>spell_throw_five</c> scissor-leap → twin <c>coarse slash zi2</c> cross-cleave + crimson burst launching Tohno skyward (<c>Y = 4.2 m</c>).</item>
    /// <item><b>Act 11 <c>[Q · OFF]</c> — G4 Aerial Void Barrage</b> (<c>Act2AerialBarrage</c>): high-altitude sky camera above the Blood Moon with flanking mid-air clones + <c>mr.war3_xz4_zi.mdx</c> (<c>Seq=1</c>).</item>
    /// <item><b>Act 12 <c>[R · FINISHER]</c> — G4 Giant Vertical Cleave → Suspended Blood Shatter → Ground Slam</b> (<c>Act2Execution</c>): real Nanaya materializes in mid-air → giant vertical <c>coarse slash zi2</c> → low hero foreground shot while suspended Tohno detonates in crimson mist → gravity crash onto the mirror floor → victorious Nanaya standing silhouette into <c>OutroWin</c>.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteNanayaG4Finisher
    {
        // Authentic audited jo_fbt G4 MDX VFX (zero cartoon stars or flat grey triangles!)
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        const string MdxPurpleSlash = "war3mapimported/az_dg01_zi.mdx";
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxCrossSlash = "war3mapimported/coarse slash zi2.mdx";
        const string MdxAirSlash = "war3mapimported/mr.war3_xz4_zi.mdx";
        const string MdxSteelSparks = "war3mapimported/qqqqq.mdx";
        const string MdxRazorFlash = "war3mapimported/metal_bat_gather.mdx";
        const string MdxSonicRing = "war3mapimported/metal_bat_blink.mdx";
        const string MdxFinalBurst = "war3mapimported/supershinythingy.mdx";
        const string MdxKuriyamaMist = "war3mapimported/kuriyamaq.mdx";
        const string MdxExplosionRing = "war3mapimported/e224.mdx";
        const string MdxBloodBurst27 = "war3mapimported/27.mdx";
        const string MdxGroundRing = "war3mapimported/bbb.mdx";

        // Exact WC3 G4 CameraMasks
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";
        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";

        // Authentic jo_fbt G4 Audio (1-to-1 matched with NanayaG4ComboView — zero overlapping 4.5 s booms!)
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
        const string SfxQuickWhoosh = "TohnoShiki/4D-Q";     // 0.27 s — crisp blink/materialize whoosh
        const string SfxTouchDown = "TohnoShiki/ZQ";         // 0.34 s — crisp knee-landing impact

        const float BulletTimeScale = TohnoQteDirectorView.BulletTimeAnimRate;
        const float SkyAltitudeY = 4.15f;
        const float StageBSuspendedY = 2.22f;
        const float CenterZ = 0.20f;

        static readonly Color TohnoCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color NanayaViolet = new Color(0.84f, 0.28f, 1.00f, 1f);
        static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.92f, 0.74f, 1.00f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.48f, 0.16f, 0.86f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);

        static readonly Quaternion FaceRight = Quaternion.identity;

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

        public void OnEnterG4Beat(TohnoQteDirectorView dir, UnitViews owner, Unit unit, TohnoQtePhase phase)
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
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.40f, new Vector3(-0.40f, 0.14f, CenterZ - 1.85f), FaceRight, 1.20f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.40f, new Vector3(0.40f, 0.14f, CenterZ + 1.85f), Quaternion.Euler(0f, 180f, 0f), 1.20f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.56f);
                    break;

                case TohnoQtePhase.Beat10:
                    // Act 10 [W · OFF]: G4 Dual Orbit -> Converging Ctf_Pak Cross-Leap & Blood Launch!
                    // Clones continue seamlessly from Beat 9 cross-through positions on the orbit ring (r = 1.55 m, zero snap!).
                    dir.TohnoActor?.SetAlpha(0f);
                    dir.EnemyActor?.SetAlpha(1f);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    break;

                case TohnoQtePhase.Beat11:
                    // Act 11 [Q · OFF]: G4 Act 2 Aerial Void Barrage (Y = 4.15 m above Blood Moon)!
                    dir.TrimActiveFx(0f);
                    dir.TohnoActor?.SetAlpha(0f);
                    dir.EnemyActor?.SetAlpha(1f);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    // Legendary jo_fbt Act 2 aerial voice (QY_YX_HG2, 5.30 s) plays uninterrupted through Act 11 & Act 12A!
                    dir.PlayVoice2D(SfxVoiceAerial, 0.98f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.52f);
                    break;

                case TohnoQtePhase.Beat12:
                    // Act 12 [R · FINISHER]: Real Nanaya materializes HIGH ABOVE Tohno -> Vertical Top-Down Plunge Cleave -> Ground Slam!
                    dir.TrimActiveFx(0f);
                    HideClones();
                    dir.TohnoActor?.SetAlpha(1f);
                    dir.EnemyActor?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.44f, new Vector3(0f, SkyAltitudeY + 1.40f, CenterZ - 0.80f), FaceRight, 1.30f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.62f);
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

        public void OnEnterOutroWin(TohnoQteDirectorView dir, UnitViews owner, Unit unit, bool lastFinisherWasHit, Color branchAccent)
        {
            HideClones();
            outroBurstDone = false;
            dir.GlassesOffActive = true;
            dir.TohnoActor?.SetAlpha(1f);
            dir.EnemyActor?.SetAlpha(1f);

            if (!lastFinisherWasHit)
            {
                dir.HitStopRemaining = 0.075f;
                dir.TriggerCrashZoom(-7.0f, 0.24f);
                Vector3 slamWorld = dir.Stage(new Vector3(0f, 0.90f, 1.45f));
                dir.SpawnFxWorld(MdxKuriyamaMist, 0.90f, slamWorld, FaceRight, 0.80f);
                dir.SpawnFx(owner, unit, MdxGroundRing, 0.56f, new Vector3(0f, 0.06f, 1.45f), FaceRight, 2.00f, CrimsonDanger);
                dir.SpawnFxWorld(MdxSonicRing, 0.34f, dir.Stage(new Vector3(0f, 0.14f, 1.45f)), Quaternion.Euler(90f, 0f, 0f), 1.35f, NanayaViolet);
                dir.SpawnFxWorld(MdxFinalBurst, 0.36f, slamWorld, FaceRight, 0.38f, NanayaViolet);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.45f), CrimsonDanger, 2.00f);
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

                // Sweeping curved pincer approach from opposite shadow blinks
                float sideCurve = Mathf.Sin(u * Mathf.PI * 0.85f) * 0.36f;
                Vector3 posA = new Vector3(-0.18f - sideCurve, 0f, Mathf.Lerp(CenterZ - 1.90f, CenterZ - 0.78f, u));
                Vector3 posB = new Vector3(0.18f + sideCurve, 0f, Mathf.Lerp(CenterZ + 1.90f, CenterZ + 0.78f, u));
                cloneA?.SetAlpha(0.95f);
                cloneB?.SetAlpha(0.95f);
                cloneA?.SampleChoreoPose(inBT ? "attack" : "spell_slam_one", inBT ? Mathf.Lerp(0.58f, 0.80f, (t - beat.WindowStart) / Mathf.Max(0.1f, beat.WindowEnd - beat.WindowStart)) : visT * 1.15f, posA, victimPos, blendSec: 0.08f);
                cloneB?.SampleChoreoPose(inBT ? "attack_1" : "spell_slam_one", inBT ? Mathf.Lerp(0.12f, 0.25f, (t - beat.WindowStart) / Mathf.Max(0.1f, beat.WindowEnd - beat.WindowStart)) : visT * 1.15f, posB, victimPos, blendSec: 0.08f);
                enemy?.SampleChoreoPose("spell_channel_four", 0.24f + visT * 0.25f, victimPos, posA, sealsRemoved: true, blendSec: 0.10f);

                if (!inBT && ghostTimer <= 0f)
                {
                    ghostTimer = 0.075f;
                    dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.24f);
                    dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.24f);
                }

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimPos + Vector3.up * 1.24f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.060f;
                const float hitStopDur = 0.058f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(-0.16f, 0f, Mathf.Lerp(CenterZ - 0.78f, CenterZ - 0.18f, sU));
                        Vector3 posB = new Vector3(0.16f, 0f, Mathf.Lerp(CenterZ + 0.78f, CenterZ + 0.18f, sU));
                        cloneA?.SampleChoreoPose("attack", Mathf.Lerp(0.74f, 0.93f, sU), posA, victimPos, blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("attack_1", Mathf.Lerp(0.22f, 0.35f, sU), posB, victimPos, blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.02f, victimPos, posA, sealsRemoved: true, blendSec: 0.05f);
                    }
                    else
                    {
                        // CROSS-THROUGH DASH! Clones cleave RIGHT PAST Tohno onto opposite sides of the exact Act 10 orbit circle (r = 1.55 m, zero teleport!)
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        Vector3 posA = new Vector3(Mathf.Lerp(-0.16f, 0f, fU), 0f, Mathf.Lerp(CenterZ - 0.18f, CenterZ + 1.55f, fU));
                        Vector3 posB = new Vector3(Mathf.Lerp(0.16f, 0f, fU), 0f, Mathf.Lerp(CenterZ + 0.18f, CenterZ - 1.55f, fU));
                        cloneA?.SetAlpha(1f);
                        cloneB?.SetAlpha(1f);
                        if (inHitStop)
                        {
                            cloneA?.SampleChoreoPose("attack", 0.93f, new Vector3(-0.16f, 0f, CenterZ - 0.18f), victimPos, blendSec: 0.02f);
                            cloneB?.SampleChoreoPose("attack_1", 0.35f, new Vector3(0.16f, 0f, CenterZ + 0.18f), victimPos, blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f, victimPos, posA, sealsRemoved: true, blendSec: 0.03f);
                        }
                        else
                        {
                            cloneA?.SampleChoreoPose("spell_two", fU * 0.45f, posA, victimPos, wrapLoop: true, blendSec: 0.08f);
                            cloneB?.SampleChoreoPose("spell_two", fU * 0.45f, posB, victimPos, wrapLoop: true, blendSec: 0.08f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.06f + (afterVisT - contactDur) * 0.85f, victimPos, posA, sealsRemoved: true, blendSec: 0.06f);
                            if (fU < 0.72f && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.065f;
                                dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.22f);
                                dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.22f);
                            }
                        }

                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 chestW = dir.Stage(victimPos + Vector3.up * 1.12f);
                            // az_dg01_zi mesh has a built-in vertical offset (~+0.8 m), so spawn near hip height to wrap dead-center across Tohno's chest!
                            Vector3 slashW = dir.Stage(victimPos + Vector3.up * 0.28f);
                            dir.HitStopRemaining = hitStopDur;
                            dir.TriggerCrashZoom(resolvedWasPerfect ? -5.8f : -4.4f, 0.18f);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.34f, slashW + new Vector3(0f, 0f, -0.28f), FaceRight, 0.80f, sequence: 2);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.34f, slashW + new Vector3(0f, 0f, 0.28f), Quaternion.Euler(0f, 180f, 0f), 0.80f, sequence: 0);
                            dir.SpawnFxWorld(MdxCutViolet, 0.36f, chestW, Quaternion.Euler(18f, 0f, 0f), 1.25f);
                            dir.SpawnFxWorld(MdxSteelSparks, 0.28f, chestW, FaceRight, 0.86f);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, chestW, FaceRight, 0.54f, NanayaViolet);
                            dir.Arena.TriggerImpactRipple(victimPos, NanayaViolet, resolvedWasPerfect ? 1.75f : 1.35f);
                            dir.PlaySfx2D(SfxSlashHit1, 0.96f);
                            dir.PlaySfx2D(SfxSlashHit2, 0.88f);
                            dir.TriggerFlash(new Color(0.92f, 0.10f, 0.22f, 0.38f), new Color(0f, 0f, 0f, 0f), 0.14f, MaskDiagonalSlash);
                            FollowCamera.Shake(resolvedWasPerfect ? 2.45f : 1.75f, 0.15f);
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
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            // Authentic G4 Angle 1: elevated hard-cut into dynamic +X sweep framing Tohno flanked by both shadow clones!
            float camU = Mathf.Clamp01(t / (dur * 0.92f));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.05f, 1.88f, -1.05f), new Vector3(4.45f, 2.25f, 0.35f), camU));
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.08f, CenterZ));
            fc.Fov = 43.5f - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = Mathf.Lerp(-2.4f, 1.2f, camU);
            fc.SmoothRate = dir.IsPaused ? 0f : 12f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonScale = 1.14f;
            _ = rawDt;
        }

        // =========================================================================
        // ACT 10 [W · OFF]: G4 360° DUAL ORBIT -> CONVERGE BACKSTEP -> Ctf_Pak CROSS-LEAP -> BLOOD LAUNCH!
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
                const float orbitEndT = 0.44f;

                if (t < orbitEndT)
                {
                    // Phase 1 (0.00 -> 0.44 s): Seamless 360° twin Nanaya spell_two orbit starting & ending EXACTLY at z = ±1.55 (ZERO teleport!)
                    float orbU = t / orbitEndT;
                    float angDeg = orbU * 360f;
                    float radA = angDeg * Mathf.Deg2Rad;           // starts at +Z (matches Beat 9 cloneA end!)
                    float radB = (180f + angDeg) * Mathf.Deg2Rad;  // starts at -Z (matches Beat 9 cloneB end!)
                    const float r = 1.55f;
                    Vector3 posA = victimGround + new Vector3(Mathf.Sin(radA) * r, 0f, Mathf.Cos(radA) * r);
                    Vector3 posB = victimGround + new Vector3(Mathf.Sin(radB) * r, 0f, Mathf.Cos(radB) * r);
                    cloneA?.SetAlpha(1f);
                    cloneB?.SetAlpha(1f);
                    cloneA?.SampleChoreoPose("spell_two", 0.45f + t * 1.6f, posA, victimGround, wrapLoop: true, blendSec: 0.06f);
                    cloneB?.SampleChoreoPose("spell_two", 0.45f + t * 1.6f, posB, victimGround, wrapLoop: true, blendSec: 0.06f);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.06f + t * 0.95f, victimGround, posA, sealsRemoved: true, blendSec: 0.08f);

                    if (rawDt > 0f && !inHitStop)
                    {
                        tickTimer -= rawDt;
                        if (tickTimer <= 0f)
                        {
                            tickTimer = 0.105f;
                            tickCounter++;
                            Vector3 hitW = dir.Stage(victimGround + Vector3.up * (0.28f + (tickCounter % 2 == 0 ? 0.12f : -0.08f)));
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.26f, hitW, Quaternion.Euler(0f, tickCounter * 78f, 0f), 0.76f, sequence: tickCounter % 3);
                            dir.SpawnFxWorld(MdxSteelSparks, 0.22f, dir.Stage(victimGround + Vector3.up * 1.05f), FaceRight, 0.68f);
                            dir.PlaySfx2D(tickCounter % 2 == 0 ? SfxSlashHit1 : SfxSlashHit2, 0.72f);
                        }
                        if (ghostTimer <= 0f)
                        {
                            ghostTimer = 0.060f;
                            dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                            dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                        }
                    }

                    // High 3/4 sweeping camera looking down across the twin violet orbit so Tohno stays 100% readable!
                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.55f, 2.55f, CenterZ + 0.35f), new Vector3(4.85f, 2.65f, CenterZ - 0.15f), orbU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.00f);
                    fc.Fov = 47.0f;
                    fc.RollDeg = Mathf.Lerp(1.2f, -1.5f, orbU);
                }
                else if (!inBT)
                {
                    // Phase 2 (0.44 -> 0.68 s): Authentic G4 Converge Backstep (ONLY occurrence of 4.57 s YY-F2!)
                    if (!cue1Done)
                    {
                        cue1Done = true;
                        dir.PlaySfx2D(SfxLaunchWhoosh, 0.94f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.38f, new Vector3(0f, 0.14f, CenterZ + 1.55f), Quaternion.Euler(0f, 180f, 0f), 1.05f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.38f, new Vector3(0f, 0.14f, CenterZ - 1.55f), FaceRight, 1.05f);
                    }
                    float backU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01((t - orbitEndT) / Mathf.Max(0.05f, beat.WindowStart - orbitEndT)));
                    // Springs cleanly outward from exact orbit exit (z = ±1.55 -> ±2.45, ZERO snap!)
                    Vector3 posA = new Vector3(Mathf.Lerp(0f, 0.18f, backU), 0f, Mathf.Lerp(CenterZ + 1.55f, CenterZ + 2.45f, backU));
                    Vector3 posB = new Vector3(Mathf.Lerp(0f, -0.18f, backU), 0f, Mathf.Lerp(CenterZ - 1.55f, CenterZ - 2.45f, backU));
                    cloneA?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 0.48f, backU), posA, victimGround, blendSec: 0.08f);
                    cloneB?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 0.48f, backU), posB, victimGround, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("stand_hit_1", 0.16f, victimGround, posB, sealsRemoved: true, blendSec: 0.08f);

                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.060f;
                        dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                        dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                    }

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.85f, 2.65f, CenterZ - 0.15f), new Vector3(4.90f, 2.25f, CenterZ), backU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.24f);
                    fc.Fov = Mathf.Lerp(47.0f, 47.5f, backU);
                    fc.RollDeg = -1.8f;
                }
                else
                {
                    // Phase 3 (0.68 -> 1.30 s, Bullet-Time!): Iconic Ctf_Pak converging high parabolic scissor-leap (spell_throw_five)!
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    float arcU = Mathf.Lerp(0.14f, 0.46f, btU);
                    float flyY = 4f * 1.62f * arcU * (1f - arcU);
                    Vector3 posA = new Vector3(0.18f, flyY, Mathf.Lerp(CenterZ + 2.45f, CenterZ + 0.52f, btU));
                    Vector3 posB = new Vector3(-0.18f, flyY, Mathf.Lerp(CenterZ - 2.45f, CenterZ - 0.52f, btU));
                    cloneA?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.24f, 0.72f, btU), posA, victimGround, blendSec: 0.08f);
                    cloneB?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.24f, 0.72f, btU), posB, victimGround, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.20f, victimGround, posB, sealsRemoved: true, blendSec: 0.08f);

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.90f, 2.25f, CenterZ), new Vector3(4.55f, 2.02f, CenterZ), btU));
                    fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.48f);
                    fc.Fov = 47.0f - dir.BulletTimeBlend * 3.0f;
                    fc.RollDeg = -2.2f;
                }

                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonScale = 1.15f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimGround + Vector3.up * 1.55f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.065f;
                const float launchTime = 0.28f;

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(0.32f, Mathf.Lerp(1.42f, 0.82f, sU), Mathf.Lerp(CenterZ + 0.52f, CenterZ + 0.08f, sU));
                        Vector3 posB = new Vector3(-0.32f, Mathf.Lerp(1.42f, 0.82f, sU), Mathf.Lerp(CenterZ - 0.52f, CenterZ - 0.08f, sU));
                        cloneA?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.72f, 1.05f, sU), posA, new Vector3(0f, 0f, -6f), blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.72f, 1.05f, sU), posB, new Vector3(0f, 0f, 6f), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_2", 0.22f, victimGround, new Vector3(0f, 0f, -2f), sealsRemoved: true, blendSec: 0.04f);
                        fc.Position = dir.Stage(new Vector3(4.50f, 2.02f, CenterZ));
                        fc.LookTarget = dir.Stage(victimGround + Vector3.up * 1.40f);
                        fc.Fov = 44.5f;
                    }
                    else
                    {
                        // 0.065 s: EXACT G4 CueCrossSlash! Twin X-crossed coarse slash zi2 in YZ screen plane!
                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 crossW = dir.Stage(victimGround + Vector3.up * 1.25f);
                            dir.HitStopRemaining = 0.065f;
                            dir.TriggerCrashZoom(-6.2f, 0.20f);
                            dir.SpawnFxWorld(MdxCrossSlash, 0.44f, crossW, Quaternion.Euler(42f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1.52f);
                            dir.SpawnFxWorld(MdxCrossSlash, 0.44f, crossW, Quaternion.Euler(-42f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 1.52f);
                            dir.SpawnFxWorld(MdxSteelSparks, 0.28f, crossW, FaceRight, 0.88f);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, crossW, FaceRight, 0.56f, NanayaViolet);
                            dir.Arena.TriggerImpactRipple(victimGround, NanayaViolet, 1.85f);
                            dir.PlaySfx2D(SfxClaHit, 1.00f);
                            dir.PlaySfx2D(SfxSlashCut, 1.00f);
                            dir.TriggerFlash(new Color(1.00f, 0.96f, 1.00f, 0.54f), new Color(0f, 0f, 0f, 0f), 0.18f);
                            FollowCamera.Shake(2.60f, 0.16f);
                        }

                        // 0.28 s: EXACT G4 CueAct1BloodLaunch right as both clones touch down! Crimson detonation blasts Tohno skyward!
                        if (!cue2Done && afterVisT >= launchTime)
                        {
                            cue2Done = true;
                            Vector3 launchW = dir.Stage(victimGround + Vector3.up * 1.35f);
                            dir.HitStopRemaining = 0.055f;
                            dir.TriggerCrashZoom(-5.0f, 0.20f);
                            dir.SpawnFxWorld(MdxKuriyamaMist, 0.85f, launchW, FaceRight, 0.90f);
                            dir.SpawnFxWorld(MdxExplosionRing, 0.90f, launchW, FaceRight, 1.15f);
                            dir.SpawnFxWorld(MdxBloodBurst27, 0.85f, launchW, FaceRight, 0.95f);
                            dir.SpawnFxWorld(MdxSonicRing, 0.30f, launchW, Quaternion.Euler(90f, 0f, 0f), 1.15f, CrimsonDanger);
                            dir.Arena.TriggerImpactRipple(victimGround, CrimsonDanger, 2.10f);
                            dir.PlaySfx2D(SfxClaHit2, 1.00f);
                            dir.PlaySfx2D(SfxFinishBurst, 0.96f);
                            dir.TriggerFlash(new Color(0.95f, 0.08f, 0.16f, 0.50f), new Color(0f, 0f, 0f, 0f), 0.24f, MaskDreamFilter);
                            FollowCamera.Shake(3.60f, 0.22f);
                        }

                        // SMOOTH PARABOLIC FLY-THROUGH & LANDING (0.065 -> 0.28 s, ZERO 1-frame teleport!)
                        float flyU = Mathf.Clamp01((afterVisT - contactDur) / (launchTime - contactDur));
                        float cloneY = Mathf.Lerp(0.82f, 0f, flyU * flyU);
                        float cloneFade = afterVisT < launchTime ? 1f : Mathf.Clamp01(1f - (afterVisT - launchTime) / 0.34f);
                        cloneA?.SetAlpha(cloneFade, cloneFade < 0.99f ? NanayaGhostTint : (Color?)null);
                        cloneB?.SetAlpha(cloneFade, cloneFade < 0.99f ? NanayaGhostTint : (Color?)null);
                        if (cloneFade > 0.01f)
                        {
                            Vector3 posA = new Vector3(Mathf.Lerp(0.32f, 0.16f, flyU), cloneY, Mathf.Lerp(CenterZ + 0.08f, CenterZ - 2.30f, flyU));
                            Vector3 posB = new Vector3(Mathf.Lerp(-0.32f, -0.16f, flyU), cloneY, Mathf.Lerp(CenterZ - 0.08f, CenterZ + 2.30f, flyU));
                            string cClip = flyU < 0.65f ? "spell_throw_five" : "spell_throw_six";
                            float cTime = flyU < 0.65f ? Mathf.Lerp(1.05f, 1.32f, flyU / 0.65f) : Mathf.Lerp(0.02f, 0.16f, (flyU - 0.65f) / 0.35f);
                            cloneA?.SampleChoreoPose(cClip, cTime, posA, new Vector3(0f, 0f, -6f), blendSec: 0.05f);
                            cloneB?.SampleChoreoPose(cClip, cTime, posB, new Vector3(0f, 0f, 6f), blendSec: 0.05f);
                            if (flyU < 0.90f && !inHitStop && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.050f;
                                dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                                dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                            }
                        }

                        // Smooth accelerate-then-soar launch so Tohno bursts right out of the crimson ring up to SkyAltitudeY!
                        float rawRise = afterVisT < launchTime ? 0f : Mathf.Clamp01((afterVisT - launchTime) / 0.52f);
                        float riseU = TohnoQteDirectorView.EaseInOutCubic(rawRise);
                        float enemyY = Mathf.Lerp(0f, SkyAltitudeY, riseU);
                        enemy?.SampleChoreoPose("stand_hit_2", 0.24f, new Vector3(0f, enemyY, CenterZ), new Vector3(0f, 0f, -2f), pitchDeg: riseU * 14f, sealsRemoved: true, blendSec: 0.06f);

                        fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.50f, 2.02f, CenterZ), new Vector3(4.15f, 3.85f, CenterZ - 0.40f), riseU));
                        fc.LookTarget = dir.Stage(new Vector3(0f, Mathf.Lerp(1.40f, SkyAltitudeY + 0.55f, riseU), CenterZ));
                        fc.Fov = Mathf.Lerp(45.0f, 47.0f, riseU);
                        fc.RollDeg = Mathf.Lerp(-2.2f, -3.6f, riseU);
                    }
                }
                else
                {
                    // Even on a Beat 10 miss, launch Tohno at the tail end so Beat 11 Aerial Void continues cleanly!
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float enemyY = fU > 0.50f ? Mathf.Lerp(0f, SkyAltitudeY, (fU - 0.50f) / 0.50f) : 0f;
                    cloneA?.SetAlpha(1f - fU, NanayaGhostTint);
                    cloneB?.SetAlpha(1f - fU, NanayaGhostTint);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.18f, new Vector3(0f, enemyY, CenterZ), new Vector3(0f, 0f, -2f), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactDone && afterVisT >= contactDur)
                    {
                        impactDone = true;
                        fireMissImpact = true;
                    }
                    fc.Position = dir.Stage(new Vector3(4.45f, 2.20f + enemyY * 0.45f, CenterZ));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.30f + enemyY * 0.72f, CenterZ));
                    fc.Fov = 46.0f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonScale = 1.18f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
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

                // Synchronized 4-corner aerial teleport blitz! Clones physically blink between diagonals in sync with mr.war3_xz4_zi!
                if (rawDt > 0f && !inHitStop)
                {
                    tickTimer -= rawDt * (inBT ? BulletTimeScale : 1f);
                    if (tickTimer <= 0f)
                    {
                        tickTimer = 0.13f;
                        tickCounter++;
                        Vector3 slashW = dir.Stage(victimSky + Vector3.up * 0.95f);
                        float pitch = (tickCounter % 3 == 0) ? 125f : ((tickCounter % 3 == 1) ? 45f : 0f);
                        dir.SpawnFxWorld(MdxAirSlash, 0.42f, slashW, Quaternion.Euler(pitch, tickCounter * 65f, 0f), 0.70f, sequence: 1);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.22f, slashW, FaceRight, 0.65f);
                        dir.PlaySfx2D(tickCounter % 2 == 0 ? SfxClaHit21 : SfxClaHit22, 0.46f);
                        // Spawn dark blink right where clones re-appear on the next aerial diagonal!
                        float blinkSign = (tickCounter % 2 == 0) ? 1f : -1f;
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.32f, new Vector3(-0.22f, SkyAltitudeY + 0.36f * blinkSign, CenterZ - 1.05f), FaceRight, 0.95f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.32f, new Vector3(0.22f, SkyAltitudeY - 0.36f * blinkSign, CenterZ + 1.05f), Quaternion.Euler(0f, 180f, 0f), 0.95f);
                    }
                    if (!inBT && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.075f;
                        dir.SpawnGhost(owner, entryIndex, cloneA, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.20f);
                        dir.SpawnGhost(owner, entryIndex, cloneB, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.20f);
                    }
                }

                float diagY = (tickCounter % 2 == 0) ? 0.32f : -0.32f;
                Vector3 posA = new Vector3(-0.22f, SkyAltitudeY + diagY, Mathf.Lerp(CenterZ - 1.45f, CenterZ - 0.80f, u));
                Vector3 posB = new Vector3(0.22f, SkyAltitudeY - diagY, Mathf.Lerp(CenterZ + 1.45f, CenterZ + 0.80f, u));
                cloneA?.SetAlpha(0.92f);
                cloneB?.SetAlpha(0.92f);
                cloneA?.SampleChoreoPose("attack", Mathf.Lerp(0.55f, 0.84f, u), posA, victimSky, pitchDeg: diagY > 0f ? 14f : -10f, blendSec: 0.06f);
                cloneB?.SampleChoreoPose("attack_1", Mathf.Lerp(0.12f, 0.30f, u), posB, victimSky, pitchDeg: diagY > 0f ? -10f : 14f, blendSec: 0.06f);
                enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky, posA, pitchDeg: 14f, sealsRemoved: true, blendSec: 0.08f);

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(victimSky + Vector3.up * 0.95f);
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.060f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        Vector3 posA = new Vector3(-0.18f, SkyAltitudeY + Mathf.Lerp(0.24f, 0.04f, sU), Mathf.Lerp(CenterZ - 0.82f, CenterZ - 0.16f, sU));
                        Vector3 posB = new Vector3(0.18f, SkyAltitudeY - Mathf.Lerp(0.24f, 0.04f, sU), Mathf.Lerp(CenterZ + 0.82f, CenterZ + 0.16f, sU));
                        cloneA?.SampleChoreoPose("attack", Mathf.Lerp(0.76f, 0.93f, sU), posA, victimSky, blendSec: 0.04f);
                        cloneB?.SampleChoreoPose("attack_1", Mathf.Lerp(0.24f, 0.35f, sU), posB, victimSky, blendSec: 0.04f);
                        enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky, posA, pitchDeg: 16f, sealsRemoved: true, blendSec: 0.04f);
                    }
                    else
                    {
                        // Aerial cross-through slash: clones streak straight past Tohno and dissolve into purple mist right before Real Nanaya appears above!
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float fade = 1f - fU * 0.90f;
                        cloneA?.SetAlpha(fade, NanayaGhostTint);
                        cloneB?.SetAlpha(fade, NanayaGhostTint);
                        Vector3 posA = new Vector3(-0.18f, SkyAltitudeY - fU * 0.35f, Mathf.Lerp(CenterZ - 0.16f, CenterZ + 1.40f, fU));
                        Vector3 posB = new Vector3(0.18f, SkyAltitudeY + fU * 0.35f, Mathf.Lerp(CenterZ + 0.16f, CenterZ - 1.40f, fU));
                        cloneA?.SampleChoreoPose("attack", Mathf.Lerp(0.93f, 1.12f, fU), posA, victimSky, blendSec: 0.06f);
                        cloneB?.SampleChoreoPose("attack_1", Mathf.Lerp(0.35f, 0.64f, fU), posB, victimSky, blendSec: 0.06f);
                        enemy?.SampleChoreoPose("stand_hit_1", 0.08f + fU * 0.45f, victimSky + Vector3.up * (fU * 0.12f), new Vector3(0f, SkyAltitudeY, -2f), pitchDeg: 18f, sealsRemoved: true, blendSec: 0.06f);

                        if (!impactDone)
                        {
                            impactDone = true;
                            Vector3 skyHitW = dir.Stage(victimSky + Vector3.up * 0.95f);
                            dir.HitStopRemaining = hitStopDur;
                            dir.TriggerCrashZoom(resolvedWasPerfect ? -6.0f : -4.6f, 0.18f);
                            // 3x authentic mr.war3_xz4_zi (sequence: 1!) trimmed to hug Tohno crisply inside the 16:9 Blood Moon frame + low-pivot az_dg01_zi!
                            dir.SpawnFxWorld(MdxAirSlash, 0.46f, skyHitW, Quaternion.Euler(45f, 20f, 0f), 0.78f, sequence: 1);
                            dir.SpawnFxWorld(MdxAirSlash, 0.46f, skyHitW, Quaternion.Euler(125f, 160f, 0f), 0.72f, sequence: 1);
                            dir.SpawnFxWorld(MdxAirSlash, 0.46f, skyHitW, Quaternion.Euler(0f, 90f, 0f), 0.76f, sequence: 1);
                            dir.SpawnFxWorld(MdxPurpleSlash, 0.34f, dir.Stage(victimSky + Vector3.up * 0.22f), FaceRight, 0.72f, sequence: 2);
                            dir.SpawnFxWorld(MdxSteelSparks, 0.28f, skyHitW, FaceRight, 0.86f);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.18f, skyHitW, FaceRight, 0.56f, NanayaViolet);
                            dir.PlaySfx2D(SfxClaHit18, 0.96f);
                            dir.PlaySfx2D(SfxSlashCut, 0.90f);
                            dir.TriggerFlash(new Color(0.92f, 0.10f, 0.22f, 0.42f), new Color(0f, 0f, 0f, 0f), 0.16f, MaskDiagonalSlash);
                            FollowCamera.Shake(resolvedWasPerfect ? 2.85f : 2.10f, 0.16f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    cloneA?.SetAlpha(1f - fU, NanayaGhostTint);
                    cloneB?.SetAlpha(1f - fU, NanayaGhostTint);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky, new Vector3(0f, SkyAltitudeY, -2f), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactDone && afterVisT >= contactDur)
                    {
                        impactDone = true;
                        fireMissImpact = true;
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            // High-altitude G4 Act 2 camera looking cleanly at suspended Tohno framed right against the giant Blood Moon!
            float camU = Mathf.Clamp01(t / (dur * 0.90f));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.95f, SkyAltitudeY + 1.10f, CenterZ - 0.70f), new Vector3(3.85f, SkyAltitudeY + 0.95f, CenterZ + 0.65f), camU));
            fc.LookTarget = dir.Stage(victimSky + Vector3.up * 0.95f);
            fc.Fov = 45.0f - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = -4.0f;
            fc.SmoothRate = dir.IsPaused ? 0f : 11f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonPitchDeg = 2.0f;
            fc.MoonScale = 1.22f;
        }

        // =========================================================================
        // ACT 12 [R · FINISHER]: G4 GIANT VERTICAL CLEAVE -> SUSPENDED BLOOD SHATTER -> GROUND SLAM!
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
            float vfxScale = inHitStop ? 0.02f : 1.0f;

            HideClones();
            Vector3 victimSky = new Vector3(0f, SkyAltitudeY, CenterZ + 0.15f);

            if (!trial.PromptResolved)
            {
                // Pre-Resolve: Real Nanaya hovers HIGH ABOVE-LEFT of suspended Tohno, coiled to dive straight down through him!
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                Vector3 pPos = new Vector3(0f, SkyAltitudeY + Mathf.Lerp(1.38f, 1.08f, u), Mathf.Lerp(CenterZ - 0.88f, CenterZ - 0.56f, u));
                player?.SetAlpha(1f);
                player?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.38f, 0.80f, u), pPos, victimSky, pitchDeg: 24f, blendSec: 0.08f);
                enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky, pPos, pitchDeg: 16f, sealsRemoved: true, blendSec: 0.08f);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.95f, SkyAltitudeY + 1.45f, CenterZ - 0.35f), new Vector3(4.55f, SkyAltitudeY + 1.28f, CenterZ - 0.25f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, SkyAltitudeY + 1.15f, CenterZ - 0.10f));
                fc.Fov = 46.5f - dir.BulletTimeBlend * 3.2f;
                fc.RollDeg = -4.0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonPitchDeg = 2.0f;
                fc.MoonScale = 1.24f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, SkyAltitudeY + 1.15f, (pPos.z + victimSky.z) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
                return;
            }

            if (!resolvedWasHit)
            {
                // Missed Act 12 aftermath (capped to 0.78 s in Core) -> drops both cleanly to ground before OutroWin!
                float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / 0.70f));
                float yDrop = Mathf.Lerp(SkyAltitudeY, 0f, fU * fU);
                player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.10f, new Vector3(0f, yDrop, -1.15f), new Vector3(0f, yDrop, 1.45f), blendSec: 0.08f);
                enemy?.SampleChoreoPose("attack", Mathf.Lerp(0.64f, 1.05f, fU), new Vector3(0f, yDrop, 1.45f), new Vector3(0f, yDrop, -1.15f), sealsRemoved: true, blendSec: 0.08f);
                if (execStep < 1 && afterVisT >= 0.085f)
                {
                    execStep = 1;
                    fireMissImpact = true;
                }
                fc.Position = dir.Stage(new Vector3(4.35f, yDrop + 1.35f, 0.10f));
                fc.LookTarget = dir.Stage(new Vector3(0f, yDrop + 1.10f, 0.15f));
                fc.Fov = 44.5f;
                fc.RollDeg = 3.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE A (0.00 -> 0.56 s): TOP-DOWN VERTICAL DIVE & GIANT CLEAVE (CueFinalSlash)
            //   Nanaya plunges vertically straight down past Tohno -> giant vertical violet beam fires ON EXACT BISECTION ->
            //   continues smoothly downward to the mirror floor on the left (ZERO backward pass-through!)
            // =========================================================================
            if (afterVisT < 0.56f)
            {
                const float bisectT = 0.075f;
                if (afterVisT < bisectT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(afterVisT / bisectT);
                    Vector3 pPos = new Vector3(0f, Mathf.Lerp(SkyAltitudeY + 1.08f, SkyAltitudeY - 0.45f, u), Mathf.Lerp(CenterZ - 0.56f, CenterZ - 0.15f, u));
                    player?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.80f, 1.25f, u), pPos, new Vector3(0f, SkyAltitudeY - 4f, CenterZ), pitchDeg: 32f, blendSec: 0.04f);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky, new Vector3(0f, SkyAltitudeY, -4f), pitchDeg: 18f, sealsRemoved: true, blendSec: 0.04f);
                    if (!inHitStop && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.024f;
                        dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.58f, 0.24f);
                    }
                }
                else
                {
                    if (execStep < 1)
                    {
                        execStep = 1;
                        Vector3 cleaveW = dir.Stage(victimSky + Vector3.up * 0.85f);
                        dir.HitStopRemaining = 0.072f;
                        dir.TriggerCrashZoom(-6.8f, 0.22f);
                        // Iconic jo_fbt GIANT VERTICAL coarse slash zi2 cleaving sky-to-floor straight along Nanaya's vertical dive!
                        dir.SpawnFxWorld(MdxCrossSlash, 0.50f, cleaveW, Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f), 2.45f);
                        dir.SpawnFxWorld(MdxSonicRing, 0.30f, cleaveW, Quaternion.Euler(0f, 90f, 0f), 0.98f, NanayaViolet);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.20f, cleaveW, FaceRight, 0.60f, NanayaViolet);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, cleaveW, FaceRight, 0.90f);
                        dir.PlaySfx2D(SfxClaHit, 1.00f);
                        dir.PlaySfx2D(SfxSlashCut, 1.00f);
                        dir.TriggerFlash(new Color(1.00f, 0.20f, 0.28f, 0.54f), new Color(0f, 0f, 0f, 0f), 0.20f);
                        FollowCamera.Shake(2.85f, 0.18f);
                    }

                    // Nanaya continues plunging cleanly DOWNWARD toward his Stage B landing spot (-1.25, 0) — zero awkward reversal!
                    float dropU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - bisectT) / 0.42f));
                    Vector3 landPos = Vector3.Lerp(new Vector3(0f, SkyAltitudeY - 0.45f, CenterZ - 0.15f), new Vector3(0f, 0f, -1.25f), dropU);
                    player?.SampleChoreoPose("spell_throw_six", Mathf.Lerp(0.02f, 0.16f, dropU), landPos, new Vector3(0f, 0f, 6f), blendSec: 0.05f);
                    enemy?.SampleChoreoPose("stand_hit_2", 0.24f, victimSky + Vector3.up * 0.12f, new Vector3(0f, SkyAltitudeY, -4f), pitchDeg: 20f, sealsRemoved: true, blendSec: 0.05f);
                    if (dropU < 0.65f && !inHitStop && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.045f;
                        dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.22f);
                    }
                }

                float holdU = Mathf.Clamp01(afterVisT / 0.56f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.55f, SkyAltitudeY + 1.28f, CenterZ - 0.25f), new Vector3(4.45f, SkyAltitudeY + 0.75f, CenterZ + 0.15f), holdU));
                fc.LookTarget = dir.Stage(victimSky + Vector3.up * 0.90f);
                fc.Fov = Mathf.Lerp(43.5f, 46.5f, holdU);
                fc.RollDeg = -4.0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonPitchDeg = 2.0f;
                fc.MoonScale = 1.24f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE B (0.56 -> 1.56 s): ICONIC LOW HERO SHOT + SUSPENDED BLOOD SHATTER (CueFinalBlood)
            //   Hard cut as Nanaya touches down on one knee left -> rises upright -> suspended Tohno detonates against the Blood Moon!
            // =========================================================================
            if (afterVisT < 1.56f)
            {
                bool cutNow = lastCutId != 1;
                if (cutNow)
                {
                    lastCutId = 1;
                    dir.TrimActiveFx(0f);
                    // Subtle knee-touch shock ring as Nanaya lands on the mirror floor!
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.42f, new Vector3(0f, 0.06f, -1.25f), FaceRight, 1.25f, NanayaViolet);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.25f), NanayaViolet, 1.15f);
                    dir.PlaySfx2D(SfxTouchDown, 0.42f);
                }

                Vector3 heroGround = new Vector3(0f, 0f, -1.25f);
                Vector3 suspendedEnemy = new Vector3(0f, StageBSuspendedY, 1.35f);
                if (afterVisT < 0.78f)
                    player?.SampleChoreoPose("spell_throw_six", 0.16f, heroGround, new Vector3(0f, 0f, 6f), blendSec: 0.06f);
                else
                    // "You are already cut" — Nanaya rises upright right as suspended Tohno detonates!
                    player?.SampleChoreoPose("stand", (afterVisT - 0.78f) * 0.85f, heroGround, new Vector3(0f, 0f, 6f), wrapLoop: true, blendSec: 0.28f);

                enemy?.SampleChoreoPose(afterVisT < 0.78f ? "stand_hit_2" : "death", afterVisT < 0.78f ? 0.24f : Mathf.Lerp(0.02f, 0.22f, (afterVisT - 0.78f) / 0.78f),
                    suspendedEnemy, new Vector3(0f, StageBSuspendedY, -4f), pitchDeg: 14f, sealsRemoved: true, blendSec: 0.06f);

                if (afterVisT >= 0.78f && execStep < 2)
                {
                    execStep = 2;
                    Vector3 boomW = dir.Stage(suspendedEnemy + Vector3.up * 0.82f);
                    dir.HitStopRemaining = 0.068f;
                    dir.TriggerCrashZoom(-6.5f, 0.24f);
                    // Clean crimson blood detonation (kuriyamaq + 27 + razor sonic ring + sparks, ZERO milky white baozha blob!)
                    dir.SpawnFxWorld(MdxKuriyamaMist, 0.92f, boomW, FaceRight, 0.86f);
                    dir.SpawnFxWorld(MdxBloodBurst27, 0.95f, boomW, FaceRight, 1.05f);
                    dir.SpawnFxWorld(MdxSteelSparks, 0.32f, boomW, FaceRight, 0.92f);
                    dir.SpawnFxWorld(MdxFinalBurst, 0.36f, boomW, FaceRight, 0.34f, CrimsonDanger);
                    dir.SpawnFxWorld(MdxSonicRing, 0.34f, boomW, Quaternion.Euler(0f, 90f, 0f), 1.15f, CrimsonDanger);
                    dir.PlaySfx2D(SfxClaHit2, 1.00f);
                    dir.PlaySfx2D(SfxFinishBurst, 1.00f);
                    dir.TriggerFlash(new Color(0.96f, 0.10f, 0.20f, 0.54f), new Color(0f, 0f, 0f, 0f), 0.24f, MaskDreamFilter);
                    FollowCamera.Shake(3.60f, 0.22f);
                }

                // Wide two-level hero shot: foreground Nanaya (left, Y=0..1.65 m) AND suspended Tohno (upper-right, Y=2.22..3.65 m) BOTH 100% in frame with Blood Moon behind!
                float bU = Mathf.Clamp01((afterVisT - 0.56f) / 1.00f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.70f, 1.05f, -0.20f), new Vector3(5.00f, 1.18f, 0.00f), bU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.78f, 0.18f), new Vector3(0f, 1.72f, 0.18f), bU));
                fc.Fov = Mathf.Lerp(49.5f, 51.5f, bU);
                fc.RollDeg = -3.6f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.SnapImmediate = cutNow;
                fc.MoonPitchDeg = 7.5f;
                fc.MoonScale = 1.24f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // STAGE C (1.56 -> 3.35 s): GRAVITY GROUND SLAM (CueGroundImpact) & VICTORIOUS NANAYA SILHOUETTE!
            // =========================================================================
            {
                Vector3 heroGround = new Vector3(0f, 0f, -1.25f);
                float fallU = Mathf.Clamp01((afterVisT - 1.56f) / 0.30f);
                float enemyY = Mathf.Lerp(StageBSuspendedY, 0f, fallU * fallU);
                Vector3 enemyPos = new Vector3(0f, enemyY, 1.35f);

                player?.SampleChoreoPose("stand", (afterVisT - 0.78f) * 0.85f, heroGround, new Vector3(0f, 0f, 6f), wrapLoop: true, blendSec: 0.25f);
                if (afterVisT < 1.86f)
                    enemy?.SampleChoreoPose("death", Mathf.Lerp(0.22f, 0.36f, fallU), enemyPos, new Vector3(0f, enemyY, -4f), pitchDeg: Mathf.Lerp(14f, 0f, fallU), sealsRemoved: true, blendSec: 0.05f);
                else
                    enemy?.SampleChoreoPose("death", 0.36f + (afterVisT - 1.86f) * 0.55f, enemyPos, new Vector3(0f, 0f, -4f), sealsRemoved: true, blendSec: 0.08f);

                if (afterVisT >= 1.86f && execStep < 3)
                {
                    execStep = 3;
                    Vector3 slamPos = new Vector3(0f, 0f, 1.35f);
                    Vector3 slamW = dir.Stage(slamPos);
                    dir.HitStopRemaining = 0.062f;
                    dir.TriggerCrashZoom(-7.0f, 0.24f);
                    // Crisp floor shockwave + ONE thunderous QY-ClaHit23 ground impact (1-to-1 NanayaG4ComboView, NO duplicate 4.3 s YY-F3!)
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.56f, new Vector3(0f, 0.06f, 1.35f), FaceRight, 2.15f, CrimsonDanger);
                    dir.SpawnFxWorld(MdxSonicRing, 0.34f, slamW + Vector3.up * 0.14f, Quaternion.Euler(90f, 0f, 0f), 1.40f, NanayaViolet);
                    dir.SpawnFxWorld(MdxSteelSparks, 0.32f, slamW + Vector3.up * 0.30f, FaceRight, 0.95f);
                    dir.SpawnFxWorld(MdxKuriyamaMist, 0.82f, slamW + Vector3.up * 0.55f, FaceRight, 0.78f);
                    dir.Arena.TriggerImpactRipple(slamPos, CrimsonDanger, 2.20f);
                    dir.PlaySfx2D(SfxClaHit23, 1.00f);
                    dir.TriggerFlash(
                        resolvedWasPerfect ? new Color(1.00f, 0.94f, 1.00f, 0.65f) : new Color(0.96f, 0.14f, 0.28f, 0.54f),
                        new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                        0.26f);
                    FollowCamera.Shake(4.20f, 0.26f);
                }

                float settleU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - 1.56f) / 0.85f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(5.00f, 1.18f, 0.00f), new Vector3(4.75f, 1.28f, 0.10f), settleU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.72f, 0.18f), new Vector3(0f, 1.16f, 0.10f), settleU));
                fc.Fov = Mathf.Lerp(51.5f, 44.5f, settleU);
                fc.RollDeg = Mathf.Lerp(-3.6f, 0f, settleU);
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = Mathf.Lerp(7.5f, 8.0f, settleU);
                fc.MoonScale = 1.20f;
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
            Vector3 heroGround = new Vector3(0f, 0f, -1.25f);
            Vector3 enemyGround = new Vector3(0f, 0f, 1.35f);

            player?.SetAlpha(1f);
            player?.SampleChoreoPose("stand", (2.40f + t) * 0.85f, heroGround, new Vector3(0f, 0f, 6f), wrapLoop: true, blendSec: 0.22f);
            enemy?.SampleChoreoPose("death", (lastFinisherWasHit ? 0.90f : 0.24f) + t * 0.45f, enemyGround, new Vector3(0f, 0f, -4f), sealsRemoved: true, blendSec: 0.08f);

            if (!outroBurstDone && t >= 0.16f)
            {
                outroBurstDone = true;
                dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.90f, new Vector3(0f, 0.65f, 1.35f), FaceRight, 1.45f);
                dir.SpawnFx(owner, unit, MdxBlackBlink, 0.80f, new Vector3(0f, 0.14f, 1.35f), FaceRight, 1.30f);
            }

            float eAlpha = t < 0.08f ? 1f : 1f - Mathf.Clamp01((t - 0.08f) / 0.78f);
            enemy?.SetAlpha(eAlpha, eAlpha < 0.99f ? TohnoGhostTint : (Color?)null);

            float camU = TohnoQteDirectorView.EaseOutCubic(u);
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.75f, 1.28f, 0.10f), new Vector3(5.25f, 1.36f, 0.05f), camU));
            fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.16f, 0.10f), new Vector3(0f, 1.22f, 0.05f), camU));
            fc.Fov = Mathf.Lerp(44.5f, 47.0f, camU);
            fc.RollDeg = 0f;
            fc.SmoothRate = dir.IsPaused ? 0f : 8f;
            fc.SnapImmediate = !lastFinisherWasHit && phaseChanged;
            fc.MoonPitchDeg = 8.0f;
            fc.MoonScale = 1.18f;
            fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
        }

        static float WarpPreResolveTime(float elapsed, float windowStart) =>
            TohnoQteChoreographyShared.WarpPreResolveTime(elapsed, windowStart);
    }
}
