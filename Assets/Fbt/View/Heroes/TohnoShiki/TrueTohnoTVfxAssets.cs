using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Shared procedural 3D meshes (Fresnel sphere, tapered crescent arc, elongated slash blades,
    /// arched 3D blood spray sheet, grounded directional splatter quad), cached arterial blood textures
    /// (<see cref="HudAssets.LoadTexture"/>), procedural Death-Line web &amp; wind-smoke textures, and depth-ordered
    /// URP materials for <see cref="TrueTohnoTView"/>.
    /// Procedural assets are disposed cleanly on editor assembly reload and <see cref="UnitViews.OnDestroy"/>.
    /// </summary>
    internal static class TrueTohnoTVfxAssets
    {
        const string ShaderName = "Fbt/TrueTohnoTVfx";
        const int TexSize = 512;

        const string BloodFanTexPath = "vfx/materials/particle/blood_decal/blood_splatter4_desat_8a68ed98_trans";
        const string BloodJetTexPath = "vfx/materials/particle/blood_decal/blood_splatter2_691d8528_trans";
        const string BloodDecalTexPath = "vfx/materials/particle/blood_decal/blood_decal";

        static readonly int WebTexId = Shader.PropertyToID("_WebTex");
        static readonly int CrackTexId = Shader.PropertyToID("_CrackTex");
        static readonly int BloodFanTexId = Shader.PropertyToID("_BloodFanTex");
        static readonly int BloodJetTexId = Shader.PropertyToID("_BloodJetTex");
        static readonly int BloodDecalTexId = Shader.PropertyToID("_BloodDecalTex");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int PassKindId = Shader.PropertyToID("_PassKind");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        static readonly int CullModeId = Shader.PropertyToID("_CullMode");

        static bool reloadHookRegistered;

        public static Mesh QuadMesh { get; private set; }
        public static Mesh SphereMesh { get; private set; }
        public static Mesh ArcRibbonMesh { get; private set; }
        public static Mesh SlashBladeMesh { get; private set; }
        public static Mesh BloodSpraySheetMesh { get; private set; }
        public static Mesh GroundSplatterMesh { get; private set; }

        public static Texture2D DeathLineWebTex { get; private set; }
        public static Texture2D CrackAndWindTex { get; private set; }

        // Asset-owned textures cached via HudAssets (never destroyed by Dispose).
        public static Texture2D BloodFanTex { get; private set; }
        public static Texture2D BloodJetTex { get; private set; }
        public static Texture2D BloodDecalTex { get; private set; }

        /// <summary>Soft ground stage contrast pool (SrcAlpha, ZTest LEqual, Queue 3040).</summary>
        public static Material BackdropAlphaMat { get; private set; }
        /// <summary>Grounded directional arterial blood splatter on pavement (SrcAlpha, ZTest LEqual, Queue 3044).</summary>
        public static Material GroundBloodAlphaMat { get; private set; }
        /// <summary>Deep indigo/obsidian-crimson Death-Line &amp; 3D arc backing (SrcAlpha, ZTest LEqual, Queue 3048).</summary>
        public static Material WebBackingAlphaMat { get; private set; }
        /// <summary>Depth-tested 3D enemy blood spray sheets, whip-jets, droplets &amp; mist (SrcAlpha, ZTest LEqual, Queue 3052).</summary>
        public static Material WorldBloodAlphaMat { get; private set; }
        /// <summary>World-depth additive HDR (floor Death-Line crimson veins, 3D trajectory arcs; One/One, ZTest LEqual, Queue 3056).</summary>
        public static Material AdditiveWorldMat { get; private set; }
        /// <summary>3D Fresnel Startup Dome (One/One, Cull Back, ZTest Always, Queue 3058 — zero floor clip).</summary>
        public static Material DomeOverlayMat { get; private set; }
        /// <summary>Dark-crimson alpha backing strictly beneath Hit 7 Crimson X arms so sunlit tile never washes X to salmon (SrcAlpha, ZTest Always, Queue 3060).</summary>
        public static Material OverlayBackingAlphaMat { get; private set; }
        /// <summary>Foreground unclipped HDR light cuts (star glint, slashes, thrust spear, Crimson X &amp; blue cut; One/One, ZTest Always, Queue 3062).</summary>
        public static Material AdditiveOverlayMat { get; private set; }

        public static bool EnsureReady()
        {
            if (!reloadHookRegistered)
            {
                reloadHookRegistered = true;
#if UNITY_EDITOR
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
            }

            if (QuadMesh == null) QuadMesh = BuildQuadMesh();
            if (SphereMesh == null) SphereMesh = BuildSphereMesh(32, 18);
            if (ArcRibbonMesh == null) ArcRibbonMesh = BuildArcRibbonMesh(40, 225f);
            if (SlashBladeMesh == null) SlashBladeMesh = BuildSlashBladeMesh(20);
            if (BloodSpraySheetMesh == null) BloodSpraySheetMesh = BuildBloodSpraySheetMesh(16);
            if (GroundSplatterMesh == null) GroundSplatterMesh = BuildGroundSplatterMesh();

            if (DeathLineWebTex == null) DeathLineWebTex = BuildDeathLineWebTexture(TexSize);
            if (CrackAndWindTex == null) CrackAndWindTex = BuildWindAndStreakTexture(TexSize);

            if (BloodFanTex == null) BloodFanTex = HudAssets.LoadTexture(BloodFanTexPath);
            if (BloodJetTex == null) BloodJetTex = HudAssets.LoadTexture(BloodJetTexPath);
            if (BloodDecalTex == null) BloodDecalTex = HudAssets.LoadTexture(BloodDecalTexPath);

            if (BackdropAlphaMat == null || GroundBloodAlphaMat == null || WebBackingAlphaMat == null
                || WorldBloodAlphaMat == null || AdditiveWorldMat == null || DomeOverlayMat == null
                || OverlayBackingAlphaMat == null || AdditiveOverlayMat == null)
            {
                var shader = ViewRuntimeUtils.ResolveShader("TrueTohnoTVfx", ShaderName);
                if (shader == null) return false;

                if (BackdropAlphaMat == null)
                    BackdropAlphaMat = CreateMat(shader, "TrueTohnoT_BackdropAlpha",
                        BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passKind: 1f, zTest: CompareFunction.LessEqual, cull: CullMode.Off, renderQueue: 3040);

                if (GroundBloodAlphaMat == null)
                    GroundBloodAlphaMat = CreateMat(shader, "TrueTohnoT_GroundBloodAlpha",
                        BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passKind: 1f, zTest: CompareFunction.LessEqual, cull: CullMode.Off, renderQueue: 3044);

                if (WebBackingAlphaMat == null)
                    WebBackingAlphaMat = CreateMat(shader, "TrueTohnoT_WebBackingAlpha",
                        BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passKind: 1f, zTest: CompareFunction.LessEqual, cull: CullMode.Off, renderQueue: 3048);

                if (WorldBloodAlphaMat == null)
                    WorldBloodAlphaMat = CreateMat(shader, "TrueTohnoT_WorldBloodAlpha",
                        BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passKind: 1f, zTest: CompareFunction.LessEqual, cull: CullMode.Off, renderQueue: 3052);

                if (AdditiveWorldMat == null)
                    AdditiveWorldMat = CreateMat(shader, "TrueTohnoT_AdditiveWorld",
                        BlendMode.One, BlendMode.One, passKind: 0f, zTest: CompareFunction.LessEqual, cull: CullMode.Off, renderQueue: 3056);

                if (DomeOverlayMat == null)
                    DomeOverlayMat = CreateMat(shader, "TrueTohnoT_DomeOverlay",
                        BlendMode.One, BlendMode.One, passKind: 0f, zTest: CompareFunction.Always, cull: CullMode.Back, renderQueue: 3058);

                if (OverlayBackingAlphaMat == null)
                    OverlayBackingAlphaMat = CreateMat(shader, "TrueTohnoT_OverlayBackingAlpha",
                        BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, passKind: 1f, zTest: CompareFunction.Always, cull: CullMode.Off, renderQueue: 3060);

                if (AdditiveOverlayMat == null)
                    AdditiveOverlayMat = CreateMat(shader, "TrueTohnoT_AdditiveOverlay",
                        BlendMode.One, BlendMode.One, passKind: 0f, zTest: CompareFunction.Always, cull: CullMode.Off, renderQueue: 3062);
            }

            return BackdropAlphaMat != null && GroundBloodAlphaMat != null && WebBackingAlphaMat != null
                && WorldBloodAlphaMat != null && AdditiveWorldMat != null && DomeOverlayMat != null
                && OverlayBackingAlphaMat != null && AdditiveOverlayMat != null;
        }

        static Material CreateMat(
            Shader shader,
            string name,
            BlendMode src,
            BlendMode dst,
            float passKind,
            CompareFunction zTest,
            CullMode cull,
            int renderQueue)
        {
            var m = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = renderQueue,
            };
            m.SetFloat(SrcBlendId, (float)src);
            m.SetFloat(DstBlendId, (float)dst);
            m.SetFloat(PassKindId, passKind);
            m.SetFloat(ZTestId, (float)zTest);
            m.SetFloat(CullModeId, (float)cull);
            m.SetTexture(WebTexId, DeathLineWebTex);
            m.SetTexture(CrackTexId, CrackAndWindTex);
            m.SetTexture(BloodFanTexId, BloodFanTex != null ? BloodFanTex : Texture2D.blackTexture);
            m.SetTexture(BloodJetTexId, BloodJetTex != null ? BloodJetTex : Texture2D.blackTexture);
            m.SetTexture(BloodDecalTexId, BloodDecalTex != null ? BloodDecalTex : Texture2D.blackTexture);
            return m;
        }

        public static void Dispose()
        {
            BackdropAlphaMat = DestroyAndNull(BackdropAlphaMat);
            GroundBloodAlphaMat = DestroyAndNull(GroundBloodAlphaMat);
            WebBackingAlphaMat = DestroyAndNull(WebBackingAlphaMat);
            WorldBloodAlphaMat = DestroyAndNull(WorldBloodAlphaMat);
            AdditiveWorldMat = DestroyAndNull(AdditiveWorldMat);
            DomeOverlayMat = DestroyAndNull(DomeOverlayMat);
            OverlayBackingAlphaMat = DestroyAndNull(OverlayBackingAlphaMat);
            AdditiveOverlayMat = DestroyAndNull(AdditiveOverlayMat);

            DeathLineWebTex = DestroyAndNull(DeathLineWebTex);
            CrackAndWindTex = DestroyAndNull(CrackAndWindTex);

            // HudAssets owns the loaded asset textures; just drop static refs.
            BloodFanTex = null;
            BloodJetTex = null;
            BloodDecalTex = null;

            QuadMesh = DestroyAndNull(QuadMesh);
            SphereMesh = DestroyAndNull(SphereMesh);
            ArcRibbonMesh = DestroyAndNull(ArcRibbonMesh);
            SlashBladeMesh = DestroyAndNull(SlashBladeMesh);
            BloodSpraySheetMesh = DestroyAndNull(BloodSpraySheetMesh);
            GroundSplatterMesh = DestroyAndNull(GroundSplatterMesh);
        }

        static T DestroyAndNull<T>(T obj) where T : Object
        {
            if (obj != null) ViewRuntimeUtils.DestroySafe(obj);
            return null;
        }

        // =========================================================================
        // Procedural 3D Meshes
        // =========================================================================

        static Mesh BuildQuadMesh()
        {
            var m = new Mesh { name = "TrueTohnoT_Quad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSphereMesh(int lonSegs, int latSegs)
        {
            int vertCount = (lonSegs + 1) * (latSegs + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[lonSegs * latSegs * 6];

            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = (float)lat / latSegs;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = (float)lon / lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    var n = new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta));
                    verts[vi] = n;
                    norms[vi] = n;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int row = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * row + lon;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            var m = new Mesh { name = "TrueTohnoT_Sphere", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildArcRibbonMesh(int segs, float sweepDeg)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];

            float sweepRad = sweepDeg * Mathf.Deg2Rad;
            float startRad = -sweepRad * 0.5f;

            for (int s = 0; s <= segs; s++)
            {
                float u = (float)s / segs;
                float ang = startRad + u * sweepRad;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);

                float bell = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                float halfW = 0.015f + 0.18f * Mathf.Pow(bell, 0.75f);
                float rIn = Mathf.Max(0.60f, 1.0f - halfW);
                float rOut = 1.0f + halfW * 0.65f;
                float yLift = bell * 0.14f;

                int i0 = s * 2;
                verts[i0] = new Vector3(ca * rIn, yLift * 0.5f, sa * rIn);
                verts[i0 + 1] = new Vector3(ca * rOut, yLift, sa * rOut);
                norms[i0] = Vector3.up;
                norms[i0 + 1] = Vector3.up;
                uvs[i0] = new Vector2(u, 0f);
                uvs[i0 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int a = s * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }

            var m = new Mesh { name = "TrueTohnoT_ArcRibbon", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSlashBladeMesh(int segs)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];

            for (int s = 0; s <= segs; s++)
            {
                float u = (float)s / segs;
                float x = u - 0.5f;
                int i0 = s * 2;
                verts[i0] = new Vector3(x, -0.5f, 0f);
                verts[i0 + 1] = new Vector3(x, 0.5f, 0f);
                norms[i0] = Vector3.back;
                norms[i0 + 1] = Vector3.back;
                uvs[i0] = new Vector2(u, 0f);
                uvs[i0 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int a = s * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }

            var m = new Mesh { name = "TrueTohnoT_SlashBlade", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Physically arched 3D parabolic arterial blood spray sheet anchored at the victim's wound (z = -0.10),
        /// rising naturally (+0.20 * scaleY ~ +0.6..0.8m) before driving straight forward and down along +Z (u = 0..1)
        /// so the spray follows Shiki's thrust axis cleanly without curving North like a floating umbrella.
        /// </summary>
        static Mesh BuildBloodSpraySheetMesh(int segs)
        {
            const int cols = 5;
            var verts = new Vector3[(segs + 1) * cols];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * (cols - 1) * 6];

            for (int s = 0; s <= segs; s++)
            {
                float u = (float)s / segs;
                float z = Mathf.Lerp(-0.10f, 1.0f, u);
                float halfW = Mathf.Lerp(0.12f, 0.48f, Mathf.Pow(u, 0.58f));
                float arcY = Mathf.Sin(Mathf.Pow(u, 0.80f) * Mathf.PI) * 0.20f - u * u * 0.16f;

                for (int c = 0; c < cols; c++)
                {
                    float v = (float)c / (cols - 1);
                    float lat = v * 2f - 1f;
                    float x = lat * halfW;
                    float cupY = (1f - lat * lat) * 0.08f * (0.30f + 0.70f * u);
                    int idx = s * cols + c;
                    verts[idx] = new Vector3(x, arcY + cupY, z);
                    norms[idx] = new Vector3(lat * 0.25f, 1f, -0.15f).normalized;
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = s * cols + c;
                    int b = a + 1;
                    int d = a + cols;
                    int e = d + 1;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = e;
                }
            }

            var m = new Mesh { name = "TrueTohnoT_BloodSpraySheet", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Flat XZ directional ground splatter quad anchored at the victim's boots (z = -0.18) and fanning along +Z
        /// (u = 0..1) so <c>Quaternion.LookRotation(fwdDir, Vector3.up)</c> aligns the arterial stain behind the victim.
        /// </summary>
        static Mesh BuildGroundSplatterMesh()
        {
            var m = new Mesh { name = "TrueTohnoT_GroundSplatter", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.18f),
                new Vector3( 0.5f, 0f, -0.18f),
                new Vector3( 0.5f, 0f,  1.00f),
                new Vector3(-0.5f, 0f,  1.00f),
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        // =========================================================================
        // Deterministic Procedural Textures (512x512)
        // =========================================================================

        struct Seg
        {
            public Vector2 A, B;
            public float Thick;
            public float D0, D1;
            public float HaloMul;
        }

        struct NodePt
        {
            public Vector2 P;
            public float Radius;
            public float Dist;
        }

        struct StreakStamp
        {
            public Vector2 Center;
            public Vector2 Dir;
            public float HalfLen;
            public float HalfWid;
            public float Weight;
        }

        /// <summary>
        /// Pre-bakes branching Tsukihime/MBTL Death Lines:
        /// R = jagged branching veins, G = tight round Death Point beads,
        /// B = deep indigo-blue contour flanking the veins, A = outward creep distance (0..1).
        /// </summary>
        static Texture2D BuildDeathLineWebTexture(int size)
        {
            var rng = new System.Random(19991229);
            float NextRange(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

            var segs = new List<Seg>(220);
            var nodes = new List<NodePt>(26);

            void TraceBranch(Vector2 start, float baseAng, int steps, float stepLen, float thick, float startDist, int depth)
            {
                var cur = start;
                float ang = baseAng;
                float d = startDist;

                for (int i = 0; i < steps; i++)
                {
                    float jitter = depth == 0 ? NextRange(-0.42f, 0.42f) : NextRange(-0.52f, 0.52f);
                    float outAng = Mathf.Atan2(cur.y, cur.x);
                    if (cur.sqrMagnitude > 0.02f && depth == 0)
                        ang = Mathf.LerpAngle(ang * Mathf.Rad2Deg, outAng * Mathf.Rad2Deg, 0.24f) * Mathf.Deg2Rad;
                    ang += jitter;

                    float len = stepLen * NextRange(0.76f, 1.28f);
                    var next = cur + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
                    if (next.magnitude > 0.96f)
                        next = next.normalized * 0.96f;

                    float nextD = Mathf.Clamp01(d + len * 0.92f);
                    float segThick = thick * Mathf.Lerp(1.0f, 0.44f, (float)i / Mathf.Max(1, steps));
                    segs.Add(new Seg
                    {
                        A = cur,
                        B = next,
                        Thick = segThick,
                        D0 = d,
                        D1 = nextD,
                        HaloMul = depth == 0 ? 3.8f : 3.0f,
                    });

                    if (depth <= 1 && i >= 1 && i < steps - 1 && rng.NextDouble() < (depth == 0 ? 0.30 : 0.16))
                    {
                        nodes.Add(new NodePt
                        {
                            P = next,
                            Radius = depth == 0 ? NextRange(0.013f, 0.020f) : NextRange(0.009f, 0.014f),
                            Dist = nextD,
                        });
                    }

                    if (depth < 2 && i >= 1 && i < steps - 1 && rng.NextDouble() < (depth == 0 ? 0.46 : 0.30))
                    {
                        float side = rng.NextDouble() < 0.5 ? 1f : -1f;
                        float forkAng = ang + side * NextRange(0.48f, 0.98f);
                        TraceBranch(next, forkAng, steps: depth == 0 ? rng.Next(4, 7) : rng.Next(2, 4),
                            stepLen: stepLen * 0.78f, thick: segThick * 0.72f, startDist: nextD, depth: depth + 1);
                    }

                    cur = next;
                    d = nextD;
                    if (cur.magnitude >= 0.955f) break;
                }
            }

            const int trunkCount = 9;
            for (int k = 0; k < trunkCount; k++)
            {
                float baseAng = (k / (float)trunkCount) * Mathf.PI * 2f + NextRange(-0.18f, 0.18f);
                TraceBranch(Vector2.zero, baseAng, steps: rng.Next(10, 14), stepLen: 0.095f, thick: 0.0056f, startDist: 0.0f, depth: 0);
            }

            nodes.Add(new NodePt { P = Vector2.zero, Radius = 0.026f, Dist = 0f });

            int total = size * size;
            var rBuf = new float[total];
            var gBuf = new float[total];
            var bBuf = new float[total];
            var aBuf = new float[total];
            for (int i = 0; i < total; i++) aBuf[i] = 1f;

            float invHalf = 2f / size;
            float half = size * 0.5f;

            for (int s = 0; s < segs.Count; s++)
            {
                var seg = segs[s];
                float pad = seg.Thick * seg.HaloMul * 2.8f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(seg.A.x, seg.B.x) - pad + 1f) * half), 0, size - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(seg.A.x, seg.B.x) + pad + 1f) * half), 0, size - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(seg.A.y, seg.B.y) - pad + 1f) * half), 0, size - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(seg.A.y, seg.B.y) + pad + 1f) * half), 0, size - 1);

                var ab = seg.B - seg.A;
                float abLenSq = Mathf.Max(1e-6f, ab.sqrMagnitude);
                float invHalo = 1f / Mathf.Max(0.004f, seg.Thick * seg.HaloMul);

                for (int y = y0; y <= y1; y++)
                {
                    float py = (y + 0.5f) * invHalf - 1f;
                    int rowIdx = y * size;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = (x + 0.5f) * invHalf - 1f;
                        float t = Mathf.Clamp01(((px - seg.A.x) * ab.x + (py - seg.A.y) * ab.y) / abLenSq);
                        float cx = seg.A.x + ab.x * t;
                        float cy = seg.A.y + ab.y * t;
                        float dist = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                        if (dist > pad) continue;

                        int idx = rowIdx + x;
                        float core = SmoothStep(seg.Thick * 1.40f, seg.Thick * 0.30f, dist)
                            + Mathf.Exp(-dist / (seg.Thick * 1.85f)) * 0.32f;
                        float halo = Mathf.Exp(-dist * invHalo);

                        if (core > rBuf[idx]) rBuf[idx] = Mathf.Min(1f, core);
                        if (halo > bBuf[idx]) bBuf[idx] = Mathf.Min(1f, halo);
                        if (halo > 0.10f)
                        {
                            float dAt = Mathf.Lerp(seg.D0, seg.D1, t);
                            if (dAt < aBuf[idx]) aBuf[idx] = dAt;
                        }
                    }
                }
            }

            for (int n = 0; n < nodes.Count; n++)
            {
                var pt = nodes[n];
                float pad = pt.Radius * 2.4f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((pt.P.x - pad + 1f) * half), 0, size - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((pt.P.x + pad + 1f) * half), 0, size - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((pt.P.y - pad + 1f) * half), 0, size - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((pt.P.y + pad + 1f) * half), 0, size - 1);

                for (int y = y0; y <= y1; y++)
                {
                    float py = (y + 0.5f) * invHalf - 1f;
                    int rowIdx = y * size;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = (x + 0.5f) * invHalf - 1f;
                        float dist = Mathf.Sqrt((px - pt.P.x) * (px - pt.P.x) + (py - pt.P.y) * (py - pt.P.y));
                        if (dist > pad) continue;

                        int idx = rowIdx + x;
                        float bead = SmoothStep(pt.Radius * 1.15f, pt.Radius * 0.45f, dist)
                            + Mathf.Exp(-dist / (pt.Radius * 1.10f)) * 0.32f;
                        float halo = Mathf.Exp(-dist / (pt.Radius * 1.75f)) * 0.72f;

                        if (bead > gBuf[idx]) gBuf[idx] = Mathf.Min(1f, bead);
                        if (halo > bBuf[idx]) bBuf[idx] = Mathf.Min(1f, halo);
                        if (pt.Dist < aBuf[idx]) aBuf[idx] = pt.Dist;
                    }
                }
            }

            return PackTexture("TrueTohnoT_DeathLineWebTex", size, rBuf, gBuf, bBuf, aBuf, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// Pre-bakes seamless procedural wind/dissolve/streak atlas:
        /// R = organic multi-scale blood mist/dissolve noise, G = fine cellular break-up noise,
        /// B = horizontal ragged speed/plasma streaks, A = continuous directionally streaked wind-smoke field.
        /// </summary>
        static Texture2D BuildWindAndStreakTexture(int size)
        {
            var rng = new System.Random(20210930);
            float NextRange(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

            int total = size * size;
            var rBuf = new float[total];
            var gBuf = new float[total];
            var bBuf = new float[total];
            var aBuf = new float[total];

            var streakList = new List<StreakStamp>(54);
            for (int k = 0; k < 54; k++)
            {
                streakList.Add(new StreakStamp
                {
                    Center = new Vector2(NextRange(-0.88f, 0.88f), NextRange(-0.85f, 0.85f)),
                    Dir = new Vector2(1f, NextRange(-0.07f, 0.07f)).normalized,
                    HalfLen = NextRange(0.22f, 0.55f),
                    HalfWid = NextRange(0.015f, 0.052f),
                    Weight = NextRange(0.45f, 1.0f),
                });
            }
            StampEllipses(bBuf, size, streakList);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                int rowIdx = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    // R: isotropic organic multi-octave fbm for liquid mist tearing & smooth erosion
                    float m1 = TileNoise2D(u * 4f, v * 4f, 4);
                    float m2 = TileNoise2D(u * 8f, v * 8f, 8);
                    float m3 = TileNoise2D(u * 16f, v * 16f, 16);
                    rBuf[rowIdx + x] = Mathf.Clamp01(m1 * 0.52f + m2 * 0.32f + m3 * 0.16f);

                    // G: fine high-frequency break-up noise for droplet mist & wet ground edges
                    float f1 = TileNoise2D(u * 10f, v * 10f, 10);
                    float f2 = TileNoise2D(u * 20f, v * 20f, 20);
                    gBuf[rowIdx + x] = Mathf.Clamp01(f1 * 0.62f + f2 * 0.38f);

                    // A: domain-warped stretched directional anime wind-smoke wisps
                    float warpY = m1 * 0.16f;
                    float w1 = TileNoise2D(u * 3f, (v + warpY) * 8f, 3, 8);
                    float w2 = TileNoise2D(u * 6f, (v - warpY * 0.7f) * 16f, 6, 16);
                    float w3 = TileNoise2D(u * 12f, (v + warpY * 0.4f) * 24f, 12, 24);
                    float billow = w1 * 0.54f + w2 * 0.30f + w3 * 0.16f;
                    aBuf[rowIdx + x] = Mathf.Clamp01(SmoothStep(0.22f, 0.78f, billow));
                }
            }

            return PackTexture("TrueTohnoT_CrackAndWindTex", size, rBuf, gBuf, bBuf, aBuf, TextureWrapMode.Repeat);
        }

        static void StampEllipses(float[] buf, int size, List<StreakStamp> list)
        {
            float invHalf = 2f / size;
            float half = size * 0.5f;

            for (int k = 0; k < list.Count; k++)
            {
                var st = list[k];
                float bound = Mathf.Max(st.HalfLen, st.HalfWid) * 1.15f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((st.Center.x - bound + 1f) * half), 0, size - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((st.Center.x + bound + 1f) * half), 0, size - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((st.Center.y - bound + 1f) * half), 0, size - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((st.Center.y + bound + 1f) * half), 0, size - 1);

                var perp = new Vector2(-st.Dir.y, st.Dir.x);
                float invL = 1f / Mathf.Max(0.004f, st.HalfLen);
                float invW = 1f / Mathf.Max(0.004f, st.HalfWid);

                for (int y = y0; y <= y1; y++)
                {
                    float py = (y + 0.5f) * invHalf - 1f;
                    int rowIdx = y * size;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = (x + 0.5f) * invHalf - 1f;
                        float dx = px - st.Center.x;
                        float dy = py - st.Center.y;
                        float along = (dx * st.Dir.x + dy * st.Dir.y) * invL;
                        float pinch = 1f + Mathf.Clamp01(along) * 0.50f;
                        float across = (dx * perp.x + dy * perp.y) * invW * pinch;
                        float d = Mathf.Sqrt(along * along + across * across);
                        if (d >= 1.05f) continue;

                        float val = Mathf.Pow(Mathf.Clamp01(1f - d), 1.25f) * st.Weight;
                        int idx = rowIdx + x;
                        if (val > buf[idx]) buf[idx] = val;
                    }
                }
            }
        }

        static float Hash2(int x, int y)
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }

        static float TileNoise2D(float x, float y, int periodX, int periodY = -1)
        {
            if (periodY < 0) periodY = periodX;
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            int x0 = ((ix % periodX) + periodX) % periodX;
            int x1 = (x0 + 1) % periodX;
            int y0 = ((iy % periodY) + periodY) % periodY;
            int y1 = (y0 + 1) % periodY;

            float a = Hash2(x0, y0);
            float b = Hash2(x1, y0);
            float c = Hash2(x0, y1);
            float d = Hash2(x1, y1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static Texture2D PackTexture(string name, int size, float[] r, float[] g, float[] b, float[] a, TextureWrapMode wrap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
            };

            var cols = new Color32[size * size];
            for (int i = 0; i < cols.Length; i++)
            {
                cols[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r[i] * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g[i] * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b[i] * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(a[i] * 255f), 0, 255));
            }
            tex.SetPixels32(cols);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
