using Fbt.Core;
using UnityEngine;
using static Fbt.View.TohnoQteChoreographyShared;

namespace Fbt.View
{
    /// <summary>
    /// Seamless 12-act, 4-chapter, continuous-camera anime duel choreography for Tohno Shiki's Pure Nanaya
    /// QTE trial (<see cref="TohnoQteOpponent.EnemyNanaya"/>, <c>toono_shiki2.fbx</c> vs <c>qiye1.fbx</c>).
    /// <para>
    /// Built around a strict 3-tier visual escalation and continuous single-take cinematography:
    /// <list type="bullet">
    /// <item><b>Zero Puppet Snaps &amp; Flowing Cameras</b>: Every clip switch smoothly crossfades bones via
    /// <see cref="TohnoQteActor.SampleChoreoPose"/>, fighters carry their live position smoothly across beats,
    /// and cameras glide through dynamic angles (<c>+X</c> broadside, front 3/4, over-the-shoulder chase,
    /// <c>-X</c> reverse hero angle, tight orbit) — hard cuts are reserved strictly for Intro, Act 9 Mystic Eyes
    /// portrait, and Act 12 G2 director cuts.</item>
    /// <item><b>3-Tier VFX Escalation</b>: Acts 1–8 (glasses ON) use strictly cold steel &amp; shadow VFX (razor
    /// <c>0.13 s</c> metallic sparks before any red-dot bloom, correctly oriented blade arcs, thin silver cuts,
    /// miniature flurry ribbons, clean shadow blinks — ZERO Death-Lines, ZERO chest laser streaks, ZERO fuzzy
    /// dandelion balls); Act 9 removes the glasses and introduces cyan/crimson Death-Lines (<c>re1</c>/<c>re2</c>)
    /// across Acts 9–11; Act 12 hands off to <see cref="TohnoQteG2Finisher"/> (knife throw → intercept → full
    /// <c>jo_fbt</c> G2).</item>
    /// </list>
    /// </para>
    /// </summary>
    internal sealed class TohnoQteNanayaChoreography
    {
        const string SfxVoiceIntro = SfxVoiceG4Start;
        static readonly Quaternion FaceMoon = FaceRight;
        static readonly Quaternion FaceTohno = FaceLeft;

        static readonly ChoreoProfile Profile = new ChoreoProfile
        {
            PlayerIsTohno = true,
            SealsOffStartPhase = TohnoQtePhase.Beat9,
            PlayerGhostTint = TohnoGhostTint,
            PlayerGhostGlow = TohnoGhostGlow,
            EnemyGhostTint = NanayaGhostTint,
            EnemyGhostGlow = NanayaGhostGlow,
            DefApproachRate = 1.45f,
            DefGuardBlendSec = 0.11f,
            DefCamPushScale = 0.90f,
            DefPreSmoothRate = 9.5f,
            DefPostSmoothRate = 11f,
            DefRecoilRate = 1.10f,
            OffApproachRate = 1.90f,
            OffSmoothRate = 10f,
            OffRecoilRate = 1.15f,
            OffMissHoldOffset = 0.16f,
            OutroFailEnemyClip = "attack",
            OutroFailEnemyStart = 0.44f,
            OutroFailEnemyRate = 0.65f,
        };

        static readonly IntroSpec Intro = new IntroSpec
        {
            EmergeIsPlayer = false,
            WalkZFrom = -2.55f,
            WalkZTo = -1.55f,
            WalkEndT = 0.54f,
            EmergeInitZ = 2.15f,
            EmergeT = 0.28f,
            EmergeAlphaDur = 0.26f,
            EmergeStepFrom = 2.35f,
            EmergeStepTo = 1.85f,
            EmergeClip = "spell_three",
            EmergeClipStart = 0.20f,
            EmergeClipRate = 0.22f,
            EmergeFxRot = FaceTohno,
            VoicePath = SfxVoiceIntro,
            VoiceVol = 0.94f,
            RippleScale = 1.15f,
            PullDur = 1.15f,
            CamStart = new Vector3(3.15f, 1.18f, -1.65f),
            CamEnd = new Vector3(3.95f, 1.28f, 0.15f),
            LookStart = new Vector3(0f, 1.28f, -1.35f),
            LookEnd = new Vector3(0f, 1.20f, 0.15f),
            FovStart = 38.0f,
            FovEnd = 44.0f,
            RollStart = -2.2f,
            EmergeGhostTint = NanayaGhostTint,
            RippleColor = NanayaViolet,
        };

        readonly TohnoQteG2Finisher g2Finisher = new TohnoQteG2Finisher();
        SharedBeatState beat;

        bool cue1Done;
        bool cue2Done;
        float flurryTimer;
        int flurryCount;
        bool lastFinisherWasHit;

        bool impactFired { get => beat.ImpactFired; set => beat.ImpactFired = value; }
        bool resolvedWasHit { get => beat.ResolvedWasHit; set => beat.ResolvedWasHit = value; }
        bool resolvedWasPerfect { get => beat.ResolvedWasPerfect; set => beat.ResolvedWasPerfect = value; }
        float afterVisT { get => beat.AfterVisT; set => beat.AfterVisT = value; }
        float ghostTimer { get => beat.GhostTimer; set => beat.GhostTimer = value; }
        Vector3 beatStartTohnoPos { get => beat.BeatStartPlayerPos; set => beat.BeatStartPlayerPos = value; }
        Vector3 beatStartNanayaPos { get => beat.BeatStartEnemyPos; set => beat.BeatStartEnemyPos = value; }
        Vector3 resolvedTohnoPos { get => beat.ResolvedPlayerPos; set => beat.ResolvedPlayerPos = value; }
        Vector3 resolvedNanayaPos { get => beat.ResolvedEnemyPos; set => beat.ResolvedEnemyPos = value; }
        bool hasResolvedPose { get => beat.HasResolvedPose; set => beat.HasResolvedPose = value; }

        public void Reset(bool destroyImmediate)
        {
            g2Finisher.Reset(destroyImmediate);
            cue1Done = cue2Done = false;
            impactFired = false;
            resolvedWasHit = resolvedWasPerfect = false;
            afterVisT = 0f;
            ghostTimer = 0f;
            flurryTimer = 0f;
            flurryCount = 0;
            hasResolvedPose = false;
            lastFinisherWasHit = false;
            beatStartTohnoPos = new Vector3(0f, 0f, -2.1f);
            beatStartNanayaPos = new Vector3(0f, 0f, 2.3f);
            resolvedTohnoPos = beatStartTohnoPos;
            resolvedNanayaPos = beatStartNanayaPos;
            beat.LastPlayerClipTime = 0f;
            beat.LastEnemyClipTime = 0f;
            beat.ResolvedPlayerClipTime = 0f;
            beat.ResolvedEnemyClipTime = 0f;
        }

        public void SyncExtraVfxClocks(float scale) => g2Finisher.SyncKnifeClock(scale);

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
            flurryTimer = 0.05f;
            flurryCount = 0;
            g2Finisher.Reset(destroyImmediate: false);

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            dir.DecoyActor?.SetAlpha(0f);
            dir.AllowMorphGlassesProp = false;

            // Carry exact live positions forward across beats (no unnatural corner teleports!).
            beatStartTohnoPos = tohno != null ? new Vector3(tohno.LocalPos.x, 0f, Mathf.Clamp(tohno.LocalPos.z, -2.6f, 2.2f)) : new Vector3(0f, 0f, -1.8f);
            beatStartNanayaPos = nanaya != null ? new Vector3(nanaya.LocalPos.x, 0f, Mathf.Clamp(nanaya.LocalPos.z, -2.2f, 2.8f)) : new Vector3(0f, 0f, 2.0f);

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    dir.GlassesOffActive = false;
                    tohno?.ResetPoseBlend();
                    nanaya?.ResetPoseBlend();
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(0f);
                    beatStartTohnoPos = new Vector3(0f, 0f, -2.55f);
                    beatStartNanayaPos = new Vector3(0f, 0f, 2.25f);
                    tohno?.SampleChoreoPose("walk", 0f, beatStartTohnoPos, beatStartNanayaPos, wrapLoop: true, sealsRemoved: false, blendSec: 0f);
                    dir.PlaySfx2D(SfxFlash, 0.65f);
                    dir.Arena.TriggerImpactRipple(beatStartTohnoPos, TohnoCyan, 0.75f);
                    break;

