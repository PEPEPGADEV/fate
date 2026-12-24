using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation controller for Tohno Shiki's <see cref="TohnoEvolution.Satsujinki"/> awakening transition
    /// (<c>13.50 s</c> = <c>810</c> ticks @ 60 Hz, triggered at Round 11 start after Round 10 Mansion victory
    /// and via F10 preset 6):
    /// <list type="bullet">
    /// <item><b>Hero camera lock + clean viewport</b>: locks <see cref="FollowCamera"/> onto Tohno while keeping
    /// the normal gameplay angle, pitch, zoom, and roll completely untouched, and hides the HUD for the awakening player.</item>
    /// <item><b>13 accelerating procs (<c>0.55 -> 11.84 s</c>)</b>: each proc simultaneously triggers an unmuffled
    /// <c>QY-T2</c> heartbeat + audio muffle, fullscreen 3D Mystic Eyes Lines of Death + expanding shockwave,
    /// escalating Schizophrenia world distortion (virtual Nanaya stacks <c>50 -> 99</c>: nocturnal Fuyuki lighting,
    /// swirling mist, peripheral ripple, cracked lenses, chromatic glitch), and a brief flicker of the Satsujinki
    /// model (<c>tohno_saju.fbx</c>) over Base Tohno (<c>toono_shiki2.fbx</c>) — snapping cleanly back to normal
    /// world vision between every single proc.</item>
    /// <item><b>Final snap (<c>12.00 -> 13.50 s</c>)</b>: crimson shockwave burst clears the post-process back
    /// to normal world vision as <c>tohno_saju.fbx</c> locks in permanently with a fading Base Tohno silhouette.</item>
    /// </list>
    /// </summary>
    internal sealed class SatsujinkiAwakeningView
    {
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const string SfxWhisper = "TohnoShiki/YY-F2";
        const string SfxSlice = "TohnoShiki/214-KJ";
        const string SfxShatter = "TohnoShiki/YY-F4";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxDeathLineSlice = "TohnoShiki/YY-GQG";
        const string BgmAwakening = "TohnoShiki/SatsujinkiAwakeningBgm";
        const string BgmAwakeningAlt = "TohnoShiki/SatsujinkiAwakeningBgmAlt";

        readonly struct AwakeningBgmTrack
        {
            public readonly string ClipPath;
            public readonly float StartOffsetSec;
            public readonly float VolumeScale;

            public AwakeningBgmTrack(string clipPath, float startOffsetSec, float volumeScale)
            {
                ClipPath = clipPath;
                StartOffsetSec = startOffsetSec;
                VolumeScale = volumeScale;
            }
        }

        static readonly AwakeningBgmTrack[] AwakeningBgmTracks =
        {
            // Monologue + OST: skips 0.70 s leading digital silence; -7.0 dB mean over 0..30 s.
            new AwakeningBgmTrack(BgmAwakening, 0.65f, 0.68f),
            // Alternate vocal theme: immediate start at 0.00 s; quieter master (-13.0 dB mean over 0..30 s) balanced to match.
            new AwakeningBgmTrack(BgmAwakeningAlt, 0.00f, 0.96f),
        };

        const float BgmTotalDurationSec = 30.0f;   // continues past the 13.50 s awakening animation up to 30.0 s total
        const float BgmFadeOutDurationSec = 4.0f;  // smooth fade-out over 26.0 -> 30.0 s

        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx";
        const string MdxMasterSummon = AbilityVisual.SealWArriveEffect;
        const string SfxMasterSummon = "Items/contract";

        const float MasterAppearSec = TohnoShikiD.SatsujinkiAwakeningMasterAppearTick * Simulation.TickDt;
        const float MasterCoilSec = 12.90f;

        const int LateJoinGraceTicks = 15; // 0.25 s @ 60 Hz

        const string BaseClipStand = "stand";
        const string BaseClipMorph = "morph";
        const string BaseClipHit1 = "stand_hit_1";
        const string BaseClipHit2 = "stand_hit_2";

        const string SajuClipReady = "stand_ready";
        const string SajuClipStance = "spell_zhanli";
        const string SajuClipReveal = "spell_zhaiyanzhao";

        const float GhostFadeDuration = 0.55f;
        const float GhostStartAlpha = 0.62f;

        static readonly Color CrimsonTint = new Color(1.00f, 0.14f, 0.22f, 1.00f);
        static readonly Color GoldSummonTint = new Color(1.00f, 0.78f, 0.28f, 1.00f);
        static readonly Color SajuSpectralTint = new Color(0.92f, 0.84f, 0.90f, 1f);
        static readonly Color SajuSpectralGlow = new Color(0.76f, 0.08f, 0.16f, 1f);
        static readonly Color GhostTint = new Color(0.96f, 0.92f, 0.94f, 1f);
        static readonly Color GhostGlow = new Color(0.54f, 0.08f, 0.14f, 1f);

        TohnoComboCloneRig baseRig;
        TohnoComboCloneRig sajuRig;
        TohnoComboCloneRig ghostRig;

        GameObject audioHost;
        AudioSource local2dAudio;
        AudioSource awakeningMusic;

        bool active;
        bool activeOwnHero;
        bool isPaused;
        bool ownsMentalMuffle;
        bool ownedMysticEyes;
        bool awakeningMusicActive;
        float awakeningMusicElapsed;
        float awakeningMusicVolumeScale = 0.68f;
        int awakeningMusicRound = -1;
        int awakeningMusicFreshMatchSeq;
        int lastFiredProcIndex = -1;
        bool finalSnapFired;
        bool masterAppearFired;
        int lastElapsedTicks = -1;
        float visualElapsed;
        float shockPulse;
        float shockProgress;
        float shockSpeed = 1.85f;

        public bool HidesCasterMesh => active;
        public bool LocksOwnCamera => active && activeOwnHero;
        public bool HidesOwnHud => active && activeOwnHero;
        public bool IsMusicActive => awakeningMusicActive && awakeningMusic != null && (awakeningMusic.isPlaying || isPaused || VfxPlayer.Paused);

        public void Reset(bool destroyImmediate) => Reset(destroyImmediate, preserveMusic: false);

        public void ResetPreserveMusic() => Reset(destroyImmediate: false, preserveMusic: true);

        public void StopMusic()
        {
            if (awakeningMusic != null && awakeningMusic.isPlaying)
                awakeningMusic.Stop();
            awakeningMusicActive = false;
            awakeningMusicElapsed = 0f;
            awakeningMusicVolumeScale = 0.68f;
            awakeningMusicRound = -1;
        }

        void Reset(bool destroyImmediate, bool preserveMusic)
        {
            ReleaseMuffleIfOwned();
            DestroyClones();
            if (destroyImmediate || !preserveMusic)
                StopMusic();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref audioHost);
                local2dAudio = null;
                awakeningMusic = null;
            }
            active = false;
            activeOwnHero = false;
            ownedMysticEyes = false;
            lastFiredProcIndex = -1;
            finalSnapFired = false;
            masterAppearFired = false;
            lastElapsedTicks = -1;
            visualElapsed = 0f;
            shockPulse = 0f;
            shockProgress = 0f;
        }

        public void OnPauseChanged(bool paused)
        {
            isPaused = paused;
            if (local2dAudio != null)
            {
                if (paused && local2dAudio.isPlaying) local2dAudio.Pause();
                else if (!paused) local2dAudio.UnPause();
            }
            if (awakeningMusic != null && awakeningMusicActive)
            {
                if (paused && awakeningMusic.isPlaying) awakeningMusic.Pause();
                else if (!paused) awakeningMusic.UnPause();
            }
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            // Clones own independent toono_shiki2 / tohno_saju instances preserved across model swaps.
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit,
            TohnoMysticEyesOverlay mysticEyesOverlay)
        {
            var d = unit != null ? TohnoShikiD.Of(unit) : null;
            if (d == null || !d.IsSatsujinkiAwakening || !unit.IsAlive)
            {
                if (active)
                {
                    if (ownHeroUnit || ownedMysticEyes)
                    {
                        mysticEyesOverlay?.ClearIfOwned();
                        ownedMysticEyes = false;
                    }
                    Reset(destroyImmediate: false, preserveMusic: true);
                }
                StepMusic(drawnWorld, d);
                return false;
            }

            int elapsedTicks = d.SatsujinkiAwakeningElapsedTicks;
            bool justStartedMusic = false;
            if (!active || (lastElapsedTicks >= 0 && elapsedTicks < lastElapsedTicks))
            {
                Reset(destroyImmediate: false, preserveMusic: false);
                active = true;
                float startElapsed = 0f;
                if (elapsedTicks >= LateJoinGraceTicks)
                {
                    float joinSec = d.SatsujinkiAwakeningElapsed;
                    startElapsed = joinSec;
                    for (int i = 0; i < SatsujinkiAwakeningSchedule.Procs.Length; i++)
                    {
                        if (joinSec >= SatsujinkiAwakeningSchedule.Procs[i].StartSec + 0.08f)
                            lastFiredProcIndex = i;
                    }
                    if (elapsedTicks > TohnoShikiD.SatsujinkiAwakeningFinalSnapTick + LateJoinGraceTicks)
                        finalSnapFired = true;
                    if (elapsedTicks > TohnoShikiD.SatsujinkiAwakeningMasterAppearTick + LateJoinGraceTicks)
                        masterAppearFired = true;
                }
                if (ownHeroUnit || !owner.ShouldSuppressGlobalComboCue(unit, hidden))
                {
                    StartAwakeningMusic(drawnWorld, startElapsed);
                    justStartedMusic = true;
                }
            }
            activeOwnHero = ownHeroUnit;
            if (!justStartedMusic)
                StepMusic(drawnWorld, d);

            float simElapsed = d.SatsujinkiAwakeningElapsed;
            if (isPaused || lastElapsedTicks < 0 || elapsedTicks < lastElapsedTicks)
            {
                visualElapsed = simElapsed;
            }
            else if (elapsedTicks != lastElapsedTicks)
            {
                visualElapsed = Mathf.Clamp(
                    visualElapsed + Time.deltaTime * Mathf.Max(0f, unit.TimeScale),
                    simElapsed,
                    simElapsed + Simulation.TickDt * 0.99f);
            }
            else
            {
                visualElapsed = Mathf.Min(
                    simElapsed + Simulation.TickDt * 0.99f,
                    visualElapsed + Time.deltaTime * Mathf.Max(0f, unit.TimeScale));
            }
            lastElapsedTicks = elapsedTicks;

            float udt = isPaused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (shockPulse > 0f && udt > 0f)
                shockPulse = Mathf.Max(0f, shockPulse - udt * 2.4f);
            if (shockProgress > 0f && udt > 0f)
            {
                shockProgress += udt * shockSpeed;
                if (shockProgress >= 1f)
                {
                    shockProgress = 0f;
                    shockPulse = 0f;
                }
            }

            var sample = SatsujinkiAwakeningSchedule.Sample(visualElapsed);

            Vector3 groundPos = WorldScale.ToWorld(unit.Position);
            Vector3 fwd = ResolveFacing(unit.Facing);
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);

            owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);

            Unit pairedMaster = drawnWorld != null ? drawnWorld.GetMaster(unit) : null;
            bool hasMasterConfrontation = pairedMaster != null && !MasterCore.IsPermanentlyDead(pairedMaster);
            bool masterMaterialized = hasMasterConfrontation
                && pairedMaster.MasterState == MasterState.Active
                && MasterCore.IsExecutionLocked(pairedMaster);
            if (masterMaterialized)
                owner.HideCinematicChromeFor(pairedMaster.Id, hideBar: true, hideOutline: true);

            bool sceneVisible = ownHeroUnit || !hidden;

            // 1. Trigger one-shot beat cues (heartbeat audio, Death-Line shockwave, model flicker VFX, final snap burst, Master confrontation beats).
            StepCues(owner, unit, pairedMaster, masterMaterialized, groundPos, fwdRot, visualElapsed, in sample, ownHeroUnit, sceneVisible);

            // 2. Drive crisp per-proc mental muffle & combined Mystic Eyes + escalating Schizophrenia 50->99 post-process.
            if (ownHeroUnit)
            {
                if (sample.InProc && sample.AudioMuffle01 > 0.01f)
                {
                    ViewClock.SetMentalMuffle(sample.AudioMuffle01, dt: -1f);
                    ownsMentalMuffle = true;
                }
                else
                {
                    ReleaseMuffleIfOwned();
                }

                float liveShockPulse = sample.InProc ? shockPulse : 0f;
                float liveShockProg = sample.InProc ? shockProgress : 0f;
                mysticEyesOverlay?.StepSatsujinkiAwakening(drawnWorld, unit, e, in sample, liveShockPulse, liveShockProg, udt);
                ownedMysticEyes = mysticEyesOverlay != null;
            }
            else
            {
                ReleaseMuffleIfOwned();
                if (ownedMysticEyes)
                {
                    mysticEyesOverlay?.ClearIfOwned();
                    ownedMysticEyes = false;
                }
            }

            // 3. Update Base Tohno <-> Satsujinki flickering rigs + final snap ghost silhouette.
            UpdateActorRigs(owner, groundPos, fwd, fwdRot, visualElapsed, in sample, sceneVisible, hasMasterConfrontation);

            // NOTE: Intentionally NEVER queues any camera override or moves FollowCamera.
            return true;
        }

        void StepCues(
            UnitViews owner,
            Unit unit,
            Unit pairedMaster,
            bool masterMaterialized,
            Vector3 groundPos,
            Quaternion fwdRot,
            float elapsed,
            in SatsujinkiAwakeningSample sample,
            bool ownHeroUnit,
            bool sceneVisible)
        {
            if (sample.InProc && sample.ProcIndex > lastFiredProcIndex)
            {
                lastFiredProcIndex = sample.ProcIndex;
                float mad = sample.Madness01;

                if (ownHeroUnit)
                {
                    // Unmuffled 2D heartbeat QY-T2 accelerating in pitch and intensity across procs (50 -> 99),
                    // layered with subtle escalating whisper -> blade slice -> shatter cues (no slash VFX).
                    PlayLocal2D(SfxHeartbeat, Mathf.Lerp(0.80f, 1.00f, mad), pitch: Mathf.Lerp(0.90f, 1.14f, mad));
                    if (sample.ProcIndex <= 3)
                        PlayLocal2D(SfxWhisper, 0.36f, pitch: Mathf.Lerp(0.84f, 0.92f, sample.ProcIndex / 3f));
                    else if (sample.ProcIndex <= 8)
                        PlayLocal2D(SfxSlice, Mathf.Lerp(0.26f, 0.40f, (sample.ProcIndex - 4) / 4f), pitch: Mathf.Lerp(0.94f, 1.12f, mad));
                    else
                        PlayLocal2D(SfxShatter, Mathf.Lerp(0.42f, 0.62f, (sample.ProcIndex - 9) / 3f), pitch: Mathf.Lerp(0.88f, 1.06f, mad));

                    shockPulse = Mathf.Lerp(0.68f, 1.00f, mad);
                    shockProgress = 0.001f;
                    shockSpeed = Mathf.Lerp(1.85f, 2.95f, mad);

                    // Crisp brief crimson edge beat flash (transparent enough to showcase Eyes + Schizo world clearly).
                    float flashAlpha = Mathf.Lerp(0.14f, 0.28f, mad);
                    GameHud.TriggerScreenFlash(
                        new Color(0.86f, 0.05f, 0.14f, flashAlpha),
                        new Color(0.08f, 0.00f, 0.02f, 0f),
                        Mathf.Lerp(0.15f, 0.10f, mad));
                }
                else if (sceneVisible)
                {
                    owner.PlayPositionalSound(SfxHeartbeat, groundPos, unit.TimeScale, unit.Id,
                        volumeScale: Mathf.Lerp(0.38f, 0.65f, mad), spatial: true, bypassEnvironmentMuffle: false);
                }
            }

            if (sample.IsFinalSnap && !finalSnapFired)
            {
                finalSnapFired = true;
                shockPulse = 0f;
                shockProgress = 0f;

                if (sceneVisible)
                {
                    var wave = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.52f, groundPos + Vector3.up * 0.12f, fwdRot, destroyImmediate: true);
                    if (wave != null) { wave.Scale = 1.25f; wave.SetTint(CrimsonTint); wave.BindClock(unit.Id, 2.0f); wave.TimeScale = 2.0f; }

                    var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.50f, groundPos + Vector3.up * 0.08f, fwdRot, destroyImmediate: true);
                    if (circle != null) { circle.Scale = 1.45f; circle.SetTint(CrimsonTint); circle.BindClock(unit.Id, 1.8f); circle.TimeScale = 1.8f; }
                }

                if (ownHeroUnit)
                {
                    PlayLocal2D(SfxHeartbeat, 1.00f, pitch: 0.84f);
                    PlayLocal2D(SfxFlash, 0.96f, pitch: 1.00f);
                    PlayLocal2D(SfxDeathLineSlice, 0.96f, pitch: 1.00f);
                    PlayLocal2D(SfxShatter, 0.62f, pitch: 0.92f);
                    GameHud.TriggerScreenFlash(
                        new Color(0.92f, 0.08f, 0.16f, 0.36f),
                        new Color(0.10f, 0.00f, 0.02f, 0f),
                        0.28f);
                }
                else if (sceneVisible)
                {
                    owner.PlayPositionalSound(SfxHeartbeat, groundPos, unit.TimeScale, unit.Id, volumeScale: 0.55f, spatial: true);
                    owner.PlayPositionalSound(SfxFlash, groundPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, spatial: true);
                    owner.PlayPositionalSound(SfxDeathLineSlice, groundPos, unit.TimeScale, unit.Id, volumeScale: 0.90f, spatial: true);
                }
            }

            if (masterMaterialized && pairedMaster != null)
            {
                Vector3 masterGround = WorldScale.ToWorld(pairedMaster.Position);
                Quaternion masterRot = Quaternion.LookRotation(ResolveFacing(pairedMaster.Facing), Vector3.up);

                if (!masterAppearFired && elapsed >= MasterAppearSec - 1e-3f)
                {
                    masterAppearFired = true;
                    if (sceneVisible)
                    {
                        var summon = owner.SpawnTimed(MdxMasterSummon, pairedMaster, -1, null, 0.90f, masterGround + Vector3.up * 0.08f, masterRot, destroyImmediate: true);
                        if (summon != null) { summon.Scale = 1.25f; summon.BindClock(unit.Id, 1.0f); }

                        var ring = owner.SpawnTimed(MdxCastCircle, pairedMaster, -1, null, 0.65f, masterGround + Vector3.up * 0.06f, masterRot, destroyImmediate: true);
                        if (ring != null) { ring.Scale = 1.30f; ring.SetTint(GoldSummonTint); ring.BindClock(unit.Id, 1.2f); ring.TimeScale = 1.2f; }
                    }
                    if (ownHeroUnit)
                    {
                        PlayLocal2D(SfxMasterSummon, 0.88f, pitch: 0.96f);
                    }
                    else if (sceneVisible)
                    {
                        owner.PlayPositionalSound(SfxMasterSummon, masterGround, unit.TimeScale, pairedMaster.Id, volumeScale: 0.80f, spatial: true);
                    }
                }
            }
        }

        void UpdateActorRigs(
            UnitViews owner,
            Vector3 groundPos,
            Vector3 fwd,
            Quaternion fwdRot,
            float elapsed,
            in SatsujinkiAwakeningSample sample,
            bool visible,
            bool hasMasterConfrontation)
        {
            if (!visible)
            {
                if (baseRig != null) baseRig.SetOpaqueSolid(false);
                if (sajuRig != null) sajuRig.SetOpaqueSolid(false);
                if (ghostRig != null) ghostRig.SetOpaqueSolid(false);
                return;
            }

            if (sample.IsFinalSnap)
            {
                if (baseRig != null) baseRig.SetOpaqueSolid(false);

                EnsureSajuRig(owner);
                if (sajuRig != null)
                {
                    sajuRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                    sajuRig.SetOpaqueSolid(true);
                    float postSnap = Mathf.Max(0f, elapsed - SatsujinkiAwakeningSchedule.FinalSnapSec);
                    if (hasMasterConfrontation)
                    {
                        // Keep blindfold ON during the 12.00..13.50 s Master confrontation beat so True Tohno G Cut 0
                        // (spell_zhaiyanzhao at 13.50 s) dramatically claws the blindfold off right in front of the Master.
                        if (elapsed >= MasterCoilSec && sajuRig.Anim != null && sajuRig.Anim[SajuClipStance] != null)
                        {
                            float coilT = Mathf.Clamp((elapsed - MasterCoilSec) / 0.60f, 0f, 1f);
                            sajuRig.Sample(SajuClipStance, Mathf.Lerp(0.04f, 0.34f, coilT), forceGlassesOff: false);
                        }
                        else
                        {
                            float readyLen = sajuRig.Anim != null && sajuRig.Anim[SajuClipReady] != null
                                ? Mathf.Max(0.1f, sajuRig.Anim[SajuClipReady].length)
                                : 2.0f;
                            sajuRig.Sample(SajuClipReady, Mathf.Repeat(postSnap, readyLen), forceGlassesOff: false);
                        }
                    }
                    else if (sajuRig.Anim != null && sajuRig.Anim[SajuClipReveal] != null)
                    {
                        // Play spell_zhaiyanzhao ("remove blindfold") smoothly across the full 1.50 s reveal
                        // (0.00 -> 1.28 s) and hold the extended-arm pose until awakening finishes — never snapping to stand_ready.
                        sajuRig.Sample(SajuClipReveal, Mathf.Clamp(postSnap * 0.86f, 0f, 1.28f), forceGlassesOff: false);
                    }
                    else
                    {
                        float readyLen = sajuRig.Anim != null && sajuRig.Anim[SajuClipReady] != null
                            ? Mathf.Max(0.1f, sajuRig.Anim[SajuClipReady].length)
                            : 2.0f;
                        sajuRig.Sample(SajuClipReady, Mathf.Repeat(postSnap, readyLen), forceGlassesOff: false);
                    }
                }

                float ghostAge = elapsed - SatsujinkiAwakeningSchedule.FinalSnapSec;
                if (ghostAge >= 0f && ghostAge < GhostFadeDuration)
                {
                    if (ghostRig == null)
                    {
                        var tohnoPrefab = owner.ResolveTohnoShikiModel(0);
                        if (tohnoPrefab != null)
                            ghostRig = TohnoComboCloneRig.Spawn(tohnoPrefab, "SatsujinkiAwakening_BaseGhost", isTohnoCaster: true);
                    }
                    if (ghostRig != null)
                    {
                        float fadeU = Mathf.Clamp01(ghostAge / GhostFadeDuration);
                        ghostRig.Root.transform.SetPositionAndRotation(groundPos - fwd * (0.35f * fadeU), fwdRot);
                        ghostRig.Sample(BaseClipHit1, 0.22f, forceGlassesOff: true);
                        ghostRig.SetTintedAlpha(GhostStartAlpha * (1f - fadeU), GhostTint, GhostGlow, depthPrepass: true, forceFadeMaterial: true);
                    }
                }
                else if (ghostRig != null)
                {
                    ghostRig.SetOpaqueSolid(false);
                }
                return;
            }

            if (ghostRig != null) ghostRig.SetOpaqueSolid(false);

            // Base Tohno rig (visible during normal gaps and early translucent flickers).
            if (sample.BaseModelVisible)
            {
                EnsureBaseRig(owner);
                if (baseRig != null)
                {
                    baseRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                    baseRig.SetOpaqueSolid(true);
                    SampleBaseTohnoPose(baseRig, elapsed, in sample);
                }
            }
            else if (baseRig != null)
            {
                baseRig.SetOpaqueSolid(false);
            }

            // Satsujinki flicker rig (spectral overlay on procs 0..2, solid full-model snap on procs 3..12).
            if (sample.ShowSatsujinkiModel)
            {
                EnsureSajuRig(owner);
                if (sajuRig != null)
                {
                    sajuRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                    SampleSatsujinkiFlickerPose(sajuRig, in sample);
                    if (sample.SatsujinkiModelAlpha >= 0.99f)
                        sajuRig.SetOpaqueSolid(true);
                    else
                        sajuRig.SetTintedAlpha(sample.SatsujinkiModelAlpha, SajuSpectralTint, SajuSpectralGlow, depthPrepass: true, forceFadeMaterial: true);
                }
            }
            else if (sajuRig != null)
            {
                sajuRig.SetOpaqueSolid(false);
            }
        }

        static void SampleBaseTohnoPose(TohnoComboCloneRig rig, float elapsed, in SatsujinkiAwakeningSample sample)
        {
            bool glassesOff = sample.InProc && sample.ProcIndex >= 8;
            if (sample.InProc)
            {
                // Sharp recoil/strain jolt on every proc beat (alternating hunch & chest recoil).
                string hitClip = (sample.ProcIndex % 3 == 2) ? BaseClipHit2 : BaseClipHit1;
                float clipT = Mathf.Lerp(0.04f, 0.34f, sample.ProcProgress01);
                rig.Sample(hitClip, clipT, forceGlassesOff: glassesOff);
                return;
            }

            if (sample.ProcIndex < 4)
            {
                // Early calm & gaps: composed Base Tohno ready stance (glasses ON).
                float standLen = rig.Anim != null && rig.Anim[BaseClipStand] != null
                    ? Mathf.Max(0.1f, rig.Anim[BaseClipStand].length)
                    : 2.0f;
                rig.Sample(BaseClipStand, Mathf.Repeat(elapsed, standLen), forceGlassesOff: false);
            }
            else if (sample.ProcIndex < 8)
            {
                // Mid gaps (virtual 69..83 stacks): hand raised toward spectacles as headache builds (morph 0.36..0.64 s).
                float morphU = Mathf.Clamp01((sample.ProcIndex - 4) / 4f);
                float morphT = Mathf.Lerp(0.36f, 0.64f, morphU) + 0.03f * Mathf.Sin(elapsed * 5.2f);
                rig.Sample(BaseClipMorph, morphT, forceGlassesOff: false);
            }
            else
            {
                // Late gaps (virtual 87..99 stacks): hunched strain struggling to stay upright between rapid beats.
                float strainT = 0.14f + 0.04f * Mathf.Sin(elapsed * 9.0f);
                rig.Sample(BaseClipHit1, strainT, forceGlassesOff: false);
            }
        }

        static void SampleSatsujinkiFlickerPose(TohnoComboCloneRig rig, in SatsujinkiAwakeningSample sample)
        {
            if (sample.ProcIndex <= 2)
            {
                // Early spectral glimpses: cold arm-up silhouette (spell_zhanli).
                rig.Sample(SajuClipStance, Mathf.Lerp(0.02f, 0.24f, sample.ProcProgress01), forceGlassesOff: false);
            }
            else if (sample.ProcIndex <= 7)
            {
                // Mid solid flickers: alternate iconic Satsujinki ready stance & spell_zhanli.
                if ((sample.ProcIndex & 1) == 0)
                    rig.Sample(SajuClipStance, Mathf.Lerp(0.05f, 0.28f, sample.ProcProgress01), forceGlassesOff: false);
                else
                    rig.Sample(SajuClipReady, Mathf.Repeat(sample.ProcIndex * 0.37f + sample.ProcProgress01 * 0.4f, 1.95f), forceGlassesOff: false);
            }
            else
            {
                // Late frantic flickers (87..99 stacks): hand on blindfold / scarf sweep (spell_zhaiyanzhao) & stand_ready.
                if ((sample.ProcIndex & 1) == 0)
                    rig.Sample(SajuClipReveal, Mathf.Lerp(0.04f, 0.36f, sample.ProcProgress01), forceGlassesOff: false);
                else
                    rig.Sample(SajuClipReady, Mathf.Repeat(sample.ProcIndex * 0.29f + sample.ProcProgress01 * 0.35f, 1.95f), forceGlassesOff: false);
            }
        }

        void EnsureBaseRig(UnitViews owner)
        {
            if (baseRig != null) return;
            var prefab = owner.ResolveTohnoShikiModel(0);
            if (prefab != null)
                baseRig = TohnoComboCloneRig.Spawn(prefab, "SatsujinkiAwakening_Base", isTohnoCaster: true);
        }

        void EnsureSajuRig(UnitViews owner)
        {
            if (sajuRig != null) return;
            var prefab = owner.ResolveTohnoShikiModel(2);
            if (prefab != null)
                sajuRig = TohnoComboCloneRig.Spawn(prefab, "SatsujinkiAwakening_Saju", isTohnoCaster: false);
        }

        void EnsureLocal2dAudio()
        {
            if (local2dAudio != null && awakeningMusic != null) return;
            if (audioHost == null)
                audioHost = new GameObject("SatsujinkiAwakeningAudio") { hideFlags = HideFlags.DontSave };
            if (local2dAudio == null)
            {
                local2dAudio = audioHost.AddComponent<AudioSource>();
                local2dAudio.spatialBlend = 0f;
                local2dAudio.playOnAwake = false;
                local2dAudio.priority = 32;
                local2dAudio.bypassEffects = true;
                local2dAudio.bypassListenerEffects = true;
            }
            if (awakeningMusic == null)
            {
                awakeningMusic = audioHost.AddComponent<AudioSource>();
                awakeningMusic.spatialBlend = 0f;
                awakeningMusic.playOnAwake = false;
                awakeningMusic.loop = false;
                awakeningMusic.priority = 28;
                awakeningMusic.bypassEffects = true;
                awakeningMusic.bypassListenerEffects = true;
            }
        }

        void StartAwakeningMusic(Simulation drawnWorld, float initialElapsed)
        {
            StopMusic();
            if (!GameSettings.Current.MusicEnabled) return;
            if (drawnWorld != null && drawnWorld.Rounds.Enabled && drawnWorld.Rounds.MatchEnded) return;
            if (initialElapsed >= BgmTotalDurationSec - 0.10f) return;

            EnsureLocal2dAudio();
            if (awakeningMusic == null) return;

            int startIdx = UnityEngine.Random.Range(0, AwakeningBgmTracks.Length);
            AwakeningBgmTrack track = default;
            AudioClip clip = null;
            for (int i = 0; i < AwakeningBgmTracks.Length; i++)
            {
                var candidate = AwakeningBgmTracks[(startIdx + i) % AwakeningBgmTracks.Length];
                var loaded = UnitViews.LoadClip(candidate.ClipPath);
                if (loaded != null)
                {
                    track = candidate;
                    clip = loaded;
                    break;
                }
            }
            if (clip == null) return;

            float clampedElapsed = Mathf.Max(0f, initialElapsed);
            float startTime = Mathf.Clamp(track.StartOffsetSec + clampedElapsed, 0f, Mathf.Max(0f, clip.length - 0.10f));
            awakeningMusicVolumeScale = track.VolumeScale;
            awakeningMusic.clip = clip;
            awakeningMusic.loop = false;
            awakeningMusic.time = startTime;
            awakeningMusic.volume = ComputeAwakeningMusicVolume(clampedElapsed, awakeningMusicVolumeScale);
            awakeningMusic.Play();
            if (isPaused || VfxPlayer.Paused) awakeningMusic.Pause();

            awakeningMusicActive = true;
            awakeningMusicElapsed = clampedElapsed;
            awakeningMusicRound = drawnWorld != null && drawnWorld.Rounds.Enabled ? drawnWorld.Rounds.RoundNumber : -1;
            awakeningMusicFreshMatchSeq = drawnWorld != null ? drawnWorld.Rounds.FreshMatchSeq : 0;
        }

        public void StepMusic(Simulation drawnWorld, TohnoShikiD d)
        {
            if (!awakeningMusicActive) return;
            if (awakeningMusic == null || awakeningMusic.clip == null || !GameSettings.Current.MusicEnabled)
            {
                StopMusic();
                return;
            }
            if (d != null && !d.IsSatsujinkiAwakening && d.Evolution != TohnoEvolution.Satsujinki)
            {
                StopMusic();
                return;
            }
            if (drawnWorld != null)
            {
                if (drawnWorld.Rounds.FreshMatchSeq != awakeningMusicFreshMatchSeq)
                {
                    StopMusic();
                    return;
                }
                if (drawnWorld.Rounds.Enabled)
                {
                    if (drawnWorld.Rounds.MatchEnded
                        || drawnWorld.Rounds.Duel.IsActive
                        || (awakeningMusicRound >= 0 && drawnWorld.Rounds.RoundNumber != awakeningMusicRound))
                    {
                        StopMusic();
                        return;
                    }
                }
            }
            if (isPaused || VfxPlayer.Paused) return;

            awakeningMusicElapsed += Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f);
            if (awakeningMusicElapsed >= BgmTotalDurationSec || !awakeningMusic.isPlaying)
            {
                StopMusic();
                return;
            }
            awakeningMusic.volume = ComputeAwakeningMusicVolume(awakeningMusicElapsed, awakeningMusicVolumeScale);
        }

        static float ComputeAwakeningMusicVolume(float elapsed, float volumeScale)
        {
            float fadeStart = BgmTotalDurationSec - BgmFadeOutDurationSec;
            float fadeRemain = 1f;
            if (elapsed > fadeStart)
            {
                float u = Mathf.Clamp01((elapsed - fadeStart) / BgmFadeOutDurationSec);
                fadeRemain = 1f - u * u * (3f - 2f * u);
            }
            return GameSettings.Current.MusicVolume * volumeScale * fadeRemain;
        }

        void PlayLocal2D(string clipPath, float volumeScale, float pitch = 1f)
        {
            EnsureLocal2dAudio();
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null || local2dAudio == null) return;
            local2dAudio.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            local2dAudio.PlayOneShot(clip, GameSettings.Current.MasterVolume * GameSettings.Current.SfxVolume * Mathf.Clamp01(volumeScale));
        }

        void ReleaseMuffleIfOwned()
        {
            if (!ownsMentalMuffle) return;
            ownsMentalMuffle = false;
            ViewClock.SetMentalMuffle(0f, dt: -1f);
        }

        void DestroyClones()
        {
            baseRig?.DestroyRig();
            baseRig = null;
            sajuRig?.DestroyRig();
            sajuRig = null;
            ghostRig?.DestroyRig();
            ghostRig = null;
        }

        static Vector3 ResolveFacing(System.Numerics.Vector2 facing)
        {
            var v = new Vector3(facing.X, 0f, facing.Y);
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }
    }
}
