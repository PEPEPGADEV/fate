using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan T («Behold my beautiful art!») bespoke 3D VFX controller:
    ///   - Held glowing manga manuscript page anchored to Rohan's raised left hand (<c>Hand Left Ref</c>)
    ///     displaying the Heaven's Door artwork (<c>4rhn01_eff_2d_hdr01</c>) over <c>t_4rhn01_page2</c>
    ///     with soft breathing flutter, gentle halo, and delicate golden-emerald sparkle motes around Rohan.
    ///   - Per-enemy gaze build-up indicator around each staring enemy hero's head (0..100% over 1.0 s).
    ///   (The 150-degree / 700-unit ground sector is projected via <see cref="UnitViews.PushGroundConeDecal"/>.)
    /// </summary>
    internal sealed class RohanArtVfx : IDisposable
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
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
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int IgnoreFowId = Shader.PropertyToID("_IgnoreFow");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int RadialFadeId = Shader.PropertyToID("_RadialFade");

        static readonly Color EmeraldHdr = new Color(0.36f, 1.75f, 1.05f, 1f);
        static readonly Color GoldHdr = new Color(1.95f, 1.62f, 0.46f, 1f);
        static readonly Color SoftCreamGoldHdr = new Color(1.85f, 1.72f, 0.96f, 1f);

        const int RohanMoteCount = 10;

        readonly Transform parent;
        readonly Material pageMat;
        readonly Material sketchMat;
        readonly Texture2D pageTex;
        readonly Texture2D artOverlayTex;
        readonly Texture2D particleTex;
        readonly Texture2D auraTex;
        readonly Mesh quadMesh;
        readonly Mesh ringMesh;

        GameObject artRoot;
        Transform sheetPivot;
        Mesh sheetMesh;
        MeshRenderer sheetMr;
        readonly MaterialPropertyBlock sheetMpb = new MaterialPropertyBlock();

        Transform sheetHaloTr;
        MeshRenderer sheetHaloMr;
        readonly MaterialPropertyBlock sheetHaloMpb = new MaterialPropertyBlock();

        Transform artPrintTr;
        MeshRenderer artPrintMr;
        readonly MaterialPropertyBlock artPrintMpb = new MaterialPropertyBlock();

        Transform bodyAuraTr;
        MeshRenderer bodyAuraMr;
        readonly MaterialPropertyBlock bodyAuraMpb = new MaterialPropertyBlock();

        Transform[] rohanMotes;
        MeshRenderer[] rohanMoteMrs;
        MaterialPropertyBlock[] rohanMoteMpbs;
        float[] rohanMotePhases;

        Transform cachedHandRoot;
        Transform cachedLeftHand;

        sealed class GazeIndicator
        {
            public int UnitId;
            public GameObject Root;
            public Transform RingTr;
            public MeshRenderer RingMr;
            public MaterialPropertyBlock RingMpb = new MaterialPropertyBlock();
            public Transform GlowTr;
            public MeshRenderer GlowMr;
            public MaterialPropertyBlock GlowMpb = new MaterialPropertyBlock();
            public Transform[] Sparks;
            public MeshRenderer[] SparkMrs;
            public MaterialPropertyBlock[] SparkMpbs;
            public bool Seen;
        }

        readonly Dictionary<int, GazeIndicator> gazeIndicators = new Dictionary<int, GazeIndicator>(6);
        readonly List<int> dropIds = new List<int>(6);

        float clock;
        float activeBlend;

        public RohanArtVfx(Transform parent, Texture2D pageTex, Texture2D artOverlayTex, Texture2D auraTex, Texture2D particleTex)
        {
            this.parent = parent;
            this.pageTex = pageTex != null ? pageTex : Texture2D.whiteTexture;
            this.artOverlayTex = artOverlayTex != null ? artOverlayTex : Texture2D.whiteTexture;
            this.auraTex = auraTex != null ? auraTex : Texture2D.whiteTexture;
            this.particleTex = particleTex != null ? particleTex : Texture2D.whiteTexture;

            var pageRef = Resources.Load<Material>("Vfx/RohanMangaPageRef");
            var pageSh = pageRef != null ? pageRef.shader : Shader.Find("Fbt/RohanMangaPage");
            pageMat = pageSh != null
                ? new Material(pageSh) { name = "RohanArtSheetRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };

            var sketchRef = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            var sketchSh = sketchRef != null ? sketchRef.shader : Shader.Find("Fbt/RohanSketchAura");
            sketchMat = sketchSh != null
                ? new Material(sketchSh) { name = "RohanArtAuraRuntime", hideFlags = HideFlags.DontSave }
                : new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };

            quadMesh = BuildQuad();
            ringMesh = BuildRingMesh(32, 0.78f, 1.0f);
        }

        public void Dispose()
        {
            Clear();
            DestroyObj(pageMat);
            DestroyObj(sketchMat);
            DestroyObj(quadMesh);
            DestroyObj(ringMesh);
        }

        public void Clear()
        {
            if (artRoot != null) { DestroyObj(artRoot); artRoot = null; }
            if (sheetMesh != null) { DestroyObj(sheetMesh); sheetMesh = null; }
            sheetPivot = null;
            sheetMr = null;
            sheetHaloTr = null;
            sheetHaloMr = null;
            artPrintTr = null;
            artPrintMr = null;
            bodyAuraTr = null;
            bodyAuraMr = null;
            rohanMotes = null;
            rohanMoteMrs = null;
            rohanMoteMpbs = null;
            rohanMotePhases = null;
            cachedHandRoot = null;
            cachedLeftHand = null;
            activeBlend = 0f;

            foreach (var kv in gazeIndicators)
                if (kv.Value.Root != null) DestroyObj(kv.Value.Root);
            gazeIndicators.Clear();
        }

        public void SyncRohanArt(Transform rohanRoot, Vector3 rohanFwd, bool casting, bool showingArt,
            bool hidden, float dt, Camera cam)
        {
            clock += dt;

            bool wantSheet = !hidden && rohanRoot != null && (casting || showingArt);
            activeBlend = wantSheet
                ? Mathf.MoveTowards(activeBlend, 1f, casting ? dt * 4.5f : dt * 7.5f)
                : Mathf.MoveTowards(activeBlend, 0f, dt * 8.5f);

            if (activeBlend <= 0.002f)
            {
                if (artRoot != null && artRoot.activeSelf) artRoot.SetActive(false);
                return;
            }

            if (rohanRoot == null) return;

            Vector3 fwd = new Vector3(rohanFwd.x, 0f, rohanFwd.z);
            if (fwd.sqrMagnitude < 1e-4f) fwd = rohanRoot.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            EnsureArtObjects();

            // Held manuscript sheet tucked cleanly into Rohan's raised left fingers + soft radiant body glow!
            bool showSheet = activeBlend > 0.002f && !hidden;
            if (artRoot.activeSelf != showSheet) artRoot.SetActive(showSheet);
            if (showSheet)
            {
                Transform hand = ResolveLeftHand(rohanRoot);
                Vector3 handPos = hand != null
                    ? hand.position
                    : rohanRoot.position + Vector3.up * 1.48f + fwd * 0.40f;
                // Offset downward so Rohan's raised left fingers visibly grip the sheet instead of sitting below it.
                Vector3 sheetPos = handPos + fwd * 0.08f - Vector3.up * 0.10f;

                float popScale = Mathf.Lerp(0.45f, 1.0f, 1f - Mathf.Pow(1f - activeBlend, 2.4f));
                float swayYaw = Mathf.Sin(clock * 3.1f) * 3.0f;
                float tiltPitch = -10f + Mathf.Cos(clock * 2.4f) * 1.6f;

                Quaternion sheetRot = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(tiltPitch, swayYaw, 0f);
                sheetPivot.position = sheetPos;
                sheetPivot.rotation = sheetRot;
                sheetPivot.localScale = Vector3.one * popScale;

                DeformHeldSheetMesh(sheetMesh, 0.36f, 0.48f, clock);

                sheetMpb.SetTexture(MainTexId, pageTex);
                sheetMpb.SetVector(UvRectId, new Vector4(0.02f, 0.02f, 0.96f, 0.96f));
                sheetMpb.SetColor(PaperTintId, new Color(1.00f, 0.98f, 0.92f, 1f));
                sheetMpb.SetColor(BackTintId, new Color(0.92f, 0.90f, 0.84f, 1f));
                sheetMpb.SetFloat(SpineAOId, 0.08f);
                sheetMpb.SetFloat(BorderInkId, 0.026f);
                sheetMpb.SetFloat(PageMarginId, 0.04f);
                sheetMpb.SetFloat(CornerRoundId, 0f);
                sheetMpb.SetVector(TearMaskId, Vector4.zero);
                sheetMpb.SetColor(GlowColorId, EmeraldHdr);
                sheetMpb.SetColor(GoldGlowId, GoldHdr);
                sheetMpb.SetFloat(WriteProgressId, 0.5f + 0.5f * Mathf.Sin(clock * 2.2f));
                sheetMpb.SetFloat(GlowStrengthId, showingArt ? 0.52f : 0.30f);
                sheetMpb.SetFloat(PhaseId, clock);
                sheetMpb.SetFloat(AlphaId, activeBlend);
                sheetMpb.SetFloat(IgnoreFowId, 0f);
                sheetMr.SetPropertyBlock(sheetMpb);

                // Crisp Heaven's Door drawing on the front face of the held manuscript
                float artPulse = 0.88f + 0.12f * Mathf.Sin(clock * 5.0f);
                artPrintTr.localPosition = new Vector3(0f, 0.01f, -0.022f);
                artPrintTr.localRotation = Quaternion.identity;
                artPrintTr.localScale = new Vector3(0.30f, 0.30f, 1f);
                artPrintMpb.SetTexture(MainTexId, artOverlayTex);
                artPrintMpb.SetColor(ColorId, EmeraldHdr * 0.78f);
                artPrintMpb.SetColor(SecondaryColorId, GoldHdr * 0.82f);
                artPrintMpb.SetFloat(RevealId, 1.2f);
                artPrintMpb.SetFloat(RadialFadeId, 0f);
                artPrintMpb.SetFloat(PhaseId, clock);
                artPrintMpb.SetFloat(AlphaId, activeBlend * (showingArt ? 0.72f : 0.45f) * artPulse);
                artPrintMpb.SetFloat(IgnoreFowId, 0f);
                artPrintMr.SetPropertyBlock(artPrintMpb);

                // Gentle halo behind the held manuscript (restrained so it doesn't wash out the drawing)
                sheetHaloTr.position = sheetPos - fwd * 0.03f;
                if (cam != null)
                    sheetHaloTr.rotation = Quaternion.LookRotation(sheetHaloTr.position - cam.transform.position, Vector3.up);
                float haloScale = (0.76f + 0.08f * Mathf.Sin(clock * 4.4f)) * popScale;
                sheetHaloTr.localScale = new Vector3(haloScale, haloScale, 1f);
                sheetHaloMpb.SetTexture(MainTexId, particleTex);
                sheetHaloMpb.SetColor(ColorId, SoftCreamGoldHdr * 0.72f);
                sheetHaloMpb.SetColor(SecondaryColorId, EmeraldHdr * 0.65f);
                sheetHaloMpb.SetFloat(RevealId, 1.2f);
                sheetHaloMpb.SetFloat(RadialFadeId, 1.0f);
                sheetHaloMpb.SetFloat(PhaseId, clock);
                sheetHaloMpb.SetFloat(AlphaId, activeBlend * (showingArt ? 0.20f : 0.12f) * artPulse);
                sheetHaloMpb.SetFloat(IgnoreFowId, 0f);
                sheetHaloMr.SetPropertyBlock(sheetHaloMpb);

                // Soft emerald-gold halo pushed behind Rohan along the camera ray so the model stays crisp and opaque in front.
                Vector3 bodyCenter = rohanRoot.position + Vector3.up * 1.08f;
                if (cam != null)
                {
                    Vector3 awayFromCam = bodyCenter - cam.transform.position;
                    if (awayFromCam.sqrMagnitude > 1e-4f)
                    {
                        awayFromCam.Normalize();
                        bodyAuraTr.position = bodyCenter + awayFromCam * 0.58f;
                        bodyAuraTr.rotation = Quaternion.LookRotation(awayFromCam, Vector3.up);
                    }
                    else
                    {
                        bodyAuraTr.position = bodyCenter;
                    }
                }
                else
                {
                    bodyAuraTr.position = bodyCenter;
                }
                float bodyScale = 1.72f + 0.12f * Mathf.Sin(clock * 3.4f);
                bodyAuraTr.localScale = new Vector3(bodyScale, bodyScale * 1.18f, 1f);
                bodyAuraMpb.SetTexture(MainTexId, auraTex);
                bodyAuraMpb.SetColor(ColorId, EmeraldHdr * 0.58f);
                bodyAuraMpb.SetColor(SecondaryColorId, SoftCreamGoldHdr * 0.62f);
                bodyAuraMpb.SetFloat(RevealId, 1.2f);
                bodyAuraMpb.SetFloat(RadialFadeId, 1.0f);
                bodyAuraMpb.SetFloat(PhaseId, clock);
                bodyAuraMpb.SetFloat(AlphaId, activeBlend * 0.26f * artPulse);
                bodyAuraMpb.SetFloat(IgnoreFowId, 0f);
                bodyAuraMr.SetPropertyBlock(bodyAuraMpb);

                // Delicate rising golden-emerald motes around Rohan
                for (int i = 0; i < rohanMotes.Length; i++)
                {
                    float t = (clock * 0.52f + rohanMotePhases[i]) % 1f;
                    float ang = rohanMotePhases[i] * Mathf.PI * 2f + clock * 1.05f;
                    float rad = 0.42f + 0.24f * Mathf.Sin(rohanMotePhases[i] * 13.7f + t * 3.2f);
                    float y = 0.28f + t * 1.80f;
                    Vector3 mp = rohanRoot.position + new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    rohanMotes[i].position = mp;
                    if (cam != null)
                        rohanMotes[i].rotation = Quaternion.LookRotation(mp - cam.transform.position, Vector3.up);
                    float life = Mathf.Sin(t * Mathf.PI);
                    float sc = (0.055f + 0.038f * life) * activeBlend;
                    rohanMotes[i].localScale = new Vector3(sc, sc, 1f);
                    rohanMoteMpbs[i].SetTexture(MainTexId, particleTex);
                    rohanMoteMpbs[i].SetColor(ColorId, (i & 1) == 0 ? GoldHdr : EmeraldHdr);
                    rohanMoteMpbs[i].SetColor(SecondaryColorId, SoftCreamGoldHdr);
                    rohanMoteMpbs[i].SetFloat(RevealId, 1.2f);
                    rohanMoteMpbs[i].SetFloat(RadialFadeId, 1.0f);
                    rohanMoteMpbs[i].SetFloat(PhaseId, clock);
                    rohanMoteMpbs[i].SetFloat(AlphaId, activeBlend * life * 0.52f);
                    rohanMoteMpbs[i].SetFloat(IgnoreFowId, 0f);
                    rohanMoteMrs[i].SetPropertyBlock(rohanMoteMpbs[i]);
                }
            }
        }

        public void BeginGazeSync()
        {
            foreach (var kv in gazeIndicators)
                kv.Value.Seen = false;
        }

        public void SyncGazeTarget(int unitId, Transform targetTr, float headHeightMeters,
            float progress01, bool isLooking, bool hidden, Camera cam)
        {
            if (hidden || targetTr == null || progress01 <= 0.01f) return;

            if (!gazeIndicators.TryGetValue(unitId, out var ind))
            {
                ind = CreateGazeIndicator(unitId);
                gazeIndicators[unitId] = ind;
            }
            ind.Seen = true;
            if (!ind.Root.activeSelf) ind.Root.SetActive(true);

            Vector3 headPos = targetTr.position + Vector3.up * Mathf.Max(1.1f, headHeightMeters - 0.08f);
            ind.Root.transform.position = headPos;

            float p = Mathf.Clamp01(progress01);
            float dim = isLooking ? 1.0f : 0.42f;
            float urgency = p > 0.72f ? 1.0f + 0.35f * Mathf.Sin(clock * 26f) : 1.0f;

            // Contracting emerald-gold manga gaze halo around enemy's head
            float ringRad = Mathf.Lerp(0.68f, 0.30f, p);
            ind.RingTr.localPosition = Vector3.zero;
            ind.RingTr.localScale = new Vector3(ringRad, ringRad, ringRad);
            ind.RingTr.localRotation = Quaternion.Euler(0f, clock * Mathf.Lerp(70f, 240f, p), 0f);
            ind.RingMpb.SetTexture(MainTexId, Texture2D.whiteTexture);
            ind.RingMpb.SetColor(ColorId, Color.Lerp(EmeraldHdr, GoldHdr, p));
            ind.RingMpb.SetColor(SecondaryColorId, GoldHdr);
            ind.RingMpb.SetFloat(RevealId, 1.2f);
            ind.RingMpb.SetFloat(RadialFadeId, 0f);
            ind.RingMpb.SetFloat(PhaseId, clock);
            ind.RingMpb.SetFloat(AlphaId, Mathf.Lerp(0.28f, 0.92f, p) * dim * urgency);
            ind.RingMpb.SetFloat(IgnoreFowId, 0f);
            ind.RingMr.SetPropertyBlock(ind.RingMpb);

            // Center flash glow tightening on face
            float glowScale = Mathf.Lerp(0.22f, 0.62f, p);
            ind.GlowTr.localPosition = Vector3.zero;
            if (cam != null)
                ind.GlowTr.rotation = Quaternion.LookRotation(ind.GlowTr.position - cam.transform.position, Vector3.up);
            ind.GlowTr.localScale = new Vector3(glowScale, glowScale, 1f);
            ind.GlowMpb.SetTexture(MainTexId, particleTex);
            ind.GlowMpb.SetColor(ColorId, EmeraldHdr);
            ind.GlowMpb.SetColor(SecondaryColorId, GoldHdr);
            ind.GlowMpb.SetFloat(RevealId, 1.2f);
            ind.GlowMpb.SetFloat(RadialFadeId, 1.0f);
            ind.GlowMpb.SetFloat(PhaseId, clock);
            ind.GlowMpb.SetFloat(AlphaId, Mathf.Lerp(0.18f, 0.72f, p) * dim * urgency);
            ind.GlowMpb.SetFloat(IgnoreFowId, 0f);
            ind.GlowMr.SetPropertyBlock(ind.GlowMpb);

            // 4 orbiting ink sparkles closing in as gaze timer approaches 1.0 s
            for (int i = 0; i < ind.Sparks.Length; i++)
            {
                float ang = clock * Mathf.Lerp(2.5f, 8.5f, p) + i * (Mathf.PI * 0.5f);
                float r = Mathf.Lerp(0.56f, 0.22f, p);
                float yOff = Mathf.Sin(clock * 6f + i * 1.7f) * 0.08f;
                Vector3 sp = headPos + new Vector3(Mathf.Cos(ang) * r, yOff, Mathf.Sin(ang) * r);
                ind.Sparks[i].position = sp;
                if (cam != null)
                    ind.Sparks[i].rotation = Quaternion.LookRotation(sp - cam.transform.position, Vector3.up);
                float sc = Mathf.Lerp(0.08f, 0.16f, p);
                ind.Sparks[i].localScale = new Vector3(sc, sc, 1f);
                ind.SparkMpbs[i].SetTexture(MainTexId, particleTex);
                ind.SparkMpbs[i].SetColor(ColorId, (i & 1) == 0 ? GoldHdr : EmeraldHdr);
                ind.SparkMpbs[i].SetColor(SecondaryColorId, SoftCreamGoldHdr);
                ind.SparkMpbs[i].SetFloat(RevealId, 1.2f);
                ind.SparkMpbs[i].SetFloat(RadialFadeId, 1.0f);
                ind.SparkMpbs[i].SetFloat(PhaseId, clock);
                ind.SparkMpbs[i].SetFloat(AlphaId, Mathf.Lerp(0.35f, 0.95f, p) * dim);
                ind.SparkMpbs[i].SetFloat(IgnoreFowId, 0f);
                ind.SparkMrs[i].SetPropertyBlock(ind.SparkMpbs[i]);
            }
        }

        public void EndGazeSync()
        {
            dropIds.Clear();
            foreach (var kv in gazeIndicators)
                if (!kv.Value.Seen) dropIds.Add(kv.Key);
            for (int i = 0; i < dropIds.Count; i++)
            {
                int id = dropIds[i];
                if (gazeIndicators.TryGetValue(id, out var ind) && ind.Root != null)
                    DestroyObj(ind.Root);
                gazeIndicators.Remove(id);
            }
        }

        void EnsureArtObjects()
        {
            if (artRoot == null)
            {
                artRoot = new GameObject("RohanBeautifulArtRoot");
                artRoot.transform.SetParent(parent, false);

                var pivotGo = new GameObject("HeldSheetPivot");
                pivotGo.transform.SetParent(artRoot.transform, false);
                sheetPivot = pivotGo.transform;

                var sheetGo = new GameObject("MangaSheet");
                sheetGo.transform.SetParent(sheetPivot, false);
                sheetMesh = BuildSheetMesh(10, 8);
                sheetGo.AddComponent<MeshFilter>().sharedMesh = sheetMesh;
                sheetMr = sheetGo.AddComponent<MeshRenderer>();
                sheetMr.sharedMaterial = pageMat;
                sheetMr.shadowCastingMode = ShadowCastingMode.Off;
                sheetMr.receiveShadows = false;

                var printGo = new GameObject("HeavensDoorArtPrint");
                printGo.transform.SetParent(sheetPivot, false);
                artPrintTr = printGo.transform;
                printGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                artPrintMr = printGo.AddComponent<MeshRenderer>();
                artPrintMr.sharedMaterial = sketchMat;
                artPrintMr.shadowCastingMode = ShadowCastingMode.Off;

                var haloGo = new GameObject("SheetRadiantHalo");
                haloGo.transform.SetParent(artRoot.transform, false);
                sheetHaloTr = haloGo.transform;
                haloGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                sheetHaloMr = haloGo.AddComponent<MeshRenderer>();
                sheetHaloMr.sharedMaterial = sketchMat;
                sheetHaloMr.shadowCastingMode = ShadowCastingMode.Off;

                var bodyGo = new GameObject("RohanSoftBodyGlow");
                bodyGo.transform.SetParent(artRoot.transform, false);
                bodyAuraTr = bodyGo.transform;
                bodyGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                bodyAuraMr = bodyGo.AddComponent<MeshRenderer>();
                bodyAuraMr.sharedMaterial = sketchMat;
                bodyAuraMr.shadowCastingMode = ShadowCastingMode.Off;

                rohanMotes = new Transform[RohanMoteCount];
                rohanMoteMrs = new MeshRenderer[RohanMoteCount];
                rohanMoteMpbs = new MaterialPropertyBlock[RohanMoteCount];
                rohanMotePhases = new float[RohanMoteCount];
                for (int i = 0; i < RohanMoteCount; i++)
                {
                    var mGo = new GameObject($"ArtMote_{i}");
                    mGo.transform.SetParent(artRoot.transform, false);
                    mGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                    var mr = mGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = sketchMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    rohanMotes[i] = mGo.transform;
                    rohanMoteMrs[i] = mr;
                    rohanMoteMpbs[i] = new MaterialPropertyBlock();
                    rohanMotePhases[i] = (float)i / RohanMoteCount;
                }
            }
        }

        GazeIndicator CreateGazeIndicator(int unitId)
        {
            var root = new GameObject($"RohanGazeIndicator_{unitId}");
            root.transform.SetParent(parent, false);

            var ringGo = new GameObject("GazeRing");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var ringMr = ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = sketchMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;

            var glowGo = new GameObject("GazeGlow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var glowMr = glowGo.AddComponent<MeshRenderer>();
            glowMr.sharedMaterial = sketchMat;
            glowMr.shadowCastingMode = ShadowCastingMode.Off;

            var sparks = new Transform[4];
            var sparkMrs = new MeshRenderer[4];
            var sparkMpbs = new MaterialPropertyBlock[4];
            for (int i = 0; i < 4; i++)
            {
                var spGo = new GameObject($"GazeSpark_{i}");
                spGo.transform.SetParent(root.transform, false);
                spGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                var mr = spGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sketchMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                sparks[i] = spGo.transform;
                sparkMrs[i] = mr;
                sparkMpbs[i] = new MaterialPropertyBlock();
            }

            return new GazeIndicator
            {
                UnitId = unitId,
                Root = root,
                RingTr = ringGo.transform,
                RingMr = ringMr,
                GlowTr = glowGo.transform,
                GlowMr = glowMr,
                Sparks = sparks,
                SparkMrs = sparkMrs,
                SparkMpbs = sparkMpbs,
            };
        }

        Transform ResolveLeftHand(Transform rohanRoot)
        {
            if (rohanRoot == null) return null;
            if (cachedHandRoot == rohanRoot && cachedLeftHand != null) return cachedLeftHand;
            cachedHandRoot = rohanRoot;
            cachedLeftHand = null;
            var all = rohanRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name.Equals("Hand Left Ref", StringComparison.OrdinalIgnoreCase)
                    || all[i].name.Equals("l hand", StringComparison.OrdinalIgnoreCase)
                    || all[i].name.Equals("LeftHand", StringComparison.OrdinalIgnoreCase))
                {
                    cachedLeftHand = all[i];
                    return cachedLeftHand;
                }
            }
            return null;
        }

        static Mesh BuildSheetMesh(int segX, int segY)
        {
            int cols = segX + 1;
            int rows = segY + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[segX * segY * 6];
            for (int y = 0; y <= segY; y++)
            {
                float v = (float)y / segY;
                for (int x = 0; x <= segX; x++)
                {
                    float u = (float)x / segX;
                    int idx = y * cols + x;
                    verts[idx] = new Vector3(u - 0.5f, v - 0.5f, 0f);
                    uvs[idx] = new Vector2(u, v);
                }
            }
            int t = 0;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * cols + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }
            var m = new Mesh { name = "RohanArtSheetMesh" };
            m.MarkDynamic();
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        static void DeformHeldSheetMesh(Mesh mesh, float width, float height, float phase)
        {
            var verts = mesh.vertices;
            var uvs = mesh.uv;
            for (int i = 0; i < verts.Length; i++)
            {
                float u = uvs[i].x;
                float v = uvs[i].y;
                float x = (u - 0.5f) * width;
                float y = (v - 0.5f) * height;
                // Gentle natural manuscript paper bow + soft breathing edge flutter (bottom held steady by hand!)
                float freeFactor = Mathf.SmoothStep(0.05f, 1.0f, v);
                float bow = -Mathf.Sin(u * Mathf.PI) * 0.022f;
                float flutter = Mathf.Sin(phase * 5.2f + u * 4.2f + v * 2.6f) * 0.011f * freeFactor;
                verts[i] = new Vector3(x, y, bow + flutter);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh
            {
                name = "RohanArtQuad",
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRingMesh(int segs, float innerR, float outerR)
        {
            int count = (segs + 1) * 2;
            var verts = new Vector3[count];
            var uvs = new Vector2[count];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float f = (float)i / segs;
                float a = f * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(0.25f + f * 0.5f, 0.25f);
                uvs[i * 2 + 1] = new Vector2(0.25f + f * 0.5f, 0.75f);
            }
            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
            }
            var m = new Mesh { name = "RohanGazeRingMesh" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