                case TohnoQtePhase.Beat1:
                    // Act 1 [Q · Def]: First Steel Clash (compact coiled guard vs forward thrust)
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlaySfx2D(SfxDash, 0.85f);
                    dir.Arena.TriggerImpactRipple(beatStartNanayaPos, NanayaViolet, 0.85f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · Def]: Rebound Spinning Backhand (front 3/4 low angle)
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxVoiceQ1, 0.90f);
                    dir.PlaySfx2D(SfxDash, 0.88f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [W · OFF]: Over-the-Shoulder Counter Lunge
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoW, 0.92f);
                    dir.PlaySfx2D(SfxDash, 0.92f);
                    dir.Arena.TriggerImpactRipple(beatStartTohnoPos, SteelSilver, 0.95f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [W · OFF]: Low Razor Sweep & Cross-Through (swaps positions cleanly!)
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlaySfx2D(SfxDash, 0.90f);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [E · Def]: Sensaa Vertical Predator Moon-Plunge -> Lateral Weave & Rising Uppercut!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.36f, new Vector3(beatStartNanayaPos.x, 0.06f, beatStartNanayaPos.z), FaceMoon, 1.15f, NanayaViolet);
                    dir.SpawnFxWorld(MdxSonicRing, 0.24f, dir.Stage(new Vector3(beatStartNanayaPos.x, 0.55f, beatStartNanayaPos.z)), FaceMoon, 0.65f, NanayaViolet);
                    dir.PlayVoice2D(SfxVoiceW, 0.92f);
                    dir.PlaySfx2D(SfxDash, 0.92f);
                    dir.Arena.TriggerImpactRipple(beatStartNanayaPos, NanayaViolet, 1.10f);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [E · OFF]: Low Heroic +X Angle Grounded Flying Side-Kick Guard Break (180-deg rule preserved!)
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlayVoice2D(SfxTohnoD, 0.92f);
                    dir.PlaySfx2D(SfxDash, 0.94f);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [Q · OFF]: Tight Orbiting Chest-to-Chest Steel Flurry!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlaySfx2D(SfxClaHit, 0.88f);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [E · Def]: Kyokushi Shadow Mirage -> Grounded 180-deg Pivot Parry!
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxBlackBlink, 0.42f, new Vector3(beatStartNanayaPos.x, 0.14f, beatStartNanayaPos.z), FaceTohno, 1.15f);
                    dir.PlaySfx2D(SfxDash, 0.86f);
                    break;

                case TohnoQtePhase.Beat9:
                    // Act 9 [W · OFF]: Iconic Glasses-Off Mystic Eyes Portrait -> FIRST Death-Line Breakthrough!
                    dir.TrimActiveFx(0f);
                    dir.GlassesOffActive = false;
                    dir.AllowMorphGlassesProp = true;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    beatStartTohnoPos = new Vector3(0f, 0f, -1.75f);
                    beatStartNanayaPos = new Vector3(0f, 0f, 2.35f);
                    tohno?.SampleChoreoPose("morph", 0.56f, beatStartTohnoPos, beatStartNanayaPos, sealsRemoved: false, allowMorphProp: true, blendSec: 0f);
                    nanaya?.SampleChoreoPose("spell_three", 0.08f, beatStartNanayaPos, beatStartTohnoPos, blendSec: 0.12f);
                    dir.PlayVoice2D(SfxTohnoAwaken, 0.96f);
                    dir.Arena.TriggerImpactRipple(beatStartTohnoPos, TohnoCyan, 1.00f);
                    break;

                case TohnoQtePhase.Beat10:
                    // Act 10 [Q · Def]: Nanaya's Relentless Rushing High Side-Kick (spell_channel_two) -> Awakened Death-Line Under-Cut!
                    dir.TrimActiveFx(0.05f);
                    dir.GlassesOffActive = true;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.SpawnFx(owner, unit, MdxGroundRing, 0.36f, new Vector3(beatStartNanayaPos.x, 0.06f, beatStartNanayaPos.z), FaceMoon, 1.20f, NanayaViolet);
                    dir.PlaySfx2D(SfxDash, 0.94f);
                    dir.Arena.TriggerImpactRipple(beatStartNanayaPos, NanayaViolet, 1.15f);
                    break;

                case TohnoQtePhase.Beat11:
                    // Act 11 [W · OFF]: Tight Low +X Hero Chase -> Awakened Death-Line Guard Shatter (sets up Act 12 knife throw!)
                    dir.GlassesOffActive = true;
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    dir.PlaySfx2D(SfxDash, 0.94f);
                    dir.Arena.TriggerImpactRipple(beatStartTohnoPos, TohnoCyan, 1.20f);
                    break;

                case TohnoQtePhase.Beat12:
                    // Act 12 [R · FINISHER]: Nanaya throws knife -> Tohno intercepts -> full jo_fbt Tohno G2!
                    dir.TrimActiveFx(0f);
                    g2Finisher.OnEnterBeat12(dir, owner, unit);
                    break;

                case TohnoQtePhase.OutroWin:
                    g2Finisher.OnEnterOutroWin(dir, owner, unit, lastFinisherWasHit, branchAccent);
                    break;

                case TohnoQtePhase.OutroFail:
                    dir.GlassesOffActive = true;
                    dir.HitStopRemaining = 0.065f;
                    dir.TriggerCrashZoom(-4.5f, 0.20f);
                    tohno?.SetAlpha(1f);
                    nanaya?.SetAlpha(1f);
                    Vector3 failPos = dir.Stage(new Vector3(0f, 1.12f, -0.60f));
                    SpawnNanayaCrescent(dir, failPos, yawDeg: 180f, rollDeg: -80f, scale: 2.05f);
                    dir.SpawnFxWorld(MdxCutViolet, 0.56f, failPos, FaceTohno, 1.85f);
                    dir.SpawnFxWorld(MdxBloodSlash, 0.54f, failPos, FaceTohno, 1.50f);
                    dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -0.65f), CrimsonDanger, 1.80f);
                    dir.PlayVoice2D(SfxVoiceR42, 0.96f);
                    dir.PlaySfx2D(SfxNanayaCut, 1.00f);
                    dir.PlaySfx2D(SfxHeavyGraze, 0.92f);
                    dir.TriggerFlash(new Color(0.96f, 0.05f, 0.14f, 0.60f), new Color(0.14f, 0f, 0.02f, 0f), 0.26f);
                    FollowCamera.Shake(3.20f, 0.22f);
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

            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            resolvedTohnoPos = tohno != null ? tohno.LocalPos : new Vector3(0f, 0f, -1.2f);
            resolvedNanayaPos = nanaya != null ? nanaya.LocalPos : new Vector3(0f, 0f, 0.8f);
            beat.ResolvedPlayerClipTime = beat.LastPlayerClipTime;
            beat.ResolvedEnemyClipTime = beat.LastEnemyClipTime;
            hasResolvedPose = true;
            resolvedWasHit = isHit;
            resolvedWasPerfect = isPerfect;
            afterVisT = 0f;
            impactFired = false;

            if (phase == TohnoQtePhase.Beat9)
            {
                dir.GlassesOffActive = true;
                dir.AllowMorphGlassesProp = false;
            }
            if (phase == TohnoQtePhase.Beat12)
            {
                lastFinisherWasHit = isHit;
                g2Finisher.OnResolved(isHit);
            }

            if (!isHit)
                dir.DecoyActor?.SetAlpha(0f);

            if (phase != TohnoQtePhase.Beat12 || !isHit)
                dir.PlaySfx2D(isHit ? SfxBladeCut : SfxDash, isHit ? 0.68f : 0.76f);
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

            if (phase < TohnoQtePhase.Beat9)
                dir.GlassesOffActive = false;
            else if (phase > TohnoQtePhase.Beat9)
                dir.GlassesOffActive = true;

            // Default: CONTINUOUS FLOWING CAMERA (SnapImmediate = false! Hard cuts only on Intro, Beat9 Portrait, Beat12 G2!).
            var fc = new TohnoQteFrameCamera
            {
                Position = dir.Stage(new Vector3(4.05f, 1.32f, 0.15f)),
                LookTarget = dir.Stage(new Vector3(0f, 1.20f, 0.15f)),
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
                    // Act 1 [Q · Def]: First Steel Clash — coiled guard (spell_channel_four) -> true forward parry (spell_three peak @0.70 s, dz=+0.70 m!)
                    StepDefenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        tGuardClip: "spell_channel_four", tGuardStart: 0.24f, tGuardRate: 0.16f,
                        nApproachClip: "walk", nStrikeClip: "attack", nStrikeStart: 0.56f, nStrikeRate: 0.90f,
                        tZWin: -1.05f, nZWin: 0.32f, nZPreEnd: -0.05f,
                        hitContactDur: 0.085f, hitStopDur: 0.056f,
                        tHitClip: "spell_three", tHitWind: 0.48f, tHitPeak: 0.70f, tHitEnd: 0.98f,
                        tHitContactZ: -0.68f, tHitEndZ: -1.10f, nHitContactZ: 0.24f, nHitEndZ: 1.55f, nRecoilClip: "stand_hit_2",
                        nMissClip: "attack", nMissWind: 0.62f, nMissPeak: 0.93f, nMissEnd: 1.12f,
                        tMissEndZ: -1.85f, nMissEndZ: 1.25f,
                        camPos: new Vector3(3.65f, 1.24f, -0.20f), camLook: new Vector3(0f, 1.16f, -0.15f),
                        fov: 42.5f, roll: -2.4f, moonYaw: -2f, moonScale: 1.00f);
                    break;

                case TohnoQtePhase.Beat2:
                    // Act 2 [Q · Def]: Low Front-3/4 Rebound — Nanaya spinning slash (attack_1 peak @0.35 s) -> Tohno forward cleave (spell_one_alternate peak @1.84 s!)
                    StepDefenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        tGuardClip: "spell_channel_four", tGuardStart: 0.26f, tGuardRate: 0.14f,
                        nApproachClip: "spell_slam_one", nStrikeClip: "attack_1", nStrikeStart: 0.16f, nStrikeRate: 0.68f,
                        tZWin: -1.02f, nZWin: 0.34f, nZPreEnd: -0.04f,
                        hitContactDur: 0.082f, hitStopDur: 0.056f,
                        tHitClip: "spell_one_alternate", tHitWind: 1.44f, tHitPeak: 1.84f, tHitEnd: 2.18f,
                        tHitContactZ: -0.68f, tHitEndZ: -1.05f, nHitContactZ: 0.24f, nHitEndZ: 1.70f, nRecoilClip: "stand_hit_1",
                        nMissClip: "attack_1", nMissWind: 0.18f, nMissPeak: 0.35f, nMissEnd: 0.65f,
                        tMissEndZ: -1.85f, nMissEndZ: 1.35f,
                        camPos: new Vector3(3.05f, 1.10f, -1.45f), camLook: new Vector3(0f, 1.18f, 0.05f),
                        fov: 42.0f, roll: 3.2f, moonYaw: 4f, moonScale: 1.02f);
                    break;

                case TohnoQtePhase.Beat3:
                    // Act 3 [W · OFF]: Over-the-Shoulder Chase — Tohno upright knife thrust (attack peak @0.93 s, dz=+0.46 m!) into Nanaya's blade guard!
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        tApproachClip: "walk", tWindowClip: "attack", tWinStart: 0.46f, tWinRate: 0.80f,
                        nGuardClip: "spell_three", nGuardStart: 0.18f, nGuardRate: 0.45f,
                        tZWin: 0.42f, tZPreEnd: 0.86f, nZWin: 1.65f, nZPreEnd: 1.78f,
                        hitContactDur: 0.085f, hitStopDur: 0.058f,
                        tHitClip: "attack", tHitWind: 0.66f, tHitPeak: 0.93f, tHitEnd: 1.12f,
                        tHitContactZ: 0.86f, tHitEndZ: 0.35f, nHitContactZ: 1.76f, nHitEndZ: 2.20f, nRecoilClip: "stand_hit_3",
                        nMissClip: "spell_three", nMissWind: 0.48f, nMissPeak: 0.70f, nMissEnd: 0.96f,
                        tMissEndZ: -1.25f, nMissEndZ: 1.65f,
                        camOffset: new Vector3(2.35f, 1.28f, -1.75f), lookLeadZ: 0.55f,
                        fov: 44.5f, roll: -3.2f, moonYaw: 5f, moonScale: 1.03f);
                    break;

                case TohnoQtePhase.Beat4:
                    // Act 4 [W · OFF]: Low Razor Sweep (spell_four real forward apex @0.42 s, dz=+0.74 m, upright!)
                    StepCrossSweepBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat5:
                    // Act 5 [E · Def]: Sensaa Vertical Predator Moon-Plunge (spell_slam_two — NO comical horizontal splits!) -> rising uppercut (attack_1 peak @0.35 s!)
                    StepBeat5Sensaa(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat6:
                    // Act 6 [E · OFF]: Low Heroic +X Angle Grounded Flying Side-Kick Guard Break (180-deg rule preserved!)
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        tApproachClip: "walk", tWindowClip: "spell_channel_five", tWinStart: 0.04f, tWinRate: 0.45f,
                        nGuardClip: "spell_three", nGuardStart: 0.16f, nGuardRate: 0.50f,
                        tZWin: 0.22f, tZPreEnd: 0.70f, nZWin: 1.55f, nZPreEnd: 1.66f,
                        hitContactDur: 0.088f, hitStopDur: 0.062f,
                        tHitClip: "spell_channel_five", tHitWind: 0.08f, tHitPeak: 0.28f, tHitEnd: 0.58f,
                        tHitContactZ: 0.74f, tHitEndZ: 0.25f, nHitContactZ: 1.65f, nHitEndZ: 2.25f, nRecoilClip: "stand_hit_2",
                        nMissClip: "spell_four", nMissWind: 0.22f, nMissPeak: 0.42f, nMissEnd: 0.66f,
                        tMissEndZ: -1.35f, nMissEndZ: 1.50f,
                        camOffset: new Vector3(3.15f, 0.86f, -0.55f), lookLeadZ: 0.22f,
                        fov: 43.5f, roll: 3.8f, moonYaw: -3f, moonScale: 1.06f, snapOnEnter: false);
                    break;

                case TohnoQtePhase.Beat7:
                    // Act 7 [Q · OFF]: Close-Quarters Blade Flurry on clean +X 3/4 sweep -> finishing cleave (spell_one_alternate peak @1.84 s!)
                    StepBeat7Flurry(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat8:
                    // Act 8 [E · Def]: Kyokushi Shadow Mirage -> Wide 3-Silhouette Backstab Read + 180-deg Pivot Parry (spell_three peak @0.70 s!)
                    StepBeat8Ambush(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat9:
                    // Act 9 [W · OFF]: Iconic Glasses-Off Mystic Eyes Portrait -> FIRST Death-Line Breakthrough (spell_four peak @0.42 s!)
                    StepBeat9MysticEyes(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, phaseChanged, ref fc);
                    break;

                case TohnoQtePhase.Beat10:
                    // Act 10 [Q · Def]: Nanaya's Relentless Grounded High Side-Kick (spell_channel_two — NO horizontal splits!) -> Awakened Death-Line Under-Cut!
                    StepBeat10RiderKick(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc);
                    break;

                case TohnoQtePhase.Beat11:
                    // Act 11 [W · OFF]: Tight Low +X Hero Chase -> Awakened Death-Line Guard Shatter (attack_1 peak @0.35 s, sets up Act 12 throw!)
                    StepOffenseBeat(dir, owner, entryIndex, unit, trial, inHitStop, branchAccent, ref fc,
                        tApproachClip: "walk", tWindowClip: "spell_channel_four", tWinStart: 0.24f, tWinRate: 0.60f,
                        nGuardClip: "spell_three", nGuardStart: 0.16f, nGuardRate: 0.55f,
                        tZWin: 0.42f, tZPreEnd: 0.88f, nZWin: 1.72f, nZPreEnd: 1.84f,
                        hitContactDur: 0.082f, hitStopDur: 0.064f,
                        tHitClip: "attack_1", tHitWind: 0.18f, tHitPeak: 0.35f, tHitEnd: 0.62f,
                        tHitContactZ: 0.94f, tHitEndZ: -1.85f, nHitContactZ: 1.84f, nHitEndZ: 2.30f, nRecoilClip: "stand_hit_2",
                        nMissClip: "spell_slam_four", nMissWind: 0.02f, nMissPeak: 0.06f, nMissEnd: 0.42f,
                        tMissEndZ: -1.95f, nMissEndZ: 2.25f,
                        camOffset: new Vector3(2.90f, 1.16f, -1.55f), lookLeadZ: 0.45f,
                        fov: 44.5f, roll: -3.8f, moonYaw: 4f, moonScale: 1.12f, snapOnEnter: false);
                    break;

                case TohnoQtePhase.Beat12:
                    if (g2Finisher.StepBeat12(dir, owner, entryIndex, unit, trial, rawDt, inHitStop, phaseChanged,
                        resolvedWasHit, resolvedWasPerfect, afterVisT,
                        hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, -1.90f),
                        hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0f, 2.30f),
                        branchAccent, ref fc))
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.060f, branchAccent);
                    break;

                case TohnoQtePhase.OutroWin:
                    g2Finisher.StepOutroWin(dir, owner, unit, t, dur, inHitStop, phaseChanged, lastFinisherWasHit,
                        beatStartTohnoPos, beatStartNanayaPos, ref fc);
                    break;

                case TohnoQtePhase.OutroFail:
                    StepOutroFail(dir, t, dur, inHitStop, ref fc);
                    break;
            }

            return fc;
        }

        // =========================================================================
        // INTRO, OUTRO FAIL, AND SHARED DEFENSE / OFFENSE ENGINES (Acts 1, 2, 3, 6, 11)
        // =========================================================================

        void StepIntro(TohnoQteDirectorView dir, UnitViews owner, Unit unit, float t, bool phaseChanged, ref TohnoQteFrameCamera fc) =>
            TohnoQteChoreographyShared.StepIntro(in Intro, dir, owner, unit, t, phaseChanged, ref cue1Done, ref fc);

        void StepOutroFail(TohnoQteDirectorView dir, float t, float dur, bool inHitStop, ref TohnoQteFrameCamera fc) =>
            TohnoQteChoreographyShared.StepOutroFail(in Profile, dir, t, dur, inHitStop, ref fc);

        void StepDefenseBeat(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc,
            string tGuardClip, float tGuardStart, float tGuardRate,
            string nApproachClip, string nStrikeClip, float nStrikeStart, float nStrikeRate,
            float tZWin, float nZWin, float nZPreEnd,
            float hitContactDur, float hitStopDur,
            string tHitClip, float tHitWind, float tHitPeak, float tHitEnd,
            float tHitContactZ, float tHitEndZ, float nHitContactZ, float nHitEndZ, string nRecoilClip,
            string nMissClip, float nMissWind, float nMissPeak, float nMissEnd,
            float tMissEndZ, float nMissEndZ,
            Vector3 camPos, Vector3 camLook, float fov, float roll, float moonYaw, float moonScale)
        {
            if (TohnoQteChoreographyShared.StepDefenseBeat(
                in Profile, ref beat, dir, owner, entryIndex, trial, inHitStop, ref fc, out var impact,
                tGuardClip, tGuardStart, tGuardRate,
                nApproachClip, nStrikeClip, nStrikeStart, nStrikeRate,
                tZWin, nZWin, nZPreEnd, hitContactDur, hitStopDur,
                tHitClip, tHitWind, tHitPeak, tHitEnd,
                tHitContactZ, tHitEndZ, nHitContactZ, nHitEndZ, nRecoilClip,
                nMissClip, nMissWind, nMissPeak, nMissEnd, tMissEndZ, nMissEndZ,
                camPos, camLook, fov, roll, moonYaw, moonScale))
            {
                FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, impact.IsHit, impact.IsPerfect, impact.HitStopDur, branchAccent);
            }
        }

        void StepOffenseBeat(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc,
            string tApproachClip, string tWindowClip, float tWinStart, float tWinRate,
            string nGuardClip, float nGuardStart, float nGuardRate,
            float tZWin, float tZPreEnd, float nZWin, float nZPreEnd,
            float hitContactDur, float hitStopDur,
            string tHitClip, float tHitWind, float tHitPeak, float tHitEnd,
            float tHitContactZ, float tHitEndZ, float nHitContactZ, float nHitEndZ, string nRecoilClip,
            string nMissClip, float nMissWind, float nMissPeak, float nMissEnd,
            float tMissEndZ, float nMissEndZ,
            Vector3 camOffset, float lookLeadZ, float fov, float roll, float moonYaw, float moonScale,
            bool snapOnEnter = false)
        {
            if (TohnoQteChoreographyShared.StepOffenseBeat(
                in Profile, ref beat, dir, owner, entryIndex, trial, inHitStop, ref fc, out var impact,
                tApproachClip, tWindowClip, tWinStart, tWinRate,
                nGuardClip, nGuardStart, nGuardRate,
                tZWin, tZPreEnd, nZWin, nZPreEnd, hitContactDur, hitStopDur,
                tHitClip, tHitWind, tHitPeak, tHitEnd,
                tHitContactZ, tHitEndZ, nHitContactZ, nHitEndZ, nRecoilClip,
                nMissClip, nMissWind, nMissPeak, nMissEnd, tMissEndZ, nMissEndZ,
                camOffset, lookLeadZ, fov, roll, moonYaw, moonScale, snapOnEnter))
            {
                FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, impact.IsHit, impact.IsPerfect, impact.HitStopDur, branchAccent);
            }
        }

        // =========================================================================
        // BESPOKE SET-PIECE ACTS (Act 4 Cross-Sweep, Act 5 Sensaa, Act 7 Flurry,
        //   Act 8 Ambush, Act 9 Mystic Eyes, Act 10 Full-Split Rider Kick)
        // =========================================================================

        void StepCrossSweepBeat(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 4 [W · OFF]: Low Razor Sweep & Clean Cross-Through (replaces awkward floating spell_slam!)
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            float tz, ez, tx = 0f;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                if (!inBT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowStart)));
                    tz = Mathf.Lerp(beatStartTohnoPos.z, 0.55f, u);
                    ez = Mathf.Lerp(beatStartNanayaPos.z, 1.80f, u);
                    tohno?.SampleChoreoPose("walk", visT * 2.0f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), wrapLoop: true, sealsRemoved: false, blendSec: 0.10f);
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    tz = Mathf.Lerp(0.55f, 1.05f, btU);
                    ez = Mathf.Lerp(1.80f, 1.72f, btU);
                    tohno?.SampleChoreoPose("spell_four", 0.04f + (t - beat.WindowStart) * BulletTimeScale * 0.45f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.08f);
                }
                nanaya?.SampleChoreoPose("spell_three", 0.08f + visT * 0.40f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.10f);
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.15f, (tz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.085f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, 0.90f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0f, 1.75f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        tz = Mathf.Lerp(tStart.z, 1.05f, sU);
                        tx = Mathf.Lerp(0f, 0.22f, sU); // Tight lateral graze weave!
                        ez = nStart.z;
                        // True forward upright razor apex of spell_four (0.24 -> 0.42 s, dz=+0.74 m!), Nanaya faces Tohno cleanly!
                        tohno?.SampleChoreoPose("spell_four", Mathf.Lerp(0.24f, 0.42f, sU), new Vector3(tx, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("spell_three", Mathf.Lerp(0.32f, 0.44f, sU), new Vector3(0f, 0f, ez), new Vector3(tx, 0f, tz), blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        // Tohno finishes the razor sweep then springs cleanly back upright while Nanaya staggers to +1.95 m!
                        tz = Mathf.Lerp(1.05f, -0.55f, fU);
                        tx = Mathf.Lerp(0.22f, 0f, fU);
                        ez = Mathf.Lerp(nStart.z, 1.95f, fU);
                        tohno?.SampleChoreoPose(fU < 0.26f ? "spell_four" : "spell_channel_four", fU < 0.26f ? Mathf.Lerp(0.42f, 0.46f, fU / 0.26f) : 0.26f, new Vector3(tx, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.12f);
                        nanaya?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    tz = Mathf.Lerp(tStart.z, -1.55f, fU);
                    ez = Mathf.Lerp(nStart.z, 1.85f, fU);
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("attack", 0.30f + afterVisT * 1.0f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            float midZ = (tz + ez) * 0.5f;
            fc.Position = dir.Stage(new Vector3(3.40f, 1.05f, midZ - 0.45f));
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.12f, midZ + 0.15f));
            fc.Fov = 43.0f - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = 3.2f;
            fc.SmoothRate = dir.IsPaused ? 0f : 10f;
            fc.MoonYawDeg = 2f;
            fc.MoonScale = 1.04f;
        }

        void StepBeat5Sensaa(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 5 [E · Def]: Nanaya high Sensaa moon-dive -> Tohno weaves laterally & meets him cleanly at chest level with rising uppercut (attack_1)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float maxVis = WarpPreResolveTime(beat.WindowEnd, beat.WindowStart);
                float u = Mathf.Clamp01(visT / Mathf.Max(0.1f, maxVis));

                float tz = Mathf.Lerp(beatStartTohnoPos.z, -1.18f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.34f)));
                float tx = Mathf.Lerp(0f, -0.26f, u); // Subtle lateral weave under the plunging dagger!
                float nz = Mathf.Lerp(beatStartNanayaPos.z, -0.22f, u);
                float ny = Mathf.Sin(Mathf.Clamp01(u * 0.92f) * Mathf.PI) * 1.28f + 0.12f;

                // Poised upward-watching counter coil (attack_1 0.08..0.18 s) vs Nanaya's vertical predator dagger plunge (spell_slam_two 0.36..0.56 s — NO horizontal splits!)
                tohno?.SampleChoreoPose("attack_1", Mathf.Lerp(0.08f, 0.18f, u), new Vector3(tx, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.12f);
                nanaya?.SampleChoreoPose("spell_slam_two", Mathf.Lerp(0.36f, 0.56f, u), new Vector3(0f, ny, nz), new Vector3(0f, 0f, tz), pitchDeg: Mathf.Lerp(-8f, 16f, u), blendSec: 0.10f);

                if (!inBT && ghostTimer <= 0f)
                {
                    ghostTimer = 0.075f;
                    dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.22f);
                }

                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(4.25f, 1.12f, -0.20f), new Vector3(3.85f, 1.16f, -0.50f), u));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.40f + ny * 0.22f, -0.52f));
                fc.Fov = 45.0f - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = -3.6f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = 9.2f;
                fc.MoonScale = 1.08f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, ny + 0.72f, nz));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.085f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(-0.22f, 0f, -1.18f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0.75f, -0.30f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float tz = Mathf.Lerp(tStart.z, -0.82f, sU);
                        float tx = Mathf.Lerp(tStart.x, -0.08f, sU);
                        float nz = Mathf.Lerp(nStart.z, 0.06f, sU);
                        float ny = Mathf.Lerp(nStart.y, 0.14f, sU);
                        // Real forward slash apex of attack_1 (0.18 -> 0.35 s, dz=+0.52 m!) intercepting Nanaya's plunging blade!
                        tohno?.SampleChoreoPose("attack_1", Mathf.Lerp(0.18f, 0.35f, sU), new Vector3(tx, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("spell_slam_two", Mathf.Lerp(0.56f, 0.64f, sU), new Vector3(0f, ny, nz), new Vector3(0f, 0f, tz), pitchDeg: 8f, blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float tz = Mathf.Lerp(-0.82f, -1.10f, fU);
                        float nz = Mathf.Lerp(0.06f, 1.75f, fU);
                        float ny = Mathf.Lerp(0.14f, 0f, Mathf.Clamp01(fU * 2.5f));
                        tohno?.SampleChoreoPose("attack_1", Mathf.Lerp(0.35f, 0.62f, fU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.06f);
                        nanaya?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, ny, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float tz = Mathf.Lerp(tStart.z, -1.95f, fU);
                    float nz = Mathf.Lerp(nStart.z, 0.95f, fU);
                    float ny = Mathf.Lerp(nStart.y, 0f, Mathf.Clamp01(fU * 2.2f));
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("spell_slam_four", 0.08f + afterVisT * 0.90f, new Vector3(0f, ny, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.060f, branchAccent);
                    }
                }

                fc.Position = dir.Stage(new Vector3(3.85f, 1.24f, 0.15f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, 0.10f));
                fc.Fov = 44.0f;
                fc.RollDeg = -1.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.06f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        void StepBeat7Flurry(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            float rawDt, bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 7 [Q · OFF]: Tight Orbiting Chest-to-Chest Knife Flurry (both facing each other cleanly, crisp shikindg/shikindg2 ribbons!)
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float t = trial.PhaseElapsed;
            float dur = Mathf.Max(0.2f, trial.PhaseDuration);

            // Clean +X 3/4 orbital sweep (122 deg -> 58 deg, strictly staying on +X hemisphere so Tohno ALWAYS stays left, Nanaya right, zero back-blocking!)
            float orbitAngle = Mathf.Lerp(122f, 58f, Mathf.Clamp01(t / (dur * 0.85f)));
            float rad = orbitAngle * Mathf.Deg2Rad;
            Vector3 orbitPos = new Vector3(Mathf.Sin(rad) * 3.55f, 1.48f, 0.42f + Mathf.Cos(rad) * 3.55f);

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float closeU = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.08f, beat.WindowStart)));
                float tz = Mathf.Lerp(beatStartTohnoPos.z, -0.05f, closeU);
                float ez = Mathf.Lerp(beatStartNanayaPos.z, 0.90f, closeU);

                // Both locked chest-to-chest trading rapid reverse-grip strikes facing EACH OTHER!
                tohno?.SampleChoreoPose("spell_one_alternate", 0.14f + visT * 1.35f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.10f);
                nanaya?.SampleChoreoPose("spell_four", 0.06f + visT * 1.15f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), wrapLoop: true, blendSec: 0.10f);

                if (rawDt > 0f && !inHitStop)
                {
                    flurryTimer -= rawDt * (inBT ? BulletTimeScale : 1f);
                    if (flurryTimer <= 0f)
                    {
                        flurryTimer = 0.095f;
                        flurryCount++;
                        Vector3 clashW = dir.Stage(new Vector3(0f, 1.14f + (flurryCount % 2 == 0 ? 0.14f : -0.10f), (tz + ez) * 0.5f));
                        dir.SpawnFxWorld(MdxSteelSparks, 0.24f, clashW, FaceMoon, 0.78f);
                        dir.SpawnFxWorld(flurryCount % 2 == 0 ? MdxFlurryTohno : MdxFlurryNanaya, 0.22f, clashW,
                            Quaternion.Euler(0f, flurryCount % 2 == 0 ? 0f : 180f, flurryCount % 2 == 0 ? 22f : -22f), 0.88f);
                        dir.PlaySfx2D(flurryCount % 2 == 0 ? SfxClaHit21 : SfxClaHit22, 0.65f);
                    }
                }

                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.24f, (tz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.080f;
                const float hitStopDur = 0.058f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, -0.05f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0f, 0.90f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float tz = Mathf.Lerp(tStart.z, 0.02f, sU);
                        float ez = Mathf.Lerp(nStart.z, 0.92f, sU);
                        // Real forward finishing cleave apex of spell_one_alternate (1.48 -> 1.84 s, dz=+0.73 m!)
                        tohno?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.48f, 1.84f, sU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("spell_four", 0.36f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float tz = Mathf.Lerp(0.02f, -0.75f, fU);
                        float ez = Mathf.Lerp(0.92f, 1.80f, fU);
                        tohno?.SampleChoreoPose("spell_one_alternate", Mathf.Lerp(1.84f, 2.16f, fU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.06f);
                        nanaya?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float tz = Mathf.Lerp(tStart.z, -1.45f, fU);
                    float ez = Mathf.Lerp(nStart.z, 1.55f, fU);
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: false, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("attack_1", 0.32f + afterVisT * 1.0f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            fc.Position = dir.Stage(orbitPos);
            fc.LookTarget = dir.Stage(new Vector3(0f, 1.22f, 0.42f));
            fc.Fov = 39.5f - dir.BulletTimeBlend * 3.0f;
            fc.RollDeg = 2.8f;
            fc.SmoothRate = dir.IsPaused ? 0f : 10f;
            fc.MoonScale = 1.05f;
        }

        void StepBeat8Ambush(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 8 [E · Def]: Kyokushi Shadow Mirage in front -> Real Nanaya blackblinks behind -> Grounded 180-deg pivot parry (spell_three)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            var decoy = dir.DecoyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float tz = Mathf.Lerp(beatStartTohnoPos.z, 0.30f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.26f)));

                if (t < 0.22f)
                {
                    float u = t / 0.22f;
                    tohno?.SampleChoreoPose("spell_channel_four", 0.24f + t * 0.35f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, 2.2f), sealsRemoved: false, blendSec: 0.12f);
                    nanaya?.SetAlpha(1f - u * 0.85f, NanayaGhostTint);
                    nanaya?.SampleChoreoPose("walk", t * 1.6f, new Vector3(0f, 0f, Mathf.Lerp(beatStartNanayaPos.z, 1.85f, u)), new Vector3(0f, 0f, tz), wrapLoop: true, blendSec: 0.10f);
                    decoy?.SetAlpha(0f);
                }
                else
                {
                    if (!cue1Done)
                    {
                        cue1Done = true;
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.50f, new Vector3(0f, 0.65f, 1.85f), FaceTohno, 1.15f);
                        dir.SpawnFx(owner, unit, MdxBlackBlink, 0.46f, new Vector3(0f, 0.14f, tz - 1.75f), FaceMoon, 1.25f);
                        dir.PlayVoice2D(SfxVoiceAmbush, 0.94f);
                        dir.PlaySfx2D(SfxDash, 0.94f);
                        dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, tz - 1.75f), NanayaViolet, 1.15f);
                    }

                    float ambU = Mathf.Clamp01((visT - 0.22f) / Mathf.Max(0.10f, WarpPreResolveTime(beat.WindowEnd, beat.WindowStart) - 0.22f));
                    float realZ = Mathf.Lerp(tz - 1.75f, tz - 0.92f, ambU);
                    float decoyAlpha = Mathf.Clamp01(0.55f * (1f - ambU * 1.15f));

                    // Wide 3-silhouette read: real Nanaya dashes from LEFT behind Tohno's back while Tohno tracks the phantom decoy on the RIGHT!
                    Vector3 lookTarget = ambU > 0.58f ? new Vector3(0f, 0f, realZ) : new Vector3(0f, 0f, 1.85f);
                    tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.24f, 0.48f, ambU), new Vector3(0f, 0f, tz), lookTarget, sealsRemoved: false, blendSec: 0.12f);
                    nanaya?.SetAlpha(1f);
                    nanaya?.SampleChoreoPose(ambU < 0.35f ? "spell_slam_one" : "attack", ambU < 0.35f ? ambU * 0.65f : Mathf.Lerp(0.58f, 0.88f, (ambU - 0.35f) / 0.65f), new Vector3(0f, 0f, realZ), new Vector3(0f, 0f, tz), blendSec: 0.08f);

                    decoy?.SetAlpha(decoyAlpha, NanayaGhostTint);
                    if (decoyAlpha > 0.02f)
                        decoy?.SampleChoreoPose("walk", 0.20f + ambU * 0.45f, new Vector3(0f, 0f, Mathf.Lerp(1.85f, 1.25f, ambU)), new Vector3(0f, 0f, tz), wrapLoop: true, blendSec: 0.08f);

                    fc.HasPromptWorld = true;
                    fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.22f, (tz + realZ) * 0.5f));
                }

                float camU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.16f) / 0.36f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(3.75f, 1.24f, 0.35f), new Vector3(4.25f, 1.24f, 0.05f), camU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.20f, 0.35f), new Vector3(0f, 1.18f, 0.05f), camU));
                fc.Fov = 44.5f - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = Mathf.Lerp(1.8f, -3.6f, camU);
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonYawDeg = -3f;
                fc.MoonScale = 1.06f;
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                decoy?.SetAlpha(0f);
                const float contactDur = 0.082f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.22f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, 0.30f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0f, -0.65f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float tz = Mathf.Lerp(tStart.z, 0.18f, sU);
                        float nz = Mathf.Lerp(nStart.z, -0.74f, sU);
                        // Real forward apex of spell_three (0.48 -> 0.70 s, dz=+0.70 m!) parrying Nanaya's backstab!
                        tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.48f, 0.70f, sU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("attack", Mathf.Lerp(0.76f, 0.93f, sU), new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float tz = Mathf.Lerp(0.18f, 0.35f, fU);
                        float nz = Mathf.Lerp(-0.74f, -1.85f, fU);
                        tohno?.SampleChoreoPose("spell_three", Mathf.Lerp(0.70f, 0.98f, fU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.06f);
                        nanaya?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float tz = Mathf.Lerp(tStart.z, 1.15f, fU);
                    float nz = Mathf.Lerp(nStart.z, -0.25f, fU);
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: false, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("attack", 0.85f + afterVisT * 0.70f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                    }
                }

                fc.Position = dir.Stage(new Vector3(3.85f, 1.22f, -0.55f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, -0.55f));
                fc.Fov = 43.0f;
                fc.RollDeg = -2.2f;
                fc.SmoothRate = dir.IsPaused ? 0f : 11f;
                fc.MoonScale = 1.06f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        void StepBeat9MysticEyes(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, bool phaseChanged, ref TohnoQteFrameCamera fc)
        {
            // Act 9 [W · OFF]: Hard director cut to unobstructed Mystic Eyes portrait -> FIRST cyan/crimson Death-Line breakthrough!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!cue1Done && t >= 0.16f)
            {
                cue1Done = true;
                dir.GlassesOffActive = true;
                // Place Mystic Eye dead-center along the portrait camera->head ray so it forms a framed anime halo behind Tohno's head with full margin on all sides!
                Vector3 camPortrait = new Vector3(0.62f, 1.46f, -0.52f);
                Vector3 headRef = new Vector3(0f, 1.56f, -1.75f);
                Vector3 behindDir = (headRef - camPortrait).normalized;
                Vector3 irisPos = headRef + behindDir * 2.10f;
                Quaternion irisFaceCam = Quaternion.FromToRotation(Vector3.up, -behindDir);
                dir.SpawnFx(owner, unit, MdxMysticEyeIris, 0.58f, irisPos, irisFaceCam, 0.96f);
                dir.SpawnFx(owner, unit, MdxGroundRing, 0.46f, new Vector3(0f, 0.06f, -1.75f), FaceMoon, 1.35f, TohnoCyan);
                dir.Arena.TriggerImpactRipple(new Vector3(0f, 0f, -1.75f), TohnoCyan, 1.85f);
                dir.PlaySfx2D(SfxFlash, 1.00f);
                dir.TriggerFlash(new Color(0.24f, 0.94f, 1.00f, 0.36f), new Color(0.24f, 0.94f, 1.00f, 0f), 0.18f);
                FollowCamera.Shake(1.60f, 0.13f);
            }

            if (!cue2Done && t >= 0.78f)
            {
                cue2Done = true;
                dir.AllowMorphGlassesProp = false;
                dir.PlaySfx2D(SfxDash, 0.94f);
            }

            float tz = -1.75f;
            float nz = 2.35f;
            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                if (t < 0.80f)
                {
                    if (t < 0.54f)
                        tohno?.SampleChoreoPose("morph", 0.56f + t * 1.65f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: dir.GlassesOffActive, allowMorphProp: true, blendSec: 0f);
                    else
                        tohno?.SampleChoreoPose("stand_alternate", 0.20f + (t - 0.54f) * 0.70f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), wrapLoop: true, sealsRemoved: true, blendSec: 0.14f);
                    nanaya?.SampleChoreoPose("spell_three", 0.08f + t * 0.30f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.12f);
                    fc.VfxTimeScale = 1.0f;
                }
                else
                {
                    float chargeT = t - 0.80f;
                    float preBtSpan = Mathf.Max(0.05f, beat.WindowStart - 0.80f);
                    float chargeVis = chargeT <= preBtSpan ? chargeT : preBtSpan + (chargeT - preBtSpan) * BulletTimeScale;
                    float maxVis = preBtSpan + Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart) * BulletTimeScale;
                    float chargeU = Mathf.Clamp01(chargeVis / Mathf.Max(0.08f, maxVis));

                    tz = Mathf.Lerp(-1.75f, 0.95f, chargeU);
                    nz = Mathf.Lerp(2.35f, 2.05f, chargeU);
                    tohno?.SampleChoreoPose("walk", chargeVis * 2.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), wrapLoop: true, sealsRemoved: true, blendSec: 0.08f);
                    nanaya?.SampleChoreoPose("spell_three", 0.10f + chargeVis * 0.65f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.08f);

                    fc.HasPromptWorld = true;
                    fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.24f, (tz + nz) * 0.5f));
                    if (!inBT && ghostTimer <= 0f)
                    {
                        ghostTimer = 0.07f;
                        dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.44f, 0.22f);
                    }
                    fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
                }
            }
            else
            {
                const float contactDur = 0.085f;
                const float hitStopDur = 0.070f;
                float followSpan = Mathf.Max(0.24f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, 0.70f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0f, 2.05f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        tz = Mathf.Lerp(tStart.z, 1.14f, sU);
                        nz = Mathf.Lerp(nStart.z, 2.08f, sU);
                        // Real forward upright Death-Line apex of spell_four (0.24 -> 0.42 s, dz=+0.74 m!)
                        tohno?.SampleChoreoPose("spell_four", Mathf.Lerp(0.24f, 0.42f, sU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: true, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("spell_three", 0.34f + sU * 0.12f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        tz = Mathf.Lerp(1.14f, -1.15f, fU);
                        nz = Mathf.Lerp(2.08f, 2.25f, fU);
                        tohno?.SampleChoreoPose(fU < 0.28f ? "spell_four" : "spell_channel_four", fU < 0.28f ? Mathf.Lerp(0.42f, 0.46f, fU / 0.28f) : 0.26f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: true, blendSec: 0.12f);
                        nanaya?.SampleChoreoPose("stand_hit_2", 0.04f + (afterVisT - contactDur) * 1.20f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    tz = Mathf.Lerp(tStart.z, -1.55f, fU);
                    nz = Mathf.Lerp(nStart.z, 2.05f, fU);
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, nz), sealsRemoved: true, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("spell_three", 0.45f + afterVisT * 0.85f, new Vector3(0f, 0f, nz), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.056f, branchAccent);
                    }
                }
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }

            if (t < 0.78f)
            {
                float pU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(t / 0.74f));
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.68f, 1.46f, -0.42f), new Vector3(0.55f, 1.45f, -0.62f), pU));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.56f, -1.75f));
                fc.Fov = Mathf.Lerp(33.0f, 29.0f, pU);
                fc.RollDeg = -1.5f;
                fc.SmoothRate = dir.IsPaused ? 0f : 12f;
                fc.SnapImmediate = phaseChanged;
                fc.MoonDim = 0.0f;
            }
            else
            {
                float pullU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((t - 0.78f) / 0.28f));
                Vector3 chasePos = new Vector3(2.90f, 1.28f, tz - 1.55f);
                Vector3 chaseLook = new Vector3(0f, 1.20f, (tz + nz) * 0.5f + 0.30f);
                fc.Position = dir.Stage(Vector3.Lerp(new Vector3(0.55f, 1.45f, -0.62f), chasePos, pullU));
                fc.LookTarget = dir.Stage(Vector3.Lerp(new Vector3(0f, 1.56f, -1.75f), chaseLook, pullU));
                fc.Fov = Mathf.Lerp(29.0f, 45.5f - dir.BulletTimeBlend * 3.0f, pullU);
                fc.RollDeg = Mathf.Lerp(-1.5f, 3.4f, pullU);
                fc.SmoothRate = dir.IsPaused ? 0f : 13f;
                fc.SnapImmediate = false;
                fc.MoonYawDeg = 4f;
                fc.MoonPitchDeg = 8.4f;
                fc.MoonScale = 1.08f;
                fc.MoonDim = pullU;
            }
        }

        void StepBeat10RiderKick(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit, TohnoQteTrial trial,
            bool inHitStop, Color branchAccent, ref TohnoQteFrameCamera fc)
        {
            // Act 10 [Q · Def]: Nanaya's Relentless Grounded High Side-Kick (spell_channel_two — NO comical horizontal splits!)
            //   -> Awakened Tohno plants low and slices cleanly into his guard with a glowing cyan Death-Line (attack peak @0.93 s)!
            TohnoQteTrial.TryGetBeatSpec(trial.Opponent, trial.Phase, out var beat);
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            float t = trial.PhaseElapsed;

            if (!trial.PromptResolved)
            {
                bool inBT = t >= beat.WindowStart;
                float visT = WarpPreResolveTime(t, beat.WindowStart);
                float tz = Mathf.Lerp(beatStartTohnoPos.z, -1.15f, ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / 0.22f)));
                float ez;

                if (!inBT)
                {
                    float u = ViewRuntimeUtils.EaseOutQuad(Mathf.Clamp01(t / Mathf.Max(0.05f, beat.WindowStart)));
                    ez = Mathf.Lerp(beatStartNanayaPos.z, 0.42f, u);
                    nanaya?.SampleChoreoPose("spell_channel_two", Mathf.Lerp(0.08f, 0.24f, u), new Vector3(0f, 0.04f, ez), new Vector3(0f, 0f, tz), blendSec: 0.08f);
                    if (ghostTimer <= 0f)
                    {
                        ghostTimer = 0.070f;
                        dir.SpawnGhost(owner, entryIndex, nanaya, NanayaGhostTint, NanayaGhostGlow, 0.42f, 0.20f);
                    }
                }
                else
                {
                    float btU = Mathf.Clamp01((t - beat.WindowStart) / Mathf.Max(0.05f, beat.WindowEnd - beat.WindowStart));
                    ez = Mathf.Lerp(0.42f, -0.05f, btU);
                    nanaya?.SampleChoreoPose("spell_channel_two", Mathf.Lerp(0.24f, 0.44f, btU), new Vector3(0f, 0.04f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                }

                // Awakened Tohno drops low into spring-loaded reverse counter stance!
                tohno?.SampleChoreoPose("spell_channel_four", 0.24f + visT * 0.22f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.10f);

                fc.Position = dir.Stage(new Vector3(3.45f, 1.14f, -0.35f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.18f, -0.35f));
                fc.Fov = 42.0f - dir.BulletTimeBlend * 3.0f;
                fc.RollDeg = -4.0f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonYawDeg = -3f;
                fc.MoonScale = 1.10f;
                fc.HasPromptWorld = true;
                fc.PromptWorldPos = dir.Stage(new Vector3(0f, 1.18f, (tz + ez) * 0.5f));
                fc.VfxTimeScale = inBT ? BulletTimeScale : 1.0f;
            }
            else
            {
                const float contactDur = 0.082f;
                const float hitStopDur = 0.060f;
                float followSpan = Mathf.Max(0.20f, beat.AftermathDuration - contactDur - hitStopDur);
                Vector3 tStart = hasResolvedPose ? resolvedTohnoPos : new Vector3(0f, 0f, -1.15f);
                Vector3 nStart = hasResolvedPose ? resolvedNanayaPos : new Vector3(0f, 0.04f, 0.05f);

                if (resolvedWasHit)
                {
                    if (afterVisT < contactDur)
                    {
                        float sU = ViewRuntimeUtils.EaseOutQuad(afterVisT / contactDur);
                        float tz = Mathf.Lerp(tStart.z, -0.74f, sU);
                        float ez = Mathf.Lerp(nStart.z, 0.16f, sU);
                        // Real forward thrust apex of attack (0.66 -> 0.93 s, dz=+0.46 m!) cutting cleanly inside Nanaya's high kick!
                        tohno?.SampleChoreoPose("attack", Mathf.Lerp(0.66f, 0.93f, sU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.05f);
                        nanaya?.SampleChoreoPose("spell_channel_two", 0.44f, new Vector3(0f, 0.04f, ez), new Vector3(0f, 0f, tz), blendSec: 0.05f);
                    }
                    else
                    {
                        float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01((afterVisT - contactDur) / followSpan));
                        float tz = Mathf.Lerp(-0.74f, -1.05f, fU);
                        float ez = Mathf.Lerp(0.16f, 1.85f, fU);
                        tohno?.SampleChoreoPose("attack", Mathf.Lerp(0.93f, 1.12f, fU), new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.06f);
                        nanaya?.SampleChoreoPose("stand_hit_1", 0.04f + (afterVisT - contactDur) * 1.15f, new Vector3(0f, 0f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                        if (!impactFired)
                        {
                            impactFired = true;
                            FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: true, resolvedWasPerfect, hitStopDur, branchAccent);
                        }
                    }
                }
                else
                {
                    float fU = TohnoQteDirectorView.EaseOutCubic(Mathf.Clamp01(afterVisT / Mathf.Max(0.24f, beat.AftermathDuration)));
                    float tz = Mathf.Lerp(tStart.z, -1.90f, fU);
                    float ez = Mathf.Lerp(nStart.z, 1.35f, fU);
                    tohno?.SampleChoreoPose("stand_hit_2", 0.04f + afterVisT * 1.15f, new Vector3(0f, 0f, tz), new Vector3(0f, 0f, ez), sealsRemoved: true, blendSec: 0.06f);
                    nanaya?.SampleChoreoPose("spell_channel_two", 0.44f, new Vector3(0f, 0.04f, ez), new Vector3(0f, 0f, tz), blendSec: 0.06f);
                    if (!impactFired && afterVisT >= contactDur)
                    {
                        impactFired = true;
                        FireBeatImpact(dir, owner, entryIndex, unit, trial.Phase, isHit: false, false, 0.058f, branchAccent);
                    }
                }

                fc.Position = dir.Stage(new Vector3(3.55f, 1.18f, 0.10f));
                fc.LookTarget = dir.Stage(new Vector3(0f, 1.16f, 0.10f));
                fc.Fov = 43.0f;
                fc.RollDeg = -1.8f;
                fc.SmoothRate = dir.IsPaused ? 0f : 10f;
                fc.MoonScale = 1.10f;
                fc.VfxTimeScale = inHitStop ? 0.02f : 1.0f;
            }
        }

        // =========================================================================
        // 3-TIER CLEAN VFX DISPATCHER:
        //   Acts 1..8 (Glasses ON)  -> Authentic Steel Sparks (qqqqq) + Razor Anime Needles (metal_bat_gather) + Sonic Rings
        //   Acts 9..11 (Glasses OFF) -> Crisp Mystic Eyes Death-Lines (re1/re2) — ZERO chunky cartoon stars or white blobs!
        // =========================================================================

        void FireBeatImpact(
            TohnoQteDirectorView dir, UnitViews owner, int entryIndex, Unit unit,
            TohnoQtePhase phase, bool isHit, bool isPerfect, float hitStopDur, Color branchAccent)
        {
            var tohno = dir.TohnoActor;
            var nanaya = dir.EnemyActor;
            dir.HitStopRemaining = hitStopDur;

            Vector3 tHand = tohno != null ? tohno.VisualHandWorld : dir.Stage(new Vector3(0f, 1.15f, -0.5f));
            Vector3 nHand = nanaya != null ? nanaya.VisualHandWorld : dir.Stage(new Vector3(0f, 1.15f, 0.5f));
            Vector3 nChest = nanaya != null ? nanaya.VisualChestWorld : dir.Stage(new Vector3(0f, 1.15f, 0.5f));
            Vector3 tChest = tohno != null ? tohno.VisualChestWorld : dir.Stage(new Vector3(0f, 1.15f, -0.5f));

            // Clamp spark contact point strictly inside the true blade gap between the two chests so VFX NEVER spawns on Tohno's face!
            Vector3 delta = nChest - tChest;
            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            float dist = horiz.magnitude;
            Vector3 dirFwd = dist > 0.05f ? horiz / dist : Vector3.forward;
            Vector3 rawHit = isHit ? Vector3.Lerp(tHand, Vector3.Lerp(nHand, nChest, 0.55f), 0.48f) : Vector3.Lerp(nChest, tChest, 0.55f);
            float proj = Vector3.Dot(rawHit - tChest, dirFwd);
            float clampedProj = isHit
                ? Mathf.Clamp(proj, Mathf.Min(0.32f, dist * 0.45f), Mathf.Max(0.36f, dist - 0.14f))
                : Mathf.Clamp(proj, 0.12f, Mathf.Max(0.18f, dist * 0.50f));
            Vector3 hitWorld = tChest + dirFwd * clampedProj;
            hitWorld.y = Mathf.Clamp(rawHit.y, TohnoQteArenaView.StageOrigin.y + 0.86f, TohnoQteArenaView.StageOrigin.y + 1.44f);
            Vector3 hitLocal = hitWorld - TohnoQteArenaView.StageOrigin;
            Vector3 rippleLocal = new Vector3(hitLocal.x, 0f, hitLocal.z);

            if (isHit)
            {
                dir.TriggerCrashZoom(isPerfect ? -5.8f : -4.2f, 0.18f);

                switch (phase)
                {
                    // --- CHAPTER 1 & 2 (GLASSES ON): AUTHENTIC METALLIC SPARKS & RAZOR SILVER FLASHES ---
                    case TohnoQtePhase.Beat1:
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 80f, scale: 1.58f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.78f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.48f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.40f : 1.05f);
                        dir.PlaySfx2D(SfxClaHit, 1.00f);
                        break;

                    case TohnoQtePhase.Beat2:
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: -32f, scale: 1.12f, SteelSilver);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.82f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.52f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.45f : 1.10f);
                        dir.PlaySfx2D(SfxClaHit2, 1.00f);
                        break;

                    case TohnoQtePhase.Beat3:
                        SpawnTohnoPierceBeam(dir, hitLocal, FaceMoon, 0.95f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.78f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.48f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.45f : 1.10f);
                        dir.PlaySfx2D(SfxClaHit18, 0.96f);
                        break;

                    case TohnoQtePhase.Beat4:
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 86f, scale: 1.62f);
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: 14f, scale: 1.08f, SteelSilver);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.76f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.15f, hitWorld, FaceMoon, 0.46f, SteelSilver);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.36f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceMoon, 1.15f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.55f : 1.15f);
                        dir.PlaySfx2D(SfxBladeCut, 0.96f);
                        break;

                    case TohnoQtePhase.Beat5:
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 70f, scale: 1.65f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.84f);
                        dir.SpawnFxWorld(MdxSonicRing, 0.22f, hitWorld, FaceMoon, 0.58f, SteelSilver);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.52f, SteelSilver);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.40f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceMoon, 1.30f, NanayaViolet);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.60f : 1.25f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.88f);
                        dir.PlaySfx2D(SfxClaHit2, 0.92f);
                        break;

                    case TohnoQtePhase.Beat6:
                        // Heroic +X flying side-kick guard break: crisp sonic shockwave + razor silver flash + sparks!
                        SpawnFlashBar(dir, owner, unit, hitLocal, yawDeg: 90f, rollDeg: -18f, scale: 1.10f, SteelSilver);
                        dir.SpawnFxWorld(MdxSonicRing, 0.24f, hitWorld, FaceMoon, 0.68f, SteelSilver);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.84f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.52f, SteelSilver);
                        dir.SpawnFx(owner, unit, MdxGroundRing, 0.40f, new Vector3(hitLocal.x, 0.06f, hitLocal.z), FaceMoon, 1.35f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.65f : 1.25f);
                        dir.PlaySfx2D(SfxHeavySlam, 0.98f);
                        break;

                    case TohnoQtePhase.Beat7:
                        dir.SpawnFxWorld(MdxFlurryTohno, 0.32f, hitWorld, FaceMoon, 1.15f);
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 78f, scale: 1.55f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceMoon, 0.82f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceMoon, 0.50f, SteelSilver);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.55f : 1.20f);
                        dir.PlaySfx2D(SfxClaHit22, 0.98f);
                        break;

                    case TohnoQtePhase.Beat8:
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 180f, rollDeg: -80f, scale: 1.60f);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.28f, hitWorld, FaceTohno, 0.82f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.16f, hitWorld, FaceTohno, 0.52f, SteelSilver);
                        dir.SpawnFx(owner, unit, MdxMirrorBurst, 0.42f, hitLocal, FaceTohno, 0.90f);
                        dir.Arena.TriggerImpactRipple(rippleLocal, SteelSilver, isPerfect ? 1.60f : 1.25f);
                        dir.PlaySfx2D(SfxClaHit23, 1.00f);
                        break;

                    // --- CHAPTER 3 & 4 (GLASSES OFF): RAZOR MYSTIC EYES DEATH-LINES (scaled & offset so initial cores never merge into a white blotch!) ---
                    case TohnoQtePhase.Beat9:
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.42f, hitWorld, Quaternion.Euler(0f, 0f, -18f), 1.38f);
                        dir.SpawnFxWorld(MdxDeathLineRed, 0.40f, hitWorld + new Vector3(0f, 0.14f, 0.22f), Quaternion.Euler(0f, 0f, 24f), 1.20f);
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 82f, scale: 1.55f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceMoon, 0.48f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(rippleLocal, TohnoCyan, isPerfect ? 1.90f : 1.45f);
                        dir.PlaySfx2D(SfxDeathLine, 1.00f);
                        dir.PlaySfx2D(SfxClaHit18, 0.92f);
                        break;

                    case TohnoQtePhase.Beat10:
                        SpawnTohnoCrescent(dir, hitWorld, yawDeg: 0f, rollDeg: 82f, scale: 1.55f);
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.40f, hitWorld, Quaternion.Euler(0f, 0f, 16f), 1.35f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceMoon, 0.48f, TohnoCyan);
                        dir.SpawnFxWorld(MdxSteelSparks, 0.26f, hitWorld, FaceMoon, 0.72f);
                        dir.Arena.TriggerImpactRipple(rippleLocal, TohnoCyan, isPerfect ? 1.75f : 1.35f);
                        dir.PlaySfx2D(SfxClaHit18, 1.00f);
                        dir.PlaySfx2D(SfxDeathLine, 0.85f);
                        break;

                    case TohnoQtePhase.Beat11:
                        // +X hero chase shatter: piercing blue needle + twin offset razor Death-Lines + crisp cyan flash!
                        SpawnTohnoPierceBeam(dir, hitLocal, FaceMoon, 0.90f);
                        dir.SpawnFxWorld(MdxDeathLineCyan, 0.42f, hitWorld, Quaternion.Euler(0f, 0f, -20f), 1.38f);
                        dir.SpawnFxWorld(MdxDeathLineRed, 0.40f, hitWorld + new Vector3(0f, 0.14f, 0.22f), Quaternion.Euler(0f, 0f, 24f), 1.22f);
                        dir.SpawnFxWorld(MdxRazorFlash, 0.18f, hitWorld, FaceMoon, 0.50f, TohnoCyan);
                        dir.Arena.TriggerImpactRipple(rippleLocal, TohnoCyan, isPerfect ? 1.95f : 1.50f);
                        dir.PlaySfx2D(SfxDeathLine, 1.00f);
                        dir.PlaySfx2D(SfxClaHit23, 0.96f);
                        break;
                }

                dir.SpawnGhost(owner, entryIndex, tohno, TohnoGhostTint, TohnoGhostGlow, 0.44f, 0.24f);
                bool awakened = phase >= TohnoQtePhase.Beat9;
                dir.TriggerFlash(
                    isPerfect ? new Color(1.00f, 0.95f, 0.72f, 0.34f) : (awakened ? new Color(0.35f, 0.90f, 1.00f, 0.26f) : new Color(0.82f, 0.92f, 1.00f, 0.22f)),
                    new Color(branchAccent.r, branchAccent.g, branchAccent.b, 0f),
                    isPerfect ? 0.16f : 0.12f);
                FollowCamera.Shake(isPerfect ? 2.40f : 1.65f, isPerfect ? 0.15f : 0.11f);
            }
            else
            {
                dir.TriggerCrashZoom(-3.2f, 0.15f);
                SpawnNanayaCrescent(dir, hitWorld, yawDeg: 180f, rollDeg: -80f, scale: 1.85f);
                dir.SpawnFxWorld(MdxCoarseViolet, 0.36f, hitWorld, FaceTohno * Quaternion.Euler(0f, 0f, 90f), 0.98f);
                dir.SpawnFxWorld(MdxCutViolet, 0.46f, hitWorld, FaceTohno, 1.75f);
                dir.SpawnFxWorld(MdxBloodSlash, 0.44f, hitWorld, FaceTohno, 1.35f);
                dir.Arena.TriggerImpactRipple(rippleLocal, CrimsonDanger, 1.45f);
                dir.PlaySfx2D(phase == TohnoQtePhase.Beat5 || phase == TohnoQtePhase.Beat6 ? SfxHeavySlam : SfxNanayaCut, 0.94f);
                dir.PlaySfx2D(SfxHeavyGraze, 0.84f);
                dir.TriggerFlash(new Color(0.95f, 0.08f, 0.18f, 0.46f), new Color(0.18f, 0f, 0.04f, 0f), 0.20f);
                FollowCamera.Shake(2.40f, 0.16f);
            }
        }
    }
}
