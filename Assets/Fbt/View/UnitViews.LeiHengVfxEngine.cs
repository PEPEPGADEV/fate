using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum LeiHengElemKind : byte
        {
            SlashArc,
            FireBillboard,
            AlignedQuad,
            SonicRing,
            ChargeRing,
            GroundCrater,
            FlameCrown,
            ShellCasing,
            Spark,
            GlyphFloat,
        }

        sealed class LeiHengWorldElem
        {
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public LeiHengElemKind Kind;
            public int ClockUnitId;
            public float Elapsed;
            public float Duration;
            public float Phase;
            public float PhaseSpeed;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Drag;
            public float Gravity;
            public Quaternion Rotation;
            public Vector3 SpinEuler;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public float PeakScaleT;
            public float PeakScaleMult;
            public Transform Follow;
            public Vector3 FollowLocalOffset;
            public bool Billboard;
            public bool GroundBounce;
            public Color CoreColor;
            public Color MidColor;
            public Color EdgeColor;
            public Color DarkColor;
            public float BaseIntensity;
            public float BaseAlpha;
            public float GlyphIntensity;
            public Vector4 RingStart;
            public Vector4 RingEnd;
            public Vector4 NoiseParams;
            public float WarpStrength;
            public bool UseLumaAlpha;
            public bool IsDarkPass;
            public Texture2D MainTex;
            public Texture2D SecondaryTex;
            public Texture2D NoiseTex;
            public Texture2D DissolveTex;
            public Texture2D GlyphTex;
            public float YawSpeedDeg;
            public float Seed;
        }

        sealed class LeiHengFlashLight
        {
            public Light Light;
            public int ClockUnitId;
            public float Elapsed;
            public float Duration;
            public float BaseIntensity;
            public float BaseRange;
            public bool Active;
        }

        const int MaxLeiHengWorldElems = 220;
        const int MaxLeiHengFlashLights = 4;

        readonly List<LeiHengWorldElem> lhWorldFx = new List<LeiHengWorldElem>(96);
        readonly Stack<MeshRenderer> lhRendererPool = new Stack<MeshRenderer>(96);
        readonly Stack<LeiHengWorldElem> lhElemPool = new Stack<LeiHengWorldElem>(96);
        readonly List<LeiHengFlashLight> lhFlashLights = new List<LeiHengFlashLight>(MaxLeiHengFlashLights);
        Transform lhFxRoot;

        static readonly Dictionary<string, Texture2D> lhTexCache = new Dictionary<string, Texture2D>();
        static Mesh lhQuadMesh;
        static Mesh lhGroundQuadMesh;
        static Mesh lhSlash160Mesh;
        static Mesh lhSlash210Mesh;
        static Mesh lhSlash360Mesh;
        static Mesh lhConePlumeMesh;
        static Mesh lhFlameCrownMesh;

        static Material lhSlashAddMat;
        static Material lhSlashDarkMat;
        static Material lhFireAddMat;
        static Material lhSmokeAlphaMat;
        static Material lhCraterDarkMat;
        static Material lhCraterGlowMat;
        static Material lhRingAddMat;
        static Material lhRingAlphaMat;
        static Material lhSpriteAddMat;
        static Material lhSpriteAlphaMat;

        static readonly int LhShapeTexId = Shader.PropertyToID("_ShapeTex");
        static readonly int LhMainTexId = Shader.PropertyToID("_MainTex");
        static readonly int LhSecondaryTexId = Shader.PropertyToID("_SecondaryTex");
        static readonly int LhNoiseTexId = Shader.PropertyToID("_NoiseTex");
        static readonly int LhDissolveTexId = Shader.PropertyToID("_DissolveTex");
        static readonly int LhGlyphTexId = Shader.PropertyToID("_GlyphTex");
        static readonly int LhCoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int LhMidColorId = Shader.PropertyToID("_MidColor");
        static readonly int LhEdgeColorId = Shader.PropertyToID("_EdgeColor");
        static readonly int LhOuterColorId = Shader.PropertyToID("_OuterColor");
        static readonly int LhDarkColorId = Shader.PropertyToID("_DarkColor");
        static readonly int LhProgressId = Shader.PropertyToID("_Progress");
        static readonly int LhPhaseId = Shader.PropertyToID("_Phase");
        static readonly int LhIntensityId = Shader.PropertyToID("_Intensity");
        static readonly int LhAlphaId = Shader.PropertyToID("_Alpha");
        static readonly int LhGlyphIntensityId = Shader.PropertyToID("_GlyphIntensity");
        static readonly int LhDissolveAmountId = Shader.PropertyToID("_DissolveAmount");
        static readonly int LhNoiseParamsId = Shader.PropertyToID("_NoiseParams");
        static readonly int LhWarpStrengthId = Shader.PropertyToID("_WarpStrength");
        static readonly int LhRingParamsId = Shader.PropertyToID("_RingParams");
        static readonly int LhUseLumaAlphaId = Shader.PropertyToID("_UseLumaAlpha");

        internal static Texture2D LoadLeiHengTex(string name)
        {
            if (string.IsNullOrEmpty(name)) return Texture2D.whiteTexture;
            if (lhTexCache.TryGetValue(name, out var cached)) return cached != null ? cached : Texture2D.whiteTexture;
            var tex = Resources.Load<Texture2D>("Vfx/LeiHeng/" + name);
            lhTexCache[name] = tex;
            return tex != null ? tex : Texture2D.whiteTexture;
        }

        static Shader ResolveLeiHengShader(string shaderName, string refMatPath)
        {
            var sh = Shader.Find(shaderName);
            if (sh != null) return sh;
            var refMat = Resources.Load<Material>(refMatPath);
            if (refMat != null && refMat.shader != null) return refMat.shader;
            return Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        }

        static void EnsureSharedLeiHengVfxAssets()
        {
            if (lhQuadMesh == null) lhQuadMesh = BuildLeiHengQuadMesh(xzGround: false);
            if (lhGroundQuadMesh == null) lhGroundQuadMesh = BuildLeiHengQuadMesh(xzGround: true);
            if (lhSlash160Mesh == null) lhSlash160Mesh = BuildLeiHengSlashMesh(165f, 32, 0.56f, 1.0f);
            if (lhSlash210Mesh == null) lhSlash210Mesh = BuildLeiHengSlashMesh(215f, 38, 0.54f, 1.0f);
            if (lhSlash360Mesh == null) lhSlash360Mesh = BuildLeiHengSlashMesh(360f, 48, 0.58f, 1.0f);
            if (lhConePlumeMesh == null) lhConePlumeMesh = BuildLeiHengConePlumeMesh();
            if (lhFlameCrownMesh == null) lhFlameCrownMesh = BuildLeiHengFlameCrownMesh();

            if (lhSlashAddMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengSlash", "Vfx/LeiHengSlashRef");
                lhSlashAddMat = MakeLeiHengMat(sh, "LeiHengSlashAdd", 3055);
                lhSlashAddMat.SetFloat("_PassMode", 0f);
                lhSlashAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSlashAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhSlashDarkMat = MakeLeiHengMat(sh, "LeiHengSlashDark", 3053);
                lhSlashDarkMat.SetFloat("_PassMode", 1f);
                lhSlashDarkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSlashDarkMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }

            if (lhFireAddMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");

                lhFireAddMat = MakeLeiHengMat(sh, "LeiHengFireAdd", 3052);
                lhFireAddMat.SetFloat("_Mode", 0f);
                lhFireAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhFireAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhSmokeAlphaMat = MakeLeiHengMat(sh, "LeiHengSmokeAlpha", 3048);
                lhSmokeAlphaMat.SetFloat("_Mode", 0f);
                lhSmokeAlphaMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSmokeAlphaMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

                lhCraterDarkMat = MakeLeiHengMat(sh, "LeiHengCraterDark", 3005);
                lhCraterDarkMat.SetFloat("_Mode", 1f);
                lhCraterDarkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhCraterDarkMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                lhCraterDarkMat.SetFloat("_ZOffset", -2f);

                lhCraterGlowMat = MakeLeiHengMat(sh, "LeiHengCraterGlow", 3008);
                lhCraterGlowMat.SetFloat("_Mode", 1f);
                lhCraterGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhCraterGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
                lhCraterGlowMat.SetFloat("_ZOffset", -3f);

                lhRingAddMat = MakeLeiHengMat(sh, "LeiHengRingAdd", 3058);
                lhRingAddMat.SetFloat("_Mode", 2f);
                lhRingAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhRingAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhRingAlphaMat = MakeLeiHengMat(sh, "LeiHengRingAlpha", 3054);
                lhRingAlphaMat.SetFloat("_Mode", 2f);
                lhRingAlphaMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhRingAlphaMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

                lhSpriteAddMat = MakeLeiHengMat(sh, "LeiHengSpriteAdd", 3056);
                lhSpriteAddMat.SetFloat("_Mode", 3f);
                lhSpriteAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSpriteAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhSpriteAlphaMat = MakeLeiHengMat(sh, "LeiHengSpriteAlpha", 3050);
                lhSpriteAlphaMat.SetFloat("_Mode", 3f);
                lhSpriteAlphaMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSpriteAlphaMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
        }

        static Material MakeLeiHengMat(Shader sh, string name, int queue)
        {
            var m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            return m;
        }

        static void DisposeSharedLeiHengVfxAssets()
        {
            DestroyRuntimeObj(ref lhQuadMesh);
            DestroyRuntimeObj(ref lhGroundQuadMesh);
            DestroyRuntimeObj(ref lhSlash160Mesh);
            DestroyRuntimeObj(ref lhSlash210Mesh);
            DestroyRuntimeObj(ref lhSlash360Mesh);
            DestroyRuntimeObj(ref lhConePlumeMesh);
            DestroyRuntimeObj(ref lhFlameCrownMesh);
            DestroyRuntimeObj(ref lhSlashAddMat);
            DestroyRuntimeObj(ref lhSlashDarkMat);
            DestroyRuntimeObj(ref lhFireAddMat);
            DestroyRuntimeObj(ref lhSmokeAlphaMat);
            DestroyRuntimeObj(ref lhCraterDarkMat);
            DestroyRuntimeObj(ref lhCraterGlowMat);
            DestroyRuntimeObj(ref lhRingAddMat);
            DestroyRuntimeObj(ref lhRingAlphaMat);
            DestroyRuntimeObj(ref lhSpriteAddMat);
            DestroyRuntimeObj(ref lhSpriteAlphaMat);
            DisposeLeiHengThrusterAssets();
            lhTexCache.Clear();
        }

        static void DestroyRuntimeObj<T>(ref T obj) where T : Object
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
            obj = null;
        }

        static void GetLeiHengPalette(LeiHengAmmoKind ammo, out Color core, out Color mid, out Color edge, out Color dark)
        {
            switch (ammo)
            {
                case LeiHengAmmoKind.Savage:
                    core = new Color(4.8f, 3.85f, 2.25f, 1f);
                    mid  = new Color(3.9f, 0.36f, 0.18f, 1f);
                    edge = new Color(2.7f, 0.05f, 0.32f, 1f);
                    dark = new Color(0.11f, 0.008f, 0.028f, 0.92f);
                    break;
                case LeiHengAmmoKind.Tigermark:
                    core = new Color(4.5f, 3.75f, 1.95f, 1f);
                    mid  = new Color(3.6f, 1.05f, 0.10f, 1f);
                    edge = new Color(2.2f, 0.14f, 0.08f, 1f);
                    dark = new Color(0.13f, 0.025f, 0.015f, 0.86f);
                    break;
                default:
                    core = new Color(3.1f, 2.95f, 2.65f, 1f);
                    mid  = new Color(2.3f, 1.45f, 0.48f, 1f);
                    edge = new Color(1.25f, 0.24f, 0.14f, 1f);
                    dark = new Color(0.09f, 0.065f, 0.07f, 0.65f);
                    break;
            }
        }

        static Mesh BuildLeiHengQuadMesh(bool xzGround)
        {
            var m = new Mesh { name = xzGround ? "LeiHengGroundQuad" : "LeiHengQuad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = xzGround
                ? new[] { new Vector3(-0.5f, 0.04f, -0.5f), new Vector3(0.5f, 0.04f, -0.5f), new Vector3(0.5f, 0.04f, 0.5f), new Vector3(-0.5f, 0.04f, 0.5f) }
                : new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildLeiHengSlashMesh(float arcDegrees, int segments, float innerR, float outerR)
        {
            var m = new Mesh { name = $"LeiHengSlash_{arcDegrees:0}", hideFlags = HideFlags.HideAndDontSave };
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var cols = new Color[vertCount];
            var tris = new int[segments * 6];

            float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                // Sweep from -halfRad (left/tail) to +halfRad (right/head) around +Z forward
                float ang = Mathf.Lerp(-halfRad, halfRad, t);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                // Taper inner radius relative to rOut so rIn never exceeds rOut at the tail (prevents inverted mesh pinch!),
                // clamping Sin(PI) >= 0 so float sin(PI) = -8.7e-8 never produces a NaN vertex that corrupts Mesh.bounds!
                float widthProfile = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)), 0.65f);
                float rOut = outerR * Mathf.Lerp(0.88f, 1.02f, Mathf.Pow(Mathf.Clamp01(t), 0.35f));
                float rIn = rOut * Mathf.Lerp(0.96f, innerR / Mathf.Max(0.01f, outerR), widthProfile);

                int vi = i * 2;
                verts[vi]     = new Vector3(sx * rIn, -0.05f, cz * rIn);
                verts[vi + 1] = new Vector3(sx * rOut, 0.07f, cz * rOut);
                uvs[vi]     = new Vector2(t, 0f);
                uvs[vi + 1] = new Vector2(t, 1f);
                cols[vi]     = Color.white;
                cols[vi + 1] = Color.white;

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti]     = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 3;
                    tris[ti + 3] = vi;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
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

        static Mesh BuildLeiHengConePlumeMesh()
        {
            // 3 crossed tapered longitudinal fins along +Z (0..1) so exhaust jet reads richly from every angle.
            const int fins = 3;
            var verts = new Vector3[fins * 4];
            var uvs = new Vector2[fins * 4];
            var cols = new Color[fins * 4];
            var tris = new int[fins * 6];
            for (int f = 0; f < fins; f++)
            {
                float a = f * Mathf.PI / fins;
                var axis = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                int v = f * 4;
                verts[v]     = -axis * 0.14f;
                verts[v + 1] =  axis * 0.14f;
                verts[v + 2] =  axis * 0.58f + Vector3.forward;
                verts[v + 3] = -axis * 0.58f + Vector3.forward;
                uvs[v]     = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(1f, 0f);
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = Color.white;
                int t = f * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            var m = new Mesh { name = "LeiHengConePlume", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh BuildLeiHengFlameCrownMesh()
        {
            // 12 radial jagged upward-erupting flame petals (SKL1_1_Ground1 / SKL4_Ground1 3D crown!)
            const int petals = 12;
            var verts = new Vector3[petals * 4];
            var uvs = new Vector2[petals * 4];
            var cols = new Color[petals * 4];
            var tris = new int[petals * 6];
            for (int i = 0; i < petals; i++)
            {
                float ang = (i / (float)petals) * Mathf.PI * 2f;
                var rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var tan = new Vector3(-rad.z, 0f, rad.x);
                float h = (i % 2 == 0) ? 1.15f : 0.78f;
                float r0 = 0.24f + (i % 3) * 0.08f;
                float r1 = r0 + 0.58f + (i % 2) * 0.18f;
                float halfW0 = 0.26f;
                float halfW1 = 0.34f;
                int v = i * 4;
                verts[v]     = rad * r0 - tan * halfW0;
                verts[v + 1] = rad * r0 + tan * halfW0;
                verts[v + 2] = rad * r1 + tan * halfW1 + Vector3.up * h;
                verts[v + 3] = rad * r1 - tan * halfW1 + Vector3.up * h;
                uvs[v]     = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = Color.white;
                int t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            var m = new Mesh { name = "LeiHengFlameCrown", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        Transform EnsureLeiHengFxRoot()
        {
            if (lhFxRoot == null)
            {
                var go = new GameObject("LeiHengVfxPool");
                go.transform.SetParent(transform, false);
                lhFxRoot = go.transform;
            }
            return lhFxRoot;
        }

        LeiHengWorldElem RentLeiHengElem(Mesh mesh, Material mat)
        {
            EnsureSharedLeiHengVfxAssets();
            if (lhWorldFx.Count >= MaxLeiHengWorldElems)
                ReturnLeiHengElemAt(0);

            MeshRenderer mr = null;
            while (lhRendererPool.Count > 0 && mr == null)
                mr = lhRendererPool.Pop();

            MeshFilter mf;
            if (mr == null)
            {
                var go = new GameObject("LhFx");
                go.transform.SetParent(EnsureLeiHengFxRoot(), false);
                mf = go.AddComponent<MeshFilter>();
                mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            else
            {
                mf = mr.GetComponent<MeshFilter>();
                mr.gameObject.SetActive(true);
            }

            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;

            var el = lhElemPool.Count > 0 ? lhElemPool.Pop() : new LeiHengWorldElem();
            el.Renderer = mr;
            el.Filter = mf;
            el.Elapsed = 0f;
            el.Phase = Random.Range(0f, 3.5f);
            el.PhaseSpeed = 1.6f;
            el.Velocity = Vector3.zero;
            el.Drag = 0f;
            el.Gravity = 0f;
            el.SpinEuler = Vector3.zero;
            el.PeakScaleT = 0f;
            el.PeakScaleMult = 1f;
            el.Follow = null;
            el.FollowLocalOffset = Vector3.zero;
            el.Billboard = false;
            el.GroundBounce = false;
            el.BaseIntensity = 1.4f;
            el.BaseAlpha = 1f;
            el.GlyphIntensity = 0f;
            el.RingStart = new Vector4(0.35f, 0.10f, 0f, 0.4f);
            el.RingEnd = new Vector4(0.88f, 0.03f, 0.85f, 0f);
            el.NoiseParams = new Vector4(1.6f, 1.6f, 0.4f, -0.8f);
            el.WarpStrength = 0.08f;
            el.UseLumaAlpha = true;
            el.IsDarkPass = false;
            el.MainTex = Texture2D.whiteTexture;
            el.SecondaryTex = Texture2D.blackTexture;
            el.NoiseTex = LoadLeiHengTex("fx_t_noise_18");
            el.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
            el.GlyphTex = Texture2D.blackTexture;
            el.YawSpeedDeg = 0f;
            el.Seed = Random.Range(0f, 100f);

            lhWorldFx.Add(el);
            return el;
        }

        void ReturnLeiHengElemAt(int index)
        {
            var el = lhWorldFx[index];
            lhWorldFx.RemoveAt(index);
            if (el.Renderer != null)
            {
                el.Renderer.gameObject.SetActive(false);
                lhRendererPool.Push(el.Renderer);
            }
            el.Renderer = null;
            el.Filter = null;
            el.Follow = null;
            lhElemPool.Push(el);
        }

        internal void SpawnLeiHengFlashLight(int clockUnitId, Vector3 pos, Color color, float intensity, float range, float duration)
        {
            LeiHengFlashLight slot = null;
            for (int i = 0; i < lhFlashLights.Count; i++)
            {
                if (!lhFlashLights[i].Active) { slot = lhFlashLights[i]; break; }
            }
            if (slot == null)
            {
                if (lhFlashLights.Count < MaxLeiHengFlashLights)
                {
                    var go = new GameObject("LhFlashLight");
                    go.transform.SetParent(EnsureLeiHengFxRoot(), false);
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.Auto;
                    slot = new LeiHengFlashLight { Light = l };
                    lhFlashLights.Add(slot);
                }
                else
                {
                    // Steal oldest light
                    float best = -1f;
                    for (int i = 0; i < lhFlashLights.Count; i++)
                    {
                        float frac = lhFlashLights[i].Elapsed / Mathf.Max(0.01f, lhFlashLights[i].Duration);
                        if (frac > best) { best = frac; slot = lhFlashLights[i]; }
                    }
                }
            }
            if (slot == null || slot.Light == null) return;
            slot.Active = true;
            slot.ClockUnitId = clockUnitId;
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.06f, duration);
            slot.BaseIntensity = intensity;
            slot.BaseRange = range;
            slot.Light.color = color;
            slot.Light.intensity = intensity;
            slot.Light.range = range;
            slot.Light.transform.position = pos;
            slot.Light.enabled = true;
        }

        void StepLeiHengWorldFx(bool worldPaused)
        {
            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            block ??= new MaterialPropertyBlock();

            for (int i = lhWorldFx.Count - 1; i >= 0; i--)
            {
                var el = lhWorldFx[i];
                if (el.Renderer == null)
                {
                    lhWorldFx.RemoveAt(i);
                    continue;
                }
                float dt = worldPaused ? 0f : frameDt * ResolveUnitClock(el.ClockUnitId);
                el.Elapsed += dt;
                if (el.Elapsed >= el.Duration)
                {
                    ReturnLeiHengElemAt(i);
                    continue;
                }

                float p = Mathf.Clamp01(el.Elapsed / Mathf.Max(0.001f, el.Duration));
                el.Phase += dt * el.PhaseSpeed;

                if (el.Follow != null)
                {
                    el.Position = el.Follow.TransformPoint(el.FollowLocalOffset);
                }
                else if (dt > 0f)
                {
                    if (el.Gravity != 0f) el.Velocity.y -= el.Gravity * dt;
                    if (el.Drag > 0f) el.Velocity *= Mathf.Exp(-el.Drag * dt);
                    el.Position += el.Velocity * dt;
                    if (el.GroundBounce)
                    {
                        float floorY = WorldScale.GroundY(el.Position.x, el.Position.z) + 0.03f;
                        if (el.Position.y < floorY)
                        {
                            el.Position.y = floorY;
                            if (el.Velocity.y < -0.35f)
                            {
                                el.Velocity.y = -el.Velocity.y * 0.42f;
                                el.Velocity.x *= 0.65f;
                                el.Velocity.z *= 0.65f;
                                el.SpinEuler *= 0.55f;
                            }
                            else
                            {
                                el.Velocity = Vector3.zero;
                                el.SpinEuler = Vector3.zero;
                            }
                        }
                    }
                }

                // Fog-of-war gating per element
                bool vis = IsPointVisible(WorldScale.ToSim(el.Position));
                if (el.ClockUnitId >= 0 && (uint)el.ClockUnitId < (uint)entries.Count && entries[el.ClockUnitId] != null)
                {
                    if (entries[el.ClockUnitId].HiddenByFog && !vis) vis = false;
                }
                if (el.Renderer.enabled != vis) el.Renderer.enabled = vis;
                if (!vis) continue;

                // Transform update
                var tr = el.Renderer.transform;
                tr.position = el.Position;
                if (el.Billboard)
                {
                    float zSpin = el.SpinEuler.z * el.Elapsed;
                    tr.rotation = camRot * Quaternion.Euler(0f, 0f, zSpin + el.Seed);
                }
                else if (el.Kind == LeiHengElemKind.Spark && el.Velocity.sqrMagnitude > 0.04f && cam != null)
                {
                    Vector3 velDir = el.Velocity.normalized;
                    Vector3 toCam = (cam.transform.position - el.Position).normalized;
                    Vector3 side = Vector3.Cross(toCam, velDir);
                    if (side.sqrMagnitude > 1e-5f)
                        tr.rotation = Quaternion.LookRotation(Vector3.Cross(velDir, side.normalized), velDir);
                }
                else
                {
                    if (el.YawSpeedDeg != 0f && dt > 0f)
                        el.Rotation = el.Rotation * Quaternion.Euler(0f, el.YawSpeedDeg * dt, 0f);
                    else if (el.SpinEuler.sqrMagnitude > 1e-5f && dt > 0f)
                        el.Rotation = el.Rotation * Quaternion.Euler(el.SpinEuler * dt);
                    tr.rotation = el.Rotation;
                }

                float scaleMult = 1f;
                if (el.PeakScaleT > 0.001f)
                {
                    scaleMult = p < el.PeakScaleT
                        ? Mathf.Lerp(1f, el.PeakScaleMult, Mathf.SmoothStep(0f, 1f, p / el.PeakScaleT))
                        : Mathf.Lerp(el.PeakScaleMult, 1f, Mathf.SmoothStep(0f, 1f, (p - el.PeakScaleT) / Mathf.Max(0.01f, 1f - el.PeakScaleT)));
                }
                tr.localScale = Vector3.Lerp(el.StartScale, el.EndScale, p) * scaleMult;

                ApplyLeiHengElemProps(el, p, block);
                el.Renderer.SetPropertyBlock(block);
            }

            // Step dynamic flash lights
            for (int i = 0; i < lhFlashLights.Count; i++)
            {
                var fl = lhFlashLights[i];
                if (!fl.Active || fl.Light == null) continue;
                float dt = worldPaused ? 0f : frameDt * ResolveUnitClock(fl.ClockUnitId);
                fl.Elapsed += dt;
                if (fl.Elapsed >= fl.Duration)
                {
                    fl.Active = false;
                    fl.Light.enabled = false;
                    continue;
                }
                bool vis = IsPointVisible(WorldScale.ToSim(fl.Light.transform.position));
                fl.Light.enabled = vis;
                if (!vis) continue;
                float p = Mathf.Clamp01(fl.Elapsed / fl.Duration);
                float env = Mathf.Pow(1f - p, 1.85f);
                fl.Light.intensity = fl.BaseIntensity * env;
                fl.Light.range = fl.BaseRange * Mathf.Lerp(1.05f, 0.72f, p);
            }
        }

        static float LhSmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void ApplyLeiHengElemProps(LeiHengWorldElem el, float p, MaterialPropertyBlock mpb)
        {
            mpb.Clear();
            mpb.SetFloat(LhProgressId, p);
            mpb.SetFloat(LhPhaseId, el.Phase);

            if (el.Kind == LeiHengElemKind.SlashArc)
            {
                mpb.SetTexture(LhShapeTexId, el.MainTex);
                mpb.SetTexture(LhNoiseTexId, el.NoiseTex);
                mpb.SetTexture(LhDissolveTexId, el.DissolveTex);
                mpb.SetTexture(LhGlyphTexId, el.GlyphTex);
                mpb.SetColor(LhCoreColorId, el.CoreColor);
                mpb.SetColor(LhMidColorId, el.MidColor);
                mpb.SetColor(LhEdgeColorId, el.EdgeColor);
                mpb.SetColor(LhDarkColorId, el.DarkColor);
                mpb.SetFloat(LhIntensityId, el.BaseIntensity);
                mpb.SetFloat(LhGlyphIntensityId, el.GlyphIntensity);
                return;
            }

            mpb.SetTexture(LhMainTexId, el.MainTex);
            mpb.SetTexture(LhSecondaryTexId, el.SecondaryTex);
            mpb.SetTexture(LhNoiseTexId, el.NoiseTex);
            mpb.SetTexture(LhDissolveTexId, el.DissolveTex);
            mpb.SetColor(LhCoreColorId, el.CoreColor);
            mpb.SetColor(LhMidColorId, el.MidColor);
            mpb.SetColor(LhOuterColorId, el.EdgeColor);
            mpb.SetVector(LhNoiseParamsId, el.NoiseParams);
            mpb.SetFloat(LhWarpStrengthId, el.WarpStrength);
            mpb.SetFloat(LhUseLumaAlphaId, el.UseLumaAlpha ? 1f : 0f);

            float alphaFade = el.Kind switch
            {
                LeiHengElemKind.GroundCrater => el.BaseAlpha,
                LeiHengElemKind.ShellCasing => el.BaseAlpha * (1f - LhSmoothRange(0.75f, 1f, p)),
                LeiHengElemKind.ChargeRing => el.BaseAlpha * LhSmoothRange(0f, 0.14f, p) * (1f - LhSmoothRange(0.76f, 1f, p)),
                LeiHengElemKind.SonicRing => el.BaseAlpha * LhSmoothRange(0f, 0.08f, p) * (1f - LhSmoothRange(0.50f, 1f, p)),
                LeiHengElemKind.FlameCrown => el.BaseAlpha * LhSmoothRange(0f, 0.08f, p) * (1f - LhSmoothRange(0.55f, 1f, p)),
                _ => el.BaseAlpha * LhSmoothRange(0f, 0.10f, p) * (1f - LhSmoothRange(0.55f, 1f, p)),
            };

            mpb.SetFloat(LhIntensityId, el.BaseIntensity);
            mpb.SetFloat(LhAlphaId, alphaFade);

            if (el.Kind == LeiHengElemKind.SonicRing || el.Kind == LeiHengElemKind.ChargeRing)
            {
                float ease = 1f - Mathf.Pow(1f - p, 2.2f);
                mpb.SetVector(LhRingParamsId, Vector4.Lerp(el.RingStart, el.RingEnd, ease));
                mpb.SetFloat(LhDissolveAmountId, 0f);
            }
            else if (el.Kind == LeiHengElemKind.ShellCasing)
            {
                mpb.SetFloat(LhDissolveAmountId, LhSmoothRange(0.78f, 1f, p));
            }
            else if (el.Kind == LeiHengElemKind.GroundCrater)
            {
                mpb.SetFloat(LhDissolveAmountId, 0f);
            }
            else
            {
                float dissolve = LhSmoothRange(0.32f, 1f, p) * 1.05f;
                mpb.SetFloat(LhDissolveAmountId, dissolve);
            }
        }

        void ClearLeiHengWorldFx()
        {
            for (int i = lhWorldFx.Count - 1; i >= 0; i--)
                ReturnLeiHengElemAt(i);
            for (int i = 0; i < lhFlashLights.Count; i++)
            {
                lhFlashLights[i].Active = false;
                if (lhFlashLights[i].Light != null) lhFlashLights[i].Light.enabled = false;
            }
        }
    }
}
