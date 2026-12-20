using Fbt.Core;
using UnityEngine;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Seamless 12-act, 4-chapter cinema choreography playing FROM NANAYA'S SIDE (<c>qiye1.fbx</c>, LEFT, predatory violet rim)
    /// against ENEMY TOHNO SHIKI (<c>toono_shiki2.fbx</c>, RIGHT, icy-cyan rim) for <see cref="TohnoQteOpponent.EnemyTohno"/>:
    /// <list type="bullet">
    /// <item><b>Ch. 1 Predator Kit Blitz (Acts 1–4, <c>Q→Q→W→E</c>)</b>: Sensaa low dash slash (<c>spell_slam_three</c>),
    /// rebound spinning backhand parry (<c>attack_1</c>), live 3D spinning knife throw (<c>shiki knive.mdx</c>) into grounded
    /// vertical high axe-kick (<c>spell_slam_six</c>), and authentic Kyokushi shadow-blink backstab behind Tohno's spine.</item>
    /// <item><b>Ch. 2 Steel &amp; Mystic Eyes (Acts 5–7, <c>Q→Q→W</c>)</b>: lateral duck-weave under Tohno's flying kick into
    /// rising uppercut (<c>spell_slam_five</c>), tight orbiting reverse-grip dagger flurry (<c>shikindg2.mdx</c>), and unobstructed
    /// close-up portrait of Enemy Tohno removing his glasses (<c>morph</c> + <c>Geoset_5</c> prop + cyan Mystic Eye halo) into his
    /// first awakened Death-Line rush.</item>
    /// <item><b>Ch. 3 G4 Shadow Vanish (Act 8, <c>E</c>)</b>: Nanaya deflects Awakened Tohno's twin Death-Lines and executes the
    /// exact <c>jo_fbt</c> G4 Opener (<c>spell_throw_four</c> backward shadow-ghost slide + alpha dissolve into darkness).</item>
    /// <item><b>Ch. 4 Interactive G4 Climax (Acts 9–12 → OutroWin, <c>E→W→Q→R</c>)</b>: delegated to
    /// <see cref="TohnoQteNanayaG4Finisher"/>.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteTohnoChoreography
    {
        const string SfxVoiceIntro = SfxVoiceAmbush; // 1.23 s — fits 1.25 s Intro cleanly without cutoff!
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxZhanjiSlash1 = "war3mapimported/zhanji-bluex-shu.mdx";

        static readonly Color SlashMagenta = new Color(0.96f, 0.22f, 1.00f, 1f);

        static readonly ChoreoProfile Profile = new ChoreoProfile
        {
            PlayerIsTohno = false,
            SealsOffStartPhase = TohnoQtePhase.Beat7,
            PlayerGhostTint = NanayaGhostTint,
            PlayerGhostGlow = NanayaGhostGlow,
            EnemyGhostTint = TohnoGhostTint,
            EnemyGhostGlow = TohnoGhostGlow,
            DefApproachRate = 1.60f,
            DefGuardBlendSec = 0.09f,
            DefCamPushScale = 0.91f,
            DefPreSmoothRate = 12.5f,
            DefPostSmoothRate = 14f,
            DefRecoilRate = 0.85f,
            OffApproachRate = 1.85f,
            OffSmoothRate = 12.5f,
            OffRecoilRate = 0.85f,
            OffMissHoldOffset = 0.12f,
            OutroFailEnemyClip = "spell_two_alternate",
            OutroFailEnemyStart = 0.42f,
            OutroFailEnemyRate = 0.55f,
        };

        static readonly IntroSpec Intro = new IntroSpec
        {
            EmergeIsPlayer = true,
            WalkZFrom = 2.40f,
            WalkZTo = 1.55f,
            WalkEndT = 0.58f,
            EmergeInitZ = -2.25f,
            EmergeT = 0.14f,
            EmergeAlphaDur = 0.24f,
            EmergeStepFrom = -2.30f,
            EmergeStepTo = -1.52f,
            EmergeClip = "spell_three",
            EmergeClipStart = 0.16f,
            EmergeClipRate = 0.20f,
            EmergeFxRot = FaceRight,
            VoicePath = SfxVoiceIntro,
            VoiceVol = 0.94f,
            OptionalSfxPath = SfxDash,
            OptionalSfxVol = 0.62f,
            RippleScale = 1.30f,
            PullDur = 1.12f,
            CamStart = new Vector3(3.45f, 1.18f, 0.72f),
            CamEnd = new Vector3(3.75f, 1.20f, -0.05f),
            LookStart = new Vector3(0f, 1.12f, 0.22f),
            LookEnd = new Vector3(0f, 1.14f, 0.05f),
            FovStart = 41.0f,
            FovEnd = 43.0f,
            RollStart = -2.6f,
            EmergeGhostTint = NanayaGhostTint,
            RippleColor = NanayaViolet,
        };

        readonly TohnoQteNanayaG4Finisher g4Finisher = new TohnoQteNanayaG4Finisher();
        SharedBeatState beat;

        VfxPlayer.Effect knifeFx;
        Vector3 knifeLocalPos;
        Vector3 knifeDeflectVel;
        bool knifeSpawned;
        bool knifeDeflected;

        bool cue1Done;
        bool cue2Done;
        float flurryTimer;
        int flurryCount;
        bool lastFinisherWasHit;

        bool impactFired { get => beat.ImpactFired; set => beat.ImpactFired = value; }
        bool resolvedWasHit { get => beat.ResolvedWasHit; set => beat.ResolvedWasHit = value; }
        bool resolvedWasPerfect { get => beat.ResolvedWasPerfect; set => beat.ResolvedWasPerfect = value; }
        float afterVisT { get => beat.AfterVisT; set => beat.AfterVisT = value; }
        float ghostTimer { get => beat.GhostTimer; set => beat.GhostTimer = value; }
        Vector3 beatStartPlayerPos { get => beat.BeatStartPlayerPos; set => beat.BeatStartPlayerPos = value; }
        Vector3 beatStartEnemyPos { get => beat.BeatStartEnemyPos; set => beat.BeatStartEnemyPos = value; }
        Vector3 resolvedPlayerPos { get => beat.ResolvedPlayerPos; set => beat.ResolvedPlayerPos = value; }
        Vector3 resolvedEnemyPos { get => beat.ResolvedEnemyPos; set => beat.ResolvedEnemyPos = value; }
        float lastPlayerClipTime { get => beat.LastPlayerClipTime; set => beat.LastPlayerClipTime = value; }
        float lastEnemyClipTime { get => beat.LastEnemyClipTime; set => beat.LastEnemyClipTime = value; }
        float resolvedPlayerClipTime { get => beat.ResolvedPlayerClipTime; set => beat.ResolvedPlayerClipTime = value; }
        float resolvedEnemyClipTime { get => beat.ResolvedEnemyClipTime; set => beat.ResolvedEnemyClipTime = value; }
        bool hasResolvedPose { get => beat.HasResolvedPose; set => beat.HasResolvedPose = value; }

        public void OnPauseChanged(bool paused) => g4Finisher.OnPauseChanged(paused);

        public void StepExtraPoseBlends(float dt) => g4Finisher.StepClonePoseBlends(dt);

        public bool TryGetPrimaryCloneAnchor(out Vector3 localPos, out float alpha) =>
            g4Finisher.TryGetPrimaryCloneAnchor(out localPos, out alpha);

        public void SyncExtraVfxClocks(float scale)
        {
            if (knifeFx != null && knifeFx.IsAlive)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.TimeScale = scale;
            }
            g4Finisher.SyncExtraVfxClocks(scale);
        }

        void ClearKnife(bool destroyImmediate)
        {
            if (knifeFx != null)
            {
                if (knifeFx.IsAlive)
                {
                    if (destroyImmediate) knifeFx.Destroy();
                    else knifeFx.Stop();
                }
                knifeFx = null;
            }
            knifeSpawned = false;
            knifeDeflected = false;
        }

        void SpawnKnife(Vector3 localPos)
        {
            ClearKnife(destroyImmediate: true);
            knifeLocalPos = localPos;
            Vector3 world = TohnoQteArenaView.StageOrigin + localPos;
            knifeFx = VfxPlayer.Play(MdxShikiKnife, world, FaceRight);
            if (knifeFx != null)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.SetUniformScale(1.12f);
            }
            knifeSpawned = true;
        }

        void UpdateKnife(Vector3 localPos, Quaternion rot, float vfxScale)
        {
            knifeLocalPos = localPos;
            if (knifeFx != null && knifeFx.IsAlive)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.TimeScale = vfxScale;
                knifeFx.SetControlPoint(0, TohnoQteArenaView.StageOrigin + localPos, rot);
            }
        }

        public void Reset(bool destroyImmediate)
        {
            ClearKnife(destroyImmediate);
            g4Finisher.Reset(destroyImmediate);
            cue1Done = cue2Done = false;
            impactFired = false;
            resolvedWasHit = resolvedWasPerfect = false;
            afterVisT = 0f;
            ghostTimer = 0f;
            flurryTimer = 0f;
            flurryCount = 0;
            hasResolvedPose = false;
            lastFinisherWasHit = false;
            beatStartPlayerPos = new Vector3(0f, 0f, -2.1f);
            beatStartEnemyPos = new Vector3(0f, 0f, 2.2f);
            resolvedPlayerPos = beatStartPlayerPos;
            resolvedEnemyPos = beatStartEnemyPos;
            lastPlayerClipTime = 0f;
            lastEnemyClipTime = 0f;
            resolvedPlayerClipTime = 0f;
            resolvedEnemyClipTime = 0f;
        }

        public void OnEnterPhase(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQtePhase phase,
            Color branchAccent)
        {
            ClearKnife(destroyImmediate: false);
            cue1Done = cue2Done = false;
            impactFired = false;
            resolvedWasHit = resolvedWasPerfect = false;
            afterVisT = 0f;
            hasResolvedPose = false;
            ghostTimer = 0f;
            flurryTimer = 0.04f;
            flurryCount = 0;

            // Player = Nanaya (LEFT, -Z); Enemy = Tohno (RIGHT, +Z)
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            dir.DecoyActor?.SetAlpha(0f);
            dir.AllowMorphGlassesProp = false;

            beatStartPlayerPos = player != null ? new Vector3(player.LocalPos.x, 0f, Mathf.Clamp(player.LocalPos.z, -2.6f, 2.2f)) : new Vector3(0f, 0f, -1.8f);
            beatStartEnemyPos = enemy != null ? new Vector3(enemy.LocalPos.x, 0f, Mathf.Clamp(enemy.LocalPos.z, -2.0f, 2.6f)) : new Vector3(0f, 0f, 2.0f);

            if (phase < TohnoQtePhase.Beat9)
                g4Finisher.HideClones();

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    g4Finisher.Reset(destroyImmediate: false);
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.GlassesOffActive = false;
                    player?.ResetPoseBlend();
                    enemy?.ResetPoseBlend();
                    player?.SetAlpha(0f);
                    enemy?.SetAlpha(1f);
                    beatStartPlayerPos = new Vector3(0f, 0f, -2.30f);
                    beatStartEnemyPos = new Vector3(0f, 0f, 2.40f);
                    enemy?.SampleChoreoPose("walk", 0f, beatStartEnemyPos, beatStartPlayerPos, wrapLoop: true, sealsRemoved: false, blendSec: 0f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 0.75f);
                    break;

                case TohnoQtePhase.Beat1:
                    // Act 1 [Q · OFF]: Sensaa Low Predator Dash Slash (walk sprint -> spell_slam_three)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.34f, new Vector3(beatStartPlayerPos.x, 0.06f, beatStartPlayerPos.z), FaceRight, 1.12f, NanayaViolet);
                    dir.PlayVoice2D(SfxVoiceQ1, 0.90f);
                    dir.PlaySfx2D(SfxDash, 0.80f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 1.05f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · DEF]: Double-Tap Rebound Spinning Backhand Parry (attack_1)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoW, 0.88f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.72f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [W · OFF]: NanayaW Spinning Knife Throw (shiki knive.mdx) -> Vertical High Axe-Kick (spell_slam_six)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ3, 0.90f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.82f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 1.05f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [E · OFF]: Kyokushi Shadow-Blink Backstab behind Tohno's spine!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ4, 0.90f);
                    dir.PlaySfx2D(SfxDash, 0.84f);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [Q · DEF]: Tohno Flying Side-Kick -> Nanaya Low Weave + Rising Uppercut (spell_slam_five)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoD, 0.90f);
                    dir.PlaySfx2D(SfxDash, 0.78f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.10f);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [Q · OFF]: Close-Quarters Reverse-Grip Dagger Flurry (shikindg2.mdx)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceW, 0.92f);
                    dir.PlaySfx2D(SfxClaHit, 0.82f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 1.15f);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [W · DEF]: ENEMY TOHNO removes his glasses (unobstructed portrait + Geoset_5 prop) -> FIRST Death-Line charge!
                    dir.TrimActiveFx(0f);
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.GlassesOffActive = false;
                    dir.AllowMorphGlassesProp = true;
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    beatStartPlayerPos = new Vector3(0f, 0f, -2.20f);
                    beatStartEnemyPos = new Vector3(0f, 0f, 1.85f);
                    enemy?.SampleChoreoPose("morph", 0.60f, beatStartEnemyPos, beatStartPlayerPos, sealsRemoved: false, allowMorphProp: true, blendSec: 0f);
                    player?.SampleChoreoPose("spell_three", 0.22f, beatStartPlayerPos, beatStartEnemyPos, blendSec: 0.10f);
                    dir.PlayVoice2D(SfxTohnoAwaken, 0.98f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.20f);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [E · DEF]: Deflect Awakened Tohno's Twin Death-Lines -> Vanish backward into G4 Opener (spell_throw_four)!
                    dir.TrimActiveFx(0.05f);
                    dir.GlassesOffActive = true;
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoQ, 0.88f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.76f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.20f);
                    break;

                case TohnoQtePhase.Beat9:
                case TohnoQtePhase.Beat10:
                case TohnoQtePhase.Beat11:
                case TohnoQtePhase.Beat12:
                    dir.GlassesOffActive = true;
                    g4Finisher.OnEnterG4Beat(dir, owner, entryIndex, unit, phase);
                    break;

                case TohnoQtePhase.OutroWin:
                    dir.GlassesOffActive = true;
                    g4Finisher.OnEnterOutroWin(dir, owner, entryIndex, unit, lastFinisherWasHit, branchAccent);
                    break;

                case TohnoQtePhase.OutroFail:
                    g4Finisher.HideClones();
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.GlassesOffActive = true;
                    dir.HitStopRemaining = 0.065f;
                    dir.TriggerCrashZoom(-4.8f, 0.20f);
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    Vector3 failPos = dir.Stage(new Vector3(0f, 1.12f, -0.55f));
                    SpawnTohnoCrescent(dir, failPos, yawDeg: 180f, rollDeg: -80f, scale: 1.80f);
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.54f, failPos, Quaternion.Euler(0f, 0f, -18f), 1.45f);
                    dir.SpawnFxWorld(MdxDeathLineRed, 0.52f, failPos + new Vector3(0f, 0.14f, 0.20f), Quaternion.Euler(0f, 0f, 22f), 1.28f);
                    dir.SpawnFxWorld(MdxBloodSlash, 0.50f, failPos, FaceLeft, 1.35f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.55f), TohnoCyan, 1.85f);
                    dir.PlayVoice2D(SfxTohnoWinVoice, 0.96f);
                    dir.PlaySfx2D(SfxDeathLine, 1.00f);
                    dir.PlaySfx2D(SfxFailFlash, 0.68f);
                    dir.TriggerFlash(new Color(0.24f, 0.92f, 1.00f, 0.55f), new Color(0.05f, 0.12f, 0.20f, 0f), 0.26f);
                    FollowCamera.Shake(3.10f, 0.22f);
                    break;
            }
        }

        public void OnTimingBeatResolved(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQtePhase phase,
            bool isHit,
            bool isPerfect,
            Color branchAccent)
        {
            _ = owner;
            _ = entryIndex;
            _ = unit;
            _ = branchAccent;

            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            resolvedPlayerPos = player != null ? player.LocalPos : new Vector3(0f, 0f, -1.0f);
            resolvedEnemyPos = enemy != null ? enemy.LocalPos : new Vector3(0f, 0f, 1.0f);
            resolvedPlayerClipTime = lastPlayerClipTime;
            resolvedEnemyClipTime = lastEnemyClipTime;
            hasResolvedPose = true;
            resolvedWasHit = isHit;
            resolvedWasPerfect = isPerfect;
            afterVisT = 0f;
            impactFired = false;

            if (phase == TohnoQtePhase.Beat7)
            {
                dir.GlassesOffActive = true;
                dir.AllowMorphGlassesProp = false;
            }
            if (!isHit)
            {
                dir.DecoyActor?.SetAlpha(0f);
                ClearKnife(destroyImmediate: false);
            }
            if (phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat12)
            {
                if (phase == TohnoQtePhase.Beat12)
                    lastFinisherWasHit = isHit;
                g4Finisher.OnG4BeatResolved(phase, isHit, isPerfect);
            }

            // Crisp tactile button-press snap so input feels immediate before physical blade collision (~58 ms later)!
            if (isHit)
            {
                dir.PlaySfx2D(phase == TohnoQtePhase.Beat3 ? SfxDash : SfxQuickWhoosh, 0.66f);
                if (isPerfect)
                    dir.PlaySfx2D(SfxFlash, 0.36f);
            }
            else
            {
                dir.PlaySfx2D(SfxDash, 0.72f);
            }
        }

        public TohnoQteFrameCamera Step(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQteTrial trial,
            float rawDt,
            float actorRateMult,
            bool inHitStop,
            bool phaseChanged,
            Color branchAccent)
        {
            _ = actorRateMult;

            var phase = trial.Phase;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.1f, trial.PhaseDuration);

            if (ghostTimer > 0f && rawDt > 0f && !inHitStop)
                ghostTimer = Mathf.Max(0f, ghostTimer - rawDt);

            if (trial.PromptResolved && rawDt > 0f && !inHitStop)
                afterVisT += rawDt;

            if (phase < TohnoQtePhase.Beat7)
                dir.GlassesOffActive = false;
            else if (phase > TohnoQtePhase.Beat7)
                dir.GlassesOffActive = true;

            var fc = new TohnoQteFrameCamera
            {
                Position = dir.Stage(new Vector3(3.85f, 1.24f, 0.08f)),
                LookTarget = dir.Stage(new Vector3(0f, 1.15f, 0.08f)),
                Fov = 43.5f,
                RollDeg = 0f,
                SmoothRate = dir.IsPaused ? 0f : 11f,
                SnapImmediate = false,
                MoonYawDeg = 0f,
                MoonPitchDeg = 8.4f,
                MoonScale = 1.00f,
                MoonDim = 1.0f,
                VfxTimeScale = 1.0f,
            };

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    StepIntro(dir, owner, unit, t, phaseChanged, ref fc);
                    break;

                case TohnoQtePhase.Beat1:
                    // Act 1 [Q · OFF]: Sensaa Low Predator Sprint (walk) -> Upright Dashing Blade Cleave (spell_slam_three 0.36..0.88 s, zero floating prop!)
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pApproachClip: "walk", pWindowClip: "spell_slam_three", pWinStart: 0.16f, pWinRate: 0.72f,
                        eGuardClip: "spell_three", eGuardStart: 0.18f, eGuardRate: 0.38f,
                        pZWin: 0.22f, pZPreEnd: 0.68f, eZWin: 1.54f, eZPreEnd: 1.64f,
                        hitContactDur: 0.058f, hitStopDur: 0.058f,
                        pHitClip: "spell_slam_three", pHitWind: 0.32f, pHitPeak: 0.56f, pHitEnd: 0.90f,
                        pHitContactZ: 0.74f, pHitEndZ: 0.15f, eHitContactZ: 1.62f, eHitEndZ: 2.18f, eRecoilClip: "stand_hit_1",
                        eMissClip: "spell_three", eMissWind: 0.48f, eMissPeak: 0.70f, eMissEnd: 0.96f,
                        pMissEndZ: -1.35f, eMissEndZ: 1.55f,
                        camOffset: new Vector3(3.35f, 1.12f, -0.35f), lookLeadZ: 0.16f,
                        fov: 41.5f, roll: -2.8f, moonYaw: -2f, moonScale: 1.01f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · DEF]: Low Front-3/4 Rebound — Tohno Deep Thrust (attack @0.93 s) -> Nanaya Spinning Backhand Parry (attack_1 @0.36 s!)
                    StepDefenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pGuardClip: "spell_three", pGuardStart: 0.18f, pGuardRate: 0.28f,
                        eApproachClip: "walk", eStrikeClip: "attack", eStrikeStart: 0.56f, eStrikeRate: 0.85f,
                        pZWin: -1.00f, eZWin: 0.34f, eZPreEnd: -0.02f,
                        hitContactDur: 0.058f, hitStopDur: 0.058f,
                        pHitClip: "attack_1", pHitWind: 0.16f, pHitPeak: 0.36f, pHitEnd: 0.68f,
                        pHitContactZ: -0.66f, pHitEndZ: -1.08f, eHitContactZ: 0.22f, eHitEndZ: 1.68f, eRecoilClip: "stand_hit_1",
                        eMissClip: "attack", eMissWind: 0.64f, eMissPeak: 0.93f, eMissEnd: 1.12f,
                        pMissEndZ: -1.85f, eMissEndZ: 1.35f,
                        camPos: new Vector3(3.05f, 1.08f, -1.25f), camLook: new Vector3(0f, 1.14f, -0.05f),
                        fov: 41.5f, roll: 3.2f, moonYaw: 4f, moonScale: 1.03f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [W · OFF]: Authentic NanayaW Spinning Knife Throw (shiki knive.mdx) -> Vertical High Axe-Kick Guard Shatter (spell_slam_six)!
                    StepBeat3KnifeAndAxeKick(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [E · OFF]: Authentic NanayaE Kyokushi Shadow-Blink Behind Tohno's Back -> Cross-Through Spine Slash!
                    StepBeat4KyokushiBackstab(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [Q · DEF]: Lateral Weave Under Tohno's Flying Kick (zero head clipping!) -> Rising Uppercut Slash (spell_slam_five)!
                    StepBeat5DuckAndUppercut(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [Q · OFF]: Orbiting Close-Quarters NanayaQ2 Reverse-Grip Dagger Flurry (shikindg2.mdx)!
                    StepBeat6DaggerFlurry(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [W · DEF]: Enemy Tohno Removes Glasses (unobstructed portrait + Geoset_5 prop) -> Awakened Death-Line Clash!
                    StepBeat7EnemyMysticEyes(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, phaseChanged, ref fc);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [E · DEF]: Deflect Awakened Tohno's Twin Death-Lines -> EXACT jo_fbt G4 Opener Backward Ghost Vanish!
                    StepBeat8G4VanishOpener(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat9:
                case TohnoQtePhase.Beat10:
                case TohnoQtePhase.Beat11:
                case TohnoQtePhase.Beat12:
                    if (g4Finisher.StepG4Beat(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged,
                        resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc))
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.060f, branchAccent);
                    break;

                case TohnoQtePhase.OutroWin:
                    g4Finisher.StepOutroWin(dir, owner, unit, t, dur, inHitStop, phaseChanged, lastFinisherWasHit, ref fc);
                    break;

                case TohnoQtePhase.OutroFail:
                    StepOutroFail(dir, t, dur, inHitStop, ref fc);
                    break;
            }

            return fc;
        }

        // =========================================================================
        // INTRO, OUTRO FAIL, AND SHARED DEFENSE / OFFENSE ENGINES (Acts 1–2)
        // =========================================================================

        void StepIntro(TohnoQteDirectorView dir, UnitViews owner, Unit unit, float t, bool phaseChanged, ref TohnoQteFrameCamera fc) =>
            TohnoQteChoreographyShared.StepIntro(in Intro, dir, owner, unit, t, phaseChanged, ref cue1Done, ref fc);

        void StepOutroFail(TohnoQteDirectorView dir, float t, float dur, bool inHitStop, ref TohnoQteFrameCamera fc) =>
            TohnoQteChoreographyShared.StepOutroFail(in Profile, dir, t, dur, inHitStop, ref fc);

        void StepDefenseBeat(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc,
            string pGuardClip, float pGuardStart, float pGuardRate,
            string eApproachClip, string eStrikeClip, float eStrikeStart, float eStrikeRate,
            float pZWin, float eZWin, float eZPreEnd,
            float hitContactDur, float hitStopDur,
            string pHitClip, float pHitWind, float pHitPeak, float pHitEnd,
            float pHitContactZ, float pHitEndZ, float eHitContactZ, float eHitEndZ, string eRecoilClip,
            string eMissClip, float eMissWind, float eMissPeak, float eMissEnd,
            float pMissEndZ, float eMissEndZ,
            Vector3 camPos, Vector3 camLook, float fov, float roll, float moonYaw, float moonScale)
        {
            if (TohnoQteChoreographyShared.StepDefenseBeat(
                in Profile, ref beat, dir, owner, entryIndex, trial, inHitStop, ref fc, out var impact,
                pGuardClip, pGuardStart, pGuardRate,
                eApproachClip, eStrikeClip, eStrikeStart, eStrikeRate,
                pZWin, eZWin, eZPreEnd, hitContactDur, hitStopDur,
                pHitClip, pHitWind, pHitPeak, pHitEnd,
                pHitContactZ, pHitEndZ, eHitContactZ, eHitEndZ, eRecoilClip,
                eMissClip, eMissWind, eMissPeak, eMissEnd, pMissEndZ, eMissEndZ,
                camPos, camLook, fov, roll, moonYaw, moonScale))
            {
                FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, impact.IsHit, impact.IsPerfect, impact.HitStopDur, branchAccent);
            }
        }

        void StepOffenseBeat(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc,
            string pApproachClip, string pWindowClip, float pWinStart, float pWinRate,
            string eGuardClip, float eGuardStart, float eGuardRate,
            float pZWin, float pZPreEnd, float eZWin, float eZPreEnd,
            float hitContactDur, float hitStopDur,
            string pHitClip, float pHitWind, float pHitPeak, float pHitEnd,
            float pHitContactZ, float pHitEndZ, float eHitContactZ, float eHitEndZ, string eRecoilClip,
            string eMissClip, float eMissWind, float eMissPeak, float eMissEnd,
            float pMissEndZ, float eMissEndZ,
            Vector3 camOffset, float lookLeadZ, float fov, float roll, float moonYaw, float moonScale)
        {
            if (TohnoQteChoreographyShared.StepOffenseBeat(
                in Profile, ref beat, dir, owner, entryIndex, trial, inHitStop, ref fc, out var impact,
                pApproachClip, pWindowClip, pWinStart, pWinRate,
                eGuardClip, eGuardStart, eGuardRate,
                pZWin, pZPreEnd, eZWin, eZPreEnd, hitContactDur, hitStopDur,
                pHitClip, pHitWind, pHitPeak, pHitEnd,
                pHitContactZ, pHitEndZ, eHitContactZ, eHitEndZ, eRecoilClip,
                eMissClip, eMissWind, eMissPeak, eMissEnd, pMissEndZ, eMissEndZ,
                camOffset, lookLeadZ, fov, roll, moonYaw, moonScale))
            {
                FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, impact.IsHit, impact.IsPerfect, impact.HitStopDur, branchAccent);
            }
        }

        // =========================================================================
        // BESPOKE NANAYA KIT ACTS (Act 3 Knife+AxeKick, Act 4 Kyokushi Backstab,
        //   Act 5 Duck+Uppercut, Act 6 Dagger Flurry, Act 7 Mystic Eyes, Act 8 G4 Vanish)
        // =========================================================================

        void StepBeat3KnifeAndAxeKick(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 3 [W · OFF]: Nanaya whips a spinning shiki knive.mdx dagger (0.08 -> 0.24 s) that Tohno deflects skyward,
            //   while Nanaya sprints right behind his own thrown knife and chambers a grounded vertical high axe-kick (spell_slam_six)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (knifeDeflected && knifeFx != null)
            {
                if (t > 0.62f || (trial.PromptResolved && afterVisT > 0.22f))
                {
                    ClearKnife(destroyImmediate: false);
                }
                else
                {
                    if (rawDt > 0f && !inHitStop)
                        knifeLocalPos += knifeDeflectVel * rawDt;
                    UpdateKnife(knifeLocalPos, Quaternion.Euler(t * 2100f, 38f, 65f), inHitStop ? 0.04f : 1.0f);
                }
            }

            float pz, ez;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                float vfxScale = inBT ? BulletTimeScale : 1.0f;
                ez = Mathf.Lerp(beatStartEnemyPos.z, 1.54f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.24f)));

                if (t < 0.14f)
                {
                    float wU = t / 0.14f;
                    pz = Mathf.Lerp(beatStartPlayerPos.z, -0.95f, wU);
                    player?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.24f, 0.62f, wU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);
                    enemy?.SampleChoreoPose("spell_channel_four", 0.24f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.08f);
                }
                else if (!inBT)
                {
                    if (!knifeSpawned && !knifeDeflected)
                    {
                        Vector3 release = new Vector3(0f, 1.28f, -0.62f);
                        SpawnKnife(release);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.15f, dir.Stage(release), FaceRight, 0.36f, NanayaViolet);
                        dir.PlaySfx2D(SfxQuickWhoosh, 0.92f);
                    }

                    float sprintU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01((t - 0.14f) / Mathf.Max(0.06f, beatSpec.WindowStart - 0.14f)));
                    pz = Mathf.Lerp(-0.95f, 0.44f, sprintU);

                    if (!knifeDeflected)
                    {
                        float kU = Mathf.Clamp01((t - 0.14f) / 0.13f);
                        Vector3 kPos = Vector3.Lerp(new Vector3(0f, 1.28f, -0.62f), new Vector3(0f, 1.18f, ez - 0.36f), kU);
                        UpdateKnife(kPos, Quaternion.Euler(t * 1800f, 0f, 0f), 1.0f);
                        if (kU >= 0.99f)
                        {
                            knifeDeflected = true;
                            knifeDeflectVel = new Vector3(-1.4f, 6.8f, -2.6f);
                            Vector3 clangW = dir.Stage(kPos);
                            dir.SpawnFxWorld(MdxRazorFlash, 0.16f, clangW, FaceRight, 0.44f, SteelSilver);
                            SpawnFlashBar(dir, owner, unit, kPos, yawDeg: 90f, rollDeg: 34f, scale: 0.72f, TohnoCyan);
                            dir.PlaySfx2D(SfxClaHit21, 0.86f);
                        }
                    }

                    player?.SampleChoreoPose("walk", (t - 0.14f) * 2.2f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), wrapLoop: true, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("spell_three", knifeDeflected ? 0.70f : Mathf.Lerp(0.38f, 0.68f, sprintU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);

                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.065f;
                        dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.20f);
                    }
                }
                else
                {
                    // Bullet-Time [W]: Grounded vertical high axe-kick chambered (spell_slam_six 0.05..0.15 s — ZERO horizontal splits!)
                    float btU = Mathf.Clamp01((t - beatSpec.WindowStart) / Mathf.Max(0.05f, beatSpec.WindowEnd - beatSpec.WindowStart));
                    pz = Mathf.Lerp(0.56f, 0.84f, btU);
                    ez = Mathf.Lerp(1.52f, 1.50f, btU);
                    lastPlayerClipTime = Mathf.Lerp(0.05f, 0.15f, btU);
                    lastEnemyClipTime = Mathf.Lerp(0.18f, 0.28f, btU);
                    player?.SampleChoreoPose("spell_slam_six", lastPlayerClipTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);
                    // Upright high forearm-blade guard (spell_one_alternate 0.18..0.28 s) so Nanaya's high kick smashes directly into Tohno's high guard!
                    enemy?.SampleChoreoPose("spell_one_alternate", lastEnemyClipTime, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.08f);
                }

                float camPush = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / Mathf.Max(0.15f, beatSpec.WindowStart + 0.18f)));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.85f, 1.24f, 0.15f), new Vector3(3.05f, 0.96f, 0.62f), camPush));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.18f, 0.25f), new Vector3(0f, 1.24f, 1.12f), camPush));
                fc.Fov = Mathf.Lerp(43.5f, 41.5f, camPush) - dir.BulletTimeBlend * 2.8f;
                fc.RollDeg = Mathf.Lerp(-1.2f, 3.6f, camPush);
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonYawDeg = -3f;
                fc.MoonScale = 1.04f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.32f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = vfxScale;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.062f;
                float followSpan = Mathf.Max(0.22f, beatSpec.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, 0.62f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 1.58f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        pz = Mathf.Lerp(pStart.z, 0.94f, sU);
                        ez = Mathf.Lerp(eStart.z, 1.48f, sU);
                        // True vertical axe-kick peak of spell_slam_six (0.15 -> 0.24 s, boot connecting squarely into Tohno's upright high guard!)
                        player?.SampleChoreoPose("spell_slam_six", Mathf.Lerp(0.15f, 0.24f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_one_alternate", 0.28f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        pz = Mathf.Lerp(0.94f, 0.32f, fU);
                        ez = Mathf.Lerp(1.48f, 2.24f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_slam_six", 0.24f, new Vector3(0f, 0f, 0.94f), new Vector3(0f, 0f, 1.48f), blendSec: 0f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f, new Vector3(0f, 0f, 1.48f), new Vector3(0f, 0f, 0.94f), sealsRemoved: false, blendSec: 0.02f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_slam_six", 0.24f, new Vector3(0f, 0f, 0.94f), new Vector3(0f, 0f, 1.48f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.05f, new Vector3(0f, 0f, 1.48f), new Vector3(0f, 0f, 0.94f), sealsRemoved: false, blendSec: 0.03f);
                        }
                        else
                        {
                            player?.SampleChoreoPose(fU < 0.35f ? "spell_slam_six" : "spell_three", fU < 0.35f ? Mathf.Lerp(0.24f, 0.32f, fU / 0.35f) : 0.20f,
                                new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.10f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.06f + (afterVisT - contactDur) * 0.90f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                        }
                    }
                    fc.Position = dir.Stage(new Vector3(3.20f, 1.06f, 0.80f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.24f, 1.22f));
                    fc.Fov = 42.5f;
                    fc.RollDeg = 2.4f;
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    pz = Mathf.Lerp(pStart.z, -1.25f, fU);
                    ez = Mathf.Lerp(eStart.z, 1.45f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("attack_1", Mathf.Lerp(0.18f, 0.56f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                    fc.Position = dir.Stage(new Vector3(3.55f, 1.16f, 0.20f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.14f, 0.35f));
                    fc.Fov = 43.5f;
                    fc.RollDeg = -2.5f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonYawDeg = -2f;
                fc.MoonScale = 1.04f;
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }
        }

        void StepBeat4KyokushiBackstab(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 4 [E · OFF]: Authentic NanayaE Kyokushi! Nanaya sprints forward, leaves a purple phantom decoy in front of
            //   Tohno's counter-swing, blackblinks BEHIND Tohno's exposed back (+Z right side), and slices cross-through back to -Z!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            var decoy = dir.DecoyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                float visT = WarpPreResolveTime(t, beatSpec.WindowStart);
                float ez = Mathf.Lerp(beatStartEnemyPos.z, 1.35f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.24f)));

                if (t < 0.20f)
                {
                    float u = t / 0.20f;
                    float pz = Mathf.Lerp(beatStartPlayerPos.z, 0.48f, u);
                    player?.SetAlpha(1f - u * 0.80f, NanayaGhostTint);
                    player?.SampleChoreoPose("walk", t * 2.1f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), wrapLoop: true, blendSec: 0.08f);
                    enemy?.SampleChoreoPose("spell_three", Mathf.Lerp(0.24f, 0.54f, u), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -1.5f), sealsRemoved: false, blendSec: 0.08f);
                    decoy?.SetAlpha(0f);
                }
                else
                {
                    if (!cue1Done)
                    {
                        cue1Done = true;
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.48f, new Vector3(0f, 0.65f, 0.52f), FaceRight, 1.15f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.46f, new Vector3(0f, 0.14f, ez + 1.25f), FaceLeft, 1.28f);
                        dir.PlaySfx2D(SfxDash, 0.92f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, ez + 1.25f), NanayaViolet, 1.25f);
                    }

                    float ambSpan = Mathf.Max(0.10f, WarpPreResolveTime(beatSpec.WindowEnd, beatSpec.WindowStart) - 0.20f);
                    float ambU = Mathf.Clamp01((visT - 0.20f) / ambSpan);
                    float pz = Mathf.Lerp(ez + 1.25f, ez + 0.76f, ambU);
                    float decoyAlpha = Mathf.Clamp01(0.58f * (1f - ambU * 1.20f));

                    // Wide 3-silhouette read: fading decoy on left, Tohno committed to swinging left, Real Nanaya coiled right behind Tohno's spine!
                    player?.SetAlpha(1f);
                    player?.SampleChoreoPose("spell_slam_four", Mathf.Lerp(0.04f, 0.18f, ambU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);
                    enemy?.SampleChoreoPose("spell_three", Mathf.Lerp(0.58f, 0.76f, ambU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -1.5f), sealsRemoved: false, blendSec: 0.08f);

                    decoy?.SetAlpha(decoyAlpha, NanayaGhostTint);
                    if (decoyAlpha > 0.02f)
                        decoy?.SampleChoreoPose("walk", 0.35f + ambU * 0.30f, new Vector3(0f, 0f, Mathf.Lerp(0.52f, 0.74f, ambU)), new Vector3(0f, 0f, ez), wrapLoop: true, blendSec: 0.06f);

                    fc.HasPromptWorld = true;
                    fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (ez + pz) * 0.5f));
                }

                float camU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.12f) / 0.34f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.45f, 1.14f, 0.85f), new Vector3(3.85f, 1.22f, 1.48f), camU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.16f, 1.10f), new Vector3(0f, 1.16f, 1.45f), camU));
                fc.Fov = 43.5f - dir.BulletTimeBlend * 2.8f;
                fc.RollDeg = Mathf.Lerp(1.6f, -3.4f, camU);
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonYawDeg = 4f;
                fc.MoonScale = 1.05f;
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                decoy?.SetAlpha(0f);
                const float contactDur = 0.056f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.24f, beatSpec.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, 2.10f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 1.35f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, eStart.z + 0.52f, sU);
                        player?.SampleChoreoPose("spell_slam_four", Mathf.Lerp(0.18f, 0.32f, sU), new Vector3(0.16f, 0f, pz), new Vector3(0f, 0f, eStart.z - 1f), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_three", 0.76f, new Vector3(0f, 0f, eStart.z), new Vector3(0f, 0f, -1.5f), sealsRemoved: false, blendSec: 0.04f);
                    }
                    else
                    {
                        // Lightning cross-through slash! Nanaya slices RIGHT PAST Tohno from +Z back to his natural -Z left flank!
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float pz = Mathf.Lerp(eStart.z + 0.52f, -0.78f, fU);
                        float px = Mathf.Sin(Mathf.Clamp01(fU * 1.4f) * Mathf.PI) * 0.24f;
                        float ez = Mathf.Lerp(eStart.z, 1.72f, fU);

                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_slam_four", 0.32f, new Vector3(0.18f, 0f, eStart.z + 0.46f), new Vector3(0f, 0f, -2f), blendSec: 0f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0f, 0f, eStart.z), new Vector3(0f, 0f, -2f), sealsRemoved: false, blendSec: 0.02f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_slam_four", 0.34f, new Vector3(0.18f, 0f, eStart.z + 0.32f), new Vector3(0f, 0f, -2f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f, new Vector3(0f, 0f, eStart.z), new Vector3(0f, 0f, -2f), sealsRemoved: false, blendSec: 0.02f);
                        }
                        else
                        {
                            string pClip = fU < 0.55f ? "spell_two" : "spell_three";
                            float pTime = fU < 0.55f ? fU * 0.35f : 0.20f;
                            Vector3 pLook = fU < 0.62f ? new Vector3(0f, 0f, -3f) : new Vector3(0f, 0f, ez);
                            player?.SampleChoreoPose(pClip, pTime, new Vector3(px, 0f, pz), pLook, wrapLoop: pClip == "spell_two", blendSec: 0.08f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.05f + (afterVisT - contactDur) * 0.90f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.08f);
                            if (fU < 0.55f && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.055f;
                                dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.22f);
                            }
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    float pz = Mathf.Lerp(0.15f, -1.35f, fU);
                    float ez = Mathf.Lerp(eStart.z, 1.55f, fU);
                    player?.SetAlpha(1f);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("spell_four", Mathf.Lerp(0.22f, 0.48f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }

                float panU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / 0.42f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.75f, 1.20f, 1.45f), new Vector3(3.65f, 1.16f, 0.45f), panU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.16f, 1.40f), new Vector3(0f, 1.14f, 0.45f), panU));
                fc.Fov = 43.0f;
                fc.RollDeg = Mathf.Lerp(-3.2f, -1.2f, panU);
                fc.SmoothRate = dir.IsPaused ? 0f : 13f;
                fc.MoonYawDeg = 2f;
                fc.MoonScale = 1.05f;
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }
        }

        void StepBeat5DuckAndUppercut(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 5 [Q · DEF]: Tohno launches a flying kick (spell_channel_five) -> Nanaya ducks & weaves laterally (x = -0.26 m
            //   so Tohno's boot passes cleanly behind Nanaya without head-clipping!) -> explosive rising uppercut (spell_slam_five)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                float visT = WarpPreResolveTime(t, beatSpec.WindowStart);
                float maxVis = WarpPreResolveTime(beatSpec.WindowEnd, beatSpec.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                float pz = Mathf.Lerp(beatStartPlayerPos.z, -0.92f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.24f)));
                float px = Mathf.Lerp(0f, -0.26f, u); // Clean lateral weave toward camera!
                float ez = Mathf.Lerp(beatStartEnemyPos.z, -0.02f, u);

                if (!inBT)
                {
                    enemy?.SampleChoreoPose("walk", visT * 1.95f, new Vector3(0.08f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: false, blendSec: 0.08f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.075f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.38f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beatSpec.WindowStart) / Mathf.Max(0.05f, beatSpec.WindowEnd - beatSpec.WindowStart));
                    enemy?.SampleChoreoPose("spell_channel_five", Mathf.Lerp(0.08f, 0.24f, btU), new Vector3(0.10f, 0f, ez), new Vector3(0f, 0f, pz - 0.5f), sealsRemoved: false, blendSec: 0.08f);
                }

                // Deep predator crouch under the kick ready to spring upward!
                player?.SampleChoreoPose("spell_slam_one", 0.08f + visT * 0.24f, new Vector3(px, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.09f);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.45f, 1.06f, -0.25f), new Vector3(3.20f, 0.98f, -0.45f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.12f, -0.30f));
                fc.Fov = 42.5f - dir.BulletTimeBlend * 2.8f;
                fc.RollDeg = -3.0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonYawDeg = -3f;
                fc.MoonScale = 1.06f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.18f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beatSpec.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(-0.24f, 0f, -0.92f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0.10f, 0f, 0.04f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, -0.58f, sU);
                        float px = Mathf.Lerp(pStart.x, -0.14f, sU);
                        float ez = Mathf.Lerp(eStart.z, 0.24f, sU);
                        // Explosive low-to-high rising slash (spell_slam_five 0.16 -> 0.40 s)!
                        player?.SampleChoreoPose("spell_slam_five", Mathf.Lerp(0.16f, 0.40f, sU), new Vector3(px, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_channel_five", 0.26f, new Vector3(0.10f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float pz = Mathf.Lerp(-0.58f, -0.78f, fU);
                        float px = Mathf.Lerp(-0.14f, 0f, fU);
                        float ez = Mathf.Lerp(0.24f, 1.58f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_slam_five", 0.40f, new Vector3(-0.14f, 0f, -0.58f), new Vector3(0f, 0f, 0.24f), blendSec: 0f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0.08f, 0f, 0.24f), new Vector3(0f, 0f, -0.58f), sealsRemoved: false, blendSec: 0.02f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_slam_five", 0.40f, new Vector3(-0.14f, 0f, -0.58f), new Vector3(0f, 0f, 0.24f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0.08f, 0f, 0.24f), new Vector3(0f, 0f, -0.58f), sealsRemoved: false, blendSec: 0.02f);
                        }
                        else
                        {
                            player?.SampleChoreoPose("spell_slam_five", Mathf.Lerp(0.40f, 0.66f, fU), new Vector3(px, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 0.88f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    float pz = Mathf.Lerp(pStart.z, -1.80f, fU);
                    float ez = Mathf.Lerp(eStart.z, 1.25f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("spell_channel_five", Mathf.Lerp(0.24f, 0.62f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }

                fc.Position = dir.Stage(new Vector3(3.35f, 1.10f, -0.15f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.16f, -0.05f));
                fc.Fov = 42.5f;
                fc.RollDeg = -1.6f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonYawDeg = -2f;
                fc.MoonScale = 1.06f;
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }
        }

        void StepBeat6DaggerFlurry(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 6 [Q · OFF]: Close-Quarters NanayaQ2 Reverse-Grip Dagger Flurry on a smooth +X 3/4 orbital sweep (118° -> 60°),
            //   trading rapid shikindg2/shikindg blade-blur arcs chest-to-chest before shattering Tohno's guard (spell_three @0.70 s)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.2f, trial.PhaseDuration);

            float orbitAngle = Mathf.Lerp(118f, 60f, Mathf.Clamp01(t / (dur * 0.86f)));
            float rad = orbitAngle * Mathf.Deg2Rad;
            Vector3 orbitPos = new Vector3(Mathf.Sin(rad) * 3.40f, 1.40f, 0.44f + Mathf.Cos(rad) * 3.40f);

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                float visT = WarpPreResolveTime(t, beatSpec.WindowStart);
                float closeU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.08f, beatSpec.WindowStart)));
                float pz = Mathf.Lerp(beatStartPlayerPos.z, 0.02f, closeU);
                float ez = Mathf.Lerp(beatStartEnemyPos.z, 0.94f, closeU);

                // Rapid reverse-grip dagger blitz facing Tohno chest-to-chest!
                bool altSwing = (flurryCount % 2) == 1;
                string flurryClip = inBT ? "spell_three" : (altSwing ? "spell_slam_four" : "attack_1");
                float flurryTime = inBT
                    ? Mathf.Lerp(0.24f, 0.46f, (t - beatSpec.WindowStart) / Mathf.Max(0.08f, beatSpec.WindowEnd - beatSpec.WindowStart))
                    : (altSwing ? Mathf.Repeat(visT * 2.2f, 0.44f) : 0.14f + Mathf.Repeat(visT * 2.0f, 0.48f));

                player?.SampleChoreoPose(flurryClip, flurryTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.07f);
                enemy?.SampleChoreoPose("spell_one_alternate", 0.16f + visT * 1.30f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.09f);

                if (rawDt > 0f && !inHitStop)
                {
                    flurryTimer -= rawDt * (inBT ? BulletTimeScale : 1f);
                    if (flurryTimer <= 0f)
                    {
                        flurryTimer = 0.090f;
                        flurryCount++;
                        Vector3 clashW = dir.Stage(new Vector3(0f, 1.14f + (flurryCount % 2 == 0 ? 0.12f : -0.08f), (pz + ez) * 0.5f));
                        dir.SpawnFxWorld(MdxRazorFlash, 0.14f, clashW, FaceRight, 0.42f, flurryCount % 2 == 0 ? NanayaViolet : SteelSilver);
                        dir.SpawnFxWorld(flurryCount % 2 == 0 ? MdxFlurryNanaya : MdxFlurryTohno, 0.22f, clashW,
                            Quaternion.Euler(0f, flurryCount % 2 == 0 ? 0f : 180f, flurryCount % 2 == 0 ? 24f : -22f), 0.90f);
                        dir.PlaySfx2D(flurryCount % 2 == 0 ? SfxClaHit21 : SfxClaHit22, 0.68f);
                    }
                }

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.24f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beatSpec.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, 0.02f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 0.94f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, 0.12f, sU);
                        float ez = Mathf.Lerp(eStart.z, 0.98f, sU);
                        player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.46f, 0.70f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_three", 0.34f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float pz = Mathf.Lerp(0.12f, -0.68f, fU);
                        float ez = Mathf.Lerp(0.98f, 1.85f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_three", 0.70f, new Vector3(0f, 0f, 0.12f), new Vector3(0f, 0f, 0.98f), blendSec: 0f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0f, 0f, 0.98f), new Vector3(0f, 0f, 0.12f), sealsRemoved: false, blendSec: 0.02f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_three", 0.70f, new Vector3(0f, 0f, 0.12f), new Vector3(0f, 0f, 0.98f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0f, 0f, 0.98f), new Vector3(0f, 0f, 0.12f), sealsRemoved: false, blendSec: 0.02f);
                        }
                        else
                        {
                            player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.70f, 1.02f, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 0.90f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    float pz = Mathf.Lerp(pStart.z, -1.50f, fU);
                    float ez = Mathf.Lerp(eStart.z, 1.55f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("attack_1", Mathf.Lerp(0.20f, 0.62f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }

            fc.Position = dir.Stage(orbitPos);
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.48f));
            fc.Fov = 39.5f - dir.BulletTimeBlend * 2.8f;
            fc.RollDeg = 2.8f;
            fc.SmoothRate = dir.IsPaused ? 0f : 11f;
            fc.MoonScale = 1.06f;
        }

        void StepBeat7EnemyMysticEyes(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, bool phaseChanged, ref TohnoQteFrameCamera fc)
        {
            // Act 7 [W · DEF]: Reverse Mirror Portrait! ENEMY TOHNO removes his glasses (morph 0.60 -> 1.06 s so Geoset_5 glasses
            //   stay visibly in his hand right through the Mystic Eye halo reveal!), then rushes in upright attack_alternate
            //   while Nanaya clashes head-on with spell_slam_three!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            // Exact frame (t = 0.28 s -> morphT = 0.82 s) when Tohno pulls the glasses off his eyes!
            if (!cue1Done && t >= 0.26f)
            {
                cue1Done = true;
                dir.GlassesOffActive = true;
                Vector3 camPortrait = new Vector3(0.74f, 1.50f, 0.42f);
                Vector3 headRef = new Vector3(0f, 1.58f, 1.85f);
                Vector3 behindDir = (headRef - camPortrait).normalized;
                Vector3 irisPos = headRef + behindDir * 2.15f;
                Quaternion irisFaceCam = Quaternion.FromToRotation(Vector3.up, -behindDir);
                dir.SpawnFx(owner, unit, MdxMysticEyeIris, 0.62f, irisPos, irisFaceCam, 0.96f);
                dir.SpawnFxWorld(MdxRazorFlash, 0.22f, dir.Stage(headRef + new Vector3(0.06f, 0.02f, -0.10f)), FaceLeft, 0.28f, TohnoCyan);
                dir.SpawnFx(owner, unit, MdxGroundRing, 0.48f, new Vector3(0f, 0.06f, 1.85f), FaceLeft, 1.38f, TohnoCyan);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.85f), TohnoCyan, 1.90f);
                dir.PlaySfx2D(SfxFlash, 1.00f);
                dir.TriggerFlash(new Color(0.24f, 0.94f, 1.00f, 0.38f), new Color(0.24f, 0.94f, 1.00f, 0f), 0.18f);
                FollowCamera.Shake(1.65f, 0.13f);
            }

            if (!cue2Done && t >= 0.80f)
            {
                cue2Done = true;
                dir.AllowMorphGlassesProp = false;
                dir.PlaySfx2D(SfxDash, 0.78f);
            }

            float pz = -2.05f;
            float ez = 1.85f;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                if (t < 0.80f)
                {
                    // Calibrated 0.60 -> 1.06 s morph window across 0.00..0.64 s so Geoset_5 glasses stay visible in Tohno's hand!
                    if (t < 0.64f)
                    {
                        float morphT = Mathf.Lerp(0.60f, 1.06f, t / 0.64f);
                        enemy?.SampleChoreoPose("morph", morphT, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: dir.GlassesOffActive, allowMorphProp: true, blendSec: 0f);
                    }
                    else
                    {
                        enemy?.SampleChoreoPose("stand_alternate", 0.18f + (t - 0.64f) * 0.75f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: true, blendSec: 0.14f);
                    }
                    player?.SampleChoreoPose("spell_three", 0.20f + t * 0.12f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.10f);
                    fc.VfxTimeScale = 1.0f;
                }
                else
                {
                    float chargeT = t - 0.80f;
                    float preBtSpan = Mathf.Max(0.05f, beatSpec.WindowStart - 0.80f);
                    float chargeVis = chargeT <= preBtSpan ? chargeT : preBtSpan + (chargeT - preBtSpan) * BulletTimeScale;
                    float maxVis = preBtSpan + Mathf.Max(0.05f, beatSpec.WindowEnd - beatSpec.WindowStart) * BulletTimeScale;
                    float chargeU = Mathf.Clamp01(chargeVis / Mathf.Max(0.08f, maxVis));

                    pz = Mathf.Lerp(-2.05f, -0.92f, chargeU * 0.70f);
                    ez = Mathf.Lerp(1.85f, 0.02f, chargeU);
                    // Upright glasses-off sprint (walk_alternate) -> upright Mystic Eyes slash (attack_alternate, ZERO belly-flop!)
                    enemy?.SampleChoreoPose(inBT ? "attack_alternate" : "walk_alternate",
                        inBT ? Mathf.Lerp(0.14f, 0.34f, (t - beatSpec.WindowStart) / Mathf.Max(0.08f, beatSpec.WindowEnd - beatSpec.WindowStart)) : chargeVis * 2.2f,
                        new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: !inBT, sealsRemoved: true, blendSec: 0.08f);
                    player?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.18f, 0.36f, chargeU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);

                    fc.HasPromptWorld = true;
                    fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                    if (!inBT && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.068f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.44f, 0.22f);
                    }
                    fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
                }
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.064f;
                float followSpan = Mathf.Max(0.24f, beatSpec.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, -1.25f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 0.05f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        pz = Mathf.Lerp(pStart.z, -0.68f, sU);
                        ez = Mathf.Lerp(eStart.z, 0.22f, sU);
                        player?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.36f, 0.58f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("attack_alternate", Mathf.Lerp(0.26f, 0.42f, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        pz = Mathf.Lerp(-0.68f, -1.12f, fU);
                        ez = Mathf.Lerp(0.22f, 1.80f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_slam_three", 0.58f, new Vector3(0f, 0f, -0.68f), new Vector3(0f, 0f, 0.22f), blendSec: 0f);
                            enemy?.SampleChoreoPose("attack_alternate", 0.42f, new Vector3(0f, 0f, 0.22f), new Vector3(0f, 0f, -0.68f), sealsRemoved: true, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_slam_three", 0.58f, new Vector3(0f, 0f, -0.68f), new Vector3(0f, 0f, 0.22f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.03f, new Vector3(0f, 0f, 0.22f), new Vector3(0f, 0f, -0.68f), sealsRemoved: true, blendSec: 0.03f);
                        }
                        else
                        {
                            player?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.58f, 0.88f, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 0.88f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    pz = Mathf.Lerp(pStart.z, -2.05f, fU);
                    ez = Mathf.Lerp(eStart.z, 1.35f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("attack_alternate", Mathf.Lerp(0.36f, 0.78f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }

            if (t < 0.80f)
            {
                float pU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.76f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.82f, 1.50f, 0.34f), new Vector3(0.70f, 1.50f, 0.50f), pU));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.55f, 1.85f));
                fc.Fov = Mathf.Lerp(35.5f, 32.0f, pU);
                fc.RollDeg = 1.6f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonDim = 0.0f;
            }
            else
            {
                float pullU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.80f) / 0.26f));
                Vector3 chasePos = new Vector3(3.35f, 1.18f, (pz + ez) * 0.5f - 0.35f);
                Vector3 chaseLook = new Vector3(0f, 1.16f, (pz + ez) * 0.5f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.70f, 1.50f, 0.50f), chasePos, pullU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.55f, 1.85f), chaseLook, pullU));
                fc.Fov = Mathf.Lerp(32.0f, 43.0f - dir.BulletTimeBlend * 2.8f, pullU);
                fc.RollDeg = Mathf.Lerp(1.6f, -3.2f, pullU);
                fc.SmoothRate = dir.IsPaused ? 0f : 14f;
                fc.SnapImmediate = false;
                fc.MoonYawDeg = -3f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.08f;
                fc.MoonDim = pullU;
            }
        }

        void StepBeat8G4VanishOpener(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 8 [E · DEF]: Awakened Tohno rushes in walk_alternate -> spell_one_alternate (@1.84 s) twin Death-Line cleave ->
            //   Nanaya deflects with spell_three (@0.70 s) and executes the EXACT jo_fbt G4 Opener (spell_throw_four backward
            //   ghost-slide + alpha dissolve 1 -> 0 into the dark void, launching Interactive G4 Acts 9–12!).
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beatSpec);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beatSpec.WindowStart;
                float visT = WarpPreResolveTime(t, beatSpec.WindowStart);
                float pz, ez;

                if (!inBT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beatSpec.WindowStart)));
                    pz = Mathf.Lerp(beatStartPlayerPos.z, -0.92f, u);
                    ez = Mathf.Lerp(beatStartEnemyPos.z, 0.42f, u);
                    enemy?.SampleChoreoPose("walk_alternate", visT * 2.0f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: true, blendSec: 0.08f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.070f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.42f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beatSpec.WindowStart) / Mathf.Max(0.05f, beatSpec.WindowEnd - beatSpec.WindowStart));
                    pz = Mathf.Lerp(-0.92f, -0.80f, btU);
                    ez = Mathf.Lerp(0.42f, 0.04f, btU);
                    enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.38f, 1.68f, btU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                }

                player?.SampleChoreoPose("spell_three", 0.28f + visT * 0.26f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.09f);

                fc.Position = dir.Stage(new Vector3(3.35f, 1.18f, -0.22f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.16f, -0.15f));
                fc.Fov = 42.0f - dir.BulletTimeBlend * 2.8f;
                fc.RollDeg = -3.4f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonYawDeg = -2f;
                fc.MoonScale = 1.10f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.056f;
                const float hitStopDur = 0.064f;
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, -0.80f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 0.04f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, -0.66f, sU);
                        float ez = Mathf.Lerp(eStart.z, 0.20f, sU);
                        player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.46f, 0.70f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.68f, 1.84f, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.04f);
                        fc.Position = dir.Stage(new Vector3(3.25f, 1.16f, -0.20f));
                        fc.LookTarget = dir.Stage(new Vector3(0f, 1.16f, -0.15f));
                        fc.Fov = 41.0f;
                        fc.RollDeg = -2.2f;
                    }
                    else
                    {
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_three", 0.70f, new Vector3(0f, 0f, -0.66f), new Vector3(0f, 0f, 0.20f), blendSec: 0f);
                            enemy?.SampleChoreoPose("spell_one_alternate", 1.84f, new Vector3(0f, 0f, 0.20f), new Vector3(0f, 0f, -0.66f), sealsRemoved: true, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }

                        // Authentic jo_fbt G4 Opener: spell_throw_four rapid backward slide (-0.66 -> -3.15 m) leaving shadow ghosts + dissolving into darkness!
                        float vanT = afterVisT - contactDur;
                        if (!cue2Done && vanT >= 0.10f)
                        {
                            cue2Done = true;
                            dir.PlayVoice2D(SfxVoiceG4Start, 0.98f);
                            dir.PlaySfx2D(SfxDash, 0.76f);
                            dir.SpawnFx(owner, unit, MdxBlackBlink, 0.56f, new Vector3(0f, 0.14f, -1.55f), FaceRight, 1.42f);
                            dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.58f, new Vector3(0f, 0.65f, -1.55f), FaceRight, 1.28f);
                            dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.55f), NanayaViolet, 1.80f);
                        }

                        float slideU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(vanT / 0.46f));
                        float pz = Mathf.Lerp(-0.66f, -3.15f, slideU);
                        const float ez = 0.20f;
                        float fadeU = Mathf.Clamp01((vanT - 0.18f) / 0.50f);
                        float pAlpha = 1f - fadeU;

                        player?.SetAlpha(pAlpha, pAlpha < 0.99f ? NanayaGhostTint : (Color?)null);
                        if (pAlpha > 0.01f)
                            player?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 1.18f, Mathf.Clamp01(vanT / 0.68f)), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.07f);
                        if (vanT < 0.30f)
                        {
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f + vanT * 0.75f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -2.5f), sealsRemoved: true, blendSec: 0.08f);
                        }
                        else
                        {
                            float lookSide = vanT < 0.58f ? -2.5f : 2.5f;
                            enemy?.SampleChoreoPose("spell_channel_four", 0.24f + (vanT - 0.30f) * 0.26f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, lookSide), sealsRemoved: true, blendSec: 0.14f);
                        }

                        if (pAlpha > 0.14f && !inHitStop && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.052f;
                            dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.56f * pAlpha, 0.36f);
                        }

                        float camU = TohnoQteDirectorView.EaseInOutCubic(Mathf.Clamp01(vanT / 0.68f));
                        fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.25f, 1.16f, -0.20f), new Vector3(4.15f, 1.46f, -0.85f), camU));
                        fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.16f, -0.15f), new Vector3(0f, 1.14f, 0.20f), camU));
                        fc.Fov = Mathf.Lerp(41.0f, 45.5f, camU);
                        fc.RollDeg = Mathf.Lerp(-2.2f, 0f, camU);
                        fc.MoonScale = Mathf.Lerp(1.10f, 1.18f, camU);
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beatSpec.AftermathDuration)));
                    float pz = Mathf.Lerp(pStart.z, -2.10f, fU);
                    float ez = Mathf.Lerp(eStart.z, 0.20f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.68f, 2.08f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                    if (fU > 0.62f)
                        player?.SetAlpha(1f - Mathf.Clamp01((fU - 0.62f) / 0.36f), NanayaGhostTint);
                    fc.Position = dir.Stage(new Vector3(3.85f, 1.32f, -0.50f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.20f));
                    fc.Fov = 44.5f;
                    fc.RollDeg = 2.0f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.VfxTimeScale = inHitStop ? 0.04f : 1.0f;
            }
        }

        // =========================================================================
        // RAZOR VIOLET-STEEL & DEATH-LINE IMPACT DISPATCHER (ZERO CARTOON STARBURSTS!)
        // =========================================================================

        void FireBeatImpact(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit,
            TohnoQtePhase phase, bool isHit, bool isPerfect, float hitStopDur, Color branchAccent)
        {
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            dir.HitStopRemaining = hitStopDur;

            Vector3 pHand = player != null ? player.VisualHandWorld : dir.Stage(new Vector3(0f, 1.15f, -0.5f));
            Vector3 eHand = enemy != null ? enemy.VisualHandWorld : dir.Stage(new Vector3(0f, 1.15f, 0.5f));
            Vector3 pChest = player != null ? player.VisualChestWorld : dir.Stage(new Vector3(0f, 1.15f, -0.5f));
            Vector3 eChest = enemy != null ? enemy.VisualChestWorld : dir.Stage(new Vector3(0f, 1.15f, 0.5f));

            Vector3 delta = eChest - pChest;
            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            float dist = horiz.magnitude;
            Vector3 dirFwd = dist > 0.05f ? horiz / dist : Vector3.forward;
            Vector3 rawHit = isHit ? Vector3.Lerp(pHand, Vector3.Lerp(eHand, eChest, 0.55f), 0.48f) : Vector3.Lerp(eChest, pChest, 0.55f);
            float proj = Vector3.Dot(rawHit - pChest, dirFwd);
            float clampedProj = isHit
                ? Mathf.Clamp(proj, Mathf.Min(0.30f, dist * 0.45f), Mathf.Max(0.34f, dist - 0.12f))
                : Mathf.Clamp(proj, 0.12f, Mathf.Max(0.18f, dist * 0.50f));
            Vector3 hitWorld = pChest + dirFwd * clampedProj;
            hitWorld.y = Mathf.Clamp(rawHit.y, TohnoQteArenaView.StageOrigin.y + 0.88f, TohnoQteArenaView.StageOrigin.y + 1.46f);
            Vector3 hitLocal = hitWorld - TohnoQteArenaView.StageOrigin;
            Vector3 rippleLocal = new Vector3(hitLocal.x, 0f, hitLocal.z);

            if (isHit)
            {
                dir.TriggerCrashZoom(isPerfect ? -6.2f : -4.6f, 0.19f);

                switch (phase)
                {
                    case TohnoQtePhase.Beat1:
                        // Act 1 [Q · OFF]: Sensaa dashing blade cleave — piercing violet beam + crescent + razor flash needle!
                        SpawnNanayaPierceBeam(dir, hitLocal, FaceRight, 0.90f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 78f, scale: 1.62f);
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: 26f, scale: 0.96f, NanayaViolet);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.50f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.55f : 1.18f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.96f);
                        dir.PlaySfx2D(SfxBladeCut, 0.88f);
                        break;

                    case TohnoQtePhase.Beat2:
                        // Act 2 [Q · DEF]: Spinning backhand blade deflection — crossed steel flash bar + silver/violet glint + sonic ring!
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: -34f, scale: 1.16f, SteelSilver);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: -68f, scale: 1.48f);
                        dir.SpawnFxWorld(MdxSonicRing, 0.22f, hitWorld, Quaternion.Euler(0f, 90f, 0f), 0.68f, NanayaViolet);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.52f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.50f : 1.15f);
                        dir.PlaySfx2D(SfxSlashHit1, 0.96f);
                        dir.PlaySfx2D(SfxSlashHit2, 0.88f);
                        break;

                    case TohnoQtePhase.Beat3:
                        // Act 3 [W · OFF]: Vertical high axe-kick guard shatter — twin kinetic shockwaves right at boot-on-guard contact!
                        Vector3 kickHitW = dir.Stage(new Vector3(0f, 1.48f, 1.38f));
                        dir.SpawnFxWorld(MdxSonicRing, 0.28f, kickHitW, Quaternion.Euler(0f, 90f, 0f), 0.88f, NanayaViolet);
                        dir.SpawnFxWorld(MdxSonicRing, 0.24f, kickHitW + new Vector3(0f, -0.06f, 0.08f), FaceRight, 0.68f, SteelSilver);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, kickHitW, FaceRight, 0.48f, NanayaViolet);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.40f, new Vector3(0f, 0.06f, 1.38f), FaceRight, 1.48f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.38f), NanayaViolet, isPerfect ? 1.75f : 1.35f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.98f);
                        dir.PlaySfx2D(SfxHeavyGraze, 0.88f);
                        break;

                    case TohnoQtePhase.Beat4:
                        // Act 4 [E · OFF]: Kyokushi behind-the-back cross-through slash — violet air-cut + reversed crescent + mirror shatter!
                        Vector3 backHitW = dir.Stage(new Vector3(0.08f, 1.18f, 1.42f));
                        SpawnNanayaCrescent(dir, backHitW, yawDeg: 180f, rollDeg: -78f, scale: 1.74f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.38f, backHitW, FaceLeft, 1.28f);
                        dir.SpawnFxWorld(MdxZhanjiSlash1, 0.44f, backHitW, Quaternion.Euler(28f, 90f, 0f), 1.15f, SlashMagenta);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, backHitW, FaceLeft, 0.52f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.42f), NanayaViolet, isPerfect ? 1.70f : 1.30f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.98f);
                        dir.PlaySfx2D(SfxStrikeCrisp, 0.92f);
                        break;

                    case TohnoQtePhase.Beat5:
                        // Act 5 [Q · DEF]: Low weave + explosive rising uppercut — steep upward violet crescent + zhanji slash + floor ring!
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 44f, scale: 1.70f);
                        dir.SpawnFxWorld(MdxZhanjiSlash1, 0.42f, hitWorld, Quaternion.Euler(-48f, 90f, 0f), 1.12f, SlashMagenta);
                        dir.SpawnFxWorld(MdxSonicRing, 0.22f, hitWorld, Quaternion.Euler(0f, 90f, 0f), 0.68f, TohnoCyan);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.50f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.65f : 1.25f);
                        dir.PlaySfx2D(SfxBladeCut, 0.96f);
                        dir.PlaySfx2D(SfxSlashHit2, 0.88f);
                        break;

                    case TohnoQtePhase.Beat6:
                        // Act 6 [Q · OFF]: Close-quarters flurry guard-break climax — twin flurry burst + violet cleave + ground shock!
                        dir.SpawnFxWorld(MdxFlurryNanaya, 0.32f, hitWorld, FaceRight, 1.18f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.38f, hitWorld + new Vector3(0f, 0.06f, 0f), FaceRight, 1.26f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 76f, scale: 1.72f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceRight, 0.54f, NanayaViolet);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.40f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceRight, 1.42f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.75f : 1.35f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.98f);
                        dir.PlaySfx2D(SfxClaHit18, 0.90f);
                        break;

                    case TohnoQtePhase.Beat7:
                        // Act 7 [W · DEF]: Head-on clash against Awakened Tohno's first blazing cyan Death-Line!
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.44f, hitWorld, Quaternion.Euler(0f, 0f, -20f), 1.42f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.40f, hitWorld + new Vector3(0f, 0.08f, 0f), FaceRight, 1.32f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 80f, scale: 1.65f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceRight, 0.50f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.90f : 1.45f);
                        dir.PlaySfx2D(SfxDeathLine, 0.98f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.94f);
                        break;

                    case TohnoQtePhase.Beat8:
                        // Act 8 [E · DEF]: Escalation climax — heavy G4 steel resonance (QY-ClaHit) deflecting twin Death-Lines before vanishing!
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.44f, hitWorld, Quaternion.Euler(0f, 0f, 20f), 1.40f);
                        dir.SpawnFxWorld(MdxDeathLineRed, 0.42f, hitWorld + new Vector3(0f, 0.14f, 0.18f), Quaternion.Euler(0f, 0f, -18f), 1.26f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.44f, hitWorld + new Vector3(0f, 0.10f, 0f), FaceRight, 1.42f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceRight, 0.52f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.95f : 1.50f);
                        dir.PlaySfx2D(SfxClaHit, 1.00f);
                        dir.PlaySfx2D(SfxDeathLine, 0.90f);
                        break;
                }

                dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.48f, 0.24f);
                dir.TriggerFlash(
                    isPerfect ? new Color(1.00f, 0.92f, 0.72f, 0.34f) : new Color(0.86f, 0.28f, 1.00f, 0.26f),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                    isPerfect ? 0.16f : 0.12f);
                FollowCamera.Shake(isPerfect ? 2.50f : 1.75f, isPerfect ? 0.16f : 0.12f);
            }
            else
            {
                dir.TriggerCrashZoom(-3.4f, 0.16f);
                SpawnTohnoCrescent(dir, hitWorld, yawDeg: 180f, rollDeg: -80f, scale: 1.68f);
                if (phase >= TohnoQtePhase.Beat7)
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.44f, hitWorld, Quaternion.Euler(0f, 0f, -18f), 1.38f);
                else
                    dir.SpawnFxWorld(MdxCoarseBlue, 0.34f, hitWorld, FaceLeft * Quaternion.Euler(0f, 0f, 90f), 0.92f);
                dir.SpawnFxWorld(MdxBloodSlash, 0.44f, hitWorld, FaceLeft, 1.32f);
                dir.Arena.TriggerImpactRipple(rippleLocal, CrimsonDanger, 1.50f);
                dir.PlaySfx2D(phase >= TohnoQtePhase.Beat7 ? SfxDeathLine : SfxBladeCut, 0.96f);
                dir.PlaySfx2D(SfxHeavyGraze, 0.88f);
                dir.TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.48f), new Color(0.18f, 0f, 0.04f, 0f), 0.20f);
                FollowCamera.Shake(2.45f, 0.16f);
            }
        }
    }
}
