using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders interactive 3D props inside Tohno Shiki's Round 8 Abandoned Void Mansion:
    /// <list type="bullet">
    /// <item><b>Fake Doors</b>: opaque double mansion doors matching real doors 1-to-1 inside the 500 u glasses-ON radius
    /// (shaded naturally by VoidMansionVeil), overlaid with unmistakable pulsing crimson Death-Line X-fractures and
    /// glitch shimmer whenever Mystic Eyes are active, plus a locked rattle shudder when bumped.</item>
    /// <item><b>Memory Shards</b> (up to 10): floating faceted crystalline prisms (+1.75% Round 10 Mansion Event chance each),
    /// faintly glinting within 500 u and glowing vividly across full Mystic Eyes vision.</item>
    /// <item><b>Mansion Key</b>: ornate rotating antique brass-crimson skeleton key unlocking the Exit Rift.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoVoidPropsView
    {
        const string MdxShardBurst = "war3mapimported/qqqqq.mdx";
        const string MdxKeyBurst = "war3mapimported/re211.mdx";
        const string SfxNanayaPathetic = "TohnoShiki/QY_YX_F22"; // "Akireta" ("How pathetic...")
        const string SfxNanayaName = "TohnoShiki/QY-G4";         // "Nanaya..."
        const string SfxShardPickup = "TohnoShiki/YY-F2";
        const string SfxKeyPickup = "TohnoShiki/214-KJ";

        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

        static Mesh sharedDoorIvoryMesh;
        static Mesh sharedDoorPanelMesh;
        static Mesh sharedDoorFrameMesh;
        static Mesh sharedDoorBrassMesh;
        static Mesh sharedQuadMesh;
        static Mesh sharedShardMesh;
        static Mesh sharedShardSplintersMesh;
        static Mesh sharedShardSpireMesh;
        static Mesh sharedKeyMesh;
        static Mesh sharedSanctuaryMesh;
        static Mesh sharedSanctuaryLensMesh;
        static Mesh sharedSanctuaryColumnMesh;
        static Mesh sharedSanctuaryMotesMesh;

        static Material sharedDoorIvoryMat;
        static Material sharedDoorPanelMat;
        static Material sharedDoorFrameMat;
        static Material sharedDoorBrassMat;
        static Texture2D sharedFakeRevealTex;
        static Material sharedFakeRevealMat;
        static Material sharedShardMat;
        static Texture2D sharedShardFilamentTex;
        static Material sharedShardFilamentMat;
        static Material sharedKeyMat;
        static Material sharedSanctuaryMat;
        static Material sharedSanctuaryLensMat;
        static Texture2D sharedSanctuaryAuraTex;
        static Material sharedSanctuaryAuraMat;
        static Material sharedGlowBeaconMat;
        static Texture2D sharedBeaconTex;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly VoidFakeDoorViewState[] fakeDoorBuf = new VoidFakeDoorViewState[TohnoVoidTrial.MaxFakeDoors];
        readonly VoidShardViewState[] shardBuf = new VoidShardViewState[TohnoVoidTrial.MaxMemoryShards];
        readonly VoidDecoyShardViewState[] decoyShardBuf = new VoidDecoyShardViewState[TohnoVoidTrial.MaxDecoyShards];

        GameObject rootGo;
        readonly GameObject[] fakeDoorRoots = new GameObject[TohnoVoidTrial.MaxFakeDoors];
        readonly Transform[] fakeDoorBodyTransforms = new Transform[TohnoVoidTrial.MaxFakeDoors];
        readonly MeshRenderer[] fakeDoorRevealRenderers = new MeshRenderer[TohnoVoidTrial.MaxFakeDoors];
        readonly float[] fakeDoorRattleRemaining = new float[TohnoVoidTrial.MaxFakeDoors];
        readonly bool[] fakeDoorWasTriggered = new bool[TohnoVoidTrial.MaxFakeDoors];

        readonly GameObject[] shardRoots = new GameObject[TohnoVoidTrial.MaxMemoryShards];
        readonly Transform[] shardCrystalTransforms = new Transform[TohnoVoidTrial.MaxMemoryShards];
        readonly MeshRenderer[] shardCrystalRenderers = new MeshRenderer[TohnoVoidTrial.MaxMemoryShards];
        readonly Transform[] shardSplintersTransforms = new Transform[TohnoVoidTrial.MaxMemoryShards];
        readonly MeshRenderer[] shardSplintersRenderers = new MeshRenderer[TohnoVoidTrial.MaxMemoryShards];
        readonly MeshRenderer[] shardFilamentRenderers = new MeshRenderer[TohnoVoidTrial.MaxMemoryShards];
        readonly MeshRenderer[] shardHaloRenderers = new MeshRenderer[TohnoVoidTrial.MaxMemoryShards];
        readonly Light[] shardLights = new Light[2];

        readonly GameObject[] decoyRoots = new GameObject[TohnoVoidTrial.MaxDecoyShards];
        readonly Transform[] decoyCrystalTransforms = new Transform[TohnoVoidTrial.MaxDecoyShards];
        readonly MeshRenderer[] decoyCrystalRenderers = new MeshRenderer[TohnoVoidTrial.MaxDecoyShards];
        readonly Transform[] decoySplintersTransforms = new Transform[TohnoVoidTrial.MaxDecoyShards];
        readonly MeshRenderer[] decoySplintersRenderers = new MeshRenderer[TohnoVoidTrial.MaxDecoyShards];
        readonly MeshRenderer[] decoyFilamentRenderers = new MeshRenderer[TohnoVoidTrial.MaxDecoyShards];
        readonly MeshRenderer[] decoyHaloRenderers = new MeshRenderer[TohnoVoidTrial.MaxDecoyShards];
        Light decoyLight;

        GameObject keyRoot;
        Transform keyModelTransform;
        MeshRenderer keyModelRenderer;
        MeshRenderer keyHaloRenderer;
        Light keyLight;

        GameObject sanctuaryRoot;
        Transform sanctuaryModelTransform;
        MeshRenderer sanctuaryModelRenderer;
        MeshRenderer sanctuaryLensRenderer;
        Transform sanctuaryColumnTransform;
        MeshRenderer sanctuaryColumnRenderer;
        Transform sanctuaryMotesTransform;
        MeshRenderer sanctuaryMotesRenderer;
        MeshRenderer sanctuaryHaloRenderer;
        Light sanctuaryLight;

        MaterialPropertyBlock mpb;
        bool fakeDoorVoiceToggle;

        public void Step(
            Transform parent,
            Unit unit,
            IVoidTrialAbility provider,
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
            if (unit == null || provider == null || !state.Active)
            {
                HideAll();
                return;
            }

            EnsureSharedAssets();
            EnsureRoot(parent);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            float effHorizon = activeHorizonMeters + escapeLift * 14f;

            StepFakeDoors(unit, provider, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock, udt);
            StepMemoryShards(unit, provider, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock);
            StepDecoyShards(unit, provider, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock);
            StepMansionKey(in state, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock);
            StepSanctuary(in state, heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock);
        }

        void StepFakeDoors(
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
            int count = provider.CopyVoidFakeDoors(unit, fakeDoorBuf);
            for (int i = 0; i < TohnoVoidTrial.MaxFakeDoors; i++)
            {
                if (i >= count)
                {
                    if (fakeDoorRoots[i] != null && fakeDoorRoots[i].activeSelf)
                        fakeDoorRoots[i].SetActive(false);
                    fakeDoorWasTriggered[i] = false;
                    fakeDoorRattleRemaining[i] = 0f;
                    continue;
                }

                ref readonly var fd = ref fakeDoorBuf[i];
                if (fd.Triggered && !fakeDoorWasTriggered[i])
                    fakeDoorRattleRemaining[i] = 0.55f;
                fakeDoorWasTriggered[i] = fd.Triggered;
                if (fakeDoorRattleRemaining[i] > 0f)
                    fakeDoorRattleRemaining[i] = Mathf.Max(0f, fakeDoorRattleRemaining[i] - udt);

                EnsureFakeDoorSlot(i);
                var go = fakeDoorRoots[i];
                if (go == null) continue;

                float wx = fd.Position.X * WorldScale.MetersPerUnit;
                float wz = fd.Position.Y * WorldScale.MetersPerUnit;
                float wy = fd.ElevationY > 1f ? fd.ElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
                var worldPos = new Vector3(wx, wy, wz);

                var rel = worldPos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float maxVisR = Mathf.Max(baseHorizonMeters, effHorizon) + 3.0f;
                bool inRange = dist3D <= maxVisR;
                if (go.activeSelf != inRange)
                    go.SetActive(inRange);
                if (!inRange) continue;

                go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, fd.FacingYawDeg, 0f));

                // Locked rattle shudder if Shiki bumped into the fake door.
                if (fakeDoorBodyTransforms[i] != null)
                {
                    if (fakeDoorRattleRemaining[i] > 0.001f)
                    {
                        float t = fakeDoorRattleRemaining[i] / 0.55f;
                        float shake = Mathf.Sin(pulseClock * 58f) * 0.045f * t;
                        fakeDoorBodyTransforms[i].localPosition = new Vector3(shake, 0f, Mathf.Abs(shake) * 0.5f);
                    }
                    else
                    {
                        fakeDoorBodyTransforms[i].localPosition = Vector3.zero;
                    }
                }

                // Mystic Eyes fake-door betrayal overlay: strictly invisible with glasses ON (revealAlpha == 0)!
                var revMr = fakeDoorRevealRenderers[i];
                if (revMr != null)
                {
                    float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
                    float horFade = 1f - SmoothEdge(effHorizon * 0.42f, effHorizon * 1.04f, dist3D);
                    float triggeredBoost = fd.Triggered ? 1.25f : 1.0f;
                    float revealVis = Mathf.Clamp01(revealAlpha * waveClip * horFade * triggeredBoost);
                    bool showReveal = revealVis > 0.02f;
                    if (revMr.gameObject.activeSelf != showReveal)
                        revMr.gameObject.SetActive(showReveal);
                    if (showReveal)
                    {
                        // Subtle eerie crimson glitch shiver & pulse so fake doors betray themselves organically under Mystic Eyes.
                        float glitch = Mathf.Sin(pulseClock * 17.5f + i * 3.1f) * Mathf.Sin(pulseClock * 5.7f + i) * 0.018f;
                        revMr.transform.localPosition = new Vector3(glitch, 1.56f, 0.145f);
                        float pulse = 0.80f + 0.20f * Mathf.Sin(pulseClock * 4.8f + i * 1.7f);
                        ApplyColor(revMr, new Color(1.00f, 0.18f, 0.26f, Mathf.Clamp01(revealVis * 0.88f * pulse)));
                    }
                }
            }
        }

        void StepMemoryShards(
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            int count = provider.CopyVoidShards(unit, shardBuf);
            float nearDist0 = float.MaxValue, nearDist1 = float.MaxValue;
            Vector3 nearPos0 = Vector3.zero, nearPos1 = Vector3.zero;
            float nearVis0 = 0f, nearVis1 = 0f;

            for (int i = 0; i < TohnoVoidTrial.MaxMemoryShards; i++)
            {
                if (i >= count || shardBuf[i].Collected)
                {
                    if (shardRoots[i] != null && shardRoots[i].activeSelf)
                        shardRoots[i].SetActive(false);
                    continue;
                }

                ref readonly var s = ref shardBuf[i];
                float wx = s.Position.X * WorldScale.MetersPerUnit;
                float wz = s.Position.Y * WorldScale.MetersPerUnit;
                float wy = s.ElevationY > 1f ? s.ElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
                var worldPos = new Vector3(wx, wy, wz);

                var rel = worldPos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float baseFade = baseHorizonMeters > 0.05f ? (1f - SmoothEdge(baseHorizonMeters * 0.20f, baseHorizonMeters * 0.96f, dist3D)) : 0f;
                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
                float eyesFade = revealAlpha * waveClip * (1f - SmoothEdge(effHorizon * 0.42f, effHorizon * 1.06f, dist3D));
                float vis = Mathf.Max(baseFade * 0.56f, eyesFade);

                EnsureShardSlot(i);
                var go = shardRoots[i];
                if (go == null) continue;
                bool show = vis > 0.02f;
                if (go.activeSelf != show)
                    go.SetActive(show);
                if (!show) continue;

                go.transform.position = worldPos;
                float bob = 1.04f + 0.11f * Mathf.Sin(pulseClock * 2.2f + i * 1.37f);
                float rotY = pulseClock * 46f + i * 47f;
                float tilt = Mathf.Sin(pulseClock * 1.5f + i) * 9f;
                if (shardCrystalTransforms[i] != null)
                {
                    shardCrystalTransforms[i].localPosition = new Vector3(0f, bob, 0f);
                    shardCrystalTransforms[i].localRotation = Quaternion.Euler(tilt, rotY, tilt * 0.55f);
                }
                if (shardSplintersTransforms[i] != null)
                {
                    float splBob = bob + 0.035f * Mathf.Sin(pulseClock * 2.9f + i * 2.1f);
                    float splRotY = -pulseClock * 72f - i * 53f;
                    float splTilt = Mathf.Sin(pulseClock * 2.1f + i * 1.4f) * 14f;
                    shardSplintersTransforms[i].localPosition = new Vector3(0f, splBob, 0f);
                    shardSplintersTransforms[i].localRotation = Quaternion.Euler(-tilt * 1.15f, splRotY, splTilt);
                }

                float shimmer = 0.86f + 0.14f * Mathf.Sin(pulseClock * 4.2f + i * 2.1f);
                var crystalCol = Color.Lerp(
                    new Color(0.52f, 0.78f, 0.96f, Mathf.Clamp01(vis * 0.92f)),
                    new Color(0.76f, 0.94f, 1.00f, Mathf.Clamp01(vis * 0.98f * shimmer)),
                    revealAlpha);
                ApplyColor(shardCrystalRenderers[i], crystalCol);
                ApplyColor(shardSplintersRenderers[i], crystalCol);

                if (shardFilamentRenderers[i] != null)
                {
                    float breath = 0.5f + 0.5f * Mathf.Sin(pulseClock * 2.6f + i * 1.9f);
                    var fTr = shardFilamentRenderers[i].transform;
                    fTr.localPosition = new Vector3(0f, bob, 0f);
                    fTr.localRotation = Quaternion.Euler(0f, pulseClock * 14f + i * 31f, 0f);
                    fTr.localScale = new Vector3(0.92f + 0.14f * breath, 0.90f + 0.20f * breath, 0.92f + 0.14f * breath);
                    var filCol = Color.Lerp(
                        new Color(0.46f, 0.80f, 0.98f, Mathf.Clamp01(vis * (0.22f + 0.08f * breath))),
                        new Color(0.68f, 0.95f, 1.00f, Mathf.Clamp01(vis * (0.46f + 0.16f * breath) * shimmer)),
                        revealAlpha);
                    ApplyColor(shardFilamentRenderers[i], filCol);
                }

                if (shardHaloRenderers[i] != null)
                {
                    float hs = 0.88f + 0.10f * Mathf.Sin(pulseClock * 2.8f + i);
                    shardHaloRenderers[i].transform.localScale = new Vector3(hs, hs, 1f);
                    ApplyColor(shardHaloRenderers[i], new Color(0.32f, 0.74f, 0.96f, Mathf.Clamp01(vis * (0.14f + 0.22f * revealAlpha))));
                }

                // Track the 2 closest visible Memory Shards for real atmospheric floor/wall moonlight spill.
                if (dist3D < 14f)
                {
                    var lp = worldPos + Vector3.up * bob;
                    if (dist3D < nearDist0)
                    {
                        nearDist1 = nearDist0; nearPos1 = nearPos0; nearVis1 = nearVis0;
                        nearDist0 = dist3D; nearPos0 = lp; nearVis0 = vis * shimmer;
                    }
                    else if (dist3D < nearDist1)
                    {
                        nearDist1 = dist3D; nearPos1 = lp; nearVis1 = vis * shimmer;
                    }
                }
            }

            UpdatePooledLight(0, nearVis0 > 0.02f, nearPos0, new Color(0.46f, 0.84f, 1.00f), nearVis0 * (2.2f + 2.0f * revealAlpha), 4.6f);
            UpdatePooledLight(1, nearVis1 > 0.02f, nearPos1, new Color(0.46f, 0.84f, 1.00f), nearVis1 * (2.0f + 1.8f * revealAlpha), 4.2f);
        }

        void StepDecoyShards(
            Unit unit,
            IVoidTrialAbility provider,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            int count = provider.CopyVoidDecoyShards(unit, decoyShardBuf);
            float nearDist = float.MaxValue;
            Vector3 nearPos = Vector3.zero;
            float nearVis = 0f;
            float unmask = SmoothEdge(0.15f, 0.55f, revealAlpha);

            for (int i = 0; i < TohnoVoidTrial.MaxDecoyShards; i++)
            {
                if (i >= count || decoyShardBuf[i].Triggered)
                {
                    if (decoyRoots[i] != null && decoyRoots[i].activeSelf)
                        decoyRoots[i].SetActive(false);
                    continue;
                }

                ref readonly var ds = ref decoyShardBuf[i];
                float wx = ds.Position.X * WorldScale.MetersPerUnit;
                float wz = ds.Position.Y * WorldScale.MetersPerUnit;
                float wy = ds.ElevationY > 1f ? ds.ElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
                var worldPos = new Vector3(wx, wy, wz);

                var rel = worldPos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float baseFade = baseHorizonMeters > 0.05f ? (1f - SmoothEdge(baseHorizonMeters * 0.20f, baseHorizonMeters * 0.96f, dist3D)) : 0f;
                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
                float eyesFade = revealAlpha * waveClip * (1f - SmoothEdge(effHorizon * 0.42f, effHorizon * 1.06f, dist3D));
                float vis = Mathf.Max(baseFade * 0.56f, eyesFade);

                EnsureDecoySlot(i);
                var go = decoyRoots[i];
                if (go == null) continue;
                bool show = vis > 0.02f;
                if (go.activeSelf != show)
                    go.SetActive(show);
                if (!show) continue;

                go.transform.position = worldPos;
                float bob = 1.04f + 0.11f * Mathf.Sin(pulseClock * (2.2f + 1.4f * unmask) + i * 1.71f);
                float erraticRot = pulseClock * Mathf.Lerp(48f, 118f, unmask) + i * 61f + unmask * 24f * Mathf.Sin(pulseClock * 9.5f + i * 2.1f);
                float tiltX = Mathf.Sin(pulseClock * 1.6f + i) * 9f + unmask * Mathf.Sin(pulseClock * 23f + i * 4.3f) * 14f;
                float tiltZ = tiltX * 0.55f + unmask * Mathf.Cos(pulseClock * 19f + i * 3.1f) * 12f;
                if (decoyCrystalTransforms[i] != null)
                {
                    decoyCrystalTransforms[i].localPosition = new Vector3(0f, bob, 0f);
                    decoyCrystalTransforms[i].localRotation = Quaternion.Euler(tiltX, erraticRot, tiltZ);
                    float sc = 1f + unmask * (0.08f + 0.07f * Mathf.Sin(pulseClock * 17f + i * 2.7f));
                    decoyCrystalTransforms[i].localScale = new Vector3(sc, sc * (1f + 0.08f * unmask), sc);
                }
                if (decoySplintersTransforms[i] != null)
                {
                    float splBob = bob + (0.035f + 0.04f * unmask) * Mathf.Sin(pulseClock * (2.9f + 4.5f * unmask) + i * 2.3f);
                    float splRotY = -pulseClock * Mathf.Lerp(72f, 185f, unmask) - i * 49f;
                    decoySplintersTransforms[i].localPosition = new Vector3(0f, splBob, 0f);
                    decoySplintersTransforms[i].localRotation = Quaternion.Euler(-tiltX * 1.25f, splRotY, tiltZ * 1.4f);
                }

                // With glasses ON (<0.2 reveal): nearly identical pale icy-cyan crystal with only a tiny suspicious rose-violet flicker.
                // Under Mystic Eyes: transforms unmistakably into a jagged blood-crimson & dark-violet cursed shard!
                float glassesTell = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(pulseClock * 2.9f + i * 2.1f) * Mathf.Sin(pulseClock * 7.3f + i)), 4f);
                var disguisedCol = Color.Lerp(
                    new Color(0.52f, 0.77f, 0.95f, Mathf.Clamp01(vis * 0.92f)),
                    new Color(0.76f, 0.42f, 0.68f, Mathf.Clamp01(vis * 0.94f)),
                    glassesTell * 0.42f);
                float crimsonPulse = 0.80f + 0.20f * Mathf.Sin(pulseClock * 12.5f + i * 2.9f);
                var revealedCol = new Color(1.00f, 0.10f, 0.18f, Mathf.Clamp01(vis * 0.98f * crimsonPulse));
                var decoyCol = Color.Lerp(disguisedCol, revealedCol, unmask);
                ApplyColor(decoyCrystalRenderers[i], decoyCol);
                ApplyColor(decoySplintersRenderers[i], decoyCol);

                if (decoyFilamentRenderers[i] != null)
                {
                    float strobe = 0.52f + 0.48f * Mathf.Abs(Mathf.Sin(pulseClock * 18.5f + i * 3.7f));
                    float breath = 0.5f + 0.5f * Mathf.Sin(pulseClock * 2.6f + i * 2.3f);
                    var fTr = decoyFilamentRenderers[i].transform;
                    fTr.localPosition = new Vector3(0f, bob, 0f);
                    fTr.localRotation = Quaternion.Euler(0f, pulseClock * Mathf.Lerp(14f, 62f, unmask) + i * 27f, 0f);
                    float wSc = Mathf.Lerp(0.92f + 0.14f * breath, 0.72f + 0.18f * strobe, unmask);
                    float hSc = Mathf.Lerp(0.90f + 0.20f * breath, 1.05f + 0.36f * strobe, unmask);
                    fTr.localScale = new Vector3(wSc, hSc, wSc);
                    var disguisedFil = Color.Lerp(
                        new Color(0.46f, 0.78f, 0.96f, Mathf.Clamp01(vis * (0.22f + 0.08f * breath))),
                        new Color(0.84f, 0.36f, 0.62f, Mathf.Clamp01(vis * 0.34f)),
                        glassesTell * 0.48f);
                    var revealedFil = new Color(1.00f, 0.10f, 0.20f, Mathf.Clamp01(vis * (0.32f + 0.50f * unmask) * strobe));
                    ApplyColor(decoyFilamentRenderers[i], Color.Lerp(disguisedFil, revealedFil, unmask));
                }

                if (decoyHaloRenderers[i] != null)
                {
                    float hs = Mathf.Lerp(0.88f, 1.12f, unmask) + 0.14f * Mathf.Sin(pulseClock * (2.8f + 5.2f * unmask) + i);
                    decoyHaloRenderers[i].transform.localScale = new Vector3(hs, hs, 1f);
                    var disguisedHalo = new Color(0.36f, 0.70f, 0.94f, Mathf.Clamp01(vis * 0.15f));
                    var revealedHalo = new Color(0.95f, 0.08f, 0.16f, Mathf.Clamp01(vis * (0.20f + 0.34f * unmask)));
                    ApplyColor(decoyHaloRenderers[i], Color.Lerp(disguisedHalo, revealedHalo, unmask));
                }

                if (dist3D < 14f && dist3D < nearDist)
                {
                    nearDist = dist3D;
                    nearPos = worldPos + Vector3.up * bob;
                    nearVis = vis * crimsonPulse;
                }
            }

            UpdateDecoyLight(
                active: nearVis > 0.02f,
                pos: nearPos,
                col: Color.Lerp(new Color(0.54f, 0.68f, 0.92f), new Color(0.96f, 0.12f, 0.20f), unmask),
                intensity: nearVis * (1.4f + 2.2f * unmask),
                range: 4.4f);
        }

        void UpdateDecoyLight(bool active, Vector3 pos, Color col, float intensity, float range)
        {
            if (rootGo == null) return;
            if (active && decoyLight == null)
            {
                var lgo = new GameObject("VoidDecoyShardLight") { hideFlags = HideFlags.DontSave };
                lgo.transform.SetParent(rootGo.transform, false);
                decoyLight = lgo.AddComponent<Light>();
                decoyLight.type = LightType.Point;
                decoyLight.shadows = LightShadows.None;
            }
            if (decoyLight == null) return;
            if (decoyLight.enabled != active) decoyLight.enabled = active;
            if (!active) return;
            decoyLight.transform.position = pos;
            decoyLight.color = col;
            decoyLight.intensity = intensity;
            decoyLight.range = range;
        }

        void UpdatePooledLight(int idx, bool active, Vector3 pos, Color col, float intensity, float range)
        {
            if (idx < 0 || idx >= shardLights.Length || rootGo == null) return;
            if (active && shardLights[idx] == null)
            {
                var lgo = new GameObject($"VoidShardLight_{idx}") { hideFlags = HideFlags.DontSave };
                lgo.transform.SetParent(rootGo.transform, false);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                shardLights[idx] = l;
            }
            var light = shardLights[idx];
            if (light == null) return;
            if (light.enabled != active) light.enabled = active;
            if (!active) return;
            light.transform.position = pos;
            light.color = col;
            light.intensity = intensity;
            light.range = range;
        }

        void StepMansionKey(
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            if (state.KeyCollected || state.Escaped || state.Failed)
            {
                if (keyRoot != null && keyRoot.activeSelf)
                    keyRoot.SetActive(false);
                if (keyLight != null && keyLight.enabled)
                    keyLight.enabled = false;
                return;
            }

            float wx = state.KeyPosition.X * WorldScale.MetersPerUnit;
            float wz = state.KeyPosition.Y * WorldScale.MetersPerUnit;
            float wy = state.KeyElevationY > 1f ? state.KeyElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
            var worldPos = new Vector3(wx, wy, wz);

            var rel = worldPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            float baseFade = baseHorizonMeters > 0.05f ? (1f - SmoothEdge(baseHorizonMeters * 0.18f, baseHorizonMeters * 0.96f, dist3D)) : 0f;
            float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
            float eyesFade = revealAlpha * waveClip * (1f - SmoothEdge(effHorizon * 0.45f, effHorizon * 1.12f, dist3D));
            float vis = Mathf.Max(baseFade * 0.65f, eyesFade);

            EnsureKeyObject();
            if (keyRoot == null) return;
            bool show = vis > 0.02f;
            if (keyRoot.activeSelf != show)
                keyRoot.SetActive(show);
            if (!show)
            {
                if (keyLight != null && keyLight.enabled) keyLight.enabled = false;
                return;
            }

            keyRoot.transform.position = worldPos;
            float bob = 1.12f + 0.12f * Mathf.Sin(pulseClock * 2.5f);
            if (keyModelTransform != null)
            {
                keyModelTransform.localPosition = new Vector3(0f, bob, 0f);
                keyModelTransform.localRotation = Quaternion.Euler(20f, pulseClock * 58f, -12f);
            }

            float flicker = 0.93f + 0.05f * Mathf.Sin(pulseClock * 4.4f) + 0.02f * Mathf.Sin(pulseClock * 11.7f);
            // Neutral antique-preserving tint so dark bronze patina & pale champagne bevels stay rich (never neon yellow).
            var keyTint = Color.Lerp(new Color(0.70f, 0.72f, 0.80f, 1f), new Color(1.05f, 0.95f, 0.80f, 1f), revealAlpha);
            keyTint.r *= flicker;
            keyTint.g *= flicker;
            keyTint.b *= flicker;
            keyTint.a = Mathf.Clamp01(vis * 0.98f);
            ApplyColor(keyModelRenderer, keyTint);

            if (keyHaloRenderer != null)
            {
                float s = 1.18f + 0.12f * Mathf.Sin(pulseClock * 3.2f);
                keyHaloRenderer.transform.localScale = new Vector3(s, s, 1f);
                ApplyColor(keyHaloRenderer, new Color(0.96f, 0.68f, 0.22f, Mathf.Clamp01(vis * (0.18f + 0.26f * revealAlpha))));
            }
            if (keyLight != null)
            {
                keyLight.enabled = true;
                keyLight.transform.localPosition = new Vector3(0f, bob, 0f);
                keyLight.color = new Color(1.00f, 0.84f, 0.48f);
                keyLight.range = 5.0f;
                keyLight.intensity = vis * (2.6f + 2.2f * revealAlpha) * flicker;
            }
        }

        void StepSanctuary(
            in VoidTrialViewState state,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float effHorizon,
            float waveRadius,
            float pulseClock)
        {
            if (!state.SanctuaryActive || state.Escaped || state.Failed)
            {
                if (sanctuaryRoot != null && sanctuaryRoot.activeSelf)
                    sanctuaryRoot.SetActive(false);
                if (sanctuaryLight != null && sanctuaryLight.enabled)
                    sanctuaryLight.enabled = false;
                return;
            }

            float wx = state.SanctuaryPosition.X * WorldScale.MetersPerUnit;
            float wz = state.SanctuaryPosition.Y * WorldScale.MetersPerUnit;
            float wy = state.SanctuaryElevationY > 1f ? state.SanctuaryElevationY * WorldScale.MetersPerUnit : WorldScale.GroundY(wx, wz);
            var worldPos = new Vector3(wx, wy, wz);

            var rel = worldPos - heroWorld;
            float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
            float baseFade = baseHorizonMeters > 0.05f ? (1f - SmoothEdge(baseHorizonMeters * 0.16f, baseHorizonMeters * 0.96f, dist3D)) : 0f;
            float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
            float eyesFade = revealAlpha * waveClip * (1f - SmoothEdge(effHorizon * 0.44f, effHorizon * 1.12f, dist3D));
            float vis = Mathf.Max(baseFade * 0.62f, eyesFade);

            EnsureSanctuaryObject();
            if (sanctuaryRoot == null) return;
            bool show = vis > 0.02f;
            if (sanctuaryRoot.activeSelf != show)
                sanctuaryRoot.SetActive(show);
            if (!show)
            {
                if (sanctuaryLight != null && sanctuaryLight.enabled) sanctuaryLight.enabled = false;
                return;
            }

            sanctuaryRoot.transform.position = worldPos;
            float bob = 1.15f + 0.085f * Mathf.Sin(pulseClock * 1.85f);
            if (sanctuaryModelTransform != null)
            {
                sanctuaryModelTransform.localPosition = new Vector3(0f, bob, 0f);
                float rockX = Mathf.Sin(pulseClock * 1.35f) * 7.5f;
                float rockZ = Mathf.Cos(pulseClock * 1.15f) * 5.5f;
                sanctuaryModelTransform.localRotation = Quaternion.Euler(rockX, pulseClock * 32f, rockZ);
            }

            float breathe = 0.88f + 0.12f * Mathf.Sin(pulseClock * 2.4f);
            // Warm pale gold-silver antique frames & shrine filigree.
            var frameCol = Color.Lerp(
                new Color(0.86f, 0.82f, 0.72f, Mathf.Clamp01(vis * 0.92f)),
                new Color(0.98f, 0.95f, 0.86f, Mathf.Clamp01(vis * 0.98f * breathe)),
                revealAlpha);
            ApplyColor(sanctuaryModelRenderer, frameCol);

            // Serene translucent silver-cyan Mystic Eye Killer lenses.
            if (sanctuaryLensRenderer != null)
            {
                var lensCol = new Color(0.68f, 0.92f, 1.00f, Mathf.Clamp01(vis * (0.48f + 0.34f * revealAlpha) * breathe));
                ApplyColor(sanctuaryLensRenderer, lensCol);
            }

            // Soft rising moonlit sanctuary aura column & 6 orbiting pearl-cyan motes.
            if (sanctuaryColumnTransform != null)
            {
                float colBreath = 1f + 0.06f * Mathf.Sin(pulseClock * 1.9f);
                sanctuaryColumnTransform.localRotation = Quaternion.Euler(0f, pulseClock * 9f, 0f);
                sanctuaryColumnTransform.localScale = new Vector3(colBreath, 0.95f + 0.08f * breathe, colBreath);
                var colTint = Color.Lerp(
                    new Color(0.78f, 0.90f, 0.98f, Mathf.Clamp01(vis * 0.16f)),
                    new Color(0.68f, 0.95f, 1.00f, Mathf.Clamp01(vis * 0.34f * breathe)),
                    revealAlpha);
                ApplyColor(sanctuaryColumnRenderer, colTint);
            }
            if (sanctuaryMotesTransform != null)
            {
                sanctuaryMotesTransform.localPosition = new Vector3(0f, 0.10f * Mathf.Sin(pulseClock * 1.35f), 0f);
                sanctuaryMotesTransform.localRotation = Quaternion.Euler(0f, pulseClock * 26f, 0f);
                var motesCol = Color.Lerp(
                    new Color(0.82f, 0.94f, 1.00f, Mathf.Clamp01(vis * 0.68f)),
                    new Color(0.88f, 0.98f, 1.00f, Mathf.Clamp01(vis * 0.96f * breathe)),
                    revealAlpha);
                ApplyColor(sanctuaryMotesRenderer, motesCol);
            }

            // Serene moonlit silver-cyan sanctuary halo on floor beneath the shrine.
            if (sanctuaryHaloRenderer != null)
            {
                float s = 1.42f + 0.14f * Mathf.Sin(pulseClock * 2.1f);
                sanctuaryHaloRenderer.transform.localScale = new Vector3(s, s, 1f);
                var haloCol = Color.Lerp(
                    new Color(0.84f, 0.88f, 0.92f, Mathf.Clamp01(vis * 0.22f)),
                    new Color(0.66f, 0.92f, 1.00f, Mathf.Clamp01(vis * 0.46f * breathe)),
                    revealAlpha);
                ApplyColor(sanctuaryHaloRenderer, haloCol);
            }

            if (sanctuaryLight != null)
            {
                sanctuaryLight.enabled = true;
                sanctuaryLight.transform.localPosition = new Vector3(0f, bob, 0f);
                sanctuaryLight.color = Color.Lerp(new Color(0.96f, 0.92f, 0.80f), new Color(0.76f, 0.94f, 1.00f), revealAlpha * 0.55f);
                sanctuaryLight.range = 5.4f;
                sanctuaryLight.intensity = vis * (2.2f + 2.4f * revealAlpha) * breathe;
            }
        }

        public void OnFakeDoorBump(Action<string, float, float> playLocal2D)
        {
            string voice = fakeDoorVoiceToggle ? SfxNanayaName : SfxNanayaPathetic;
            float pitch = fakeDoorVoiceToggle ? 0.86f : 0.90f;
            fakeDoorVoiceToggle = !fakeDoorVoiceToggle;
            playLocal2D?.Invoke(voice, 0.54f, pitch);
            FollowCamera.Shake(0.42f, 0.08f);
            GameHud.TriggerScreenFlash(new Color(0.62f, 0.04f, 0.10f, 0.16f), new Color(0.05f, 0f, 0.02f, 0f), 0.16f);
        }

        public void OnShardPickup(UnitViews owner, Unit unit, Vector3 worldPos, Action<string, float, float> playLocal2D)
        {
            if (owner != null && unit != null)
            {
                var burst = owner.SpawnTimed(MdxShardBurst, unit, -1, null, 0.42f, worldPos + Vector3.up * 1.0f, Quaternion.identity, destroyImmediate: true);
                if (burst != null) burst.Scale = 1.40f;
            }
            playLocal2D?.Invoke(SfxShardPickup, 0.62f, 1.32f);
            GameHud.TriggerScreenFlash(new Color(0.40f, 0.88f, 1.00f, 0.22f), new Color(0.04f, 0.10f, 0.16f, 0f), 0.18f);
        }

        public void OnKeyPickup(UnitViews owner, Unit unit, Vector3 worldPos, Action<string, float, float> playLocal2D)
        {
            if (owner != null && unit != null)
            {
                var b1 = owner.SpawnTimed(MdxKeyBurst, unit, -1, null, 0.48f, worldPos + Vector3.up * 1.1f, Quaternion.identity, destroyImmediate: true);
                if (b1 != null) b1.Scale = 1.75f;
                var b2 = owner.SpawnTimed(MdxShardBurst, unit, -1, null, 0.44f, worldPos + Vector3.up * 1.1f, Quaternion.identity, destroyImmediate: true);
                if (b2 != null) b2.Scale = 1.55f;
            }
            playLocal2D?.Invoke(SfxKeyPickup, 0.78f, 0.95f);
            FollowCamera.Shake(0.55f, 0.10f);
            GameHud.TriggerScreenFlash(new Color(1.00f, 0.78f, 0.26f, 0.28f), new Color(0.14f, 0.08f, 0.02f, 0f), 0.24f);
        }

        public void OnExitLocked(Action<string, float, float> playLocal2D)
        {
            playLocal2D?.Invoke(SfxNanayaName, 0.56f, 0.84f);
            FollowCamera.Shake(0.45f, 0.09f);
            GameHud.TriggerScreenFlash(new Color(0.84f, 0.12f, 0.18f, 0.22f), new Color(0.08f, 0f, 0.02f, 0f), 0.18f);
        }

        public void OnDecoyShardHit(UnitViews owner, Unit unit, Vector3 worldPos, Action<string, float, float> play2D)
        {
            if (owner != null && unit != null)
            {
                var b1 = owner.SpawnTimed(MdxKeyBurst, unit, -1, null, 0.46f, worldPos + Vector3.up * 1.05f, Quaternion.identity, destroyImmediate: true);
                if (b1 != null)
                {
                    b1.Scale = 1.65f;
                    b1.SetTint(new Color(1.00f, 0.10f, 0.18f, 1.0f));
                }
                var b2 = owner.SpawnTimed(MdxShardBurst, unit, -1, null, 0.42f, worldPos + Vector3.up * 1.05f, Quaternion.identity, destroyImmediate: true);
                if (b2 != null)
                {
                    b2.Scale = 1.45f;
                    b2.SetTint(new Color(0.95f, 0.08f, 0.18f, 1.0f));
                }
            }
            play2D?.Invoke(SfxNanayaPathetic, 0.78f, 0.91f);
            FollowCamera.Shake(0.65f, 0.14f);
            GameHud.TriggerScreenFlash(new Color(0.88f, 0.05f, 0.12f, 0.34f), new Color(0.12f, 0.01f, 0.03f, 0f), 0.28f);
        }

        public void OnSanctuaryPickup(UnitViews owner, Unit unit, Vector3 worldPos, Action<string, float, float> play2D)
        {
            if (owner != null && unit != null)
            {
                var burst = owner.SpawnTimed(MdxShardBurst, unit, -1, null, 0.56f, worldPos + Vector3.up * 1.15f, Quaternion.identity, destroyImmediate: true);
                if (burst != null)
                {
                    burst.Scale = 1.65f;
                    burst.SetTint(new Color(0.76f, 0.94f, 1.00f, 1.0f));
                }
            }
            play2D?.Invoke(SfxShardPickup, 0.68f, 1.48f);
            FollowCamera.Shake(0.18f, 0.12f);
            GameHud.TriggerScreenFlash(new Color(0.75f, 0.92f, 1.0f, 0.26f), new Color(0.14f, 0.18f, 0.22f, 0f), 0.32f);
        }

        public void HideAll()
        {
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            fakeDoorVoiceToggle = false;
            Array.Clear(fakeDoorWasTriggered, 0, fakeDoorWasTriggered.Length);
            Array.Clear(fakeDoorRattleRemaining, 0, fakeDoorRattleRemaining.Length);
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                Array.Clear(fakeDoorRoots, 0, fakeDoorRoots.Length);
                Array.Clear(fakeDoorBodyTransforms, 0, fakeDoorBodyTransforms.Length);
                Array.Clear(fakeDoorRevealRenderers, 0, fakeDoorRevealRenderers.Length);
                Array.Clear(shardRoots, 0, shardRoots.Length);
                Array.Clear(shardCrystalTransforms, 0, shardCrystalTransforms.Length);
                Array.Clear(shardCrystalRenderers, 0, shardCrystalRenderers.Length);
                Array.Clear(shardSplintersTransforms, 0, shardSplintersTransforms.Length);
                Array.Clear(shardSplintersRenderers, 0, shardSplintersRenderers.Length);
                Array.Clear(shardFilamentRenderers, 0, shardFilamentRenderers.Length);
                Array.Clear(shardHaloRenderers, 0, shardHaloRenderers.Length);
                Array.Clear(shardLights, 0, shardLights.Length);
                Array.Clear(decoyRoots, 0, decoyRoots.Length);
                Array.Clear(decoyCrystalTransforms, 0, decoyCrystalTransforms.Length);
                Array.Clear(decoyCrystalRenderers, 0, decoyCrystalRenderers.Length);
                Array.Clear(decoySplintersTransforms, 0, decoySplintersTransforms.Length);
                Array.Clear(decoySplintersRenderers, 0, decoySplintersRenderers.Length);
                Array.Clear(decoyFilamentRenderers, 0, decoyFilamentRenderers.Length);
                Array.Clear(decoyHaloRenderers, 0, decoyHaloRenderers.Length);
                decoyLight = null;
                keyRoot = null;
                keyModelTransform = null;
                keyModelRenderer = null;
                keyHaloRenderer = null;
                keyLight = null;
                sanctuaryRoot = null;
                sanctuaryModelTransform = null;
                sanctuaryModelRenderer = null;
                sanctuaryLensRenderer = null;
                sanctuaryColumnTransform = null;
                sanctuaryColumnRenderer = null;
                sanctuaryMotesTransform = null;
                sanctuaryMotesRenderer = null;
                sanctuaryHaloRenderer = null;
                sanctuaryLight = null;
            }
            else
            {
                HideAll();
            }
        }

        void EnsureRoot(Transform parent)
        {
            if (rootGo != null) return;
            rootGo = new GameObject("TohnoVoidProps") { hideFlags = HideFlags.DontSave };
            if (parent != null) rootGo.transform.SetParent(parent, false);
        }

        void EnsureFakeDoorSlot(int idx)
        {
            if (fakeDoorRoots[idx] != null || rootGo == null) return;
            var slot = new GameObject($"FakeDoor_{idx:00}") { hideFlags = HideFlags.DontSave };
            slot.transform.SetParent(rootGo.transform, false);

            var body = new GameObject("DoorBody") { hideFlags = HideFlags.DontSave };
            body.transform.SetParent(slot.transform, false);

            AddOpaqueMeshPart(body.transform, "Leaves", sharedDoorIvoryMesh, sharedDoorIvoryMat);
            AddOpaqueMeshPart(body.transform, "Panels", sharedDoorPanelMesh, sharedDoorPanelMat);
            AddOpaqueMeshPart(body.transform, "Frame", sharedDoorFrameMesh, sharedDoorFrameMat);
            AddOpaqueMeshPart(body.transform, "Brass", sharedDoorBrassMesh, sharedDoorBrassMat);

            // Mystic Eyes fake-reveal glowing crimson X-fracture billboard plane mounted flush in front of the door.
            var revMr = AddUnlitMeshPart(slot.transform, "MysticReveal", sharedQuadMesh, sharedFakeRevealMat, out var revTr);
            revTr.localPosition = new Vector3(0f, 1.58f, 0.14f);
            revTr.localScale = new Vector3(2.68f, 3.18f, 1f);
            revTr.gameObject.SetActive(false);

            fakeDoorRoots[idx] = slot;
            fakeDoorBodyTransforms[idx] = body.transform;
            fakeDoorRevealRenderers[idx] = revMr;
        }

        void EnsureShardSlot(int idx) => EnsureCrystalSlot(
            $"MemoryShard_{idx:00}", idx, shardRoots, shardCrystalTransforms, shardCrystalRenderers,
            shardSplintersTransforms, shardSplintersRenderers, shardFilamentRenderers, shardHaloRenderers);

        void EnsureDecoySlot(int idx) => EnsureCrystalSlot(
            $"DecoyShard_{idx:00}", idx, decoyRoots, decoyCrystalTransforms, decoyCrystalRenderers,
            decoySplintersTransforms, decoySplintersRenderers, decoyFilamentRenderers, decoyHaloRenderers);

        void EnsureCrystalSlot(
            string slotName, int idx, GameObject[] roots, Transform[] cryTrs, MeshRenderer[] cryMrs,
            Transform[] splTrs, MeshRenderer[] splMrs, MeshRenderer[] filMrs, MeshRenderer[] haloMrs)
        {
            if (roots[idx] != null || rootGo == null) return;
            var slot = new GameObject(slotName) { hideFlags = HideFlags.DontSave };
            slot.transform.SetParent(rootGo.transform, false);

            cryMrs[idx] = AddUnlitMeshPart(slot.transform, "Crystal", sharedShardMesh, sharedShardMat, out cryTrs[idx]);
            if (sharedShardSplintersMesh != null)
                splMrs[idx] = AddUnlitMeshPart(slot.transform, "Splinters", sharedShardSplintersMesh, sharedShardMat, out splTrs[idx]);
            if (sharedShardSpireMesh != null && sharedShardFilamentMat != null)
                filMrs[idx] = AddUnlitMeshPart(slot.transform, "Filament", sharedShardSpireMesh, sharedShardFilamentMat, out _);

            haloMrs[idx] = AddUnlitMeshPart(slot.transform, "Halo", sharedQuadMesh, sharedGlowBeaconMat, out var haloTr);
            haloTr.localPosition = new Vector3(0f, 0.04f, 0f);
            haloTr.localRotation = Quaternion.Euler(90f, 0f, 0f);
            roots[idx] = slot;
        }

        void EnsureSanctuaryObject()
        {
            if (sanctuaryRoot != null || rootGo == null) return;
            sanctuaryRoot = new GameObject("AokoSpectaclesSanctuary") { hideFlags = HideFlags.DontSave };
            sanctuaryRoot.transform.SetParent(rootGo.transform, false);

            sanctuaryModelRenderer = AddUnlitMeshPart(sanctuaryRoot.transform, "SpectaclesShrine", sharedSanctuaryMesh, sharedSanctuaryMat, out sanctuaryModelTransform);
            if (sharedSanctuaryLensMesh != null && sharedSanctuaryLensMat != null)
                sanctuaryLensRenderer = AddUnlitMeshPart(sanctuaryModelTransform, "Lenses", sharedSanctuaryLensMesh, sharedSanctuaryLensMat, out _);
            if (sharedSanctuaryColumnMesh != null && sharedSanctuaryAuraMat != null)
                sanctuaryColumnRenderer = AddUnlitMeshPart(sanctuaryRoot.transform, "SanctuaryColumn", sharedSanctuaryColumnMesh, sharedSanctuaryAuraMat, out sanctuaryColumnTransform);
            if (sharedSanctuaryMotesMesh != null && sharedShardMat != null)
                sanctuaryMotesRenderer = AddUnlitMeshPart(sanctuaryRoot.transform, "SanctuaryMotes", sharedSanctuaryMotesMesh, sharedShardMat, out sanctuaryMotesTransform);

            sanctuaryHaloRenderer = AddUnlitMeshPart(sanctuaryRoot.transform, "SanctuaryHalo", sharedQuadMesh, sharedGlowBeaconMat, out var haloTr);
            haloTr.localPosition = new Vector3(0f, 0.045f, 0f);
            haloTr.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var lightGo = new GameObject("SanctuaryLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(sanctuaryRoot.transform, false);
            sanctuaryLight = lightGo.AddComponent<Light>();
            sanctuaryLight.type = LightType.Point;
            sanctuaryLight.shadows = LightShadows.None;
            sanctuaryLight.range = 5.4f;
            sanctuaryLight.enabled = false;
        }

        void EnsureKeyObject()
        {
            if (keyRoot != null || rootGo == null) return;
            keyRoot = new GameObject("MansionKey") { hideFlags = HideFlags.DontSave };
            keyRoot.transform.SetParent(rootGo.transform, false);

            keyModelRenderer = AddUnlitMeshPart(keyRoot.transform, "KeyModel", sharedKeyMesh, sharedKeyMat, out keyModelTransform);
            keyHaloRenderer = AddUnlitMeshPart(keyRoot.transform, "KeyHalo", sharedQuadMesh, sharedGlowBeaconMat, out var haloTr);
            haloTr.localPosition = new Vector3(0f, 0.045f, 0f);
            haloTr.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var lightGo = new GameObject("KeyLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(keyRoot.transform, false);
            keyLight = lightGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.shadows = LightShadows.None;
            keyLight.range = 4.2f;
            keyLight.enabled = false;
        }

        static MeshRenderer AddUnlitMeshPart(Transform parent, string name, Mesh mesh, Material mat, out Transform tr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            tr = go.transform;
            tr.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static void AddOpaqueMeshPart(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        void ApplyColor(MeshRenderer mr, Color col)
        {
            if (mr == null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdColor, col);
            mpb.SetColor(IdBaseColor, col);
            mr.SetPropertyBlock(mpb);
        }

        static void EnsureSharedAssets()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMesh == null)
            {
                sharedQuadMesh = new Mesh { name = "TohnoVoidPropQuad", hideFlags = HideFlags.HideAndDontSave };
                sharedQuadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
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
            }

            if (sharedDoorIvoryMesh == null)
                BuildFakeDoorMeshes();

            if (sharedShardMesh == null || sharedShardSplintersMesh == null || sharedShardSpireMesh == null)
                BuildShardMeshes();

            if (sharedKeyMesh == null)
                sharedKeyMesh = BuildKeyMesh();

            if (sharedSanctuaryMesh == null || sharedSanctuaryColumnMesh == null || sharedSanctuaryMotesMesh == null)
                BuildSanctuaryMeshes();

            if (sharedDoorIvoryMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    sharedDoorIvoryMat = CreateOpaqueMat(lit, "TohnoFakeDoorIvory", new Color(0.70f, 0.68f, 0.64f, 1f));
                    sharedDoorPanelMat = CreateOpaqueMat(lit, "TohnoFakeDoorPanel", new Color(0.54f, 0.52f, 0.49f, 1f));
                    sharedDoorFrameMat = CreateOpaqueMat(lit, "TohnoFakeDoorFrame", new Color(0.24f, 0.13f, 0.09f, 1f));
                    sharedDoorBrassMat = CreateOpaqueMat(lit, "TohnoFakeDoorBrass", new Color(0.68f, 0.55f, 0.25f, 1f));
                }
            }

            var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            if (unlit == null) return;

            if (sharedFakeRevealTex == null)
                sharedFakeRevealTex = BuildFakeDoorRevealTex();
            if (sharedFakeRevealMat == null)
                sharedFakeRevealMat = CreateAdditiveMat(unlit, "TohnoFakeDoorRevealMat", sharedFakeRevealTex);

            if (sharedBeaconTex == null)
                sharedBeaconTex = BuildSoftBeaconTex();
            if (sharedGlowBeaconMat == null)
                sharedGlowBeaconMat = CreateAdditiveMat(unlit, "TohnoVoidBeaconMat", sharedBeaconTex);

            if (sharedShardFilamentTex == null)
                sharedShardFilamentTex = BuildShardFilamentTex();
            if (sharedShardFilamentMat == null)
                sharedShardFilamentMat = CreateAdditiveMat(unlit, "TohnoVoidShardFilamentMat", sharedShardFilamentTex);

            if (sharedSanctuaryAuraTex == null)
                sharedSanctuaryAuraTex = BuildSanctuaryAuraTex();
            if (sharedSanctuaryAuraMat == null)
                sharedSanctuaryAuraMat = CreateAdditiveMat(unlit, "TohnoVoidSanctuaryAuraMat", sharedSanctuaryAuraTex);

            if (sharedShardMat == null)
                sharedShardMat = CreateAlphaFacetMat(unlit, "TohnoVoidShardMat", queue: (int)RenderQueue.Transparent + 16);
            if (sharedKeyMat == null)
                sharedKeyMat = CreateAlphaFacetMat(unlit, "TohnoVoidKeyMat", queue: (int)RenderQueue.Transparent + 18);
            if (sharedSanctuaryMat == null)
                sharedSanctuaryMat = CreateAlphaFacetMat(unlit, "TohnoVoidSanctuaryMat", queue: (int)RenderQueue.Transparent + 19);
            if (sharedSanctuaryLensMat == null)
                sharedSanctuaryLensMat = CreateAdditiveMat(unlit, "TohnoVoidSanctuaryLensMat", sharedBeaconTex);
        }

        static Material CreateOpaqueMat(Shader shader, string name, Color col)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty(IdBaseColor)) m.SetColor(IdBaseColor, col);
            if (m.HasProperty(IdColor)) m.SetColor(IdColor, col);
            return m;
        }

        static Material CreateAdditiveMat(Shader shader, string name, Texture2D tex)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = (int)RenderQueue.Transparent + 12;
            return m;
        }

        static Material CreateAlphaFacetMat(Shader shader, string name, int queue)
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
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Back);
            m.renderQueue = queue;
            return m;
        }

        static void BuildFakeDoorMeshes()
        {
            // Match standard double Tohno Mansion doorway (2.56 m wide, 3.15 m tall, protruding cleanly along +Z from flush wall).
            const float doorW = 2.56f;
            const float doorH = 3.12f;
            const float leafW = doorW * 0.5f - 0.015f;

            var ivory = new BoxMeshBuilder();
            var panel = new BoxMeshBuilder();
            var frame = new BoxMeshBuilder();
            var brass = new BoxMeshBuilder();

            // Outer mahogany surround jambs + pediment lintel + floor threshold.
            frame.AddBox(new Vector3(-doorW * 0.5f - 0.08f, doorH * 0.5f, 0.06f), new Vector3(0.16f, doorH + 0.16f, 0.16f));
            frame.AddBox(new Vector3(doorW * 0.5f + 0.08f, doorH * 0.5f, 0.06f), new Vector3(0.16f, doorH + 0.16f, 0.16f));
            frame.AddBox(new Vector3(0f, doorH + 0.11f, 0.08f), new Vector3(doorW + 0.44f, 0.22f, 0.20f));
            brass.AddBox(new Vector3(0f, doorH + 0.24f, 0.09f), new Vector3(doorW + 0.52f, 0.05f, 0.22f));
            brass.AddBox(new Vector3(0f, 0.02f, 0.06f), new Vector3(doorW + 0.08f, 0.025f, 0.18f));

            // Two closed ivory leaves with classic 4-panel recessed molding & twin brass doorknobs.
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * (leafW * 0.5f + 0.01f);
                ivory.AddBox(new Vector3(cx, doorH * 0.5f, 0.045f), new Vector3(leafW, doorH, 0.085f));
                float colW = leafW * 0.34f;
                for (int px = -1; px <= 1; px += 2)
                {
                    float xOff = cx + px * (leafW * 0.22f);
                    panel.AddBox(new Vector3(xOff, doorH * 0.69f, 0.095f), new Vector3(colW, doorH * 0.36f, 0.024f));
                    ivory.AddBox(new Vector3(xOff, doorH * 0.69f, 0.110f), new Vector3(colW * 0.74f, doorH * 0.29f, 0.014f));
                    panel.AddBox(new Vector3(xOff, doorH * 0.24f, 0.095f), new Vector3(colW, doorH * 0.26f, 0.024f));
                    ivory.AddBox(new Vector3(xOff, doorH * 0.24f, 0.110f), new Vector3(colW * 0.74f, doorH * 0.19f, 0.014f));
                }
                // Brass escutcheon plate & knob near center meeting seam.
                float knobX = side * 0.13f;
                brass.AddBox(new Vector3(knobX, 1.05f, 0.098f), new Vector3(0.055f, 0.21f, 0.025f));
                brass.AddBox(new Vector3(knobX, 1.05f, 0.140f), new Vector3(0.075f, 0.075f, 0.075f));
            }

            sharedDoorIvoryMesh = ivory.ToMesh("TohnoFakeDoorIvory");
            sharedDoorPanelMesh = panel.ToMesh("TohnoFakeDoorPanel");
            sharedDoorFrameMesh = frame.ToMesh("TohnoFakeDoorFrame");
            sharedDoorBrassMesh = brass.ToMesh("TohnoFakeDoorBrass");
        }

        static void BuildShardMeshes()
        {
            // 1. Central flat-faceted 6-sided crystalline memory prism with moonlit specular shading.
            var cv = new List<Vector3>(48);
            var cn = new List<Vector3>(48);
            var cc = new List<Color>(48);
            var ct = new List<int>(48);
            AddFacetedCrystal(cv, cn, cc, ct, Vector3.zero, sides: 6, rx: 0.165f, ryTop: 0.40f, ryBot: 0.34f, rz: 0.145f, isMain: true);
            sharedShardMesh = BuildColoredMesh("TohnoVoidMemoryShard", cv, cn, cc, ct);

            // 2. Three orbiting crystal micro-splinters in their own shared mesh so they counter-rotate independently.
            var sv = new List<Vector3>(96);
            var sn = new List<Vector3>(96);
            var sc = new List<Color>(96);
            var st = new List<int>(96);
            AddFacetedCrystal(sv, sn, sc, st, new Vector3( 0.26f,  0.15f,  0.09f), 4, 0.054f, 0.135f, 0.135f, 0.048f, isMain: false);
            AddFacetedCrystal(sv, sn, sc, st, new Vector3(-0.23f, -0.08f, -0.11f), 4, 0.048f, 0.115f, 0.115f, 0.044f, isMain: false);
            AddFacetedCrystal(sv, sn, sc, st, new Vector3( 0.05f, -0.21f,  0.22f), 4, 0.042f, 0.098f, 0.098f, 0.038f, isMain: false);
            sharedShardSplintersMesh = BuildColoredMesh("TohnoVoidShardSplinters", sv, sn, sc, st);

            // 3. Crossed ultra-thin vertical additive shimmer spire piercing the shard core.
            const float hw = 0.13f, yBot = -0.78f, yTop = 0.88f;
            sharedShardSpireMesh = new Mesh { name = "TohnoVoidShardSpire", hideFlags = HideFlags.HideAndDontSave };
            sharedShardSpireMesh.vertices = new[]
            {
                new Vector3(-hw, yBot, 0f), new Vector3(hw, yBot, 0f), new Vector3(hw, yTop, 0f), new Vector3(-hw, yTop, 0f),
                new Vector3(0f, yBot, -hw), new Vector3(0f, yBot, hw), new Vector3(0f, yTop, hw), new Vector3(0f, yTop, -hw),
            };
            sharedShardSpireMesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            sharedShardSpireMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            sharedShardSpireMesh.RecalculateNormals();
            sharedShardSpireMesh.RecalculateBounds();
        }

        static Mesh BuildColoredMesh(string name, List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static void AddFacetedCrystal(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 c, int sides, float rx, float ryTop, float ryBot, float rz, bool isMain)
        {
            var top = c + new Vector3(0f, ryTop, 0f);
            var bot = c + new Vector3(0f, -ryBot, 0f);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float eqOff = sides >= 6 ? 0.02f * ((i & 1) == 0 ? 1f : -1f) : 0f;
                ring[i] = c + new Vector3(Mathf.Cos(a) * rx, eqOff, Mathf.Sin(a) * rz);
            }
            var keyLightDir = new Vector3(-0.42f, 0.78f, -0.46f).normalized;
            var rimLightDir = new Vector3(0.65f, -0.25f, 0.71f).normalized;
            void Tri(Vector3 a, Vector3 b, Vector3 d)
            {
                var n = Vector3.Cross(b - a, d - a).normalized;
                float lit = 0.5f + 0.5f * Vector3.Dot(n, keyLightDir);
                float rim = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(n, rimLightDir)), 2.0f);
                var fc = Color.Lerp(new Color(0.24f, 0.36f, 0.62f, 1f), new Color(0.95f, 0.99f, 1.00f, 1f), Mathf.Clamp01(lit * 0.78f + rim * 0.44f));
                if (!isMain) fc *= 0.90f;
                fc.a = 1f;
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(d);
                norms.Add(n); norms.Add(n); norms.Add(n);
                cols.Add(fc); cols.Add(fc); cols.Add(fc);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Tri(top, ring[next], ring[i]);
                Tri(bot, ring[i], ring[next]);
            }
        }

        static Mesh BuildKeyMesh() => BuildVictorianKeyMesh("TohnoVoidMansionKey", scale: 2.95f, invertVertical: true);

        /// <summary>
        /// Builds a sculpted Victorian gothic tarnished-brass skeleton key (shared by world prop and first-person held viewmodel):
        /// 16-segment ogee-oval bow, twin trefoil ear-lobes, central gothic quatrefoil/diamond filigree, decorative crown finial,
        /// 8-sided lathe-turned barrel with 3 beveled collar rings, and stepped warded gothic key bit.
        /// </summary>
        internal static Mesh BuildVictorianKeyMesh(string meshName, float scale, bool invertVertical)
        {
            var b = new KeySculptBuilder(scale, invertVertical, yShift: invertVertical ? 0.045f : 0f);

            // 1. 16-segment smooth beveled gothic oval bow with subtle lower ogee pinch.
            const int bowSegs = 16;
            var bowPts = new Vector3[bowSegs];
            for (int i = 0; i < bowSegs; i++)
            {
                float a = (i / (float)bowSegs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float pinch = sa < 0f ? sa * sa : 0f;
                bowPts[i] = new Vector3(ca * 0.0275f * (1f - 0.24f * pinch), -0.024f + sa * 0.0355f - 0.0045f * pinch, 0f);
            }
            b.AddTubeLoop(bowPts, rInPlane: 0.0044f, rDepthZ: 0.0056f, crossSegs: 6, aoBase: 0.94f);

            // 2. Twin upper scrolled trefoil ear-lobes + lower shoulder scrollwork bosses.
            const int earSegs = 10;
            var earPts = new Vector3[earSegs];
            for (int side = -1; side <= 1; side += 2)
            {
                float ecx = side * 0.0245f;
                for (int i = 0; i < earSegs; i++)
                {
                    float a = (i / (float)earSegs) * Mathf.PI * 2f;
                    earPts[i] = new Vector3(ecx + Mathf.Cos(a) * 0.0112f, 0.0015f + Mathf.Sin(a) * 0.0115f, 0f);
                }
                b.AddTubeLoop(earPts, rInPlane: 0.0029f, rDepthZ: 0.0044f, crossSegs: 6, aoBase: 0.90f);
                b.AddFacetedDiamond(new Vector3(side * 0.0225f, -0.0465f, 0f), 0.0055f, 0.0068f, 0.0052f, ao: 0.88f, edge: 0.42f);
            }

            // 3. Central gothic quatrefoil/diamond filigree cross inside the bow.
            var bowC = new Vector3(0f, -0.024f, 0f);
            b.AddShadedBox(bowC, Quaternion.identity, new Vector3(0.050f, 0.0038f, 0.0056f), ao: 0.72f, edge: 0.16f);
            b.AddShadedBox(bowC, Quaternion.identity, new Vector3(0.0038f, 0.068f, 0.0056f), ao: 0.74f, edge: 0.18f);
            b.AddShadedBox(bowC, Quaternion.Euler(0f, 0f,  45f), new Vector3(0.026f, 0.0030f, 0.0046f), ao: 0.68f, edge: 0.14f);
            b.AddShadedBox(bowC, Quaternion.Euler(0f, 0f, -45f), new Vector3(0.026f, 0.0030f, 0.0046f), ao: 0.68f, edge: 0.14f);
            b.AddFacetedDiamond(bowC, rx: 0.0108f, ry: 0.0138f, rz: 0.0074f, ao: 0.98f, edge: 0.58f);

            // 4. Decorative gothic crown finial at bottom apex of the bow.
            b.AddLatheProfile(8, new (float y, float r, float ao, float edge)[]
            {
                (-0.0775f, 0.0008f, 0.98f, 0.65f), (-0.0705f, 0.0062f, 0.96f, 0.52f),
                (-0.0655f, 0.0036f, 0.50f, 0.00f), (-0.0620f, 0.0068f, 0.95f, 0.48f), (-0.0585f, 0.0048f, 0.65f, 0.08f),
            });

            // 5. 8-sided cylindrical lathe-turned barrel shaft with 3 sculpted bevel collar rings & pointed gothic tip.
            b.AddLatheProfile(8, new (float y, float r, float ao, float edge)[]
            {
                (0.0105f, 0.0072f, 0.64f, 0.08f), (0.0140f, 0.0116f, 0.94f, 0.48f), // Bow neck collar
                (0.0172f, 0.0114f, 1.00f, 0.58f), (0.0202f, 0.0062f, 0.48f, 0.00f),
                (0.0235f, 0.0096f, 0.98f, 0.50f), (0.0272f, 0.0056f, 0.78f, 0.14f),
                (0.0730f, 0.0054f, 0.85f, 0.16f), (0.0762f, 0.0086f, 0.96f, 0.50f), // Mid-shaft collar
                (0.0790f, 0.0058f, 0.50f, 0.00f), (0.0820f, 0.0098f, 1.00f, 0.62f),
                (0.0850f, 0.0058f, 0.50f, 0.00f), (0.0878f, 0.0084f, 0.95f, 0.46f),
                (0.0910f, 0.0053f, 0.85f, 0.16f), (0.1460f, 0.0052f, 0.86f, 0.18f), // Upper barrel
                (0.1492f, 0.0082f, 1.00f, 0.56f), (0.1528f, 0.0050f, 0.56f, 0.04f), // Tip collar
                (0.1585f, 0.0056f, 0.92f, 0.36f), (0.1685f, 0.0008f, 1.00f, 0.68f), // Pointed tip
            });

            // 6. Intricate warded gothic key bit with stepped cross-notches & proud beveled wards.
            b.AddShadedBox(new Vector3(0.0220f, 0.1420f, 0f), Quaternion.identity, new Vector3(0.036f, 0.0068f, 0.0076f), ao: 0.94f, edge: 0.38f);
            b.AddShadedBox(new Vector3(0.0200f, 0.1160f, 0f), Quaternion.identity, new Vector3(0.032f, 0.0064f, 0.0076f), ao: 0.88f, edge: 0.30f);
            b.AddShadedBox(new Vector3(0.0102f, 0.1290f, 0f), Quaternion.identity, new Vector3(0.0088f, 0.024f, 0.0060f), ao: 0.64f, edge: 0.08f);
            b.AddShadedBox(new Vector3(0.0210f, 0.1290f, 0f), Quaternion.identity, new Vector3(0.0054f, 0.024f, 0.0068f), ao: 0.86f, edge: 0.28f);
            b.AddShadedBox(new Vector3(0.0210f, 0.1290f, 0f), Quaternion.identity, new Vector3(0.0160f, 0.0050f, 0.0062f), ao: 0.80f, edge: 0.24f);
            b.AddShadedBox(new Vector3(0.0365f, 0.1392f, 0f), Quaternion.identity, new Vector3(0.0086f, 0.0112f, 0.0074f), ao: 0.98f, edge: 0.48f);
            b.AddShadedBox(new Vector3(0.0345f, 0.1188f, 0f), Quaternion.identity, new Vector3(0.0086f, 0.0112f, 0.0074f), ao: 0.92f, edge: 0.38f);
            b.AddShadedBox(new Vector3(0.0315f, 0.1290f, 0f), Quaternion.identity, new Vector3(0.0052f, 0.0120f, 0.0056f), ao: 0.60f, edge: 0.06f);
            b.AddShadedBox(new Vector3(0.0165f, 0.1468f, 0f), Quaternion.identity, new Vector3(0.0072f, 0.0044f, 0.0062f), ao: 0.96f, edge: 0.45f);
            b.AddShadedBox(new Vector3(0.0285f, 0.1112f, 0f), Quaternion.identity, new Vector3(0.0066f, 0.0044f, 0.0062f), ao: 0.86f, edge: 0.32f);

            return b.ToMesh(meshName);
        }

        static void BuildSanctuaryMeshes()
        {
            // Aoko's iconic antique round Mystic Eye Killer spectacles hovering above a delicate moonlit shrine pedestal ring.
            var frame = new BoxMeshBuilder(shadeMetallic: true);
            const float eyeOffsetX = 0.185f;
            const float rimR = 0.135f;
            const int rimSegs = 12;

            // Twin round antique silver-gold wire spectacle rims.
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * eyeOffsetX;
                for (int s = 0; s < rimSegs; s++)
                {
                    float a0 = (s / (float)rimSegs) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)rimSegs) * Mathf.PI * 2f;
                    float am = (a0 + a1) * 0.5f;
                    float segLen = 2f * rimR * Mathf.Sin(Mathf.PI / rimSegs) + 0.010f;
                    var p = new Vector3(cx + Mathf.Cos(am) * rimR, Mathf.Sin(am) * rimR, 0.14f);
                    frame.AddRotatedBox(p, Quaternion.Euler(0f, 0f, am * Mathf.Rad2Deg + 90f), new Vector3(segLen, 0.028f, 0.030f));
                }

                // Temple end-piece lug + slender temple arm sweeping back + curved ear-hook.
                float outerX = side * (eyeOffsetX + rimR + 0.015f);
                frame.AddBox(new Vector3(outerX, 0.020f, 0.13f), new Vector3(0.034f, 0.026f, 0.044f));
                frame.AddBox(new Vector3(outerX, 0.020f, -0.065f), new Vector3(0.022f, 0.022f, 0.42f));
                frame.AddRotatedBox(new Vector3(outerX, -0.055f, -0.295f), Quaternion.Euler(42f, 0f, 0f), new Vector3(0.022f, 0.022f, 0.14f));
            }

            // Arched central nose bridge between the two lenses.
            frame.AddBox(new Vector3(0f, 0.032f, 0.14f), new Vector3(0.112f, 0.024f, 0.028f));
            frame.AddBox(new Vector3(-0.056f, 0.012f, 0.14f), new Vector3(0.026f, 0.038f, 0.028f));
            frame.AddBox(new Vector3( 0.056f, 0.012f, 0.14f), new Vector3(0.026f, 0.038f, 0.028f));

            // Delicate floating moonlit shrine pedestal halo ring beneath the spectacles (y = -0.34 m).
            const int shrineSegs = 16;
            const float shrineR = 0.34f;
            for (int s = 0; s < shrineSegs; s++)
            {
                float a0 = (s / (float)shrineSegs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)shrineSegs) * Mathf.PI * 2f;
                float am = (a0 + a1) * 0.5f;
                float segLen = 2f * shrineR * Mathf.Sin(Mathf.PI / shrineSegs) + 0.010f;
                var p = new Vector3(Mathf.Cos(am) * shrineR, -0.34f, Mathf.Sin(am) * shrineR);
                frame.AddRotatedBox(p, Quaternion.Euler(0f, -am * Mathf.Rad2Deg, 0f), new Vector3(0.024f, 0.022f, segLen));
            }
            // Four delicate cardinal filigree diamond accents on the moonlit ring.
            for (int c = 0; c < 4; c++)
            {
                float a = c * Mathf.PI * 0.5f;
                var p = new Vector3(Mathf.Cos(a) * shrineR, -0.30f, Mathf.Sin(a) * shrineR);
                frame.AddRotatedBox(p, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 45f), new Vector3(0.042f, 0.042f, 0.042f));
            }
            sharedSanctuaryMesh = frame.ToMesh("TohnoVoidAokoSanctuary");

            // Translucent twin circular lenses mounted inside the spectacle rims.
            var verts = new List<Vector3>(32);
            var uvs = new List<Vector2>(32);
            var tris = new List<int>(72);
            const float lensR = rimR - 0.010f;
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * eyeOffsetX;
                int centerIdx = verts.Count;
                verts.Add(new Vector3(cx, 0f, 0.14f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s < rimSegs; s++)
                {
                    float a = (s / (float)rimSegs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    verts.Add(new Vector3(cx + ca * lensR, sa * lensR, 0.14f));
                    uvs.Add(new Vector2(0.5f + ca * 0.45f, 0.5f + sa * 0.45f));
                }
                for (int s = 0; s < rimSegs; s++)
                {
                    int i0 = centerIdx + 1 + s;
                    int i1 = centerIdx + 1 + ((s + 1) % rimSegs);
                    tris.Add(centerIdx); tris.Add(i1); tris.Add(i0);
                    tris.Add(centerIdx); tris.Add(i0); tris.Add(i1);
                }
            }
            sharedSanctuaryLensMesh = new Mesh { name = "TohnoVoidAokoLenses", hideFlags = HideFlags.HideAndDontSave };
            sharedSanctuaryLensMesh.SetVertices(verts);
            sharedSanctuaryLensMesh.SetUVs(0, uvs);
            sharedSanctuaryLensMesh.SetTriangles(tris, 0);
            sharedSanctuaryLensMesh.RecalculateNormals();
            sharedSanctuaryLensMesh.RecalculateBounds();

            // Soft rising moonlit sanctuary aura column (12-sided tapered veil with seamless base & top alpha fade).
            const int colSegs = 12;
            float[] ringY = { 0.04f, 0.46f, 1.58f, 2.40f };
            float[] ringR = { 0.37f, 0.34f, 0.28f, 0.23f };
            float[] ringA = { 0.00f, 0.95f, 0.52f, 0.00f };
            var cv = new List<Vector3>(4 * (colSegs + 1));
            var cu = new List<Vector2>(4 * (colSegs + 1));
            var cc = new List<Color>(4 * (colSegs + 1));
            var ct = new List<int>(3 * colSegs * 6);
            for (int r = 0; r < 4; r++)
            {
                float vCoord = r / 3f;
                for (int s = 0; s <= colSegs; s++)
                {
                    float uCoord = s / (float)colSegs;
                    float a = uCoord * Mathf.PI * 2f;
                    cv.Add(new Vector3(Mathf.Cos(a) * ringR[r], ringY[r], Mathf.Sin(a) * ringR[r]));
                    cu.Add(new Vector2(uCoord, vCoord));
                    cc.Add(new Color(1f, 1f, 1f, ringA[r]));
                }
            }
            int stride = colSegs + 1;
            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s < colSegs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = (r + 1) * stride + s;
                    ct.Add(i0); ct.Add(i1); ct.Add(i1 + 1);
                    ct.Add(i0); ct.Add(i1 + 1); ct.Add(i0 + 1);
                }
            }
            sharedSanctuaryColumnMesh = new Mesh { name = "TohnoVoidSanctuaryColumn", hideFlags = HideFlags.HideAndDontSave };
            sharedSanctuaryColumnMesh.SetVertices(cv);
            sharedSanctuaryColumnMesh.SetUVs(0, cu);
            sharedSanctuaryColumnMesh.SetColors(cc);
            sharedSanctuaryColumnMesh.SetTriangles(ct, 0);
            sharedSanctuaryColumnMesh.RecalculateNormals();
            sharedSanctuaryColumnMesh.RecalculateBounds();

            // 6 orbiting rising pearl-cyan crystal motes in a serene ascending spiral above the shrine halo.
            var mv = new List<Vector3>(144);
            var mn = new List<Vector3>(144);
            var mc = new List<Color>(144);
            var mt = new List<int>(144);
            for (int i = 0; i < 6; i++)
            {
                float t = i / 6f;
                float a = t * Mathf.PI * 2f + 0.35f;
                float rad = 0.25f + 0.12f * Mathf.Sin(t * Mathf.PI);
                float y = 0.34f + t * 1.48f;
                float sz = 0.024f + 0.008f * ((i & 1) == 0 ? 1f : 0f);
                AddFacetedCrystal(mv, mn, mc, mt, new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad), 4, sz, sz * 1.65f, sz * 1.65f, sz, isMain: true);
            }
            sharedSanctuaryMotesMesh = BuildColoredMesh("TohnoVoidSanctuaryMotes", mv, mn, mc, mt);
        }

        static Texture2D BuildFakeDoorRevealTex()
        {
            // Authentic Tsukihime Death-Line spiderweb fusing a Fake Door's seam & lock shut (zero neon UI X-box!).
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                name = "TohnoFakeDoorRevealTex",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            // 7 asymmetric organic crimson fracture rays radiating from the central lock seam (0.50, 0.44).
            float[] rayAngles = { 0.18f, 0.86f, 1.54f, 2.28f, 3.02f, 3.88f, 4.78f, 5.56f };
            float[] rayLengths = { 0.42f, 0.46f, 0.50f, 0.44f, 0.40f, 0.45f, 0.48f, 0.43f };
            const float cx = 0.50f, cy = 0.44f;

            for (int y = 0; y < s; y++)
            {
                float v = (y + 0.5f) / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s;
                    float dx = u - cx;
                    float dy = v - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edgeFade = SmoothEdge(0.03f, 0.12f, Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)));
                    if (edgeFade <= 0.002f)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    // Hairline jagged vertical Death Line fusing the central meeting seam of the two fake leaves.
                    float seamWarp = 0.014f * Mathf.Sin(v * 26f + 0.4f) + 0.007f * Mathf.Cos(v * 57f);
                    float seamDist = Mathf.Abs((u - cx) + seamWarp);
                    float seamLine = (1f - SmoothEdge(0.002f, 0.013f, seamDist)) * SmoothEdge(0.08f, 0.20f, v) * (1f - SmoothEdge(0.84f, 0.95f, v));
                    float seamCore = (1f - SmoothEdge(0.0005f, 0.005f, seamDist)) * SmoothEdge(0.08f, 0.20f, v) * (1f - SmoothEdge(0.84f, 0.95f, v));

                    // Organic jagged branching Death-Line cracks spiderwebbing outward from the lock Death Point.
                    float crackMask = 0f;
                    float coreMask = 0f;
                    for (int r = 0; r < rayAngles.Length; r++)
                    {
                        float a = rayAngles[r];
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float along = dx * ca + dy * sa;
                        if (along < -0.01f || along > rayLengths[r]) continue;
                        float perp = -dx * sa + dy * ca;
                        float bend = 0.022f * Mathf.Sin(along * 18f + r * 2.1f) + 0.010f * Mathf.Cos(along * 41f + r);
                        float d = Mathf.Abs(perp + bend);
                        float taper = 1f - SmoothEdge(rayLengths[r] * 0.55f, rayLengths[r], along);
                        float wOuter = Mathf.Lerp(0.014f, 0.005f, along / rayLengths[r]);
                        float wCore = wOuter * 0.36f;
                        crackMask = Mathf.Max(crackMask, (1f - SmoothEdge(wOuter * 0.2f, wOuter, d)) * taper);
                        coreMask = Mathf.Max(coreMask, (1f - SmoothEdge(0f, wCore, d)) * taper);
                    }

                    // Sinister glowing crimson Point of Death over the dead keyhole seam.
                    float dpAura = (1f - SmoothEdge(0.012f, 0.075f, dist)) * 0.72f;
                    float dpCore = 1f - SmoothEdge(0.005f, 0.024f, dist);

                    float alpha = Mathf.Clamp01((Mathf.Max(seamLine * 0.90f, crackMask * 0.94f) + dpAura + dpCore) * edgeFade);
                    float hot = Mathf.Clamp01(Mathf.Max(seamCore, coreMask) * 0.85f + dpCore);
                    px[y * s + x] = new Color(1f, Mathf.Lerp(0.10f, 0.82f, hot), Mathf.Lerp(0.16f, 0.86f, hot), alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildProceduralTex(string name, int w, int h, Func<float, float, Color> pixelFn)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixelFn((x + 0.5f) / w, v);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildSoftBeaconTex() => BuildProceduralTex("TohnoVoidBeaconTex", 64, 64, (u, v) =>
        {
            float dx = u * 2f - 1f, dy = v * 2f - 1f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 2.1f);
            return new Color(1f, 1f, 1f, a);
        });

        static Texture2D BuildShardFilamentTex() => BuildProceduralTex("TohnoVoidShardFilamentTex", 64, 128, (u, v) =>
        {
            // Razor-delicate vertical light-shimmer needle tapering gracefully to zero above & below the shard.
            float xDist = Mathf.Abs(u * 2f - 1f);
            float core = Mathf.Pow(Mathf.Clamp01(1f - xDist), 7.5f);
            float aura = Mathf.Pow(Mathf.Clamp01(1f - xDist), 2.4f) * 0.42f;
            float vFade = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI), 1.45f);
            float coreBoost = 1f + 0.55f * Mathf.Exp(-Mathf.Pow((v - 0.47f) / 0.16f, 2f));
            float a = Mathf.Clamp01((core + aura) * vFade * coreBoost);
            return new Color(1f, 1f, 1f, a);
        });

        static Texture2D BuildSanctuaryAuraTex() => BuildProceduralTex("TohnoVoidSanctuaryAuraTex", 64, 64, (u, v) =>
        {
            // Soft rising moonlit veil with delicate vertical light-curtain ribbons wrapping seamlessly around the column.
            float vFade = SmoothEdge(0.0f, 0.22f, v) * (1f - SmoothEdge(0.55f, 1.0f, v));
            float streaks = 0.62f + 0.24f * Mathf.Sin(u * Mathf.PI * 12f) + 0.14f * Mathf.Cos(u * Mathf.PI * 20f + 1.1f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(vFade * streaks * 0.85f));
        });

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-4f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        sealed class BoxMeshBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>(128);
            readonly List<Vector3> normals = new List<Vector3>(128);
            readonly List<Color> colors;
            readonly List<int> tris = new List<int>(192);
            readonly bool shadeMetallic;

            public BoxMeshBuilder(bool shadeMetallic = false)
            {
                this.shadeMetallic = shadeMetallic;
                if (shadeMetallic) colors = new List<Color>(128);
            }

            static readonly Vector3 LightDir = new Vector3(-0.35f, 0.75f, -0.56f).normalized;
            internal static readonly Vector3[] FaceNormals =
            {
                Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down
            };
            internal static readonly Vector3[,] FaceCorners =
            {
                { new Vector3(-0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f) },
                { new Vector3( 0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f) },
                { new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f, 0.5f) },
                { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f,-0.5f) },
                { new Vector3(-0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f) },
                { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3(-0.5f,-0.5f, 0.5f) },
            };

            public void AddBox(Vector3 center, Vector3 size) => AddRotatedBox(center, Quaternion.identity, size);

            public void AddRotatedBox(Vector3 center, Quaternion rot, Vector3 size)
            {
                for (int f = 0; f < 6; f++)
                {
                    int b = verts.Count;
                    var n = rot * FaceNormals[f];
                    Color vc = Color.white;
                    if (shadeMetallic)
                    {
                        float lit = Mathf.Lerp(0.42f, 1.15f, 0.5f + 0.5f * Vector3.Dot(n, LightDir));
                        vc = new Color(lit, lit * 0.92f, lit * 0.72f, 1f);
                    }
                    for (int c = 0; c < 4; c++)
                    {
                        var k = FaceCorners[f, c];
                        verts.Add(center + rot * new Vector3(k.x * size.x, k.y * size.y, k.z * size.z));
                        normals.Add(n);
                        if (shadeMetallic) colors.Add(vc);
                    }
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(verts);
                m.SetNormals(normals);
                if (shadeMetallic) m.SetColors(colors);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        sealed class KeySculptBuilder
        {
            static readonly Vector3 KeyLight = new Vector3(-0.42f, 0.72f, -0.55f).normalized;
            static readonly Vector3 RimLight = new Vector3( 0.70f, 0.28f, -0.66f).normalized;
            static readonly Vector3 ViewDir  = new Vector3(-0.18f, 0.12f, -0.97f).normalized;
            static readonly Vector3 HalfKey  = (KeyLight + ViewDir).normalized;
            static readonly Vector3 HalfRim  = (RimLight + ViewDir).normalized;
            static readonly Color DarkBronze = new Color(0.26f, 0.165f, 0.072f, 1f);
            static readonly Color WarmBrass  = new Color(0.78f, 0.58f,  0.24f,  1f);
            static readonly Color Champagne  = new Color(1.18f, 1.06f,  0.72f,  1f);

            readonly List<Vector3> verts = new List<Vector3>(768);
            readonly List<Vector3> norms = new List<Vector3>(768);
            readonly List<Color> cols = new List<Color>(768);
            readonly List<int> tris = new List<int>(1536);
            readonly float scale;
            readonly bool invertVertical;
            readonly float yShift;

            public KeySculptBuilder(float scale, bool invertVertical, float yShift)
            {
                this.scale = scale;
                this.invertVertical = invertVertical;
                this.yShift = yShift;
            }

            void PushVert(Vector3 p, Vector3 n, float ao, float edge)
            {
                var wp = invertVertical ? new Vector3(p.x, -p.y + yShift, -p.z) * scale : new Vector3(p.x, p.y + yShift, p.z) * scale;
                var wn = (invertVertical ? new Vector3(n.x, -n.y, -n.z) : n).normalized;
                float ndotl = Mathf.Clamp01(0.5f + 0.5f * Vector3.Dot(wn, KeyLight));
                var col = Color.Lerp(DarkBronze, WarmBrass, Mathf.SmoothStep(0.06f, 0.94f, ndotl) * ao);
                float spec1 = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(wn, HalfKey)), 9f);
                float spec2 = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(wn, HalfRim)), 7f);
                col = Color.Lerp(col, Champagne, Mathf.Clamp01((spec1 * 0.88f + spec2 * 0.42f + edge * 0.24f) * ao));
                col.a = 1f;
                verts.Add(wp);
                norms.Add(wn);
                cols.Add(col);
            }

            public void AddTubeLoop(Vector3[] pts, float rInPlane, float rDepthZ, int crossSegs, float aoBase)
            {
                int nSegs = pts.Length, baseV = verts.Count;
                for (int s = 0; s < nSegs; s++)
                {
                    var tang = (pts[(s + 1) % nSegs] - pts[(s + nSegs - 1) % nSegs]).normalized;
                    var outN = new Vector3(tang.y, -tang.x, 0f).normalized;
                    for (int k = 0; k < crossSegs; k++)
                    {
                        float phi = (k / (float)crossSegs) * Mathf.PI * 2f;
                        float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                        var p = pts[s] + outN * (cp * rInPlane) + Vector3.forward * (sp * rDepthZ);
                        var n = (outN * cp + Vector3.forward * sp).normalized;
                        float ao = aoBase * Mathf.Lerp(0.56f, 1.04f, 0.5f + 0.5f * cp);
                        PushVert(p, n, ao, Mathf.Clamp01(cp * 0.45f + Mathf.Abs(sp) * 0.20f));
                    }
                }
                for (int s = 0; s < nSegs; s++)
                {
                    int r0 = baseV + s * crossSegs;
                    int r1 = baseV + ((s + 1) % nSegs) * crossSegs;
                    for (int k = 0; k < crossSegs; k++)
                    {
                        int k1 = (k + 1) % crossSegs;
                        tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r1 + k1);
                        tris.Add(r0 + k); tris.Add(r1 + k1); tris.Add(r0 + k1);
                    }
                }
            }

            public void AddLatheProfile(int sides, (float y, float r, float ao, float edge)[] rings)
            {
                int nR = rings.Length, baseV = verts.Count;
                for (int ri = 0; ri < nR; ri++)
                {
                    float y = rings[ri].y, r = rings[ri].r;
                    float dy = ri == 0 ? rings[1].y - y : (ri == nR - 1 ? y - rings[ri - 1].y : rings[ri + 1].y - rings[ri - 1].y);
                    float dr = ri == 0 ? rings[1].r - r : (ri == nR - 1 ? r - rings[ri - 1].r : rings[ri + 1].r - rings[ri - 1].r);
                    var slopeN = new Vector2(dy, -dr).normalized;
                    for (int s = 0; s < sides; s++)
                    {
                        float a = (s / (float)sides) * Mathf.PI * 2f;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        PushVert(new Vector3(ca * r, y, sa * r), new Vector3(ca * slopeN.x, slopeN.y, sa * slopeN.x), rings[ri].ao, rings[ri].edge);
                    }
                }
                for (int ri = 0; ri < nR - 1; ri++)
                {
                    int r0 = baseV + ri * sides, r1 = r0 + sides;
                    for (int s = 0; s < sides; s++)
                    {
                        int s1 = (s + 1) % sides;
                        tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r1 + s1);
                        tris.Add(r0 + s); tris.Add(r1 + s1); tris.Add(r0 + s1);
                    }
                }
                int botC = verts.Count;
                PushVert(new Vector3(0f, rings[0].y, 0f), Vector3.down, rings[0].ao, rings[0].edge);
                int topRing = baseV + (nR - 1) * sides, topC = verts.Count;
                PushVert(new Vector3(0f, rings[nR - 1].y, 0f), Vector3.up, rings[nR - 1].ao, rings[nR - 1].edge);
                for (int s = 0; s < sides; s++)
                {
                    int s1 = (s + 1) % sides;
                    tris.Add(botC); tris.Add(baseV + s); tris.Add(baseV + s1);
                    tris.Add(topC); tris.Add(topRing + s1); tris.Add(topRing + s);
                }
            }

            public void AddFacetedDiamond(Vector3 c, float rx, float ry, float rz, float ao, float edge)
            {
                var pts = new[]
                {
                    c + new Vector3(0f, ry, 0f), c + new Vector3(rx, 0f, 0f), c + new Vector3(0f, -ry, 0f),
                    c + new Vector3(-rx, 0f, 0f), c + new Vector3(0f, 0f, rz), c + new Vector3(0f, 0f, -rz),
                };
                int[] idx = { 4, 1, 0, 4, 2, 1, 4, 3, 2, 4, 0, 3, 5, 0, 1, 5, 1, 2, 5, 2, 3, 5, 3, 0 };
                for (int i = 0; i < idx.Length; i += 3)
                {
                    var a = pts[idx[i]];
                    var b = pts[idx[i + 1]];
                    var d = pts[idx[i + 2]];
                    var n = Vector3.Cross(b - a, d - a).normalized;
                    int v = verts.Count;
                    PushVert(a, n, ao, edge);
                    PushVert(b, n, ao, edge);
                    PushVert(d, n, ao, edge);
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                }
            }

            public void AddShadedBox(Vector3 c, Quaternion rot, Vector3 size, float ao, float edge)
            {
                for (int f = 0; f < 6; f++)
                {
                    int v = verts.Count;
                    var n = rot * BoxMeshBuilder.FaceNormals[f];
                    for (int k = 0; k < 4; k++)
                    {
                        var o = BoxMeshBuilder.FaceCorners[f, k];
                        PushVert(c + rot * new Vector3(o.x * size.x, o.y * size.y, o.z * size.z), n, ao, edge);
                    }
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                }
            }

            public Mesh ToMesh(string name) => BuildColoredMesh(name, verts, norms, cols, tris);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedDoorIvoryMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorPanelMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorFrameMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorBrassMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedShardMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedShardSplintersMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedShardSpireMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedKeyMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryLensMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryColumnMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryMotesMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorIvoryMat);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorPanelMat);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorFrameMat);
            ViewRuntimeUtils.DestroySafe(ref sharedDoorBrassMat);
            ViewRuntimeUtils.DestroySafe(ref sharedFakeRevealMat);
            ViewRuntimeUtils.DestroySafe(ref sharedFakeRevealTex);
            ViewRuntimeUtils.DestroySafe(ref sharedShardMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShardFilamentMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShardFilamentTex);
            ViewRuntimeUtils.DestroySafe(ref sharedKeyMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryLensMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryAuraMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSanctuaryAuraTex);
            ViewRuntimeUtils.DestroySafe(ref sharedGlowBeaconMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBeaconTex);
        }
    }
}
