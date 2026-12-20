using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Climactic Final Phase (Act 12 <c>[R · Finisher]</c> → <see cref="TohnoQtePhase.OutroWin"/>) for Tohno Shiki's
    /// Pure Nanaya QTE trial: Nanaya hurls his spinning knife (<c>shiki knive.mdx</c>) with both duelists framed clearly
    /// under the Blood Moon, Tohno intercepts it mid-air with a crisp metallic spark, and immediately chains into Base
    /// Tohno's 1-to-1 <c>jo_fbt</c> G2 (<c>Trig_YY_GYC</c> / <c>A04R</c>, <c>spell_two_alternate</c>) multi-cut execution:
    /// <list type="number">
    /// <item><b>Wide Throw &amp; Tracking</b> (both duelists visible as Nanaya whips <c>spell_throw_five</c>, then camera tracks the spinning dagger into bullet-time).</item>
    /// <item><b>Clean Mid-Air Intercept</b> (razor <c>0.13 s</c> steel glint + metallic clang + deflected knife spinning skyward, zero clutter).</item>
    /// <item><b>G2 Rush &amp; Slash #1</b> (<c>spell_two_alternate 0.06 → 0.42 s</c>, low 45° leg-cut lunge + cyan arc + <c>re1</c> + <c>YY-F1</c> + <c>0.26 s</c> freeze).</item>
    /// <item><b>Opposite-Side Cut &amp; Slash #2</b> (hard cut to <c>-X</c> broadside, <c>spell_two_alternate 0.42 → 0.58 s</c> + clean twin Death-Lines + <c>YY-F1</c> + <c>0.24 s</c> freeze).</item>
    /// <item><b>Tight Lunar-Cyan Close-Up</b> (<c>YY-FYY</c>, <c>spell_two_alternate 0.74 → 1.04 s</c> raising knife overhead + <c>0.40 s</c> freeze + pure <c>0.16 s</c> cyan glint on knife tip).</item>
    /// <item><b>Point-of-Death Execution Plunge &amp; Smooth Rise</b> (<c>YY-FYY2</c> → <c>YY-F3</c>/<c>YY-F4</c>, wide <c>-X</c> shot, <c>spell_two_alternate 1.04 → 1.85 s</c> + <c>deathanimve.mdx</c> cyan crystal shatter + <c>kuriyamaq.mdx</c> crimson mist → <c>0.34 s</c> bone-blended rise into <c>OutroWin</c>).</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoQteG2Finisher
    {
        const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        const string MdxShikiKnife = "war3mapimported/shiki knive.mdx";
        const string MdxSlashBlue = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxGroundRing = "war3mapimported/bbb.mdx";
        const string MdxSteelSparks = "war3mapimported/qqqqq.mdx";
        const string MdxRazorFlash = "war3mapimported/metal_bat_gather.mdx";
        const string MdxSonicRing = "war3mapimported/metal_bat_blink.mdx";
        const string MdxFinalBurst = "war3mapimported/supershinythingy.mdx";
        const string MdxDeathLineCyan = "war3mapimported/re1.mdx";
        const string MdxDeathLineRed = "war3mapimported/re2.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxKuriyamaMist = "war3mapimported/kuriyamaq.mdx";

        const float DimensionSlashPivotY = 0.855f;
        const float BulletTimeScale = TohnoQteDirectorView.BulletTimeAnimRate;

        const string SfxVoiceThrow = "TohnoShiki/QY_YX_R41";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        const string SfxDeathLine = "TohnoShiki/YY-GQG";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxG2Windup = "TohnoShiki/YY-F2";
        const string SfxG2Slash = "TohnoShiki/YY-F1";
        const string SfxG2VoiceThisIs = "TohnoShiki/YY-FYY";
        const string SfxG2VoiceKills = "TohnoShiki/YY-FYY2";
        const string SfxG2Shatter = "TohnoShiki/YY-F3";
        const string SfxG2Flash = "TohnoShiki/YY-F4";

        static readonly Color TohnoCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        static readonly Color NanayaViolet = new Color(0.82f, 0.26f, 1.00f, 1f);
        static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.58f, 0.96f, 1f);
        static readonly Color NanayaGhostTint = new Color(0.90f, 0.72f, 1.00f, 1f);
        static readonly Quaternion FaceMoon = Quaternion.identity;
        static readonly Quaternion FaceTohno = Quaternion.Euler(0f, 180f, 0f);

        GameObject knifeAnchorGo;
        VfxPlayer.Effect knifeFx;
        Vector3 knifeLocalPos;
        bool knifeSpawned;
        bool knifeDeflected;
        Vector3 knifeDeflectVel;

        Vector3 startTohnoPos;
        Vector3 startNanayaPos;
        int g2Step;
        int lastCameraCutIndex;
        float ghostTimer;
        bool outroBurstDone;

        public void Reset(bool destroyImmediate)
        {
            ClearKnife(destroyImmediate);
            knifeSpawned = false;
            g2Step = 0;
            lastCameraCutIndex = -1;
            ghostTimer = 0f;
            outroBurstDone = false;
        }

        public void SyncKnifeClock(float scale)
        {
            if (knifeFx != null && knifeFx.IsAlive)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.TimeScale = scale;
            }
        }

        public void OnEnterBeat12(TohnoQteDirectorView dir, UnitViews owner, Unit unit)
        {
            Reset(destroyImmediate: false);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            dir.GlassesOffActive = true;
            tohno?.SetAlpha(1f);
            nanaya?.SetAlpha(1f);

            // Continue cleanly from Act 11's ending separation without violent teleportation!
            startTohnoPos = tohno != null
                ? new Vector3(0f, 0f, Mathf.Clamp(tohno.LocalPos.z, -2.15f, -1.65f))
                : new Vector3(0f, 0f, -1.90f);
            startNanayaPos = nanaya != null
                ? new Vector3(0f, 0f, Mathf.Clamp(nanaya.LocalPos.z, 2.05f, 2.55f))
                : new Vector3(0f, 0f, 2.30f);

            tohno?.SampleChoreoPose("spell_channel_four", 0.24f, startTohnoPos, startNanayaPos, sealsRemoved: true, blendSec: 0.12f);
            nanaya?.SampleChoreoPose("spell_throw_five", 0.24f, startNanayaPos, startTohnoPos, blendSec: 0.12f);

            dir.SpawnFx(owner, unit, MdxGroundRing, 0.42f, new Vector3(startNanayaPos.x, 0.06f, startNanayaPos.z), FaceMoon, 1.15f, NanayaViolet);
            dir.PlayVoice2D(SfxVoiceThrow, 0.96f);
            dir.PlaySfx2D(SfxG2Windup, 0.78f);
            dir.Arena.TriggerImpactRipple(startNanayaPos, NanayaViolet, 1.35f);
        }

        public void OnResolved(bool isHit)
        {
            g2Step = 0;
            lastCameraCutIndex = -1;
            ghostTimer = 0f;
            if (!isHit)
                ClearKnife(destroyImmediate: false);
        }

        public void OnEnterOutroWin(TohnoQteDirectorView dir, UnitViews owner, Unit unit, bool lastFinisherWasHit, Color branchAccent)
        {
            ClearKnife(destroyImmediate: false);
            outroBurstDone = false;
            dir.GlassesOffActive = true;
            dir.TohnoActor?.SetAlpha(1f);
            dir.EnemyActor?.SetAlpha(1f);

            if (!lastFinisherWasHit)
            {
                dir.HitStopRemaining = 0.075f;
                dir.TriggerCrashZoom(-7.0f, 0.24f);
                SpawnExecutionShatterVfx(dir, owner, unit, new Vector3(0.30f, 0.96f, 3.15f), branchAccent, facingMinusXCam: false);
                dir.PlayVoice2D(SfxG2VoiceKills, 0.96f);
                dir.PlaySfx2D(SfxG2Shatter, 1.00f);
                dir.PlaySfx2D(SfxG2Flash, 0.92f);
                dir.TriggerFlash(new Color(1.00f, 0.97f, 1.00f, 0.72f), new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f), 0.28f);
                FollowCamera.Shake(3.10f, 0.24f);
            }
        }

        public void StepBeat12(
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
            Vector3 resolvedTohnoPos,
            Vector3 resolvedNanayaPos,
            Color branchAccent,
            ref TohnoQteFrameCamera fc,
            System.Action fireMissImpact)
        {
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            float t = trial.PhaseElapsed;

            if (ghostTimer > 0f && rawDt > 0f && !inHitStop)
                ghostTimer = Mathf.Max(0f, ghostTimer - rawDt);

            if (!trial.PromptResolved)
            {
                StepPreResolveKnifeThrow(dir, beat, t, phaseChanged, ref fc);
                return;
            }

            if (!resolvedWasHit)
            {
                StepMissAftermath(dir, beat, afterVisT, resolvedTohnoPos, resolvedNanayaPos, inHitStop, ref fc, fireMissImpact);
                return;
            }

            StepG2HitExecution(dir, owner, entryIndex, unit, rawDt, inHitStop, resolvedWasPerfect, afterVisT, branchAccent, ref fc);
        }

        void StepPreResolveKnifeThrow(
            TohnoQteDirectorView dir,
            in TohnoQteTrial.BeatSpec beat,
            float t,
            bool phaseChanged,
            ref TohnoQteFrameCamera fc)
        {
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            bool inBT = t >= beat.WindowStart;
            float vfxScale = inBT ? BulletTimeScale : 1.0f;

            const float throwReleaseT = 0.26f;
            float tz = startTohnoPos.z;
            float ez;

            if (t < throwReleaseT)
            {
                float windU = Mathf.Clamp01(t / throwReleaseT);
                ez = Mathf.Lerp(startNanayaPos.z, 2.38f, windU);
                // Athletic coiled knife-ready stance (never stiff waiting stand!)
                tohno?.SampleChoreoPose("spell_channel_four", Mathf.Lerp(0.24f, 0.34f, windU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.12f);
                nanaya?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.24f, 0.66f, windU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.12f);
                knifeLocalPos = new Vector3(0f, 1.40f, ez - 0.30f);
            }
            else
            {
                if (!knifeSpawned)
                {
                    knifeSpawned = true;
                    Vector3 releasePos = new Vector3(0f, 1.38f, 2.08f);
                    SpawnKnife(releasePos);
                    dir.SpawnFxWorld(MdxRazorFlash, 0.16f, dir.Stage(releasePos), FaceTohno, 0.36f, NanayaViolet);
                    dir.PlaySfx2D(SfxKnifeThrow, 1.00f);
                    dir.PlaySfx2D(SfxFlash, 0.68f);
                }

                float flyElapsed = t - throwReleaseT;
                float preBtSpan = Mathf.Max(0.05f, beat.WindowStart - throwReleaseT);
                float flyVis = flyElapsed <= preBtSpan
                    ? flyElapsed
                    : preBtSpan + (flyElapsed - preBtSpan) * BulletTimeScale;
                float maxFlyVis = preBtSpan + Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart) * BulletTimeScale;
                float flyU = Mathf.Clamp01(flyVis / Mathf.Max(0.08f, maxFlyVis));

                ez = Mathf.Lerp(2.38f, 2.48f, flyU);
                // Coiled cleanly facing Nanaya right at spell_three windup (0.36 -> 0.50 s) ready to whip straight into 0.70 s forward deflection!
                tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.36f, 0.50f, flyU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.10f);
                nanaya?.SampleChoreoPose("spell_throw_five", Mathf.Lerp(0.66f, 1.15f, flyU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.08f);

                // Spinning knife streaks cleanly from Nanaya's hand right into Tohno's forward blade height (y=1.12, z=tz+0.68)!
                knifeLocalPos = Vector3.Lerp(new Vector3(0f, 1.38f, 2.08f), new Vector3(0f, 1.12f, tz + 0.68f), flyU);
                UpdateKnifeTransform(knifeLocalPos, Quaternion.Euler(flyVis * 1450f, 180f, 0f), vfxScale);
            }

            // Wide two-shot at 0.00..0.38 s showing BOTH Nanaya throwing on the right AND Tohno poised on the left,
            // then smooth tracking push-in following the spinning dagger right up to Tohno's intercept point!
            float trackU = TohnoQteDirectorView.EaseInOutCubic(Mathf.Clamp01((t - 0.22f) / Mathf.Max(0.20f, beat.WindowEnd - 0.34f)));
            fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.85f, 1.38f, 0.25f), new Vector3(3.15f, 1.32f, -0.78f), trackU));
            fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.28f, 0.25f), new Vector3(0f, 1.26f, -1.08f), trackU));
            fc.Fov = Mathf.Lerp(48.0f, 36.5f - dir.BulletTimeBlend * 2.0f, trackU);
            fc.RollDeg = Mathf.Lerp(-1.5f, -4.0f, trackU);
            fc.SmoothRate = dir.IsPaused ? 0f : 11f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonYawDeg = 0f;
            fc.MoonPitchDeg = 8.2f;
            fc.MoonScale = 1.16f;
            fc.HasPromptWorld = true;
            fc.PromptWorldPos = dir.Stage(knifeLocalPos);
            fc.VfxTimeScale = vfxScale;
        }

        void StepG2HitExecution(
            TohnoQteDirectorView dir,
            UnitViews owner,
            int entryIndex,
            Unit unit,
            float rawDt,
            bool inHitStop,
            bool resolvedWasPerfect,
            float afterVisT,
            Color branchAccent,
            ref TohnoQteFrameCamera fc)
        {
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float vfxScale = inHitStop ? 0.02f : 1.0f;
            float tzBase = startTohnoPos.z;

            // Update deflected spinning knife flying cleanly skyward out of frame after intercept.
            if (knifeDeflected && knifeAnchorGo != null)
            {
                if (afterVisT >= 0.48f)
                {
                    ClearKnife(destroyImmediate: false);
                }
                else
                {
                    if (rawDt > 0f && !inHitStop)
                        knifeLocalPos += knifeDeflectVel * rawDt;
                    UpdateKnifeTransform(knifeLocalPos, Quaternion.Euler(afterVisT * 2400f, 52f, 75f), vfxScale);
                }
            }

            // =========================================================================
            // BEAT A (0.00 -> 0.28 s): CLEAN MID-AIR KNIFE INTERCEPT (HOLD!) -> G2 BLITZ RUSH IN
            // =========================================================================
            if (afterVisT < 0.28f)
            {
                if (afterVisT < 0.08f)
                {
                    float u = EaseOutQuad(afterVisT / 0.08f);
                    float tz = Mathf.Lerp(tzBase, tzBase + 0.24f, u);
                    float ez = 2.48f;
                    // True forward extended deflection slash (spell_three 0.50 -> 0.70 s, dz=+0.70 m, facing Nanaya cleanly!)
                    tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.50f, 0.70f, u), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.05f);
                    nanaya?.SampleChoreoPose("spell_throw_five", 1.15f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!knifeDeflected)
                    {
                        knifeLocalPos = Vector3.Lerp(knifeLocalPos, new Vector3(0f, 1.12f, tz + 0.68f), u);
                        UpdateKnifeTransform(knifeLocalPos, Quaternion.Euler(afterVisT * 1200f, 180f, 0f), vfxScale);
                    }
                    fc.Position = dir.Stage(new Vector3(3.35f, 1.24f, tz + 0.62f));
                    fc.LookTarget = dir.Stage(new Vector3(0f, 1.14f, tz + 0.45f));
                    fc.Fov = 38.0f;
                    fc.RollDeg = -3.6f;
                    fc.SmoothRate = dir.IsPaused ? 0f : 14f;
                    fc.MoonScale = 1.16f;
                    fc.VfxTimeScale = vfxScale;
                    return;
                }

                // Exact Intercept Contact Frame (0.08 s): spawns sparks RIGHT AT the flying knife & Tohno's extended blade!
                if (g2Step < 1)
                {
                    g2Step = 1;
                    knifeDeflected = true;
                    knifeDeflectVel = new Vector3(-2.0f, 7.6f, 4.4f);
                    Vector3 interceptLocal = knifeLocalPos;
                    Vector3 interceptWorld = dir.Stage(interceptLocal);
                    dir.HitStopRemaining = 0.055f;
                    dir.TriggerCrashZoom(-5.5f, 0.18f);
                    dir.SpawnFxWorld(MdxSteelSparks, 0.28f, interceptWorld, FaceMoon, 0.86f);
                    dir.SpawnFxWorld(MdxRazorFlash, 0.20f, interceptWorld, FaceMoon, 0.56f, TohnoCyan);
                    Quaternion flickRot = Quaternion.Euler(0f, 90f, -38f);
                    dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.22f, interceptLocal - flickRot * Vector3.up * (DimensionSlashPivotY * 0.88f), flickRot, 0.88f, TohnoCyan);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.34f, new Vector3(0f, 0.06f, tzBase + 0.24f), FaceMoon, 1.05f, TohnoCyan);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, tzBase + 0.24f), TohnoCyan, 1.50f);
                    dir.PlaySfx2D(SfxClaHit2, 1.00f);
                    dir.PlaySfx2D(SfxDeathLine, 0.85f);
                    dir.PlaySfx2D(SfxDash, 0.96f);
                    dir.TriggerFlash(new Color(0.55f, 0.96f, 1.00f, 0.34f), new Color(0.24f, 0.90f, 1.00f, 0f), 0.14f);
                    FollowCamera.Shake(1.75f, 0.13f);
                }

                // Hold anchored deflection stance for 0.06 s (0.08 -> 0.14 s) so blade-on-knife sparks read cleanly before the G2 blitz rush!
                float rushU = afterVisT < 0.14f ? 0f : EaseOutQuad((afterVisT - 0.14f) / 0.14f);
                float rushTz = Mathf.Lerp(tzBase + 0.24f, 1.58f, rushU);
                float rushEz = Mathf.Lerp(2.48f, 2.38f, rushU);
                if (afterVisT < 0.14f)
                    tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.70f, 0.80f, (afterVisT - 0.08f) / 0.06f), new Vector3(0f, 0f, rushTz), new Vector3(0f, 0f, rushEz), sealsRemoved: true, blendSec: 0.04f);
                else
                    tohno?.SampleChoreoPose("spell_two_alternate", Mathf.Lerp(0.08f, 0.20f, rushU), new Vector3(0f, 0f, rushTz), new Vector3(0f, 0f, rushEz), sealsRemoved: true, blendSec: 0.06f);
                nanaya?.SampleChoreoPose("stand", 0.15f, new Vector3(0f, 0f, rushEz), new Vector3(0f, 0f, rushTz), wrapLoop: true, blendSec: 0.12f);

                if (afterVisT >= 0.14f && !inHitStop && ghostTimer <= 0f)
                {
                    ghostTimer = 0.045f;
                    dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.48f, 0.22f);
                }

                float panU = TohnoQteDirectorView.EaseInOutCubic(rushU);
                fc.Position = dir.Stage(new Vector3(Mathf.Lerp(3.35f, 3.18f, panU), Mathf.Lerp(1.24f, 1.18f, panU), Mathf.Lerp(tzBase + 0.86f, 1.82f, panU)));
                fc.LookTarget = dir.Stage(new Vector3(0f, Mathf.Lerp(1.14f, 1.12f, panU), Mathf.Lerp(tzBase + 0.69f, 2.02f, panU)));
                fc.Fov = Mathf.Lerp(38.0f, 43.0f, panU);
                fc.RollDeg = Mathf.Lerp(-3.6f, 6.0f, panU);
                fc.SmoothRate = dir.IsPaused ? 0f : 16f;
                fc.MoonScale = 1.16f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // BEAT B (0.28 -> 0.72 s): G2 SLASH #1 (LOW LEG-CUT) + 0.24 s ANIME FREEZE
            // =========================================================================
            if (afterVisT < 0.72f)
            {
                if (g2Step < 2)
                {
                    g2Step = 2;
                    Vector3 slash1World = dir.Stage(new Vector3(0f, 0.92f, 2.34f));
                    dir.HitStopRemaining = 0.058f;
                    dir.TriggerCrashZoom(-5.5f, 0.20f);
                    // Clean jo_fbt YY_GYC t=1.20 s: razor cyan arc + controlled Death-Line + crisp steel sparks (ZERO white core blotch!)
                    dir.SpawnFxWorld(MdxSlashBlue, 0.34f, slash1World, Quaternion.Euler(0f, 0f, 78f), 1.55f);
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.44f, slash1World, Quaternion.Euler(0f, 0f, -14f), 1.38f);
                    dir.SpawnFxWorld(MdxRazorFlash, 0.18f, slash1World, FaceMoon, 0.48f, TohnoCyan);
                    dir.SpawnFxWorld(MdxSteelSparks, 0.26f, slash1World, FaceMoon, 0.76f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, 2.34f), CrimsonDanger, 1.60f);
                    dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.50f, 0.26f);
                    dir.PlaySfx2D(SfxG2Slash, 1.00f);
                    dir.TriggerFlash(new Color(1.00f, 0.24f, 0.28f, 0.36f), new Color(1.00f, 0.05f, 0.12f, 0f), 0.13f);
                    FollowCamera.Shake(1.90f, 0.14f);
                }

                float moveU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - 0.28f) / 0.20f));
                float tz = Mathf.Lerp(1.58f, 1.90f, moveU);
                float ez = Mathf.Lerp(2.38f, 2.48f, moveU);
                float tClip = afterVisT < 0.48f ? Mathf.Lerp(0.20f, 0.42f, (afterVisT - 0.28f) / 0.20f) : 0.42f;
                float nClip = Mathf.Clamp((afterVisT - 0.28f) * 1.15f, 0.02f, 0.14f);
                tohno?.SampleChoreoPose("spell_two_alternate", tClip, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f), sealsRemoved: true, blendSec: 0.05f);
                nanaya?.SampleChoreoPose("stand_hit_1", nClip, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, -9.0f), blendSec: 0.06f);

                float holdU = Mathf.Clamp01((afterVisT - 0.28f) / 0.44f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.18f, 1.18f, 1.85f), new Vector3(2.92f, 1.22f, 1.98f), holdU));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.08f, 2.15f));
                fc.Fov = Mathf.Lerp(43.0f, 38.5f, holdU);
                fc.RollDeg = 6.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.MoonScale = 1.18f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // BEAT C (0.72 -> 1.26 s): HARD CUT TO -X OPPOSITE SIDE + G2 SLASH #2 + FREEZE
            // =========================================================================
            if (afterVisT < 1.26f)
            {
                bool cutNow = lastCameraCutIndex != 1;
                if (cutNow)
                {
                    lastCameraCutIndex = 1;
                    dir.TrimActiveFx(0f);
                }

                if (afterVisT >= 0.84f && g2Step < 3)
                {
                    g2Step = 3;
                    Vector3 slash2World = dir.Stage(new Vector3(0.16f, 1.22f, 2.65f));
                    dir.HitStopRemaining = 0.055f;
                    dir.TriggerCrashZoom(-5.8f, 0.20f);
                    // Clean jo_fbt YY_GYC t=1.84 s: opposite-angle razor cyan arc + offset twin Death-Line cuts + sleek cyan flash!
                    dir.SpawnFxWorld(MdxSlashBlue, 0.34f, slash2World, Quaternion.Euler(0f, 180f, -80f), 1.55f);
                    dir.SpawnFxWorld(MdxDeathLineCyan, 0.44f, slash2World, Quaternion.Euler(0f, 180f, 24f), 1.38f);
                    dir.SpawnFxWorld(MdxDeathLineRed, 0.42f, slash2World + new Vector3(0f, 0.14f, 0.24f), Quaternion.Euler(0f, 180f, -22f), 1.22f);
                    dir.SpawnFxWorld(MdxRazorFlash, 0.18f, slash2World, FaceMoon, 0.48f, TohnoCyan);
                    dir.Arena.TriggerImpactRipple(new Vector3(0.20f, 0f, 2.68f), TohnoCyan, 1.80f);
                    dir.PlaySfx2D(SfxG2Slash, 1.00f);
                    dir.TriggerFlash(new Color(1.00f, 0.99f, 1.00f, 0.54f), new Color(1.00f, 1.00f, 1.00f, 0f), 0.17f);
                    FollowCamera.Shake(2.10f, 0.15f);
                }

                float tClip;
                if (afterVisT < 0.84f)
                    tClip = Mathf.Lerp(0.42f, 0.52f, (afterVisT - 0.72f) / 0.12f);
                else if (afterVisT < 0.92f)
                    tClip = Mathf.Lerp(0.52f, 0.58f, (afterVisT - 0.84f) / 0.08f);
                else if (afterVisT < 1.16f)
                    tClip = 0.58f;
                else
                    tClip = Mathf.Lerp(0.58f, 0.74f, (afterVisT - 1.16f) / 0.10f);

                float pushU = afterVisT < 0.84f ? 0f : EaseOutQuad(Mathf.Clamp01((afterVisT - 0.84f) / 0.14f));
                Vector3 nPos = Vector3.Lerp(new Vector3(0f, 0f, 2.48f), new Vector3(0.32f, 0f, 3.26f), pushU);
                tohno?.SampleChoreoPose("spell_two_alternate", tClip, new Vector3(0f, 0f, 1.90f), new Vector3(0f, 0f, 9.0f), sealsRemoved: true, blendSec: 0.05f);
                nanaya?.SampleChoreoPose("stand_hit_2", afterVisT < 0.84f ? 0.06f : 0.24f, nPos, new Vector3(0f, 0f, -9.0f), blendSec: 0.06f);

                float driftU = Mathf.Clamp01((afterVisT - 0.72f) / 0.54f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(-3.30f, 1.34f, 2.25f), new Vector3(-3.00f, 1.38f, 2.32f), driftU));
                fc.LookTarget = dir.Stage(new Vector3(0.08f, 1.24f, 2.42f));
                fc.Fov = Mathf.Lerp(36.0f, 34.0f, driftU);
                fc.RollDeg = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = cutNow;
                fc.MoonYawDeg = 0f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.18f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // BEAT D (1.26 -> 2.18 s): TIGHT MYSTIC-EYES PORTRAIT — "ЭТО И ЕСТЬ——"
            //   Raises knife straight overhead (0.74 -> 1.04 s) + 0.40 s FREEZE + razor anime tip gleam!
            // =========================================================================
            if (afterVisT < 2.18f)
            {
                bool cutNow = lastCameraCutIndex != 2;
                if (cutNow)
                {
                    lastCameraCutIndex = 2;
                    dir.TrimActiveFx(0f);
                }

                if (g2Step < 4)
                {
                    g2Step = 4;
                    dir.PlayVoice2D(SfxG2VoiceThisIs, 1.00f);
                    dir.TriggerFlash(new Color(1.00f, 1.00f, 1.00f, 0.30f), new Color(1.00f, 1.00f, 1.00f, 0f), 0.13f);
                }

                float tClip;
                if (afterVisT < 1.58f)
                    tClip = Mathf.Lerp(0.74f, 1.04f, (afterVisT - 1.26f) / 0.32f);
                else if (afterVisT < 1.98f)
                    tClip = 1.04f;
                else
                    tClip = Mathf.Lerp(1.04f, 1.24f, (afterVisT - 1.98f) / 0.20f);

                tohno?.SampleChoreoPose("spell_two_alternate", tClip, new Vector3(0f, 0f, 1.90f), new Vector3(0f, 0f, 9.0f), sealsRemoved: true, blendSec: 0.04f);
                nanaya?.SampleChoreoPose("stand_hit_2", 0.24f, new Vector3(0.32f, 0f, 3.26f), new Vector3(0f, 0f, -9.0f), blendSec: 0.04f);

                if (afterVisT >= 1.58f && g2Step < 5)
                {
                    g2Step = 5;
                    // Razor-thin cyan anime star gleam right on the raised knife tip (100% crisp, leaves the actual blade fully visible!)
                    Vector3 knifeTipWorld = tohno != null ? tohno.VisualHandWorld + Vector3.up * 0.16f : dir.Stage(new Vector3(0f, 2.22f, 1.96f));
                    dir.SpawnFxWorld(MdxRazorFlash, 0.28f, knifeTipWorld, FaceMoon, 0.28f, TohnoCyan);
                    Quaternion glintBar = Quaternion.Euler(0f, -90f, 90f);
                    Vector3 tipLocal = knifeTipWorld - TohnoQteArenaView.StageOrigin;
                    dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.26f, tipLocal - glintBar * Vector3.up * (DimensionSlashPivotY * 0.36f), glintBar, 0.36f, TohnoCyan);
                    dir.PlaySfx2D(SfxFlash, 0.68f);
                }

                if (afterVisT >= 1.98f && g2Step < 6)
                {
                    g2Step = 6;
                    dir.PlayVoice2D(SfxG2VoiceKills, 1.00f);
                }

                float portU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - 1.26f) / 0.72f));
                Vector3 headLocal = new Vector3(0f, 1.84f, 1.90f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(-1.95f, 1.74f, 2.58f), new Vector3(-2.18f, 1.92f, 2.50f), portU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(headLocal + new Vector3(0f, 0.10f, 0f), headLocal + new Vector3(0f, 0.26f, 0f), portU));
                fc.Fov = Mathf.Lerp(36.0f, 40.5f, portU);
                fc.RollDeg = Mathf.Lerp(0f, 5.5f, portU);
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = cutNow;
                fc.MoonYawDeg = -10f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.15f;
                fc.MoonDim = 0.65f;
                fc.VfxTimeScale = vfxScale;
                return;
            }

            // =========================================================================
            // BEAT E (2.18 -> 3.55 s): WIDE -X EXECUTION PLUNGE — "ЭТО И ЗНАЧИТ — «УБИТЬ»...!"
            //   Dramatic silhouette contrast: Tohno plunges through while Nanaya arches backward tall,
            //   then Tohno rises upright in icy-cyan rim light while Nanaya collapses behind him (NEVER double-kneel!)
            // =========================================================================
            {
                bool cutNow = lastCameraCutIndex != 3;
                if (cutNow)
                {
                    lastCameraCutIndex = 3;
                    dir.TrimActiveFx(0f);
                }

                float plungeU = EaseOutQuad(Mathf.Clamp01((afterVisT - 2.18f) / 0.18f));
                float tz = Mathf.Lerp(1.90f, 2.16f, plungeU);

                if (afterVisT < 2.68f)
                {
                    float tClip = afterVisT < 2.36f
                        ? Mathf.Lerp(1.24f, 1.48f, plungeU)
                        : Mathf.Lerp(1.48f, 1.72f, Mathf.Clamp01((afterVisT - 2.36f) / 0.32f));
                    tohno?.SampleChoreoPose("spell_two_alternate", tClip, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f), sealsRemoved: true, blendSec: 0.04f);
                }
                else
                {
                    // Tohno already rises tall and composed while Nanaya collapses downward behind him!
                    tohno?.SampleChoreoPose("stand_alternate", (afterVisT - 2.68f) * 0.85f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f), wrapLoop: true, sealsRemoved: true, blendSec: 0.32f);
                }

                Vector3 nanayaPos = new Vector3(0.30f, 0f, 3.22f);
                if (afterVisT < 2.36f)
                    nanaya?.SampleChoreoPose("stand_hit_2", 0.24f, nanayaPos, new Vector3(0f, 0f, -9.0f), blendSec: 0.05f);
                else if (afterVisT < 2.68f)
                    nanaya?.SampleChoreoPose("death", Mathf.Lerp(0.04f, 0.24f, (afterVisT - 2.36f) / 0.32f), nanayaPos, new Vector3(0f, 0f, -9.0f), blendSec: 0.06f);
                else
                    nanaya?.SampleChoreoPose("death", 0.24f + (afterVisT - 2.68f) * 0.85f, nanayaPos, new Vector3(0f, 0f, -9.0f), blendSec: 0.08f);

                if (afterVisT >= 2.36f && g2Step < 7)
                {
                    g2Step = 7;
                    dir.HitStopRemaining = 0.085f;
                    dir.TriggerCrashZoom(-8.0f, 0.28f);
                    SpawnExecutionShatterVfx(dir, owner, unit, new Vector3(0.30f, 1.02f, 3.22f), branchAccent, facingMinusXCam: true);
                    dir.Arena.TriggerImpactRipple(new Vector3(0.30f, 0f, 3.22f), TohnoCyan, 2.20f);
                    dir.PlaySfx2D(SfxG2Shatter, 1.00f);
                    dir.PlaySfx2D(SfxG2Flash, 0.96f);
                    dir.PlaySfx2D(SfxDeathLine, 0.92f);
                    dir.TriggerFlash(
                        resolvedWasPerfect ? new Color(1.00f, 0.98f, 1.00f, 0.74f) : new Color(0.95f, 0.98f, 1.00f, 0.64f),
                        new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                        0.28f);
                    FollowCamera.Shake(3.50f, 0.26f);
                }

                float endU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - 2.18f) / 0.96f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(-4.25f, 1.24f, 2.58f), new Vector3(-4.72f, 1.30f, 2.52f), endU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.14f, 1.10f, 2.66f), new Vector3(0.12f, 1.18f, 2.62f), endU));
                fc.Fov = Mathf.Lerp(41.0f, 44.2f, endU);
                fc.RollDeg = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.SnapImmediate = cutNow;
                fc.MoonYawDeg = 0f;
                fc.MoonPitchDeg = 8.0f;
                fc.MoonScale = 1.20f;
                fc.MoonDim = 1.0f;
                fc.VfxTimeScale = vfxScale;
            }
        }

        void StepMissAftermath(
            TohnoQteDirectorView dir,
            in TohnoQteTrial.BeatSpec beat,
            float afterVisT,
            Vector3 resolvedTohnoPos,
            Vector3 resolvedNanayaPos,
            bool inHitStop,
            ref TohnoQteFrameCamera fc,
            System.Action fireMissImpact)
        {
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            const float contactDur = 0.085f;
            float followSpan = Mathf.Max(0.26f, Mathf.Min(beat.AftermathDuration, 0.78f) - contactDur - 0.06f);
            float tStartZ = resolvedTohnoPos.z;
            float nStartZ = resolvedNanayaPos.z;

            if (afterVisT < contactDur)
            {
                tohno?.SampleChoreoPose("stand_alternate", 0.25f, new Vector3(0f, 0f, tStartZ), new Vector3(0f, 0f, nStartZ), sealsRemoved: true, blendSec: 0.08f);
                nanaya?.SampleChoreoPose("spell_throw_five", 1.15f, new Vector3(0f, 0f, nStartZ), new Vector3(0f, 0f, tStartZ), blendSec: 0.08f);
            }
            else
            {
                float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                float tz = Mathf.Lerp(tStartZ, -2.55f, fU);
                float ez = Mathf.Lerp(nStartZ, 1.65f, fU);
                tohno?.SampleChoreoPose("stand_hit_2", 0.02f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.07f);
                nanaya?.SampleChoreoPose("spell_slam_three", Mathf.Lerp(0.14f, 0.44f, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.08f);
                if (g2Step < 1)
                {
                    g2Step = 1;
                    fireMissImpact?.Invoke();
                }
            }

            fc.Position = dir.Stage(new Vector3(3.45f, 1.26f, -1.10f));
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.16f, -1.35f));
            fc.Fov = 42f;
            fc.RollDeg = 5.2f;
            fc.SmoothRate = dir.IsPaused ? 0f : 12f;
            fc.MoonPitchDeg = 8.0f;
            fc.MoonScale = 1.16f;
            fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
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
            Vector3 beatStartTohnoPos,
            Vector3 beatStartNanayaPos,
            ref TohnoQteFrameCamera fc)
        {
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float u = Mathf.Clamp01(t / Mathf.Max(0.1f, dur));

            if (lastFinisherWasHit)
            {
                // Seamless victorious continuation: Tohno stands tall in crisp cyan rim light while Nanaya dissolves behind him!
                Vector3 tPos = new Vector3(0f, 0f, 2.16f);
                Vector3 nPos = new Vector3(0.30f, 0f, 3.22f);
                tohno?.SampleChoreoPose("stand_alternate", (0.55f + t) * 0.85f, tPos, new Vector3(0f, 0f, 9.0f), wrapLoop: true, sealsRemoved: true, blendSec: 0.22f);
                nanaya?.SampleChoreoPose("death", 0.88f + t * 0.35f, nPos, new Vector3(0f, 0f, -9.0f), blendSec: 0.08f);

                if (!outroBurstDone && t >= 0.14f)
                {
                    outroBurstDone = true;
                    dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.90f, new Vector3(0.30f, 0.65f, 3.22f), FaceMoon, 1.50f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.80f, new Vector3(0.30f, 0.14f, 3.22f), FaceMoon, 1.35f);
                }

                float eAlpha = t < 0.08f ? 1f : 1f - Mathf.Clamp01((t - 0.08f) / 0.78f);
                nanaya?.SetAlpha(eAlpha, eAlpha < 0.99f ? NanayaGhostTint : (Color?)null);

                float camU = TohnoQteDirectorView.EaseOutCubic(u);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(-4.72f, 1.30f, 2.52f), new Vector3(-5.25f, 1.38f, 2.40f), camU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0.12f, 1.18f, 2.62f), new Vector3(0.08f, 1.26f, 2.50f), camU));
                fc.Fov = Mathf.Lerp(44.2f, 46.8f, camU);
                fc.RollDeg = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 8f;
                fc.SnapImmediate = false;
                fc.MoonYawDeg = 0f;
                fc.MoonPitchDeg = 8.0f;
                fc.MoonScale = 1.18f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
            else
            {
                float passU = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.42f));
                float tz = Mathf.Lerp(beatStartTohnoPos.z, 2.15f, passU);
                float ez = Mathf.Lerp(beatStartNanayaPos.z, 3.15f, passU);
                if (t < 0.48f)
                    tohno?.SampleChoreoPose("spell_two_alternate", Mathf.Lerp(1.24f, 1.85f, t / 0.48f), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f), sealsRemoved: true, blendSec: 0.10f);
                else
                    tohno?.SampleChoreoPose("stand_alternate", (t - 0.48f) * 0.90f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 9.0f), wrapLoop: true, sealsRemoved: true, blendSec: 0.30f);

                nanaya?.SampleChoreoPose("death", 0.12f + t * 1.10f, new Vector3(0.28f, 0f, ez), new Vector3(0f, 0f, -9.0f), blendSec: 0.08f);
                float eAlpha = t < 0.55f ? 1f : 1f - Mathf.Clamp01((t - 0.55f) / 0.80f);
                nanaya?.SetAlpha(eAlpha, eAlpha < 0.99f ? NanayaGhostTint : (Color?)null);

                float camU = TohnoQteDirectorView.EaseOutCubic(u);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.35f, 1.24f, 2.15f), new Vector3(5.05f, 1.32f, 2.25f), camU));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 2.35f));
                fc.Fov = Mathf.Lerp(43.5f, 46.5f, camU);
                fc.RollDeg = 0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 8f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonPitchDeg = 8.0f;
                fc.MoonScale = 1.16f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        static void SpawnExecutionShatterVfx(
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            Vector3 centerLocal,
            Color branchAccent,
            bool facingMinusXCam)
        {
            Vector3 centerWorld = TohnoQteArenaView.StageOrigin + centerLocal;
            float slashYaw = facingMinusXCam ? -90f : 90f;
            Quaternion rotA = Quaternion.Euler(0f, slashYaw, 30f);
            Quaternion rotB = Quaternion.Euler(0f, slashYaw, -34f);

            // Clean Tsukihime Point-of-Death shatter: crimson mist + crossed spatial beams + offset twin razor Death-Lines + sonic shockwave + sleek silvery rays!
            dir.SpawnFxWorld(MdxKuriyamaMist, 0.88f, centerWorld, FaceMoon, 0.65f);
            dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.62f, centerLocal - rotA * Vector3.up * (DimensionSlashPivotY * 1.60f), rotA, 1.60f, branchAccent);
            dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.62f, centerLocal - rotB * Vector3.up * (DimensionSlashPivotY * 1.50f), rotB, 1.50f, TohnoCyan);
            dir.SpawnFxWorld(MdxSonicRing, 0.34f, centerWorld, Quaternion.Euler(0f, slashYaw, 0f), 1.00f, TohnoCyan);
            dir.SpawnFxWorld(MdxFinalBurst, 0.36f, centerWorld, FaceMoon, 0.36f, TohnoCyan);
            dir.SpawnFxWorld(MdxDeathLineCyan, 0.72f, centerWorld, FaceMoon, 1.48f);
            dir.SpawnFxWorld(MdxDeathLineRed, 0.72f, centerWorld + new Vector3(0f, 0.16f, 0.24f), Quaternion.Euler(0f, 0f, 22f), 1.32f);
            dir.SpawnFx(owner, unit, MdxGroundRing, 0.56f, new Vector3(centerLocal.x, 0.06f, centerLocal.z), FaceMoon, 1.80f, TohnoCyan);
        }

        void SpawnKnife(Vector3 startLocal)
        {
            ClearKnife(destroyImmediate: false);
            knifeDeflected = false;
            knifeLocalPos = startLocal;
            knifeAnchorGo = new GameObject("TohnoQteFinalKnife") { hideFlags = HideFlags.DontSave };
            knifeAnchorGo.transform.position = TohnoQteArenaView.StageOrigin + startLocal;
            knifeAnchorGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            knifeFx = VfxPlayer.Play(MdxShikiKnife, knifeAnchorGo.transform.position, knifeAnchorGo.transform.rotation);
            if (knifeFx != null)
            {
                knifeFx.HasBoundClock = false;
                knifeFx.Attachment = knifeAnchorGo.transform;
                knifeFx.SetUniformScale(2.05f);
            }
        }

        void UpdateKnifeTransform(Vector3 localPos, Quaternion rot, float timeScale)
        {
            if (knifeAnchorGo == null) return;
            knifeAnchorGo.transform.position = TohnoQteArenaView.StageOrigin + localPos;
            knifeAnchorGo.transform.rotation = rot;
            if (knifeFx != null && knifeFx.IsAlive) knifeFx.TimeScale = timeScale;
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

        static float EaseOutQuad(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x);
        }
    }
}
