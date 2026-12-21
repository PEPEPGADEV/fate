using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Pure non-QTE anime cinema movie (<see cref="TohnoQteOpponent.TohnoLastArcMovie"/>, <c>12.00 s + 0.45 s</c> outro):
    /// Base Tohno Shiki (<c>toono_shiki2.fbx</c>) vs Nanaya Shiki (<c>qiye1.fbx</c>).
    /// Locks BG/FG anime canvas quads directly via <see cref="RenderPipelineManager.beginCameraRendering"/> so camera
    /// smoothing, <see cref="FollowCamera"/> shake, and Free-Aspect viewports never lag, drift, or tear at screen edges.
    /// <list type="number">
    /// <item><b>Act 1 (0.00–0.86 s)</b>: Blood Moon stand-off → Pure Nanaya G stance flash &amp; front-3/4 Cut-0 opener (<c>nanaya shiki.mdx SEQ[0]</c>).</item>
    /// <item><b>Act 2 (0.86–1.68 s)</b>: Pure Nanaya G Cut-1 knife throw (<c>spell_slam_three</c> + <c>shiki knive.mdx</c> + magenta slash) → Nanaya shadow-blinks (<c>blackblink</c>) for his ambush while Tohno calmly removes glasses (<c>morph</c>).</item>
    /// <item><b>Act 3 (1.68–2.48 s)</b>: MBAACC Counter-Intercept (<c>oxp9PqOdFdQ</c>) — crimson-white EX-Shield blasts Nanaya back (<c>stand_hit_3</c>) as front-facing Tohno snaps his right arm vertically overhead catching the knife (<c>spell_five@0.30→0.36</c>) → instant pitch-black snap with blazing sapphire-white orb &amp; diagonal beam locked onto the blade → blinding white flash directly into <c>0:09</c>.</item>
    /// <item><b>Act 4 (2.48–3.36 s)</b>: MBTL Last Arc <c>0:09</c> (<c>YqWp1bO2N2g</c>) — white-and-slate horizontal speedlines profile bust → tight knife-behind-shoulder close-up (<c>4@0.06</c>, pitched level) on pure white with exact pupil-locked cyan Mystic Eye streak → smooth white dissolve.</item>
    /// <item><b>Act 5 (3.36–4.96 s)</b>: MBTL <c>0:10</c> — roaring logarithmic cobalt lunar vortex + plum floor; crouched launch coil (<c>4@0.04→0.10</c>) → <b>slow-motion weightless rising aerial leap</b> (<c>4@0.10→0.21</c> → <c>6@0.14→0.24</c>, upright-poised torso, knife held back behind hip, long silky curved shadow trail) toward hunched stunned Nanaya (<c>stand_hit_3</c>).</item>
    /// <item><b>Act 6 (4.96–5.96 s)</b>: MBTL <c>0:11.5–0:12.8</c> — needle-sharp strobing 17-slash white-cyan barrage → electric royal-blue lattice as Tohno skids forward into grounded low crouch (<c>spell_four@0.70</c>) on the right and hunched Nanaya (<c>stand_hit_3</c>) jolts back on the left.</item>
    /// <item><b>Act 7 (5.96–9.46 s)</b>: MBTL <c>0:12.8–0:16.4</c> — humming crimson 17-line Death-Line web → cut-line blood rupture → crisp binary 17-line polygonal black glass shatter over blazing pure scarlet + rebound fracture → BGM-silenced extinguishing lines down to 1 line &amp; 100% pure black silence → deep blood-crimson flood with jet-black silhouettes dissolving to solid crimson → rose-pink to pure white flash.</item>
    /// <item><b>Act 8 (9.46–11.80 s → OutroWin)</b>: MBTL <c>0:16.5–0:19.0</c> — brief cobalt void beat as Nanaya collapses into billowing pale dust puffs while Tohno rises tall in front-3/4 (<c>spell_alternate</c>) → crisp dissolve back to the calm Blood Moon Mindscape.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoLastArcMovieChoreography
    {
        const string MdxStanceFlash = AbilityVisual.PureNanayaStanceMdx;
        const string MdxThrowSlash = AbilityVisual.PureNanayaThrowSlashMdx;
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxStarBurst = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string VfxWhiteDust = "particles/main/heroes/ikki/ikki_spellbook_w/ikki_spellbook_w_dust.vpcf";

        const float QuadOverscan = 1.04f;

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

        static readonly Color SlashMagenta = new Color(1.00f, 0.08f, 1.00f, 1f);
        static readonly Color FlashRed75 = new Color(1.00f, 0.00f, 0.00f, 0.72f);
        static readonly Color FlashRedClear = new Color(0.00f, 0.00f, 0.00f, 0.00f);
        static readonly Color BlitzGhostTint = new Color(0.04f, 0.06f, 0.11f, 1f);
        static readonly Color BlitzGhostGlow = new Color(0.05f, 0.12f, 0.24f, 1f);
        static readonly Color PureBlackSilhouette = new Color(0.00f, 0.00f, 0.00f, 1f);
        static readonly Color DustPaleWhite = new Color(0.86f, 0.90f, 0.96f, 1f);
        static readonly Color ShieldCrimsonWhite = new Color(1.00f, 0.36f, 0.42f, 1f);

        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int ExtraId = Shader.PropertyToID("_Extra");
        static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        static readonly int AspectId = Shader.PropertyToID("_Aspect");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        // Timeline markers inside TohnoQtePhase.Intro (total PureMovieDuration = 11.80 s)
        const float TAct1OpenerCut = 0.28f;
        const float TAct2ThrowCut = 0.86f;
        const float TAct2KnifeLaunch = 0.96f;
        const float TAct2TrackCut = 1.20f;
        const float TAct2NanayaBlink = 1.32f;

        // Act 3: MBAACC Counter-Intercept (oxp9PqOdFdQ) -> direct flash into MBTL 0:09!
        const float TAct3Catch = 1.68f;
        const float TAct3BlackOrb = 1.96f;
        const float TAct3WhiteFlash = 2.34f;

        // Act 4: MBTL 0:09 White Speedlines Close-Up (Beat A profile -> Beat B 4@0.06 knife-behind-shoulder + eye streak -> white dissolve)
        const float TAct4SpeedlinesA = 2.48f;
        const float TAct4SpeedlinesB = 2.82f;
        const float TAct4Dissolve = 3.22f;

        // Act 5: MBTL 0:10 Deep Cobalt Swirling Lunar Vortex — SLOW-MOTION LOW DIAGONAL AERIAL LEAP WITH KNIFE BACK! (1.76 s total)
        const float TAct5CobaltJump = 3.36f;
        const float TAct5JumpLaunch = 3.58f;

        // Act 6: MBTL 0:11.5–0:12.8 Blinding White-Cyan 17-Slash Storm -> Royal-Blue Lattice
        const float TAct6SlashStorm = 5.12f;

        // Act 7: MBTL 0:12.8–0:16.4 Death-Lines -> Explosive Binary 17-Line Polygonal Shatter -> Dead-Silence Extinguish -> Blood Silhouettes -> Rose-White
        const float TAct7CrimsonWeb = 6.14f;
        const float TAct7Shatter = 6.92f;
        const float TAct7Extinguish = 7.58f;
        const float TAct7BloodSilhouettes = 8.38f;
        const float TAct7RoseWhite = 9.14f;

        // Act 8: MBTL 0:16.5–0:19.0 Cobalt Collapse White Dust Beat -> Blood Moon Return & Calm Front-3/4 Stand
        const float TAct8CobaltCollapse = 9.68f;
        const float TAct8StageReturn = 10.42f;

        TohnoNanayaOpenerRig openerRig;
        readonly TohnoLastArcPoseRig poseRig = new TohnoLastArcPoseRig();

        // 2-layer URP camera-locked anime canvas quads (synced inside RenderPipelineManager.beginCameraRendering!)
        GameObject bgQuadGo;
        MeshRenderer bgQuadMr;
        Material bgQuadMat;
        GameObject fgQuadGo;
        MeshRenderer fgQuadMr;
        Material fgQuadMat;
        Mesh quadMesh;
        bool renderHookRegistered;

        VfxPlayer.Effect knifeFx;
        Vector3 knifeLocalPos;
        bool knifeSpawned;

        int lastCutId = -1;
        bool cueStanceFired;
        bool cueOpenerFired;
        bool cueThrowFired;
        bool cueNanayaBlinkFired;
        bool cueEyesFired;
        bool cueCatchFired;
        bool cueBlackOrbFired;
        bool cueWhiteTransitionFired;
        bool cueSpeedlinesFired;
        bool cueSpeedlinesBFired;
        bool cueJumpLaunchFired;
        bool cueStormStartFired;
        bool cueCrimsonWebFired;
        bool cueShatterFired;
        bool cueExtinguishFired;
        bool cueBloodSilhouettesFired;
        bool cueRoseWhiteFired;
        bool cueCollapseDustFired;
        float leapGhostTimer;
        float stormSlashTimer;
        int stormSlashIdx;

        // Cached dynamic world anchor projected per-render via cam.WorldToViewportPoint (zero shake/aspect drift!)
        bool hasDynamicFgWorldAnchor;
        Vector3 dynamicFgWorldAnchor;
        Vector4 lastFgExtra;

        public bool IsOpenerRigVisible => openerRig != null && openerRig.Root != null && openerRig.Root.activeSelf;

        public void Reset(bool destroyImmediate)
        {
            UnregisterRenderHook();
            ClearKnife(destroyImmediate);
            poseRig.Reset();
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
            cueNanayaBlinkFired = false;
            cueEyesFired = false;
            cueCatchFired = false;
            cueBlackOrbFired = false;
            cueWhiteTransitionFired = false;
            cueSpeedlinesFired = false;
            cueSpeedlinesBFired = false;
            cueJumpLaunchFired = false;
            cueStormStartFired = false;
            cueCrimsonWebFired = false;
            cueShatterFired = false;
            cueExtinguishFired = false;
            cueBloodSilhouettesFired = false;
            cueRoseWhiteFired = false;
            cueCollapseDustFired = false;
            leapGhostTimer = 0f;
            stormSlashTimer = 0f;
            stormSlashIdx = 0;
            hasDynamicFgWorldAnchor = false;
            lastFgExtra = Vector4.zero;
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
                RegisterRenderHook();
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
            RegisterRenderHook();

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            dir.DecoyActor?.SetAlpha(0f);
            dir.SecondaryEnemyActor?.SetAlpha(0f);

            // Continuous elapsed clock across Intro (0..11.80 s) -> OutroWin (11.80..12.25 s)
            float t = trial.Phase == TohnoQtePhase.OutroWin
                ? TohnoQteTrial.PureMovieDuration + trial.PhaseElapsed
                : trial.PhaseElapsed;

            var fc = new TohnoQteFrameCamera
            {
                Position = dir.Stage(new Vector3(4.15f, 1.22f, 0f)),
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
                StudioKeyBoost = 0f,
                RimSuppress = 0f,
                AmbientBoost = 0f,
                BgmDuck = 0f,
            };

            int bgMode = 0;
            int fgMode = 0;
            float bgTime = t;
            float bgProg = 0f;
            float bgAlpha = 0f;
            Vector4 bgExtra = Vector4.zero;
            float fgTime = t;
            float fgProg = 0f;
            float fgAlpha = 0f;
            Vector4 fgExtra = Vector4.zero;
            bool mindscapeVisible = true;
            hasDynamicFgWorldAnchor = false;
            int cutId;

            if (t < TAct1OpenerCut)
            {
                // Act 1A (0.00..0.28 s): Blood Moon stand-off + Pure Nanaya G counter stance KOF flash
                cutId = 0;
                dir.GlassesOffActive = false;
                dir.AllowMorphGlassesProp = false;
                openerRig?.SetAlpha(0f);
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                tohno?.SampleChoreoPose("stand", t * 0.85f, new Vector3(0f, 0f, -2.05f), new Vector3(0f, 0f, 2.05f), wrapLoop: true, sealsRemoved: false, blendSec: 0f);
                nanaya?.SampleChoreoPose("stand", t * 0.90f, new Vector3(0f, 0f, 2.05f), new Vector3(0f, 0f, -2.05f), wrapLoop: true, blendSec: 0f);

                if (t >= 0.04f && !cueStanceFired)
                {
                    cueStanceFired = true;
                    var stanceFx = dir.SpawnFx(owner, unit, MdxStanceFlash, 0.58f, new Vector3(-0.24f, 0.86f, 2.05f), FaceLeft, 1.0f);
                    if (stanceFx != null) stanceFx.Scale = 0.16f;
                    dir.PlayVoice2D(SfxStanceVoice, 0.96f);
                    dir.PlaySfx2D(SfxStanceFlash, 0.90f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.05f), NanayaViolet, 1.30f);
                }

                float u = Mathf.Clamp01(t / TAct1OpenerCut);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.20f, 1.24f, 0.05f), new Vector3(3.88f, 1.22f, 0.25f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.10f, 0.10f));
                fc.Fov = Mathf.Lerp(43.5f, 41f, u);
                fc.MoonPitchDeg = 9.2f;
            }
            else if (t < TAct2ThrowCut)
            {
                // Act 1B (0.28..0.86 s): Pure Nanaya G Cut 0 — snappy 0.58 s front-3/4 hero shot of nanaya shiki.mdx SEQ[0]
                cutId = 1;
                float lt = t - TAct1OpenerCut;
                float u = Mathf.Clamp01(lt / (TAct2ThrowCut - TAct1OpenerCut));

                dir.GlassesOffActive = false;
                tohno?.SetAlpha(1f);
                tohno?.SampleChoreoPose("stand", t * 0.85f, new Vector3(0f, 0f, -2.05f), new Vector3(0f, 0f, 2.05f), wrapLoop: true, sealsRemoved: false, blendSec: 0.08f);

                nanaya?.SetAlpha(0f);
                if (openerRig != null && openerRig.Root != null)
                {
                    openerRig.Root.transform.SetPositionAndRotation(dir.Stage(new Vector3(0f, 0f, 2.05f)), FaceLeft);
                    float clamped = Mathf.Min(lt, 0.52f);
                    float sampleT = clamped <= 0.02f ? clamped : 0.02f + (clamped - 0.02f) * 0.50f;
                    openerRig.Sample(sampleT);
                    openerRig.SetAlpha(1f);
                }

                if (!cueOpenerFired)
                {
                    cueOpenerFired = true;
                    dir.TrimActiveFx(0.04f);
                    dir.PlayVoice2D(SfxOpenerVoice, 0.98f);
                    dir.TriggerFlash(FlashRed75, FlashRedClear, 0.45f, MaskDiagonalSlash);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.05f), CrimsonDanger, 1.45f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(1.26f, 1.50f, 4.88f), new Vector3(1.04f, 1.44f, 4.46f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.44f, 2.05f), new Vector3(0f, 1.46f, 2.05f), u));
                fc.Fov = Mathf.Lerp(50f, 45.5f, u);
                fc.RollDeg = Mathf.Lerp(5.0f, 0f, u);
                fc.MoonYawDeg = 8f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.06f;
                fc.StudioKeyBoost = 0.72f;
                fc.RimSuppress = 0.58f;
                fc.AmbientBoost = 0.48f;
            }
            else if (t < TAct3Catch)
            {
                // Act 2 (0.86..1.68 s): Pure Nanaya G Cut 1 knife throw -> shadow-blink ambush while spinning knife streaks fast toward glasses-off Tohno!
                float lt = t - TAct2ThrowCut;
                bool inTrack = t >= TAct2TrackCut;
                cutId = inTrack ? 3 : 2;

                if (openerRig != null)
                {
                    float ghostA = Mathf.Clamp01(1f - lt / 0.28f);
                    openerRig.SetAlpha(ghostA);
                }

                if (!inTrack)
                {
                    nanaya?.SetAlpha(1f);
                    float throwClipT = Mathf.Lerp(0.08f, 0.46f, Mathf.Clamp01(lt / (TAct2TrackCut - TAct2ThrowCut)));
                    nanaya?.SampleChoreoPose("spell_slam_three", throwClipT, new Vector3(0f, 0f, 2.00f), new Vector3(0f, 0f, -2.00f), blendSec: 0f);
                }
                else
                {
                    if (t >= TAct2NanayaBlink && !cueNanayaBlinkFired)
                    {
                        cueNanayaBlinkFired = true;
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.44f, new Vector3(0f, 0.14f, 1.95f), FaceLeft, 1.25f);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.40f, new Vector3(0f, 0.65f, 1.95f), FaceLeft, 1.10f);
                        dir.PlaySfx2D(SfxDash, 0.90f);
                    }
                    float vanishA = t < TAct2NanayaBlink
                        ? 1f
                        : Mathf.Clamp01(1f - (t - TAct2NanayaBlink) / 0.12f);
                    nanaya?.SetAlpha(vanishA, vanishA < 0.98f ? NanayaGhostTint : (Color?)null);
                    nanaya?.SampleChoreoPose("spell_slam_three", 0.48f + (t - TAct2TrackCut) * 0.25f, new Vector3(0f, 0f, 1.95f), new Vector3(0f, 0f, -2.00f), blendSec: 0f);
                }

                if (t >= TAct2KnifeLaunch && !cueThrowFired)
                {
                    cueThrowFired = true;
                    Quaternion slashRot = Quaternion.Euler(0f, 0f, 180f) * FaceLeft;
                    var slash = dir.SpawnFx(owner, unit, MdxThrowSlash, 0.38f, new Vector3(0f, 1.15f, 1.82f), slashRot, 1.0f, SlashMagenta);
                    if (slash != null) slash.Scale = 1.48f;
                    dir.PlaySfx2D(SfxKnifeThrow, 0.96f);
                    dir.PlaySfx2D(SfxLaunchWhoosh, 0.84f);
                    SpawnKnife(new Vector3(0f, 1.26f, 1.55f));
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 1.95f), NanayaViolet, 1.25f);
                }

                // Crisp fast spinning blade flight straight into Tohno's overhead catch zone!
                if (knifeSpawned)
                {
                    float flightU = Mathf.Clamp01((t - TAct2KnifeLaunch) / (TAct3Catch - TAct2KnifeLaunch));
                    float easedU = 1f - Mathf.Pow(1f - flightU, 1.18f);
                    float ky = Mathf.Lerp(1.26f, 2.08f, Mathf.SmoothStep(0.32f, 1.0f, easedU));
                    float kz = Mathf.Lerp(1.55f, -1.90f, easedU);
                    knifeLocalPos = new Vector3(0f, ky, kz);
                    UpdateKnifeTransform(FaceLeft, t * 980f);
                }

                // Tohno lifts off his glasses calmly (morph 0.62 -> 1.02 s with Geoset_5 hand prop), then snaps cleanly into vertical catch on TAct3Catch!
                bool eyesRevealed = t >= 1.42f;
                dir.GlassesOffActive = eyesRevealed;
                dir.AllowMorphGlassesProp = !eyesRevealed;
                float morphU = Mathf.Clamp01(lt / (TAct3Catch - TAct2ThrowCut));
                tohno?.SampleChoreoPose("morph", Mathf.Lerp(0.62f, 1.02f, morphU), new Vector3(0f, 0f, -1.98f), new Vector3(0f, 0f, 2.00f),
                    sealsRemoved: eyesRevealed, allowMorphProp: true, blendSec: 0.08f);

                if (eyesRevealed && !cueEyesFired)
                {
                    cueEyesFired = true;
                    dir.PlaySfx2D(SfxFlash, 0.78f);
                }

                if (!inTrack)
                {
                    float u1 = Mathf.Clamp01(lt / (TAct2TrackCut - TAct2ThrowCut));
                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(1.88f, 1.38f, 3.68f), new Vector3(2.18f, 1.32f, 3.30f), u1));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.14f, -0.15f));
                    fc.Fov = 46f;
                    fc.RollDeg = -3.0f;
                    fc.MoonYawDeg = -8f;
                }
                else
                {
                    float u2 = Mathf.Clamp01((t - TAct2TrackCut) / (TAct3Catch - TAct2TrackCut));
                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.15f, 1.26f, -0.15f), new Vector3(3.75f, 1.28f, -1.10f), u2));
                    fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.26f, -0.25f), new Vector3(0f, 1.38f, -1.35f), u2));
                    fc.Fov = Mathf.Lerp(43f, 39.5f, u2);
                    fc.RollDeg = Mathf.Lerp(0f, -1.8f, u2);
                    fc.VfxTimeScale = inHitStop ? 0.04f : 0.65f;
                    fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                }
            }
            else if (t < TAct3BlackOrb)
            {
                // Act 3A (1.68..1.96 s): REF1 (oxp9PqOdFdQ) — EX-Shield crimson-white shockwave blasts Nanaya back as front-3/4 Tohno catches the knife straight overhead!
                cutId = 4;
                float lt = t - TAct3Catch;
                float u = Mathf.Clamp01(lt / (TAct3BlackOrb - TAct3Catch));

                openerRig?.SetAlpha(0f);
                ClearKnife(destroyImmediate: true);
                dir.GlassesOffActive = true;
                dir.AllowMorphGlassesProp = false;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                // Custom procedural MBAACC overhead catch: wide braced front-3/4 stance, left guard arm, right arm & vertical blade thrust straight UP!
                poseRig.SampleOverheadCatch(tohno, new Vector3(0f, 0f, -1.96f), u, sealsRemoved: true);

                // Nanaya materializes out of blink and gets blasted back into doubled-over recoil (stand_hit_3)!
                float nz = Mathf.Lerp(-0.92f, -0.10f, TohnoQteDirectorView.EaseOutCubic(u));
                nanaya?.SampleChoreoPose("stand_hit_3", Mathf.Lerp(0.14f, 0.38f, u), new Vector3(0f, 0f, nz), new Vector3(0f, 0f, -1.96f), blendSec: 0f);

                if (!cueCatchFired)
                {
                    cueCatchFired = true;
                    dir.HitStopRemaining = 0.06f;
                    dir.TriggerCrashZoom(-4.5f, 0.18f);

                    Vector3 handLocal = poseRig.BladeTipWorld - TohnoQteArenaView.StageOrigin;
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.30f, new Vector3(0f, 0.14f, -0.92f), FaceLeft, 1.05f);
                    var shieldStar = dir.SpawnFx(owner, unit, MdxStarBurst, 0.26f, new Vector3(0f, 1.00f, -1.42f), Quaternion.identity, 1.35f, ShieldCrimsonWhite);
                    if (shieldStar != null) shieldStar.Scale = 1.25f;
                    dir.SpawnFx(owner, unit, MdxRazorFlash, 0.20f, new Vector3(0f, 1.02f, -1.40f), Quaternion.identity, 0.58f, ShieldCrimsonWhite);
                    dir.SpawnFx(owner, unit, MdxRazorFlash, 0.22f, new Vector3(0f, 0.32f, -1.90f), Quaternion.Euler(0f, 0f, 90f), 0.50f, ShieldCrimsonWhite);
                    dir.SpawnFx(owner, unit, MdxDeathLineRed, 0.24f, new Vector3(0f, 0.96f, -1.44f), Quaternion.Euler(0f, 90f, 0f), 1.35f);
                    dir.SpawnFx(owner, unit, MdxRazorFlash, 0.18f, handLocal, Quaternion.identity, 0.36f, TohnoCyan);

                    dir.PlaySfx2D(SfxClaHit2, 1.00f);
                    dir.PlaySfx2D(SfxBladeCut, 0.96f);
                    dir.PlaySfx2D(SfxHeavySlam, 0.85f);
                    dir.TriggerFlash(new Color(1.00f, 0.24f, 0.28f, 0.36f), FlashRedClear, 0.14f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.66f), CrimsonDanger, 1.55f);
                    FollowCamera.Shake(2.20f, 0.14f);
                }

                fc.Position = dir.Stage(new Vector3(3.85f, 1.30f, -0.96f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.34f, -1.06f));
                fc.Fov = 41.5f;
                fc.RollDeg = -1.5f;
                fc.StudioKeyBoost = 0.45f;
            }
            else if (t < TAct3WhiteFlash)
            {
                // Act 3B (1.96..2.34 s): REF1 (oxp9PqOdFdQ 0:03.1-0:03.3) — PITCH-BLACK SNAP + BLAZING SAPPHIRE ORB & DIAGONAL BEAM RIGHT ON CAUGHT VERTICAL BLADE!
                cutId = 5;
                float lt = t - TAct3BlackOrb;
                float u = Mathf.Clamp01(lt / (TAct3WhiteFlash - TAct3BlackOrb));

                openerRig?.SetAlpha(0f);
                mindscapeVisible = false;
                bgMode = 8;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;
                fgMode = 8;
                fgTime = lt;
                fgProg = u;
                fgAlpha = 1f;

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                poseRig.SampleOverheadCatch(tohno, new Vector3(0f, 0f, -1.96f), 1f, sealsRemoved: true);
                nanaya?.SampleChoreoPose("stand_hit_3", Mathf.Lerp(0.38f, 0.44f, u), new Vector3(0f, 0f, Mathf.Lerp(-0.10f, 0.08f, u)), new Vector3(0f, 0f, -1.96f), blendSec: 0f);

                hasDynamicFgWorldAnchor = true;
                dynamicFgWorldAnchor = poseRig.BladeTipWorld;

                if (!cueBlackOrbFired)
                {
                    cueBlackOrbFired = true;
                    dir.TrimActiveFx(0f);
                    dir.PlayVoice2D(SfxG2VoiceThisIs, 1.00f);
                    dir.PlaySfx2D(SfxFlash, 1.00f);
                    dir.PlaySfx2D(SfxDeathLine, 0.94f);
                    FollowCamera.Shake(1.85f, 0.18f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.80f, 1.32f, -0.86f), new Vector3(3.62f, 1.34f, -0.90f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.36f, -0.92f));
                fc.Fov = Mathf.Lerp(41.5f, 39.5f, u);
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 0.72f;
                fc.RimSuppress = 0.78f;
                fc.AmbientBoost = 0.30f;
                fc.BgmDuck = 0.75f;
            }
            else if (t < TAct4SpeedlinesA)
            {
                // Act 3C (2.34..2.48 s): Blinding PURE WHITE flash bridging cleanly straight from caught-knife beam into MBTL 0:09!
                cutId = 6;
                float lt = t - TAct3WhiteFlash;
                float u = Mathf.Clamp01(lt / (TAct4SpeedlinesA - TAct3WhiteFlash));

                mindscapeVisible = false;
                bgMode = 8;
                bgTime = lt;
                bgProg = 1f;
                bgAlpha = 1f;

                fgMode = 7;
                fgTime = lt;
                fgProg = 0f;
                fgAlpha = Mathf.SmoothStep(0.35f, 1.0f, Mathf.Clamp01(u * 2.5f));
                fgExtra = new Vector4(1f, 0f, 0f, 0f);

                if (!cueWhiteTransitionFired)
                {
                    cueWhiteTransitionFired = true;
                    dir.PlaySfx2D(SfxFlash, 0.92f);
                }

                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);
                poseRig.SampleOverheadCatch(tohno, new Vector3(0f, 0f, -1.96f), 1f, sealsRemoved: true);
                nanaya?.SampleChoreoPose("stand_hit_3", 0.44f, new Vector3(0f, 0f, 0.08f), new Vector3(0f, 0f, -1.96f), blendSec: 0f);

                fc.Position = dir.Stage(new Vector3(3.62f, 1.34f, -0.90f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.36f, -0.92f));
                fc.Fov = 39.5f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 1.0f;
                fc.RimSuppress = 1.0f;
                fc.AmbientBoost = 0.85f;
                fc.BgmDuck = 0.30f;
            }
            else if (t < TAct4SpeedlinesB)
            {
                // Act 4A (2.48..2.82 s): MBTL 0:09 Beat A — Tight side-profile bust on LEFT facing RIGHT against roaring horizontal speedlines!
                cutId = 7;
                float lt = t - TAct4SpeedlinesA;
                float u = Mathf.Clamp01(lt / (TAct4SpeedlinesB - TAct4SpeedlinesA));

                mindscapeVisible = false;
                bgMode = 1;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;
                bgExtra = new Vector4(0.5f, 0.5f, 0f, 0f);

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(0f);

                if (!cueSpeedlinesFired)
                {
                    cueSpeedlinesFired = true;
                    dir.ClearAfterimages(owner, entryIndex);
                    dir.PlaySfx2D(SfxQuickWhoosh, 0.88f);
                }

                Vector3 heroPos = new Vector3(0f, 0f, -2.00f);
                poseRig.SampleSpeedlinesProfile(tohno, heroPos, u, sealsRemoved: true);

                Vector3 headRef = tohno != null ? tohno.VisualHeadWorld - TohnoQteArenaView.StageOrigin : new Vector3(0f, 1.56f, -2.00f);
                fc.Position = dir.Stage(new Vector3(1.66f, headRef.y - 0.14f, headRef.z + 0.24f));
                fc.LookTarget = dir.Stage(new Vector3(0f, headRef.y - 0.16f, headRef.z + 0.24f));
                fc.Fov = Mathf.Lerp(32.5f, 30.0f, u);
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 1.0f;
                fc.RimSuppress = 1.0f;
                fc.AmbientBoost = 0.90f;
            }
            else if (t < TAct5CobaltJump)
            {
                // Act 4B+4C (2.82..3.36 s): MBTL 0:09.3-0:09.8 — Audited 4@0.06 (pitched -16° level): bent elbow & reversed knife HIGH behind shoulder, 100% inside frame, fierce gaze straight RIGHT + pupil-locked cyan Mystic Eye streak -> smooth dissolve!
                cutId = 8;
                float lt = t - TAct4SpeedlinesB;
                float u = Mathf.Clamp01(lt / (TAct5CobaltJump - TAct4SpeedlinesB));
                float dissolveU = t >= TAct4Dissolve ? Mathf.Clamp01((t - TAct4Dissolve) / (TAct5CobaltJump - TAct4Dissolve)) : 0f;

                mindscapeVisible = false;
                bgMode = 1;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;
                bgExtra = new Vector4(0.5f, 0.5f, 1f, 0f);

                float eyeFlare = (1f - SmoothStep(0.55f, 0.92f, u)) * (1f - dissolveU);
                fgMode = 1;
                fgTime = lt;
                fgProg = u;
                fgAlpha = 1f;
                fgExtra = new Vector4(0.56f, 0.62f, eyeFlare, dissolveU);

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(0f);

                if (!cueSpeedlinesBFired)
                {
                    cueSpeedlinesBFired = true;
                    dir.PlaySfx2D(SfxDash, 0.86f);
                }

                // Custom procedural MBTL 0:09 Beat B: straight swept-back knife arm 100% inside frame, dead-level fierce profile & exact right-eye pupil anchor!
                Vector3 heroPos = new Vector3(0f, 0f, -2.00f);
                poseRig.SampleSpeedlinesKnifeBack(tohno, heroPos, TohnoQteDirectorView.EaseOutCubic(u), sealsRemoved: true);

                Vector3 headRef = tohno != null ? tohno.VisualHeadWorld - TohnoQteArenaView.StageOrigin : new Vector3(0f, 1.52f, -2.00f);
                hasDynamicFgWorldAnchor = true;
                dynamicFgWorldAnchor = poseRig.RightEyeWorld;

                // Tight heroic bust framing: large level profile face on right-center, ENTIRE swept-back arm & knife blade 100% inside left frame!
                fc.Position = dir.Stage(Vector3.Lerp(
                    new Vector3(1.66f, headRef.y - 0.10f, headRef.z - 0.30f),
                    new Vector3(1.54f, headRef.y - 0.10f, headRef.z - 0.26f),
                    u));
                fc.LookTarget = dir.Stage(new Vector3(0f, headRef.y - 0.11f, headRef.z - 0.30f));
                fc.Fov = Mathf.Lerp(33.0f, 30.5f, u);
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 1.0f;
                fc.RimSuppress = 1.0f;
                fc.AmbientBoost = 0.90f;
            }
            else if (t < TAct6SlashStorm)
            {
                // Act 5 (3.36..4.96 s): MBTL 0:10 (ref2_zoomA Rows 1-3) — Roaring Cobalt Swirling Vortex + SLOW-MOTION WEIGHTLESS AERIAL LEAP WITH KNIFE HELD BACK BEHIND HIP!
                cutId = 9;
                float lt = t - TAct5CobaltJump;
                float u = Mathf.Clamp01(lt / (TAct6SlashStorm - TAct5CobaltJump));

                mindscapeVisible = false;
                bgMode = 2;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;

                if (lt < 0.18f)
                {
                    // Gentle mist cross-dissolve out of Act 4B close-up into the cobalt vortex (matches ref2_zoomA Row 1 Col 1 — zero blinding flash slam!)
                    fgMode = 7;
                    fgTime = lt;
                    fgProg = Mathf.Lerp(0.45f, 1.0f, lt / 0.18f);
                    fgAlpha = 0.65f;
                    fgExtra = new Vector4(1f, 0f, 0f, 0f);
                }

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                float nz = Mathf.Lerp(1.56f, 1.74f, u);
                float tz;

                if (t < TAct5JumpLaunch)
                {
                    // Custom procedural floor launch coil (0.22 s): low crouched takeoff with left hand low & knife straight back behind hip!
                    float coilU = Mathf.Clamp01(lt / (TAct5JumpLaunch - TAct5CobaltJump));
                    tz = Mathf.Lerp(-2.22f, -2.06f, coilU);
                    poseRig.SampleCobaltLaunchCoil(tohno, new Vector3(0f, 0f, tz), coilU, sealsRemoved: true);
                }
                else
                {
                    if (!cueJumpLaunchFired)
                    {
                        cueJumpLaunchFired = true;
                        dir.PlaySfx2D(SfxLaunchWhoosh, 0.96f);
                        dir.PlaySfx2D(SfxDash, 0.82f);
                        leapGhostTimer = 0.025f;
                    }

                    // Custom procedural MBTL 0:10 slow-motion low diagonal aerial leap (1.54 s):
                    // sleek 38-deg `/` diagonal glide skimming low (~36 cm), LONG STRAIGHT trailing back leg, knife straight back, rising front guard arm!
                    float jumpU = Mathf.Clamp01((t - TAct5JumpLaunch) / (TAct6SlashStorm - TAct5JumpLaunch));
                    float glideZ = Mathf.Lerp(-2.06f, -0.08f, 1f - Mathf.Pow(1f - jumpU, 1.30f));
                    float arcY = Mathf.Pow(jumpU, 0.80f) * 0.36f;
                    tz = glideZ;

                    poseRig.SampleCobaltSlowMoLeap(tohno, new Vector3(0f, 0f, tz), jumpU, arcY, sealsRemoved: true);

                    // Long silky dark-smoke afterimage ribbon copying exact live procedural leap bones!
                    if (rawDt > 0f && !inHitStop && jumpU >= 0.02f)
                    {
                        leapGhostTimer -= rawDt;
                        if (leapGhostTimer <= 0f)
                        {
                            leapGhostTimer = 0.036f;
                            dir.SpawnGhost(owner, entryIndex, tohno, BlitzGhostTint, BlitzGhostGlow, 0.42f, 0.72f);
                        }
                    }
                }

                // Audited stand_hit_3@0.37..0.46: Nanaya doubled over, hunched low in stunned pain while subtly staggering back in slow-motion!
                float nanayaTremble = 0.37f + 0.04f * Mathf.Sin(lt * 5.0f) + u * 0.05f;
                nanaya?.SampleChoreoPose("stand_hit_3", nanayaTremble, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.04f);

                // Clean wide 2D fighting-game broadside framing capturing the low diagonal slow-mo leap, full curved smoke trail & hunched Nanaya!
                float camTrack = Mathf.Clamp01((t - TAct5JumpLaunch) / (TAct6SlashStorm - TAct5JumpLaunch));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.78f, 1.08f, -0.22f), new Vector3(4.36f, 1.12f, 0.14f), camTrack * 0.55f));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 0.96f, -0.18f), new Vector3(0f, 1.00f, 0.14f), camTrack * 0.55f));
                fc.Fov = Mathf.Lerp(42f, 39.5f, camTrack);
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 0.72f;
                fc.RimSuppress = 0.85f;
                fc.AmbientBoost = 0.35f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
            }
            else if (t < TAct7CrimsonWeb)
            {
                // Act 6 (4.96..5.96 s): MBTL 0:11.5–0:12.8 — Snappy 1.00 s needle-sharp strobing 17-slash storm -> electric royal-blue lattice with grounded skid-in crouch!
                cutId = 10;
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
                    FollowCamera.Shake(2.20f, 0.34f);
                    stormSlashTimer = 0.045f;
                    stormSlashIdx = 0;
                }

                if (u >= 0.08f && u <= 0.62f && rawDt > 0f)
                {
                    stormSlashTimer -= rawDt;
                    if (stormSlashTimer <= 0f)
                    {
                        stormSlashTimer = 0.056f;
                        dir.PlaySfx2D(RapidSlashSfx[stormSlashIdx % RapidSlashSfx.Length], 0.88f);
                        stormSlashIdx++;
                        FollowCamera.Shake(1.45f, 0.07f);
                    }
                }

                float skidU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((u - 0.48f) / 0.52f));
                Vector3 nanayaPos = new Vector3(0f, 0f, Mathf.Lerp(-1.28f, -1.52f, skidU));
                Vector3 tohnoPos = new Vector3(0f, 0f, Mathf.Lerp(1.22f, 1.68f, skidU));
                // Hunched doubled-over Nanaya (stand_hit_3) on LEFT, custom two-footed pass-through runner's lunge crouch on RIGHT!
                nanaya?.SampleChoreoPose("stand_hit_3", Mathf.Lerp(0.36f, 0.44f, skidU), nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                poseRig.SamplePassThroughLunge(tohno, tohnoPos, skidU, sealsRemoved: true);

                fc.Position = dir.Stage(new Vector3(4.65f, 1.10f, 0.10f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 0.94f, 0.10f));
                fc.Fov = 42f;
                fc.RollDeg = 0f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 0.78f;
                fc.RimSuppress = 0.90f;
                fc.AmbientBoost = 0.35f;
            }
            else if (t < TAct8CobaltCollapse)
            {
                // Act 7 (5.96..9.46 s): MBTL 0:12.8–0:16.4 — Crimson Web -> Binary 17-Line Polygonal Shatter -> Dead-Silence Blackout -> Blood Silhouettes -> Rose-White Flash!
                dir.GlassesOffActive = true;
                Vector3 nanayaPos = new Vector3(0f, 0f, -1.52f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.68f);

                if (t < TAct7Shatter)
                {
                    cutId = 11;
                    float lt = t - TAct7CrimsonWeb;
                    float u = Mathf.Clamp01(lt / (TAct7Shatter - TAct7CrimsonWeb));
                    float rupturePulse = SmoothStep(0.78f, 1.00f, u);

                    mindscapeVisible = false;
                    bgMode = 4;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    bgExtra = new Vector4(rupturePulse, 0f, 0f, 0f);
                    fgMode = 4;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 0.65f;
                    fgExtra = new Vector4(rupturePulse, 0f, 0f, 0f);

                    if (!cueCrimsonWebFired)
                    {
                        cueCrimsonWebFired = true;
                        dir.PlayVoice2D(SfxG2VoiceKills, 1.00f);
                        dir.PlaySfx2D(SfxDeathLine, 0.90f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("stand_hit_3", 0.44f + u * 0.04f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    poseRig.SamplePassThroughLunge(tohno, tohnoPos, 1f, sealsRemoved: true);

                    fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.65f, 1.10f, 0.10f), new Vector3(4.28f, 1.08f, 0.10f), u));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 0.94f, 0.10f));
                    fc.Fov = Mathf.Lerp(42f, 39.5f, u);
                    fc.MoonDim = 0f;
                    fc.StudioKeyBoost = 0.72f;
                    fc.RimSuppress = 0.90f;
                    fc.AmbientBoost = 0.30f;
                    fc.SmoothRate = dir.IsPaused ? 0f : 8f;
                }
                else if (t < TAct7Extinguish)
                {
                    cutId = 12;
                    float lt = t - TAct7Shatter;
                    float u = Mathf.Clamp01(lt / (TAct7Extinguish - TAct7Shatter));
                    float reboundPulse = SmoothStep(0.74f, 0.96f, u);

                    mindscapeVisible = false;
                    bgMode = 5;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    bgExtra = new Vector4(reboundPulse, 0f, 0f, 0f);
                    fgMode = 5;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 1f;
                    fgExtra = new Vector4(reboundPulse, 0f, 0f, 0f);

                    if (!cueShatterFired)
                    {
                        cueShatterFired = true;
                        dir.PlaySfx2D(SfxG2Shatter, 1.00f);
                        dir.PlaySfx2D(SfxG2Flash, 0.94f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.92f);
                        dir.TriggerCrashZoom(-4.5f, 0.20f);
                        FollowCamera.Shake(3.20f, 0.30f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("stand_hit_3", 0.48f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    poseRig.SamplePassThroughLunge(tohno, tohnoPos, 1f, sealsRemoved: true);

                    fc.Position = dir.Stage(new Vector3(4.38f, 1.10f, 0.10f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 0.94f, 0.10f));
                    fc.Fov = 40.5f;
                    fc.MoonDim = 0f;
                    fc.StudioKeyBoost = 0.72f;
                    fc.RimSuppress = 0.95f;
                    fc.AmbientBoost = 0.28f;
                }
                else if (t < TAct7BloodSilhouettes)
                {
                    // 7C (7.38..8.18 s): DEAD SILENCE BEAT — Lines snap off to 1 line -> 0 lines -> fighters darken smoothly all the way to 100% pure black silence!
                    cutId = 13;
                    float lt = t - TAct7Extinguish;
                    float u = Mathf.Clamp01(lt / (TAct7BloodSilhouettes - TAct7Extinguish));
                    float extinguishProg = SmoothStep(0.08f, 0.56f, u);
                    float fighterFadeOut = 1f - SmoothStep(0.50f, 0.84f, u);

                    mindscapeVisible = false;
                    bgMode = 4;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    bgExtra = new Vector4(0f, extinguishProg, 0f, 0f);
                    fgMode = 0;

                    if (!cueExtinguishFired)
                    {
                        cueExtinguishFired = true;
                        dir.TrimActiveFx(0.05f);
                    }

                    Color dimTint = Color.Lerp(PureBlackSilhouette, Color.white, fighterFadeOut);
                    tohno?.SetAlpha(fighterFadeOut, fighterFadeOut < 0.99f ? dimTint : (Color?)null);
                    nanaya?.SetAlpha(fighterFadeOut, fighterFadeOut < 0.99f ? dimTint : (Color?)null);
                    nanaya?.SampleChoreoPose("stand_hit_3", 0.48f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    poseRig.SamplePassThroughLunge(tohno, tohnoPos, 1f, sealsRemoved: true);

                    fc.Position = dir.Stage(new Vector3(4.48f, 1.10f, 0.10f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 0.94f, 0.10f));
                    fc.Fov = 41f;
                    fc.MoonDim = 0f;
                    fc.StudioKeyBoost = 0.60f * fighterFadeOut;
                    fc.RimSuppress = 1.0f;
                    fc.AmbientBoost = 0.18f * fighterFadeOut;
                    fc.BgmDuck = 1.0f;
                }
                else if (t < TAct7RoseWhite)
                {
                    cutId = 14;
                    float lt = t - TAct7BloodSilhouettes;
                    float u = Mathf.Clamp01(lt / (TAct7RoseWhite - TAct7BloodSilhouettes));

                    mindscapeVisible = false;
                    bgMode = 6;
                    bgTime = lt;
                    bgProg = u;
                    bgAlpha = 1f;
                    fgMode = 6;
                    fgTime = lt;
                    fgProg = u;
                    fgAlpha = 1f;

                    if (!cueBloodSilhouettesFired)
                    {
                        cueBloodSilhouettesFired = true;
                        dir.TrimActiveFx(0f);
                        dir.PlaySfx2D(SfxG2Shatter, 0.94f);
                        dir.PlaySfx2D(SfxHeavyGraze, 0.90f);
                        FollowCamera.Shake(2.20f, 0.20f);
                    }

                    tohno?.SetAlpha(0.99f, PureBlackSilhouette);
                    nanaya?.SetAlpha(0.99f, PureBlackSilhouette);
                    nanaya?.SampleChoreoPose("stand_hit_3", 0.48f, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    poseRig.SamplePassThroughLunge(tohno, tohnoPos, 1f, sealsRemoved: true);

                    fc.Position = dir.Stage(new Vector3(4.48f, 1.10f, 0.10f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 0.94f, 0.10f));
                    fc.Fov = 41f;
                    fc.MoonDim = 0f;
                    fc.RimSuppress = 1.0f;
                    fc.BgmDuck = 0.92f;
                }
                else
                {
                    cutId = 15;
                    float lt = t - TAct7RoseWhite;
                    float u = Mathf.Clamp01(lt / (TAct8CobaltCollapse - TAct7RoseWhite));

                    mindscapeVisible = false;
                    bgMode = 2;
                    bgTime = lt;
                    bgProg = 0f;
                    bgAlpha = 1f;

                    fgMode = 7;
                    fgTime = lt;
                    fgProg = u * 0.56f;
                    fgAlpha = 1f;
                    fgExtra = new Vector4(0f, 0f, 0f, 0f);

                    if (!cueRoseWhiteFired)
                    {
                        cueRoseWhiteFired = true;
                        dir.PlaySfx2D(SfxFlash, 0.92f);
                    }

                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose("death", 0.25f, new Vector3(0f, 0f, -1.48f), new Vector3(0f, 0f, 2.0f), blendSec: 0f);
                    poseRig.SampleCalmFinishStand(tohno, new Vector3(0f, 0f, 1.54f), 0f, sealsRemoved: true);

                    fc.Position = dir.Stage(new Vector3(4.62f, 1.12f, 0.10f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.00f, 0.10f));
                    fc.Fov = 42f;
                    fc.MoonDim = 0f;
                    fc.StudioKeyBoost = 0.65f;
                    fc.RimSuppress = 0.85f;
                    fc.BgmDuck = 0.80f;
                }
            }
            else if (t < TAct8StageReturn)
            {
                cutId = 16;
                float lt = t - TAct8CobaltCollapse;
                float u = Mathf.Clamp01(lt / (TAct8StageReturn - TAct8CobaltCollapse));

                mindscapeVisible = false;
                bgMode = 2;
                bgTime = lt;
                bgProg = u;
                bgAlpha = 1f;

                if (lt < 0.24f)
                {
                    fgMode = 7;
                    fgTime = lt;
                    fgProg = Mathf.Lerp(0.56f, 1.00f, lt / 0.24f);
                    fgAlpha = 1f;
                    fgExtra = new Vector4(0f, 0f, 0f, 0f);
                }

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                Vector3 nanayaPos = new Vector3(0f, 0f, -1.48f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.54f);

                float collapseT = Mathf.Lerp(0.26f, 0.98f, TohnoQteDirectorView.EaseOutCubic(u));
                nanaya?.SampleChoreoPose("death", collapseT, nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0.04f);

                if (lt >= 0.28f && !cueCollapseDustFired)
                {
                    cueCollapseDustFired = true;
                    // Audited dust_and_leap_audit Row 0 Col 3 (ikki_spellbook_w_dust.vpcf): 2 spaced neutral-white billowing dust plumes (no center over-bloom) flanking Nanaya on impact (1:1 with ref2_zoomB Row 4 Col 1)!
                    var dustRing = dir.SpawnFx(owner, unit, MdxGroundRing, 0.76f, new Vector3(0f, 0.05f, -1.48f), Quaternion.identity, 1.35f, DustPaleWhite);
                    if (dustRing != null) dustRing.Scale = 1.35f;
                    var dustL = dir.SpawnFx(owner, unit, VfxWhiteDust, 0.90f, new Vector3(0f, 0.22f, -1.96f), Quaternion.identity, 1.15f);
                    if (dustL != null) dustL.Scale = 1.15f;
                    var dustR = dir.SpawnFx(owner, unit, VfxWhiteDust, 0.90f, new Vector3(0f, 0.22f, -1.00f), Quaternion.identity, 1.15f);
                    if (dustR != null) dustR.Scale = 1.15f;
                    dir.PlaySfx2D(SfxImpactZq, 0.88f);
                    FollowCamera.Shake(1.20f, 0.14f);
                }

                poseRig.SampleCalmFinishStand(tohno, tohnoPos, u * 0.55f, sealsRemoved: true);

                fc.Position = dir.Stage(new Vector3(4.62f, 1.12f, 0.10f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.00f, 0.10f));
                fc.Fov = 42f;
                fc.MoonDim = 0f;
                fc.StudioKeyBoost = 0.68f;
                fc.RimSuppress = 0.85f;
                fc.AmbientBoost = 0.30f;
                fc.BgmDuck = 0.65f;
            }
            else
            {
                cutId = 17;
                float lt = t - TAct8StageReturn;
                float u = Mathf.Clamp01(lt / (TohnoQteTrial.PureMovieDuration - TAct8StageReturn));

                mindscapeVisible = true;
                if (lt < 0.18f)
                {
                    bgMode = 2;
                    bgTime = lt;
                    bgProg = 1f;
                    bgAlpha = 1f - SmoothStep(0f, 0.18f, lt);
                }
                else
                {
                    bgMode = 0;
                    bgAlpha = 0f;
                }
                fgMode = 0;

                dir.GlassesOffActive = true;
                tohno?.SetAlpha(1f);
                nanaya?.SetAlpha(1f);

                Vector3 nanayaPos = new Vector3(0f, 0f, -1.48f);
                Vector3 tohnoPos = new Vector3(0f, 0f, 1.54f);

                nanaya?.SampleChoreoPose("death", Mathf.Lerp(0.98f, 1.12f, Mathf.Clamp01(lt / 0.55f)), nanayaPos, new Vector3(0f, 0f, 2.0f), blendSec: 0.06f);
                poseRig.SampleCalmFinishStand(tohno, tohnoPos, Mathf.Lerp(0.55f, 1.00f, Mathf.Clamp01(lt / 0.90f)), sealsRemoved: true);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.62f, 1.12f, 0.10f), new Vector3(5.25f, 1.30f, 0.18f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.00f, 0.10f), new Vector3(0f, 1.06f, 0.16f), u));
                fc.Fov = Mathf.Lerp(42f, 45f, u);
                fc.RollDeg = 0f;
                fc.MoonPitchDeg = 9.4f;
                fc.MoonScale = 1.08f;
                fc.BgmDuck = 0.45f;
                fc.SmoothRate = dir.IsPaused ? 0f : 6f;
            }

            bool hardCut = phaseChanged || cutId != lastCutId;
            lastCutId = cutId;
            fc.SnapImmediate = hardCut;

            lastFgExtra = fgExtra;

            dir.Arena.SetBackdropVisible(mindscapeVisible);
            UpdateCanvasQuads(fc.Position, fc.LookTarget, fc.Fov, fc.RollDeg,
                bgMode, bgTime, bgProg, bgAlpha, bgExtra,
                fgMode, fgTime, fgProg, fgAlpha, fgExtra);

            return fc;
        }

        public void SyncCanvasToLiveCamera(Vector3 camPos, Vector3 camLook, float fovDeg, float rollDeg)
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (16f / 9f);
            Vector3 fwd = camLook - camPos;
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
            else fwd.Normalize();
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.AngleAxis(rollDeg, Vector3.forward);
            SyncCanvasForTransform(camPos, rot, fovDeg, aspect, null);
        }

        void RegisterRenderHook()
        {
            if (renderHookRegistered) return;
            renderHookRegistered = true;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        void UnregisterRenderHook()
        {
            if (!renderHookRegistered) return;
            renderHookRegistered = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            _ = ctx;
            if (cam == null) return;
            if (cam.cameraType != CameraType.Game && cam.name != "TohnoMovieAuditCam")
                return;
            if ((bgQuadGo == null || !bgQuadGo.activeSelf) && (fgQuadGo == null || !fgQuadGo.activeSelf))
                return;

            SyncCanvasForTransform(cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.aspect, cam);
        }

        void SyncCanvasForTransform(Vector3 camPos, Quaternion camRot, float fovDeg, float aspect, Camera exactCam)
        {
            float safeAspect = aspect > 0.1f ? aspect : (16f / 9f);
            if (bgQuadMat != null) bgQuadMat.SetFloat(AspectId, safeAspect);
            if (fgQuadMat != null)
            {
                fgQuadMat.SetFloat(AspectId, safeAspect);
                if (hasDynamicFgWorldAnchor && fgQuadGo != null && fgQuadGo.activeSelf)
                {
                    Vector2 uv;
                    if (exactCam != null)
                    {
                        Vector3 vp = exactCam.WorldToViewportPoint(dynamicFgWorldAnchor);
                        uv = vp.z > 0.05f ? ViewportToQuadUv(vp.x, vp.y) : new Vector2(0.5f, 0.5f);
                    }
                    else
                    {
                        uv = ProjectWorldToUv(dynamicFgWorldAnchor, camPos, camRot, fovDeg, safeAspect);
                    }
                    var ex = lastFgExtra;
                    ex.x = uv.x;
                    ex.y = uv.y;
                    fgQuadMat.SetVector(ExtraId, ex);
                }
            }
            PositionQuad(bgQuadGo, camPos, camRot, fovDeg, safeAspect, 18.0f);
            PositionQuad(fgQuadGo, camPos, camRot, fovDeg, safeAspect, 0.65f);
        }

        static Vector2 ViewportToQuadUv(float vpX, float vpY)
        {
            return new Vector2(
                Mathf.Clamp01((vpX - 0.5f) / QuadOverscan + 0.5f),
                Mathf.Clamp01((vpY - 0.5f) / QuadOverscan + 0.5f));
        }

        static Vector2 ProjectWorldToUv(Vector3 worldPos, Vector3 camPos, Quaternion camRot, float fovDeg, float aspect)
        {
            Vector3 local = Quaternion.Inverse(camRot) * (worldPos - camPos);
            if (local.z <= 0.05f) return new Vector2(0.5f, 0.5f);
            float tanHalf = Mathf.Tan(Mathf.Clamp(fovDeg, 15f, 110f) * 0.5f * Mathf.Deg2Rad);
            float ndcY = local.y / (local.z * tanHalf);
            float ndcX = local.x / (local.z * tanHalf * Mathf.Max(0.5f, aspect));
            return ViewportToQuadUv(ndcX * 0.5f + 0.5f, ndcY * 0.5f + 0.5f);
        }

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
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
        }

        void UpdateKnifeTransform(Quaternion baseRot, float spinDeg)
        {
            if (knifeFx == null || !knifeFx.IsAlive) return;
            Quaternion rot = Mathf.Abs(spinDeg) > 0.01f ? baseRot * Quaternion.Euler(spinDeg, 0f, 0f) : baseRot;
            knifeFx.SetControlPoint(0, TohnoQteArenaView.StageOrigin + knifeLocalPos, rot);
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
            int bgMode, float bgTime, float bgProg, float bgAlpha, Vector4 bgExtra,
            int fgMode, float fgTime, float fgProg, float fgAlpha, Vector4 fgExtra)
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (16f / 9f);
            Vector3 fwd = camLook - camPos;
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
            else fwd.Normalize();
            Quaternion camRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.AngleAxis(rollDeg, Vector3.forward);

            bool showBg = bgMode > 0 && bgAlpha > 0.002f;
            if (bgQuadGo != null)
            {
                if (bgQuadGo.activeSelf != showBg) bgQuadGo.SetActive(showBg);
                if (showBg && bgQuadMat != null)
                {
                    bgQuadMat.SetFloat(ModeId, bgMode);
                    bgQuadMat.SetVector(ParamsId, new Vector4(bgTime, bgProg, bgAlpha, 0f));
                    bgQuadMat.SetVector(ExtraId, bgExtra);
                    bgQuadMat.SetColor(ColorAId, TohnoCyan);
                    bgQuadMat.SetColor(ColorBId, CrimsonDanger);
                    bgQuadMat.SetFloat(AspectId, aspect);
                    PositionQuad(bgQuadGo, camPos, camRot, fovDeg, aspect, 18.0f);
                }
            }

            bool showFg = fgMode > 0 && fgAlpha > 0.002f;
            if (fgQuadGo != null)
            {
                if (fgQuadGo.activeSelf != showFg) fgQuadGo.SetActive(showFg);
                if (showFg && fgQuadMat != null)
                {
                    Vector4 effFgExtra = fgExtra;
                    if (hasDynamicFgWorldAnchor)
                    {
                        Vector2 uv = ProjectWorldToUv(dynamicFgWorldAnchor, camPos, camRot, fovDeg, aspect);
                        effFgExtra.x = uv.x;
                        effFgExtra.y = uv.y;
                    }
                    fgQuadMat.SetFloat(ModeId, fgMode);
                    fgQuadMat.SetVector(ParamsId, new Vector4(fgTime, fgProg, fgAlpha, 1f));
                    fgQuadMat.SetVector(ExtraId, effFgExtra);
                    fgQuadMat.SetColor(ColorAId, TohnoCyan);
                    fgQuadMat.SetColor(ColorBId, CrimsonDanger);
                    fgQuadMat.SetFloat(AspectId, aspect);
                    PositionQuad(fgQuadGo, camPos, camRot, fovDeg, aspect, 0.65f);
                }
            }
        }

        static void PositionQuad(GameObject go, Vector3 camPos, Quaternion camRot, float fovDeg, float aspect, float distance)
        {
            if (go == null || !go.activeSelf) return;
            float h = 2f * distance * Mathf.Tan(Mathf.Clamp(fovDeg, 15f, 110f) * 0.5f * Mathf.Deg2Rad) * QuadOverscan;
            float w = h * Mathf.Max(0.5f, aspect);
            go.transform.SetPositionAndRotation(camPos + (camRot * Vector3.forward) * distance, camRot);
            go.transform.localScale = new Vector3(w, h, 1f);
        }

        void HideCanvas()
        {
            if (bgQuadGo != null && bgQuadGo.activeSelf) bgQuadGo.SetActive(false);
            if (fgQuadGo != null && fgQuadGo.activeSelf) fgQuadGo.SetActive(false);
        }

        void DestroyCanvas(bool immediate)
        {
            UnregisterRenderHook();
            if (bgQuadGo != null) { DestroyQteObj(bgQuadGo, immediate); bgQuadGo = null; bgQuadMr = null; }
            if (fgQuadGo != null) { DestroyQteObj(fgQuadGo, immediate); fgQuadGo = null; fgQuadMr = null; }
            if (bgQuadMat != null) { DestroyQteObj(bgQuadMat, immediate); bgQuadMat = null; }
            if (fgQuadMat != null) { DestroyQteObj(fgQuadMat, immediate); fgQuadMat = null; }
            if (quadMesh != null) { DestroyQteObj(quadMesh, immediate); quadMesh = null; }
        }
    }
}
