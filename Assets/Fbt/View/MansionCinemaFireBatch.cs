using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Shared fluid-simulated burning-mansion rendering primitives for both the Round 10
    /// <see cref="TohnoMansionFireView"/> (respecting True Fog of War via <c>_UseFow = 1</c>) and
    /// <see cref="TohnoMansionMovieFireRig"/> (<c>_UseFow = 0</c>).
    /// Uses Valve FumeFX/Maya fluid-simulation sprite sheets (<c>fire_particle_2</c>,
    /// <c>fire_burning_character</c>, <c>smoke_loop</c>, <c>particle_glow_04</c>, <c>fleks_ember</c>)
    /// driven by <c>MansionCinemaFire.shader</c> in batched dynamic quad meshes (6 draw calls total).
    /// </summary>
    internal static class MansionCinemaFireBatch
    {
        const string PathCombustionSheet = "materials/particle/fire_particle_2/fire_particle_2";
        const string PathFireSheet = "materials/particle/fire_burning_character/fire_burning_character";
        const string PathSmokeSheet = "materials/particle/smoke/smoke_loop/smoke_loop";
        const string PathBloomTex = "materials/particle/particle_glow_04";
        const string PathAshSheet = "materials/particle/impact/fleks_ember";

        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int SoftDepthId = Shader.PropertyToID("_SoftDepth");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int UseFowId = Shader.PropertyToID("_UseFow");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        internal sealed class MaterialSet
        {
            public Material SmokeMat;
            public Material CoreMat;
            public Material BloomMat;
            public Material FireMat;
            public Material AshMat;
            public Material SparkMat;

            public void Dispose()
            {
                ViewRuntimeUtils.DestroySafe(ref SmokeMat);
                ViewRuntimeUtils.DestroySafe(ref CoreMat);
                ViewRuntimeUtils.DestroySafe(ref BloomMat);
                ViewRuntimeUtils.DestroySafe(ref FireMat);
                ViewRuntimeUtils.DestroySafe(ref AshMat);
                ViewRuntimeUtils.DestroySafe(ref SparkMat);
            }
        }

        internal sealed class SpriteLayerMesh
        {
            public GameObject Go;
            public Mesh Mesh;
            public Vector3[] Verts;
            public Vector2[] Uv0;
            public Vector2[] Uv1;
            public List<Vector3> Uv2;
            public Color[] Colors;
            public int Capacity;
            public int PrevActiveCount;
            public bool DualUv;

            /// <summary>
            /// Commits <paramref name="activeCount"/> written quads to the GPU mesh and collapses
            /// any previously-active trailing slots to degenerate transparent quads with zero allocations.
            /// </summary>
            public void Commit(int activeCount, bool uploadUv01, bool uploadUv2)
            {
                int clamped = Mathf.Clamp(activeCount, 0, Capacity);
                if (clamped < PrevActiveCount)
                {
                    int startV = clamped * 4;
                    int endV = PrevActiveCount * 4;
                    for (int v = startV; v < endV; v++)
                    {
                        Verts[v] = Vector3.zero;
                        Colors[v] = Color.clear;
                    }
                }
                PrevActiveCount = clamped;

                bool show = clamped > 0;
                if (Go != null && Go.activeSelf != show)
                    Go.SetActive(show);
                if (!show) return;

                Mesh.vertices = Verts;
                if (uploadUv01)
                {
                    Mesh.uv = Uv0;
                    if (DualUv && Uv1 != null) Mesh.uv2 = Uv1;
                }
                if (uploadUv2 && Uv2 != null)
                    Mesh.SetUVs(2, Uv2);
                Mesh.colors = Colors;
            }
        }

        static SpriteSheet cachedCoreSheet;
        static SpriteSheet cachedFireSheet;
        static SpriteSheet cachedSmokeSheet;
        static MaterialSet movieMaterials;
        static MaterialSet eventMaterials;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        internal static SpriteSheet CoreSheet => cachedCoreSheet;
        internal static SpriteSheet FireSheet => cachedFireSheet;
        internal static SpriteSheet SmokeSheet => cachedSmokeSheet;

        internal static MaterialSet EnsureMaterials(bool respectFow)
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            var (coreTex, coreSheet) = VfxLibrary.Texture(PathCombustionSheet);
            var (fireTex, fireSheet) = VfxLibrary.Texture(PathFireSheet);
            var (smokeTex, smokeSheet) = VfxLibrary.Texture(PathSmokeSheet);
            var (bloomTex, _) = VfxLibrary.Texture(PathBloomTex);
            var (ashTex, _) = VfxLibrary.Texture(PathAshSheet);

            cachedCoreSheet = coreSheet;
            cachedFireSheet = fireSheet;
            cachedSmokeSheet = smokeSheet;

            ref MaterialSet target = ref (respectFow ? ref eventMaterials : ref movieMaterials);
            if (target != null && target.FireMat != null)
                return target;

            var shader = ViewRuntimeUtils.ResolveShader("MansionCinemaFire", "Fbt/MansionCinemaFire");
            if (shader == null)
                shader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");

            string tag = respectFow ? "Event" : "Movie";
            float useFow = respectFow ? 1f : 0f;

            target = new MaterialSet
            {
                SmokeMat = BuildMat(shader, $"MansionCinemaSmoke_{tag}", smokeTex, mode: 1f, softDepth: 0.75f, intensity: 1.08f, useFow, additive: false, queue: 3011),
                CoreMat  = BuildMat(shader, $"MansionCinemaCore_{tag}",  coreTex,  mode: 4f, softDepth: 0.55f, intensity: 1.15f, useFow, additive: false, queue: 3014),
                BloomMat = BuildMat(shader, $"MansionCinemaBloom_{tag}", bloomTex, mode: 2f, softDepth: 1.10f, intensity: 1.12f, useFow, additive: true,  queue: 3016),
                FireMat  = BuildMat(shader, $"MansionCinemaFire_{tag}",  fireTex,  mode: 0f, softDepth: 0.45f, intensity: 0.94f, useFow, additive: true,  queue: 3018),
                AshMat   = BuildMat(shader, $"MansionCinemaAsh_{tag}",   ashTex,   mode: 3f, softDepth: 0.20f, intensity: 1.45f, useFow, additive: false, queue: 3021),
                SparkMat = BuildMat(shader, $"MansionCinemaSpark_{tag}", bloomTex, mode: 2f, softDepth: 0.14f, intensity: 1.45f, useFow, additive: true,  queue: 3023),
            };
            return target;
        }

        internal static void DisposeSharedAssets()
        {
            movieMaterials?.Dispose();
            movieMaterials = null;
            eventMaterials?.Dispose();
            eventMaterials = null;
            cachedCoreSheet = null;
            cachedFireSheet = null;
            cachedSmokeSheet = null;
        }

        internal static SpriteLayerMesh CreateLayer(Transform parent, string name, Material mat, int capacity, Bounds bounds, bool dualUv)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);

            var mesh = new Mesh { name = name + "Mesh", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();

            int vc = capacity * 4;
            var verts = new Vector3[vc];
            var uv0 = new Vector2[vc];
            var uv1 = dualUv ? new Vector2[vc] : null;
            var uv2 = new List<Vector3>(vc);
            var cols = new Color[vc];
            var tris = new int[capacity * 6];

            for (int i = 0; i < capacity; i++)
            {
                int v = i * 4;
                uv0[v]     = new Vector2(0f, 0f);
                uv0[v + 1] = new Vector2(1f, 0f);
                uv0[v + 2] = new Vector2(1f, 1f);
                uv0[v + 3] = new Vector2(0f, 1f);
                if (dualUv)
                {
                    uv1[v]     = uv0[v];
                    uv1[v + 1] = uv0[v + 1];
                    uv1[v + 2] = uv0[v + 2];
                    uv1[v + 3] = uv0[v + 3];
                }
                uv2.Add(Vector3.zero);
                uv2.Add(Vector3.zero);
                uv2.Add(Vector3.zero);
                uv2.Add(Vector3.zero);

                int t = i * 6;
                tris[t]     = v;
                tris[t + 1] = v + 1;
                tris[t + 2] = v + 2;
                tris[t + 3] = v;
                tris[t + 4] = v + 2;
                tris[t + 5] = v + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uv0;
            if (dualUv) mesh.uv2 = uv1;
            mesh.SetUVs(2, uv2);
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.bounds = bounds;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            return new SpriteLayerMesh
            {
                Go = go,
                Mesh = mesh,
                Verts = verts,
                Uv0 = uv0,
                Uv1 = uv1,
                Uv2 = uv2,
                Colors = cols,
                Capacity = capacity,
                PrevActiveCount = capacity,
                DualUv = dualUv,
            };
        }

        internal static void DisposeLayer(ref SpriteLayerMesh layer, bool immediate)
        {
            if (layer == null) return;
            if (layer.Mesh != null)
            {
                if (immediate) Object.DestroyImmediate(layer.Mesh);
                else ViewRuntimeUtils.DestroySafe(ref layer.Mesh);
            }
            layer = null;
        }

        internal static void SampleSheetFrames(
            SpriteSheet.Sequence seq, float u01, bool flipX,
            out Vector4 rectA, out Vector4 rectB, out float blend)
        {
            int n = seq.Frames.Count;
            if (n <= 0)
            {
                rectA = rectB = new Vector4(0f, 0f, 1f, 1f);
                blend = 0f;
                return;
            }
            float fIdx = Mathf.Clamp01(u01) * (seq.Clamp ? Mathf.Max(0, n - 1) : n);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, n - 1);
            int i1 = seq.Clamp ? Mathf.Min(i0 + 1, n - 1) : ((i0 + 1) % n);
            blend = fIdx - Mathf.Floor(fIdx);
            rectA = FrameToUnityRect(seq.Frames[i0], flipX);
            rectB = FrameToUnityRect(seq.Frames[i1], flipX);
        }

        internal static Vector4 FrameToUnityRect(SpriteSheet.Frame frame, bool flipX)
        {
            var r = frame.Cropped;
            float uMin = flipX ? r.Z : r.X;
            float uMax = flipX ? r.X : r.Z;
            float vBot = 1f - r.W;
            float vTop = 1f - r.Y;
            return new Vector4(uMin, vBot, uMax, vTop);
        }

        internal static void WriteQuadUvs(Vector2[] dst, int v, Vector4 rect)
        {
            dst[v]     = new Vector2(rect.x, rect.y);
            dst[v + 1] = new Vector2(rect.z, rect.y);
            dst[v + 2] = new Vector2(rect.z, rect.w);
            dst[v + 3] = new Vector2(rect.x, rect.w);
        }

        internal static void WriteQuadMeta(List<Vector3> uv2, int v, float blend, float heatOrGlow, float fowFloor = 0f)
        {
            var meta = new Vector3(blend, heatOrGlow, fowFloor);
            uv2[v] = meta;
            uv2[v + 1] = meta;
            uv2[v + 2] = meta;
            uv2[v + 3] = meta;
        }

        internal static void WriteBillboardQuad(
            Vector3[] verts, int v, Vector3 center, Vector3 rightAxis, Vector3 upAxis)
        {
            verts[v]     = center - rightAxis - upAxis;
            verts[v + 1] = center + rightAxis - upAxis;
            verts[v + 2] = center + rightAxis + upAxis;
            verts[v + 3] = center - rightAxis + upAxis;
        }

        internal static void WriteQuadColor(Color[] cols, int v, Color c)
        {
            cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = c;
        }

        internal static float Hash01(float x)
        {
            float s = Mathf.Sin(x * 12.9898f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        static Material BuildMat(
            Shader shader, string name, Texture tex,
            float mode, float softDepth, float intensity, float useFow, bool additive, int queue)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (tex != null) m.SetTexture(MainTexId, tex);
            m.SetFloat(ModeId, mode);
            m.SetFloat(SoftDepthId, softDepth);
            m.SetFloat(IntensityId, intensity);
            m.SetFloat(UseFowId, useFow);
            m.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            m.SetFloat(DstBlendId, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.renderQueue = queue;
            return m;
        }
    }
}
