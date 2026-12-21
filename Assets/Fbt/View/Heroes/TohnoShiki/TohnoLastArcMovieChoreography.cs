using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Pure non-QTE anime cinema movie (<see cref="TohnoQteOpponent.TohnoLastArcMovie"/>):
    /// Base Tohno Shiki (<c>toono_shiki2.fbx</c>) vs Nanaya Shiki (<c>qiye1.fbx</c>).
    /// <list type="number">
    /// <item><b>Act 1 (0.00–0.90 s)</b>: Stand-off under the Blood Moon → Nanaya triggers Pure Nanaya G (<c>nanaya shiki.mdx</c> backstep-spin-raise opener + KOF flash).</item>
    /// <item><b>Act 2 (0.90–1.75 s)</b>: Nanaya whips <c>spell_slam_three</c> and hurls his spinning knife (<c>shiki knive.mdx</c>) into dramatic slow-mo as Tohno removes his glasses.</item>
    /// <item><b>Act 3 (1.75–2.55 s)</b>: Base Tohno intercepts Nanaya's knife mid-air (<c>spell_three</c>) with metallic sparks, cyan Death-Line glint, and deflected skyward blade.</item>
    /// <item><b>Act 4 (2.55–3.70 s)</b>: MBTL Last Arc (<c>0:09</c>) — tight side-profile close-up against streaming white anime speedlines as Tohno grips his knife back over his shoulder (<c>spell_one_alternate</c>).</item>
    /// <item><b>Act 5 (3.70–5.20 s)</b>: MBTL (<c>0:10</c>) — deep cobalt-blue radial lunar vortex; Tohno blitz-dashes straight across leaving dark shadow afterimages.</item>
    /// <item><b>Act 6 (5.20–6.65 s)</b>: MBTL (<c>0:11.5</c>) — blinding 17-slash white-cyan crisscrossing storm sharpening into sapphire lines as Tohno lands crouched past Nanaya.</item>
    /// <item><b>Act 7 (6.65–9.85 s)</b>: MBTL (<c>0:12.8</c>) — crimson Death-Line 17-piece web on pitch black → black polygonal shards shattering over vivid crimson red → silent snap-black → deep crimson silhouettes → rose-pink to pure white flash.</item>
    /// <item><b>Act 8 (9.85–12.20 s → OutroWin)</b>: MBTL (<c>0:16.2</c>) — white flash dissolves back to the calm Blood Moon Mindscape as Nanaya collapses to his knees and Tohno rises upright.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoLastArcMovieChoreography
    {
        const string MdxStanceFlash = AbilityVisual.PureNanayaStanceMdx;
        const string MdxThrowSlash = AbilityVisual.PureNanayaThrowSlashMdx;
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxKuriyamaMist = "war3mapimported/kuriyamaq.mdx";
        const string MdxFinalBurst = "war3mapimported/supershinythingy.mdx";

        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";

        const string SfxStanceVoice = "TohnoShiki/Nanaya_Guse";
        const string SfxStanceFlash = "TohnoShiki/Kof-P";
        const string SfxOpenerVoice = "TohnoShiki/QY-G3";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxLaunchWhoosh = "TohnoShiki/YY-F2";
        const string SfxG2Slash = "TohnoShiki/YY-F1";
        const string SfxG2VoiceThisIs = "TohnoShiki/YY-FYY";
        const string SfxG2VoiceKills = "TohnoShiki/YY-FYY2";
        const string SfxG2Shatter = "TohnoShiki/YY-F3";
        const string SfxG2Flash = "TohnoShiki/YY-F4";
        const string SfxImpactZq = "TohnoShiki/ZQ";

        static readonly string[] RapidSlashSfx =
        {
            SfxG2Slash, SfxClaHit, SfxClaHit2, SfxClaHit18, SfxClaHit21, SfxClaHit22, SfxDeathLine,
        };

        static readonly Color SlashMagenta = new Color(1.00f, 0.12f, 1.00f, 1f);
        static readonly Color FlashRed75 = new Color(1.00f, 0.00f, 0.00f, 0.72f);
        static readonly Color FlashRedClear = new Color(0.00f, 0.00f, 0.00f, 0.00f);
        static readonly Color BlitzGhostTint = new Color(0.08f, 0.11f, 0.20f, 1f);
        static readonly Color BlitzGhostGlow = new Color(0.05f, 0.30f, 0.62f, 1f);
        static readonly Color DarkSilhouetteTint = new Color(0.05f, 0.01f, 0.02f, 1f);
        static readonly Color DustSilverTint = new Color(0.76f, 0.80f, 0.88f, 1f);

        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        static readonly int AspectId = Shader.PropertyToID("_Aspect");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        // Act timeline markers (seconds inside TohnoQtePhase.Intro, total 12.20 s)
        const float TAct1OpenerCut = 0.30f;
        const float TAct2ThrowCut = 0.90f;
        const float TAct2KnifeLaunch = 1.04f;
        const float TAct2TrackCut = 1.22f;
        const float TAct3Intercept = 1.75f;
        const float TAct4Speedlines = 2.55f;
        const float TAct5CobaltDash = 3.70f;
        const float TAct5DashLaunch = 4.08f;
        const float TAct6SlashStorm = 5.20f;
        const float TAct7CrimsonWeb = 6.65f;
        const float TAct7FirstShatter = 7.45f;
        const float TAct7SnapBlack = 8.20f;
        const float TAct7CrimsonFlood = 8.68f;
        const float TAct7WhiteFlash = 9.48f;
        const float TAct8Resolve = 9.85f;

        TohnoNanayaOpenerRig openerRig;

        // 2-layer camera-aligned MBTL anime canvas quads (BG behind fighters, FG on top of screen)
        GameObject bgQuadGo;
        MeshRenderer bgQuadMr;
        Material bgQuadMat;
        GameObject fgQuadGo;
        MeshRenderer fgQuadMr;
        Material fgQuadMat;
        Mesh quadMesh;

        VfxPlayer.Effect knifeFx;
        Vector3 knifeLocalPos;
        Vector3 knifeDeflectVel;
        bool knifeSpawned;
        bool knifeDeflected;

        int lastCutId = -1;
        bool cueStanceFired;
        bool cueOpenerFired;
        bool cueThrowFired;
        bool cueEyesFired;
        bool cueInterceptFired;
        bool cueSpeedlinesFired;
        bool cueDashLaunchFired;
        bool cueStormStartFired;
        bool cueCrimsonWebFired;
        bool cueFirstShatterFired;
        bool cueSnapBlackFired;
        bool cueCrimsonFloodFired;
        bool cueWhiteFlashFired;
        bool cueLandDustFired;
        float blitzGhostTimer;
        float stormSlashTimer;
        int stormSlashIdx;

        public bool IsOpenerRigVisible => openerRig != null && openerRig.Root != null && openerRig.Root.activeSelf;

        public void Reset(bool destroyImmediate)
        {
            ClearKnife(destroyImmediate);
            if (destroyImmediate)
            {
                openerRig?.DestroyRig();
                openerRig = null;
                DestroyCanvas(immediate: true);
            }
            else
            {
                openerRig?.SetAlpha(0f);
                HideCanvas();
            }

            lastCutId = -1;
            cueStanceFired = false;
            cueOpenerFired = false;
            cueThrowFired = false;
            cueEyesFired = false;
            cueInterceptFired = false;
            cueSpeedlinesFired = false;
            cueDashLaunchFired = false;
            cueStormStartFired = false;
            cueCrimsonWebFired = false;
            cueFirstShatterFired = false;
            cueSnapBlackFired = false;
            cueCrimsonFloodFired = false;
            cueWhiteFlashFired = false;
            cueLandDustFired = false;
            blitzGhostTimer = 0f;
            stormSlashTimer = 0f;
            stormSlashIdx = 0;
        }

        public void SyncExtraVfxClocks(float scale)
        {
            if (knifeFx != null && knifeFx.IsAlive)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.TimeScale = scale;
            }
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
                EnsureCanvas();
                EnsureOpenerRig(owner);
                dir.GlassesOffActive = false;
                dir.AllowMorphGlassesProp = false;
                dir.Arena.SetBackdropVisible(true);
                dir.DecoyActor?.SetAlpha(0f);
                dir.SecondaryEnemyActor?.SetAlpha(0f);
                dir.TohnoActor?.ResetPoseBlend();
                dir.EnemyActor?.ResetPoseBlend();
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
            EnsureCanvas();
            EnsureOpenerRig(owner);

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            dir.DecoyActor?.SetAlpha(0f);
            dir.SecondaryEnemyActor?.SetAlpha(0f);

            // Continuous elapsed clock across Intro (0..12.20 s) -> OutroWin (12.20..12.65 s)
            float t = trial.Phase == TohnoQtePhase.OutroWin
                ? TohnoQteTrial.PureMovieDuration + trial.PhaseElapsed
                : trial.PhaseElapsed;

            var fc = new TohnoQteFrameCamera
            {
                Position = dir.Stage(new Vector3(4.15f, 1.24f, 0f)),
                LookTarget = dir.Stage(new Vector3(0f, 1.12f, 0f)),
                Fov = 43f,
                RollDeg = 0f,
                SmoothRate = dir.IsPaused ? 0f : 12f,
                SnapImmediate = phaseChanged,
                MoonYawDeg = 0f,
                MoonPitchDeg = 9.0f,
                MoonScale = 1.04f,
                MoonDim = 1.0f,
                VfxTimeScale = inHitStop ? 0.04f : 1.0f,
            };

            int bgMode = 0;
            int fgMode = 0;
            float bgTime = t;
            float bgProg = 0f;
            float bgAlpha = 0f;
            float fgTime = t;
            float fgProg = 0f;
            float fgAlpha = 0f;
            bool mindscapeVisible = true;
            int cutId;

            if (t < TAct1OpenerCut)
            {
                // Act 1A (0.00..0.30 s): Stand-off under Blood Moon + Nanaya G stance KOF flash
                cutId = 0;
                dir.GlassesOffActive = false;
                dir.AllowMorphGlassesProp = false;
                openerRig?.SetAlpha(0f);
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                tohno?.SampleChoreoPose("stand", t * 0.85f, new Vector3(0f, 0f, -2.15f), new Vector3(0f, 0f, 2.15f), wrapLoop: true, sealsRemoved: false, blendSec: 0f);
                nanaya?.SampleChoreoPose("stand", t * 0.90f, new Vector3(0f, 0f, 2.15f), new Vector3(0f, 0f, -2.15f), wrapLoop: true, blendSec: 0f);

                if (t >= 0.08f && !cueStanceFired)
                {
                    cueStanceFired = true;
                    var stanceFx = dir.SpawnFx(owner, unit, MdxStanceFlash, 0.85f, new Vector3(0.20f, 0.88f, 2.15f), FaceLeft, 1.0f);
                    if (stanceFx != null) stanceFx.Scale = 0.22f;
                    dir.PlayVoice2D(SfxStanceVoice, 0.96f);
                    dir.PlaySfx2D(SfxStanceFlash, 0.90f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.15f), NanayaViolet, 1.35f);
                }

                float u = Mathf.Clamp01(t / TAct1OpenerCut);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.25f, 1.26f, 0.05f), new Vector3(3.95f, 1.24f, 0.25f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.12f, 0.10f));
                fc.Fov = Mathf.Lerp(44f, 41f, u);
                fc.MoonPitchDeg = 9.2f;
            }
            else if (t < TAct2ThrowCut)
            {
                // Act 1B (0.30..0.90 s): PureNanaya G Cut 0 — exact nanaya shiki.mdx SEQ[0] backstep-spin-raise
                cutId = 1;
                float lt = t - TAct1OpenerCut;
                float u = Mathf.Clamp01(lt / (TAct2ThrowCut - TAct1OpenerCut));

                dir.GlassesOffActive = false;
                tohno?.SetAlpha(1f);
                tohno?.SampleChoreoPose("spell_channel_four", 0.20f + lt * 0.14f, new Vector3(0f, 0f, -2.15f), new Vector3(0f, 0f, 2.15f), sealsRemoved: false, blendSec: 0.08f);

                // Hide qiye1.fbx and render authentic nanaya shiki.mdx opener rig (exact WC3 QY_G2 timing!)
                nanaya?.SetAlpha(0f);
                if (openerRig != null && openerRig.Root != null)
                {
                    openerRig.Root.transform.SetPositionAndRotation(dir.Stage(new Vector3(0f, 0f, 2.15f)), FaceLeft);
                    float clamped = Mathf.Min(lt, 0.52f);
                    float sampleT = clamped <= 0.02f ? clamped : 0.02f + (clamped - 0.02f) * 0.50f;
                    openerRig.Sample(sampleT);
                    openerRig.SetAlpha(1f);
                }

                if (!cueOpenerFired)
                {
                    cueOpenerFired = true;
                    dir.PlayVoice2D(SfxOpenerVoice, 0.98f);
                    dir.TriggerFlash(FlashRed75, FlashRedClear, 0.55f, MaskDiagonalSlash);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.15f), CrimsonDanger, 1.45f);
                }

                // Front-3/4 Cut-0 hero angle (+X side faces Nanaya's chest & raised knife cleanly under the Blood Moon!)
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(1.55f, 1.42f, 0.15f), new Vector3(1.25f, 1.36f, 0.55f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.34f, 2.12f), new Vector3(0f, 1.30f, 2.12f), u));
                fc.Fov = Mathf.Lerp(46f, 42f, u);
                fc.RollDeg = Mathf.Lerp(5.5f, 0f, u);
                fc.MoonYawDeg = 14f;
                fc.MoonPitchDeg = 8.0f;
                fc.MoonScale = 1.10f;
            }
            else if (t < TAct3Intercept)
            {
                // Act 2 (0.90..1.75 s): PureNanaya G Cut 1 knife throw -> slow-mo tracking as Tohno removes glasses!
                float lt = t - TAct2ThrowCut;
                bool inTrack = t >= TAct2TrackCut;
                cutId = inTrack ? 3 : 2;

                // Fade opener ghost out smoothly while qiye1.fbx whips spell_slam_three throw!
                if (openerRig != null)
                {
                    float ghostA = Mathf.Clamp01(1f - lt / 0.36f);
                    openerRig.SetAlpha(ghostA);
                }

                nanaya?.SetAlpha(1f);
                float throwClipT = inTrack
                    ? 0.34f + (t - TAct2TrackCut) * 0.28f
                    : Mathf.Lerp(0.06f, 0.34f, Mathf.Clamp01(lt / (TAct2TrackCut - TAct2ThrowCut)));
                nanaya?.SampleChoreoPose("spell_slam_three", throwClipT, new Vector3(0f, 0f, 2.05f), new Vector3(0f, 0f, -2.15f), blendSec: 0f);

                // Launch live spinning shiki knive.mdx + magenta PureNanaya throw slash!
                if (t >= TAct2KnifeLaunch && !cueThrowFired)
                {
                    cueThrowFired = true;
                    Quaternion slashRot = Quaternion.Euler(0f, 0f, 180f) * FaceLeft;
                    var slash = dir.SpawnFx(owner, unit, MdxThrowSlash, 0.52f, new Vector3(0f, 1.15f, 1.90f), slashRot, 1.0f, SlashMagenta);
                    if (slash != null) slash.Scale = 1.65f;
                    dir.PlaySfx2D(SfxKnifeThrow, 0.96f);
                    SpawnKnife(new Vector3(0f, 1.18f, 1.68f));
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.00f), NanayaViolet, 1.25f);
                }

                // Drive spinning knife straight toward Tohno's chest (decelerating into crisp slow-mo right before intercept)
                if (knifeSpawned && !knifeDeflected)
                {
                    float flightU = Mathf.Clamp01((t - TAct2KnifeLaunch) / (TAct3Intercept - TAct2KnifeLaunch));
                    float easedU = 1f - Mathf.Pow(1f - flightU, 1.55f);
                    knifeLocalPos = new Vector3(0f, Mathf.Lerp(1.22f, 1.18f, easedU), Mathf.Lerp(1.68f, -1.26f, easedU));
                    UpdateKnifeTransform(FaceLeft, t * 720f);
                }

                // Tohno lifts off his glasses as the knife approaches (morph 0.64 -> 0.98 s with Geoset_5 glasses prop!)
                bool eyesFlash = t >= 1.44f;
                dir.GlassesOffActive = eyesFlash;
                dir.AllowMorphGlassesProp = true;
                float morphU = Mathf.Clamp01((t - TAct2ThrowCut) / (TAct3Intercept - TAct2ThrowCut));
                if (morphU < 0.78f)
                {
                    float morphT = Mathf.Lerp(0.62f, 1.00f, morphU / 0.78f);
                    tohno?.SampleChoreoPose("morph", morphT, new Vector3(0f, 0f, -2.15f), new Vector3(0f, 0f, 2.05f),
                        sealsRemoved: eyesFlash, allowMorphProp: true, blendSec: 0.08f);
                }
                else
                {
                    // Ready upright parry windup using audited attack_alternate (zero back-turn occlusion!)
                    float windU = (morphU - 0.78f) / 0.22f;
                    dir.AllowMorphGlassesProp = false;
                    tohno?.SampleChoreoPose("attack_alternate", Mathf.Lerp(0.06f, 0.24f, windU), new Vector3(0f, 0f, -2.15f), new Vector3(0f, 0f, 2.05f),
                        sealsRemoved: true, blendSec: 0.06f);
                }

                if (eyesFlash && !cueEyesFired)
                {
                    cueEyesFired = true;
                    // Crisp subtle cyan razor eye-gleam right beside Tohno's face (NO floating cartoon eyeball!)
                    Vector3 headLocal = tohno != null ? tohno.VisualHeadWorld - TohnoQteArenaView.StageOrigin : new Vector3(0f, 1.56f, -2.15f);
                    dir.SpawnFx(owner, unit, MdxRazorFlash, 0.18f, headLocal + new Vector3(0.06f, 0.01f, 0.14f), FaceRight, 0.26f, TohnoCyan);
                    dir.PlaySfx2D(SfxFlash, 0.84f);
                }

                if (!inTrack)
                {
                    // Cut 2: behind Nanaya looking past his throw toward Tohno (PureNanaya G Cut 1 homage!)
                    float u1 = Mathf.Clamp01(lt / (TAct2TrackCut - TAct2ThrowCut));
                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(2.20f, 1.38f, 3.25f), new Vector3(2.55f, 1.30f, 2.75f), u1));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.15f, -0.45f));
                    fc.Fov = 43f;
                    fc.RollDeg = -3.0f;
                    fc.MoonYawDeg = -10f;
                }
                else
                {
                    // Cut 3: low wide two-shot tracking the spinning blade into slow-mo before Tohno's intercept!
                    float u2 = Mathf.Clamp01((t - TAct2TrackCut) / (TAct3Intercept - TAct2TrackCut));
                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.85f, 1.18f, 0.35f), new Vector3(3.25f, 1.16f, -1.05f), u2));
                    fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.18f, 0.05f), new Vector3(0f, 1.22f, -1.45f), u2));
                    fc.Fov = Mathf.Lerp(43f, 36.5f, u2);
                    fc.RollDeg = Mathf.Lerp(0f, -3.5f, u2);
                    fc.VfxTimeScale = inHitStop ? 0.04f : 0.36f;
                    fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                }
            }
            else if (t < TAct4Speedlines)
            {
                // Act 3 (1.75..2.55 s): THE INTERCEPT! Tohno slices/catches Nanaya's knife mid-air!
                cutId = 4;
                float lt = t - TAct3Intercept;
                float u = Mathf.Clamp01(lt / (TAct4Speedlines - TAct3Intercept));

                openerRig?.SetAlpha(0f);
                dir.GlassesOffActive = true;
                dir.AllowMorphGlassesProp = false;

                if (!cueInterceptFired)
                {
                    cueInterceptFired = true;
                    dir.HitStopRemaining = 0.085f;
                    dir.TriggerCrashZoom(-5.0f, 0.22f);
                    knifeDeflected = true;
                    knifeDeflectVel = new Vector3(-0.6f, 7.4f, 4.6f);

                    // Millimeter-accurate blade-tip intercept spark (NO fuzzy white smoke blob!)
                    Vector3 clashPt = new Vector3(0f, 1.12f, -1.28f);
                    dir.SpawnFx(owner, unit, MdxRazorFlash, 0.14f, clashPt, Quaternion.Euler(0f, 0f, -24f), 0.34f, TohnoCyan);
                    dir.SpawnFx(owner, unit, MdxDeathLineCyan, 0.34f, clashPt, Quaternion.Euler(0f, 0f, -28f), 1.35f);
                    SpawnTohnoCrescent(dir, dir.Stage(clashPt + new Vector3(0f, 0.02f, 0.05f)), 0f, -14f, 1.25f);

                    dir.PlaySfx2D(SfxClaHit2, 1.00f);
                    dir.PlaySfx2D(SfxBladeCut, 0.94f);
                    dir.PlaySfx2D(SfxDeathLine, 0.88f);
                    dir.TriggerFlash(new Color(0.75f, 0.97f, 1.00f, 0.38f), new Color(0.24f, 0.90f, 1.00f, 0f), 0.15f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.45f), TohnoCyan, 1.40f);
                    FollowCamera.Shake(2.40f, 0.16f);
                }

                // Animate deflected knife spinning high into the air
                if (knifeSpawned && knifeDeflected && rawDt > 0f && !inHitStop)
                {
                    knifeLocalPos += knifeDeflectVel * rawDt;
                    knifeDeflectVel.y -= 12.5f * rawDt;
                    UpdateKnifeTransform(FaceRight, t * 1400f);
                    if (knifeLocalPos.y > 5.5f || knifeLocalPos.y < -0.5f)
                        ClearKnife(destroyImmediate: false);
                }

                // Audited attack_alternate (0.24 -> 0.72 s): upright front-facing blade parry/intercept with zero body occlusion!
                float lungeU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(lt / 0.22f));
                float tz = Mathf.Lerp(-2.15f, -1.78f, lungeU);
                float clipT = lt < 0.16f
                    ? Mathf.Lerp(0.24f, 0.48f, lt / 0.16f)
                    : Mathf.Lerp(0.48f, 0.84f, Mathf.Clamp01((lt - 0.16f) / 0.60f));
                tohno?.SampleChoreoPose("attack_alternate", clipT, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 2.05f), sealsRemoved: true, blendSec: 0.04f);

                // Nanaya jolts back slightly as his ambush is effortlessly severed
                float nRecoil = Mathf.Clamp01((lt - 0.08f) / 0.45f);
                float nz = Mathf.Lerp(2.05f, 2.38f, TohnoQteDirectorView.EaseOutCubic(nRecoil));
                nanaya?.SampleChoreoPose(lt < 0.08f ? "spell_slam_three" : "stand_hit_1",
                    lt < 0.08f ? 0.46f : 0.04f + (lt - 0.08f) * 0.65f,
                    new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.08f);

                // Crisp front-3/4 angle showing Tohno's face, Mystic Eyes, extended blade, and the deflected knife clearly!
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(2.55f, 1.28f, -0.42f), new Vector3(3.15f, 1.26f, -0.15f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.22f, -1.38f), new Vector3(0f, 1.18f, -0.85f), u));
                fc.Fov = Mathf.Lerp(36.5f, 40.0f, u);
                fc.RollDeg = Mathf.Lerp(-2.8f, 0f, u);
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
            }
            else if (t < TAct5CobaltDash)
            {
                // Act 4 (2.55..3.70 s): MBTL 0:09 — Tight side-profile close-up against bright WHITE ANIME SPEEDLINES!
                cutId = 5;
                float lt = t - TAct4Speedlines;
                float u = Mathf.Clamp01(lt / (TAct5CobaltDash - TAct4Speedlines));

                ClearKnife(destroyImmediate: true);
                openerRig?.SetAlpha(0f);
                mindscapeVisible = false;
                bgMode = 1;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;

                dir.GlassesOffActive = true;
                dir.AllowMorphGlassesProp = false;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(0f); // Pure solo hero portrait cut-in!

                if (!cueSpeedlinesFired)
                {
                    cueSpeedlinesFired = true;
                    dir.TrimActiveFx(0f);
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.PlayVoice2D(SfxG2VoiceThisIs, 1.00f);
                    dir.PlaySfx2D(SfxLaunchWhoosh, 0.72f);
                }

                // Exact audited spell_slam (1.32 -> 1.46 s): upright razor side-profile head looking RIGHT + right arm pulled horizontally back gripping knife!
                float poseT = Mathf.Lerp(1.32f, 1.46f, TohnoQteDirectorView.EaseOutCubic(u));
                Vector3 heroPos = new Vector3(0f, 0f, -2.0f);
                tohno?.SampleChoreoPose("spell_slam", poseT, heroPos, new Vector3(0f, 0f, 2.0f), sealsRemoved: true, blendSec: 0f);

                // Tight MBTL 0:09 anime bust close-up: crisp lit profile face + horizontal knife behind shoulder cleanly inside frame!
                Vector3 headRef = tohno != null ? tohno.VisualHeadWorld - TohnoQteArenaView.StageOrigin : new Vector3(0f, 1.50f, -1.95f);
                float riseY = Mathf.Lerp(-0.18f, 0f, TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(u / 0.34f)));
                fc.Position = dir.Stage(Vector3.Lerp(
                    new Vector3(1.52f, headRef.y - 0.08f + riseY, headRef.z + 0.16f),
                    new Vector3(1.42f, headRef.y - 0.06f, headRef.z + 0.24f),
                    u));
                fc.LookTarget = dir.Stage(new Vector3(0f, headRef.y - 0.14f + riseY * 0.5f, headRef.z - 0.16f));
                fc.Fov = Mathf.Lerp(33.5f, 29.5f, u);
                fc.RollDeg = Mathf.Lerp(-1.5f, 0f, u);
                fc.MoonDim = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 14f;
            }
            else if (t < TAct6SlashStorm)
            {
                // Act 5 (3.70..5.20 s): MBTL 0:10 — Deep Cobalt-Blue Radial Lunar Vortex + High-Speed Afterimage Blitz Dash!
                cutId = 6;
                float lt = t - TAct5CobaltDash;
                float u = Mathf.Clamp01(lt / (TAct6SlashStorm - TAct5CobaltDash));

                mindscapeVisible = false;
                bgMode = 2;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                float dashU = t < TAct5DashLaunch
                    ? 0f
                    : Mathf.Clamp01((t - TAct5DashLaunch) / (TAct6SlashStorm - TAct5DashLaunch));
                float dashEase = Mathf.Pow(dashU, 1.25f);
                float tz = Mathf.Lerp(-2.85f, 1.38f, dashEase);
                // Matches MBTL Row 1 Col 4-5 -> Row 2 Col 0: rises slightly into an accelerating aerial lunge right before impact!
                float ty = dashU > 0.52f ? Mathf.SmoothStep(0f, 0.42f, (dashU - 0.52f) / 0.48f) : 0f;
                float nz = 1.85f;

                if (t < TAct5DashLaunch)
                {
                    float coilU = Mathf.Clamp01(lt / (TAct5DashLaunch - TAct5CobaltDash));
                    tohno?.SampleChoreoPose("attack", Mathf.Lerp(0.56f, 0.78f, coilU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: true, blendSec: 0f);
                }
                else
                {
                    if (!cueDashLaunchFired)
                    {
                        cueDashLaunchFired = true;
                        dir.PlaySfx2D(SfxDash, 0.96f);
                        dir.PlaySfx2D(SfxQuickWhoosh, 0.90f);
                        blitzGhostTimer = 0f;
                    }
                    // Full diving sprint lean across the cobalt arena (audited spell_one_alternate 1.62 -> 1.88 s!)
                    float sprintClipT = Mathf.Lerp(1.62f, 1.88f, dashU);
                    tohno?.SampleChoreoPose("spell_one_alternate", sprintClipT, new Vector3(0f, ty, tz), new Vector3(0f, 0f, nz), sealsRemoved: true, blendSec: 0.04f);

                    if (rawDt > 0f && !inHitStop)
                    {
                        blitzGhostTimer -= rawDt;
                        if (blitzGhostTimer <= 0f)
                        {
                            blitzGhostTimer = 0.045f;
                            dir.SpawnGhost(owner, entryIndex, tohno, BlitzGhostTint, BlitzGhostGlow, 0.68f, 0.34f);
                        }
                    }
                }

                // Nanaya stunned/hunched off-guard in front of the cobalt lunar aura (matching MBTL Row 1!)
                nanaya?.SampleChoreoPose("stand_hit_2", 0.14f + u * 0.10f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);

                // Crisp 2D fighting-game broadside framing matching MBTL 0:10
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(5.35f, 1.24f, -0.45f), new Vector3(4.55f, 1.18f, 0.45f), dashEase * 0.55f));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.08f, -0.40f), new Vector3(0f, 1.08f, 0.35f), dashEase * 0.55f));
                fc.Fov = Mathf.Lerp(43f, 38.5f, dashEase);
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 14f;
            }
            else if (t < TAct7CrimsonWeb)
            {
                // Act 6 (5.20..6.65 s): MBTL 0:11.5–0:12.8 — Blinding 17-Slash White-Cyan Storm -> Pass-Through Reveal!
                cutId = 7;
                float lt = t - TAct6SlashStorm;
                float u = Mathf.Clamp01(lt / (TAct7CrimsonWeb - TAct6SlashStorm));

                mindscapeVisible = false;
                bgMode = 3;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;

                fgMode = 3;
                fgTime = lt;
                fgProg = u;
                fgAlpha = 1f;

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                if (!cueStormStartFired)
                {
                    cueStormStartFired = true;
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.PlaySfx2D(SfxFlash, 0.96f);
                    dir.PlaySfx2D(SfxG2Slash, 0.98f);
                    FollowCamera.Shake(2.40f, 0.40f);
                    stormSlashTimer = 0.06f;
                    stormSlashIdx = 0;
                }

                // Rapid 17-piece staccato slash audio + subtle micro-shake during peak barrage (u in 0.14..0.68)
                if (u >= 0.12f && u <= 0.68f && rawDt > 0f)
                {
                    stormSlashTimer -= rawDt;
                    if (stormSlashTimer <= 0f)
                    {
                        stormSlashTimer = 0.072f;
                        dir.PlaySfx2D(RapidSlashSfx[stormSlashIdx % RapidSlashSfx.Length], 0.88f);
                        stormSlashIdx++;
                        FollowCamera.Shake(1.65f, 0.08f);
                    }
                }

                // Fighters have already crossed! Nanaya frozen on LEFT (z = -1.45), Tohno in badass low pass-through dash-crouch on RIGHT (audited spell_two_alternate 0.46 s!)
                Vector3 nanayaPos = new Vector3(0f, 0f, -1.45f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.85f);
                nanaya?.SampleChoreoPose("stand_hit_2", 0.18f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0f);

                fc.Position = dir.Stage(new Vector3(4.85f, 1.12f, 0.20f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.00f, 0.20f));
                fc.Fov = 42.5f;
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
            }
            else if (t < TAct8Resolve)
            {
                // Act 7 (6.65..9.85 s): MBTL 0:12.8–0:16.2 — Crimson Web -> 17-Piece Shatter -> Snap-Black -> Crimson Silhouettes -> White Flash!
                dir.GlassesOffActive = true;
                Vector3 nanayaPos = new Vector3(0f, 0f, -1.45f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.85f);

                if (t < TAct7FirstShatter)
                {
                    // 7A (6.65..7.45 s): Pitch black + razor-thin crimson Death-Line web
                    cutId = 8;
                    float lt = t - TAct7CrimsonWeb;
                    float u = Mathf.Clamp01(lt / (TAct7FirstShatter - TAct7CrimsonWeb));

                    mindscapeVisible = false;
                    bgMode = 4;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    fgMode = 4;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 0.65f;

                    if (!cueCrimsonWebFired)
                    {
                        cueCrimsonWebFired = true;
                        dir.PlayVoice2D(SfxG2VoiceKills, 1.00f);
                        dir.PlaySfx2D(SfxDeathLine, 0.85f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("stand_hit_2", 0.20f + u * 0.04f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0.06f);
                    tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0.06f);

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.85f, 1.12f, 0.20f), new Vector3(4.45f, 1.10f, 0.20f), u));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.00f, 0.20f));
                    fc.Fov = Mathf.Lerp(42.5f, 40.5f, u);
                    fc.MoonDim = 0f;
                    fc.SmoothRate = dir.IsPaused ? 0f : 8f;
                }
                else if (t < TAct7SnapBlack)
                {
                    // 7B (7.45..8.20 s): FIRST SHATTER — Black polygonal shards exploding apart on VIVID CRIMSON RED (ZERO white chest blob!)
                    cutId = 9;
                    float lt = t - TAct7FirstShatter;
                    float u = Mathf.Clamp01(lt / (TAct7SnapBlack - TAct7FirstShatter));

                    mindscapeVisible = false;
                    bgMode = 5;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    fgMode = 5;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 1f;

                    if (!cueFirstShatterFired)
                    {
                        cueFirstShatterFired = true;
                        dir.PlaySfx2D(SfxG2Shatter, 1.00f);
                        dir.PlaySfx2D(SfxG2Flash, 0.92f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.90f);
                        dir.TriggerCrashZoom(-4.5f, 0.22f);
                        FollowCamera.Shake(3.60f, 0.34f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("death", Mathf.Lerp(0.05f, 0.22f, u), nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0.04f);
                    tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0.04f);

                    fc.Position = dir.Stage(new Vector3(4.55f, 1.12f, 0.20f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.02f, 0.20f));
                    fc.Fov = 41.5f;
                    fc.MoonDim = 0f;
                }
                else if (t < TAct7CrimsonFlood)
                {
                    // 7C (8.20..8.68 s): Brief snap-black silence beat with dimming crimson Death-Lines!
                    cutId = 10;
                    float lt = t - TAct7SnapBlack;
                    float u = Mathf.Clamp01(lt / (TAct7CrimsonFlood - TAct7SnapBlack));

                    mindscapeVisible = false;
                    bgMode = 4;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    fgMode = 0;

                    if (!cueSnapBlackFired)
                    {
                        cueSnapBlackFired = true;
                        dir.TrimActiveFx(0.08f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("death", 0.22f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0f);

                    fc.Position = dir.Stage(new Vector3(4.65f, 1.12f, 0.20f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.02f, 0.20f));
                    fc.Fov = 42f;
                    fc.MoonDim = 0f;
                }
                else if (t < TAct7WhiteFlash)
                {
                    // 7D (8.68..9.48 s): Deep blood-crimson flood + dark anime silhouettes dissolving into crimson!
                    cutId = 11;
                    float lt = t - TAct7CrimsonFlood;
                    float u = Mathf.Clamp01(lt / (TAct7WhiteFlash - TAct7CrimsonFlood));

                    mindscapeVisible = false;
                    bgMode = 6;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    fgMode = 6;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 1f;

                    if (!cueCrimsonFloodFired)
                    {
                        cueCrimsonFloodFired = true;
                        dir.TrimActiveFx(0f);
                        dir.PlaySfx2D(SfxHeavyGraze, 0.88f);
                        FollowCamera.Shake(2.20f, 0.22f);
                    }

                    // Crisp dark crimson-black silhouettes matching MBTL Row 5 Cols 0–4!
                    tohno?.SetAlpha(0.98f, DarkSilhouetteTint);
                    nanaya?.SetAlpha(0.98f, DarkSilhouetteTint);
                    nanaya?.SampleChoreoPose("death", Mathf.Lerp(0.22f, 0.30f, u), nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0f);

                    fc.Position = dir.Stage(new Vector3(4.65f, 1.12f, 0.20f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.02f, 0.20f));
                    fc.Fov = 42f;
                    fc.MoonDim = 0f;
                }
                else
                {
                    // 7E (9.48..9.85 s): Rose-pink -> blinding pure WHITE flash, restoring Blood Moon Mindscape behind!
                    cutId = 12;
                    float lt = t - TAct7WhiteFlash;
                    float u = Mathf.Clamp01(lt / (TAct8Resolve - TAct7WhiteFlash));

                    mindscapeVisible = true;
                    bgMode = 0;
                    fgMode = 7;
                    fgTime = lt;
                    fgProg = u * 0.45f; // Rises from rose-pink to peak pure white right at 9.85 s!
                    fgAlpha = 1f;

                    if (!cueWhiteFlashFired)
                    {
                        cueWhiteFlashFired = true;
                        dir.PlaySfx2D(SfxFlash, 0.90f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("death", 0.30f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    tohno?.SampleChoreoPose("spell_two_alternate", 0.46f, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0f);

                    fc.Position = dir.Stage(new Vector3(4.55f, 1.18f, 0.20f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.06f, 0.20f));
                    fc.Fov = 42f;
                    fc.MoonPitchDeg = 9.5f;
                    fc.MoonScale = 1.08f;
                }
            }
            else
            {
                // Act 8 (9.85..12.65 s): MBTL 0:16.2–0:19.0 — White dissolves -> Nanaya collapses -> Tohno rises tall!
                cutId = 13;
                float lt = t - TAct8Resolve;
                float u = Mathf.Clamp01(lt / (TohnoQteTrial.PureMovieDuration - TAct8Resolve));

                mindscapeVisible = true;
                bgMode = 0;
                if (lt < 0.62f)
                {
                    fgMode = 7;
                    fgTime = lt;
                    fgProg = Mathf.Lerp(0.45f, 1.00f, lt / 0.62f);
                    fgAlpha = 1f;
                }
                else
                {
                    fgMode = 0;
                }

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                Vector3 nanayaPos = new Vector3(0f, 0f, -1.45f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.85f);

                // Nanaya drops to his hands and knees cleanly (NO glowing pink neon ring!)
                float collapseT = Mathf.Lerp(0.30f, 1.05f, TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(lt / 0.78f)));
                nanaya?.SampleChoreoPose("death", collapseT, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0.06f);

                if (lt >= 0.42f && !cueLandDustFired)
                {
                    cueLandDustFired = true;
                    dir.PlaySfx2D(SfxImpactZq, 0.84f);
                    FollowCamera.Shake(1.05f, 0.12f);
                }

                // Tohno smoothly rises from low crouch into cool upright spell_alternate holding his knife reversed down by his hip!
                if (lt < 0.55f)
                {
                    tohno?.SampleChoreoPose("spell_two_alternate", Mathf.Lerp(0.46f, 0.78f, lt / 0.55f), tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0.10f);
                }
                else
                {
                    float standT = Mathf.Lerp(0.55f, 1.12f, Mathf.Clamp01((lt - 0.55f) / 1.45f));
                    tohno?.SampleChoreoPose("spell_alternate", standT, tohnoPos, new Vector3(0f, 0f, 4.5f), sealsRemoved: true, blendSec: 0.24f);
                }

                // Slow majestic dolly-out framing collapsed Nanaya (left) and standing Tohno (right) under the Blood Moon
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.55f, 1.18f, 0.20f), new Vector3(5.20f, 1.34f, 0.28f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.06f, 0.20f), new Vector3(0f, 1.10f, 0.25f), u));
                fc.Fov = Mathf.Lerp(42f, 45.5f, u);
                fc.RollDeg = 0f;
                fc.MoonPitchDeg = 9.5f;
                fc.MoonScale = 1.10f;
                fc.SmoothRate = dir.IsPaused ? 0f : 6f;
            }

            bool hardCut = phaseChanged || cutId != lastCutId;
            lastCutId = cutId;
            fc.SnapImmediate = hardCut;

            dir.Arena.SetBackdropVisible(mindscapeVisible);
            UpdateCanvasQuads(fc.Position, fc.LookTarget, fc.Fov, fc.RollDeg,
                bgMode, bgTime, bgProg, bgAlpha,
                fgMode, fgTime, fgProg, fgAlpha);

            return fc;
        }

        public void SyncCanvasToLiveCamera(Vector3 camPos, Vector3 camLook, float fovDeg, float rollDeg)
        {
            PositionQuad(bgQuadGo, camPos, camLook, fovDeg, rollDeg, 16.5f);
            PositionQuad(fgQuadGo, camPos, camLook, fovDeg, rollDeg, 0.65f);
        }

        void EnsureOpenerRig(UnitViews owner)
        {
            if (openerRig != null || owner == null) return;
            var qiyePrefab = owner.ResolveTohnoShikiModel(1);
            if (qiyePrefab != null)
            {
                openerRig = TohnoNanayaOpenerRig.Spawn(qiyePrefab, "TohnoMovie_NanayaOpener", castShadows: false);
                openerRig?.SetAlpha(0f);
            }
        }

        void SpawnKnife(Vector3 localPos)
        {
            ClearKnife(destroyImmediate: true);
            knifeLocalPos = localPos;
            knifeFx = VfxPlayer.Play(MdxShikiKnife, TohnoQteArenaView.StageOrigin + localPos, FaceLeft);
            if (knifeFx != null)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.SetUniformScale(1.18f);
            }
            knifeSpawned = true;
            knifeDeflected = false;
        }

        void UpdateKnifeTransform(Quaternion baseRot, float spinDeg)
        {
            if (knifeFx == null || !knifeFx.IsAlive) return;
            knifeFx.SetControlPoint(0, TohnoQteArenaView.StageOrigin + knifeLocalPos, baseRot * Quaternion.Euler(spinDeg, 0f, 0f));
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

        void EnsureCanvas()
        {
            if (bgQuadGo != null && fgQuadGo != null) return;
            var shader = ViewRuntimeUtils.ResolveShader(null, "Fbt/TohnoLastArcCanvas");
            if (shader == null) return;

            if (quadMesh == null)
            {
                quadMesh = new Mesh { name = "TohnoLastArcQuad", hideFlags = HideFlags.HideAndDontSave };
                quadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
                };
                quadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                quadMesh.RecalculateNormals();
                quadMesh.RecalculateBounds();
            }

            if (bgQuadGo == null)
            {
                bgQuadMat = new Material(shader) { name = "TohnoLastArcBgMat", hideFlags = HideFlags.HideAndDontSave };
                bgQuadMat.renderQueue = 2970;
                bgQuadMat.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
                bgQuadGo = CreateCanvasGo("TohnoLastArcCanvasBG", bgQuadMat, out bgQuadMr);
            }
            if (fgQuadGo == null)
            {
                fgQuadMat = new Material(shader) { name = "TohnoLastArcFgMat", hideFlags = HideFlags.HideAndDontSave };
                fgQuadMat.renderQueue = 3060;
                fgQuadMat.SetFloat(ZTestId, (float)CompareFunction.Always);
                fgQuadGo = CreateCanvasGo("TohnoLastArcCanvasFG", fgQuadMat, out fgQuadMr);
            }
        }

        GameObject CreateCanvasGo(string name, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        void UpdateCanvasQuads(
            Vector3 camPos, Vector3 camLook, float fovDeg, float rollDeg,
            int bgMode, float bgTime, float bgProg, float bgAlpha,
            int fgMode, float fgTime, float fgProg, float fgAlpha)
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (16f / 9f);
            bool showBg = bgMode > 0 && bgAlpha > 0.002f;
            if (bgQuadGo != null)
            {
                if (bgQuadGo.activeSelf != showBg) bgQuadGo.SetActive(showBg);
                if (showBg && bgQuadMat != null)
                {
                    bgQuadMat.SetFloat(ModeId, bgMode);
                    bgQuadMat.SetVector(ParamsId, new Vector4(bgTime, bgProg, bgAlpha, 0f));
                    bgQuadMat.SetColor(ColorAId, TohnoCyan);
                    bgQuadMat.SetColor(ColorBId, CrimsonDanger);
                    bgQuadMat.SetFloat(AspectId, aspect);
                    PositionQuad(bgQuadGo, camPos, camLook, fovDeg, rollDeg, 16.5f);
                }
            }

            bool showFg = fgMode > 0 && fgAlpha > 0.002f;
            if (fgQuadGo != null)
            {
                if (fgQuadGo.activeSelf != showFg) fgQuadGo.SetActive(showFg);
                if (showFg && fgQuadMat != null)
                {
                    fgQuadMat.SetFloat(ModeId, fgMode);
                    fgQuadMat.SetVector(ParamsId, new Vector4(fgTime, fgProg, fgAlpha, 1f));
                    fgQuadMat.SetColor(ColorAId, TohnoCyan);
                    fgQuadMat.SetColor(ColorBId, CrimsonDanger);
                    fgQuadMat.SetFloat(AspectId, aspect);
                    PositionQuad(fgQuadGo, camPos, camLook, fovDeg, rollDeg, 0.65f);
                }
            }
        }

        static void PositionQuad(GameObject go, Vector3 camPos, Vector3 camLook, float fovDeg, float rollDeg, float distance)
        {
            if (go == null || !go.activeSelf) return;
            Vector3 fwd = camLook - camPos;
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
            else fwd.Normalize();

            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.AngleAxis(rollDeg, Vector3.forward);
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (16f / 9f);
            float h = 2f * distance * Mathf.Tan(Mathf.Clamp(fovDeg, 15f, 110f) * 0.5f * Mathf.Deg2Rad) * 1.06f;
            float w = h * aspect;

            go.transform.SetPositionAndRotation(camPos + fwd * distance, rot);
            go.transform.localScale = new Vector3(w, h, 1f);
        }

        void HideCanvas()
        {
            if (bgQuadGo != null && bgQuadGo.activeSelf) bgQuadGo.SetActive(false);
            if (fgQuadGo != null && fgQuadGo.activeSelf) fgQuadGo.SetActive(false);
        }

        void DestroyCanvas(bool immediate)
        {
            if (bgQuadGo != null) { DestroyQteObj(bgQuadGo, immediate); bgQuadGo = null; bgQuadMr = null; }
            if (fgQuadGo != null) { DestroyQteObj(fgQuadGo, immediate); fgQuadGo = null; fgQuadMr = null; }
            if (bgQuadMat != null) { DestroyQteObj(bgQuadMat, immediate); bgQuadMat = null; }
            if (fgQuadMat != null) { DestroyQteObj(fgQuadMat, immediate); fgQuadMat = null; }
            if (quadMesh != null) { DestroyQteObj(quadMesh, immediate); quadMesh = null; }
        }
    }
}
