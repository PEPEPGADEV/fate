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
            public float Elapsed, Duration, Phase, PhaseSpeed;
            public Vector3 Position, Velocity, SpinEuler, StartScale, EndScale, FollowLocalOffset;
            public float Drag, Gravity, PeakScaleT, PeakScaleMult, YawSpeedDeg, Seed;
            public Quaternion Rotation;
            public Transform Follow;
            public bool Billboard, GroundBounce, UseLumaAlpha;
            public Color CoreColor, MidColor, EdgeColor, DarkColor;
            public float BaseIntensity, BaseAlpha, GlyphIntensity, WarpStrength;
            public Vector4 RingStart, RingEnd, NoiseParams;
            public Texture2D MainTex, SecondaryTex, NoiseTex, DissolveTex, GlyphTex;
        }

        sealed class LeiHengFlashLight
        {
            public Light Light;
            public int ClockUnitId;
            public float Elapsed, Duration, BaseIntensity, BaseRange;
            public bool Active;
        }

        const int MaxLeiHengWorldElems = 220;
        const int MaxLeiHengFlashLights = 4;

        readonly List<LeiHengWorldElem> lhWorldFx = new List<LeiHengWorldElem>(96);
        readonly Stack<(MeshRenderer Renderer, MeshFilter Filter)> lhRendererPool = new Stack<(MeshRenderer, MeshFilter)>(96);
        readonly Stack<LeiHengWorldElem> lhElemPool = new Stack<LeiHengWorldElem>(96);
        readonly List<LeiHengFlashLight> lhFlashLights = new List<LeiHengFlashLight>(MaxLeiHengFlashLights);
        int lhActiveFlashLightCount;
        Transform lhFxRoot;

        static readonly Dictionary<string, Texture2D> lhTexCache = new Dictionary<string, Texture2D>();
        static Mesh lhQuadMesh, lhGroundQuadMesh, lhSlash160Mesh, lhSlash210Mesh, lhConePlumeMesh, lhFlameCrownMesh;
        static Material lhSlashAddMat, lhSlashDarkMat, lhFireAddMat, lhSmokeAlphaMat;
        static Material lhCraterDarkMat, lhCraterGlowMat, lhRingAddMat, lhRingAlphaMat, lhSpriteAddMat, lhSpriteAlphaMat;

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
            var refMat = Resources.Load<Material>(refMatPath);
            if (refMat != null && refMat.shader != null) return refMat.shader;
            var sh = Shader.Find(shaderName);
            if (sh != null) return sh;
            return ResolveShinParticleShader();
        }

        static void EnableLeiHengVfxModeKeyword(Material m, float mode)
        {
            if (m == null) return;
            if (mode < 0.5f) m.EnableKeyword("_LH_MODE_FIRE");
            else if (mode < 1.5f) m.EnableKeyword("_LH_MODE_CRATER");
            else if (mode < 2.5f) m.EnableKeyword("_LH_MODE_RING");
            else if (mode < 3.5f) m.EnableKeyword("_LH_MODE_SPRITE");
            else if (mode < 4.5f) m.EnableKeyword("_LH_MODE_JET");
            else m.EnableKeyword("_LH_MODE_TRAIL");
        }

        static Material CreateLeiHengRawMat(Shader sh, string name, int queue) =>
            new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };

        static Material MakeLeiHengMat(Shader sh, string name, int queue)
        {
            var m = CreateLeiHengRawMat(sh, name, queue);
            if (sh != null && sh.name == "Fbt/LeiHengVfx")
            {
                if (name == "LeiHengThrusterBack" || name == "LeiHengThrusterAdd")
                    m.EnableKeyword("_LH_MODE_JET");
                else if (name == "LeiHengSwordTrailBack" || name == "LeiHengSwordTrailAdd")
                    m.EnableKeyword("_LH_MODE_TRAIL");
                else
                    m.EnableKeyword("_LH_MODE_SPRITE");
            }
            return m;
        }

        static Material MakeLhVfxMat(Shader sh, string name, int queue, float mode, bool additive, float zOffset = 0f)
        {
            var m = CreateLeiHengRawMat(sh, name, queue);
            m.SetFloat("_Mode", mode);
            EnableLeiHengVfxModeKeyword(m, mode);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (zOffset != 0f) m.SetFloat("_ZOffset", zOffset);
            return m;
        }

        static void EnsureSharedLeiHengVfxAssets()
        {
            if (lhQuadMesh == null) lhQuadMesh = BuildLeiHengQuadMesh(xzGround: false);
            if (lhGroundQuadMesh == null) lhGroundQuadMesh = BuildLeiHengQuadMesh(xzGround: true);
            if (lhSlash160Mesh == null) lhSlash160Mesh = BuildLeiHengSlashMesh(165f, 32, 0.56f, 1.0f);
            if (lhSlash210Mesh == null) lhSlash210Mesh = BuildLeiHengSlashMesh(215f, 38, 0.54f, 1.0f);
            if (lhConePlumeMesh == null) lhConePlumeMesh = BuildLeiHengConePlumeMesh();
            if (lhFlameCrownMesh == null) lhFlameCrownMesh = BuildLeiHengFlameCrownMesh();

            if (lhSlashAddMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengSlash", "Vfx/LeiHengSlashRef");
                lhSlashAddMat = CreateLeiHengRawMat(sh, "LeiHengSlashAdd", 3055);
                lhSlashAddMat.SetFloat("_PassMode", 0f);
                lhSlashAddMat.EnableKeyword("_LH_SLASH_ADD");
                lhSlashAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSlashAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhSlashDarkMat = CreateLeiHengRawMat(sh, "LeiHengSlashDark", 3053);
                lhSlashDarkMat.SetFloat("_PassMode", 1f);
                lhSlashDarkMat.EnableKeyword("_LH_SLASH_DARK");
                lhSlashDarkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhSlashDarkMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }

            if (lhFireAddMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");
                lhFireAddMat     = MakeLhVfxMat(sh, "LeiHengFireAdd",    3052, 0f, additive: true);
                lhSmokeAlphaMat  = MakeLhVfxMat(sh, "LeiHengSmokeAlpha", 3048, 0f, additive: false);
                lhCraterDarkMat  = MakeLhVfxMat(sh, "LeiHengCraterDark", 3005, 1f, additive: false, zOffset: -2f);
                lhCraterGlowMat  = MakeLhVfxMat(sh, "LeiHengCraterGlow", 3008, 1f, additive: true,  zOffset: -3f);
                lhRingAddMat     = MakeLhVfxMat(sh, "LeiHengRingAdd",    3058, 2f, additive: true);
                lhRingAlphaMat   = MakeLhVfxMat(sh, "LeiHengRingAlpha",  3054, 2f, additive: false);
                lhSpriteAddMat   = MakeLhVfxMat(sh, "LeiHengSpriteAdd",  3056, 3f, additive: true);
                lhSpriteAlphaMat = MakeLhVfxMat(sh, "LeiHengSpriteAlpha",3050, 3f, additive: false);
            }
        }

        static void DisposeSharedLeiHengVfxAssets()
        {
            DestroyRuntimeObj(ref lhQuadMesh);
            DestroyRuntimeObj(ref lhGroundQuadMesh);
            DestroyRuntimeObj(ref lhSlash160Mesh);
            DestroyRuntimeObj(ref lhSlash210Mesh);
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
            DisposeLeiHengFxStaticMaterials();
            DisposeLeiHengThrusterAssets();
            DisposeLeiHengSwordTrailAssets();
            DisposeLeiHengPreyAssets();
            EyeLaserRig.DisposeSharedAssets();
            lhTexCache.Clear();
        }

        static void DestroyRuntimeObj<T>(ref T obj) where T : Object => ViewRuntimeUtils.DestroySafe(ref obj);

        static void GetLeiHengPalette(LeiHengAmmoKind ammo, out Color core, out Color mid, out Color edge, out Color dark)
        {
            switch (ammo)
            {
                case LeiHengAmmoKind.Savage:
                    core = new Color(4.9f, 3.15f, 3.60f, 1f);
                    mid  = new Color(4.2f, 0.30f, 0.84f, 1f);
                    edge = new Color(2.8f, 0.05f, 0.50f, 1f);
                    dark = new Color(0.11f, 0.008f, 0.032f, 0.92f);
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
                // Sweep from -halfRad (left/tail) to +halfRad (right/head) around +Z forward.
                float ang = Mathf.Lerp(-halfRad, halfRad, t);
                float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                // Clamp Sin(PI) >= 0 so float sin(PI) = -8.7e-8 never yields NaN, and taper rIn relative to rOut.
                float widthProfile = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)), 0.65f);
                float rOut = outerR * Mathf.Lerp(0.88f, 1.02f, Mathf.Pow(Mathf.Clamp01(t), 0.35f));
                float rIn = rOut * Mathf.Lerp(0.96f, innerR / Mathf.Max(0.01f, outerR), widthProfile);

                int vi = i * 2;
                verts[vi]     = new Vector3(sx * rIn, -0.05f, cz * rIn);
                verts[vi + 1] = new Vector3(sx * rOut, 0.07f, cz * rOut);
                uvs[vi]       = new Vector2(t, 0f);
                uvs[vi + 1]   = new Vector2(t, 1f);
                cols[vi] = cols[vi + 1] = Color.white;

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 3;
                    tris[ti + 3] = vi; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
                }
            }
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh BuildLeiHengConePlumeMesh()
        {
            const int fins = 3;
            var verts = new Vector3[fins * 4];
            var uvs = new Vector2[fins * 4];
            var cols = new Color[fins * 4];
            var tris = new int[fins * 6];
            for (int f = 0; f < fins; f++)
            {
                float a = f * Mathf.PI / fins;
                var axis = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                int v = f * 4, t = f * 6;
                verts[v] = -axis * 0.14f; verts[v + 1] = axis * 0.14f;
                verts[v + 2] = axis * 0.58f + Vector3.forward; verts[v + 3] = -axis * 0.58f + Vector3.forward;
                uvs[v] = new Vector2(0f, 0f); uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f); uvs[v + 3] = new Vector2(1f, 0f);
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = Color.white;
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
                int v = i * 4, t = i * 6;
                verts[v]     = rad * r0 - tan * 0.26f;
                verts[v + 1] = rad * r0 + tan * 0.26f;
                verts[v + 2] = rad * r1 + tan * 0.34f + Vector3.up * h;
                verts[v + 3] = rad * r1 - tan * 0.34f + Vector3.up * h;
                uvs[v] = new Vector2(0f, 0f); uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f); uvs[v + 3] = new Vector2(0f, 1f);
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = Color.white;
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
            MeshFilter mf = null;
            while (lhRendererPool.Count > 0 && mr == null)
                (mr, mf) = lhRendererPool.Pop();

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
                mr.enabled = false;
            }
            else
            {
                if (mf == null) mf = mr.GetComponent<MeshFilter>();
                // Keep renderer disabled until first StepLeiHengWorldFx writes fresh transform & MPB (prevents 1-frame LateUpdate glitch).
                mr.enabled = false;
                mr.gameObject.SetActive(true);
            }

            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;

            var el = lhElemPool.Count > 0 ? lhElemPool.Pop() : new LeiHengWorldElem();
            el.Renderer = mr; el.Filter = mf; el.Kind = LeiHengElemKind.FireBillboard; el.ClockUnitId = -1;
            el.Elapsed = 0f; el.Duration = 0.25f; el.Phase = Random.Range(0f, 3.5f); el.PhaseSpeed = 1.6f;
            el.Position = el.Velocity = el.SpinEuler = el.FollowLocalOffset = Vector3.zero;
            el.Drag = el.Gravity = el.PeakScaleT = el.GlyphIntensity = el.YawSpeedDeg = 0f;
            el.PeakScaleMult = el.BaseAlpha = 1f; el.BaseIntensity = 1.4f; el.WarpStrength = 0.08f;
            el.Rotation = Quaternion.identity; el.StartScale = el.EndScale = Vector3.one;
            el.Follow = null; el.Billboard = el.GroundBounce = false; el.UseLumaAlpha = true;
            el.CoreColor = el.MidColor = el.EdgeColor = Color.white; el.DarkColor = Color.black;
            el.RingStart = new Vector4(0.35f, 0.10f, 0f, 0.4f); el.RingEnd = new Vector4(0.88f, 0.03f, 0.85f, 0f);
            el.NoiseParams = new Vector4(1.6f, 1.6f, 0.4f, -0.8f);
            el.MainTex = Texture2D.whiteTexture; el.SecondaryTex = el.GlyphTex = Texture2D.blackTexture;
            el.NoiseTex = LoadLeiHengTex("fx_t_noise_18"); el.DissolveTex = LoadLeiHengTex("fx_t_noise_15_hw");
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
                el.Renderer.enabled = false;
                el.Renderer.gameObject.SetActive(false);
                lhRendererPool.Push((el.Renderer, el.Filter));
            }
            el.Renderer = null;
            el.Filter = null;
            el.Follow = null;
            lhElemPool.Push(el);
        }

        int ResolveLeiHengViewerTeam()
        {
            var visionWorld = boundClient?.World;
            return visionWorld != null && boundClient.OwnUnitId >= 0
                ? (visionWorld.GetUnit(boundClient.OwnUnitId)?.Team ?? -1)
                : -1;
        }

        bool IsLeiHengUnitAllied(int clockUnitId, int viewerTeam)
        {
            if (viewerTeam < 0) return true;
            var visionWorld = boundClient?.World;
            var viewer = visionWorld != null && boundClient.OwnUnitId >= 0 ? visionWorld.GetUnit(boundClient.OwnUnitId) : null;
            if ((uint)clockUnitId < (uint)entries.Count)
            {
                var u = entries[clockUnitId]?.CurrentUnit;
                if (u != null) return viewer != null ? viewer.IsAlly(u) : u.Team == viewerTeam;
            }
            return false;
        }

        bool IsLeiHengWorldPosVisible(int clockUnitId, Vector3 worldPos, int viewerTeam)
        {
            if (IsLeiHengUnitAllied(clockUnitId, viewerTeam)) return true;
            if ((uint)clockUnitId < (uint)entries.Count && entries[clockUnitId]?.HiddenByFog == true) return false;
            return IsPointVisible(WorldScale.ToSim(worldPos));
        }

        internal void SpawnLeiHengFlashLight(int clockUnitId, Vector3 pos, Color color, float intensity, float range, float duration)
        {
            if (!IsLeiHengWorldPosVisible(clockUnitId, pos, ResolveLeiHengViewerTeam())) return;

            LeiHengFlashLight slot = null;
            for (int i = 0; i < lhFlashLights.Count; i++)
                if (!lhFlashLights[i].Active) { slot = lhFlashLights[i]; break; }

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
                    float best = -1f;
                    for (int i = 0; i < lhFlashLights.Count; i++)
                    {
                        float frac = lhFlashLights[i].Elapsed / Mathf.Max(0.01f, lhFlashLights[i].Duration);
                        if (frac > best) { best = frac; slot = lhFlashLights[i]; }
                    }
                }
            }
            if (slot == null || slot.Light == null) return;
            if (!slot.Active) lhActiveFlashLightCount++;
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
            if (lhWorldFx.Count == 0 && lhActiveFlashLightCount == 0) return;

            int viewerTeam = ResolveLeiHengViewerTeam();

            if (lhWorldFx.Count > 0)
            {
                var cam = Camera.main;
                Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
                block ??= new MaterialPropertyBlock();

                for (int i = lhWorldFx.Count - 1; i >= 0; i--)
                {
                    var el = lhWorldFx[i];
                    if (el.Renderer == null) { lhWorldFx.RemoveAt(i); continue; }

                    float dt = worldPaused ? 0f : frameDt * ResolveUnitClock(el.ClockUnitId);
                    el.Elapsed += dt;
                    if (el.Elapsed >= el.Duration) { ReturnLeiHengElemAt(i); continue; }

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
                                else { el.Velocity = Vector3.zero; el.SpinEuler = Vector3.zero; }
                            }
                        }
                    }

                    bool vis = (el.Follow == null || el.Follow.gameObject.activeInHierarchy)
                        && IsLeiHengWorldPosVisible(el.ClockUnitId, el.Position, viewerTeam);
                    if (!vis)
                    {
                        if (el.Renderer.enabled) el.Renderer.enabled = false;
                        continue;
                    }

                    var tr = el.Renderer.transform;
                    tr.position = el.Position;
                    if (el.Billboard)
                    {
                        tr.rotation = camRot * Quaternion.Euler(0f, 0f, el.SpinEuler.z * el.Elapsed + el.Seed);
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
                            el.Rotation *= Quaternion.Euler(0f, el.YawSpeedDeg * dt, 0f);
                        else if (el.SpinEuler.sqrMagnitude > 1e-5f && dt > 0f)
                            el.Rotation *= Quaternion.Euler(el.SpinEuler * dt);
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
                    if (!el.Renderer.enabled) el.Renderer.enabled = true;
                }
            }

            if (lhActiveFlashLightCount == 0) return;

            for (int i = 0; i < lhFlashLights.Count; i++)
            {
                var fl = lhFlashLights[i];
                if (!fl.Active) continue;
                if (fl.Light == null)
                {
                    fl.Active = false;
                    lhActiveFlashLightCount = Mathf.Max(0, lhActiveFlashLightCount - 1);
                    continue;
                }
                float dt = worldPaused ? 0f : frameDt * ResolveUnitClock(fl.ClockUnitId);
                fl.Elapsed += dt;
                if (fl.Elapsed >= fl.Duration)
                {
                    fl.Active = false;
                    lhActiveFlashLightCount = Mathf.Max(0, lhActiveFlashLightCount - 1);
                    fl.Light.intensity = 0f;
                    fl.Light.enabled = false;
                    continue;
                }
                bool vis = IsLeiHengWorldPosVisible(fl.ClockUnitId, fl.Light.transform.position, viewerTeam);
                fl.Light.enabled = vis;
                if (!vis) continue;
                float p = Mathf.Clamp01(fl.Elapsed / fl.Duration);
                fl.Light.intensity = fl.BaseIntensity * Mathf.Pow(1f - p, 1.85f);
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
                mpb.SetFloat(LhDissolveAmountId, LhSmoothRange(0.32f, 1f, p) * 1.05f);
            }
        }

        void ClearLeiHengWorldFx()
        {
            for (int i = lhWorldFx.Count - 1; i >= 0; i--)
                ReturnLeiHengElemAt(i);
            lhActiveFlashLightCount = 0;
            for (int i = 0; i < lhFlashLights.Count; i++)
            {
                var fl = lhFlashLights[i];
                fl.Active = false;
                fl.ClockUnitId = -1;
                fl.Elapsed = 0f;
                fl.Duration = 0f;
                fl.BaseIntensity = 0f;
                fl.BaseRange = 0f;
                if (fl.Light != null)
                {
                    fl.Light.intensity = 0f;
                    fl.Light.enabled = false;
                }
            }
        }
    }
}
