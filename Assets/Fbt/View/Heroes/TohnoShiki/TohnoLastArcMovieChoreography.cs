using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Two standalone non-QTE cinema movies staged inside the real 3D Tohno Mansion Grand Foyer
    /// (<see cref="TohnoMansionMovieStage"/>) under sculpted nocturnal moonlight, sharing the opening
    /// (<c>0.00–2.82 s</c>: low-angle standoff → Pure Nanaya G Cut 0 Opener cleanly framed below the chandelier →
    /// continuous <c>spell_slam_three</c> calligraphic spiral whip-arc &amp; bilateral horizontal Image-2 velocity smear →
    /// dry steel knife flight) and diverging into two dedicated F10 presets:
    /// <list type="number">
    /// <item><b>Movie 1 (<see cref="TohnoQteOpponent.TohnoLastArcMovie"/>, 6.20 s) — Kyokushi: Nanaya</b>:
    /// Embedded heart pierce (<c>stand_hit_2</c> upright stagger + embedded steel knife) + flush upside-down shoulder handstand
    /// (<c>spell_channel_three</c>) → two-beat contact-locked neck snap (<c>spell_channel_three</c> downward wrench + <c>death</c>
    /// whiplash → <c>spell_channel_four</c> recoil &amp; crisp crimson spray) → tucked parabolic backflip vault
    /// (<c>spell_throw_six</c> inverted-to-upright flip leaving a fading aerial ghost behind) → low front-3/4 hero Cut 3 landing
    /// (<c>spell_throw_six</c> + <c>bbb.mdx</c>) with Tohno collapsed dead onto the bloodstained carpet behind.</item>
    /// <item><b>Movie 2 (<see cref="TohnoQteOpponent.TohnoInterceptMovie"/>, 7.20 s) — Unsealed Tohno Whirlwind Intercept → Direct True Tohno G</b>:
    /// Tohno starts unsealed (glasses OFF, unarmed from <c>0.00 s</c>) → grounded two-image MBAACC whirlwind knife-catch
    /// (<c>spell_two</c> + mirrored white spiral whip-arc → <c>attack_alternate</c> upright catch stealing Nanaya's blade) →
    /// skips glasses removal &amp; purple aura entirely, exploding straight into <c>spell_two_alternate</c> slashes with the caught knife
    /// while unarmed Nanaya reacts through native <c>stand_hit_2</c> (Slash #1) → <c>stand_hit_1</c> knockback → <c>stand_hit_3</c>
    /// cripple (Slash #2) → kneeling <c>death</c> shattered cleanly by the Cut 4 downward plunge.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoLastArcMovieChoreography
    {
        internal const float Wc3ToMeters = TrueTohnoCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        internal const float Aspect4x3 = 4f / 3f;

        // Movie 1 (Kyokushi: Nanaya) MDX, Masks & Audio
        const string MdxStanceFlash = AbilityVisual.PureNanayaStanceMdx;
        const string MdxThrowSlash = AbilityVisual.PureNanayaThrowSlashMdx;
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        internal const string MdxBloodSpray = "garena/blood_by_wood_effect_blood_biaoxue_2.mdx";
        const string MdxBloodBoom = "war3mapimported/blood-boom.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";

        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";

        const string SfxStanceVoice = "TohnoShiki/Nanaya_Guse";
        const string SfxStanceFlash = "TohnoShiki/Kof-P";
        const string SfxOpenerVoice = "TohnoShiki/QY-G3";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        internal const string SfxLaunchWhoosh = "TohnoShiki/YY-F2";
        const string SfxImpactZq = "TohnoShiki/ZQ";
        internal const string SfxFinishBurst = "TohnoShiki/YY-F3";
        const string SfxFinishVoice = "TohnoShiki/QY-G4";
        const string SfxNeckSnap = "TohnoShiki/YUEYE-F22PX";

        const string BgmTohnoInterceptTheme = "TohnoShiki/MovieTohnoInterceptBgm";

        // Smooth equal-power musical transition into Tohno's theme starting right as his Mystic Eyes flare & whirlwind launches (3.38 -> 4.02 s)!
        const float TM2ThemeCrossfadeStart = 3.38f;
        const float TM2ThemeCrossfadeDuration = 0.64f;
        const float TM2ThemeStartOffsetSec = 0.18f; // skips 0.22 s leading silence so chorus hits cleanly on the whirlwind -> impact catch!
        const float TM2ThemeGainScale = 0.80f;      // loudness-matches -4.8 dB theme cleanly against -8.7 dB Nanaya bgm-qy1
        const float TM2ThemeFadeOutStart = 9.00f;   // gradual fade-out across the closing moonlight eclipse & fade-to-black (9.00 -> 12.05 s)

        static readonly Color FlashRedSoft = new Color(0.95f, 0.06f, 0.14f, 0.40f);
        static readonly Color FlashRed75 = new Color(1.00f, 0.00f, 0.00f, 0.68f);
        internal static readonly Color FlashRed90 = new Color(1.00f, 0.00f, 0.00f, 0.86f);
        internal static readonly Color FlashWhite100 = new Color(1.00f, 1.00f, 1.00f, 1.00f);
        internal static readonly Color FlashWhite90 = new Color(1.00f, 1.00f, 1.00f, 0.88f);
        internal static readonly Color FlashClear = new Color(0f, 0f, 0f, 0f);
        internal static readonly Color ThrowRingSilver = new Color(0.86f, 0.94f, 1.00f, 1f);
        static readonly Color ThrowSlashTint = new Color(0.86f, 0.30f, 1.00f, 1f);
        static readonly Color VelocitySmearRim = new Color(0.32f, 0.58f, 0.98f, 0.36f);
        static readonly Color OpenerGlintTint = new Color(1.00f, 0.92f, 0.94f, 1f);
        internal static readonly Color WhirlStreakTint = new Color(0.94f, 0.97f, 1.00f, 1f);

        internal static readonly Quaternion FaceScreenRight = Quaternion.Euler(0f, 90f, 0f);
        internal static readonly Quaternion FaceScreenLeft = Quaternion.Euler(0f, -90f, 0f);
        static readonly Quaternion OpenerHeroRot = Quaternion.Euler(0f, -105f, 0f);

        // Centered Grand Foyer duel anchors (ZERO actor jump at branch divergence!)
        internal const float NanayaStartX = -1.48f;
        const float NanayaThrowX = -0.98f;
        internal const float TohnoX = 1.38f;
        const float KnifeReleaseY = 1.04f;
        internal const float HeartHeightY = 1.22f;

        // Movie 1 (Kyokushi: Nanaya) contact & landing coordinates (measured directly from qiye1 / toono_shiki2 bones!)
        const float NeckSnapRootY = 1.26f;  // spell_channel_four head=+0.50 m -> world 1.76 m cleanly ABOVE whiplashed Tohno head (1.57 m) & boots below chandelier!
        const float NeckSnapRecoilY = 1.38f;
        const float NanayaLandX = TohnoX + 2.02f; // +3.40 m (clean foreground separation from dead Tohno behind)
        const float AerialGhostStartAlpha = 150f / 255f;
        const float AerialGhostFadeDuration = 0.68f;

        // Shared opening timeline markers (0.00..2.82 s)
        const float TAct1BOpener = 0.65f;
        const float TAct1CWindup = 1.35f;
        const float TAct1DSnap = 1.72f;
        const float TAct1DThrowRelease = 1.78f;
        const float TAct1DVanishStart = 1.88f;
        const float TAct1DVanishEnd = 1.98f;
        const float TAct1EKnifeTrack = 2.06f;
        internal const float TBranchDiverge = 2.82f;

        // Movie 1 (Kyokushi: Nanaya, PureMovieDuration = 9.40 s) — 100% causal & synchronized staging
        const float TM1KnifePierce = 2.88f;
        const float TM1VaultEnter = 2.91f;
        const float TM1PalmPlant = 3.03f;
        const float TM1HandstandSettled = 3.24f;
        const float TM1NeckSnap = 3.58f;
        const float TM1FlashSfx = 3.88f;
        const float TM1VaultLeap = 3.98f;
        const float TM1Touchdown = 4.38f;   // Boots plant on carpet at exact spell_slam_two@0.455s == spell_one@0.853s height (chestY=0.85 m)!
        const float TM1LandCut3 = 4.60f;    // Cut 7 enters AFTER 220 ms visible spell_one touchdown -> knee squash -> exact Kyokushi kneel!
        const float TM1EclipseStart = 5.45f;
        const float TM1EclipseFull = 7.35f;
        const float TM1FadeOutStart = 8.35f;
        const float TM1FadeOutFull = 9.60f;

        struct ScreenFxSpec
        {
            public bool Active;
            public float ImpactIntensity;
            public float ImpactInvert;
            public float GradeTint;
            public float Vignette;
            public float Flash;
            public float BgDark;
            public float Embers;
            public float InkExplosionAge;
            public float Phase;
            public bool CoolPalette;
        }

        readonly TohnoMansionMovieStage mansionStage = new TohnoMansionMovieStage();
        readonly TohnoInterceptMovieChoreography interceptMovie = new TohnoInterceptMovieChoreography();
        readonly List<Renderer> screenMaskScratch = new List<Renderer>(16);

        TohnoNanayaOpenerRig openerRig;
        ScreenFxSpec activeScreenFx;

        VfxPlayer.Effect knifeFx;
        Vector3 knifeLocalPos;
        bool knifeSpawned;

        int lastCutId = -1;
        float currentCrimsonAccent;
        float currentHeroEclipse;
        float currentHeroFadeOut;
        bool hasHeroSpotlight;
        Vector3 currentHeroSpotlightWorld;
        Vector3 m1HandstandEndChestLocal;
        Vector3 m1SnapEndChestLocal;
        Vector3 m1GhostAnchorRootLocal;
        bool hasM1HandstandEndChest;
        bool hasM1SnapEndChest;

        internal TohnoMansionMovieStage MansionStage => mansionStage;
        internal bool KnifeSpawned => knifeSpawned;
        internal Vector3 KnifeLocalPos { get => knifeLocalPos; set => knifeLocalPos = value; }
        internal float CurrentCrimsonAccent { get => currentCrimsonAccent; set => currentCrimsonAccent = value; }
        internal void SetHeroMoonlightEclipse(float eclipse01, Vector3 heroSpotlightWorld, float heroFadeOut01 = 0f)
        {
            currentHeroEclipse = Mathf.Clamp01(eclipse01);
            currentHeroFadeOut = Mathf.Clamp01(heroFadeOut01);
            if (currentHeroEclipse > 0.005f)
            {
                hasHeroSpotlight = true;
                currentHeroSpotlightWorld = heroSpotlightWorld;
            }
        }

        // Shared opening cues
        bool cueOpenerFired;
        bool cueSpinFired;
        bool cueSnapFired;
        bool cueThrowFired;
        bool cueBlinkFired;

        // Movie 1 cues
        bool cueHeartPierceFired;
        bool cueVaultEnterFired;
        bool cuePalmPlantFired;
        bool cueNeckSnapFired;
        bool cueNeckFlashSfxFired;
        bool cueVaultLeapFired;
        bool cueLandFired;

        public void Reset(bool destroyImmediate)
        {
            ClearKnife(destroyImmediate);
            interceptMovie.Reset(destroyImmediate);

            if (openerRig != null)
            {
                if (destroyImmediate)
                {
                    openerRig.DestroyRig();
                    openerRig = null;
                }
                else
                {
                    openerRig.SetAlpha(0f);
                }
            }

            activeScreenFx = default;
            screenMaskScratch.Clear();

            if (destroyImmediate) mansionStage.Dispose(true);
            else mansionStage.SetActive(false);

            lastCutId = -1;
            currentCrimsonAccent = 0f;
            currentHeroEclipse = 0f;
            currentHeroFadeOut = 0f;
            hasHeroSpotlight = false;
            hasM1HandstandEndChest = false;
            hasM1SnapEndChest = false;
            m1HandstandEndChestLocal = new Vector3(TohnoX + 0.36f, 2.28f, 0.02f);
            m1SnapEndChestLocal = new Vector3(TohnoX + 0.44f, 2.40f, 0.02f);
            m1GhostAnchorRootLocal = new Vector3(TohnoX + 0.44f, NeckSnapRecoilY, 0.02f);

            cueOpenerFired = false;
            cueSpinFired = false;
            cueSnapFired = false;
            cueThrowFired = false;
            cueBlinkFired = false;

            cueHeartPierceFired = false;
            cueVaultEnterFired = false;
            cuePalmPlantFired = false;
            cueNeckSnapFired = false;
            cueNeckFlashSfxFired = false;
            cueVaultLeapFired = false;
            cueLandFired = false;
        }

        internal void ClearStandaloneScreenFx()
        {
            activeScreenFx = default;
            screenMaskScratch.Clear();
            if (HoverOutlineRenderFeature.HasSumiE)
                HoverOutlineRenderFeature.ClearSumiE();
        }

        internal void ApplyStandaloneScreenFx()
        {
            if (activeScreenFx.Active)
            {
                HoverOutlineRenderFeature.SetSumiE(
                    screenMaskScratch,
                    null,
                    activeScreenFx.ImpactIntensity,
                    activeScreenFx.GradeTint,
                    activeScreenFx.Vignette,
                    activeScreenFx.Flash,
                    0f, 0f, 0f,
                    activeScreenFx.Phase,
                    activeScreenFx.Embers,
                    new Vector4(-1f, -1f, -1f, 0f),
                    new Vector4(activeScreenFx.InkExplosionAge, 0f, activeScreenFx.BgDark, activeScreenFx.ImpactInvert),
                    activeScreenFx.CoolPalette);
            }
            else if (HoverOutlineRenderFeature.HasSumiE)
            {
                HoverOutlineRenderFeature.ClearSumiE();
            }
        }

        public void SyncExtraVfxClocks(float scale)
        {
            if (knifeFx != null && knifeFx.IsAlive)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.TimeScale = scale;
            }
        }

        public void SyncMansionLighting(float rawDt, Vector3 camWorldPos, Vector3 camLookWorld, float dim01, float heroFillBoost)
        {
            mansionStage.Step(rawDt, camWorldPos, camLookWorld, dim01, heroFillBoost, currentCrimsonAccent,
                currentHeroEclipse, hasHeroSpotlight ? (Vector3?)currentHeroSpotlightWorld : null, currentHeroFadeOut);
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
            _ = unit;
            _ = branchAccent;

            if (phase == TohnoQtePhase.Intro)
            {
                Reset(destroyImmediate: false);
                mansionStage.SetActive(true);
                EnsureOpenerRig(owner, dir.EnemyActor);
                dir.GlassesOffActive = false;
                dir.AllowMorphGlassesProp = false;
                dir.DecoyActor?.ClearMotionSmear();
                dir.DecoyActor?.SetAlpha(0f);
                dir.SecondaryEnemyActor?.SetAlpha(0f);
                dir.TohnoActor?.ResetPoseBlend();
                dir.TohnoActor?.ClearMotionSmear();
                dir.TohnoActor?.SetKnifeVisible(false);
                dir.EnemyActor?.ResetPoseBlend();
                dir.EnemyActor?.ClearMotionSmear();
                dir.EnemyActor?.SetKnifeVisible(true);
                dir.TohnoActor?.SetAlpha(1f);
                dir.EnemyActor?.SetAlpha(1f);
            }
        }

        public TohnoQteFrameCamera Step(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQteTrial trial,
            float rawDt,
            bool inHitStop,
            bool phaseChanged)
        {
            _ = rawDt;
            mansionStage.SetActive(true);

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            var decoy = dir.DecoyActor;
            EnsureOpenerRig(owner, nanaya);
            dir.SecondaryEnemyActor?.SetAlpha(0f);

            bool isInterceptMovie = trial.Opponent == TohnoQteOpponent.TohnoInterceptMovie;
            float movieDur = TohnoQteTrial.GetIntroDuration(trial.Opponent);
            float t = trial.Phase == TohnoQtePhase.OutroWin
                ? movieDur + trial.PhaseElapsed
                : trial.PhaseElapsed;

            var fc = new TohnoQteFrameCamera
            {
                Position = dir.Stage(new Vector3(0f, 1.32f, -7.35f)),
                LookTarget = dir.Stage(new Vector3(0f, 1.72f, 1.80f)),
                Fov = 39.5f,
                RollDeg = 0f,
                SmoothRate = dir.IsPaused ? 0f : 12f,
                SnapImmediate = false,
                VfxTimeScale = inHitStop ? 0.04f : 1.0f,
                RimSuppress = 0f,
                StudioKeyBoost = 0.35f,
                BgmDuck = 0f,
            };

            Vector3 nanayaShadowPos = new Vector3(NanayaStartX, 0f, 0f);
            float nanayaShadowAlpha = 1f;
            float nanayaShadowSX = 1.25f;
            float nanayaShadowSZ = 0.92f;
            Vector3 tohnoShadowPos = new Vector3(TohnoX, 0f, 0f);
            float tohnoShadowAlpha = 1f;
            float tohnoShadowSX = 1.18f;
            float tohnoShadowSZ = 0.90f;

            bool showDecoy = false;
            bool showTohnoEcho = false;
            bool showSpinArcs = false;
            bool showWhirlStreaks = false;
            bool showCatchWave = false;
            bool showKnifeStreak = false;
            bool showKnifeLight = false;
            bool showBladeGlint = false;
            bool showOpenerRig = false;
            currentCrimsonAccent = 0f;
            currentHeroEclipse = 0f;
            currentHeroFadeOut = 0f;
            hasHeroSpotlight = false;
            activeScreenFx = default;
            screenMaskScratch.Clear();
            int cutId;

            if (t < TBranchDiverge)
            {
                cutId = StepSharedOpening(
                    dir, owner, unit, tohno, nanaya, decoy, t, isInterceptMovie,
                    ref fc,
                    ref nanayaShadowPos, ref nanayaShadowAlpha,
                    ref tohnoShadowPos, ref tohnoShadowAlpha,
                    ref showDecoy, ref showSpinArcs, ref showWhirlStreaks,
                    ref showKnifeStreak, ref showKnifeLight,
                    ref showBladeGlint, ref showOpenerRig);
            }
            else if (!isInterceptMovie)
            {
                cutId = StepMovie1KyokushiFinish(
                    dir, owner, entryIndex, unit, tohno, nanaya, decoy, t,
                    ref fc,
                    ref nanayaShadowPos, ref nanayaShadowAlpha,
                    ref tohnoShadowPos, ref tohnoShadowAlpha,
                    ref tohnoShadowSX, ref tohnoShadowSZ,
                    ref showDecoy, ref showKnifeStreak, ref showKnifeLight, ref showBladeGlint);
            }
            else
            {
                cutId = interceptMovie.Step(
                    this, dir, owner, unit, tohno, nanaya, t,
                    ref fc,
                    ref nanayaShadowPos, ref nanayaShadowAlpha,
                    ref nanayaShadowSX, ref nanayaShadowSZ,
                    ref tohnoShadowPos, ref tohnoShadowAlpha,
                    ref showTohnoEcho, ref showSpinArcs, ref showWhirlStreaks,
                    ref showCatchWave, ref showKnifeStreak, ref showKnifeLight, ref showBladeGlint);
            }

            mansionStage.UpdateContactShadows(
                nanayaShadowPos, nanayaShadowAlpha,
                tohnoShadowPos, tohnoShadowAlpha,
                nanayaShadowSX, nanayaShadowSZ,
                tohnoShadowSX, tohnoShadowSZ);

            if (!showDecoy)
            {
                decoy?.ClearMotionSmear();
                decoy?.SetAlpha(0f);
            }
            if (!showTohnoEcho)
                interceptMovie.HideSpinEchoes();
            if (!showOpenerRig && openerRig != null)
                openerRig.SetAlpha(0f);
            if (!showSpinArcs)
                mansionStage.HideSpinArcs();
            if (!showWhirlStreaks)
                mansionStage.HideWhirlwindStreaks();
            if (!showCatchWave)
                mansionStage.HideCatchShockwave();
            if (!showKnifeStreak)
                mansionStage.HideKnifeStreak();
            if (!showKnifeLight)
                mansionStage.HideKnifeLight();
            if (!showBladeGlint)
                mansionStage.HideBladeGlint();

            if (activeScreenFx.Active && owner != null)
            {
                owner.QueueCinematicScreenFx(
                    screenMaskScratch,
                    activeScreenFx.ImpactIntensity,
                    activeScreenFx.ImpactInvert,
                    activeScreenFx.GradeTint,
                    activeScreenFx.Vignette,
                    activeScreenFx.Flash,
                    activeScreenFx.BgDark,
                    activeScreenFx.Embers,
                    activeScreenFx.InkExplosionAge,
                    activeScreenFx.Phase,
                    activeScreenFx.CoolPalette);
            }

            // Movie 2 musical takeover: Nanaya's bgm-qy1 dips in bullet-time suspense (2.82..3.38 s),
            // then smoothly crossfades into Tohno's heroic theme right as his whirlwind intercept explodes (3.38..4.02 s)!
            if (isInterceptMovie && t >= TM2ThemeCrossfadeStart)
            {
                float rawBlend = Mathf.Clamp01((t - TM2ThemeCrossfadeStart) / TM2ThemeCrossfadeDuration);
                fc.BgmDuck = 0.76f; // keep primary Nanaya BGM monotonically fading out (never swells back up mid-crossfade!)
                fc.BgmOverrideTrack = BgmTohnoInterceptTheme;
                fc.BgmOverrideBlend = rawBlend * rawBlend * (3f - 2f * rawBlend);
                fc.BgmOverrideStartTime = TM2ThemeStartOffsetSec;
                fc.BgmOverrideGainScale = TM2ThemeGainScale;
            }
            // Movie 1 BGM: very soft onset during the final moonlight eclipse hold, then smoothly hands off to
            // TohnoQteDirectorView's 2.60 s post-movie fade-out tail (NEVER cuts off abruptly!).
            // Movie 2 (Intercept): gradual smoothstep fade-out across the closing eclipse & fade-to-black so
            // Tohno's theme glides to silence right as the movie ends (never bleeds past the movie into Round 11).
            if (isInterceptMovie && t >= TM2ThemeFadeOutStart)
            {
                float totalDur = TohnoQteTrial.InterceptMovieDuration + TohnoQteTrial.PureMovieOutroDuration;
                float fadeU = Mathf.Clamp01((t - TM2ThemeFadeOutStart) / Mathf.Max(0.1f, totalDur - TM2ThemeFadeOutStart));
                fc.BgmOutroFade = fadeU * fadeU * (3f - 2f * fadeU);
            }
            else if (!isInterceptMovie && t >= 8.15f)
            {
                float softU = Mathf.Clamp01((t - 8.15f) / (TohnoQteTrial.PureMovieDuration + TohnoQteTrial.PureMovieOutroDuration - 8.15f));
                fc.BgmOutroFade = softU * softU * 0.24f;
            }

            // Pure movies (Movie 1 & Movie 2) flow seamlessly from Intro into OutroWin inside the exact same
            // final moonlight shot (cutId 7 / 16): NEVER hard-snap the camera on Intro -> OutroWin!
            bool hardCut = lastCutId < 0 || cutId != lastCutId;
            lastCutId = cutId;
            fc.SnapImmediate = hardCut;
            return fc;
        }

        // =========================================================================
        // SHARED OPENING (0.00..2.82 s): Standoff -> Opener -> Throw (Image 1+2) -> Knife Flight
        // =========================================================================
        int StepSharedOpening(
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            TohnoQteActor tohno,
            TohnoQteActor nanaya,
            TohnoQteActor decoy,
            float t,
            bool isInterceptMovie,
            ref TohnoQteFrameCamera fc,
            ref Vector3 nanayaShadowPos,
            ref float nanayaShadowAlpha,
            ref Vector3 tohnoShadowPos,
            ref float tohnoShadowAlpha,
            ref bool showDecoy,
            ref bool showSpinArcs,
            ref bool showWhirlStreaks,
            ref bool showKnifeStreak,
            ref bool showKnifeLight,
            ref bool showBladeGlint,
            ref bool showOpenerRig)
        {
            Vector3 tohnoPos = new Vector3(TohnoX, 0f, 0f);
            Vector3 nanaya2DOpenLook = new Vector3(TohnoX, 0f, -0.64f);
            tohnoShadowPos = tohnoPos;
            tohnoShadowAlpha = 1f;

            // Movie 2 (Intercept): Tohno starts unsealed (glasses OFF, unarmed — catches Nanaya's knife!)
            // Movie 1 (Kyokushi): Tohno has glasses ON, unarmed.
            dir.GlassesOffActive = isInterceptMovie;
            dir.AllowMorphGlassesProp = false;
            tohno?.ClearMotionSmear();
            tohno?.SetAlpha(1f);
            tohno?.SampleChoreoPose("stand_alternate", t, tohnoPos, new Vector3(NanayaStartX, 0f, 0f),
                wrapLoop: true, sealsRemoved: isInterceptMovie, blendSec: 0f);
            tohno?.SetKnifeVisible(false);

            if (t < TAct1BOpener)
            {
                // 0.00..0.65 s: Tight dramatic nocturnal foyer standoff with low-angle push-in
                float u = Mathf.Clamp01(t / TAct1BOpener);
                Vector3 nPos = new Vector3(NanayaStartX, 0f, 0f);
                nanayaShadowPos = nPos;

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(1f);
                nanaya?.SampleChoreoPose("stand", t, nPos, tohnoPos, wrapLoop: true, blendSec: 0f);
                nanaya?.SetKnifeVisible(true);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(-0.04f, 1.34f, -7.35f), new Vector3(-0.06f, 1.28f, -6.55f), EaseOut(u)));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(-0.04f, 1.72f, 1.80f), new Vector3(-0.04f, 1.62f, 1.40f), EaseOut(u)));
                fc.Fov = Mathf.Lerp(39.5f, 37.5f, u);
                fc.RimSuppress = 0.06f;
                fc.StudioKeyBoost = 0.42f;
                return 0;
            }

            if (t < TAct1CWindup)
            {
                // 0.65..1.35 s: Pure Nanaya G Cut 0 Opener — raised knife & star glint framed cleanly against Full Moon BELOW chandelier!
                float lt = t - TAct1BOpener;
                float u = Mathf.Clamp01(lt / (TAct1CWindup - TAct1BOpener));
                float zoomEase = u * (2f - u);
                float backstepU = Mathf.Clamp01(lt / 0.24f);
                backstepU = backstepU * (2f - backstepU);

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                float clamped = Mathf.Min(lt, 0.52f);
                float openerAnimT = clamped <= 0.02f ? clamped : 0.02f + (clamped - 0.02f) * 0.50f;
                float backstepShift = Mathf.Lerp(0.05f, 0.40f, backstepU);
                Vector3 openerLocal = new Vector3(NanayaStartX - backstepShift * 1.40f, 0f, -backstepShift * 0.22f);
                if (openerRig != null && openerRig.Root != null)
                {
                    showOpenerRig = true;
                    openerRig.Root.transform.SetPositionAndRotation(dir.Stage(openerLocal), OpenerHeroRot);
                    openerRig.Sample(openerAnimT);
                    openerRig.SetAlpha(1f);
                }

                float anchorX = NanayaStartX - backstepShift;
                nanayaShadowPos = new Vector3(anchorX, 0f, 0f);
                currentCrimsonAccent = Mathf.Lerp(0.42f, 0.14f, u);

                // Elevated eye-level camera drops the chandelier cleanly above the frame so the raised blade gleams beside the Full Moon!
                Vector3 camLocal = new Vector3(anchorX, 0f, 0f) + Vector3.Lerp(new Vector3(-0.14f, 1.64f, -3.10f), new Vector3(-0.06f, 1.58f, -2.76f), zoomEase);
                Vector3 lookLocal = new Vector3(anchorX + 0.56f, Mathf.Lerp(1.52f, 1.48f, zoomEase), 0.35f);
                fc.Position = dir.Stage(camLocal);
                fc.LookTarget = dir.Stage(lookLocal);
                fc.Fov = Mathf.Lerp(43.5f, 40.0f, zoomEase);
                fc.RollDeg = Mathf.Lerp(3.2f, 0.5f, zoomEase);
                fc.RimSuppress = 0.26f;
                fc.StudioKeyBoost = 0.72f;

                if (!cueOpenerFired)
                {
                    cueOpenerFired = true;
                    Quaternion flashRot = Quaternion.LookRotation((camLocal - new Vector3(anchorX, 1.34f, 0.14f)).normalized, Vector3.up);
                    var flashFx = dir.SpawnFx(owner, unit, MdxStanceFlash, 0.56f,
                        new Vector3(anchorX + 0.08f, 1.34f, 0.16f), flashRot, 1.0f);
                    if (flashFx != null) flashFx.Scale = 0.21f;
                    dir.PlayVoice2D(SfxStanceVoice, 0.96f);
                    dir.PlaySfx2D(SfxStanceFlash, 0.90f);
                    dir.PlayVoice2D(SfxOpenerVoice, 0.96f);
                    dir.TriggerFlash(FlashRedSoft, FlashClear, 0.32f, MaskDiagonalSlash);
                }

                float glintEnv = Mathf.Sin(Mathf.Clamp01((lt - 0.16f) / 0.44f) * Mathf.PI);
                if (glintEnv > 0.04f)
                {
                    showBladeGlint = true;
                    Vector3 bladeTipWorld = dir.Stage(new Vector3(anchorX + 0.33f, 2.34f, -0.02f));
                    mansionStage.UpdateBladeGlint(bladeTipWorld, fc.Position,
                        Mathf.Lerp(0.20f, 0.38f, glintEnv), glintEnv * 0.96f, OpenerGlintTint, rollDeg: 14f + lt * 30f);
                }
                return 1;
            }

            if (t < TAct1DSnap)
            {
                // 1.35..1.72 s: MBAACC Image 1 — coiled spell_slam_three windup + crisp white calligraphic spiral whip-arc
                float lt = t - TAct1CWindup;
                float u = Mathf.Clamp01(lt / (TAct1DSnap - TAct1CWindup));
                float nx = Mathf.Lerp(NanayaStartX - 0.06f, NanayaThrowX, EaseOut(u));
                float hopY = Mathf.Sin(u * Mathf.PI) * 0.14f;
                Vector3 nPos = new Vector3(nx, hopY, 0f);
                nanayaShadowPos = nPos;

                if (openerRig != null && openerRig.Root != null)
                {
                    float openerFade = Mathf.Clamp01(1f - lt / 0.14f);
                    if (openerFade > 0.02f)
                    {
                        showOpenerRig = true;
                        openerRig.Root.transform.SetPositionAndRotation(
                            dir.Stage(new Vector3(NanayaStartX - 0.50f, 0f, -0.08f)), OpenerHeroRot);
                        openerRig.Sample(0.27f);
                        openerRig.SetAlpha(openerFade * 0.48f);
                    }
                }

                float clipT = Mathf.Lerp(0.12f, 0.34f, u);
                float leanPitch = Mathf.Lerp(4f, 11f, u);
                nanaya?.SetAlpha(1f);
                nanaya?.SampleChoreoPose("spell_slam_three", clipT, nPos, nanaya2DOpenLook, pitchDeg: leanPitch, blendSec: 0f);
                nanaya?.SetKnifeVisible(true);

                // Building live-head-height horizontal smear across Nanaya's whipping hair & shoulders
                float windupBlur = Mathf.Clamp01((u - 0.38f) / 0.62f);
                if (windupBlur > 0.04f)
                {
                    nanaya?.SetMotionSmear(dir.Stage(nPos), Vector3.right,
                        squash01: windupBlur * 0.58f, bandShearMeters: windupBlur * 0.048f,
                        headSmear01: 0f, stepPhase: Mathf.Floor(t * 28f), alpha: 1f, rimColor: VelocitySmearRim);
                }
                else
                {
                    nanaya?.ClearMotionSmear();
                }

                showSpinArcs = true;
                float arcFade = Mathf.Clamp01(u * 5.0f) * Mathf.Clamp01((1f - u) * 5.5f + 0.32f);
                Vector3 chestW = nanaya != null ? nanaya.VisualChestWorld : dir.Stage(nPos + Vector3.up * 0.90f);
                Vector3 handW = nanaya != null ? nanaya.VisualHandWorld : chestW;
                Vector3 headW = nanaya != null ? nanaya.VisualHeadWorld : chestW + Vector3.up * 0.42f;
                mansionStage.UpdateSpinSmearArcs(chestW, handW, u, arcFade, dirSign: 1f, headWorld: headW,
                    hairSpikes01: Mathf.Clamp01((u - 0.15f) / 0.65f) * 0.85f);

                if (!cueSpinFired)
                {
                    cueSpinFired = true;
                    dir.TrimActiveFx(0.06f);
                    var stepRing = dir.SpawnFx(owner, unit, MdxGroundRing, 0.32f, new Vector3(NanayaStartX, 0.04f, 0f), Quaternion.identity, 1.0f, ThrowRingSilver);
                    if (stepRing != null) stepRing.Scale = 0.62f;
                    dir.PlaySfx2D(SfxLaunchWhoosh, 0.88f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.16f, 1.24f, -5.05f), new Vector3(0.20f, 1.22f, -4.68f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.18f, 1.26f, 0.0f), new Vector3(0.22f, 1.24f, 0.0f), u));
                fc.Fov = Mathf.Lerp(38.0f, 36.2f, u);
                fc.RollDeg = Mathf.Lerp(-1.2f, 0f, u);
                fc.RimSuppress = 0.22f;
                fc.StudioKeyBoost = 0.68f;
                return 2;
            }

            if (t < TAct1EKnifeTrack)
            {
                // 1.72..2.06 s: MBAACC Image 2 — explosive bilateral horizontal velocity smear + anime speed streaks + clean flash-step vanish!
                float lt = t - TAct1DSnap;
                float totalU = Mathf.Clamp01(lt / (TAct1EKnifeTrack - TAct1DSnap));
                Vector3 nPos = new Vector3(NanayaThrowX, 0f, 0f);
                nanayaShadowPos = nPos;

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.20f, 1.22f, -4.68f), new Vector3(0.28f, 1.22f, -4.50f), totalU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.22f, 1.24f, 0.0f), new Vector3(0.32f, 1.24f, 0.0f), totalU));
                fc.Fov = Mathf.Lerp(36.2f, 34.8f, totalU);
                fc.RollDeg = 0f;
                fc.RimSuppress = Mathf.Lerp(0.28f, 0.20f, totalU);
                fc.StudioKeyBoost = 0.72f;

                if (t < TAct1DThrowRelease)
                {
                    float snapU = Mathf.Clamp01((t - TAct1DSnap) / (TAct1DThrowRelease - TAct1DSnap));
                    float clipT = Mathf.Lerp(0.34f, 0.40f, snapU);
                    currentCrimsonAccent = Mathf.Lerp(0.35f, 0.75f, snapU);

                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("spell_slam_three", clipT, nPos, nanaya2DOpenLook, blendSec: 0f);
                    nanaya?.SetKnifeVisible(true);
                    nanaya?.SetMotionSmear(dir.Stage(nPos), Vector3.right,
                        squash01: Mathf.Lerp(0.82f, 1.00f, snapU),
                        bandShearMeters: Mathf.Lerp(0.11f, 0.175f, snapU),
                        headSmear01: 0f, stepPhase: Mathf.Floor(t * 34f), alpha: 1f, rimColor: VelocitySmearRim);

                    // Crisp trailing horizontal speed-echo matching Image-2 stepped horizontal blur
                    if (decoy != null)
                    {
                        showDecoy = true;
                        Vector3 echoPos = new Vector3(NanayaThrowX - 0.14f, 0f, 0.10f);
                        decoy.SampleChoreoPose("spell_slam_three", clipT, echoPos, nanaya2DOpenLook, blendSec: 0f);
                        decoy.SetKnifeVisible(false);
                        decoy.SetMotionSmear(dir.Stage(echoPos), Vector3.right,
                            squash01: 0.96f, bandShearMeters: 0.18f, headSmear01: 0f,
                            stepPhase: Mathf.Floor(t * 34f) + 3f, alpha: 0.36f, rimColor: VelocitySmearRim);
                    }

                    showWhirlStreaks = true;
                    float headH = nanaya != null ? Mathf.Max(0.95f, nanaya.VisualHeadWorld.y - dir.Stage(nPos).y) : 1.22f;
                    mansionStage.UpdateWhirlwindStreaks(dir.Stage(nPos), headH, t * 34f, 0.78f, dirSign: 1f, WhirlStreakTint,
                        headHalo01: 0.85f, steelGlint01: 0.45f);

                    if (!cueSnapFired)
                    {
                        cueSnapFired = true;
                        dir.HitStopRemaining = 0.042f;
                        dir.TriggerCrashZoom(-2.6f, 0.14f);
                    }
                }
                else if (t < TAct1DVanishEnd)
                {
                    float relU = Mathf.Clamp01((t - TAct1DThrowRelease) / (TAct1DVanishEnd - TAct1DThrowRelease));
                    float fadeU = t < TAct1DVanishStart
                        ? 0f
                        : Mathf.Clamp01((t - TAct1DVanishStart) / (TAct1DVanishEnd - TAct1DVanishStart));
                    float clipT = Mathf.Lerp(0.40f, 0.54f, EaseOut(relU));
                    float dashShiftX = EaseOut(fadeU) * 0.28f;
                    Vector3 posePos = new Vector3(NanayaThrowX + dashShiftX, 0f, 0f);
                    nanayaShadowPos = posePos;
                    nanayaShadowAlpha = 1f - fadeU;
                    currentCrimsonAccent = 0.65f * (1f - fadeU * 0.65f);

                    nanaya?.SampleChoreoPose("spell_slam_three", clipT, posePos, nanaya2DOpenLook, blendSec: 0f);
                    nanaya?.SetKnifeVisible(false);
                    nanaya?.SetMotionSmear(dir.Stage(posePos), Vector3.right,
                        squash01: Mathf.Lerp(1.00f, 0.84f, fadeU),
                        bandShearMeters: Mathf.Lerp(0.18f, 0.10f, fadeU),
                        headSmear01: fadeU, stepPhase: Mathf.Floor(t * 36f),
                        alpha: fadeU <= 0.001f ? 1f : Mathf.Lerp(0.94f, 0.0f, EaseOut(fadeU)),
                        rimColor: VelocitySmearRim);

                    if (fadeU < 0.55f && decoy != null)
                    {
                        showDecoy = true;
                        Vector3 echoPos = new Vector3(posePos.x - 0.14f, 0f, 0.10f);
                        decoy.SampleChoreoPose("spell_slam_three", clipT, echoPos, nanaya2DOpenLook, blendSec: 0f);
                        decoy.SetKnifeVisible(false);
                        decoy.SetMotionSmear(dir.Stage(echoPos), Vector3.right,
                            squash01: 0.94f, bandShearMeters: 0.17f, headSmear01: fadeU,
                            stepPhase: Mathf.Floor(t * 36f) + 5f, alpha: (1f - fadeU / 0.55f) * 0.34f, rimColor: VelocitySmearRim);
                    }

                    showWhirlStreaks = true;
                    float headH = nanaya != null ? Mathf.Max(0.95f, nanaya.VisualHeadWorld.y - dir.Stage(posePos).y) : 1.18f;
                    mansionStage.UpdateWhirlwindStreaks(dir.Stage(posePos), headH, t * 36f, (1f - fadeU) * 0.80f, dirSign: 1f, WhirlStreakTint,
                        headHalo01: (1f - fadeU) * 0.85f, steelGlint01: (1f - fadeU) * 0.55f);

                    if (!cueThrowFired)
                    {
                        cueThrowFired = true;
                        Vector3 releaseLocal = new Vector3(NanayaThrowX + 0.52f, KnifeReleaseY, 0f);
                        var slash = dir.SpawnFx(owner, unit, MdxThrowSlash, 0.24f,
                            new Vector3(NanayaThrowX + 0.20f, 1.04f, 0.08f),
                            Quaternion.Euler(0f, -90f, 180f), 1.0f, ThrowSlashTint);
                        if (slash != null) slash.Scale = 0.64f;
                        SpawnKnife(releaseLocal);
                        dir.PlaySfx2D(SfxKnifeThrow, 1.00f);
                        dir.PlaySfx2D(SfxBladeCut, 0.92f);
                        FollowCamera.Shake(1.65f, 0.14f);
                    }

                    if (t >= TAct1DVanishStart && !cueBlinkFired)
                    {
                        cueBlinkFired = true;
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.40f, new Vector3(NanayaThrowX + 0.18f, 0.14f, 0f), FaceScreenRight, 1.16f);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.34f, new Vector3(NanayaThrowX + 0.18f, 0.78f, 0f), FaceScreenRight, 0.98f);
                        dir.PlaySfx2D(SfxDash, 0.92f);
                    }
                }
                else
                {
                    nanayaShadowAlpha = 0f;
                    nanaya?.ClearMotionSmear();
                    nanaya?.SetAlpha(0f);
                }

                if (knifeSpawned)
                {
                    float flightU = Mathf.Clamp01((t - TAct1DThrowRelease) / (TAct1EKnifeTrack - TAct1DThrowRelease));
                    float kx = Mathf.Lerp(NanayaThrowX + 0.52f, 0.06f, EaseOut(flightU));
                    float ky = Mathf.Lerp(KnifeReleaseY, HeartHeightY, EaseOut(flightU));
                    knifeLocalPos = new Vector3(kx, ky, 0f);
                    UpdateKnifeTransform(dir, t * 840f);

                    Vector3 knifeTipWorld = dir.Stage(new Vector3(kx + 0.20f, ky, 0f));
                    float tailX = Mathf.Max(NanayaThrowX + 0.32f, kx - Mathf.Lerp(0.68f, 0.58f, flightU));
                    float tailY = Mathf.Lerp(KnifeReleaseY, ky, 0.55f);
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(tailX, tailY, 0f)), knifeTipWorld,
                        Mathf.Lerp(0.017f, 0.013f, flightU), alpha: 0.96f);

                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(knifeTipWorld, 1.35f);
                }
                return 3;
            }

            // 2.06..2.82 s: Dry steel knife racing straight toward calm Tohno's heart
            {
                float lt = t - TAct1EKnifeTrack;
                float u = Mathf.Clamp01(lt / (TBranchDiverge - TAct1EKnifeTrack));

                nanayaShadowAlpha = 0f;
                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.20f, 1.18f, -4.35f), new Vector3(0.72f, 1.24f, -3.82f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.56f, 1.26f, 0.04f), new Vector3(1.16f, 1.28f, 0.04f), u));
                fc.Fov = Mathf.Lerp(35.8f, 33.6f, u);
                fc.RollDeg = Mathf.Lerp(-2.0f, -0.4f, u);
                fc.RimSuppress = 0.28f;
                fc.StudioKeyBoost = 0.62f;

                if (knifeSpawned)
                {
                    float kx = Mathf.Lerp(0.06f, TohnoX - 0.72f, EaseOut(u));
                    knifeLocalPos = new Vector3(kx, HeartHeightY, 0f);
                    UpdateKnifeTransform(dir, t * 840f);

                    Vector3 knifeTipWorld = dir.Stage(new Vector3(kx + 0.18f, HeartHeightY, 0f));
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(kx - 0.66f, HeartHeightY, 0f)), knifeTipWorld, 0.015f, alpha: 0.95f);

                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(knifeTipWorld, Mathf.Lerp(1.35f, 0.50f, u));
                }
                return 4;
            }
        }

        // =========================================================================
        // MOVIE 1 (2.82..6.20 s): KYOKUSHI: NANAYA — CAUSAL HEART PIERCE -> ACROBATIC SPELL_FIVE NECK VAULT ->
        //                         UNIFIED NECK SNAP EXPLOSION -> REAL SPELL_SLAM_TWO BACKFLIP -> HERO CUT 3 -> RISE
        // =========================================================================
        int StepMovie1KyokushiFinish(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            TohnoQteActor tohno,
            TohnoQteActor nanaya,
            TohnoQteActor decoy,
            float t,
            ref TohnoQteFrameCamera fc,
            ref Vector3 nanayaShadowPos,
            ref float nanayaShadowAlpha,
            ref Vector3 tohnoShadowPos,
            ref float tohnoShadowAlpha,
            ref float tohnoShadowSX,
            ref float tohnoShadowSZ,
            ref bool showDecoy,
            ref bool showKnifeStreak,
            ref bool showKnifeLight,
            ref bool showBladeGlint)
        {
            Vector3 tohnoPos = new Vector3(TohnoX, 0f, 0f);
            tohnoShadowPos = tohnoPos;
            tohnoShadowAlpha = 1f;

            dir.GlassesOffActive = false;
            dir.AllowMorphGlassesProp = false;
            tohno?.ClearMotionSmear();
            tohno?.SetAlpha(1f);

            // Tohno authentic, bone-continuous Kyokushi reaction (ZERO upright pop-back on death!):
            // - 2.82..2.88 s: calm stand_alternate until steel hits chest
            // - 2.88..3.54 s: stand_hit_2 stagger (0.00 -> 0.08 s) + physical weight dip when Nanaya's palm plants @ 2.99 s + subtle agony tremor
            // - 3.54..6.20 s: death starting directly at 0.15 s (head violently flung back, matching stand_hit_2's angle!) -> heavy collapse to knees!
            if (t < TM1KnifePierce)
            {
                tohno?.SampleChoreoPose("stand_alternate", t, tohnoPos, new Vector3(NanayaStartX, 0f, 0f),
                    wrapLoop: true, sealsRemoved: false, blendSec: 0f);
            }
            else if (t < TM1NeckSnap)
            {
                float pierceU = EaseOut(Mathf.Clamp01((t - TM1KnifePierce) / 0.09f));
                float hitT = Mathf.Lerp(0.01f, 0.08f, pierceU);
                // Real physical reaction when Nanaya slaps his palm onto Tohno's staggered shoulder at 2.99 s!
                if (t >= TM1PalmPlant)
                {
                    float dipU = Mathf.Clamp01((t - TM1PalmPlant) / 0.14f);
                    float palmDip = Mathf.Sin(dipU * Mathf.PI) * 0.045f;
                    float tremor = Mathf.Sin((t - TM1PalmPlant) * 34f) * 0.007f;
                    hitT = Mathf.Clamp(0.08f - palmDip + tremor, 0.01f, 0.10f);
                }
                tohno?.SampleChoreoPose("stand_hit_2", hitT, tohnoPos, new Vector3(NanayaStartX, 0f, 0f),
                    wrapLoop: false, sealsRemoved: false, blendSec: 0.03f);
            }
            else
            {
                // toono_shiki2.fbx death@0.00s stands upright (head.y=1.84); starting directly at 0.15s transitions
                // seamlessly from bent-back stand_hit_2 straight into brutal neck-snap whiplash (head.y=1.57) -> slump!
                float deathElapsed = Mathf.Max(0f, t - TM1NeckSnap);
                float deathT = Mathf.Min(1.12f, 0.15f + deathElapsed * 0.72f);
                tohno?.SampleChoreoPose("death", deathT, tohnoPos, new Vector3(NanayaStartX, 0f, 0f),
                    wrapLoop: false, sealsRemoved: false, blendSec: 0.03f);
                float collapseU = Mathf.Clamp01((deathT - 0.30f) / 0.34f);
                tohnoShadowPos = new Vector3(TohnoX + 0.14f * collapseU, 0f, 0f);
                tohnoShadowSX = Mathf.Lerp(1.18f, 1.48f, collapseU);
                tohnoShadowSZ = Mathf.Lerp(0.90f, 1.12f, collapseU);
            }
            tohno?.SetKnifeVisible(false);

            // Live shoulder/collarbone anchor computed directly from Tohno's live sampled chest & head bones!
            Vector3 tohnoChestL = tohno != null ? tohno.GetLocalBonePos(tohno.ChestBone, 1.24f) : new Vector3(TohnoX, 1.24f, 0f);
            Vector3 tohnoHeadL = tohno != null ? tohno.GetLocalBonePos(tohno.HeadBone, 1.56f) : new Vector3(TohnoX + 0.24f, 1.56f, 0f);
            Vector3 tohnoShoulderL = Vector3.Lerp(tohnoChestL, tohnoHeadL, 0.50f) + new Vector3(-0.04f, 0.02f, 0.02f);

            // =========================================================================
            // BEAT 1 (2.82..2.88 s): FINAL KNIFE STREAK -> HEART PIERCE FIRST!
            // =========================================================================
            if (t < TM1KnifePierce)
            {
                float u = Mathf.Clamp01((t - TBranchDiverge) / Mathf.Max(0.01f, TM1KnifePierce - TBranchDiverge));
                nanayaShadowAlpha = 0f;
                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                if (knifeSpawned)
                {
                    float kx = Mathf.Lerp(TohnoX - 0.72f, TohnoX - 0.14f, EaseOut(u));
                    knifeLocalPos = new Vector3(kx, HeartHeightY, 0f);
                    UpdateKnifeTransform(dir, t * 840f);
                    Vector3 tipW = dir.Stage(new Vector3(kx + 0.18f, HeartHeightY, 0f));
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(kx - 0.56f, HeartHeightY, 0f)), tipW, 0.015f, 0.94f);
                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(tipW, 0.72f);
                }

                // Continuous Cut 4 tracking push-in right up to chest contact (zero premature teleport cut!)
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.72f, 1.24f, -3.82f), new Vector3(0.84f, 1.24f, -3.65f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(1.16f, 1.28f, 0.04f), new Vector3(1.28f, 1.26f, 0.04f), u));
                fc.Fov = Mathf.Lerp(33.6f, 32.4f, u);
                fc.RollDeg = -0.4f;
                fc.RimSuppress = 0.28f;
                fc.StudioKeyBoost = 0.64f;
                return 4;
            }

            // =========================================================================
            // BEATS 2-3 (2.88..3.54 s): HEART PIERCE -> ACROBATIC SPELL_FIVE VAULT & FLUSH HANDSTAND ON SHOULDER!
            // =========================================================================
            if (t < TM1NeckSnap)
            {
                float lt = t - TM1KnifePierce;
                float u = Mathf.Clamp01(lt / (TM1NeckSnap - TM1KnifePierce));
                float rushT = Mathf.Clamp01(lt / 0.28f);
                float rushU = 1f - (1f - rushT) * (1f - rushT);

                if (!cueHeartPierceFired)
                {
                    cueHeartPierceFired = true;
                    dir.ClearAfterimages(owner, entryIndex);
                    var spark = dir.SpawnFx(owner, unit, MdxHitSpark, 0.22f, new Vector3(TohnoX - 0.08f, HeartHeightY - 0.02f, 0f), FaceScreenRight, 1.0f);
                    if (spark != null) spark.Scale = 0.52f;
                    dir.PlaySfx2D(SfxImpactZq, 1.00f);
                    dir.PlaySfx2D(SfxHeavyGraze, 0.92f);
                    dir.HitStopRemaining = 0.036f;
                    dir.TriggerFlash(FlashRedSoft, FlashClear, 0.22f);
                    FollowCamera.Shake(1.95f, 0.16f);
                }

                // Embedded steel knife stays pinned cleanly in Tohno's staggered chest until the Neck Snap burst!
                if (knifeSpawned)
                {
                    knifeLocalPos = new Vector3(tohnoChestL.x - 0.14f, tohnoChestL.y - 0.02f, 0f);
                    UpdateKnifeTransform(dir, 0f);
                }

                if (t < TM1VaultEnter)
                {
                    // 2.88..2.92 s (40 ms causal pause): knife embeds & Tohno reels back BEFORE Nanaya bursts out of shadow!
                    nanayaShadowAlpha = 0f;
                    nanaya?.ClearMotionSmear();
                    nanaya?.SetAlpha(0f);
                }
                else
                {
                    if (!cueVaultEnterFired)
                    {
                        cueVaultEnterFired = true;
                        Vector3 entryLocal = new Vector3(TohnoX - 0.68f, 1.38f, 0f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.34f, entryLocal, FaceScreenRight, 0.92f);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.28f, entryLocal + Vector3.up * 0.20f, FaceScreenRight, 0.78f);
                        dir.PlaySfx2D(SfxDash, 0.86f);
                    }

                    if (t >= TM1PalmPlant && !cuePalmPlantFired)
                    {
                        cuePalmPlantFired = true;
                        dir.PlaySfx2D(SfxHeavySlam, 0.58f);
                        FollowCamera.Shake(0.85f, 0.10f);
                    }

                    // Hand-animated qiye1.fbx `spell_five`:
                    // - 2.92..2.99 s (clipT 0.00 -> 0.055 s): crouched forward dive along the knife trail straight onto Tohno's shoulder!
                    // - 2.99..3.16 s (clipT 0.055 -> 0.16 s): left hand WELDED flush to Tohno's shoulder while legs whip dynamically UP!
                    // - 3.16..3.54 s (clipT 0.16 -> 0.48 s): living, breathing inverted one-hand handstand coiling over Tohno's neck!
                    float clipT;
                    Vector3 desiredHandLocal;
                    float entryFade = Mathf.Clamp01((t - TM1VaultEnter) / 0.045f);
                    float vaultSmear = 0f;

                    if (t < TM1PalmPlant)
                    {
                        float diveU = Mathf.Clamp01((t - TM1VaultEnter) / (TM1PalmPlant - TM1VaultEnter));
                        float easedDive = EaseOut(diveU);
                        clipT = Mathf.Lerp(0.00f, 0.052f, diveU);
                        Vector3 diveStartHand = tohnoShoulderL + new Vector3(-0.78f, 0.24f, 0f);
                        desiredHandLocal = Vector3.Lerp(diveStartHand, tohnoShoulderL, easedDive);
                        desiredHandLocal.y += Mathf.Sin(diveU * Mathf.PI) * 0.14f;
                        vaultSmear = (1f - diveU * 0.55f) * 0.34f;
                    }
                    else if (t < TM1HandstandSettled)
                    {
                        float whipU = Mathf.Clamp01((t - TM1PalmPlant) / (TM1HandstandSettled - TM1PalmPlant));
                        // Smooth S-curve whip-up so the acrobatic leg swing into vertical balance reads fluidly at 60 FPS!
                        float smoothWhip = whipU * whipU * (3f - 2f * whipU);
                        clipT = Mathf.Lerp(0.052f, 0.165f, smoothWhip);
                        desiredHandLocal = tohnoShoulderL;
                        vaultSmear = Mathf.Clamp01(1f - whipU * 1.4f) * 0.18f;
                    }
                    else
                    {
                        float holdU = Mathf.Clamp01((t - TM1HandstandSettled) / (TM1NeckSnap - TM1HandstandSettled));
                        // Keep spell_five in its centered inverted window (0.165 -> 0.34 s) so Nanaya stays balanced cleanly
                        // right above Tohno's neck instead of leaning 55 cm off to the right before the Neck Snap!
                        clipT = Mathf.Lerp(0.165f, 0.340f, holdU);
                        desiredHandLocal = tohnoShoulderL;
                    }

                    nanaya?.SetAlpha(Mathf.Lerp(0.35f, 1f, entryFade));
                    nanayaShadowPos = new Vector3(TohnoX, desiredHandLocal.y, 0f);
                    nanayaShadowAlpha = 0f;
                    nanaya?.SampleChoreoPose("spell_five", clipT, new Vector3(TohnoX - 0.35f, 0f, 0.02f),
                        new Vector3(TohnoX + 2.0f, 0f, 0.02f), lockHorizontalRoot: false, blendSec: 0f);
                    nanaya?.PinBoneToLocalPos(nanaya.LeftHandBone, desiredHandLocal);
                    nanaya?.SetKnifeVisible(false);
                    if (nanaya != null)
                    {
                        m1HandstandEndChestLocal = nanaya.GetLocalBonePos(nanaya.ChestBone, 2.28f);
                        hasM1HandstandEndChest = true;
                    }

                    if (vaultSmear > 0.06f)
                    {
                        nanaya?.SetMotionSmear(dir.Stage(desiredHandLocal), Vector3.right,
                            squash01: vaultSmear * 0.48f, bandShearMeters: vaultSmear * 0.032f,
                            headSmear01: 0f, stepPhase: Mathf.Floor(t * 32f), alpha: Mathf.Lerp(0.35f, 1f, entryFade), rimColor: VelocitySmearRim);
                    }
                    else
                    {
                        nanaya?.ClearMotionSmear();
                    }

                    // Predatory crimson tension glint right beside Nanaya's eyes just before the snap (3.34..3.56 s)
                    if (t >= 3.34f && nanaya != null)
                    {
                        float gU = Mathf.Clamp01((t - 3.34f) / (TM1NeckSnap - 3.34f));
                        float gEnv = Mathf.Sin(gU * Mathf.PI);
                        if (gEnv > 0.05f)
                        {
                            showBladeGlint = true;
                            Vector3 glintPos = nanaya.VisualHeadWorld + new Vector3(0.08f, -0.05f, -0.14f);
                            mansionStage.UpdateBladeGlint(glintPos, fc.Position,
                                Mathf.Lerp(0.16f, 0.42f, gEnv), gEnv * 0.94f, new Color(1.00f, 0.24f, 0.30f, 1f), rollDeg: 18f + gU * 52f);
                        }
                    }
                }

                // Creeping nocturnal crimson tension grading right before the Neck Snap!
                float tensionU = Mathf.Clamp01((t - TM1HandstandSettled) / Mathf.Max(0.05f, TM1NeckSnap - TM1HandstandSettled));
                currentCrimsonAccent = Mathf.Lerp(0.28f, 0.72f, u);
                if (tensionU > 0.02f)
                {
                    CollectActorRenderers(tohno);
                    CollectActorRenderers(nanaya);
                    SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: tensionU * 0.26f,
                        vignette: Mathf.Lerp(0.14f, 0.52f, tensionU), flash: 0f, bgDark: tensionU * 0.30f,
                        embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
                }

                // WC3 Cut-2-inspired rush-in keeping BOTH Tohno's boots AND Nanaya's inverted boots 100% INSIDE frame below chandelier!
                Vector3 camStart = new Vector3(-0.08f, 1.88f, -6.15f);
                Vector3 camMid = new Vector3(0.50f, 1.88f, -5.50f);
                Vector3 camEnd = new Vector3(0.70f, 1.84f, -5.12f);
                fc.Position = dir.Stage(u < 0.45f
                    ? Vector3.Lerp(camStart, camMid, rushU)
                    : Vector3.Lerp(camMid, camEnd, EaseOut((u - 0.45f) / 0.55f)));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.92f, 1.62f, 0.06f), new Vector3(1.30f, 1.78f, 0.04f), rushU * 0.65f + u * 0.35f));
                fc.Fov = Mathf.Lerp(47.2f, 43.2f, u);
                fc.RollDeg = Mathf.Lerp(2.4f, 7.6f, u);
                fc.RimSuppress = 0.20f;
                fc.StudioKeyBoost = 0.70f;
                fc.SmoothRate = dir.IsPaused ? 0f : 18f;
                return 5;
            }

            // =========================================================================
            // BEAT 4 (3.58..3.98 s): 100% CONTINUOUS, ZERO-TELEPORT EXPLOSIVE NECK SNAP!
            // =========================================================================
            if (t < TM1VaultLeap)
            {
                float lt = t - TM1NeckSnap;
                float u = Mathf.Clamp01(lt / (TM1VaultLeap - TM1NeckSnap));
                float recoilEase = EaseOut(u);

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(1f);
                nanayaShadowAlpha = 0f;

                // Anchor spell_channel_four's CHEST directly at Beat 3's exact live end chest (0.00 cm position teleport!)
                // and smoothly bone-whip (blendSec = 0.055 s) arms & legs open into the explosive V-spread recoil!
                Vector3 baseChest = hasM1HandstandEndChest
                    ? m1HandstandEndChestLocal
                    : new Vector3(TohnoX + 0.38f, 2.28f, 0.02f);
                Vector3 snapChestLocal = baseChest + new Vector3(0.08f * recoilEase, 0.16f * recoilEase, 0f);
                float recoilYaw = Mathf.Lerp(0f, -20f, recoilEase);
                Vector3 snapLook = snapChestLocal + Quaternion.Euler(0f, recoilYaw, 0f) * Vector3.right * 2.0f;
                nanaya?.SampleChoreoPose("spell_channel_four", 0f, new Vector3(snapChestLocal.x, NeckSnapRootY, 0.02f),
                    snapLook, lockHorizontalRoot: false, blendSec: 0.032f);
                nanaya?.PinBoneToLocalPos(nanaya.ChestBone, snapChestLocal);
                nanaya?.SetKnifeVisible(false);

                m1SnapEndChestLocal = snapChestLocal;
                hasM1SnapEndChest = true;
                if (nanaya != null)
                    m1GhostAnchorRootLocal = nanaya.LocalPos;

                // SINGLE UNIFIED EXPLOSION TICK: Pose + Impact Frame + Blood Spray + Star + SFX + Voice + Death ALL AT 3.54 s!
                if (!cueNeckSnapFired)
                {
                    cueNeckSnapFired = true;
                    ClearKnife(destroyImmediate: false);

                    var spray = dir.SpawnFx(owner, unit, MdxBloodSpray, 2.00f, new Vector3(TohnoX + 0.08f, 1.34f, 0f), FaceScreenRight, 1.0f);
                    if (spray != null) spray.Scale = 1.48f;
                    var boom1 = dir.SpawnFx(owner, unit, MdxBloodBoom, 2.10f, tohnoPos, Quaternion.Euler(0f, -110f, 0f), 1.0f);
                    if (boom1 != null) boom1.Scale = 1.65f;
                    var boom2 = dir.SpawnFx(owner, unit, MdxBloodBoom, 2.10f, tohnoPos, Quaternion.Euler(0f, 35f, 0f), 1.0f);
                    if (boom2 != null) boom2.Scale = 1.60f;
                    var star = dir.SpawnFx(owner, unit, MdxStarFlash, 0.24f, new Vector3(TohnoX + 0.06f, 1.42f, -0.08f), FaceScreenRight, 1.0f);
                    if (star != null) star.Scale = 0.40f;

                    dir.PlaySfx2D(SfxNeckSnap, 1.00f);
                    dir.PlaySfx2D(SfxFinishBurst, 1.00f);
                    dir.PlayVoice2D(SfxFinishVoice, 1.00f);
                    dir.HitStopRemaining = 0.055f;
                    dir.TriggerCrashZoom(-4.2f, 0.22f);
                    dir.TriggerFlash(FlashRed75, FlashClear, 0.42f, MaskDreamFilter);
                    FollowCamera.Shake(3.8f, 0.44f);
                }

                if (t >= TM1FlashSfx && !cueNeckFlashSfxFired)
                {
                    cueNeckFlashSfxFired = true;
                    dir.PlaySfx2D(SfxFlash, 0.95f);
                }

                currentCrimsonAccent = 0.94f;
                CollectActorRenderers(tohno);
                CollectActorRenderers(nanaya);
                if (lt < 0.060f)
                {
                    SetScreenFx(impactIntensity: 1.0f, impactInvert: 1.0f, gradeTint: 0f, vignette: 0.90f,
                        flash: lt > 0.045f ? 0.55f : 0f, bgDark: 0.88f, embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
                }
                else
                {
                    float postU = Mathf.Clamp01((lt - 0.060f) / (TM1VaultLeap - TM1NeckSnap - 0.060f));
                    SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: Mathf.Lerp(0.46f, 0.20f, postU), vignette: 0.66f,
                        flash: 0f, bgDark: Mathf.Lerp(0.44f, 0.16f, postU), embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
                }

                // Brief slow-mo savor right after the 60 ms impact frame so the arterial spray & star burst hit like sakuga!
                fc.VfxTimeScale = lt < 0.060f ? 1.0f : Mathf.Lerp(0.48f, 1.0f, EaseOut(Mathf.Clamp01((lt - 0.060f) / 0.26f)));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.68f, 1.78f, -5.12f), new Vector3(0.84f, 1.72f, -4.82f), recoilEase));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(1.36f, 1.74f, 0.04f), new Vector3(1.44f, 1.66f, 0.02f), recoilEase));
                fc.Fov = Mathf.Lerp(45.2f, 42.8f, recoilEase);
                fc.RollDeg = Mathf.Lerp(7.8f, 9.4f, recoilEase);
                fc.RimSuppress = 0.24f;
                fc.StudioKeyBoost = 0.72f;
                fc.SmoothRate = dir.IsPaused ? 0f : 22f;
                return 5;
            }

            // =========================================================================
            // BEAT 5 (3.98..4.60 s): TRUE BALLISTIC GRAVITY BACKFLIP -> NATIVE SPELL_ONE ONE-KNEE TOUCHDOWN IN CUT 6!
            // =========================================================================
            if (t < TM1LandCut3)
            {
                float lt = t - TM1VaultLeap;
                float flightDur = TM1Touchdown - TM1VaultLeap; // 0.40 s true gravity arc
                float u = Mathf.Clamp01(lt / flightDur);
                bool landedInShot = t >= TM1Touchdown;

                Vector3 startChest = hasM1SnapEndChest
                    ? m1SnapEndChestLocal
                    : new Vector3(TohnoX + 0.44f, 2.42f, 0.02f);
                // Smoothly turn mid-air into the EXACT Cut 7 front-3/4 facing so there is 0.0 deg yaw pop on touchdown or cut!
                Vector3 heroDir = new Vector3(1.10f, 0f, -1.48f).normalized;
                const float touchSlideBack = 0.18f;

                if (!landedInShot)
                {
                    // True ballistic gravity curve: starts at exact Beat 4 chest (0.00 cm jump!), quick apex below chandelier,
                    // then accelerating gravity drop down to exact knees-bent carpet-contact height (chestY = 0.85 m == spell_slam_two@0.455s == spell_one@0.853s)!
                    float chestX = Mathf.Lerp(startChest.x, NanayaLandX - touchSlideBack, u);
                    const float landChestY = 0.85f;
                    const float launchVel = 1.15f;
                    float y0 = startChest.y;
                    float chestY = y0 + launchVel * u - (y0 - landChestY + launchVel) * u * u;
                    Vector3 targetChestLocal = new Vector3(chestX, chestY, 0f);
                    nanayaShadowPos = new Vector3(chestX, 0f, 0f);
                    nanayaShadowAlpha = Mathf.Lerp(0.35f, 1.0f, u * u);

                    // Stay tucked/inverted longer across apex, then whip legs down and begin bending knees right onto carpet contact at u=1.0 (0.455 s)!
                    float flipClipT = Mathf.Lerp(0.02f, 0.455f, Mathf.Pow(u, 1.18f));
                    float turnU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.30f) / 0.70f));
                    Vector3 airDir = Vector3.Slerp(Vector3.right, heroDir, turnU);
                    Vector3 airPos = new Vector3(chestX, 0f, 0f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("spell_slam_two", flipClipT, airPos, airPos + airDir * 2.0f,
                        lockHorizontalRoot: false, blendSec: 0.05f);
                    nanaya?.PinBoneToLocalPos(nanaya.ChestBone, targetChestLocal);
                    nanaya?.SetKnifeVisible(false);

                    float vaultBlur = Mathf.Sin(u * Mathf.PI);
                    if (vaultBlur > 0.16f)
                    {
                        nanaya?.SetMotionSmear(dir.Stage(targetChestLocal), Vector3.right,
                            squash01: vaultBlur * 0.28f, bandShearMeters: vaultBlur * 0.022f,
                            headSmear01: 0f, stepPhase: Mathf.Floor(t * 32f), alpha: 1f, rimColor: VelocitySmearRim);
                    }
                    else
                    {
                        nanaya?.ClearMotionSmear();
                    }
                }
                else
                {
                    // 4.38..4.60 s (220 ms): Native qiye1 `spell_one` landing (0.853 -> 0.945 s):
                    // feet plant on carpet -> deep knee-squash compression (0.880 s) -> elastic rebound directly into the
                    // EXACT iconic Kyokushi one-knee pose (identical bone-for-bone to spell_throw_six!), with 18 cm landing slide!
                    float landU = Mathf.Clamp01((t - TM1Touchdown) / Mathf.Max(0.01f, TM1LandCut3 - TM1Touchdown));
                    float slideX = Mathf.Lerp(NanayaLandX - touchSlideBack, NanayaLandX, EaseOut(Mathf.Clamp01(landU / 0.72f)));
                    float landClipT = Mathf.Lerp(0.853f, 0.945f, Mathf.Pow(landU, 0.82f));
                    Vector3 slidePos = new Vector3(slideX, 0f, 0f);
                    nanayaShadowPos = slidePos;
                    nanayaShadowAlpha = 1f;
                    nanaya?.ClearMotionSmear();
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("spell_one", landClipT, slidePos, slidePos + heroDir * 2.0f,
                        lockHorizontalRoot: true, blendSec: 0.062f);
                    nanaya?.SetKnifeVisible(false);

                    // Fire visual shockwave ring + subtle landing shake right as boots/knee absorb weight (silent feline landing — no heavy slam SFX!)
                    if (!cueLandFired && t >= TM1Touchdown + 0.030f)
                    {
                        cueLandFired = true;
                        var landFx = dir.SpawnFx(owner, unit, MdxGroundRing, 1.05f, new Vector3(NanayaLandX, 0.04f, 0f), FaceScreenRight, 1.0f);
                        if (landFx != null) landFx.Scale = 1.12f;
                        FollowCamera.Shake(1.35f, 0.14f);
                    }
                }

                // Iconic PureNanayaGComboView fading upside-down aerial ghost left behind at the EXACT snap anchor!
                float ghostAlpha = AerialGhostStartAlpha * Mathf.Clamp01(1f - lt / AerialGhostFadeDuration);
                if (decoy != null && ghostAlpha > 0.015f)
                {
                    showDecoy = true;
                    Vector3 ghostPos = m1GhostAnchorRootLocal;
                    Vector3 ghostLook = ghostPos + Quaternion.Euler(0f, -20f, 0f) * Vector3.right * 2.0f;
                    decoy.ClearMotionSmear();
                    decoy.SampleChoreoPose("spell_channel_four", 0f, ghostPos, ghostLook, lockHorizontalRoot: false, blendSec: 0f);
                    decoy.SetKnifeVisible(false);
                    decoy.SetAlpha(ghostAlpha);
                }

                if (!cueVaultLeapFired)
                {
                    cueVaultLeapFired = true;
                    dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.34f, new Vector3(startChest.x, 1.65f, 0f), FaceScreenRight, 0.88f);
                    dir.PlaySfx2D(SfxDash, 0.90f);
                }

                float camU = Mathf.Clamp01(lt / (TM1LandCut3 - TM1VaultLeap));
                currentCrimsonAccent = Mathf.Lerp(0.82f, 0.36f, camU);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(1.94f, 1.62f, -5.75f), new Vector3(2.96f, 1.26f, -5.10f), EaseOut(camU)));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(2.14f, 1.56f, 0.05f), new Vector3(2.74f, 1.04f, 0.05f), EaseOut(camU)));
                fc.Fov = Mathf.Lerp(45.5f, 41.2f, camU);
                fc.RollDeg = Mathf.Lerp(4.0f, -3.2f, camU);
                fc.RimSuppress = 0.20f;
                fc.StudioKeyBoost = 0.70f;
                fc.SmoothRate = dir.IsPaused ? 0f : 18f;
                return 6;
            }

            // =========================================================================
            // BEATS 6-8 (4.60..9.40 s + OutroWin): ICONIC KYOKUSHI ONE-KNEE KNEEL -> MOONLIGHT ECLIPSE -> FADE INTO DARKNESS!
            // =========================================================================
            {
                float lt = t - TM1LandCut3;
                float settleU = Mathf.Clamp01(lt / 0.85f);
                float settle = settleU * settleU * (3f - 2f * settleU);
                Vector3 landPos = new Vector3(NanayaLandX, 0f, 0f);
                Vector3 heroLook = new Vector3(NanayaLandX + 1.10f, 0f, -1.48f);

                // Encroaching nocturnal darkness (5.45 -> 7.35 s) leaving ONLY kneeling Nanaya in a silver shaft of moonlight,
                // then gradually extinguishing both the moonlight shaft and Nanaya's silhouette into pitch-black darkness (8.35 -> 9.60 s)!
                float rawEclipse = t < TM1EclipseStart
                    ? 0f
                    : Mathf.Clamp01((t - TM1EclipseStart) / (TM1EclipseFull - TM1EclipseStart));
                float eclipseU = rawEclipse * rawEclipse * (3f - 2f * rawEclipse);
                float rawFadeOut = t < TM1FadeOutStart
                    ? 0f
                    : Mathf.Clamp01((t - TM1FadeOutStart) / (TM1FadeOutFull - TM1FadeOutStart));
                float fadeOutU = rawFadeOut * rawFadeOut * (3f - 2f * rawFadeOut);
                float nanayaAlpha = 1f - ViewRuntimeUtils.SmoothRange01(0.86f, 0.98f, fadeOutU);

                nanayaShadowPos = landPos;
                nanayaShadowAlpha = 1f - fadeOutU;
                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(nanayaAlpha);

                // Stay in the iconic `spell_one` one-knee Kyokushi crouch (0.945 -> 1.30 s, then calmly held at 1.30 s — never stands up!).
                float kneelClipT = Mathf.Lerp(0.945f, 1.30f, settleU);
                nanaya?.SampleChoreoPose("spell_one", kneelClipT, landPos, heroLook, wrapLoop: false, blendSec: 0f);
                nanaya?.SetKnifeVisible(false);

                SetHeroMoonlightEclipse(eclipseU, dir.Stage(landPos), fadeOutU);
                if (eclipseU > 0.005f)
                {
                    tohnoShadowAlpha = 1f - eclipseU;
                    float tohnoFade = Mathf.Clamp01((eclipseU - 0.58f) / 0.36f);
                    tohno?.SetAlpha(1f - tohnoFade);
                }

                float ghostElapsed = t - TM1VaultLeap;
                float ghostAlpha = AerialGhostStartAlpha * Mathf.Clamp01(1f - ghostElapsed / AerialGhostFadeDuration);
                if (decoy != null && ghostAlpha > 0.015f)
                {
                    showDecoy = true;
                    Vector3 ghostPos = m1GhostAnchorRootLocal;
                    Vector3 ghostLook = ghostPos + Quaternion.Euler(0f, -20f, 0f) * Vector3.right * 2.0f;
                    decoy.ClearMotionSmear();
                    decoy.SampleChoreoPose("spell_channel_four", 0f, ghostPos, ghostLook, lockHorizontalRoot: false, blendSec: 0f);
                    decoy.SetKnifeVisible(false);
                    decoy.SetAlpha(ghostAlpha);
                }

                if (!cueLandFired)
                {
                    cueLandFired = true;
                    var landFx = dir.SpawnFx(owner, unit, MdxGroundRing, 0.95f, new Vector3(NanayaLandX, 0.04f, 0f), FaceScreenRight, 1.0f);
                    if (landFx != null) landFx.Scale = 1.08f;
                    FollowCamera.Shake(1.35f, 0.14f);
                }

                float moonRaw = t < TM1EclipseStart ? 0f : Mathf.Clamp01((t - TM1EclipseStart) / (TM1EclipseFull + 0.35f - TM1EclipseStart));
                float moonPushU = moonRaw * moonRaw * (3f - 2f * moonRaw);
                currentCrimsonAccent = Mathf.Lerp(0.46f, 0.0f, settleU) * (1f - eclipseU);
                Vector3 baseCam = Vector3.Lerp(new Vector3(NanayaLandX + 1.68f, 0.86f, -2.68f), new Vector3(NanayaLandX + 1.50f, 0.92f, -3.05f), settle);
                Vector3 baseLook = Vector3.Lerp(new Vector3(NanayaLandX - 0.72f, 0.86f, 0.10f), new Vector3(NanayaLandX - 0.86f, 0.84f, 0.12f), settle);
                // Frame the kneeling Kyokushi silhouette + carpet moon pool + diagonal lunar shaft cleanly at knee-level!
                Vector3 finalMoonCam = new Vector3(NanayaLandX + 1.18f, 0.90f, -3.28f);
                Vector3 finalMoonLook = new Vector3(NanayaLandX - 0.02f, 0.68f, 0.02f);
                fc.Position = dir.Stage(Vector3.Lerp(baseCam, finalMoonCam, moonPushU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(baseLook, finalMoonLook, moonPushU));
                fc.Fov = Mathf.Lerp(Mathf.Lerp(40.0f, 37.5f, settle), 35.5f, moonPushU);
                fc.RollDeg = Mathf.Lerp(Mathf.Lerp(-5.8f, -4.0f, settle), -0.4f, moonPushU);
                fc.RimSuppress = 0.16f * (1f - eclipseU);
                fc.StudioKeyBoost = Mathf.Lerp(0.68f, 0.85f, eclipseU);
                fc.SmoothRate = dir.IsPaused ? 0f : 9f;
                return 7;
            }
        }

        internal void CollectActorRenderers(TohnoQteActor actor)
        {
            if (actor?.Renderers == null || actor.Root == null || !actor.Root.activeSelf || actor.AppliedAlpha <= 0.05f) return;
            for (int i = 0; i < actor.Renderers.Length; i++)
            {
                var r = actor.Renderers[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                    screenMaskScratch.Add(r);
            }
        }

        internal void SetScreenFx(
            float impactIntensity,
            float impactInvert,
            float gradeTint,
            float vignette,
            float flash,
            float bgDark,
            float embers,
            float inkAge,
            float phase,
            bool coolPalette)
        {
            activeScreenFx = new ScreenFxSpec
            {
                Active = impactIntensity > 0.001f || gradeTint > 0.001f || flash > 0.001f,
                ImpactIntensity = impactIntensity,
                ImpactInvert = impactInvert,
                GradeTint = gradeTint,
                Vignette = vignette,
                Flash = flash,
                BgDark = bgDark,
                Embers = embers,
                InkExplosionAge = inkAge,
                Phase = phase,
                CoolPalette = coolPalette,
            };
        }

        void EnsureOpenerRig(UnitViews owner, TohnoQteActor nanayaActor)
        {
            if (openerRig != null) return;
            GameObject prefab = owner != null ? owner.ResolveTohnoShikiModel(1) : null;
            if (prefab == null && nanayaActor != null)
                prefab = nanayaActor.Prefab;
            if (prefab == null) return;
            openerRig = TohnoNanayaOpenerRig.Spawn(prefab, "TohnoMovie_NanayaOpenerE01N", castShadows: false);
            openerRig?.SetAlpha(0f);
        }

        void SpawnKnife(Vector3 localPos)
        {
            ClearKnife(destroyImmediate: true);
            knifeLocalPos = localPos;
            knifeFx = VfxPlayer.Play(MdxShikiKnife, TohnoMansionMovieStage.StageOrigin + localPos, FaceScreenRight);
            if (knifeFx != null)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.SetUniformScale(0.64f);
            }
            knifeSpawned = true;
        }

        internal void UpdateKnifeTransform(TohnoQteDirectorView dir, float rollSpinDeg)
        {
            if (knifeFx == null || !knifeFx.IsAlive) return;
            Quaternion rot = FaceScreenRight * Quaternion.Euler(0f, 0f, rollSpinDeg);
            knifeFx.SetControlPoint(0, dir.Stage(knifeLocalPos), rot);
        }

        internal void ClearKnife(bool destroyImmediate)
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
        }

        internal static float EaseOut(float x) => TohnoQteDirectorView.EaseOutCubic(x);
    }
}
