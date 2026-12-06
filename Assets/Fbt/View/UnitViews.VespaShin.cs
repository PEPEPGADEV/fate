using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Volumetric 3D Shin (心) aura enveloping Vespa Crabro while ShinModifier is active (100% Local Space so
        // nothing trails behind Vespa when running or dashing):
        // 1. Live animated 3D skinned-mesh body flame shell (alpha-blended fiery amber-orange eroded contour +
        //    additive golden Fresnel rim sharing Vespa's live bones — hugs shoulders, coat, limbs seamlessly).
        // 2. 6 continuous 3D rising/spiraling golden-orange energy streams rendered as local-space LineRenderers
        //    sampling the exact rising spiral arc (identical look to TrailRenderer streams, zero smear on run).
        // 3. Local-space ParticleSystems with strict zero-border soft textures (rich fiery amber-orange flame
        //    wisps, incandescent golden-yellow rising tongues, and twinkling hot embers).
        // 4. Subtle pulsing fiery ground aura under Vespa's feet.
        const int ShinStreamCount = 6;
        const int ShinStreamSegments = 12;

        static Mesh shinGroundMesh;
        static Material shinBodyMat, shinGroundMat, shinStreamMat;
        static Material shinOuterWispMat, shinInnerWispMat, shinSparkMat;
        static Texture2D shinWispTex, shinSparkTex, shinStreamTex;
        static Shader sharedShinParticleShader;
        static readonly int ShinPhaseId = Shader.PropertyToID("_Phase");
        static readonly Vector3[] ShinStreamBuf = new Vector3[ShinStreamSegments];

        internal static Shader ResolveShinParticleShader()
        {
            if (sharedShinParticleShader != null) return sharedShinParticleShader;
            var refPart = Resources.Load<Material>("Vfx/ShinParticleRef");
            sharedShinParticleShader = (refPart != null && refPart.shader != null)
                ? refPart.shader
                : Shader.Find("Fbt/ShinParticle");
            return sharedShinParticleShader;
        }

        sealed class ShinAuraRig
        {
            public GameObject Root;
            public Renderer[] ShaderRenderers;
            public ParticleSystem[] Particles;
            public LineRenderer[] StreamLines;
            public float[] StreamBaseAngles;
            public float[] StreamRadii;
            public float[] StreamPhaseOffsets;
            public float[] StreamSpeeds;
            public float[] StreamHeights;
            public float Phase;
            public bool Visible;
            public bool WasPaused;
        }

        static bool EnsureShinAssets()
        {
            if (shinBodyMat != null && shinOuterWispMat != null && shinStreamMat != null) return true;
            var refMat = Resources.Load<Material>("Vfx/ShinAuraRef");
            var auraShader = (refMat != null && refMat.shader != null) ? refMat.shader : Shader.Find("Fbt/ShinAura");
            var partShader = ResolveShinParticleShader();
            if (auraShader == null || partShader == null) return false;

            if (shinGroundMesh == null) shinGroundMesh = BuildShinGroundMesh(radius: 1.0f);
            if (shinWispTex == null) shinWispTex = BuildShinWispTexture(128);
            if (shinSparkTex == null) shinSparkTex = BuildShinSparkTexture(64);
            if (shinStreamTex == null) shinStreamTex = BuildShinStreamTexture(64, 32);

            if (shinBodyMat == null)
            {
                shinBodyMat = new Material(auraShader) { hideFlags = HideFlags.HideAndDontSave };
                shinBodyMat.SetColor("_CoreColor", new Color(3.6f, 2.95f, 1.15f, 1f));
                shinBodyMat.SetColor("_MidColor", new Color(2.8f, 1.58f, 0.08f, 1f));
                shinBodyMat.SetColor("_OuterColor", new Color(1.75f, 0.62f, 0.02f, 1f));
                shinBodyMat.SetFloat("_Intensity", 1.10f);
                shinBodyMat.SetFloat("_Extrude", 0.018f);
                shinBodyMat.SetFloat("_NoiseAmp", 0.036f);
                shinBodyMat.SetFloat("_ScrollSpeed", 1.20f);
                shinBodyMat.SetFloat("_RimPower", 2.25f);
                shinBodyMat.SetFloat("_Mode", 0f);
            }

            if (shinGroundMat == null)
            {
                shinGroundMat = new Material(auraShader) { hideFlags = HideFlags.HideAndDontSave };
                shinGroundMat.SetColor("_CoreColor", new Color(3.2f, 2.55f, 0.85f, 1f));
                shinGroundMat.SetColor("_MidColor", new Color(2.7f, 1.45f, 0.06f, 1f));
                shinGroundMat.SetColor("_OuterColor", new Color(2.1f, 0.55f, 0.01f, 1f));
                shinGroundMat.SetFloat("_Intensity", 0.72f);
                shinGroundMat.SetFloat("_Mode", 1f);
                shinGroundMat.SetShaderPassEnabled("ShinBodyOuter", false);
            }

            if (shinStreamMat == null)
                shinStreamMat = CreateShinParticleMat(partShader, shinStreamTex, new Color(2.8f, 2.4f, 1.6f, 1f), additive: true);
            if (shinOuterWispMat == null)
                shinOuterWispMat = CreateShinParticleMat(partShader, shinWispTex, new Color(1.35f, 1.25f, 1.0f, 1f), additive: false);
            if (shinInnerWispMat == null)
                shinInnerWispMat = CreateShinParticleMat(partShader, shinWispTex, new Color(2.7f, 2.35f, 1.55f, 1f), additive: true);
            if (shinSparkMat == null)
                shinSparkMat = CreateShinParticleMat(partShader, shinSparkTex, new Color(3.2f, 2.8f, 1.8f, 1f), additive: true);

            return true;
        }

        static Material CreateShinParticleMat(Shader shader, Texture2D tex, Color hdrTint, bool additive)
        {
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Tint", hdrTint);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive
                ? UnityEngine.Rendering.BlendMode.One
                : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            return mat;
        }

        static float ShinHash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647f;
        }

        static float ShinValueNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = ShinHash(ix, iy), b = ShinHash(ix + 1, iy);
            float c = ShinHash(ix, iy + 1), d = ShinHash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float ShinFbm(float x, float y) =>
            0.55f * ShinValueNoise(x, y)
            + 0.30f * ShinValueNoise(x * 2.05f + 7.1f, y * 2.05f + 3.4f)
            + 0.15f * ShinValueNoise(x * 4.1f + 13.7f, y * 4.1f + 9.2f);

        // Soft turbulent flame wisp with STRICT zero alpha well before the texture border (no square quad edges ever!).
        static Texture2D BuildShinWispTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VespaShinWispTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float dy = (v - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float dx = (u - 0.5f) * 2f;
                    float radial = Mathf.Sqrt(dx * dx + dy * dy);
                    float circleMask = Mathf.Pow(Mathf.SmoothStep(0.86f, 0.08f, radial), 1.85f);
                    float warp = (ShinFbm(u * 3.8f + 2f, v * 3.8f) - 0.5f) * 0.42f;
                    float n = ShinFbm((u + warp) * 5.2f, v * 3.6f + 1.5f);
                    float flame = Mathf.Clamp01(circleMask * Mathf.Pow(Mathf.Clamp01(n * 1.25f - 0.12f), 1.25f) * 1.65f);
                    px[y * size + x] = new Color(1f, 1f, 1f, flame);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Cross-section profile for smooth 3D glowing energy streams (hot golden-white spine fading softly to 0 at edges).
        static Texture2D BuildShinStreamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VespaShinStreamTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float dy = Mathf.Abs(v - 0.5f) * 2f;
                float core = Mathf.Exp(-dy * dy * 10f);
                float halo = Mathf.Exp(-dy * dy * 2.4f) * Mathf.SmoothStep(0.95f, 0.25f, dy);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float along = Mathf.SmoothStep(0f, 0.16f, u) * Mathf.SmoothStep(1f, 0.20f, u);
                    float a = Mathf.Clamp01((core * 0.85f + halo * 0.65f) * along);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Crisp radiant glowing ember/spark sprite with strict zero border.
        static Texture2D BuildShinSparkTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VespaShinSparkTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d2 = r * r;
                    float edge = Mathf.SmoothStep(0.90f, 0.30f, r);
                    float halo = Mathf.Exp(-d2 * 4.8f) * edge;
                    float core = Mathf.Exp(-d2 * 18f);
                    float a = Mathf.Clamp01(halo + core * 0.65f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        internal static Mesh BuildShinGroundMesh(float radius)
        {
            var mesh = new Mesh { name = "VespaShinGround", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-radius, 0.045f, -radius),
                new Vector3(radius, 0.045f, -radius),
                new Vector3(radius, 0.045f, radius),
                new Vector3(-radius, 0.045f, radius),
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        static bool IsVespaBodyMeshForShin(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null) return false;
            string n = smr.name;
            string mn = smr.sharedMesh.name;
            return n != "Mesh_Blade" && n != "Mesh_harpoon" && n != "Mesh_Scabbard"
                && n != "Glasses" && n != "HAIR1" && n != "Hair2" && n != "ID badge.001"
                && mn != "Mesh_Blade" && mn != "Mesh_harpoon" && mn != "Mesh_Scabbard";
        }

        static ShinAuraRig CreateShinAuraRig(int unitId, Transform vespaRoot)
        {
            if (!EnsureShinAssets() || vespaRoot == null) return null;
            var root = new GameObject($"VespaShinAura {unitId}");
            root.transform.SetParent(vespaRoot, false);

            var shaderRenderers = new List<Renderer>(8);

            // 1. Live animated 3D skinned-mesh body flame contour (Clothes1, Coat, Pants, HEAD2).
            var bodyHost = new GameObject("BodyShell");
            bodyHost.transform.SetParent(root.transform, false);
            var sourceSmrs = vespaRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < sourceSmrs.Length; i++)
            {
                var src = sourceSmrs[i];
                if (!IsVespaBodyMeshForShin(src)) continue;
                var partGo = new GameObject("Shin_" + src.name);
                partGo.transform.SetParent(bodyHost.transform, false);
                partGo.transform.localPosition = src.transform.localPosition;
                partGo.transform.localRotation = src.transform.localRotation;
                partGo.transform.localScale = src.transform.localScale;
                var dst = partGo.AddComponent<SkinnedMeshRenderer>();
                dst.sharedMesh = src.sharedMesh;
                dst.bones = src.bones;
                dst.rootBone = src.rootBone;
                dst.localBounds = src.localBounds;
                int subCount = Mathf.Max(1, src.sharedMesh.subMeshCount);
                var mats = new Material[subCount];
                for (int m = 0; m < subCount; m++) mats[m] = shinBodyMat;
                dst.sharedMaterials = mats;
                dst.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dst.receiveShadows = false;
                shaderRenderers.Add(dst);
            }

            // 2. Ground heat halo at Vespa's feet.
            shaderRenderers.Add(AddMangShell(root.transform, "GroundHalo", shinGroundMesh, shinGroundMat));

            // 3. 6 continuous 3D rising & weaving golden-orange energy streams (100% Local Space — zero smear on run!).
            var rng = new System.Random(unitId * 3571 + 4242);
            var lines = new LineRenderer[ShinStreamCount];
            var baseAngles = new float[ShinStreamCount];
            var radii = new float[ShinStreamCount];
            var phaseOffsets = new float[ShinStreamCount];
            var speeds = new float[ShinStreamCount];
            var heights = new float[ShinStreamCount];

            var streamGrad = new Gradient();
            streamGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.28f, 0.01f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.62f, 0.08f), 0.58f),
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.68f, 0.42f),
                    new GradientAlphaKey(0.92f, 0.86f),
                    new GradientAlphaKey(0f, 1f),
                });
            var widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.015f),
                new Keyframe(0.35f, 0.13f),
                new Keyframe(0.80f, 0.24f),
                new Keyframe(1f, 0.05f));

            for (int s = 0; s < ShinStreamCount; s++)
            {
                baseAngles[s] = (s / (float)ShinStreamCount) * Mathf.PI * 2f;
                radii[s] = 0.44f + (float)rng.NextDouble() * 0.24f;
                phaseOffsets[s] = s / (float)ShinStreamCount;
                speeds[s] = 0.52f + (float)rng.NextDouble() * 0.22f;
                heights[s] = 2.25f + (float)rng.NextDouble() * 0.55f;

                var lineGo = new GameObject($"ShinStream_{s}");
                lineGo.transform.SetParent(root.transform, false);
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = ShinStreamSegments;
                lr.sharedMaterial = shinStreamMat;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.widthCurve = widthCurve;
                lr.colorGradient = streamGrad;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lines[s] = lr;
            }

            // 4. Local-space ParticleSystems with rich flame tongues & strictly zero-border soft textures.
            var particles = new ParticleSystem[3];
            particles[0] = CreateOuterFlameParticles(root.transform);
            particles[1] = CreateInnerGoldParticles(root.transform);
            particles[2] = CreateSparkParticles(root.transform);

            var rig = new ShinAuraRig
            {
                Root = root,
                ShaderRenderers = shaderRenderers.ToArray(),
                Particles = particles,
                StreamLines = lines,
                StreamBaseAngles = baseAngles,
                StreamRadii = radii,
                StreamPhaseOffsets = phaseOffsets,
                StreamSpeeds = speeds,
                StreamHeights = heights,
            };
            UpdateShinStreams(rig);
            root.SetActive(false);
            return rig;
        }

        static ParticleSystem ConfigureBasePs(Transform parent, string name, Material mat,
            float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax,
            float emitRate, int maxParticles, Vector3 localPos, float shapeRadius, float shapeHeight,
            ParticleSystemRenderMode renderMode, float lengthScale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            // Local space keeps every flame tongue & spark attached cleanly to Vespa while running/dashing.
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.maxParticles = maxParticles;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = emitRate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.ConeVolume;
            sh.angle = 5f;
            sh.radius = shapeRadius;
            sh.radiusThickness = 0.78f;
            sh.length = shapeHeight;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = renderMode;
            rend.lengthScale = lengthScale;
            rend.velocityScale = renderMode == ParticleSystemRenderMode.Stretch ? 0.14f : 0f;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        static Gradient MakeGradient(Color c0, float a0, Color c1, float a1, Color c2, float a2, float midTime = 0.45f)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, midTime), new GradientColorKey(c2, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a0, 0.16f), new GradientAlphaKey(a1, midTime), new GradientAlphaKey(a2, 0.80f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static ParticleSystem CreateOuterFlameParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "OuterFlames", shinOuterWispMat,
                lifeMin: 0.65f, lifeMax: 1.05f, speedMin: 1.15f, speedMax: 1.75f,
                sizeMin: 0.62f, sizeMax: 1.02f, emitRate: 38f, maxParticles: 76,
                localPos: new Vector3(0f, 0.25f, 0f), shapeRadius: 0.38f, shapeHeight: 0.95f,
                renderMode: ParticleSystemRenderMode.Stretch, lengthScale: 1.65f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.76f, 0.12f), 0.58f,
                new Color(0.98f, 0.52f, 0.04f), 0.50f,
                new Color(0.82f, 0.28f, 0.01f), 0.16f, 0.48f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.32f, 1.05f), new Keyframe(1f, 0.28f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.32f;
            noise.frequency = 1.4f;
            noise.scrollSpeed = 0.75f;
            noise.damping = true;
            noise.octaveCount = 2;
            return ps;
        }

        static ParticleSystem CreateInnerGoldParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "InnerGoldFlames", shinInnerWispMat,
                lifeMin: 0.52f, lifeMax: 0.86f, speedMin: 1.35f, speedMax: 2.05f,
                sizeMin: 0.44f, sizeMax: 0.78f, emitRate: 40f, maxParticles: 72,
                localPos: new Vector3(0f, 0.22f, 0f), shapeRadius: 0.30f, shapeHeight: 0.90f,
                renderMode: ParticleSystemRenderMode.Stretch, lengthScale: 2.05f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.96f, 0.62f), 0.82f,
                new Color(1.00f, 0.74f, 0.10f), 0.70f,
                new Color(0.96f, 0.42f, 0.02f), 0.18f, 0.44f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.50f), new Keyframe(0.28f, 1.0f), new Keyframe(1f, 0.20f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.38f;
            noise.frequency = 1.6f;
            noise.scrollSpeed = 0.85f;
            return ps;
        }

        static ParticleSystem CreateSparkParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "HotSparks", shinSparkMat,
                lifeMin: 0.65f, lifeMax: 1.25f, speedMin: 1.0f, speedMax: 1.95f,
                sizeMin: 0.055f, sizeMax: 0.135f, emitRate: 22f, maxParticles: 50,
                localPos: new Vector3(0f, 0.20f, 0f), shapeRadius: 0.46f, shapeHeight: 1.05f,
                renderMode: ParticleSystemRenderMode.Billboard);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.98f, 0.78f), 1.0f,
                new Color(1.00f, 0.74f, 0.14f), 0.88f,
                new Color(1.00f, 0.38f, 0.02f), 0.22f, 0.55f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(0.20f, 1.0f), new Keyframe(1f, 0.05f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 1.6f;
            noise.scrollSpeed = 0.85f;
            return ps;
        }

        static Vector3 SampleShinStreamPoint(ShinAuraRig rig, int s, float life, float phaseAtSample)
        {
            float dir = s % 2 == 0 ? 1f : -1f;
            float ang = rig.StreamBaseAngles[s] + dir * (life * 2.25f + Mathf.Sin(phaseAtSample * 1.15f + s) * 0.38f)
                + phaseAtSample * dir * 0.35f;
            float sway = 0.12f * Mathf.Sin(life * Mathf.PI * 2.5f + s * 1.9f + phaseAtSample * 2.0f);
            float rad = rig.StreamRadii[s] * Mathf.Lerp(1.08f, 0.42f, Mathf.Pow(life, 1.15f)) + sway;
            float y = 0.12f + life * rig.StreamHeights[s];
            return new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
        }

        static void UpdateShinStreams(ShinAuraRig rig)
        {
            const float tailSpan = 0.36f;
            for (int s = 0; s < rig.StreamLines.Length; s++)
            {
                var lr = rig.StreamLines[s];
                if (lr == null) continue;
                float speed = rig.StreamSpeeds[s];
                float headLife = Mathf.Repeat(rig.StreamPhaseOffsets[s] + rig.Phase * speed, 1f);
                float tailLife = Mathf.Max(0f, headLife - tailSpan);
                float span = headLife - tailLife;
                bool visible = span > 0.02f && headLife < 0.98f;
                lr.enabled = visible;
                if (!visible) continue;

                for (int k = 0; k < ShinStreamSegments; k++)
                {
                    float t = k / (float)(ShinStreamSegments - 1);
                    float sampleLife = Mathf.Lerp(tailLife, headLife, t);
                    float dtBack = (headLife - sampleLife) / Mathf.Max(0.05f, speed);
                    ShinStreamBuf[k] = SampleShinStreamPoint(rig, s, sampleLife, rig.Phase - dtBack);
                }
                lr.SetPositions(ShinStreamBuf);
            }
        }

        void StepVespaShinAuras()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!(e.LoadoutView is VespaLoadoutView vv)) continue;
                var unit = e.CurrentUnit;
                bool comboShinFlare = VespaCombo.Of(unit) is VespaCombo vc && vc.Stage >= VespaComboStage.FinisherWindup;
                bool active = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                    && e.Transform != null && e.Transform.gameObject.activeSelf
                    && (ShinModifier.Of(unit) != null || comboShinFlare);
                StepShinAuraRig(ref vv.ShinRig, e, i, unit, active);
            }
        }

        void StepShinAuraRig(ref ShinAuraRig rig, Entry e, int entryIndex, Unit unit, bool active)
        {
            if (!active)
            {
                HideShinAuraRig(rig);
                return;
            }

            if (rig == null)
                rig = CreateShinAuraRig(unit.Id, e.Transform);
            if (rig == null || rig.Root == null) return;

            if (rig.Root.transform.parent != e.Transform)
            {
                rig.Root.transform.SetParent(e.Transform, false);
                rig.Root.transform.localPosition = Vector3.zero;
                rig.Root.transform.localRotation = Quaternion.identity;
                rig.Root.transform.localScale = Vector3.one;
            }

            float clock = ResolveUnitClock(entryIndex);
            bool justShown = !rig.Visible;
            if (justShown)
            {
                rig.Visible = true;
                rig.Root.SetActive(true);
                rig.WasPaused = false;
                for (int p = 0; p < rig.Particles.Length; p++)
                {
                    var ps = rig.Particles[p];
                    if (ps == null) continue;
                    ps.Clear(true);
                    ps.Play(true);
                    ps.Simulate(0.55f, withChildren: true, restart: false, fixedTimeStep: false);
                    if (!wasWorldPaused) ps.Play(true);
                }
            }

            if (wasWorldPaused != rig.WasPaused)
            {
                rig.WasPaused = wasWorldPaused;
                for (int p = 0; p < rig.Particles.Length; p++)
                {
                    var ps = rig.Particles[p];
                    if (ps == null) continue;
                    if (wasWorldPaused) ps.Pause(true);
                    else ps.Play(true);
                }
            }

            if (!wasWorldPaused && frameDt > 0f)
            {
                rig.Phase += frameDt * clock;
                UpdateShinStreams(rig);
            }
            else if (justShown)
            {
                UpdateShinStreams(rig);
            }

            for (int p = 0; p < rig.Particles.Length; p++)
            {
                var ps = rig.Particles[p];
                if (ps == null) continue;
                var main = ps.main;
                main.simulationSpeed = clock;
            }

            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetFloat(ShinPhaseId, rig.Phase);
            for (int s = 0; s < rig.ShaderRenderers.Length; s++)
                if (rig.ShaderRenderers[s] != null) rig.ShaderRenderers[s].SetPropertyBlock(block);
        }

        static void HideShinAuraRig(ShinAuraRig rig)
        {
            if (rig == null || !rig.Visible) return;
            rig.Visible = false;
            if (rig.Particles != null)
            {
                for (int p = 0; p < rig.Particles.Length; p++)
                    if (rig.Particles[p] != null)
                        rig.Particles[p].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (rig.Root != null) rig.Root.SetActive(false);
        }

        static void CleanupShinAuraRig(ref ShinAuraRig rig)
        {
            if (rig != null)
            {
                if (rig.Root != null) Destroy(rig.Root);
                rig = null;
            }
        }

        static void HideShinRig(VespaLoadoutView vv) => HideShinAuraRig(vv?.ShinRig);

        static void CleanupShinRig(VespaLoadoutView vv)
        {
            if (vv != null) CleanupShinAuraRig(ref vv.ShinRig);
        }

        static void DisposeSharedShinAssets()
        {
            if (shinGroundMesh != null) { Destroy(shinGroundMesh); shinGroundMesh = null; }
            if (shinBodyMat != null) { Destroy(shinBodyMat); shinBodyMat = null; }
            if (shinGroundMat != null) { Destroy(shinGroundMat); shinGroundMat = null; }
            if (shinStreamMat != null) { Destroy(shinStreamMat); shinStreamMat = null; }
            if (shinOuterWispMat != null) { Destroy(shinOuterWispMat); shinOuterWispMat = null; }
            if (shinInnerWispMat != null) { Destroy(shinInnerWispMat); shinInnerWispMat = null; }
            if (shinSparkMat != null) { Destroy(shinSparkMat); shinSparkMat = null; }
            if (shinWispTex != null) { Destroy(shinWispTex); shinWispTex = null; }
            if (shinSparkTex != null) { Destroy(shinSparkTex); shinSparkTex = null; }
            if (shinStreamTex != null) { Destroy(shinStreamTex); shinStreamTex = null; }
        }
    }
}
