using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders the horror <c>Strashilka</c> (<c>bashenan_hei.vmdl</c>) stalker &amp; first-person jumpscare inside
    /// Tohno Shiki's dark Void Mansion:
    /// <list type="bullet">
    /// <item><b>Stalking</b>: uncanny broken-doll silhouette with quantized stop-motion freeze, jagged crooked spasms,
    /// cold dead-ash rim, piercing pinprick eyes, ghostly music box that abruptly cuts to dead silence, and swelling
    /// infrasound/raspy stalker breath.</item>
    /// <item><b>Jumpscare</b>: violently lunges right into the first-person camera lens with strobe crimson/black flash,
    /// shattered-glass screen overlay (<see cref="GameHud.TriggerGlassShatter"/>), camera shake, and roar/shatter SFX.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidStrashilkaView
    {
        const string SfxMusicBox = "Items/Strashilka/freddy_music_box";
        const string SfxScareRoar = "Items/Strashilka/BS-F5";
        const string SfxScareHit = "Items/Strashilka/K-UW-WBZ";

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        static readonly Color StalkVoidBaseColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        static readonly Color StalkAshRimColor = new Color(0.55f, 0.62f, 0.72f, 1f);
        static readonly Color StalkDreadRimColor = new Color(0.88f, 0.16f, 0.18f, 1f);

        static Mesh sharedEyeQuadMesh;
        static Texture2D sharedEyeGlowTex;
        static Material sharedEyeGlowMat;
        static AudioClip sharedStalkerDreadClip;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        GameObject rootGo;
        GameObject modelGo;
        Renderer[] modelRenderers;
        Animation modelAnim;
        Transform attachEyeBone;
        string idleClipName;
        string scareClipName;
        GameObject eyesPairGo;
        MeshRenderer leftEyeRenderer;
        MeshRenderer rightEyeRenderer;
        Light scareFaceLight;
        AudioSource musicBox3DSrc;
        AudioSource stalkerDread3DSrc;
        AudioSource scare2DSrc;

        VoidStrashilkaPhase lastPhase = VoidStrashilkaPhase.Inactive;
        MaterialPropertyBlock mpb;
        MaterialPropertyBlock modelMpb;
        bool paused;
        bool musicBoxStarted;
        bool musicBoxCutOff;
        bool jumpscareJuiceFired;
        float frozenAnimTime;

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            if (musicBox3DSrc != null)
            {
                if (isPaused && musicBox3DSrc.isPlaying) musicBox3DSrc.Pause();
                else if (!isPaused && !musicBoxCutOff && lastPhase == VoidStrashilkaPhase.Stalking) musicBox3DSrc.UnPause();
            }
            if (stalkerDread3DSrc != null)
            {
                if (isPaused && stalkerDread3DSrc.isPlaying) stalkerDread3DSrc.Pause();
                else if (!isPaused && lastPhase == VoidStrashilkaPhase.Stalking) stalkerDread3DSrc.UnPause();
            }
        }

        public void Step(
            UnitViews owner,
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float revealAlpha,
            float pulseClock,
            float udt)
        {
            if (owner == null || !state.Active || state.StrashilkaPhase == VoidStrashilkaPhase.Inactive)
            {
                if (lastPhase != VoidStrashilkaPhase.Inactive)
                {
                    lastPhase = VoidStrashilkaPhase.Inactive;
                    Hide();
                }
                return;
            }

            EnsureBuilt(owner);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            float sfxVol = Mathf.Clamp01(GameSettings.Current.SfxVolume);

            if (state.StrashilkaPhase == VoidStrashilkaPhase.Stalking)
            {
                bool enteredStalking = lastPhase != VoidStrashilkaPhase.Stalking;
                if (enteredStalking)
                {
                    musicBoxStarted = false;
                    musicBoxCutOff = false;
                    jumpscareJuiceFired = false;
                    frozenAnimTime = 0f;
                }

                var pos = WorldScale.ToWorld(state.StrashilkaPosition);
                var fwd = state.StrashilkaFacing.LengthSquared() > 1e-4f
                    ? new Vector3(state.StrashilkaFacing.X, 0f, state.StrashilkaFacing.Y).normalized
                    : Vector3.forward;
                float dist = Vector3.Distance(heroWorld, pos);
                float dread = Mathf.Clamp01(state.StrashilkaStareProgress01);

                // P.T. / Silent Hill quantized stop-motion: steps in discrete 0.16 s jumps when unseen, FREEZES DEAD STILL once watched.
                if (dread <= 0.08f)
                    frozenAnimTime = Mathf.Floor(pulseClock / 0.16f) * 0.16f;

                // Jagged zero-interpolation broken-doll spasms every ~0.28..0.55 s + slight horizontal teleport jitter.
                int rawBucket = Mathf.FloorToInt(pulseClock * 3.6f);
                int spasmBucket = Hash01(rawBucket * 19 + 3) < 0.34f ? rawBucket - 1 : rawBucket;
                float sYaw = Hash01(spasmBucket * 41 + 7) < 0.5f ? -1f : 1f;
                float yawSnap = sYaw * Mathf.Lerp(12f, 24f, Hash01(spasmBucket * 53 + 11));
                float sRoll = Hash01(spasmBucket * 67 + 13) < 0.5f ? -1f : 1f;
                float rollCant = sRoll * Mathf.Lerp(7f, 14f, Hash01(spasmBucket * 79 + 19));
                float forwardPitch = dread > 0.45f ? Mathf.Lerp(8f, 14f, (dread - 0.45f) / 0.55f) : 0f;

                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                if (right.sqrMagnitude > 1e-4f) right.Normalize();
                else right = Vector3.right;
                float jitterLat = (Hash01(spasmBucket * 97 + 23) * 2f - 1f) * 0.04f;
                float jitterFwd = (Hash01(spasmBucket * 109 + 29) * 2f - 1f) * 0.025f;
                Vector3 stalkPos = pos + right * jitterLat + fwd * jitterFwd;

                var rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(forwardPitch, yawSnap, rollCant);
                rootGo.transform.SetPositionAndRotation(stalkPos, rot);
                rootGo.transform.localScale = Vector3.one;

                SampleClip(idleClipName, frozenAnimTime);

                // High-dread 1-frame blink-out darkness flicker right before springing at Shiki's throat.
                int blinkTick = Mathf.FloorToInt(pulseClock * 30f);
                bool blinkOut = dread > 0.45f && Hash01(blinkTick * 131 + 37) < Mathf.Lerp(0.06f, 0.16f, (dread - 0.45f) / 0.55f);
                if (modelGo != null && modelGo.activeSelf == blinkOut)
                    modelGo.SetActive(!blinkOut);

                // Pitch-black void body with a sickly cold dead-ash rim so its tall crooked silhouette barely separates from dark doorways.
                float silhouetteVis = Mathf.Clamp01(revealAlpha * 0.55f + dread * 0.72f);
                Color rimEmission = Color.Lerp(new Color(0.07f, 0.09f, 0.11f), new Color(0.22f, 0.04f, 0.05f), dread * dread) * silhouetteVis;
                ApplyModelSurface(StalkVoidBaseColor, rimEmission);

                // Tight sickly pale dead-white / cold-ash rim light (2.4 m max, never pink or room-flooding).
                if (scareFaceLight != null)
                {
                    bool lit = !blinkOut && silhouetteVis > 0.04f;
                    scareFaceLight.enabled = lit;
                    if (lit)
                    {
                        scareFaceLight.transform.position = stalkPos + fwd * 0.58f + Vector3.up * 1.62f;
                        scareFaceLight.range = 2.4f;
                        scareFaceLight.intensity = Mathf.Lerp(0.35f, 1.35f, silhouetteVis) * (0.88f + 0.12f * Mathf.Sin(pulseClock * 13f));
                        scareFaceLight.color = Color.Lerp(StalkAshRimColor, StalkDreadRimColor, dread * dread);
                    }
                }

                // Piercing razor-small pinprick eyes (dead-white pinpoint core + cold blood-crimson iris ring) locked to attach_eye!
                if (eyesPairGo != null)
                {
                    bool eyesBlinkOut = blinkOut && Hash01(blinkTick * 157 + 11) < 0.45f;
                    eyesPairGo.SetActive(!eyesBlinkOut);
                    if (!eyesBlinkOut)
                    {
                        Vector3 eyeWorld = attachEyeBone != null
                            ? attachEyeBone.position + rootGo.transform.forward * 0.085f
                            : rootGo.transform.TransformPoint(new Vector3(-0.08f, 1.87f, 0.10f));
                        eyesPairGo.transform.SetPositionAndRotation(eyeWorld, rootGo.transform.rotation);
                        float eyePulse = 0.88f + 0.12f * Mathf.Sin(pulseClock * (4.5f + dread * 18f));
                        float eyeScale = Mathf.Lerp(0.036f, 0.052f, dread);
                        leftEyeRenderer.transform.localScale = new Vector3(eyeScale, eyeScale * 0.78f, 1f);
                        rightEyeRenderer.transform.localScale = new Vector3(eyeScale, eyeScale * 0.78f, 1f);
                        ApplyEyeColor(new Color(
                            1.00f,
                            Mathf.Lerp(0.86f, 1.00f, dread),
                            Mathf.Lerp(0.88f, 1.00f, dread),
                            Mathf.Clamp01((0.90f + 0.10f * dread) * eyePulse)));
                    }
                }

                // Ghostly slowed music box that ABRUPTLY CUTS TO DEAD SILENCE once dread > 0.36 or dist < 4.8 m (zero meme laugh!).
                if (dread > 0.36f || dist < 4.8f)
                    musicBoxCutOff = true;

                if (musicBox3DSrc != null)
                {
                    musicBox3DSrc.transform.position = pos + Vector3.up * 1.4f;
                    if (musicBoxCutOff)
                    {
                        if (musicBox3DSrc.isPlaying)
                            musicBox3DSrc.Stop();
                    }
                    else
                    {
                        musicBox3DSrc.volume = sfxVol * 0.18f * (1f - dread * 0.35f);
                        musicBox3DSrc.pitch = 0.68f - dread * 0.05f;
                        if (!musicBoxStarted && !paused)
                        {
                            var boxClip = UnitViews.LoadClip(SfxMusicBox);
                            if (boxClip != null)
                            {
                                musicBox3DSrc.clip = boxClip;
                                musicBox3DSrc.Play();
                            }
                            musicBoxStarted = true;
                        }
                    }
                }

                // Oppressive low-frequency stalker breath / sub-pressure loop swelling in dead silence as dread climbs 0.15 -> 1.0.
                if (stalkerDread3DSrc != null && sharedStalkerDreadClip != null)
                {
                    stalkerDread3DSrc.transform.position = pos + Vector3.up * 1.55f;
                    float dreadClimb = Mathf.Clamp01((dread - 0.15f) / 0.85f);
                    float proxClimb = Mathf.Clamp01((5.5f - dist) / 2.2f) * 0.48f;
                    float drive = Mathf.Max(dreadClimb, proxClimb);
                    stalkerDread3DSrc.volume = sfxVol * Mathf.Lerp(0.05f, 0.92f, drive * drive);
                    stalkerDread3DSrc.pitch = Mathf.Lerp(0.86f, 1.08f, dread);
                    if (!stalkerDread3DSrc.isPlaying && !paused)
                    {
                        stalkerDread3DSrc.clip = sharedStalkerDreadClip;
                        stalkerDread3DSrc.Play();
                    }
                }
            }
            else if (state.StrashilkaPhase == VoidStrashilkaPhase.Jumpscare)
            {
                if (musicBox3DSrc != null && musicBox3DSrc.isPlaying)
                    musicBox3DSrc.Stop();
                if (stalkerDread3DSrc != null && stalkerDread3DSrc.isPlaying)
                    stalkerDread3DSrc.Stop();
                if (modelGo != null && !modelGo.activeSelf)
                    modelGo.SetActive(true);

                // Sample Strashilka lunge clip first so attach_eye bone reports the exact live face position!
                SampleClip(scareClipName, state.StrashilkaElapsed * 1.45f);

                // Violent 3D first-person lunge framing Strashilka's actual face & shoulders dead-center in front of the lens!
                var cam = HudChrome.MainCamera ?? Camera.main;
                bool strobeOn = Mathf.Sin(pulseClock * 58f) >= -0.20f;
                if (cam != null)
                {
                    float t = Mathf.Clamp01(state.StrashilkaElapsed / Mathf.Max(0.1f, TohnoVoidTrial.StrashilkaJumpscareDuration));
                    float lunge = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.24f), 3f);
                    float dist = Mathf.Lerp(1.50f, 0.74f, lunge);
                    float shakeX = Mathf.Sin(pulseClock * 78f) * 0.038f * (1f - t * 0.35f);
                    float shakeY = Mathf.Cos(pulseClock * 64f) * 0.032f * (1f - t * 0.35f);

                    var camTr = cam.transform;
                    // -21 deg yaw aligns stand_ready's head->eye (+0.36, 0, +0.93) dead-center straight into the camera lens!
                    var lookBack = Quaternion.LookRotation(-camTr.forward, camTr.up)
                        * Quaternion.Euler(Mathf.Sin(pulseClock * 55f) * 3.5f, -21f, Mathf.Cos(pulseClock * 48f) * 5f);
                    rootGo.transform.rotation = lookBack;
                    rootGo.transform.localScale = Vector3.one;

                    Vector3 targetEyeWorld = camTr.position
                        + camTr.forward * dist
                        + camTr.right * shakeX
                        + camTr.up * (0.04f + shakeY);
                    Vector3 curEyeLocal = attachEyeBone != null
                        ? rootGo.transform.InverseTransformPoint(attachEyeBone.position)
                        : new Vector3(-0.03f, 1.62f, 0.26f);
                    Vector3 curEyeWorldOffset = rootGo.transform.TransformVector(curEyeLocal);
                    rootGo.transform.position = targetEyeWorld - curEyeWorldOffset;

                    if (scareFaceLight != null)
                    {
                        scareFaceLight.enabled = true;
                        scareFaceLight.transform.position = camTr.position + camTr.forward * 0.22f + camTr.up * 0.08f;
                        scareFaceLight.range = 4.8f;
                        scareFaceLight.intensity = strobeOn ? 24f : 12f;
                        scareFaceLight.color = strobeOn ? new Color(1.0f, 0.26f, 0.22f) : new Color(0.88f, 0.90f, 1.0f);
                    }
                }

                // Crisp crimson/pale strobe emission over full-detail face so bashenan_hei blasts out of pitch darkness.
                ApplyModelSurface(Color.white, strobeOn ? new Color(0.55f, 0.08f, 0.08f) : new Color(0.24f, 0.24f, 0.28f));

                if (eyesPairGo != null)
                {
                    eyesPairGo.SetActive(true);
                    Vector3 camFwd = cam != null ? cam.transform.forward : -rootGo.transform.forward;
                    Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;
                    Vector3 eyeWorld = attachEyeBone != null
                        ? attachEyeBone.position - camFwd * 0.06f - camUp * 0.01f
                        : rootGo.transform.TransformPoint(new Vector3(-0.03f, 1.61f, 0.30f));
                    eyesPairGo.transform.SetPositionAndRotation(eyeWorld, Quaternion.LookRotation(-camFwd, camUp));
                    leftEyeRenderer.transform.localScale = new Vector3(0.046f, 0.034f, 1f);
                    rightEyeRenderer.transform.localScale = new Vector3(0.046f, 0.034f, 1f);
                    ApplyEyeColor(strobeOn ? new Color(1.00f, 0.72f, 0.74f, 1f) : new Color(1.00f, 0.98f, 1.00f, 1f));
                }

                if (lastPhase != VoidStrashilkaPhase.Jumpscare)
                    TriggerJumpscareJuice(sfxVol);
            }

            lastPhase = state.StrashilkaPhase;
        }

        public void OnStrashilkaCue(int cueId)
        {
            if (cueId == TohnoShikiD.CueVoidStrashilkaJumpscare)
                TriggerJumpscareJuice(Mathf.Clamp01(GameSettings.Current.SfxVolume));
        }

        void TriggerJumpscareJuice(float sfxVol)
        {
            if (jumpscareJuiceFired) return;
            jumpscareJuiceFired = true;
            FollowCamera.Shake(2.6f, 0.58f);
            GameHud.TriggerGlassShatter(0.62f);
            GameHud.TriggerScreenFlash(new Color(0.95f, 0.04f, 0.10f, 0.56f), new Color(0.02f, 0f, 0.02f, 0f), 0.44f);
            if (scare2DSrc != null)
            {
                scare2DSrc.pitch = 0.96f;
                var roar = UnitViews.LoadClip(SfxScareRoar);
                if (roar != null) scare2DSrc.PlayOneShot(roar, sfxVol * 0.92f);
                var hit = UnitViews.LoadClip(SfxScareHit);
                if (hit != null) scare2DSrc.PlayOneShot(hit, sfxVol * 0.72f);
            }
        }

        void SampleClip(string clipName, float time)
        {
            if (modelAnim == null || string.IsNullOrEmpty(clipName)) return;
            var st = modelAnim[clipName];
            if (st == null) return;
            st.enabled = true;
            st.weight = 1f;
            st.time = st.length > 0.05f ? Mathf.Repeat(time, st.length) : 0f;
            modelAnim.Sample();
            st.enabled = false;
        }

        void EnsureBuilt(UnitViews owner)
        {
            if (rootGo != null) return;
            EnsureSharedAssets();

            rootGo = new GameObject("TohnoVoidStrashilka") { hideFlags = HideFlags.DontSave };

            var prefab = owner.ResolveStrashilkaHunterModel();
            if (prefab != null)
            {
                modelGo = UnityEngine.Object.Instantiate(prefab, rootGo.transform, false);
                modelGo.hideFlags = HideFlags.DontSave;
                modelGo.transform.localPosition = Vector3.zero;
                modelGo.transform.localRotation = Quaternion.identity;
                foreach (var c in modelGo.GetComponentsInChildren<Collider>(true))
                    ViewRuntimeUtils.DestroySafe(c);
                modelRenderers = modelGo.GetComponentsInChildren<Renderer>(true);
                foreach (var r in modelRenderers)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                foreach (var t in modelGo.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name, "attach_eye", StringComparison.OrdinalIgnoreCase))
                    {
                        attachEyeBone = t;
                        break;
                    }
                    if (attachEyeBone == null && t.name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
                        attachEyeBone = t;
                }
                modelAnim = modelGo.GetComponentInChildren<Animation>(true);
                if (modelAnim != null)
                {
                    modelAnim.playAutomatically = false;
                    idleClipName = TohnoComboCloneRig.PickClip(modelAnim, "stand", "idle", "walk");
                    scareClipName = TohnoComboCloneRig.PickClip(modelAnim, "stand_ready", "stand", "strashilka_one");
                    SampleClip(idleClipName, 0f);
                }
            }

            var lightGo = new GameObject("ScareFaceLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(rootGo.transform, false);
            scareFaceLight = lightGo.AddComponent<Light>();
            scareFaceLight.type = LightType.Point;
            scareFaceLight.range = 4.6f;
            scareFaceLight.intensity = 18f;
            scareFaceLight.color = new Color(1.0f, 0.24f, 0.22f);
            scareFaceLight.shadows = LightShadows.None;
            scareFaceLight.enabled = false;

            if (sharedEyeQuadMesh != null && sharedEyeGlowMat != null)
            {
                eyesPairGo = new GameObject("CrimsonEyes") { hideFlags = HideFlags.DontSave };
                eyesPairGo.transform.SetParent(rootGo.transform, false);
                leftEyeRenderer = AddEyeQuad(eyesPairGo.transform, "LeftEye", new Vector3(-0.036f, 0f, 0f));
                rightEyeRenderer = AddEyeQuad(eyesPairGo.transform, "RightEye", new Vector3(0.036f, 0f, 0f));
            }

            var mbGo = new GameObject("StrashilkaMusicBox3D") { hideFlags = HideFlags.DontSave };
            mbGo.transform.SetParent(rootGo.transform, false);
            musicBox3DSrc = mbGo.AddComponent<AudioSource>();
            musicBox3DSrc.playOnAwake = false;
            musicBox3DSrc.loop = true;
            musicBox3DSrc.spatialBlend = 1f;
            musicBox3DSrc.rolloffMode = AudioRolloffMode.Linear;
            musicBox3DSrc.minDistance = 2.0f;
            musicBox3DSrc.maxDistance = 16.0f;
            musicBox3DSrc.dopplerLevel = 0f;

            var dreadGo = new GameObject("StrashilkaDread3D") { hideFlags = HideFlags.DontSave };
            dreadGo.transform.SetParent(rootGo.transform, false);
            stalkerDread3DSrc = dreadGo.AddComponent<AudioSource>();
            stalkerDread3DSrc.playOnAwake = false;
            stalkerDread3DSrc.loop = true;
            stalkerDread3DSrc.spatialBlend = 1f;
            stalkerDread3DSrc.rolloffMode = AudioRolloffMode.Linear;
            stalkerDread3DSrc.minDistance = 1.6f;
            stalkerDread3DSrc.maxDistance = 13.5f;
            stalkerDread3DSrc.dopplerLevel = 0f;

            scare2DSrc = rootGo.AddComponent<AudioSource>();
            scare2DSrc.playOnAwake = false;
            scare2DSrc.loop = false;
            scare2DSrc.spatialBlend = 0f;
            scare2DSrc.bypassListenerEffects = true;
        }

        static MeshRenderer AddEyeQuad(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = sharedEyeQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedEyeGlowMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        void ApplyEyeColor(Color col)
        {
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(ColorId, col);
            mpb.SetColor(BaseColorId, col);
            leftEyeRenderer?.SetPropertyBlock(mpb);
            rightEyeRenderer?.SetPropertyBlock(mpb);
        }

        void ApplyModelSurface(Color baseColor, Color emissionColor)
        {
            if (modelRenderers == null) return;
            modelMpb ??= new MaterialPropertyBlock();
            modelMpb.Clear();
            modelMpb.SetColor(BaseColorId, baseColor);
            modelMpb.SetColor(EmissionColorId, emissionColor);
            for (int i = 0; i < modelRenderers.Length; i++)
                if (modelRenderers[i] != null)
                    modelRenderers[i].SetPropertyBlock(modelMpb);
        }

        public void Hide()
        {
            musicBoxStarted = false;
            musicBoxCutOff = false;
            jumpscareJuiceFired = false;
            if (scareFaceLight != null) scareFaceLight.enabled = false;
            if (musicBox3DSrc != null && musicBox3DSrc.isPlaying)
                musicBox3DSrc.Stop();
            if (stalkerDread3DSrc != null && stalkerDread3DSrc.isPlaying)
                stalkerDread3DSrc.Stop();
            if (modelGo != null && !modelGo.activeSelf)
                modelGo.SetActive(true);
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            lastPhase = VoidStrashilkaPhase.Inactive;
            frozenAnimTime = 0f;
            Hide();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                modelGo = null;
                modelRenderers = null;
                modelAnim = null;
                attachEyeBone = null;
                eyesPairGo = null;
                leftEyeRenderer = null;
                rightEyeRenderer = null;
                scareFaceLight = null;
                musicBox3DSrc = null;
                stalkerDread3DSrc = null;
                scare2DSrc = null;
            }
        }

        static void EnsureSharedAssets()
        {
            if (sharedEyeQuadMesh != null && sharedEyeGlowTex != null && sharedEyeGlowMat != null && sharedStalkerDreadClip != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedEyeQuadMesh == null)
            {
                sharedEyeQuadMesh = new Mesh { name = "TohnoVoidStrashilkaEyeQuad", hideFlags = HideFlags.HideAndDontSave };
                sharedEyeQuadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                sharedEyeQuadMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                sharedEyeQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                sharedEyeQuadMesh.RecalculateNormals();
            }

            if (sharedEyeGlowTex == null)
            {
                // 64x64 piercing razor-small pinprick eye: blinding dead-white needle pupil + thin cold blood-crimson iris ring.
                const int s = 64;
                sharedEyeGlowTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidStrashilkaPinprickEyeTex",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var px = new Color[s * s];
                var irisCol = new Color(0.95f, 0.05f, 0.08f, 1f);
                var coreCol = new Color(1.00f, 0.97f, 0.97f, 1f);
                for (int y = 0; y < s; y++)
                {
                    float dy = (y + 0.5f) / s * 2f - 1f;
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float pupilCore = Mathf.Pow(Mathf.Clamp01(1f - r / 0.24f), 1.6f);
                        float irisRing = Mathf.Exp(-Mathf.Pow((r - 0.35f) / 0.11f, 2f));
                        float outerGlint = Mathf.Pow(Mathf.Clamp01(1f - r), 3.6f) * 0.32f;
                        float a = Mathf.Clamp01(pupilCore + irisRing * 0.85f + outerGlint);
                        var rgb = Color.Lerp(irisCol, coreCol, Mathf.Clamp01(pupilCore * 1.40f));
                        px[y * s + x] = new Color(rgb.r, rgb.g, rgb.b, a);
                    }
                }
                sharedEyeGlowTex.SetPixels(px);
                sharedEyeGlowTex.Apply(false, true);
            }

            if (sharedEyeGlowMat == null)
            {
                var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                if (unlit != null)
                {
                    sharedEyeGlowMat = new Material(unlit) { name = "TohnoVoidStrashilkaEyesMat", hideFlags = HideFlags.HideAndDontSave };
                    sharedEyeGlowMat.SetOverrideTag("RenderType", "Transparent");
                    sharedEyeGlowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    sharedEyeGlowMat.EnableKeyword("_BLENDMODE_ADD");
                    if (sharedEyeGlowMat.HasProperty("_BaseMap")) sharedEyeGlowMat.SetTexture("_BaseMap", sharedEyeGlowTex);
                    if (sharedEyeGlowMat.HasProperty("_MainTex")) sharedEyeGlowMat.SetTexture("_MainTex", sharedEyeGlowTex);
                    if (sharedEyeGlowMat.HasProperty("_Surface")) sharedEyeGlowMat.SetFloat("_Surface", 1f);
                    if (sharedEyeGlowMat.HasProperty("_Blend")) sharedEyeGlowMat.SetFloat("_Blend", 2f);
                    if (sharedEyeGlowMat.HasProperty("_SrcBlend")) sharedEyeGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (sharedEyeGlowMat.HasProperty("_DstBlend")) sharedEyeGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
                    if (sharedEyeGlowMat.HasProperty("_SrcBlendAlpha")) sharedEyeGlowMat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    if (sharedEyeGlowMat.HasProperty("_DstBlendAlpha")) sharedEyeGlowMat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                    if (sharedEyeGlowMat.HasProperty("_ZWrite")) sharedEyeGlowMat.SetFloat("_ZWrite", 0f);
                    if (sharedEyeGlowMat.HasProperty("_Cull")) sharedEyeGlowMat.SetFloat("_Cull", (float)CullMode.Off);
                    sharedEyeGlowMat.renderQueue = 3240;
                }
            }

            if (sharedStalkerDreadClip == null)
                sharedStalkerDreadClip = BuildStalkerDreadClip();
        }

        // Seamless 3.0 s oppressive dark infrasound sub-pressure + irregular shallow raspy stalker inhale-exhale loop.
        static AudioClip BuildStalkerDreadClip()
        {
            const int sr = 22050;
            const float dur = 3.0f;
            int len = (int)(sr * dur);
            var buf = new float[len];

            const float twoPi = 2f * Mathf.PI;
            const float fSub1 = 96f / dur;     // 32.0 Hz deep room choke
            const float fSubBeat = 100f / dur; // 33.33 Hz slow 1.33 Hz sub-pressure throb
            const float fSub2 = 144f / dur;    // 48.0 Hz chest rumble
            const float fRes1 = 192f / dur;    // 64.0 Hz hollow throat floor
            const float fRes2 = 285f / dur;    // 95.0 Hz uneasy dark tritone tension
            const float fRasp = 84f / dur;     // 28.0 Hz dry vocal-fry rattle

            uint rng = 0x51C0DE19u;
            float inHi = 0f, inLo = 0f;
            float exHi = 0f, exLo = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng >> 9) / 4194304f) - 1f;

                // Dual bandpass noise: airy cold inhale + damp low-throated raspy exhale.
                inHi += (n - inHi) * 0.24f;
                inLo += (inHi - inLo) * 0.07f;
                float inhaleNoise = inHi - inLo;

                exHi += (n - exHi) * 0.14f;
                exLo += (exHi - exLo) * 0.035f;
                float raspMod = 0.70f + 0.30f * Mathf.Sin(twoPi * fRasp * t);
                float exhaleNoise = (exHi - exLo) * raspMod;

                // Two irregular shallow breaths inside [0.12..2.84 s] (strictly zero at loop seam 0.0 / 3.0 s).
                float inhaleEnv = BreathWindow(t, 0.12f, 0.34f, 0.60f) * 0.85f
                    + BreathWindow(t, 1.66f, 1.84f, 2.06f) * 1.00f;
                float exhaleEnv = BreathWindow(t, 0.70f, 0.92f, 1.38f) * 0.95f
                    + BreathWindow(t, 2.16f, 2.40f, 2.84f) * 1.00f;

                float sub = Mathf.Sin(twoPi * fSub1 * t) * 0.34f
                    + Mathf.Sin(twoPi * fSubBeat * t) * 0.24f
                    + Mathf.Sin(twoPi * fSub2 * t) * 0.16f;
                float throat = (Mathf.Sin(twoPi * fRes1 * t) * 0.08f + Mathf.Sin(twoPi * fRes2 * t) * 0.05f)
                    * (0.65f + 0.35f * Mathf.Sin(twoPi * (2f / dur) * t));
                float breath = inhaleEnv * inhaleNoise * 0.78f + exhaleEnv * exhaleNoise * 0.94f;

                buf[i] = Mathf.Clamp((sub + throat + breath) * 0.86f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create("TohnoVoidStrashilkaDreadLoop", len, 1, sr, stream: false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(buf, 0);
            return clip;
        }

        static float BreathWindow(float t, float start, float peak, float end)
        {
            if (t <= start || t >= end) return 0f;
            float u = t < peak
                ? (t - start) / Mathf.Max(1e-4f, peak - start)
                : (end - t) / Mathf.Max(1e-4f, end - peak);
            return 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(u) * Mathf.PI);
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
            ViewRuntimeUtils.DestroySafe(ref sharedEyeQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedEyeGlowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedEyeGlowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedStalkerDreadClip);
        }
    }
}
