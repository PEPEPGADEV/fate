using System;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Silence-first procedural + spatialized survival-horror soundscape strictly for Tohno Shiki's first-person Void Mansion:
    /// <list type="bullet">
    /// <item><b>Master silence budget &amp; threat ducking</b>: whisper-quiet room tone and outer-wall/2F midnight drafts duck down to 15% while pausing all random ambient cues whenever Strashilka stalks, Nanaya locks on/lunges, or a trap springs.</item>
    /// <item><b>Unified Ambient Event Director</b>: strict single-slot 11.5..19.5 s silence gate shared across creaks, floor-aware 3D architectural hauntings, rear-shoulder paranoia cues, and room-localized wing landmarks (Grand Foyer antique clock within 13.5 m, SW Ballroom piano within 15 m, SE Tatami furin within 13 m, East Library cues within 14 m).</item>
    /// <item><b>Visceral predator audio</b>: state-driven Nanaya apparitions (quiet crossing steps, dead-still LockOn freeze with 4D-Q blade draw + cold low voice, frantic Lunging sprint + LTL-SC rush), vacuum-silence <c>QY-T2</c> heartbeat, acute bowed-glass dread bed, and subtle Guiding Tohno memory sighs without footstep clutter.</item>
    /// <item><b>Tightened collectible hums &amp; tactile cues</b>: close-range Shard/Key/Exit resonances, crisp <c>QY-T3</c> glasses toggle, door-warp spatial fold, 3D door-slam trap, decoy shard trap, sanctuary chime, 3D mirror crack, Squash stalker cues, and final-15 s clock tolls.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidAudioView
    {
        const string SfxRealHeartbeat = "TohnoShiki/QY-T2";
        const string SfxGlassesClick = "TohnoShiki/QY-T3";
        const string SfxNanayaPassBy = "TohnoShiki/LTL-SC";
        const string SfxKnifeRing = "TohnoShiki/4D-Q";
        const string SfxNanayaName = "TohnoShiki/QY-G4";
        const string SfxNanayaNeck = "TohnoShiki/QY_YX_R41";
        const string SfxClockTick = "Items/D_Tick";
        const string SfxClockTok = "Items/D_Tok";
        const string SfxSquashThump = "Items/Squash/gargantuar_thump";
        const string SfxSquashHmm1 = "Items/Squash/squash_hmm";
        const string SfxSquashHmm2 = "Items/Squash/squash_hmm2";

        static readonly string[] NanayaPhantomVoices =
        {
            "TohnoShiki/QY_YX_R41", // "Sono kubi..." ("That neck...")
            "TohnoShiki/QY_YX_R42", // "Ore ga moraiukeru" ("I'll take it for myself")
            "TohnoShiki/QY-G4",     // "Nanaya..."
            "TohnoShiki/QY_YX_F22", // "Akireta" ("How pathetic...")
            "TohnoShiki/QY_YX_W2",  // "Ososugirun da yo" ("You're way too slow!")
        };

        static readonly string[] DistantVoidHauntVoices =
        {
            "TohnoShiki/VoidHauntScream",
            "TohnoShiki/VoidHauntLois",
            "TohnoShiki/VoidHauntHitogami",
        };

        static AudioClip[] woodStepClips;
        static AudioClip phantomStepClip;
        static AudioClip ambientDroneClip;
        static AudioClip windRainClip;
        static AudioClip houseCreakClip;
        static AudioClip heartbeatClip;
        static AudioClip shardHumClip;
        static AudioClip keyHumClip;
        static AudioClip glassesOffClip;
        static AudioClip glassesOnClip;
        static AudioClip doorKnockClip;
        static AudioClip shardChordClip;
        static AudioClip keyJingleClip;
        static AudioClip echoSighClip;
        static AudioClip clockTickClip;
        static AudioClip clockBellClip;
        static AudioClip tinnitusClip;
        static AudioClip nanayaWhisperClip;
        static AudioClip doorCreakClip;
        static AudioClip doorSlamClip;
        static AudioClip exitHumClip;
        static AudioClip eyesLockedClip;
        static AudioClip crouchClothStepClip;
        static AudioClip[] sprintStepClips;
        static AudioClip doorWarpWhooshClip;
        static AudioClip doorSlamTrapClip;
        static AudioClip doorknobRattleClip;
        static AudioClip muffledStepClip;
        static AudioClip barricadeBumpClip;
        static AudioClip decoyShardTrapClip;
        static AudioClip sanctuaryChimeClip;
        static AudioClip mirrorCrackClip;
        static AudioClip foyerClockTickClip;
        static AudioClip foyerClockTockClip;
        static AudioClip[] ballroomPianoClips;
        static AudioClip furinChimeClip;
        static AudioClip libraryBookThudClip;
        static AudioClip shutterRattleClip;
        static AudioClip breathClip;
        static AudioClip keyUnlockClip;
        static AudioClip ceilingFootstepClip;
        static AudioClip downstairsThudClip;
        static AudioClip furnitureScrapeClip;
        static AudioClip waterDripClip;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly VoidPhantomViewState[] phantomBuf = new VoidPhantomViewState[TohnoVoidTrial.MaxPhantoms];
        readonly VoidGuideEchoViewState[] guideBuf = new VoidGuideEchoViewState[TohnoVoidTrial.MaxGuideEchoes];
        readonly VoidShardViewState[] shardBuf = new VoidShardViewState[TohnoVoidTrial.MaxMemoryShards];

        GameObject rootGo;
        AudioSource ambientSrc;
        AudioSource windRainSrc;
        AudioSource fx2DSrc;
        AudioSource heartbeat2DSrc;
        AudioSource phantom3DSrc;
        AudioSource phantomVoice3DSrc;
        AudioSource guide3DSrc;
        AudioSource shardHum3DSrc;
        AudioSource keyHum3DSrc;
        AudioSource exitHum3DSrc;
        AudioSource door3DSrc;
        AudioSource paranoia3DSrc;
        AudioSource floorEvent3DSrc;
        AudioSource distantHaunt3DSrc;
        AudioSource tinnitusSrc;
        AudioSource breathSrc;
        AudioSource keyUnlockSrc;
        AudioSource trap3DSrc;
        AudioSource mirror3DSrc;
        AudioSource mirrorVoice3DSrc;
        AudioSource landmarkClock3DSrc;
        AudioSource landmarkPiano3DSrc;
        AudioSource landmarkFurin3DSrc;
        AudioSource landmarkLibrary3DSrc;
        AudioSource squash3DSrc;

        float globalAmbEventCooldown = 9.0f;
        float threatSilenceHold;
        float mixDuck = 1.0f;
        float windGustClock;
        float heartbeatTimer;
        float phantomStepTimer;
        float guideEchoCooldown;
        float phantomVoiceCooldown;
        float distantHauntTimer = 5.0f;
        Vector3 distantHauntOffset;
        float doorAudioCooldown;
        float decoyVoiceEchoTimer;
        float slamTrapRemaining;
        float slamTrapElapsed;
        float slamRattleTimer;
        float slamMuffledStepTimer;
        Vector3 slamTrapPos;
        int ceilingStepsRemaining;
        float ceilingStepTimer;
        Vector3 ceilingStepPos;
        Vector3 ceilingStepStride;
        float landmarkClockTimer = 0.85f;
        bool foyerClockIsTick = true;
        int lastAmbCategory = -1;
        int lastPianoNoteIndex = -1;
        int lastPhantomVoiceIndex = -1;
        int lastDistantHauntIndex = -1;
        int lastClockSecond = -1;
        int stepVariantIndex;
        bool wasRevealEyes;
        bool hasRevealInit;
        bool doorHooked;
        bool paused;
        bool mirrorVoiceToggle;
        bool squashHmmToggle;

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            PauseSource(ambientSrc, isPaused);
            PauseSource(windRainSrc, isPaused);
            PauseSource(fx2DSrc, isPaused);
            PauseSource(heartbeat2DSrc, isPaused);
            PauseSource(phantom3DSrc, isPaused);
            PauseSource(phantomVoice3DSrc, isPaused);
            PauseSource(guide3DSrc, isPaused);
            PauseSource(shardHum3DSrc, isPaused);
            PauseSource(keyHum3DSrc, isPaused);
            PauseSource(exitHum3DSrc, isPaused);
            PauseSource(door3DSrc, isPaused);
            PauseSource(paranoia3DSrc, isPaused);
            PauseSource(floorEvent3DSrc, isPaused);
            PauseSource(distantHaunt3DSrc, isPaused);
            PauseSource(tinnitusSrc, isPaused);
            PauseSource(breathSrc, isPaused);
            PauseSource(keyUnlockSrc, isPaused);
            PauseSource(trap3DSrc, isPaused);
            PauseSource(mirror3DSrc, isPaused);
            PauseSource(mirrorVoice3DSrc, isPaused);
            PauseSource(landmarkClock3DSrc, isPaused);
            PauseSource(landmarkPiano3DSrc, isPaused);
            PauseSource(landmarkFurin3DSrc, isPaused);
            PauseSource(landmarkLibrary3DSrc, isPaused);
            PauseSource(squash3DSrc, isPaused);
        }

        public void Step(
            Unit unit,
            IVoidTrialAbility provider,
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float udt)
        {
            if (unit == null || provider == null || !state.Active)
            {
                StopAll();
                return;
            }

            EnsureSources();
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);
            if (!doorHooked)
            {
                TohnoMansionDoorController.OnVoidDoorOpened += HandleVoidDoorOpened;
                doorHooked = true;
            }

            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            float ambVol = Mathf.Clamp01(GameSettings.Current.SfxVolume * 0.55f);

            // 1. Clean Glasses ON / OFF tactile audio feedback: crisp real QY-T3 click + subtle glassy resonance tail.
            if (!hasRevealInit)
            {
                wasRevealEyes = state.RevealTrail;
                hasRevealInit = true;
            }
            else if (state.RevealTrail != wasRevealEyes)
            {
                wasRevealEyes = state.RevealTrail;
                if (fx2DSrc != null)
                {
                    fx2DSrc.panStereo = 0f;
                    fx2DSrc.pitch = state.RevealTrail ? 1.0f : 0.96f;
                    var realClick = UnitViews.LoadClip(SfxGlassesClick);
                    var glassesClip = state.RevealTrail ? glassesOffClip : glassesOnClip;
                    if (realClick != null)
                    {
                        fx2DSrc.PlayOneShot(realClick, sfxVol * 0.40f);
                        if (glassesClip != null)
                            fx2DSrc.PlayOneShot(glassesClip, sfxVol * 0.18f);
                    }
                    else if (glassesClip != null)
                    {
                        fx2DSrc.PlayOneShot(glassesClip, sfxVol * 0.44f);
                    }
                }
            }

            if (paused || udt <= 0f) return;

            if (doorAudioCooldown > 0f) doorAudioCooldown = Mathf.Max(0f, doorAudioCooldown - udt);
            if (threatSilenceHold > 0f) threatSilenceHold = Mathf.Max(0f, threatSilenceHold - udt);
            if (phantomVoiceCooldown > 0f) phantomVoiceCooldown = Mathf.Max(0f, phantomVoiceCooldown - udt);
            if (guideEchoCooldown > 0f) guideEchoCooldown = Mathf.Max(0f, guideEchoCooldown - udt);

            // 2. Scan active walking Nanaya apparitions once and compute Master Silence Budget & Global Threat Ducking.
            int phCount = provider.CopyVoidPhantoms(unit, phantomBuf);
            float nearestPhDist = float.MaxValue;
            Vector3 nearestPhPos = Vector3.zero;
            for (int i = 0; i < phCount; i++)
            {
                if (!phantomBuf[i].Active) continue;
                var pw = WorldScale.ToWorld(phantomBuf[i].Position);
                float d = Vector3.Distance(heroWorld, pw);
                if (d < nearestPhDist)
                {
                    nearestPhDist = d;
                    nearestPhPos = pw;
                }
            }

            bool squashStriking = state.SquashActive
                && (state.SquashStage == VoidSquashStage.Looking
                    || state.SquashStage == VoidSquashStage.PreLaunch
                    || state.SquashStage == VoidSquashStage.Slamming);
            float squashDist = state.SquashActive
                ? Vector3.Distance(heroWorld, new Vector3(
                    state.SquashPosition.X * WorldScale.MetersPerUnit,
                    state.SquashElevationY > 1f ? state.SquashElevationY * WorldScale.MetersPerUnit : heroWorld.y,
                    state.SquashPosition.Y * WorldScale.MetersPerUnit))
                : float.MaxValue;
            bool nextbotChasing = state.NextbotActive
                && (state.NextbotStage == VoidNextbotStage.Chasing || state.NextbotStage == VoidNextbotStage.Jumpscare);
            float nextbotDist = state.NextbotActive
                ? Vector3.Distance(heroWorld, new Vector3(
                    state.NextbotPosition.X * WorldScale.MetersPerUnit,
                    state.NextbotElevationY > 1f ? state.NextbotElevationY * WorldScale.MetersPerUnit : heroWorld.y,
                    state.NextbotPosition.Y * WorldScale.MetersPerUnit))
                : float.MaxValue;
            float threatSilence01 = 0f;
            if (state.StrashilkaPhase != VoidStrashilkaPhase.Inactive
                || (squashStriking && squashDist < 12.0f)
                || (nextbotChasing && nextbotDist < 14.0f)
                || threatSilenceHold > 0f)
                threatSilence01 = 1.0f;
            else if (nearestPhDist < 6.5f || squashDist < 6.5f || nextbotDist < 9.5f || slamTrapRemaining > 0f)
                threatSilence01 = 0.65f;

            float targetDuck = Mathf.Lerp(1.0f, 0.15f, threatSilence01);
            float duckRate = targetDuck < mixDuck ? 3.8f : 0.45f;
            mixDuck = Mathf.MoveTowards(mixDuck, targetDuck, udt * duckRate);

            // 3. Whisper-quiet gothic manor room-tone loop (ducked to 15% under acute threat so silence feels suffocating).
            if (ambientSrc != null)
            {
                if (!ambientSrc.isPlaying) ambientSrc.Play();
                float targetAmb = ambVol * (state.RevealTrail ? 0.10f : 0.13f) * mixDuck;
                ambientSrc.volume = Mathf.MoveTowards(ambientSrc.volume, targetAmb, udt * 0.6f);
                ambientSrc.pitch = Mathf.MoveTowards(ambientSrc.pitch, state.RevealTrail ? 1.06f : 0.93f, udt * 0.8f);
            }

            bool insideMansion = MapNavGrid.IsInsideMansionBounds(unit.Position.X, unit.Position.Y, 64f);

            // 3b. Ultra-subtle midnight wind & rain ONLY near outer walls (< 6.5 m) or on 2F; fades cleanly to 0 in interior halls.
            UpdateMidnightWindRain(heroWorld, in state, ambVol, insideMansion, udt);

            // 3b2. Disembodied eerie Void haunting voices/wails (dedicated timer so walking phantoms/landmarks never starve them,
            // and 3D offset follows Shiki so running down a hall never leaves a 6..11 s clip out of earshot).
            UpdateDistantHauntVoices(in state, heroWorld, sfxVol, squashStriking, squashDist, nextbotChasing, nextbotDist, udt);

            // 3c. Delayed ghostly 3D "Nanaya..." echo behind Shiki's shoulder following a decoy crimson shard trap.
            if (decoyVoiceEchoTimer > 0f)
            {
                decoyVoiceEchoTimer -= udt;
                if (decoyVoiceEchoTimer <= 0f)
                {
                    var echoVoice = UnitViews.LoadClip(SfxNanayaName);
                    if (echoVoice != null)
                    {
                        var echoSrc = paranoia3DSrc ?? fx2DSrc;
                        if (echoSrc != null)
                        {
                            if (echoSrc == paranoia3DSrc)
                            {
                                var cam = HudChrome.MainCamera ?? Camera.main;
                                Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
                                fwd.y = 0f;
                                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                                else fwd.Normalize();
                                echoSrc.transform.position = heroWorld + Vector3.up * 1.45f - fwd * 1.55f;
                            }
                            else
                            {
                                echoSrc.panStereo = UnityEngine.Random.Range(-0.24f, 0.24f);
                            }
                            echoSrc.pitch = UnityEngine.Random.Range(0.84f, 0.90f);
                            echoSrc.PlayOneShot(echoVoice, sfxVol * 0.34f);
                            phantomVoiceCooldown = Mathf.Max(phantomVoiceCooldown, 2.5f);
                        }
                    }
                }
            }

            // 4. Clean 3D Spatialized walking footsteps for the nearest solitary Nanaya phantom (< 13 m).
            if (nearestPhDist < 13.0f && phantom3DSrc != null)
            {
                phantom3DSrc.transform.position = nearestPhPos + Vector3.up * 0.55f;
                phantomStepTimer -= udt;
                if (phantomStepTimer <= 0f && phantomStepClip != null)
                {
                    phantomStepTimer = UnityEngine.Random.Range(0.34f, 0.44f);
                    phantom3DSrc.pitch = UnityEngine.Random.Range(0.88f, 1.04f);
                    phantom3DSrc.PlayOneShot(phantomStepClip, sfxVol * 0.46f);
                }
            }
            else
            {
                phantomStepTimer = 0.08f;
            }

            // 4b. Vacuum-silence heavy lub-dub heartbeat (QY-T2): when threatened by Strashilka, Squash, or a phantom passing right nearby.
            float nanayaThreat = nearestPhDist < 6.8f
                ? (1f - Mathf.Clamp01((nearestPhDist - 1.5f) / 5.3f)) * 0.55f
                : 0f;

            float squashThreat = squashStriking && squashDist < 12.0f
                ? 0.72f
                : (squashDist < 7.5f ? (1f - Mathf.Clamp01((squashDist - 1.8f) / 5.7f)) * 0.62f : 0f);

            float nextbotThreat = nextbotChasing && nextbotDist < 14.0f
                ? Mathf.Lerp(0.48f, 0.92f, 1f - Mathf.Clamp01((nextbotDist - 2.0f) / 12.0f))
                : (nextbotDist < 9.5f ? (1f - Mathf.Clamp01((nextbotDist - 2.0f) / 7.5f)) * 0.56f : 0f);

            float strashilkaStareDread = state.StrashilkaPhase == VoidStrashilkaPhase.Stalking
                ? (0.30f + 0.70f * Mathf.Clamp01(state.StrashilkaStareProgress01))
                : 0f;

            float fear = Mathf.Clamp01(Mathf.Max(Mathf.Max(nanayaThreat, squashThreat), Mathf.Max(nextbotThreat, strashilkaStareDread)));
            if (fear > 0.04f)
            {
                heartbeatTimer -= udt;
                if (heartbeatTimer <= 0f)
                {
                    heartbeatTimer = Mathf.Lerp(0.84f, 0.34f, fear);
                    var hbSrc = heartbeat2DSrc ?? fx2DSrc;
                    var hbClip = UnitViews.LoadClip(SfxRealHeartbeat) ?? heartbeatClip;
                    if (hbSrc != null && hbClip != null)
                    {
                        hbSrc.panStereo = 0f;
                        hbSrc.pitch = Mathf.Lerp(0.92f, 1.14f, fear);
                        hbSrc.PlayOneShot(hbClip, sfxVol * (0.36f + 0.56f * fear));
                    }
                }
            }
            else
            {
                heartbeatTimer = 0.06f;
            }

            // 5. Clean Guiding Tohno Echoes: single delicate whisper-soft sigh when a fresh echo spawns nearby (< 12 m) — zero footstep spam!
            if (threatSilence01 <= 0.25f && state.RevealTrail && guide3DSrc != null && echoSighClip != null && guideEchoCooldown <= 0f)
            {
                int gCount = provider.CopyVoidGuideEchoes(unit, guideBuf);
                float nearestFreshDist = float.MaxValue;
                Vector3 nearestFreshPos = Vector3.zero;
                for (int i = 0; i < gCount; i++)
                {
                    if (!guideBuf[i].Active || guideBuf[i].Age >= 0.25f) continue;
                    var gw = WorldScale.ToWorld(guideBuf[i].Position);
                    float d = Vector3.Distance(heroWorld, gw);
                    if (d < nearestFreshDist)
                    {
                        nearestFreshDist = d;
                        nearestFreshPos = gw;
                    }
                }
                if (nearestFreshDist < 12.0f)
                {
                    guideEchoCooldown = 4.0f;
                    guide3DSrc.transform.position = nearestFreshPos + Vector3.up * 0.8f;
                    guide3DSrc.pitch = UnityEngine.Random.Range(0.96f, 1.06f);
                    guide3DSrc.PlayOneShot(echoSighClip, sfxVol * 0.14f);
                }
            }

            // 6. Tightened 3D Memory Shard, Mansion Key & Unlocked Exit Rift proximity resonances (ducked under threat).
            UpdateCollectibleHums(unit, provider, in state, heroWorld, sfxVol, udt);

            // 6b. Dark Tsukihime bowed-glass dread bed: ONLY during acute immediate danger (critical Mystic Eyes, Strashilka stalking, or Nanaya hunt).
            if (tinnitusSrc != null)
            {
                float eyeCritical = (state.RevealTrail && state.VisionFraction01 < 0.25f)
                    ? Mathf.Clamp01((0.25f - state.VisionFraction01) / 0.25f)
                    : 0f;
                float strashDread = state.StrashilkaPhase == VoidStrashilkaPhase.Stalking
                    ? (0.25f + 0.75f * Mathf.Clamp01(state.StrashilkaStareProgress01))
                    : 0f;
                float squashDread = (squashStriking && squashDist < 12.0f) ? 0.65f : 0f;
                float nextbotDread = (nextbotChasing && nextbotDist < 14.0f) ? 0.70f : 0f;
                float dread = Mathf.Max(eyeCritical, Mathf.Max(Mathf.Max(strashDread, squashDread), nextbotDread));
                if (dread > 0.02f)
                {
                    if (!tinnitusSrc.isPlaying) tinnitusSrc.Play();
                    float targetVol = sfxVol * 0.24f * Mathf.Pow(dread, 1.25f);
                    tinnitusSrc.volume = Mathf.MoveTowards(tinnitusSrc.volume, targetVol, udt * 1.4f);
                    tinnitusSrc.pitch = Mathf.Lerp(0.94f, 1.06f, dread);
                }
                else
                {
                    tinnitusSrc.volume = Mathf.MoveTowards(tinnitusSrc.volume, 0f, udt * 1.6f);
                    if (tinnitusSrc.volume <= 0.002f && tinnitusSrc.isPlaying) tinnitusSrc.Stop();
                }
            }

            // 7. Real antique mechanical clock tick-tok (D_Tick / D_Tok, procedural fallback) + bronze bells during final 15 s.
            if (!state.Escaped && !state.Failed && state.TimeRemaining > 0.1f && state.TimeRemaining <= 15.0f)
            {
                int sec = Mathf.CeilToInt(state.TimeRemaining);
                if (sec != lastClockSecond && fx2DSrc != null)
                {
                    lastClockSecond = sec;
                    float urgency = 1f - Mathf.Clamp01(state.TimeRemaining / 15.0f);
                    bool isTick = (sec & 1) == 0;
                    var tickClip = isTick
                        ? (UnitViews.LoadClip(SfxClockTick) ?? clockTickClip)
                        : (UnitViews.LoadClip(SfxClockTok) ?? clockTickClip);
                    if (tickClip != null)
                    {
                        fx2DSrc.panStereo = 0f;
                        fx2DSrc.pitch = Mathf.Lerp(0.94f, 1.06f, urgency);
                        fx2DSrc.PlayOneShot(tickClip, sfxVol * (0.24f + 0.30f * urgency));
                    }
                    if ((sec == 15 || sec == 10 || sec == 5 || sec == 1) && clockBellClip != null)
                    {
                        fx2DSrc.pitch = sec == 1 ? 0.88f : 1.0f;
                        fx2DSrc.PlayOneShot(clockBellClip, sfxVol * (0.34f + 0.22f * urgency));
                    }
                }
            }
            else
            {
                lastClockSecond = -1;
            }

            // 8. Door-slam trap 2.4 s follow-up: frantic brass doorknob rattling + muffled running footsteps behind the closed door.
            UpdateDoorSlamTrapFollowup(sfxVol, udt);

            // 9. Unified Ambient Event Director (single-slot 11.5..19.5 s silence gate) + localized Grand Foyer Clock.
            UpdateAmbientEventDirector(unit, in state, heroWorld, sfxVol, insideMansion, threatSilence01, udt);

            // 10. Hushed crouch breathing / post-sprint panting + metallic exit lock-turning loop.
            UpdateBreathAndUnlockLoops(in state, sfxVol, udt);
        }

        public void PlayOwnFootstep(float intensity01, bool isCrouching = false, bool isSprinting = false)
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);

            float clamped = Mathf.Clamp01(intensity01);
            float baseVol = Mathf.Clamp01(GameSettings.Current.SfxVolume) * Mathf.Lerp(0.24f, 0.44f, clamped);
            int idx = stepVariantIndex++;
            fx2DSrc.panStereo = (idx % 2 == 0) ? -0.09f : 0.09f;

            if (isCrouching)
            {
                if (crouchClothStepClip == null) return;
                fx2DSrc.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                fx2DSrc.PlayOneShot(crouchClothStepClip, baseVol * 0.06f);
                return;
            }

            if (isSprinting)
            {
                AudioClip sprintClip = (sprintStepClips != null && sprintStepClips.Length > 0)
                    ? sprintStepClips[idx % sprintStepClips.Length]
                    : (woodStepClips != null && woodStepClips.Length > 0 ? woodStepClips[idx % woodStepClips.Length] : null);
                if (sprintClip == null) return;
                fx2DSrc.pitch = UnityEngine.Random.Range(1.04f, 1.16f);
                fx2DSrc.PlayOneShot(sprintClip, Mathf.Min(1.0f, baseVol * 1.38f));
                return;
            }

            if (woodStepClips == null || woodStepClips.Length == 0) return;
            var clip = woodStepClips[idx % woodStepClips.Length];
            fx2DSrc.pitch = UnityEngine.Random.Range(0.90f, 1.09f);
            fx2DSrc.PlayOneShot(clip, baseVol);
        }

        public void PlayDoorWarpWhoosh()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || doorWarpWhooshClip == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            fx2DSrc.PlayOneShot(doorWarpWhooshClip, Mathf.Clamp01(GameSettings.Current.SfxVolume) * 0.72f);
        }

        public void PlayDoorSlamTrap(Vector3 doorWorld)
        {
            if (paused) return;
            EnsureSources();
            if (trap3DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);

            slamTrapPos = doorWorld + Vector3.up * 1.15f;
            trap3DSrc.transform.position = slamTrapPos;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            if (doorSlamTrapClip != null)
            {
                trap3DSrc.pitch = UnityEngine.Random.Range(0.93f, 1.03f);
                trap3DSrc.PlayOneShot(doorSlamTrapClip, sfxVol * 0.92f);
            }

            // Arm 2.4 s follow-up: frantic doorknob rattling (0.26..1.55 s) + muffled hurried running steps (0.72..2.40 s).
            slamTrapRemaining = 2.4f;
            slamTrapElapsed = 0f;
            slamRattleTimer = 0f;
            slamMuffledStepTimer = 0f;
        }

        public void PlaySequenceDoorLocked()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            fx2DSrc.panStereo = 0f;
            if (barricadeBumpClip != null)
            {
                fx2DSrc.pitch = UnityEngine.Random.Range(0.93f, 1.05f);
                fx2DSrc.PlayOneShot(barricadeBumpClip, sfxVol * 0.70f);
            }
            if (doorknobRattleClip != null)
            {
                fx2DSrc.pitch = UnityEngine.Random.Range(0.88f, 0.98f);
                fx2DSrc.PlayOneShot(doorknobRattleClip, sfxVol * 0.44f);
            }
        }

        public void PlaySequenceDoorUnlock(Vector3 unlockedDoorWorld)
        {
            if (paused) return;
            EnsureSources();
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            if (trap3DSrc != null)
            {
                trap3DSrc.transform.position = unlockedDoorWorld + Vector3.up * 1.2f;
                if (barricadeBumpClip != null)
                {
                    trap3DSrc.pitch = 0.78f;
                    trap3DSrc.PlayOneShot(barricadeBumpClip, sfxVol * 0.62f);
                }
                if (keyUnlockClip != null)
                {
                    trap3DSrc.pitch = 0.86f;
                    trap3DSrc.PlayOneShot(keyUnlockClip, sfxVol * 0.68f);
                }
            }
            if (fx2DSrc != null)
            {
                fx2DSrc.panStereo = 0f;
                if (furinChimeClip != null)
                {
                    fx2DSrc.pitch = 0.82f;
                    fx2DSrc.PlayOneShot(furinChimeClip, sfxVol * 0.34f);
                }
                else if (sanctuaryChimeClip != null)
                {
                    fx2DSrc.pitch = 0.80f;
                    fx2DSrc.PlayOneShot(sanctuaryChimeClip, sfxVol * 0.32f);
                }
            }
        }

        public void PlayDecoyShardTrap()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);

            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = UnityEngine.Random.Range(0.93f, 0.99f);
            if (decoyShardTrapClip != null)
                fx2DSrc.PlayOneShot(decoyShardTrapClip, sfxVol * 0.72f);
            // Trailing cold "Nanaya..." (QY-G4) echo after the immediate shard-hit voice finishes so speech never muddies.
            decoyVoiceEchoTimer = 0.62f;
        }

        public void PlaySanctuaryChime()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || sanctuaryChimeClip == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = 1.0f;
            fx2DSrc.PlayOneShot(sanctuaryChimeClip, Mathf.Clamp01(GameSettings.Current.SfxVolume) * 0.58f);
        }

        public void PlayMirrorCrack(Vector3 mirrorWorld)
        {
            if (paused) return;
            EnsureSources();
            if (mirror3DSrc == null || mirrorCrackClip == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);

            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            mirror3DSrc.transform.position = mirrorWorld;
            mirror3DSrc.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            mirror3DSrc.PlayOneShot(mirrorCrackClip, sfxVol * 0.84f);

            var knifeRing = UnitViews.LoadClip(SfxKnifeRing);
            if (knifeRing != null)
                mirror3DSrc.PlayOneShot(knifeRing, sfxVol * 0.50f);

            // Ghostly low-pitched 3D Nanaya voice ("Nanaya..." / "Sono kubi...") emanating from inside the mirror.
            if (mirrorVoice3DSrc != null)
            {
                string voicePath = mirrorVoiceToggle ? SfxNanayaNeck : SfxNanayaName;
                mirrorVoiceToggle = !mirrorVoiceToggle;
                var ghostVoice = UnitViews.LoadClip(voicePath);
                if (ghostVoice != null)
                {
                    mirrorVoice3DSrc.transform.position = mirrorWorld;
                    mirrorVoice3DSrc.pitch = UnityEngine.Random.Range(0.80f, 0.88f);
                    mirrorVoice3DSrc.PlayOneShot(ghostVoice, sfxVol * 0.54f);
                    phantomVoiceCooldown = Mathf.Max(phantomVoiceCooldown, 2.5f);
                }
            }
            threatSilenceHold = Mathf.Max(threatSilenceHold, 1.5f);
        }

        public void PlayFakeDoorKnock()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || doorKnockClip == null) return;
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = UnityEngine.Random.Range(0.92f, 1.04f);
            fx2DSrc.PlayOneShot(doorKnockClip, Mathf.Clamp01(GameSettings.Current.SfxVolume) * 0.62f);
        }

        public void PlayShardMemoryChord(int collectedCount)
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || shardChordClip == null) return;
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = 0.94f + Mathf.Clamp(collectedCount, 0, 10) * 0.025f;
            fx2DSrc.PlayOneShot(shardChordClip, Mathf.Clamp01(GameSettings.Current.SfxVolume) * 0.56f);
        }

        public void PlayKeyPickupJingle()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || keyJingleClip == null) return;
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = 1.0f;
            fx2DSrc.PlayOneShot(keyJingleClip, Mathf.Clamp01(GameSettings.Current.SfxVolume) * 0.68f);
        }

        public void PlayEyesLockedClick()
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null || eyesLockedClip == null) return;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            fx2DSrc.panStereo = 0f;
            fx2DSrc.pitch = UnityEngine.Random.Range(0.92f, 1.04f);
            fx2DSrc.PlayOneShot(eyesLockedClip, sfxVol * 0.52f);
            var realClick = UnitViews.LoadClip(SfxGlassesClick);
            if (realClick != null)
                fx2DSrc.PlayOneShot(realClick, sfxVol * 0.30f);
        }

        public void PlaySquashHop(Vector3 squashWorld, bool eyesOn)
        {
            if (paused) return;
            EnsureSources();
            if (squash3DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            var clip = UnitViews.LoadClip(SfxSquashThump) ?? doorSlamClip;
            if (clip == null) return;
            squash3DSrc.transform.position = squashWorld + Vector3.up * 0.4f;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            if (eyesOn)
            {
                squash3DSrc.pitch = UnityEngine.Random.Range(0.72f, 0.82f);
                squash3DSrc.PlayOneShot(clip, sfxVol * 0.82f);
            }
            else
            {
                squash3DSrc.pitch = UnityEngine.Random.Range(0.64f, 0.72f);
                squash3DSrc.PlayOneShot(clip, sfxVol * 0.28f);
            }
        }

        public void PlaySquashHmm(Vector3 squashWorld, bool eyesOn)
        {
            if (paused) return;
            EnsureSources();
            if (squash3DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            string clipPath = squashHmmToggle ? SfxSquashHmm2 : SfxSquashHmm1;
            squashHmmToggle = !squashHmmToggle;
            var clip = UnitViews.LoadClip(clipPath) ?? UnitViews.LoadClip(SfxSquashHmm1);
            if (clip == null) return;
            // Brief vacuum duck so the chilling low-pitched "Hmm?..." slices through dark corridors!
            threatSilenceHold = Mathf.Max(threatSilenceHold, 1.35f);
            mixDuck = Mathf.Min(mixDuck, 0.36f);
            squash3DSrc.transform.position = squashWorld + Vector3.up * 1.1f;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            if (eyesOn)
            {
                squash3DSrc.pitch = UnityEngine.Random.Range(0.74f, 0.84f);
                squash3DSrc.PlayOneShot(clip, sfxVol * 0.82f);
            }
            else
            {
                squash3DSrc.pitch = UnityEngine.Random.Range(0.68f, 0.76f);
                squash3DSrc.PlayOneShot(clip, sfxVol * 0.34f);
            }
        }

        public void PlaySquashSlam(Vector3 squashWorld, bool eyesOn)
        {
            if (paused) return;
            EnsureSources();
            if (squash3DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            squash3DSrc.transform.position = squashWorld + Vector3.up * 0.35f;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            var thump = UnitViews.LoadClip(SfxSquashThump) ?? doorSlamClip;
            if (thump != null)
            {
                squash3DSrc.pitch = eyesOn ? 0.72f : 0.64f;
                squash3DSrc.PlayOneShot(thump, sfxVol * (eyesOn ? 1.00f : 0.62f));
            }
            if (downstairsThudClip != null)
            {
                squash3DSrc.pitch = 0.78f;
                squash3DSrc.PlayOneShot(downstairsThudClip, sfxVol * (eyesOn ? 0.65f : 0.42f));
            }
        }

        public void PlaySquashHit(Vector3 squashWorld)
        {
            if (paused) return;
            EnsureSources();
            if (fx2DSrc == null) return;
            if (rootGo != null && !rootGo.activeSelf) rootGo.SetActive(true);
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            fx2DSrc.panStereo = 0f;
            var thump = UnitViews.LoadClip(SfxSquashThump) ?? doorSlamClip;
            if (thump != null)
            {
                fx2DSrc.pitch = 0.84f;
                fx2DSrc.PlayOneShot(thump, sfxVol * 0.95f);
            }
            var hmm = UnitViews.LoadClip(SfxSquashHmm1);
            if (hmm != null)
            {
                fx2DSrc.pitch = 0.82f;
                fx2DSrc.PlayOneShot(hmm, sfxVol * 0.72f);
            }
        }

        string PickNanayaPhantomVoice()
        {
            int count = NanayaPhantomVoices.Length;
            int idx = UnityEngine.Random.Range(0, count);
            if (count > 1 && idx == lastPhantomVoiceIndex)
                idx = (idx + 1 + UnityEngine.Random.Range(0, count - 1)) % count;
            lastPhantomVoiceIndex = idx;
            return NanayaPhantomVoices[idx];
        }

        void UpdateMidnightWindRain(Vector3 heroWorld, in VoidTrialViewState state, float ambVol, bool insideMansion, float udt)
        {
            if (windRainSrc == null || windRainClip == null) return;

            // Slow 16..22 s composite midnight gusts.
            windGustClock += udt;
            float g1 = 0.5f + 0.5f * Mathf.Sin(windGustClock * (2f * Mathf.PI / 16.5f));
            float g2 = 0.5f + 0.5f * Mathf.Sin(windGustClock * (2f * Mathf.PI / 21.7f) + 1.3f);
            float gust01 = g1 * 0.62f + g2 * 0.38f;
            float baseFactor = Mathf.Lerp(0.04f, 0.10f, gust01);

            // Ultra-subtle draft ONLY near outer walls (< 6.5 m) or on 2F; fades cleanly to 0 in interior 1F halls.
            float exposure = 1.0f;
            if (insideMansion)
            {
                float halfWM = MapNavGrid.MansionHalfWidth * WorldScale.MetersPerUnit;
                float halfDM = MapNavGrid.MansionHalfDepth * WorldScale.MetersPerUnit;
                float lx = Mathf.Abs(heroWorld.x - MapNavGrid.MansionCenter.X * WorldScale.MetersPerUnit);
                float lz = Mathf.Abs(heroWorld.z - MapNavGrid.MansionCenter.Y * WorldScale.MetersPerUnit);
                float wallDist = Mathf.Max(0f, Mathf.Min(halfWM - lx, halfDM - lz));
                float outerProx = wallDist < 6.5f ? (1f - Mathf.Clamp01(wallDist / 6.5f)) : 0f;
                bool upperFloor = heroWorld.y > 4.2f;
                exposure = upperFloor ? Mathf.Max(0.45f, outerProx) : outerProx;
            }

            float targetVol = ambVol * baseFactor * exposure * mixDuck;
            if (targetVol > 0.001f)
            {
                if (!windRainSrc.isPlaying) windRainSrc.Play();
                windRainSrc.volume = Mathf.MoveTowards(windRainSrc.volume, targetVol, udt * 0.35f);
                float targetPitch = (state.RevealTrail ? 1.03f : 0.95f) + (gust01 - 0.5f) * 0.04f;
                windRainSrc.pitch = Mathf.MoveTowards(windRainSrc.pitch, targetPitch, udt * 0.35f);
            }
            else
            {
                windRainSrc.volume = Mathf.MoveTowards(windRainSrc.volume, 0f, udt * 0.45f);
                if (windRainSrc.volume <= 0.001f && windRainSrc.isPlaying) windRainSrc.Stop();
            }
        }

        void UpdateAmbientEventDirector(
            Unit unit,
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float sfxVol,
            bool insideMansion,
            float threatSilence01,
            float udt)
        {
            // Complete silence suppression while under threat (> 0.25) so predators own the soundstage.
            if (threatSilence01 > 0.25f)
            {
                ceilingStepsRemaining = 0;
                globalAmbEventCooldown = Mathf.Max(globalAmbEventCooldown, 4.5f);
                return;
            }

            // Finish an already-started 3-step overhead ceiling walk before allowing any new ambient one-shot.
            if (ceilingStepsRemaining > 0)
            {
                ceilingStepTimer -= udt;
                if (ceilingStepTimer <= 0f)
                {
                    ceilingStepTimer = UnityEngine.Random.Range(0.68f, 0.90f);
                    ceilingStepsRemaining--;
                    ceilingStepPos += ceilingStepStride;
                    if (floorEvent3DSrc != null && ceilingFootstepClip != null)
                    {
                        floorEvent3DSrc.transform.position = ceilingStepPos;
                        floorEvent3DSrc.pitch = UnityEngine.Random.Range(0.86f, 0.98f);
                        floorEvent3DSrc.PlayOneShot(ceilingFootstepClip, sfxVol * UnityEngine.Random.Range(0.40f, 0.52f) * mixDuck);
                    }
                }
                return;
            }

            const float groundFloorM = MapNavGrid.MansionGroundHeight * WorldScale.MetersPerUnit;
            const float upperFloorM = MapNavGrid.MansionUpperHeight * WorldScale.MetersPerUnit;

            // Steady Grand Foyer Grandfather Clock: audible ONLY within 13.5 m, quiet wooden tick (0.17), 1.65 s interval, ducked by mixDuck.
            if (insideMansion && landmarkClock3DSrc != null)
            {
                landmarkClockTimer -= udt;
                if (landmarkClockTimer <= 0f)
                {
                    landmarkClockTimer = 1.65f;
                    bool isTick = foyerClockIsTick;
                    foyerClockIsTick = !foyerClockIsTick;
                    Vector3 clockPos = MansionLocalToWorld(0f, -900f, groundFloorM, 1.8f);
                    if (Vector3.Distance(heroWorld, clockPos) < 13.5f)
                    {
                        landmarkClock3DSrc.transform.position = clockPos;
                        var clockClip = isTick
                            ? (UnitViews.LoadClip(SfxClockTick) ?? foyerClockTickClip)
                            : (UnitViews.LoadClip(SfxClockTok) ?? foyerClockTockClip);
                        if (clockClip != null)
                        {
                            landmarkClock3DSrc.pitch = isTick ? 0.96f : 0.92f;
                            landmarkClock3DSrc.PlayOneShot(clockClip, sfxVol * 0.17f * mixDuck);
                        }
                    }
                }
            }

            // Unified single-slot silence gate across ALL random ambient/landmark/haunting/paranoia one-shots.
            if (distantHaunt3DSrc != null && distantHaunt3DSrc.isPlaying) return;
            globalAmbEventCooldown -= udt;
            if (globalAmbEventCooldown > 0f) return;

            // Check localized room landmarks (strictly within their own room radii).
            int wingCandidate = 0; // 1 = Piano, 2 = Furin, 3 = Library
            Vector3 wingPos = Vector3.zero;
            bool wingLibUpper = false;
            if (insideMansion)
            {
                float bestWingDist = float.MaxValue;
                Vector3 pianoPos = MansionLocalToWorld(-3700f, -2820f, groundFloorM, 1.4f);
                float dPiano = Vector3.Distance(heroWorld, pianoPos);
                if (dPiano < 15.0f && dPiano < bestWingDist && landmarkPiano3DSrc != null && ballroomPianoClips != null && ballroomPianoClips.Length > 0)
                {
                    bestWingDist = dPiano;
                    wingCandidate = 1;
                    wingPos = pianoPos;
                }

                Vector3 furinPos = MansionLocalToWorld(4480f, -2260f, groundFloorM, 2.2f);
                float dFurin = Vector3.Distance(heroWorld, furinPos);
                if (dFurin < 13.0f && dFurin < bestWingDist && landmarkFurin3DSrc != null && furinChimeClip != null)
                {
                    bestWingDist = dFurin;
                    wingCandidate = 2;
                    wingPos = furinPos;
                }

                Vector3 lib1Pos = MansionLocalToWorld(4720f, -360f, groundFloorM, 1.6f);
                Vector3 lib2Pos = MansionLocalToWorld(4400f, 2240f, upperFloorM, 1.6f);
                float dLib1 = Vector3.Distance(heroWorld, lib1Pos);
                float dLib2 = Vector3.Distance(heroWorld, lib2Pos);
                bool useLib2 = dLib2 < dLib1;
                float dLib = useLib2 ? dLib2 : dLib1;
                if (dLib < 14.0f && dLib < bestWingDist && landmarkLibrary3DSrc != null && libraryBookThudClip != null && shutterRattleClip != null)
                {
                    wingCandidate = 3;
                    wingPos = useLib2 ? lib2Pos : lib1Pos;
                    wingLibUpper = useLib2;
                }
            }

            int nanayaStacks = TohnoShikiD.Of(unit)?.NanayaStacks(unit) ?? 0;
            bool canParanoia = (state.VisionFraction01 < 0.58f || nanayaStacks >= 65)
                && state.StrashilkaPhase == VoidStrashilkaPhase.Inactive
                && paranoia3DSrc != null;

            float roll = UnityEngine.Random.value;

            // Slot A: Room-localized Wing Landmark (Piano 15 m / Furin 13 m / Library 14 m).
            float wingChance = lastAmbCategory == 1 ? 0.22f : 0.52f;
            if (wingCandidate > 0 && roll < wingChance)
            {
                FireWingLandmark(wingCandidate, wingPos, wingLibUpper, sfxVol);
                lastAmbCategory = 1;
                globalAmbEventCooldown = UnityEngine.Random.Range(15.5f, 24.5f);
                return;
            }

            // Slot B: Rear-shoulder psychological paranoia cue under high dread.
            float paranoiaChance = lastAmbCategory == 2 ? 0.12f : 0.24f;
            if (canParanoia && UnityEngine.Random.value < paranoiaChance)
            {
                FireRearParanoiaCue(heroWorld, sfxVol);
                lastAmbCategory = 2;
                globalAmbEventCooldown = UnityEngine.Random.Range(16.5f, 25.0f);
                return;
            }

            // Slot C: Floor-aware 3D architectural haunting (1F 3-step ceiling pace, 2F downstairs thud/scrape, drip/groan/shutter).
            float archChance = lastAmbCategory == 3 ? 0.42f : 0.72f;
            if (insideMansion && floorEvent3DSrc != null && UnityEngine.Random.value < archChance)
            {
                FireFloorAwareHaunting(heroWorld, sfxVol);
                lastAmbCategory = 3;
                globalAmbEventCooldown = UnityEngine.Random.Range(15.5f, 24.5f);
                return;
            }

            // Slot D: Occasional distant wooden house creak panned randomly left/right.
            if (fx2DSrc != null && houseCreakClip != null)
            {
                fx2DSrc.panStereo = UnityEngine.Random.Range(-0.78f, 0.78f);
                fx2DSrc.pitch = UnityEngine.Random.Range(0.78f, 1.12f);
                fx2DSrc.PlayOneShot(houseCreakClip, sfxVol * UnityEngine.Random.Range(0.14f, 0.22f) * mixDuck);
                lastAmbCategory = 4;
                globalAmbEventCooldown = UnityEngine.Random.Range(15.5f, 24.5f);
            }
        }

        void FireWingLandmark(int wingCandidate, Vector3 wingPos, bool wingLibUpper, float sfxVol)
        {
            if (wingCandidate == 1)
            {
                landmarkPiano3DSrc.transform.position = wingPos;
                int idx = UnityEngine.Random.Range(0, ballroomPianoClips.Length);
                if (ballroomPianoClips.Length > 1 && idx == lastPianoNoteIndex)
                    idx = (idx + 1) % ballroomPianoClips.Length;
                lastPianoNoteIndex = idx;
                landmarkPiano3DSrc.pitch = UnityEngine.Random.Range(0.994f, 1.006f);
                landmarkPiano3DSrc.PlayOneShot(ballroomPianoClips[idx], sfxVol * 0.26f * mixDuck);
            }
            else if (wingCandidate == 2)
            {
                landmarkFurin3DSrc.transform.position = wingPos;
                landmarkFurin3DSrc.pitch = UnityEngine.Random.Range(0.95f, 1.07f);
                landmarkFurin3DSrc.PlayOneShot(furinChimeClip, sfxVol * 0.22f * mixDuck);
            }
            else if (wingCandidate == 3)
            {
                landmarkLibrary3DSrc.transform.position = wingPos;
                bool playShutter = wingLibUpper ? UnityEngine.Random.value < 0.72f : UnityEngine.Random.value < 0.48f;
                landmarkLibrary3DSrc.pitch = UnityEngine.Random.Range(0.90f, 1.08f);
                landmarkLibrary3DSrc.PlayOneShot(playShutter ? shutterRattleClip : libraryBookThudClip, sfxVol * 0.26f * mixDuck);
            }
        }

        void FireRearParanoiaCue(Vector3 heroWorld, float sfxVol)
        {
            var cam = HudChrome.MainCamera ?? Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            else fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            paranoia3DSrc.transform.position = heroWorld + Vector3.up * 1.45f - fwd * 1.9f + right * (side * 1.15f);

            float roll = UnityEngine.Random.value;
            var rearVoice = (roll >= 0.48f && roll < 0.80f && phantomVoiceCooldown <= 0f)
                ? UnitViews.LoadClip(PickNanayaPhantomVoice())
                : null;
            if (roll < 0.48f && phantomStepClip != null)
            {
                paranoia3DSrc.pitch = UnityEngine.Random.Range(0.86f, 1.02f);
                paranoia3DSrc.PlayOneShot(phantomStepClip, sfxVol * 0.38f);
            }
            else if (rearVoice != null)
            {
                paranoia3DSrc.pitch = UnityEngine.Random.Range(0.86f, 0.94f);
                paranoia3DSrc.PlayOneShot(rearVoice, sfxVol * 0.26f);
                phantomVoiceCooldown = UnityEngine.Random.Range(5.0f, 8.0f);
            }
            else if (nanayaWhisperClip != null)
            {
                paranoia3DSrc.pitch = UnityEngine.Random.Range(0.82f, 0.94f);
                paranoia3DSrc.PlayOneShot(nanayaWhisperClip, sfxVol * 0.22f);
            }
        }

        void UpdateDistantHauntVoices(
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float sfxVol,
            bool squashStriking,
            float squashDist,
            bool nextbotChasing,
            float nextbotDist,
            float udt)
        {
            if (distantHaunt3DSrc == null) return;

            if (distantHaunt3DSrc.isPlaying)
            {
                distantHaunt3DSrc.transform.position = heroWorld + distantHauntOffset;
                float targetHauntVol = sfxVol * Mathf.Lerp(0.58f, 1.0f, mixDuck);
                distantHaunt3DSrc.volume = Mathf.MoveTowards(distantHaunt3DSrc.volume, targetHauntVol, udt * 2.6f);
                return;
            }

            if (state.Escaped || state.Failed) return;

            bool acutePredator = state.StrashilkaPhase != VoidStrashilkaPhase.Inactive
                || (squashStriking && squashDist < 10.0f)
                || (nextbotChasing && nextbotDist < 14.0f);
            if (acutePredator) return;

            distantHauntTimer -= udt;
            if (distantHauntTimer > 0f) return;

            float clipLen = FireDistantHauntVoice(heroWorld, sfxVol);
            if (clipLen > 0f)
            {
                // Timer only decrements after playback finishes, so store the post-clip silence gap directly (no +clipLen double-count).
                distantHauntTimer = UnityEngine.Random.Range(9.0f, 15.0f);
                globalAmbEventCooldown = Mathf.Max(globalAmbEventCooldown, clipLen + 2.5f);
            }
            else
            {
                distantHauntTimer = 8.0f;
            }
        }

        float FireDistantHauntVoice(Vector3 heroWorld, float sfxVol)
        {
            int count = DistantVoidHauntVoices.Length;
            if (count == 0 || distantHaunt3DSrc == null) return 0f;

            int idx = UnityEngine.Random.Range(0, count);
            if (count > 1 && idx == lastDistantHauntIndex)
                idx = (idx + 1 + UnityEngine.Random.Range(0, count - 1)) % count;

            var clip = UnitViews.LoadClip(DistantVoidHauntVoices[idx]);
            if (clip == null) return 0f;

            lastDistantHauntIndex = idx;

            var cam = HudChrome.MainCamera ?? Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            else fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            // Echo from a dark side/rear direction (3.0..4.6 m, inside minDist for full presence) and follow Shiki's movement.
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            float angleDeg = UnityEngine.Random.Range(45f, 145f) * side;
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 dir = fwd * Mathf.Cos(rad) + right * Mathf.Sin(rad);
            float dist = UnityEngine.Random.Range(3.0f, 4.6f);
            float height = UnityEngine.Random.Range(1.2f, 1.9f);
            distantHauntOffset = dir * dist + Vector3.up * height;
            distantHaunt3DSrc.transform.position = heroWorld + distantHauntOffset;

            float pitch = UnityEngine.Random.Range(0.97f, 1.03f);
            distantHaunt3DSrc.clip = clip;
            distantHaunt3DSrc.pitch = pitch;
            distantHaunt3DSrc.volume = sfxVol * Mathf.Lerp(0.58f, 1.0f, mixDuck);
            distantHaunt3DSrc.Play();
            return clip.length / Mathf.Max(0.5f, pitch);
        }

        void FireFloorAwareHaunting(Vector3 heroWorld, float sfxVol)
        {
            bool onUpperFloor = heroWorld.y >= 4.2f;
            float roll = UnityEngine.Random.value;

            if (!onUpperFloor && roll < 0.44f && ceilingFootstepClip != null)
            {
                // 1F: 3 slow heavy muffled wooden footsteps pacing across the ceiling directly above Shiki!
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(2.0f, 5.0f);
                float walkAng = ang + UnityEngine.Random.Range(0.9f, 2.2f);
                ceilingStepPos = heroWorld + new Vector3(Mathf.Cos(ang) * dist, 3.4f, Mathf.Sin(ang) * dist);
                ceilingStepStride = new Vector3(Mathf.Cos(walkAng) * 0.68f, 0f, Mathf.Sin(walkAng) * 0.68f);
                ceilingStepsRemaining = 3;
                ceilingStepTimer = 0f;
                return;
            }

            if (onUpperFloor && roll < 0.46f)
            {
                // 2F: distant muffled heavy door thud or furniture scrape DOWNSTAIRS (y - 3.4 m).
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(3.2f, 9.0f);
                floorEvent3DSrc.transform.position = heroWorld + new Vector3(Mathf.Cos(ang) * dist, -3.4f, Mathf.Sin(ang) * dist);
                bool playScrape = UnityEngine.Random.value < 0.48f && furnitureScrapeClip != null;
                var clip = playScrape ? furnitureScrapeClip : downstairsThudClip;
                if (clip != null)
                {
                    floorEvent3DSrc.pitch = UnityEngine.Random.Range(0.85f, 1.03f);
                    floorEvent3DSrc.PlayOneShot(clip, sfxVol * (playScrape ? 0.38f : 0.44f) * mixDuck);
                }
                return;
            }

            // General spatialized abandoned-estate atmospheric details: echoing water drip, timber groan, or window rattle.
            float detailRoll = UnityEngine.Random.value;
            float dAng = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dDist = UnityEngine.Random.Range(5.0f, 12.0f);
            floorEvent3DSrc.transform.position = heroWorld + new Vector3(Mathf.Cos(dAng) * dDist, UnityEngine.Random.Range(0.4f, 2.4f), Mathf.Sin(dAng) * dDist);

            if (detailRoll < 0.36f && waterDripClip != null)
            {
                floorEvent3DSrc.pitch = UnityEngine.Random.Range(0.88f, 1.16f);
                floorEvent3DSrc.PlayOneShot(waterDripClip, sfxVol * 0.28f * mixDuck);
            }
            else if (detailRoll < 0.68f && houseCreakClip != null)
            {
                floorEvent3DSrc.pitch = UnityEngine.Random.Range(0.76f, 1.04f);
                floorEvent3DSrc.PlayOneShot(houseCreakClip, sfxVol * 0.26f * mixDuck);
            }
            else if (shutterRattleClip != null)
            {
                floorEvent3DSrc.pitch = UnityEngine.Random.Range(0.88f, 1.08f);
                floorEvent3DSrc.PlayOneShot(shutterRattleClip, sfxVol * (onUpperFloor ? 0.30f : 0.24f) * mixDuck);
            }
        }

        void HandleVoidDoorOpened(Vector3 doorWorldCenter, bool fastSlam)
        {
            if (paused || door3DSrc == null || doorAudioCooldown > 0f) return;
            doorAudioCooldown = 0.22f;
            door3DSrc.transform.position = doorWorldCenter + Vector3.up * 1.2f;
            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            if (fastSlam && doorSlamClip != null)
            {
                door3DSrc.pitch = UnityEngine.Random.Range(0.88f, 1.06f);
                door3DSrc.PlayOneShot(doorSlamClip, sfxVol * 0.78f);
            }
            else if (doorCreakClip != null)
            {
                door3DSrc.pitch = UnityEngine.Random.Range(0.86f, 1.12f);
                door3DSrc.PlayOneShot(doorCreakClip, sfxVol * 0.46f);
            }
        }

        void UpdateCollectibleHums(Unit unit, IVoidTrialAbility provider, in VoidTrialViewState state, Vector3 heroWorld, float sfxVol, float udt)
        {
            // Nearest uncollected Memory Shard within 5.8 m emits a faint localized glassy hum (never buzzes across walls).
            int sCount = provider.CopyVoidShards(unit, shardBuf);
            float nearestSDist = float.MaxValue;
            Vector3 nearestSPos = Vector3.zero;
            for (int i = 0; i < sCount; i++)
            {
                if (shardBuf[i].Collected) continue;
                float wx = shardBuf[i].Position.X * WorldScale.MetersPerUnit;
                float wz = shardBuf[i].Position.Y * WorldScale.MetersPerUnit;
                float wy = shardBuf[i].ElevationY > 1f ? shardBuf[i].ElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
                var sp = new Vector3(wx, wy + 1.0f, wz);
                float d = Vector3.Distance(heroWorld, sp);
                if (d < nearestSDist)
                {
                    nearestSDist = d;
                    nearestSPos = sp;
                }
            }
            if (shardHum3DSrc != null)
            {
                bool active = nearestSDist < 5.8f;
                if (active)
                {
                    shardHum3DSrc.transform.position = nearestSPos;
                    if (!shardHum3DSrc.isPlaying && !paused) shardHum3DSrc.Play();
                    float prox = 1f - Mathf.Clamp01((nearestSDist - 0.8f) / 5.0f);
                    shardHum3DSrc.volume = Mathf.MoveTowards(shardHum3DSrc.volume, sfxVol * 0.10f * prox * mixDuck, udt * 1.2f);
                }
                else
                {
                    shardHum3DSrc.volume = Mathf.MoveTowards(shardHum3DSrc.volume, 0f, udt * 1.5f);
                    if (shardHum3DSrc.volume <= 0.002f && shardHum3DSrc.isPlaying) shardHum3DSrc.Stop();
                }
            }

            // Mansion Key emits a faint warm metallic resonance within 7.2 m while uncollected.
            if (keyHum3DSrc != null)
            {
                bool active = !state.KeyCollected && !state.Escaped && !state.Failed;
                float kDist = float.MaxValue;
                Vector3 kPos = Vector3.zero;
                if (active)
                {
                    float wx = state.KeyPosition.X * WorldScale.MetersPerUnit;
                    float wz = state.KeyPosition.Y * WorldScale.MetersPerUnit;
                    float wy = state.KeyElevationY > 1f ? state.KeyElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
                    kPos = new Vector3(wx, wy + 1.1f, wz);
                    kDist = Vector3.Distance(heroWorld, kPos);
                    active = kDist < 7.2f;
                }
                if (active)
                {
                    keyHum3DSrc.transform.position = kPos;
                    if (!keyHum3DSrc.isPlaying && !paused) keyHum3DSrc.Play();
                    float prox = 1f - Mathf.Clamp01((kDist - 1.0f) / 6.2f);
                    keyHum3DSrc.volume = Mathf.MoveTowards(keyHum3DSrc.volume, sfxVol * 0.13f * prox * mixDuck, udt * 1.2f);
                }
                else
                {
                    keyHum3DSrc.volume = Mathf.MoveTowards(keyHum3DSrc.volume, 0f, udt * 1.5f);
                    if (keyHum3DSrc.volume <= 0.002f && keyHum3DSrc.isPlaying) keyHum3DSrc.Stop();
                }
            }
            // Unlocked Exit Rift emits a deep beckoning lunar-glass chord within 12 m once the Mansion Key is held.
            if (exitHum3DSrc != null)
            {
                bool active = state.KeyCollected && !state.Escaped && !state.Failed;
                float eDist = float.MaxValue;
                Vector3 ePos = Vector3.zero;
                if (active)
                {
                    ePos = WorldScale.ToWorld(state.ExitPosition) + Vector3.up * 1.4f;
                    eDist = Vector3.Distance(heroWorld, ePos);
                    active = eDist < 12.0f;
                }
                if (active)
                {
                    exitHum3DSrc.transform.position = ePos;
                    if (!exitHum3DSrc.isPlaying && !paused) exitHum3DSrc.Play();
                    float prox = 1f - Mathf.Clamp01((eDist - 1.4f) / 10.6f);
                    exitHum3DSrc.volume = Mathf.MoveTowards(exitHum3DSrc.volume, sfxVol * 0.18f * prox * mixDuck, udt * 1.0f);
                }
                else
                {
                    exitHum3DSrc.volume = Mathf.MoveTowards(exitHum3DSrc.volume, 0f, udt * 1.4f);
                    if (exitHum3DSrc.volume <= 0.002f && exitHum3DSrc.isPlaying) exitHum3DSrc.Stop();
                }
            }
        }

        static Vector3 MansionLocalToWorld(float localX, float localY, float floorMeters, float heightOffsetMeters) =>
            new Vector3(
                (MapNavGrid.MansionCenter.X + localX) * WorldScale.MetersPerUnit,
                floorMeters + heightOffsetMeters,
                (MapNavGrid.MansionCenter.Y + localY) * WorldScale.MetersPerUnit);

        void UpdateDoorSlamTrapFollowup(float sfxVol, float udt)
        {
            if (slamTrapRemaining <= 0f || trap3DSrc == null) return;

            slamTrapElapsed += udt;
            slamTrapRemaining = Mathf.Max(0f, slamTrapRemaining - udt);
            trap3DSrc.transform.position = slamTrapPos;

            // Phase 1 (0.26..1.55 s): frantic rapid metallic doorknob rattling.
            if (slamTrapElapsed >= 0.26f && slamTrapElapsed <= 1.55f && doorknobRattleClip != null)
            {
                slamRattleTimer -= udt;
                if (slamRattleTimer <= 0f)
                {
                    slamRattleTimer = UnityEngine.Random.Range(0.16f, 0.24f);
                    float env = 1f - Mathf.Clamp01((slamTrapElapsed - 0.90f) / 0.65f);
                    trap3DSrc.pitch = UnityEngine.Random.Range(0.92f, 1.16f);
                    trap3DSrc.PlayOneShot(doorknobRattleClip, sfxVol * (0.48f + 0.28f * env));
                }
            }

            // Phase 2 (0.72..2.40 s): muffled hurried running footsteps on the other side of the door.
            if (slamTrapElapsed >= 0.72f && muffledStepClip != null)
            {
                slamMuffledStepTimer -= udt;
                if (slamMuffledStepTimer <= 0f)
                {
                    slamMuffledStepTimer = UnityEngine.Random.Range(0.17f, 0.22f);
                    float retreat = 1f - Mathf.Clamp01((slamTrapElapsed - 1.25f) / 1.15f) * 0.62f;
                    trap3DSrc.pitch = UnityEngine.Random.Range(0.90f, 1.10f);
                    trap3DSrc.PlayOneShot(muffledStepClip, sfxVol * 0.66f * retreat);
                }
            }
        }

        void UpdateBreathAndUnlockLoops(in VoidTrialViewState state, float sfxVol, float udt)
        {
            // Hushed crouch tension breathing OR breathless post-sprint panting (SprintStamina01 < 0.35).
            if (breathSrc != null)
            {
                bool trialRunning = !state.Escaped && !state.Failed;
                float fatigue = trialRunning && state.SprintStamina01 < 0.35f
                    ? 1f - Mathf.Clamp01(state.SprintStamina01 / 0.35f)
                    : 0f;
                bool crouchBreath = trialRunning && state.IsCrouching;
                if ((crouchBreath || fatigue > 0.01f) && !paused)
                {
                    if (!breathSrc.isPlaying) breathSrc.Play();
                    float crouchVol = crouchBreath ? sfxVol * 0.11f : 0f;
                    float pantVol = fatigue > 0.01f ? sfxVol * (0.12f + 0.20f * fatigue) : 0f;
                    float targetVol = Mathf.Max(crouchVol, pantVol);
                    float targetPitch = fatigue > 0.01f
                        ? Mathf.Lerp(crouchBreath ? 1.02f : 1.12f, 1.44f, fatigue)
                        : 0.88f;
                    breathSrc.volume = Mathf.MoveTowards(breathSrc.volume, targetVol, udt * 0.65f);
                    breathSrc.pitch = Mathf.MoveTowards(breathSrc.pitch, targetPitch, udt * 0.90f);
                }
                else
                {
                    breathSrc.volume = Mathf.MoveTowards(breathSrc.volume, 0f, udt * 0.85f);
                    if (breathSrc.volume <= 0.002f && breathSrc.isPlaying) breathSrc.Stop();
                }
            }

            // Metallic brass key grinding & lock tumblers turning while unlocking Exit Rift.
            if (keyUnlockSrc != null)
            {
                bool unlocking = state.ExitUnlockProgress01 > 0.01f && !state.Escaped && !state.Failed;
                if (unlocking && !paused)
                {
                    float progress = Mathf.Clamp01(state.ExitUnlockProgress01);
                    if (!keyUnlockSrc.isPlaying) keyUnlockSrc.Play();
                    keyUnlockSrc.volume = Mathf.MoveTowards(keyUnlockSrc.volume, sfxVol * (0.44f + 0.14f * progress), udt * 4.5f);
                    keyUnlockSrc.pitch = Mathf.Lerp(0.92f, 1.24f, progress);
                }
                else
                {
                    if (keyUnlockSrc.isPlaying) keyUnlockSrc.Stop();
                    keyUnlockSrc.volume = 0f;
                }
            }
        }

        public void StopAll()
        {
            if (doorHooked)
            {
                TohnoMansionDoorController.OnVoidDoorOpened -= HandleVoidDoorOpened;
                doorHooked = false;
            }
            hasRevealInit = false;
            lastClockSecond = -1;
            threatSilenceHold = 0f;
            mixDuck = 1.0f;
            globalAmbEventCooldown = 9.0f;
            decoyVoiceEchoTimer = 0f;
            distantHauntTimer = UnityEngine.Random.Range(4.0f, 7.0f);
            slamTrapRemaining = 0f;
            slamTrapElapsed = 0f;
            ceilingStepsRemaining = 0;
            ceilingStepTimer = 0f;
            StopSource(ambientSrc);
            StopSource(windRainSrc);
            StopSource(fx2DSrc);
            StopSource(heartbeat2DSrc);
            StopSource(phantom3DSrc);
            StopSource(phantomVoice3DSrc);
            StopSource(guide3DSrc);
            StopSource(shardHum3DSrc);
            StopSource(keyHum3DSrc);
            StopSource(exitHum3DSrc);
            StopSource(door3DSrc);
            StopSource(paranoia3DSrc);
            StopSource(floorEvent3DSrc);
            StopSource(distantHaunt3DSrc);
            StopSource(tinnitusSrc);
            StopSource(breathSrc);
            StopSource(keyUnlockSrc);
            StopSource(trap3DSrc);
            StopSource(mirror3DSrc);
            StopSource(mirrorVoice3DSrc);
            StopSource(landmarkClock3DSrc);
            StopSource(landmarkPiano3DSrc);
            StopSource(landmarkFurin3DSrc);
            StopSource(landmarkLibrary3DSrc);
            StopSource(squash3DSrc);
            if (ambientSrc != null) ambientSrc.volume = 0f;
            if (windRainSrc != null) windRainSrc.volume = 0f;
            if (shardHum3DSrc != null) shardHum3DSrc.volume = 0f;
            if (keyHum3DSrc != null) keyHum3DSrc.volume = 0f;
            if (exitHum3DSrc != null) exitHum3DSrc.volume = 0f;
            if (tinnitusSrc != null) tinnitusSrc.volume = 0f;
            if (breathSrc != null) breathSrc.volume = 0f;
            if (keyUnlockSrc != null) keyUnlockSrc.volume = 0f;
            if (distantHaunt3DSrc != null) distantHaunt3DSrc.volume = 0f;
            if (rootGo != null && rootGo.activeSelf) rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            StopAll();
            globalAmbEventCooldown = 9.0f;
            threatSilenceHold = 0f;
            mixDuck = 1.0f;
            windGustClock = 0f;
            heartbeatTimer = 0f;
            phantomStepTimer = 0f;
            guideEchoCooldown = 0f;
            phantomVoiceCooldown = 0f;
            distantHauntTimer = UnityEngine.Random.Range(4.0f, 7.0f);
            doorAudioCooldown = 0f;
            decoyVoiceEchoTimer = 0f;
            slamTrapRemaining = 0f;
            slamTrapElapsed = 0f;
            slamRattleTimer = 0f;
            slamMuffledStepTimer = 0f;
            ceilingStepsRemaining = 0;
            ceilingStepTimer = 0f;
            landmarkClockTimer = 0.85f;
            foyerClockIsTick = true;
            lastAmbCategory = -1;
            lastPianoNoteIndex = -1;
            lastPhantomVoiceIndex = -1;
            lastDistantHauntIndex = -1;
            mirrorVoiceToggle = false;
            squashHmmToggle = false;
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                ambientSrc = null;
                windRainSrc = null;
                fx2DSrc = null;
                heartbeat2DSrc = null;
                phantom3DSrc = null;
                phantomVoice3DSrc = null;
                guide3DSrc = null;
                shardHum3DSrc = null;
                keyHum3DSrc = null;
                exitHum3DSrc = null;
                door3DSrc = null;
                paranoia3DSrc = null;
                floorEvent3DSrc = null;
                distantHaunt3DSrc = null;
                tinnitusSrc = null;
                breathSrc = null;
                keyUnlockSrc = null;
                trap3DSrc = null;
                mirror3DSrc = null;
                mirrorVoice3DSrc = null;
                landmarkClock3DSrc = null;
                landmarkPiano3DSrc = null;
                landmarkFurin3DSrc = null;
                landmarkLibrary3DSrc = null;
                squash3DSrc = null;
            }
        }

        void EnsureSources()
        {
            EnsureProceduralClips();
            if (rootGo != null) return;

            rootGo = new GameObject("TohnoVoidHorrorAudio") { hideFlags = HideFlags.DontSave };

            ambientSrc = AddAudioSource(rootGo.transform, "ManorAmbience", spatial: false, loop: true, clip: ambientDroneClip);
            ambientSrc.volume = 0f;
            windRainSrc = AddAudioSource(rootGo.transform, "MidnightWindRain2D", spatial: false, loop: true, clip: windRainClip);
            windRainSrc.volume = 0f;

            fx2DSrc = AddAudioSource(rootGo.transform, "VoidFx2D", spatial: false, loop: false, clip: null);
            heartbeat2DSrc = AddAudioSource(rootGo.transform, "VoidHeartbeat2D", spatial: false, loop: false, clip: null);
            phantom3DSrc = AddAudioSource(rootGo.transform, "NanayaPhantom3D", spatial: true, loop: false, clip: null, minDist: 2.2f, maxDist: 16.0f);
            phantomVoice3DSrc = AddAudioSource(rootGo.transform, "NanayaPhantomVoice3D", spatial: true, loop: false, clip: null, minDist: 2.2f, maxDist: 16.0f);
            guide3DSrc = AddAudioSource(rootGo.transform, "TohnoGuide3D", spatial: true, loop: false, clip: null, minDist: 1.4f, maxDist: 12.0f);
            shardHum3DSrc = AddAudioSource(rootGo.transform, "ShardHum3D", spatial: true, loop: true, clip: shardHumClip, minDist: 1.0f, maxDist: 5.8f);
            shardHum3DSrc.volume = 0f;
            keyHum3DSrc = AddAudioSource(rootGo.transform, "KeyHum3D", spatial: true, loop: true, clip: keyHumClip, minDist: 1.2f, maxDist: 7.2f);
            keyHum3DSrc.volume = 0f;
            exitHum3DSrc = AddAudioSource(rootGo.transform, "ExitHum3D", spatial: true, loop: true, clip: exitHumClip, minDist: 1.6f, maxDist: 12.0f);
            exitHum3DSrc.volume = 0f;
            door3DSrc = AddAudioSource(rootGo.transform, "DoorSwing3D", spatial: true, loop: false, clip: null, minDist: 1.8f, maxDist: 15.0f);
            paranoia3DSrc = AddAudioSource(rootGo.transform, "ParanoiaRear3D", spatial: true, loop: false, clip: null, minDist: 0.8f, maxDist: 7.0f);
            floorEvent3DSrc = AddAudioSource(rootGo.transform, "ArchitecturalHaunting3D", spatial: true, loop: false, clip: null, minDist: 2.0f, maxDist: 18.0f);
            distantHaunt3DSrc = AddAudioSource(rootGo.transform, "DistantHauntVoice3D", spatial: true, loop: false, clip: null, minDist: 5.5f, maxDist: 24.0f);
            distantHaunt3DSrc.spatialBlend = 0.55f;
            distantHaunt3DSrc.bypassListenerEffects = true;
            tinnitusSrc = AddAudioSource(rootGo.transform, "OcularDreadBed2D", spatial: false, loop: true, clip: tinnitusClip);
            tinnitusSrc.volume = 0f;
            breathSrc = AddAudioSource(rootGo.transform, "CrouchPantBreath2D", spatial: false, loop: true, clip: breathClip);
            breathSrc.volume = 0f;
            keyUnlockSrc = AddAudioSource(rootGo.transform, "ExitLockTurn2D", spatial: false, loop: true, clip: keyUnlockClip);
            keyUnlockSrc.volume = 0f;
            trap3DSrc = AddAudioSource(rootGo.transform, "DoorSlamTrap3D", spatial: true, loop: false, clip: null, minDist: 2.0f, maxDist: 22.0f);
            mirror3DSrc = AddAudioSource(rootGo.transform, "MirrorCrack3D", spatial: true, loop: false, clip: null, minDist: 1.8f, maxDist: 18.0f);
            mirrorVoice3DSrc = AddAudioSource(rootGo.transform, "MirrorGhostVoice3D", spatial: true, loop: false, clip: null, minDist: 1.8f, maxDist: 18.0f);
            landmarkClock3DSrc = AddAudioSource(rootGo.transform, "LandmarkFoyerClock3D", spatial: true, loop: false, clip: null, minDist: 2.0f, maxDist: 13.5f);
            landmarkPiano3DSrc = AddAudioSource(rootGo.transform, "LandmarkBallroomPiano3D", spatial: true, loop: false, clip: null, minDist: 2.2f, maxDist: 15.0f);
            landmarkFurin3DSrc = AddAudioSource(rootGo.transform, "LandmarkTatamiFurin3D", spatial: true, loop: false, clip: null, minDist: 1.8f, maxDist: 13.0f);
            landmarkLibrary3DSrc = AddAudioSource(rootGo.transform, "LandmarkLibraryShutter3D", spatial: true, loop: false, clip: null, minDist: 2.0f, maxDist: 14.0f);
            squash3DSrc = AddAudioSource(rootGo.transform, "VoidSquashStalker3D", spatial: true, loop: false, clip: null, minDist: 2.5f, maxDist: 26.0f);
        }

        static void StopSource(AudioSource src)
        {
            if (src != null && src.isPlaying) src.Stop();
        }

        static AudioSource AddAudioSource(Transform parent, string name, bool spatial, bool loop, AudioClip clip, float minDist = 1f, float maxDist = 14f)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.clip = clip;
            src.bypassListenerEffects = !spatial;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.priority = 32;
            return src;
        }

        static void PauseSource(AudioSource src, bool isPaused)
        {
            if (src == null) return;
            if (isPaused && src.isPlaying) src.Pause();
            else if (!isPaused) src.UnPause();
        }

        static void EnsureProceduralClips()
        {
            if (woodStepClips != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedClips;
            }
#endif
            woodStepClips = new[]
            {
                TohnoVoidAudioSynth.BuildWoodFootstepClip("VoidStep0", seed: 101, baseFreq: 96f, withCreak: false),
                TohnoVoidAudioSynth.BuildWoodFootstepClip("VoidStep1", seed: 211, baseFreq: 112f, withCreak: true),
                TohnoVoidAudioSynth.BuildWoodFootstepClip("VoidStep2", seed: 307, baseFreq: 88f, withCreak: false),
                TohnoVoidAudioSynth.BuildWoodFootstepClip("VoidStep3", seed: 409, baseFreq: 104f, withCreak: true),
            };
            phantomStepClip = TohnoVoidAudioSynth.BuildWoodFootstepClip("VoidPhantomStep", seed: 521, baseFreq: 145f, withCreak: false, sharper: true);
            ambientDroneClip = TohnoVoidAudioSynth.BuildAmbientDroneClip();
            windRainClip = TohnoVoidAudioSynth.BuildMidnightWindRainClip();
            houseCreakClip = TohnoVoidAudioSynth.BuildHouseCreakClip();
            heartbeatClip = TohnoVoidAudioSynth.BuildHeartbeatClip();
            shardHumClip = TohnoVoidAudioSynth.BuildResonantHumClip("VoidShardHum", f1: 587.33f, f2: 880.0f, f3: 1174.66f, shimmerHz: 1.15f);
            keyHumClip = TohnoVoidAudioSynth.BuildResonantHumClip("VoidKeyHum", f1: 392.0f, f2: 523.25f, f3: 783.99f, shimmerHz: 0.85f);
            glassesOffClip = TohnoVoidAudioSynth.BuildGlassesClip(openingEyes: true);
            glassesOnClip = TohnoVoidAudioSynth.BuildGlassesClip(openingEyes: false);
            doorKnockClip = TohnoVoidAudioSynth.BuildDoorKnockClip();
            shardChordClip = TohnoVoidAudioSynth.BuildShardChordClip();
            keyJingleClip = TohnoVoidAudioSynth.BuildKeyJingleClip();
            echoSighClip = TohnoVoidAudioSynth.BuildEchoSighClip();
            clockTickClip = TohnoVoidAudioSynth.BuildClockTickClip();
            clockBellClip = TohnoVoidAudioSynth.BuildClockBellClip();
            tinnitusClip = TohnoVoidAudioSynth.BuildTinnitusClip();
            nanayaWhisperClip = TohnoVoidAudioSynth.BuildNanayaWhisperClip();
            doorCreakClip = TohnoVoidAudioSynth.BuildDoorCreakClip();
            doorSlamClip = TohnoVoidAudioSynth.BuildDoorSlamClip();
            exitHumClip = TohnoVoidAudioSynth.BuildResonantHumClip("VoidExitHum", f1: 146.83f, f2: 220.0f, f3: 440.0f, shimmerHz: 0.65f);
            eyesLockedClip = TohnoVoidAudioSynth.BuildEyesLockedClip();
            crouchClothStepClip = TohnoVoidAudioSynth.BuildCrouchClothStepClip();
            sprintStepClips = new[]
            {
                TohnoVoidAudioSynth.BuildSprintFootstepClip("VoidSprintStep0", seed: 617, baseFreq: 84f),
                TohnoVoidAudioSynth.BuildSprintFootstepClip("VoidSprintStep1", seed: 733, baseFreq: 94f),
            };
            doorWarpWhooshClip = TohnoVoidAudioSynth.BuildDoorWarpWhooshClip();
            doorSlamTrapClip = TohnoVoidAudioSynth.BuildDoorSlamTrapClip();
            doorknobRattleClip = TohnoVoidAudioSynth.BuildDoorknobRattleClip();
            muffledStepClip = TohnoVoidAudioSynth.BuildMuffledStepClip();
            barricadeBumpClip = TohnoVoidAudioSynth.BuildBarricadeBumpClip();
            decoyShardTrapClip = TohnoVoidAudioSynth.BuildDecoyShardTrapClip();
            sanctuaryChimeClip = TohnoVoidAudioSynth.BuildSanctuaryChimeClip();
            mirrorCrackClip = TohnoVoidAudioSynth.BuildMirrorCrackClip();
            foyerClockTickClip = TohnoVoidAudioSynth.BuildFoyerPendulumClip("VoidFoyerPendulumTick", clickFreq: 680f, bodyFreq: 152f, highBodyFreq: 295f);
            foyerClockTockClip = TohnoVoidAudioSynth.BuildFoyerPendulumClip("VoidFoyerPendulumTock", clickFreq: 575f, bodyFreq: 126f, highBodyFreq: 248f);
            ballroomPianoClips = new[]
            {
                TohnoVoidAudioSynth.BuildLonelyPianoClip("VoidBallroomPianoD4", freq: 293.66f, seed: 8111u),
                TohnoVoidAudioSynth.BuildLonelyPianoClip("VoidBallroomPianoF4", freq: 349.23f, seed: 8221u),
                TohnoVoidAudioSynth.BuildLonelyPianoClip("VoidBallroomPianoA3", freq: 220.00f, seed: 8353u),
            };
            furinChimeClip = TohnoVoidAudioSynth.BuildFurinChimeClip();
            libraryBookThudClip = TohnoVoidAudioSynth.BuildLibraryBookThudClip();
            shutterRattleClip = TohnoVoidAudioSynth.BuildShutterRattleClip();
            breathClip = TohnoVoidAudioSynth.BuildBreathLoopClip();
            keyUnlockClip = TohnoVoidAudioSynth.BuildKeyUnlockLoopClip();
            ceilingFootstepClip = TohnoVoidAudioSynth.BuildCeilingFootstepClip();
            downstairsThudClip = TohnoVoidAudioSynth.BuildDownstairsThudClip();
            furnitureScrapeClip = TohnoVoidAudioSynth.BuildFurnitureScrapeClip();
            waterDripClip = TohnoVoidAudioSynth.BuildWaterDripClip();
        }

        public static void DisposeSharedClips()
        {
            if (woodStepClips != null)
            {
                for (int i = 0; i < woodStepClips.Length; i++)
                    ViewRuntimeUtils.DestroySafe(ref woodStepClips[i]);
                woodStepClips = null;
            }
            if (sprintStepClips != null)
            {
                for (int i = 0; i < sprintStepClips.Length; i++)
                    ViewRuntimeUtils.DestroySafe(ref sprintStepClips[i]);
                sprintStepClips = null;
            }
            if (ballroomPianoClips != null)
            {
                for (int i = 0; i < ballroomPianoClips.Length; i++)
                    ViewRuntimeUtils.DestroySafe(ref ballroomPianoClips[i]);
                ballroomPianoClips = null;
            }
            ViewRuntimeUtils.DestroySafe(ref phantomStepClip);
            ViewRuntimeUtils.DestroySafe(ref ambientDroneClip);
            ViewRuntimeUtils.DestroySafe(ref windRainClip);
            ViewRuntimeUtils.DestroySafe(ref houseCreakClip);
            ViewRuntimeUtils.DestroySafe(ref heartbeatClip);
            ViewRuntimeUtils.DestroySafe(ref shardHumClip);
            ViewRuntimeUtils.DestroySafe(ref keyHumClip);
            ViewRuntimeUtils.DestroySafe(ref exitHumClip);
            ViewRuntimeUtils.DestroySafe(ref glassesOffClip);
            ViewRuntimeUtils.DestroySafe(ref glassesOnClip);
            ViewRuntimeUtils.DestroySafe(ref doorKnockClip);
            ViewRuntimeUtils.DestroySafe(ref doorCreakClip);
            ViewRuntimeUtils.DestroySafe(ref doorSlamClip);
            ViewRuntimeUtils.DestroySafe(ref eyesLockedClip);
            ViewRuntimeUtils.DestroySafe(ref shardChordClip);
            ViewRuntimeUtils.DestroySafe(ref keyJingleClip);
            ViewRuntimeUtils.DestroySafe(ref echoSighClip);
            ViewRuntimeUtils.DestroySafe(ref clockTickClip);
            ViewRuntimeUtils.DestroySafe(ref clockBellClip);
            ViewRuntimeUtils.DestroySafe(ref tinnitusClip);
            ViewRuntimeUtils.DestroySafe(ref nanayaWhisperClip);
            ViewRuntimeUtils.DestroySafe(ref crouchClothStepClip);
            ViewRuntimeUtils.DestroySafe(ref doorWarpWhooshClip);
            ViewRuntimeUtils.DestroySafe(ref doorSlamTrapClip);
            ViewRuntimeUtils.DestroySafe(ref doorknobRattleClip);
            ViewRuntimeUtils.DestroySafe(ref muffledStepClip);
            ViewRuntimeUtils.DestroySafe(ref barricadeBumpClip);
            ViewRuntimeUtils.DestroySafe(ref decoyShardTrapClip);
            ViewRuntimeUtils.DestroySafe(ref sanctuaryChimeClip);
            ViewRuntimeUtils.DestroySafe(ref mirrorCrackClip);
            ViewRuntimeUtils.DestroySafe(ref foyerClockTickClip);
            ViewRuntimeUtils.DestroySafe(ref foyerClockTockClip);
            ViewRuntimeUtils.DestroySafe(ref furinChimeClip);
            ViewRuntimeUtils.DestroySafe(ref libraryBookThudClip);
            ViewRuntimeUtils.DestroySafe(ref shutterRattleClip);
            ViewRuntimeUtils.DestroySafe(ref breathClip);
            ViewRuntimeUtils.DestroySafe(ref keyUnlockClip);
            ViewRuntimeUtils.DestroySafe(ref ceilingFootstepClip);
            ViewRuntimeUtils.DestroySafe(ref downstairsThudClip);
            ViewRuntimeUtils.DestroySafe(ref furnitureScrapeClip);
            ViewRuntimeUtils.DestroySafe(ref waterDripClip);
        }
    }
}
