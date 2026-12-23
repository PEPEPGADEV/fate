using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Live camera + compositional Blood Moon + 3D prompt anchor bundle produced per frame by a QTE choreography.
    /// </summary>
    internal struct TohnoQteFrameCamera
    {
        public Vector3 Position;
        public Vector3 LookTarget;
        public float Fov;
        public float RollDeg;
        public float SmoothRate;
        public bool SnapImmediate;
        public float MoonYawDeg;
        public float MoonPitchDeg;
        public float MoonScale;
        public float MoonDim;
        public bool HasPromptWorld;
        public Vector3 PromptWorldPos;
        /// <summary>Optional unified choreography time scale (&gt;= 0) for QTE VFX synced to actor sampling.</summary>
        public float VfxTimeScale;
        /// <summary>0 = normal Mindscape lighting; 0..1 shifts key light to crisp neutral anime studio illumination.</summary>
        public float StudioKeyBoost;
        /// <summary>0 = normal crimson moon rim &amp; point accents; 1 = suppress moon rim during anime cut-ins.</summary>
        public float RimSuppress;
        /// <summary>Extra neutral ambient fill (0..1) for bright white-speedline anime close-ups.</summary>
        public float AmbientBoost;
        /// <summary>0 = normal QTE BGM volume; 1 = silence primary BGM for dramatic void/extinguish beats.</summary>
        public float BgmDuck;
        /// <summary>Optional secondary BGM resource subpath (e.g. Tohno's theme taking over mid-movie via smooth crossfade).</summary>
        public string BgmOverrideTrack;
        /// <summary>0..1 equal-power crossfade blend from primary BGM (0) to <see cref="BgmOverrideTrack"/> (1).</summary>
        public float BgmOverrideBlend;
        /// <summary>Playback start offset in seconds for <see cref="BgmOverrideTrack"/> (e.g. skipping leading silence).</summary>
        public float BgmOverrideStartTime;
        /// <summary>Relative gain scale (&lt;= 0 defaults to 1.0) to match perceived loudness across tracks.</summary>
        public float BgmOverrideGainScale;
        /// <summary>0..1 graceful end-of-movie fade-out across all active movie BGM layers.</summary>
        public float BgmOutroFade;
    }

    /// <summary>
    /// Interactive anime cinematic director for Tohno Shiki's isolated Mindscape evolution QTE trials
    /// (local owning player only). Owns <see cref="TohnoQteArenaView"/>, actor rigs (<see cref="TohnoQteActor"/>),
    /// 2D non-spatial BGM/SFX + dedicated interruptible voice channel, bullet-time-synced WC3 MDX VFX,
    /// live 3D-projected timing-ring anchors, and camera routing across all three routes:
    /// <list type="bullet">
    /// <item><see cref="TohnoQteOpponent.EnemyNanaya"/> (<c>qiye1.fbx</c>): delegated to <see cref="TohnoQteNanayaChoreography"/> (5-act + Clash "Battle of Two Selves").</item>
    /// <item><see cref="TohnoQteOpponent.EnemyTohno"/> (<c>toono_shiki2.fbx</c>): True Tohno mirror duel.</item>
    /// <item><see cref="TohnoQteOpponent.EnemyBoth"/> (<c>qiye1.fbx</c> + <c>toono_shiki2.fbx</c>): Satsujinki 2v1 crucible.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteDirectorView
    {
        // Shared interim MDX & audio paths for EnemyTohno / EnemyBoth + Clash taps
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxSlashBlue = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxPurpleSlash = "war3mapimported/az_dg01_zi.mdx";
        const string MdxDarkSlash = "war3mapimported/wos_vfx_darkslash.mdx";
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxZhanjiBlue = "war3mapimported/zhanji-blue-shu.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxDeathLineSlice = "war3mapimported/re1.mdx";
        const string MdxKuriyama = "war3mapimported/kuriyamaq.mdx";

        const string SfxQteBgm = "TohnoShiki/QY-CusBGM6";
        const string SfxMovieNanayaBgm = "TohnoShiki/MovieNanayaBgm";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxBladeCut = "TohnoShiki/214-KJ";
        const string SfxClaHit = "TohnoShiki/QY-ClaHit";
        const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        const string SfxClaHit18 = "TohnoShiki/QY-ClaHit18";
        const string SfxClaHit21 = "TohnoShiki/QY-ClaHit21";
        const string SfxClaHit22 = "TohnoShiki/QY-ClaHit22";
        const string SfxClaHit23 = "TohnoShiki/QY-ClaHit23";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxDeathLine = "TohnoShiki/YY-GQG";
        const string SfxFinishBurst = "TohnoShiki/YY-F3";
        const string SfxNanayaCut = "TohnoShiki/QY-F";
        const string SfxHeavyGraze = "TohnoShiki/ZQ";

        static readonly string[] ClashSfxCycle =
        {
            SfxClaHit, SfxClaHit2, SfxClaHit18, SfxClaHit21, SfxClaHit22, SfxClaHit23,
        };

        static readonly Color TohnoGlowCol = new Color(0.24f, 0.88f, 1.00f, 1f);
        static readonly Color DualAccent = new Color(1.00f, 0.16f, 0.26f, 1f);
        static readonly Color NanayaAccent = new Color(0.78f, 0.24f, 1.00f, 1f);
        static readonly Color TrueTohnoAccent = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.94f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.56f, 0.92f, 1f);

        struct QteFxEntry
        {
            public VfxPlayer.Effect Effect;
            public Transform Attachment;
            public Vector3 LocalOffset;
            public Quaternion RotOffset;
            public bool FollowRotation;
            public float Remaining;
            public float Age;
        }

        const float HitStopFxSnapOpenWindow = 0.072f;
        const float PostMovieFadeDuration = 2.60f;

        internal const float BulletTimeAnimRate = 0.34f;
        internal const float FarClipMindscape = 180f;
        // Verified tight blade-lock distance: Tohno attack_alternate@0.36 (+8 deg lean) crosses blades cleanly with Nanaya spell_slam_three@0.34 without shoulder overlap!
        internal const float ClashHalfSeparation = 0.78f;

        readonly TohnoQteArenaView arena = new TohnoQteArenaView();
        readonly TohnoQteNanayaChoreography nanayaChoreo = new TohnoQteNanayaChoreography();
        readonly TohnoQteTohnoChoreography tohnoChoreo = new TohnoQteTohnoChoreography();
        readonly TohnoLastArcMovieChoreography lastArcMovie = new TohnoLastArcMovieChoreography();
        readonly List<QteFxEntry> activeFx = new List<QteFxEntry>(32);
        static readonly Dictionary<string, AudioClip> AudioCache = new Dictionary<string, AudioClip>(36);

        TohnoQteActor tohnoActor;
        TohnoQteActor enemyActor;
        TohnoQteActor secondaryEnemyActor;
        TohnoQteActor decoyActor;
        TohnoQteOpponent spawnedOpponent;

        GameObject sfxHost;
        AudioSource sfxSource;
        AudioSource voiceSource;
        AudioSource bgmPrimarySource;
        AudioSource bgmCrossfadeSource;

        bool active;
        bool isPaused;
        bool comboMusicStarted;
        bool bgmCrossfadePlaying;
        string activePrimaryBgmPath;
        string activeCrossfadeTrack;
        float lastAppliedPrimaryGain = 1f;
        float lastAppliedCrossfadeGain = 1f;
        bool lingeringBgmActive;
        AudioSource lingeringBgmSource;
        float lingeringBgmStartGain;
        float lingeringBgmElapsed;
        bool ownsScreenFlash;
        bool glassesOffActive;
        bool allowMorphGlassesProp;
        TohnoQtePhase lastPhase;
        int lastJudgeSeq;
        int lastClashTapSeq;
        int clashSfxCursor;
        float hitStopRemaining;
        float bulletTimeBlend;
        float impactZoomFov;
        float impactZoomRemaining;
        float impactZoomDuration;
        float smoothedClashMeter = 0.42f;
        float clashPushKick;
        float clashSparkTimer;
        bool lastBeatWasHit;
        UnitViews.Entry lastEntry;
        UnitViews lastOwner;
        int lastEntryIndex = -1;
        bool hasLiveCam;
        Vector3 liveCamPos;
        Vector3 liveCamLook;
        float liveCamFov = 44f;
        float liveCamRoll;
        float bgmDuckSmoothed;
        Vector3 activeStageOrigin = TohnoQteArenaView.StageOrigin;

        public bool IsActive => active;
        public bool IsMusicActive =>
            (active && (comboMusicStarted || bgmCrossfadePlaying))
            || (lingeringBgmActive && lingeringBgmSource != null && (lingeringBgmSource.isPlaying || isPaused));
        internal Vector3 ActiveStageOrigin => activeStageOrigin;

        internal TohnoQteArenaView Arena => arena;
        internal TohnoQteActor TohnoActor => tohnoActor;
        internal TohnoQteActor EnemyActor => enemyActor;
        internal TohnoQteActor SecondaryEnemyActor => secondaryEnemyActor;
        internal TohnoQteActor DecoyActor => decoyActor;
        internal bool IsPaused => isPaused;
        internal bool GlassesOffActive { get => glassesOffActive; set => glassesOffActive = value; }
        internal bool AllowMorphGlassesProp { get => allowMorphGlassesProp; set => allowMorphGlassesProp = value; }
        internal float HitStopRemaining { get => hitStopRemaining; set => hitStopRemaining = value; }
        internal float BulletTimeBlend => bulletTimeBlend;
        internal float SmoothedClashMeter => smoothedClashMeter;
        internal float ClashPushKick => clashPushKick;
        internal bool LastBeatWasHit => lastBeatWasHit;

        public void OnPauseChanged(bool paused)
        {
            isPaused = paused;
            tohnoActor?.SetPaused(paused);
            enemyActor?.SetPaused(paused);
            secondaryEnemyActor?.SetPaused(paused);
            decoyActor?.SetPaused(paused);
            tohnoChoreo.OnPauseChanged(paused);
            if (sfxSource != null)
            {
                if (paused) sfxSource.Pause();
                else sfxSource.UnPause();
            }
            if (voiceSource != null)
            {
                if (paused) voiceSource.Pause();
                else voiceSource.UnPause();
            }
            if (comboMusicStarted && bgmPrimarySource != null)
            {
                if (paused) bgmPrimarySource.Pause();
                else bgmPrimarySource.UnPause();
            }
            if (bgmCrossfadePlaying && bgmCrossfadeSource != null)
            {
                if (paused) bgmCrossfadeSource.Pause();
                else bgmCrossfadeSource.UnPause();
            }
            if (lingeringBgmActive && lingeringBgmSource != null)
            {
                if (paused) lingeringBgmSource.Pause();
                else lingeringBgmSource.UnPause();
            }
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            _ = owner;
            _ = prev;
            if (active)
                lastEntry = next;
        }

        public void OnLateUpdate()
        {
            if (!active) return;
            tohnoActor?.ApplyHeadGear(glassesOffActive, allowMorphGlassesProp);
            if (enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Tohno)
                enemyActor.ApplyHeadGear(glassesOffActive, allowMorphGlassesProp);
            if (secondaryEnemyActor != null && secondaryEnemyActor.RigKind == TohnoQteRigKind.Tohno)
                secondaryEnemyActor.ApplyHeadGear(glassesOffActive);
        }

        public void ExitMoviePreserveBgm()
        {
            if (active)
                Reset(destroyImmediate: false, preserveLingeringBgm: true);
        }

        public void StopLingeringBgm()
        {
            if (lingeringBgmSource != null && lingeringBgmSource.isPlaying)
                lingeringBgmSource.Stop();
            lingeringBgmActive = false;
            lingeringBgmSource = null;
            lingeringBgmStartGain = 0f;
            lingeringBgmElapsed = 0f;
        }

        public void StepLingeringBgm()
        {
            if (!lingeringBgmActive)
                return;
            if (lingeringBgmSource == null || !GameSettings.Current.MusicEnabled)
            {
                StopLingeringBgm();
                return;
            }
            if (isPaused || VfxPlayer.Paused)
                return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f);
            float baseVol = GameSettings.Current.MusicVolume * 0.65f;

            // Gentle ease-out fade tail after Movie 1, QTE, or early-exited Movie 2 ends (never cuts off abruptly).
            lingeringBgmElapsed += dt;
            float u = Mathf.Clamp01(lingeringBgmElapsed / PostMovieFadeDuration);
            float remain = 1f - u;
            lingeringBgmSource.volume = baseVol * lingeringBgmStartGain * (remain * remain);
            if (u >= 1f || !lingeringBgmSource.isPlaying)
                StopLingeringBgm();
        }

        public void Reset(bool destroyImmediate) => Reset(destroyImmediate, preserveLingeringBgm: false);

        void Reset(bool destroyImmediate, bool preserveLingeringBgm)
        {
            nanayaChoreo.Reset(destroyImmediate);
            tohnoChoreo.Reset(destroyImmediate);
            lastArcMovie.Reset(destroyImmediate);
            arena.SetBackdropVisible(true);
            QteTrialOverlay.ClearLivePromptAnchor();

            if (!destroyImmediate && preserveLingeringBgm && GameSettings.Current.MusicEnabled)
            {
                AudioSource tailSrc = null;
                float tailGain = 0f;
                if (bgmCrossfadePlaying && bgmCrossfadeSource != null && bgmCrossfadeSource.isPlaying && lastAppliedCrossfadeGain > 0.01f)
                {
                    tailSrc = bgmCrossfadeSource;
                    tailGain = lastAppliedCrossfadeGain;
                    if (bgmPrimarySource != null && bgmPrimarySource.isPlaying) bgmPrimarySource.Stop();
                }
                else if (comboMusicStarted && bgmPrimarySource != null && bgmPrimarySource.isPlaying && lastAppliedPrimaryGain > 0.01f)
                {
                    tailSrc = bgmPrimarySource;
                    tailGain = lastAppliedPrimaryGain;
                    if (bgmCrossfadeSource != null && bgmCrossfadeSource.isPlaying) bgmCrossfadeSource.Stop();
                }

                if (tailSrc != null)
                {
                    lingeringBgmActive = true;
                    lingeringBgmSource = tailSrc;
                    lingeringBgmStartGain = tailGain;
                    lingeringBgmElapsed = 0f;
                }
                else
                {
                    StopLingeringBgm();
                    if (bgmPrimarySource != null && bgmPrimarySource.isPlaying) bgmPrimarySource.Stop();
                    if (bgmCrossfadeSource != null && bgmCrossfadeSource.isPlaying) bgmCrossfadeSource.Stop();
                }
            }
            else
            {
                StopLingeringBgm();
                if (bgmPrimarySource != null) bgmPrimarySource.Stop();
                if (bgmCrossfadeSource != null) bgmCrossfadeSource.Stop();
            }

            if (comboMusicStarted && lastEntry?.ComboMusic != null)
                lastEntry.ComboMusic.Stop();
            comboMusicStarted = false;
            activePrimaryBgmPath = null;
            bgmCrossfadePlaying = false;
            activeCrossfadeTrack = null;
            lastAppliedPrimaryGain = 1f;
            lastAppliedCrossfadeGain = 1f;

            if (sfxSource != null) sfxSource.Stop();
            if (voiceSource != null) voiceSource.Stop();
            if (destroyImmediate && sfxHost != null)
            {
                DestroyObj(sfxHost, true);
                sfxHost = null;
                sfxSource = null;
                voiceSource = null;
                bgmPrimarySource = null;
                bgmCrossfadeSource = null;
            }

            if (ownsScreenFlash)
            {
                ownsScreenFlash = false;
                GameHud.ClearScreenFlash();
            }

            StopAllEffects(destroyImmediate);

            if (tohnoActor != null) { tohnoActor.Dispose(destroyImmediate); tohnoActor = null; }
            if (enemyActor != null) { enemyActor.Dispose(destroyImmediate); enemyActor = null; }
            if (secondaryEnemyActor != null) { secondaryEnemyActor.Dispose(destroyImmediate); secondaryEnemyActor = null; }
            if (decoyActor != null) { decoyActor.Dispose(destroyImmediate); decoyActor = null; }
            spawnedOpponent = TohnoQteOpponent.None;

            if (destroyImmediate)
            {
                arena.Dispose(immediate: true);
                TohnoMansionMovieStage.DisposeSharedAssets();
            }
            else
            {
                arena.SetActive(false);
            }
            activeStageOrigin = TohnoQteArenaView.StageOrigin;

            active = false;
            glassesOffActive = false;
            allowMorphGlassesProp = false;
            lastPhase = TohnoQtePhase.None;
            lastJudgeSeq = 0;
            lastClashTapSeq = 0;
            clashSfxCursor = 0;
            hitStopRemaining = 0f;
            bulletTimeBlend = 0f;
            impactZoomFov = 0f;
            impactZoomRemaining = 0f;
            impactZoomDuration = 0.20f;
            smoothedClashMeter = 0.42f;
            clashPushKick = 0f;
            clashSparkTimer = 0f;
            lastBeatWasHit = false;
            if (lastOwner != null && lastEntryIndex >= 0)
                lastOwner.HideIkkiAfterimagesFor(lastEntryIndex);
            lastOwner = null;
            lastEntryIndex = -1;
            lastEntry = null;
            hasLiveCam = false;
            liveCamFov = 44f;
            liveCamRoll = 0f;
            bgmDuckSmoothed = 0f;
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool ownHeroUnit,
            TohnoQteTrial overrideTrial = null)
        {
            _ = drawnWorld;

            var d = unit != null ? TohnoShikiD.Of(unit) : null;
            bool isBroadcastMovie = overrideTrial != null && overrideTrial.Active;
            var trial = isBroadcastMovie ? overrideTrial : d?.QteTrial;
            if (unit == null || trial == null || !trial.Active || (!isBroadcastMovie && (!ownHeroUnit || !unit.IsAlive)))
            {
                if (active)
                    Reset(destroyImmediate: false, preserveLingeringBgm: true);
                StepLingeringBgm();
                return false;
            }

            lastEntry = e;
            lastOwner = owner;
            lastEntryIndex = entryIndex;
            owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);

            bool isNanayaRoute = trial.Opponent == TohnoQteOpponent.EnemyNanaya;
            bool isTohnoRoute = trial.Opponent == TohnoQteOpponent.EnemyTohno;
            bool isLastArcMovie = TohnoQteTrial.IsPureMovie(trial.Opponent);
            bool isDualRoute = trial.Opponent == TohnoQteOpponent.EnemyBoth;

            bool justEntered = !active;
            if (justEntered)
                StopLingeringBgm();
            active = true;
            activeStageOrigin = isLastArcMovie ? TohnoMansionMovieStage.StageOrigin : TohnoQteArenaView.StageOrigin;
            arena.SetActive(!isLastArcMovie);
            EnsureActorsAndAudio(owner, trial.Opponent);
            SyncActorsStageOrigin(activeStageOrigin);

            float rawDt = (isPaused || VfxPlayer.Paused) ? 0f : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f);
            Color branchAccent = isLastArcMovie ? TrueTohnoAccent : (isTohnoRoute ? NanayaAccent : ResolveBranchAccent(trial.TargetEvolution));

            SyncBgm(e, trial.Opponent);

            float btTarget = trial.IsBulletTimeActive ? 1f : 0f;
            float btSpeed = btTarget > bulletTimeBlend ? 14f : 20f;
            bulletTimeBlend = rawDt > 0f ? Mathf.MoveTowards(bulletTimeBlend, btTarget, rawDt * btSpeed) : btTarget;

            if (hitStopRemaining > 0f && rawDt > 0f)
                hitStopRemaining = Mathf.Max(0f, hitStopRemaining - rawDt);
            if (impactZoomRemaining > 0f && rawDt > 0f)
                impactZoomRemaining = Mathf.Max(0f, impactZoomRemaining - rawDt);

            bool inHitStop = hitStopRemaining > 0f;
            float actorRateMult = inHitStop ? 0.02f : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend);

            var phase = trial.Phase;
            bool phaseChanged = justEntered || phase != lastPhase;
            if (phaseChanged)
            {
                lastPhase = phase;
                lastBeatWasHit = false;
                allowMorphGlassesProp = false;
                clashSparkTimer = 0.16f;
                if (phase == TohnoQtePhase.Intro)
                    bgmDuckSmoothed = 0f;
                if (isNanayaRoute)
                    nanayaChoreo.OnEnterPhase(this, owner, entryIndex, unit, phase, branchAccent);
                else if (isTohnoRoute)
                    tohnoChoreo.OnEnterPhase(this, owner, entryIndex, unit, phase, branchAccent);
                else if (isLastArcMovie)
                    lastArcMovie.OnEnterPhase(this, owner, entryIndex, unit, phase, branchAccent);
                else
                    OnEnterInterimPhase(owner, unit, trial.Opponent, phase, branchAccent);

                if (phase == TohnoQtePhase.OutroWin || phase == TohnoQtePhase.OutroFail)
                    lastJudgeSeq = trial.JudgeSeq;
                if (phase == TohnoQtePhase.Clash)
                {
                    lastClashTapSeq = trial.ClashTapSeq;
                    smoothedClashMeter = trial.ClashMeter;
                    clashPushKick = 0f;
                }
            }

            if (trial.JudgeSeq != lastJudgeSeq)
            {
                lastJudgeSeq = trial.JudgeSeq;
                if (TohnoQteTrial.IsTimingBeat(phase))
                {
                    lastBeatWasHit = trial.LastJudge == QteJudge.Perfect || trial.LastJudge == QteJudge.Good;
                    bool isPerfect = trial.LastJudge == QteJudge.Perfect;
                    if (isNanayaRoute)
                        nanayaChoreo.OnTimingBeatResolved(this, owner, entryIndex, unit, phase, lastBeatWasHit, isPerfect, branchAccent);
                    else if (isTohnoRoute)
                        tohnoChoreo.OnTimingBeatResolved(this, owner, entryIndex, unit, phase, lastBeatWasHit, isPerfect, branchAccent);
                    else
                        OnInterimBeatResolved(owner, entryIndex, unit, phase, lastBeatWasHit, isPerfect, branchAccent);
                }
            }

            if (phase == TohnoQtePhase.Clash && trial.ClashTapSeq != lastClashTapSeq)
            {
                lastClashTapSeq = trial.ClashTapSeq;
                OnClashTap(owner, unit, trial, branchAccent);
            }

            if (rawDt > 0f)
            {
                smoothedClashMeter = Mathf.Lerp(smoothedClashMeter, trial.ClashMeter, 1f - Mathf.Exp(-15f * rawDt));
                clashPushKick = Mathf.MoveTowards(clashPushKick, 0f, rawDt * 1.60f);
                if (!inHitStop)
                {
                    tohnoActor?.StepPoseBlend(rawDt);
                    enemyActor?.StepPoseBlend(rawDt);
                    secondaryEnemyActor?.StepPoseBlend(rawDt);
                    decoyActor?.StepPoseBlend(rawDt);
                    if (isTohnoRoute)
                        tohnoChoreo.StepExtraPoseBlends(rawDt);
                }
            }

            TohnoQteFrameCamera frameCam;
            if (isNanayaRoute)
                frameCam = nanayaChoreo.Step(this, owner, entryIndex, unit, trial, rawDt, actorRateMult, inHitStop, phaseChanged, branchAccent);
            else if (isTohnoRoute)
                frameCam = tohnoChoreo.Step(this, owner, entryIndex, unit, trial, rawDt, actorRateMult, inHitStop, phaseChanged, branchAccent);
            else if (isLastArcMovie)
                frameCam = lastArcMovie.Step(this, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged);
            else
                frameCam = StepInterimChoreography(owner, unit, trial, rawDt, actorRateMult, inHitStop, phaseChanged, branchAccent);

            // Smoothly duck primary BGM on dramatic silence beats & handle equal-power crossfade into override theme (e.g. Tohno's intercept theme!)
            float targetDuck = Mathf.Clamp01(frameCam.BgmDuck);
            bgmDuckSmoothed = rawDt > 0f
                ? Mathf.MoveTowards(bgmDuckSmoothed, targetDuck, rawDt * (targetDuck > bgmDuckSmoothed ? 6.5f : 2.5f))
                : targetDuck;
            ApplyBgmMix(e, frameCam);

            // Re-read inHitStop AFTER choreo.Step (impact frame can trigger HitStop inside Step!)
            bool postStepHitStop = hitStopRemaining > 0f;
            float vfxScale = postStepHitStop
                ? 0.04f
                : (frameCam.VfxTimeScale > 0.001f ? frameCam.VfxTimeScale : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend));
            StepActiveFx(rawDt, vfxScale, postStepHitStop);
            if (isNanayaRoute)
                nanayaChoreo.SyncExtraVfxClocks(vfxScale);
            else if (isTohnoRoute)
                tohnoChoreo.SyncExtraVfxClocks(vfxScale);
            else if (isLastArcMovie)
                lastArcMovie.SyncExtraVfxClocks(vfxScale);

            // Apply visceral inward crash-zoom FOV impulse on Hit/Finisher (replaces flat reverse zoom-out)
            float zoomT = impactZoomDuration > 1e-4f ? Mathf.Clamp01(impactZoomRemaining / impactZoomDuration) : 0f;
            float activeZoomOffset = impactZoomFov * (zoomT * zoomT);
            float effectiveFov = Mathf.Clamp(frameCam.Fov + activeZoomOffset, 24f, 65f);

            // Queue camera + mirror FollowCamera's exact exponential smoothing so Moon, lights, embers,
            // and 3D-projected QTE prompt rings stay 100% locked to the live gliding camera in Play Mode!
            float smoothRate = frameCam.SnapImmediate ? 0f : frameCam.SmoothRate;
            QueueCamera(owner, frameCam.Position, frameCam.LookTarget, effectiveFov, frameCam.RollDeg,
                smoothRate, frameCam.SnapImmediate,
                backdropZone: isLastArcMovie ? MapWorld.MansionZone : null,
                nocturnalBackdrop: isLastArcMovie,
                suppressFogOfWar: isLastArcMovie);

            if (!hasLiveCam || justEntered || frameCam.SnapImmediate || smoothRate <= 0.01f || rawDt <= 0f)
            {
                liveCamPos = frameCam.Position;
                liveCamLook = frameCam.LookTarget;
                liveCamFov = effectiveFov;
                liveCamRoll = frameCam.RollDeg;
                hasLiveCam = true;
            }
            else
            {
                float posAlpha = 1f - Mathf.Exp(-Mathf.Max(1f, smoothRate) * rawDt);
                float fovAlpha = 1f - Mathf.Exp(-Mathf.Max(26f, smoothRate * 2.5f) * rawDt);
                liveCamPos = Vector3.Lerp(liveCamPos, frameCam.Position, posAlpha);
                liveCamLook = Vector3.Lerp(liveCamLook, frameCam.LookTarget, posAlpha);
                liveCamRoll = Mathf.LerpAngle(liveCamRoll, frameCam.RollDeg, posAlpha);
                liveCamFov = Mathf.Lerp(liveCamFov, effectiveFov, fovAlpha);
            }

            if (frameCam.HasPromptWorld && TohnoQteTrial.IsTimingBeat(phase) && !trial.PromptResolved)
            {
                var projCam = frameCam;
                projCam.Position = liveCamPos;
                projCam.LookTarget = liveCamLook;
                projCam.Fov = liveCamFov;
                projCam.RollDeg = liveCamRoll;
                if (TryProjectToOverlay(projCam, frameCam.PromptWorldPos, out float ax, out float ay))
                    QteTrialOverlay.SetLivePromptAnchor(ax, ay);
                else
                    QteTrialOverlay.ClearLivePromptAnchor();
            }
            else
            {
                QteTrialOverlay.ClearLivePromptAnchor();
            }

            tohnoActor?.ApplyHeadGear(glassesOffActive, allowMorphGlassesProp);
            if (enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Tohno)
                enemyActor.ApplyHeadGear(glassesOffActive, allowMorphGlassesProp);
            if (secondaryEnemyActor != null && secondaryEnemyActor.RigKind == TohnoQteRigKind.Tohno)
                secondaryEnemyActor.ApplyHeadGear(glassesOffActive);

            if (isLastArcMovie)
            {
                lastArcMovie.SyncMansionLighting(rawDt, liveCamPos, liveCamLook, frameCam.RimSuppress, frameCam.StudioKeyBoost);
            }
            else
            {
                // Sync grounded mirror reflection pools & contact shadows directly under duelists (using active G4 clone when real Nanaya is hidden!)
                Vector3 pAnchorPos = tohnoActor != null ? tohnoActor.LocalPos : new Vector3(0f, 0f, -2.0f);
                float tAlpha = tohnoActor != null && tohnoActor.Root != null && tohnoActor.Root.activeSelf ? tohnoActor.AppliedAlpha : 0f;
                if (isTohnoRoute && tAlpha <= 0.02f && tohnoChoreo.TryGetPrimaryCloneAnchor(out Vector3 clonePos, out float cloneAlpha))
                {
                    pAnchorPos = clonePos;
                    tAlpha = cloneAlpha;
                }
                float eAlpha = enemyActor != null && enemyActor.Root != null && enemyActor.Root.activeSelf ? enemyActor.AppliedAlpha : 0f;
                Color playerPoolCol = isTohnoRoute ? NanayaAccent : TohnoGlowCol;
                Color enemyPoolCol = isTohnoRoute ? TrueTohnoAccent : (isDualRoute ? DualAccent : NanayaAccent);
                arena.SetFighterAnchors(
                    pAnchorPos,
                    tAlpha,
                    enemyActor != null ? enemyActor.LocalPos : new Vector3(0f, 0f, 2.4f),
                    eAlpha,
                    playerPoolCol,
                    enemyPoolCol);

                // Drive Mindscape arena from exact live smoothed camera pose + compositional Blood Moon cues
                arena.Step(
                    rawDt,
                    trial,
                    branchAccent,
                    liveCamPos,
                    liveCamLook,
                    liveCamRoll,
                    frameCam.MoonYawDeg,
                    frameCam.MoonPitchDeg > 0.1f ? frameCam.MoonPitchDeg : 8.5f,
                    frameCam.MoonScale > 0.1f ? frameCam.MoonScale : 1.0f,
                    frameCam.MoonDim >= 0f ? frameCam.MoonDim : 1.0f,
                    frameCam.StudioKeyBoost,
                    frameCam.RimSuppress,
                    frameCam.AmbientBoost);
            }
            return true;
        }

        // --- Interim Choreography for True Tohno (vs Tohno) & Satsujinki (2v1 vs Nanaya & Tohno) ---

        void OnEnterInterimPhase(UnitViews owner, Unit unit, TohnoQteOpponent opp, TohnoQtePhase phase, Color branchAccent)
        {
            bool isDual = opp == TohnoQteOpponent.EnemyBoth;
            var faceMoon = Quaternion.identity;
            var faceTohno = Quaternion.Euler(0f, 180f, 0f);
            decoyActor?.SetAlpha(0f);

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    glassesOffActive = false;
                    tohnoActor?.SetAlpha(1f);
                    enemyActor?.SetAlpha(1f);
                    secondaryEnemyActor?.SetAlpha(isDual ? 1f : 0f);
                    tohnoActor?.SetClip("stand_alternate", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    enemyActor?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    secondaryEnemyActor?.SetClip("stand_alternate", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    SpawnFx(owner, unit, MdxBlackBlink, 0.65f, new Vector3(0f, 0.12f, 2.8f), faceTohno, 1.55f);
                    PlaySfx2D(SfxFlash, 0.85f);
                    arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.8f), branchAccent, 1.15f);
                    break;

                case TohnoQtePhase.Beat1:
                case TohnoQtePhase.Beat2:
                case TohnoQtePhase.Beat3:
                case TohnoQtePhase.Beat4:
                    glassesOffActive = phase >= TohnoQtePhase.Beat4;
                    tohnoActor?.SetClip(phase == TohnoQtePhase.Beat4 ? "morph" : "attack_alternate", 1.2f, 0.14f, WrapMode.ClampForever, fade: 0.06f, forceRestart: false, sealsRemoved: glassesOffActive);
                    bool enemyAirLoop = phase == TohnoQtePhase.Beat2 && enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Nanaya;
                    enemyActor?.SetClip(phase == TohnoQtePhase.Beat2 ? "spell_channel_one" : "attack", 1.35f, 0.04f,
                        enemyAirLoop ? WrapMode.Loop : WrapMode.ClampForever, fade: 0.05f, forceRestart: false, sealsRemoved: glassesOffActive);
                    secondaryEnemyActor?.SetClip("attack_1", 1.30f, 0.04f, WrapMode.ClampForever, fade: 0.05f, forceRestart: false, sealsRemoved: glassesOffActive);
                    SpawnFx(owner, unit, MdxSonicCone, 0.55f, new Vector3(0f, 0.75f, 3.0f), faceTohno, 1.35f, branchAccent);
                    PlaySfx2D(SfxDash, 0.90f);
                    break;

                case TohnoQtePhase.Clash:
                    glassesOffActive = true;
                    SpawnFx(owner, unit, MdxHitSpark, 0.50f, new Vector3(0f, 1.18f, 0f), faceMoon, 2.0f);
                    SpawnFx(owner, unit, MdxStarFlash, 0.48f, new Vector3(0f, 1.18f, 0f), faceMoon, 1.65f, branchAccent);
                    PlaySfx2D(SfxClaHit, 1.00f);
                    arena.TriggerImpactRipple(Vector3.zero, branchAccent, 1.50f);
                    FollowCamera.Shake(2.60f, 0.18f);
                    break;

                case TohnoQtePhase.OutroWin:
                    glassesOffActive = true;
                    hitStopRemaining = 0.070f;
                    tohnoActor?.SetClip("spell_two_alternate", 1.65f, 0.35f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    enemyActor?.SetClip("death", 0.95f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    secondaryEnemyActor?.SetClip("death", 0.95f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    SpawnFx(owner, unit, MdxZhanjiBlue, 1.05f, new Vector3(0f, 1.05f, 0.65f), faceMoon, 2.10f);
                    SpawnFx(owner, unit, MdxDimensionSlash, 0.80f, new Vector3(0f, 1.05f, 0.65f), faceMoon, 2.15f, branchAccent);
                    SpawnFx(owner, unit, MdxKuriyama, 1.10f, new Vector3(0f, 0.90f, 0.65f), faceMoon, 1.45f, branchAccent);
                    arena.TriggerImpactRipple(new Vector3(0f, 0f, 0.65f), branchAccent, 2.0f);
                    PlaySfx2D(SfxFinishBurst, 0.95f);
                    PlaySfx2D(SfxDeathLine, 0.95f);
                    TriggerFlash(new Color(1.00f, 0.96f, 0.98f, 0.72f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.30f);
                    FollowCamera.Shake(3.50f, 0.25f);
                    break;

                case TohnoQtePhase.OutroFail:
                    glassesOffActive = true;
                    hitStopRemaining = 0.060f;
                    tohnoActor?.SetClip("death", 1.10f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    enemyActor?.SetClip("attack_1", 1.60f, 0.10f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    secondaryEnemyActor?.SetClip("attack", 1.50f, 0.10f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    SpawnFx(owner, unit, MdxPurpleSlash, 0.80f, new Vector3(0f, 1.05f, -0.65f), faceTohno, 2.20f);
                    SpawnFx(owner, unit, MdxCutViolet, 0.70f, new Vector3(0f, 1.05f, -0.75f), faceTohno, 2.10f);
                    arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.75f), DualAccent, 1.80f);
                    PlaySfx2D(SfxNanayaCut, 1.00f);
                    PlaySfx2D(SfxHeavyGraze, 0.95f);
                    TriggerFlash(new Color(0.96f, 0.05f, 0.14f, 0.62f), new Color(0.14f, 0f, 0.02f, 0f), 0.28f);
                    FollowCamera.Shake(3.20f, 0.24f);
                    break;
            }
        }

        void OnInterimBeatResolved(UnitViews owner, int entryIndex, Unit unit, TohnoQtePhase phase, bool isHit, bool isPerfect, Color branchAccent)
        {
            hitStopRemaining = 0.058f;
            var faceMoon = Quaternion.identity;
            var faceTohno = Quaternion.Euler(0f, 180f, 0f);
            if (isHit)
            {
                tohnoActor?.SetClip("spell_two_alternate", 1.80f, 0.36f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                enemyActor?.SetClip("stand_hit_2", 1.30f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                secondaryEnemyActor?.SetClip("stand_hit_1", 1.30f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                SpawnFx(owner, unit, MdxSlashBlue, 0.45f, new Vector3(0f, 1.10f, -0.45f), faceMoon, 2.0f);
                SpawnFx(owner, unit, MdxHitSpark, 0.45f, new Vector3(0f, 1.15f, -0.45f), faceMoon, isPerfect ? 2.1f : 1.55f);
                if (phase == TohnoQtePhase.Beat4)
                    SpawnFx(owner, unit, MdxDeathLineSlice, 0.68f, new Vector3(0f, 1.15f, -0.25f), faceMoon, 2.1f);
                arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.45f), branchAccent, isPerfect ? 1.6f : 1.2f);
                PlaySfx2D(SfxClaHit, 1.00f);
                PlaySfx2D(SfxBladeCut, 0.88f);
                SpawnGhost(owner, entryIndex, tohnoActor, TohnoGhostTint, TohnoGhostGlow, 0.48f, 0.32f);
                TriggerFlash(isPerfect ? new Color(1f, 0.94f, 0.62f, 0.44f) : new Color(0.45f, 0.90f, 1f, 0.30f),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.16f);
                FollowCamera.Shake(isPerfect ? 2.75f : 1.85f, 0.16f);
            }
            else
            {
                tohnoActor?.SetClip("stand_hit_2", 1.25f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                SpawnFx(owner, unit, MdxCutViolet, 0.60f, new Vector3(0f, 1.05f, -1.6f), faceTohno, 2.0f);
                arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.6f), DualAccent, 1.5f);
                PlaySfx2D(SfxNanayaCut, 0.95f);
                TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.50f), new Color(0.18f, 0f, 0.04f, 0f), 0.20f);
                FollowCamera.Shake(2.60f, 0.18f);
            }
        }

        TohnoQteFrameCamera StepInterimChoreography(UnitViews owner, Unit unit, TohnoQteTrial trial, float rawDt, float actorRateMult, bool inHitStop, bool phaseChanged, Color branchAccent)
        {
            var phase = trial.Phase;
            bool isDual = trial.Opponent == TohnoQteOpponent.EnemyBoth;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.1f, trial.PhaseDuration);

            // Consistent +X side framing: Tohno (-Z) LEFT, opponent (+Z) RIGHT
            var fc = new TohnoQteFrameCamera
            {
                Position = Stage(new Vector3(4.10f, 1.38f, 0.20f)),
                LookTarget = Stage(new Vector3(0f, 1.24f, 0.25f)),
                Fov = 44f,
                RollDeg = 0f,
                SmoothRate = isPaused ? 0f : 11f,
                SnapImmediate = phaseChanged,
                MoonYawDeg = 0f,
                MoonPitchDeg = 12.5f,
                MoonScale = 1.02f,
                MoonDim = 1.0f,
            };

            if (phase == TohnoQtePhase.Intro)
            {
                tohnoActor?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, 2.6f));
                enemyActor?.SetPose(new Vector3(isDual ? -0.75f : 0f, 0f, 2.6f), new Vector3(0f, 0f, -2.0f));
                secondaryEnemyActor?.SetPose(new Vector3(0.75f, 0f, 2.75f), new Vector3(0f, 0f, -2.0f));
            }
            else if (TohnoQteTrial.IsTimingBeat(phase))
            {
                TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                float u = Mathf.Clamp01(t / Mathf.Max(0.1f, beat.WindowEnd));
                float ez = trial.PromptResolved ? (lastBeatWasHit ? 2.4f : -1.0f) : Mathf.Lerp(2.8f, -0.5f, u);
                float ey = (phase == TohnoQtePhase.Beat2 && !trial.PromptResolved) ? Mathf.Sin(u * Mathf.PI) * 1.9f : 0f;
                tohnoActor?.SetPose(new Vector3(0f, 0f, -1.8f), new Vector3(0f, 0f, ez));
                enemyActor?.SetPose(new Vector3(isDual ? -0.75f : 0f, ey, ez), new Vector3(0f, 0f, -1.8f));
                secondaryEnemyActor?.SetPose(new Vector3(0.75f, ey * 0.5f, ez + 0.45f), new Vector3(0f, 0f, -1.8f));
                tohnoActor?.SetSpeed(inHitStop ? 0.03f : actorRateMult);
                enemyActor?.SetSpeed(inHitStop ? 0.03f : 1.20f * actorRateMult);
                secondaryEnemyActor?.SetSpeed(inHitStop ? 0.03f : 1.20f * actorRateMult);
                fc.Position = Stage(new Vector3(3.85f, 1.32f, -0.45f));
                fc.LookTarget = Stage(new Vector3(0f, 1.22f, 0.15f));
                fc.Fov = 44f - bulletTimeBlend * 2.5f;
                fc.RollDeg = phase == TohnoQtePhase.Beat2 ? 4.2f : -3.2f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = Stage(new Vector3(0f, 1.18f + ey * 0.4f, (ez - 1.8f) * 0.5f));
            }
            else if (phase == TohnoQtePhase.Clash)
            {
                float shift = (smoothedClashMeter - 0.5f) * 1.45f + clashPushKick * 0.30f;
                Vector3 tPos = new Vector3(0f, 0f, -ClashHalfSeparation + shift);
                Vector3 ePos = new Vector3(isDual ? -0.42f : 0f, 0f, ClashHalfSeparation + shift);
                tohnoActor?.SetPoseWithTilt(tPos, new Vector3(0f, 0f, ClashHalfSeparation + shift), 8f);
                enemyActor?.SetPose(ePos, tPos);
                secondaryEnemyActor?.SetPose(new Vector3(0.42f, 0f, ClashHalfSeparation + 0.24f + shift), tPos);
                tohnoActor?.SetFrozenPose("attack_alternate", 0.36f, sealsRemoved: true);
                if (enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Nanaya)
                    enemyActor.SetFrozenPose("spell_slam_three", 0.34f, sealsRemoved: false);
                else
                    enemyActor?.SetFrozenPose("attack_alternate", 0.36f, sealsRemoved: true);
                secondaryEnemyActor?.SetFrozenPose("attack_alternate", 0.36f, sealsRemoved: true);
                if (rawDt > 0f)
                {
                    clashSparkTimer -= rawDt;
                    if (clashSparkTimer <= 0f)
                    {
                        clashSparkTimer = 0.20f;
                        SpawnFx(owner, unit, MdxHitSpark, 0.34f, new Vector3(0f, 1.20f, shift), Quaternion.Euler(0f, t * 210f, 0f), 1.35f);
                        SpawnFx(owner, unit, MdxStarFlash, 0.36f, new Vector3(0f, 1.20f, shift), Quaternion.identity, 1.20f, branchAccent);
                    }
                }
                float orbitRad = (74f + Mathf.Clamp01(t / dur) * 32f) * Mathf.Deg2Rad;
                float radius = 3.05f - Mathf.Clamp01(t / dur) * 0.40f;
                fc.Position = Stage(new Vector3(Mathf.Sin(orbitRad) * radius, 1.32f, shift - Mathf.Cos(orbitRad) * radius));
                fc.LookTarget = Stage(new Vector3(0f, 1.20f, shift));
                fc.Fov = 42f - Mathf.Clamp01(t / dur) * 3.5f;
                fc.RollDeg = Mathf.Sin(t * 2.6f) * 4.5f;
            }
            else
            {
                float u = Mathf.Clamp01(t / dur);
                fc.Position = Stage(Vector3.Lerp(new Vector3(4.20f, 1.24f, 0.35f), new Vector3(4.85f, 1.30f, 0.55f), u));
                fc.LookTarget = Stage(new Vector3(0f, 1.22f, 0.45f));
                fc.MoonPitchDeg = 11.5f;
                fc.MoonScale = 1.14f;
            }

            return fc;
        }

        void OnClashTap(UnitViews owner, Unit unit, TohnoQteTrial trial, Color branchAccent)
        {
            clashPushKick = Mathf.Min(1f, clashPushKick + 0.48f);
            float shift = (trial.ClashMeter - 0.5f) * 1.45f;
            Vector3 mid = new Vector3(0f, 1.22f, shift);
            SpawnFx(owner, unit, MdxHitSpark, 0.32f, mid, Quaternion.Euler(0f, clashSfxCursor * 67f, 0f), 1.55f);
            SpawnFx(owner, unit, MdxDarkSlash, 0.28f, mid, Quaternion.Euler(0f, clashSfxCursor * -53f, 0f), 1.20f);
            SpawnFx(owner, unit, MdxStarFlash, 0.32f, mid, Quaternion.identity, 1.35f, branchAccent);
            SpawnFx(owner, unit, MdxAirRing, 0.28f, mid, Quaternion.Euler(90f, 0f, 0f), 0.65f, branchAccent);
            arena.TriggerImpactRipple(new Vector3(0f, 0f, shift), branchAccent, 0.90f);

            string sfx = ClashSfxCycle[clashSfxCursor % ClashSfxCycle.Length];
            clashSfxCursor++;
            PlaySfx2D(sfx, 0.94f);
            FollowCamera.Shake(1.65f, 0.085f);
        }

        // --- Shared Helpers exposed to Choreography Modules ---

        void EnsureActorsAndAudio(UnitViews owner, TohnoQteOpponent opponent)
        {
            if (sfxHost == null)
            {
                sfxHost = new GameObject("TohnoQteAudio2D") { hideFlags = HideFlags.DontSave };
                sfxSource = UnitViews.AddAudioSource(sfxHost, spatial: false, priority: 24);
                voiceSource = UnitViews.AddAudioSource(sfxHost, spatial: false, priority: 20);
                if (isPaused)
                {
                    sfxSource?.Pause();
                    voiceSource?.Pause();
                }
            }

            var tohnoPrefab = owner.ResolveTohnoShikiModel(0);
            var nanayaPrefab = owner.ResolveTohnoShikiModel(1);

            // EnemyTohno route plays FROM NANAYA'S SIDE (qiye1.fbx) against Enemy Tohno (toono_shiki2.fbx)!
            var desiredPlayerRig = opponent == TohnoQteOpponent.EnemyTohno ? TohnoQteRigKind.Nanaya : TohnoQteRigKind.Tohno;
            if (tohnoActor != null && tohnoActor.RigKind != desiredPlayerRig)
            {
                tohnoActor.Dispose(false);
                tohnoActor = null;
            }
            if (tohnoActor == null)
            {
                var playerPrefab = desiredPlayerRig == TohnoQteRigKind.Nanaya ? (nanayaPrefab != null ? nanayaPrefab : tohnoPrefab) : tohnoPrefab;
                if (playerPrefab != null)
                {
                    tohnoActor = TohnoQteActor.Spawn(playerPrefab,
                        desiredPlayerRig == TohnoQteRigKind.Nanaya ? "TohnoQtePlayerNanayaActor" : "TohnoQteHeroActor",
                        desiredPlayerRig, isPaused);
                    tohnoActor?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, 2.4f));
                }
            }

            if (spawnedOpponent != opponent || enemyActor == null)
            {
                if (enemyActor != null) { enemyActor.Dispose(false); enemyActor = null; }
                if (secondaryEnemyActor != null) { secondaryEnemyActor.Dispose(false); secondaryEnemyActor = null; }
                if (decoyActor != null) { decoyActor.Dispose(false); decoyActor = null; }
                spawnedOpponent = opponent;

                if (opponent == TohnoQteOpponent.EnemyTohno)
                {
                    if (tohnoPrefab != null)
                    {
                        enemyActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteEnemyTohnoActor", TohnoQteRigKind.Tohno, isPaused);
                        enemyActor?.SetPose(new Vector3(0f, 0f, 2.4f), new Vector3(0f, 0f, -2.0f));
                    }
                    var nPref = nanayaPrefab != null ? nanayaPrefab : tohnoPrefab;
                    if (nPref != null)
                    {
                        decoyActor = TohnoQteActor.Spawn(nPref, "TohnoQteNanayaDecoyActor", TohnoQteRigKind.Nanaya, isPaused);
                        decoyActor?.SetAlpha(0f);
                    }
                }
                else if (opponent == TohnoQteOpponent.EnemyBoth)
                {
                    var nPref = nanayaPrefab != null ? nanayaPrefab : tohnoPrefab;
                    if (nPref != null)
                    {
                        enemyActor = TohnoQteActor.Spawn(nPref, "TohnoQteDualNanayaActor", TohnoQteRigKind.Nanaya, isPaused);
                        enemyActor?.SetPose(new Vector3(-0.75f, 0f, 2.6f), new Vector3(0f, 0f, -2.0f));
                    }
                    if (tohnoPrefab != null)
                    {
                        secondaryEnemyActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteDualTohnoActor", TohnoQteRigKind.Tohno, isPaused);
                        secondaryEnemyActor?.SetPose(new Vector3(0.75f, 0f, 2.75f), new Vector3(0f, 0f, -2.0f));
                    }
                }
                else
                {
                    var nPref = nanayaPrefab != null ? nanayaPrefab : tohnoPrefab;
                    if (nPref != null)
                    {
                        enemyActor = TohnoQteActor.Spawn(nPref, "TohnoQteEnemyNanayaActor", TohnoQteRigKind.Nanaya, isPaused);
                        enemyActor?.SetPose(new Vector3(0f, 0f, 2.4f), new Vector3(0f, 0f, -2.0f));
                        decoyActor = TohnoQteActor.Spawn(nPref, "TohnoQteEnemyDecoyActor", TohnoQteRigKind.Nanaya, isPaused);
                        decoyActor?.SetAlpha(0f);
                    }
                }
            }
        }

        void SyncBgm(UnitViews.Entry e, TohnoQteOpponent opponent)
        {
            _ = e;
            if (!GameSettings.Current.MusicEnabled)
            {
                if (comboMusicStarted && bgmPrimarySource != null && bgmPrimarySource.isPlaying)
                    bgmPrimarySource.Stop();
                if (bgmCrossfadePlaying && bgmCrossfadeSource != null && bgmCrossfadeSource.isPlaying)
                    bgmCrossfadeSource.Stop();
                comboMusicStarted = false;
                bgmCrossfadePlaying = false;
                activePrimaryBgmPath = null;
                activeCrossfadeTrack = null;
                return;
            }
            string desiredBgm = TohnoQteTrial.IsPureMovie(opponent) ? SfxMovieNanayaBgm : SfxQteBgm;
            if (!comboMusicStarted || activePrimaryBgmPath != desiredBgm)
            {
                if (bgmCrossfadeSource != null && bgmCrossfadeSource.isPlaying)
                    bgmCrossfadeSource.Stop();
                bgmCrossfadePlaying = false;
                activeCrossfadeTrack = null;

                var bgm = LoadAudioClip(desiredBgm);
                if (bgm != null && sfxHost != null)
                {
                    if (bgmPrimarySource == null)
                        bgmPrimarySource = UnitViews.AddAudioSource(sfxHost, spatial: false, priority: 32);
                    bgmPrimarySource.Stop();
                    bgmPrimarySource.clip = bgm;
                    bgmPrimarySource.loop = true;
                    bgmPrimarySource.volume = GameSettings.Current.MusicVolume * 0.65f;
                    bgmPrimarySource.time = 0f;
                    bgmPrimarySource.Play();
                    if (isPaused) bgmPrimarySource.Pause();
                    comboMusicStarted = true;
                    activePrimaryBgmPath = desiredBgm;
                    lastAppliedPrimaryGain = 1f;
                }
            }
            else if (bgmPrimarySource != null)
            {
                bgmPrimarySource.volume = GameSettings.Current.MusicVolume * 0.65f;
            }
        }

        void ApplyBgmMix(UnitViews.Entry e, in TohnoQteFrameCamera frameCam)
        {
            _ = e;
            if (!GameSettings.Current.MusicEnabled) return;
            float baseVol = GameSettings.Current.MusicVolume * 0.65f;
            float outroKeep = 1f - Mathf.Clamp01(frameCam.BgmOutroFade);
            float blend = !string.IsNullOrEmpty(frameCam.BgmOverrideTrack) ? Mathf.Clamp01(frameCam.BgmOverrideBlend) : 0f;

            if (blend > 0.001f)
            {
                if (bgmCrossfadeSource == null && sfxHost != null)
                    bgmCrossfadeSource = UnitViews.AddAudioSource(sfxHost, spatial: false, priority: 32);
                if (bgmCrossfadeSource != null && (!bgmCrossfadePlaying || activeCrossfadeTrack != frameCam.BgmOverrideTrack))
                {
                    var overrideClip = LoadAudioClip(frameCam.BgmOverrideTrack);
                    if (overrideClip != null)
                    {
                        bgmCrossfadeSource.Stop();
                        bgmCrossfadeSource.clip = overrideClip;
                        bgmCrossfadeSource.loop = true;
                        bgmCrossfadeSource.volume = 0f;
                        float startAt = Mathf.Clamp(frameCam.BgmOverrideStartTime, 0f, Mathf.Max(0f, overrideClip.length - 0.1f));
                        bgmCrossfadeSource.time = startAt;
                        bgmCrossfadeSource.Play();
                        if (isPaused) bgmCrossfadeSource.Pause();
                        bgmCrossfadePlaying = true;
                        activeCrossfadeTrack = frameCam.BgmOverrideTrack;
                    }
                }
            }
            else if (bgmCrossfadePlaying && bgmCrossfadeSource != null)
            {
                bgmCrossfadeSource.Stop();
                bgmCrossfadePlaying = false;
                activeCrossfadeTrack = null;
                lastAppliedCrossfadeGain = 0f;
            }

            float primaryFade = Mathf.Cos(blend * Mathf.PI * 0.5f);
            float secondaryFade = Mathf.Sin(blend * Mathf.PI * 0.5f);

            if (comboMusicStarted && bgmPrimarySource != null)
            {
                lastAppliedPrimaryGain = (1f - bgmDuckSmoothed) * primaryFade * outroKeep;
                bgmPrimarySource.volume = baseVol * lastAppliedPrimaryGain;
                if (blend >= 0.999f && bgmPrimarySource.isPlaying)
                    bgmPrimarySource.Stop();
            }

            if (bgmCrossfadePlaying && bgmCrossfadeSource != null)
            {
                float gainScale = frameCam.BgmOverrideGainScale > 0.001f ? frameCam.BgmOverrideGainScale : 1f;
                lastAppliedCrossfadeGain = gainScale * secondaryFade * outroKeep;
                bgmCrossfadeSource.volume = baseVol * lastAppliedCrossfadeGain;
            }
        }

        void SyncActorsStageOrigin(Vector3 origin)
        {
            if (tohnoActor != null) tohnoActor.StageOrigin = origin;
            if (enemyActor != null) enemyActor.StageOrigin = origin;
            if (secondaryEnemyActor != null) secondaryEnemyActor.StageOrigin = origin;
            if (decoyActor != null) decoyActor.StageOrigin = origin;
        }

        void QueueCamera(
            UnitViews owner,
            Vector3 camPos,
            Vector3 camLook,
            float fov,
            float roll,
            float smooth,
            bool snapImmediate,
            string backdropZone = null,
            bool nocturnalBackdrop = false,
            bool suppressFogOfWar = false)
        {
            owner.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = camLook,
                SmoothRate = smooth,
                SnapOnEnter = true,
                SnapImmediate = snapImmediate,
                FieldOfView = fov,
                DutchRollDegrees = roll,
                FarClipPlane = FarClipMindscape,
                BlackBackdrop = true,
                HideHud = true,
                BackdropZone = backdropZone,
                NocturnalBackdrop = nocturnalBackdrop,
                SuppressFogOfWar = suppressFogOfWar,
            });
        }

        static bool TryProjectToOverlay(in TohnoQteFrameCamera cam, Vector3 worldPos, out float anchorX, out float anchorY)
        {
            anchorX = 0.5f;
            anchorY = 0.5f;
            Vector3 fwd = cam.LookTarget - cam.Position;
            if (fwd.sqrMagnitude < 1e-5f) return false;
            Quaternion rot = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.AngleAxis(cam.RollDeg, Vector3.forward);
            Vector3 local = Quaternion.Inverse(rot) * (worldPos - cam.Position);
            if (local.z <= 0.1f) return false;

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (16f / 9f);
            float tanHalfFov = Mathf.Tan(Mathf.Clamp(cam.Fov, 15f, 110f) * 0.5f * Mathf.Deg2Rad);
            float ndcY = local.y / (local.z * tanHalfFov);
            float ndcX = local.x / (local.z * tanHalfFov * aspect);

            anchorX = ndcX * 0.5f + 0.5f;
            anchorY = 0.5f - ndcY * 0.5f; // UI Toolkit top-down Y
            return float.IsFinite(anchorX) && float.IsFinite(anchorY);
        }

        internal VfxPlayer.Effect SpawnFx(
            UnitViews owner,
            Unit unit,
            string path,
            float lifetime,
            Vector3 localPos,
            Quaternion rot,
            float scale = 1f,
            Color? tint = null)
        {
            _ = owner;
            _ = unit;
            var fx = VfxPlayer.Play(path, Stage(localPos), rot);
            if (fx == null) return null;
            fx.HasBoundClock = false; // Owned exclusively by QTE unified clock — never overwritten by UnitViews.timedEffects!
            fx.TimeScale = hitStopRemaining > 0f ? 1.0f : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend);
            if (Mathf.Abs(scale - 1f) > 1e-3f) fx.SetUniformScale(scale);
            if (tint.HasValue) fx.SetTint(tint.Value);
            activeFx.Add(new QteFxEntry { Effect = fx, Remaining = Mathf.Max(0.06f, lifetime), Age = 0f });
            return fx;
        }

        internal VfxPlayer.Effect SpawnFxWorld(
            string path,
            float lifetime,
            Vector3 worldPos,
            Quaternion rot,
            float scale = 1f,
            Color? tint = null,
            bool playDeathImmediately = false,
            int sequence = -1)
        {
            var fx = VfxPlayer.Play(path, worldPos, rot);
            if (fx == null) return null;
            fx.HasBoundClock = false;
            fx.TimeScale = hitStopRemaining > 0f ? 1.0f : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend);
            if (sequence >= 0) fx.SetSequence(sequence);
            if (Mathf.Abs(scale - 1f) > 1e-3f) fx.SetUniformScale(scale);
            if (tint.HasValue) fx.SetTint(tint.Value);
            if (playDeathImmediately) fx.Stop();
            activeFx.Add(new QteFxEntry { Effect = fx, Remaining = Mathf.Max(0.06f, lifetime), Age = 0f });
            return fx;
        }

        internal VfxPlayer.Effect SpawnAttachedFx(
            string path,
            float lifetime,
            Transform attach,
            Vector3 localOffset,
            Quaternion rotOffset,
            bool followRotation = true,
            float scale = 1f,
            Color? tint = null)
        {
            if (attach == null) return null;
            Vector3 pos = attach.position + (followRotation ? attach.rotation * localOffset : localOffset);
            Quaternion rot = followRotation ? attach.rotation * rotOffset : rotOffset;
            var fx = VfxPlayer.Play(path, pos, rot);
            if (fx == null) return null;
            fx.HasBoundClock = false;
            fx.TimeScale = hitStopRemaining > 0f ? 1.0f : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend);
            if (Mathf.Abs(scale - 1f) > 1e-3f) fx.SetUniformScale(scale);
            if (tint.HasValue) fx.SetTint(tint.Value);
            activeFx.Add(new QteFxEntry
            {
                Effect = fx,
                Attachment = attach,
                LocalOffset = localOffset,
                RotOffset = rotOffset,
                FollowRotation = followRotation,
                Remaining = Mathf.Max(0.06f, lifetime),
                Age = 0f,
            });
            return fx;
        }

        internal void ClearAfterimages(UnitViews owner, int entryIndex)
        {
            if (owner != null && entryIndex >= 0)
                owner.HideIkkiAfterimagesFor(entryIndex);
        }

        internal void SpawnGhost(
            UnitViews owner,
            int entryIndex,
            TohnoQteActor actor,
            Color tint,
            Color glow,
            float alpha,
            float duration)
        {
            if (owner == null || actor == null || actor.Prefab == null || actor.Root == null || !actor.Root.activeSelf || string.IsNullOrEmpty(actor.CurrentClip))
                return;
            bool sealsOff = glassesOffActive;
            bool copyCustomPose = actor.CustomPoseActive;
            System.Action<Transform> fixHead = (actor.RigKind == TohnoQteRigKind.Tohno || copyCustomPose)
                ? root =>
                {
                    if (root == null) return;
                    if (copyCustomPose)
                        actor.CopyLiveBonesTo(root);
                    if (actor.RigKind == TohnoQteRigKind.Tohno)
                    {
                        var rs = root.GetComponentsInChildren<Renderer>(true);
                        for (int i = 0; i < rs.Length; i++)
                        {
                            var r = rs[i];
                            if (r == null) continue;
                            if (r.name.IndexOf("Geoset_2", System.StringComparison.OrdinalIgnoreCase) >= 0) r.enabled = !sealsOff;
                            else if (r.name.IndexOf("Geoset_4", System.StringComparison.OrdinalIgnoreCase) >= 0) r.enabled = sealsOff;
                            else if (r.name.IndexOf("Geoset_5", System.StringComparison.OrdinalIgnoreCase) >= 0) r.enabled = false;
                        }
                    }
                }
                : null;
            // Spawn at Root.transform.position (includes root-XZ compensation so ghost aligns 1:1 with visual body!)
            owner.SpawnIkkiAfterimage(
                actor.Prefab,
                actor.Root.transform.position,
                actor.Root.transform.rotation,
                actor.CurrentClip,
                actor.CurrentClipTime,
                ownerEntryIndex: entryIndex,
                timeScale: 1f,
                animRate: 0f,
                freezeDuration: copyCustomPose ? 0f : 0.05f,
                startAlpha: alpha,
                fadeDelay: 0.02f,
                fadeDuration: duration,
                tint: tint,
                glow: glow,
                postSamplePose: fixHead);
        }

        internal void PlaySfx2D(string resourceSubPath, float volume = 0.90f)
        {
            float masterSfx = GameSettings.Current.SfxVolume;
            if (sfxSource == null || masterSfx <= 0.001f) return;
            var clip = LoadAudioClip(resourceSubPath);
            if (clip == null) return;
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume) * masterSfx);
        }

        /// <summary>
        /// Dedicated interruptible voice channel so long WC3 voice clips never overlap into audio clutter across beats.
        /// </summary>
        internal void PlayVoice2D(string resourceSubPath, float volume = 0.92f)
        {
            float masterSfx = GameSettings.Current.SfxVolume;
            if (voiceSource == null || masterSfx <= 0.001f) return;
            var clip = LoadAudioClip(resourceSubPath);
            if (clip == null) return;
            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.volume = Mathf.Clamp01(volume) * masterSfx;
            voiceSource.time = 0f;
            voiceSource.Play();
            if (isPaused) voiceSource.Pause();
        }

        internal void TriggerFlash(Color startColor, Color endColor, float duration, string maskResourcesPath = null)
        {
            ownsScreenFlash = true;
            GameHud.TriggerScreenFlash(startColor, endColor, duration, maskResourcesPath);
        }

        internal void TriggerCrashZoom(float fovDeltaDeg, float duration = 0.22f)
        {
            impactZoomFov = fovDeltaDeg;
            impactZoomDuration = Mathf.Max(0.06f, duration);
            impactZoomRemaining = impactZoomDuration;
        }

        void StepActiveFx(float rawDt, float vfxScale, bool inHitStop = false)
        {
            for (int i = activeFx.Count - 1; i >= 0; i--)
            {
                var entry = activeFx[i];
                var fx = entry.Effect;
                if (fx == null || !fx.IsAlive)
                {
                    activeFx.RemoveAt(i);
                    continue;
                }
                // Let freshly spawned impact slashes/Death-Lines/blood bursts snap open to peak MDX extension (~0.16 s) RIGHT INSIDE the 70 ms HitStop freeze!
                float entryScale = (inHitStop && entry.Age < 0.165f) ? 2.35f : Mathf.Max(0.02f, vfxScale);
                float scaledDt = rawDt * entryScale;
                fx.HasBoundClock = false;
                fx.TimeScale = entryScale;
                if (entry.Attachment != null)
                {
                    Vector3 pos = entry.Attachment.position + (entry.FollowRotation ? entry.Attachment.rotation * entry.LocalOffset : entry.LocalOffset);
                    Quaternion rot = entry.FollowRotation ? entry.Attachment.rotation * entry.RotOffset : entry.RotOffset;
                    fx.SetControlPoint(0, pos, rot);
                }
                entry.Age += scaledDt;
                entry.Remaining -= scaledDt;
                if (entry.Remaining <= 0f)
                {
                    fx.Destroy();
                    activeFx.RemoveAt(i);
                }
                else
                {
                    activeFx[i] = entry;
                }
            }
        }

        internal void TrimActiveFx(float maxRemaining)
        {
            for (int i = activeFx.Count - 1; i >= 0; i--)
            {
                var e = activeFx[i];
                if (e.Effect == null || !e.Effect.IsAlive)
                {
                    activeFx.RemoveAt(i);
                    continue;
                }
                if (maxRemaining <= 0f)
                {
                    e.Effect.Destroy();
                    activeFx.RemoveAt(i);
                }
                else if (e.Remaining > maxRemaining)
                {
                    e.Remaining = maxRemaining;
                    activeFx[i] = e;
                }
            }
        }

        void StopAllEffects(bool destroyImmediate)
        {
            for (int i = 0; i < activeFx.Count; i++)
            {
                var fx = activeFx[i].Effect;
                if (fx != null && fx.IsAlive)
                {
                    if (destroyImmediate) fx.Destroy();
                    else fx.Stop();
                }
            }
            activeFx.Clear();
        }

        static AudioClip LoadAudioClip(string subPath)
        {
            if (string.IsNullOrEmpty(subPath)) return null;
            if (AudioCache.TryGetValue(subPath, out var cached)) return cached;
            var clip = Resources.Load<AudioClip>("Audio/" + subPath);
            AudioCache[subPath] = clip;
            return clip;
        }

        static Color ResolveBranchAccent(TohnoEvolution target) => target switch
        {
            TohnoEvolution.PureNanaya => NanayaAccent,
            TohnoEvolution.TrueTohno => TrueTohnoAccent,
            _ => DualAccent,
        };

        internal Vector3 Stage(Vector3 local) => activeStageOrigin + local;

        internal static float ResolveAftermathT(TohnoQteTrial trial, in TohnoQteTrial.BeatSpec beat)
        {
            if (!trial.PromptResolved || trial.ResolvedAtElapsed < 0f) return 0f;
            float span = Mathf.Max(0.15f, beat.AftermathDuration);
            return Mathf.Clamp01((trial.PhaseElapsed - trial.ResolvedAtElapsed) / span);
        }

        internal static float EaseOutCubic(float x)
        {
            float inv = 1f - Mathf.Clamp01(x);
            return 1f - inv * inv * inv;
        }

        internal static float EaseInOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
        }

        static void DestroyObj(Object obj, bool immediate) => TohnoQteChoreographyShared.DestroyQteObj(obj, immediate);
    }
}
