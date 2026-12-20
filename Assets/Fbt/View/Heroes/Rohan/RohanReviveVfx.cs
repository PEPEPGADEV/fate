using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan G («Daga Kotowaru») resurrection 3D VFX:
    ///   - Powerful yellow/golden light pillar (crossed HDR aura curtains + bright inner core + ground halo)
    ///   - Dynamic golden point light bathing Rohan and the arena floor
    ///   - Expanding golden shockwave rings on revive start and time-stop release
    ///   - Floating 3D menacing JoJo kana billboards (<c>ゴ</c>, <c>ド</c>, <c>バ</c>) rising and trembling around Rohan.
    /// </summary>
    internal sealed class RohanReviveVfx : IDisposable
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int RadialFadeId = Shader.PropertyToID("_RadialFade");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int IgnoreFowId = Shader.PropertyToID("_IgnoreFow");

        static readonly Color GoldCoreHdr = new Color(3.80f, 3.05f, 0.32f, 1f);
        static readonly Color GoldBrightHdr = new Color(3.40f, 2.55f, 0.18f, 1f);
        static readonly Color GoldWhiteHdr = new Color(3.60f, 3.35f, 1.45f, 1f);
        static readonly Color GoldLightColor = new Color(1.00f, 0.89f, 0.22f, 1f);

        const int PillarCount = 4;
        const int SymbolPoolSize = 20;
        const int RingPoolSize = 4;

        readonly Transform parent;
        readonly Material auraMat;
        readonly Material symbolMat;
        readonly Texture2D auraTex;
        readonly Texture2D particleTex;
        readonly Texture2D symbolsTex;
        readonly Mesh quadMesh;
        readonly Mesh ringMesh;
        readonly Mesh[] symbolQuadMeshes = new Mesh[4];

        GameObject rootGo;
        Transform rootTr;
        Light goldenLight;

        Transform[] pillarTrs;
        MeshRenderer[] pillarMrs;
        MaterialPropertyBlock[] pillarMpbs;

        Transform groundHaloTr;
        MeshRenderer groundHaloMr;
        readonly MaterialPropertyBlock groundHaloMpb = new MaterialPropertyBlock();

        sealed class SymbolSlot
        {
            public bool Active;
            public GameObject Go;
            public Transform Tr;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
            public Vector3 OriginOffset;
            public Vector3 Velocity;
            public float Age;
            public float Lifetime;
            public float BaseScale;
            public float BaseRollDeg;
            public float JitterFreq;
            public float JitterSeed;
            public int QuadIdx;
        }

        sealed class RingSlot
        {
            public bool Active;
            public GameObject Go;
            public Transform Tr;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
            public Vector3 Center;
            public float Age;
            public float Duration;
            public float StartRadius;
            public float EndRadius;
        }

        readonly SymbolSlot[] symbols = new SymbolSlot[SymbolPoolSize];
        readonly RingSlot[] rings = new RingSlot[RingPoolSize];

        float clock;
        float glowBlend;
        float awakenedBlend;
        float burstFlash;
        float spawnTimer;
        int rngState = 0x51A7F03D;

        public bool IsActive => glowBlend > 0.005f || awakenedBlend > 0.005f || burstFlash > 0.005f || HasLiveParticles();

        public RohanReviveVfx(Transform parent, Texture2D auraTex, Texture2D particleTex, Texture2D symbolsTex)
        {
            this.parent = parent;
            this.auraTex = auraTex != null ? auraTex : Texture2D.whiteTexture;
            this.particleTex = particleTex != null ? particleTex : Texture2D.whiteTexture;
            this.symbolsTex = symbolsTex != null ? symbolsTex : Texture2D.whiteTexture;

            var sketchRef = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            var sketchSh = sketchRef != null ? sketchRef.shader : Shader.Find("Fbt/RohanSketchAura");
            auraMat = sketchSh != null
                ? new Material(sketchSh) { name = "RohanReviveAuraRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Sprites/Default")) { name = "RohanReviveAuraFallback", hideFlags = HideFlags.DontSave };

            var symSh = Shader.Find("Sprites/Default");
            symbolMat = new Material(symSh != null ? symSh : Shader.Find("Universal Render Pipeline/Unlit"))
            {
                name = "RohanJojoSymbolRuntime",
                hideFlags = HideFlags.DontSave,
                renderQueue = 3150,
            };

            quadMesh = BuildQuad(0f, 0f, 1f, 1f);
            ringMesh = BuildRingMesh(36, 0.72f, 1.0f);
            // 2x2 atlas: (0)=top-left, (1)=top-right, (2)=bottom-left, (3)=bottom-right
            symbolQuadMeshes[0] = BuildQuad(0.0f, 0.5f, 0.5f, 1.0f);
            symbolQuadMeshes[1] = BuildQuad(0.5f, 0.5f, 1.0f, 1.0f);
            symbolQuadMeshes[2] = BuildQuad(0.0f, 0.0f, 0.5f, 0.5f);
            symbolQuadMeshes[3] = BuildQuad(0.5f, 0.0f, 1.0f, 0.5f);
        }

        public void TriggerReviveStart(Vector3 worldPos)
        {
            EnsureBuilt();
            glowBlend = Mathf.Max(glowBlend, 0.85f);
            burstFlash = 1.0f;
            spawnTimer = 0f;
            SpawnRing(worldPos, 0.55f, 4.4f, 0.52f);
            SpawnSymbolBurst(count: 10, outwardSpeed: 1.05f, scaleBoost: 1.25f);
        }

        public void TriggerTimeResumeBlast(Vector3 worldPos, float pushRadiusMeters)
        {
            EnsureBuilt();
            burstFlash = 1.35f;
            float targetR = Mathf.Clamp(pushRadiusMeters, 3.5f, 8.5f);
            SpawnRing(worldPos, 0.65f, targetR, 0.56f);
            SpawnRing(worldPos, 0.35f, targetR * 0.72f, 0.40f);
            SpawnSymbolBurst(count: 12, outwardSpeed: 2.85f, scaleBoost: 1.35f);
        }

        public void Sync(Transform rohanTr, bool reviving, bool awakened, bool hidden, float dt, Camera cam)
        {
            if (!reviving && !awakened && !IsActive)
            {
                if (rootGo != null && rootGo.activeSelf)
                    rootGo.SetActive(false);
                return;
            }

            EnsureBuilt();
            if (rohanTr == null || hidden)
            {
                if (rootGo.activeSelf) rootGo.SetActive(false);
                if (!reviving)
                {
                    glowBlend = 0f;
                    burstFlash = 0f;
                }
                if (!awakened)
                    awakenedBlend = 0f;
                return;
            }

            if (!rootGo.activeSelf) rootGo.SetActive(true);

            clock += dt;
            float targetGlow = reviving ? 1f : 0f;
            float rate = reviving ? 5.5f : 1.35f;
            glowBlend = dt > 0f ? Mathf.MoveTowards(glowBlend, targetGlow, dt * rate) : targetGlow;

            float targetAwakened = !reviving && awakened ? 1f : 0f;
            awakenedBlend = dt > 0f ? Mathf.MoveTowards(awakenedBlend, targetAwakened, dt * 2.4f) : targetAwakened;

            burstFlash = dt > 0f ? Mathf.MoveTowards(burstFlash, 0f, dt * 2.1f) : burstFlash;

            float groundY = WorldScale.GroundY(rohanTr.position.x, rohanTr.position.z);
            Vector3 groundPos = new Vector3(rohanTr.position.x, groundY, rohanTr.position.z);
            rootTr.position = groundPos;

            float pulse = 0.88f + 0.12f * Mathf.Sin(clock * 11.5f);
            float awakenedPulse = 0.88f + 0.12f * Mathf.Sin(clock * 4.2f);
            float intensityBoost = 1f + burstFlash * 0.65f;

            // Golden dynamic point light bathing Rohan and ground (restrained in Awakened so Rohan stays crisp).
            if (goldenLight != null)
            {
                float reviveLight = (glowBlend * 11.5f + burstFlash * 8.5f) * pulse;
                float awakeLight = awakenedBlend * 3.0f * awakenedPulse;
                float lightVal = Mathf.Max(reviveLight, awakeLight);
                goldenLight.enabled = lightVal > 0.05f;
                goldenLight.intensity = lightVal;
                goldenLight.range = glowBlend > 0.05f
                    ? 8.0f + glowBlend * 3.2f + burstFlash * 2.2f
                    : 4.8f + awakenedBlend * 1.4f;
                goldenLight.transform.localPosition = new Vector3(0f, 1.55f + 0.15f * Mathf.Sin(clock * 6f), 0f);
            }

            // Crossed golden light pillars during revive (softened so Rohan stays clearly solid and readable inside).
            for (int i = 0; i < PillarCount; i++)
            {
                bool core = i == PillarCount - 1;
                var tr = pillarTrs[i];
                var mr = pillarMrs[i];
                var mpb = pillarMpbs[i];

                float angle = i * 60f + clock * (core ? -42f : 26f);
                float width = core
                    ? (1.05f + 0.15f * Mathf.Sin(clock * 14f)) * (0.75f + 0.25f * glowBlend)
                    : (2.25f + 0.24f * Mathf.Sin(clock * 9f + i)) * (0.80f + 0.20f * glowBlend);
                float height = core
                    ? 7.0f * (0.55f + 0.45f * glowBlend)
                    : 5.6f * (0.45f + 0.55f * glowBlend);

                tr.localPosition = new Vector3(0f, height * 0.5f + 0.06f, 0f);
                tr.localRotation = Quaternion.Euler(0f, angle, 0f);
                tr.localScale = new Vector3(width, height, 1f);

                float alpha = (core ? 0.50f : 0.34f) * glowBlend * pulse * intensityBoost;
                mr.enabled = alpha > 0.01f;
                if (mr.enabled)
                {
                    mpb.SetTexture(MainTexId, auraTex);
                    mpb.SetColor(ColorId, (core ? GoldCoreHdr : GoldBrightHdr) * (0.78f * intensityBoost));
                    mpb.SetColor(SecondaryColorId, GoldBrightHdr * (0.82f * intensityBoost));
                    mpb.SetFloat(RevealId, 1.35f);
                    mpb.SetFloat(RadialFadeId, 0.88f);
                    mpb.SetFloat(PhaseId, clock * (core ? 2.4f : 1.7f) + i * 0.7f);
                    mpb.SetFloat(AlphaId, Mathf.Clamp01(alpha));
                    mpb.SetFloat(IgnoreFowId, 0f);
                    mr.SetPropertyBlock(mpb);
                }
            }

            // Ground golden radiance disc (intense during revive, subtle grounding aura during Awakened).
            if (groundHaloMr != null)
            {
                float reviveDiscAlpha = (glowBlend * 0.78f + burstFlash * 0.42f) * pulse;
                float awakeDiscAlpha = awakenedBlend * 0.30f * awakenedPulse;
                float discAlpha = Mathf.Clamp01(Mathf.Max(reviveDiscAlpha, awakeDiscAlpha));
                float reviveSize = (3.4f + 0.45f * Mathf.Sin(clock * 8.5f) + burstFlash * 1.1f) * (0.6f + 0.4f * glowBlend);
                float awakeSize = 2.05f + 0.14f * Mathf.Sin(clock * 3.8f);
                float discSize = Mathf.Lerp(awakeSize, reviveSize, Mathf.Clamp01(glowBlend + burstFlash));
                groundHaloTr.localPosition = new Vector3(0f, 0.09f, 0f);
                groundHaloTr.localRotation = Quaternion.Euler(90f, clock * (reviving ? 35f : 16f), 0f);
                groundHaloTr.localScale = new Vector3(discSize, discSize, 1f);
                groundHaloMr.enabled = discAlpha > 0.01f;
                if (groundHaloMr.enabled)
                {
                    float colorMul = Mathf.Lerp(0.68f, intensityBoost, Mathf.Clamp01(glowBlend + burstFlash));
                    groundHaloMpb.SetTexture(MainTexId, particleTex);
                    groundHaloMpb.SetColor(ColorId, GoldCoreHdr * colorMul);
                    groundHaloMpb.SetColor(SecondaryColorId, GoldWhiteHdr * Mathf.Lerp(0.65f, 1.0f, glowBlend));
                    groundHaloMpb.SetFloat(RevealId, 1.4f);
                    groundHaloMpb.SetFloat(RadialFadeId, 1.0f);
                    groundHaloMpb.SetFloat(PhaseId, clock * 1.5f);
                    groundHaloMpb.SetFloat(AlphaId, discAlpha);
                    groundHaloMpb.SetFloat(IgnoreFowId, 0f);
                    groundHaloMr.SetPropertyBlock(groundHaloMpb);
                }
            }

            // Continuously spawn floating 3D JoJo menacing symbols while reviving, and sparse subtle ones while Awakened.
            if (dt > 0f && (reviving || awakened))
            {
                spawnTimer -= dt;
                if (reviving)
                {
                    while (spawnTimer <= 0f)
                    {
                        spawnTimer += 0.095f;
                        SpawnAmbientSymbol(subtle: false);
                    }
                }
                else
                {
                    if (spawnTimer <= 0f)
                    {
                        spawnTimer = Mathf.Lerp(0.55f, 0.90f, NextFloat());
                        SpawnAmbientSymbol(subtle: true);
                    }
                }
            }

            StepSymbols(groundPos, dt, cam);
            StepRings(dt);
        }

        public void Clear()
        {
            glowBlend = 0f;
            awakenedBlend = 0f;
            burstFlash = 0f;
            spawnTimer = 0f;
            for (int i = 0; i < symbols.Length; i++)
            {
                var s = symbols[i];
                if (s == null) continue;
                s.Active = false;
                if (s.Go != null) s.Go.SetActive(false);
            }
            for (int i = 0; i < rings.Length; i++)
            {
                var r = rings[i];
                if (r == null) continue;
                r.Active = false;
                if (r.Go != null) r.Go.SetActive(false);
            }
            if (rootGo != null) rootGo.SetActive(false);
        }

        public void Dispose()
        {
            Clear();
            DestroyObj(rootGo);
            rootGo = null;
            rootTr = null;
            goldenLight = null;
            DestroyObj(auraMat);
            DestroyObj(symbolMat);
            DestroyObj(quadMesh);
            DestroyObj(ringMesh);
            for (int i = 0; i < symbolQuadMeshes.Length; i++)
                DestroyObj(symbolQuadMeshes[i]);
        }

        void EnsureBuilt()
        {
            if (rootGo != null) return;
            rootGo = new GameObject("RohanReviveVfx");
            rootTr = rootGo.transform;
            if (parent != null) rootTr.SetParent(parent, false);

            var lightGo = new GameObject("GoldenPointLight");
            lightGo.transform.SetParent(rootTr, false);
            goldenLight = lightGo.AddComponent<Light>();
            goldenLight.type = LightType.Point;
            goldenLight.color = GoldLightColor;
            goldenLight.intensity = 0f;
            goldenLight.range = 10f;
            goldenLight.shadows = LightShadows.None;

            pillarTrs = new Transform[PillarCount];
            pillarMrs = new MeshRenderer[PillarCount];
            pillarMpbs = new MaterialPropertyBlock[PillarCount];
            for (int i = 0; i < PillarCount; i++)
            {
                var go = CreateQuadObject($"GoldenPillar_{i}", rootTr, quadMesh, auraMat, out var mr);
                pillarTrs[i] = go.transform;
                pillarMrs[i] = mr;
                pillarMpbs[i] = new MaterialPropertyBlock();
            }

            var haloGo = CreateQuadObject("GoldenGroundHalo", rootTr, quadMesh, auraMat, out groundHaloMr);
            groundHaloTr = haloGo.transform;

            for (int i = 0; i < SymbolPoolSize; i++)
            {
                var go = new GameObject($"JojoSymbol_{i}");
                go.transform.SetParent(rootTr, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = symbolQuadMeshes[i & 3];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = symbolMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                symbols[i] = new SymbolSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Mf = mf,
                    Mr = mr,
                };
            }

            for (int i = 0; i < RingPoolSize; i++)
            {
                var go = CreateQuadObject($"GoldenShockRing_{i}", rootTr, ringMesh, auraMat, out var mr);
                go.SetActive(false);
                rings[i] = new RingSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Mr = mr,
                };
            }
        }

        void SpawnAmbientSymbol(bool subtle)
        {
            var slot = AcquireSymbolSlot();
            if (slot == null) return;

            float angle = NextFloat() * Mathf.PI * 2f;
            float radius = subtle
                ? Mathf.Lerp(0.85f, 1.55f, NextFloat())
                : Mathf.Lerp(0.85f, 2.25f, NextFloat());
            float height = subtle
                ? Mathf.Lerp(0.45f, 1.35f, NextFloat())
                : Mathf.Lerp(0.35f, 1.55f, NextFloat());

            slot.Active = true;
            slot.Age = 0f;
            slot.Lifetime = subtle
                ? Mathf.Lerp(0.85f, 1.25f, NextFloat())
                : Mathf.Lerp(0.75f, 1.25f, NextFloat());
            slot.OriginOffset = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            slot.Velocity = subtle
                ? new Vector3(Mathf.Cos(angle) * 0.22f, Mathf.Lerp(0.75f, 1.25f, NextFloat()), Mathf.Sin(angle) * 0.22f)
                : new Vector3(Mathf.Cos(angle) * 0.35f, Mathf.Lerp(1.15f, 2.10f, NextFloat()), Mathf.Sin(angle) * 0.35f);
            slot.BaseScale = subtle
                ? Mathf.Lerp(0.34f, 0.54f, NextFloat())
                : Mathf.Lerp(0.55f, 0.98f, NextFloat());
            slot.BaseRollDeg = Mathf.Lerp(-16f, 16f, NextFloat());
            slot.JitterFreq = subtle ? Mathf.Lerp(26f, 42f, NextFloat()) : Mathf.Lerp(38f, 64f, NextFloat());
            slot.JitterSeed = NextFloat() * 100f;
            slot.QuadIdx = NextInt(4);
            slot.Mf.sharedMesh = symbolQuadMeshes[slot.QuadIdx];
            slot.Go.SetActive(true);
        }

        void SpawnSymbolBurst(int count, float outwardSpeed, float scaleBoost)
        {
            for (int i = 0; i < count; i++)
            {
                var slot = AcquireSymbolSlot();
                if (slot == null) break;

                float angle = (i / (float)count) * Mathf.PI * 2f + NextFloat() * 0.35f;
                float radius = Mathf.Lerp(0.55f, 1.45f, NextFloat());
                float height = Mathf.Lerp(0.55f, 2.25f, NextFloat());

                slot.Active = true;
                slot.Age = 0f;
                slot.Lifetime = Mathf.Lerp(0.82f, 1.28f, NextFloat());
                slot.OriginOffset = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                slot.Velocity = new Vector3(
                    Mathf.Cos(angle) * outwardSpeed * Mathf.Lerp(0.75f, 1.25f, NextFloat()),
                    Mathf.Lerp(0.85f, 1.85f, NextFloat()),
                    Mathf.Sin(angle) * outwardSpeed * Mathf.Lerp(0.75f, 1.25f, NextFloat()));
                slot.BaseScale = Mathf.Lerp(0.68f, 1.05f, NextFloat()) * scaleBoost;
                slot.BaseRollDeg = Mathf.Lerp(-18f, 18f, NextFloat());
                slot.JitterFreq = Mathf.Lerp(42f, 70f, NextFloat());
                slot.JitterSeed = NextFloat() * 100f;
                slot.QuadIdx = NextInt(4);
                slot.Mf.sharedMesh = symbolQuadMeshes[slot.QuadIdx];
                slot.Go.SetActive(true);
            }
        }

        SymbolSlot AcquireSymbolSlot()
        {
            SymbolSlot oldest = null;
            float maxAgeFrac = -1f;
            for (int i = 0; i < symbols.Length; i++)
            {
                var s = symbols[i];
                if (s == null) continue;
                if (!s.Active) return s;
                float frac = s.Lifetime > 1e-3f ? s.Age / s.Lifetime : 1f;
                if (frac > maxAgeFrac)
                {
                    maxAgeFrac = frac;
                    oldest = s;
                }
            }
            return oldest;
        }

        void SpawnRing(Vector3 worldPos, float startRadius, float endRadius, float duration)
        {
            RingSlot slot = null;
            for (int i = 0; i < rings.Length; i++)
            {
                if (rings[i] != null && !rings[i].Active) { slot = rings[i]; break; }
            }
            slot ??= rings[0];
            if (slot == null) return;

            float gy = WorldScale.GroundY(worldPos.x, worldPos.z);
            slot.Active = true;
            slot.Center = new Vector3(worldPos.x, gy + 0.14f, worldPos.z);
            slot.Age = 0f;
            slot.Duration = Mathf.Max(0.12f, duration);
            slot.StartRadius = startRadius;
            slot.EndRadius = endRadius;
            slot.Go.SetActive(true);
        }

        void StepSymbols(Vector3 groundPos, float dt, Camera cam)
        {
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            for (int i = 0; i < symbols.Length; i++)
            {
                var s = symbols[i];
                if (s == null || !s.Active) continue;

                s.Age += dt;
                if (s.Age >= s.Lifetime)
                {
                    s.Active = false;
                    s.Go.SetActive(false);
                    continue;
                }

                float u = s.Age / s.Lifetime;
                float popIn = Mathf.Clamp01(u / 0.14f);
                float popCurve = 1f + Mathf.Sin(popIn * Mathf.PI) * 0.22f;
                float fadeOut = u > 0.68f ? Mathf.Clamp01(1f - (u - 0.68f) / 0.32f) : 1f;
                float alpha = popIn * fadeOut;

                // Drag horizontal velocity gently while keeping upward drift.
                float horizEase = 1f - Mathf.Pow(1f - u, 2.2f);
                Vector3 pos = groundPos + s.OriginOffset
                    + new Vector3(s.Velocity.x * s.Lifetime * horizEase * 0.65f,
                        s.Velocity.y * s.Age,
                        s.Velocity.z * s.Lifetime * horizEase * 0.65f);

                // Classic JoJo menacing vibration in camera plane.
                float jx = Mathf.Sin(clock * s.JitterFreq + s.JitterSeed) * 0.055f;
                float jy = Mathf.Cos(clock * (s.JitterFreq * 1.19f) + s.JitterSeed) * 0.055f;
                pos += camRot * new Vector3(jx, jy, 0f);

                float scale = s.BaseScale * popCurve * Mathf.Lerp(0.86f, 1.12f, u);
                float roll = s.BaseRollDeg + Mathf.Sin(clock * 14f + s.JitterSeed) * 4.5f;

                s.Tr.position = pos;
                s.Tr.rotation = camRot * Quaternion.Euler(0f, 0f, roll);
                s.Tr.localScale = new Vector3(scale, scale, 1f);

                s.Mpb.SetTexture(MainTexId, symbolsTex);
                s.Mpb.SetColor(ColorId, new Color(1.00f, 0.99f, 0.90f, alpha));
                s.Mr.SetPropertyBlock(s.Mpb);
            }
        }

        void StepRings(float dt)
        {
            for (int i = 0; i < rings.Length; i++)
            {
                var r = rings[i];
                if (r == null || !r.Active) continue;

                r.Age += dt;
                if (r.Age >= r.Duration)
                {
                    r.Active = false;
                    r.Go.SetActive(false);
                    continue;
                }

                float u = r.Age / r.Duration;
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float radius = Mathf.Lerp(r.StartRadius, r.EndRadius, ease);
                float alpha = (1f - u) * (1f - u) * 0.95f;

                r.Tr.position = r.Center;
                r.Tr.rotation = Quaternion.Euler(0f, clock * 85f + i * 45f, 0f);
                r.Tr.localScale = new Vector3(radius, 1f, radius);

                r.Mpb.SetTexture(MainTexId, auraTex);
                r.Mpb.SetColor(ColorId, GoldWhiteHdr);
                r.Mpb.SetColor(SecondaryColorId, GoldBrightHdr);
                r.Mpb.SetFloat(RevealId, 1.3f);
                r.Mpb.SetFloat(RadialFadeId, 0f);
                r.Mpb.SetFloat(PhaseId, clock * 2.5f + i);
                r.Mpb.SetFloat(AlphaId, alpha);
                r.Mpb.SetFloat(IgnoreFowId, 0f);
                r.Mr.SetPropertyBlock(r.Mpb);
            }
        }

        bool HasLiveParticles()
        {
            for (int i = 0; i < symbols.Length; i++)
                if (symbols[i] != null && symbols[i].Active) return true;
            for (int i = 0; i < rings.Length; i++)
                if (rings[i] != null && rings[i].Active) return true;
            return false;
        }

        float NextFloat()
        {
            uint x = (uint)rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = (int)x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        int NextInt(int maxExclusive) => (int)(NextFloat() * maxExclusive) % maxExclusive;

        static GameObject CreateQuadObject(string name, Transform parent, Mesh mesh, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static Mesh BuildQuad(float uMin, float vMin, float uMax, float vMax)
        {
            var m = new Mesh { name = "RohanReviveQuad", hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(uMin, vMin),
                new Vector2(uMax, vMin),
                new Vector2(uMax, vMax),
                new Vector2(uMin, vMax),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRingMesh(int segments, float innerR, float outerR)
        {
            var m = new Mesh { name = "RohanReviveRing", hideFlags = HideFlags.DontSave };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float frac = i / (float)segments;
                float a = frac * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(frac * 3f, 0f);
                uvs[i * 2 + 1] = new Vector2(frac * 3f, 1f);
                if (i < segments)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t] = b;
                    tris[t + 1] = b + 1;
                    tris[t + 2] = b + 3;
                    tris[t + 3] = b;
                    tris[t + 4] = b + 3;
                    tris[t + 5] = b + 2;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (obj != null) UnityEngine.Object.Destroy(obj);
        }
    }
}
