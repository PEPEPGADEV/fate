using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan F («Inspiration») bespoke 3D VFX controller:
    ///   - Cast air-stroke: sweeping golden-emerald calligraphy brushstroke ribbon drawn mid-air in front of Rohan,
    ///     plus a luminous ink-comet arc flying to a remote ally.
    ///   - Epiphany burst (on land / dispel): expanding golden-emerald ground calligraphy wave, rising aura pillars,
    ///     4-point manga eureka star flash, and surging golden-emerald motes.
    ///   - Active 12 s Inspiration aura (synced per buffed unit):
    ///       * Twin slender helical calligraphic ink ribbons spiraling gracefully upward around the hero
    ///       * Subtle rotating golden-emerald ground haste halo around feet
    ///       * Overhead "spark of genius" 4-point manga star with twin counter-rotating tilted calligraphy orbit rings
    ///       * Rising golden-emerald sparkle motes drifting upward around the hero
    /// </summary>
    internal sealed class RohanInspirationVfx : IDisposable
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int RadialFadeId = Shader.PropertyToID("_RadialFade");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int IgnoreFowId = Shader.PropertyToID("_IgnoreFow");
        static readonly int PaperTintId = Shader.PropertyToID("_PaperTint");
        static readonly int BackTintId = Shader.PropertyToID("_BackTint");
        static readonly int SpineAOId = Shader.PropertyToID("_SpineAO");
        static readonly int BorderInkId = Shader.PropertyToID("_BorderInk");
        static readonly int PageMarginId = Shader.PropertyToID("_PageMargin");
        static readonly int CornerRoundId = Shader.PropertyToID("_CornerRound");
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int TearMaskId = Shader.PropertyToID("_TearMask");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int GoldGlowId = Shader.PropertyToID("_GoldGlow");
        static readonly int WriteProgressId = Shader.PropertyToID("_WriteProgress");
        static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");

        static readonly Color EmeraldHdr = new Color(0.32f, 2.25f, 1.32f, 1f);
        static readonly Color GoldHdr = new Color(2.45f, 1.92f, 0.42f, 1f);
        static readonly Color WarmWhiteGoldHdr = new Color(2.70f, 2.38f, 1.25f, 1f);
        static readonly Color SoftMintHdr = new Color(0.55f, 2.05f, 1.50f, 1f);

        readonly Transform parent;
        readonly Material sketchMat;
        readonly Material pageMat;
        readonly Texture2D pageTex;
        readonly Texture2D trailTex;
        readonly Texture2D auraTex;
        readonly Texture2D particleTex;
        readonly Texture2D hdrSketchTex;

        readonly Mesh quadMesh;
        readonly Mesh starMesh;
        readonly Mesh ringMesh;
        readonly Mesh helixMeshA;
        readonly Mesh helixMeshB;
        readonly Mesh airStrokeMesh;
        readonly Mesh cometMesh;

        readonly List<TransientFx> transients = new List<TransientFx>(16);
        readonly List<RisingSpark> burstSparks = new List<RisingSpark>(32);
        readonly Dictionary<int, AuraInstance> auras = new Dictionary<int, AuraInstance>(4);
        readonly List<int> dropIds = new List<int>(4);

        float clock;

        sealed class TransientFx
        {
            public byte Kind; // 0 = air stroke, 1 = ink comet, 2 = ground wave, 3 = aura pillar, 4 = eureka flash, 5 = floating sketch canvas
            public GameObject Go;
            public MeshRenderer[] Renderers;
            public MaterialPropertyBlock[] Mpbs;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Vector3 Forward;
            public float Delay;
            public float Elapsed;
            public float Duration;
        }

        sealed class RisingSpark
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
            public Vector3 Pos;
            public Vector3 Vel;
            public float Scale;
            public float Elapsed;
            public float Duration;
            public bool GoldPrimary;
        }

        sealed class AuraInstance
        {
            public int UnitId;
            public GameObject Root;
            public Transform Follow;
            public float HeadHeight;
            public float Elapsed;
            public bool Seen;

            public Transform GroundHaloTr;
            public MeshRenderer GroundHaloMr;
            public MaterialPropertyBlock GroundHaloMpb = new MaterialPropertyBlock();

            public Transform HelixATr;
            public MeshRenderer HelixAMr;
            public MaterialPropertyBlock HelixAMpb = new MaterialPropertyBlock();

            public Transform HelixBTr;
            public MeshRenderer HelixBMr;
            public MaterialPropertyBlock HelixBMpb = new MaterialPropertyBlock();

            public Transform CrownRoot;
            public Transform StarTr;
            public MeshRenderer StarMr;
            public MaterialPropertyBlock StarMpb = new MaterialPropertyBlock();

            public Transform CoreGlowTr;
            public MeshRenderer CoreGlowMr;
            public MaterialPropertyBlock CoreGlowMpb = new MaterialPropertyBlock();

            public Transform OrbitRing1Tr;
            public MeshRenderer OrbitRing1Mr;
            public MaterialPropertyBlock OrbitRing1Mpb = new MaterialPropertyBlock();

            public Transform OrbitRing2Tr;
            public MeshRenderer OrbitRing2Mr;
            public MaterialPropertyBlock OrbitRing2Mpb = new MaterialPropertyBlock();

            public Transform[] Motes;
            public MeshRenderer[] MoteRenderers;
            public MaterialPropertyBlock[] MoteMpbs;
            public float[] MotePhases;
            public float[] MoteAngles;
            public float[] MoteRadii;
        }

        public RohanInspirationVfx(Transform parent, Texture2D trail, Texture2D aura, Texture2D particle, Texture2D hdrSketch, Texture2D page = null)
        {
            this.parent = parent;
            pageTex = page != null ? page : Texture2D.whiteTexture;
            trailTex = trail != null ? trail : Texture2D.whiteTexture;
            auraTex = aura != null ? aura : trailTex;
            particleTex = particle != null ? particle : Texture2D.whiteTexture;
            hdrSketchTex = hdrSketch != null ? hdrSketch : auraTex;

            var sketchRef = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            var sh = sketchRef != null ? sketchRef.shader : Shader.Find("Fbt/RohanSketchAura");
            sketchMat = sh != null
                ? new Material(sh) { name = "RohanInspirationRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };

            var pageRef = Resources.Load<Material>("Vfx/RohanMangaPageRef");
            var pageSh = pageRef != null ? pageRef.shader : Shader.Find("Fbt/RohanMangaPage");
            pageMat = pageSh != null
                ? new Material(pageSh) { name = "RohanInspirationCanvasRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };

            quadMesh = BuildQuad();
            starMesh = BuildFourPointStarMesh(outerR: 0.34f, innerR: 0.055f);
            ringMesh = BuildFlatRingMesh(segments: 48, innerR: 0.86f, outerR: 1.0f);
            helixMeshA = BuildHelixRibbonMesh(segments: 40, radius: 0.56f, height: 1.65f, turns: 1.35f, width: 0.13f, phaseOffset: 0f);
            helixMeshB = BuildHelixRibbonMesh(segments: 40, radius: 0.64f, height: 1.45f, turns: 1.15f, width: 0.10f, phaseOffset: Mathf.PI);
            airStrokeMesh = BuildAirStrokeRibbonMesh(segments: 28, radius: 0.62f, sweepDeg: 135f, width: 0.16f);
            cometMesh = BuildCometRibbonMesh(segments: 16, length: 1.15f, width: 0.24f);
        }

        public void Dispose()
        {
            Clear();
            DestroyObj(sketchMat);
            DestroyObj(pageMat);
            DestroyObj(quadMesh);
            DestroyObj(starMesh);
            DestroyObj(ringMesh);
            DestroyObj(helixMeshA);
            DestroyObj(helixMeshB);
            DestroyObj(airStrokeMesh);
            DestroyObj(cometMesh);
        }

        public void Clear()
        {
            for (int i = 0; i < transients.Count; i++) DestroyObj(transients[i].Go);
            transients.Clear();
            for (int i = 0; i < burstSparks.Count; i++) DestroyObj(burstSparks[i].Go);
            burstSparks.Clear();
            foreach (var kv in auras) DestroyObj(kv.Value.Root);
            auras.Clear();
        }

        // =====================================================================
        // CAST & EPIPHANY ONE-SHOTS
        // =====================================================================

        /// <summary>Rohan rapidly sketches on a floating manga manuscript sheet with 4 criss-crossing brush strokes; if buffing a remote ally, launches an ink-ribbon comet to them.</summary>
        public void SpawnCastStroke(Vector3 rohanPos, Vector3 rohanFwd, Vector3 allyPos, bool hasRemoteAlly)
        {
            Vector3 fwd = new Vector3(rohanFwd.x, 0f, rohanFwd.z);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Quaternion baseLook = Quaternion.LookRotation(fwd, Vector3.up);

            // 1. Floating manga manuscript canvas right in front of Rohan's sketching hand!
            Vector3 canvasPos = rohanPos + Vector3.up * 1.36f + fwd * 0.64f;
            var canvasGo = new GameObject("RohanInspirationSketchCanvas");
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.position = canvasPos;
            canvasGo.transform.rotation = baseLook * Quaternion.Euler(22f, 180f, -6f);
            canvasGo.transform.localScale = new Vector3(0.56f, 0.70f, 1f);
            canvasGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var canvasMr = canvasGo.AddComponent<MeshRenderer>();
            canvasMr.sharedMaterial = pageMat;
            canvasMr.shadowCastingMode = ShadowCastingMode.Off;
            canvasMr.receiveShadows = false;
            transients.Add(new TransientFx
            {
                Kind = 5,
                Go = canvasGo,
                Renderers = new[] { canvasMr },
                Mpbs = new[] { new MaterialPropertyBlock() },
                StartPos = canvasPos,
                Forward = fwd,
                Duration = 0.76f,
            });

            // 2. Four rapid, staggered criss-crossing calligraphy brushstrokes streaking across the floating paper!
            float[] strokeDelays = { 0.00f, 0.09f, 0.19f, 0.29f };
            Vector3[] strokeEuler =
            {
                new Vector3(-16f, -8f,  32f),
                new Vector3( 14f, 12f, -38f),
                new Vector3(-10f, -6f,  18f),
                new Vector3( 18f,  8f, -22f),
            };
            float[] yOffs = { 0.12f, -0.04f, 0.05f, -0.10f };
            for (int s = 0; s < strokeDelays.Length; s++)
            {
                Vector3 strokeOrigin = rohanPos + Vector3.up * (1.36f + yOffs[s]) + fwd * 0.16f;
                var strokeGo = new GameObject($"RohanInspirationRapidStroke_{s}");
                strokeGo.transform.SetParent(parent, false);
                strokeGo.transform.position = strokeOrigin;
                strokeGo.transform.rotation = baseLook * Quaternion.Euler(strokeEuler[s]);
                var mr = AddMesh(strokeGo, airStrokeMesh);
                mr.enabled = strokeDelays[s] <= 0f;
                transients.Add(new TransientFx
                {
                    Kind = 0,
                    Go = strokeGo,
                    Renderers = new[] { mr },
                    Mpbs = new[] { new MaterialPropertyBlock() },
                    StartPos = strokeOrigin,
                    Forward = fwd,
                    Delay = strokeDelays[s],
                    Duration = 0.30f,
                });
            }

            // 3. Luminous golden-emerald ink comet arcing to remote ally
            if (hasRemoteAlly && Vector3.Distance(rohanPos, allyPos) > 0.85f)
            {
                var cometGo = new GameObject("RohanInspirationComet");
                cometGo.transform.SetParent(parent, false);
                Vector3 p0 = rohanPos + Vector3.up * 1.38f + fwd * 0.58f;
                Vector3 p1 = allyPos + Vector3.up * 1.35f;
                cometGo.transform.position = p0;
                var cmr = AddMesh(cometGo, cometMesh);
                transients.Add(new TransientFx
                {
                    Kind = 1,
                    Go = cometGo,
                    Renderers = new[] { cmr },
                    Mpbs = new[] { new MaterialPropertyBlock() },
                    StartPos = p0,
                    EndPos = p1,
                    Delay = 0.10f,
                    Duration = 0.26f,
                });
            }
        }

        /// <summary>Radiant cleanse + creative epiphany flash on the buffed ally (or Rohan himself).</summary>
        public void SpawnEpiphanyBurst(Vector3 targetPos, float headHeight = 1.95f)
        {
            // 1. Expanding golden-emerald ground calligraphy shock-ring (reads cleanly as dispel + haste)
            var ringGo = new GameObject("RohanInspirationWave");
            ringGo.transform.SetParent(parent, false);
            ringGo.transform.position = targetPos + Vector3.up * 0.08f;
            var ringMr = AddMesh(ringGo, ringMesh);
            transients.Add(new TransientFx
            {
                Kind = 2,
                Go = ringGo,
                Renderers = new[] { ringMr },
                Mpbs = new[] { new MaterialPropertyBlock() },
                StartPos = targetPos + Vector3.up * 0.08f,
                Duration = 0.52f,
            });

            // 2. Rising crossed epiphany aura pillars using ASBR 4rhn01_eff_aura01 texture
            var pillarRoot = new GameObject("RohanInspirationPillar");
            pillarRoot.transform.SetParent(parent, false);
            pillarRoot.transform.position = targetPos + Vector3.up * 1.15f;
            var pRenderers = new MeshRenderer[3];
            var pMpbs = new MaterialPropertyBlock[3];
            for (int i = 0; i < 3; i++)
            {
                var leaf = new GameObject($"Leaf_{i}");
                leaf.transform.SetParent(pillarRoot.transform, false);
                leaf.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
                leaf.transform.localScale = new Vector3(1.15f, 2.35f, 1f);
                pRenderers[i] = AddMesh(leaf, quadMesh);
                pMpbs[i] = new MaterialPropertyBlock();
            }
            transients.Add(new TransientFx
            {
                Kind = 3,
                Go = pillarRoot,
                Renderers = pRenderers,
                Mpbs = pMpbs,
                StartPos = targetPos,
                Duration = 0.62f,
            });

            // 3. Bright overhead 4-point manga eureka star flash
            var flashGo = new GameObject("RohanInspirationEureka");
            flashGo.transform.SetParent(parent, false);
            flashGo.transform.position = targetPos + Vector3.up * (headHeight + 0.42f);
            var flashMr = AddMesh(flashGo, starMesh);
            transients.Add(new TransientFx
            {
                Kind = 4,
                Go = flashGo,
                Renderers = new[] { flashMr },
                Mpbs = new[] { new MaterialPropertyBlock() },
                StartPos = targetPos + Vector3.up * (headHeight + 0.42f),
                Duration = 0.55f,
            });

            // 4. 16 rising golden-emerald sparkle motes
            for (int i = 0; i < 16; i++)
            {
                float a = (i / 16f) * Mathf.PI * 2f + clock * 1.7f;
                float r = 0.25f + 0.52f * Frac(Mathf.Sin(i * 19.3f + 2.1f) * 43758.5f);
                float vy = 1.15f + 1.35f * Frac(Mathf.Sin(i * 37.1f + 5.3f) * 19311.7f);
                var spGo = new GameObject($"InspSpark_{i}");
                spGo.transform.SetParent(parent, false);
                var spMr = AddMesh(spGo, (i % 3 == 0) ? starMesh : quadMesh);
                float sc = (i % 3 == 0) ? Mathf.Lerp(0.16f, 0.28f, r) : Mathf.Lerp(0.08f, 0.16f, r);
                burstSparks.Add(new RisingSpark
                {
                    Go = spGo,
                    Renderer = spMr,
                    Pos = targetPos + new Vector3(Mathf.Cos(a) * r, 0.18f + (i % 4) * 0.28f, Mathf.Sin(a) * r),
                    Vel = new Vector3(Mathf.Cos(a) * 0.45f, vy, Mathf.Sin(a) * 0.45f),
                    Scale = sc,
                    Duration = Mathf.Lerp(0.55f, 1.05f, r),
                    GoldPrimary = (i % 2 == 0),
                });
            }
        }

        // =====================================================================
        // LIVE 12-SECOND AURA TRACKING
        // =====================================================================

        public void BeginAuraSync()
        {
            foreach (var kv in auras)
                kv.Value.Seen = false;
        }

        public void SyncAura(int unitId, Transform targetTr, float headHeight, bool hidden, float dt, Camera cam)
        {
            if (!auras.TryGetValue(unitId, out var inst))
            {
                if (targetTr == null) return;
                inst = CreateAuraInstance(unitId, targetTr, headHeight);
                auras[unitId] = inst;
            }

            inst.Seen = true;
            inst.Follow = targetTr;
            inst.HeadHeight = headHeight;

            if (hidden || targetTr == null)
            {
                if (inst.Root != null && inst.Root.activeSelf) inst.Root.SetActive(false);
                return;
            }
            if (inst.Root != null && !inst.Root.activeSelf) inst.Root.SetActive(true);

            inst.Elapsed += dt;
            UpdateAuraInstance(inst, cam);
        }

        public void EndAuraSync()
        {
            if (auras.Count == 0) return;
            dropIds.Clear();
            foreach (var kv in auras)
                if (!kv.Value.Seen) dropIds.Add(kv.Key);
            for (int i = 0; i < dropIds.Count; i++)
            {
                int id = dropIds[i];
                if (auras.TryGetValue(id, out var inst))
                {
                    DestroyObj(inst.Root);
                    auras.Remove(id);
                }
            }
        }

        public void StepTransients(float dt, Camera cam)
        {
            clock += dt;

            for (int i = transients.Count - 1; i >= 0; i--)
            {
                var fx = transients[i];
                if (fx.Delay > 0f)
                {
                    fx.Delay -= dt;
                    if (fx.Delay > 0f) continue;
                    for (int r = 0; r < fx.Renderers.Length; r++)
                        if (fx.Renderers[r] != null) fx.Renderers[r].enabled = true;
                }
                fx.Elapsed += dt;
                if (fx.Elapsed >= fx.Duration)
                {
                    DestroyObj(fx.Go);
                    transients.RemoveAt(i);
                    continue;
                }
                UpdateTransient(fx, cam);
            }

            for (int i = burstSparks.Count - 1; i >= 0; i--)
            {
                var sp = burstSparks[i];
                sp.Elapsed += dt;
                if (sp.Elapsed >= sp.Duration)
                {
                    DestroyObj(sp.Go);
                    burstSparks.RemoveAt(i);
                    continue;
                }
                float t = sp.Elapsed / sp.Duration;
                sp.Pos += sp.Vel * dt;
                sp.Vel.x *= Mathf.Exp(-2.2f * dt);
                sp.Vel.z *= Mathf.Exp(-2.2f * dt);
                sp.Go.transform.position = sp.Pos;
                float sc = sp.Scale * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                sp.Go.transform.localScale = Vector3.one * Mathf.Max(0.001f, sc);
                if (cam != null)
                    sp.Go.transform.rotation = Quaternion.LookRotation(sp.Pos - cam.transform.position, Vector3.up);

                sp.Mpb.SetTexture(MainTexId, particleTex);
                sp.Mpb.SetColor(ColorId, sp.GoldPrimary ? GoldHdr : EmeraldHdr);
                sp.Mpb.SetColor(SecondaryColorId, sp.GoldPrimary ? WarmWhiteGoldHdr : GoldHdr);
                sp.Mpb.SetFloat(RevealId, 1.2f);
                sp.Mpb.SetFloat(RadialFadeId, 0.7f);
                sp.Mpb.SetFloat(PhaseId, clock);
                sp.Mpb.SetFloat(AlphaId, (1f - t) * 1.15f);
                sp.Mpb.SetFloat(IgnoreFowId, 0f);
                sp.Renderer.SetPropertyBlock(sp.Mpb);
            }
        }

        // =====================================================================
        // INTERNAL RENDER UPDATES
        // =====================================================================

        void UpdateTransient(TransientFx fx, Camera cam)
        {
            float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
            var mpb = fx.Mpbs[0];

            switch (fx.Kind)
            {
                case 0: // Sweeping mid-air calligraphy brushstroke in front of Rohan
                {
                    float reveal = Mathf.Clamp01(t / 0.42f) * 1.18f;
                    float fade = t < 0.55f ? 1f : 1f - Mathf.SmoothStep(0.55f, 1f, t);
                    float sc = Mathf.Lerp(0.88f, 1.18f, t);
                    fx.Go.transform.localScale = Vector3.one * sc;
                    mpb.SetTexture(MainTexId, trailTex);
                    mpb.SetColor(ColorId, EmeraldHdr);
                    mpb.SetColor(SecondaryColorId, GoldHdr);
                    mpb.SetFloat(RevealId, reveal);
                    mpb.SetFloat(RadialFadeId, 0f);
                    mpb.SetFloat(PhaseId, clock);
                    mpb.SetFloat(AlphaId, fade * 1.35f);
                    mpb.SetFloat(IgnoreFowId, 0f);
                    fx.Renderers[0].SetPropertyBlock(mpb);
                    break;
                }
                case 1: // Arcing ink-ribbon comet to remote ally
                {
                    float ease = 1f - Mathf.Pow(1f - t, 2f);
                    Vector3 pos = Vector3.Lerp(fx.StartPos, fx.EndPos, ease);
                    pos.y += Mathf.Sin(ease * Mathf.PI) * 0.85f;
                    Vector3 nextPos = Vector3.Lerp(fx.StartPos, fx.EndPos, Mathf.Min(1f, ease + 0.08f));
                    nextPos.y += Mathf.Sin(Mathf.Min(1f, ease + 0.08f) * Mathf.PI) * 0.85f;
                    Vector3 tangent = nextPos - pos;
                    fx.Go.transform.position = pos;
                    if (tangent.sqrMagnitude > 1e-5f)
                        fx.Go.transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                    float fade = Mathf.Sin(t * Mathf.PI);
                    mpb.SetTexture(MainTexId, trailTex);
                    mpb.SetColor(ColorId, EmeraldHdr);
                    mpb.SetColor(SecondaryColorId, WarmWhiteGoldHdr);
                    mpb.SetFloat(RevealId, 1.2f);
                    mpb.SetFloat(RadialFadeId, 0f);
                    mpb.SetFloat(PhaseId, clock);
                    mpb.SetFloat(AlphaId, Mathf.Max(0.25f, fade * 1.45f));
                    mpb.SetFloat(IgnoreFowId, 0f);
                    fx.Renderers[0].SetPropertyBlock(mpb);
                    break;
                }
                case 2: // Expanding ground calligraphy wave
                {
                    float ease = 1f - Mathf.Pow(1f - t, 2.5f);
                    float sc = Mathf.Lerp(0.35f, 1.75f, ease);
                    fx.Go.transform.localScale = new Vector3(sc, 1f, sc);
                    fx.Go.transform.rotation = Quaternion.Euler(0f, clock * 140f, 0f);
                    float fade = (1f - t) * (1f - t * 0.35f);
                    mpb.SetTexture(MainTexId, trailTex);
                    mpb.SetColor(ColorId, EmeraldHdr);
                    mpb.SetColor(SecondaryColorId, GoldHdr);
                    mpb.SetFloat(RevealId, 1.2f);
                    mpb.SetFloat(RadialFadeId, 0f);
                    mpb.SetFloat(PhaseId, clock);
                    mpb.SetFloat(AlphaId, fade * 1.25f);
                    mpb.SetFloat(IgnoreFowId, 0f);
                    fx.Renderers[0].SetPropertyBlock(mpb);
                    break;
                }
                case 3: // Rising aura pillars
                {
                    float rise = Mathf.Lerp(0.75f, 1.55f, 1f - Mathf.Pow(1f - t, 2f));
                    float width = Mathf.Lerp(0.75f, 1.35f, t);
                    fx.Go.transform.position = fx.StartPos + Vector3.up * rise;
                    fx.Go.transform.localScale = new Vector3(width, Mathf.Lerp(0.85f, 1.35f, t), width);
                    fx.Go.transform.rotation = Quaternion.Euler(0f, t * 75f, 0f);
                    float alpha = Mathf.Sin(t * Mathf.PI) * 0.95f;
                    float reveal = Mathf.Lerp(0.25f, 1.2f, Mathf.Clamp01(t * 2.2f));
                    for (int k = 0; k < fx.Renderers.Length; k++)
                    {
                        var pm = fx.Mpbs[k];
                        pm.SetTexture(MainTexId, auraTex);
                        pm.SetColor(ColorId, EmeraldHdr);
                        pm.SetColor(SecondaryColorId, GoldHdr);
                        pm.SetFloat(RevealId, reveal);
                        pm.SetFloat(RadialFadeId, 0.35f);
                        pm.SetFloat(PhaseId, clock);
                        pm.SetFloat(AlphaId, alpha);
                        pm.SetFloat(IgnoreFowId, 0f);
                        fx.Renderers[k].SetPropertyBlock(pm);
                    }
                    break;
                }
                case 4: // 4-point manga eureka star flash
                {
                    float pop = t < 0.25f
                        ? Mathf.SmoothStep(0.15f, 1.55f, t / 0.25f)
                        : Mathf.Lerp(1.55f, 0.45f, (t - 0.25f) / 0.75f);
                    fx.Go.transform.localScale = Vector3.one * pop;
                    if (cam != null)
                        fx.Go.transform.rotation = Quaternion.LookRotation(fx.Go.transform.position - cam.transform.position, Vector3.up)
                            * Quaternion.Euler(0f, 0f, t * 48f);
                    float alpha = Mathf.Sin(t * Mathf.PI) * 1.35f;
                    mpb.SetTexture(MainTexId, hdrSketchTex);
                    mpb.SetColor(ColorId, WarmWhiteGoldHdr);
                    mpb.SetColor(SecondaryColorId, EmeraldHdr);
                    mpb.SetFloat(RevealId, 1.2f);
                    mpb.SetFloat(RadialFadeId, 0f);
                    mpb.SetFloat(PhaseId, clock);
                    mpb.SetFloat(AlphaId, alpha);
                    mpb.SetFloat(IgnoreFowId, 0f);
                    fx.Renderers[0].SetPropertyBlock(mpb);
                    break;
                }
                case 5: // Floating manga manuscript sheet being rapidly sketched on in front of Rohan
                {
                    float pop = t < 0.14f ? Mathf.SmoothStep(0.35f, 1.0f, t / 0.14f) : 1.0f;
                    float fade = t > 0.72f ? 1f - Mathf.InverseLerp(0.72f, 1.0f, t) : 1.0f;
                    float lift = t > 0.68f ? Mathf.InverseLerp(0.68f, 1.0f, t) * 0.25f : 0f;
                    fx.Go.transform.position = fx.StartPos + Vector3.up * lift;
                    fx.Go.transform.localScale = new Vector3(0.56f * pop, 0.70f * pop, 1f);
                    mpb.SetTexture(MainTexId, pageTex);
                    mpb.SetVector(UvRectId, new Vector4(0f, 0f, 1f, 1f));
                    mpb.SetColor(PaperTintId, new Color(0.99f, 0.97f, 0.91f, 1f));
                    mpb.SetColor(BackTintId, new Color(0.92f, 0.90f, 0.84f, 1f));
                    mpb.SetFloat(SpineAOId, 0.06f);
                    mpb.SetFloat(BorderInkId, 0.025f);
                    mpb.SetFloat(PageMarginId, 0.04f);
                    mpb.SetFloat(CornerRoundId, 0f);
                    mpb.SetVector(TearMaskId, Vector4.zero);
                    mpb.SetColor(GlowColorId, EmeraldHdr);
                    mpb.SetColor(GoldGlowId, GoldHdr);
                    mpb.SetFloat(WriteProgressId, Mathf.Lerp(0.05f, 1.35f, Mathf.Clamp01(t / 0.68f)));
                    mpb.SetFloat(GlowStrengthId, 1.35f);
                    mpb.SetFloat(PhaseId, clock);
                    mpb.SetFloat(AlphaId, fade);
                    mpb.SetFloat(IgnoreFowId, 0f);
                    fx.Renderers[0].SetPropertyBlock(mpb);
                    break;
                }
            }
        }

        AuraInstance CreateAuraInstance(int unitId, Transform targetTr, float headHeight)
        {
            var root = new GameObject($"RohanInspirationAura_{unitId}");
            root.transform.SetParent(parent, false);
            root.transform.position = targetTr.position;

            // 1. Rotating ground haste/inspiration halo ring
            var gGo = new GameObject("GroundHalo");
            gGo.transform.SetParent(root.transform, false);
            gGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            gGo.transform.localScale = new Vector3(0.72f, 1f, 0.72f);
            var gMr = AddMesh(gGo, ringMesh);

            // 2. Twin slender helical calligraphic ink ribbons spiraling upward around hero
            var hAGo = new GameObject("InkHelixA");
            hAGo.transform.SetParent(root.transform, false);
            var hAMr = AddMesh(hAGo, helixMeshA);

            var hBGo = new GameObject("InkHelixB");
            hBGo.transform.SetParent(root.transform, false);
            var hBMr = AddMesh(hBGo, helixMeshB);

            // 3. Overhead "Epiphany / Spark of Genius" crown (4-point manga star + glow core + twin tilted calligraphy orbit rings)
            var crownGo = new GameObject("EpiphanyCrown");
            crownGo.transform.SetParent(root.transform, false);
            crownGo.transform.localPosition = new Vector3(0f, headHeight + 0.42f, 0f);

            var starGo = new GameObject("EpiphanyStar");
            starGo.transform.SetParent(crownGo.transform, false);
            var starMr = AddMesh(starGo, starMesh);

            var coreGo = new GameObject("EpiphanyCoreGlow");
            coreGo.transform.SetParent(crownGo.transform, false);
            coreGo.transform.localScale = Vector3.one * 0.42f;
            var coreMr = AddMesh(coreGo, quadMesh);

            var orb1Go = new GameObject("OrbitHalo1");
            orb1Go.transform.SetParent(crownGo.transform, false);
            orb1Go.transform.localScale = new Vector3(0.38f, 1f, 0.38f);
            var orb1Mr = AddMesh(orb1Go, ringMesh);

            var orb2Go = new GameObject("OrbitHalo2");
            orb2Go.transform.SetParent(crownGo.transform, false);
            orb2Go.transform.localScale = new Vector3(0.32f, 1f, 0.32f);
            var orb2Mr = AddMesh(orb2Go, ringMesh);

            // 4. 10 rising golden-emerald sparkle motes
            const int moteCount = 10;
            var motes = new Transform[moteCount];
            var moteMrs = new MeshRenderer[moteCount];
            var moteMpbs = new MaterialPropertyBlock[moteCount];
            var motePhases = new float[moteCount];
            var moteAngles = new float[moteCount];
            var moteRadii = new float[moteCount];
            for (int i = 0; i < moteCount; i++)
            {
                var mGo = new GameObject($"SparkMote_{i}");
                mGo.transform.SetParent(root.transform, false);
                motes[i] = mGo.transform;
                moteMrs[i] = AddMesh(mGo, (i % 3 == 0) ? starMesh : quadMesh);
                moteMpbs[i] = new MaterialPropertyBlock();
                motePhases[i] = i / (float)moteCount;
                moteAngles[i] = (i / (float)moteCount) * Mathf.PI * 2f;
                moteRadii[i] = 0.42f + 0.28f * ((i * 37) % 10) / 10f;
            }

            return new AuraInstance
            {
                UnitId = unitId,
                Root = root,
                Follow = targetTr,
                HeadHeight = headHeight,
                Seen = true,
                GroundHaloTr = gGo.transform,
                GroundHaloMr = gMr,
                HelixATr = hAGo.transform,
                HelixAMr = hAMr,
                HelixBTr = hBGo.transform,
                HelixBMr = hBMr,
                CrownRoot = crownGo.transform,
                StarTr = starGo.transform,
                StarMr = starMr,
                CoreGlowTr = coreGo.transform,
                CoreGlowMr = coreMr,
                OrbitRing1Tr = orb1Go.transform,
                OrbitRing1Mr = orb1Mr,
                OrbitRing2Tr = orb2Go.transform,
                OrbitRing2Mr = orb2Mr,
                Motes = motes,
                MoteRenderers = moteMrs,
                MoteMpbs = moteMpbs,
                MotePhases = motePhases,
                MoteAngles = moteAngles,
                MoteRadii = moteRadii,
            };
        }

        void UpdateAuraInstance(AuraInstance inst, Camera cam)
        {
            if (inst.Follow == null) return;
            inst.Root.transform.position = inst.Follow.position;

            float fadeIn = Mathf.Clamp01(inst.Elapsed / 0.28f);
            float pulse = 0.88f + 0.12f * Mathf.Sin(inst.Elapsed * 4.2f);
            float t = inst.Elapsed;

            // 1. Ground haste halo ring
            float ringBreath = 0.70f + 0.045f * Mathf.Sin(t * 3.1f);
            inst.GroundHaloTr.localScale = new Vector3(ringBreath, 1f, ringBreath);
            inst.GroundHaloTr.localRotation = Quaternion.Euler(0f, t * 52f, 0f);
            inst.GroundHaloMpb.SetTexture(MainTexId, trailTex);
            inst.GroundHaloMpb.SetColor(ColorId, EmeraldHdr);
            inst.GroundHaloMpb.SetColor(SecondaryColorId, GoldHdr);
            inst.GroundHaloMpb.SetFloat(RevealId, 1.2f);
            inst.GroundHaloMpb.SetFloat(RadialFadeId, 0f);
            inst.GroundHaloMpb.SetFloat(PhaseId, t);
            inst.GroundHaloMpb.SetFloat(AlphaId, fadeIn * 0.68f * pulse);
            inst.GroundHaloMpb.SetFloat(IgnoreFowId, 0f);
            inst.GroundHaloMr.SetPropertyBlock(inst.GroundHaloMpb);

            // 2. Twin helical calligraphic ink ribbons spiraling around the hero
            inst.HelixATr.localRotation = Quaternion.Euler(0f, t * 92f, 0f);
            inst.HelixATr.localPosition = new Vector3(0f, 0.14f + 0.06f * Mathf.Sin(t * 2.8f), 0f);
            inst.HelixAMpb.SetTexture(MainTexId, trailTex);
            inst.HelixAMpb.SetColor(ColorId, EmeraldHdr);
            inst.HelixAMpb.SetColor(SecondaryColorId, GoldHdr);
            inst.HelixAMpb.SetFloat(RevealId, 1.2f);
            inst.HelixAMpb.SetFloat(RadialFadeId, 0f);
            inst.HelixAMpb.SetFloat(PhaseId, t);
            inst.HelixAMpb.SetFloat(AlphaId, fadeIn * 0.56f * pulse);
            inst.HelixAMpb.SetFloat(IgnoreFowId, 0f);
            inst.HelixAMr.SetPropertyBlock(inst.HelixAMpb);

            inst.HelixBTr.localRotation = Quaternion.Euler(0f, -t * 68f + 120f, 0f);
            inst.HelixBTr.localPosition = new Vector3(0f, 0.24f + 0.06f * Mathf.Cos(t * 2.4f), 0f);
            inst.HelixBMpb.SetTexture(MainTexId, trailTex);
            inst.HelixBMpb.SetColor(ColorId, GoldHdr);
            inst.HelixBMpb.SetColor(SecondaryColorId, SoftMintHdr);
            inst.HelixBMpb.SetFloat(RevealId, 1.2f);
            inst.HelixBMpb.SetFloat(RadialFadeId, 0f);
            inst.HelixBMpb.SetFloat(PhaseId, t);
            inst.HelixBMpb.SetFloat(AlphaId, fadeIn * 0.42f * pulse);
            inst.HelixBMpb.SetFloat(IgnoreFowId, 0f);
            inst.HelixBMr.SetPropertyBlock(inst.HelixBMpb);

            // 3. Overhead Epiphany Star & twin tilted orbit halos
            float crownY = inst.HeadHeight + 0.42f + 0.065f * Mathf.Sin(t * 3.4f);
            inst.CrownRoot.localPosition = new Vector3(0f, crownY, 0f);

            float starScale = fadeIn * (0.92f + 0.14f * Mathf.Sin(t * 5.0f));
            inst.StarTr.localScale = Vector3.one * starScale;
            if (cam != null)
            {
                var toCam = Quaternion.LookRotation(inst.CrownRoot.position - cam.transform.position, Vector3.up);
                inst.StarTr.rotation = toCam * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.0f) * 14f);
                inst.CoreGlowTr.rotation = toCam;
            }
            inst.StarMpb.SetTexture(MainTexId, Texture2D.whiteTexture);
            inst.StarMpb.SetColor(ColorId, WarmWhiteGoldHdr);
            inst.StarMpb.SetColor(SecondaryColorId, EmeraldHdr);
            inst.StarMpb.SetFloat(RevealId, 1.2f);
            inst.StarMpb.SetFloat(RadialFadeId, 0f);
            inst.StarMpb.SetFloat(PhaseId, t);
            inst.StarMpb.SetFloat(AlphaId, fadeIn * 0.96f);
            inst.StarMpb.SetFloat(IgnoreFowId, 0f);
            inst.StarMr.SetPropertyBlock(inst.StarMpb);

            inst.CoreGlowMpb.SetTexture(MainTexId, particleTex);
            inst.CoreGlowMpb.SetColor(ColorId, EmeraldHdr);
            inst.CoreGlowMpb.SetColor(SecondaryColorId, GoldHdr);
            inst.CoreGlowMpb.SetFloat(RevealId, 1.2f);
            inst.CoreGlowMpb.SetFloat(RadialFadeId, 1.0f);
            inst.CoreGlowMpb.SetFloat(PhaseId, t);
            inst.CoreGlowMpb.SetFloat(AlphaId, fadeIn * 0.58f * pulse);
            inst.CoreGlowMpb.SetFloat(IgnoreFowId, 0f);
            inst.CoreGlowMr.SetPropertyBlock(inst.CoreGlowMpb);

            inst.OrbitRing1Tr.localRotation = Quaternion.Euler(24f, t * 115f, 14f);
            inst.OrbitRing1Mpb.SetTexture(MainTexId, trailTex);
            inst.OrbitRing1Mpb.SetColor(ColorId, GoldHdr);
            inst.OrbitRing1Mpb.SetColor(SecondaryColorId, EmeraldHdr);
            inst.OrbitRing1Mpb.SetFloat(RevealId, 1.2f);
            inst.OrbitRing1Mpb.SetFloat(RadialFadeId, 0f);
            inst.OrbitRing1Mpb.SetFloat(PhaseId, t);
            inst.OrbitRing1Mpb.SetFloat(AlphaId, fadeIn * 0.85f);
            inst.OrbitRing1Mpb.SetFloat(IgnoreFowId, 0f);
            inst.OrbitRing1Mr.SetPropertyBlock(inst.OrbitRing1Mpb);

            inst.OrbitRing2Tr.localRotation = Quaternion.Euler(-22f, -t * 95f + 60f, -18f);
            inst.OrbitRing2Mpb.SetTexture(MainTexId, trailTex);
            inst.OrbitRing2Mpb.SetColor(ColorId, EmeraldHdr);
            inst.OrbitRing2Mpb.SetColor(SecondaryColorId, WarmWhiteGoldHdr);
            inst.OrbitRing2Mpb.SetFloat(RevealId, 1.2f);
            inst.OrbitRing2Mpb.SetFloat(RadialFadeId, 0f);
            inst.OrbitRing2Mpb.SetFloat(PhaseId, t);
            inst.OrbitRing2Mpb.SetFloat(AlphaId, fadeIn * 0.72f);
            inst.OrbitRing2Mpb.SetFloat(IgnoreFowId, 0f);
            inst.OrbitRing2Mr.SetPropertyBlock(inst.OrbitRing2Mpb);

            // 4. Rising sparkle motes
            for (int i = 0; i < inst.Motes.Length; i++)
            {
                float cycle = Frac(inst.MotePhases[i] + t * 0.42f);
                float ang = inst.MoteAngles[i] + t * (1.25f + (i % 3) * 0.35f);
                float rad = inst.MoteRadii[i] * (1.0f - cycle * 0.25f);
                float y = 0.12f + cycle * (inst.HeadHeight + 0.35f);
                var mTr = inst.Motes[i];
                mTr.localPosition = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                float lifeAlpha = Mathf.Sin(cycle * Mathf.PI);
                float sc = ((i % 3 == 0) ? 0.16f : 0.095f) * lifeAlpha * fadeIn;
                mTr.localScale = Vector3.one * Mathf.Max(0.001f, sc);
                if (cam != null)
                    mTr.rotation = Quaternion.LookRotation(mTr.position - cam.transform.position, Vector3.up);

                var mm = inst.MoteMpbs[i];
                mm.SetTexture(MainTexId, particleTex);
                mm.SetColor(ColorId, (i % 2 == 0) ? GoldHdr : EmeraldHdr);
                mm.SetColor(SecondaryColorId, WarmWhiteGoldHdr);
                mm.SetFloat(RevealId, 1.2f);
                mm.SetFloat(RadialFadeId, (i % 3 == 0) ? 0f : 0.9f);
                mm.SetFloat(PhaseId, t);
                mm.SetFloat(AlphaId, fadeIn * lifeAlpha * 0.95f);
                mm.SetFloat(IgnoreFowId, 0f);
                inst.MoteRenderers[i].SetPropertyBlock(mm);
            }
        }

        // =====================================================================
        // PROCEDURAL MESH BUILDERS
        // =====================================================================

        MeshRenderer AddMesh(GameObject go, Mesh mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sketchMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "RohanInspQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Sharp 4-point anime/manga "spark of genius" diamond star with slender tips and luminous center.</summary>
        static Mesh BuildFourPointStarMesh(float outerR, float innerR)
        {
            var m = new Mesh { name = "RohanInspStar" };
            var verts = new Vector3[9];
            var uvs = new Vector2[9];
            var cols = new Color[9];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            cols[0] = Color.white;

            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 0.25f);
                bool tip = (i % 2 == 0);
                // Slightly taller vertical spike for classic manga sparkle elegance
                float rx = tip ? outerR * (i % 4 == 0 ? 0.85f : 1.0f) : innerR;
                float ry = tip ? outerR * (i % 4 == 2 ? 1.22f : 1.0f) : innerR;
                float x = Mathf.Cos(a) * rx;
                float y = Mathf.Sin(a) * ry;
                verts[i + 1] = new Vector3(x, y, 0f);
                uvs[i + 1] = new Vector2(0.5f + x / (outerR * 2.5f), 0.5f + y / (outerR * 2.5f));
                cols[i + 1] = tip ? new Color(1f, 1f, 1f, 0.92f) : new Color(1f, 1f, 1f, 0.98f);
            }

            var tris = new int[24];
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = next + 1;
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildFlatRingMesh(int segments, float innerR, float outerR)
        {
            var m = new Mesh { name = "RohanInspRing" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                // Gentle calligraphy thickness modulation around the ring
                float stroke = 0.72f + 0.28f * Mathf.Sin(a * 2f);
                float rIn = Mathf.Lerp(outerR, innerR, stroke);

                verts[i * 2 + 0] = new Vector3(c * rIn, 0f, s * rIn);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2 + 0] = new Vector2(0.08f, u);
                uvs[i * 2 + 1] = new Vector2(0.92f, u);
                cols[i * 2 + 0] = new Color(1f, 1f, 1f, 0.95f);
                cols[i * 2 + 1] = new Color(1f, 1f, 1f, 0.95f);

                if (i < segments)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildHelixRibbonMesh(int segments, float radius, float height, float turns, float width, float phaseOffset)
        {
            var m = new Mesh { name = "RohanInspHelix" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float v = i / (float)segments;
                float a = v * turns * Mathf.PI * 2f + phaseOffset;
                float r = radius * (1.0f - v * 0.24f);
                float y = v * height;
                float taper = Mathf.Sin(v * Mathf.PI);
                float hw = width * 0.5f * (0.25f + 0.75f * taper);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);

                verts[i * 2 + 0] = new Vector3(c * r, y - hw, s * r);
                verts[i * 2 + 1] = new Vector3(c * r, y + hw, s * r);
                uvs[i * 2 + 0] = new Vector2(0.10f, v);
                uvs[i * 2 + 1] = new Vector2(0.90f, v);
                var col = new Color(1f, 1f, 1f, taper);
                cols[i * 2 + 0] = col;
                cols[i * 2 + 1] = col;

                if (i < segments)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildAirStrokeRibbonMesh(int segments, float radius, float sweepDeg, float width)
        {
            var m = new Mesh { name = "RohanInspAirStroke" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[segments * 6];
            float halfRad = sweepDeg * 0.5f * Mathf.Deg2Rad;

            for (int i = 0; i <= segments; i++)
            {
                float v = i / (float)segments;
                float a = Mathf.Lerp(-halfRad, halfRad, v);
                float taper = Mathf.Sin(v * Mathf.PI);
                float hw = width * 0.5f * (0.18f + 0.82f * taper);
                float x = Mathf.Sin(a) * radius;
                float z = Mathf.Cos(a) * radius;
                float y = (v - 0.5f) * 0.42f;

                verts[i * 2 + 0] = new Vector3(x, y - hw, z);
                verts[i * 2 + 1] = new Vector3(x, y + hw, z);
                uvs[i * 2 + 0] = new Vector2(0.08f, v);
                uvs[i * 2 + 1] = new Vector2(0.92f, v);
                var col = new Color(1f, 1f, 1f, taper);
                cols[i * 2 + 0] = col;
                cols[i * 2 + 1] = col;

                if (i < segments)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildCometRibbonMesh(int segments, float length, float width)
        {
            var m = new Mesh { name = "RohanInspComet" };
            int vCount = (segments + 1) * 4;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[segments * 12];

            for (int i = 0; i <= segments; i++)
            {
                float v = i / (float)segments;
                float z = -v * length;
                float taper = (1f - v) * (0.25f + 0.75f * Mathf.Sin(Mathf.Clamp01(v * 2.5f) * Mathf.PI * 0.5f));
                float hw = width * 0.5f * taper;
                var col = new Color(1f, 1f, 1f, 1f - v);
                int b = i * 4;
                // Horizontal ribbon
                verts[b + 0] = new Vector3(-hw, 0f, z);
                verts[b + 1] = new Vector3(hw, 0f, z);
                uvs[b + 0] = new Vector2(0.10f, 1f - v);
                uvs[b + 1] = new Vector2(0.90f, 1f - v);
                cols[b + 0] = col;
                cols[b + 1] = col;
                // Vertical crossed ribbon
                verts[b + 2] = new Vector3(0f, -hw, z);
                verts[b + 3] = new Vector3(0f, hw, z);
                uvs[b + 2] = new Vector2(0.10f, 1f - v);
                uvs[b + 3] = new Vector2(0.90f, 1f - v);
                cols[b + 2] = col;
                cols[b + 3] = col;

                if (i < segments)
                {
                    int n = (i + 1) * 4;
                    int t = i * 12;
                    tris[t + 0] = b; tris[t + 1] = n; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = n; tris[t + 5] = n + 1;
                    tris[t + 6] = b + 2; tris[t + 7] = n + 2; tris[t + 8] = b + 3;
                    tris[t + 9] = b + 3; tris[t + 10] = n + 2; tris[t + 11] = n + 3;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
