using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders BOTH spectral clone populations inside Tohno's abandoned Void Mansion using shared
    /// <see cref="TohnoComboCloneRig"/>:
    /// <list type="bullet">
    /// <item><b>Hostile Nanaya Phantoms</b> (<c>qiye1.fbx</c>): solitary walking pitch-obsidian shadow-ink
    /// apparitions with cold silver-crimson silhouette rims, <c>head ref</c>-locked piercing slanted crimson
    /// eye-slits peering out of the dark, <c>Right Hand Ref</c>-locked Nanatsu-Yoru knife blade glints,
    /// <c>walk</c> animation, and subtle trailing shadow afterimages as they cross corridors.</item>
    /// <item><b>Guiding Tohno Memory-Echoes</b> (<c>Toono shiki2.mdx</c>): benevolent, whisper-faint school-uniform
    /// Tohno silhouettes appearing ahead of Shiki under Mystic Eyes to hint which direction to search.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidPhantomView
    {
        const string MdxPhantomCut = "war3mapimported/re211.mdx";
        const string MdxPhantomSparks = "war3mapimported/qqqqq.mdx";
        const int MaxAfterimages = 3;
        const float WalkAfterimageInterval = 0.38f;

        static readonly string[] SfxPhantomHitVoices =
        {
            "TohnoShiki/QY-T",      // "Saa... koroshiaou"
            "TohnoShiki/QY_YX_W2",  // "Ososugirun da yo"
            "TohnoShiki/QY_YX_R42", // "Ore ga moraiukeru"
        };
        static readonly string[] SfxPhantomHitSlashes =
        {
            "TohnoShiki/QY-FKJ",
            "TohnoShiki/214-KJ",
        };

        const float WalkClipLengthFallback = 0.80f;

        // Stark obsidian-void assassin core + crisp moonlight-ash -> blood-crimson rim (never murky brown mud).
        static readonly Color PhantomBodyTint = new Color(0.010f, 0.008f, 0.016f, 1f);
        static readonly Color PhantomGlowCold = new Color(0.28f, 0.26f, 0.40f, 1f);
        static readonly Color PhantomGlowClose = new Color(0.46f, 0.028f, 0.052f, 1f);
        static readonly Color AfterimageBodyTint = new Color(0.010f, 0.008f, 0.016f, 1f);
        static readonly Color AfterimageGlow = new Color(0.42f, 0.022f, 0.042f, 1f);

        // Whisper-faint translucent moonlit palettes for Guiding Tohno Echoes.
        static readonly Color GuideShardTint = new Color(0.48f, 0.68f, 0.80f, 1f);
        static readonly Color GuideShardGlow = new Color(0.14f, 0.42f, 0.62f, 1f);
        static readonly Color GuideShardPool = new Color(0.18f, 0.50f, 0.68f, 1f);
        static readonly Color GuideKeyTint = new Color(0.68f, 0.60f, 0.42f, 1f);
        static readonly Color GuideKeyGlow = new Color(0.48f, 0.36f, 0.14f, 1f);
        static readonly Color GuideKeyPool = new Color(0.56f, 0.42f, 0.16f, 1f);
        static readonly Color GuideExitTint = new Color(0.58f, 0.72f, 0.78f, 1f);
        static readonly Color GuideExitGlow = new Color(0.26f, 0.52f, 0.64f, 1f);
        static readonly Color GuideExitPool = new Color(0.30f, 0.58f, 0.68f, 1f);

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static Mesh sharedQuadMeshLocal;
        static Texture2D sharedEyeTex;
        static Texture2D sharedBladeTex;
        static Material sharedEyeMat;
        static Material sharedBladeMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        struct AfterimageSlot
        {
            public TohnoComboCloneRig Rig;
            public float Remaining;
            public float Duration;
        }

        readonly VoidPhantomViewState[] phantomBuf = new VoidPhantomViewState[TohnoVoidTrial.MaxPhantoms];
        readonly TohnoComboCloneRig[] phantomRigs = new TohnoComboCloneRig[TohnoVoidTrial.MaxPhantoms];
        readonly Transform[] phantomHeadBones = new Transform[TohnoVoidTrial.MaxPhantoms];
        readonly Transform[] phantomHandBones = new Transform[TohnoVoidTrial.MaxPhantoms];
        readonly Quaternion[] smoothedRots = new Quaternion[TohnoVoidTrial.MaxPhantoms];
        readonly bool[] hasSmoothedRot = new bool[TohnoVoidTrial.MaxPhantoms];
        readonly float[] afterimageTimers = new float[TohnoVoidTrial.MaxPhantoms];
        readonly MeshRenderer[] poolRenderers = new MeshRenderer[TohnoVoidTrial.MaxPhantoms];
        readonly GameObject[] eyePairs = new GameObject[TohnoVoidTrial.MaxPhantoms];
        readonly MeshRenderer[] leftEyeRenderers = new MeshRenderer[TohnoVoidTrial.MaxPhantoms];
        readonly MeshRenderer[] rightEyeRenderers = new MeshRenderer[TohnoVoidTrial.MaxPhantoms];
        readonly MeshRenderer[] bladeGlintRenderers = new MeshRenderer[TohnoVoidTrial.MaxPhantoms];
        readonly Light[] phantomLights = new Light[TohnoVoidTrial.MaxConcurrentActivePhantoms];
        readonly AfterimageSlot[] afterimages = new AfterimageSlot[MaxAfterimages];

        public float NearestNanayaProximity01 { get; private set; }

        readonly VoidGuideEchoViewState[] guideBuf = new VoidGuideEchoViewState[TohnoVoidTrial.MaxGuideEchoes];
        readonly TohnoComboCloneRig[] guideRigs = new TohnoComboCloneRig[TohnoVoidTrial.MaxGuideEchoes];
        readonly Quaternion[] guideSmoothedRots = new Quaternion[TohnoVoidTrial.MaxGuideEchoes];
        readonly bool[] hasGuideSmoothedRot = new bool[TohnoVoidTrial.MaxGuideEchoes];
        readonly MeshRenderer[] guidePoolRenderers = new MeshRenderer[TohnoVoidTrial.MaxGuideEchoes];

        MaterialPropertyBlock propBlock;
        MaterialPropertyBlock eyePropBlock;
        MaterialPropertyBlock bladePropBlock;
        GameObject poolsRoot;
        GameObject eyesRoot;
        GameObject bladesRoot;
        string cachedWalkClip;
        float cachedWalkLength = WalkClipLengthFallback;
        string cachedTohnoWalkClip;
        float cachedTohnoWalkLength = WalkClipLengthFallback;
        string cachedTohnoStandClip;
        int afterimageCursor;
        int phantomHitVoiceIndex;
        bool phantomHitSlashToggle;

        public void Step(
            UnitViews owner,
            Transform parent,
            Mesh sharedQuadMesh,
            Material sharedHaloMat,
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float horizonMeters,
            float waveRadius,
            float escapeLift,
            float pulseClock,
            float udt)
        {
            if (owner == null || unit == null || provider == null || (revealAlpha <= 0.004f && baseHorizonMeters <= 0.05f))
            {
                HideAll();
                return;
            }

            float effHorizon = horizonMeters + escapeLift * 14f;

            StepAfterimages(udt);
            StepNanayaPhantoms(owner, parent, sharedQuadMesh, sharedHaloMat, unit, provider, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock, udt);
            StepGuideTohnoEchoes(owner, parent, sharedQuadMesh, sharedHaloMat, unit, provider, heroWorld, revealAlpha, effHorizon, waveRadius, pulseClock, udt);
        }

        void StepNanayaPhantoms(
            UnitViews owner,
            Transform parent,
            Mesh sharedQuadMesh,
            Material sharedHaloMat,
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float effHorizon,
            float waveRadius,
            float pulseClock,
            float udt)
        {
            int count = provider.CopyVoidPhantoms(unit, phantomBuf);
            var qiyePrefab = count > 0 ? owner.ResolveTohnoShikiModel(1) : null;
            NearestNanayaProximity01 = 0f;
            if (count <= 0 || qiyePrefab == null)
            {
                HideAllPhantoms();
                return;
            }

            EnsureSharedOverlayAssets();
            var cam = HudChrome.MainCamera ?? Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : (heroWorld + Vector3.up * 1.64f);

            int usedLights = 0;
            for (int i = 0; i < TohnoVoidTrial.MaxPhantoms; i++)
            {
                if (i >= count || !phantomBuf[i].Active)
                {
                    HideSlot(i);
                    continue;
                }

                ref readonly var p = ref phantomBuf[i];
                var worldPos = WorldScale.ToWorld(p.Position);
                var rel = worldPos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                bool sameFloor = Mathf.Abs(rel.y) <= 1.85f;
                float closeHeat = 1f - SmoothEdge(2.0f, 8.5f, dist3D);

                // Body silhouette: readable in Eyes ON and emerging ominously inside the 5 m glasses gloom.
                float baseVis = baseHorizonMeters > 0.05f
                    ? (1f - SmoothEdge(baseHorizonMeters * 0.25f, baseHorizonMeters * 1.24f, dist3D)) * 0.80f
                    : 0f;
                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.5f, dist3D);
                float horFade = 1f - SmoothEdge(effHorizon * 0.52f, effHorizon * 1.18f, dist3D);
                float lifeIn = SmoothEdge(0f, 0.28f, p.Age);
                float lifeOut = p.Duration > 0.5f ? (1f - SmoothEdge(p.Duration - 0.50f, p.Duration, p.Age)) : 1f;
                float flicker = 0.91f + 0.09f * Mathf.Sin(pulseClock * 13.0f + i * 2.41f);
                float alpha = Mathf.Clamp01(Mathf.Max(baseVis, revealAlpha * waveClip * horFade) * lifeIn * lifeOut * flicker);

                // Piercing eye-slits emerge slightly BEFORE his body in dark hallways when he walks toward Shiki.
                float eyeVis = (1f - SmoothEdge(5.2f, 9.5f, dist3D)) * lifeIn * lifeOut;
                float effectiveEyeAlpha = Mathf.Clamp01(Mathf.Max(alpha, eyeVis * (0.55f + 0.30f * closeHeat)));

                if (alpha <= 0.02f && effectiveEyeAlpha <= 0.04f)
                {
                    HideSlot(i);
                    continue;
                }

                if (sameFloor)
                {
                    float prox = (1f - SmoothEdge(1.8f, 9.0f, dist3D)) * 0.65f;
                    if (prox > NearestNanayaProximity01) NearestNanayaProximity01 = prox;
                }

                var rig = EnsurePhantomRig(i, qiyePrefab);
                if (rig?.Root == null) continue;

                Vector3 fwd = p.Facing.LengthSquared() > 1e-4f
                    ? new Vector3(p.Facing.X, 0f, p.Facing.Y).normalized
                    : Vector3.forward;

                Quaternion rot = StepSmoothedRot(ref smoothedRots[i], ref hasSmoothedRot[i], fwd, udt);
                string sampledClip = cachedWalkClip;
                float walkTime = Mathf.Repeat(p.AnimPhase * cachedWalkLength, Mathf.Max(0.05f, cachedWalkLength));
                if (dist3D > 5.2f || revealAlpha < 0.35f)
                    walkTime = Mathf.Floor(walkTime * 16f) / 16f;
                float sampledTime = walkTime;
                rig.Sample(sampledClip, sampledTime);

                // Position root BEFORE reading bone transforms so head ref & Right Hand Ref report exact live coordinates.
                rig.Root.transform.SetPositionAndRotation(worldPos, rot);

                if (alpha > 0.02f)
                {
                    if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                    Color glow = Color.Lerp(PhantomGlowCold, PhantomGlowClose, Mathf.Clamp01(0.18f + closeHeat * 0.68f));
                    rig.SetTintedAlpha(alpha, PhantomBodyTint, glow, depthPrepass: true, forceFadeMaterial: true);
                }
                else if (rig.Root.activeSelf)
                {
                    rig.Root.SetActive(false);
                }

                // Occasional faint ghostly shadow trail as he walks past within mid-range.
                if (alpha > 0.32f && dist3D <= 12.5f && udt > 0f)
                {
                    afterimageTimers[i] -= udt;
                    if (afterimageTimers[i] <= 0f)
                    {
                        afterimageTimers[i] = WalkAfterimageInterval;
                        SpawnAfterimage(qiyePrefab, parent, worldPos, rot, sampledClip, sampledTime, 0.22f);
                    }
                }
                else
                {
                    afterimageTimers[i] = 0.08f;
                }

                // 1) Piercing slanted crimson eye-slits locked directly onto qiye1's `head ref` bone (camera-facing).
                var headBone = phantomHeadBones[i];
                Vector3 toCamFlat = camPos - worldPos;
                toCamFlat.y = 0f;
                Vector3 towardCam = toCamFlat.sqrMagnitude > 1e-4f ? toCamFlat.normalized : fwd;
                bool facingCam = Vector3.Dot(fwd, towardCam) > -0.15f;
                if (facingCam)
                {
                    Vector3 eyeWorld = headBone != null
                        ? headBone.position + towardCam * 0.24f + Vector3.up * 0.02f
                        : worldPos + Vector3.up * 1.54f + towardCam * 0.30f;
                    Quaternion faceCamRot = Quaternion.LookRotation(towardCam, Vector3.up);
                    float glare = Mathf.Lerp(0.78f, 0.96f, closeHeat);
                    Color eyeCol = new Color(1.00f, Mathf.Lerp(0.18f, 0.42f, closeHeat), Mathf.Lerp(0.22f, 0.46f, closeHeat), effectiveEyeAlpha * glare);
                    UpdateEyePair(i, parent, eyeWorld, faceCamRot, 1.00f, eyeCol);
                }
                else if (eyePairs[i] != null && eyePairs[i].activeSelf)
                {
                    eyePairs[i].SetActive(false);
                }

                // 2) Subtle Nanatsu-Yoru knife blade specular gleam locked onto qiye1's `Right Hand Ref` bone.
                var handBone = phantomHandBones[i];
                float bladeVis = Mathf.Clamp01(Mathf.Max(alpha, effectiveEyeAlpha * 0.65f));
                if (bladeVis > 0.10f)
                {
                    Vector3 bladePos = handBone != null
                        ? handBone.position + fwd * 0.14f
                        : worldPos + Vector3.up * 0.98f + fwd * 0.28f;
                    float bladeFlicker = 0.42f + 0.58f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(pulseClock * 3.4f + i * 2.2f), 3f);
                    float bladeAlpha = bladeVis * (0.34f + 0.30f * closeHeat) * bladeFlicker;
                    Color bladeCol = new Color(0.76f, 0.86f, 0.96f, bladeAlpha * 0.80f);
                    UpdateBladeGlint(i, parent, bladePos, camPos, 0.25f, bladeCol);
                }
                else if (bladeGlintRenderers[i] != null && bladeGlintRenderers[i].gameObject.activeSelf)
                {
                    bladeGlintRenderers[i].gameObject.SetActive(false);
                }

                // 3) Tight subtle dark-slate/crimson rim PointLight (barely paints the corridor doorframe he crosses).
                if (usedLights < phantomLights.Length && alpha > 0.08f && dist3D <= Mathf.Max(baseHorizonMeters, effHorizon) + 5.0f)
                {
                    var pl = EnsurePhantomLight(usedLights++, parent);
                    if (pl != null)
                    {
                        pl.enabled = true;
                        pl.transform.position = worldPos + Vector3.up * 1.25f + fwd * 0.25f;
                        pl.color = Color.Lerp(new Color(0.46f, 0.52f, 0.72f), new Color(0.84f, 0.05f, 0.09f), closeHeat * 0.75f);
                        pl.range = 3.5f;
                        pl.intensity = alpha * Mathf.Lerp(0.85f, 1.45f, closeHeat);
                    }
                }

                // 4) Whisper-subtle shadow smudge under his feet.
                var poolCol = new Color(0.10f, 0.01f, 0.02f, Mathf.Clamp01(alpha * 0.14f));
                UpdatePool(ref poolRenderers[i], $"VoidPhantomPool_{i}", parent, sharedQuadMesh, sharedHaloMat, worldPos, 1.45f, poolCol);
            }

            for (int l = usedLights; l < phantomLights.Length; l++)
            {
                if (phantomLights[l] != null) phantomLights[l].enabled = false;
            }
        }

        void SpawnAfterimage(GameObject qiyePrefab, Transform parent, Vector3 worldPos, Quaternion rot, string clip, float clipTime, float duration)
        {
            if (qiyePrefab == null || string.IsNullOrEmpty(clip)) return;
            int idx = afterimageCursor % MaxAfterimages;
            afterimageCursor++;
            ref var slot = ref afterimages[idx];
            if (slot.Rig == null)
            {
                slot.Rig = TohnoComboCloneRig.Spawn(qiyePrefab, $"TohnoVoidNanayaAfterimage_{idx}", isTohnoCaster: false);
                if (slot.Rig?.Root != null && parent != null)
                    slot.Rig.Root.transform.SetParent(parent, true);
            }
            if (slot.Rig?.Root == null) return;
            if (!slot.Rig.Root.activeSelf) slot.Rig.Root.SetActive(true);
            slot.Rig.Root.transform.SetPositionAndRotation(worldPos, rot);
            slot.Rig.Sample(clip, clipTime);
            slot.Rig.SetTintedAlpha(0.56f, AfterimageBodyTint, AfterimageGlow, depthPrepass: false, forceFadeMaterial: true);
            slot.Remaining = duration;
            slot.Duration = Mathf.Max(0.05f, duration);
        }

        void StepAfterimages(float udt)
        {
            for (int i = 0; i < afterimages.Length; i++)
            {
                ref var slot = ref afterimages[i];
                if (slot.Rig?.Root == null || slot.Remaining <= 0f) continue;
                slot.Remaining -= udt;
                if (slot.Remaining <= 0f)
                {
                    slot.Remaining = 0f;
                    if (slot.Rig.Root.activeSelf) slot.Rig.Root.SetActive(false);
                }
                else
                {
                    float frac = Mathf.Clamp01(slot.Remaining / slot.Duration);
                    slot.Rig.SetTintedAlpha(frac * frac * 0.54f, AfterimageBodyTint, AfterimageGlow, depthPrepass: false, forceFadeMaterial: true);
                }
            }
        }

        void StepGuideTohnoEchoes(
            UnitViews owner,
            Transform parent,
            Mesh sharedQuadMesh,
            Material sharedHaloMat,
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float effHorizon,
            float waveRadius,
            float pulseClock,
            float udt)
        {
            if (revealAlpha <= 0.004f)
            {
                HideAllGuides();
                return;
            }

            int count = provider.CopyVoidGuideEchoes(unit, guideBuf);
            var tohnoPrefab = count > 0 ? (owner.ResolveTohnoShikiModel(0) ?? owner.ResolveTohnoShikiModel(1)) : null;
            if (count <= 0 || tohnoPrefab == null)
            {
                HideAllGuides();
                return;
            }

            for (int i = 0; i < TohnoVoidTrial.MaxGuideEchoes; i++)
            {
                if (i >= count || !guideBuf[i].Active)
                {
                    HideGuideSlot(i);
                    continue;
                }

                ref readonly var g = ref guideBuf[i];
                var worldPos = WorldScale.ToWorld(g.Position);
                var rel = worldPos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.5f, dist3D);
                float horFade = 1f - SmoothEdge(effHorizon * 0.46f, effHorizon * 1.10f, dist3D);
                float closeFade = SmoothEdge(1.6f, 3.6f, dist3D);
                float fadeIn = SmoothEdge(0f, 0.65f, g.Age);
                float fadeOut = 1f - SmoothEdge(Mathf.Max(0.65f, g.Duration - 1.15f), g.Duration, g.Age);
                float shimmer = 0.86f + 0.14f * Mathf.Sin(pulseClock * 5.8f + i * 1.9f);
                float alpha = Mathf.Clamp01(revealAlpha * waveClip * horFade * closeFade * fadeIn * fadeOut * 0.34f * shimmer);

                if (alpha <= 0.02f)
                {
                    HideGuideSlot(i);
                    continue;
                }

                var rig = EnsureGuideRig(i, tohnoPrefab);
                if (rig?.Root == null) continue;
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                Vector3 fwd = g.Facing.LengthSquared() > 1e-4f
                    ? new Vector3(g.Facing.X, 0f, g.Facing.Y).normalized
                    : Vector3.forward;
                var rot = StepSmoothedRot(ref guideSmoothedRots[i], ref hasGuideSmoothedRot[i], fwd, udt);

                rig.Root.transform.SetPositionAndRotation(worldPos, rot);
                bool beckoning = g.Age <= TohnoVoidTrial.GuideEchoBeckonPause && !string.IsNullOrEmpty(cachedTohnoStandClip);
                if (beckoning)
                {
                    rig.Sample(cachedTohnoStandClip, g.Age);
                }
                else
                {
                    float walkTime = Mathf.Repeat(g.AnimPhase * cachedTohnoWalkLength, Mathf.Max(0.05f, cachedTohnoWalkLength));
                    rig.Sample(cachedTohnoWalkClip, walkTime);
                }

                Color bodyTint, rimGlow, poolCol;
                if (g.TargetKind == VoidGuideTargetKind.Key)
                {
                    bodyTint = GuideKeyTint; rimGlow = GuideKeyGlow; poolCol = GuideKeyPool;
                }
                else if (g.TargetKind == VoidGuideTargetKind.Exit)
                {
                    bodyTint = GuideExitTint; rimGlow = GuideExitGlow; poolCol = GuideExitPool;
                }
                else
                {
                    bodyTint = GuideShardTint; rimGlow = GuideShardGlow; poolCol = GuideShardPool;
                }

                rig.SetTintedAlpha(alpha, bodyTint, rimGlow, depthPrepass: false, forceFadeMaterial: true);
                poolCol.a = Mathf.Clamp01(alpha * 0.08f);
                UpdatePool(ref guidePoolRenderers[i], $"VoidGuidePool_{i}", parent, sharedQuadMesh, sharedHaloMat, worldPos, 0.85f, poolCol);
            }
        }

        static Quaternion StepSmoothedRot(ref Quaternion current, ref bool hasRot, Vector3 fwd, float udt)
        {
            var targetRot = Quaternion.LookRotation(fwd, Vector3.up);
            if (!hasRot)
            {
                current = targetRot;
                hasRot = true;
            }
            else if (udt > 0f)
            {
                current = Quaternion.Slerp(current, targetRot, Mathf.Clamp01(udt * 18f));
            }
            return current;
        }

        public void OnPhantomHit(UnitViews owner, Unit unit, Vector3 hitWorld, Action<string, float, float> playLocal2D)
        {
            var burstPos = hitWorld + Vector3.up * 0.92f;
            if (owner != null && unit != null)
            {
                var cut = owner.SpawnTimed(MdxPhantomCut, unit, -1, null, 0.38f, burstPos, Quaternion.identity, destroyImmediate: true);
                if (cut != null) cut.Scale = 1.65f;
                var sparks = owner.SpawnTimed(MdxPhantomSparks, unit, -1, null, 0.36f, burstPos, Quaternion.identity, destroyImmediate: true);
                if (sparks != null) sparks.Scale = 1.35f;
            }
            string slashClip = phantomHitSlashToggle ? SfxPhantomHitSlashes[1] : SfxPhantomHitSlashes[0];
            phantomHitSlashToggle = !phantomHitSlashToggle;
            string voiceClip = SfxPhantomHitVoices[phantomHitVoiceIndex % SfxPhantomHitVoices.Length];
            phantomHitVoiceIndex++;
            playLocal2D?.Invoke(slashClip, 0.72f, UnityEngine.Random.Range(0.98f, 1.07f));
            playLocal2D?.Invoke(voiceClip, 0.50f, UnityEngine.Random.Range(0.90f, 0.96f));
            GameHud.TriggerScreenFlash(new Color(0.84f, 0.02f, 0.06f, 0.36f), new Color(0.06f, 0.00f, 0.01f, 0f), 0.24f);
            FollowCamera.Shake(0.78f, 0.12f);
        }

        TohnoComboCloneRig EnsurePhantomRig(int index, GameObject qiyePrefab)
        {
            if (phantomRigs[index] != null) return phantomRigs[index];
            var rig = TohnoComboCloneRig.Spawn(qiyePrefab, $"TohnoVoidPhantom_{index}", isTohnoCaster: false);
            if (rig != null && string.IsNullOrEmpty(cachedWalkClip) && rig.Anim != null)
            {
                cachedWalkClip = TohnoComboCloneRig.PickClip(rig.Anim, "walk", "run", "stand");
                cachedWalkLength = ResolveClipLength(rig.Anim, cachedWalkClip, WalkClipLengthFallback);
            }
            phantomRigs[index] = rig;
            FindBones(rig?.Root, out phantomHeadBones[index], out phantomHandBones[index]);
            return rig;
        }

        static void FindBones(GameObject root, out Transform headBone, out Transform rightHandBone)
        {
            headBone = null;
            rightHandBone = null;
            if (root == null) return;
            Transform headFallback = null;
            Transform handFallback = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, "attach_eye", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.name, "head ref", StringComparison.OrdinalIgnoreCase))
                    headBone = t;
                else if (headFallback == null && t.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0)
                    headFallback = t;

                if (string.Equals(t.name, "Right Hand Ref", StringComparison.OrdinalIgnoreCase))
                    rightHandBone = t;
                else if (handFallback == null && t.name.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0)
                    handFallback = t;
            }
            headBone ??= headFallback;
            rightHandBone ??= handFallback;
        }

        static float ResolveClipLength(Animation anim, string clipName, float fallback)
        {
            var st = !string.IsNullOrEmpty(clipName) ? anim[clipName] : null;
            return st != null && st.length > 0.05f ? st.length : fallback;
        }

        void UpdateEyePair(int index, Transform parent, Vector3 worldPos, Quaternion rot, float scaleMul, Color col)
        {
            if (sharedQuadMeshLocal == null || sharedEyeMat == null) return;
            var pair = eyePairs[index];
            if (pair == null)
            {
                if (eyesRoot == null)
                {
                    eyesRoot = new GameObject("TohnoVoidPhantomEyes") { hideFlags = HideFlags.DontSave };
                    if (parent != null) eyesRoot.transform.SetParent(parent, false);
                }
                pair = new GameObject($"VoidPhantomEyes_{index}") { hideFlags = HideFlags.DontSave };
                pair.transform.SetParent(eyesRoot.transform, false);
                leftEyeRenderers[index] = AddQuadChild(pair.transform, "LeftEye", sharedEyeMat, new Vector3(-0.056f, 0f, 0f), -12f);
                rightEyeRenderers[index] = AddQuadChild(pair.transform, "RightEye", sharedEyeMat, new Vector3(0.056f, 0f, 0f), 12f);
                eyePairs[index] = pair;
            }

            if (!pair.activeSelf) pair.SetActive(true);
            pair.transform.SetPositionAndRotation(worldPos, rot);
            var eyeScale = new Vector3(0.068f * scaleMul, 0.026f * scaleMul, 1f);
            if (leftEyeRenderers[index] != null) leftEyeRenderers[index].transform.localScale = eyeScale;
            if (rightEyeRenderers[index] != null) rightEyeRenderers[index].transform.localScale = eyeScale;

            eyePropBlock ??= new MaterialPropertyBlock();
            eyePropBlock.Clear();
            eyePropBlock.SetColor(ColorId, col);
            eyePropBlock.SetColor(BaseColorId, col);
            leftEyeRenderers[index]?.SetPropertyBlock(eyePropBlock);
            rightEyeRenderers[index]?.SetPropertyBlock(eyePropBlock);
        }

        void UpdateBladeGlint(int index, Transform parent, Vector3 worldPos, Vector3 camPos, float lengthM, Color col)
        {
            if (sharedQuadMeshLocal == null || sharedBladeMat == null) return;
            var mr = bladeGlintRenderers[index];
            if (mr == null)
            {
                if (bladesRoot == null)
                {
                    bladesRoot = new GameObject("TohnoVoidPhantomBlades") { hideFlags = HideFlags.DontSave };
                    if (parent != null) bladesRoot.transform.SetParent(parent, false);
                }
                mr = AddQuadChild(bladesRoot.transform, $"VoidPhantomBlade_{index}", sharedBladeMat, Vector3.zero, 0f);
                bladeGlintRenderers[index] = mr;
            }
            if (!mr.gameObject.activeSelf) mr.gameObject.SetActive(true);
            Vector3 toCam = camPos - worldPos;
            var look = toCam.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toCam.normalized, Vector3.up) : Quaternion.identity;
            mr.transform.SetPositionAndRotation(worldPos, look * Quaternion.Euler(0f, 0f, -32f));
            mr.transform.localScale = new Vector3(lengthM, lengthM * 0.24f, 1f);
            bladePropBlock ??= new MaterialPropertyBlock();
            bladePropBlock.Clear();
            bladePropBlock.SetColor(ColorId, col);
            bladePropBlock.SetColor(BaseColorId, col);
            mr.SetPropertyBlock(bladePropBlock);
        }

        static MeshRenderer AddQuadChild(Transform parent, string name, Material mat, Vector3 localPos, float slantDeg)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, slantDeg);
            go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMeshLocal;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        Light EnsurePhantomLight(int slot, Transform parent)
        {
            if (phantomLights[slot] != null) return phantomLights[slot];
            var go = new GameObject($"TohnoVoidPhantomLight_{slot}") { hideFlags = HideFlags.DontSave };
            if (parent != null) go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.enabled = false;
            phantomLights[slot] = l;
            return l;
        }

        TohnoComboCloneRig EnsureGuideRig(int index, GameObject tohnoPrefab)
        {
            if (guideRigs[index] != null) return guideRigs[index];
            var rig = TohnoComboCloneRig.Spawn(tohnoPrefab, $"TohnoVoidGuideEcho_{index}", isTohnoCaster: true);
            if (rig != null && string.IsNullOrEmpty(cachedTohnoWalkClip) && rig.Anim != null)
            {
                cachedTohnoWalkClip = TohnoComboCloneRig.PickClip(rig.Anim, "walk", "run", "stand");
                cachedTohnoStandClip = TohnoComboCloneRig.PickClip(rig.Anim, "stand", "idle", cachedTohnoWalkClip);
                cachedTohnoWalkLength = ResolveClipLength(rig.Anim, cachedTohnoWalkClip, WalkClipLengthFallback);
            }
            guideRigs[index] = rig;
            return rig;
        }

        void UpdatePool(ref MeshRenderer mr, string goName, Transform parent, Mesh sharedQuadMesh, Material sharedHaloMat, Vector3 worldPos, float scaleMeters, Color col)
        {
            if (sharedQuadMesh == null || sharedHaloMat == null) return;
            if (mr == null)
            {
                if (poolsRoot == null)
                {
                    poolsRoot = new GameObject("TohnoVoidPhantomPools") { hideFlags = HideFlags.DontSave };
                    if (parent != null) poolsRoot.transform.SetParent(parent, false);
                }
                var go = new GameObject(goName) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(poolsRoot.transform, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedHaloMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            if (!mr.gameObject.activeSelf) mr.gameObject.SetActive(true);
            mr.transform.position = new Vector3(worldPos.x, worldPos.y + 0.045f, worldPos.z);
            mr.transform.localScale = new Vector3(scaleMeters, scaleMeters, 1f);
            propBlock ??= new MaterialPropertyBlock();
            propBlock.SetColor(ColorId, col);
            mr.SetPropertyBlock(propBlock);
        }

        void HideSlot(int index)
        {
            if (phantomRigs[index]?.Root != null && phantomRigs[index].Root.activeSelf)
                phantomRigs[index].Root.SetActive(false);
            if (poolRenderers[index] != null && poolRenderers[index].gameObject.activeSelf)
                poolRenderers[index].gameObject.SetActive(false);
            if (eyePairs[index] != null && eyePairs[index].activeSelf)
                eyePairs[index].SetActive(false);
            if (bladeGlintRenderers[index] != null && bladeGlintRenderers[index].gameObject.activeSelf)
                bladeGlintRenderers[index].gameObject.SetActive(false);
            hasSmoothedRot[index] = false;
            afterimageTimers[index] = 0f;
        }

        void HideGuideSlot(int index)
        {
            if (guideRigs[index]?.Root != null && guideRigs[index].Root.activeSelf)
                guideRigs[index].Root.SetActive(false);
            if (guidePoolRenderers[index] != null && guidePoolRenderers[index].gameObject.activeSelf)
                guidePoolRenderers[index].gameObject.SetActive(false);
            hasGuideSmoothedRot[index] = false;
        }

        void HideAllPhantoms()
        {
            NearestNanayaProximity01 = 0f;
            for (int i = 0; i < TohnoVoidTrial.MaxPhantoms; i++)
                HideSlot(i);
            for (int l = 0; l < phantomLights.Length; l++)
                if (phantomLights[l] != null) phantomLights[l].enabled = false;
        }

        void HideAllAfterimages()
        {
            for (int i = 0; i < afterimages.Length; i++)
            {
                afterimages[i].Remaining = 0f;
                if (afterimages[i].Rig?.Root != null && afterimages[i].Rig.Root.activeSelf)
                    afterimages[i].Rig.Root.SetActive(false);
            }
        }

        void HideAllGuides()
        {
            for (int i = 0; i < TohnoVoidTrial.MaxGuideEchoes; i++)
                HideGuideSlot(i);
        }

        public void HideAll()
        {
            HideAllPhantoms();
            HideAllAfterimages();
            HideAllGuides();
        }

        public void Reset(bool destroyImmediate)
        {
            phantomHitVoiceIndex = 0;
            phantomHitSlashToggle = false;
            afterimageCursor = 0;
            if (destroyImmediate)
            {
                for (int i = 0; i < TohnoVoidTrial.MaxPhantoms; i++)
                {
                    phantomRigs[i]?.DestroyRig();
                    phantomRigs[i] = null;
                    phantomHeadBones[i] = null;
                    phantomHandBones[i] = null;
                    poolRenderers[i] = null;
                    eyePairs[i] = null;
                    leftEyeRenderers[i] = null;
                    rightEyeRenderers[i] = null;
                    bladeGlintRenderers[i] = null;
                    hasSmoothedRot[i] = false;
                    afterimageTimers[i] = 0f;
                }
                for (int i = 0; i < afterimages.Length; i++)
                {
                    afterimages[i].Rig?.DestroyRig();
                    afterimages[i].Rig = null;
                    afterimages[i].Remaining = 0f;
                }
                for (int l = 0; l < phantomLights.Length; l++)
                {
                    if (phantomLights[l] != null)
                    {
                        var lGo = phantomLights[l].gameObject;
                        ViewRuntimeUtils.DestroySafe(ref lGo);
                        phantomLights[l] = null;
                    }
                }
                NearestNanayaProximity01 = 0f;
                for (int i = 0; i < TohnoVoidTrial.MaxGuideEchoes; i++)
                {
                    guideRigs[i]?.DestroyRig();
                    guideRigs[i] = null;
                    guidePoolRenderers[i] = null;
                    hasGuideSmoothedRot[i] = false;
                }
                ViewRuntimeUtils.DestroySafe(ref poolsRoot);
                ViewRuntimeUtils.DestroySafe(ref eyesRoot);
                ViewRuntimeUtils.DestroySafe(ref bladesRoot);
                cachedWalkClip = null;
                cachedTohnoWalkClip = null;
                cachedTohnoStandClip = null;
            }
            else
            {
                HideAll();
            }
        }

        static void EnsureSharedOverlayAssets()
        {
            if (sharedQuadMeshLocal != null && sharedEyeTex != null && sharedBladeTex != null && sharedEyeMat != null && sharedBladeMat != null)
                return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMeshLocal == null)
            {
                sharedQuadMeshLocal = new Mesh { name = "TohnoVoidNanayaOverlayQuad", hideFlags = HideFlags.HideAndDontSave };
                sharedQuadMeshLocal.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                sharedQuadMeshLocal.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                sharedQuadMeshLocal.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                sharedQuadMeshLocal.RecalculateNormals();
            }

            if (sharedEyeTex == null)
            {
                const int w = 64, h = 32;
                sharedEyeTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidNanayaEyeGlintTex",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var px = new Color[w * h];
                var crimsonSlit = new Color(1.00f, 0.06f, 0.10f, 1f);
                var hotCore = new Color(1.00f, 0.94f, 0.95f, 1f);
                for (int y = 0; y < h; y++)
                {
                    float dy = (y + 0.5f) / h * 2f - 1f;
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f) / w * 2f - 1f;
                        float dCore = Mathf.Sqrt(dx * dx * 5.8f + dy * dy * 6.8f);
                        float core = Mathf.Pow(Mathf.Clamp01(1f - dCore), 2.2f);
                        float dSlit = Mathf.Sqrt(dx * dx * 1.05f + dy * dy * 7.4f);
                        float slit = Mathf.Pow(Mathf.Clamp01(1f - dSlit), 1.9f);
                        float a = Mathf.Clamp01(slit * 0.82f + core * 0.98f);
                        var rgb = Color.Lerp(crimsonSlit, hotCore, Mathf.Clamp01(core * 1.30f));
                        px[y * w + x] = new Color(rgb.r, rgb.g, rgb.b, a);
                    }
                }
                sharedEyeTex.SetPixels(px);
                sharedEyeTex.Apply(false, true);
            }

            if (sharedBladeTex == null)
            {
                const int w = 64, h = 32;
                sharedBladeTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = "TohnoVoidNanayaBladeGlintTex",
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
                        // Razor-thin metallic blade edge streak + pinpoint star glint at center-tip.
                        float streak = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy) * 5.2f), 2.4f)
                            * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx)), 1.35f);
                        float star = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx * 8.0f + dy * dy * 2.2f)), 2.5f);
                        float a = Mathf.Clamp01(streak * 0.90f + star * 0.65f);
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                sharedBladeTex.SetPixels(px);
                sharedBladeTex.Apply(false, true);
            }

            var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            if (unlit == null) return;
            sharedEyeMat ??= BuildAdditiveOverlayMat(unlit, "TohnoVoidNanayaEyesMat", sharedEyeTex, 3240);
            sharedBladeMat ??= BuildAdditiveOverlayMat(unlit, "TohnoVoidNanayaBladeMat", sharedBladeTex, 3238);
        }

        static Material BuildAdditiveOverlayMat(Shader shader, string name, Texture2D tex, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = queue;
            return m;
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMeshLocal);
            ViewRuntimeUtils.DestroySafe(ref sharedEyeTex);
            ViewRuntimeUtils.DestroySafe(ref sharedBladeTex);
            ViewRuntimeUtils.DestroySafe(ref sharedEyeMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBladeMat);
        }

        static float Hash01(int seed)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (x & 0x00FFFFFFu) / 16777215f;
            }
        }

        static float SmoothEdge(float edge0, float edge1, float x) =>
            ViewRuntimeUtils.SmoothRange01(edge0, edge1, x);
    }
}
