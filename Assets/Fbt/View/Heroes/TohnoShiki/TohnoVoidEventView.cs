using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only presentation for Tohno Shiki's Round 8 Void Trial:
    /// drives the first-person Void camera, abandoned Tohno Mansion veil &amp; atmosphere,
    /// interactive props (Fake Doors, Memory Shards, Mansion Key), hostile Nanaya phantoms,
    /// benevolent guiding Tohno echo clones (replacing static footprints), Exit Rift, and local audio.
    /// </summary>
    internal sealed class TohnoVoidEventView
    {
        const string SfxEnter = "TohnoShiki/QY-T2";
        const string SfxEscape = "TohnoShiki/QY-ClaHit2";
        const string SfxFail = "TohnoShiki/QY-ClaHit";

        const float VoidHorizonMeters = 13.0f;
        const float WaveMaxRadiusMeters = 18.5f;
        const float WaveDurationSeconds = 0.92f;
        const float VoidFpEyeHeight = 1.64f;
        const float VoidFpTargetFov = 74f;
        const float VoidFpMinPitch = -58f;
        const float VoidFpMaxPitch = 58f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static Mesh sharedQuadMesh;
        static Mesh sharedExitSplintersMesh;
        static Texture2D sharedHaloTex;
        static Texture2D sharedRingTex;
        static Texture2D sharedRiftTex;
        static Material sharedHaloMat;
        static Material sharedRingMat;
        static Material sharedRiftMat;
        static Material sharedExitSplintersMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly Num.Vector2[] waypointBuf = new Num.Vector2[TohnoVoidTrial.MaxWaypoints];
        readonly TohnoVoidAbandonedAtmosphere abandonedAtmosphere = new TohnoVoidAbandonedAtmosphere();
        readonly TohnoVoidDressingsView dressingsView = new TohnoVoidDressingsView();
        readonly TohnoVoidPhantomView phantomView = new TohnoVoidPhantomView();
        readonly TohnoVoidPropsView propsView = new TohnoVoidPropsView();
        readonly TohnoVoidAudioView horrorAudio = new TohnoVoidAudioView();
        readonly TohnoVoidViewmodelView viewmodelView = new TohnoVoidViewmodelView();
        readonly TohnoVoidStrashilkaView strashilkaView = new TohnoVoidStrashilkaView();
        readonly TohnoVoidSquashView squashView = new TohnoVoidSquashView();
        readonly TohnoVoidNextbotView nextbotView = new TohnoVoidNextbotView();

        GameObject rootGo;
        GameObject groundHaloGo;
        MeshRenderer groundHaloRenderer;
        GameObject exitRootGo;
        GameObject exitRingGo;
        MeshRenderer exitRingRenderer;
        GameObject exitRiftGoA;
        MeshRenderer exitRiftRendererA;
        GameObject exitRiftGoB;
        MeshRenderer exitRiftRendererB;
        GameObject exitSplintersGo;
        MeshRenderer exitSplintersRenderer;
        Light exitLight;

        GameObject audioHost;
        AudioSource audioSource;
        MaterialPropertyBlock propBlock;

        float revealAlpha;
        float pulseClock;
        float waveElapsed;
        float waveRadius;
        float wavePulse;
        float escapeLift;
        bool waveActive;
        bool wasRevealTrail;
        bool ownsVeil;
        bool ownsMuffle;
        bool paused;
        bool fpHasState;
        float fpEyeY;
        Vector3 fpPrevWorldPos;
        float fpWalkBobAmp;
        float fpWalkBobPhase;
        float fpPrevBobSin;
        float fpStrafeRoll;
        float fpBumpStagger;
        float fpCrouchOffset;
        float fpSprintFov;
        ushort lastWarpSeq;
        byte shownDiscoveryWhisperMask;

        void NotifyVoidDiscoveryOnce(int bit, string text, Color col, float duration = 3.0f, int kanjiCell = -1)
        {
            byte flag = (byte)(1 << bit);
            if ((shownDiscoveryWhisperMask & flag) != 0) return;
            shownDiscoveryWhisperMask |= flag;
            LocalIllusionOverlay.NotifyVoidWhisper(text, col, duration, kanjiCell, important: false);
        }

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            horrorAudio.OnPauseChanged(isPaused);
            strashilkaView.OnPauseChanged(isPaused);
            nextbotView.OnPauseChanged(isPaused);
            if (audioSource != null)
            {
                if (isPaused && audioSource.isPlaying) audioSource.Pause();
                else if (!isPaused) audioSource.UnPause();
            }
        }

        public void Step(UnitViews owner, Unit unit, bool ownHeroUnit, Transform heroTransform = null)
        {
            float udt = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!ownHeroUnit || unit == null || !unit.IsAlive)
            {
                ReleaseMuffleIfOwned(udt, immediate: !ownHeroUnit);
                HideVisuals();
                return;
            }

            VoidTrialViewState state = default;
            IVoidTrialAbility provider = null;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(unit, out state) && state.Active)
                {
                    provider = vt;
                    break;
                }
            }

            if (provider == null || !state.Active)
            {
                ReleaseMuffleIfOwned(udt, immediate: false);
                HideVisuals();
                return;
            }

            // Softly muffle outside Fuyuki battle sounds while isolated in the Void.
            ViewClock.SetMentalMuffle(0.84f, udt);
            ownsMuffle = true;

            EnsureVisuals();
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            pulseClock += udt;

            var heroWorld = heroTransform != null ? heroTransform.position : WorldScale.ToWorld(unit.Position);
            var exitWorld = WorldScale.ToWorld(state.ExitPosition);
            bool inMansionVoid = MapNavGrid.IsInsideMansionBounds(unit.Position.X, unit.Position.Y, 64f);

            // 1. Sample initial corridor heading from trial waypoints so FP spawns facing out of the starting room.
            int wpCount = provider.CopyVoidTrailPoints(unit, waypointBuf);

            // 1b. First-person Void camera at eye height (1.64 m) with smoothed staircase Y, walk head-bob, strafe lean & anemia dread sway.
            var mainCam = HudChrome.MainCamera;
            Vector3 sideAxis = mainCam != null ? mainCam.transform.right : Vector3.right;
            sideAxis.y = 0f;
            if (sideAxis.sqrMagnitude < 1e-4f) sideAxis = Vector3.right;
            else sideAxis.Normalize();
            Vector3 lookFwd = mainCam != null ? mainCam.transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            if (lookFwd.sqrMagnitude < 1e-4f) lookFwd = Vector3.forward;
            else lookFwd.Normalize();

            float targetCrouchOff = state.IsCrouching ? -0.38f : 0f;
            float targetSprintFov = state.IsSprinting ? 4.4f : 0f;
            bool justWarped = fpHasState && state.WarpSeq != lastWarpSeq;
            lastWarpSeq = state.WarpSeq;

            float rawEyeY = heroWorld.y + VoidFpEyeHeight;
            if (!fpHasState || justWarped || Mathf.Abs(rawEyeY - fpEyeY) > 2.5f)
            {
                fpEyeY = rawEyeY;
                fpPrevWorldPos = heroWorld;
                fpWalkBobAmp = 0f;
                fpStrafeRoll = 0f;
                if (!justWarped)
                {
                    fpBumpStagger = 0f;
                    fpCrouchOffset = targetCrouchOff;
                    fpSprintFov = targetSprintFov;
                }
                fpHasState = true;
            }
            else if (udt > 1e-4f)
            {
                float yAlpha = 1f - Mathf.Exp(-18f * udt);
                fpEyeY = Mathf.Lerp(fpEyeY, rawEyeY, yAlpha);
                fpCrouchOffset = Mathf.Lerp(fpCrouchOffset, targetCrouchOff, 1f - Mathf.Exp(-10f * udt));
                fpSprintFov = Mathf.Lerp(fpSprintFov, targetSprintFov, 1f - Mathf.Exp(-7f * udt));

                Vector3 moveDelta = heroWorld - fpPrevWorldPos;
                moveDelta.y = 0f;
                float speedMps = moveDelta.magnitude / udt;
                float targetAmp = Mathf.Clamp01(speedMps / 4.0f) * (state.IsCrouching ? 0.50f : (state.IsSprinting ? 1.28f : 1.0f));
                fpWalkBobAmp = Mathf.MoveTowards(fpWalkBobAmp, targetAmp, udt * 6.5f);
                if (fpWalkBobAmp > 0.02f)
                    fpWalkBobPhase += udt * (6.8f + speedMps * 0.55f);
                float bobSin = Mathf.Sin(fpWalkBobPhase * 2f);
                if (fpWalkBobAmp > 0.25f && fpPrevBobSin > -0.78f && bobSin <= -0.78f)
                    horrorAudio.PlayOwnFootstep(fpWalkBobAmp, state.IsCrouching, state.IsSprinting);
                fpPrevBobSin = bobSin;

                // Subtle lateral strafe lean (±1.35 deg) so turning & sidestepping through dark corridors feels physical.
                float latSpeed = Vector3.Dot(moveDelta / udt, sideAxis);
                float targetRoll = Mathf.Clamp(-latSpeed / 3.8f, -1f, 1f) * 1.35f;
                fpStrafeRoll = Mathf.Lerp(fpStrafeRoll, targetRoll, 1f - Mathf.Exp(-10f * udt));
                fpBumpStagger = Mathf.Max(0f, fpBumpStagger - udt * 2.8f);
                fpPrevWorldPos = heroWorld;
            }
            else
            {
                fpPrevWorldPos = heroWorld;
            }

            float bobY = Mathf.Sin(fpWalkBobPhase * 2f) * 0.044f * fpWalkBobAmp;
            float bobSide = Mathf.Cos(fpWalkBobPhase) * 0.024f * fpWalkBobAmp;
            float visionStrain = Mathf.Clamp01((0.45f - state.VisionFraction01) / 0.45f);
            float dread = state.StrashilkaPhase == VoidStrashilkaPhase.Stalking
                ? Mathf.Max(0.28f, state.StrashilkaStareProgress01)
                : (state.StrashilkaPhase == VoidStrashilkaPhase.Jumpscare ? 1f : 0f);
            bool squashStriking = squashView.IsSquashStriking;
            bool nextbotChasing = nextbotView.IsNextbotChasing;
            float nanayaProx = Mathf.Max(
                Mathf.Max(
                    phantomView.NearestNanayaProximity01,
                    squashStriking ? Mathf.Max(0.72f, squashView.NearestSquashProximity01) : squashView.NearestSquashProximity01 * 0.78f),
                nextbotChasing ? Mathf.Max(0.68f, nextbotView.NearestNextbotProximity01) : nextbotView.NearestNextbotProximity01 * 0.72f);
            bool predatorAlert = squashStriking || nextbotChasing;
            float nanayaTremorPitch = nanayaProx > 0.08f ? Mathf.Sin(pulseClock * 34f) * (predatorAlert ? 0.85f : 0.35f) * nanayaProx : 0f;
            float nanayaTremorRoll = nanayaProx > 0.08f ? Mathf.Cos(pulseClock * 27f) * (predatorAlert ? 1.45f : 0.60f) * nanayaProx : 0f;
            // Creeping unsettling Dutch-angle tilt + claustrophobic Glasses-ON breathing FOV + tunnel-vision zoom under threat!
            float strashDutchRoll = state.StrashilkaPhase == VoidStrashilkaPhase.Stalking
                ? Mathf.Sin(pulseClock * 1.4f) * (1.2f + 2.8f * dread) + dread * 2.6f
                : 0f;
            float glassesOppressBreath = !state.RevealTrail ? Mathf.Sin(pulseClock * 1.45f) * 0.85f : 0f;
            float glassesOppressRoll = !state.RevealTrail ? Mathf.Sin(pulseClock * 0.92f) * (0.45f + 0.45f * visionStrain) : 0f;
            float anemiaRoll = Mathf.Sin(pulseClock * 1.85f) * (0.45f * visionStrain + 0.65f * dread) + strashDutchRoll + nanayaTremorRoll + glassesOppressRoll;
            float anemiaPitch = Mathf.Cos(pulseClock * 2.40f) * (0.35f * visionStrain + 0.55f * dread)
                + Mathf.Sin(fpBumpStagger * 26f) * 2.4f * fpBumpStagger + nanayaTremorPitch;
            float targetFov = VoidFpTargetFov + fpSprintFov + glassesOppressBreath - (state.IsCrouching ? 2.0f : 0f)
                - visionStrain * 2.5f - dread * 8.2f - nanayaProx * (predatorAlert ? 5.8f : 2.6f);

            Vector3 initFwd = Vector3.zero;
            if (wpCount >= 2)
            {
                var d = WorldScale.ToWorld(waypointBuf[1]) - WorldScale.ToWorld(waypointBuf[0]);
                d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) initFwd = d.normalized;
            }
            if (initFwd.sqrMagnitude < 1e-4f)
            {
                initFwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (initFwd.sqrMagnitude < 1e-4f) initFwd = Vector3.forward;
                else initFwd.Normalize();
            }

            if (owner != null)
            {
                var warpFwd = new Vector3(state.WarpExitFacing.X, 0f, state.WarpExitFacing.Y);
                owner.SetFirstPersonCamera(new UnitViews.FirstPersonCameraState
                {
                    Active = true,
                    IsFreeMode = true,
                    EyePosition = new Vector3(heroWorld.x, fpEyeY + fpCrouchOffset + bobY, heroWorld.z) + sideAxis * bobSide,
                    InitialForward = initFwd,
                    Blend = 1f,
                    TargetFov = targetFov,
                    MinPitch = VoidFpMinPitch,
                    MaxPitch = VoidFpMaxPitch,
                    AimReady = true,
                    RecoilPitch = anemiaPitch,
                    RecoilRoll = fpStrafeRoll + anemiaRoll,
                    WarpSeq = state.WarpSeq,
                    WarpForward = warpFwd,
                }, unit.Id);
            }

            // 2. Strictly gate Mansion shades, footprints & Exit Rift on Mystic Eyes activation (state.RevealTrail).
            if (state.RevealTrail && !wasRevealTrail)
            {
                waveActive = true;
                waveElapsed = 0f;
            }
            wasRevealTrail = state.RevealTrail;

            float targetReveal = state.RevealTrail ? 1f : 0f;
            float fadeRate = targetReveal > revealAlpha ? 3.4f : 4.2f;
            revealAlpha = Mathf.MoveTowards(revealAlpha, targetReveal, udt * fadeRate);
            escapeLift = Mathf.MoveTowards(escapeLift, state.Escaped ? 1f : 0f, udt * 2.2f);

            if (state.RevealTrail)
            {
                if (waveActive)
                {
                    waveElapsed += udt;
                    float wt = Mathf.Clamp01(waveElapsed / WaveDurationSeconds);
                    float inv = 1f - wt;
                    float eased = 1f - inv * inv * inv;
                    waveRadius = Mathf.Lerp(0.8f, WaveMaxRadiusMeters, eased);
                    wavePulse = Mathf.Sin(wt * Mathf.PI) * (1f - wt * 0.30f);
                    if (wt >= 1f)
                    {
                        waveActive = false;
                        waveRadius = WaveMaxRadiusMeters;
                        wavePulse = 0f;
                    }
                }
                else
                {
                    waveRadius = WaveMaxRadiusMeters;
                    wavePulse = 0f;
                }
            }
            else
            {
                waveActive = false;
                wavePulse = 0f;
                waveRadius = Mathf.Lerp(0.8f, WaveMaxRadiusMeters, revealAlpha);
            }

            // 3. Drive fullscreen Void Mansion Veil pass (tight 500 u dim darkness with glasses ON; abandoned Tohno Mansion shades under Mystic Eyes).
            var mysticMod = TohnoMysticEyesModifier.Of(unit);
            float curVisMeters = (mysticMod != null
                ? mysticMod.CurrentVisionRadius
                : (TohnoShikiCombo.Of(unit)?.PermanentVisionRadius ?? TohnoShikiD.DefaultBaseVisionRadius)) * WorldScale.MetersPerUnit;
            float baseHorizonMeters = Mathf.Min(TohnoVoidTrial.VoidGlassesOnVisionRadius * WorldScale.MetersPerUnit, Mathf.Max(1.8f, curVisMeters));
            float activeHorizonMeters = Mathf.Min(VoidHorizonMeters, Mathf.Max(2.8f, curVisMeters));
            if (inMansionVoid)
            {
                HoverOutlineRenderFeature.SetVoidMansionVeil(
                    active: 1f,
                    reveal: revealAlpha,
                    waveRadiusMeters: waveRadius,
                    wavePulse: wavePulse,
                    focusWorld: heroWorld,
                    horizonMeters: activeHorizonMeters,
                    exitWorld: exitWorld,
                    phase: pulseClock,
                    escapeLift: escapeLift,
                    baseHorizonMeters: baseHorizonMeters);
                ownsVeil = true;
            }
            else if (ownsVeil)
            {
                HoverOutlineRenderFeature.ClearVoidMansionVeil();
                ownsVeil = false;
            }

            // 4. Subtle dark grounding mist under Tohno's feet (hidden in first-person so looking down shows clean floorboards).
            if (groundHaloGo != null)
            {
                bool showHalo = owner == null || !owner.ActiveFirstPersonCamera.Active;
                if (groundHaloGo.activeSelf != showHalo)
                    groundHaloGo.SetActive(showHalo);
                if (showHalo)
                {
                    groundHaloGo.transform.position = new Vector3(heroWorld.x, heroWorld.y + 0.03f, heroWorld.z);
                    float haloBreath = 0.28f + 0.05f * Mathf.Sin(pulseClock * 2.1f);
                    float mansionFloorDim = inMansionVoid ? Mathf.Lerp(0.55f, 0.28f, revealAlpha) : 1.0f;
                    var haloCol = state.RevealTrail
                        ? new Color(0.14f, 0.30f, 0.44f, haloBreath * 1.05f * mansionFloorDim)
                        : new Color(0.22f, 0.25f, 0.34f, haloBreath * mansionFloorDim);
                    ApplyColor(groundHaloRenderer, haloCol);
                }
            }

            // 4b. Abandoned mansion ceilings, cobwebs, dust motes, fake doors, memory shards, Mansion Key, Nanaya apparitions, guiding Tohno echoes, Strashilka stalker, held Key/glasses viewmodel & 3D horror audio.
            float exitProx01 = state.KeyCollected && !state.Escaped && !state.Failed
                ? 1f - Mathf.Clamp01((Vector3.Distance(heroWorld, exitWorld) - 2.0f) / 14.0f)
                : 0f;
            abandonedAtmosphere.Step(rootGo.transform, heroWorld, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, inMansionVoid);
            dressingsView.Step(rootGo.transform, unit, provider, in state, heroWorld, lookFwd, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, udt, inMansionVoid, HandleMirrorScare);
            propsView.Step(rootGo.transform, unit, provider, in state, heroWorld, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, udt);
            phantomView.Step(owner, rootGo.transform, sharedQuadMesh, sharedHaloMat, unit, provider, heroWorld, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, udt);
            squashView.Step(rootGo.transform, in state, heroWorld, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, udt);
            nextbotView.Step(rootGo.transform, in state, heroWorld, revealAlpha, baseHorizonMeters, activeHorizonMeters, waveRadius, escapeLift, pulseClock, udt);
            float predatorProx = Mathf.Max(
                Mathf.Max(phantomView.NearestNanayaProximity01, squashView.NearestSquashProximity01 * 0.85f),
                nextbotView.NearestNextbotProximity01 * 0.92f);
            float liveVoidThreat = Mathf.Max(predatorProx, dread);
            LocalIllusionOverlay.SetVoidPhantomProximity(Mathf.Max(
                Mathf.Max(phantomView.NearestNanayaProximity01, squashView.NearestSquashProximity01 * 0.82f),
                nextbotView.NearestNextbotProximity01 * 0.88f));
            TohnoMysticEyesOverlay.SetVoidThreatIntensity(liveVoidThreat);
            strashilkaView.Step(owner, in state, heroWorld, revealAlpha, pulseClock, udt);
            viewmodelView.Step(in state, owner != null && owner.ActiveFirstPersonCamera.Active, fpWalkBobPhase, fpWalkBobAmp, exitProx01, pulseClock, udt);
            horrorAudio.Step(unit, provider, in state, heroWorld, udt);
            if (LocalIllusionOverlay.ConsumeVoidEyesRejectedAudio())
                horrorAudio.PlayEyesLockedClick();

            bool showExit = revealAlpha > 0.002f;
            if (exitRootGo != null && exitRootGo.activeSelf != showExit)
                exitRootGo.SetActive(showExit);

            if (!showExit) return;

            // 5. Update glowing Exit Ring + vertical Exit Rift doorway at ExitPosition (dim sealed crimson when locked, blazing cyan once Key is collected!).
            float effHorizon = activeHorizonMeters + escapeLift * 14f;
            float exitDiam = Mathf.Max(2.8f, state.ExitRadius * 2f * WorldScale.MetersPerUnit);
            float exitPulse = 0.86f + 0.14f * Mathf.Sin(pulseClock * 3.8f);
            var exitRel = exitWorld - heroWorld;
            float exitDist3D = Mathf.Sqrt(exitRel.x * exitRel.x + exitRel.y * exitRel.y * 0.25f + exitRel.z * exitRel.z);
            float exitVis = inMansionVoid
                ? (state.Escaped ? 1f : (1f - SmoothEdge(effHorizon * 0.65f, effHorizon * 1.32f, exitDist3D)) * (1f - SmoothEdge(waveRadius - 2.4f, waveRadius + 0.5f, exitDist3D)))
                : 1f;
            bool unlocked = state.KeyCollected || state.Escaped;

            if (exitRingGo != null)
            {
                exitRingGo.transform.position = new Vector3(exitWorld.x, exitWorld.y + 0.055f, exitWorld.z);
                exitRingGo.transform.rotation = Quaternion.Euler(90f, pulseClock * (unlocked ? 7f : -3f), 0f);
                exitRingGo.transform.localScale = new Vector3(exitDiam * 1.12f, exitDiam * 1.12f, 1f);
                var ringCol = unlocked
                    ? new Color(0.62f, 0.90f, 1.00f, revealAlpha * 0.88f * exitPulse * exitVis)
                    : new Color(0.86f, 0.16f, 0.24f, revealAlpha * 0.72f * exitPulse * exitVis);
                ApplyColor(exitRingRenderer, ringCol);
            }
            if (exitRiftGoA != null && exitRiftGoB != null)
            {
                float h = state.Escaped ? 4.5f : (unlocked ? 3.85f : 2.55f);
                float w = state.Escaped ? 2.5f : (unlocked ? 2.15f : 1.48f);
                var riftPos = new Vector3(exitWorld.x, exitWorld.y + h * 0.49f, exitWorld.z);
                float yawA = pulseClock * (unlocked ? 14f : 5f);
                exitRiftGoA.transform.SetPositionAndRotation(riftPos, Quaternion.Euler(0f, yawA, 0f));
                exitRiftGoA.transform.localScale = new Vector3(w, h, 1f);
                exitRiftGoB.transform.SetPositionAndRotation(riftPos, Quaternion.Euler(0f, yawA + 62f, 0f));
                exitRiftGoB.transform.localScale = new Vector3(w * 0.88f, h * 0.94f, 1f);

                var riftColA = state.Escaped
                    ? new Color(1.0f, 0.98f, 1.0f, revealAlpha)
                    : (unlocked
                        ? new Color(0.82f, 0.96f, 1.00f, revealAlpha * 0.98f * exitPulse * exitVis)
                        : new Color(0.92f, 0.16f, 0.24f, revealAlpha * 0.78f * exitPulse * exitVis));
                var riftColB = state.Escaped
                    ? new Color(0.85f, 0.95f, 1.0f, revealAlpha * 0.85f)
                    : (unlocked
                        ? new Color(0.46f, 0.82f, 1.00f, revealAlpha * 0.76f * exitPulse * exitVis)
                        : new Color(0.68f, 0.10f, 0.18f, revealAlpha * 0.56f * exitPulse * exitVis));
                ApplyColor(exitRiftRendererA, riftColA);
                ApplyColor(exitRiftRendererB, riftColB);
            }
            if (exitSplintersGo != null && exitSplintersRenderer != null)
            {
                float sBob = 0.08f * Mathf.Sin(pulseClock * 2.1f);
                float sScale = state.Escaped ? 1.35f : (unlocked ? 1.08f : 0.76f);
                exitSplintersGo.transform.SetPositionAndRotation(
                    new Vector3(exitWorld.x, exitWorld.y + sBob, exitWorld.z),
                    Quaternion.Euler(0f, -pulseClock * (unlocked ? 24f : 9f), 0f));
                exitSplintersGo.transform.localScale = Vector3.one * sScale;
                var splCol = state.Escaped
                    ? new Color(1.00f, 0.98f, 1.00f, revealAlpha * 0.96f)
                    : (unlocked
                        ? new Color(0.80f, 0.95f, 1.00f, revealAlpha * 0.92f * exitPulse * exitVis)
                        : new Color(0.92f, 0.20f, 0.28f, revealAlpha * 0.72f * exitPulse * exitVis));
                ApplyColor(exitSplintersRenderer, splCol);
            }
            if (exitLight != null)
            {
                float lightVis = revealAlpha * exitVis;
                exitLight.enabled = lightVis > 0.03f;
                if (exitLight.enabled)
                {
                    exitLight.transform.position = new Vector3(exitWorld.x, exitWorld.y + 1.65f, exitWorld.z);
                    exitLight.color = unlocked ? new Color(0.56f, 0.88f, 1.00f) : new Color(0.88f, 0.12f, 0.22f);
                    exitLight.range = unlocked ? 7.2f : 4.5f;
                    exitLight.intensity = lightVis * (unlocked ? 3.5f : 1.7f) * exitPulse;
                }
            }
        }

        void HandleMirrorScare(Vector3 mirrorWorld)
        {
            fpBumpStagger = 0.85f;
            horrorAudio.PlayMirrorCrack(mirrorWorld);
            FollowCamera.Shake(0.55f, 0.12f);
            GameHud.TriggerScreenFlash(new Color(0.84f, 0.04f, 0.12f, 0.30f), new Color(0.06f, 0.01f, 0.03f, 0f), 0.28f);
            LocalIllusionOverlay.NotifyVoidWhisper("«...В зеркале был не я...»", new Color(1.00f, 0.36f, 0.44f, 1f), 3.0f);
        }

        public bool OnAbilityCue(UnitViews owner, Unit unit, in SimEvent ev, bool own)
        {
            bool isNextbotCue = ev.SecondaryId == TohnoShikiD.CueVoidNextbotSpot
                || ev.SecondaryId == TohnoShikiD.CueVoidNextbotCatch;
            if (!isNextbotCue
                && (ev.SecondaryId == TohnoShikiD.CueSchizoRouteEnter
                    || ev.SecondaryId < TohnoShikiD.CueVoidEnter || ev.SecondaryId > TohnoShikiD.CueVoidSequenceDoorUnlock))
                return false;
            if (!own || unit == null)
                return true;

            switch (ev.SecondaryId)
            {
                case TohnoShikiD.CueVoidEnter:
                    PlayLocal2D(SfxEnter, 0.92f, pitch: 0.84f);
                    FollowCamera.Shake(0.45f, 0.08f);
                    break;
                case TohnoShikiD.CueVoidEscape:
                    PlayLocal2D(SfxEscape, 0.75f, pitch: 1.12f);
                    FollowCamera.Shake(0.60f, 0.10f);
                    break;
                case TohnoShikiD.CueVoidFail:
                    PlayLocal2D(SfxFail, 0.78f, pitch: 0.82f);
                    FollowCamera.Shake(0.85f, 0.11f);
                    break;
                case TohnoShikiD.CueVoidPhantomHit:
                {
                    fpBumpStagger = 1.0f;
                    var hitWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    phantomView.OnPhantomHit(owner, unit, hitWorld, PlayLocal2D);
                    break;
                }
                case TohnoShikiD.CueVoidFakeDoorBump:
                    fpBumpStagger = 0.72f;
                    horrorAudio.PlayFakeDoorKnock();
                    propsView.OnFakeDoorBump(PlayLocal2D);
                    break;
                case TohnoShikiD.CueVoidShardPickup:
                {
                    var shardWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    int totalShards = TohnoShikiD.Of(unit)?.MemoryShardsCollected ?? 1;
                    horrorAudio.PlayShardMemoryChord(totalShards);
                    propsView.OnShardPickup(owner, unit, shardWorld, PlayLocal2D);
                    break;
                }
                case TohnoShikiD.CueVoidKeyPickup:
                {
                    var keyWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlayKeyPickupJingle();
                    propsView.OnKeyPickup(owner, unit, keyWorld, PlayLocal2D);
                    break;
                }
                case TohnoShikiD.CueVoidExitLocked:
                    horrorAudio.PlayFakeDoorKnock();
                    propsView.OnExitLocked(PlayLocal2D);
                    break;
                case TohnoShikiD.CueVoidStrashilkaAppear:
                    FollowCamera.Shake(0.35f, 0.07f);
                    break;
                case TohnoShikiD.CueVoidStrashilkaJumpscare:
                    strashilkaView.OnStrashilkaCue(ev.SecondaryId);
                    break;
                case TohnoShikiD.CueVoidDecoyShardHit:
                {
                    fpBumpStagger = 1.0f;
                    var decoyWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlayDecoyShardTrap();
                    propsView.OnDecoyShardHit(owner, unit, decoyWorld, PlayLocal2D);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Подделка! Это его смех... глаза жжёт...»", new Color(1.00f, 0.28f, 0.36f, 1f), 3.2f);
                    break;
                }
                case TohnoShikiD.CueVoidSanctuaryPickup:
                {
                    var sanctWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlaySanctuaryChime();
                    propsView.OnSanctuaryPickup(owner, unit, sanctWorld, PlayLocal2D);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Очки Аоко... шум в голове ненадолго отступил...»", new Color(0.84f, 0.94f, 1.00f, 1f), 3.2f, important: true);
                    break;
                }
                case TohnoShikiD.CueVoidDoorWarp:
                    horrorAudio.PlayDoorWarpWhoosh();
                    FollowCamera.Shake(0.38f, 0.07f);
                    GameHud.TriggerScreenFlash(new Color(0.10f, 0.04f, 0.22f, 0.88f), new Color(0.02f, 0.01f, 0.05f, 0f), 0.28f);
                    NotifyVoidDiscoveryOnce(4, "«...Дверь вывела не туда... коридоры связаны в чужом порядке...»", new Color(0.82f, 0.74f, 1.00f, 1f), 3.0f);
                    break;
                case TohnoShikiD.CueVoidSequenceDoorLocked:
                    fpBumpStagger = 0.62f;
                    horrorAudio.PlaySequenceDoorLocked();
                    FollowCamera.Shake(0.30f, 0.06f);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Заколочено... сначала нужно пройти через другую дверь...»", new Color(0.92f, 0.78f, 0.70f, 1f), 2.8f);
                    break;
                case TohnoShikiD.CueVoidSequenceDoorUnlock:
                {
                    var unlockedWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlaySequenceDoorUnlock(unlockedWorld);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Где-то в особняке рухнули доски — заколоченная дверь отворилась...»", new Color(0.96f, 0.84f, 0.54f, 1f), 3.2f, important: true);
                    break;
                }
                case TohnoShikiD.CueVoidDoorSlamTrap:
                {
                    var doorWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlayDoorSlamTrap(doorWorld);
                    FollowCamera.Shake(0.55f, 0.10f);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Дверь захлопнулась... кто-то дёргает ручку с той стороны...»", new Color(1.00f, 0.42f, 0.46f, 1f), 3.2f);
                    break;
                }
                case TohnoShikiD.CueVoidExitUnlockStart:
                    FollowCamera.Shake(0.16f, 0.03f);
                    break;
                case TohnoShikiD.CueVoidSquashHop:
                {
                    var sqWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    bool eyesOn = TohnoShikiCombo.IsActive(unit);
                    horrorAudio.PlaySquashHop(sqWorld, eyesOn);
                    float distM = Vector3.Distance(WorldScale.ToWorld(unit.Position), sqWorld);
                    if (distM < 11.0f)
                    {
                        float t = 1f - Mathf.Clamp01((distM - 1.5f) / 9.5f);
                        FollowCamera.Shake((eyesOn ? 0.42f : 0.16f) * t, 0.07f * t);
                    }
                    break;
                }
                case TohnoShikiD.CueVoidSquashHmm:
                {
                    var sqWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    bool eyesOn = TohnoShikiCombo.IsActive(unit);
                    horrorAudio.PlaySquashHmm(sqWorld, eyesOn);
                    break;
                }
                case TohnoShikiD.CueVoidSquashHit:
                {
                    fpBumpStagger = 1.0f;
                    var sqWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    horrorAudio.PlaySquashHit(sqWorld);
                    FollowCamera.Shake(1.15f, 0.20f);
                    GameHud.TriggerScreenFlash(new Color(0.76f, 0.10f, 0.14f, 0.44f), new Color(0.08f, 0.14f, 0.04f, 0f), 0.38f);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Оно догнало... тяжёлая тень прыгнула из темноты...»", new Color(1.00f, 0.28f, 0.34f, 1f), 3.2f);
                    break;
                }
                case TohnoShikiD.CueVoidSquashSlam:
                {
                    var sqWorld = ev.Position.LengthSquared() > 1e-4f
                        ? WorldScale.ToWorld(ev.Position)
                        : WorldScale.ToWorld(unit.Position);
                    bool eyesOn = TohnoShikiCombo.IsActive(unit);
                    horrorAudio.PlaySquashSlam(sqWorld, eyesOn);
                    float distM = Vector3.Distance(WorldScale.ToWorld(unit.Position), sqWorld);
                    if (distM < 13.0f)
                    {
                        float t = 1f - Mathf.Clamp01((distM - 1.5f) / 11.5f);
                        FollowCamera.Shake((eyesOn ? 0.92f : 0.62f) * t, 0.14f * t);
                    }
                    break;
                }
                case TohnoShikiD.CueVoidNextbotSpot:
                    FollowCamera.Shake(0.32f, 0.08f);
                    NotifyVoidDiscoveryOnce(5, "«...Что-то несётся по коридору... этот вой всё ближе...»", new Color(0.96f, 0.34f, 0.40f, 1f), 3.2f);
                    break;
                case TohnoShikiD.CueVoidNextbotCatch:
                    fpBumpStagger = 1.0f;
                    nextbotView.OnNextbotCue(ev.SecondaryId);
                    LocalIllusionOverlay.NotifyVoidWhisper("«...Оно догнало... этот взгляд выжег глаза...»", new Color(1.00f, 0.24f, 0.32f, 1f), 3.2f);
                    break;
            }
            return true;
        }

        void EnsureVisuals()
        {
            if (rootGo != null) return;
            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedHaloMat == null) return;

            rootGo = new GameObject("TohnoVoidEventRoot") { hideFlags = HideFlags.DontSave };

            groundHaloGo = CreateQuadObject("VoidGroundHalo", rootGo.transform, sharedHaloMat, out groundHaloRenderer);
            groundHaloGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            groundHaloGo.transform.localScale = new Vector3(5.4f, 5.4f, 1f);

            exitRootGo = new GameObject("VoidExitRiftRoot") { hideFlags = HideFlags.DontSave };
            exitRootGo.transform.SetParent(rootGo.transform, false);
            exitRootGo.SetActive(false);

            exitRingGo = CreateQuadObject("VoidExitRing", exitRootGo.transform, sharedRingMat, out exitRingRenderer);
            exitRingGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            exitRiftGoA = CreateQuadObject("VoidExitRiftA", exitRootGo.transform, sharedRiftMat, out exitRiftRendererA);
            exitRiftGoB = CreateQuadObject("VoidExitRiftB", exitRootGo.transform, sharedRiftMat, out exitRiftRendererB);

            if (sharedExitSplintersMesh != null && sharedExitSplintersMat != null)
            {
                exitSplintersGo = new GameObject("VoidExitSplinters") { hideFlags = HideFlags.DontSave };
                exitSplintersGo.transform.SetParent(exitRootGo.transform, false);
                exitSplintersGo.AddComponent<MeshFilter>().sharedMesh = sharedExitSplintersMesh;
                exitSplintersRenderer = exitSplintersGo.AddComponent<MeshRenderer>();
                exitSplintersRenderer.sharedMaterial = sharedExitSplintersMat;
                exitSplintersRenderer.shadowCastingMode = ShadowCastingMode.Off;
                exitSplintersRenderer.receiveShadows = false;
            }

            var exitLightGo = new GameObject("VoidExitLight") { hideFlags = HideFlags.DontSave };
            exitLightGo.transform.SetParent(exitRootGo.transform, false);
            exitLight = exitLightGo.AddComponent<Light>();
            exitLight.type = LightType.Point;
            exitLight.shadows = LightShadows.None;
            exitLight.enabled = false;
        }

        static GameObject CreateQuadObject(string name, Transform parent, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedQuadMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void ApplyColor(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.Clear();
            propBlock.SetColor(ColorId, c);
            propBlock.SetColor(BaseColorId, c);
            mr.SetPropertyBlock(propBlock);
        }

        void PlayLocal2D(string clipPath, float volumeScale, float pitch)
        {
            if (audioHost == null)
            {
                audioHost = new GameObject("TohnoVoidAudio") { hideFlags = HideFlags.DontSave };
                audioSource = audioHost.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.bypassListenerEffects = true;
                audioSource.priority = 24;
            }
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null || audioSource == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void ReleaseMuffleIfOwned(float udt, bool immediate)
        {
            if (!ownsMuffle) return;
            if (immediate)
            {
                ViewClock.SetMentalMuffle(0f, -1f);
                ownsMuffle = false;
                return;
            }
            ViewClock.SetMentalMuffle(0f, udt);
            if (ViewClock.EnvironmentMuffle <= 0.002f)
                ownsMuffle = false;
        }

        void ClearVeilIfOwned()
        {
            if (!ownsVeil) return;
            HoverOutlineRenderFeature.ClearVoidMansionVeil();
            ownsVeil = false;
        }

        void HideVisuals()
        {
            ClearVeilIfOwned();
            abandonedAtmosphere.Hide();
            dressingsView.Hide();
            propsView.HideAll();
            phantomView.HideAll();
            squashView.Hide();
            nextbotView.Hide();
            LocalIllusionOverlay.SetVoidPhantomProximity(0f);
            TohnoMysticEyesOverlay.SetVoidThreatIntensity(0f);
            strashilkaView.Hide();
            viewmodelView.Hide();
            horrorAudio.StopAll();
            if (audioSource != null) audioSource.Stop();
            revealAlpha = 0f;
            waveElapsed = 0f;
            waveRadius = 0f;
            wavePulse = 0f;
            escapeLift = 0f;
            waveActive = false;
            wasRevealTrail = false;
            fpHasState = false;
            fpWalkBobAmp = 0f;
            fpWalkBobPhase = 0f;
            fpPrevBobSin = 0f;
            fpStrafeRoll = 0f;
            fpBumpStagger = 0f;
            fpCrouchOffset = 0f;
            fpSprintFov = 0f;
            lastWarpSeq = 0;
            shownDiscoveryWhisperMask = 0;
            if (exitLight != null) exitLight.enabled = false;
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            ReleaseMuffleIfOwned(0f, immediate: true);
            ClearVeilIfOwned();
            abandonedAtmosphere.Reset(destroyImmediate);
            dressingsView.Reset(destroyImmediate);
            propsView.Reset(destroyImmediate);
            phantomView.Reset(destroyImmediate);
            squashView.Reset(destroyImmediate);
            nextbotView.Reset(destroyImmediate);
            strashilkaView.Reset(destroyImmediate);
            viewmodelView.Reset(destroyImmediate);
            horrorAudio.Reset(destroyImmediate);
            shownDiscoveryWhisperMask = 0;
            revealAlpha = 0f;
            pulseClock = 0f;
            waveElapsed = 0f;
            waveRadius = 0f;
            wavePulse = 0f;
            escapeLift = 0f;
            waveActive = false;
            wasRevealTrail = false;
            fpHasState = false;
            fpWalkBobAmp = 0f;
            fpWalkBobPhase = 0f;
            fpPrevBobSin = 0f;
            fpStrafeRoll = 0f;
            fpBumpStagger = 0f;
            fpCrouchOffset = 0f;
            fpSprintFov = 0f;
            lastWarpSeq = 0;
            LocalIllusionOverlay.SetVoidPhantomProximity(0f);
            TohnoMysticEyesOverlay.SetVoidThreatIntensity(0f);
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                groundHaloGo = null;
                groundHaloRenderer = null;
                exitRootGo = null;
                exitRingGo = null;
                exitRingRenderer = null;
                exitRiftGoA = null;
                exitRiftRendererA = null;
                exitRiftGoB = null;
                exitRiftRendererB = null;
                exitSplintersGo = null;
                exitSplintersRenderer = null;
                exitLight = null;
                ViewRuntimeUtils.DestroySafe(ref audioHost);
                audioSource = null;
            }
            else
            {
                HideVisuals();
            }
        }

        static void EnsureSharedAssets()
        {
            if (sharedQuadMesh != null && sharedHaloMat != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            sharedQuadMesh = BuildUnitQuadMesh();
            sharedExitSplintersMesh = BuildExitSplintersMesh();
            sharedHaloTex = BuildRadialGlowTexture(softPower: 2.2f);
            sharedRingTex = BuildRingTexture();
            sharedRiftTex = BuildRiftTexture();

            var shader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            if (shader != null)
            {
                sharedHaloMat = MakeMat(shader, sharedHaloTex);
                sharedRingMat = MakeMat(shader, sharedRingTex);
                sharedRiftMat = MakeMat(shader, sharedRiftTex);
            }
            var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            if (unlit != null)
                sharedExitSplintersMat = MakeAlphaFacetMat(unlit, "TohnoVoidExitSplintersMat", 3024);
        }

        static Material MakeAlphaFacetMat(Shader shader, string name, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = queue;
            return m;
        }

        // Eight orbiting 3D faceted shattered-mirror glass splinters suspended around the Tsukihime dimensional Exit Rift.
        static Mesh BuildExitSplintersMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>(240);
            var norms = new System.Collections.Generic.List<Vector3>(240);
            var cols = new System.Collections.Generic.List<Color>(240);
            var tris = new System.Collections.Generic.List<int>(240);
            var keyDir = new Vector3(-0.35f, 0.78f, -0.52f).normalized;

            (float r, float angDeg, float y, float rx, float ry, float rz, float tiltX, float tiltZ)[] specs =
            {
                (0.68f,  15f, 0.78f, 0.085f, 0.34f, 0.024f,  14f,  18f),
                (0.96f,  68f, 1.56f, 0.110f, 0.44f, 0.028f, -18f, -12f),
                (0.74f, 122f, 2.38f, 0.075f, 0.29f, 0.022f,  22f, -20f),
                (1.12f, 168f, 1.18f, 0.095f, 0.38f, 0.026f, -12f,  24f),
                (0.64f, 214f, 2.96f, 0.068f, 0.26f, 0.020f,  16f,  14f),
                (1.04f, 262f, 1.92f, 0.105f, 0.42f, 0.028f, -20f, -16f),
                (0.82f, 308f, 0.52f, 0.078f, 0.28f, 0.022f,  12f, -22f),
                (0.88f, 344f, 2.66f, 0.088f, 0.35f, 0.024f, -15f,  16f),
            };
            int[] idx = { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 };

            for (int s = 0; s < specs.Length; s++)
            {
                var sp = specs[s];
                float rad = sp.angDeg * Mathf.Deg2Rad;
                var center = new Vector3(Mathf.Cos(rad) * sp.r, sp.y, Mathf.Sin(rad) * sp.r);
                var rot = Quaternion.Euler(sp.tiltX, -sp.angDeg + 35f, sp.tiltZ);
                var pts = new[]
                {
                    center + rot * new Vector3(0f, sp.ry, 0f),
                    center + rot * new Vector3(0f, -sp.ry * 0.82f, 0f),
                    center + rot * new Vector3(sp.rx, sp.ry * 0.14f, 0f),
                    center + rot * new Vector3(0f, 0f, sp.rz),
                    center + rot * new Vector3(-sp.rx * 0.85f, -sp.ry * 0.08f, 0f),
                    center + rot * new Vector3(0f, 0f, -sp.rz),
                };
                for (int f = 0; f < idx.Length; f += 3)
                {
                    var a = pts[idx[f]];
                    var b = pts[idx[f + 1]];
                    var d = pts[idx[f + 2]];
                    var n = Vector3.Cross(b - a, d - a).normalized;
                    float lit = 0.5f + 0.5f * Vector3.Dot(n, keyDir);
                    Color fc = Color.Lerp(new Color(0.20f, 0.30f, 0.52f, 0.86f), new Color(1.00f, 1.00f, 1.00f, 0.96f), Mathf.Pow(lit, 0.85f));
                    int v = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(d);
                    norms.Add(n); norms.Add(n); norms.Add(n);
                    cols.Add(fc); cols.Add(fc); cols.Add(fc);
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                }
            }

            var m = new Mesh { name = "TohnoVoidExitSplintersMesh", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static Material MakeMat(Shader shader, Texture2D tex)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.mainTexture = tex;
            m.renderQueue = 3020;
            return m;
        }

        static Mesh BuildUnitQuadMesh()
        {
            var mesh = new Mesh { name = "TohnoVoidQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static Texture2D BuildRadialGlowTexture(float softPower)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Pow(r, softPower));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Shattered-mirror floor fracture mandala: radiating jagged floor cracks + broken dimensional arcs.
        static Texture2D BuildRingTexture()
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            float[] rayAngles = { 0.14f, 0.88f, 1.56f, 2.24f, 2.98f, 3.68f, 4.44f, 5.18f, 5.82f };
            float[] rayLens =   { 0.90f, 0.78f, 0.92f, 0.74f, 0.88f, 0.82f, 0.94f, 0.76f, 0.85f };

            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edgeClip = 1f - SmoothEdge(0.88f, 0.99f, r);
                    if (edgeClip <= 0.002f)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    float ang = Mathf.Atan2(dy, dx);
                    // Broken jagged dimensional arcs (not thick solid sci-fi circles).
                    float arcGapOuter = SmoothEdge(-0.18f, 0.24f, Mathf.Sin(ang * 3f + 0.7f) + 0.45f * Mathf.Cos(ang * 5f));
                    float arcGapInner = SmoothEdge(-0.22f, 0.22f, Mathf.Cos(ang * 4f - 0.9f) + 0.35f * Mathf.Sin(ang * 7f));
                    float rWarp = 0.022f * Mathf.Sin(ang * 7f + 0.4f) + 0.010f * Mathf.Cos(ang * 13f);
                    float outerArc = (1f - SmoothEdge(0.006f, 0.028f, Mathf.Abs((r + rWarp) - 0.78f))) * arcGapOuter * 0.85f;
                    float innerArc = (1f - SmoothEdge(0.005f, 0.022f, Mathf.Abs((r - rWarp * 0.7f) - 0.48f))) * arcGapInner * 0.72f;

                    // 9 organic jagged floor-shatter cracks radiating from the tear's base.
                    float crack = 0f;
                    float crackCore = 0f;
                    for (int i = 0; i < rayAngles.Length; i++)
                    {
                        float a = rayAngles[i];
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float along = dx * ca + dy * sa;
                        if (along < 0.02f || along > rayLens[i]) continue;
                        float perp = -dx * sa + dy * ca;
                        float kink = 0.032f * Mathf.Sin(along * 15f + i * 2.3f) + 0.015f * Mathf.Cos(along * 34f + i);
                        float d = Mathf.Abs(perp + kink);
                        float taper = 1f - SmoothEdge(rayLens[i] * 0.55f, rayLens[i], along);
                        float w = Mathf.Lerp(0.024f, 0.008f, along / rayLens[i]);
                        crack = Mathf.Max(crack, (1f - SmoothEdge(w * 0.25f, w, d)) * taper);
                        crackCore = Mathf.Max(crackCore, (1f - SmoothEdge(0f, w * 0.38f, d)) * taper);
                    }

                    // Soft luminous moonlit base bloom beneath the vertical spatial tear.
                    float coreBloom = Mathf.Pow(Mathf.Clamp01(1f - r / 0.62f), 2.5f) * 0.55f;
                    float aOut = Mathf.Clamp01((Mathf.Max(crack * 0.95f, Mathf.Max(outerArc, innerArc)) + coreBloom) * edgeClip);
                    float hot = Mathf.Clamp01(crackCore * 0.85f + Mathf.Pow(Mathf.Clamp01(1f - r / 0.24f), 2.0f) * 0.65f);
                    px[y * s + x] = new Color(1f, Mathf.Lerp(0.86f, 1f, hot), Mathf.Lerp(0.92f, 1f, hot), aOut);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Tsukihime jagged vertical dimensional spatial fracture tear with blazing core & branching glass-crack tendrils.
        static Texture2D BuildRiftTexture()
        {
            const int w = 128, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            (float y0, float dirX, float dirY, float len)[] branches =
            {
                (0.24f,  0.88f,  0.48f, 0.44f),
                (0.36f, -0.92f,  0.39f, 0.50f),
                (0.52f,  0.85f, -0.52f, 0.48f),
                (0.64f, -0.84f,  0.54f, 0.46f),
                (0.76f,  0.90f,  0.43f, 0.38f),
            };

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 bottom .. 1 top
                float vertFade = SmoothEdge(0.02f, 0.14f, v) * (1f - SmoothEdge(0.82f, 0.99f, v));
                // Asymmetric jagged spatial tear centerline.
                float seamCenter = 0.052f * Mathf.Sin(v * 14.5f + 0.4f)
                    + 0.028f * Mathf.Cos(v * 31.0f - 0.8f)
                    + 0.015f * Mathf.Sin(v * 57.0f + 1.2f);
                float envelope = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.72f);
                float slitW = Mathf.Lerp(0.012f, 0.088f, envelope);

                for (int x = 0; x < w; x++)
                {
                    float uSigned = (x + 0.5f) / w * 2f - 1f;
                    float sideClip = 1f - SmoothEdge(0.82f, 0.99f, Mathf.Abs(uSigned));
                    if (vertFade * sideClip <= 0.002f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float dSeam = Mathf.Abs(uSigned - seamCenter);
                    // Razor-bright inner dimensional slit + crisp fracture rim + soft outer misty halo.
                    float razorCore = 1f - SmoothEdge(0.0f, slitW * 0.58f, dSeam);
                    float fractureEdge = (1f - SmoothEdge(slitW * 0.45f, slitW * 1.45f, dSeam)) * 0.88f;
                    float outerMist = (1f - SmoothEdge(0.0f, slitW * 5.2f + 0.14f, dSeam)) * 0.34f * envelope;

                    // Hair-thin jagged glass-shatter tendrils shooting obliquely off the vertical spatial tear.
                    float branchMask = 0f;
                    for (int b = 0; b < branches.Length; b++)
                    {
                        var br = branches[b];
                        float bx = uSigned - seamCenter;
                        float by = (v - br.y0) * 2.0f;
                        float along = bx * br.dirX + by * br.dirY;
                        if (along < 0f || along > br.len) continue;
                        float perp = -bx * br.dirY + by * br.dirX;
                        float kink = 0.022f * Mathf.Sin(along * 24f + b * 2.7f);
                        float dB = Mathf.Abs(perp + kink);
                        float taper = 1f - SmoothEdge(br.len * 0.45f, br.len, along);
                        float bw = Mathf.Lerp(0.028f, 0.008f, along / br.len);
                        branchMask = Mathf.Max(branchMask, (1f - SmoothEdge(bw * 0.25f, bw, dB)) * taper);
                    }

                    float a = Mathf.Clamp01((Mathf.Max(razorCore, Mathf.Max(fractureEdge, branchMask * 0.86f)) + outerMist) * vertFade * sideClip);
                    float hot = Mathf.Clamp01(razorCore * 1.1f + branchMask * 0.55f);
                    // Slightly deeper chromatic rim around the white-hot dimensional slit.
                    px[y * w + x] = new Color(Mathf.Lerp(0.76f, 1.0f, hot), Mathf.Lerp(0.84f, 1.0f, hot), 1.0f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static void DisposeSharedAssets()
        {
            TohnoVoidAbandonedAtmosphere.DisposeSharedAssets();
            TohnoVoidDressingsView.DisposeSharedAssets();
            TohnoVoidPropsView.DisposeSharedAssets();
            TohnoVoidPhantomView.DisposeSharedAssets();
            TohnoVoidViewmodelView.DisposeSharedAssets();
            TohnoVoidStrashilkaView.DisposeSharedAssets();
            TohnoVoidSquashView.DisposeSharedAssets();
            TohnoVoidNextbotView.DisposeSharedAssets();
            TohnoVoidAudioView.DisposeSharedClips();
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedExitSplintersMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedHaloTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRingTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRiftTex);
            ViewRuntimeUtils.DestroySafe(ref sharedHaloMat);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref sharedRiftMat);
            ViewRuntimeUtils.DestroySafe(ref sharedExitSplintersMat);
        }
    }
}
