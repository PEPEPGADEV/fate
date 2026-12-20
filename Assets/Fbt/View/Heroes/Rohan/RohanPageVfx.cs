using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan &amp; Heaven's Door 3D manga-page VFX controller (standalone, Hero-isolated):
    ///   1) SpawnFaceBookOpen: victim's face/head peels open sideways into a fanned 3D stack of curved
    ///      manga pages with a layered paper-edge spine, glowing Heaven's Door sketch flash &amp; ink motes.
    ///   2) SpawnPageRip: 3-phase physical page tear from a victim's opened face-book into Rohan's hand
    ///      (tension + glowing jagged perforation seam -> snap rip leaving a jagged stub + 3D paper shreds
    ///      &amp; ink splatter -> curved torn page fluttering into Rohan's grip with optional skill stamp).
    ///   3) SpawnOverheadPage: waving 3D torn manga rule page hovering above a target's head with
    ///      emerald-gold calligraphy write-in glow, soft Stand halo, and orbiting paper scraps.
    /// </summary>
    public sealed class RohanPageVfx : IDisposable
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int OverlayTexId = Shader.PropertyToID("_OverlayTex");
        static readonly int OverlayStrengthId = Shader.PropertyToID("_OverlayStrength");
        static readonly int OverlayRectId = Shader.PropertyToID("_OverlayRect");
        static readonly int PaperTintId = Shader.PropertyToID("_PaperTint");
        static readonly int BackTintId = Shader.PropertyToID("_BackTint");
        static readonly int SpineAOId = Shader.PropertyToID("_SpineAO");
        static readonly int BorderInkId = Shader.PropertyToID("_BorderInk");
        static readonly int PageMarginId = Shader.PropertyToID("_PageMargin");
        static readonly int CornerRoundId = Shader.PropertyToID("_CornerRound");
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int TearMaskId = Shader.PropertyToID("_TearMask");
        static readonly int TearAmpId = Shader.PropertyToID("_TearAmp");
        static readonly int TearSeedId = Shader.PropertyToID("_TearSeed");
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

        readonly Transform parent;
        readonly Material pageMat;
        readonly Material sketchMat;
        readonly Texture2D pageTex1;
        readonly Texture2D pageTex2;
        readonly Texture2D hdrSketchTex;
        readonly Texture2D trailTex;
        readonly Texture2D particleTex;

        readonly List<FaceBookInstance> faceBooks = new List<FaceBookInstance>(4);
        readonly List<PageRipInstance> pageRips = new List<PageRipInstance>(4);
        readonly List<OverheadPageInstance> overheadPages = new List<OverheadPageInstance>(6);
        readonly List<ConfettiPiece> confetti = new List<ConfettiPiece>(48);
        readonly List<SketchBurst> sketchBursts = new List<SketchBurst>(8);
        readonly Mesh sharedQuad;

        float clock;
        int nextId = 1;

        public bool IgnoreFow { get; set; }

        sealed class PageLeaf
        {
            public Transform Pivot;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public float SideSign; // -1 left fan, +1 right fan
            public int Rank;       // 0 = outermost, 3 = innermost
            public float Width;
            public float Height;
            public float Seed;
            public float CurlStrength;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
        }

        sealed class FaceBookInstance
        {
            public int Id;
            public GameObject Root;
            public Transform FollowHead;
            public Vector3 LocalHeadOffset;
            public Vector3 FallbackWorldPos;
            public Vector3 FaceFwd;
            public float Elapsed;
            public float Duration;
            public float ManualOpen01 = -1f; // >= 0 overrides open progress for deterministic showcase
            public float PageWidth;
            public float PageHeight;
            public Mesh SpineMesh;
            public MeshRenderer SpineRenderer;
            public MeshRenderer SpineGlowRenderer;
            public Transform SpineGlowTr;
            public readonly List<PageLeaf> Leaves = new List<PageLeaf>(12);
            public MaterialPropertyBlock SpineMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock SpineGlowMpb = new MaterialPropertyBlock();
        }

        sealed class PageRipInstance
        {
            public int Id;
            public GameObject Root;
            public Transform VictimHead;
            public Vector3 VictimHeadLocalOffset;
            public Vector3 VictimFallbackPos;
            public Vector3 VictimFwd;
            public Transform RohanRoot;
            public Transform RohanHand;
            public Vector3 RohanFallbackPos;
            public Texture2D SkillIcon;
            public float Elapsed;
            public float Duration;
            public float TearDuration;
            public float HoldDuration;
            public float ManualProgress01 = -1f;
            public bool BurstSpawned;
            public bool Released;
            public Vector3 LastTearPos;
            public Vector3 ReleasePos;
            public Quaternion ReleaseRot;
            public Vector3 ReleaseDriftDir;
            public Vector3 ReleaseSide;
            public float GroundY;

            public Mesh HeroPageMesh;
            public MeshRenderer HeroPageRenderer;
            public Transform HeroPageTr;
            public MaterialPropertyBlock HeroMpb = new MaterialPropertyBlock();

            public Mesh StubMesh;
            public MeshRenderer StubRenderer;
            public Transform StubTr;
            public MaterialPropertyBlock StubMpb = new MaterialPropertyBlock();

            public Mesh PerfMesh;
            public MeshRenderer PerfRenderer;
            public Transform PerfTr;
            public MaterialPropertyBlock PerfMpb = new MaterialPropertyBlock();
        }

        sealed class OverheadPageInstance
        {
            public int Id;
            public GameObject Root;
            public Transform FollowTarget;
            public Vector3 LocalOffset;
            public Vector3 FallbackWorldPos;
            public Texture2D RuleIcon;
            public float Elapsed;
            public float Duration;
            public float ManualWrite01 = -1f;
            public float Width;
            public float Height;
            public float Seed;
            public Mesh PageMesh;
            public MeshRenderer PageRenderer;
            public Transform PageTr;
            public Transform HaloTr;
            public MeshRenderer HaloRenderer;
            public MaterialPropertyBlock PageMpb = new MaterialPropertyBlock();
            public MaterialPropertyBlock HaloMpb = new MaterialPropertyBlock();
            public readonly List<Transform> OrbitScraps = new List<Transform>(6);
            public readonly List<MeshRenderer> OrbitRenderers = new List<MeshRenderer>(6);
        }

        sealed class ConfettiPiece
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 SpinDeg;
            public Vector3 Euler;
            public float Elapsed;
            public float Duration;
            public float FlutterPhase;
            public float BaseScale;
            public bool IsInk;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
        }

        sealed class SketchBurst
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Vector3 BasePos;
            public Vector3 Vel;
            public float StartScale;
            public float EndScale;
            public float Elapsed;
            public float Duration;
            public float PeakAlpha;
            public bool Billboard;
            public Quaternion FixedRot;
            public Color Primary;
            public Color Secondary;
            public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
        }

        public RohanPageVfx(Transform parent, Texture2D page1 = null, Texture2D page2 = null,
            Texture2D hdrSketch = null, Texture2D trail = null, Texture2D particle = null)
        {
            this.parent = parent;
            pageTex1 = page1 != null ? page1 : Resources.Load<Texture2D>("Vfx/RohanPage1");
            pageTex2 = page2 != null ? page2 : Resources.Load<Texture2D>("Vfx/RohanPage2");
            hdrSketchTex = hdrSketch != null ? hdrSketch : Resources.Load<Texture2D>("Vfx/RohanHdrSketch");
            trailTex = trail != null ? trail : Resources.Load<Texture2D>("Vfx/RohanTrail");
            particleTex = particle != null ? particle : Resources.Load<Texture2D>("Vfx/RohanParticle");

            var pageRef = Resources.Load<Material>("Vfx/RohanMangaPageRef");
            var pageSh = pageRef != null ? pageRef.shader : Shader.Find("Fbt/RohanMangaPage");
            pageMat = pageSh != null ? new Material(pageSh) { name = "RohanMangaPageRuntime" } : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            pageMat.SetVector(UvRectId, new Vector4(0f, 0f, 1f, 1f));
            pageMat.SetFloat(PageMarginId, 0f);
            pageMat.SetFloat(CornerRoundId, 0f);

            var sketchRef = Resources.Load<Material>("Vfx/RohanSketchAuraRef");
            var sketchSh = sketchRef != null ? sketchRef.shader : Shader.Find("Fbt/RohanSketchAura");
            sketchMat = sketchSh != null ? new Material(sketchSh) { name = "RohanSketchAuraRuntime" } : new Material(Shader.Find("Universal Render Pipeline/Unlit"));

            sharedQuad = BuildUnitQuad();
        }

        public void Dispose()
        {
            Clear();
            DestroyObj(pageMat);
            DestroyObj(sketchMat);
            DestroyObj(sharedQuad);
        }

        public void Clear()
        {
            for (int i = 0; i < faceBooks.Count; i++) DestroyFaceBook(faceBooks[i]);
            faceBooks.Clear();
            for (int i = 0; i < pageRips.Count; i++) DestroyPageRip(pageRips[i]);
            pageRips.Clear();
            for (int i = 0; i < overheadPages.Count; i++) DestroyOverheadPage(overheadPages[i]);
            overheadPages.Clear();
            for (int i = 0; i < confetti.Count; i++) DestroyObj(confetti[i].Go);
            confetti.Clear();
            for (int i = 0; i < sketchBursts.Count; i++) DestroyObj(sketchBursts[i].Go);
            sketchBursts.Clear();
        }

        // =====================================================================
        // EFFECT 1: FACE OPENS LIKE A MANGA BOOK
        // =====================================================================
        public int SpawnFaceBookOpen(Transform victimRoot, Vector3 faceFwd, float duration = 2.4f,
            float manualOpen01 = -1f, bool spawnSketchFlash = true)
        {
            var head = ResolveHeadAnchor(victimRoot, out var localOffset, out var worldPos);
            Vector3 fwd = new Vector3(faceFwd.x, 0f, faceFwd.z);
            if (fwd.sqrMagnitude < 1e-4f) fwd = victimRoot != null ? victimRoot.forward : Vector3.forward;
            fwd.Normalize();

            var root = new GameObject($"RohanFaceBook_{nextId}");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            var inst = new FaceBookInstance
            {
                Id = nextId++,
                Root = root,
                FollowHead = head,
                LocalHeadOffset = localOffset,
                FallbackWorldPos = worldPos,
                FaceFwd = fwd,
                Duration = Mathf.Max(0.25f, duration),
                ManualOpen01 = manualOpen01,
                PageWidth = 0.148f,
                PageHeight = 0.212f,
            };

            // 1. Subtle recessed dark-paper backing tucked cleanly behind the open book spread
            //    so the victim's 3D nose/mouth never poke through the central spine valley!
            var spineGo = new GameObject("BookBacking");
            spineGo.transform.SetParent(root.transform, false);
            spineGo.transform.localPosition = Vector3.zero;
            inst.SpineMesh = BuildCurvedPageMesh(10, 6);
            spineGo.AddComponent<MeshFilter>().sharedMesh = inst.SpineMesh;
            inst.SpineRenderer = spineGo.AddComponent<MeshRenderer>();
            inst.SpineRenderer.sharedMaterial = pageMat;
            inst.SpineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            inst.SpineRenderer.receiveShadows = false;
            UpdateFacePaperMaskMesh(inst.SpineMesh, 0.176f, inst.PageHeight * 0.90f, 0.098f, 0.044f);

            // 2. Subtle vertical Heaven's Door glow hairline inside the center gutter (x = 0)
            var glowGo = new GameObject("SpineSplitGlow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0f, 0.118f);
            glowGo.transform.localScale = new Vector3(0.032f, inst.PageHeight * 1.06f, 1f);
            glowGo.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
            inst.SpineGlowTr = glowGo.transform;
            inst.SpineGlowRenderer = glowGo.AddComponent<MeshRenderer>();
            inst.SpineGlowRenderer.sharedMaterial = sketchMat;
            inst.SpineGlowRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Open-book spread with the binding spine/gutter STRICTLY DOWN THE CENTER OF THE FACE (x = 0)!
            //    5 layered pages per side (10 total):
            //      - Rank 0..3: stepped book-block layers forming a thick open hardcover volume with visible white page stacks!
            //      - Rank 4: lightly lifted live top page (slightly asymmetric L/R) breathing above the open spread!
            int layersPerSide = 5;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int r = 0; r < layersPerSide; r++)
                {
                    var pivotGo = new GameObject($"BookLeaf_{(side < 0 ? "R" : "L")}_{r}");
                    pivotGo.transform.SetParent(root.transform, false);
                    // Tight central spine crease at x = 0; layers stack cleanly forward from back cover (r=0) to top page (r=4)
                    float zOff = 0.102f + r * 0.0042f;
                    float xOff = side * (0.0015f + (layersPerSide - 1 - r) * 0.0014f);
                    pivotGo.transform.localPosition = new Vector3(xOff, 0f, zOff);

                    var mesh = BuildCurvedPageMesh(16, 8);
                    pivotGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = pivotGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = pageMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;

                    // Outer back layers are slightly wider so stepped page edges show cleanly on all 3 sides!
                    float widthStep = 1.0f + (layersPerSide - 1 - r) * 0.022f;
                    float heightStep = 1.0f + (layersPerSide - 1 - r) * 0.014f;
                    inst.Leaves.Add(new PageLeaf
                    {
                        Pivot = pivotGo.transform,
                        Mesh = mesh,
                        Renderer = mr,
                        SideSign = side,
                        Rank = r,
                        Width = inst.PageWidth * widthStep,
                        Height = inst.PageHeight * heightStep,
                        Seed = 3.1f + side * 4.7f + r * 6.3f,
                        CurlStrength = 0.015f + r * 0.0065f,
                    });
                }
            }

            faceBooks.Add(inst);

            if (spawnSketchFlash && hdrSketchTex != null)
            {
                SpawnSketchBurst(worldPos + fwd * 0.02f + Vector3.up * 0.14f, Vector3.up * 0.06f,
                    0.46f, 0.86f, 0.85f, 0.72f,
                    new Color(0.50f, 2.25f, 1.25f, 1f), new Color(2.15f, 1.72f, 0.42f, 1f));
                SpawnPaperBurst(worldPos + Vector3.up * 0.14f + Vector3.Cross(Vector3.up, fwd).normalized * 0.16f,
                    Vector3.up * 0.6f + fwd * 0.3f, 5, 0.45f, includeInk: true);
            }

            UpdateFaceBook(inst, 0f);
            return inst.Id;
        }

        // =====================================================================
        // EFFECT 2: ROHAN RIPS A PAGE OUT OF A TARGET
        // =====================================================================
        public int SpawnPageRip(Transform victimRoot, Vector3 victimFwd,
            Transform rohanRoot, Vector3 fallbackHandPos,
            Texture2D optionalSkillIcon = null, float duration = 1.95f, float manualProgress01 = -1f,
            float tearDuration = 0.50f, float holdDuration = 0.36f)
        {
            var head = ResolveHeadAnchor(victimRoot, out var headOffset, out var headWorld);
            var hand = ResolveHandAnchor(rohanRoot, out var handWorld);
            if (hand == null) handWorld = fallbackHandPos;

            Vector3 vFwd = new Vector3(victimFwd.x, 0f, victimFwd.z);
            if (vFwd.sqrMagnitude < 1e-4f) vFwd = (handWorld - headWorld);
            vFwd.y = 0f;
            if (vFwd.sqrMagnitude < 1e-4f) vFwd = Vector3.forward;
            vFwd.Normalize();

            var root = new GameObject($"RohanPageRip_{nextId}");
            root.transform.SetParent(parent, false);

            float safeTear = Mathf.Max(0.15f, tearDuration);
            float safeHold = Mathf.Max(0.10f, holdDuration);
            float safeTotal = Mathf.Max(safeTear + safeHold + 0.45f, duration);
            float groundY = rohanRoot != null ? rohanRoot.position.y
                : (victimRoot != null ? victimRoot.position.y : headWorld.y - 1.55f);

            var inst = new PageRipInstance
            {
                Id = nextId++,
                Root = root,
                VictimHead = head,
                VictimHeadLocalOffset = headOffset,
                VictimFallbackPos = headWorld,
                VictimFwd = vFwd,
                RohanRoot = rohanRoot,
                RohanHand = hand,
                RohanFallbackPos = handWorld,
                SkillIcon = optionalSkillIcon,
                Duration = safeTotal,
                TearDuration = safeTear,
                HoldDuration = safeHold,
                ManualProgress01 = manualProgress01,
                GroundY = groundY,
            };

            // 1. Hero ripped manga page (12x8 high-flex curved paper mesh!)
            var heroGo = new GameObject("RippedHeroPage");
            heroGo.transform.SetParent(root.transform, false);
            inst.HeroPageTr = heroGo.transform;
            inst.HeroPageMesh = BuildCurvedPageMesh(12, 8);
            heroGo.AddComponent<MeshFilter>().sharedMesh = inst.HeroPageMesh;
            inst.HeroPageRenderer = heroGo.AddComponent<MeshRenderer>();
            inst.HeroPageRenderer.sharedMaterial = pageMat;
            inst.HeroPageRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // 2. Jagged torn stub left sticking out of the victim's face-book seam!
            var stubGo = new GameObject("TornStub");
            stubGo.transform.SetParent(root.transform, false);
            inst.StubTr = stubGo.transform;
            inst.StubMesh = BuildCurvedPageMesh(6, 6);
            stubGo.AddComponent<MeshFilter>().sharedMesh = inst.StubMesh;
            inst.StubRenderer = stubGo.AddComponent<MeshRenderer>();
            inst.StubRenderer.sharedMaterial = pageMat;
            inst.StubRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Glowing emerald-gold jagged perforation tear ribbon along the rip line!
            var perfGo = new GameObject("TearPerforationGlow");
            perfGo.transform.SetParent(root.transform, false);
            inst.PerfTr = perfGo.transform;
            inst.PerfMesh = BuildUnitQuad();
            perfGo.AddComponent<MeshFilter>().sharedMesh = inst.PerfMesh;
            inst.PerfRenderer = perfGo.AddComponent<MeshRenderer>();
            inst.PerfRenderer.sharedMaterial = sketchMat;
            inst.PerfRenderer.shadowCastingMode = ShadowCastingMode.Off;

            pageRips.Add(inst);
            UpdatePageRip(inst, 0f);
            return inst.Id;
        }

        public void SetPageRipSkillIcon(int ripId, Texture2D skillIcon)
        {
            if (ripId <= 0) return;
            for (int i = 0; i < pageRips.Count; i++)
            {
                if (pageRips[i].Id == ripId)
                {
                    if (skillIcon != null) pageRips[i].SkillIcon = skillIcon;
                    if (pageRips[i].Elapsed < pageRips[i].TearDuration)
                        pageRips[i].Elapsed = pageRips[i].TearDuration;
                    return;
                }
            }
        }

        public void CancelPageRip(int ripId)
        {
            if (ripId <= 0) return;
            for (int i = pageRips.Count - 1; i >= 0; i--)
            {
                if (pageRips[i].Id == ripId)
                {
                    DestroyPageRip(pageRips[i]);
                    pageRips.RemoveAt(i);
                    return;
                }
            }
        }

        public void CancelFaceBook(int faceBookId)
        {
            if (faceBookId <= 0) return;
            for (int i = faceBooks.Count - 1; i >= 0; i--)
            {
                if (faceBooks[i].Id == faceBookId)
                {
                    DestroyFaceBook(faceBooks[i]);
                    faceBooks.RemoveAt(i);
                    return;
                }
            }
        }

        /// <summary>
        /// Keeps an active FaceBook synced to a moving/turning victim while a live debuff (e.g. Rohan T Book-Face)
        /// persists, extending its lifetime to match <paramref name="remaining"/> and hiding it cleanly in fog.
        /// </summary>
        public bool SyncFaceBookTracking(int faceBookId, Vector3 faceFwd, float remaining, bool hidden)
        {
            if (faceBookId <= 0) return false;
            for (int i = 0; i < faceBooks.Count; i++)
            {
                var fb = faceBooks[i];
                if (fb.Id != faceBookId) continue;
                Vector3 fwd = new Vector3(faceFwd.x, 0f, faceFwd.z);
                if (fwd.sqrMagnitude > 1e-4f)
                {
                    fb.FaceFwd = fwd.normalized;
                    if (fb.Root != null)
                        fb.Root.transform.rotation = Quaternion.LookRotation(fb.FaceFwd, Vector3.up);
                }
                if (fb.Root != null && fb.Root.activeSelf == hidden)
                    fb.Root.SetActive(!hidden);
                if (remaining > 0f)
                    fb.Duration = Mathf.Max(fb.Elapsed + remaining, fb.Elapsed + 0.08f);
                return true;
            }
            return false;
        }

        // =====================================================================
        // EFFECT 3: FLOATING MANGA PAGE OVER THE TARGET'S HEAD
        // =====================================================================
        public int SpawnOverheadPage(Transform targetRoot, Texture2D optionalRuleIcon = null,
            float duration = 4.0f, float manualWrite01 = -1f)
        {
            var anchor = ResolveOverheadAnchor(targetRoot, out var localOffset, out var worldPos);
            var root = new GameObject($"RohanOverheadPage_{nextId}");
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            var pageGo = new GameObject("FloatingPage");
            pageGo.transform.SetParent(root.transform, false);
            var mesh = BuildCurvedPageMesh(10, 8);
            pageGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = pageGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = pageMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Subtle glowing emerald-gold Heaven's Door aura halo behind the floating page
            var haloGo = new GameObject("StandAuraHalo");
            haloGo.transform.SetParent(pageGo.transform, false);
            haloGo.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            haloGo.transform.localScale = new Vector3(0.86f, 0.96f, 1f);
            haloGo.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
            var haloMr = haloGo.AddComponent<MeshRenderer>();
            haloMr.sharedMaterial = sketchMat;
            haloMr.shadowCastingMode = ShadowCastingMode.Off;

            var inst = new OverheadPageInstance
            {
                Id = nextId++,
                Root = root,
                FollowTarget = anchor,
                LocalOffset = localOffset,
                FallbackWorldPos = worldPos,
                RuleIcon = optionalRuleIcon,
                Duration = Mathf.Max(0.5f, duration),
                ManualWrite01 = manualWrite01,
                Width = 0.56f,
                Height = 0.70f,
                Seed = 5.7f + nextId * 3.1f,
                PageMesh = mesh,
                PageRenderer = mr,
                PageTr = pageGo.transform,
                HaloTr = haloGo.transform,
                HaloRenderer = haloMr,
            };

            // 6 miniature fluttering paper scraps orbiting lazily beneath the overhead page
            for (int i = 0; i < 6; i++)
            {
                var scGo = new GameObject($"OrbitScrap_{i}");
                scGo.transform.SetParent(root.transform, false);
                scGo.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
                var scMr = scGo.AddComponent<MeshRenderer>();
                scMr.sharedMaterial = pageMat;
                scMr.shadowCastingMode = ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock();
                if (pageTex1 != null) mpb.SetTexture(MainTexId, pageTex1);
                mpb.SetVector(TearMaskId, new Vector4(1f, 1f, 1f, 1f));
                mpb.SetFloat(TearAmpId, 0.16f);
                mpb.SetFloat(TearSeedId, 11.3f + i * 5.7f);
                mpb.SetFloat(SpineAOId, 0f);
                mpb.SetFloat(GlowStrengthId, 0.55f);
                mpb.SetFloat(AlphaId, 0.92f);
                mpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                scMr.SetPropertyBlock(mpb);
                inst.OrbitScraps.Add(scGo.transform);
                inst.OrbitRenderers.Add(scMr);
            }

            overheadPages.Add(inst);
            UpdateOverheadPage(inst, null);
            return inst.Id;
        }

        public void CancelOverheadPage(int overheadPageId)
        {
            if (overheadPageId <= 0) return;
            for (int i = overheadPages.Count - 1; i >= 0; i--)
            {
                if (overheadPages[i].Id == overheadPageId)
                {
                    DestroyOverheadPage(overheadPages[i]);
                    overheadPages.RemoveAt(i);
                    return;
                }
            }
        }

        /// <summary>
        /// Keeps a hovering overhead manga page synced to a live debuff (e.g. Rohan T silence),
        /// extending its lifetime to match <paramref name="remaining"/> and hiding it cleanly in fog.
        /// </summary>
        public bool SyncOverheadPageTracking(int overheadPageId, float remaining, bool hidden)
        {
            if (overheadPageId <= 0) return false;
            for (int i = 0; i < overheadPages.Count; i++)
            {
                var ov = overheadPages[i];
                if (ov.Id != overheadPageId) continue;
                if (ov.Root != null && ov.Root.activeSelf == hidden)
                    ov.Root.SetActive(!hidden);
                if (remaining > 0f)
                    ov.Duration = Mathf.Max(ov.Elapsed + remaining, ov.Elapsed + 0.08f);
                return true;
            }
            return false;
        }

        public void SpawnPaperBurst(Vector3 origin, Vector3 mainDir, int count, float speedScale = 1f, bool includeInk = true)
        {
            Vector3 fwd = mainDir.sqrMagnitude > 1e-4f ? mainDir.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();

            for (int i = 0; i < count; i++)
            {
                bool isInk = includeInk && (i % 3 == 2);
                float a = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + clock * 3.1f;
                float r = 0.25f + 0.75f * Frac(Mathf.Sin(i * 19.13f + 4.7f) * 43758.5f);
                float up = 0.35f + 0.95f * Frac(Mathf.Sin(i * 41.7f + 1.3f) * 19311.2f);
                Vector3 vel = (fwd * (0.65f + r * 0.9f) + right * (Mathf.Cos(a) * 1.15f) + Vector3.up * up) * speedScale;

                var go = new GameObject($"RohanShred_{i}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = isInk ? sketchMat : pageMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;

                float sc = isInk ? Mathf.Lerp(0.055f, 0.11f, r) : Mathf.Lerp(0.065f, 0.135f, r);
                var cp = new ConfettiPiece
                {
                    Go = go,
                    Renderer = mr,
                    Pos = origin + right * (Mathf.Cos(a) * 0.08f) + Vector3.up * (Mathf.Sin(a) * 0.09f),
                    Vel = vel,
                    SpinDeg = new Vector3(
                        Mathf.Lerp(-420f, 420f, Frac(Mathf.Sin(i * 7.1f) * 999f)),
                        Mathf.Lerp(-480f, 480f, Frac(Mathf.Sin(i * 13.7f) * 999f)),
                        Mathf.Lerp(-360f, 360f, Frac(Mathf.Sin(i * 23.3f) * 999f))),
                    Euler = new Vector3(a * 57f, a * 91f, a * 37f),
                    Duration = Mathf.Lerp(0.65f, 1.35f, r),
                    FlutterPhase = i * 1.7f,
                    BaseScale = sc,
                    IsInk = isInk,
                };
                go.transform.position = cp.Pos;
                go.transform.localScale = new Vector3(sc, sc * (isInk ? 1f : 1.35f), 1f);
                confetti.Add(cp);
            }
        }

        public void SpawnSketchBurst(Vector3 pos, Vector3 vel, float startScale, float endScale,
            float duration, float peakAlpha, Color primary, Color secondary)
        {
            if (hdrSketchTex == null) return;
            var go = new GameObject("RohanHdrSketchBurst");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sketchMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            sketchBursts.Add(new SketchBurst
            {
                Go = go,
                Renderer = mr,
                BasePos = pos,
                Vel = vel,
                StartScale = startScale,
                EndScale = endScale,
                Duration = Mathf.Max(0.15f, duration),
                PeakAlpha = peakAlpha,
                Billboard = true,
                Primary = primary,
                Secondary = secondary,
            });
        }

        // =====================================================================
        // STEP LOOP
        // =====================================================================
        public void Step(float dt, Camera cam)
        {
            clock += dt;

            for (int i = faceBooks.Count - 1; i >= 0; i--)
            {
                var fb = faceBooks[i];
                fb.Elapsed += dt;
                if (fb.ManualOpen01 < 0f && fb.Elapsed >= fb.Duration)
                {
                    DestroyFaceBook(fb);
                    faceBooks.RemoveAt(i);
                    continue;
                }
                UpdateFaceBook(fb, dt);
            }

            for (int i = pageRips.Count - 1; i >= 0; i--)
            {
                var rip = pageRips[i];
                rip.Elapsed += dt;
                if (rip.ManualProgress01 < 0f && rip.Elapsed >= rip.Duration)
                {
                    DestroyPageRip(rip);
                    pageRips.RemoveAt(i);
                    continue;
                }
                UpdatePageRip(rip, dt);
            }

            for (int i = overheadPages.Count - 1; i >= 0; i--)
            {
                var ov = overheadPages[i];
                ov.Elapsed += dt;
                if (ov.ManualWrite01 < 0f && ov.Elapsed >= ov.Duration)
                {
                    DestroyOverheadPage(ov);
                    overheadPages.RemoveAt(i);
                    continue;
                }
                UpdateOverheadPage(ov, cam);
            }

            for (int i = confetti.Count - 1; i >= 0; i--)
            {
                var c = confetti[i];
                c.Elapsed += dt;
                if (c.Elapsed >= c.Duration)
                {
                    DestroyObj(c.Go);
                    confetti.RemoveAt(i);
                    continue;
                }
                float t = c.Elapsed / c.Duration;
                float drag = c.IsInk ? 1.8f : 3.4f;
                c.Vel *= Mathf.Exp(-drag * dt);
                c.Vel.y -= (c.IsInk ? 3.2f : 0.85f) * dt;
                if (!c.IsInk)
                {
                    // Gentle paper-flutter side sway
                    float sway = Mathf.Sin(clock * 11f + c.FlutterPhase) * 0.45f;
                    c.Pos += new Vector3(sway * dt, 0f, Mathf.Cos(clock * 9f + c.FlutterPhase) * 0.35f * dt);
                }
                c.Pos += c.Vel * dt;
                c.Euler += c.SpinDeg * dt;
                c.Go.transform.position = c.Pos;
                c.Go.transform.rotation = Quaternion.Euler(c.Euler);
                float fade = 1f - Mathf.SmoothStep(0.65f, 1f, t);

                if (c.IsInk)
                {
                    if (particleTex != null) c.Mpb.SetTexture(MainTexId, particleTex);
                    c.Mpb.SetColor(ColorId, new Color(0.45f, 2.15f, 1.15f, 1f));
                    c.Mpb.SetColor(SecondaryColorId, new Color(2.0f, 1.65f, 0.35f, 1f));
                    c.Mpb.SetFloat(RevealId, 1.2f);
                    c.Mpb.SetFloat(RadialFadeId, 1.0f);
                    c.Mpb.SetFloat(AlphaId, fade * 0.95f);
                }
                else
                {
                    if (pageTex1 != null) c.Mpb.SetTexture(MainTexId, pageTex1);
                    c.Mpb.SetVector(TearMaskId, new Vector4(1f, 1f, 1f, 1f));
                    c.Mpb.SetFloat(TearAmpId, 0.18f);
                    c.Mpb.SetFloat(TearSeedId, c.FlutterPhase * 3.1f);
                    c.Mpb.SetFloat(SpineAOId, 0f);
                    c.Mpb.SetFloat(GlowStrengthId, 0.35f);
                    c.Mpb.SetFloat(AlphaId, fade);
                }
                c.Mpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                c.Renderer.SetPropertyBlock(c.Mpb);
            }

            for (int i = sketchBursts.Count - 1; i >= 0; i--)
            {
                var sb = sketchBursts[i];
                sb.Elapsed += dt;
                if (sb.Elapsed >= sb.Duration)
                {
                    DestroyObj(sb.Go);
                    sketchBursts.RemoveAt(i);
                    continue;
                }
                float t = sb.Elapsed / sb.Duration;
                sb.BasePos += sb.Vel * dt;
                sb.Go.transform.position = sb.BasePos;
                float sc = Mathf.Lerp(sb.StartScale, sb.EndScale, 1f - Mathf.Pow(1f - t, 2.2f));
                sb.Go.transform.localScale = new Vector3(sc, sc, 1f);
                if (sb.Billboard && cam != null)
                    sb.Go.transform.rotation = Quaternion.LookRotation(sb.Go.transform.position - cam.transform.position, Vector3.up);
                else if (!sb.Billboard)
                    sb.Go.transform.rotation = sb.FixedRot;

                float alpha = sb.PeakAlpha * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                sb.Mpb.SetTexture(MainTexId, hdrSketchTex);
                sb.Mpb.SetColor(ColorId, sb.Primary);
                sb.Mpb.SetColor(SecondaryColorId, sb.Secondary);
                sb.Mpb.SetFloat(RevealId, Mathf.Lerp(0.15f, 1.25f, Mathf.Clamp01(t * 2.1f)));
                sb.Mpb.SetFloat(RadialFadeId, 0.0f);
                sb.Mpb.SetFloat(PhaseId, clock);
                sb.Mpb.SetFloat(AlphaId, alpha);
                sb.Mpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                sb.Renderer.SetPropertyBlock(sb.Mpb);
            }
        }

        // =====================================================================
        // INTERNAL UPDATE HELPERS
        // =====================================================================
        void UpdateFaceBook(FaceBookInstance inst, float dt)
        {
            Vector3 anchorPos = inst.FollowHead != null
                ? inst.FollowHead.TransformPoint(inst.LocalHeadOffset)
                : inst.FallbackWorldPos;
            inst.Root.transform.position = anchorPos;

            float open01;
            float fade = 1f;
            if (inst.ManualOpen01 >= 0f)
            {
                open01 = Mathf.Clamp01(inst.ManualOpen01);
            }
            else
            {
                float openIn = Mathf.Clamp01(inst.Elapsed / 0.28f);
                open01 = 1f - Mathf.Pow(1f - openIn, 3f);
                float remain = inst.Duration - inst.Elapsed;
                if (remain < 0.25f)
                {
                    fade = Mathf.Clamp01(remain / 0.25f);
                    open01 *= fade;
                }
            }

            // 1. Subtle recessed backing tucked strictly inside the open book (scales in with open01)
            if (pageTex1 != null) inst.SpineMpb.SetTexture(MainTexId, pageTex1);
            inst.SpineMpb.SetVector(UvRectId, new Vector4(0.01f, 0.04f, 0.46f, 0.86f));
            inst.SpineMpb.SetColor(PaperTintId, new Color(0.76f, 0.74f, 0.70f, 1f));
            inst.SpineMpb.SetColor(BackTintId, new Color(0.70f, 0.68f, 0.65f, 1f));
            inst.SpineMpb.SetFloat(SpineAOId, 0.65f);
            inst.SpineMpb.SetFloat(BorderInkId, 0.016f);
            inst.SpineMpb.SetFloat(PageMarginId, 0.08f);
            inst.SpineMpb.SetFloat(CornerRoundId, 0.0f);
            inst.SpineMpb.SetVector(TearMaskId, Vector4.zero);
            inst.SpineMpb.SetFloat(GlowStrengthId, 0.0f);
            inst.SpineMpb.SetFloat(WriteProgressId, 1.4f);
            inst.SpineMpb.SetFloat(PhaseId, clock);
            inst.SpineMpb.SetFloat(AlphaId, fade * Mathf.SmoothStep(0.15f, 0.55f, open01));
            inst.SpineMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
            inst.SpineRenderer.SetPropertyBlock(inst.SpineMpb);

            // 2. Subtle hairline glow in the central spine valley (soft enough never to wash out the dark gutter crease!)
            if (inst.SpineGlowRenderer != null)
            {
                if (particleTex != null) inst.SpineGlowMpb.SetTexture(MainTexId, particleTex);
                inst.SpineGlowMpb.SetColor(ColorId, new Color(0.35f, 1.65f, 0.92f, 1f));
                inst.SpineGlowMpb.SetColor(SecondaryColorId, new Color(1.75f, 1.40f, 0.35f, 1f));
                inst.SpineGlowMpb.SetFloat(RevealId, 1.2f);
                inst.SpineGlowMpb.SetFloat(RadialFadeId, 1.0f);
                inst.SpineGlowMpb.SetFloat(PhaseId, clock);
                // Peaks while splitting open, settles to a very gentle subtle aura when fully open
                float splitFlash = Mathf.Sin(Mathf.Clamp01(open01) * Mathf.PI) * 0.55f + 0.14f;
                inst.SpineGlowMpb.SetFloat(AlphaId, fade * splitFlash);
                inst.SpineGlowMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                inst.SpineGlowRenderer.SetPropertyBlock(inst.SpineGlowMpb);
            }

            // 3. Symmetrical Open-Book Spread with central gutter/spine strictly down the middle of the face (x = 0)!
            //    Unity left-handed Y rotation: yaw = -sideSign * alpha swings sideSign*(+X) FORWARD toward +Z by alpha deg.
            //      alpha = 84 deg -> closed book folded forward at nose;
            //      alpha =  8 deg -> wide-open 164 deg book spread facing straight out with classic gull-wing page arches!
            for (int i = 0; i < inst.Leaves.Count; i++)
            {
                var leaf = inst.Leaves[i];
                bool isTopLive = leaf.Rank == 4;

                // Target open angles (degrees forward from flat X plane):
                //   r=0 (back cover layer):  5 deg  -> wide solid open backing
                //   r=1,2,3 (book block):    9, 13, 17 deg -> crisp stepped page-stack volume!
                //   r=4 (live top page):    26 deg (left) / 34 deg (right) -> slightly lifted breathing page, NEVER blocks gutter!
                float targetAlpha;
                if (!isTopLive)
                    targetAlpha = 5f + leaf.Rank * 4.0f;
                else
                    targetAlpha = leaf.SideSign > 0f ? 26f : 34f;

                float closedAlpha = 84f - leaf.Rank * 1.2f;
                float alpha = Mathf.Lerp(closedAlpha, targetAlpha, open01);
                float flutter = isTopLive
                    ? Mathf.Sin(clock * 4.8f + leaf.Seed) * 2.2f * open01
                    : Mathf.Sin(clock * 3.5f + leaf.Seed) * 0.4f * open01;
                float yawDeg = -leaf.SideSign * (alpha + flutter);
                leaf.Pivot.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

                // Classic open-book gull-wing arch (steep rise out of center gutter, smooth convex crown, gentle drop at outer edge!)
                float archAmp = leaf.CurlStrength * (0.25f + 0.75f * open01);
                DeformOpenBookSpreadLeafMesh(leaf.Mesh, leaf.Width, leaf.Height, leaf.SideSign,
                    archAmp, clock * 3.5f + leaf.Seed, isTopLive ? 1.0f : 0.2f);

                // Clean crisp biography text columns with distinct left & right pages + clean white book margins!
                if (pageTex1 != null) leaf.Mpb.SetTexture(MainTexId, pageTex1);
                float u0 = leaf.SideSign > 0f ? 0.005f : 0.095f;
                float v0 = 0.03f + (leaf.Rank % 2) * 0.04f;
                leaf.Mpb.SetVector(UvRectId, new Vector4(u0, v0, 0.44f, 0.88f));

                // Distinct stepped luminance from slightly warm-shaded lower block (r=0) up to crisp bright top pages (r=3,4)!
                float shade = Mathf.Lerp(0.84f, 1.04f, leaf.Rank / 4f);
                leaf.Mpb.SetColor(PaperTintId, new Color(shade, shade * 0.99f, shade * 0.95f, 1f));
                leaf.Mpb.SetColor(BackTintId, new Color(shade * 0.86f, shade * 0.85f, shade * 0.82f, 1f));
                // Deep dark book-gutter AO right at the center spine (u = 0) so the center split reads from ANY distance!
                leaf.Mpb.SetFloat(SpineAOId, isTopLive ? 0.88f : Mathf.Lerp(0.55f, 0.85f, leaf.Rank / 3f));
                leaf.Mpb.SetFloat(BorderInkId, isTopLive ? 0.016f : 0.022f);
                leaf.Mpb.SetFloat(PageMarginId, 0.088f);
                leaf.Mpb.SetFloat(CornerRoundId, 0.02f);
                leaf.Mpb.SetVector(TearMaskId, Vector4.zero);
                leaf.Mpb.SetFloat(GlowStrengthId, isTopLive ? 0.22f : 0.06f);
                leaf.Mpb.SetFloat(WriteProgressId, Mathf.Lerp(0.15f, 1.35f, open01));
                leaf.Mpb.SetFloat(PhaseId, clock);
                leaf.Mpb.SetFloat(AlphaId, fade);
                leaf.Mpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                leaf.Renderer.SetPropertyBlock(leaf.Mpb);
            }
        }

        void UpdatePageRip(PageRipInstance inst, float dt)
        {
            Vector3 headPos = inst.VictimHead != null
                ? inst.VictimHead.TransformPoint(inst.VictimHeadLocalOffset)
                : inst.VictimFallbackPos;
            Vector3 handPos = inst.RohanHand != null
                ? inst.RohanHand.position
                : inst.RohanFallbackPos;

            float elapsed = inst.ManualProgress01 >= 0f
                ? Mathf.Clamp01(inst.ManualProgress01) * inst.Duration
                : inst.Elapsed;

            float tearDur = Mathf.Max(0.15f, inst.TearDuration);
            float holdDur = Mathf.Max(0.10f, inst.HoldDuration);
            float releaseTime = tearDur + holdDur;
            float fallDur = Mathf.Max(0.35f, inst.Duration - releaseTime);

            Vector3 ripSpan = handPos - headPos;
            float dist = Mathf.Max(0.35f, ripSpan.magnitude);
            Vector3 dir = ripSpan / dist;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();

            Vector3 seamWorld = headPos + inst.VictimFwd * 0.13f + side * 0.04f;

            // Keep Rohan's hand anchor lifted cleanly if the player cancels the follow-through early.
            Vector3 heldHandPos = handPos + Vector3.up * 0.05f;
            if (inst.RohanRoot != null)
                heldHandPos.y = Mathf.Max(heldHandPos.y, inst.RohanRoot.position.y + 1.32f);

            // Spawn paper confetti & ink burst right at the end of the slow tear (elapsed >= tearDur)
            if (!inst.BurstSpawned && elapsed >= tearDur)
            {
                inst.BurstSpawned = true;
                SpawnPaperBurst(seamWorld + dir * 0.12f, dir, 22, 1.38f, includeInk: true);
                if (hdrSketchTex != null)
                {
                    SpawnSketchBurst(seamWorld + Vector3.up * 0.10f + dir * 0.18f, dir * 0.25f + Vector3.up * 0.15f,
                        0.48f, 1.18f, 0.72f, 0.96f,
                        new Color(0.45f, 2.35f, 1.25f, 1f), new Color(2.25f, 1.75f, 0.38f, 1f));
                }
            }

            // 3 distinct physical stages:
            //   1) [0 .. tearDur]: slow, taut page tearing directly between the victim's face-book seam and Rohan's gripping hand
            //   2) [tearDur .. tearDur + holdDur]: page snaps cleanly free into Rohan's raised left hand (held upright, NOT dropping yet!)
            //   3) [tearDur + holdDur .. Duration]: Rohan releases the page -> detaches cleanly in mid-air and gracefully leaf-flutters down!
            float strain01 = Mathf.Clamp01(elapsed / tearDur);
            float hold01 = elapsed > tearDur ? Mathf.Clamp01((elapsed - tearDur) / holdDur) : 0f;
            float fall01 = elapsed > releaseTime ? Mathf.Clamp01((elapsed - releaseTime) / fallDur) : 0f;

            Vector3 pagePos;
            Quaternion pageRot;
            float whipCurl;
            float waveSpeed;
            float waveAmp;
            float tearGrow;
            float glowStrength;
            float endFade = 1f;

            if (elapsed < tearDur)
            {
                // Stage 1: Hand inserted into enemy -> slow tense extraction (0..76%) -> SUDDEN VIOLENT YANK (76..100%)!
                const float yankSplit = 0.76f;
                float peelT;
                float yankKick = 0f;
                if (strain01 < yankSplit)
                {
                    float k = strain01 / yankSplit;
                    peelT = Mathf.Lerp(0.06f, 0.36f, k);
                }
                else
                {
                    float yank = (strain01 - yankSplit) / (1f - yankSplit);
                    yankKick = 1f - Mathf.Pow(1f - yank, 2.2f);
                    peelT = Mathf.Lerp(0.36f, 0.96f, yankKick);
                }
                float strainShake = Mathf.Sin(clock * 62f) * 0.017f * strain01 * (1f - yankKick * 0.65f);
                pagePos = Vector3.Lerp(seamWorld + dir * 0.06f, heldHandPos - dir * 0.04f, peelT)
                    + side * strainShake + Vector3.up * (peelT * 0.09f);

                Vector3 lookN = Vector3.Lerp(side, (side * 0.74f - dir * 0.67f).normalized, peelT);
                pageRot = Quaternion.LookRotation(lookN, Vector3.up) * Quaternion.Euler(
                    -strain01 * 12f - yankKick * 12f,
                    Mathf.Lerp(-14f, 16f, peelT),
                    Mathf.Lerp(10f, -18f, peelT) + strainShake * 240f);

                whipCurl = Mathf.Lerp(0.035f, 0.16f, Mathf.Clamp01(strain01 / yankSplit)) + yankKick * 0.11f;
                waveSpeed = 11.5f + yankKick * 6.5f;
                waveAmp = 1.05f + yankKick * 0.45f;
                tearGrow = Mathf.Lerp(0.08f, 0.52f, Mathf.Clamp01(strain01 / yankSplit)) + yankKick * 0.48f;
                glowStrength = Mathf.Lerp(0.80f, 1.35f, strain01) + yankKick * 0.65f;
                inst.LastTearPos = pagePos;
            }
            else if (elapsed < releaseTime)
            {
                // Stage 2: Snapped completely free — held proudly in Rohan's raised hand before he lets it go!
                float settle = 1f - Mathf.Pow(1f - Mathf.Clamp01(hold01 * 3.4f), 2.5f);
                Vector3 snapFrom = inst.LastTearPos.sqrMagnitude > 1e-4f ? inst.LastTearPos : heldHandPos;
                pagePos = Vector3.Lerp(snapFrom, heldHandPos + Vector3.up * 0.06f, settle)
                    + side * (Mathf.Sin(clock * 7.5f) * 0.018f);

                Vector3 holdLook = (side * 0.72f - dir * 0.69f).normalized;
                pageRot = Quaternion.LookRotation(holdLook, Vector3.up) * Quaternion.Euler(
                    Mathf.Lerp(-16f, -6f, settle),
                    16f + Mathf.Sin(clock * 5.0f) * 5f,
                    Mathf.Lerp(-18f, -6f, settle));

                whipCurl = Mathf.Lerp(0.20f, 0.065f, settle);
                waveSpeed = 6.2f;
                waveAmp = 0.48f;
                tearGrow = 1.0f;
                glowStrength = Mathf.Lerp(1.45f, 0.68f, hold01);
            }
            else
            {
                // Stage 3: Released! Detach cleanly at release pose and flutter gently like falling paper!
                if (!inst.Released)
                {
                    inst.Released = true;
                    inst.ReleasePos = heldHandPos + Vector3.up * 0.06f;
                    Vector3 holdLook = (side * 0.72f - dir * 0.69f).normalized;
                    inst.ReleaseRot = Quaternion.LookRotation(holdLook, Vector3.up) * Quaternion.Euler(-6f, 16f, -6f);
                    inst.ReleaseDriftDir = new Vector3(dir.x, 0f, dir.z);
                    if (inst.ReleaseDriftDir.sqrMagnitude < 1e-4f) inst.ReleaseDriftDir = Vector3.forward;
                    inst.ReleaseDriftDir.Normalize();
                    inst.ReleaseSide = side;
                }

                float fallSec = elapsed - releaseTime;
                // Gentle paper terminal descent with rhythmic side-to-side leaf-flutter!
                float flutterAngle = fallSec * 4.8f;
                float sway = Mathf.Sin(flutterAngle) * 0.24f * Mathf.SmoothStep(0f, 0.25f, fall01);
                float driftFwd = fallSec * 0.22f;
                float dropY = 0.72f * fallSec + 0.06f * Mathf.Sin(flutterAngle * 2f);
                float minY = inst.GroundY + 0.14f;

                pagePos = inst.ReleasePos
                    + inst.ReleaseSide * sway
                    + inst.ReleaseDriftDir * driftFwd
                    - Vector3.up * dropY;
                if (pagePos.y < minY) pagePos.y = minY;

                // Paper banks into each horizontal flutter sweep and gradually flattens toward horizontal
                float flatten = Mathf.SmoothStep(0f, 0.75f, fall01);
                float bankRoll = Mathf.Cos(flutterAngle) * 30f * (1f - fall01 * 0.35f);
                float yawSpin = fallSec * 38f;
                pageRot = inst.ReleaseRot * Quaternion.Euler(
                    Mathf.Lerp(0f, 64f, flatten) + Mathf.Sin(flutterAngle * 0.9f) * 14f,
                    yawSpin,
                    bankRoll);

                whipCurl = 0.055f + 0.025f * Mathf.Abs(Mathf.Sin(flutterAngle));
                waveSpeed = 4.6f;
                waveAmp = 0.42f;
                tearGrow = 1.0f;
                glowStrength = Mathf.Lerp(0.62f, 0.18f, fall01);
                endFade = fall01 > 0.68f ? 1f - Mathf.InverseLerp(0.68f, 1.0f, fall01) : 1f;
            }

            inst.HeroPageTr.position = pagePos;
            inst.HeroPageTr.rotation = pageRot;
            DeformCenteredWavePage(inst.HeroPageMesh, 0.38f, 0.48f, whipCurl, clock * waveSpeed + 1.2f, waveAmp);

            var mainPage = pageTex2 != null ? pageTex2 : pageTex1;
            if (mainPage != null) inst.HeroMpb.SetTexture(MainTexId, mainPage);
            if (inst.SkillIcon != null)
            {
                inst.HeroMpb.SetTexture(OverlayTexId, inst.SkillIcon);
                inst.HeroMpb.SetFloat(OverlayStrengthId, 0.92f);
                inst.HeroMpb.SetVector(OverlayRectId, new Vector4(0.24f, 0.28f, 0.52f, 0.44f));
            }
            else
            {
                inst.HeroMpb.SetFloat(OverlayStrengthId, 0f);
            }
            inst.HeroMpb.SetVector(TearMaskId, new Vector4(Mathf.Lerp(0.35f, 1.0f, tearGrow), 0.0f, 0.15f, 0.0f));
            inst.HeroMpb.SetFloat(TearAmpId, Mathf.Lerp(0.05f, 0.12f, tearGrow));
            inst.HeroMpb.SetFloat(TearSeedId, 3.41f);
            inst.HeroMpb.SetFloat(SpineAOId, 0.12f);
            inst.HeroMpb.SetFloat(BorderInkId, 0.022f);
            inst.HeroMpb.SetFloat(WriteProgressId, Mathf.Lerp(0.15f, 1.35f, Mathf.Clamp01(elapsed / releaseTime)));
            inst.HeroMpb.SetFloat(GlowStrengthId, glowStrength);
            inst.HeroMpb.SetFloat(PhaseId, clock);
            inst.HeroMpb.SetFloat(AlphaId, endFade);
            inst.HeroMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
            inst.HeroPageRenderer.SetPropertyBlock(inst.HeroMpb);

            // 2. Jagged torn stub left behind on the victim's face-book!
            float stubFade = elapsed > releaseTime ? 1f - Mathf.SmoothStep(0.1f, 0.55f, fall01) : 1f;
            float stubVis = Mathf.SmoothStep(0.55f, 1.0f, strain01) * stubFade;
            inst.StubRenderer.enabled = stubVis > 0.01f;
            if (inst.StubRenderer.enabled)
            {
                inst.StubTr.position = seamWorld + dir * 0.03f;
                inst.StubTr.rotation = Quaternion.LookRotation(inst.VictimFwd, Vector3.up) * Quaternion.Euler(0f, -38f, 0f);
                DeformFanPageMesh(inst.StubMesh, 0.16f, 0.30f, 1f, 0.025f, clock * 3f);
                if (pageTex1 != null) inst.StubMpb.SetTexture(MainTexId, pageTex1);
                inst.StubMpb.SetVector(TearMaskId, new Vector4(0f, 1.0f, 0f, 0f)); // jagged RIGHT edge!
                inst.StubMpb.SetFloat(TearAmpId, 0.28f);
                inst.StubMpb.SetFloat(TearSeedId, 3.41f);
                inst.StubMpb.SetFloat(SpineAOId, 0.30f);
                inst.StubMpb.SetFloat(GlowStrengthId, 0.95f * (1f - hold01 * 0.45f));
                inst.StubMpb.SetFloat(AlphaId, stubVis);
                inst.StubMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                inst.StubRenderer.SetPropertyBlock(inst.StubMpb);
            }

            // 3. Glowing jagged perforation seam ripping progressively during slow tear + snapping flash at tearDur!
            float perfAlpha = elapsed < tearDur
                ? Mathf.SmoothStep(0.05f, 0.90f, strain01) * 1.45f
                : Mathf.Exp(-Mathf.Pow((elapsed - tearDur) / 0.11f, 2f)) * 1.65f;
            inst.PerfRenderer.enabled = perfAlpha > 0.02f;
            if (inst.PerfRenderer.enabled)
            {
                Vector3 seamMid = Vector3.Lerp(seamWorld, pagePos, 0.48f);
                inst.PerfTr.position = seamMid;
                Vector3 spanDir = (pagePos - seamWorld);
                if (spanDir.sqrMagnitude < 1e-4f) spanDir = dir;
                else spanDir.Normalize();
                inst.PerfTr.rotation = Quaternion.LookRotation(side, Vector3.Cross(side, spanDir));
                float spanLen = Mathf.Clamp((pagePos - seamWorld).magnitude, 0.26f, 1.15f);
                inst.PerfTr.localScale = new Vector3(0.30f, spanLen * 0.98f, 1f);
                if (trailTex != null) inst.PerfMpb.SetTexture(MainTexId, trailTex);
                inst.PerfMpb.SetColor(ColorId, new Color(0.55f, 2.55f, 1.35f, 1f));
                inst.PerfMpb.SetColor(SecondaryColorId, new Color(2.45f, 1.90f, 0.42f, 1f));
                inst.PerfMpb.SetFloat(RevealId, Mathf.Lerp(0.18f, 1.25f, strain01));
                inst.PerfMpb.SetFloat(RadialFadeId, 1.0f);
                inst.PerfMpb.SetFloat(PhaseId, clock);
                inst.PerfMpb.SetFloat(AlphaId, perfAlpha);
                inst.PerfMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
                inst.PerfRenderer.SetPropertyBlock(inst.PerfMpb);
            }
        }

        void UpdateOverheadPage(OverheadPageInstance inst, Camera cam)
        {
            Vector3 anchor = inst.FollowTarget != null
                ? inst.FollowTarget.TransformPoint(inst.LocalOffset)
                : inst.FallbackWorldPos;
            float bob = Mathf.Sin(clock * 2.6f + inst.Seed) * 0.055f;
            inst.Root.transform.position = anchor + Vector3.up * bob;

            // Gently face the camera (mostly Y-billboard with subtle stylized tilt so it feels 3D, not flat UI)
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - inst.Root.transform.position;
                Vector3 flat = new Vector3(toCam.x, 0f, toCam.z);
                if (flat.sqrMagnitude > 1e-4f)
                {
                    Quaternion yaw = Quaternion.LookRotation(-flat.normalized, Vector3.up);
                    float swayRoll = Mathf.Sin(clock * 2.1f + inst.Seed) * 4.5f;
                    inst.PageTr.rotation = yaw * Quaternion.Euler(-12f, 0f, swayRoll);
                }
            }

            float write01 = inst.ManualWrite01 >= 0f
                ? inst.ManualWrite01
                : Mathf.Lerp(0.05f, 1.35f, Mathf.Clamp01(inst.Elapsed / 0.65f));
            float fade = 1f;
            if (inst.ManualWrite01 < 0f)
            {
                float remain = inst.Duration - inst.Elapsed;
                if (remain < 0.30f) fade = Mathf.Clamp01(remain / 0.30f);
            }

            DeformCenteredWavePage(inst.PageMesh, inst.Width, inst.Height, 0.052f, clock * 3.4f + inst.Seed, 0.45f);

            var tex = pageTex2 != null ? pageTex2 : pageTex1;
            if (tex != null) inst.PageMpb.SetTexture(MainTexId, tex);
            if (inst.RuleIcon != null)
            {
                inst.PageMpb.SetTexture(OverlayTexId, inst.RuleIcon);
                inst.PageMpb.SetFloat(OverlayStrengthId, 0.85f);
                inst.PageMpb.SetVector(OverlayRectId, new Vector4(0.24f, 0.10f, 0.52f, 0.34f));
            }
            else
            {
                inst.PageMpb.SetFloat(OverlayStrengthId, 0f);
            }
            // Jagged torn left & top edges -> unmistakably a ripped Heaven's Door manga page!
            inst.PageMpb.SetVector(TearMaskId, new Vector4(0.95f, 0.0f, 0.80f, 0.0f));
            inst.PageMpb.SetFloat(TearAmpId, 0.095f);
            inst.PageMpb.SetFloat(TearSeedId, inst.Seed);
            inst.PageMpb.SetFloat(SpineAOId, 0.08f);
            inst.PageMpb.SetFloat(BorderInkId, 0.024f);
            inst.PageMpb.SetFloat(WriteProgressId, write01);
            inst.PageMpb.SetFloat(GlowStrengthId, 0.55f);
            inst.PageMpb.SetFloat(PhaseId, clock);
            inst.PageMpb.SetFloat(AlphaId, fade);
            inst.PageMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
            inst.PageRenderer.SetPropertyBlock(inst.PageMpb);

            // Soft radial Heaven's Door emerald-gold halo behind floating page (zero quad borders!)
            if (particleTex != null) inst.HaloMpb.SetTexture(MainTexId, particleTex);
            inst.HaloMpb.SetColor(ColorId, new Color(0.38f, 1.75f, 0.92f, 1f));
            inst.HaloMpb.SetColor(SecondaryColorId, new Color(1.90f, 1.50f, 0.32f, 1f));
            inst.HaloMpb.SetFloat(RevealId, 1.2f);
            inst.HaloMpb.SetFloat(RadialFadeId, 1.0f);
            inst.HaloMpb.SetFloat(PhaseId, clock);
            inst.HaloMpb.SetFloat(AlphaId, fade * (0.48f + 0.12f * Mathf.Sin(clock * 3.5f)));
            inst.HaloMpb.SetFloat(IgnoreFowId, IgnoreFow ? 1f : 0f);
            inst.HaloRenderer.SetPropertyBlock(inst.HaloMpb);

            // Orbiting miniature paper scraps gently circling below the floating page
            for (int i = 0; i < inst.OrbitScraps.Count; i++)
            {
                float ang = clock * 1.4f + i * (Mathf.PI * 2f / inst.OrbitScraps.Count) + inst.Seed;
                float r = 0.34f + 0.06f * Mathf.Sin(ang * 2f);
                float y = -0.34f + 0.12f * Mathf.Sin(clock * 2.2f + i * 1.3f);
                var tr = inst.OrbitScraps[i];
                tr.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                tr.localRotation = Quaternion.Euler(clock * 45f + i * 60f, ang * Mathf.Rad2Deg, Mathf.Sin(clock * 3f + i) * 35f);
                float sc = 0.068f + (i % 2) * 0.024f;
                tr.localScale = new Vector3(sc, sc * 1.3f, 1f);
            }
        }

        // =====================================================================
        // MESH BUILDERS & PROCEDURAL PAPER DEFORMERS
        // =====================================================================
        static Mesh BuildUnitQuad()
        {
            var m = new Mesh { name = "RohanUnitQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh flyingPage;
        static Material flyingPageMaterial;
        static MaterialPropertyBlock flyingPageInk;

        internal static void DrawFlyingPage(Vector3 position, Quaternion facing, float elapsed)
        {
            float phase = elapsed * 22f;
            RohanInkStrokes.DrawTrail(position, facing, 1.65f * Mathf.Clamp01(elapsed / 0.11f), gold: false);
            var rotation = facing * Quaternion.Euler(82f + 12f * Mathf.Cos(phase), 0f, 19f * Mathf.Sin(phase))
                * Quaternion.AngleAxis(elapsed * 450f, Vector3.forward);
            DrawSheet(position, rotation, 1f, 0.5f + 0.38f * Mathf.Sin(phase * 0.5f));
        }

        internal static void DrawSheet(Vector3 position, Quaternion rotation, float scale, float writeProgress)
        {
            if (scale <= 0.01f) return;
            if (flyingPageMaterial == null)
                flyingPageMaterial = Resources.Load<Material>("Vfx/RohanMangaPageRef");
            if (flyingPageMaterial == null) return;
            if (flyingPage == null)
            {
                flyingPage = BuildCurvedPageMesh(8, 10);
                flyingPage.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                DeformCenteredWavePage(flyingPage, 0.83f, 1.15f, 0.18f, 0.5f, 0.75f);
                flyingPageInk = new MaterialPropertyBlock();
                flyingPageInk.SetFloat(SpineAOId, 0f);
                flyingPageInk.SetFloat(PageMarginId, 0.06f);
                flyingPageInk.SetFloat(GlowStrengthId, 1.3f);
            }

            flyingPageInk.SetFloat(WriteProgressId, writeProgress);
            var settings = new RenderParams(flyingPageMaterial)
            {
                matProps = flyingPageInk,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(settings, flyingPage, 0, Matrix4x4.TRS(position, rotation, Vector3.one * scale));
        }

        internal static void DrawPaperStack(Vector3 groundPos, float yawRad, float elapsed, float remaining, float totalDuration)
        {
            if (remaining <= 0f) return;
            float appear = Mathf.Clamp01(elapsed / 0.14f);
            float pop = appear < 1f ? 0.65f + 0.35f * (1f - (1f - appear) * (1f - appear)) : 1f;
            float fade = remaining < 0.5f ? Mathf.Clamp01(remaining / 0.5f) : 1f;
            float baseScale = 0.88f * pop * (0.45f + 0.55f * fade);
            if (baseScale <= 0.02f) return;

            float baseYawDeg = -yawRad * Mathf.Rad2Deg + 90f;
            const int layers = 8;
            for (int i = 0; i < layers; i++)
            {
                float frac = i / (float)(layers - 1);
                bool top = i >= layers - 2;
                float flutter = top ? Mathf.Sin(elapsed * (3.6f + i * 0.45f) + i * 1.9f) : 0f;
                float fanYaw = baseYawDeg + ((i % 2 == 0 ? 1f : -1f) * (3.5f + i * 2.2f)) + flutter * 4.5f;
                float pitch = 88f - frac * 4f - (top ? Mathf.Abs(flutter) * 7.5f : 0f);
                float roll = (i - 3.5f) * 1.4f + flutter * 5f;
                float yOff = 0.045f + i * 0.028f + (top ? Mathf.Max(0f, flutter) * 0.035f : 0f);
                float xzJitter = (i - 3.5f) * 0.012f;
                var pos = groundPos + new Vector3(
                    Mathf.Cos(fanYaw * Mathf.Deg2Rad) * xzJitter,
                    yOff,
                    Mathf.Sin(fanYaw * Mathf.Deg2Rad) * xzJitter);
                var rot = Quaternion.Euler(pitch, fanYaw, roll);
                float write = top ? 0.48f + 0.36f * Mathf.Sin(elapsed * 4.2f + i) : 0.20f + frac * 0.22f;
                DrawSheet(pos, rot, baseScale * (1f - frac * 0.04f), write);
            }
        }

        static Mesh BuildCurvedPageMesh(int cols, int rows)
        {
            var m = new Mesh { name = "RohanCurvedPage" };
            m.MarkDynamic();
            int vc = (cols + 1) * (rows + 1);
            var verts = new Vector3[vc];
            var uvs = new Vector2[vc];
            var colsArr = new Color[vc];
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    int idx = r * (cols + 1) + c;
                    verts[idx] = new Vector3(u, v - 0.5f, 0f);
                    uvs[idx] = new Vector2(u, v);
                    colsArr[idx] = Color.white;
                }
            }
            var tris = new int[cols * rows * 6];
            int ti = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c;
                    int b = a + 1;
                    int d = a + (cols + 1);
                    int e = d + 1;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = e;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = colsArr;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        // Anatomically tapered curved face-paper mask (turns front of head into white book spread with center V-gutter)
        static void UpdateFacePaperMaskMesh(Mesh mesh, float width, float height, float frontZ, float cheekWrapDepth)
        {
            var uvs = mesh.uv;
            var verts = new Vector3[uvs.Length];
            var cols = new Color[uvs.Length];
            for (int i = 0; i < uvs.Length; i++)
            {
                float u = uvs[i].x; // 0..1 left-to-right across face
                float v = uvs[i].y; // 0..1 chin-to-forehead
                float s = (u - 0.5f) * 2f; // -1..+1
                float absS = Mathf.Abs(s);

                // Subtle human jaw/chin taper at bottom & temple curve at top
                float chinTaper = Mathf.Lerp(0.76f, 1.0f, Mathf.SmoothStep(0f, 0.42f, v));
                float browTaper = Mathf.Lerp(1.0f, 0.90f, Mathf.SmoothStep(0.75f, 1.0f, v));
                float x = s * (width * 0.5f) * chinTaper * browTaper;

                // Cylindrical cheek wrap around the head + recessed center V-gutter along nose bridge!
                float wrapBack = (absS * absS) * cheekWrapDepth;
                float centerGutter = Mathf.Exp(-absS * 9.0f) * 0.016f;
                float browChinCurve = Mathf.Pow((v - 0.5f) * 2f, 2f) * 0.018f;
                float z = frontZ - wrapBack - centerGutter - browChinCurve;
                float y = (v - 0.5f) * height;
                verts[i] = new Vector3(x, y, z);

                // Vertex AO darkens the central V-gutter crease so the face split reads with deep book-binding contrast!
                float gutterShade = Mathf.Lerp(0.52f, 1.0f, Mathf.SmoothStep(0f, 0.24f, absS));
                cols[i] = new Color(gutterShade, gutterShade, gutterShade, 1f);
            }
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // Open-book gull-wing page curve (⌒_⌒): steep climb out of central spine gutter (u=0),
        // smooth convex book arch across the middle of the page, gentle settle toward the outer edge (u=1)!
        static void DeformOpenBookSpreadLeafMesh(Mesh mesh, float width, float height, float sideSign,
            float archAmp, float phase, float flexScale)
        {
            var uvs = mesh.uv;
            var verts = new Vector3[uvs.Length];
            for (int i = 0; i < uvs.Length; i++)
            {
                float u = uvs[i].x; // 0 = center book gutter (nose line), 1 = outer page edge
                float v = uvs[i].y; // 0 = bottom, 1 = top
                float x = sideSign * u * width;
                // pow(u, 0.68) creates a steep, unmistakable book-binding valley at u=0 and a lush convex page crown!
                float gullWing = Mathf.Sin(Mathf.Pow(Mathf.Clamp01(u), 0.68f) * Mathf.PI) * archAmp;
                // Slight graceful corner-tip curl on the live top page
                float tipLift = Mathf.Pow(u, 2.5f) * Mathf.Pow((v - 0.5f) * 2f, 2f) * (archAmp * 0.25f) * flexScale;
                float wave = Mathf.Sin(phase + u * 3.6f + v * 2.2f) * (archAmp * 0.08f) * u * flexScale;
                float z = gullWing + tipLift + wave;
                float y = (v - 0.5f) * height;
                verts[i] = new Vector3(x, y, z);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // Hinge at u=0, fan outward along sideSign * X with graceful manga S-curve bend (used for torn stub)
        static void DeformFanPageMesh(Mesh mesh, float width, float height, float sideSign, float curlAmp, float phase)
        {
            var uvs = mesh.uv;
            var verts = new Vector3[uvs.Length];
            for (int i = 0; i < uvs.Length; i++)
            {
                float u = uvs[i].x;
                float v = uvs[i].y;
                float x = sideSign * u * width;
                // Gentle arched book-page curve + corner tip peel + light flutter wave
                float arch = Mathf.Sin(u * Mathf.PI) * curlAmp;
                float tipPeel = u * u * (-curlAmp * 0.45f) + Mathf.Pow(u, 2.2f) * Mathf.Abs(v - 0.5f) * curlAmp * 0.9f;
                float wave = Mathf.Sin(phase + u * 4.5f + v * 2.2f) * (curlAmp * 0.14f) * u;
                float z = arch + tipPeel + wave;
                float y = (v - 0.5f) * height;
                verts[i] = new Vector3(x, y, z);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // Centered curved floating/ripped manga page with natural corner curl & flutter wave
        static void DeformCenteredWavePage(Mesh mesh, float width, float height, float curlAmp, float phase, float whipBias)
        {
            var uvs = mesh.uv;
            var verts = new Vector3[uvs.Length];
            for (int i = 0; i < uvs.Length; i++)
            {
                float u = uvs[i].x;
                float v = uvs[i].y;
                float cx = u - 0.5f;
                float cy = v - 0.5f;
                float x = cx * width;
                float y = cy * height;
                // Diagonal manga curl + cloth flutter ripple
                float diagCurl = (cx * cx * 1.4f + cy * cy * 0.65f + cx * cy * 0.9f) * curlAmp;
                float wave = Mathf.Sin(phase + u * 5.2f + v * 3.1f) * curlAmp * 0.38f * (0.35f + whipBias * u);
                float z = diagCurl + wave;
                verts[i] = new Vector3(x, y, z);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // =====================================================================
        // BONE / ANCHOR RESOLVERS (works on ANY hero FBX in the roster!)
        // =====================================================================
        static Transform ResolveHeadAnchor(Transform root, out Vector3 localOffset, out Vector3 worldPos)
        {
            localOffset = Vector3.zero;
            if (root == null) { worldPos = Vector3.up * 1.6f; return null; }

            var b = ComputeBounds(root);
            float boundsH = Mathf.Max(0.4f, b.max.y - root.position.y);
            float minHeadY = root.position.y + Mathf.Max(0.25f, boundsH * 0.42f);

            var all = root.GetComponentsInChildren<Transform>(true);
            Transform headRef = FindHeadCandidate(all, minHeadY, "Head Ref");
            Transform headBone = FindHeadCandidate(all, minHeadY,
                "Bip001 Head", "Bip01 Head", "mixamorig:Head", "head", "G_Head_Attach");

            // Some models (e.g. Li Shuwen) place "Head Ref" at the top crown/hair (> 0.16 m above the actual head bone).
            // When both exist and Head Ref sits abnormally high above the head bone, anchor to the head bone instead.
            Transform best = headRef;
            bool replacedHighRef = false;
            if (best != null && headBone != null && best != headBone
                && (best.position.y - headBone.position.y) > 0.16f)
            {
                best = headBone;
                replacedHighRef = true;
            }
            if (best == null)
                best = headBone;
            if (best == null)
                best = ResolveGenericHeadBone(root, all, minHeadY);

            if (best != null)
            {
                // Attachment nodes ("Head Ref" or leaf head tips with childCount == 0) already sit at face center;
                // rigged skeleton neck-base "Head" bones (childCount > 0) need an upward lift to the nose bridge.
                bool isAttachment = best.name.IndexOf("ref", StringComparison.OrdinalIgnoreCase) >= 0 || best.childCount == 0;
                Vector3 fwdFlat = new Vector3(root.forward.x, 0f, root.forward.z);
                if (fwdFlat.sqrMagnitude > 1e-4f) fwdFlat.Normalize();
                else fwdFlat = Vector3.forward;

                if (isAttachment)
                {
                    worldPos = best.position;
                    // Forward-leaning models with a mouth/breath attachment below the forehead anchor (e.g. crouched stance)
                    // need a slight downward + forward shift so overhanging bangs never pierce the center book spine.
                    Transform breath = FindHeadCandidate(all, minHeadY, "attach_breath");
                    if (breath != null && breath != best
                        && best.position.y - breath.position.y > 0.04f
                        && best.position.y - breath.position.y < 0.22f
                        && Vector3.Distance(best.position, breath.position) < 0.28f)
                    {
                        worldPos = Vector3.Lerp(best.position, breath.position, 0.42f) + fwdFlat * 0.055f;
                    }
                }
                else if (TryResolveEyeFaceCenter(best, out Vector3 eyeCenter, out bool hasHat))
                {
                    // Models with eye bones & a tall hat (e.g. Billy) should center on the nose bridge below the brim
                    // rather than using hat-inflated renderer bounds.
                    worldPos = eyeCenter - Vector3.up * 0.026f + fwdFlat * (hasHat ? 0.042f : 0.015f);
                }
                else
                {
                    float liftY = Mathf.Clamp((b.max.y - best.position.y) * 0.37f, 0.065f, 0.115f);
                    worldPos = best.position + Vector3.up * liftY + (replacedHighRef ? fwdFlat * 0.032f : Vector3.zero);
                }

                localOffset = best.InverseTransformPoint(worldPos);
                return best;
            }
            worldPos = new Vector3(b.center.x, b.max.y - 0.16f, b.center.z);
            localOffset = root.InverseTransformPoint(worldPos);
            return root;
        }

        static bool IsValidHeadCandidate(Transform t, float minHeadY)
        {
            if (t == null) return false;
            if (t.position.y < minHeadY) return false;
            // Never match "overhead" / "overhead ref" anchors as a face anchor!
            if (t.name.IndexOf("overhead", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        static Transform FindHeadCandidate(Transform[] all, float minHeadY, params string[] keys)
        {
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.Equals(key, StringComparison.OrdinalIgnoreCase) && IsValidHeadCandidate(all[i], minHeadY))
                        return all[i];
                }
            }
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0 && IsValidHeadCandidate(all[i], minHeadY))
                        return all[i];
                }
            }
            return null;
        }

        /// <summary>
        /// Resolves the head bone on generic-numbered skeletons (e.g. WC3 imports using <c>bone_000..bone_040</c>)
        /// in static bind-pose space so the resolved bone is identical regardless of the active animation pose.
        /// </summary>
        static Transform ResolveGenericHeadBone(Transform root, Transform[] all, float minHeadY)
        {
            Transform nameTarget = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name.Equals("Name_Target", StringComparison.OrdinalIgnoreCase))
                {
                    nameTarget = all[i];
                    break;
                }
            }

            Transform bestBone = null;
            float bestScore = float.MaxValue;
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;

            for (int s = 0; s < smrs.Length; s++)
            {
                var smr = smrs[s];
                if (smr == null || smr.sharedMesh == null) continue;
                var bones = smr.bones;
                var bindposes = smr.sharedMesh.bindposes;
                int count = Mathf.Min(bones.Length, bindposes.Length);
                Matrix4x4 smrToRoot = worldToRoot * smr.transform.localToWorldMatrix;

                for (int i = 0; i < count; i++)
                {
                    var bone = bones[i];
                    if (bone == null || !IsValidHeadCandidate(bone, minHeadY)) continue;
                    string bn = bone.name;
                    if (bn.IndexOf("attach", StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("sword", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    Matrix4x4 inv = bindposes[i].inverse;
                    Vector3 bindInRoot = smrToRoot.MultiplyPoint3x4(new Vector3(inv.m03, inv.m13, inv.m23));

                    float score;
                    if (nameTarget != null)
                    {
                        score = Vector3.Distance(bindInRoot, nameTarget.localPosition);
                    }
                    else
                    {
                        // Without Name_Target, prefer the highest centerline bone in static bind pose.
                        if (Mathf.Abs(bindInRoot.x) > 0.22f) continue;
                        score = -bindInRoot.y + Mathf.Abs(bindInRoot.x) * 2.0f;
                    }

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestBone = bone;
                    }
                }
            }

            // If the closest skinned bone is the neck/head base with a single leaf head-tip child above it
            // (e.g. bone_005 -> bone_006 on Ikki, bone_008 -> bone_009 on LenCat), step to that face-center tip.
            if (bestBone != null && bestBone.childCount == 1)
            {
                var tip = bestBone.GetChild(0);
                if (tip != null && tip.childCount == 0 && tip.position.y >= bestBone.position.y - 0.02f
                    && tip.name.IndexOf("attach", StringComparison.OrdinalIgnoreCase) < 0
                    && tip.name.IndexOf("overhead", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return tip;
                }
            }
            return bestBone;
        }

        static bool TryResolveEyeFaceCenter(Transform headBone, out Vector3 eyeCenter, out bool hasHat)
        {
            eyeCenter = Vector3.zero;
            hasHat = false;
            if (headBone == null) return false;
            Transform eyeL = null, eyeR = null;
            var children = headBone.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                string n = children[i].name;
                if (n.Equals("Hat", StringComparison.OrdinalIgnoreCase)) hasHat = true;
                else if (n.Equals("Eyes.L", StringComparison.OrdinalIgnoreCase) || n.Equals("attach_left_eye", StringComparison.OrdinalIgnoreCase)) eyeL = children[i];
                else if (n.Equals("Eyes.R", StringComparison.OrdinalIgnoreCase) || n.Equals("attach_right_eye", StringComparison.OrdinalIgnoreCase)) eyeR = children[i];
            }
            if (eyeL != null && eyeR != null)
            {
                eyeCenter = (eyeL.position + eyeR.position) * 0.5f;
                return true;
            }
            return false;
        }

        static Transform ResolveOverheadAnchor(Transform root, out Vector3 localOffset, out Vector3 worldPos)
        {
            localOffset = Vector3.zero;
            if (root == null) { worldPos = Vector3.up * 2.4f; return null; }

            var b = ComputeBounds(root);
            worldPos = new Vector3(b.center.x, b.max.y + 0.52f, b.center.z);
            localOffset = root.InverseTransformPoint(worldPos);
            return root;
        }

        static Transform ResolveHandAnchor(Transform root, out Vector3 worldPos)
        {
            if (root == null) { worldPos = Vector3.up * 1.3f; return null; }
            Transform best = FindChildByNames(root, "Hand Left Ref", "l hand", "LeftHand", "Hand Right Ref", "r hand", "RightHand");
            if (best != null)
            {
                worldPos = best.position;
                return best;
            }
            worldPos = root.position + Vector3.up * 1.35f + root.forward * 0.45f;
            return null;
        }

        static Transform FindChildByNames(Transform root, params string[] keys)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.Equals(key, StringComparison.OrdinalIgnoreCase))
                        return all[i];
                }
            }
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                        return all[i];
                }
            }
            return null;
        }

        static Bounds ComputeBounds(Transform root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(root.position + Vector3.up, Vector3.one * 0.5f);
            bool init = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (!rends[i].enabled) continue;
                if (rends[i] is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                if (!init) { b = rends[i].bounds; init = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            return b;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        void DestroyFaceBook(FaceBookInstance fb)
        {
            DestroyObj(fb.SpineMesh);
            for (int i = 0; i < fb.Leaves.Count; i++) DestroyObj(fb.Leaves[i].Mesh);
            DestroyObj(fb.Root);
        }

        void DestroyPageRip(PageRipInstance rip)
        {
            DestroyObj(rip.HeroPageMesh);
            DestroyObj(rip.StubMesh);
            DestroyObj(rip.PerfMesh);
            DestroyObj(rip.Root);
        }

        void DestroyOverheadPage(OverheadPageInstance ov)
        {
            DestroyObj(ov.PageMesh);
            DestroyObj(ov.Root);
        }

        static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
