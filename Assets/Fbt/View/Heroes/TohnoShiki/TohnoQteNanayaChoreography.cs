using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Dedicated 7-beat + Clash + Intro + Outro cinematic storyboard for Tohno Shiki's Pure Nanaya QTE trial
    /// (<see cref="TohnoQteOpponent.EnemyNanaya"/>) — "Battle of Two Selves" (<c>toono_shiki2.fbx</c> vs <c>qiye1.fbx</c>).
    /// <list type="bullet">
    /// <item><b>Intro</b>: Calm Tohno walks forward (<c>walk_alternate</c>); Nanaya steps out of his Blood-Moon shadow (<c>blackblink.mdx</c>).</item>
    /// <item><b>Beat 1 [Q]</b>: First Flash Blitz — sliding assassin rush (<c>spell_slam_five</c> → <c>spell_slam_three</c>) vs parry-riposte (<c>spell_ready_alternate</c> → <c>spell_four_alternate</c>).</item>
    /// <item><b>Beat 2 [W]</b>: Sensaa Moon Kick — flying side-kick &amp; sky axe-kick (<c>spell_channel_one</c>/<c>spell_slam_six</c>) vs Tohno's front-flip somersault vault RIGHT OVER Nanaya (<c>spell_channel_two</c>).</item>
    /// <item><b>Beat 3 [E]</b>: Throwing Knife — Nanaya backflips (<c>spell_throw_five</c>) and hurls a real 3D spinning <c>shiki knive.mdx</c>; Tohno deflects it mid-flight (<c>spell_three_alternate</c>), forcing Nanaya to duck (<c>spell_throw_two</c>).</item>
    /// <item><b>Beat 4 [Q]</b>: Shadow Dance — handstand vault (<c>spell_channel_three</c>) into mirrored <c>shikindg2</c> vs <c>shikindg</c> steel storm (<c>spell_three</c> vs <c>spell_one_alternate</c>).</item>
    /// <item><b>Beat 5 [E]</b>: Kyokushi Decoy — violet shadow decoy charges front while real Nanaya blinks 180° behind (<c>attack_1</c>); Tohno whips around in <c>spell_channel_four</c> backflip launch.</item>
    /// <item><b>Beat 6 [W]</b>: Glasses Off / Mystic Eyes Awakening — Tohno removes his glasses (<c>morph</c>), blooming the Tsukihime <c>-!shikieye3!-.mdx</c> iris, and slices Nanaya's execution dash with <c>spell_slam_alternate</c>.</item>
    /// <item><b>Beat 7 [R]</b>: Counter-Sever Overdrive — Nanaya leaps in dark-violet overdrive (<c>wos_purple wave explosion</c>); Tohno meets him with <c>spell_channel_five</c> + 17-Split <c>slash_sb3.mdx</c> straight into the Clash.</item>
    /// <item><b>Clash [Space]</b> &amp; <b>Outro</b>: Blade-lock tug-of-war (<c>±1.18 m</c> <c>spell_two</c>) ending in an anime back-to-back cross-cut (<c>spell_two_alternate</c>) and shadow dissolution.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteNanayaChoreography
    {
        // Authentic jo_fbt & curated WC3 MDX paths (all texture-verified in Assets/Art/VfxWc3/Resources/wc3/)
        const string MdxMysticEyeIris = "war3mapimported/-!shikieye3!-.mdx";
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        const string MdxDarkSlash = "war3mapimported/wos_vfx_darkslash.mdx";
        const string MdxDarkFlash = "war3mapimported/wos_ultimatedarkflash.mdx";
        const string MdxPurpleWave = "war3mapimported/wos_purple wave explosion.mdx";
        const string MdxCrossFlashRed = "war3mapimported/wos_yc_crossflashred.mdx";
        const string MdxNanayaStrike = "war3mapimported/basicstrikenanaya.mdx";
        const string MdxNanayaFlurry = "war3mapimported/shikindg2.mdx";
        const string MdxTohnoFlurry = "war3mapimported/shikindg.mdx";
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxDashCone = "war3mapimported/cf2.mdx";
        const string MdxDashSfx = "war3mapimported/dash sfx.mdx";
        const string MdxSlashBlue = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";
        const string MdxIceSpiral = "war3mapimported/ice2.mdx";
        const string MdxKickBurst = "war3mapimported/k3.mdx";
        const string MdxAirQi = "war3mapimported/qi1.mdx";
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxPassFlash = "war3mapimported/hero_skeletonking_n2s_e_sta12r.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxPurpleSlash = "war3mapimported/az_dg01_zi.mdx";
        const string MdxAirSlashViolet = "war3mapimported/mr.war3_xz4_zi.mdx";
        const string MdxCrossViolet = "war3mapimported/coarse slash zi2.mdx";
        const string MdxDeathLineSlice = "war3mapimported/re1.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxZhanjiBlue = "war3mapimported/zhanji-blue-shu.mdx";
        const string MdxZhanjiCross = "war3mapimported/zhanji-bluex-shu.mdx";
        const string MdxKuriyama = "war3mapimported/kuriyamaq.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx";
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";
        const string MdxBloodImpact = "war3mapimported/wos_blood impact.mdx";

        // Calibrated MDX pivots from TohnoShikiLoadoutView.cs
        const float DimensionSlashPivotY = 0.855f;
        const float CoarseBluePivotForward = 2.89f;

        // Authentic jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/)
        const string SfxVoiceIntro = "TohnoShiki/QY_YX_HG1";
        const string SfxVoiceRush = "TohnoShiki/QY_YX_HG2";
        const string SfxVoiceQ1 = "TohnoShiki/QY_YX_Q1";
        const string SfxVoiceQ3 = "TohnoShiki/QY_YX_Q3";
        const string SfxVoiceW = "TohnoShiki/QY_YX_W";
        const string SfxVoiceGW = "TohnoShiki/QY_YX_GW";
        const string SfxVoiceAmbush = "TohnoShiki/QY_YX_W2";
        const string SfxVoiceR41 = "TohnoShiki/QY_YX_R41";
        const string SfxVoiceR42 = "TohnoShiki/QY_YX_R42";
        const string SfxTohnoQ = "TohnoShiki/YY-Q";
        const string SfxTohnoW = "TohnoShiki/YY-W";
        const string SfxTohnoW2 = "TohnoShiki/YY-W2";
        const string SfxTohnoD = "TohnoShiki/YY-D";
        const string SfxTohnoD1 = "TohnoShiki/YY-D1";
        const string SfxTohnoT = "TohnoShiki/YY-T";
        const string SfxTohnoF2 = "TohnoShiki/YY-F2";
        const string SfxTohnoAwaken = "TohnoShiki/YY-FYY";
        const string SfxTohnoCounter = "TohnoShiki/YY-FYY2";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxBladeCut = "TohnoShiki/214-KJ";
        const string SfxClaHit = "TohnoShiki/QY-ClaHit";
        const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        const string SfxClaHit18 = "TohnoShiki/QY-ClaHit18";
        const string SfxClaHit21 = "TohnoShiki/QY-ClaHit21";
        const string SfxClaHit22 = "TohnoShiki/QY-ClaHit22";
        const string SfxClaHit23 = "TohnoShiki/QY-ClaHit23";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxNanayaCut = "TohnoShiki/QY-F";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxDeathLine = "TohnoShiki/YY-GQG";
        const string SfxFinishBurst = "TohnoShiki/YY-F3";
        const string SfxFinishFlash = "TohnoShiki/YY-F4";
        const string SfxHeavyGraze = "TohnoShiki/ZQ";

        static readonly Color TohnoCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color NanayaViolet = new Color(0.80f, 0.24f, 1.00f, 1f);
        static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.58f, 0.96f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.90f, 0.72f, 1.00f, 1f);
        static readonly Color NanayaGhostGlow = new Color(0.46f, 0.14f, 0.82f, 1f);

        bool cue1Done;
        bool cue2Done;
        bool cue3Done;
        bool exitFlashDone;
        float ghostTimer;
        float sparkTimer;
        float flurryTimer;

        // Beat 3 live spinning 3D throwing knife
        GameObject knifeAnchorGo;
        VfxPlayer.Effect knifeFx;
        bool knifeDeflected;
        Vector3 knifeLocalPos;
        Vector3 knifeDeflectVel;

        public void Reset(bool destroyImmediate)
        {
            ClearKnife(destroyImmediate);
            cue1Done = false;
            cue2Done = false;
            cue3Done = false;
            exitFlashDone = false;
            ghostTimer = 0f;
            sparkTimer = 0f;
            flurryTimer = 0f;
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
            cue1Done = false;
            cue2Done = false;
            cue3Done = false;
            exitFlashDone = false;
            ghostTimer = 0f;
            sparkTimer = 0.18f;
            flurryTimer = 0.10f;
            dir.DecoyActor?.SetAlpha(0f);

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            var faceMoon = Quaternion.identity;
            var faceTohno = Quaternion.Euler(0f, 180f, 0f);

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    dir.GlassesOffActive = false;
                    tohno?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -3.3f), new Vector3(0f, 0f, 3.3f));
                    tohno?.SetClip("walk_alternate", 0.92f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetAlpha(0f);
                    nanaya?.SetPose(new Vector3(0f, 0f, 3.3f), new Vector3(0f, 0f, -2.5f));
                    dir.PlaySfx2D(SfxFlash, 0.72f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -3.3f), TohnoCyan, 0.70f);
                    break;

                case TohnoQtePhase.Beat1:
                    // First Flash Blitz: low assassin sprint blitz vs calm horizontal guard
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -2.2f), new Vector3(0f, 0f, 4.2f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 4.2f), new Vector3(0f, 0f, -2.2f));
                    tohno?.SetClip("spell_ready_alternate", 1.0f, 0.12f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("walk", 1.65f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.55f, new Vector3(0f, 0.10f, 4.2f), faceTohno, 1.30f);
                    dir.SpawnFx(owner, unit, MdxSonicCone, 0.65f, new Vector3(0f, 0.75f, 4.6f), faceTohno, 1.45f, NanayaViolet);
                    dir.PlaySfx2D(SfxVoiceQ1, 0.96f);
                    dir.PlaySfx2D(SfxDash, 0.95f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 4.0f), NanayaViolet, 1.00f);
                    dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.50f, 0.34f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Sensaa Moon Kick: Nanaya vaults into Melty Blood horizontal flying side-kick + vertical sky axe-kick
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, 3.2f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 3.2f), new Vector3(0f, 0f, -2.0f));
                    tohno?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("spell_channel_two", 1.55f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxAirRing, 0.50f, new Vector3(0f, 0.20f, 3.2f), faceMoon, 1.05f);
                    dir.SpawnFx(owner, unit, MdxDashCone, 0.60f, new Vector3(0f, 0.85f, 3.6f), faceTohno, 1.45f, NanayaViolet);
                    dir.PlaySfx2D(SfxVoiceW, 0.96f);
                    dir.PlaySfx2D(SfxDash, 0.92f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 3.2f), NanayaViolet, 0.95f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Nanaya Throwing Knife (QY_W): acrobatic upward backflip launching a spinning 3D shiki knive.mdx!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -2.3f), new Vector3(0f, 0f, 2.6f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 2.2f), new Vector3(0f, 0f, -2.3f));
                    tohno?.SetClip("spell_ready_alternate", 0.95f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("spell_throw_five", 1.45f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxAirRing, 0.45f, new Vector3(0f, 0.25f, 2.2f), faceMoon, 0.90f);
                    dir.PlaySfx2D(SfxVoiceGW, 0.94f);
                    dir.PlaySfx2D(SfxDash, 0.85f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Shadow Dance: one-handed handstand vault into mirrored close-quarters steel storm!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -1.65f), new Vector3(0f, 0f, 2.45f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 2.45f), new Vector3(0f, 0f, -1.65f));
                    tohno?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("spell_channel_three", 1.0f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxAirRing, 0.45f, new Vector3(0f, 0.16f, 2.45f), faceMoon, 0.85f, NanayaViolet);
                    dir.PlaySfx2D(SfxVoiceQ3, 0.96f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.45f), NanayaViolet, 0.85f);
                    break;

                case TohnoQtePhase.Beat5:
                    // Kyokushi Shadow Decoy: predator coil splits into front mirage + real Nanaya blinking 180 deg behind!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -1.4f), new Vector3(0f, 0f, 3.0f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 3.0f), new Vector3(0f, 0f, -1.4f));
                    tohno?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("spell_four", 1.35f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxDarkFlash, 0.55f, new Vector3(0f, 0.95f, 3.0f), faceTohno, 1.15f);
                    dir.PlaySfx2D(SfxDash, 0.88f);
                    break;

                case TohnoQtePhase.Beat6:
                    // Mystic Eyes Awakening: Tohno removes his glasses (morph) -> rainbow-cyan iris bloom!
                    dir.GlassesOffActive = false;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, 4.4f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 4.4f), new Vector3(0f, 0f, -2.0f));
                    tohno?.SetClip("morph", 1.85f, 0.06f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    nanaya?.SetClip("spell_slam_one", 1.15f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxCastCircle, 1.35f, new Vector3(0f, 0.06f, -2.0f), faceMoon, 1.40f, TohnoCyan);
                    dir.PlaySfx2D(SfxTohnoAwaken, 0.98f);
                    dir.PlaySfx2D(SfxVoiceR41, 0.84f);
                    break;

                case TohnoQtePhase.Beat7:
                    // Counter-Sever Overdrive: Nanaya unleashes dark-violet overdrive leap -> Tohno meets with 17-Split!
                    dir.GlassesOffActive = true;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetPose(new Vector3(0f, 0f, -2.1f), new Vector3(0f, 0f, 3.9f));
                    nanaya?.SetPose(new Vector3(0f, 0f, 3.9f), new Vector3(0f, 0f, -2.1f));
                    tohno?.SetClip("spell_ready_alternate", 1.0f, 0.14f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    nanaya?.SetClip("spell_channel_two", 1.65f, 0.02f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    dir.SpawnFx(owner, unit, MdxPurpleWave, 0.85f, new Vector3(0f, 0.25f, 3.9f), faceTohno, 1.20f);
                    dir.SpawnFx(owner, unit, MdxDarkFlash, 0.60f, new Vector3(0f, 1.10f, 3.9f), faceTohno, 1.35f);
                    dir.PlaySfx2D(SfxVoiceRush, 1.00f);
                    dir.PlaySfx2D(SfxTohnoF2, 0.92f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 3.9f), NanayaViolet, 1.45f);
                    break;

                case TohnoQtePhase.Clash:
                    dir.GlassesOffActive = true;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxHitSpark, 0.55f, new Vector3(0f, 1.15f, 0f), faceMoon, 2.15f);
                    dir.SpawnFx(owner, unit, MdxDarkSlash, 0.50f, new Vector3(0f, 1.15f, 0f), faceMoon, 1.55f);
                    dir.SpawnFx(owner, unit, MdxStarFlash, 0.48f, new Vector3(0f, 1.15f, 0f), faceMoon, 1.70f, branchAccent);
                    dir.SpawnFx(owner, unit, MdxAirRing, 0.48f, new Vector3(0f, 1.15f, 0f), Quaternion.Euler(90f, 0f, 0f), 1.00f, branchAccent);
                    dir.PlaySfx2D(SfxClaHit, 1.00f);
                    dir.PlaySfx2D(SfxBladeCut, 0.90f);
                    dir.Arena.TriggerImpactRipple(Vector3.zero, branchAccent, 1.55f);
                    dir.TriggerFlash(new Color(0.95f, 0.98f, 1.00f, 0.45f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.16f);
                    FollowCamera.Shake(2.80f, 0.20f);
                    break;

                case TohnoQtePhase.OutroWin:
                    // Anime back-to-back 17-Split Sever -> 0.45s stillness -> Nanaya kneels & dissolves!
                    dir.GlassesOffActive = true;
                    dir.HitStopRemaining = 0.080f;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    tohno?.SetClip("spell_two_alternate", 1.95f, 0.48f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    nanaya?.SetClip("stand_hit_3", 0.70f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    SpawnCalibratedDimensionSlash(dir, owner, unit, new Vector3(0f, 1.15f, 0.45f), Quaternion.Euler(28f, 0f, 38f), 2.35f, branchAccent);
                    SpawnCalibratedDimensionSlash(dir, owner, unit, new Vector3(0f, 1.15f, 0.45f), Quaternion.Euler(-24f, 0f, -42f), 2.15f, TohnoCyan);
                    dir.SpawnFx(owner, unit, MdxZhanjiBlue, 1.10f, new Vector3(0f, 1.05f, 0.60f), faceMoon, 2.25f);
                    dir.SpawnFx(owner, unit, MdxZhanjiCross, 1.10f, new Vector3(0f, 1.05f, 0.60f), faceMoon, 2.05f);
                    dir.SpawnFx(owner, unit, MdxDeathLineSlice, 0.85f, new Vector3(0f, 1.10f, 0.55f), faceMoon, 2.20f);
                    dir.SpawnFx(owner, unit, MdxKuriyama, 1.15f, new Vector3(0f, 0.95f, 0.65f), faceMoon, 1.60f, TohnoCyan);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 0.55f), TohnoCyan, 2.20f);
                    dir.PlaySfx2D(SfxFinishBurst, 1.00f);
                    dir.PlaySfx2D(SfxFinishFlash, 0.98f);
                    dir.PlaySfx2D(SfxDeathLine, 0.98f);
                    dir.TriggerFlash(new Color(1.00f, 0.96f, 0.98f, 0.85f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.36f);
                    FollowCamera.Shake(3.80f, 0.28f);
                    break;

                case TohnoQtePhase.OutroFail:
                    dir.GlassesOffActive = true;
                    dir.HitStopRemaining = 0.065f;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SetClip("attack_1", 1.70f, 0.14f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                    tohno?.SetClip("death", 1.15f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                    dir.SpawnFx(owner, unit, MdxPurpleSlash, 0.85f, new Vector3(0f, 1.05f, -0.65f), faceTohno, 2.40f);
                    dir.SpawnFx(owner, unit, MdxCutViolet, 0.72f, new Vector3(0f, 1.05f, -0.75f), faceTohno, 2.20f);
                    dir.SpawnFx(owner, unit, MdxCrossFlashRed, 0.68f, new Vector3(0f, 1.10f, -0.70f), faceTohno, 1.55f);
                    dir.SpawnFx(owner, unit, MdxKuriyama, 1.05f, new Vector3(0f, 0.85f, -0.75f), faceTohno, 1.40f, CrimsonDanger);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.75f), CrimsonDanger, 1.95f);
                    dir.PlaySfx2D(SfxVoiceR42, 0.98f);
                    dir.PlaySfx2D(SfxNanayaCut, 1.00f);
                    dir.PlaySfx2D(SfxHeavyGraze, 0.96f);
                    dir.TriggerFlash(new Color(0.96f, 0.05f, 0.14f, 0.70f), new Color(0.14f, 0f, 0.02f, 0f), 0.34f);
                    FollowCamera.Shake(3.50f, 0.25f);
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
            dir.HitStopRemaining = phase >= TohnoQtePhase.Beat6 ? 0.072f : 0.056f;
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            var faceMoon = Quaternion.identity;
            var faceTohno = Quaternion.Euler(0f, 180f, 0f);
            bool glassesOff = dir.GlassesOffActive;

            if (isHit)
            {
                switch (phase)
                {
                    case TohnoQtePhase.Beat1:
                        tohno?.SetClip("spell_four_alternate", 1.85f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                        nanaya?.SetClip("stand_hit_2", 1.35f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        dir.SpawnFx(owner, unit, MdxSlashBlue, 0.45f, new Vector3(0f, 1.05f, -0.65f), faceMoon, 1.95f);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.45f, new Vector3(0f, 1.15f, -0.55f), faceMoon, isPerfect ? 2.10f : 1.55f);
                        dir.SpawnFx(owner, unit, MdxPassFlash, 0.45f, new Vector3(0f, 1.15f, -0.55f), faceMoon, 1.50f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.65f), TohnoCyan, isPerfect ? 1.55f : 1.15f);
                        dir.PlaySfx2D(SfxClaHit, 1.00f);
                        dir.PlaySfx2D(SfxTohnoQ, 0.90f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.50f, 0.34f);
                        break;

                    case TohnoQtePhase.Beat2:
                        // Tohno front-flip somersault vault RIGHT OVER Nanaya's Sensaa kick!
                        tohno?.SetClip("spell_channel_two", 1.55f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                        nanaya?.SetClip("stand_hit_1", 1.35f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        SpawnCalibratedCoarseBlue(dir, owner, unit, new Vector3(0f, 1.25f, -0.25f), faceMoon, 1.35f);
                        dir.SpawnFx(owner, unit, MdxIceSpiral, 0.55f, new Vector3(0f, 1.10f, -0.20f), faceMoon, 1.55f);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.48f, new Vector3(0f, 1.35f, -0.20f), faceMoon, isPerfect ? 2.15f : 1.60f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.25f), TohnoCyan, isPerfect ? 1.65f : 1.25f);
                        dir.PlaySfx2D(SfxClaHit2, 1.00f);
                        dir.PlaySfx2D(SfxTohnoD, 0.92f);
                        dir.PlaySfx2D(SfxBladeCut, 0.86f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.52f, 0.36f);
                        break;

                    case TohnoQtePhase.Beat3:
                        // Deflect the spinning 3D knife cleanly off into the void + force Nanaya to duck!
                        knifeDeflected = true;
                        knifeDeflectVel = new Vector3(11.5f, 5.2f, 9.5f);
                        tohno?.SetClip("spell_three_alternate", 1.75f, 0.06f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                        nanaya?.SetClip("spell_throw_two", 1.25f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.50f, knifeLocalPos, faceMoon, 2.25f);
                        dir.SpawnFx(owner, unit, MdxStarFlash, 0.52f, knifeLocalPos, faceMoon, 1.85f, TohnoCyan);
                        dir.SpawnFx(owner, unit, MdxKickBurst, 0.50f, new Vector3(0f, 0.15f, -1.9f), faceMoon, 1.35f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.35f), TohnoCyan, isPerfect ? 1.55f : 1.20f);
                        dir.PlaySfx2D(SfxClaHit18, 1.00f);
                        dir.PlaySfx2D(SfxBladeCut, 0.92f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.48f, 0.32f);
                        break;

                    case TohnoQtePhase.Beat4:
                        // Mirrored steel storm: Tohno's 4-hit spell_one_alternate + shikindg.mdx overwhelms Nanaya!
                        tohno?.SetClip("spell_one_alternate", 2.35f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                        nanaya?.SetClip("stand_hit_3", 1.30f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        dir.SpawnFx(owner, unit, MdxTohnoFlurry, 0.65f, new Vector3(0f, 1.05f, 0.10f), faceMoon, 1.95f);
                        dir.SpawnFx(owner, unit, MdxSlashBlue, 0.45f, new Vector3(0f, 1.15f, 0.10f), faceMoon, 2.15f);
                        dir.SpawnFx(owner, unit, MdxDarkSlash, 0.48f, new Vector3(0f, 1.15f, 0.10f), faceMoon, 1.50f);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.50f, new Vector3(0f, 1.15f, 0.10f), faceMoon, 2.15f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 0.10f), TohnoCyan, isPerfect ? 1.75f : 1.30f);
                        dir.PlaySfx2D(SfxTohnoW, 0.96f);
                        dir.PlaySfx2D(SfxClaHit21, 1.00f);
                        dir.PlaySfx2D(SfxClaHit22, 0.92f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.54f, 0.36f);
                        break;

                    case TohnoQtePhase.Beat5:
                        // 180-deg blindspot whip counter: backflip somersault slash launches Nanaya skyward!
                        dir.DecoyActor?.SetAlpha(0f);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.60f, new Vector3(0f, 0.65f, 0.85f), faceMoon, 1.45f);
                        tohno?.SetClip("spell_channel_four", 1.80f, 0.18f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                        nanaya?.SetClip("stand_hit_1", 1.30f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        SpawnCalibratedCoarseBlue(dir, owner, unit, new Vector3(0f, 1.10f, -2.15f), faceTohno, 1.40f);
                        dir.SpawnFx(owner, unit, MdxIceSpiral, 0.60f, new Vector3(0f, 1.05f, -2.25f), faceTohno, 1.65f);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.50f, new Vector3(0f, 1.15f, -2.20f), faceTohno, 2.15f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -2.15f), TohnoCyan, isPerfect ? 1.70f : 1.30f);
                        dir.PlaySfx2D(SfxClaHit23, 1.00f);
                        dir.PlaySfx2D(SfxTohnoD1, 0.96f);
                        dir.PlaySfx2D(SfxTohnoT, 0.88f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.54f, 0.36f);
                        break;

                    case TohnoQtePhase.Beat6:
                        // Glasses-off Death-Line iaido counter-slice!
                        dir.GlassesOffActive = true;
                        tohno?.SetClip("spell_slam_alternate", 2.10f, 0.42f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                        nanaya?.SetClip("stand_hit_3", 1.25f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        dir.SpawnFx(owner, unit, MdxDeathLineSlice, 0.72f, new Vector3(0f, 1.15f, 0.15f), faceMoon, 2.25f);
                        dir.SpawnFx(owner, unit, MdxZhanjiBlue, 0.78f, new Vector3(0f, 1.10f, 0.25f), faceMoon, 1.95f);
                        dir.SpawnFx(owner, unit, MdxStarFlash, 0.52f, new Vector3(0f, 1.20f, 0.15f), faceMoon, 1.95f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 0.15f), TohnoCyan, isPerfect ? 1.90f : 1.45f);
                        dir.PlaySfx2D(SfxDeathLine, 1.00f);
                        dir.PlaySfx2D(SfxClaHit, 0.96f);
                        dir.PlaySfx2D(SfxFinishFlash, 0.88f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.56f, 0.38f);
                        break;

                    case TohnoQtePhase.Beat7:
                        // 17-Split diagonal intercept blasting straight into the Final Blade-Lock Clash!
                        dir.GlassesOffActive = true;
                        tohno?.SetClip("spell_channel_five", 1.75f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: true);
                        nanaya?.SetClip("stand_hit_2", 1.40f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        SpawnCalibratedDimensionSlash(dir, owner, unit, new Vector3(0f, 1.15f, 0.05f), Quaternion.Euler(22f, 0f, 34f), 2.15f, branchAccent);
                        dir.SpawnFx(owner, unit, MdxZhanjiCross, 0.82f, new Vector3(0f, 1.10f, 0.10f), faceMoon, 2.05f);
                        dir.SpawnFx(owner, unit, MdxHitSpark, 0.52f, new Vector3(0f, 1.15f, 0.05f), faceMoon, 2.25f);
                        dir.Arena.TriggerImpactRipple(Vector3.zero, branchAccent, isPerfect ? 2.00f : 1.55f);
                        dir.PlaySfx2D(SfxTohnoCounter, 0.98f);
                        dir.PlaySfx2D(SfxDeathLine, 0.98f);
                        dir.PlaySfx2D(SfxClaHit18, 0.96f);
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.56f, 0.38f);
                        break;
                }

                dir.TriggerFlash(
                    isPerfect ? new Color(1.00f, 0.94f, 0.62f, 0.52f) : new Color(0.45f, 0.90f, 1.00f, 0.34f),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                    isPerfect ? 0.22f : 0.16f);
                FollowCamera.Shake(isPerfect ? 2.95f : 1.95f, isPerfect ? 0.20f : 0.14f);
            }
            else
            {
                // Miss: Nanaya cuts cleanly through Tohno's guard with violet-crimson impact VFX
                ClearKnife(destroyImmediate: false);
                dir.DecoyActor?.SetAlpha(0f);
                tohno?.SetClip("stand_hit_2", 1.25f, 0f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: glassesOff);
                nanaya?.SetClip(phase == TohnoQtePhase.Beat5 ? "attack_1" : "attack", 1.75f, 0.12f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);

                Vector3 hitLoc = tohno != null ? tohno.LocalPos + Vector3.up * 1.05f : new Vector3(0f, 1.05f, -1.6f);
                dir.SpawnFx(owner, unit, MdxCutViolet, 0.62f, hitLoc, faceTohno, 2.05f);
                dir.SpawnFx(owner, unit, MdxPurpleSlash, 0.65f, hitLoc, faceTohno, 1.90f);
                dir.SpawnFx(owner, unit, ((int)phase) % 2 == 0 ? MdxBloodImpact : MdxPaBlood1, 0.58f, hitLoc, faceTohno, 1.45f);
                if (phase == TohnoQtePhase.Beat2 || phase == TohnoQtePhase.Beat7)
                    dir.SpawnFx(owner, unit, MdxGroundStomp, 0.68f, new Vector3(hitLoc.x, 0.08f, hitLoc.z), faceMoon, 1.50f);
                dir.Arena.TriggerImpactRipple(new Vector3(hitLoc.x, 0f, hitLoc.z), CrimsonDanger, 1.55f);
                dir.PlaySfx2D(phase == TohnoQtePhase.Beat2 || phase == TohnoQtePhase.Beat7 ? SfxHeavySlam : SfxNanayaCut, 0.96f);
                dir.PlaySfx2D(SfxHeavyGraze, 0.90f);
                dir.TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.56f), new Color(0.18f, 0f, 0.04f, 0f), 0.24f);
                FollowCamera.Shake(2.85f, 0.20f);
            }
        }

        public void Step(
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
            var phase = trial.Phase;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.1f, trial.PhaseDuration);

            if (ghostTimer > 0f && rawDt > 0f)
                ghostTimer = Mathf.Max(0f, ghostTimer - rawDt);

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            var decoy = dir.DecoyActor;
            var faceMoon = Quaternion.identity;
            var faceTohno = Quaternion.Euler(0f, 180f, 0f);

            // Glasses seal rule: ON through Intro..Beat5, removed dramatically in Beat6, OFF through Beat7..Outro
            if (phase < TohnoQtePhase.Beat6)
                dir.GlassesOffActive = false;
            else if (phase > TohnoQtePhase.Beat6)
                dir.GlassesOffActive = true;

            Vector3 camPos = dir.Stage(new Vector3(-3.0f, 1.5f, -5.2f));
            Vector3 camLook = dir.Stage(new Vector3(0f, 1.3f, 0.8f));
            float fov = 46f;
            float roll = 0f;
            float smooth = dir.IsPaused ? 0f : 11f;

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                {
                    float u = Mathf.Clamp01(t / dur);
                    // Calm Tohno walks steadily into the moon-path until t=1.25s, then draws into mirrored guard!
                    float tWalkU = Mathf.Clamp01(t / 1.25f);
                    float tz = Mathf.Lerp(-3.3f, -2.5f, TohnoQteDirectorView.EaseOutCubic(tWalkU));
                    tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 3.2f));
                    tohno?.SetSpeed(0.95f);

                    if (t >= 1.25f && !cue2Done)
                    {
                        cue2Done = true;
                        tohno?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0.08f, forceRestart: true, sealsRemoved: false);
                    }

                    // At t=0.55s, a dark shadow fissure tears open in the Moon reflection — Nanaya steps out!
                    if (t < 0.55f)
                    {
                        nanaya?.SetAlpha(0f);
                    }
                    else
                    {
                        if (!cue1Done)
                        {
                            cue1Done = true;
                            nanaya?.SetAlpha(1f);
                            nanaya?.SetClip("walk", 1.25f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                            dir.SpawnFx(owner, unit, MdxBlackBlink, 0.72f, new Vector3(0f, 0.12f, 3.6f), faceTohno, 1.65f);
                            dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.78f, new Vector3(0f, 0.65f, 3.6f), faceTohno, 1.55f);
                            dir.SpawnFx(owner, unit, MdxAirRing, 0.55f, new Vector3(0f, 0.15f, 3.6f), faceMoon, 1.15f, NanayaViolet);
                            dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 3.6f), NanayaViolet, 1.35f);
                            dir.PlaySfx2D(SfxVoiceIntro, 1.00f);
                            dir.PlaySfx2D(SfxDash, 0.92f);
                            FollowCamera.Shake(1.65f, 0.14f);
                        }
                        float eU = Mathf.Clamp01((t - 0.55f) / 0.85f);
                        float ez = Mathf.Lerp(4.2f, 3.1f, TohnoQteDirectorView.EaseOutCubic(eU));
                        nanaya?.SetAlpha(Mathf.Clamp01((t - 0.55f) / 0.18f));
                        nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        nanaya?.SetSpeed(1.05f);
                        if (eU < 0.65f && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.08f;
                            dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.28f);
                        }
                        if (t >= 1.40f && !cue3Done)
                        {
                            cue3Done = true;
                            nanaya?.SetClip("stand", 1.0f, 0f, WrapMode.Loop, fade: 0.08f, forceRestart: true, sealsRemoved: false);
                        }
                    }

                    // Majestic low Blood-Moon hero tracking shot framing both identical silhouettes cleanly!
                    float camEase = TohnoQteDirectorView.EaseOutCubic(u);
                    camPos = dir.Stage(Vector3.Lerp(new Vector3(-3.35f, 1.16f, -5.85f), new Vector3(-2.35f, 1.38f, -4.95f), camEase));
                    camLook = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.34f, 1.85f), new Vector3(0f, 1.72f, 4.6f), camEase));
                    fov = Mathf.Lerp(49f, 45f, camEase);
                    roll = Mathf.Lerp(-1.8f, 1.4f, camEase);
                    smooth = dir.IsPaused ? 0f : 9f;
                    break;
                }

                case TohnoQtePhase.Beat1:
                {
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        float approachZ;
                        if (t < beat.WindowStart)
                        {
                            float w = TohnoQteDirectorView.EaseOutCubic(t / Mathf.Max(0.05f, beat.WindowStart));
                            approachZ = Mathf.Lerp(4.4f, 1.95f, w);
                        }
                        else
                        {
                            if (!cue1Done)
                            {
                                cue1Done = true;
                                nanaya?.SetClip("spell_slam_three", 1.35f, 0.08f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                                dir.SpawnFx(owner, unit, MdxNanayaStrike, 0.55f, new Vector3(0f, 1.05f, 1.45f), faceTohno, 1.55f);
                            }
                            float w = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                            approachZ = Mathf.Lerp(1.95f, -0.82f, w);
                        }
                        float tz = Mathf.Lerp(-2.2f, -2.35f, Mathf.Clamp01(t / Mathf.Max(0.1f, beat.WindowEnd)));
                        tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, approachZ));
                        nanaya?.SetPose(new Vector3(0f, 0f, approachZ), new Vector3(0f, 0f, tz));
                        tohno?.SetSpeed(0.85f * actorRateMult);
                        nanaya?.SetSpeed(1.25f * actorRateMult);
                        if (t < beat.WindowStart + 0.35f && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.068f;
                            dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.28f);
                        }
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            float tz = Mathf.Lerp(-2.0f, -0.55f, eA);
                            float ez = Mathf.Lerp(0.35f, 3.55f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-2.2f, -2.85f, eA);
                            float ez = Mathf.Lerp(-0.95f, -3.95f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 1.0f));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -6.5f));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.90f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.40f);
                    }

                    float camShiftZ = trial.PromptResolved ? (dir.LastBeatWasHit ? 0.40f : -0.60f) : 0f;
                    camPos = dir.Stage(new Vector3(-4.20f, 1.30f, -1.55f + camShiftZ));
                    camLook = dir.Stage(new Vector3(0f, 1.12f, -0.40f + camShiftZ * 0.6f));
                    fov = 44f - dir.BulletTimeBlend * 2.5f;
                    roll = 4.2f;
                    smooth = dir.IsPaused ? 0f : 14f;
                    break;
                }

                case TohnoQtePhase.Beat2:
                {
                    // Sensaa Aerial Sky-Kick: flying horizontal side-kick into vertical moon kick -> Tohno front-flips OVER!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        Vector3 ePos;
                        if (t < 0.34f)
                        {
                            float u = Mathf.Clamp01(t / 0.34f);
                            float arcY = Mathf.Sin(u * Mathf.PI * 0.5f) * 2.35f;
                            ePos = new Vector3(0f, arcY, Mathf.Lerp(3.2f, 1.25f, u));
                            if (u > 0.35f && !cue1Done)
                            {
                                cue1Done = true;
                                nanaya?.SetClip("spell_channel_one", 1.25f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                                dir.SpawnFx(owner, unit, MdxAirSlashViolet, 0.68f, new Vector3(0f, 2.0f, 1.55f), Quaternion.Euler(18f, 180f, 0f), 1.85f);
                            }
                            if (ghostTimer <= 0f)
                            {
                                ghostTimer = 0.068f;
                                dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.44f, 0.30f);
                            }
                        }
                        else
                        {
                            if (!cue2Done)
                            {
                                cue2Done = true;
                                nanaya?.SetClip("spell_slam_six", 1.25f, 0.06f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                                dir.SpawnFx(owner, unit, MdxPurpleSlash, 0.65f, new Vector3(0f, 1.85f, 0.65f), Quaternion.Euler(32f, 180f, 0f), 1.80f);
                            }
                            float diveU = Mathf.Clamp01((t - 0.34f) / Mathf.Max(0.05f, beat.WindowEnd - 0.34f));
                            ePos = Vector3.Lerp(new Vector3(0f, 2.35f, 1.25f), new Vector3(0f, 0.20f, -0.85f), diveU);
                            if (diveU < 0.72f && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.088f;
                                dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.40f, 0.25f);
                            }
                        }
                        tohno?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, ePos.z));
                        nanaya?.SetPose(ePos, new Vector3(0f, 0f, -2.0f));
                        tohno?.SetSpeed(0.90f * actorRateMult);
                        nanaya?.SetSpeed(1.25f * actorRateMult);
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            // Tohno vaults OVER Nanaya in a blazing front-flip somersault arc!
                            float ty = Mathf.Sin(eA * Mathf.PI) * 2.25f;
                            float tz = Mathf.Lerp(-2.0f, 0.65f, eA);
                            float ey = Mathf.Sin(Mathf.Min(1f, eA * 1.4f) * Mathf.PI) * 0.65f;
                            float ez = Mathf.Lerp(-0.45f, -2.95f, eA);
                            tohno?.SetPose(new Vector3(0f, ty, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, ey, ez), new Vector3(0f, 0f, tz));
                            if (eA < 0.70f && ghostTimer <= 0f)
                            {
                                ghostTimer = 0.08f;
                                dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.44f, 0.28f);
                            }
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-2.0f, -3.55f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 1.0f));
                            nanaya?.SetPose(new Vector3(0f, 0f, -0.75f), new Vector3(0f, 0f, tz));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.75f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.35f);
                    }

                    // Heroic low upward tilt silhouetting the airborne clash directly against the Blood Moon!
                    camPos = dir.Stage(new Vector3(3.75f, 0.72f, -3.95f));
                    camLook = dir.Stage(new Vector3(0f, 1.68f, 0.65f));
                    fov = 47f - dir.BulletTimeBlend * 3.0f;
                    roll = -6.0f;
                    smooth = dir.IsPaused ? 0f : 13f;
                    break;
                }

                case TohnoQtePhase.Beat3:
                {
                    // Nanaya Throwing Knife: backflip launches a live 3D spinning shiki knive.mdx right at Tohno!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        // Nanaya backflips from Z=2.2 -> Z=4.5 rising to Y=2.45 then landing smoothly
                        float flipU = Mathf.Clamp01(t / 0.72f);
                        float ey = Mathf.Sin(flipU * Mathf.PI) * 2.45f;
                        float ez = Mathf.Lerp(2.2f, 4.55f, TohnoQteDirectorView.EaseOutCubic(flipU));
                        nanaya?.SetPose(new Vector3(0f, ey, ez), new Vector3(0f, 0f, -2.3f));
                        tohno?.SetPose(new Vector3(0f, 0f, -2.3f), new Vector3(0f, 0f, ez));
                        nanaya?.SetSpeed(1.20f * actorRateMult);
                        tohno?.SetSpeed(0.80f * actorRateMult);

                        if (flipU < 0.70f && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.09f;
                            dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.25f);
                        }

                        if (!cue1Done && t >= 0.22f)
                        {
                            cue1Done = true;
                            SpawnKnife(owner, unit, new Vector3(0f, 2.05f, 3.20f));
                            dir.SpawnFx(owner, unit, MdxAirQi, 0.55f, new Vector3(0f, 2.05f, 3.20f), faceTohno, 1.20f, NanayaViolet);
                            dir.PlaySfx2D(SfxKnifeThrow, 1.00f);
                        }
                        if (cue1Done && !knifeDeflected)
                        {
                            float kU = Mathf.Clamp01((t - 0.22f) / Mathf.Max(0.05f, beat.WindowEnd - 0.22f));
                            knifeLocalPos = Vector3.Lerp(new Vector3(0f, 2.05f, 3.20f), new Vector3(0f, 1.24f, -1.78f), kU);
                            UpdateKnifeTransform(knifeLocalPos, Quaternion.Euler(kU * 1080f, 180f, 0f));
                        }
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            if (knifeDeflected && rawDt > 0f)
                            {
                                knifeLocalPos += knifeDeflectVel * rawDt;
                                UpdateKnifeTransform(knifeLocalPos, Quaternion.Euler(t * 1800f, 45f, 70f));
                            }
                            float tz = Mathf.Lerp(-2.3f, -0.55f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 3.4f));
                            nanaya?.SetPose(new Vector3(0f, 0f, Mathf.Lerp(4.55f, 3.15f, eA)), new Vector3(0f, 0f, tz));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-2.3f, -3.15f, eA);
                            float ez = Mathf.Lerp(4.1f, -0.65f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.75f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.35f);
                    }

                    // Dynamic over-the-shoulder angle tracking the gleaming knife streaking straight at Tohno!
                    camPos = dir.Stage(Vector3.Lerp(new Vector3(-2.65f, 1.48f, -4.45f), new Vector3(-2.05f, 1.38f, -3.75f), dir.BulletTimeBlend));
                    camLook = dir.Stage(new Vector3(0f, 1.36f, 0.95f));
                    fov = 44f - dir.BulletTimeBlend * 3.0f;
                    roll = 3.2f;
                    smooth = dir.IsPaused ? 0f : 14f;
                    break;
                }

                case TohnoQtePhase.Beat4:
                {
                    // Shadow Dance: one-handed handstand vault -> mirrored close-quarters steel storm!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        if (!cue1Done && t >= 0.20f)
                        {
                            cue1Done = true;
                            nanaya?.SetClip("spell_three", 1.55f, 0.06f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                            tohno?.SetClip("spell_three", 1.30f, 0.04f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                            dir.SpawnFx(owner, unit, MdxNanayaFlurry, 0.85f, new Vector3(0f, 1.05f, 0.35f), faceTohno, 1.85f);
                            dir.SpawnFx(owner, unit, MdxNanayaStrike, 0.55f, new Vector3(0f, 1.05f, 0.15f), faceTohno, 1.75f);
                            dir.PlaySfx2D(SfxTohnoW2, 0.90f);
                        }
                        float closeU = Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowEnd));
                        float tz = Mathf.Lerp(-1.65f, -0.95f, closeU);
                        float ez = Mathf.Lerp(2.45f, 0.88f, closeU);
                        tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                        nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        tohno?.SetSpeed(1.25f * actorRateMult);
                        nanaya?.SetSpeed(1.45f * actorRateMult);

                        if (cue1Done && rawDt > 0f)
                        {
                            flurryTimer -= rawDt;
                            if (flurryTimer <= 0f)
                            {
                                flurryTimer = 0.24f;
                                dir.SpawnFx(owner, unit, MdxHitSpark, 0.30f, new Vector3(0f, 1.12f, 0f), Quaternion.Euler(0f, t * 240f, 0f), 1.35f);
                                dir.PlaySfx2D(SfxClaHit21, 0.65f);
                            }
                        }
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            float tz = Mathf.Lerp(-0.95f, -0.35f, eA);
                            float ez = Mathf.Lerp(0.88f, 3.25f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-0.95f, -2.55f, eA);
                            float ez = Mathf.Lerp(0.88f, -0.65f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 2.15f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.40f);
                    }

                    // Tight orbiting melee close-up right next to the colliding blades
                    float swing = Mathf.Lerp(-42f, -18f, Mathf.Clamp01(t / dur)) * Mathf.Deg2Rad;
                    camPos = dir.Stage(new Vector3(Mathf.Sin(swing) * 3.55f, 1.38f, -Mathf.Cos(swing) * 3.55f));
                    camLook = dir.Stage(new Vector3(0f, 1.16f, 0f));
                    fov = 43f - dir.BulletTimeBlend * 4.5f;
                    roll = -4.5f;
                    smooth = dir.IsPaused ? 0f : 15f;
                    break;
                }

                case TohnoQtePhase.Beat5:
                {
                    // Kyokushi Shadow Decoy: front mirage rushes straight while real Nanaya blinks 180 deg behind!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        if (t < 0.26f)
                        {
                            nanaya?.SetAlpha(1f - Mathf.Clamp01(t / 0.24f));
                            nanaya?.SetPose(new Vector3(0f, 0f, 3.0f), new Vector3(0f, 0f, -1.4f));
                            tohno?.SetPose(new Vector3(0f, 0f, -1.4f), new Vector3(0f, 0f, 3.0f));
                        }
                        else
                        {
                            if (!cue1Done)
                            {
                                cue1Done = true;
                                if (decoy != null)
                                {
                                    decoy.SetPose(new Vector3(0f, 0f, 2.75f), new Vector3(0f, 0f, -1.4f));
                                    decoy.SetClip("walk", 1.35f, 0f, WrapMode.Loop, fade: 0f, forceRestart: true, sealsRemoved: false);
                                    decoy.SetAlpha(0.58f, NanayaGhostTint);
                                }
                                dir.SpawnFx(owner, unit, MdxBlackBlink, 0.58f, new Vector3(0.55f, 0.12f, -4.05f), faceMoon, 1.50f);
                                dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.60f, new Vector3(0f, 0.65f, 2.75f), faceTohno, 1.30f);
                                nanaya?.SetAlpha(1f);
                                nanaya?.SetPose(new Vector3(0.55f, 0f, -4.05f), new Vector3(0f, 0f, -1.4f));
                                nanaya?.SetClip("attack_1", 1.30f, 0.10f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                                tohno?.SetClip("spell_alternate", 1.55f, 0.10f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                                dir.Arena.TriggerImpactRipple(new Vector3(0.55f, 0f, -4.05f), NanayaViolet, 1.15f);
                                dir.PlaySfx2D(SfxVoiceAmbush, 1.00f);
                                dir.PlaySfx2D(SfxDash, 0.94f);
                            }

                            if (decoy != null)
                            {
                                float dU = Mathf.Clamp01((t - 0.26f) / 0.88f);
                                decoy.SetPose(new Vector3(0f, 0f, Mathf.Lerp(2.75f, -0.35f, dU)), new Vector3(0f, 0f, -1.4f));
                                decoy.SetAlpha((1f - dU) * 0.56f, NanayaGhostTint);
                            }

                            float stalkU = Mathf.Clamp01((t - 0.26f) / Mathf.Max(0.05f, beat.WindowEnd - 0.26f));
                            Vector3 ePos = Vector3.Lerp(new Vector3(0.55f, 0f, -4.05f), new Vector3(0.24f, 0f, -2.28f), stalkU);
                            nanaya?.SetPose(ePos, new Vector3(0f, 0f, -1.4f));
                            tohno?.SetPose(new Vector3(0f, 0f, -1.4f), new Vector3(0f, 0f, 2.5f));
                        }
                        tohno?.SetSpeed(0.95f * actorRateMult);
                        nanaya?.SetSpeed(1.25f * actorRateMult);
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        nanaya?.SetAlpha(1f);
                        if (dir.LastBeatWasHit)
                        {
                            float ey = Mathf.Sin(eA * Mathf.PI) * 2.40f;
                            float ez = Mathf.Lerp(-2.25f, -5.00f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, -1.55f), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0.20f, ey, ez), new Vector3(0f, 0f, -1.55f));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-1.40f, -0.45f, eA);
                            float ez = Mathf.Lerp(-2.25f, -0.25f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 3.0f));
                            nanaya?.SetPose(new Vector3(0.32f, 0f, ez), new Vector3(0.32f, 0f, 3.0f));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.85f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.35f);
                    }

                    // Dramatic side-whip framing BOTH Tohno looking back AND Nanaya lunging cleanly behind him!
                    camPos = dir.Stage(new Vector3(-3.55f, 1.50f, -0.30f));
                    camLook = dir.Stage(new Vector3(0.18f, 1.12f, -2.35f));
                    fov = 47f - dir.BulletTimeBlend * 2.8f;
                    roll = 5.2f;
                    smooth = dir.IsPaused ? 0f : 15f;
                    break;
                }

                case TohnoQtePhase.Beat6:
                {
                    // Glasses Off / Mystic Eyes Awakening: savour morph (0..0.52s) + Tsukihime Iris bloom!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!cue1Done && t >= 0.24f)
                    {
                        cue1Done = true;
                        dir.GlassesOffActive = true;
                        // Iconic Tsukihime rainbow-cyan Mystic Eyes iris blooming across the obsidian floor & backdrop!
                        dir.SpawnFx(owner, unit, MdxMysticEyeIris, 1.55f, new Vector3(0f, 0.09f, -2.0f), faceMoon, 2.05f);
                        dir.SpawnFx(owner, unit, MdxMysticEyeIris, 1.25f, new Vector3(0.35f, 1.80f, -1.15f), Quaternion.Euler(-76f, 0f, 0f), 1.85f);
                        dir.SpawnFx(owner, unit, MdxAirRing, 0.55f, new Vector3(0f, 1.58f, -1.95f), faceMoon, 0.72f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -2.0f), TohnoCyan, 1.75f);
                        dir.PlaySfx2D(SfxFlash, 1.00f);
                        dir.TriggerFlash(new Color(0.24f, 0.94f, 1.00f, 0.48f), new Color(1.00f, 0.14f, 0.25f, 0f), 0.24f);
                        FollowCamera.Shake(1.85f, 0.14f);
                    }
                    if (!cue2Done && t >= 0.52f)
                    {
                        cue2Done = true;
                        nanaya?.SetClip("spell_throw_four", 1.35f, 0.14f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        dir.SpawnFx(owner, unit, MdxDashSfx, 0.80f, new Vector3(0f, 1.05f, 3.85f), faceTohno, 1.35f, NanayaViolet);
                        dir.SpawnFx(owner, unit, MdxAirSlashViolet, 0.68f, new Vector3(0f, 1.15f, 3.30f), faceTohno, 1.80f);
                        dir.PlaySfx2D(SfxDash, 0.94f);
                    }

                    if (!trial.PromptResolved)
                    {
                        float eZ;
                        if (t < beat.WindowStart)
                        {
                            float w = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.35f) / Mathf.Max(0.05f, beat.WindowStart - 0.35f)));
                            eZ = Mathf.Lerp(4.40f, 2.95f, w);
                        }
                        else
                        {
                            float w = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                            eZ = Mathf.Lerp(2.95f, -0.60f, w);
                        }
                        tohno?.SetPose(new Vector3(0f, 0f, -2.0f), new Vector3(0f, 0f, eZ));
                        nanaya?.SetPose(new Vector3(0f, 0f, eZ), new Vector3(0f, 0f, -2.0f));
                        tohno?.SetSpeed(t < 0.54f ? 1.85f : 0.38f * actorRateMult);
                        nanaya?.SetSpeed(t < 0.52f ? 1.05f : 1.25f * actorRateMult);

                        if (t >= 0.52f && t < beat.WindowEnd - 0.15f && ghostTimer <= 0f)
                        {
                            ghostTimer = 0.085f;
                            dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.45f, 0.28f);
                        }
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            float tz = Mathf.Lerp(-2.0f, -0.35f, eA);
                            float ez = Mathf.Lerp(0.45f, 3.35f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-2.0f, -2.75f, eA);
                            float ez = Mathf.Lerp(-0.75f, -3.55f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 1.0f));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -5.5f));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.95f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.35f);
                    }

                    Vector3 closePos = Vector3.Lerp(new Vector3(-3.20f, 1.36f, -4.05f), new Vector3(-2.65f, 1.28f, -3.35f), dir.BulletTimeBlend);
                    camPos = dir.Stage(closePos);
                    camLook = dir.Stage(new Vector3(0f, 1.26f, 0.15f));
                    fov = 43f - dir.BulletTimeBlend * 3.0f;
                    roll = -5.5f;
                    smooth = dir.IsPaused ? 0f : 13f;
                    break;
                }

                case TohnoQtePhase.Beat7:
                {
                    // Counter-Sever Overdrive: Nanaya dives from sky in dark-violet overdrive -> Tohno meets with 17-Split!
                    TohnoQteTrial.TryGetBeatSpec(trial.Opponent, phase, out var beat);
                    float afterT = TohnoQteDirectorView.ResolveAftermathT(trial, beat);

                    if (!trial.PromptResolved)
                    {
                        Vector3 ePos;
                        if (t < 0.30f)
                        {
                            float u = Mathf.Clamp01(t / 0.30f);
                            ePos = new Vector3(0f, Mathf.Sin(u * Mathf.PI * 0.5f) * 3.10f, Mathf.Lerp(3.9f, 1.55f, u));
                        }
                        else
                        {
                            if (!cue1Done)
                            {
                                cue1Done = true;
                                nanaya?.SetClip("spell_four", 1.30f, 0.16f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                                var diveRot = Quaternion.Euler(42f, 180f, 0f);
                                dir.SpawnFx(owner, unit, MdxDashSfx, 0.90f, new Vector3(0f, 2.65f, 1.30f), diveRot, 1.25f, NanayaViolet);
                                dir.SpawnFx(owner, unit, MdxCrossViolet, 0.72f, new Vector3(0f, 2.25f, 0.95f), diveRot, 1.90f);
                                dir.PlaySfx2D(SfxDash, 0.94f);
                            }
                            float diveU = Mathf.Clamp01((t - 0.30f) / Mathf.Max(0.05f, beat.WindowEnd - 0.30f));
                            ePos = Vector3.Lerp(new Vector3(0f, 3.10f, 1.55f), new Vector3(0f, 0.55f, -0.75f), diveU);
                        }
                        tohno?.SetPose(new Vector3(0f, 0f, -2.1f), new Vector3(0f, 0f, ePos.z));
                        nanaya?.SetPose(ePos, new Vector3(0f, 0f, -2.1f));
                        tohno?.SetSpeed(0.90f * actorRateMult);
                        nanaya?.SetSpeed(1.30f * actorRateMult);
                        if (ghostTimer <= 0f)
                        {
                            ghostTimer = 0.075f;
                            dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.46f, 0.28f);
                        }
                    }
                    else
                    {
                        float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(afterT);
                        if (dir.LastBeatWasHit)
                        {
                            // Both rocket into center ±1.18 m ready for the Final Blade-Lock Clash!
                            float tz = Mathf.Lerp(-2.1f, -TohnoQteDirectorView.ClashHalfSeparation, eA);
                            float ez = Mathf.Lerp(0.45f, TohnoQteDirectorView.ClashHalfSeparation, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        else
                        {
                            float tz = Mathf.Lerp(-2.1f, -2.65f, eA);
                            float ez = Mathf.Lerp(-0.75f, 1.18f, eA);
                            tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez));
                            nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz));
                        }
                        tohno?.SetSpeed(inHitStop ? 0.02f : 1.90f);
                        nanaya?.SetSpeed(inHitStop ? 0.02f : 1.45f);
                    }

                    camPos = dir.Stage(new Vector3(3.65f, 0.92f, -3.75f));
                    camLook = dir.Stage(new Vector3(0f, 1.60f, 0.60f));
                    fov = 46f - dir.BulletTimeBlend * 3.5f;
                    roll = -7.0f;
                    smooth = dir.IsPaused ? 0f : 14f;
                    break;
                }

                case TohnoQtePhase.Clash:
                {
                    float shift = (dir.SmoothedClashMeter - 0.5f) * 2.05f + dir.ClashPushKick * 0.45f;
                    float jitter = Mathf.Sin(t * 60f) * 0.025f;

                    Vector3 tPos = new Vector3(jitter * 0.4f, 0f, -TohnoQteDirectorView.ClashHalfSeparation + shift + jitter);
                    Vector3 ePos = new Vector3(-jitter * 0.4f, 0f, TohnoQteDirectorView.ClashHalfSeparation + shift - jitter);
                    tohno?.SetPose(tPos, ePos);
                    nanaya?.SetPose(ePos, tPos);

                    tohno?.SetFrozenPose("spell_two", 0.10f + Mathf.Sin(t * 32f) * 0.012f, sealsRemoved: true);
                    nanaya?.SetFrozenPose("spell_two", 0.10f + Mathf.Cos(t * 32f) * 0.012f, sealsRemoved: false);

                    if (rawDt > 0f)
                    {
                        sparkTimer -= rawDt;
                        if (sparkTimer <= 0f)
                        {
                            sparkTimer = 0.20f;
                            dir.SpawnFx(owner, unit, MdxHitSpark, 0.36f, new Vector3(0f, 1.18f, shift),
                                Quaternion.Euler(0f, t * 220f, 0f), 1.45f);
                            dir.SpawnFx(owner, unit, MdxDarkSlash, 0.34f, new Vector3(0f, 1.18f, shift),
                                Quaternion.Euler(0f, -t * 160f, 0f), 1.25f);
                            dir.SpawnFx(owner, unit, MdxStarFlash, 0.38f, new Vector3(0f, 1.18f, shift),
                                faceMoon, 1.30f, branchAccent);
                        }
                    }

                    // Tight sweeping 360-feel orbit tightening as the blades strain!
                    float orbitDeg = -66f + t * 38f;
                    float orbitRad = orbitDeg * Mathf.Deg2Rad;
                    float radius = 4.20f - Mathf.Clamp01(t / dur) * 0.65f;
                    float height = 1.36f + Mathf.Sin(t * 2.4f) * 0.16f;
                    camPos = dir.Stage(new Vector3(Mathf.Sin(orbitRad) * radius, height, shift - Mathf.Cos(orbitRad) * radius));
                    camLook = dir.Stage(new Vector3(0f, 1.16f, shift));
                    fov = 44f - Mathf.Clamp01(t / dur) * 4.5f;
                    roll = Mathf.Sin(t * 2.8f) * 6.0f;
                    smooth = dir.IsPaused ? 0f : 16f;
                    break;
                }

                case TohnoQtePhase.OutroWin:
                {
                    float u = Mathf.Clamp01(t / dur);
                    // Phase 1 (0..0.55s): Tohno flashes PAST Nanaya to Z=+2.65 facing away -> dramatic back-to-back stillness!
                    float passU = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.52f));
                    float tz = Mathf.Lerp(-1.18f, 2.55f, passU);
                    float ez = Mathf.Lerp(1.18f, -0.65f, passU);

                    tohno?.SetPose(new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f));
                    nanaya?.SetPose(new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -9.0f));
                    tohno?.SetSpeed(inHitStop ? 0.02f : 1.15f);
                    nanaya?.SetSpeed(inHitStop ? 0.02f : 0.90f);

                    if (passU < 0.72f && !inHitStop && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.065f;
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.56f, 0.36f);
                    }

                    // Phase 2 (0.85s): Delayed anime knee-drop & shadow dissolve of Nanaya!
                    if (t >= 0.85f && !cue1Done)
                    {
                        cue1Done = true;
                        nanaya?.SetClip("death", 1.10f, 0.12f, WrapMode.ClampForever, fade: 0f, forceRestart: true, sealsRemoved: false);
                        tohno?.SetClip("stand_alternate", 0.90f, 0f, WrapMode.Loop, fade: 0.12f, forceRestart: true, sealsRemoved: true);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.95f, new Vector3(0f, 0.75f, ez), faceMoon, 1.75f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.85f, new Vector3(0f, 0.15f, ez), faceMoon, 1.55f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, ez), NanayaViolet, 1.40f);
                    }

                    float eAlpha = t < 1.10f ? 1f : 1f - Mathf.Clamp01((t - 1.10f) / 0.80f);
                    nanaya?.SetAlpha(eAlpha, eAlpha < 0.99f ? NanayaGhostTint : (Color?)null);

                    if (t >= dur - 0.38f && !exitFlashDone)
                    {
                        exitFlashDone = true;
                        dir.TriggerFlash(new Color(1.00f, 0.94f, 0.98f, 0.04f), new Color(1.00f, 0.92f, 0.98f, 0.96f), 0.38f);
                    }

                    // Sweeping victory crane shot pulling behind Nanaya's dissolving form toward Tohno silhouetted against the Blood Moon!
                    float camU = TohnoQteDirectorView.EaseOutCubic(u);
                    camPos = dir.Stage(Vector3.Lerp(new Vector3(3.35f, 1.28f, -2.55f), new Vector3(-2.15f, 1.18f, -3.85f), camU));
                    camLook = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.18f, 0.65f), new Vector3(0f, 1.58f, 3.25f), camU));
                    fov = Mathf.Lerp(43f, 47f, camU);
                    roll = Mathf.Lerp(4.2f, 0f, camU);
                    smooth = dir.IsPaused ? 0f : 8f;
                    break;
                }

                case TohnoQtePhase.OutroFail:
                {
                    float u = Mathf.Clamp01(t / dur);
                    float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.65f));
                    tohno?.SetPose(new Vector3(0f, 0f, Mathf.Lerp(-0.95f, -2.25f, eA)), new Vector3(0f, 0f, 2.0f));
                    nanaya?.SetPose(new Vector3(0f, 0f, Mathf.Lerp(0.85f, -0.35f, eA)), new Vector3(0f, 0f, -2.25f));
                    tohno?.SetSpeed(inHitStop ? 0.02f : 1.05f);
                    nanaya?.SetSpeed(inHitStop ? 0.02f : 1.35f);

                    if (t >= dur - 0.36f && !exitFlashDone)
                    {
                        exitFlashDone = true;
                        dir.TriggerFlash(new Color(0.20f, 0.02f, 0.04f, 0.12f), new Color(0.02f, 0.01f, 0.03f, 0.96f), 0.36f);
                    }

                    camPos = dir.Stage(Vector3.Lerp(new Vector3(-3.05f, 1.35f, -3.55f), new Vector3(-4.15f, 2.05f, -5.05f), u));
                    camLook = dir.Stage(new Vector3(0f, 0.90f, -1.35f));
                    fov = Mathf.Lerp(45f, 52f, u);
                    roll = Mathf.Lerp(-6.0f, -10.5f, u);
                    smooth = dir.IsPaused ? 0f : 8f;
                    break;
                }
            }

            dir.QueueCamera(owner, camPos, camLook, fov, roll, phaseChanged ? 0f : smooth, snapImmediate: phaseChanged);
        }

        // --- Calibrated VFX & Flying Knife Helpers ---

        static void SpawnCalibratedCoarseBlue(TohnoQteDirectorView dir, UnitViews owner, Unit unit, Vector3 localPos, Quaternion rot, float scale)
        {
            Vector3 offset = rot * new Vector3(0f, 0.177f * scale, CoarseBluePivotForward * scale);
            dir.SpawnFx(owner, unit, MdxCoarseBlue, 0.42f, localPos + offset, rot, scale);
        }

        static void SpawnCalibratedDimensionSlash(TohnoQteDirectorView dir, UnitViews owner, Unit unit, Vector3 localPos, Quaternion rot, float scale, Color? tint = null)
        {
            Vector3 offset = rot * new Vector3(0f, -DimensionSlashPivotY * scale, 0f);
            dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.78f, localPos + offset, rot, scale, tint);
        }

        void SpawnKnife(UnitViews owner, Unit unit, Vector3 startLocal)
        {
            ClearKnife(destroyImmediate: false);
            knifeDeflected = false;
            knifeLocalPos = startLocal;
            knifeAnchorGo = new GameObject("TohnoQteFlyingKnife") { hideFlags = HideFlags.DontSave };
            knifeAnchorGo.transform.position = TohnoQteArenaView.StageOrigin + startLocal;
            knifeAnchorGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            knifeFx = VfxPlayer.Play(MdxShikiKnife, knifeAnchorGo.transform.position, knifeAnchorGo.transform.rotation);
            if (knifeFx != null)
            {
                if (unit != null) knifeFx.BindClock(unit.Id);
                knifeFx.Attachment = knifeAnchorGo.transform;
                knifeFx.SetUniformScale(2.35f);
            }
            _ = owner;
        }

        void UpdateKnifeTransform(Vector3 localPos, Quaternion rot)
        {
            if (knifeAnchorGo == null) return;
            knifeAnchorGo.transform.position = TohnoQteArenaView.StageOrigin + localPos;
            knifeAnchorGo.transform.rotation = rot;
        }

        void ClearKnife(bool destroyImmediate)
        {
            knifeDeflected = false;
            if (knifeFx != null)
            {
                if (knifeFx.IsAlive)
                {
                    if (destroyImmediate) knifeFx.Destroy();
                    else knifeFx.Stop();
                }
                knifeFx = null;
            }
            if (knifeAnchorGo != null)
            {
                if (destroyImmediate || !Application.isPlaying) Object.DestroyImmediate(knifeAnchorGo);
                else Object.Destroy(knifeAnchorGo);
                knifeAnchorGo = null;
            }
        }
    }
}
