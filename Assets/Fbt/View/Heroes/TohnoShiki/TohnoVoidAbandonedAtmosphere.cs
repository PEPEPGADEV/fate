using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only abandoned-mansion atmospheric dressings inside Tohno's Void Trial:
    /// photorealistic tattered corner spider-silk cobwebs across doorways, staircases and arches;
    /// volumetric crossed moonlight shafts with leaded-window floor projection pools;
    /// deep smoke-stained coffered gothic ceilings &amp; dark mahogany rafters;
    /// and single-draw-call two-tier drifting dust motes &amp; Mystic-Eyes crimson Death-Ash embers.
    /// All elements stay hidden while glasses are ON and emerge within the Mystic Eyes perception horizon.
    /// </summary>
    internal sealed class TohnoVoidAbandonedAtmosphere
    {
        const int DustMoteCount = 96;
        const float DustHalfSpanMeters = 10.5f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");

        static Mesh sharedQuadMesh;
        static Mesh sharedCeilingPlasterMesh;
        static Mesh sharedCeilingBeamMesh;
        static Texture2D sharedCobwebTex;
        static Texture2D sharedDustTex;
        static Texture2D sharedMoonbeamTex;
        static Texture2D sharedMoonPoolTex;
        static Material sharedCobwebMat;
        static Material sharedDustMat;
        static Material sharedMoonbeamMat;
        static Material sharedMoonPoolMat;
        static Material sharedCeilingPlasterMat;
        static Material sharedCeilingBeamMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        struct CobwebAnchor
        {
            public Vector3 WorldPos;
            public float BaseYaw;
            public float Pitch;
            public float ScaleX;
            public float ScaleY;
            public float SwayPhase;
        }

        struct MoonbeamInstance
        {
            public Vector3 WorldPos;
            public MeshRenderer PlaneA;
            public MeshRenderer PlaneB;
            public MeshRenderer FloorPool;
        }

        struct DustSpec
        {
            public Vector3 Offset;
            public float Size;
            public float Speed;
            public float Phase;
            public float DriftAmp;
            public Color BaseCol;
            public bool IsCrimsonAsh;
        }

        // Landmark upper-corner cobweb anchors (local meters relative to MansionCenter + local height above floor).
        static readonly (float lx, float lz, float floorY, float heightOff, float yaw, float sx, float sy)[] CobwebLayouts =
        {
            // Grand Entrance Foyer: Main Mahogany Doors (#1), Grand Staircase newels & arches, Chandelier web
            (-1.65f, -21.25f, 2.56f, 2.25f,   8f, 1.55f, 1.45f),
            ( 1.65f, -21.25f, 2.56f, 2.25f, 172f, 1.55f, 1.45f),
            (-3.45f,   2.15f, 2.56f, 1.45f,  25f, 1.35f, 1.25f),
            ( 3.45f,   2.15f, 2.56f, 1.45f, 155f, 1.35f, 1.25f),
            (-3.35f,   9.45f, 5.76f, 1.55f,  14f, 1.50f, 1.35f),
            ( 3.35f,   9.45f, 5.76f, 1.55f, 166f, 1.50f, 1.35f),
            (-12.25f, -7.80f, 2.56f, 2.45f,  86f, 1.85f, 1.65f),
            (-12.25f,-13.90f, 2.56f, 2.45f,  94f, 1.85f, 1.65f),
            ( 12.25f, -7.80f, 2.56f, 2.45f, -86f, 1.85f, 1.65f),
            ( 12.25f,-13.90f, 2.56f, 2.45f, -94f, 1.85f, 1.65f),
            ( -1.80f,  2.80f, 5.76f, 2.25f,  42f, 2.05f, 1.65f),
            (  1.80f,  2.80f, 5.76f, 2.25f,-138f, 2.05f, 1.65f),
            // 2F North Landing doorways (#17, #18) & 2F suites (#19, #20, #21, #22)
            (-16.10f, 11.75f, 5.76f, 2.20f,  88f, 1.45f, 1.35f),
            ( 16.10f, 11.75f, 5.76f, 2.20f, -88f, 1.45f, 1.35f),
            (-24.45f, 18.10f, 5.76f, 2.20f,  90f, 1.45f, 1.35f),
            ( 24.45f, 18.10f, 5.76f, 2.20f, -90f, 1.45f, 1.35f),
            (-39.15f, 27.10f, 5.76f, 2.20f,  90f, 1.50f, 1.40f),
            ( 39.15f, 27.10f, 5.76f, 2.20f, -90f, 1.50f, 1.40f),
            ( 44.20f, 29.60f, 5.76f, 2.15f,  35f, 1.65f, 1.50f),
            ( 52.10f, 29.20f, 5.76f, 1.95f,-145f, 1.55f, 1.40f),
            (-34.20f, 26.90f, 5.76f, 1.85f, -35f, 1.55f, 1.40f),
            // West Parlor / Ballroom / Conservatory doorways & cold dead hearth
            (-27.05f,-16.15f, 2.56f, 2.20f,   5f, 1.45f, 1.35f),
            (-39.15f,-11.95f, 2.56f, 2.20f,  90f, 1.45f, 1.35f),
            (-38.60f, -3.85f, 2.56f, 2.05f,  84f, 1.70f, 1.50f),
            (-29.20f, -6.20f, 2.56f, 1.35f,  45f, 1.35f, 1.25f),
            (-48.45f,-16.15f, 2.56f, 2.20f,  -8f, 1.50f, 1.40f),
            (-51.10f,-26.50f, 2.56f, 1.95f,  55f, 1.60f, 1.45f),
            // East Dining / Great Library / Servants / Kohaku Tatami doorways
            ( 27.05f,-16.15f, 2.56f, 2.20f, 175f, 1.45f, 1.35f),
            ( 39.15f,-11.95f, 2.56f, 2.20f, -90f, 1.45f, 1.35f),
            ( 29.20f, -4.10f, 2.56f, 1.45f, -40f, 1.45f, 1.30f),
            ( 46.80f, -5.20f, 2.56f, 2.30f, -55f, 1.65f, 1.50f),
            ( 46.80f,  3.80f, 2.56f, 2.30f, -35f, 1.65f, 1.50f),
            ( 36.95f,-27.05f, 2.56f, 2.20f, -88f, 1.45f, 1.35f),
            // South Forecourt portico columns & North Rose Garden French doors / fountain rim
            ( -2.85f,-24.05f, 2.56f, 2.75f,  20f, 1.60f, 1.45f),
            (  2.85f,-24.05f, 2.56f, 2.75f, 160f, 1.60f, 1.45f),
            (-18.65f, 31.55f, 2.56f, 2.25f,  86f, 1.55f, 1.45f),
            ( 18.65f, 31.55f, 2.56f, 2.25f, -86f, 1.55f, 1.45f),
            ( -2.20f, 28.16f, 2.56f, 1.35f,  45f, 1.25f, 1.15f),
            (  2.20f, 28.16f, 2.56f, 1.35f,-135f, 1.25f, 1.15f),
        };

        // Volumetric cold nocturnal moonlight shafts + leaded-window floor pools aligned to real exterior mansion windows.
        // yaw = horizontal direction light travels INTO the room; pitch tilts top toward the window and bottom onto the floor.
        static readonly (float lx, float lz, float floorY, float yaw, float pitch, float sx, float sy)[] MoonbeamLayouts =
        {
            (  0.00f,  13.95f, 5.76f, 180f, 38f, 3.6f, 4.25f), // 2F Grand North Arched Window (landing lz ∈ [9.6, 16.0])
            (-54.85f,  -6.50f, 2.56f,  88f, 42f, 2.8f, 4.05f), // 1F West Sunroom Conservatory glass wall (unobstructed bay)
            ( 54.90f,  -3.80f, 2.56f, -88f, 42f, 2.5f, 4.05f), // 1F East Great Library central tall window aisle
            (-54.85f, -33.40f, 2.56f,  86f, 42f, 2.7f, 4.05f), // 1F SW Grand Ballroom tall west curtained window
            ( 44.50f,  37.05f, 5.76f, 176f, 40f, 2.4f, 4.20f), // 2F Shiki's Bedroom north curtained window
            (-51.50f,  37.05f, 5.76f,-176f, 40f, 2.4f, 4.20f), // 2F Akiha's Study north curtained window
            ( -7.80f,   7.65f, 2.56f, 178f, 42f, 2.2f, 3.60f), // 1F Grand Foyer north-west curtained window (below balcony)
            ( 54.85f, -21.50f, 2.56f, -88f, 42f, 2.8f, 3.90f), // 1F SE Kohaku's Tatami Annex east tall shoji window
        };

        GameObject rootGo;
        GameObject ceilingRoot;
        MeshRenderer[] cobwebRenderers;
        CobwebAnchor[] cobwebAnchors;
        MoonbeamInstance[] moonbeamInstances;

        GameObject dustGo;
        Mesh dustMesh;
        MeshRenderer dustRenderer;
        DustSpec[] dustSpecs;
        Vector3[] dustVerts;
        Vector2[] dustUvs;
        Color[] dustColors;
        int[] dustTris;

        MaterialPropertyBlock propBlock;
        bool initialized;

        public void Step(
            Transform parent,
            Vector3 heroWorld,
            float revealAlpha,
            float baseHorizonMeters,
            float horizonMeters,
            float waveRadius,
            float escapeLift,
            float pulseClock,
            bool inMansionVoid)
        {
            if (!inMansionVoid || (revealAlpha <= 0.004f && baseHorizonMeters <= 0.05f))
            {
                Hide();
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);
            if (ceilingRoot != null && !ceilingRoot.activeSelf) ceilingRoot.SetActive(true);

            float effHorizon = horizonMeters + escapeLift * 14f;

            // 1. Update hanging cobwebs around nearby doorways, stairs, archways & furniture.
            if (cobwebRenderers != null && cobwebAnchors != null)
            {
                for (int i = 0; i < cobwebAnchors.Length; i++)
                {
                    var mr = cobwebRenderers[i];
                    if (mr == null) continue;
                    ref readonly var a = ref cobwebAnchors[i];
                    var rel = a.WorldPos - heroWorld;
                    float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                    float baseVis = baseHorizonMeters > 0.05f ? (1f - SmoothEdge(baseHorizonMeters * 0.14f, baseHorizonMeters * 0.88f, dist3D)) * 0.48f : 0f;
                    float waveClip = 1f - SmoothEdge(waveRadius - 2.0f, waveRadius + 0.4f, dist3D);
                    float horFade = 1f - SmoothEdge(effHorizon * 0.38f, effHorizon * 1.02f, dist3D);
                    float vis = Mathf.Max(baseVis, revealAlpha * waveClip * horFade);
                    bool show = vis > 0.015f;
                    if (mr.gameObject.activeSelf != show)
                        mr.gameObject.SetActive(show);
                    if (!show) continue;

                    float sway = Mathf.Sin(pulseClock * 0.95f + a.SwayPhase) * 2.2f;
                    mr.transform.rotation = Quaternion.Euler(a.Pitch, a.BaseYaw + sway, sway * 0.35f);
                    float shimmer = 0.88f + 0.12f * Mathf.Sin(pulseClock * 1.6f + a.SwayPhase);
                    var cobCol = Color.Lerp(new Color(0.46f, 0.50f, 0.58f, 1f), new Color(0.58f, 0.65f, 0.76f, 1f), revealAlpha);
                    cobCol.a = Mathf.Clamp01(vis * 0.18f * shimmer);
                    ApplyColor(mr, cobCol);
                }
            }

            // 1b. Update volumetric crossed moonlight shafts + leaded-window floor projection pools (Mystic Eyes only).
            if (moonbeamInstances != null)
            {
                for (int i = 0; i < moonbeamInstances.Length; i++)
                {
                    ref readonly var inst = ref moonbeamInstances[i];
                    if (revealAlpha <= 0.01f)
                    {
                        SetRendererActive(inst.PlaneA, false);
                        SetRendererActive(inst.PlaneB, false);
                        SetRendererActive(inst.FloorPool, false);
                        continue;
                    }
                    var rel = inst.WorldPos - heroWorld;
                    float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                    float waveClip = 1f - SmoothEdge(waveRadius - 2.0f, waveRadius + 0.4f, dist3D);
                    float horFade = 1f - SmoothEdge(effHorizon * 0.40f, effHorizon * 1.05f, dist3D);
                    float vis = revealAlpha * waveClip * horFade;
                    bool show = vis > 0.015f;
                    SetRendererActive(inst.PlaneA, show);
                    SetRendererActive(inst.PlaneB, show);
                    SetRendererActive(inst.FloorPool, show);
                    if (!show) continue;

                    float driftA = 0.90f + 0.10f * Mathf.Sin(pulseClock * 0.72f + i * 1.7f);
                    float driftB = 0.90f + 0.10f * Mathf.Cos(pulseClock * 0.64f + i * 2.3f);
                    float driftPool = 0.92f + 0.08f * Mathf.Sin(pulseClock * 0.55f + i * 1.1f);
                    ApplyColor(inst.PlaneA, new Color(0.56f, 0.72f, 0.96f, Mathf.Clamp01(vis * 0.068f * driftA)));
                    ApplyColor(inst.PlaneB, new Color(0.54f, 0.70f, 0.95f, Mathf.Clamp01(vis * 0.064f * driftB)));
                    ApplyColor(inst.FloorPool, new Color(0.62f, 0.78f, 1.00f, Mathf.Clamp01(vis * 0.11f * driftPool)));
                }
            }

            // 2. Update single-draw-call floating dust motes & ash specks around Shiki.
            UpdateDustMotes(heroWorld, revealAlpha, baseHorizonMeters, effHorizon, waveRadius, pulseClock);
        }

        /// <summary>
        /// Top-down Round 10 Tohno Mansion Event mode: renders hanging cobwebs, volumetric window moonlight shafts
        /// + leaded floor pools, and drifting dust motes (shifting into rising glowing fire embers in Phase 2),
        /// while hiding the first-person ceiling slabs so the top-down camera stays completely unobstructed.
        /// </summary>
        public void StepMansionEvent(
            Transform parent,
            Vector3 heroWorld,
            float visionMeters,
            float fire01,
            float pulseClock,
            bool active)
        {
            if (!active)
            {
                Hide();
                return;
            }

            EnsureBuilt(parent);
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);
            if (ceilingRoot != null && ceilingRoot.activeSelf) ceilingRoot.SetActive(false);

            float visRadius = Mathf.Clamp(visionMeters, 8f, 26f);
            float fireT = Mathf.Clamp01(fire01);

            // 1. Hanging cobwebs around doorways, archways & chandeliers.
            if (cobwebRenderers != null && cobwebAnchors != null)
            {
                float cobRadius = visRadius + 5.5f;
                var cobNight = new Color(0.58f, 0.65f, 0.76f, 1f);
                var cobFire = new Color(0.84f, 0.46f, 0.24f, 1f);
                var baseCol = Color.Lerp(cobNight, cobFire, fireT * 0.80f);
                for (int i = 0; i < cobwebAnchors.Length; i++)
                {
                    var mr = cobwebRenderers[i];
                    if (mr == null) continue;
                    ref readonly var a = ref cobwebAnchors[i];
                    var rel = a.WorldPos - heroWorld;
                    float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                    float fowVis = FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(a.WorldPos));
                    float vis = (1f - SmoothEdge(cobRadius * 0.42f, cobRadius, dist3D)) * SmoothEdge(0.48f, 0.88f, fowVis);
                    bool show = vis > 0.015f;
                    if (mr.gameObject.activeSelf != show)
                        mr.gameObject.SetActive(show);
                    if (!show) continue;

                    float swaySpeed = Mathf.Lerp(0.95f, 2.10f, fireT);
                    float swayAmp = Mathf.Lerp(2.2f, 5.0f, fireT);
                    float sway = Mathf.Sin(pulseClock * swaySpeed + a.SwayPhase) * swayAmp;
                    mr.transform.rotation = Quaternion.Euler(a.Pitch, a.BaseYaw + sway, sway * 0.35f);
                    float shimmer = 0.86f + 0.14f * Mathf.Sin(pulseClock * 1.7f + a.SwayPhase);
                    var col = baseCol;
                    col.a = Mathf.Clamp01(vis * 0.28f * shimmer);
                    ApplyColor(mr, col);
                }
            }

            // 2. Volumetric window shafts + leaded-window floor projections:
            // cold silver-blue moonlight in Phase 1, shifting dramatically into flickering crimson-orange outside fire glow
            // as outer mansion wings catch fire (0:40..1:00 and Phase 2)!
            if (moonbeamInstances != null)
            {
                float moonRadius = visRadius + 9.5f;
                float fireGlowT = SmoothEdge(0.05f, 0.85f, fireT);
                for (int i = 0; i < moonbeamInstances.Length; i++)
                {
                    ref readonly var inst = ref moonbeamInstances[i];
                    var rel = inst.WorldPos - heroWorld;
                    float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                    float fowVis = FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(inst.WorldPos));
                    float fowGate = SmoothEdge(0.45f, 0.88f, fowVis);
                    float vis = (1f - SmoothEdge(moonRadius * 0.45f, moonRadius, dist3D)) * Mathf.Max(fowGate, fireGlowT * 0.14f * fowGate);
                    bool show = vis > 0.015f;
                    SetRendererActive(inst.PlaneA, show);
                    SetRendererActive(inst.PlaneB, show);
                    SetRendererActive(inst.FloorPool, show);
                    if (!show) continue;

                    float driftA = 0.90f + 0.10f * Mathf.Sin(pulseClock * 0.72f + i * 1.7f);
                    float driftB = 0.90f + 0.10f * Mathf.Cos(pulseClock * 0.64f + i * 2.3f);
                    float driftPool = 0.92f + 0.08f * Mathf.Sin(pulseClock * 0.55f + i * 1.1f);
                    float fireFlicker = 0.78f + 0.22f * Mathf.Sin(pulseClock * (7.6f + (i % 3) * 1.8f) + i * 2.1f);

                    Color shaftMoonA = new Color(0.58f, 0.74f, 0.98f, Mathf.Clamp01(vis * 0.082f * driftA));
                    Color shaftMoonB = new Color(0.56f, 0.72f, 0.96f, Mathf.Clamp01(vis * 0.076f * driftB));
                    Color poolMoon = new Color(0.64f, 0.80f, 1.00f, Mathf.Clamp01(vis * 0.165f * driftPool));

                    Color shaftFireA = new Color(1.00f, 0.44f, 0.12f, Mathf.Clamp01(vis * 0.115f * fireFlicker));
                    Color shaftFireB = new Color(0.96f, 0.34f, 0.08f, Mathf.Clamp01(vis * 0.105f * fireFlicker));
                    Color poolFire = new Color(1.00f, 0.46f, 0.14f, Mathf.Clamp01(vis * 0.220f * fireFlicker));

                    ApplyColor(inst.PlaneA, Color.Lerp(shaftMoonA, shaftFireA, fireGlowT));
                    ApplyColor(inst.PlaneB, Color.Lerp(shaftMoonB, shaftFireB, fireGlowT));
                    ApplyColor(inst.FloorPool, Color.Lerp(poolMoon, poolFire, fireGlowT));
                }
            }

            // 3. Drifting abandoned dust motes transitioning into glowing rising fire embers during Phase 2.
            UpdateMansionEventDustMotes(heroWorld, visRadius, fireT, pulseClock);
        }

        void UpdateMansionEventDustMotes(Vector3 heroWorld, float visRadius, float fireT, float pulseClock)
        {
            if (dustGo == null || dustMesh == null || dustSpecs == null) return;
            var cam = HudChrome.MainCamera ?? Camera.main;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            for (int i = 0; i < DustMoteCount; i++)
            {
                ref readonly var s = ref dustSpecs[i];
                float swirlT = pulseClock * Mathf.Lerp(0.32f, 0.78f, fireT) + s.Phase;
                float dx = s.Offset.x + Mathf.Sin(swirlT) * s.DriftAmp + Mathf.Cos(swirlT * 0.57f + s.Phase * 1.7f) * (s.DriftAmp * 0.38f);
                float dz = s.Offset.z + Mathf.Cos(swirlT * 0.86f + s.Phase * 1.3f) * s.DriftAmp + Mathf.Sin(swirlT * 0.49f - s.Phase) * (s.DriftAmp * 0.38f);
                float wx = WrapAround(heroWorld.x, dx, DustHalfSpanMeters);
                float wz = WrapAround(heroWorld.z, dz, DustHalfSpanMeters);
                float baseFloorY = WorldScale.GroundY(wx, wz);
                float riseSpeed = s.Speed + fireT * (s.IsCrimsonAsh ? 0.62f : 0.36f);
                float wy = baseFloorY + 0.24f + Mathf.Repeat(s.Offset.y + pulseClock * riseSpeed, 3.65f);
                var pos = new Vector3(wx, wy, wz);

                var rel = pos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float fowVis = FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(pos));
                float horFade = (1f - SmoothEdge(visRadius * 0.38f, visRadius + 2.5f, dist3D)) * SmoothEdge(0.42f, 0.85f, fowVis);
                float twinkle = 0.55f + 0.45f * Mathf.Sin(pulseClock * (2.2f + fireT * 4.5f) + s.Phase * 2.7f);

                Color c;
                if (fireT > 0.05f && (i % 3 == 0 || s.IsCrimsonAsh))
                {
                    Color ember = s.IsCrimsonAsh
                        ? new Color(1.00f, 0.64f, 0.16f, 0.88f)
                        : new Color(0.98f, 0.42f, 0.09f, 0.76f);
                    Color dust = new Color(0.70f, 0.78f, 0.90f, s.BaseCol.a);
                    c = Color.Lerp(dust, ember, fireT);
                }
                else
                {
                    Color dust = new Color(0.72f, 0.80f, 0.92f, s.BaseCol.a * 1.05f);
                    Color warmAsh = new Color(0.42f, 0.30f, 0.24f, s.BaseCol.a * 0.95f);
                    c = Color.Lerp(dust, warmAsh, fireT);
                }
                c.a = Mathf.Clamp01(horFade * twinkle * c.a);

                float half = s.Size * Mathf.Lerp(0.55f, 0.78f, fireT);
                Vector3 r = camRight * half;
                Vector3 u = camUp * half;
                int v0 = i * 4;
                dustVerts[v0] = pos - r - u;
                dustVerts[v0 + 1] = pos + r - u;
                dustVerts[v0 + 2] = pos + r + u;
                dustVerts[v0 + 3] = pos - r + u;
                dustColors[v0] = c;
                dustColors[v0 + 1] = c;
                dustColors[v0 + 2] = c;
                dustColors[v0 + 3] = c;
            }

            dustMesh.vertices = dustVerts;
            dustMesh.colors = dustColors;
            dustMesh.bounds = new Bounds(heroWorld + Vector3.up * 1.8f, new Vector3(DustHalfSpanMeters * 2.4f, 10f, DustHalfSpanMeters * 2.4f));
        }

        void UpdateDustMotes(Vector3 heroWorld, float revealAlpha, float baseHorizonMeters, float effHorizon, float waveRadius, float pulseClock)
        {
            if (dustGo == null || dustMesh == null || dustSpecs == null) return;
            var cam = HudChrome.MainCamera ?? Camera.main;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;
            float crimsonGate = SmoothEdge(0.18f, 0.42f, revealAlpha);

            for (int i = 0; i < DustMoteCount; i++)
            {
                ref readonly var s = ref dustSpecs[i];
                float swirlT = pulseClock * 0.30f + s.Phase;
                float dx = s.Offset.x + Mathf.Sin(swirlT) * s.DriftAmp + Mathf.Cos(swirlT * 0.57f + s.Phase * 1.7f) * (s.DriftAmp * 0.38f);
                float dz = s.Offset.z + Mathf.Cos(swirlT * 0.86f + s.Phase * 1.3f) * s.DriftAmp + Mathf.Sin(swirlT * 0.49f - s.Phase) * (s.DriftAmp * 0.38f);
                float wx = WrapAround(heroWorld.x, dx, DustHalfSpanMeters);
                float wz = WrapAround(heroWorld.z, dz, DustHalfSpanMeters);
                float baseFloorY = WorldScale.GroundY(wx, wz);
                float wy = baseFloorY + 0.24f + Mathf.Repeat(s.Offset.y + pulseClock * s.Speed, 3.25f);
                var pos = new Vector3(wx, wy, wz);

                var rel = pos - heroWorld;
                float dist3D = Mathf.Sqrt(rel.x * rel.x + rel.y * rel.y * 0.25f + rel.z * rel.z);
                float nearClipFade = SmoothEdge(1.15f, 2.05f, dist3D);
                float baseVis = (!s.IsCrimsonAsh && baseHorizonMeters > 0.05f)
                    ? (1f - SmoothEdge(baseHorizonMeters * 0.16f, baseHorizonMeters * 0.92f, dist3D)) * 0.26f
                    : 0f;
                float waveClip = 1f - SmoothEdge(waveRadius - 1.8f, waveRadius + 0.4f, dist3D);
                float horFade = 1f - SmoothEdge(effHorizon * 0.36f, effHorizon * 0.98f, dist3D);
                float twinkle = 0.56f + 0.44f * Mathf.Sin(pulseClock * 2.0f + s.Phase * 2.7f);
                float tierGate = s.IsCrimsonAsh ? crimsonGate : 1f;
                float a = Mathf.Clamp01(Mathf.Max(baseVis, revealAlpha * waveClip * horFade) * nearClipFade * twinkle * tierGate * s.BaseCol.a);

                float half = s.Size * 0.5f;
                Vector3 r = camRight * half;
                Vector3 u = camUp * half;
                int v0 = i * 4;
                dustVerts[v0] = pos - r - u;
                dustVerts[v0 + 1] = pos + r - u;
                dustVerts[v0 + 2] = pos + r + u;
                dustVerts[v0 + 3] = pos - r + u;

                var c = new Color(s.BaseCol.r, s.BaseCol.g, s.BaseCol.b, a);
                dustColors[v0] = c;
                dustColors[v0 + 1] = c;
                dustColors[v0 + 2] = c;
                dustColors[v0 + 3] = c;
            }

            dustMesh.vertices = dustVerts;
            dustMesh.colors = dustColors;
            dustMesh.bounds = new Bounds(heroWorld + Vector3.up * 1.6f, new Vector3(DustHalfSpanMeters * 2.4f, 10f, DustHalfSpanMeters * 2.4f));
        }

        static void SetRendererActive(MeshRenderer mr, bool active)
        {
            if (mr != null && mr.gameObject.activeSelf != active)
                mr.gameObject.SetActive(active);
        }

        public void Hide()
        {
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref dustMesh);
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                ceilingRoot = null;
                cobwebRenderers = null;
                cobwebAnchors = null;
                moonbeamInstances = null;
                dustGo = null;
                dustRenderer = null;
                dustSpecs = null;
                dustVerts = null;
                dustUvs = null;
                dustColors = null;
                dustTris = null;
                initialized = false;
            }
            else
            {
                Hide();
            }
        }

        void EnsureBuilt(Transform parent)
        {
            if (initialized && rootGo != null) return;
            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedCobwebMat == null || sharedDustMat == null)
                return;

            rootGo = new GameObject("TohnoVoidAbandonedAtmosphere") { hideFlags = HideFlags.DontSave };
            if (parent != null) rootGo.transform.SetParent(parent, false);

            // 1. Cobwebs
            float cx = MapNavGrid.MansionCenter.X * WorldScale.MetersPerUnit;
            float cz = MapNavGrid.MansionCenter.Y * WorldScale.MetersPerUnit;
            cobwebAnchors = new CobwebAnchor[CobwebLayouts.Length];
            cobwebRenderers = new MeshRenderer[CobwebLayouts.Length];
            for (int i = 0; i < CobwebLayouts.Length; i++)
            {
                var l = CobwebLayouts[i];
                var wp = new Vector3(cx + l.lx, l.floorY + l.heightOff, cz + l.lz);
                cobwebAnchors[i] = new CobwebAnchor
                {
                    WorldPos = wp,
                    BaseYaw = l.yaw,
                    Pitch = (i % 2 == 0) ? 14f : -12f,
                    ScaleX = l.sx,
                    ScaleY = l.sy,
                    SwayPhase = i * 1.37f,
                };
                var go = CreateQuadObject($"VoidCobweb_{i:00}", rootGo.transform, sharedCobwebMat, out cobwebRenderers[i]);
                go.transform.SetPositionAndRotation(wp, Quaternion.Euler(cobwebAnchors[i].Pitch, l.yaw, 0f));
                go.transform.localScale = new Vector3(l.sx, l.sy, 1f);
                go.SetActive(false);
            }

            // 1b. Volumetric crossed moonlight shafts + matching leaded-window floor projection pools
            if (sharedMoonbeamMat != null)
            {
                moonbeamInstances = new MoonbeamInstance[MoonbeamLayouts.Length];
                for (int i = 0; i < MoonbeamLayouts.Length; i++)
                {
                    var mb = MoonbeamLayouts[i];
                    float pitchRad = mb.pitch * Mathf.Deg2Rad;
                    float yawRad = mb.yaw * Mathf.Deg2Rad;
                    float halfVert = mb.sy * 0.5f * Mathf.Cos(pitchRad);
                    float floorHoriz = mb.sy * 0.5f * Mathf.Sin(pitchRad);
                    var inward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                    var wp = new Vector3(cx + mb.lx, mb.floorY + halfVert, cz + mb.lz);
                    var shaftScale = new Vector3(mb.sx * 1.25f, mb.sy, 1f);

                    var goA = CreateQuadObject($"VoidMoonbeam_{i:00}_A", rootGo.transform, sharedMoonbeamMat, out var mrA);
                    goA.transform.SetPositionAndRotation(wp, Quaternion.Euler(-mb.pitch, mb.yaw - 18f, 0f));
                    goA.transform.localScale = shaftScale;
                    goA.SetActive(false);

                    var goB = CreateQuadObject($"VoidMoonbeam_{i:00}_B", rootGo.transform, sharedMoonbeamMat, out var mrB);
                    goB.transform.SetPositionAndRotation(wp, Quaternion.Euler(-mb.pitch, mb.yaw + 18f, 0f));
                    goB.transform.localScale = shaftScale;
                    goB.SetActive(false);

                    MeshRenderer mrPool = null;
                    if (sharedMoonPoolMat != null)
                    {
                        var poolPos = new Vector3(cx + mb.lx, mb.floorY + 0.025f, cz + mb.lz) + inward * (floorHoriz * 0.88f);
                        var goPool = CreateQuadObject($"VoidMoonPool_{i:00}", rootGo.transform, sharedMoonPoolMat, out mrPool);
                        goPool.transform.SetPositionAndRotation(poolPos, Quaternion.Euler(90f, mb.yaw, 0f));
                        goPool.transform.localScale = new Vector3(mb.sx * 1.12f, mb.sy * 0.72f, 1f);
                        goPool.SetActive(false);
                    }

                    moonbeamInstances[i] = new MoonbeamInstance
                    {
                        WorldPos = wp,
                        PlaneA = mrA,
                        PlaneB = mrB,
                        FloorPool = mrPool,
                    };
                }
            }

            // 2. Dynamic single-mesh dust motes (96 motes across 2 visual tiers + rare Mystic-Eyes crimson Death-Ash)
            dustGo = new GameObject("VoidDustMotes") { hideFlags = HideFlags.DontSave };
            dustGo.transform.SetParent(rootGo.transform, false);
            dustMesh = new Mesh { name = "VoidDustMotesMesh", hideFlags = HideFlags.DontSave };
            dustMesh.MarkDynamic();
            dustSpecs = new DustSpec[DustMoteCount];
            dustVerts = new Vector3[DustMoteCount * 4];
            dustUvs = new Vector2[DustMoteCount * 4];
            dustColors = new Color[DustMoteCount * 4];
            dustTris = new int[DustMoteCount * 6];
            for (int i = 0; i < DustMoteCount; i++)
            {
                float h1 = Hash01(i * 13.7f + 1.1f);
                float h2 = Hash01(i * 29.3f + 4.7f);
                float h3 = Hash01(i * 47.1f + 9.2f);
                float h4 = Hash01(i * 61.9f + 2.3f);
                bool crimsonAsh = (i % 10 == 0);
                bool softAshTier = !crimsonAsh && (i % 3 == 0);

                float moteSize = crimsonAsh || softAshTier
                    ? Mathf.Lerp(0.055f, 0.085f, h4)
                    : Mathf.Lerp(0.028f, 0.058f, h4);
                float moteSpeed = crimsonAsh
                    ? Mathf.Lerp(0.055f, 0.120f, h1)
                    : (softAshTier ? Mathf.Lerp(0.025f, 0.065f, h1) : Mathf.Lerp(0.045f, 0.110f, h1));
                float moteDrift = softAshTier
                    ? Mathf.Lerp(0.48f, 1.15f, h3)
                    : Mathf.Lerp(0.32f, 0.92f, h3);
                Color moteCol = crimsonAsh
                    ? new Color(0.92f, 0.22f, 0.30f, Mathf.Lerp(0.42f, 0.60f, h4))
                    : (softAshTier
                        ? new Color(0.68f, 0.74f, 0.84f, Mathf.Lerp(0.22f, 0.38f, h4))
                        : new Color(0.76f, 0.84f, 0.96f, Mathf.Lerp(0.28f, 0.52f, h4)));

                dustSpecs[i] = new DustSpec
                {
                    Offset = new Vector3((h1 * 2f - 1f) * DustHalfSpanMeters, h2 * 3.25f, (h3 * 2f - 1f) * DustHalfSpanMeters),
                    Size = moteSize,
                    Speed = moteSpeed,
                    Phase = h2 * Mathf.PI * 2f,
                    DriftAmp = moteDrift,
                    BaseCol = moteCol,
                    IsCrimsonAsh = crimsonAsh,
                };
                int v0 = i * 4;
                dustUvs[v0] = new Vector2(0f, 0f);
                dustUvs[v0 + 1] = new Vector2(1f, 0f);
                dustUvs[v0 + 2] = new Vector2(1f, 1f);
                dustUvs[v0 + 3] = new Vector2(0f, 1f);
                int t0 = i * 6;
                dustTris[t0] = v0; dustTris[t0 + 1] = v0 + 2; dustTris[t0 + 2] = v0 + 1;
                dustTris[t0 + 3] = v0; dustTris[t0 + 4] = v0 + 3; dustTris[t0 + 5] = v0 + 2;
            }
            dustMesh.vertices = dustVerts;
            dustMesh.uv = dustUvs;
            dustMesh.colors = dustColors;
            dustMesh.triangles = dustTris;
            var dmf = dustGo.AddComponent<MeshFilter>();
            dmf.sharedMesh = dustMesh;
            dustRenderer = dustGo.AddComponent<MeshRenderer>();
            dustRenderer.sharedMaterial = sharedDustMat;
            dustRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dustRenderer.receiveShadows = false;

            // 3. First-person abandoned-manor ceilings & dark mahogany rafters (strictly local to Void Mansion so top-down view stays unobstructed).
            if (sharedCeilingPlasterMesh != null && sharedCeilingPlasterMat != null)
            {
                ceilingRoot = new GameObject("VoidMansionCeilings") { hideFlags = HideFlags.DontSave };
                ceilingRoot.transform.SetParent(rootGo.transform, false);
                ceilingRoot.transform.position = new Vector3(cx, 0f, cz);

                var plasterGo = new GameObject("CeilingPlaster") { hideFlags = HideFlags.DontSave };
                plasterGo.transform.SetParent(ceilingRoot.transform, false);
                plasterGo.AddComponent<MeshFilter>().sharedMesh = sharedCeilingPlasterMesh;
                var pmr = plasterGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterial = sharedCeilingPlasterMat;
                pmr.shadowCastingMode = ShadowCastingMode.Off;
                pmr.receiveShadows = false;

                if (sharedCeilingBeamMesh != null && sharedCeilingBeamMat != null)
                {
                    var beamGo = new GameObject("CeilingBeams") { hideFlags = HideFlags.DontSave };
                    beamGo.transform.SetParent(ceilingRoot.transform, false);
                    beamGo.AddComponent<MeshFilter>().sharedMesh = sharedCeilingBeamMesh;
                    var bmr = beamGo.AddComponent<MeshRenderer>();
                    bmr.sharedMaterial = sharedCeilingBeamMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                    bmr.receiveShadows = false;
                }
            }

            initialized = true;
        }

        static float WrapAround(float center, float val, float halfSpan)
        {
            float span = halfSpan * 2f;
            float rel = val - center;
            rel = rel - Mathf.Floor((rel + halfSpan) / span) * span;
            return center + rel;
        }

        static float Hash01(float x)
        {
            float s = Mathf.Sin(x * 12.9898f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        void ApplyColor(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.SetColor(ColorId, c);
            mr.SetPropertyBlock(propBlock);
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

        static void EnsureSharedAssets()
        {
            if (sharedQuadMesh != null && sharedCobwebMat != null && sharedDustMat != null
                && sharedMoonbeamMat != null && sharedMoonPoolMat != null
                && sharedCeilingPlasterMat != null && sharedCeilingBeamMat != null)
                return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMesh == null) sharedQuadMesh = BuildUnitQuadMesh();
            if (sharedCobwebTex == null) sharedCobwebTex = BuildCobwebTexture();
            if (sharedDustTex == null) sharedDustTex = BuildDustMoteTexture();
            if (sharedMoonbeamTex == null) sharedMoonbeamTex = BuildMoonbeamTexture();
            if (sharedMoonPoolTex == null) sharedMoonPoolTex = BuildMoonPoolTexture();

            var shader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            if (shader != null)
            {
                if (sharedCobwebMat == null) sharedCobwebMat = MakeMat(shader, sharedCobwebTex, 3014);
                if (sharedDustMat == null) sharedDustMat = MakeMat(shader, sharedDustTex, 3028);
                if (sharedMoonbeamMat == null) sharedMoonbeamMat = MakeMat(shader, sharedMoonbeamTex, 3018);
                if (sharedMoonPoolMat == null) sharedMoonPoolMat = MakeMat(shader, sharedMoonPoolTex, 3012);
            }

            if (sharedCeilingPlasterMesh == null || sharedCeilingBeamMesh == null)
            {
                ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMesh);
                ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMesh);
                BuildVoidCeilingMeshes();
            }
            if (sharedCeilingPlasterMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    sharedCeilingPlasterMat = new Material(lit) { name = "TohnoVoidCeilingPlaster", hideFlags = HideFlags.HideAndDontSave };
                    var pCol = new Color(0.11f, 0.12f, 0.16f, 1f);
                    if (sharedCeilingPlasterMat.HasProperty(BaseColorId)) sharedCeilingPlasterMat.SetColor(BaseColorId, pCol);
                    if (sharedCeilingPlasterMat.HasProperty(ColorId)) sharedCeilingPlasterMat.SetColor(ColorId, pCol);
                    if (sharedCeilingPlasterMat.HasProperty(SmoothnessId)) sharedCeilingPlasterMat.SetFloat(SmoothnessId, 0.06f);
                    if (sharedCeilingPlasterMat.HasProperty(SpecColorId)) sharedCeilingPlasterMat.SetColor(SpecColorId, new Color(0.04f, 0.04f, 0.05f, 1f));

                    sharedCeilingBeamMat = new Material(lit) { name = "TohnoVoidCeilingBeam", hideFlags = HideFlags.HideAndDontSave };
                    var bCol = new Color(0.065f, 0.042f, 0.032f, 1f);
                    if (sharedCeilingBeamMat.HasProperty(BaseColorId)) sharedCeilingBeamMat.SetColor(BaseColorId, bCol);
                    if (sharedCeilingBeamMat.HasProperty(ColorId)) sharedCeilingBeamMat.SetColor(ColorId, bCol);
                    if (sharedCeilingBeamMat.HasProperty(SmoothnessId)) sharedCeilingBeamMat.SetFloat(SmoothnessId, 0.14f);
                    if (sharedCeilingBeamMat.HasProperty(SpecColorId)) sharedCeilingBeamMat.SetColor(SpecColorId, new Color(0.08f, 0.06f, 0.05f, 1f));
                }
            }
        }

        static void BuildVoidCeilingMeshes()
        {
            var plasterVerts = new System.Collections.Generic.List<Vector3>(256);
            var plasterNorms = new System.Collections.Generic.List<Vector3>(256);
            var plasterTris = new System.Collections.Generic.List<int>(384);
            var beamVerts = new System.Collections.Generic.List<Vector3>(1024);
            var beamNorms = new System.Collections.Generic.List<Vector3>(1024);
            var beamTris = new System.Collections.Generic.List<int>(1536);

            void AddCeilingSlab(float x0, float x1, float z0, float z1, float y, bool beamsAlongX)
            {
                int v = plasterVerts.Count;
                plasterVerts.Add(new Vector3(x0, y, z0));
                plasterVerts.Add(new Vector3(x1, y, z0));
                plasterVerts.Add(new Vector3(x1, y, z1));
                plasterVerts.Add(new Vector3(x0, y, z1));
                for (int k = 0; k < 4; k++) plasterNorms.Add(Vector3.down);
                plasterTris.Add(v); plasterTris.Add(v + 1); plasterTris.Add(v + 2);
                plasterTris.Add(v); plasterTris.Add(v + 2); plasterTris.Add(v + 3);

                const float beamW = 0.28f;
                const float beamH = 0.24f;
                const float stride = 5.4f;
                if (beamsAlongX)
                {
                    for (float z = z0 + 2.4f; z < z1 - 1.4f; z += stride)
                        AddBeamBox(beamVerts, beamNorms, beamTris, (x0 + x1) * 0.5f, y - beamH * 0.5f, z, x1 - x0, beamH, beamW);
                }
                else
                {
                    for (float x = x0 + 2.4f; x < x1 - 1.4f; x += stride)
                        AddBeamBox(beamVerts, beamNorms, beamTris, x, y - beamH * 0.5f, (z0 + z1) * 0.5f, beamW, beamH, z1 - z0);
                }
            }

            // 1F wing ceilings (y = 5.76 m flush with 1F wall top; leaves Grand Staircase & wing stairwells open!).
            AddCeilingSlab(-57.2f, -16.2f, -39.2f, 8.8f, 5.76f, beamsAlongX: true);
            AddCeilingSlab(16.2f, 57.2f, -39.2f, 8.8f, 5.76f, beamsAlongX: true);
            AddCeilingSlab(-57.2f, -32.2f, 8.8f, 17.0f, 5.76f, beamsAlongX: false);
            AddCeilingSlab(32.2f, 57.2f, 8.8f, 17.0f, 5.76f, beamsAlongX: false);

            // Grand Foyer & Staircase Cathedral Atrium ceiling + 2F Suites upper ceilings (y = 9.18 m).
            AddCeilingSlab(-16.6f, 16.6f, -21.4f, 16.4f, 9.18f, beamsAlongX: true);
            AddCeilingSlab(-57.2f, -16.6f, 8.8f, 39.2f, 9.18f, beamsAlongX: true);
            AddCeilingSlab(16.6f, 57.2f, 8.8f, 39.2f, 9.18f, beamsAlongX: true);

            // Secondary longitudinal cross-tie rafters creating rich dark coffered gothic timber ceilings overhead:
            void AddLongitudinalCrossTies(float[] xs, float z0, float z1, float y)
            {
                const float tieW = 0.22f;
                const float tieH = 0.19f;
                float zMid = (z0 + z1) * 0.5f;
                float zLen = z1 - z0;
                for (int k = 0; k < xs.Length; k++)
                    AddBeamBox(beamVerts, beamNorms, beamTris, xs[k], y - tieH * 0.5f, zMid, tieW, tieH, zLen);
            }

            // Grand Foyer Cathedral Atrium coffered bays (central ridge at x=0 anchors the chandelier rod cleanly)
            AddLongitudinalCrossTies(new[] { -12.0f, -6.0f, 0.0f, 6.0f, 12.0f }, -21.4f, 16.4f, 9.18f);
            // West Wing (SW Grand Ballroom aligned with colonnade at -36.8 m, West Parlor & Conservatory)
            AddLongitudinalCrossTies(new[] { -51.4f, -44.1f, -36.8f, -29.5f, -22.2f }, -39.2f, 8.8f, 5.76f);
            // East Wing (Great Library, Grand Banquet Dining Hall & SE Annex)
            AddLongitudinalCrossTies(new[] { 22.2f, 29.5f, 36.8f, 44.1f, 51.4f }, -39.2f, 8.8f, 5.76f);

            // Seal the Grand Foyer's cutaway 1F walls up to the 9.18 m atrium ceiling (Void-only clerestory walls + pilasters,
            // leaving 2F North Landing and side wing doorways completely unobstructed!).
            const float clY0 = 5.76f;
            const float clY1 = 9.20f;
            float clCy = (clY0 + clY1) * 0.5f;
            float clH = clY1 - clY0;
            // South Foyer Clerestory wall (z = -21.38, x in [-16.3, +16.3])
            AddBeamBox(plasterVerts, plasterNorms, plasterTris, 0f, clCy, -21.38f, 32.8f, clH, 0.24f);
            // West & East Foyer Clerestory walls (x = +-16.18, z in [-21.4, +9.4] so 2F doors at z=+11.75 remain wide open)
            AddBeamBox(plasterVerts, plasterNorms, plasterTris, -16.18f, clCy, -6.0f, 0.24f, clH, 30.8f);
            AddBeamBox(plasterVerts, plasterNorms, plasterTris, 16.18f, clCy, -6.0f, 0.24f, clH, 30.8f);

            // Dark mahogany gothic cornice band & vertical pilasters along the Grand Foyer clerestory.
            AddBeamBox(beamVerts, beamNorms, beamTris, 0f, clY0 + 0.14f, -21.22f, 32.6f, 0.28f, 0.22f);
            AddBeamBox(beamVerts, beamNorms, beamTris, 0f, clY1 - 0.14f, -21.22f, 32.6f, 0.28f, 0.22f);
            for (float px = -14.4f; px <= 14.5f; px += 4.8f)
                AddBeamBox(beamVerts, beamNorms, beamTris, px, clCy, -21.22f, 0.30f, clH, 0.20f);
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = side * 16.02f;
                AddBeamBox(beamVerts, beamNorms, beamTris, wx, clY0 + 0.14f, -6.0f, 0.22f, 0.28f, 30.8f);
                AddBeamBox(beamVerts, beamNorms, beamTris, wx, clY1 - 0.14f, -6.0f, 0.22f, 0.28f, 30.8f);
                for (float pz = -18.0f; pz <= 7.0f; pz += 5.0f)
                    AddBeamBox(beamVerts, beamNorms, beamTris, wx, clCy, pz, 0.20f, clH, 0.30f);
            }

            sharedCeilingPlasterMesh = new Mesh { name = "TohnoVoidCeilingPlasterMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedCeilingPlasterMesh.SetVertices(plasterVerts);
            sharedCeilingPlasterMesh.SetNormals(plasterNorms);
            sharedCeilingPlasterMesh.SetTriangles(plasterTris, 0);
            sharedCeilingPlasterMesh.RecalculateBounds();

            sharedCeilingBeamMesh = new Mesh { name = "TohnoVoidCeilingBeamMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedCeilingBeamMesh.SetVertices(beamVerts);
            sharedCeilingBeamMesh.SetNormals(beamNorms);
            sharedCeilingBeamMesh.SetTriangles(beamTris, 0);
            sharedCeilingBeamMesh.RecalculateBounds();
        }

        static void AddBeamBox(
            System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector3> norms,
            System.Collections.Generic.List<int> tris,
            float cx, float cy, float cz, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;
            void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            }
            AddFace(new Vector3(cx - hx, cy - hy, cz - hz), new Vector3(cx - hx, cy - hy, cz + hz), new Vector3(cx + hx, cy - hy, cz + hz), new Vector3(cx + hx, cy - hy, cz - hz), Vector3.down);
            AddFace(new Vector3(cx - hx, cy - hy, cz - hz), new Vector3(cx + hx, cy - hy, cz - hz), new Vector3(cx + hx, cy + hy, cz - hz), new Vector3(cx - hx, cy + hy, cz - hz), Vector3.back);
            AddFace(new Vector3(cx + hx, cy - hy, cz + hz), new Vector3(cx - hx, cy - hy, cz + hz), new Vector3(cx - hx, cy + hy, cz + hz), new Vector3(cx + hx, cy + hy, cz + hz), Vector3.forward);
            AddFace(new Vector3(cx - hx, cy - hy, cz + hz), new Vector3(cx - hx, cy - hy, cz - hz), new Vector3(cx - hx, cy + hy, cz - hz), new Vector3(cx - hx, cy + hy, cz + hz), Vector3.left);
            AddFace(new Vector3(cx + hx, cy - hy, cz - hz), new Vector3(cx + hx, cy - hy, cz + hz), new Vector3(cx + hx, cy + hy, cz + hz), new Vector3(cx + hx, cy + hy, cz - hz), Vector3.right);
        }

        static Material MakeMat(Shader shader, Texture2D tex, int queue)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.mainTexture = tex;
            m.renderQueue = queue;
            return m;
        }

        static Mesh BuildUnitQuadMesh()
        {
            var mesh = new Mesh { name = "TohnoVoidAtmoQuad", hideFlags = HideFlags.HideAndDontSave };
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

        static float Hash2D(int ix, int iy)
        {
            float n = Mathf.Sin(ix * 127.1f + iy * 311.7f) * 43758.5453f;
            return n - Mathf.Floor(n);
        }

        static float ValueNoise2D(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float a = Hash2D(ix, iy);
            float b = Hash2D(ix + 1, iy);
            float c = Hash2D(ix, iy + 1);
            float d = Hash2D(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float Fbm2D(float x, float y)
        {
            float v = 0.54f * ValueNoise2D(x, y);
            v += 0.30f * ValueNoise2D(x * 2.07f + 13.4f, y * 2.07f + 7.9f);
            v += 0.16f * ValueNoise2D(x * 4.19f + 29.1f, y * 4.19f + 19.3f);
            return v;
        }

        // Photorealistic aged corner spider-silk drapery (512x512): 8 asymmetric curved hair-thin spokes,
        // irregular sagging catenary cross-threads with snapped gaps, wispy drooping fringe tendrils,
        // and milky-dust corner gossamer fading through multi-scale torn organic voids.
        static Texture2D BuildCobwebTexture()
        {
            const int s = 512;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            var clearSilk = new Color(0.76f, 0.76f, 0.76f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clearSilk;

            float[] spokeAngles = { 0.048f, 0.215f, 0.410f, 0.605f, 0.855f, 1.070f, 1.285f, 1.495f };
            float[] spokeReaches = { 0.80f, 0.90f, 0.77f, 0.88f, 0.74f, 0.86f, 0.76f, 0.81f };
            float[] spokeBends = { 0.032f, -0.024f, 0.036f, -0.028f, 0.034f, -0.022f, 0.026f, -0.018f };
            float[] ringRadii = { 0.115f, 0.185f, 0.265f, 0.355f, 0.455f, 0.560f, 0.670f, 0.775f, 0.870f };
            float[] tendrilUs = { 0.13f, 0.24f, 0.37f, 0.50f, 0.63f, 0.74f };
            float[] tendrilTops = { 0.34f, 0.44f, 0.52f, 0.60f, 0.72f, 0.82f };
            float[] tendrilLens = { 0.22f, 0.26f, 0.28f, 0.24f, 0.23f, 0.19f };
            float[] warpedAngles = new float[spokeAngles.Length];

            for (int y = 0; y < s; y++)
            {
                float v = (y + 0.5f) / s; // 1 = top ceiling/lintel anchor, 0 = hanging lower fringe
                float dy = 1f - v;
                float topFade = SmoothEdge(0.008f, 0.042f, dy);
                float botFade = SmoothEdge(0.035f, 0.155f, v);
                if (topFade * botFade <= 0.001f) continue;

                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s; // 0 = left corner anchor, 1 = right drape
                    float edgeClip = topFade * botFade
                        * SmoothEdge(0.008f, 0.042f, u)
                        * (1f - SmoothEdge(0.86f, 0.985f, u));
                    if (edgeClip <= 0.002f) continue;

                    float r = Mathf.Sqrt(u * u + dy * dy);
                    if (r > 0.97f) continue;

                    float ang = Mathf.Atan2(dy, u); // 0..pi/2
                    float nLo = Fbm2D(u * 4.2f + 1.3f, v * 4.2f + 2.7f);
                    float nHi = ValueNoise2D(u * 15.0f + 5.1f, v * 15.0f + 8.4f);

                    // Organic multi-scale frayed perimeter reach (never a hard triangle or circle)
                    float tearReach = 0.76f + 0.18f * (nLo - 0.5f) * 2f + 0.05f * Mathf.Sin(ang * 5.2f + 0.7f);
                    float webOuterClip = 1f - SmoothEdge(tearReach - 0.17f, tearReach, r);

                    // Multi-scale torn interior voids (dense milky dust in deep top-left corner, organic gaps outward)
                    float tearField = nLo * 0.68f + nHi * 0.32f + 0.34f * Mathf.Clamp01(1f - r * 1.18f);
                    float tornMask = SmoothEdge(0.27f, 0.58f, tearField);

                    // 1. Asymmetric curved hair-thin spider-silk spokes
                    float minSpokeDist = 99f;
                    float bestSpokeReach = 0.80f;
                    int spokeCount = spokeAngles.Length;
                    for (int k = 0; k < spokeCount; k++)
                    {
                        float wa = spokeAngles[k] + spokeBends[k] * r * r + (nHi - 0.5f) * 0.014f;
                        warpedAngles[k] = wa;
                        float dAng = Mathf.Abs(ang - wa);
                        if (dAng < minSpokeDist)
                        {
                            minSpokeDist = dAng;
                            bestSpokeReach = spokeReaches[k];
                        }
                    }

                    float spokeLine = 0f;
                    float ringLine = 0f;
                    if (webOuterClip > 0.002f)
                    {
                        float perpDist = minSpokeDist * Mathf.Max(0.055f, r);
                        float spokeW = Mathf.Lerp(0.0023f, 0.0012f, Mathf.Clamp01(r));
                        float spokeTipFade = 1f - SmoothEdge(bestSpokeReach - 0.14f, bestSpokeReach, r);
                        spokeLine = (1f - SmoothEdge(spokeW * 0.35f, spokeW * 1.45f, perpDist))
                            * spokeTipFade * (0.68f + 0.32f * nHi);

                        // 2. Irregular sagging catenary cross-threads with organic snapped gaps
                        int sec = -1;
                        for (int k = 0; k < spokeCount - 1; k++)
                        {
                            if (ang >= warpedAngles[k] && ang <= warpedAngles[k + 1])
                            {
                                sec = k;
                                break;
                            }
                        }

                        if (sec >= 0 && r > 0.075f)
                        {
                            float secSpan = Mathf.Max(0.05f, warpedAngles[sec + 1] - warpedAngles[sec]);
                            float secT = Mathf.Clamp01((ang - warpedAngles[sec]) / secSpan);
                            float catenary = 4f * secT * (1f - secT);
                            float gravBoost = 0.72f + 0.52f * Mathf.Cos(ang);
                            float sag = (0.015f + secSpan * secSpan * 0.65f) * catenary * gravBoost * (0.45f + 0.75f * r);
                            float ringW = Mathf.Lerp(0.0020f, 0.00115f, Mathf.Clamp01(r));

                            for (int j = 0; j < ringRadii.Length; j++)
                            {
                                float hBreak = Hash01(sec * 41.7f + j * 13.9f + 2.3f);
                                if (j >= 3 && hBreak < 0.19f) continue; // completely broken thread gap

                                float rJitter = (Hash01(sec * 19.1f + j * 37.3f) - 0.5f) * 0.036f;
                                float rTarget = ringRadii[j] + rJitter - sag + (nHi - 0.5f) * 0.006f;
                                float dR = Mathf.Abs(r - rTarget);
                                if (dR > ringW * 1.8f) continue;

                                float segKeep = 1f;
                                if (j >= 4 && hBreak < 0.42f)
                                {
                                    // Partially snapped thread: clings to one spoke and trails off
                                    segKeep = (hBreak < 0.30f)
                                        ? (1f - SmoothEdge(0.32f, 0.56f, secT))
                                        : SmoothEdge(0.44f, 0.68f, secT);
                                }
                                float rAlpha = (1f - SmoothEdge(ringW * 0.30f, ringW * 1.45f, dR))
                                    * segKeep * (0.55f + 0.45f * nHi);
                                if (rAlpha > ringLine) ringLine = rAlpha;
                            }
                        }
                    }

                    // 3. Wispy drooping dust filaments hanging beneath torn bottom fringe
                    float tendrilAlpha = 0f;
                    for (int t = 0; t < tendrilUs.Length; t++)
                    {
                        float topV = tendrilTops[t];
                        float botV = topV - tendrilLens[t];
                        if (v > topV + 0.03f || v < botV - 0.03f) continue;

                        float drop = topV - v;
                        float curveU = tendrilUs[t]
                            + 0.016f * Mathf.Sin(drop * 22f + t * 2.1f)
                            + (nLo - 0.5f) * 0.018f;
                        float dU = Mathf.Abs(u - curveU);
                        if (dU > 0.008f) continue;

                        float vMask = SmoothEdge(botV, botV + 0.06f, v) * (1f - SmoothEdge(topV - 0.04f, topV + 0.01f, v));
                        float filamentW = Mathf.Lerp(0.0026f, 0.0014f, Mathf.Clamp01(drop / tendrilLens[t]));
                        float bead = 0.60f + 0.40f * nHi;
                        float ta = (1f - SmoothEdge(filamentW * 0.3f, filamentW * 1.6f, dU)) * vMask * bead;
                        if (ta > tendrilAlpha) tendrilAlpha = ta;
                    }

                    // 4. Milky-dust corner gossamer nestled deep in top-left corner
                    float cornerDust = Mathf.Pow(Mathf.Clamp01(1f - r * 1.25f), 2.35f) * (0.14f + 0.14f * nLo) * tornMask;
                    float webVeil = Mathf.Pow(Mathf.Clamp01(1f - r / Mathf.Max(0.25f, tearReach)), 2.75f) * (0.035f + 0.065f * nHi) * tornMask;
                    float strand = Mathf.Max(spokeLine * 0.88f, ringLine * 0.68f) * (0.32f + 0.68f * tornMask);
                    float mainWeb = (strand + cornerDust + webVeil) * webOuterClip;

                    float a = Mathf.Clamp01(Mathf.Max(mainWeb, tendrilAlpha * 0.72f) * edgeClip);
                    if (a <= 0.002f) continue;

                    float lum = Mathf.Lerp(0.72f, 0.96f, Mathf.Clamp01(Mathf.Max(strand, tendrilAlpha * 0.8f)));
                    px[y * s + x] = new Color(lum, lum, lum, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        // Volumetric moonlight shaft texture (128x256): brighter near upper window, silky downward attenuation,
        // soft diffusing mullion shadow rays, wide feathered edges with zero hard top/bottom cutoff lines.
        static Texture2D BuildMoonbeamTexture()
        {
            const int w = 128, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            var clearWhite = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clearWhite;
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 bottom floor .. 1 top window
                float topFeather = 1f - SmoothEdge(0.80f, 0.995f, v);
                float botFeather = SmoothEdge(0.005f, 0.20f, v);
                float heightBoost = Mathf.Lerp(0.46f, 1.0f, SmoothEdge(0.08f, 0.74f, v));
                float vert = topFeather * botFeather * heightBoost;
                float halfW = Mathf.Lerp(0.48f, 0.34f, v);
                float mullionBlur = Mathf.Lerp(0.14f, 0.055f, v);

                for (int x = 0; x < w; x++)
                {
                    float signedU = (x + 0.5f) / w * 2f - 1f;
                    float absU = Mathf.Abs(signedU);
                    float edgeSoft = 1f - SmoothEdge(halfW * 0.10f, halfW, absU);
                    if (edgeSoft <= 0.001f) continue;

                    float beamEnv = Mathf.Pow(edgeSoft, 1.55f);
                    float normU = absU / Mathf.Max(0.15f, halfW);
                    float sideMullion = Mathf.Lerp(0.16f, 0.34f, v) * (1f - SmoothEdge(0.015f, mullionBlur, Mathf.Abs(normU - 0.34f)));
                    float centerMullion = Mathf.Lerp(0.05f, 0.14f, v) * (1f - SmoothEdge(0.02f, mullionBlur * 1.35f, normU));
                    float haze = 0.90f + 0.10f * Fbm2D(signedU * 3.2f + 1.7f, v * 5.0f + 0.9f);
                    float a = Mathf.Clamp01(beamEnv * vert * (1f - sideMullion - centerMullion) * haze);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Soft arched leaded-window floor projection pool (256x256): arched lunette + 3-column antique glass panes
        // blurred optically by old glass & soft mullion penumbra shadows.
        static Texture2D BuildMoonPoolTexture()
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            var clearWhite = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clearWhite;
            const float hw = 0.31f;
            const float vBot = 0.11f;
            const float vSpring = 0.56f;
            const float archRy = 0.31f;

            for (int y = 0; y < s; y++)
            {
                float v = (y + 0.5f) / s; // 0 = near window sill, 1 = far arched top into room
                float falloff = SmoothEdge(0.05f, 0.22f, v) * Mathf.Lerp(1.0f, 0.54f, SmoothEdge(0.28f, 0.91f, v));
                if (falloff <= 0.001f) continue;

                float blur = Mathf.Lerp(0.042f, 0.064f, v);
                float mW = Mathf.Lerp(0.015f, 0.027f, v);

                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s;
                    float dx = u - 0.5f;
                    float absDx = Mathf.Abs(dx);

                    // Signed distance to arched window projection
                    float sdf;
                    if (v <= vSpring)
                    {
                        float dSide = absDx - hw;
                        float dBot = vBot - v;
                        sdf = Mathf.Max(dSide, dBot);
                    }
                    else
                    {
                        float ex = dx / hw;
                        float ey = (v - vSpring) / archRy;
                        float er = Mathf.Sqrt(ex * ex + ey * ey);
                        sdf = (er - 1f) * hw;
                    }

                    float shape = 1f - SmoothEdge(-blur, blur, sdf);
                    if (shape <= 0.002f) continue;

                    // Soft blurred leaded-glass mullions (2 vertical bars below transom, 2 horizontal transoms, radial arch muntins)
                    float vBar = v <= vSpring + mW
                        ? (1f - SmoothEdge(mW * 0.45f, mW * 1.75f, Mathf.Abs(absDx - hw * 0.34f)))
                        : 0f;
                    float hBar1 = 1f - SmoothEdge(mW * 0.45f, mW * 1.75f, Mathf.Abs(v - 0.33f));
                    float hBar2 = 1f - SmoothEdge(mW * 0.45f, mW * 1.75f, Mathf.Abs(v - vSpring));
                    float archSpoke = 0f;
                    if (v > vSpring)
                    {
                        float dyA = v - vSpring;
                        float spokeAng = Mathf.Atan2(absDx, Mathf.Max(0.01f, dyA));
                        float rA = Mathf.Sqrt(dx * dx + dyA * dyA);
                        float dSpoke = Mathf.Abs(spokeAng - 0.66f) * rA;
                        archSpoke = 1f - SmoothEdge(mW * 0.4f, mW * 1.55f, dSpoke);
                    }
                    float mullionShadow = Mathf.Clamp01(Mathf.Max(Mathf.Max(vBar, hBar1), Mathf.Max(hBar2, archSpoke)));
                    float mullionMask = 1f - mullionShadow * 0.68f;

                    // Subtle century-old wavy glass caustic irregularity
                    float glassWave = 0.86f + 0.14f * Fbm2D(u * 7.5f + 2.4f, v * 7.5f + 1.1f);
                    float a = Mathf.Clamp01(shape * mullionMask * falloff * glassWave);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Smooth radial dust/ash mote texture (64x64) with luminous core + silky halo and zero hard quad edge.
        static Texture2D BuildDustMoteTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            var clearWhite = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clearWhite;
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) continue;
                    float edge = 1f - SmoothEdge(0f, 1f, r);
                    float a = Mathf.Clamp01(Mathf.Pow(edge, 2.2f) * 0.80f + Mathf.Pow(edge, 4.5f) * 0.34f);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedCobwebTex);
            ViewRuntimeUtils.DestroySafe(ref sharedDustTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonbeamTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonPoolTex);
            ViewRuntimeUtils.DestroySafe(ref sharedCobwebMat);
            ViewRuntimeUtils.DestroySafe(ref sharedDustMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonbeamMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonPoolMat);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMat);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMat);
        }
    }
}
