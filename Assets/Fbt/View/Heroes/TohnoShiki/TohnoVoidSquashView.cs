using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders the horror Void Mansion Squash Stalker ("Кабачок" / Big Bob analogue) inside Tohno Shiki's dark Void Trial:
    /// <list type="bullet">
    /// <item><b>Pure Unadorned Monolith</b>: strips festive <c>ChristmasGear</c>/<c>ChristmasLights</c> on the Void
    /// clone so only the brooding scowling PvZ Squash gourd looms through dark gothic corridors (<c>1.28x</c> scale,
    /// ~1.95 m tall to frame doorways ominously without clipping ceilings).</item>
    /// <item><b>Glasses-ON Pitch-Dark Silhouette</b>: looming near-black obsidian mass with a whisper-subtle dark-slate
    /// edge (zero bright X-ray glow!) strictly within <c>baseHorizon + 1.4 m</c>, plus two narrow angry sunken brow-eye
    /// slits that snap open in the dark whenever Squash locks on (<see cref="VoidSquashStage.Looking"/>) or leaps.</item>
    /// <item><b>Mystic Eyes Horror Body</b>: deeply weathered dark olive-slate gothic grading with localized moody
    /// crimson-ember flare only during strike stages, full PvZ squash-and-stretch (<c>Looking</c> ±14° head-cock,
    /// <c>PreLaunch</c> coil, towering <c>Slamming</c> crush arc, <c>Slammed</c> floorboards pancake), and an expanding
    /// floor impact crack/dust ring.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidSquashView
    {
        const string SquashPrefabResourcePath = "Items/Squash";
        const float BaseScale = 1.28f;
        const float StalkHopPeakHeightMeters = 0.85f;
        const float SlamHopPeakHeightMeters = 1.62f;
        const float OutlineExtraRangeMeters = 1.4f;
        const float OutlineBodyHandOffReveal = 0.82f;
        const float BodyMinReveal = 0.04f;
        const float SameFloorToleranceMeters = 1.85f;
        const float ProximityFarMeters = 10.5f;
        const float ProximityNearMeters = 1.8f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        // Pitch-black looming void mass in glasses (ZERO bright gray X-ray glow!) + gothic weathered Eyes-ON body.
        internal static readonly Color OutlineBodyTint = new Color(0.005f, 0.006f, 0.010f, 1f);
        internal static readonly Color OutlineRimIdle = new Color(0.09f, 0.11f, 0.14f, 0.72f);
        internal static readonly Color OutlineRimStrike = new Color(0.24f, 0.04f, 0.04f, 0.88f);
        static readonly Color BodyDarkTint = new Color(0.22f, 0.25f, 0.20f, 1f);
        static readonly Color BodyFullTint = new Color(0.74f, 0.78f, 0.66f, 1f);
        static readonly Color BodyIdleEmber = new Color(0.08f, 0.03f, 0.02f, 1f);
        static readonly Color BodyStrikeEmber = new Color(0.46f, 0.06f, 0.03f, 1f);
        static readonly Color LightIdleColor = new Color(0.44f, 0.34f, 0.22f);
        static readonly Color LightStrikeColor = new Color(0.84f, 0.14f, 0.10f);

        static GameObject cachedSquashPrefab;
        static Mesh sharedEyeQuadMesh;
        static Texture2D sharedShadowTex;
        static Texture2D sharedRingTex;
        static Texture2D sharedBrowEyeTex;
        static Material sharedShadowMat;
        static Material sharedRingMat;
        static Material sharedBrowEyeMat;
        static Material sharedOutlineMat;
        static bool sharedOutlineUsesParticleModel;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        GameObject rootGo;
        Transform visualPivot;
        GameObject bodyRoot;
        Renderer[] bodyRenderers;
        GameObject outlineRoot;
        Renderer[] outlineRenderers;
        GameObject eyesPairGo;
        MeshRenderer leftEyeMr;
        MeshRenderer rightEyeMr;
        MeshRenderer shadowMr;
        MeshRenderer impactRingMr;
        Light squashLight;

        MaterialPropertyBlock bodyMpb;
        MaterialPropertyBlock outlineMpb;
        MaterialPropertyBlock eyeMpb;
        MaterialPropertyBlock shadowMpb;
        MaterialPropertyBlock ringMpb;

        Quaternion smoothedRot = Quaternion.identity;
        bool hasSmoothedRot;
        Vector3 lastGroundPos;
        bool hasLastGroundPos;
        float lookCockSign = 1f;
        VoidSquashStage lastStage;

        public float NearestSquashProximity01 { get; private set; }
        public bool IsSquashStriking { get; private set; }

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
            if (!state.Active || !state.SquashActive)
            {
                NearestSquashProximity01 = 0f;
                IsSquashStriking = false;
                Hide();
                return;
            }

            float wx = state.SquashPosition.X * WorldScale.MetersPerUnit;
            float wz = state.SquashPosition.Y * WorldScale.MetersPerUnit;
            float wy = state.SquashElevationY > 1f
                ? state.SquashElevationY * WorldScale.MetersPerUnit
                : WorldScale.GroundY(wx, wz);
            var groundPos = new Vector3(wx, wy, wz);

            var rel = groundPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            bool sameFloor = Mathf.Abs(rel.y) < SameFloorToleranceMeters;
            var stage = state.SquashStage;
            float stageProg = Mathf.Clamp01(state.SquashStageProgress01);
            bool striking = stage == VoidSquashStage.Looking || stage == VoidSquashStage.PreLaunch || stage == VoidSquashStage.Slamming;
            IsSquashStriking = striking && sameFloor && dist3D < 13.0f;

            if (stage == VoidSquashStage.Looking && lastStage != VoidSquashStage.Looking)
                lookCockSign = -lookCockSign;
            lastStage = stage;

            float prox = sameFloor
                ? 1f - ViewRuntimeUtils.SmoothRange01(ProximityNearMeters, ProximityFarMeters, dist3D)
                : 0f;
            if (IsSquashStriking) prox = Mathf.Max(prox, 0.70f);
            NearestSquashProximity01 = prox;

            // 1. Mystic Eyes full-body visibility (strictly gated on revealAlpha + horizon & wave clip).
            float effHorizon = activeHorizonMeters + escapeLift * 14f;
            float waveClip = 1f - ViewRuntimeUtils.SmoothRange01(waveRadius - 1.8f, waveRadius + 0.5f, dist3D);
            float horFade = 1f - ViewRuntimeUtils.SmoothRange01(effHorizon * 0.48f, effHorizon * 1.15f, dist3D);
            float distVis = Mathf.Clamp01(waveClip * horFade);
            bool showBody = revealAlpha > BodyMinReveal && distVis > 0.02f;

            // 2. Glasses-ON pitch-black dark-mass silhouette (strictly within baseHorizon + 1.4 m, subtle dark edge!).
            float eyesFadeOut = revealAlpha < OutlineBodyHandOffReveal
                ? 1f - ViewRuntimeUtils.SmoothRange01(0.18f, OutlineBodyHandOffReveal, revealAlpha)
                : 0f;
            float outlineMaxRange = baseHorizonMeters + OutlineExtraRangeMeters + (striking ? 1.8f : 0f);
            float outlineDistVis = outlineMaxRange > 0.1f
                ? 1f - ViewRuntimeUtils.SmoothRange01(outlineMaxRange * 0.35f, outlineMaxRange, dist3D)
                : 0f;
            float hop01 = Mathf.Clamp01(state.SquashHop01);
            float ant01 = Mathf.Clamp01(state.SquashAnticipation01);
            float slam01 = Mathf.Clamp01(state.SquashSlamPulse01);
            float breathWave = 0.88f + 0.12f * Mathf.Sin(pulseClock * 2.4f);
            float outlineBaseAlpha = Mathf.Lerp(0.24f, striking ? 0.54f : 0.42f, Mathf.Clamp01(outlineDistVis * 0.80f + slam01 * 0.20f));
            float outlineAlpha = Mathf.Clamp01(outlineBaseAlpha * outlineDistVis * eyesFadeOut * breathWave);
            bool showOutline = outlineAlpha > 0.015f;

            // Angry brow eyes flare sharply in the darkness during Looking / PreLaunch / Slamming!
            float eyeRange = striking ? 11.5f : 6.2f;
            float eyeDistVis = 1f - ViewRuntimeUtils.SmoothRange01(eyeRange * 0.45f, eyeRange, dist3D);
            float browEyeAlpha = striking
                ? Mathf.Clamp01(eyeDistVis * 0.94f)
                : Mathf.Clamp01(eyeDistVis * (showBody ? revealAlpha * 0.34f : outlineDistVis * 0.20f));
            bool showBrowEyes = browEyeAlpha > 0.03f;

            if (!showBody && !showOutline && !showBrowEyes)
            {
                HideVisualOnly();
                lastGroundPos = groundPos;
                hasLastGroundPos = true;
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (parent != null && rootGo.transform.parent != parent)
                rootGo.transform.SetParent(parent, false);
            if (!rootGo.activeSelf)
                rootGo.SetActive(true);

            // 3. Smooth facing toward SquashFacing.
            Vector3 fwd = state.SquashFacing.LengthSquared() > 1e-4f
                ? new Vector3(state.SquashFacing.X, 0f, state.SquashFacing.Y).normalized
                : Vector3.forward;
            var targetRot = Quaternion.LookRotation(fwd, Vector3.up);
            bool relocated = !hasLastGroundPos || (groundPos - lastGroundPos).sqrMagnitude > 16f;
            if (!hasSmoothedRot || relocated || udt <= 0f)
            {
                smoothedRot = targetRot;
                hasSmoothedRot = true;
            }
            else
            {
                smoothedRot = Quaternion.Slerp(smoothedRot, targetRot, Mathf.Clamp01(udt * 15f));
            }
            lastGroundPos = groundPos;
            hasLastGroundPos = true;

            // 4. Full PvZ / Big Bob horror squash-and-stretch + head-cock + towering crush leap!
            float hopY = 0f;
            float sy = 1f;
            float sxz = 1f;
            float tiltZDeg = 0f;
            float tiltXDeg = 0f;

            switch (stage)
            {
                case VoidSquashStage.Looking:
                {
                    // Iconic PvZ "Hm?!" head-cock glaring straight down the corridor!
                    float cock = stageProg < 0.22f ? (stageProg / 0.22f)
                        : stageProg < 0.84f ? 1f
                        : 1f - (stageProg - 0.84f) / 0.16f;
                    float ease = cock * cock * (3f - 2f * cock);
                    tiltZDeg = lookCockSign * 14f * ease;
                    sy = 1f - 0.05f * ease;
                    sxz = 1f + 0.06f * ease;
                    break;
                }
                case VoidSquashStage.PreLaunch:
                {
                    // Deep shuddering spring coil right before launching toward Shiki!
                    float ease = stageProg * stageProg * (3f - 2f * stageProg);
                    sy = Mathf.Lerp(1f, 0.58f, ease);
                    sxz = Mathf.Lerp(1f, 1.32f, ease);
                    tiltZDeg = Mathf.Sin(pulseClock * 42f) * 3.2f * ease;
                    break;
                }
                case VoidSquashStage.Slamming:
                {
                    // Towering ceiling-scraping parabolic crush arc!
                    hopY = hop01 * SlamHopPeakHeightMeters;
                    sy = Mathf.Lerp(0.96f, 1.30f, hop01);
                    sxz = Mathf.Lerp(1.04f, 0.82f, hop01);
                    tiltXDeg = Mathf.Lerp(10f, -6f, stageProg);
                    break;
                }
                case VoidSquashStage.Slammed:
                {
                    // Heavy flattened pancake stuck into the floorboards before peeling back upright.
                    if (stageProg < 0.22f)
                    {
                        float t = stageProg / 0.22f;
                        float ease = 1f - (1f - t) * (1f - t);
                        sxz = Mathf.Lerp(1f, 1.56f, ease);
                        sy = Mathf.Lerp(1f, 0.36f, ease);
                    }
                    else if (stageProg < 0.56f)
                    {
                        float t = (stageProg - 0.22f) / 0.34f;
                        sxz = Mathf.Lerp(1.56f, 1.40f, t);
                        sy = Mathf.Lerp(0.36f, 0.48f, t);
                        tiltZDeg = Mathf.Sin(pulseClock * 24f) * 2.0f * (1f - t);
                    }
                    else
                    {
                        float t = (stageProg - 0.56f) / 0.44f;
                        float ease = t * t * (3f - 2f * t);
                        sxz = Mathf.Lerp(1.40f, 1f, ease);
                        sy = Mathf.Lerp(0.48f, 1f, ease);
                    }
                    break;
                }
                default: // Stalking
                {
                    hopY = hop01 * StalkHopPeakHeightMeters;
                    if (hop01 > 0.001f)
                    {
                        sy = Mathf.Lerp(1f, 1.22f, hop01);
                        sxz = Mathf.Lerp(1f, 0.88f, hop01);
                        tiltXDeg = hop01 * 5.5f;
                    }
                    else
                    {
                        float antEase = ViewRuntimeUtils.SmoothStep01(ant01);
                        float slamEase = slam01 * slam01;
                        sy = Mathf.Lerp(1f, 0.74f, antEase) * Mathf.Lerp(1f, 0.68f, slamEase);
                        sxz = Mathf.Lerp(1f, 1.18f, antEase) * Mathf.Lerp(1f, 1.24f, slamEase);
                        float calm = Mathf.Clamp01(1f - Mathf.Max(antEase, slamEase));
                        float idleBreath = Mathf.Sin(pulseClock * 3.4f) * calm;
                        sy += idleBreath * 0.045f;
                        sxz -= idleBreath * 0.028f;
                    }
                    break;
                }
            }

            Quaternion finalRot = smoothedRot * Quaternion.Euler(tiltXDeg, 0f, tiltZDeg);
            if (visualPivot != null)
            {
                visualPivot.SetPositionAndRotation(new Vector3(groundPos.x, groundPos.y + hopY, groundPos.z), finalRot);
                visualPivot.localScale = new Vector3(BaseScale * sxz, BaseScale * sy, BaseScale * sxz);
            }

            // 5. Layer A: Mystic Eyes horror-weathered full body + localized moody under-glow light.
            if (bodyRoot != null)
            {
                if (bodyRoot.activeSelf != showBody)
                    bodyRoot.SetActive(showBody);
                if (showBody && bodyRenderers != null)
                {
                    float bodyReveal = Mathf.Clamp01(revealAlpha * distVis);
                    float strikeEmberAmt = striking ? 1.0f : (stage == VoidSquashStage.Slammed ? 0.45f : 0.15f);
                    bodyMpb ??= new MaterialPropertyBlock();
                    bodyMpb.Clear();
                    bodyMpb.SetColor(BaseColorId, Color.Lerp(BodyDarkTint, BodyFullTint, bodyReveal));
                    bodyMpb.SetColor(EmissionColorId, Color.Lerp(BodyIdleEmber, BodyStrikeEmber, strikeEmberAmt) * bodyReveal);
                    for (int i = 0; i < bodyRenderers.Length; i++)
                    {
                        if (bodyRenderers[i] != null)
                            bodyRenderers[i].SetPropertyBlock(bodyMpb);
                    }
                }
            }

            if (squashLight != null)
            {
                float lightVis = revealAlpha * distVis;
                bool lightOn = showBody && lightVis > 0.04f;
                squashLight.enabled = lightOn;
                if (lightOn)
                {
                    squashLight.transform.position = new Vector3(groundPos.x, groundPos.y + hopY + 1.05f, groundPos.z) + fwd * 0.52f;
                    squashLight.range = striking ? 4.8f : 3.8f;
                    squashLight.color = striking ? LightStrikeColor : LightIdleColor;
                    float pulse = (0.90f + 0.10f * Mathf.Sin(pulseClock * 7.5f)) + 0.30f * slam01;
                    squashLight.intensity = (striking ? 1.75f : 0.95f) * lightVis * pulse;
                }
            }

            // 6. Layer B: Glasses-ON pitch-dark looming void mass silhouette (zero bright X-ray glow!).
            if (outlineRoot != null)
            {
                if (outlineRoot.activeSelf != showOutline)
                    outlineRoot.SetActive(showOutline);
                if (showOutline && outlineRenderers != null)
                {
                    outlineRoot.transform.localScale = showBody ? Vector3.one * 1.006f : Vector3.one;
                    outlineMpb ??= new MaterialPropertyBlock();
                    ApplyOutlineProperties(outlineMpb, outlineRenderers, striking, outlineAlpha, pulseClock, slam01);
                }
            }

            // 7. Sunken angry brow-eye glints snapping open in the dark on Looking / PreLaunch / Slamming!
            if (eyesPairGo != null)
            {
                if (eyesPairGo.activeSelf != showBrowEyes)
                    eyesPairGo.SetActive(showBrowEyes);
                if (showBrowEyes)
                {
                    // Anchor right beneath Squash's furrowed brow on the front face of Visual.
                    float eyeY = groundPos.y + hopY + 0.96f * BaseScale * sy;
                    float eyeFwd = 0.56f * BaseScale * sxz;
                    Vector3 eyeCenter = new Vector3(groundPos.x, eyeY, groundPos.z) + (finalRot * Vector3.forward) * eyeFwd;
                    eyesPairGo.transform.SetPositionAndRotation(eyeCenter, finalRot);
                    float eyeScale = striking ? 1.25f : 0.85f;
                    var sc = new Vector3(0.095f * eyeScale, 0.042f * eyeScale, 1f);
                    if (leftEyeMr != null) leftEyeMr.transform.localScale = sc;
                    if (rightEyeMr != null) rightEyeMr.transform.localScale = sc;

                    Color eyeCol = striking
                        ? new Color(1.00f, stage == VoidSquashStage.Looking ? 0.78f : 0.28f, 0.14f, browEyeAlpha)
                        : new Color(0.76f, 0.68f, 0.24f, browEyeAlpha);
                    eyeMpb ??= new MaterialPropertyBlock();
                    eyeMpb.Clear();
                    eyeMpb.SetColor(ColorId, eyeCol);
                    eyeMpb.SetColor(BaseColorId, eyeCol);
                    leftEyeMr?.SetPropertyBlock(eyeMpb);
                    rightEyeMr?.SetPropertyBlock(eyeMpb);
                }
            }

            // 8. Grounded obsidian contact-shadow oval + expanding floor impact shock ring on Slam!
            float shadowVis = Mathf.Max(showBody ? revealAlpha * distVis : 0f, showOutline ? outlineDistVis * eyesFadeOut : 0f);
            if (shadowMr != null)
            {
                bool showShadow = shadowVis > 0.02f;
                if (shadowMr.gameObject.activeSelf != showShadow)
                    shadowMr.gameObject.SetActive(showShadow);
                if (showShadow)
                {
                    float hopScale = Mathf.Lerp(1.0f, 0.62f, hop01);
                    float squishBoost = 1.0f + 0.16f * ant01 + 0.26f * slam01 + (stage == VoidSquashStage.Slammed ? 0.22f : 0f);
                    float diam = 1.95f * hopScale * squishBoost;
                    shadowMr.transform.position = new Vector3(groundPos.x, groundPos.y + 0.035f, groundPos.z);
                    shadowMr.transform.localScale = new Vector3(diam, 1f, diam * 0.92f);

                    float weightAlpha = Mathf.Lerp(0.28f, 0.50f, Mathf.Clamp01((1f - hop01 * 0.55f) * (0.76f + 0.24f * slam01)));
                    shadowMpb ??= new MaterialPropertyBlock();
                    shadowMpb.Clear();
                    var shadowCol = new Color(0.008f, 0.010f, 0.014f, Mathf.Clamp01(weightAlpha * shadowVis));
                    shadowMpb.SetColor(ColorId, shadowCol);
                    shadowMpb.SetColor(BaseColorId, shadowCol);
                    shadowMr.SetPropertyBlock(shadowMpb);
                }
            }

            if (impactRingMr != null)
            {
                bool showRing = slam01 > 0.02f && shadowVis > 0.04f;
                if (impactRingMr.gameObject.activeSelf != showRing)
                    impactRingMr.gameObject.SetActive(showRing);
                if (showRing)
                {
                    float expand = 1f - slam01;
                    float ringDiam = Mathf.Lerp(1.4f, stage == VoidSquashStage.Slammed ? 4.4f : 2.8f, expand);
                    impactRingMr.transform.position = new Vector3(groundPos.x, groundPos.y + 0.048f, groundPos.z);
                    impactRingMr.transform.localScale = new Vector3(ringDiam, 1f, ringDiam);
                    ringMpb ??= new MaterialPropertyBlock();
                    ringMpb.Clear();
                    var ringCol = stage == VoidSquashStage.Slammed
                        ? new Color(0.92f, 0.18f, 0.16f, slam01 * 0.82f * shadowVis)
                        : new Color(0.48f, 0.54f, 0.66f, slam01 * 0.44f * shadowVis);
                    ringMpb.SetColor(ColorId, ringCol);
                    ringMpb.SetColor(BaseColorId, ringCol);
                    impactRingMr.SetPropertyBlock(ringMpb);
                }
            }
        }

        void HideVisualOnly()
        {
            if (squashLight != null) squashLight.enabled = false;
            if (bodyRoot != null && bodyRoot.activeSelf) bodyRoot.SetActive(false);
            if (outlineRoot != null && outlineRoot.activeSelf) outlineRoot.SetActive(false);
            if (eyesPairGo != null && eyesPairGo.activeSelf) eyesPairGo.SetActive(false);
            if (shadowMr != null && shadowMr.gameObject.activeSelf) shadowMr.gameObject.SetActive(false);
            if (impactRingMr != null && impactRingMr.gameObject.activeSelf) impactRingMr.gameObject.SetActive(false);
            if (rootGo != null && rootGo.activeSelf) rootGo.SetActive(false);
        }

        public void Hide()
        {
            NearestSquashProximity01 = 0f;
            IsSquashStriking = false;
            hasSmoothedRot = false;
            hasLastGroundPos = false;
            lastStage = VoidSquashStage.Stalking;
            HideVisualOnly();
        }

        public void Reset(bool destroyImmediate)
        {
            Hide();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                visualPivot = null;
                bodyRoot = null;
                bodyRenderers = null;
                outlineRoot = null;
                outlineRenderers = null;
                eyesPairGo = null;
                leftEyeMr = null;
                rightEyeMr = null;
                shadowMr = null;
                impactRingMr = null;
                squashLight = null;
            }
        }

        void EnsureBuilt(Transform parent)
        {
            if (rootGo != null) return;
            EnsureSharedAssets();
            var prefab = ResolveSquashPrefab();
            if (prefab == null) return;

            rootGo = new GameObject("TohnoVoidSquashStalker") { hideFlags = HideFlags.DontSave };
            if (parent != null)
                rootGo.transform.SetParent(parent, false);

            var pivotGo = new GameObject("VisualPivot") { hideFlags = HideFlags.DontSave };
            pivotGo.transform.SetParent(rootGo.transform, false);
            visualPivot = pivotGo.transform;

            // Full Mystic Eyes body clone (pure brooding Squash gourd, festive holiday props stripped!).
            bodyRoot = UnityEngine.Object.Instantiate(prefab, visualPivot, false);
            bodyRoot.name = "SquashBody";
            bodyRoot.hideFlags = HideFlags.DontSave;
            bodyRoot.transform.localPosition = Vector3.zero;
            bodyRoot.transform.localRotation = Quaternion.identity;
            bodyRoot.transform.localScale = Vector3.one;
            StripRuntimeAndFestiveChildren(bodyRoot);
            bodyRenderers = bodyRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            bodyRoot.SetActive(false);

            // Glasses-ON pitch-black looming silhouette clone (pure gourd only).
            outlineRoot = BuildOutlineClone(prefab, visualPivot, "SquashOutline", out outlineRenderers);

            // Angry furrowed brow-eye slits snapping open in the dark during Looking / Slamming!
            eyesPairGo = BuildBrowEyesRig(rootGo.transform, "SquashBrowEyes", 0.145f, out leftEyeMr, out rightEyeMr);

            // Grounded contact shadow oval + floor impact shockwave ring.
            var quadMesh = ViewRuntimeUtils.GetUnitQuadXZ();
            shadowMr = BuildContactShadowQuad(rootGo.transform, "SquashContactShadow");
            if (quadMesh != null && sharedRingMat != null)
            {
                var ringGo = new GameObject("SquashImpactRing") { hideFlags = HideFlags.DontSave };
                ringGo.transform.SetParent(rootGo.transform, false);
                ringGo.transform.localRotation = Quaternion.identity;
                ringGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                impactRingMr = ringGo.AddComponent<MeshRenderer>();
                impactRingMr.sharedMaterial = sharedRingMat;
                impactRingMr.shadowCastingMode = ShadowCastingMode.Off;
                impactRingMr.receiveShadows = false;
                ringGo.SetActive(false);
            }

            // Localized moody Point Light illuminating the looming gourd down dark corridors.
            var lightGo = new GameObject("SquashPointLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(rootGo.transform, false);
            squashLight = lightGo.AddComponent<Light>();
            squashLight.type = LightType.Point;
            squashLight.range = 4.2f;
            squashLight.intensity = 0f;
            squashLight.color = LightIdleColor;
            squashLight.shadows = LightShadows.None;
            squashLight.enabled = false;
        }

        internal static GameObject BuildOutlineClone(GameObject prefab, Transform parent, string name, out Renderer[] renderers)
        {
            renderers = null;
            EnsureSharedAssets();
            if (prefab == null || sharedOutlineMat == null) return null;
            var clone = UnityEngine.Object.Instantiate(prefab, parent, false);
            clone.name = name;
            clone.hideFlags = HideFlags.DontSave;
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;
            StripRuntimeAndFestiveChildren(clone);
            renderers = clone.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int matCount = Mathf.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                if (matCount == 1)
                {
                    r.sharedMaterial = sharedOutlineMat;
                }
                else
                {
                    var mats = new Material[matCount];
                    for (int m = 0; m < matCount; m++) mats[m] = sharedOutlineMat;
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            clone.SetActive(false);
            return clone;
        }

        internal static GameObject BuildBrowEyesRig(Transform parent, string name, float halfSpacing, out MeshRenderer leftEye, out MeshRenderer rightEye)
        {
            leftEye = null;
            rightEye = null;
            EnsureSharedAssets();
            if (sharedEyeQuadMesh == null || sharedBrowEyeMat == null) return null;
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            leftEye = BuildEyeQuad(go.transform, "LeftBrowEye", new Vector3(-halfSpacing, 0f, 0f), -16f);
            rightEye = BuildEyeQuad(go.transform, "RightBrowEye", new Vector3(halfSpacing, 0f, 0f), 16f);
            go.SetActive(false);
            return go;
        }

        internal static MeshRenderer BuildContactShadowQuad(Transform parent, string name)
        {
            EnsureSharedAssets();
            var quadMesh = ViewRuntimeUtils.GetUnitQuadXZ();
            if (quadMesh == null || sharedShadowMat == null) return null;
            var shadowGo = new GameObject(name) { hideFlags = HideFlags.DontSave };
            shadowGo.transform.SetParent(parent, false);
            shadowGo.transform.localRotation = Quaternion.identity;
            shadowGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var mr = shadowGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedShadowMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            shadowGo.SetActive(false);
            return mr;
        }

        internal static void ApplyOutlineProperties(
            MaterialPropertyBlock mpb,
            Renderer[] renderers,
            bool striking,
            float outlineAlpha,
            float pulseClock,
            float slamPulse01,
            Color? rimIdleOverride = null,
            Color? rimStrikeOverride = null)
        {
            if (mpb == null || renderers == null) return;
            mpb.Clear();
            if (sharedOutlineUsesParticleModel)
            {
                mpb.SetColor(TintId, OutlineBodyTint);
                var rimBase = striking
                    ? (rimStrikeOverride ?? OutlineRimStrike)
                    : (rimIdleOverride ?? OutlineRimIdle);
                float rimBoost = 0.88f + 0.12f * Mathf.Sin(pulseClock * 3.0f) + 0.16f * slamPulse01;
                mpb.SetColor(GlowColorId, new Color(
                    rimBase.r * rimBoost,
                    rimBase.g * rimBoost,
                    rimBase.b * rimBoost,
                    Mathf.Clamp01(rimBase.a * rimBoost)));
                mpb.SetFloat(AlphaId, outlineAlpha);
            }
            else
            {
                var fallbackCol = new Color(0.03f, 0.04f, 0.05f, outlineAlpha);
                mpb.SetColor(ColorId, fallbackCol);
                mpb.SetColor(BaseColorId, fallbackCol);
            }
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].SetPropertyBlock(mpb);
            }
        }

        static MeshRenderer BuildEyeQuad(Transform parent, string name, Vector3 localPos, float slantDeg)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, slantDeg);
            go.AddComponent<MeshFilter>().sharedMesh = sharedEyeQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedBrowEyeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        internal static void StripRuntimeAndFestiveChildren(GameObject clone)
        {
            if (clone == null) return;
            foreach (var c in clone.GetComponentsInChildren<Collider>(true))
                ViewRuntimeUtils.DestroySafe(c);
            foreach (var l in clone.GetComponentsInChildren<Light>(true))
                ViewRuntimeUtils.DestroySafe(l);
            foreach (var a in clone.GetComponentsInChildren<AudioSource>(true))
                ViewRuntimeUtils.DestroySafe(a);
            // Strip bright festive Santa hat / fairy lights ONLY on the horror Void Mansion clone (never touches Fuyuki prefab!).
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == clone.transform) continue;
                if (t.name.IndexOf("Christmas", StringComparison.OrdinalIgnoreCase) >= 0)
                    ViewRuntimeUtils.DestroySafe(t.gameObject);
            }
        }

        internal static GameObject ResolveSquashPrefab() =>
            cachedSquashPrefab != null
                ? cachedSquashPrefab
                : (cachedSquashPrefab = Resources.Load<GameObject>(SquashPrefabResourcePath));

        internal static void EnsureSharedAssets()
        {
            if (sharedOutlineMat != null && sharedShadowMat != null && sharedShadowTex != null
                && sharedRingMat != null && sharedBrowEyeMat != null && sharedEyeQuadMesh != null)
                return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedEyeQuadMesh == null)
            {
                sharedEyeQuadMesh = new Mesh { name = "TohnoVoidSquashEyeQuad", hideFlags = HideFlags.HideAndDontSave };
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

            if (sharedOutlineMat == null)
            {
                var pmShader = ViewRuntimeUtils.ResolveShader(null, "Fbt/ParticleModel", null);
                if (pmShader != null)
                {
                    sharedOutlineUsesParticleModel = true;
                    sharedOutlineMat = new Material(pmShader)
                    {
                        name = "TohnoVoidSquashOutlineMat",
                        hideFlags = HideFlags.HideAndDontSave,
                        enableInstancing = true,
                    };
                    sharedOutlineMat.EnableKeyword("_MODE_TEXTURED");
                    sharedOutlineMat.SetColor("_ColorTint", Color.white);
                    sharedOutlineMat.SetFloat("_TexAlpha", 0f);
                    sharedOutlineMat.SetFloat("_Opacity", 1f);
                    sharedOutlineMat.SetFloat("_SrcBlend", (float)BlendMode.One);
                    sharedOutlineMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    sharedOutlineMat.SetFloat("_ZWrite", 0f);
                    sharedOutlineMat.SetFloat("_Cull", (float)CullMode.Back);
                    sharedOutlineMat.renderQueue = (int)RenderQueue.Transparent;
                    sharedOutlineMat.SetShaderPassEnabled("SRPDefaultUnlit", true);
                }
                else
                {
                    sharedOutlineUsesParticleModel = false;
                    var fallback = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                    if (fallback != null)
                    {
                        sharedOutlineMat = new Material(fallback)
                        {
                            name = "TohnoVoidSquashOutlineFallbackMat",
                            hideFlags = HideFlags.HideAndDontSave,
                        };
                        sharedOutlineMat.SetOverrideTag("RenderType", "Transparent");
                        sharedOutlineMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        if (sharedOutlineMat.HasProperty("_Surface")) sharedOutlineMat.SetFloat("_Surface", 1f);
                        if (sharedOutlineMat.HasProperty("_Blend")) sharedOutlineMat.SetFloat("_Blend", 0f);
                        if (sharedOutlineMat.HasProperty("_SrcBlend")) sharedOutlineMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        if (sharedOutlineMat.HasProperty("_DstBlend")) sharedOutlineMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        if (sharedOutlineMat.HasProperty("_ZWrite")) sharedOutlineMat.SetFloat("_ZWrite", 0f);
                        sharedOutlineMat.renderQueue = (int)RenderQueue.Transparent;
                    }
                }
            }

            if (sharedShadowTex == null)
            {
                const int s = 64;
                sharedShadowTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidSquashShadowTex",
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
                        float edge = 1f - ViewRuntimeUtils.SmoothRange01(0.18f, 0.96f, r);
                        px[y * s + x] = new Color(1f, 1f, 1f, edge * edge);
                    }
                }
                sharedShadowTex.SetPixels(px);
                sharedShadowTex.Apply(false, true);
            }

            if (sharedRingTex == null)
            {
                const int s = 96;
                sharedRingTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidSquashImpactRingTex",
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
                        float jagged = 0.04f * Mathf.Sin(ang * 9f) + 0.025f * Mathf.Cos(ang * 17f);
                        float band = 1f - ViewRuntimeUtils.SmoothRange01(0.02f, 0.16f, Mathf.Abs((r + jagged) - 0.78f));
                        float crackRay = Mathf.Pow(Mathf.Clamp01(Mathf.Abs(Mathf.Sin(ang * 6f))), 10f)
                            * ViewRuntimeUtils.SmoothRange01(0.32f, 0.72f, r)
                            * (1f - ViewRuntimeUtils.SmoothRange01(0.78f, 0.96f, r));
                        px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(band * 0.85f + crackRay * 0.45f));
                    }
                }
                sharedRingTex.SetPixels(px);
                sharedRingTex.Apply(false, true);
            }

            if (sharedBrowEyeTex == null)
            {
                const int w = 64, h = 32;
                sharedBrowEyeTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidSquashBrowEyeTex",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float dy = (y + 0.5f) / h * 2f - 1f;
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f) / w * 2f - 1f;
                        // Heavy scowling flat-top glare slit (cut off across top like angry eyebrows!).
                        float topClip = dy > 0.15f ? 0f : 1f;
                        float d = Mathf.Sqrt(dx * dx * 1.35f + (dy + 0.18f) * (dy + 0.18f) * 5.2f);
                        float slit = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f) * topClip;
                        float pupil = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx * 8.0f + (dy + 0.16f) * (dy + 0.16f) * 9.5f)), 2.0f) * topClip;
                        float a = Mathf.Clamp01(slit * 0.85f + pupil * 0.95f);
                        float wh = Mathf.Clamp01(pupil * 1.2f);
                        px[y * w + x] = new Color(1f, Mathf.Lerp(0.75f, 1f, wh), Mathf.Lerp(0.45f, 1f, wh), a);
                    }
                }
                sharedBrowEyeTex.SetPixels(px);
                sharedBrowEyeTex.Apply(false, true);
            }

            var shadowShader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default", "Universal Render Pipeline/Unlit");
            if (shadowShader != null)
            {
                sharedShadowMat ??= new Material(shadowShader)
                {
                    name = "TohnoVoidSquashShadowMat",
                    hideFlags = HideFlags.HideAndDontSave,
                    mainTexture = sharedShadowTex,
                    renderQueue = 3012,
                };
                sharedRingMat ??= new Material(shadowShader)
                {
                    name = "TohnoVoidSquashRingMat",
                    hideFlags = HideFlags.HideAndDontSave,
                    mainTexture = sharedRingTex,
                    renderQueue = 3014,
                };
            }

            if (sharedBrowEyeMat == null)
            {
                var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                if (unlit != null)
                {
                    sharedBrowEyeMat = new Material(unlit) { name = "TohnoVoidSquashBrowEyeMat", hideFlags = HideFlags.HideAndDontSave };
                    sharedBrowEyeMat.SetOverrideTag("RenderType", "Transparent");
                    sharedBrowEyeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    sharedBrowEyeMat.EnableKeyword("_BLENDMODE_ADD");
                    if (sharedBrowEyeMat.HasProperty("_BaseMap")) sharedBrowEyeMat.SetTexture("_BaseMap", sharedBrowEyeTex);
                    if (sharedBrowEyeMat.HasProperty("_MainTex")) sharedBrowEyeMat.SetTexture("_MainTex", sharedBrowEyeTex);
                    if (sharedBrowEyeMat.HasProperty("_Surface")) sharedBrowEyeMat.SetFloat("_Surface", 1f);
                    if (sharedBrowEyeMat.HasProperty("_Blend")) sharedBrowEyeMat.SetFloat("_Blend", 2f);
                    if (sharedBrowEyeMat.HasProperty("_SrcBlend")) sharedBrowEyeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (sharedBrowEyeMat.HasProperty("_DstBlend")) sharedBrowEyeMat.SetFloat("_DstBlend", (float)BlendMode.One);
                    if (sharedBrowEyeMat.HasProperty("_ZWrite")) sharedBrowEyeMat.SetFloat("_ZWrite", 0f);
                    if (sharedBrowEyeMat.HasProperty("_Cull")) sharedBrowEyeMat.SetFloat("_Cull", (float)CullMode.Off);
                    sharedBrowEyeMat.renderQueue = 3236;
                }
            }
        }

        public static void DisposeSharedAssets()
        {
            cachedSquashPrefab = null;
            sharedOutlineUsesParticleModel = false;
            ViewRuntimeUtils.DestroySafe(ref sharedEyeQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedOutlineMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShadowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBrowEyeMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShadowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRingTex);
            ViewRuntimeUtils.DestroySafe(ref sharedBrowEyeTex);
        }
    }
}
