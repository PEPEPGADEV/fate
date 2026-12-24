using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders the sinister 2D chasing apparition (Nextbot) inside Tohno Shiki's abandoned Void Mansion:
    /// <list type="bullet">
    /// <item><b>Sinister Analog-Horror 2D Billboard</b> (<c>void_nextbot_face.png</c> + <c>Fbt/TohnoVoidNextbot</c>):
    /// gaunt high-contrast face cutout framed by writhing abyssal ink smoke, always staring directly at the camera
    /// with piercing white sclera emerging first out of Glasses-ON darkness, VHS chromatic RGB split, horizontal
    /// tape-tear glitches, choppy predatory glide tilt, trailing crimson-ash 2D afterimages during Chase, grounded
    /// obsidian floor shadow smear, and a tight flickering hallway point light.</item>
    /// <item><b>Spatialized Haunted Choir Audio</b> (<c>TohnoShiki/VoidNextbotLoop</c>): 3D looping horror-adapted
    /// choral wail radiating from the Nextbot's live corridor position with dynamic <see cref="AudioLowPassFilter"/>
    /// wall/distance muffling (hollow distant echo through rooms, opening sharply into an overwhelming roar once it
    /// enters line-of-sight Chase) and a 2D shriek-slam sting (<c>TohnoShiki/VoidNextbotScare</c>) on Catch.</item>
    /// <item><b>First-Person Jumpscare Slam</b>: violently lunges across the camera lens for 0.72 s with inverted
    /// crimson strobe flashes, glass shatter, and heavy camera shake.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidNextbotView
    {
        const string FaceTextureResourcePath = "TohnoVoid/void_nextbot_face";
        const string ShaderResourcePath = "TohnoVoidNextbot";
        const string ShaderName = "Fbt/TohnoVoidNextbot";
        const string SfxNextbotLoop = "TohnoShiki/VoidNextbotLoop";
        const string SfxNextbotScare = "TohnoShiki/VoidNextbotScare";

        const float BillboardWidthMeters = 2.04f;
        const float BillboardHeightMeters = 2.04f;
        const float BillboardCenterHeightMeters = 1.24f;
        const float SameFloorToleranceMeters = 1.85f;
        const float ProximityFarMeters = 14.0f;
        const float ProximityNearMeters = 2.0f;
        const float AudioMaxDistanceMeters = 30.0f;
        const float AudioMinDistanceMeters = 2.5f;
        const int MaxAfterimages = 3;
        const float AfterimageSpawnInterval = 0.14f;
        const float AfterimageLifetime = 0.36f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int GlitchId = Shader.PropertyToID("_Glitch");
        static readonly int ZTestModeId = Shader.PropertyToID("_ZTestMode");

        static readonly Color LightStalkColor = new Color(0.56f, 0.62f, 0.74f);
        static readonly Color LightChaseColor = new Color(0.92f, 0.12f, 0.14f);

        static Texture2D sharedFaceTex;
        static Texture2D sharedInkBackdropTex;
        static Mesh sharedQuadMesh;
        static Material sharedBillboardMat;
        static Material sharedScareMat;
        static Material sharedBackdropMat;
        static Material sharedShadowMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        struct AfterimageSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Scale;
            public float Remaining;
            public float Duration;
        }

        readonly AfterimageSlot[] afterimages = new AfterimageSlot[MaxAfterimages];

        GameObject rootGo;
        Transform billboardPivot;
        MeshRenderer faceMr;
        MeshRenderer backdropMr;
        MeshRenderer shadowMr;
        Light auraLight;
        AudioSource voice3DSrc;
        AudioLowPassFilter voiceLowPass;
        AudioSource scare2DSrc;

        MaterialPropertyBlock faceMpb;
        MaterialPropertyBlock backdropMpb;
        MaterialPropertyBlock shadowMpb;
        MaterialPropertyBlock afterimageMpb;

        Vector3 smoothedPos;
        bool hasSmoothedPos;
        float chaseBlend;
        float afterimageTimer;
        int afterimageCursor;
        VoidNextbotStage lastStage = VoidNextbotStage.Stalking;
        bool wasActive;
        bool jumpscareJuiceFired;
        bool paused;

        public float NearestNextbotProximity01 { get; private set; }
        public bool IsNextbotChasing { get; private set; }
        public bool IsNextbotJumpscare { get; private set; }

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            if (voice3DSrc != null)
            {
                if (isPaused && voice3DSrc.isPlaying) voice3DSrc.Pause();
                else if (!isPaused && wasActive && lastStage != VoidNextbotStage.Jumpscare) voice3DSrc.UnPause();
            }
            if (scare2DSrc != null)
            {
                if (isPaused && scare2DSrc.isPlaying) scare2DSrc.Pause();
                else if (!isPaused) scare2DSrc.UnPause();
            }
        }

        public void Step(
            Transform parent,
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float activeHorizonMeters,
            float waveRadius,
            float escapeLift,
            float pulseClock,
            float udt)
        {
            StepAfterimages(udt, pulseClock);

            if (!state.Active || !state.NextbotActive)
            {
                NearestNextbotProximity01 = 0f;
                IsNextbotChasing = false;
                IsNextbotJumpscare = false;
                if (wasActive)
                {
                    wasActive = false;
                    HideVisualAndAudio();
                }
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (parent != null && rootGo.transform.parent != parent)
                rootGo.transform.SetParent(parent, false);
            if (!rootGo.activeSelf)
                rootGo.SetActive(true);

            var stage = state.NextbotStage;
            bool enteringActive = !wasActive;
            wasActive = true;

            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);
            var cam = Camera.main ?? HudChrome.MainCamera;

            // 1. First-Person Jumpscare Slam!
            if (stage == VoidNextbotStage.Jumpscare)
            {
                IsNextbotChasing = true;
                IsNextbotJumpscare = true;
                NearestNextbotProximity01 = 1f;
                chaseBlend = 1f;

                if (voice3DSrc != null && voice3DSrc.isPlaying)
                    voice3DSrc.Stop();
                if (shadowMr != null && shadowMr.gameObject.activeSelf)
                    shadowMr.gameObject.SetActive(false);

                if (lastStage != VoidNextbotStage.Jumpscare || enteringActive)
                    TriggerJumpscareJuice(sfxVol);

                if (faceMr != null)
                {
                    if (sharedScareMat != null && faceMr.sharedMaterial != sharedScareMat)
                        faceMr.sharedMaterial = sharedScareMat;
                    if (!faceMr.gameObject.activeSelf) faceMr.gameObject.SetActive(true);
                }

                float t = Mathf.Clamp01(state.NextbotJumpscareElapsed / Mathf.Max(0.1f, TohnoVoidTrial.NextbotJumpscareDuration));
                float lunge = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.22f), 3f);

                if (cam != null && billboardPivot != null)
                {
                    var camTr = cam.transform;
                    float dist = Mathf.Lerp(1.32f, 0.68f, lunge);
                    float jx = Mathf.Sin(pulseClock * 84f) * 0.042f * (1f - t * 0.30f);
                    float jy = Mathf.Cos(pulseClock * 71f) * 0.036f * (1f - t * 0.30f);
                    float roll = Mathf.Sin(pulseClock * 62f) * 8.5f;
                    // Billboard is 2.04 m; at 0.68 m (FOV 74 deg -> 1.02 m view height), 0.58..0.78 frames the full screaming face dead-center!
                    float loomScale = Mathf.Lerp(0.56f, 0.78f, lunge) * (1f + 0.06f * Mathf.Sin(pulseClock * 52f));

                    Vector3 facePos = camTr.position + camTr.forward * dist + camTr.right * jx + camTr.up * (jy - 0.03f);
                    Quaternion faceRot = Quaternion.LookRotation(-camTr.forward, camTr.up) * Quaternion.Euler(0f, 0f, roll);
                    billboardPivot.SetPositionAndRotation(facePos, faceRot);
                    billboardPivot.localScale = new Vector3(loomScale, loomScale, 1f);

                    if (backdropMr != null)
                    {
                        if (!backdropMr.gameObject.activeSelf) backdropMr.gameObject.SetActive(true);
                        backdropMr.transform.localPosition = new Vector3(0f, 0f, -0.04f);
                        backdropMr.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
                        ApplySimpleColor(ref backdropMpb, backdropMr, new Color(0.015f, 0.00f, 0.005f, 0.88f));
                    }

                    if (auraLight != null)
                    {
                        bool strobe = Mathf.Sin(pulseClock * 62f) >= -0.15f;
                        auraLight.enabled = true;
                        auraLight.transform.position = camTr.position + camTr.forward * 0.24f;
                        auraLight.range = 4.6f;
                        auraLight.intensity = strobe ? 18f : 7f;
                        auraLight.color = strobe ? new Color(1.0f, 0.16f, 0.18f) : new Color(0.92f, 0.95f, 1.0f);
                    }
                }

                ApplyFaceShaderParams(
                    faceMr,
                    ref faceMpb,
                    visibility: 1f,
                    eyesReveal: 1f,
                    dread: 1f,
                    time: pulseClock,
                    chromatic: 1.0f,
                    tear: 1.0f,
                    afterimage: 0f,
                    scareStrobe: 1.0f,
                    tint: Color.white);

                lastStage = stage;
                return;
            }

            IsNextbotJumpscare = false;
            jumpscareJuiceFired = false;

            if (faceMr != null && sharedBillboardMat != null && faceMr.sharedMaterial != sharedBillboardMat)
                faceMr.sharedMaterial = sharedBillboardMat;

            // 2. Smooth 3D world position (instant snap on spawn/relocation > 4 m).
            float wx = state.NextbotPosition.X * WorldScale.MetersPerUnit;
            float wz = state.NextbotPosition.Y * WorldScale.MetersPerUnit;
            float wy = state.NextbotElevationY > 1f
                ? state.NextbotElevationY * WorldScale.MetersPerUnit
                : WorldScale.GroundY(wx, wz);
            var rawGroundPos = new Vector3(wx, wy, wz);

            bool relocated = !hasSmoothedPos || enteringActive || (rawGroundPos - smoothedPos).sqrMagnitude > 16f;
            if (relocated || udt <= 0f)
            {
                smoothedPos = rawGroundPos;
                hasSmoothedPos = true;
            }
            else
            {
                float lerpK = 1f - Mathf.Exp(-22f * udt);
                smoothedPos = Vector3.Lerp(smoothedPos, rawGroundPos, lerpK);
            }

            Vector3 rel = smoothedPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            float realDist = rel.magnitude;
            bool sameFloor = Mathf.Abs(rel.y) < SameFloorToleranceMeters;
            bool chasing = stage == VoidNextbotStage.Chasing;
            IsNextbotChasing = chasing && sameFloor && dist3D < 15.0f;

            float targetChase = chasing ? 1f : 0f;
            chaseBlend = udt > 0f ? Mathf.MoveTowards(chaseBlend, targetChase, udt * (chasing ? 3.8f : 1.4f)) : targetChase;

            float prox = sameFloor
                ? 1f - ViewRuntimeUtils.SmoothRange01(ProximityNearMeters, ProximityFarMeters, dist3D)
                : (1f - ViewRuntimeUtils.SmoothRange01(4.0f, 12.0f, realDist)) * 0.35f;
            if (IsNextbotChasing) prox = Mathf.Max(prox, 0.58f);
            NearestNextbotProximity01 = Mathf.Clamp01(prox);

            // 3. Continuous 3D Spatialized Horror Choir Audio (audible down corridors up to 30 m!).
            UpdateNextbotAudio(smoothedPos, realDist, sameFloor, chasing, revealAlpha, sfxVol, pulseClock, udt);

            // 4. Visibility gating (Glasses-ON tight gloom emergence + Mystic Eyes horizon/wave reveal).
            float effHorizon = activeHorizonMeters + escapeLift * 14f;
            float waveClip = 1f - ViewRuntimeUtils.SmoothRange01(waveRadius - 1.8f, waveRadius + 0.5f, dist3D);
            float horFade = 1f - ViewRuntimeUtils.SmoothRange01(effHorizon * 0.48f, effHorizon * 1.18f, dist3D);
            float eyesVis = revealAlpha * waveClip * horFade;

            float glassesRange = baseHorizonMeters + (chasing ? 3.4f : 2.0f);
            float glassesVis = glassesRange > 0.1f
                ? (1f - ViewRuntimeUtils.SmoothRange01(glassesRange * 0.26f, glassesRange, dist3D)) * (chasing ? 0.92f : 0.78f)
                : 0f;

            float visAlpha = Mathf.Clamp01(Mathf.Max(eyesVis, glassesVis));
            if (visAlpha <= 0.015f)
            {
                HideVisualMeshesOnly();
                lastStage = stage;
                return;
            }

            // 5. Cylindrical Y-axis billboard with uncanny choppy Nextbot glide, predatory tilt spasms & lunge jitter!
            Vector3 camPos = cam != null ? cam.transform.position : (heroWorld + Vector3.up * 1.64f);
            Vector3 toCam = camPos - smoothedPos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.forward;
            else toCam.Normalize();

            // Notice: our unit quad faces -Z (front normal facing camera when LookRotation(-toCam, up) or +toCam with Cull Off).
            // With Quad vertices (-0.5..0.5) and UV (0..1 left-to-right), LookRotation(-toCam, Vector3.up) maps +X to camera-right
            // so the face is NEVER mirrored horizontally!
            Quaternion baseBillboardRot = Quaternion.LookRotation(-toCam, Vector3.up);

            float close01 = 1f - ViewRuntimeUtils.SmoothRange01(1.6f, 10.5f, dist3D);
            float dread = Mathf.Clamp01(Mathf.Max(chaseBlend * 0.85f, close01 * 0.90f));

            // Quantized uncanny stop-motion head tilt & frantic sprint bob.
            int snapBucket = Mathf.FloorToInt(pulseClock * Mathf.Lerp(2.8f, 9.5f, chaseBlend));
            float randTilt = (Hash01(snapBucket * 37 + 13) * 2f - 1f) * Mathf.Lerp(4.2f, 9.8f, dread);
            float bobRate = Mathf.Lerp(5.8f, 16.5f, chaseBlend);
            float bobY = Mathf.Sin(pulseClock * bobRate) * Mathf.Lerp(0.032f, 0.088f, chaseBlend);
            float swayX = Mathf.Cos(pulseClock * (bobRate * 0.5f)) * Mathf.Lerp(0.025f, 0.075f, chaseBlend);
            float jitterLat = (Hash01(snapBucket * 73 + 29) * 2f - 1f) * 0.052f * dread;

            Vector3 camRight = Vector3.Cross(Vector3.up, toCam);
            if (camRight.sqrMagnitude > 1e-4f) camRight.Normalize();
            else camRight = Vector3.right;

            // Brief 1-frame horror dark-flicker blink when surging close!
            int blinkSlot = Mathf.FloorToInt(pulseClock * 26f);
            bool blinkGlitch = dread > 0.55f && Hash01(blinkSlot * 149 + 7) < Mathf.Lerp(0.03f, 0.09f, (dread - 0.55f) / 0.45f);

            float loomScaleWorld = 1f + 0.08f * chaseBlend + 0.07f * close01;
            Vector3 pivotPos = new Vector3(
                smoothedPos.x,
                smoothedPos.y + BillboardCenterHeightMeters + bobY,
                smoothedPos.z) + camRight * (swayX + jitterLat);
            Quaternion finalRot = baseBillboardRot * Quaternion.Euler(0f, 0f, randTilt);

            if (billboardPivot != null)
            {
                billboardPivot.SetPositionAndRotation(pivotPos, finalRot);
                billboardPivot.localScale = new Vector3(loomScaleWorld, loomScaleWorld, 1f);
            }

            if (faceMr != null)
            {
                bool showFace = !blinkGlitch;
                if (faceMr.gameObject.activeSelf != showFace)
                    faceMr.gameObject.SetActive(showFace);
                if (showFace)
                {
                    float eyesRevealParam = Mathf.Clamp01(revealAlpha * 0.85f + close01 * 0.45f);
                    float chrom = Mathf.Clamp01(0.14f + chaseBlend * 0.58f + close01 * 0.42f);
                    float tear = Mathf.Clamp01(0.08f + chaseBlend * 0.55f + close01 * 0.45f);
                    ApplyFaceShaderParams(
                        faceMr,
                        ref faceMpb,
                        visibility: visAlpha,
                        eyesReveal: eyesRevealParam,
                        dread: dread,
                        time: pulseClock,
                        chromatic: chrom,
                        tear: tear,
                        afterimage: 0f,
                        scareStrobe: 0f,
                        tint: Color.white);
                }
            }

            // Abyssal ink halo sitting directly behind the 2D cutout so it carves pitch blackness out of any lit hallway.
            if (backdropMr != null)
            {
                if (!backdropMr.gameObject.activeSelf) backdropMr.gameObject.SetActive(true);
                backdropMr.transform.localPosition = new Vector3(0f, -0.02f, -0.06f);
                float haloPulse = 1f + 0.06f * Mathf.Sin(pulseClock * 3.8f) + 0.10f * dread;
                backdropMr.transform.localScale = new Vector3(2.65f * haloPulse, 2.72f * haloPulse, 1f);
                var haloCol = Color.Lerp(
                    new Color(0.008f, 0.008f, 0.014f, visAlpha * 0.85f),
                    new Color(0.055f, 0.004f, 0.008f, visAlpha * 0.92f),
                    dread);
                ApplySimpleColor(ref backdropMpb, backdropMr, haloCol);
            }

            // Grounded obsidian floor smear directly beneath the gliding picture.
            if (shadowMr != null)
            {
                if (!shadowMr.gameObject.activeSelf) shadowMr.gameObject.SetActive(true);
                shadowMr.transform.position = new Vector3(smoothedPos.x, smoothedPos.y + 0.036f, smoothedPos.z);
                float shadowDiam = 1.95f + 0.34f * dread;
                shadowMr.transform.localScale = new Vector3(shadowDiam, 1f, shadowDiam);
                ApplySimpleColor(ref shadowMpb, shadowMr, new Color(0.004f, 0.004f, 0.009f, visAlpha * 0.68f));
            }

            // Tight eerie flickering point light staining nearby hallway walls cold-ash -> blood-crimson.
            if (auraLight != null)
            {
                float lightVis = visAlpha * Mathf.Lerp(0.32f, 1.0f, Mathf.Max(revealAlpha, chaseBlend));
                bool lightOn = !blinkGlitch && lightVis > 0.04f;
                auraLight.enabled = lightOn;
                if (lightOn)
                {
                    auraLight.transform.position = pivotPos + toCam * 0.45f;
                    auraLight.range = Mathf.Lerp(3.0f, 4.6f, dread);
                    auraLight.color = Color.Lerp(LightStalkColor, LightChaseColor, dread);
                    float flicker = 0.82f + 0.18f * Mathf.Sin(pulseClock * 17.5f) * Mathf.Cos(pulseClock * 7.3f);
                    auraLight.intensity = Mathf.Lerp(0.65f, 2.05f, dread) * lightVis * flicker;
                }
            }

            // Trailing crimson-ash ghostly 2D afterimages while sprinting down corridors!
            if (chasing && visAlpha > 0.25f && dist3D < 16.0f && udt > 0f)
            {
                afterimageTimer -= udt;
                if (afterimageTimer <= 0f)
                {
                    afterimageTimer = AfterimageSpawnInterval;
                    SpawnAfterimage(parent, pivotPos - toCam * 0.12f, finalRot, loomScaleWorld);
                }
            }
            else
            {
                afterimageTimer = 0.04f;
            }

            lastStage = stage;
        }

        public void OnNextbotCue(int cueId)
        {
            if (cueId == TohnoShikiD.CueVoidNextbotCatch)
                TriggerJumpscareJuice(Mathf.Clamp01(GameSettings.Current.SfxVolume));
        }

        void TriggerJumpscareJuice(float sfxVol)
        {
            if (jumpscareJuiceFired) return;
            jumpscareJuiceFired = true;
            FollowCamera.Shake(2.45f, 0.54f);
            GameHud.TriggerGlassShatter(0.58f);
            GameHud.TriggerScreenFlash(new Color(0.92f, 0.03f, 0.08f, 0.58f), new Color(0.02f, 0.0f, 0.02f, 0f), 0.42f);
            if (scare2DSrc != null)
            {
                var scareClip = UnitViews.LoadClip(SfxNextbotScare) ?? UnitViews.LoadClip(SfxNextbotLoop);
                if (scareClip != null)
                {
                    scare2DSrc.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
                    scare2DSrc.PlayOneShot(scareClip, sfxVol * 0.96f);
                }
            }
        }

        void UpdateNextbotAudio(
            Vector3 groundPos,
            float realDist,
            bool sameFloor,
            bool chasing,
            float revealAlpha,
            float sfxVol,
            float pulseClock,
            float udt)
        {
            if (voice3DSrc == null) return;
            voice3DSrc.transform.position = groundPos + Vector3.up * 1.45f;

            if (!paused && !voice3DSrc.isPlaying)
            {
                var loopClip = UnitViews.LoadClip(SfxNextbotLoop);
                if (loopClip != null)
                {
                    voice3DSrc.clip = loopClip;
                    voice3DSrc.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, loopClip.length * 0.45f));
                    voice3DSrc.Play();
                }
            }

            float distNorm = 1f - Mathf.Clamp01((realDist - AudioMinDistanceMeters) / (AudioMaxDistanceMeters - AudioMinDistanceMeters));
            float floorFactor = sameFloor ? 1.0f : 0.62f;
            float chaseBoost = chasing ? 1.00f : 0.76f;
            float targetVol = sfxVol * chaseBoost * floorFactor * Mathf.Lerp(0.42f, 1.00f, distNorm);
            voice3DSrc.volume = udt > 0f ? Mathf.MoveTowards(voice3DSrc.volume, targetVol, udt * 2.8f) : targetVol;

            // Subtle uncanny tape pitch drift; sharpens & trembles slightly during Chase!
            float targetPitch = chasing
                ? 1.03f + 0.028f * Mathf.Sin(pulseClock * 9.0f)
                : 0.97f + 0.014f * Mathf.Sin(pulseClock * 1.2f);
            voice3DSrc.pitch = udt > 0f ? Mathf.MoveTowards(voice3DSrc.pitch, targetPitch, udt * 1.8f) : targetPitch;

            // Dynamic low-pass muffling: distant/other-floor sounds echo hollowly through mansion walls,
            // bursting razor-clear once it closes in or spots you down the corridor!
            if (voiceLowPass != null)
            {
                float open01 = sameFloor
                    ? Mathf.Clamp01(distNorm * 0.85f + (chasing ? 0.45f : 0f) + revealAlpha * 0.15f)
                    : distNorm * 0.35f;
                float targetCutoff = Mathf.Lerp(880f, 13500f, open01 * open01);
                voiceLowPass.cutoffFrequency = udt > 0f
                    ? Mathf.MoveTowards(voiceLowPass.cutoffFrequency, targetCutoff, udt * 14000f)
                    : targetCutoff;
            }
        }

        void SpawnAfterimage(Transform parent, Vector3 pos, Quaternion rot, float scale)
        {
            if (sharedQuadMesh == null || sharedBillboardMat == null) return;
            int idx = afterimageCursor++ % MaxAfterimages;
            ref var slot = ref afterimages[idx];
            if (slot.Go == null)
            {
                slot.Go = new GameObject($"NextbotAfterimage_{idx}") { hideFlags = HideFlags.DontSave };
                if (parent != null) slot.Go.transform.SetParent(parent, false);
                slot.Go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                slot.Renderer = slot.Go.AddComponent<MeshRenderer>();
                slot.Renderer.sharedMaterial = sharedBillboardMat;
                slot.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                slot.Renderer.receiveShadows = false;
            }
            if (parent != null && slot.Go.transform.parent != parent)
                slot.Go.transform.SetParent(parent, false);

            slot.Position = pos;
            slot.Rotation = rot;
            slot.Scale = scale;
            slot.Duration = AfterimageLifetime;
            slot.Remaining = AfterimageLifetime;
            slot.Go.transform.SetPositionAndRotation(pos, rot);
            slot.Go.transform.localScale = new Vector3(BillboardWidthMeters * scale, BillboardHeightMeters * scale, 1f);
            slot.Go.SetActive(true);
        }

        void StepAfterimages(float udt, float pulseClock)
        {
            for (int i = 0; i < MaxAfterimages; i++)
            {
                ref var slot = ref afterimages[i];
                if (slot.Go == null || slot.Remaining <= 0f) continue;
                slot.Remaining -= udt;
                if (slot.Remaining <= 0f)
                {
                    slot.Remaining = 0f;
                    slot.Go.SetActive(false);
                    continue;
                }
                float frac = Mathf.Clamp01(slot.Remaining / Mathf.Max(0.01f, slot.Duration));
                float fade = frac * frac * 0.56f;
                ApplyFaceShaderParams(
                    slot.Renderer,
                    ref afterimageMpb,
                    visibility: fade,
                    eyesReveal: 1f,
                    dread: 1f,
                    time: pulseClock + i * 0.7f,
                    chromatic: 0.9f,
                    tear: 0.7f,
                    afterimage: 1f,
                    scareStrobe: 0f,
                    tint: new Color(1f, 0.82f, 0.84f, fade));
            }
        }

        static void ApplyFaceShaderParams(
            MeshRenderer mr,
            ref MaterialPropertyBlock mpb,
            float visibility,
            float eyesReveal,
            float dread,
            float time,
            float chromatic,
            float tear,
            float afterimage,
            float scareStrobe,
            Color tint)
        {
            if (mr == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(TintId, tint);
            mpb.SetVector(ParamsId, new Vector4(visibility, eyesReveal, dread, time));
            mpb.SetVector(GlitchId, new Vector4(chromatic, tear, afterimage, scareStrobe));
            mr.SetPropertyBlock(mpb);
        }

        static void ApplySimpleColor(ref MaterialPropertyBlock mpb, MeshRenderer mr, Color col)
        {
            if (mr == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(ColorId, col);
            mpb.SetColor(BaseColorId, col);
            mr.SetPropertyBlock(mpb);
        }

        void HideVisualMeshesOnly()
        {
            if (auraLight != null) auraLight.enabled = false;
            if (faceMr != null && faceMr.gameObject.activeSelf) faceMr.gameObject.SetActive(false);
            if (backdropMr != null && backdropMr.gameObject.activeSelf) backdropMr.gameObject.SetActive(false);
            if (shadowMr != null && shadowMr.gameObject.activeSelf) shadowMr.gameObject.SetActive(false);
        }

        void HideVisualAndAudio()
        {
            HideVisualMeshesOnly();
            if (voice3DSrc != null && voice3DSrc.isPlaying) voice3DSrc.Stop();
            if (scare2DSrc != null && scare2DSrc.isPlaying) scare2DSrc.Stop();
            for (int i = 0; i < MaxAfterimages; i++)
            {
                afterimages[i].Remaining = 0f;
                if (afterimages[i].Go != null && afterimages[i].Go.activeSelf)
                    afterimages[i].Go.SetActive(false);
            }
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Hide()
        {
            NearestNextbotProximity01 = 0f;
            IsNextbotChasing = false;
            IsNextbotJumpscare = false;
            wasActive = false;
            hasSmoothedPos = false;
            chaseBlend = 0f;
            jumpscareJuiceFired = false;
            lastStage = VoidNextbotStage.Stalking;
            HideVisualAndAudio();
        }

        public void Reset(bool destroyImmediate)
        {
            Hide();
            if (destroyImmediate)
            {
                for (int i = 0; i < MaxAfterimages; i++)
                {
                    ViewRuntimeUtils.DestroySafe(ref afterimages[i].Go);
                    afterimages[i].Renderer = null;
                    afterimages[i].Remaining = 0f;
                }
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                billboardPivot = null;
                faceMr = null;
                backdropMr = null;
                shadowMr = null;
                auraLight = null;
                voice3DSrc = null;
                voiceLowPass = null;
                scare2DSrc = null;
            }
        }

        void EnsureBuilt(Transform parent)
        {
            if (rootGo != null) return;
            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedBillboardMat == null) return;

            rootGo = new GameObject("TohnoVoidNextbot") { hideFlags = HideFlags.DontSave };
            if (parent != null)
                rootGo.transform.SetParent(parent, false);

            var pivotGo = new GameObject("BillboardPivot") { hideFlags = HideFlags.DontSave };
            pivotGo.transform.SetParent(rootGo.transform, false);
            billboardPivot = pivotGo.transform;

            if (sharedBackdropMat != null)
            {
                var bgGo = new GameObject("VoidInkBackdrop") { hideFlags = HideFlags.DontSave };
                bgGo.transform.SetParent(billboardPivot, false);
                bgGo.transform.localPosition = new Vector3(0f, -0.02f, -0.06f);
                bgGo.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                backdropMr = bgGo.AddComponent<MeshRenderer>();
                backdropMr.sharedMaterial = sharedBackdropMat;
                backdropMr.shadowCastingMode = ShadowCastingMode.Off;
                backdropMr.receiveShadows = false;
                bgGo.SetActive(false);
            }

            var faceGo = new GameObject("FaceBillboard") { hideFlags = HideFlags.DontSave };
            faceGo.transform.SetParent(billboardPivot, false);
            faceGo.transform.localPosition = Vector3.zero;
            faceGo.transform.localScale = new Vector3(BillboardWidthMeters, BillboardHeightMeters, 1f);
            faceGo.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
            faceMr = faceGo.AddComponent<MeshRenderer>();
            faceMr.sharedMaterial = sharedBillboardMat;
            faceMr.shadowCastingMode = ShadowCastingMode.Off;
            faceMr.receiveShadows = false;
            faceGo.SetActive(false);

            var xzQuad = ViewRuntimeUtils.GetUnitQuadXZ();
            if (xzQuad != null && sharedShadowMat != null)
            {
                var shadowGo = new GameObject("NextbotFloorShadow") { hideFlags = HideFlags.DontSave };
                shadowGo.transform.SetParent(rootGo.transform, false);
                shadowGo.AddComponent<MeshFilter>().sharedMesh = xzQuad;
                shadowMr = shadowGo.AddComponent<MeshRenderer>();
                shadowMr.sharedMaterial = sharedShadowMat;
                shadowMr.shadowCastingMode = ShadowCastingMode.Off;
                shadowMr.receiveShadows = false;
                shadowGo.SetActive(false);
            }

            var lightGo = new GameObject("NextbotAuraLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(rootGo.transform, false);
            auraLight = lightGo.AddComponent<Light>();
            auraLight.type = LightType.Point;
            auraLight.range = 3.4f;
            auraLight.intensity = 0f;
            auraLight.color = LightStalkColor;
            auraLight.shadows = LightShadows.None;
            auraLight.enabled = false;

            var voiceGo = new GameObject("NextbotVoice3D") { hideFlags = HideFlags.DontSave };
            voiceGo.transform.SetParent(rootGo.transform, false);
            voice3DSrc = voiceGo.AddComponent<AudioSource>();
            voice3DSrc.playOnAwake = false;
            voice3DSrc.loop = true;
            voice3DSrc.spatialBlend = 1f;
            voice3DSrc.rolloffMode = AudioRolloffMode.Linear;
            voice3DSrc.minDistance = AudioMinDistanceMeters;
            voice3DSrc.maxDistance = AudioMaxDistanceMeters;
            voice3DSrc.dopplerLevel = 0.25f;
            voice3DSrc.priority = 16;
            voice3DSrc.bypassListenerEffects = true;
            voiceLowPass = voiceGo.AddComponent<AudioLowPassFilter>();
            voiceLowPass.cutoffFrequency = 2200f;
            voiceLowPass.lowpassResonanceQ = 1.15f;

            scare2DSrc = rootGo.AddComponent<AudioSource>();
            scare2DSrc.playOnAwake = false;
            scare2DSrc.loop = false;
            scare2DSrc.spatialBlend = 0f;
            scare2DSrc.bypassListenerEffects = true;
            scare2DSrc.priority = 8;
        }

        internal static void EnsureSharedAssets()
        {
            if (sharedQuadMesh != null && sharedBillboardMat != null && sharedScareMat != null
                && sharedBackdropMat != null && sharedShadowMat != null && sharedFaceTex != null)
                return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedFaceTex == null)
                sharedFaceTex = Resources.Load<Texture2D>(FaceTextureResourcePath);

            if (sharedQuadMesh == null)
            {
                sharedQuadMesh = new Mesh { name = "TohnoVoidNextbotQuad", hideFlags = HideFlags.HideAndDontSave };
                sharedQuadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                sharedQuadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                sharedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                sharedQuadMesh.RecalculateNormals();
                sharedQuadMesh.RecalculateBounds();
            }

            if (sharedBillboardMat == null || sharedScareMat == null)
            {
                var shader = ViewRuntimeUtils.ResolveShader(ShaderResourcePath, ShaderName, "Sprites/Default");
                if (shader != null)
                {
                    if (sharedBillboardMat == null)
                    {
                        sharedBillboardMat = new Material(shader)
                        {
                            name = "TohnoVoidNextbotMat",
                            hideFlags = HideFlags.HideAndDontSave,
                        };
                        if (sharedFaceTex != null) sharedBillboardMat.mainTexture = sharedFaceTex;
                        if (sharedBillboardMat.HasProperty(ZTestModeId))
                            sharedBillboardMat.SetFloat(ZTestModeId, (float)CompareFunction.LessEqual);
                        sharedBillboardMat.renderQueue = 3030;
                    }
                    if (sharedScareMat == null)
                    {
                        sharedScareMat = new Material(shader)
                        {
                            name = "TohnoVoidNextbotScareMat",
                            hideFlags = HideFlags.HideAndDontSave,
                        };
                        if (sharedFaceTex != null) sharedScareMat.mainTexture = sharedFaceTex;
                        if (sharedScareMat.HasProperty(ZTestModeId))
                            sharedScareMat.SetFloat(ZTestModeId, (float)CompareFunction.Always);
                        sharedScareMat.renderQueue = 3280;
                    }
                }
            }

            if (sharedInkBackdropTex == null)
            {
                const int s = 96;
                sharedInkBackdropTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidNextbotInkBackdropTex",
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
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ang = Mathf.Atan2(dy, dx);
                        float wisp = 0.022f * Mathf.Sin(ang * 5f + 0.6f) + 0.014f * Mathf.Cos(ang * 9f - 1.1f);
                        float a = 1f - ViewRuntimeUtils.SmoothRange01(0.18f, 0.96f, r + wisp);
                        px[y * s + x] = new Color(1f, 1f, 1f, a * a);
                    }
                }
                sharedInkBackdropTex.SetPixels(px);
                sharedInkBackdropTex.Apply(false, true);
            }

            if (sharedBackdropMat == null || sharedShadowMat == null)
            {
                var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                if (unlit != null)
                {
                    if (sharedBackdropMat == null)
                    {
                        sharedBackdropMat = MakeAlphaMat(unlit, sharedInkBackdropTex, "TohnoVoidNextbotBackdropMat", 3028);
                    }
                    if (sharedShadowMat == null)
                    {
                        sharedShadowMat = MakeAlphaMat(unlit, sharedInkBackdropTex, "TohnoVoidNextbotShadowMat", 3015);
                    }
                }
            }
        }

        static Material MakeAlphaMat(Shader shader, Texture2D tex, string name, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = queue;
            return m;
        }

        static float Hash01(int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        public static void DisposeSharedAssets()
        {
            sharedFaceTex = null;
            ViewRuntimeUtils.DestroySafe(ref sharedInkBackdropTex);
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedBillboardMat);
            ViewRuntimeUtils.DestroySafe(ref sharedScareMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBackdropMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShadowMat);
        }
    }
}
