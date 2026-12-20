using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Seamless 12-act, 4-chapter cinema choreography playing FROM NANAYA'S SIDE (<c>qiye1.fbx</c>, LEFT, violet rim)
    /// against ENEMY TOHNO SHIKI (<c>toono_shiki2.fbx</c>, RIGHT, icy-cyan rim) for <see cref="TohnoQteOpponent.EnemyTohno"/>:
    /// <list type="bullet">
    /// <item><b>Ch. 1 Predator Rush (Acts 1–4)</b>: Nanaya takes the offensive first with crouch-dashes, spinning counter-parry,
    /// vertical high axe-kick (<c>spell_slam_six</c>), and wide horizontal cleave (<c>spell_three</c>) on the <c>+X</c> hemisphere.</item>
    /// <item><b>Ch. 2 Awakened Tohno (Acts 5–7)</b>: Tohno counters with flying side-kick, survives Nanaya's Sensaa predator plunge,
    /// then removes his glasses (<c>morph</c> + centered Mystic Eye halo) to unleash cyan/crimson Death-Lines against Nanaya.</item>
    /// <item><b>Ch. 3 G4 Shadow Vanish (Act 8)</b>: Nanaya parries Awakened Tohno's Death-Line cleave and executes the exact
    /// <c>jo_fbt</c> G4 Opener (<c>spell_throw_four</c> backward shadow-ghost slide + alpha fadeout into the void).</item>
    /// <item><b>Ch. 4 Interactive G4 Climax (Acts 9–12 → OutroWin)</b>: delegated to <see cref="TohnoQteNanayaG4Finisher"/>
    /// (flank clones → dual orbit + converging cross-leap launch → aerial void barrage → giant vertical cleave + ground slam).</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteTohnoChoreography
    {
        // Audited clean WC3 MDX VFX paths (ZERO chunky cartoon stars or blood-speck blobs!)
        const string MdxMysticEyeIris = "war3mapimported/-!shikieye3!-.mdx";
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        const string MdxSlashBlue = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxSlashNanaya = "war3mapimported/basicstrikenanaya.mdx";
        const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";
        const string MdxCoarseViolet = "war3mapimported/coarse slash zi2.mdx";
        const string MdxGroundRing = "war3mapimported/bbb.mdx";
        const string MdxSteelSparks = "war3mapimported/qqqqq.mdx";
        const string MdxRazorFlash = "war3mapimported/metal_bat_gather.mdx";
        const string MdxSonicRing = "war3mapimported/metal_bat_blink.mdx";
        const string MdxDeathLineCyan = "war3mapimported/re1.mdx";
        const string MdxDeathLineRed = "war3mapimported/re2.mdx";
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxBloodSlash = "war3mapimported/phantomassassin_c1.mdx";

        const float DimensionSlashPivotY = 0.855f;
        const float CoarseVioletBeamLead = 1.15f;
        const float BulletTimeScale = TohnoQteDirectorView.BulletTimeAnimRate;

        // Verified jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/) — strictly matched by character & clip length!
        const string SfxVoiceIntro = "TohnoShiki/QY_YX_W2";      // 1.23 s — fits 1.25 s Intro cleanly without cutoff!
        const string SfxVoiceG4Start = "TohnoShiki/QY_YX_HG1";   // 4.31 s — authentic jo_fbt G4 Opener monologue (plays uninterrupted through Act 8 -> Act 9!)
        const string SfxVoiceQ1 = "TohnoShiki/QY_YX_Q1";         // 0.50 s — Nanaya lunge bark
        const string SfxVoiceQ3 = "TohnoShiki/QY_YX_Q3";         // 0.86 s — Nanaya kick bark
        const string SfxVoiceQ4 = "TohnoShiki/QY_YX_Q4";         // 0.91 s — Nanaya cleave bark
        const string SfxVoiceW = "TohnoShiki/QY_YX_W";           // 0.78 s — Nanaya Sensaa leap bark
        const string SfxTohnoQ = "TohnoShiki/YY-Q";              // 0.55 s — Enemy Tohno short bark
        const string SfxTohnoW = "TohnoShiki/YY-W";              // 0.73 s — Enemy Tohno thrust bark
        const string SfxTohnoD = "TohnoShiki/YY-D";              // 0.91 s — Enemy Tohno flying-kick bark
        const string SfxTohnoAwaken = "TohnoShiki/YY-FYY";       // 1.04 s — Enemy Tohno Mystic Eyes awakening
        const string SfxTohnoWinVoice = "TohnoShiki/YY-FYY2";    // 1.65 s — Enemy Tohno victory line on OutroFail
        const string SfxDash = "TohnoShiki/LTL-SC";              // 1.07 s — full dash / shadow vanish whoosh (used sparingly!)
        const string SfxQuickWhoosh = "TohnoShiki/4D-Q";         // 0.27 s — crisp short lunge / blink whoosh
        const string SfxBladeCut = "TohnoShiki/214-KJ";          // 0.57 s — sharp dagger slash
        const string SfxSlashHit1 = "TohnoShiki/YY-W2";          // 0.60 s — crisp steel clash A
        const string SfxSlashHit2 = "TohnoShiki/QY-W2";          // 0.57 s — crisp steel clash B
        const string SfxStrikeCrisp = "TohnoShiki/YY-D1";        // 0.48 s — clean follow-through slash
        const string SfxClaHit = "TohnoShiki/QY-ClaHit";         // 1.45 s — heavy G4 steel resonance (reserved for Act 8+!)
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";         // 1.20 s — heavy kick impact (Act 3 ONLY!)
        const string SfxNanayaCut = "TohnoShiki/QY-F";           // 0.39 s — predatory razor dagger slice
        const string SfxFlash = "TohnoShiki/YY-EXG";             // 0.57 s — Mystic Eyes iris flash (Act 7 ONLY!)
        const string SfxDeathLine = "TohnoShiki/YY-GQG";         // 0.86 s — Mystic Eyes Death-Line sever
        const string SfxFailFlash = "TohnoShiki/YY-F4";          // 2.12 s — dramatic Tohno finisher resonance (OutroFail)
        const string SfxHeavyGraze = "TohnoShiki/ZQ";            // 0.34 s — crisp snappy impact punch

        static readonly Color TohnoCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color SteelSilver = new Color(0.86f, 0.94f, 1.00f, 1f);
        static readonly Color NanayaViolet = new Color(0.84f, 0.28f, 1.00f, 1f);
        static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.58f, 0.96f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.92f, 0.74f, 1.00f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.48f, 0.16f, 0.86f, 1f);

        static readonly Quaternion FaceRight = Quaternion.identity;
        static readonly Quaternion FaceLeft = Quaternion.Euler(0f, 180f, 0f);

        readonly TohnoQteNanayaG4Finisher g4Finisher = new TohnoQteNanayaG4Finisher();

        bool cue1Done;
        bool cue2Done;
        bool impactFired;
        bool resolvedWasHit;
        bool resolvedWasPerfect;
        float afterVisT;
        float ghostTimer;
        bool lastFinisherWasHit;

        Vector3 beatStartPlayerPos;
        Vector3 beatStartEnemyPos;
        Vector3 resolvedPlayerPos;
        Vector3 resolvedEnemyPos;
        float lastPlayerClipTime;
        float lastEnemyClipTime;
        float resolvedPlayerClipTime;
        float resolvedEnemyClipTime;
        bool hasResolvedPose;

        public void OnPauseChanged(bool paused) => g4Finisher.OnPauseChanged(paused);

        public void StepExtraPoseBlends(float dt) => g4Finisher.StepClonePoseBlends(dt);

        public void SyncExtraVfxClocks(float scale) => g4Finisher.SyncExtraVfxClocks(scale);

        public void Reset(bool destroyImmediate)
        {
            g4Finisher.Reset(destroyImmediate);
            cue1Done = cue2Done = false;
            impactFired = false;
            resolvedWasHit = resolvedWasPerfect = false;
            afterVisT = 0f;
            ghostTimer = 0f;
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
            _ = entryIndex;
            cue1Done = cue2Done = false;
            impactFired = false;
            resolvedWasHit = resolvedWasPerfect = false;
            afterVisT = 0f;
            hasResolvedPose = false;
            ghostTimer = 0f;

            // Player = Nanaya (LEFT, -Z); Enemy = Tohno (RIGHT, +Z)
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            dir.DecoyActor?.SetAlpha(0f);
            dir.AllowMorphGlassesProp = false;

            beatStartPlayerPos = player != null ? new Vector3(player.LocalPos.x, 0f, Mathf.Clamp(player.LocalPos.z, -2.6f, 2.0f)) : new Vector3(0f, 0f, -1.8f);
            beatStartEnemyPos = enemy != null ? new Vector3(enemy.LocalPos.x, 0f, Mathf.Clamp(enemy.LocalPos.z, -2.0f, 2.6f)) : new Vector3(0f, 0f, 2.0f);

            if (phase < TohnoQtePhase.Beat9)
                g4Finisher.HideClones();

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    g4Finisher.Reset(destroyImmediate: false);
                    dir.GlassesOffActive = false;
                    player?.ResetPoseBlend();
                    enemy?.ResetPoseBlend();
                    player?.SetAlpha(0f);
                    enemy?.SetAlpha(1f);
                    beatStartPlayerPos = new Vector3(0f, 0f, -2.20f);
                    beatStartEnemyPos = new Vector3(0f, 0f, 2.25f);
                    enemy?.SampleChoreoPose("walk", 0f, beatStartEnemyPos, beatStartPlayerPos, wrapLoop: true, sealsRemoved: false, blendSec: 0f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 0.70f);
                    break;

                case TohnoQtePhase.Beat1:
                    // Act 1 [W · OFF]: Predator Rush — Nanaya launches first!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ1, 0.88f);
                    dir.PlaySfx2D(SfxDash, 0.72f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 0.95f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · DEF]: Tohno counter-thrust -> Nanaya spinning parry!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoW, 0.86f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.65f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [E · OFF]: High side-kick (spell_channel_two) smashing Tohno's guard!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ3, 0.86f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.65f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 1.00f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [W · OFF]: Wide horizontal cleave (spell_three @0.70 s)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ4, 0.86f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.68f);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [Q · DEF]: Tohno flying side-kick -> Nanaya sidestep counter!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoD, 0.88f);
                    dir.PlaySfx2D(SfxDash, 0.72f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.05f);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [E · OFF]: Nanaya Sensaa vertical predator plunge (spell_slam_two)!
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.36f, new Vector3(beatStartPlayerPos.x, 0.06f, beatStartPlayerPos.z), FaceRight, 1.15f, NanayaViolet);
                    dir.SpawnFxWorld(MdxSonicRing, 0.24f, dir.Stage(new Vector3(beatStartPlayerPos.x, 0.55f, beatStartPlayerPos.z)), FaceRight, 0.65f, NanayaViolet);
                    dir.PlayVoice2D(SfxVoiceW, 0.90f);
                    dir.PlaySfx2D(SfxDash, 0.78f);
                    dir.Arena.TriggerImpactRipple(beatStartPlayerPos, NanayaViolet, 1.15f);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [W · DEF]: ENEMY TOHNO removes his glasses (Mystic Eyes Portrait) -> FIRST cyan/crimson Death-Line charge!
                    dir.TrimActiveFx(0f);
                    dir.GlassesOffActive = false;
                    dir.AllowMorphGlassesProp = true;
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    beatStartPlayerPos = new Vector3(0f, 0f, -2.25f);
                    beatStartEnemyPos = new Vector3(0f, 0f, 1.85f);
                    enemy?.SampleChoreoPose("morph", 0.56f, beatStartEnemyPos, beatStartPlayerPos, sealsRemoved: false, allowMorphProp: true, blendSec: 0f);
                    player?.SampleChoreoPose("spell_slam_one", 0.14f, beatStartPlayerPos, beatStartEnemyPos, blendSec: 0.12f);
                    dir.PlayVoice2D(SfxTohnoAwaken, 0.96f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.10f);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [Q · DEF]: Parry Awakened Tohno's Death-Line cleave -> Vanish backward into G4 Opener (spell_throw_four)!
                    dir.TrimActiveFx(0.05f);
                    dir.GlassesOffActive = true;
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoQ, 0.86f);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.72f);
                    dir.Arena.TriggerImpactRipple(beatStartEnemyPos, TohnoCyan, 1.15f);
                    break;

                case TohnoQtePhase.Beat9:
                case TohnoQtePhase.Beat10:
                case TohnoQtePhase.Beat11:
                case TohnoQtePhase.Beat12:
                    dir.GlassesOffActive = true;
                    g4Finisher.OnEnterG4Beat(dir, owner, unit, phase);
                    break;

                case TohnoQtePhase.OutroWin:
                    dir.GlassesOffActive = true;
                    g4Finisher.OnEnterOutroWin(dir, owner, unit, lastFinisherWasHit, branchAccent);
                    break;

                case TohnoQtePhase.OutroFail:
                    g4Finisher.HideClones();
                    dir.GlassesOffActive = true;
                    dir.HitStopRemaining = 0.065f;
                    dir.TriggerCrashZoom(-4.5f, 0.20f);
                    player?.SetAlpha(1f);
                    enemy?.SetAlpha(1f);
                    Vector3 failPos = dir.Stage(new Vector3(0f, 1.12f, -0.55f));
                    SpawnTohnoCrescent(dir, failPos, yawDeg: 180f, rollDeg: -80f, scale: 1.80f);
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.54f, failPos, Quaternion.Euler(0f, 0f, -18f), 1.45f);
                    dir.SpawnFxWorld(MdxDeathLineRed, 0.52f, failPos + new Vector3(0f, 0.14f, 0.20f), Quaternion.Euler(0f, 0f, 22f), 1.28f);
                    dir.SpawnFxWorld(MdxBloodSlash, 0.50f, failPos, FaceLeft, 1.35f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.55f), TohnoCyan, 1.80f);
                    // Enemy Tohno won: play TOHNO's victory line (YY-FYY2), not Nanaya's!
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
            if (phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat12)
            {
                if (phase == TohnoQtePhase.Beat12)
                    lastFinisherWasHit = isHit;
                g4Finisher.OnG4BeatResolved(phase, isHit, isPerfect);
            }

            // ZERO premature hit SFX on key press! Only a subtle swing whoosh on blade hits so impact audio lands 100% in sync at physical contact (~60 ms later).
            if (isHit && phase != TohnoQtePhase.Beat3 && phase != TohnoQtePhase.Beat12)
                dir.PlaySfx2D(SfxQuickWhoosh, 0.34f);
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
                Position = dir.Stage(new Vector3(3.95f, 1.28f, 0.10f)),
                LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.10f)),
                Fov = 44f,
                RollDeg = 0f,
                SmoothRate = dir.IsPaused ? 0f : 10f,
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
                    // Act 1 [W · OFF]: Nanaya Predator Lunge (spell_four real apex @0.42 s, dz=+0.93 m!) vs Tohno guard!
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pApproachClip: "spell_slam_one", pWindowClip: "spell_four", pWinStart: 0.14f, pWinRate: 0.42f,
                        eGuardClip: "spell_three", eGuardStart: 0.18f, eGuardRate: 0.38f,
                        pZWin: 0.25f, pZPreEnd: 0.68f, eZWin: 1.55f, eZPreEnd: 1.66f,
                        hitContactDur: 0.058f, hitStopDur: 0.056f,
                        pHitClip: "spell_four", pHitWind: 0.22f, pHitPeak: 0.42f, pHitEnd: 0.48f,
                        pHitContactZ: 0.72f, pHitEndZ: 0.18f, eHitContactZ: 1.64f, eHitEndZ: 2.15f, eRecoilClip: "stand_hit_1",
                        eMissClip: "spell_three", eMissWind: 0.48f, eMissPeak: 0.70f, eMissEnd: 0.96f,
                        pMissEndZ: -1.35f, eMissEndZ: 1.55f,
                        camOffset: new Vector3(3.55f, 1.22f, -0.35f), lookLeadZ: 0.15f,
                        fov: 42.5f, roll: -2.4f, moonYaw: -2f, moonScale: 1.00f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · DEF]: Tohno Rapid Thrust (attack @0.93 s) -> Nanaya Spinning Backhand Parry (attack_1 @0.35 s, dz=+0.69 m!)
                    StepDefenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pGuardClip: "spell_slam_one", pGuardStart: 0.06f, pGuardRate: 0.38f,
                        eApproachClip: "walk", eStrikeClip: "attack", eStrikeStart: 0.56f, eStrikeRate: 0.85f,
                        pZWin: -1.02f, eZWin: 0.34f, eZPreEnd: -0.02f,
                        hitContactDur: 0.058f, hitStopDur: 0.056f,
                        pHitClip: "attack_1", pHitWind: 0.16f, pHitPeak: 0.35f, pHitEnd: 0.64f,
                        pHitContactZ: -0.68f, pHitEndZ: -1.05f, eHitContactZ: 0.24f, eHitEndZ: 1.70f, eRecoilClip: "stand_hit_2",
                        eMissClip: "attack", eMissWind: 0.64f, eMissPeak: 0.93f, eMissEnd: 1.12f,
                        pMissEndZ: -1.85f, eMissEndZ: 1.35f,
                        camPos: new Vector3(3.25f, 1.14f, -0.95f), camLook: new Vector3(0f, 1.18f, 0.05f),
                        fov: 42.0f, roll: 2.8f, moonYaw: 4f, moonScale: 1.02f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [E · OFF]: Heroic Low +X Grounded High Side-Kick Guard Break (spell_channel_two 0.14 -> 0.36 s!)
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pApproachClip: "walk", pWindowClip: "spell_channel_two", pWinStart: 0.08f, pWinRate: 0.36f,
                        eGuardClip: "spell_three", eGuardStart: 0.16f, eGuardRate: 0.42f,
                        pZWin: 0.28f, pZPreEnd: 0.70f, eZWin: 1.50f, eZPreEnd: 1.62f,
                        hitContactDur: 0.060f, hitStopDur: 0.060f,
                        pHitClip: "spell_channel_two", pHitWind: 0.16f, pHitPeak: 0.36f, pHitEnd: 0.46f,
                        pHitContactZ: 0.74f, pHitEndZ: 0.20f, eHitContactZ: 1.60f, eHitEndZ: 2.25f, eRecoilClip: "stand_hit_2",
                        eMissClip: "attack_1", eMissWind: 0.18f, eMissPeak: 0.35f, eMissEnd: 0.62f,
                        pMissEndZ: -1.35f, eMissEndZ: 1.50f,
                        camOffset: new Vector3(3.15f, 0.94f, -0.45f), lookLeadZ: 0.20f,
                        fov: 42.5f, roll: 3.2f, moonYaw: -3f, moonScale: 1.04f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [W · OFF]: Over-the-Shoulder Chase — Nanaya Wide Horizontal Cleave (spell_three @0.70 s, dz=+0.78 m!)
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pApproachClip: "spell_throw_four", pWindowClip: "spell_three", pWinStart: 0.34f, pWinRate: 0.42f,
                        eGuardClip: "spell_channel_four", eGuardStart: 0.24f, eGuardRate: 0.32f,
                        pZWin: 0.36f, pZPreEnd: 0.78f, eZWin: 1.62f, eZPreEnd: 1.74f,
                        hitContactDur: 0.058f, hitStopDur: 0.058f,
                        pHitClip: "spell_three", pHitWind: 0.46f, pHitPeak: 0.70f, pHitEnd: 0.98f,
                        pHitContactZ: 0.82f, pHitEndZ: 0.25f, eHitContactZ: 1.72f, eHitEndZ: 2.25f, eRecoilClip: "stand_hit_1",
                        eMissClip: "spell_four", eMissWind: 0.24f, eMissPeak: 0.42f, eMissEnd: 0.48f,
                        pMissEndZ: -1.35f, eMissEndZ: 1.65f,
                        camOffset: new Vector3(2.65f, 1.24f, -1.45f), lookLeadZ: 0.45f,
                        fov: 44.0f, roll: -3.0f, moonYaw: 5f, moonScale: 1.05f);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [Q · DEF]: Tohno Flying Side-Kick (spell_channel_five) -> Nanaya Low Sidestep Counter (attack @0.93 s)!
                    StepDefenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        pGuardClip: "spell_slam_one", pGuardStart: 0.08f, pGuardRate: 0.34f,
                        eApproachClip: "walk", eStrikeClip: "spell_channel_five", eStrikeStart: 0.06f, eStrikeRate: 0.65f,
                        pZWin: -1.08f, eZWin: 0.35f, eZPreEnd: -0.05f,
                        hitContactDur: 0.060f, hitStopDur: 0.060f,
                        pHitClip: "attack", pHitWind: 0.62f, pHitPeak: 0.93f, pHitEnd: 1.12f,
                        pHitContactZ: -0.72f, pHitEndZ: -1.10f, eHitContactZ: 0.22f, eHitEndZ: 1.80f, eRecoilClip: "stand_hit_2",
                        eMissClip: "spell_channel_five", eMissWind: 0.10f, eMissPeak: 0.30f, eMissEnd: 0.60f,
                        pMissEndZ: -1.90f, eMissEndZ: 1.25f,
                        camPos: new Vector3(3.45f, 1.14f, -0.30f), camLook: new Vector3(0f, 1.18f, -0.15f),
                        fov: 43.0f, roll: -3.0f, moonYaw: -3f, moonScale: 1.06f);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [E · OFF]: Nanaya Sensaa Vertical Predator Plunge (spell_slam_two 0.36..0.62 s) from above Blood Moon!
                    StepBeat6NanayaSensaa(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [W · DEF]: Enemy Tohno Removes Glasses (Mystic Eyes Portrait) -> Awakened Death-Line Lunge vs Nanaya High Kick!
                    StepBeat7EnemyMysticEyes(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, phaseChanged, ref fc);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [Q · DEF]: Parry Awakened Tohno's Death-Line Cleave -> EXACT jo_fbt G4 Opener Backward Ghost Vanish!
                    StepBeat8G4VanishOpener(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat9:
                case TohnoQtePhase.Beat10:
                case TohnoQtePhase.Beat11:
                case TohnoQtePhase.Beat12:
                    g4Finisher.StepG4Beat(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged,
                        resolvedWasHit, resolvedWasPerfect, afterVisT, branchAccent, ref fc,
                        () => FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.060f, branchAccent));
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
        // INTRO (NANAYA EMERGES FROM SHADOWS ON LEFT, TOHNO STEPS IN ON RIGHT) & OUTRO FAIL
        // =========================================================================

        void StepIntro(TohnoQteDirectorView dir, UnitViews owner, Unit unit, float t, bool phaseChanged, ref TohnoQteFrameCamera fc)
        {
            var player = dir.TohnoActor; // Nanaya
            var enemy = dir.EnemyActor;  // Tohno

            float walkU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.62f));
            float ez = Mathf.Lerp(2.25f, 1.60f, walkU);
            float pz = -2.15f;

            if (t < 0.56f)
                enemy?.SampleChoreoPose("walk", t * 1.45f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: false, blendSec: 0.08f);
            else
                enemy?.SampleChoreoPose("spell_channel_four", 0.24f + (t - 0.56f) * 0.14f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.16f);

            if (t >= 0.12f && !cue1Done)
            {
                cue1Done = true;
                dir.SpawnFx(owner, unit, MdxBlackBlink, 0.55f, new Vector3(0f, 0.14f, pz), FaceRight, 1.35f);
                dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.58f, new Vector3(0f, 0.65f, pz), FaceRight, 1.25f);
                dir.PlayVoice2D(SfxVoiceIntro, 0.92f);
                dir.PlaySfx2D(SfxQuickWhoosh, 0.52f);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, pz), NanayaViolet, 1.20f);
            }

            float pAlpha = t < 0.12f ? 0f : Mathf.Clamp01((t - 0.12f) / 0.24f);
            player?.SetAlpha(pAlpha, pAlpha < 0.99f ? NanayaGhostTint : (Color?)null);
            if (pAlpha > 0.01f)
            {
                float pStepU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.12f) / 0.72f));
                pz = Mathf.Lerp(-2.20f, -1.60f, pStepU);
                player?.SampleChoreoPose("spell_slam_one", 0.06f + (t - 0.12f) * 0.24f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.14f);
            }

            float pullU = TohnoQteDirectorView.EaseInOutCubic(Mathf.Clamp01(t / 1.10f));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.70f, 1.24f, 0.45f), new Vector3(3.95f, 1.26f, 0.05f), pullU));
            fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.18f, 0.25f), new Vector3(0f, 1.18f, 0.05f), pullU));
            fc.Fov = Mathf.Lerp(41.5f, 44.0f, pullU);
            fc.RollDeg = Mathf.Lerp(-1.8f, 0f, pullU);
            fc.SmoothRate = dir.IsPaused ? 0f : 9f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonPitchDeg = 8.4f;
            fc.MoonScale = 1.00f;
        }

        void StepOutroFail(TohnoQteDirectorView dir, float t, float dur, bool inHitStop, ref TohnoQteFrameCamera fc)
        {
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float u = Mathf.Clamp01(t / dur);
            float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.60f));
            float pz = Mathf.Lerp(-0.75f, -2.05f, eA);
            float ez = Mathf.Lerp(0.75f, -0.25f, eA);
            player?.SampleChoreoPose("death", t * 1.05f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, 2.0f), blendSec: 0.10f);
            enemy?.SampleChoreoPose("spell_two_alternate", 0.42f + t * 0.55f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.10f);

            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.45f, 1.30f, -1.25f), new Vector3(4.45f, 1.95f, -2.15f), u));
            fc.LookTarget = dir.Stage(new Vector3(0f, 0.92f, -1.20f));
            fc.Fov = Mathf.Lerp(44f, 50f, u);
            fc.RollDeg = Mathf.Lerp(5.5f, 10.0f, u);
            fc.SmoothRate = dir.IsPaused ? 0f : 8f;
            fc.MoonYawDeg = -4f;
            fc.MoonPitchDeg = 8.5f;
            fc.MoonScale = 0.92f;
            fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
        }

        // =========================================================================
        // CONTINUOUS FLOWING DEFENSE & OFFENSE ENGINES (Acts 1–5)
        // =========================================================================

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
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            bool sealsOff = trial.Phase >= TohnoQtePhase.Beat7;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float pz, ez;
                if (!inBT)
                {
                    float u = EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowStart)));
                    pz = Mathf.Lerp(beatStartPlayerPos.z, pZWin, u);
                    ez = Mathf.Lerp(beatStartEnemyPos.z, eZWin, u);
                    enemy?.SampleChoreoPose(eApproachClip, visT * 1.55f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: eApproachClip == "walk", sealsRemoved: sealsOff, blendSec: 0.10f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.085f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.36f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    pz = Mathf.Lerp(pZWin, pZWin + 0.10f, btU);
                    ez = Mathf.Lerp(eZWin, eZPreEnd, btU);
                    float eWinVis = (t - beat.WindowStart) * BulletTimeScale;
                    lastEnemyClipTime = eStrikeStart + eWinVis * eStrikeRate;
                    enemy?.SampleChoreoPose(eStrikeClip, lastEnemyClipTime, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.08f);
                }

                lastPlayerClipTime = pGuardStart + visT * pGuardRate;
                player?.SampleChoreoPose(pGuardClip, lastPlayerClipTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.10f);

                float pushU = Mathf.Clamp01(t / Mathf.Max(0.1f, beat.WindowEnd));
                fc.Position = dir.Stage(Vector3.Lerp(camPos, camPos * 0.92f, pushU * 0.65f));
                fc.LookTarget = dir.Stage(camLook);
                fc.Fov = fov - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = roll;
                fc.SmoothRate = dir.IsPaused ? 0f : 13.5f;
                fc.MoonYawDeg = moonYaw;
                fc.MoonScale = moonScale;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - hitContactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, pZWin);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, eZPreEnd);

                if (resolvedWasHit)
                {
                    if (afterVisT < hitContactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / hitContactDur);
                        float pz = Mathf.Lerp(pStart.z, pHitContactZ, sU);
                        float ez = Mathf.Lerp(eStart.z, eHitContactZ, sU);
                        float eFrom = Mathf.Clamp(resolvedEnemyClipTime, eStrikeStart, eMissPeak);
                        player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitWind, pHitPeak, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose(eStrikeClip, Mathf.Lerp(eFrom, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - hitContactDur) / followSpan));
                        float pz = Mathf.Lerp(pHitContactZ, pHitEndZ, fU);
                        float ez = Mathf.Lerp(eHitContactZ, eHitEndZ, fU);
                        if (!impactFired)
                        {
                            // Pose exact contact apex BEFORE firing impact so VisualHandWorld matches blade collision!
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), blendSec: 0f);
                            enemy?.SampleChoreoPose(eStrikeClip, eMissPeak, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: sealsOff, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            // Freeze true blade-contact impact frame during HitStop before recoil!
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), blendSec: 0.02f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.02f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: sealsOff, blendSec: 0.04f);
                        }
                        else
                        {
                            player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitPeak, pHitEnd, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.04f + (afterVisT - hitContactDur) * 0.80f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.06f);
                        }
                    }
                    fc.Position = dir.Stage(camPos * 0.94f);
                    fc.LookTarget = dir.Stage(camLook);
                    fc.Fov = fov + 1.2f;
                    fc.RollDeg = roll * 0.45f;
                }
                else
                {
                    if (afterVisT < hitContactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / hitContactDur);
                        float pz = Mathf.Lerp(pStart.z, pZWin - 0.15f, sU);
                        float ez = Mathf.Lerp(eStart.z, pZWin + 0.72f, sU);
                        player?.SampleChoreoPose(pGuardClip, pGuardStart + 0.08f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.05f);
                        enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissWind, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - hitContactDur) / followSpan));
                        float pz = Mathf.Lerp(pZWin - 0.15f, pMissEndZ, fU);
                        float ez = Mathf.Lerp(pZWin + 0.72f, eMissEndZ, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, pZWin - 0.15f), new Vector3(0f, 0f, pZWin + 0.72f), blendSec: 0.03f);
                            enemy?.SampleChoreoPose(eMissClip, eMissPeak, new Vector3(0f, 0f, pZWin + 0.72f), new Vector3(0f, 0f, pZWin - 0.15f), sealsRemoved: sealsOff, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                        }
                        else
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - hitContactDur) * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissPeak, eMissEnd, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.06f);
                        }
                    }
                    fc.Position = dir.Stage(camPos * 1.04f);
                    fc.LookTarget = dir.Stage(camLook + new Vector3(0f, -0.05f, -0.25f));
                    fc.Fov = fov + 2.5f;
                    fc.RollDeg = -roll - 3.0f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 14f;
                fc.MoonYawDeg = moonYaw;
                fc.MoonScale = moonScale;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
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
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            bool sealsOff = trial.Phase >= TohnoQtePhase.Beat7;

            float pz, ez;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                if (!inBT)
                {
                    float u = EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowStart)));
                    pz = Mathf.Lerp(beatStartPlayerPos.z, pZWin, u);
                    ez = Mathf.Lerp(beatStartEnemyPos.z, eZWin, u);
                    player?.SampleChoreoPose(pApproachClip, visT * 1.75f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), wrapLoop: pApproachClip == "walk", blendSec: 0.10f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.080f;
                        dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.38f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    pz = Mathf.Lerp(pZWin, pZPreEnd, btU);
                    ez = Mathf.Lerp(eZWin, eZPreEnd, btU);
                    float winVis = (t - beat.WindowStart) * BulletTimeScale;
                    lastPlayerClipTime = pWinStart + winVis * pWinRate;
                    player?.SampleChoreoPose(pWindowClip, lastPlayerClipTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);
                }

                lastEnemyClipTime = eGuardStart + visT * eGuardRate;
                enemy?.SampleChoreoPose(eGuardClip, lastEnemyClipTime, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.10f);

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.24f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - hitContactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, pZPreEnd);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, eZPreEnd);

                if (resolvedWasHit)
                {
                    if (afterVisT < hitContactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / hitContactDur);
                        pz = Mathf.Lerp(pStart.z, pHitContactZ, sU);
                        ez = Mathf.Lerp(eStart.z, eHitContactZ, sU);
                        // Start seamlessly from exact Bullet-Time frame when same clip, eliminating pose jumps on press!
                        float pFrom = pWindowClip == pHitClip ? Mathf.Clamp(resolvedPlayerClipTime, pWinStart, pHitPeak - 0.04f) : pHitWind;
                        player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pFrom, pHitPeak, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose(eGuardClip, Mathf.Max(eGuardStart + 0.12f, resolvedEnemyClipTime) + sU * 0.08f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - hitContactDur) / followSpan));
                        pz = Mathf.Lerp(pHitContactZ, pHitEndZ, fU);
                        ez = Mathf.Lerp(eHitContactZ, eHitEndZ, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), blendSec: 0f);
                            enemy?.SampleChoreoPose(eGuardClip, eGuardStart + 0.22f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: sealsOff, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), blendSec: 0.02f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.02f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: sealsOff, blendSec: 0.04f);
                        }
                        else
                        {
                            player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitPeak, pHitEnd, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.04f + (afterVisT - hitContactDur) * 0.80f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    if (afterVisT < hitContactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / hitContactDur);
                        pz = Mathf.Lerp(pStart.z, eStart.z - 0.78f, sU);
                        ez = eStart.z;
                        player?.SampleChoreoPose(pWindowClip, pWinStart + 0.12f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.05f);
                        enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissWind, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - hitContactDur) / followSpan));
                        pz = Mathf.Lerp(eStart.z - 0.78f, pMissEndZ, fU);
                        ez = Mathf.Lerp(eStart.z, eMissEndZ, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, eStart.z - 0.78f), new Vector3(0f, 0f, eStart.z), blendSec: 0.03f);
                            enemy?.SampleChoreoPose(eMissClip, eMissPeak, new Vector3(0f, 0f, eStart.z), new Vector3(0f, 0f, eStart.z - 0.78f), sealsRemoved: sealsOff, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                        }
                        else
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - hitContactDur) * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissPeak, eMissEnd, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: sealsOff, blendSec: 0.06f);
                        }
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            float midZ = (pz + ez) * 0.5f;
            fc.Position = dir.Stage(new Vector3(camOffset.x, camOffset.y, midZ + camOffset.z));
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, midZ + lookLeadZ));
            fc.Fov = fov - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = roll;
            fc.SmoothRate = dir.IsPaused ? 0f : 13.5f;
            fc.MoonYawDeg = moonYaw;
            fc.MoonScale = moonScale;
        }

        // =========================================================================
        // BESPOKE ACTS (Act 6 Nanaya Sensaa Plunge, Act 7 Enemy Tohno Mystic Eyes, Act 8 G4 Shadow Vanish)
        // =========================================================================

        void StepBeat6NanayaSensaa(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 6 [E · OFF]: OUR turn to execute Sensaa! Nanaya leaps vertically above Blood Moon (spell_slam_two) & plunges onto Tohno!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                float ez = Mathf.Lerp(beatStartEnemyPos.z, 1.35f, EaseOutQuad(Mathf.Clamp01(t / 0.34f)));
                float pz = Mathf.Lerp(beatStartPlayerPos.z, 0.40f, u);
                float py = Mathf.Sin(Mathf.Clamp01(u * 0.92f) * Mathf.PI) * 1.26f + 0.12f;

                player?.SampleChoreoPose("spell_slam_two", Mathf.Lerp(0.36f, 0.56f, u), new Vector3(0f, py, pz), new Vector3(0f, 0f, ez), pitchDeg: Mathf.Lerp(-8f, 16f, u), blendSec: 0.10f);
                enemy?.SampleChoreoPose("spell_channel_four", 0.24f + visT * 0.20f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.12f);

                if (!inBT && ghostTimer <= 0f)
                {
                    ghostTimer = 0.075f;
                    dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.22f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.25f, 1.12f, 0.15f), new Vector3(3.85f, 1.16f, 0.45f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.38f + py * 0.22f, 0.50f));
                fc.Fov = 45.0f - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = 3.6f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = 9.2f;
                fc.MoonScale = 1.08f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, py + 0.72f, pz));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.060f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0.75f, 0.45f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 1.35f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, 0.65f, sU);
                        float py = Mathf.Lerp(pStart.y, 0.12f, sU);
                        float ez = Mathf.Lerp(eStart.z, 1.48f, sU);
                        player?.SampleChoreoPose("spell_slam_two", Mathf.Lerp(0.56f, 0.66f, sU), new Vector3(0f, py, pz), new Vector3(0f, 0f, ez), pitchDeg: 6f, blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_three", 0.26f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float pz = Mathf.Lerp(0.65f, -0.55f, fU);
                        float py = Mathf.Lerp(0.12f, 0f, Mathf.Clamp01(fU * 2.5f));
                        float ez = Mathf.Lerp(1.48f, 2.05f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_slam_two", 0.66f, new Vector3(0f, 0.12f, 0.65f), new Vector3(0f, 0f, 1.48f), pitchDeg: 6f, blendSec: 0f);
                            enemy?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, 1.48f), new Vector3(0f, 0f, 0.65f), sealsRemoved: false, blendSec: 0.03f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_slam_two", 0.66f, new Vector3(0f, 0.12f, 0.65f), new Vector3(0f, 0f, 1.48f), pitchDeg: 6f, blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, 1.48f), new Vector3(0f, 0f, 0.65f), sealsRemoved: false, blendSec: 0.03f);
                        }
                        else
                        {
                            player?.SampleChoreoPose("spell_slam_one", 0.08f + fU * 0.20f, new Vector3(0f, py, pz), new Vector3(0f, 0f, ez), blendSec: 0.10f);
                            enemy?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - contactDur) * 0.85f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float pz = Mathf.Lerp(pStart.z, -1.65f, fU);
                    float py = Mathf.Lerp(pStart.y, 0f, Mathf.Clamp01(fU * 2.2f));
                    float ez = Mathf.Lerp(eStart.z, 1.35f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, py, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("attack_1", Mathf.Lerp(0.18f, 0.56f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: false, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.060f, branchAccent);
                    }
                }

                fc.Position = dir.Stage(new Vector3(3.85f, 1.24f, 0.25f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.30f));
                fc.Fov = 44.0f;
                fc.RollDeg = 1.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.06f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        void StepBeat7EnemyMysticEyes(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, bool phaseChanged, ref TohnoQteFrameCamera fc)
        {
            // Act 7 [W · DEF]: Reverse Mirror Portrait! ENEMY TOHNO takes off his glasses (morph + centered Mystic Eye halo),
            // then charges Nanaya with a cyan/crimson Death-Line lunge -> Nanaya intercepts with grounded high side-kick (spell_channel_two)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!cue1Done && t >= 0.16f)
            {
                cue1Done = true;
                dir.GlassesOffActive = true;
                // Place Mystic Eye dead-center along the midpoint portrait camera->Enemy-Tohno-head ray (zero edge clipping!).
                Vector3 camPortrait = new Vector3(0.75f, 1.48f, 0.40f);
                Vector3 headRef = new Vector3(0f, 1.54f, 1.85f);
                Vector3 behindDir = (headRef - camPortrait).normalized;
                Vector3 irisPos = headRef + behindDir * 2.25f;
                Quaternion irisFaceCam = Quaternion.FromToRotation(Vector3.up, -behindDir);
                dir.SpawnFx(owner, unit, MdxMysticEyeIris, 0.58f, irisPos, irisFaceCam, 0.90f);
                dir.SpawnFx(owner, unit, MdxGroundRing, 0.46f, new Vector3(0f, 0.06f, 1.85f), FaceLeft, 1.35f, TohnoCyan);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.85f), TohnoCyan, 1.85f);
                dir.PlaySfx2D(SfxFlash, 1.00f);
                dir.TriggerFlash(new Color(0.24f, 0.94f, 1.00f, 0.36f), new Color(0.24f, 0.94f, 1.00f, 0f), 0.18f);
                FollowCamera.Shake(1.60f, 0.13f);
            }

            if (!cue2Done && t >= 0.78f)
            {
                cue2Done = true;
                dir.AllowMorphGlassesProp = false;
                dir.PlaySfx2D(SfxQuickWhoosh, 0.65f);
            }

            float pz = -2.05f;
            float ez = 1.85f;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                if (t < 0.78f)
                {
                    if (t < 0.54f)
                        enemy?.SampleChoreoPose("morph", 0.56f + t * 1.65f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: dir.GlassesOffActive, allowMorphProp: true, blendSec: 0f);
                    else
                        enemy?.SampleChoreoPose("stand_alternate", 0.20f + (t - 0.54f) * 0.70f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: true, blendSec: 0.14f);
                    player?.SampleChoreoPose("spell_slam_one", 0.14f + t * 0.22f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.12f);
                    fc.VfxTimeScale = 1.0f;
                }
                else
                {
                    float chargeT = t - 0.78f;
                    float preBtSpan = Mathf.Max(0.05f, beat.WindowStart - 0.78f);
                    float chargeVis = chargeT <= preBtSpan ? chargeT : preBtSpan + (chargeT - preBtSpan) * BulletTimeScale;
                    float maxVis = preBtSpan + Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart) * BulletTimeScale;
                    float chargeU = Mathf.Clamp01(chargeVis / Mathf.Max(0.08f, maxVis));

                    pz = Mathf.Lerp(-2.05f, -1.20f, chargeU * 0.55f);
                    ez = Mathf.Lerp(1.85f, -0.18f, chargeU);
                    enemy?.SampleChoreoPose(inBT ? "spell_four" : "walk", inBT ? 0.10f + (t - beat.WindowStart) * BulletTimeScale * 0.55f : chargeVis * 2.15f,
                        new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: !inBT, sealsRemoved: true, blendSec: 0.08f);
                    player?.SampleChoreoPose("spell_four", Mathf.Lerp(0.08f, 0.22f, chargeU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);

                    fc.HasPromptWorld = true;
                    fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                    if (!inBT && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.070f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.44f, 0.22f);
                    }
                    fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
                }
            }
            else
            {
                const float contactDur = 0.060f;
                const float hitStopDur = 0.062f;
                float followSpan = Mathf.Max(0.24f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, -1.50f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, -0.25f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / contactDur);
                        pz = Mathf.Lerp(pStart.z, -0.76f, sU);
                        ez = Mathf.Lerp(eStart.z, 0.18f, sU);
                        // Razor-sharp forward dagger counter-lunge (spell_four @0.42 s, dz=+0.93 m) clashing head-on with Awakened Tohno!
                        player?.SampleChoreoPose("spell_four", Mathf.Lerp(0.22f, 0.42f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_four", Mathf.Lerp(0.24f, 0.42f, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        pz = Mathf.Lerp(-0.76f, -1.18f, fU);
                        ez = Mathf.Lerp(0.18f, 1.85f, fU);
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_four", 0.42f, new Vector3(0f, 0f, -0.76f), new Vector3(0f, 0f, 0.18f), blendSec: 0f);
                            enemy?.SampleChoreoPose("spell_four", 0.42f, new Vector3(0f, 0f, 0.18f), new Vector3(0f, 0f, -0.76f), sealsRemoved: true, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose("spell_four", 0.42f, new Vector3(0f, 0f, -0.76f), new Vector3(0f, 0f, 0.18f), blendSec: 0.02f);
                            enemy?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, 0.18f), new Vector3(0f, 0f, -0.76f), sealsRemoved: true, blendSec: 0.03f);
                        }
                        else
                        {
                            player?.SampleChoreoPose("spell_four", Mathf.Lerp(0.42f, 0.48f, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                            enemy?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - contactDur) * 0.85f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    pz = Mathf.Lerp(pStart.z, -2.05f, fU);
                    ez = Mathf.Lerp(eStart.z, 1.35f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("spell_four", 0.42f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            if (t < 0.78f)
            {
                float pU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.74f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.80f, 1.48f, 0.30f), new Vector3(0.70f, 1.48f, 0.48f), pU));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.54f, 1.85f));
                fc.Fov = Mathf.Lerp(36.0f, 32.5f, pU);
                fc.RollDeg = 1.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonDim = 0.0f;
            }
            else
            {
                float pullU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.78f) / 0.28f));
                Vector3 chasePos = new Vector3(3.45f, 1.24f, (pz + ez) * 0.5f - 0.35f);
                Vector3 chaseLook = new Vector3(0f, 1.18f, (pz + ez) * 0.5f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.70f, 1.48f, 0.48f), chasePos, pullU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.54f, 1.85f), chaseLook, pullU));
                fc.Fov = Mathf.Lerp(32.5f, 44.0f - dir.BulletTimeBlend * 3.0f, pullU);
                fc.RollDeg = Mathf.Lerp(1.5f, -3.2f, pullU);
                fc.SmoothRate = dir.IsPaused ? 0f : 13f;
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
            // Act 8 [Q · DEF]: Awakened Tohno rushes with Death-Line cleave (spell_one_alternate @1.84 s) ->
            //   Nanaya parries cleanly and immediately executes the EXACT jo_fbt G4 Opener (spell_throw_four backward
            //   ghost-slide + alpha fade 1 -> 0 into the shadow void, transitioning straight into Interactive G4 Acts 9–12!).
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float pz, ez;

                if (!inBT)
                {
                    float u = EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowStart)));
                    pz = Mathf.Lerp(beatStartPlayerPos.z, -0.95f, u);
                    ez = Mathf.Lerp(beatStartEnemyPos.z, 0.45f, u);
                    enemy?.SampleChoreoPose("walk", visT * 1.90f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: true, sealsRemoved: true, blendSec: 0.08f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.075f;
                        dir.SpawnGhost(owner, entryIndex, enemy, TohnoGhostTint, TohnoGhostGlow, 0.40f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    pz = Mathf.Lerp(-0.95f, -0.82f, btU);
                    ez = Mathf.Lerp(0.45f, 0.05f, btU);
                    enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.36f, 1.66f, btU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                }

                player?.SampleChoreoPose("spell_three", 0.30f + visT * 0.25f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.10f);

                fc.Position = dir.Stage(new Vector3(3.45f, 1.22f, -0.20f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, -0.15f));
                fc.Fov = 42.5f - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = -3.4f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonYawDeg = -2f;
                fc.MoonScale = 1.10f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.058f;
                const float hitStopDur = 0.060f;
                Vector3 pStart = hasResolvedPose ? resolvedPlayerPos : new Vector3(0f, 0f, -0.82f);
                Vector3 eStart = hasResolvedPose ? resolvedEnemyPos : new Vector3(0f, 0f, 0.05f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = EaseOutQuad(afterVisT / contactDur);
                        float pz = Mathf.Lerp(pStart.z, -0.68f, sU);
                        float ez = Mathf.Lerp(eStart.z, 0.20f, sU);
                        // Crisp deflection clash before vanishing into G4!
                        player?.SampleChoreoPose("spell_three", Mathf.Lerp(0.46f, 0.70f, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.04f);
                        enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.66f, 1.84f, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.04f);
                        fc.Position = dir.Stage(new Vector3(3.35f, 1.20f, -0.20f));
                        fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, -0.15f));
                        fc.Fov = 41.5f;
                        fc.RollDeg = -2.2f;
                    }
                    else
                    {
                        if (!impactFired)
                        {
                            player?.SampleChoreoPose("spell_three", 0.70f, new Vector3(0f, 0f, -0.68f), new Vector3(0f, 0f, 0.20f), blendSec: 0f);
                            enemy?.SampleChoreoPose("spell_one_alternate", 1.84f, new Vector3(0f, 0f, 0.20f), new Vector3(0f, 0f, -0.68f), sealsRemoved: true, blendSec: 0f);
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }

                        // Authentic jo_fbt G4 Opener (Act1Opener): spell_throw_four rapid backward slide (-0.68 -> -3.10 m) leaving shadow ghosts + fading into the dark void!
                        float vanT = afterVisT - contactDur;
                        if (!cue2Done && vanT >= 0.12f)
                        {
                            cue2Done = true;
                            // Iconic jo_fbt G4 start monologue (QY_YX_HG1, 4.31 s) plays uninterrupted through Act 8 vanish & Act 9!
                            // Use clean shadow-vanish whoosh (LTL-SC) here — NEVER 4.57 s YY-F2!
                            dir.PlayVoice2D(SfxVoiceG4Start, 0.98f);
                            dir.PlaySfx2D(SfxDash, 0.70f);
                            dir.SpawnFx(owner, unit, MdxBlackBlink, 0.55f, new Vector3(0f, 0.14f, -1.60f), FaceRight, 1.40f);
                            dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.58f, new Vector3(0f, 0.65f, -1.60f), FaceRight, 1.25f);
                            dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 0.20f), NanayaViolet, 1.75f);
                        }

                        float slideU = EaseOutQuad(Mathf.Clamp01(vanT / 0.44f));
                        float pz = Mathf.Lerp(-0.68f, -3.10f, slideU);
                        float ez = Mathf.Lerp(0.20f, 0.20f, slideU); // Tohno stays locked in the arena center for G4!
                        float fadeU = Mathf.Clamp01((vanT - 0.18f) / 0.48f);
                        float pAlpha = 1f - fadeU;

                        player?.SetAlpha(pAlpha, pAlpha < 0.99f ? NanayaGhostTint : (Color?)null);
                        if (pAlpha > 0.01f)
                            player?.SampleChoreoPose("spell_throw_four", Mathf.Lerp(0.06f, 1.15f, Mathf.Clamp01(vanT / 0.65f)), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.08f);
                        if (vanT < 0.32f)
                            enemy?.SampleChoreoPose("stand_hit_1", 0.04f + vanT * 0.75f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -2.5f), sealsRemoved: true, blendSec: 0.08f);
                        else
                        {
                            // Isolated Tohno drops into tense defensive crouch, scanning the dark void as Nanaya disappears!
                            float lookSide = vanT < 0.56f ? -2.5f : 2.5f;
                            enemy?.SampleChoreoPose("spell_channel_four", 0.22f + (vanT - 0.32f) * 0.28f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, lookSide), sealsRemoved: true, blendSec: 0.14f);
                        }

                        if (pAlpha > 0.15f && !inHitStop && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.055f;
                            dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.55f * pAlpha, 0.34f);
                        }

                        // Pull into G4 opener horizontal wide shot centered on isolated Tohno as Nanaya dissolves into shadow!
                        float camU = TohnoQteDirectorView.EaseInOutCubic(Mathf.Clamp01(vanT / 0.65f));
                        fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.35f, 1.20f, -0.20f), new Vector3(4.10f, 1.42f, -0.95f), camU));
                        fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.18f, -0.15f), new Vector3(0f, 1.16f, 0.20f), camU));
                        fc.Fov = Mathf.Lerp(41.5f, 45.5f, camU);
                        fc.RollDeg = Mathf.Lerp(-2.2f, 0f, camU);
                        fc.MoonScale = Mathf.Lerp(1.10f, 1.18f, camU);
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float pz = Mathf.Lerp(pStart.z, -2.00f, fU);
                    float ez = Mathf.Lerp(eStart.z, 0.20f, fU);
                    player?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), blendSec: 0.06f);
                    enemy?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.66f, 2.05f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: true, blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                    // Even on a missed Beat 8, Nanaya retreats cleanly into shadows at the end so Beat 9 G4 begins seamlessly!
                    if (fU > 0.62f)
                        player?.SetAlpha(1f - Mathf.Clamp01((fU - 0.62f) / 0.36f), NanayaGhostTint);
                    fc.Position = dir.Stage(new Vector3(3.85f, 1.32f, -0.50f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.20f));
                    fc.Fov = 44.5f;
                    fc.RollDeg = 2.0f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        // =========================================================================
        // CLEAN VIOLET-STEEL & DEATH-LINE IMPACT DISPATCHER (Acts 1–8 + G4 Miss)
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

            // Clamp spark contact strictly inside the true blade gap between the two chests!
            Vector3 delta = eChest - pChest;
            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            float dist = horiz.magnitude;
            Vector3 dirFwd = dist > 0.05f ? horiz / dist : Vector3.forward;
            Vector3 rawHit = isHit ? Vector3.Lerp(pHand, Vector3.Lerp(eHand, eChest, 0.55f), 0.48f) : Vector3.Lerp(eChest, pChest, 0.55f);
            float proj = Vector3.Dot(rawHit - pChest, dirFwd);
            float clampedProj = isHit
                ? Mathf.Clamp(proj, Mathf.Min(0.32f, dist * 0.45f), Mathf.Max(0.36f, dist - 0.14f))
                : Mathf.Clamp(proj, 0.12f, Mathf.Max(0.18f, dist * 0.50f));
            Vector3 hitWorld = pChest + dirFwd * clampedProj;
            hitWorld.y = Mathf.Clamp(rawHit.y, TohnoQteArenaView.StageOrigin.y + 0.86f, TohnoQteArenaView.StageOrigin.y + 1.44f);
            Vector3 hitLocal = hitWorld - TohnoQteArenaView.StageOrigin;
            Vector3 rippleLocal = new Vector3(hitLocal.x, 0f, hitLocal.z);

            if (isHit)
            {
                dir.TriggerCrashZoom(isPerfect ? -5.8f : -4.2f, 0.18f);

                switch (phase)
                {
                    case TohnoQtePhase.Beat1:
                        // Act 1 [W · OFF]: Predatory forward thrust — violet pierce beam + crescent + crisp dagger slice (no heavy G4 boom yet!)
                        SpawnNanayaPierceBeam(dir, hitLocal, FaceRight, 0.86f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 80f, scale: 1.58f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.80f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.48f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.45f : 1.10f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.96f);
                        dir.PlaySfx2D(SfxBladeCut, 0.84f);
                        break;

                    case TohnoQtePhase.Beat2:
                        // Act 2 [Q · DEF]: Crisp spinning parry — steel flash bar + sparks + pure blade-on-blade clash!
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: -32f, scale: 1.12f, NanayaViolet);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.84f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.52f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.45f : 1.10f);
                        dir.PlaySfx2D(SfxSlashHit1, 0.96f);
                        dir.PlaySfx2D(SfxSlashHit2, 0.86f);
                        break;

                    case TohnoQtePhase.Beat3:
                        // Act 3 [E · OFF]: Grounded high martial-arts side-kick — pure kinetic sonic shockwaves + heavy kick thud (ZERO blade SFX!)
                        dir.SpawnFxWorld(MdxSonicRing, 0.26f, hitWorld, FaceRight, 0.76f, NanayaViolet);
                        dir.SpawnFxWorld(MdxSonicRing, 0.22f, hitWorld + new Vector3(0f, 0f, 0.18f), Quaternion.Euler(0f, 90f, 0f), 0.58f, SteelSilver);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.26f, hitWorld, FaceRight, 0.78f);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.38f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceRight, 1.38f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.65f : 1.25f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.96f);
                        dir.PlaySfx2D(SfxHeavyGraze, 0.86f);
                        break;

                    case TohnoQtePhase.Beat4:
                        // Act 4 [W · OFF]: Wide over-the-shoulder horizontal cleave — sweeping crescent + violet air-cut + crisp slash!
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 84f, scale: 1.72f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.36f, hitWorld + new Vector3(0f, 0.08f, 0f), FaceRight, 1.15f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.82f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.50f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.55f : 1.15f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.96f);
                        dir.PlaySfx2D(SfxStrikeCrisp, 0.90f);
                        break;

                    case TohnoQtePhase.Beat5:
                        // Act 5 [Q · DEF]: Duck under Tohno's kick + upward counter-slash — crisp angled blade arc + sharp steel cut!
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 54f, scale: 1.64f);
                        dir.SpawnFxWorld(MdxSonicRing, 0.22f, hitWorld, FaceRight, 0.62f, TohnoCyan);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.84f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceRight, 0.52f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.60f : 1.20f);
                        dir.PlaySfx2D(SfxBladeCut, 0.96f);
                        dir.PlaySfx2D(SfxHeavyGraze, 0.84f);
                        break;

                    case TohnoQtePhase.Beat6:
                        // Act 6 [E · OFF]: Sensaa vertical plunge — diagonal air-cut + violet crescent + floor shock ring!
                        dir.SpawnFxWorld(MdxCutViolet, 0.38f, hitWorld, Quaternion.Euler(24f, 0f, 0f), 1.22f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 68f, scale: 1.66f);
                        dir.SpawnFxWorld(MdxSonicRing, 0.24f, hitWorld, Quaternion.Euler(90f, 0f, 0f), 0.72f, NanayaViolet);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.84f);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.40f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceRight, 1.40f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.65f : 1.25f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.98f);
                        dir.PlaySfx2D(SfxSlashHit2, 0.88f);
                        break;

                    case TohnoQtePhase.Beat7:
                        // Act 7 [W · DEF]: Head-on clash against Awakened Tohno's first cyan Death-Line!
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.40f, hitWorld, Quaternion.Euler(0f, 0f, -18f), 1.32f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.38f, hitWorld + new Vector3(0f, 0.06f, 0f), FaceRight, 1.22f);
                        SpawnNanayaCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 80f, scale: 1.60f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.84f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceRight, 0.54f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.85f : 1.40f);
                        dir.PlaySfx2D(SfxDeathLine, 0.96f);
                        dir.PlaySfx2D(SfxNanayaCut, 0.92f);
                        break;

                    case TohnoQtePhase.Beat8:
                        // Act 8 [Q · DEF]: Escalation climax — heavy G4 steel resonance (QY-ClaHit) deflecting twin Death-Lines before vanishing!
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.38f, hitWorld, Quaternion.Euler(0f, 0f, 18f), 1.30f);
                        dir.SpawnFxWorld(MdxDeathLineRed, 0.36f, hitWorld + new Vector3(0f, 0.12f, 0.14f), Quaternion.Euler(0f, 0f, -16f), 1.15f);
                        dir.SpawnFxWorld(MdxCutViolet, 0.42f, hitWorld + new Vector3(0f, 0.10f, 0f), FaceRight, 1.35f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceRight, 0.86f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceRight, 0.56f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, NanayaViolet, isPerfect ? 1.90f : 1.45f);
                        dir.PlaySfx2D(SfxClaHit, 0.98f);
                        dir.PlaySfx2D(SfxDeathLine, 0.88f);
                        break;
                }

                dir.SpawnGhost(owner, entryIndex, player, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.24f);
                dir.TriggerFlash(
                    isPerfect ? new Color(1.00f, 0.92f, 0.70f, 0.32f) : new Color(0.84f, 0.32f, 1.00f, 0.24f),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                    isPerfect ? 0.15f : 0.12f);
                FollowCamera.Shake(isPerfect ? 2.40f : 1.65f, isPerfect ? 0.15f : 0.11f);
            }
            else
            {
                dir.TriggerCrashZoom(-3.2f, 0.15f);
                SpawnTohnoCrescent(dir, hitWorld, yawDeg: 180f, rollDeg: -80f, scale: 1.65f);
                if (phase >= TohnoQtePhase.Beat7)
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.42f, hitWorld, Quaternion.Euler(0f, 0f, -18f), 1.35f);
                else
                    dir.SpawnFxWorld(MdxCoarseBlue, 0.34f, hitWorld, FaceLeft * Quaternion.Euler(0f, 0f, 90f), 0.92f);
                dir.SpawnFxWorld(MdxBloodSlash, 0.44f, hitWorld, FaceLeft, 1.30f);
                dir.Arena.TriggerImpactRipple(rippleLocal, CrimsonDanger, 1.45f);
                dir.PlaySfx2D(phase >= TohnoQtePhase.Beat7 ? SfxDeathLine : SfxBladeCut, 0.96f);
                dir.PlaySfx2D(SfxHeavyGraze, 0.86f);
                dir.TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.46f), new Color(0.18f, 0f, 0.04f, 0f), 0.20f);
                FollowCamera.Shake(2.40f, 0.16f);
            }
        }

        // =========================================================================
        // CLEAN CALIBRATED VFX HELPERS
        // =========================================================================

        static float WarpPreResolveTime(float elapsed, float windowStart) =>
            elapsed <= windowStart ? elapsed : windowStart + (elapsed - windowStart) * BulletTimeScale;

        static float EaseOutQuad(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x);
        }

        static void SpawnNanayaCrescent(TohnoQteDirectorView dir, Vector3 worldPos, float yawDeg, float rollDeg, float scale)
        {
            dir.SpawnFxWorld(MdxSlashNanaya, 0.34f, worldPos, Quaternion.Euler(0f, yawDeg, rollDeg), scale);
        }

        static void SpawnTohnoCrescent(TohnoQteDirectorView dir, Vector3 worldPos, float yawDeg, float rollDeg, float scale)
        {
            dir.SpawnFxWorld(MdxSlashBlue, 0.34f, worldPos, Quaternion.Euler(0f, yawDeg, rollDeg), scale);
        }

        static void SpawnNanayaPierceBeam(TohnoQteDirectorView dir, Vector3 localPos, Quaternion rot, float scale)
        {
            Vector3 origin = localPos + (rot * Vector3.forward) * (CoarseVioletBeamLead * scale);
            dir.SpawnFxWorld(MdxCoarseViolet, 0.34f, TohnoQteArenaView.StageOrigin + origin, rot * Quaternion.Euler(0f, 0f, 90f), scale);
        }

        static void SpawnFlashBar(TohnoQteDirectorView dir, UnitViews owner, Unit unit, Vector3 centerLocal, float yawDeg, float rollDeg, float scale, Color tint)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, rollDeg);
            dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.24f, centerLocal - rot * Vector3.up * (DimensionSlashPivotY * scale), rot, scale, tint);
        }
    }
}
