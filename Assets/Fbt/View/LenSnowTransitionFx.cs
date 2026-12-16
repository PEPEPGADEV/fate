using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Crisp, short-lived world-space shattered-mirror glass &amp; high-speed ice-sparkle bursts for
    /// Master Len's snowstorm transition (both bystander view in Fuyuki and arrival/exit snaps),
    /// replacing oversized milky spheres and slow lingering debris with a sharp ~0.35 s shatter.
    /// </summary>
    internal static class LenSnowTransitionFx
    {
        struct ActiveBurst
        {
            public GameObject Root;
            public float Remaining;
        }

        static readonly List<ActiveBurst> Active = new List<ActiveBurst>(8);
        static Texture2D shardTex;
        static Texture2D sparkTex;
        static Material shardMat;
        static Material sparkMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        internal static void SpawnShatterSnap(Vector3 worldPos, float scale = 1f)
        {
            EnsureAssets();
            if (shardMat == null || sparkMat == null) return;

            var go = new GameObject("LenMirrorSnapFx") { hideFlags = HideFlags.DontSave };
            go.transform.position = worldPos;

            SpawnCoreFlash(go.transform, scale);
            SpawnShardBurst(go.transform, scale);
            SpawnFastSparkleBurst(go.transform, scale);

            Active.Add(new ActiveBurst { Root = go, Remaining = 0.45f });
        }

        static void SpawnCoreFlash(Transform parent, float scale)
        {
            var go = new GameObject("SnapCoreFlash") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.20f;
            main.startLifetime = 0.15f;
            main.startSpeed = 0f;
            main.startSize = 2.6f * scale;
            main.startColor = new Color(0.92f, 0.97f, 1.00f, 0.95f);
            main.maxParticles = 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.25f),
                new Keyframe(0.28f, 1.00f),
                new Keyframe(1.00f, 0.05f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.76f, 0.88f, 1.00f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = sparkMat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            ps.Play();
        }

        internal static void Step(float dt)
        {
            if (Active.Count == 0 || dt <= 0f) return;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var b = Active[i];
                b.Remaining -= dt;
                if (b.Remaining <= 0f || b.Root == null)
                {
                    if (b.Root != null) DestroyObj(b.Root);
                    Active.RemoveAt(i);
                }
                else
                {
                    Active[i] = b;
                }
            }
        }

        internal static void ClearAll()
        {
            for (int i = 0; i < Active.Count; i++)
                if (Active[i].Root != null) DestroyObj(Active[i].Root);
            Active.Clear();
        }

        internal static void Dispose()
        {
            ClearAll();
            DestroyAsset(ref shardMat);
            DestroyAsset(ref sparkMat);
            DestroyAsset(ref shardTex);
            DestroyAsset(ref sparkTex);
        }

        internal static void PrewarmAssets()
        {
            EnsureAssets();
            VfxPlayer.EnqueueMaterialWarmup(shardMat);
            VfxPlayer.EnqueueMaterialWarmup(sparkMat);
        }

        static void EnsureAssets()
        {
            if (shardMat != null && sparkMat != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
            var psShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (psShader == null) return;

            shardTex = BuildFacetedShardTexture(128);
            sparkTex = BuildSharpSparkTexture(64);
            shardMat = CreateMat(psShader, shardTex, "LenMirrorShardMat", additive: false);
            sparkMat = CreateMat(psShader, sparkTex, "LenMirrorSparkMat", additive: true);
        }

        static void SpawnShardBurst(Transform parent, float scale)
        {
            var go = new GameObject("MirrorShards") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.40f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8.5f * scale, 15.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f * scale, 0.64f * scale);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.86f, 0.95f, 1.00f, 0.94f),
                new Color(0.76f, 0.80f, 1.00f, 0.88f));
            main.maxParticles = 36;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.32f * scale;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = 1.4f * scale;
            limitVel.dampen = 0.28f;

            var rotVel = ps.rotationOverLifetime;
            rotVel.enabled = true;
            rotVel.separateAxes = true;
            rotVel.x = new ParticleSystem.MinMaxCurve(-9f, 9f);
            rotVel.y = new ParticleSystem.MinMaxCurve(-11f, 11f);
            rotVel.z = new ParticleSystem.MinMaxCurve(-10f, 10f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.85f),
                new Keyframe(0.18f, 1.08f),
                new Keyframe(0.72f, 0.52f),
                new Keyframe(1.00f, 0.00f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.82f, 0.93f, 1.00f), 0.45f),
                    new GradientColorKey(new Color(0.68f, 0.78f, 1.00f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.96f, 0f),
                    new GradientAlphaKey(0.88f, 0.50f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = shardMat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            ps.Play();
        }

        static void SpawnFastSparkleBurst(Transform parent, float scale)
        {
            var go = new GameObject("FastIceSparkles") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.32f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(14.0f * scale, 24.0f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f * scale, 0.22f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.99f, 1.00f, 1.00f),
                new Color(0.78f, 0.86f, 1.00f, 0.96f));
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f * scale;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.limit = 1.8f * scale;
            limitVel.dampen = 0.30f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.72f, 0.90f, 1.00f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.90f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = sparkMat;
            ren.renderMode = ParticleSystemRenderMode.Stretch;
            ren.velocityScale = 0.048f;
            ren.lengthScale = 1.65f;
            ren.shadowCastingMode = ShadowCastingMode.Off;
            ren.receiveShadows = false;
            ps.Play();
        }

        static Material CreateMat(Shader shader, Texture2D tex, string name, bool additive)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent + 18;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return m;
        }

        // Sharp asymmetric faceted crystal glass shard with bright specular rim and translucent icy interior.
        static Texture2D BuildFacetedShardTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "LenMirrorShardTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            // Asymmetric sharp 4-vertex glass shard polygon in [-1, 1]^2.
            var v0 = new Vector2(0.06f, 0.92f);
            var v1 = new Vector2(0.62f, -0.08f);
            var v2 = new Vector2(-0.14f, -0.90f);
            var v3 = new Vector2(-0.56f, 0.14f);

            for (int y = 0; y < size; y++)
            {
                float py = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float pxn = (x / (float)(size - 1)) * 2f - 1f;
                    var p = new Vector2(pxn, py);
                    float d0 = SignedEdgeDist(p, v0, v1);
                    float d1 = SignedEdgeDist(p, v1, v2);
                    float d2 = SignedEdgeDist(p, v2, v3);
                    float d3 = SignedEdgeDist(p, v3, v0);
                    float minD = Mathf.Min(Mathf.Min(d0, d1), Mathf.Min(d2, d3));
                    if (minD <= -0.03f)
                    {
                        px[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }
                    float mask = Mathf.SmoothStep(-0.025f, 0.025f, minD);
                    float bevel = Mathf.SmoothStep(0.11f, 0.0f, minD);
                    // Diagonal specular facet split across the crystal pane.
                    float facet = p.x * 0.72f + p.y * 0.45f > 0f ? 1.0f : 0.74f;
                    float sheen = Mathf.Clamp01(0.62f * facet + 0.38f * bevel + Mathf.Max(0f, p.y) * 0.18f);
                    float r = Mathf.Lerp(0.70f, 1.00f, sheen);
                    float g = Mathf.Lerp(0.86f, 1.00f, sheen);
                    float b = 1.00f;
                    float a = mask * Mathf.Clamp01(0.66f + 0.34f * bevel);
                    px[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(r * 255f),
                        (byte)Mathf.RoundToInt(g * 255f),
                        (byte)Mathf.RoundToInt(b * 255f),
                        (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static float SignedEdgeDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var e = b - a;
            float len = Mathf.Max(1e-5f, e.magnitude);
            // Clockwise polygon inward normal is (-e.y, e.x) / len? Check: v0(0,1)->v1(1,0): e=(1,-1), inward=(-1,-1).
            var inward = new Vector2(-e.y / len, e.x / len);
            // Verify sign toward origin (0,0): dot(inward, -a) should be positive.
            if (Vector2.Dot(inward, -a) < 0f) inward = -inward;
            return Vector2.Dot(p - a, inward);
        }

        // Crisp 4-point ice star glint for ultra-fast sparkle streaks.
        static Texture2D BuildSharpSparkTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "LenMirrorSparkTex",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs((y / (float)(size - 1)) * 2f - 1f);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x / (float)(size - 1)) * 2f - 1f);
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 1.45f);
                    float star = Mathf.Clamp01(1f - (Mathf.Sqrt(dx) + Mathf.Sqrt(dy)) * 0.92f);
                    float a = Mathf.Clamp01(Mathf.Max(core * core, star * 1.25f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static void DestroyObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        static void DestroyAsset<T>(ref T obj) where T : Object
        {
            if (obj == null) return;
            DestroyObj(obj);
            obj = null;
        }
    }
}
