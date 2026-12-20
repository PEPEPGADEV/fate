using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Shared constants, calibrated VFX spawn helpers, actor/camera state, and flowing Intro / OutroFail /
    /// Defense / Offense beat engines shared between <see cref="TohnoQteNanayaChoreography"/> (player = Tohno)
    /// and <see cref="TohnoQteTohnoChoreography"/> (player = Nanaya).
    /// </summary>
    internal static class TohnoQteChoreographyShared
    {
        // Audited clean WC3 MDX VFX paths (Assets/Art/VfxWc3/Resources/wc3/)
        public const string MdxMysticEyeIris = "war3mapimported/-!shikieye3!-.mdx";
        public const string MdxBlackBlink = "war3mapimported/blackblink.mdx";
        public const string MdxMirrorBurst = "war3mapimported/wos_mdx_effect_mirrorimage_black.mdx";
        public const string MdxSlashBlue = "war3mapimported/e_basicstrike_blue.mdx";
        public const string MdxSlashNanaya = "war3mapimported/basicstrikenanaya.mdx";
        public const string MdxCoarseBlue = "war3mapimported/coarse slash blue.mdx";
        public const string MdxCoarseViolet = "war3mapimported/coarse slash zi2.mdx";
        public const string MdxFlurryTohno = "war3mapimported/shikindg.mdx";
        public const string MdxFlurryNanaya = "war3mapimported/shikindg2.mdx";
        public const string MdxGroundRing = "war3mapimported/bbb.mdx";
        public const string MdxSteelSparks = "war3mapimported/qqqqq.mdx";
        public const string MdxRazorFlash = "war3mapimported/metal_bat_gather.mdx";
        public const string MdxSonicRing = "war3mapimported/metal_bat_blink.mdx";
        public const string MdxDeathLineCyan = "war3mapimported/re1.mdx";
        public const string MdxDeathLineRed = "war3mapimported/re2.mdx";
        public const string MdxCutViolet = "war3mapimported/re211.mdx";
        public const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        public const string MdxBloodSlash = "war3mapimported/phantomassassin_c1.mdx";

        // Calibrated MDX pivot / lead offsets & bullet-time animation rate
        public const float DimensionSlashPivotY = 0.855f;
        public const float CoarseBlueBeamLead = 1.25f;
        public const float CoarseVioletBeamLead = 1.15f;
        public const float BulletTimeScale = TohnoQteDirectorView.BulletTimeAnimRate;

        // Verified jo_fbt Audio (Assets/Art/Audio/Resources/Audio/TohnoShiki/)
        public const string SfxVoiceG4Start = "TohnoShiki/QY_YX_HG1";
        public const string SfxVoiceQ1 = "TohnoShiki/QY_YX_Q1";
        public const string SfxVoiceQ3 = "TohnoShiki/QY_YX_Q3";
        public const string SfxVoiceQ4 = "TohnoShiki/QY_YX_Q4";
        public const string SfxVoiceW = "TohnoShiki/QY_YX_W";
        public const string SfxVoiceAmbush = "TohnoShiki/QY_YX_W2";
        public const string SfxVoiceR42 = "TohnoShiki/QY_YX_R42";
        public const string SfxTohnoQ = "TohnoShiki/YY-Q";
        public const string SfxTohnoW = "TohnoShiki/YY-W";
        public const string SfxTohnoD = "TohnoShiki/YY-D";
        public const string SfxTohnoAwaken = "TohnoShiki/YY-FYY";
        public const string SfxTohnoWinVoice = "TohnoShiki/YY-FYY2";
        public const string SfxDash = "TohnoShiki/LTL-SC";
        public const string SfxQuickWhoosh = "TohnoShiki/4D-Q";
        public const string SfxBladeCut = "TohnoShiki/214-KJ";
        public const string SfxSlashHit1 = "TohnoShiki/YY-W2";
        public const string SfxSlashHit2 = "TohnoShiki/QY-W2";
        public const string SfxStrikeCrisp = "TohnoShiki/YY-D1";
        public const string SfxClaHit = "TohnoShiki/QY-ClaHit";
        public const string SfxClaHit2 = "TohnoShiki/QY-ClaHit2";
        public const string SfxClaHit18 = "TohnoShiki/QY-ClaHit18";
        public const string SfxClaHit21 = "TohnoShiki/QY-ClaHit21";
        public const string SfxClaHit22 = "TohnoShiki/QY-ClaHit22";
        public const string SfxClaHit23 = "TohnoShiki/QY-ClaHit23";
        public const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        public const string SfxNanayaCut = "TohnoShiki/QY-F";
        public const string SfxFlash = "TohnoShiki/YY-EXG";
        public const string SfxDeathLine = "TohnoShiki/YY-GQG";
        public const string SfxFailFlash = "TohnoShiki/YY-F4";
        public const string SfxHeavyGraze = "TohnoShiki/ZQ";

        public static readonly Color TohnoCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        public static readonly Color SteelSilver = new Color(0.86f, 0.94f, 1.00f, 1f);
        public static readonly Color NanayaViolet = new Color(0.84f, 0.28f, 1.00f, 1f);
        public static readonly Color CrimsonDanger = new Color(1.00f, 0.14f, 0.26f, 1f);
        public static readonly Color TohnoGhostTint = new Color(0.82f, 0.95f, 1.00f, 1f);
        public static readonly Color TohnoGhostGlow = new Color(0.18f, 0.58f, 0.96f, 1f);
        public static readonly Color NanayaGhostTint = new Color(0.92f, 0.74f, 1.00f, 1f);
        public static readonly Color NanayaGhostGlow = new Color(0.48f, 0.16f, 0.86f, 1f);

        public static readonly Quaternion FaceRight = Quaternion.identity;
        public static readonly Quaternion FaceLeft = Quaternion.Euler(0f, 180f, 0f);

        public struct BeatImpactRequest
        {
            public bool ShouldFire;
            public bool IsHit;
            public bool IsPerfect;
            public float HitStopDur;
        }

        public struct ChoreoProfile
        {
            public bool PlayerIsTohno;
            public TohnoQtePhase SealsOffStartPhase;
            public Color PlayerGhostTint;
            public Color PlayerGhostGlow;
            public Color EnemyGhostTint;
            public Color EnemyGhostGlow;
            public float DefApproachRate;
            public float DefGuardBlendSec;
            public float DefCamPushScale;
            public float DefPreSmoothRate;
            public float DefPostSmoothRate;
            public float DefRecoilRate;
            public float OffApproachRate;
            public float OffSmoothRate;
            public float OffRecoilRate;
            public float OffMissHoldOffset;
            public string OutroFailEnemyClip;
            public float OutroFailEnemyStart;
            public float OutroFailEnemyRate;
        }

        public struct IntroSpec
        {
            public bool EmergeIsPlayer;
            public float WalkZFrom;
            public float WalkZTo;
            public float WalkEndT;
            public float EmergeInitZ;
            public float EmergeT;
            public float EmergeAlphaDur;
            public float EmergeStepFrom;
            public float EmergeStepTo;
            public string EmergeClip;
            public float EmergeClipStart;
            public float EmergeClipRate;
            public Quaternion EmergeFxRot;
            public string VoicePath;
            public float VoiceVol;
            public string OptionalSfxPath;
            public float OptionalSfxVol;
            public float RippleScale;
            public float PullDur;
            public Vector3 CamStart;
            public Vector3 CamEnd;
            public Vector3 LookStart;
            public Vector3 LookEnd;
            public float FovStart;
            public float FovEnd;
            public float RollStart;
            public Color EmergeGhostTint;
            public Color RippleColor;
        }

        public struct SharedBeatState
        {
            public Vector3 BeatStartPlayerPos;
            public Vector3 BeatStartEnemyPos;
            public Vector3 ResolvedPlayerPos;
            public Vector3 ResolvedEnemyPos;
            public float LastPlayerClipTime;
            public float LastEnemyClipTime;
            public float ResolvedPlayerClipTime;
            public float ResolvedEnemyClipTime;
            public bool HasResolvedPose;
            public bool ResolvedWasHit;
            public bool ResolvedWasPerfect;
            public float AfterVisT;
            public float GhostTimer;
            public bool ImpactFired;
        }

        public static float WarpPreResolveTime(float elapsed, float windowStart) =>
            elapsed <= windowStart ? elapsed : windowStart + (elapsed - windowStart) * BulletTimeScale;

        public static void DestroyQteObj(Object obj, bool immediate)
        {
            if (obj == null) return;
            if (immediate) Object.DestroyImmediate(obj);
            else ViewRuntimeUtils.DestroySafe(obj);
        }

        public static void SpawnTohnoCrescent(TohnoQteDirectorView dir, Vector3 worldPos, float yawDeg, float rollDeg, float scale) =>
            dir.SpawnFxWorld(MdxSlashBlue, 0.34f, worldPos, Quaternion.Euler(0f, yawDeg, rollDeg), scale);

        public static void SpawnNanayaCrescent(TohnoQteDirectorView dir, Vector3 worldPos, float yawDeg, float rollDeg, float scale, float duration = 0.34f) =>
            dir.SpawnFxWorld(MdxSlashNanaya, duration, worldPos, Quaternion.Euler(0f, yawDeg, rollDeg), scale);

        public static void SpawnTohnoPierceBeam(TohnoQteDirectorView dir, Vector3 localPos, Quaternion rot, float scale)
        {
            Vector3 origin = localPos + (rot * Vector3.forward) * (CoarseBlueBeamLead * scale);
            dir.SpawnFxWorld(MdxCoarseBlue, 0.34f, TohnoQteArenaView.StageOrigin + origin, rot * Quaternion.Euler(0f, 0f, 90f), scale);
        }

        public static void SpawnNanayaPierceBeam(TohnoQteDirectorView dir, Vector3 localPos, Quaternion rot, float scale)
        {
            Vector3 origin = localPos + (rot * Vector3.forward) * (CoarseVioletBeamLead * scale);
            dir.SpawnFxWorld(MdxCoarseViolet, 0.34f, TohnoQteArenaView.StageOrigin + origin, rot * Quaternion.Euler(0f, 0f, 90f), scale);
        }

        public static void SpawnFlashBar(TohnoQteDirectorView dir, UnitViews owner, Unit unit, Vector3 centerLocal, float yawDeg, float rollDeg, float scale, Color tint)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, rollDeg);
            dir.SpawnFx(owner, unit, MdxDimensionSlash, 0.24f, centerLocal - rot * Vector3.up * (DimensionSlashPivotY * scale), rot, scale, tint);
        }

        public static void StepIntro(
            in IntroSpec spec,
            TohnoQteDirectorView dir,
            UnitViews owner,
            Unit unit,
            float t,
            bool phaseChanged,
            ref bool cue1Done,
            ref TohnoQteFrameCamera fc)
        {
            var walkActor = spec.EmergeIsPlayer ? dir.EnemyActor : dir.TohnoActor;
            var emergeActor = spec.EmergeIsPlayer ? dir.TohnoActor : dir.EnemyActor;

            float walkU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.62f));
            float walkZ = Mathf.Lerp(spec.WalkZFrom, spec.WalkZTo, walkU);
            float emergeZ = spec.EmergeInitZ;

            if (t < spec.WalkEndT)
                walkActor?.SampleChoreoPose("walk", t * 1.45f, new Vector3(0f, 0f, walkZ), new Vector3(0f, 0f, emergeZ), wrapLoop: true, sealsRemoved: false, blendSec: 0.08f);
            else
                walkActor?.SampleChoreoPose("spell_channel_four", 0.24f + (t - spec.WalkEndT) * 0.14f, new Vector3(0f, 0f, walkZ), new Vector3(0f, 0f, emergeZ), sealsRemoved: false, blendSec: 0.16f);

            if (t >= spec.EmergeT && !cue1Done)
            {
                cue1Done = true;
                dir.SpawnFx(owner, unit, MdxBlackBlink, 0.55f, new Vector3(0f, 0.14f, emergeZ), spec.EmergeFxRot, 1.35f);
                dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.58f, new Vector3(0f, 0.65f, emergeZ), spec.EmergeFxRot, 1.25f);
                dir.PlayVoice2D(spec.VoicePath, spec.VoiceVol);
                if (!string.IsNullOrEmpty(spec.OptionalSfxPath))
                    dir.PlaySfx2D(spec.OptionalSfxPath, spec.OptionalSfxVol);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, emergeZ), spec.RippleColor, spec.RippleScale);
            }

            float alpha = t < spec.EmergeT ? 0f : Mathf.Clamp01((t - spec.EmergeT) / spec.EmergeAlphaDur);
            emergeActor?.SetAlpha(alpha, alpha < 0.99f ? spec.EmergeGhostTint : (Color?)null);
            if (alpha > 0.01f)
            {
                float stepU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - spec.EmergeT) / 0.72f));
                emergeZ = Mathf.Lerp(spec.EmergeStepFrom, spec.EmergeStepTo, stepU);
                emergeActor?.SampleChoreoPose(spec.EmergeClip, spec.EmergeClipStart + (t - spec.EmergeT) * spec.EmergeClipRate, new Vector3(0f, 0f, emergeZ), new Vector3(0f, 0f, walkZ), blendSec: 0.14f);
            }

            float pullU = TohnoQteDirectorView.EaseInOutCubic(Mathf.Clamp01(t / spec.PullDur));
            fc.Position = dir.Stage(Vector3.Lerp(spec.CamStart, spec.CamEnd, pullU));
            fc.LookTarget = dir.Stage(Vector3.Lerp(spec.LookStart, spec.LookEnd, pullU));
            fc.Fov = Mathf.Lerp(spec.FovStart, spec.FovEnd, pullU);
            fc.RollDeg = Mathf.Lerp(spec.RollStart, 0f, pullU);
            fc.SmoothRate = dir.IsPaused ? 0f : 9f;
            fc.SnapImmediate = phaseChanged;
            fc.MoonPitchDeg = 8.4f;
            fc.MoonScale = 1.00f;
        }

        public static void StepOutroFail(
            in ChoreoProfile profile,
            TohnoQteDirectorView dir,
            float t,
            float dur,
            bool inHitStop,
            ref TohnoQteFrameCamera fc)
        {
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float u = Mathf.Clamp01(t / dur);
            float eA = inHitStop ? 0f : TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.60f));
            float pz = Mathf.Lerp(-0.75f, -2.05f, eA);
            float ez = Mathf.Lerp(0.75f, -0.25f, eA);
            player?.SampleChoreoPose("death", t * 1.05f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, 2.0f), sealsRemoved: profile.PlayerIsTohno, blendSec: 0.10f);
            enemy?.SampleChoreoPose(profile.OutroFailEnemyClip, profile.OutroFailEnemyStart + t * profile.OutroFailEnemyRate, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: !profile.PlayerIsTohno, blendSec: 0.10f);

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

        public static bool StepDefenseBeat(
            in ChoreoProfile profile,
            ref SharedBeatState state,
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, TohnoQteTrial trial,
            bool inHitStop, ref TohnoQteFrameCamera fc, out BeatImpactRequest impact,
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
            impact = default;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            bool sealsOff = trial.Phase >= profile.SealsOffStartPhase;
            bool pSeals = profile.PlayerIsTohno && sealsOff;
            bool eSeals = !profile.PlayerIsTohno && sealsOff;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float pz, ez;
                if (!inBT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(t / Mathf.Max(0.05f, beat.WindowStart));
                    pz = Mathf.Lerp(state.BeatStartPlayerPos.z, pZWin, u);
                    ez = Mathf.Lerp(state.BeatStartEnemyPos.z, eZWin, u);
                    enemy?.SampleChoreoPose(eApproachClip, visT * profile.DefApproachRate, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), wrapLoop: eApproachClip == "walk", sealsRemoved: eSeals, blendSec: 0.10f);
                    if (state.GhostTimer <= 0f)
                    {
                        state.GhostTimer = 0.085f;
                        dir.SpawnGhost(owner, entryIndex, enemy, profile.EnemyGhostTint, profile.EnemyGhostGlow, 0.36f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    pz = Mathf.Lerp(pZWin, pZWin + 0.10f, btU);
                    ez = Mathf.Lerp(eZWin, eZPreEnd, btU);
                    float eWinVis = (t - beat.WindowStart) * BulletTimeScale;
                    state.LastEnemyClipTime = eStrikeStart + eWinVis * eStrikeRate;
                    enemy?.SampleChoreoPose(eStrikeClip, state.LastEnemyClipTime, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.08f);
                }

                state.LastPlayerClipTime = pGuardStart + visT * pGuardRate;
                player?.SampleChoreoPose(pGuardClip, state.LastPlayerClipTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: profile.DefGuardBlendSec);

                float pushU = Mathf.Clamp01(t / Mathf.Max(0.1f, beat.WindowEnd));
                fc.Position = dir.Stage(Vector3.Lerp(camPos, camPos * profile.DefCamPushScale, pushU * 0.65f));
                fc.LookTarget = dir.Stage(camLook);
                fc.Fov = fov - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = roll;
                fc.SmoothRate = dir.IsPaused ? 0f : profile.DefPreSmoothRate;
                fc.MoonYawDeg = moonYaw;
                fc.MoonScale = moonScale;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - hitContactDur - hitStopDur);
                Vector3 pStart = state.HasResolvedPose ? state.ResolvedPlayerPos : new Vector3(0f, 0f, pZWin);
                Vector3 eStart = state.HasResolvedPose ? state.ResolvedEnemyPos : new Vector3(0f, 0f, eZPreEnd);

                if (state.ResolvedWasHit)
                {
                    if (state.AfterVisT < hitContactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(state.AfterVisT / hitContactDur);
                        float pz = Mathf.Lerp(pStart.z, pHitContactZ, sU);
                        float ez = Mathf.Lerp(eStart.z, eHitContactZ, sU);
                        float eFrom = Mathf.Clamp(state.ResolvedEnemyClipTime, eStrikeStart, eMissPeak);
                        player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitWind, pHitPeak, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.04f);
                        enemy?.SampleChoreoPose(eStrikeClip, Mathf.Lerp(eFrom, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((state.AfterVisT - hitContactDur) / followSpan));
                        float pz = Mathf.Lerp(pHitContactZ, pHitEndZ, fU);
                        float ez = Mathf.Lerp(eHitContactZ, eHitEndZ, fU);
                        if (!state.ImpactFired)
                        {
                            // Pose exact contact apex BEFORE firing impact so VisualHandWorld matches blade collision!
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), sealsRemoved: pSeals, blendSec: 0f);
                            enemy?.SampleChoreoPose(eStrikeClip, eMissPeak, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: eSeals, blendSec: 0f);
                            state.ImpactFired = true;
                            impact = new BeatImpactRequest { ShouldFire = true, IsHit = true, IsPerfect = state.ResolvedWasPerfect, HitStopDur = hitStopDur };
                        }
                        else if (inHitStop)
                        {
                            // Freeze true blade-contact impact frame during HitStop before recoil!
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), sealsRemoved: pSeals, blendSec: 0.02f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.02f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: eSeals, blendSec: 0.04f);
                        }
                        else
                        {
                            player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitPeak, pHitEnd, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.04f + (state.AfterVisT - hitContactDur) * profile.DefRecoilRate, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.06f);
                        }
                    }
                    fc.Position = dir.Stage(camPos * 0.94f);
                    fc.LookTarget = dir.Stage(camLook);
                    fc.Fov = fov + 1.2f;
                    fc.RollDeg = roll * 0.45f;
                }
                else
                {
                    if (state.AfterVisT < hitContactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(state.AfterVisT / hitContactDur);
                        float pz = Mathf.Lerp(pStart.z, pZWin - 0.15f, sU);
                        float ez = Mathf.Lerp(eStart.z, pZWin + 0.72f, sU);
                        player?.SampleChoreoPose(pGuardClip, pGuardStart + 0.08f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.05f);
                        enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissWind, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((state.AfterVisT - hitContactDur) / followSpan));
                        float pz = Mathf.Lerp(pZWin - 0.15f, pMissEndZ, fU);
                        float ez = Mathf.Lerp(pZWin + 0.72f, eMissEndZ, fU);
                        if (!state.ImpactFired)
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, pZWin - 0.15f), new Vector3(0f, 0f, pZWin + 0.72f), sealsRemoved: pSeals, blendSec: 0.03f);
                            enemy?.SampleChoreoPose(eMissClip, eMissPeak, new Vector3(0f, 0f, pZWin + 0.72f), new Vector3(0f, 0f, pZWin - 0.15f), sealsRemoved: eSeals, blendSec: 0f);
                            state.ImpactFired = true;
                            impact = new BeatImpactRequest { ShouldFire = true, IsHit = false, IsPerfect = false, HitStopDur = 0.056f };
                        }
                        else
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.04f + (state.AfterVisT - hitContactDur) * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissPeak, eMissEnd, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.06f);
                        }
                    }
                    fc.Position = dir.Stage(camPos * 1.04f);
                    fc.LookTarget = dir.Stage(camLook + new Vector3(0f, -0.05f, -0.25f));
                    fc.Fov = fov + 2.5f;
                    fc.RollDeg = -roll - 3.0f;
                }
                fc.SmoothRate = dir.IsPaused ? 0f : profile.DefPostSmoothRate;
                fc.MoonYawDeg = moonYaw;
                fc.MoonScale = moonScale;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
            return impact.ShouldFire;
        }

        public static bool StepOffenseBeat(
            in ChoreoProfile profile,
            ref SharedBeatState state,
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, TohnoQteTrial trial,
            bool inHitStop, ref TohnoQteFrameCamera fc, out BeatImpactRequest impact,
            string pApproachClip, string pWindowClip, float pWinStart, float pWinRate,
            string eGuardClip, float eGuardStart, float eGuardRate,
            float pZWin, float pZPreEnd, float eZWin, float eZPreEnd,
            float hitContactDur, float hitStopDur,
            string pHitClip, float pHitWind, float pHitPeak, float pHitEnd,
            float pHitContactZ, float pHitEndZ, float eHitContactZ, float eHitEndZ, string eRecoilClip,
            string eMissClip, float eMissWind, float eMissPeak, float eMissEnd,
            float pMissEndZ, float eMissEndZ,
            Vector3 camOffset, float lookLeadZ, float fov, float roll, float moonYaw, float moonScale,
            bool snapOnEnter = false)
        {
            impact = default;
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var player = dir.TohnoActor;
            var enemy = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            bool sealsOff = trial.Phase >= profile.SealsOffStartPhase;
            bool pSeals = profile.PlayerIsTohno && sealsOff;
            bool eSeals = !profile.PlayerIsTohno && sealsOff;

            float pz, ez;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                if (!inBT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(t / Mathf.Max(0.05f, beat.WindowStart));
                    pz = Mathf.Lerp(state.BeatStartPlayerPos.z, pZWin, u);
                    ez = Mathf.Lerp(state.BeatStartEnemyPos.z, eZWin, u);
                    player?.SampleChoreoPose(pApproachClip, visT * profile.OffApproachRate, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), wrapLoop: pApproachClip == "walk", sealsRemoved: pSeals, blendSec: 0.10f);
                    if (state.GhostTimer <= 0f)
                    {
                        state.GhostTimer = 0.080f;
                        dir.SpawnGhost(owner, entryIndex, player, profile.PlayerGhostTint, profile.PlayerGhostGlow, 0.38f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    pz = Mathf.Lerp(pZWin, pZPreEnd, btU);
                    ez = Mathf.Lerp(eZWin, eZPreEnd, btU);
                    float winVis = (t - beat.WindowStart) * BulletTimeScale;
                    state.LastPlayerClipTime = pWinStart + winVis * pWinRate;
                    player?.SampleChoreoPose(pWindowClip, state.LastPlayerClipTime, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.08f);
                }

                state.LastEnemyClipTime = eGuardStart + visT * eGuardRate;
                enemy?.SampleChoreoPose(eGuardClip, state.LastEnemyClipTime, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.10f);

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.24f, (pz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - hitContactDur - hitStopDur);
                Vector3 pStart = state.HasResolvedPose ? state.ResolvedPlayerPos : new Vector3(0f, 0f, pZPreEnd);
                Vector3 eStart = state.HasResolvedPose ? state.ResolvedEnemyPos : new Vector3(0f, 0f, eZPreEnd);

                if (state.ResolvedWasHit)
                {
                    if (state.AfterVisT < hitContactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(state.AfterVisT / hitContactDur);
                        pz = Mathf.Lerp(pStart.z, pHitContactZ, sU);
                        ez = Mathf.Lerp(eStart.z, eHitContactZ, sU);
                        // Start seamlessly from exact Bullet-Time frame when same clip, eliminating pose jumps on press!
                        float pFrom = pWindowClip == pHitClip ? Mathf.Clamp(state.ResolvedPlayerClipTime, pWinStart, pHitPeak - 0.04f) : pHitWind;
                        player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pFrom, pHitPeak, sU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.04f);
                        enemy?.SampleChoreoPose(eGuardClip, Mathf.Max(eGuardStart + 0.12f, state.ResolvedEnemyClipTime) + sU * 0.08f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.04f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((state.AfterVisT - hitContactDur) / followSpan));
                        pz = Mathf.Lerp(pHitContactZ, pHitEndZ, fU);
                        ez = Mathf.Lerp(eHitContactZ, eHitEndZ, fU);
                        if (!state.ImpactFired)
                        {
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), sealsRemoved: pSeals, blendSec: 0f);
                            enemy?.SampleChoreoPose(eGuardClip, eGuardStart + 0.22f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: eSeals, blendSec: 0f);
                            state.ImpactFired = true;
                            impact = new BeatImpactRequest { ShouldFire = true, IsHit = true, IsPerfect = state.ResolvedWasPerfect, HitStopDur = hitStopDur };
                        }
                        else if (inHitStop)
                        {
                            player?.SampleChoreoPose(pHitClip, pHitPeak, new Vector3(0f, 0f, pHitContactZ), new Vector3(0f, 0f, eHitContactZ), sealsRemoved: pSeals, blendSec: 0.02f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.02f, new Vector3(0f, 0f, eHitContactZ), new Vector3(0f, 0f, pHitContactZ), sealsRemoved: eSeals, blendSec: 0.04f);
                        }
                        else
                        {
                            player?.SampleChoreoPose(pHitClip, Mathf.Lerp(pHitPeak, pHitEnd, fU), new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eRecoilClip, 0.04f + (state.AfterVisT - hitContactDur) * profile.OffRecoilRate, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.06f);
                        }
                    }
                }
                else
                {
                    if (state.AfterVisT < hitContactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(state.AfterVisT / hitContactDur);
                        pz = Mathf.Lerp(pStart.z, eStart.z - 0.78f, sU);
                        ez = eStart.z;
                        player?.SampleChoreoPose(pWindowClip, pWinStart + profile.OffMissHoldOffset, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.05f);
                        enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissWind, eMissPeak, sU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((state.AfterVisT - hitContactDur) / followSpan));
                        pz = Mathf.Lerp(eStart.z - 0.78f, pMissEndZ, fU);
                        ez = Mathf.Lerp(eStart.z, eMissEndZ, fU);
                        if (!state.ImpactFired)
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.02f, new Vector3(0f, 0f, eStart.z - 0.78f), new Vector3(0f, 0f, eStart.z), sealsRemoved: pSeals, blendSec: 0.03f);
                            enemy?.SampleChoreoPose(eMissClip, eMissPeak, new Vector3(0f, 0f, eStart.z), new Vector3(0f, 0f, eStart.z - 0.78f), sealsRemoved: eSeals, blendSec: 0f);
                            state.ImpactFired = true;
                            impact = new BeatImpactRequest { ShouldFire = true, IsHit = false, IsPerfect = false, HitStopDur = 0.056f };
                        }
                        else
                        {
                            player?.SampleChoreoPose("stand_hit_2", 0.04f + (state.AfterVisT - hitContactDur) * 1.15f, new Vector3(0f, 0f, pz), new Vector3(0f, 0f, ez), sealsRemoved: pSeals, blendSec: 0.06f);
                            enemy?.SampleChoreoPose(eMissClip, Mathf.Lerp(eMissPeak, eMissEnd, fU), new Vector3(0f, 0f, ez), new Vector3(0f, 0f, pz), sealsRemoved: eSeals, blendSec: 0.06f);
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
            fc.SmoothRate = dir.IsPaused ? 0f : profile.OffSmoothRate;
            if (snapOnEnter) fc.SnapImmediate = true;
            fc.MoonYawDeg = moonYaw;
            fc.MoonScale = moonScale;
            return impact.ShouldFire;
        }
    }
}
