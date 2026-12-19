using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Interactive anime cinematic director for Tohno Shiki's isolated Mindscape evolution QTE trials
    /// (local owning player only). Owns <see cref="TohnoQteArenaView"/>, actor rigs (<see cref="TohnoQteActor"/>),
    /// 2D non-spatial BGM/SFX, tracked WC3 MDX VFX, screen flashes, and camera routing across all three routes:
    /// <list type="bullet">
    /// <item><see cref="TohnoQteOpponent.EnemyNanaya"/> (<c>qiye1.fbx</c>): delegated to <see cref="TohnoQteNanayaChoreography"/> (7-beat + Clash "Battle of Two Selves").</item>
    /// <item><see cref="TohnoQteOpponent.EnemyTohno"/> (<c>toono_shiki2.fbx</c>): True Tohno mirror duel.</item>
    /// <item><see cref="TohnoQteOpponent.EnemyBoth"/> (<c>qiye1.fbx</c> + <c>toono_shiki2.fbx</c>): Satsujinki 2v1 crucible.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteDirectorView
    {
        // Shared interim MDX & audio paths for EnemyTohno / EnemyBoth + Clash taps
        const string MdxNanayaAura = "war3mapimported/wos_1baise_4p1.mdx";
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
        const string SfxFinishFlash = "TohnoShiki/YY-F4";
        const string SfxNanayaCut = "TohnoShiki/QY-F";
        const string SfxHeavyGraze = "TohnoShiki/ZQ";

        static readonly string[] ClashSfxCycle =
        {
            SfxClaHit, SfxClaHit2, SfxClaHit18, SfxClaHit21, SfxClaHit22, SfxClaHit23,
        };

        static readonly Color TohnoGlowCol = new Color(0.24f, 0.84f, 1.00f, 1f);
        static readonly Color NanayaAuraTint = new Color(0.84f, 0.24f, 1.00f, 0.82f);
        static readonly Color DualAccent = new Color(1.00f, 0.16f, 0.26f, 1f);
        static readonly Color NanayaAccent = new Color(0.78f, 0.24f, 1.00f, 1f);
        static readonly Color TrueTohnoAccent = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.94f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.56f, 0.92f, 1f);

        internal const float BulletTimeAnimRate = 0.18f;
        internal const float FarClipMindscape = 180f;
        internal const float ClashHalfSeparation = 1.18f;

        readonly TohnoQteArenaView arena = new TohnoQteArenaView();
        readonly TohnoQteNanayaChoreography nanayaChoreo = new TohnoQteNanayaChoreography();
        readonly List<VfxPlayer.Effect> activeFx = new List<VfxPlayer.Effect>(24);
        static readonly Dictionary<string, AudioClip> AudioCache = new Dictionary<string, AudioClip>(24);

        TohnoQteActor tohnoActor;
        TohnoQteActor enemyActor;
        TohnoQteActor secondaryEnemyActor;
        TohnoQteActor decoyActor;
        TohnoQteOpponent spawnedOpponent;

        VfxPlayer.Effect enemyAuraFx;
        GameObject sfxHost;
        AudioSource sfxSource;

        bool active;
        bool isPaused;
        bool comboMusicStarted;
        bool ownsScreenFlash;
        bool glassesOffActive;
        TohnoQtePhase lastPhase;
        int lastJudgeSeq;
        int lastClashTapSeq;
        int clashSfxCursor;
        float hitStopRemaining;
        float bulletTimeBlend;
        float smoothedClashMeter = 0.42f;
        float clashPushKick;
        float clashSparkTimer;
        bool lastBeatWasHit;
        bool interimOutroFlashDone;
        UnitViews.Entry lastEntry;

        public bool IsActive => active;
        public bool IsMusicActive => active && comboMusicStarted;

        internal TohnoQteArenaView Arena => arena;
        internal TohnoQteActor TohnoActor => tohnoActor;
        internal TohnoQteActor EnemyActor => enemyActor;
        internal TohnoQteActor SecondaryEnemyActor => secondaryEnemyActor;
        internal TohnoQteActor DecoyActor => decoyActor;
        internal bool IsPaused => isPaused;
        internal bool GlassesOffActive { get => glassesOffActive; set => glassesOffActive = value; }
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
            if (sfxSource != null)
            {
                if (paused) sfxSource.Pause();
                else sfxSource.UnPause();
            }
            if (comboMusicStarted && lastEntry?.ComboMusic != null)
            {
                if (paused) lastEntry.ComboMusic.Pause();
                else lastEntry.ComboMusic.UnPause();
            }
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            _ = owner;
            if (!active || !comboMusicStarted) return;

            float resumeTime = -1f;
            if (prev?.ComboMusic != null && prev.ComboMusic.isPlaying)
            {
                resumeTime = prev.ComboMusic.time;
                prev.ComboMusic.Stop();
            }
            lastEntry = next;
            if (resumeTime >= 0f && next?.Transform != null && GameSettings.Current.MusicEnabled)
            {
                var bgm = LoadAudioClip(SfxQteBgm);
                if (bgm != null)
                {
                    if (next.ComboMusic == null)
                        next.ComboMusic = UnitViews.AddAudioSource(next.Transform.gameObject, spatial: false, priority: 32);
                    next.ComboMusic.clip = bgm;
                    next.ComboMusic.loop = true;
                    next.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
                    next.ComboMusic.time = Mathf.Clamp(resumeTime, 0f, Mathf.Max(0f, bgm.length - 0.05f));
                    next.ComboMusic.Play();
                    if (isPaused) next.ComboMusic.Pause();
                }
            }
        }

        public void OnLateUpdate()
        {
            if (!active) return;
            tohnoActor?.ApplyHeadGear(glassesOffActive);
            if (enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Tohno)
                enemyActor.ApplyHeadGear(glassesOffActive);
            if (secondaryEnemyActor != null && secondaryEnemyActor.RigKind == TohnoQteRigKind.Tohno)
                secondaryEnemyActor.ApplyHeadGear(glassesOffActive);
        }

        public void Reset(bool destroyImmediate)
        {
            nanayaChoreo.Reset(destroyImmediate);

            if (comboMusicStarted && lastEntry?.ComboMusic != null)
                lastEntry.ComboMusic.Stop();
            comboMusicStarted = false;

            if (sfxSource != null)
                sfxSource.Stop();
            if (destroyImmediate && sfxHost != null)
            {
                DestroyObj(sfxHost, true);
                sfxHost = null;
                sfxSource = null;
            }

            if (ownsScreenFlash)
            {
                ownsScreenFlash = false;
                bool normalOutroExit = !destroyImmediate
                    && (lastPhase == TohnoQtePhase.OutroWin || lastPhase == TohnoQtePhase.OutroFail);
                if (!normalOutroExit)
                    GameHud.ClearScreenFlash();
            }

            StopAllEffects(destroyImmediate);

            if (tohnoActor != null) { tohnoActor.Dispose(destroyImmediate); tohnoActor = null; }
            if (enemyActor != null) { enemyActor.Dispose(destroyImmediate); enemyActor = null; }
            if (secondaryEnemyActor != null) { secondaryEnemyActor.Dispose(destroyImmediate); secondaryEnemyActor = null; }
            if (decoyActor != null) { decoyActor.Dispose(destroyImmediate); decoyActor = null; }
            spawnedOpponent = TohnoQteOpponent.None;

            if (destroyImmediate) arena.Dispose(immediate: true);
            else arena.SetActive(false);

            active = false;
            glassesOffActive = false;
            lastPhase = TohnoQtePhase.None;
            lastJudgeSeq = 0;
            lastClashTapSeq = 0;
            clashSfxCursor = 0;
            hitStopRemaining = 0f;
            bulletTimeBlend = 0f;
            smoothedClashMeter = 0.42f;
            clashPushKick = 0f;
            clashSparkTimer = 0f;
            lastBeatWasHit = false;
            interimOutroFlashDone = false;
            lastEntry = null;
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool ownHeroUnit)
        {
            _ = drawnWorld;

            var d = unit != null ? TohnoShikiD.Of(unit) : null;
            var trial = d?.QteTrial;
            if (!ownHeroUnit || unit == null || !unit.IsAlive || trial == null || !trial.Active)
            {
                if (active)
                    Reset(destroyImmediate: false);
                return false;
            }

            lastEntry = e;
            owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);

            bool justEntered = !active;
            active = true;
            arena.SetActive(true);
            EnsureActorsAndAudio(owner, trial.Opponent);

            bool isNanayaRoute = trial.Opponent == TohnoQteOpponent.EnemyNanaya;
            bool isDualRoute = trial.Opponent == TohnoQteOpponent.EnemyBoth;
            float rawDt = (isPaused || VfxPlayer.Paused) ? 0f : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f);
            Color branchAccent = ResolveBranchAccent(trial.TargetEvolution);

            SyncBgm(e);
            PruneDeadEffects();

            float btTarget = trial.IsBulletTimeActive ? 1f : 0f;
            float btSpeed = btTarget > bulletTimeBlend ? 11f : 16f;
            bulletTimeBlend = rawDt > 0f ? Mathf.MoveTowards(bulletTimeBlend, btTarget, rawDt * btSpeed) : btTarget;

            if (hitStopRemaining > 0f && rawDt > 0f)
                hitStopRemaining = Mathf.Max(0f, hitStopRemaining - rawDt);

            bool inHitStop = hitStopRemaining > 0f;
            float actorRateMult = inHitStop ? 0.02f : Mathf.Lerp(1.0f, BulletTimeAnimRate, bulletTimeBlend);

            var phase = trial.Phase;
            bool phaseChanged = justEntered || phase != lastPhase;
            if (phaseChanged)
            {
                lastPhase = phase;
                lastBeatWasHit = false;
                interimOutroFlashDone = false;
                clashSparkTimer = 0.20f;
                if (isNanayaRoute)
                    nanayaChoreo.OnEnterPhase(this, owner, entryIndex, unit, phase, branchAccent);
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
                smoothedClashMeter = Mathf.Lerp(smoothedClashMeter, trial.ClashMeter, 1f - Mathf.Exp(-14f * rawDt));
                clashPushKick = Mathf.MoveTowards(clashPushKick, 0f, rawDt * 1.45f);
            }

            if (isNanayaRoute)
                nanayaChoreo.Step(this, owner, entryIndex, unit, trial, rawDt, actorRateMult, inHitStop, phaseChanged, branchAccent);
            else
                StepInterimChoreography(owner, unit, trial, rawDt, actorRateMult, inHitStop, phaseChanged, branchAccent);

            tohnoActor?.ApplyHeadGear(glassesOffActive);
            if (enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Tohno)
                enemyActor.ApplyHeadGear(glassesOffActive);
            if (secondaryEnemyActor != null && secondaryEnemyActor.RigKind == TohnoQteRigKind.Tohno)
                secondaryEnemyActor.ApplyHeadGear(glassesOffActive);

            // Sync grounded mirror reflection pools & contact shadows directly under duelists
            float tAlpha = tohnoActor != null && tohnoActor.Root != null && tohnoActor.Root.activeSelf ? tohnoActor.AppliedAlpha : 0f;
            float eAlpha = enemyActor != null && enemyActor.Root != null && enemyActor.Root.activeSelf ? enemyActor.AppliedAlpha : 0f;
            Color enemyPoolCol = isDualRoute ? DualAccent : (isNanayaRoute ? NanayaAccent : TrueTohnoAccent);
            arena.SetFighterAnchors(
                tohnoActor != null ? tohnoActor.LocalPos : new Vector3(0f, 0f, -2.4f),
                tAlpha,
                enemyActor != null ? enemyActor.LocalPos : new Vector3(0f, 0f, 3.0f),
                eAlpha,
                TohnoGlowCol,
                enemyPoolCol);

            // Subtle violet Nanaya predator aura on Nanaya opponent
            bool showEnemyAura = enemyActor != null && enemyActor.RigKind == TohnoQteRigKind.Nanaya
                && enemyActor.Root != null && enemyActor.Root.activeSelf
                && enemyActor.AppliedAlpha > 0.25f && phase != TohnoQtePhase.OutroWin;
            Vector3 auraPos = enemyActor != null ? enemyActor.WorldPos + Vector3.up * 0.08f : TohnoQteArenaView.StageOrigin;
            Quaternion auraRot = enemyActor?.Root != null ? enemyActor.Root.transform.rotation : Quaternion.identity;
            UnitViews.SyncLoopEffect(ref enemyAuraFx, showEnemyAura, MdxNanayaAura, unit.Id, auraPos, auraRot,
                destroyOnEnd: true, onSpawn: fx =>
                {
                    fx.SetUniformScale(0.78f);
                    fx.SetTint(NanayaAuraTint);
                });

            arena.Step(rawDt, trial, branchAccent, Camera.main);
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
                    SpawnFx(owner, unit, MdxBlackBlink, 0.65f, new Vector3(0f, 0.12f, 3.2f), faceTohno, 1.55f);
                    PlaySfx2D(SfxFlash, 0.85f);
                    arena.TriggerImpactRipple(new Vector3(0f, 0f, 3.2f), branchAccent, 1.15f);
                    break;

                case TohnoQtePhase.Beat1:
                case TohnoQtePhase.Beat2:
                case TohnoQtePhase.Beat3:
                case TohnoQtePhase.Beat4:
                    glassesOffActive = phase >= TohnoQtePhase.Beat4;
                    tohnoActor?.SetClip(phase == TohnoQtePhase.Beat4 ? "morph" : "spell_ready_alternate", 1.5f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                    enemyActor?.SetClip(phase == TohnoQtePhase.Beat2 ? "spell_channel_one" : "attack", 1.35f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                    secondaryEnemyActor?.SetClip("attack_1", 1.30f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                    SpawnFx(owner, unit, MdxSonicCone, 0.55f, new Vector3(0f, 0.75f, 3.5f), faceTohno, 1.35f, branchAccent);
                    PlaySfx2D(SfxDash, 0.90f);
                    break;

                case TohnoQtePhase.Clash:
                    glassesOffActive = true;
                    SpawnFx(owner, unit, MdxHitSpark, 0.50f, new Vector3(0f, 1.15f, 0f), faceMoon, 2.0f);
                    SpawnFx(owner, unit, MdxStarFlash, 0.48f, new Vector3(0f, 1.15f, 0f), faceMoon, 1.65f, branchAccent);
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
                    PlaySfx2D(SfxFinishBurst, 1.00f);
                    PlaySfx2D(SfxDeathLine, 0.95f);
                    TriggerFlash(new Color(1.00f, 0.96f, 0.98f, 0.82f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.34f);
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
                    TriggerFlash(new Color(0.96f, 0.05f, 0.14f, 0.68f), new Color(0.14f, 0f, 0.02f, 0f), 0.32f);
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
                tohnoActor?.SetClip("spell_four_alternate", 1.80f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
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
                TriggerFlash(isPerfect ? new Color(1f, 0.94f, 0.62f, 0.48f) : new Color(0.45f, 0.90f, 1f, 0.32f),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.18f);
                FollowCamera.Shake(isPerfect ? 2.75f : 1.85f, 0.16f);
            }
            else
            {
                tohnoActor?.SetClip("stand_hit_2", 1.25f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOffActive);
                SpawnFx(owner, unit, MdxCutViolet, 0.60f, new Vector3(0f, 1.05f, -1.6f), faceTohno, 2.0f);
                arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.6f), DualAccent, 1.5f);
                PlaySfx2D(SfxNanayaCut, 0.95f);
                TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.54f), new Color(0.18f, 0f, 0.04f, 0f), 0.22f);
                FollowCamera.Shake(2.60f, 0.18f);
            }
        }

        void StepInterimChoreography(UnitViews owner, Unit unit, TohnoQteTrial trial, float rawDt, float actorRateMult, bool inHitStop, bool phaseChanged, Color branchAccent)
        {
            var phase = trial.Phase;
            bool isDual = trial.Opponent == TohnoQteOpponent.EnemyBoth;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.1f, trial.PhaseDuration);

            Vector3 camPos = Stage(new Vector3(-2.65f, 1.38f, -5.05f));
            Vector3 camLook = Stage(new Vector3(0f, 1.55f, 3.8f));
            float fov = 45f;
            float roll = 0f;
            float smooth = isPaused ? 0f : 11f;

            if (phase == TohnoQtePhase.Intro)
            {
                tohnoActor?.SetPose(new Vector3(0f, 0f, -2.5f), new Vector3(0f, 0f, 3.2f));
                enemyActor?.SetPose(new Vector3(isDual ? -1.05f : 0f, 0f, 3.2f), new Vector3(0f, 0f, -2.5f));
                secondaryEnemyActor?.SetPose(new Vector3(1.05f, 0f, 3.35f), new Vector3(0f, 0f, -2.5f));
            }
            else if (TohnoQteTrial.IsTimingBeat(phase))
            {
                TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                float u = Mathf.Clamp01(t / Mathf.Max(0.1f, beat.WindowEnd));
                float ez = trial.PromptResolved ? (lastBeatWasHit ? 3.2f : -1.2f) : Mathf.Lerp(3.6f, -0.7f, u);
                float ey = (phase == TohnoQtePhase.Beat2 && !trial.PromptResolved) ? Mathf.Sin(u * Mathf.PI) * 2.2f : 0f;
                tohnoActor?.SetPose(new Vector3(0f, 0f, -2.1f), new Vector3(0f, 0f, ez));
                enemyActor?.SetPose(new Vector3(isDual ? -0.95f : 0f, ey, ez), new Vector3(0f, 0f, -2.1f));
                secondaryEnemyActor?.SetPose(new Vector3(0.95f, ey * 0.5f, ez + 0.55f), new Vector3(0f, 0f, -2.1f));
                tohnoActor?.SetSpeed(inHitStop ? 0.02f : actorRateMult);
                enemyActor?.SetSpeed(inHitStop ? 0.02f : 1.25f * actorRateMult);
                secondaryEnemyActor?.SetSpeed(inHitStop ? 0.02f : 1.25f * actorRateMult);
                camPos = Stage(new Vector3(-3.95f, 1.38f, -2.15f));
                camLook = Stage(new Vector3(0f, 1.18f, 0.25f));
                fov = 45f - bulletTimeBlend * 2.5f;
                roll = phase == TohnoQtePhase.Beat2 ? -4.5f : 3.5f;
            }
            else if (phase == TohnoQtePhase.Clash)
            {
                float shift = (smoothedClashMeter - 0.5f) * 1.90f + clashPushKick * 0.42f;
                Vector3 tPos = new Vector3(0f, 0f, -ClashHalfSeparation + shift);
                Vector3 ePos = new Vector3(isDual ? -0.58f : 0f, 0f, ClashHalfSeparation + shift);
                tohnoActor?.SetPose(tPos, new Vector3(0f, 0f, ClashHalfSeparation + shift));
                enemyActor?.SetPose(ePos, tPos);
                secondaryEnemyActor?.SetPose(new Vector3(0.58f, 0f, ClashHalfSeparation + 0.28f + shift), tPos);
                tohnoActor?.SetFrozenPose("spell_two", 0.10f, sealsRemoved: true);
                enemyActor?.SetFrozenPose("spell_two", 0.10f, sealsRemoved: true);
                secondaryEnemyActor?.SetFrozenPose("spell_two", 0.10f, sealsRemoved: true);
                if (rawDt > 0f)
                {
                    clashSparkTimer -= rawDt;
                    if (clashSparkTimer <= 0f)
                    {
                        clashSparkTimer = 0.22f;
                        SpawnFx(owner, unit, MdxHitSpark, 0.36f, new Vector3(0f, 1.18f, shift), Quaternion.Euler(0f, t * 210f, 0f), 1.40f);
                        SpawnFx(owner, unit, MdxStarFlash, 0.38f, new Vector3(0f, 1.18f, shift), Quaternion.identity, 1.25f, branchAccent);
                    }
                }
                float orbitRad = (-62f + t * 32f) * Mathf.Deg2Rad;
                camPos = Stage(new Vector3(Mathf.Sin(orbitRad) * 4.25f, 1.40f, shift - Mathf.Cos(orbitRad) * 4.25f));
                camLook = Stage(new Vector3(0f, 1.16f, shift));
                fov = 44f;
                roll = Mathf.Sin(t * 2.6f) * 5.2f;
            }
            else
            {
                float u = Mathf.Clamp01(t / dur);
                if (t >= dur - 0.36f && !interimOutroFlashDone)
                {
                    interimOutroFlashDone = true;
                    TriggerFlash(new Color(1f, 0.94f, 0.96f, 0.08f),
                        phase == TohnoQtePhase.OutroWin ? new Color(1f, 0.92f, 0.96f, 0.95f) : new Color(0.02f, 0.01f, 0.03f, 0.96f), 0.36f);
                }
                camPos = Stage(Vector3.Lerp(new Vector3(3.10f, 1.30f, -2.65f), new Vector3(-2.10f, 1.25f, -4.60f), u));
                camLook = Stage(new Vector3(0f, 1.25f, 0.85f));
            }

            QueueCamera(owner, camPos, camLook, fov, roll, phaseChanged ? 0f : smooth, snapImmediate: phaseChanged);
        }

        void OnClashTap(UnitViews owner, Unit unit, TohnoQteTrial trial, Color branchAccent)
        {
            clashPushKick = Mathf.Min(1f, clashPushKick + 0.45f);
            float shift = (trial.ClashMeter - 0.5f) * 2.0f;
            Vector3 mid = new Vector3(0f, 1.18f, shift);
            SpawnFx(owner, unit, MdxHitSpark, 0.34f, mid, Quaternion.Euler(0f, clashSfxCursor * 67f, 0f), 1.65f);
            SpawnFx(owner, unit, MdxDarkSlash, 0.30f, mid, Quaternion.Euler(0f, clashSfxCursor * -53f, 0f), 1.25f);
            SpawnFx(owner, unit, MdxStarFlash, 0.34f, mid, Quaternion.identity, 1.40f, branchAccent);
            SpawnFx(owner, unit, MdxAirRing, 0.30f, mid, Quaternion.Euler(90f, 0f, 0f), 0.72f, branchAccent);
            arena.TriggerImpactRipple(new Vector3(0f, 0f, shift), branchAccent, 0.95f);

            string sfx = ClashSfxCycle[clashSfxCursor % ClashSfxCycle.Length];
            clashSfxCursor++;
            PlaySfx2D(sfx, 0.94f);
            FollowCamera.Shake(1.60f, 0.09f);
        }

        // --- Shared Helpers exposed to Choreography Modules ---

        void EnsureActorsAndAudio(UnitViews owner, TohnoQteOpponent opponent)
        {
            if (sfxHost == null)
            {
                sfxHost = new GameObject("TohnoQteAudio2D") { hideFlags = HideFlags.DontSave };
                sfxSource = UnitViews.AddAudioSource(sfxHost, spatial: false, priority: 24);
                if (isPaused && sfxSource != null) sfxSource.Pause();
            }

            var tohnoPrefab = owner.ResolveTohnoShikiModel(0);
            var nanayaPrefab = owner.ResolveTohnoShikiModel(1);

            if (tohnoActor == null && tohnoPrefab != null)
            {
                tohnoActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteHeroActor", TohnoQteRigKind.Tohno, isPaused);
                tohnoActor?.SetPose(new Vector3(0f, 0f, -2.5f), new Vector3(0f, 0f, 3.2f));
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
                        enemyActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteMirrorTohnoActor", TohnoQteRigKind.Tohno, isPaused);
                        enemyActor?.SetPose(new Vector3(0f, 0f, 3.2f), new Vector3(0f, 0f, -2.5f));
                        decoyActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteMirrorDecoyActor", TohnoQteRigKind.Tohno, isPaused);
                        decoyActor?.SetAlpha(0f);
                    }
                }
                else if (opponent == TohnoQteOpponent.EnemyBoth)
                {
                    var nPref = nanayaPrefab != null ? nanayaPrefab : tohnoPrefab;
                    if (nPref != null)
                    {
                        enemyActor = TohnoQteActor.Spawn(nPref, "TohnoQteDualNanayaActor", TohnoQteRigKind.Nanaya, isPaused);
                        enemyActor?.SetPose(new Vector3(-1.05f, 0f, 3.2f), new Vector3(0f, 0f, -2.5f));
                    }
                    if (tohnoPrefab != null)
                    {
                        secondaryEnemyActor = TohnoQteActor.Spawn(tohnoPrefab, "TohnoQteDualTohnoActor", TohnoQteRigKind.Tohno, isPaused);
                        secondaryEnemyActor?.SetPose(new Vector3(1.05f, 0f, 3.35f), new Vector3(0f, 0f, -2.5f));
                    }
                }
                else
                {
                    var nPref = nanayaPrefab != null ? nanayaPrefab : tohnoPrefab;
                    if (nPref != null)
                    {
                        enemyActor = TohnoQteActor.Spawn(nPref, "TohnoQteEnemyNanayaActor", TohnoQteRigKind.Nanaya, isPaused);
                        enemyActor?.SetPose(new Vector3(0f, 0f, 3.2f), new Vector3(0f, 0f, -2.5f));
                        decoyActor = TohnoQteActor.Spawn(nPref, "TohnoQteEnemyDecoyActor", TohnoQteRigKind.Nanaya, isPaused);
                        decoyActor?.SetAlpha(0f);
                    }
                }
            }
        }

        void SyncBgm(UnitViews.Entry e)
        {
            if (e?.Transform == null) return;
            if (!GameSettings.Current.MusicEnabled)
            {
                if (comboMusicStarted && e.ComboMusic != null && e.ComboMusic.isPlaying)
                    e.ComboMusic.Stop();
                comboMusicStarted = false;
                return;
            }
            if (!comboMusicStarted)
            {
                var bgm = LoadAudioClip(SfxQteBgm);
                if (bgm != null)
                {
                    if (e.ComboMusic == null)
                        e.ComboMusic = UnitViews.AddAudioSource(e.Transform.gameObject, spatial: false, priority: 32);
                    e.ComboMusic.clip = bgm;
                    e.ComboMusic.loop = true;
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
                    e.ComboMusic.time = 0f;
                    e.ComboMusic.Play();
                    if (isPaused) e.ComboMusic.Pause();
                    comboMusicStarted = true;
                }
            }
            else if (e.ComboMusic != null)
            {
                e.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
            }
        }

        internal void QueueCamera(UnitViews owner, Vector3 camPos, Vector3 camLook, float fov, float roll, float smooth, bool snapImmediate)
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
            });
        }

        internal void SpawnFx(
            UnitViews owner,
            Unit unit,
            string path,
            float lifetime,
            Vector3 localPos,
            Quaternion rot,
            float scale = 1f,
            Color? tint = null)
        {
            var fx = owner.SpawnTimed(path, unit, -1, null, lifetime, Stage(localPos), rot, destroyImmediate: true);
            if (fx == null) return;
            if (Mathf.Abs(scale - 1f) > 1e-3f) fx.SetUniformScale(scale);
            if (tint.HasValue) fx.SetTint(tint.Value);
            activeFx.Add(fx);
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
            if (actor == null || actor.Prefab == null || actor.Root == null || !actor.Root.activeSelf || string.IsNullOrEmpty(actor.CurrentClip))
                return;
            bool sealsOff = glassesOffActive;
            System.Action<Transform> fixHead = actor.RigKind == TohnoQteRigKind.Tohno
                ? root =>
                {
                    if (root == null) return;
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
                : null;
            owner.SpawnIkkiAfterimage(
                actor.Prefab,
                actor.WorldPos,
                actor.Root.transform.rotation,
                actor.CurrentClip,
                actor.CurrentClipTime,
                ownerEntryIndex: entryIndex,
                timeScale: 1f,
                animRate: 0f,
                freezeDuration: 0.05f,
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

        internal void TriggerFlash(Color startColor, Color endColor, float duration)
        {
            ownsScreenFlash = true;
            GameHud.TriggerScreenFlash(startColor, endColor, duration);
        }

        void PruneDeadEffects()
        {
            for (int i = activeFx.Count - 1; i >= 0; i--)
                if (activeFx[i] == null || !activeFx[i].IsAlive)
                    activeFx.RemoveAt(i);
        }

        void StopAllEffects(bool destroyImmediate)
        {
            for (int i = 0; i < activeFx.Count; i++)
            {
                var fx = activeFx[i];
                if (fx != null && fx.IsAlive)
                {
                    if (destroyImmediate) fx.Destroy();
                    else fx.Stop();
                }
            }
            activeFx.Clear();
            if (enemyAuraFx != null)
            {
                if (enemyAuraFx.IsAlive)
                {
                    if (destroyImmediate) enemyAuraFx.Destroy();
                    else enemyAuraFx.Stop();
                }
                enemyAuraFx = null;
            }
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

        internal Vector3 Stage(Vector3 local) => TohnoQteArenaView.StageOrigin + local;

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

        static void DestroyObj(Object obj, bool immediate)
        {
            if (obj == null) return;
            if (immediate || !Application.isPlaying) Object.DestroyImmediate(obj);
            else Object.Destroy(obj);
        }
    }
}
