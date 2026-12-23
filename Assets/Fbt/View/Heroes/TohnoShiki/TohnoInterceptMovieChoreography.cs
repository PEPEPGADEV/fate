using Fbt.Core;
using UnityEngine;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Dedicated choreography controller for <b>Movie 2 (<see cref="TohnoQteOpponent.TohnoInterceptMovie"/>, 10.80 s)</b>:
    /// Unsealed Tohno bullet-time suspense → two-image MBAACC whirlwind knife-catch &amp; inverted Impact Frame →
    /// slow-mo savor hold → direct True Tohno G slashes with Nanaya's stolen blade &amp; native Nanaya hit-reaction chain →
    /// cool <c>spell_alternate</c> turn-and-stand finale as nocturnal darkness engulfs the hall under a diagonal moonlight shaft.
    /// Shares the opening (<c>0.00–2.82 s</c>), stage, knife, and screen-FX pipeline via
    /// <see cref="TohnoLastArcMovieChoreography"/>.
    /// </summary>
    internal sealed class TohnoInterceptMovieChoreography
    {
        const string MdxTrueSlash1 = AbilityVisual.TrueTohnoSlash1Mdx;
        const string MdxTrueSlash2 = AbilityVisual.TrueTohnoSlash2Mdx;
        const string MdxStarGlint = AbilityVisual.TrueTohnoStarGlintMdx;
        const string MdxDeathShatter = "war3mapimported/deathanimve.mdx";
        const string MdxBloodMist = "war3mapimported/kuriyamaq.mdx";

        const string SfxTrueSlash = "TohnoShiki/YY-F1";
        const string SfxVoiceISee = "TohnoShiki/YY-F22";
        const string SfxVoiceThisIs = "TohnoShiki/YY-FYY";
        const string SfxVoiceKills = "TohnoShiki/YY-FYY2";
        const string SfxPlungeFlash = "TohnoShiki/YY-F4";

        static readonly Color CatchGlintTint = new Color(0.88f, 0.96f, 1.00f, 1f);
        static readonly Color MysticEyeGlintTint = new Color(0.42f, 0.88f, 1.00f, 1f);

        // Bone-measured separation centered cleanly before the Grand Staircase!
        // spell_two_alternate@0.25s lunges chest +0.61 m / head +0.94 m forward -> 1.36 m separation gives 0.42 m clean gap.
        const float TrueGRushedX = 0.20f;
        const float TrueGVictimX = -1.16f;

        // Movie 2 timeline markers (2.82..11.60 s + 0.45 s OutroWin)
        const float TM2BulletEnd = 3.44f;
        const float TM2WhipEnd = 3.68f;
        const float TM2WhirlEnd = 3.92f;
        const float TM2ImpactEnd = 4.01f;
        const float TM2SlowMoEnd = 4.46f;
        const float TM2NanayaEmerge = 4.50f;
        internal const float TM2TrueTohnoG = 4.76f;
        const float TM2Aftermath = TM2TrueTohnoG + 3.52f; // 8.28 s: linger on final plunge crouch (+0.56 s), then rise & cool spell_alternate turn-to-camera
        const float TM2EclipseStart = 8.95f;              // gradual pitch-black darkness begins engulfing the Grand Foyer
        const float TM2EclipseFull = 10.45f;              // full solo moonlight shaft hold
        const float TM2FadeOutStart = 10.95f;             // gradual moonlight + silhouette fade into pure pitch-black
        const float TM2FadeOutFull = 11.92f;

        TohnoQteActor tohnoSpinEcho;
        TohnoQteActor tohnoSpinEchoR;
        Vector3 caughtHandWorld;

        bool cueTohnoEyeGlintFired;
        bool cueTohnoWhirlwindFired;
        bool cueTohnoTornadoFired;
        bool cueTohnoCatchFired;
        bool cueNanayaEmergeFired;
        bool cueTrueGSlash1Fired;
        bool cueTrueGSlash2Fired;
        bool cueTrueGCloseupFired;
        bool cueTrueGGlintFired;
        bool cueTrueGVoiceKillsFired;
        bool cueTrueGPlungeFired;

        public void Reset(bool destroyImmediate)
        {
            if (tohnoSpinEcho != null)
            {
                if (destroyImmediate)
                {
                    tohnoSpinEcho.Dispose(true);
                    tohnoSpinEcho = null;
                }
                else
                {
                    tohnoSpinEcho.ClearMotionSmear();
                    tohnoSpinEcho.SetAlpha(0f);
                }
            }

            if (tohnoSpinEchoR != null)
            {
                if (destroyImmediate)
                {
                    tohnoSpinEchoR.Dispose(true);
                    tohnoSpinEchoR = null;
                }
                else
                {
                    tohnoSpinEchoR.ClearMotionSmear();
                    tohnoSpinEchoR.SetAlpha(0f);
                }
            }

            cueTohnoEyeGlintFired = false;
            cueTohnoWhirlwindFired = false;
            cueTohnoTornadoFired = false;
            cueTohnoCatchFired = false;
            cueNanayaEmergeFired = false;
            cueTrueGSlash1Fired = false;
            cueTrueGSlash2Fired = false;
            cueTrueGCloseupFired = false;
            cueTrueGGlintFired = false;
            cueTrueGVoiceKillsFired = false;
            cueTrueGPlungeFired = false;
        }

        public void HideSpinEchoes()
        {
            if (tohnoSpinEcho != null)
            {
                tohnoSpinEcho.ClearMotionSmear();
                tohnoSpinEcho.SetAlpha(0f);
            }
            if (tohnoSpinEchoR != null)
            {
                tohnoSpinEchoR.ClearMotionSmear();
                tohnoSpinEchoR.SetAlpha(0f);
            }
        }

        public int Step(
            TohnoLastArcMovieChoreography host,
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            TohnoQteActor tohno,
            TohnoQteActor nanaya,
            float t,
            ref TohnoQteFrameCamera fc,
            ref Vector3 nanayaShadowPos,
            ref float nanayaShadowAlpha,
            ref float nanayaShadowSX,
            ref float nanayaShadowSZ,
            ref Vector3 tohnoShadowPos,
            ref float tohnoShadowAlpha,
            ref bool showTohnoEcho,
            ref bool showSpinArcs,
            ref bool showWhirlStreaks,
            ref bool showCatchWave,
            ref bool showKnifeStreak,
            ref bool showKnifeLight,
            ref bool showBladeGlint)
        {
            if (t < TM2TrueTohnoG)
            {
                return StepBladeCatch(
                    host, dir, owner, unit, tohno, nanaya, t,
                    ref fc,
                    ref nanayaShadowPos, ref nanayaShadowAlpha,
                    ref tohnoShadowPos, ref tohnoShadowAlpha,
                    ref showTohnoEcho, ref showSpinArcs, ref showWhirlStreaks,
                    ref showCatchWave, ref showKnifeStreak, ref showKnifeLight, ref showBladeGlint);
            }

            return StepTrueTohnoG(
                host, dir, owner, unit, tohno, nanaya, t,
                ref fc,
                ref nanayaShadowPos, ref nanayaShadowAlpha,
                ref nanayaShadowSX, ref nanayaShadowSZ,
                ref tohnoShadowPos, ref tohnoShadowAlpha);
        }

        int StepBladeCatch(
            TohnoLastArcMovieChoreography host,
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            TohnoQteActor tohno,
            TohnoQteActor nanaya,
            float t,
            ref TohnoQteFrameCamera fc,
            ref Vector3 nanayaShadowPos,
            ref float nanayaShadowAlpha,
            ref Vector3 tohnoShadowPos,
            ref float tohnoShadowAlpha,
            ref bool showTohnoEcho,
            ref bool showSpinArcs,
            ref bool showWhirlStreaks,
            ref bool showCatchWave,
            ref bool showKnifeStreak,
            ref bool showKnifeLight,
            ref bool showBladeGlint)
        {
            var mansionStage = host.MansionStage;
            const float tohnoX = TohnoLastArcMovieChoreography.TohnoX;
            const float nanayaStartX = TohnoLastArcMovieChoreography.NanayaStartX;
            const float heartHeightY = TohnoLastArcMovieChoreography.HeartHeightY;
            const float tBranchDiverge = TohnoLastArcMovieChoreography.TBranchDiverge;

            Vector3 tohnoAnchor = new Vector3(tohnoX, 0f, 0f);
            Vector3 nanayaPos = new Vector3(TrueGVictimX, 0f, 0f);
            Vector3 tohnoCatchLook = new Vector3(TrueGVictimX, 0f, -0.32f);

            tohnoShadowPos = tohnoAnchor;
            tohnoShadowAlpha = 1f;
            nanayaShadowPos = nanayaPos;
            nanayaShadowAlpha = 0f;

            dir.GlassesOffActive = true;
            dir.AllowMorphGlassesProp = false;
            tohno?.ClearMotionSmear();
            tohno?.SetAlpha(1f);

            // BEAT 1 (2.82..3.44 s): TRUE BULLET-TIME KNIFE-AT-HEART SUSPENSE
            if (t < TM2BulletEnd)
            {
                float lt = t - tBranchDiverge;
                float u = Mathf.Clamp01(lt / (TM2BulletEnd - tBranchDiverge));
                float slowEase = u * u * (3f - 2f * u);

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                tohno?.SampleChoreoPose("stand_alternate", tBranchDiverge + lt * 0.14f, tohnoAnchor,
                    new Vector3(nanayaStartX, 0f, -0.22f), wrapLoop: true, sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(false);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.96f, 1.24f, -2.18f), new Vector3(tohnoX - 0.78f, 1.30f, -1.78f), slowEase));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.16f, 1.28f, 0.0f), new Vector3(tohnoX - 0.04f, 1.36f, 0.0f), slowEase));
                fc.Fov = Mathf.Lerp(35.0f, 29.0f, slowEase);
                fc.RollDeg = Mathf.Lerp(-1.4f, -3.2f, slowEase);
                fc.VfxTimeScale = 0.16f;
                fc.BgmDuck = Mathf.Lerp(0.42f, 0.78f, slowEase);
                fc.RimSuppress = 0.34f;
                fc.StudioKeyBoost = 0.84f;
                fc.SmoothRate = dir.IsPaused ? 0f : 7f;

                if (host.KnifeSpawned)
                {
                    float kx = Mathf.Lerp(tohnoX - 0.72f, tohnoX - 0.42f, slowEase);
                    host.KnifeLocalPos = new Vector3(kx, heartHeightY, -0.02f);
                    host.UpdateKnifeTransform(dir, tBranchDiverge * 840f + lt * 135f);

                    Vector3 tipW = dir.Stage(host.KnifeLocalPos + new Vector3(0.16f, 0f, 0f));
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(kx - 0.46f, heartHeightY, -0.02f)), tipW, 0.011f, alpha: 0.82f);
                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(tipW, Mathf.Lerp(0.55f, 1.10f, slowEase));
                }

                host.CollectActorRenderers(tohno);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f,
                    gradeTint: Mathf.Lerp(0.22f, 0.56f, slowEase),
                    vignette: Mathf.Lerp(0.46f, 0.82f, slowEase),
                    flash: 0f,
                    bgDark: Mathf.Lerp(0.26f, 0.58f, slowEase),
                    embers: 0f, inkAge: -1f, phase: t, coolPalette: true);

                if (t >= 3.16f)
                {
                    if (!cueTohnoEyeGlintFired)
                    {
                        cueTohnoEyeGlintFired = true;
                        dir.PlaySfx2D(SfxFlash, 0.72f);
                        dir.PlayVoice2D(SfxVoiceISee, 1.00f);
                    }
                    float eyeU = Mathf.Clamp01((t - 3.16f) / 0.28f);
                    float eyeEnv = Mathf.Sin(eyeU * Mathf.PI);
                    if (tohno != null && eyeEnv > 0.05f)
                    {
                        showBladeGlint = true;
                        Vector3 eyePos = tohno.VisualHeadWorld + new Vector3(-0.07f, -0.165f, -0.09f);
                        mansionStage.UpdateBladeGlint(eyePos, fc.Position,
                            Mathf.Lerp(0.08f, 0.22f, eyeEnv), eyeEnv * 0.98f, MysticEyeGlintTint, rollDeg: 10f + eyeU * 24f);
                    }
                }
                return 8;
            }

            // BEAT 2 (3.44..3.68 s): REF IMAGE 1 — EXPLOSIVE WHIP-ARC SPIN LAUNCH!
            if (t < TM2WhipEnd)
            {
                float lt = t - TM2BulletEnd;
                float u = Mathf.Clamp01(lt / (TM2WhipEnd - TM2BulletEnd));
                float ease = TohnoLastArcMovieChoreography.EaseOut(u);
                float hopY = Mathf.Sin(u * Mathf.PI) * 0.16f;
                Vector3 tPos = new Vector3(Mathf.Lerp(tohnoX, tohnoX - 0.14f, ease), hopY, 0f);
                tohnoShadowPos = tPos;

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                float spinClipT = Mathf.Lerp(0.42f, 0.64f, ease);
                tohno?.SampleChoreoPose("spell_three", spinClipT, tPos, new Vector3(TrueGVictimX, hopY, -0.56f),
                    pitchDeg: Mathf.Lerp(0f, 3f, u), sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(false);
                tohno?.ClearMotionSmear();

                showSpinArcs = true;
                float arcFade = Mathf.Clamp01(u * 5.2f) * Mathf.Clamp01((1f - u) * 4.8f + 0.38f);
                Vector3 chestW = tohno != null ? tohno.VisualChestWorld : dir.Stage(tPos + Vector3.up * 0.90f);
                Vector3 handW = tohno != null ? tohno.VisualHandWorld : chestW;
                Vector3 headW = tohno != null ? tohno.VisualHeadWorld : chestW + Vector3.up * 0.42f;
                mansionStage.UpdateSpinSmearArcs(chestW, handW, u, arcFade, dirSign: -1f,
                    tint: new Color(1.00f, 1.00f, 1.00f, 1f), headWorld: headW, hairSpikes01: Mathf.Clamp01(u * 2.4f));

                if (host.KnifeSpawned)
                {
                    float kx = Mathf.Lerp(tohnoX - 0.42f, tohnoX - 0.26f, u);
                    host.KnifeLocalPos = new Vector3(kx, Mathf.Lerp(heartHeightY, 1.08f, u), 0f);
                    host.UpdateKnifeTransform(dir, t * 920f);
                    Vector3 tipW = dir.Stage(host.KnifeLocalPos + new Vector3(0.14f, 0f, 0f));
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(kx - 0.56f, host.KnifeLocalPos.y, 0f)), tipW, 0.015f, 0.96f);
                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(tipW, 0.22f);
                }

                if (!cueTohnoWhirlwindFired)
                {
                    cueTohnoWhirlwindFired = true;
                    var ring = dir.SpawnFx(owner, unit, MdxGroundRing, 0.34f, new Vector3(tohnoX, 0.04f, 0f), Quaternion.identity, 1.0f, TohnoLastArcMovieChoreography.ThrowRingSilver);
                    if (ring != null) ring.Scale = 0.72f;
                    dir.PlaySfx2D(TohnoLastArcMovieChoreography.SfxLaunchWhoosh, 0.96f);
                    FollowCamera.Shake(1.45f, 0.12f);
                }

                host.CollectActorRenderers(tohno);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: 0.44f, vignette: 0.70f,
                    flash: 0f, bgDark: 0.48f, embers: 0f, inkAge: -1f, phase: t, coolPalette: true);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.28f, 1.12f, -3.55f), new Vector3(tohnoX - 0.22f, 1.10f, -3.28f), ease));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.16f, 1.08f, 0.0f), new Vector3(tohnoX - 0.12f, 1.06f, 0.0f), ease));
                fc.Fov = Mathf.Lerp(38.5f, 36.2f, ease);
                fc.RollDeg = Mathf.Lerp(-2.4f, -3.8f, ease);
                fc.BgmDuck = 0.10f;
                fc.RimSuppress = 0.28f;
                fc.StudioKeyBoost = 0.48f;
                return 9;
            }

            // BEAT 3 (3.68..3.92 s): REF IMAGE 2 — SUPERSONIC 360° HORIZONTAL-SLICE SPIN-BLUR TORNADO!
            if (t < TM2WhirlEnd)
            {
                float lt = t - TM2WhipEnd;
                float u = Mathf.Clamp01(lt / (TM2WhirlEnd - TM2WhipEnd));
                float peakEnv = Mathf.Sin(u * Mathf.PI);
                float hopY = peakEnv * 0.12f;
                Vector3 tPos = new Vector3(Mathf.Lerp(tohnoX - 0.14f, tohnoX + 0.04f, u), hopY, 0f);
                tohnoShadowPos = tPos;

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                float tornadoClipT = Mathf.Lerp(0.52f, 0.90f, u);
                float spinRad = (180f + u * 360f) * Mathf.Deg2Rad;
                Vector3 spinLook = tPos + new Vector3(Mathf.Cos(spinRad) * 2.0f, 0f, Mathf.Sin(spinRad) * 2.0f);
                float vib = Mathf.Lerp(0.16f, 0.22f, peakEnv);
                float stepPhase = Mathf.Floor(t * 38f);

                tohno?.SampleChoreoPose("spell_three_alternate", tornadoClipT, tPos, spinLook,
                    sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(false);
                tohno?.SetMotionSmear(dir.Stage(tPos), Vector3.left,
                    squash01: 1.00f, bandShearMeters: vib, headSmear01: 0f,
                    stepPhase: stepPhase, alpha: 1f, rimColor: new Color(0.52f, 0.80f, 1.00f, 0.48f));

                EnsureTohnoSpinEcho(tohno);
                if (tohnoSpinEcho != null)
                {
                    showTohnoEcho = true;
                    Vector3 echoPosL = new Vector3(tPos.x - 0.12f, hopY * 0.78f, 0.04f);
                    float echoRadL = spinRad - 0.34f;
                    Vector3 echoLookL = echoPosL + new Vector3(Mathf.Cos(echoRadL) * 2.0f, 0f, Mathf.Sin(echoRadL) * 2.0f);
                    tohnoSpinEcho.SampleChoreoPose("spell_three_alternate", Mathf.Clamp(tornadoClipT - 0.05f, 0.50f, 0.90f), echoPosL, echoLookL,
                        sealsRemoved: true, blendSec: 0f);
                    tohnoSpinEcho.SetKnifeVisible(false);
                    tohnoSpinEcho.SetMotionSmear(dir.Stage(echoPosL), Vector3.left,
                        squash01: 1.00f, bandShearMeters: vib, headSmear01: 0f,
                        stepPhase: stepPhase + 5f, alpha: 0.58f, rimColor: new Color(0.56f, 0.82f, 1.00f, 0.44f));
                }
                if (tohnoSpinEchoR != null)
                {
                    showTohnoEcho = true;
                    Vector3 echoPosR = new Vector3(tPos.x + 0.12f, hopY * 0.78f, 0.06f);
                    float echoRadR = spinRad + 0.34f;
                    Vector3 echoLookR = echoPosR + new Vector3(Mathf.Cos(echoRadR) * 2.0f, 0f, Mathf.Sin(echoRadR) * 2.0f);
                    tohnoSpinEchoR.SampleChoreoPose("spell_three_alternate", Mathf.Clamp(tornadoClipT + 0.05f, 0.50f, 0.90f), echoPosR, echoLookR,
                        sealsRemoved: true, blendSec: 0f);
                    tohnoSpinEchoR.SetKnifeVisible(false);
                    tohnoSpinEchoR.SetMotionSmear(dir.Stage(echoPosR), Vector3.left,
                        squash01: 1.00f, bandShearMeters: vib, headSmear01: 0f,
                        stepPhase: stepPhase + 11f, alpha: 0.54f, rimColor: new Color(0.56f, 0.82f, 1.00f, 0.44f));
                }

                showWhirlStreaks = true;
                float headH = tohno != null ? Mathf.Max(1.05f, tohno.VisualHeadWorld.y - dir.Stage(tPos).y) : 1.48f;
                mansionStage.UpdateWhirlwindStreaks(dir.Stage(tPos), headH, t * 38f, 0.94f, dirSign: -1f, TohnoLastArcMovieChoreography.WhirlStreakTint,
                    headHalo01: 0.98f, steelGlint01: Mathf.SmoothStep(0f, 1f, u));

                if (host.KnifeSpawned)
                {
                    float kx = Mathf.Lerp(tohnoX - 0.26f, tPos.x - 0.04f, u);
                    host.KnifeLocalPos = new Vector3(kx, 1.04f, -0.06f);
                    host.UpdateKnifeTransform(dir, t * 1240f);
                    Vector3 tipW = dir.Stage(host.KnifeLocalPos + new Vector3(0.14f, 0f, 0f));
                    showKnifeStreak = true;
                    mansionStage.UpdateKnifeStreak(dir.Stage(new Vector3(kx - 0.68f, 1.04f, -0.06f)), tipW, 0.017f, 1.0f);
                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(tipW, 1.35f);
                }

                if (!cueTohnoTornadoFired)
                {
                    cueTohnoTornadoFired = true;
                    dir.PlaySfx2D(SfxDash, 0.96f);
                    FollowCamera.Shake(1.65f, 0.14f);
                }

                host.CollectActorRenderers(tohno);
                host.CollectActorRenderers(tohnoSpinEcho);
                host.CollectActorRenderers(tohnoSpinEchoR);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: 0.60f, vignette: 0.80f,
                    flash: 0f, bgDark: 0.64f, embers: 0f, inkAge: -1f, phase: t, coolPalette: true);

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.22f, 1.10f, -3.28f), new Vector3(tohnoX - 0.18f, 1.12f, -3.02f), u));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.12f, 1.06f, 0.0f), new Vector3(tohnoX - 0.08f, 1.08f, 0.0f), u));
                fc.Fov = Mathf.Lerp(36.2f, 34.8f, u);
                fc.RollDeg = Mathf.Lerp(-3.8f, -1.6f, u);
                fc.RimSuppress = 0.30f;
                fc.StudioKeyBoost = 0.74f;
                return 9;
            }

            // BEAT 4 (3.92..4.01 s): ANIME IMPACT FRAME — DEAD-STOP BLADE SNATCH!
            if (t < TM2ImpactEnd)
            {
                float lt = t - TM2WhirlEnd;
                float u = Mathf.Clamp01(lt / (TM2ImpactEnd - TM2WhirlEnd));
                Vector3 tPos = new Vector3(tohnoX + 0.04f, 0f, 0f);
                tohnoShadowPos = tPos;

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                tohno?.SampleChoreoPose("spell_two", 0.040f, tPos, tohnoCatchLook, sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(true);

                Vector3 liveHandW = tohno != null
                    ? (tohno.RightKnifeBone != null ? tohno.RightKnifeBone.position : tohno.VisualHandWorld)
                    : dir.Stage(new Vector3(tohnoX - 0.48f, 1.04f, -0.24f));

                if (!cueTohnoCatchFired)
                {
                    cueTohnoCatchFired = true;
                    caughtHandWorld = liveHandW;
                    host.ClearKnife(destroyImmediate: true);
                    dir.PlaySfx2D(SfxClaHit, 1.00f);
                    dir.PlaySfx2D(SfxBladeCut, 0.98f);
                    dir.PlaySfx2D(SfxDeathLine, 0.80f);
                    dir.HitStopRemaining = 0.055f;
                    dir.TriggerCrashZoom(-4.5f, 0.20f);
                    FollowCamera.Shake(2.80f, 0.22f);
                }

                showCatchWave = true;
                mansionStage.UpdateCatchShockwave(caughtHandWorld + Vector3.left * 0.12f, Vector3.right, 0.14f + u * 0.10f, 1.0f);
                showKnifeStreak = true;
                mansionStage.UpdateKnifeStreak(caughtHandWorld + new Vector3(-1.35f, 0.02f, 0.04f), caughtHandWorld + Vector3.left * 0.08f, 0.018f, 1.0f);
                showBladeGlint = true;
                mansionStage.UpdateBladeGlint(liveHandW + Vector3.left * 0.08f, fc.Position, 0.64f, 1.0f, CatchGlintTint, rollDeg: 18f);

                host.CollectActorRenderers(tohno);
                if (lt < 0.050f)
                {
                    host.SetScreenFx(impactIntensity: 1.0f, impactInvert: 1.0f, gradeTint: 0f, vignette: 0.90f,
                        flash: 0f, bgDark: 0.90f, embers: 0f, inkAge: -1f, phase: t, coolPalette: true);
                }
                else
                {
                    float fU = Mathf.Clamp01((lt - 0.050f) / 0.040f);
                    host.SetScreenFx(impactIntensity: Mathf.Lerp(0.95f, 0f, fU), impactInvert: 0f, gradeTint: 0.40f, vignette: 0.78f,
                        flash: Mathf.Lerp(0.92f, 0.12f, fU), bgDark: 0.65f, embers: 0f, inkAge: 0.56f, phase: t, coolPalette: true);
                }

                fc.Position = dir.Stage(new Vector3(tohnoX - 0.36f, 1.04f, -2.36f));
                fc.LookTarget = dir.Stage(new Vector3(tohnoX - 0.24f, 1.10f, 0.0f));
                fc.Fov = 32.8f;
                fc.RollDeg = -4.4f;
                fc.VfxTimeScale = 0.08f;
                fc.RimSuppress = 0.28f;
                fc.StudioKeyBoost = 0.86f;
                return 10;
            }

            // BEAT 5 (4.01..4.46 s): TRUE SLOW-MO DEAD-STOP SAVOR HOLD!
            if (t < TM2SlowMoEnd)
            {
                float lt = t - TM2ImpactEnd;
                float u = Mathf.Clamp01(lt / (TM2SlowMoEnd - TM2ImpactEnd));
                float ease = TohnoLastArcMovieChoreography.EaseOut(u);
                Vector3 tPos = new Vector3(Mathf.Lerp(tohnoX + 0.04f, tohnoX + 0.20f, ease), 0f, 0f);
                tohnoShadowPos = tPos;

                nanaya?.ClearMotionSmear();
                nanaya?.SetAlpha(0f);

                float catchClipT = Mathf.Lerp(0.039f, 0.046f, ease);
                tohno?.SampleChoreoPose("spell_two", catchClipT, tPos, tohnoCatchLook,
                    sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(true);

                Vector3 liveHandW = tohno != null
                    ? (tohno.RightKnifeBone != null ? tohno.RightKnifeBone.position : tohno.VisualHandWorld)
                    : dir.Stage(new Vector3(tohnoX - 0.46f, 1.04f, -0.24f));

                float slamT = Mathf.Clamp01(lt / 0.16f);
                float slamDrop = slamT > 0f && slamT < 1f
                    ? -Mathf.Sin(slamT * Mathf.PI * 1.4f) * Mathf.Exp(-slamT * 4.0f) * 0.12f
                    : 0f;
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.36f, 1.04f, -2.36f), new Vector3(tohnoX - 0.44f, 1.12f, -3.12f), ease) + Vector3.up * slamDrop);
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.24f, 1.10f, 0.0f), new Vector3(tohnoX - 0.16f, 1.10f, 0.0f), ease) + Vector3.up * (slamDrop * 0.55f));
                fc.Fov = Mathf.Lerp(32.8f, 36.2f, ease);
                fc.RollDeg = Mathf.Lerp(-4.2f, -1.8f, ease);
                fc.VfxTimeScale = 0.22f;
                fc.RimSuppress = Mathf.Lerp(0.28f, 0.20f, ease);
                fc.StudioKeyBoost = Mathf.Lerp(0.84f, 0.76f, ease);
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;

                float waveU = Mathf.Clamp01(0.18f + (lt / 0.42f) * 0.82f);
                float waveAlpha = Mathf.Clamp01(1f - Mathf.Pow(lt / 0.42f, 1.85f));
                if (waveAlpha > 0.02f)
                {
                    showCatchWave = true;
                    mansionStage.UpdateCatchShockwave(caughtHandWorld + Vector3.left * 0.12f, Vector3.right, waveU, waveAlpha);
                }

                float trailFade = Mathf.Clamp01(1f - lt / 0.28f);
                if (trailFade > 0.02f)
                {
                    showKnifeStreak = true;
                    Vector3 trailTailW = caughtHandWorld + new Vector3(-Mathf.Lerp(0.32f, 1.28f, trailFade), 0.03f, 0.04f);
                    mansionStage.UpdateKnifeStreak(trailTailW, caughtHandWorld + Vector3.left * 0.08f, Mathf.Lerp(0.004f, 0.016f, trailFade), trailFade * 0.94f);
                }

                float glintFade = Mathf.Clamp01(1f - lt / 0.36f);
                if (glintFade > 0.03f)
                {
                    showBladeGlint = true;
                    mansionStage.UpdateBladeGlint(liveHandW + Vector3.left * 0.08f, fc.Position,
                        Mathf.Lerp(0.14f, 0.56f, glintFade * glintFade), glintFade * 0.98f,
                        CatchGlintTint, rollDeg: 18f + lt * 48f);
                    showKnifeLight = true;
                    mansionStage.UpdateKnifeLight(liveHandW, glintFade * 1.50f);
                }

                host.CollectActorRenderers(tohno);
                float gradeFade = 1f - ease;
                if (gradeFade > 0.06f)
                {
                    host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f,
                        gradeTint: gradeFade * 0.52f, vignette: gradeFade * 0.72f,
                        flash: 0f, bgDark: gradeFade * 0.58f, embers: 0f, inkAge: -1f, phase: t, coolPalette: true);
                }
                return 10;
            }

            // BEAT 6 (4.46..4.76 s): PREDATOR REGRIP & UNARMED NANAYA EMERGE!
            {
                float lt = t - TM2SlowMoEnd;
                float u = Mathf.Clamp01(lt / (TM2TrueTohnoG - TM2SlowMoEnd));
                float ease = TohnoLastArcMovieChoreography.EaseOut(u);
                Vector3 tPos = new Vector3(Mathf.Lerp(tohnoX + 0.20f, tohnoX, ease), 0f, 0f);
                tohnoShadowPos = tPos;

                float regripT = Mathf.Lerp(0.046f, 0.094f, ease);
                tohno?.SampleChoreoPose("spell_two", regripT, tPos, tohnoCatchLook,
                    sealsRemoved: true, blendSec: 0f);
                tohno?.SetKnifeVisible(true);

                if (t >= TM2NanayaEmerge)
                {
                    float eU = Mathf.Clamp01((t - TM2NanayaEmerge) / 0.08f);
                    float emergeT = Mathf.Max(0f, t - TM2NanayaEmerge);
                    float slamT = Mathf.Lerp(0.42f, 0.58f, TohnoLastArcMovieChoreography.EaseOut(Mathf.Clamp01(emergeT / 0.26f)));
                    nanayaShadowAlpha = eU;
                    nanaya?.ClearMotionSmear();
                    nanaya?.SetAlpha(eU);
                    nanaya?.SampleChoreoPose("spell_slam_five", slamT, nanayaPos, tPos,
                        wrapLoop: false, blendSec: 0f);
                    nanaya?.SetKnifeVisible(false);

                    if (!cueNanayaEmergeFired)
                    {
                        cueNanayaEmergeFired = true;
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.36f, new Vector3(TrueGVictimX, 0.14f, 0f), TohnoLastArcMovieChoreography.FaceScreenRight, 1.12f);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.30f, new Vector3(TrueGVictimX, 0.72f, 0f), TohnoLastArcMovieChoreography.FaceScreenRight, 0.92f);
                        dir.PlaySfx2D(SfxDash, 0.88f);
                    }
                }
                else
                {
                    nanaya?.ClearMotionSmear();
                    nanaya?.SetAlpha(0f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.44f, 1.12f, -3.12f), new Vector3(0.14f, 1.16f, -4.45f), ease));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(tohnoX - 0.16f, 1.10f, 0.0f), new Vector3(0.10f, 1.08f, 0.0f), ease));
                fc.Fov = 36.2f;
                fc.RollDeg = Mathf.Lerp(-1.8f, -1.2f, ease);
                fc.RimSuppress = 0.22f;
                fc.StudioKeyBoost = 0.72f;
                return 10;
            }
        }

        int StepTrueTohnoG(
            TohnoLastArcMovieChoreography host,
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            TohnoQteActor tohno,
            TohnoQteActor nanaya,
            float t,
            ref TohnoQteFrameCamera fc,
            ref Vector3 nanayaShadowPos,
            ref float nanayaShadowAlpha,
            ref float nanayaShadowSX,
            ref float nanayaShadowSZ,
            ref Vector3 tohnoShadowPos,
            ref float tohnoShadowAlpha)
        {
            const float wc3ToMeters = TohnoLastArcMovieChoreography.Wc3ToMeters;
            const float tohnoX = TohnoLastArcMovieChoreography.TohnoX;

            float gT = t - TM2TrueTohnoG;
            float wc3Total = 1.00f + gT;

            Vector3 fwd = Vector3.left;
            Vector3 left = Vector3.back;
            Quaternion fwdRot = TohnoLastArcMovieChoreography.FaceScreenLeft;
            Quaternion leftRot = Quaternion.LookRotation(left, Vector3.up);

            Vector3 groundAnchor = new Vector3(tohnoX, 0f, 0f);
            Vector3 groundVictim = new Vector3(TrueGVictimX, 0f, 0f);
            Vector3 casterRushed = new Vector3(TrueGRushedX, 0f, 0f);

            float rushT = Mathf.Clamp01(gT / TrueTohnoCombo.RushDuration);
            float rushU = 1f - (1f - rushT) * (1f - rushT);
            Vector3 casterNow = Vector3.Lerp(groundAnchor, casterRushed, rushU);

            dir.GlassesOffActive = true;
            dir.AllowMorphGlassesProp = false;
            tohnoShadowPos = casterNow;
            tohnoShadowAlpha = 1f;

            tohno?.ClearMotionSmear();
            tohno?.SetAlpha(1f);
            if (t < TM2Aftermath)
            {
                float execTime = TrueTohnoGComboView.SampleSpellTwoAlternateTime(Mathf.Min(wc3Total, 4.20f));
                tohno?.SampleChoreoPose("spell_two_alternate", execTime, casterNow, casterNow + fwd,
                    lockHorizontalRoot: false, sealsRemoved: true, blendSec: 0.04f);
                if (tohno != null)
                {
                    Vector3 chestLoc = tohno.VisualChestWorld - dir.ActiveStageOrigin;
                    tohnoShadowPos = new Vector3(chestLoc.x, 0f, chestLoc.z);
                }
            }
            else
            {
                // Cool Tsukihime / Melty Blood victory pose (`spell_alternate`, 0.00 -> 1.18 s):
                // Root starts angled slightly away (+Z, +18 deg) so the clip's natural ~180 deg turn spins Tohno smoothly
                // toward the camera with a cold knife-flick, left hand tucked in pocket, right hand holding Nanaya's stolen blade!
                float altLt = t - TM2Aftermath;
                float altClipT = Mathf.Clamp(altLt * 0.80f, 0f, 1.18f);
                Vector3 altLook = casterRushed + new Vector3(0.30f, 0f, 0.95f);
                tohno?.SampleChoreoPose("spell_alternate", altClipT, casterRushed, altLook,
                    wrapLoop: false, lockHorizontalRoot: true, sealsRemoved: true, blendSec: 0.24f);
                tohnoShadowPos = casterRushed;
            }
            tohno?.SetKnifeVisible(true);

            nanaya?.ClearMotionSmear();
            float victimAlpha = gT < 2.20f ? 1f : Mathf.Clamp01(1f - (gT - 2.20f) / 0.25f);
            if (victimAlpha <= 0.01f)
            {
                nanaya?.SetAlpha(0f);
                nanayaShadowAlpha = 0f;
            }
            else
            {
                nanaya?.SetAlpha(victimAlpha);
                if (gT < 0.20f)
                {
                    nanayaShadowPos = groundVictim;
                    nanayaShadowAlpha = victimAlpha;
                    nanaya?.SampleChoreoPose("spell_slam_five", 0.58f, groundVictim, groundAnchor,
                        wrapLoop: false, lockHorizontalRoot: false, blendSec: 0.04f);
                }
                else if (gT < 0.84f)
                {
                    float hit1U = Mathf.Clamp01((gT - 0.20f) / 0.30f);
                    Vector3 vPos = groundVictim + fwd * (0.10f * TohnoLastArcMovieChoreography.EaseOut(hit1U));
                    nanayaShadowPos = vPos;
                    nanayaShadowAlpha = victimAlpha;
                    nanaya?.SampleChoreoPose("stand_hit_2", Mathf.Lerp(0.02f, 0.26f, TohnoLastArcMovieChoreography.EaseOut(hit1U)), vPos, groundAnchor,
                        wrapLoop: false, lockHorizontalRoot: false, blendSec: 0.03f);
                }
                else if (gT < 1.08f)
                {
                    float hit2U = Mathf.Clamp01((gT - 0.84f) / 0.24f);
                    Vector3 vPos = Vector3.Lerp(groundVictim + fwd * 0.10f, groundVictim + fwd * 0.42f + left * 0.24f, TohnoLastArcMovieChoreography.EaseOut(hit2U));
                    nanayaShadowPos = vPos;
                    nanayaShadowAlpha = victimAlpha;
                    nanaya?.SampleChoreoPose("stand_hit_1", Mathf.Lerp(0.02f, 0.22f, hit2U), vPos, casterRushed,
                        wrapLoop: false, lockHorizontalRoot: false, blendSec: 0.02f);
                }
                else if (gT < 1.30f)
                {
                    float hit3U = Mathf.Clamp01((gT - 1.08f) / 0.22f);
                    Vector3 vPos = groundVictim + fwd * 0.42f + left * 0.24f;
                    nanayaShadowPos = vPos;
                    nanayaShadowAlpha = victimAlpha;
                    nanaya?.SampleChoreoPose("stand_hit_3", Mathf.Lerp(0.06f, 0.34f, hit3U), vPos, casterRushed,
                        wrapLoop: false, lockHorizontalRoot: false, blendSec: 0.05f);
                }
                else
                {
                    float deathT = Mathf.Lerp(0.46f, 0.80f, Mathf.Clamp01((gT - 1.30f) / 0.90f));
                    Vector3 kneelPos = casterRushed + left * 0.28f + fwd * 0.44f;
                    nanayaShadowPos = kneelPos;
                    nanayaShadowAlpha = victimAlpha * 0.85f;
                    nanayaShadowSX = 1.40f;
                    nanayaShadowSZ = 1.05f;
                    nanaya?.SampleChoreoPose("death", deathT, kneelPos, casterRushed + left * 0.44f,
                        wrapLoop: false, lockHorizontalRoot: false, blendSec: 0.05f);
                }
                nanaya?.SetKnifeVisible(false);
            }

            if (gT >= 0.20f && !cueTrueGSlash1Fired)
            {
                cueTrueGSlash1Fired = true;
                Vector3 hitPos = groundVictim + Vector3.up * (135f * wc3ToMeters);
                var slash = dir.SpawnFx(owner, unit, MdxTrueSlash1, 0.54f, hitPos, leftRot, 1.0f);
                if (slash != null) slash.Scale = 1.15f;
                var line = dir.SpawnFx(owner, unit, MdxDeathLineCyan, 0.54f, hitPos, fwdRot, 1.0f);
                if (line != null) line.Scale = 1.35f;
                var blood1 = dir.SpawnFx(owner, unit, TohnoLastArcMovieChoreography.MdxBloodSpray, 0.55f, groundVictim + Vector3.up * 0.92f, fwdRot, 1.0f);
                if (blood1 != null) blood1.Scale = 0.58f;
                dir.PlaySfx2D(SfxTrueSlash, 0.96f);
                dir.HitStopRemaining = 0.040f;
                dir.TriggerCrashZoom(-3.2f, 0.15f);
                dir.TriggerFlash(TohnoLastArcMovieChoreography.FlashRed90, TohnoLastArcMovieChoreography.FlashClear, 0.10f);
                FollowCamera.Shake(2.4f, 0.18f);
            }

            if (gT >= 0.84f && !cueTrueGSlash2Fired)
            {
                cueTrueGSlash2Fired = true;
                Vector3 hitPos = groundVictim + fwd * 0.20f + left * 0.14f + Vector3.up * 1.08f;
                var slash = dir.SpawnFx(owner, unit, MdxTrueSlash2, 0.46f, hitPos, leftRot, 1.0f);
                if (slash != null) slash.Scale = 1.15f;
                var line = dir.SpawnFx(owner, unit, MdxDeathLineCyan, 0.46f, hitPos, fwdRot, 1.0f);
                if (line != null) line.Scale = 1.35f;
                var blood2 = dir.SpawnFx(owner, unit, TohnoLastArcMovieChoreography.MdxBloodSpray, 0.65f, hitPos, fwdRot, 1.0f);
                if (blood2 != null) blood2.Scale = 0.72f;
                dir.PlaySfx2D(SfxTrueSlash, 0.98f);
                dir.HitStopRemaining = 0.046f;
                dir.TriggerCrashZoom(-3.6f, 0.16f);
                dir.TriggerFlash(TohnoLastArcMovieChoreography.FlashWhite100, TohnoLastArcMovieChoreography.FlashClear, 0.22f);
                FollowCamera.Shake(2.8f, 0.22f);
            }

            if (gT >= 1.30f && !cueTrueGCloseupFired)
            {
                cueTrueGCloseupFired = true;
                dir.PlayVoice2D(SfxVoiceThisIs, 1.00f);
                dir.TriggerFlash(TohnoLastArcMovieChoreography.FlashWhite90, TohnoLastArcMovieChoreography.FlashClear, 0.15f);
            }

            if (gT >= 1.60f && !cueTrueGGlintFired)
            {
                cueTrueGGlintFired = true;
                Vector3 glintWorld = tohno != null
                    ? tohno.VisualHandWorld + Vector3.up * 0.24f
                    : dir.Stage(casterRushed + left * (30f * wc3ToMeters) + fwd * (10f * wc3ToMeters) + Vector3.up * (287f * wc3ToMeters));
                var star = dir.SpawnFxWorld(MdxStarGlint, 0.50f, glintWorld, fwdRot, 1.0f);
                if (star != null) star.Scale = 0.40f;
            }

            if (gT >= 2.00f && !cueTrueGVoiceKillsFired)
            {
                cueTrueGVoiceKillsFired = true;
                dir.PlayVoice2D(SfxVoiceKills, 1.00f);
            }

            if (gT >= 2.20f && !cueTrueGPlungeFired)
            {
                cueTrueGPlungeFired = true;
                Vector3 shatterLocal = casterRushed + left * 0.42f + fwd * 0.48f + Vector3.up * 0.32f;
                Vector3 mistLocal = casterRushed + left * 0.30f + fwd * 0.42f + Vector3.up * 0.28f;
                var shatter = dir.SpawnFxWorld(MdxDeathShatter, 1.50f, dir.Stage(shatterLocal), fwdRot, 1.0f, playDeathImmediately: true);
                if (shatter != null) shatter.Scale = 1.65f;
                var mist = dir.SpawnFx(owner, unit, MdxBloodMist, 1.45f, mistLocal, fwdRot, 1.0f);
                if (mist != null) mist.Scale = 1.00f;
                dir.PlaySfx2D(TohnoLastArcMovieChoreography.SfxFinishBurst, 1.00f);
                dir.PlaySfx2D(SfxPlungeFlash, 0.92f);
                dir.HitStopRemaining = 0.055f;
                dir.TriggerCrashZoom(-4.0f, 0.20f);
                FollowCamera.Shake(3.8f, 0.36f);
            }

            if (gT >= 0.20f && gT < 0.26f)
            {
                host.CollectActorRenderers(tohno);
                host.CollectActorRenderers(nanaya);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: 0.62f, vignette: 0.82f,
                    flash: 0f, bgDark: 0.58f, embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
            }
            else if (gT >= 0.84f && gT < 0.885f)
            {
                host.CollectActorRenderers(tohno);
                host.CollectActorRenderers(nanaya);
                host.SetScreenFx(impactIntensity: 1.0f, impactInvert: 0f, gradeTint: 0f, vignette: 0.86f,
                    flash: 0f, bgDark: 0.82f, embers: 0f, inkAge: 0.56f, phase: t, coolPalette: true);
            }
            else if (gT >= 1.30f && gT < 2.20f)
            {
                host.CollectActorRenderers(tohno);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: 0.30f, vignette: 0.56f,
                    flash: 0f, bgDark: 0.28f, embers: 0f, inkAge: -1f, phase: t, coolPalette: true);
            }
            else if (gT >= 2.20f && gT < 2.265f)
            {
                host.CollectActorRenderers(tohno);
                host.CollectActorRenderers(nanaya);
                host.SetScreenFx(impactIntensity: 1.0f, impactInvert: 1.0f, gradeTint: 0f, vignette: 0.92f,
                    flash: gT > 2.248f ? 0.65f : 0f, bgDark: 0.92f, embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
                fc.VfxTimeScale = 0.14f;
            }
            else if (gT >= 2.265f && gT < 2.64f)
            {
                float sU = Mathf.Clamp01((gT - 2.265f) / 0.375f);
                host.CollectActorRenderers(tohno);
                host.CollectActorRenderers(nanaya);
                host.SetScreenFx(impactIntensity: 0f, impactInvert: 0f, gradeTint: Mathf.Lerp(0.54f, 0.14f, sU), vignette: Mathf.Lerp(0.76f, 0.28f, sU),
                    flash: sU < 0.14f ? (1f - sU / 0.14f) * 0.52f : 0f, bgDark: Mathf.Lerp(0.52f, 0.12f, sU), embers: 0f, inkAge: -1f, phase: t, coolPalette: false);
                fc.VfxTimeScale = Mathf.Lerp(0.36f, 0.85f, sU);
            }

            if (t >= TM2Aftermath)
            {
                // Gradual nocturnal eclipse (8.95 -> 10.45 s): real 3D Grand Foyer, chandelier, brass stair rods & sconces
                // smoothly sink into pure velvet pitch-black void, leaving ONLY unsealed Tohno in his cool `spell_alternate`
                // stance bathed in a diagonal silver moonlight shaft + carpet moon pool + drifting lunar motes,
                // then gradually extinguishing both the moonlight and Tohno into complete pitch-black darkness (10.95 -> 11.92 s)!
                float altLt = t - TM2Aftermath;
                float settleRaw = Mathf.Clamp01(altLt / 1.10f);
                float poseSettle = settleRaw * settleRaw * (3f - 2f * settleRaw);
                float rawEclipse = t < TM2EclipseStart
                    ? 0f
                    : Mathf.Clamp01((t - TM2EclipseStart) / (TM2EclipseFull - TM2EclipseStart));
                float eclipseU = rawEclipse * rawEclipse * (3f - 2f * rawEclipse);
                float rawFadeOut = t < TM2FadeOutStart
                    ? 0f
                    : Mathf.Clamp01((t - TM2FadeOutStart) / (TM2FadeOutFull - TM2FadeOutStart));
                float fadeOutU = rawFadeOut * rawFadeOut * (3f - 2f * rawFadeOut);
                if (eclipseU > 0.005f)
                    host.SetHeroMoonlightEclipse(eclipseU, dir.Stage(casterRushed), fadeOutU);
                if (fadeOutU > 0.001f)
                {
                    tohno?.SetAlpha(1f - ViewRuntimeUtils.SmoothRange01(0.86f, 0.98f, fadeOutU));
                    tohnoShadowAlpha = 1f - fadeOutU;
                }

                float moonRaw = t < TM2EclipseStart
                    ? 0f
                    : Mathf.Clamp01((t - TM2EclipseStart) / (TM2EclipseFull + 0.35f - TM2EclipseStart));
                float moonPushU = moonRaw * moonRaw * (3f - 2f * moonRaw);

                host.CurrentCrimsonAccent = Mathf.Lerp(0.36f, 0.0f, poseSettle) * (1f - eclipseU);
                Vector3 turnCam = Vector3.Lerp(
                    new Vector3(casterRushed.x - 0.62f, 0.98f, -3.10f),
                    new Vector3(casterRushed.x - 0.78f, 1.08f, -3.42f),
                    poseSettle);
                Vector3 turnLook = Vector3.Lerp(
                    new Vector3(casterRushed.x + 0.04f, 1.12f, 0.02f),
                    new Vector3(casterRushed.x + 0.04f, 1.08f, 0.02f),
                    poseSettle);
                Vector3 finalMoonCam = new Vector3(casterRushed.x - 0.96f, 1.24f, -3.86f);
                Vector3 finalMoonLook = new Vector3(casterRushed.x + 0.04f, 1.06f, 0.02f);

                fc.Position = dir.Stage(Vector3.Lerp(turnCam, finalMoonCam, moonPushU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(turnLook, finalMoonLook, moonPushU));
                fc.Fov = Mathf.Lerp(Mathf.Lerp(38.5f, 37.0f, poseSettle), 35.5f, moonPushU);
                fc.RollDeg = Mathf.Lerp(-2.2f, 0.0f, Mathf.Max(poseSettle * 0.6f, moonPushU));
                fc.RimSuppress = 0.16f * (1f - eclipseU);
                fc.StudioKeyBoost = Mathf.Lerp(0.68f, 0.86f, eclipseU);
                fc.SmoothRate = dir.IsPaused ? 0f : 7f;
                return 16;
            }

            float aoaDeg;
            float distWc3;
            float hFovDeg;
            float zWc3;
            float rotOffsetDeg;
            float rollDeg;
            Vector3 anchorLocal;
            int cutId;

            if (gT < 0.74f)
            {
                cutId = 12;
                anchorLocal = Vector3.Lerp(casterNow, groundVictim, 0.48f);
                aoaDeg = 342f;
                distWc3 = 385f;
                hFovDeg = Mathf.Lerp(70f, 82f, Mathf.Clamp01(gT / 0.74f));
                zWc3 = Mathf.Lerp(142f, 158f, Mathf.Clamp01(gT / 0.50f));
                rotOffsetDeg = 278f;
                rollDeg = -6.5f;
                host.CurrentCrimsonAccent = gT >= 0.20f ? 0.78f : 0.30f;
                fc.StudioKeyBoost = 0.72f;
                fc.RimSuppress = 0.22f;
            }
            else if (gT < 1.30f)
            {
                cutId = 13;
                float st = gT - 0.74f;
                anchorLocal = Vector3.Lerp(casterRushed, groundVictim + fwd * 0.28f, 0.52f);
                aoaDeg = 348f;
                distWc3 = 445f;
                hFovDeg = 68f;
                zWc3 = Mathf.Lerp(122f, 134f, Mathf.Clamp01(st / 0.50f));
                rotOffsetDeg = 266f;
                rollDeg = 2.5f;
                host.CurrentCrimsonAccent = gT >= 0.84f ? 0.65f : 0.35f;
                fc.StudioKeyBoost = 0.72f;
                fc.RimSuppress = 0.20f;
            }
            else if (gT < 2.20f)
            {
                cutId = 14;
                float u = Mathf.Clamp01((gT - 1.30f) / 0.75f);
                anchorLocal = casterRushed - fwd * (3f * wc3ToMeters);
                aoaDeg = 353f;
                distWc3 = Mathf.Lerp(196f, 252f, u);
                hFovDeg = Mathf.Lerp(46f, 78f, u);
                zWc3 = Mathf.Lerp(248f, 294f, u);
                rotOffsetDeg = 270f;
                rollDeg = Mathf.Lerp(0f, 7.5f, u);
                host.CurrentCrimsonAccent = 0.24f;
                fc.StudioKeyBoost = 0.74f;
                fc.RimSuppress = 0.22f;
            }
            else
            {
                cutId = 15;
                anchorLocal = casterRushed - fwd * (14f * wc3ToMeters);
                aoaDeg = 351f;
                distWc3 = 385f;
                hFovDeg = 86f;
                zWc3 = 112f;
                rotOffsetDeg = 270f;
                rollDeg = 0f;
                host.CurrentCrimsonAccent = Mathf.Lerp(0.88f, 0.38f, Mathf.Clamp01((gT - 2.20f) / 1.32f));
                fc.StudioKeyBoost = 0.74f;
                fc.RimSuppress = 0.22f;
            }

            ApplyWc3Camera(dir, fwd, anchorLocal, aoaDeg, distWc3, hFovDeg, zWc3, rotOffsetDeg, rollDeg, ref fc);
            fc.SmoothRate = dir.IsPaused ? 0f : 30f;
            return cutId;
        }

        static void ApplyWc3Camera(
            TohnoQteDirectorView dir,
            Vector3 fwd,
            Vector3 anchorLocal,
            float aoaDeg,
            float distWc3,
            float hFovDeg,
            float zWc3,
            float rotOffsetDeg,
            float rollDeg,
            ref TohnoQteFrameCamera fc)
        {
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);
            float pitchDeg = (360f - aoaDeg) % 360f;
            float pitchRad = pitchDeg * Mathf.Deg2Rad;
            float rotRad = baseAngleRad + rotOffsetDeg * Mathf.Deg2Rad;
            Vector3 lookDir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            float distMeters = distWc3 * TohnoLastArcMovieChoreography.Wc3ToMeters;

            Vector3 lookLocal = new Vector3(anchorLocal.x, zWc3 * TohnoLastArcMovieChoreography.Wc3ToMeters, anchorLocal.z);
            Vector3 camLocal = lookLocal
                - lookDir * (distMeters * Mathf.Cos(pitchRad))
                + Vector3.up * (distMeters * Mathf.Sin(pitchRad));
            if (camLocal.y < 0.30f) camLocal.y = 0.30f;

            float vFovDeg = 2f * Mathf.Atan(Mathf.Tan(hFovDeg * 0.5f * Mathf.Deg2Rad) / TohnoLastArcMovieChoreography.Aspect4x3) * Mathf.Rad2Deg;
            fc.Position = dir.Stage(camLocal);
            fc.LookTarget = dir.Stage(lookLocal);
            fc.Fov = vFovDeg;
            fc.RollDeg = rollDeg;
        }

        void EnsureTohnoSpinEcho(TohnoQteActor tohnoActor)
        {
            if (tohnoActor?.Prefab == null) return;
            if (tohnoSpinEcho == null)
            {
                tohnoSpinEcho = TohnoQteActor.Spawn(tohnoActor.Prefab, "TohnoMovie_SpinEchoL", TohnoQteRigKind.Tohno, paused: false);
                if (tohnoSpinEcho != null)
                {
                    tohnoSpinEcho.StageOrigin = TohnoMansionMovieStage.StageOrigin;
                    tohnoSpinEcho.ApplyHeadGear(sealsRemoved: true);
                    tohnoSpinEcho.SetKnifeVisible(false);
                    tohnoSpinEcho.SetAlpha(0f);
                }
            }
            if (tohnoSpinEchoR == null)
            {
                tohnoSpinEchoR = TohnoQteActor.Spawn(tohnoActor.Prefab, "TohnoMovie_SpinEchoR", TohnoQteRigKind.Tohno, paused: false);
                if (tohnoSpinEchoR != null)
                {
                    tohnoSpinEchoR.StageOrigin = TohnoMansionMovieStage.StageOrigin;
                    tohnoSpinEchoR.ApplyHeadGear(sealsRemoved: true);
                    tohnoSpinEchoR.SetKnifeVisible(false);
                    tohnoSpinEchoR.SetAlpha(0f);
                }
            }
        }
    }
}
