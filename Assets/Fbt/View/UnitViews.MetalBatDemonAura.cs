using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Volumetric 3D "Blood-Red Battle Demon" Fighting Spirit aura for Metal Bat's Red 1 talent
        // (Unbroken Spirit / «Несломленный дух») while at Low HP (<50% HP) + Fighting Spirit (or Undying):
        // 1. Live skinned-mesh body + steel bat demon inferno shell (obsidian-blood jagged outer flame contour
        //    + HDR arterial crimson Fresnel veins via Fbt/MetalBatDemonAura).
        // 2. Swirling dark-blood + expanding crimson pressure shock-ring beneath his boots.
        // 3. 6 rising dark-blood spirit tendrils spiraling smoothly around Metal Bat (100% local space, zero smear).
        // 4. 4 local/custom-space ParticleSystems (dark blood-ink flames, blazing scarlet inferno tongues, violent
        //    crimson embers, and bat-barrel sparks) with strictly zero-border procedural textures.
        // 5. Blazing anime crimson demon eye glints anchored to Head Ref + subtle grounded red point light.
        const int MbDemonTendrilCount = 6;
        const int MbDemonTendrilSegments = 14;

        static readonly int MbDemonPhaseId = Shader.PropertyToID("_Phase");
        static readonly int MbDemonIntensityId = Shader.PropertyToID("_Intensity");
        static readonly int MbDemonOverdriveId = Shader.PropertyToID("_Overdrive");
        static readonly int MbDemonHeroOriginId = Shader.PropertyToID("_HeroOrigin");
        static readonly int MbDemonHeroRightId = Shader.PropertyToID("_HeroRight");
        static readonly int MbDemonHeroForwardId = Shader.PropertyToID("_HeroForward");
        static readonly int MbDemonEyeTintId = Shader.PropertyToID("_Tint");

        static readonly Vector3 MbEyeLocalLeft = new Vector3(-0.032f, -0.086f, -0.030f);
        static readonly Vector3 MbEyeLocalRight = new Vector3(0.032f, -0.086f, -0.030f);
        static readonly Vector3[] MbTendrilBuf = new Vector3[MbDemonTendrilSegments];

        static Mesh mbDemonGroundMesh, mbDemonEyeQuadMesh;
        static Material mbDemonBodyMat, mbDemonBatMat, mbDemonGroundMat;
        static Material mbDemonDarkFlameMat, mbDemonScarletFlameMat, mbDemonSparkMat;
        static Material mbDemonTendrilMat, mbDemonEyeMat;
        static Texture2D mbDemonFlameTex, mbDemonSparkTex, mbDemonTendrilTex, mbDemonEyeTex;

        sealed class MetalBatDemonAuraRig
        {
            public GameObject Root;
            public Transform GroundDisc;
            public Renderer[] ShaderRenderers;
            public ParticleSystem[] Particles;
            public float[] BaseEmitRates;
            public LineRenderer[] TendrilLines;
            public float[] TendrilBaseAngles;
            public float[] TendrilRadii;
            public float[] TendrilOffsets;
            public float[] TendrilSpeeds;
            public float[] TendrilHeights;
            public Transform HeadBone, BatBaseBone, BatTipBone;
            public Transform BatSparkTransform;
            public Transform EyeLeftTr, EyeRightTr;
            public MeshRenderer EyeLeftMr, EyeRightMr;
            public Light DemonLight;
            public float Phase;
            public float SmoothedIntensity;
            public float SmoothedOverdrive;
            public bool Visible;
            public bool WasPaused;
        }

        static bool EvaluateMetalBatDemonAura(Unit unit, out float intensity, out float overdrive)
        {
            intensity = 0f;
            overdrive = 0f;
            if (unit == null || !unit.IsAlive || unit.ArePassivesDisabled) return false;

            // G combo («Жестокий Натиск») ignites full Blood-Red Battle Demon overdrive even without Red 1!
            var gc = MetalBatCombo.Of(unit);
            if (gc != null && (unit.Casting == gc || gc.Active))
            {
                float ramp = unit.Casting == gc ? Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(gc.CastFraction(unit))) : 1.0f;
                intensity = ramp;
                overdrive = unit.Casting == gc ? Mathf.Lerp(0.45f, 0.88f, Mathf.Clamp01(gc.CastFraction(unit)))
                    : Mathf.Lerp(0.85f, 1.0f, gc.StageProgress);
                return true;
            }

            if (!MetalBatTalents.HasUnbrokenSpirit(unit)) return false;

            bool undying = MetalBatUndyingModifier.Of(unit) != null;
            bool unbrokenWindup = MetalBatTUnbroken.Of(unit)?.Stage == MetalBatUnbrokenStage.Windup;
            var d = MetalBatD.Of(unit);
            float spirit = d != null ? d.Spirit : 0f;
            float hpFrac = unit.MaxHealth > 1f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 1f;

            if (undying)
            {
                intensity = 1f;
                overdrive = 1f;
                return true;
            }

            if (unbrokenWindup)
            {
                intensity = 0.94f;
                overdrive = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(spirit / 120f));
                return true;
            }

            // Requires Low HP (<50% HP, matching Unbroken Spirit heal & T threshold) + Fighting Spirit.
            if (hpFrac > 0.50f || spirit < 20f) return false;

            float spiritRamp = spirit < 32f
                ? Mathf.Lerp(0f, 0.38f, (spirit - 20f) / 12f)
                : Mathf.Lerp(0.38f, 1.00f, Mathf.Clamp01((spirit - 32f) / 82f));
            float hpWeight = Mathf.Lerp(0.68f, 1.00f, Mathf.Clamp01((0.50f - hpFrac) / 0.34f));

            intensity = Mathf.Clamp01(spiritRamp * hpWeight);
            overdrive = Mathf.Clamp01((spirit - 78f) / 72f) * Mathf.Lerp(0.38f, 1f, Mathf.Clamp01((0.46f - hpFrac) / 0.30f));
            return intensity > 0.01f;
        }

        static bool EnsureMetalBatDemonAuraAssets()
        {
            if (mbDemonBodyMat != null && mbDemonDarkFlameMat != null && mbDemonTendrilMat != null) return true;

            var auraShader = Shader.Find("Fbt/MetalBatDemonAura");
            if (auraShader == null)
            {
                var refMat = Resources.Load<Material>("Vfx/MetalBatDemonAuraRef");
                if (refMat != null) auraShader = refMat.shader;
            }
            var partShader = Shader.Find("Fbt/ShinParticle");
            if (partShader == null)
            {
                var refPart = Resources.Load<Material>("Vfx/ShinParticleRef");
                if (refPart != null) partShader = refPart.shader;
            }
            if (auraShader == null || partShader == null) return false;

            if (mbDemonGroundMesh == null) mbDemonGroundMesh = BuildShinGroundMesh(radius: 1.48f);
            if (mbDemonEyeQuadMesh == null) mbDemonEyeQuadMesh = BuildDemonEyeQuadMesh();
            if (mbDemonFlameTex == null) mbDemonFlameTex = BuildDemonJaggedFlameTexture(128);
            if (mbDemonSparkTex == null) mbDemonSparkTex = BuildDemonSparkTexture(64);
            if (mbDemonTendrilTex == null) mbDemonTendrilTex = BuildDemonStreamTexture(64, 32);
            if (mbDemonEyeTex == null) mbDemonEyeTex = BuildDemonEyeFlareTexture(128, 64);

            if (mbDemonBodyMat == null)
            {
                mbDemonBodyMat = new Material(auraShader) { name = "MetalBatDemonBody", hideFlags = HideFlags.HideAndDontSave };
                mbDemonBodyMat.SetColor("_CoreColor", new Color(3.8f, 0.10f, 0.05f, 1f));
                mbDemonBodyMat.SetColor("_MidColor", new Color(2.8f, 0.020f, 0.018f, 1f));
                mbDemonBodyMat.SetColor("_OuterColor", new Color(1.35f, 0.010f, 0.016f, 1f));
                mbDemonBodyMat.SetColor("_ShadowColor", new Color(0.022f, 0.0005f, 0.002f, 1f));
                mbDemonBodyMat.SetFloat("_Extrude", 0.012f);
                mbDemonBodyMat.SetFloat("_NoiseAmp", 0.018f);
                mbDemonBodyMat.SetFloat("_ScrollSpeed", 2.35f);
                mbDemonBodyMat.SetFloat("_RimPower", 1.85f);
                mbDemonBodyMat.SetFloat("_Mode", 0f);
                mbDemonBodyMat.SetFloat("_OuterCull", (float)CullMode.Front);
                mbDemonBodyMat.SetFloat("_InnerCull", (float)CullMode.Back);
            }

            if (mbDemonBatMat == null)
            {
                mbDemonBatMat = new Material(auraShader) { name = "MetalBatDemonBat", hideFlags = HideFlags.HideAndDontSave };
                mbDemonBatMat.SetColor("_CoreColor", new Color(4.4f, 0.14f, 0.06f, 1f));
                mbDemonBatMat.SetColor("_MidColor", new Color(3.2f, 0.024f, 0.020f, 1f));
                mbDemonBatMat.SetColor("_OuterColor", new Color(1.65f, 0.012f, 0.018f, 1f));
                mbDemonBatMat.SetColor("_ShadowColor", new Color(0.028f, 0.001f, 0.003f, 1f));
                mbDemonBatMat.SetFloat("_Extrude", 0.009f);
                mbDemonBatMat.SetFloat("_NoiseAmp", 0.014f);
                mbDemonBatMat.SetFloat("_ScrollSpeed", 2.95f);
                mbDemonBatMat.SetFloat("_RimPower", 1.45f);
                mbDemonBatMat.SetFloat("_Mode", 2f);
                mbDemonBatMat.SetFloat("_OuterCull", (float)CullMode.Front);
                mbDemonBatMat.SetFloat("_InnerCull", (float)CullMode.Back);
            }

            if (mbDemonGroundMat == null)
            {
                mbDemonGroundMat = new Material(auraShader) { name = "MetalBatDemonGround", hideFlags = HideFlags.HideAndDontSave };
                mbDemonGroundMat.SetColor("_CoreColor", new Color(4.6f, 0.10f, 0.05f, 1f));
                mbDemonGroundMat.SetColor("_MidColor", new Color(3.4f, 0.025f, 0.020f, 1f));
                mbDemonGroundMat.SetColor("_OuterColor", new Color(1.45f, 0.010f, 0.016f, 1f));
                mbDemonGroundMat.SetColor("_ShadowColor", new Color(0.022f, 0.0005f, 0.003f, 1f));
                mbDemonGroundMat.SetFloat("_Mode", 1f);
                mbDemonGroundMat.SetFloat("_OuterCull", (float)CullMode.Off);
                mbDemonGroundMat.SetFloat("_InnerCull", (float)CullMode.Off);
            }

            if (mbDemonDarkFlameMat == null)
                mbDemonDarkFlameMat = CreateShinParticleMat(partShader, mbDemonFlameTex, new Color(1.10f, 1.0f, 1.0f, 1f), additive: false);
            if (mbDemonScarletFlameMat == null)
                mbDemonScarletFlameMat = CreateShinParticleMat(partShader, mbDemonFlameTex, new Color(2.55f, 0.045f, 0.032f, 1f), additive: false);
            if (mbDemonSparkMat == null)
                mbDemonSparkMat = CreateShinParticleMat(partShader, mbDemonSparkTex, new Color(4.4f, 0.06f, 0.03f, 1f), additive: true);
            if (mbDemonTendrilMat == null)
                mbDemonTendrilMat = CreateShinParticleMat(partShader, mbDemonTendrilTex, new Color(1.65f, 1.0f, 1.0f, 1f), additive: false);
            if (mbDemonEyeMat == null)
            {
                mbDemonEyeMat = CreateShinParticleMat(partShader, mbDemonEyeTex, new Color(5.2f, 0.055f, 0.040f, 1f), additive: true);
                mbDemonEyeMat.renderQueue = 3055;
            }

            return true;
        }

        static Mesh BuildDemonEyeQuadMesh()
        {
            var mesh = new Mesh { name = "MetalBatDemonEyeQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // Sharp, ragged vertical flame tongue sprite with strict zero alpha well before texture borders.
        static Texture2D BuildDemonJaggedFlameTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "MetalBatDemonFlameTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float dy = (v - 0.45f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float dx = (u - 0.5f) * 2f;
                    // Taper narrower toward top so flames lick upward into razor tips.
                    float widthScale = Mathf.Lerp(1.05f, 0.46f, v);
                    float rx = dx / Mathf.Max(0.18f, widthScale);
                    float rad = Mathf.Sqrt(rx * rx + dy * dy);
                    float env = Mathf.Pow(SmoothRange(0.88f, 0.08f, rad), 1.45f);
                    float border = SmoothRange(0.02f, 0.14f, u) * SmoothRange(0.98f, 0.86f, u)
                        * SmoothRange(0.02f, 0.14f, v) * SmoothRange(0.98f, 0.84f, v);

                    float warp = (ShinFbm(u * 4.4f + 5.1f, v * 3.0f) - 0.5f) * 0.46f;
                    float raw = ShinFbm((u + warp) * 6.2f, v * 3.4f + 2.3f);
                    float ridged = 1f - Mathf.Abs(raw * 2f - 1f);
                    float flame = Mathf.Clamp01(env * border * Mathf.Pow(Mathf.Clamp01(ridged * 1.15f + raw * 0.35f - 0.18f), 1.10f) * 1.90f);
                    px[y * size + x] = new Color(1f, 1f, 1f, flame);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Sharp diamond-core ember/blood-spark sprite with strict zero border.
        static Texture2D BuildDemonSparkTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "MetalBatDemonSparkTex",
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
                    float edge = SmoothRange(0.92f, 0.24f, r);
                    float diamond = Mathf.Exp(-(Mathf.Abs(dx) * 3.8f + Mathf.Abs(dy) * 2.2f));
                    float core = Mathf.Exp(-r * r * 20f);
                    float halo = Mathf.Exp(-r * r * 5.2f) * 0.65f;
                    float a = Mathf.Clamp01((core + diamond * 0.72f + halo) * edge);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Cross-section profile for rising obsidian-blood flame tendrils.
        static Texture2D BuildDemonStreamTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "MetalBatDemonTendrilTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs(((y + 0.5f) / h) * 2f - 1f);
                float core = Mathf.Exp(-dy * dy * 9f);
                float halo = Mathf.Exp(-dy * dy * 2.5f) * SmoothRange(0.95f, 0.25f, dy);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float along = SmoothRange(0f, 0.16f, u) * SmoothRange(1f, 0.82f, u);
                    float a = Mathf.Clamp01((core * 0.95f + halo * 0.72f) * along);
                    float lum = Mathf.Lerp(0.55f, 1.0f, core);
                    px[y * w + x] = new Color(lum, lum, lum, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Anamorphic horizontal crimson anime demon-eye glare (pinpoint pupil + razor flare streak, zero box edges).
        static Texture2D BuildDemonEyeFlareTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "MetalBatDemonEyeTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float dy = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float dx = ((x + 0.5f) / w) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float border = SmoothRange(0.96f, 0.55f, Mathf.Abs(dx)) * SmoothRange(0.94f, 0.42f, Mathf.Abs(dy));
                    float pupil = Mathf.Exp(-(dx * dx * 32f + dy * dy * 18f));
                    float horizStreak = Mathf.Exp(-(dx * dx * 2.8f + dy * dy * 55f)) * 0.92f;
                    float vertTick = Mathf.Exp(-(dx * dx * 64f + dy * dy * 5.5f)) * 0.48f;
                    float glow = Mathf.Exp(-r * r * 7.5f) * 0.42f;
                    float a = Mathf.Clamp01((pupil + horizStreak + vertTick + glow) * border);
                    float hot = Mathf.Clamp01(pupil * 1.1f + horizStreak * 0.45f);
                    px[y * w + x] = new Color(1f, Mathf.Lerp(0.32f, 1f, hot), Mathf.Lerp(0.24f, 0.92f, hot), a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static MetalBatDemonAuraRig CreateMetalBatDemonAuraRig(int unitId, Transform heroRoot, MetalBatLoadoutView lv)
        {
            if (!EnsureMetalBatDemonAuraAssets() || heroRoot == null) return null;

            var root = new GameObject($"MetalBatDemonAura {unitId}");
            root.transform.SetParent(heroRoot, false);

            var shaderRenderers = new List<Renderer>(4);

            // 1. Live animated 3D skinned-mesh demon shells on mesh_body AND mesh_bat!
            var bodyHost = new GameObject("DemonBodyShell");
            bodyHost.transform.SetParent(root.transform, false);
            var sourceSmrs = heroRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < sourceSmrs.Length; i++)
            {
                var src = sourceSmrs[i];
                if (src == null || src.sharedMesh == null) continue;
                bool isBody = src.name == "mesh_body" || src.sharedMesh.name == "mesh_body";
                bool isBat = src.name == "mesh_bat" || src.sharedMesh.name == "mesh_bat";
                if (!isBody && !isBat) continue;

                var partGo = new GameObject(isBat ? "Demon_Bat" : "Demon_Body");
                partGo.transform.SetParent(bodyHost.transform, false);
                partGo.transform.localPosition = src.transform.localPosition;
                partGo.transform.localRotation = src.transform.localRotation;
                partGo.transform.localScale = src.transform.localScale;

                var dst = partGo.AddComponent<SkinnedMeshRenderer>();
                dst.sharedMesh = src.sharedMesh;
                dst.bones = src.bones;
                dst.rootBone = src.rootBone;
                dst.localBounds = src.localBounds;
                dst.updateWhenOffscreen = true;
                int subCount = Mathf.Max(1, src.sharedMesh.subMeshCount);
                var mats = new Material[subCount];
                var mat = isBat ? mbDemonBatMat : mbDemonBodyMat;
                for (int m = 0; m < subCount; m++) mats[m] = mat;
                dst.sharedMaterials = mats;
                dst.shadowCastingMode = ShadowCastingMode.Off;
                dst.receiveShadows = false;
                shaderRenderers.Add(dst);
            }

            // 2. Ground dark-blood pressure vortex & pulsing crimson shock-rings.
            var groundGo = new GameObject("DemonGroundPressure");
            groundGo.transform.SetParent(root.transform, false);
            groundGo.AddComponent<MeshFilter>().sharedMesh = mbDemonGroundMesh;
            var groundMr = groundGo.AddComponent<MeshRenderer>();
            groundMr.sharedMaterial = mbDemonGroundMat;
            groundMr.shadowCastingMode = ShadowCastingMode.Off;
            groundMr.receiveShadows = false;
            shaderRenderers.Add(groundMr);

            // 3a. 6 jagged rising obsidian-blood & crimson energy tendrils (100% Local Space).
            var rng = new System.Random(unitId * 4999 + 1337);
            var tendrils = new LineRenderer[MbDemonTendrilCount];
            var baseAngles = new float[MbDemonTendrilCount];
            var radii = new float[MbDemonTendrilCount];
            var offsets = new float[MbDemonTendrilCount];
            var speeds = new float[MbDemonTendrilCount];
            var heights = new float[MbDemonTendrilCount];

            var tendrilGrad = new Gradient();
            tendrilGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.025f, 0.001f, 0.003f), 0f),
                    new GradientColorKey(new Color(0.58f, 0.010f, 0.016f), 0.50f),
                    new GradientColorKey(new Color(1.00f, 0.045f, 0.035f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.86f, 0.32f),
                    new GradientAlphaKey(0.95f, 0.82f),
                    new GradientAlphaKey(0f, 1f),
                });
            var tendrilWidth = new AnimationCurve(
                new Keyframe(0f, 0.03f),
                new Keyframe(0.32f, 0.22f),
                new Keyframe(0.76f, 0.32f),
                new Keyframe(1f, 0.03f));

            for (int s = 0; s < MbDemonTendrilCount; s++)
            {
                baseAngles[s] = (s / (float)MbDemonTendrilCount) * Mathf.PI * 2f;
                radii[s] = 0.42f + (float)rng.NextDouble() * 0.26f;
                offsets[s] = s / (float)MbDemonTendrilCount;
                speeds[s] = 0.78f + (float)rng.NextDouble() * 0.36f;
                heights[s] = 2.35f + (float)rng.NextDouble() * 0.65f;

                var lineGo = new GameObject($"DemonTendril_{s}");
                lineGo.transform.SetParent(root.transform, false);
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = MbDemonTendrilSegments;
                lr.sharedMaterial = mbDemonTendrilMat;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.widthCurve = tendrilWidth;
                lr.colorGradient = tendrilGrad;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                tendrils[s] = lr;
            }

            // 4. Local-space ParticleSystems: obsidian-blood smoke flames, blazing scarlet flames, blood embers, bat sparks.
            var particles = new ParticleSystem[4];
            var baseRates = new float[4];
            particles[0] = CreateDemonDarkFlameParticles(root.transform); baseRates[0] = 50f;
            particles[1] = CreateDemonScarletFlameParticles(root.transform); baseRates[1] = 44f;
            particles[2] = CreateDemonBloodEmberParticles(root.transform); baseRates[2] = 36f;
            particles[3] = CreateDemonBatSparkParticles(root.transform); baseRates[3] = 28f;

            // 5. Twin glowing anime crimson demon eyes (positioned from Head Ref in LateUpdate, parented under root).
            Transform eyeL = null, eyeR = null;
            MeshRenderer eyeLMr = null, eyeRMr = null;
            if (lv.HeadBone != null)
            {
                (eyeL, eyeLMr) = CreateDemonEyeQuad(root.transform, "DemonEyeL");
                (eyeR, eyeRMr) = CreateDemonEyeQuad(root.transform, "DemonEyeR");
            }

            // 6. Subtle grounded crimson point light beneath Metal Bat's rage aura.
            var lightGo = new GameObject("DemonBloodLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.00f, 0.08f, 0.06f);
            light.range = 3.4f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;

            var rig = new MetalBatDemonAuraRig
            {
                Root = root,
                GroundDisc = groundGo.transform,
                ShaderRenderers = shaderRenderers.ToArray(),
                Particles = particles,
                BaseEmitRates = baseRates,
                TendrilLines = tendrils,
                TendrilBaseAngles = baseAngles,
                TendrilRadii = radii,
                TendrilOffsets = offsets,
                TendrilSpeeds = speeds,
                TendrilHeights = heights,
                HeadBone = lv.HeadBone,
                BatBaseBone = lv.BatBaseBone,
                BatTipBone = lv.BatTipBone,
                BatSparkTransform = particles[3].transform,
                EyeLeftTr = eyeL,
                EyeRightTr = eyeR,
                EyeLeftMr = eyeLMr,
                EyeRightMr = eyeRMr,
                DemonLight = light,
            };
            UpdateMetalBatDemonTendrils(rig, 1f, 0f);
            SetDemonRigActive(rig, false);
            return rig;
        }

        static (Transform, MeshRenderer) CreateDemonEyeQuad(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(0.18f, 0.065f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mbDemonEyeQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mbDemonEyeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return (go.transform, mr);
        }

        static ParticleSystem CreateDemonDarkFlameParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "DemonDarkFlames", mbDemonDarkFlameMat,
                lifeMin: 0.44f, lifeMax: 0.78f, speedMin: 2.05f, speedMax: 3.25f,
                sizeMin: 0.42f, sizeMax: 0.80f, emitRate: 50f, maxParticles: 96,
                localPos: new Vector3(0f, 0.24f, 0f), shapeRadius: 0.50f, shapeHeight: 1.15f,
                renderMode: ParticleSystemRenderMode.Stretch, lengthScale: 2.35f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(0.50f, 0.008f, 0.014f), 0.78f,
                new Color(0.14f, 0.003f, 0.008f), 0.74f,
                new Color(0.02f, 0.001f, 0.003f), 0.24f, 0.44f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.56f), new Keyframe(0.28f, 1.10f), new Keyframe(1f, 0.18f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.48f;
            noise.frequency = 2.0f;
            noise.scrollSpeed = 1.45f;
            noise.damping = true;
            noise.octaveCount = 2;
            return ps;
        }

        static ParticleSystem CreateDemonScarletFlameParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "DemonScarletFlames", mbDemonScarletFlameMat,
                lifeMin: 0.36f, lifeMax: 0.66f, speedMin: 2.25f, speedMax: 3.55f,
                sizeMin: 0.32f, sizeMax: 0.66f, emitRate: 44f, maxParticles: 86,
                localPos: new Vector3(0f, 0.22f, 0f), shapeRadius: 0.44f, shapeHeight: 1.10f,
                renderMode: ParticleSystemRenderMode.Stretch, lengthScale: 2.60f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.42f, 0.24f), 0.68f,
                new Color(0.95f, 0.045f, 0.035f), 0.58f,
                new Color(0.32f, 0.004f, 0.008f), 0.16f, 0.38f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.50f), new Keyframe(0.24f, 1.06f), new Keyframe(1f, 0.16f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.54f;
            noise.frequency = 2.3f;
            noise.scrollSpeed = 1.65f;
            return ps;
        }

        static ParticleSystem CreateDemonBloodEmberParticles(Transform parent)
        {
            var ps = ConfigureBasePs(parent, "DemonBloodEmbers", mbDemonSparkMat,
                lifeMin: 0.48f, lifeMax: 0.98f, speedMin: 1.50f, speedMax: 2.95f,
                sizeMin: 0.055f, sizeMax: 0.155f, emitRate: 32f, maxParticles: 70,
                localPos: new Vector3(0f, 0.18f, 0f), shapeRadius: 0.52f, shapeHeight: 1.15f,
                renderMode: ParticleSystemRenderMode.Billboard);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.86f, 0.68f), 1.0f,
                new Color(1.00f, 0.16f, 0.12f), 0.92f,
                new Color(0.60f, 0.02f, 0.04f), 0.20f, 0.50f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.18f, 1.05f), new Keyframe(1f, 0.06f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.72f;
            noise.frequency = 2.2f;
            noise.scrollSpeed = 1.45f;
            return ps;
        }

        static ParticleSystem CreateDemonBatSparkParticles(Transform rigRoot)
        {
            var ps = ConfigureBasePs(rigRoot, "DemonBatSparks", mbDemonSparkMat,
                lifeMin: 0.24f, lifeMax: 0.52f, speedMin: 0.35f, speedMax: 1.05f,
                sizeMin: 0.045f, sizeMax: 0.115f, emitRate: 24f, maxParticles: 40,
                localPos: new Vector3(0f, 1.0f, 0f), shapeRadius: 0.12f, shapeHeight: 0.48f,
                renderMode: ParticleSystemRenderMode.Billboard);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = rigRoot;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.24f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new Color(1.00f, 0.88f, 0.72f), 1.0f,
                new Color(1.00f, 0.14f, 0.10f), 0.88f,
                new Color(0.55f, 0.02f, 0.04f), 0.15f, 0.45f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f), new Keyframe(0.22f, 1.0f), new Keyframe(1f, 0.08f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 3.0f;
            noise.scrollSpeed = 2.0f;
            return ps;
        }

        static Vector3 SampleDemonTendrilPoint(MetalBatDemonAuraRig rig, int s, float life, float phaseAtSample, float overdrive)
        {
            float dir = s % 2 == 0 ? 1f : -1f;
            float ang = rig.TendrilBaseAngles[s]
                + dir * (life * 2.85f + Mathf.Sin(phaseAtSample * 1.9f + s * 1.4f) * 0.42f)
                + phaseAtSample * dir * (0.52f + 0.28f * overdrive);
            float flutter = 0.06f * Mathf.Sin(life * Mathf.PI * 3.6f + s * 2.3f + phaseAtSample * 4.2f)
                + 0.025f * Mathf.Cos(life * Mathf.PI * 6.0f - phaseAtSample * 5.8f);
            float rad = rig.TendrilRadii[s] * Mathf.Lerp(1.10f, 0.36f, Mathf.Pow(life, 1.05f)) + flutter;
            float y = 0.10f + life * rig.TendrilHeights[s] * (1.0f + 0.18f * overdrive);
            return new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
        }

        static void UpdateMetalBatDemonTendrils(MetalBatDemonAuraRig rig, float intensity, float overdrive)
        {
            const float tailSpan = 0.38f;
            float widthScale = Mathf.Lerp(0.70f, 1.18f, intensity) * (1f + 0.20f * overdrive);
            for (int s = 0; s < rig.TendrilLines.Length; s++)
            {
                var lr = rig.TendrilLines[s];
                if (lr == null) continue;
                float speed = rig.TendrilSpeeds[s] * (1f + 0.32f * overdrive);
                float headLife = Mathf.Repeat(rig.TendrilOffsets[s] + rig.Phase * speed, 1f);
                float tailLife = Mathf.Max(0f, headLife - tailSpan);
                float span = headLife - tailLife;
                bool vis = span > 0.02f && headLife < 0.98f;
                lr.enabled = vis;
                if (!vis) continue;

                lr.widthMultiplier = widthScale;
                for (int k = 0; k < MbDemonTendrilSegments; k++)
                {
                    float t = k / (float)(MbDemonTendrilSegments - 1);
                    float sampleLife = Mathf.Lerp(tailLife, headLife, t);
                    float dtBack = (headLife - sampleLife) / Mathf.Max(0.05f, speed);
                    MbTendrilBuf[k] = SampleDemonTendrilPoint(rig, s, sampleLife, rig.Phase - dtBack, overdrive);
                }
                lr.SetPositions(MbTendrilBuf);
            }
        }

        static void SetDemonRigActive(MetalBatDemonAuraRig rig, bool active)
        {
            if (rig == null) return;
            if (rig.Root != null && rig.Root.activeSelf != active)
                rig.Root.SetActive(active);
        }

        void StepMetalBatDemonAura(Entry e, int entryIndex, Unit unit, MetalBatLoadoutView lv)
        {
            if (lv == null) return;
            ResolveMetalBatBones(e, lv);

            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;

            float targetIntensity = 0f, targetOverdrive = 0f;
            bool want = aliveVisible && EvaluateMetalBatDemonAura(unit, out targetIntensity, out targetOverdrive);
            if (!aliveVisible)
            {
                HideMetalBatDemonAuraRig(lv.DemonAuraRig);
                return;
            }

            if (!want)
            {
                if (lv.DemonAuraRig == null || !lv.DemonAuraRig.Visible) return;
                if (!wasWorldPaused && frameDt > 0f)
                {
                    lv.DemonAuraRig.SmoothedIntensity = Mathf.MoveTowards(lv.DemonAuraRig.SmoothedIntensity, 0f, frameDt * 2.6f);
                    lv.DemonAuraRig.SmoothedOverdrive = Mathf.MoveTowards(lv.DemonAuraRig.SmoothedOverdrive, 0f, frameDt * 3.0f);
                }
                if (lv.DemonAuraRig.SmoothedIntensity <= 0.01f)
                {
                    HideMetalBatDemonAuraRig(lv.DemonAuraRig);
                    return;
                }
                targetIntensity = lv.DemonAuraRig.SmoothedIntensity;
                targetOverdrive = lv.DemonAuraRig.SmoothedOverdrive;
            }

            if (lv.DemonAuraRig == null)
                lv.DemonAuraRig = CreateMetalBatDemonAuraRig(unit.Id, e.Transform, lv);
            var rig = lv.DemonAuraRig;
            if (rig == null || rig.Root == null) return;

            if (rig.Root.transform.parent != e.Transform)
            {
                rig.Root.transform.SetParent(e.Transform, false);
                rig.Root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                rig.Root.transform.localScale = Vector3.one;
            }

            if (rig.BatSparkTransform != null && rig.BatBaseBone != null && rig.BatTipBone != null)
                rig.BatSparkTransform.position = Vector3.Lerp(rig.BatBaseBone.position, rig.BatTipBone.position, 0.58f);

            float clock = ResolveUnitClock(entryIndex);
            bool justShown = !rig.Visible;
            if (justShown)
            {
                rig.Visible = true;
                rig.WasPaused = false;
                rig.SmoothedIntensity = Mathf.Max(0.25f, targetIntensity * 0.65f);
                rig.SmoothedOverdrive = targetOverdrive * 0.5f;
                SetDemonRigActive(rig, true);
                for (int p = 0; p < rig.Particles.Length; p++)
                {
                    var ps = rig.Particles[p];
                    if (ps == null) continue;
                    ps.Clear(true);
                    ps.Play(true);
                    ps.Simulate(0.45f, withChildren: true, restart: false, fixedTimeStep: false);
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
                rig.SmoothedIntensity = Mathf.MoveTowards(rig.SmoothedIntensity, targetIntensity, frameDt * 3.2f);
                rig.SmoothedOverdrive = Mathf.MoveTowards(rig.SmoothedOverdrive, targetOverdrive, frameDt * 2.8f);
                rig.Phase += frameDt * clock;
            }

            float inten = rig.SmoothedIntensity;
            float over = rig.SmoothedOverdrive;
            UpdateMetalBatDemonTendrils(rig, inten, over);

            // Scale particle emission & speed with demon rage.
            float emitScale = Mathf.Lerp(0.42f, 1.25f, inten) * (1f + 0.38f * over);
            for (int p = 0; p < rig.Particles.Length; p++)
            {
                var ps = rig.Particles[p];
                if (ps == null) continue;
                var main = ps.main;
                main.simulationSpeed = clock * (0.95f + 0.35f * over);
                var em = ps.emission;
                em.rateOverTime = rig.BaseEmitRates[p] * emitScale;
            }

            // Ground pressure halo scale pulses with rage & overdrive.
            if (rig.GroundDisc != null)
            {
                float gScale = Mathf.Lerp(0.84f, 1.18f, inten) * (1f + 0.14f * over)
                    * (1f + 0.03f * Mathf.Sin(rig.Phase * (5.2f + over * 3.5f)));
                rig.GroundDisc.localScale = new Vector3(gScale, 1f, gScale);
            }

            // Shader uniforms on cloned skinned body/bat shells + ground disc.
            var tr = e.Transform;
            var right = tr.right; right.y = 0f; if (right.sqrMagnitude > 1e-6f) right.Normalize(); else right = Vector3.right;
            var fwd = tr.forward; fwd.y = 0f; if (fwd.sqrMagnitude > 1e-6f) fwd.Normalize(); else fwd = Vector3.forward;

            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetFloat(MbDemonPhaseId, rig.Phase);
            block.SetFloat(MbDemonIntensityId, inten * (1.05f + 0.25f * over));
            block.SetFloat(MbDemonOverdriveId, over);
            block.SetVector(MbDemonHeroOriginId, tr.position);
            block.SetVector(MbDemonHeroRightId, right);
            block.SetVector(MbDemonHeroForwardId, fwd);
            for (int s = 0; s < rig.ShaderRenderers.Length; s++)
                if (rig.ShaderRenderers[s] != null) rig.ShaderRenderers[s].SetPropertyBlock(block);

            // Orient twin anime demon eyes cleanly toward camera right over his eye sockets.
            UpdateMetalBatDemonEyes(rig, inten, over);

            // Subtle grounded crimson point light beneath Metal Bat.
            if (rig.DemonLight != null)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(rig.Phase * (5.5f + over * 4.0f));
                rig.DemonLight.intensity = inten * (1.45f + 1.15f * over) * pulse;
                rig.DemonLight.range = Mathf.Lerp(2.6f, 3.8f, inten);
            }
        }

        void UpdateMetalBatDemonEyes(MetalBatDemonAuraRig rig, float inten, float over)
        {
            if (rig.HeadBone == null || rig.EyeLeftTr == null || rig.EyeRightTr == null) return;
            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 camDir = cam != null ? (cam.transform.position - rig.HeadBone.position).normalized : Vector3.forward;

            // Head Ref's local -Y points forward out of Metal Bat's face; fade cleanly when seen from behind.
            float faceVis = Mathf.Clamp01((Vector3.Dot(-rig.HeadBone.up, camDir) + 0.20f) / 0.48f);
            bool showEyes = faceVis > 0.02f;
            if (rig.EyeLeftTr.gameObject.activeSelf != showEyes) rig.EyeLeftTr.gameObject.SetActive(showEyes);
            if (rig.EyeRightTr.gameObject.activeSelf != showEyes) rig.EyeRightTr.gameObject.SetActive(showEyes);
            if (!showEyes) return;

            float pulse = 0.90f + 0.14f * Mathf.Sin(rig.Phase * (8.5f + over * 5.0f));
            float w = Mathf.Lerp(0.14f, 0.25f, inten) * (1f + 0.28f * over) * pulse;
            float h = Mathf.Lerp(0.050f, 0.088f, inten) * (1f + 0.22f * over) * pulse;
            var scale = new Vector3(w, h, 1f);

            var posL = rig.HeadBone.TransformPoint(MbEyeLocalLeft) + camDir * 0.024f;
            var posR = rig.HeadBone.TransformPoint(MbEyeLocalRight) + camDir * 0.024f;
            rig.EyeLeftTr.SetPositionAndRotation(posL, camRot);
            rig.EyeLeftTr.localScale = scale;
            rig.EyeRightTr.SetPositionAndRotation(posR, camRot);
            rig.EyeRightTr.localScale = scale;

            float glowBoost = Mathf.Lerp(0.65f, 1.35f, inten) * (1f + 0.45f * over) * faceVis;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(MbDemonEyeTintId, new Color(5.2f * glowBoost, 0.055f * glowBoost, 0.040f * glowBoost, Mathf.Clamp01(inten * 1.2f * faceVis)));
            if (rig.EyeLeftMr != null) rig.EyeLeftMr.SetPropertyBlock(block);
            if (rig.EyeRightMr != null) rig.EyeRightMr.SetPropertyBlock(block);
        }

        static void HideMetalBatDemonAuraRig(MetalBatDemonAuraRig rig)
        {
            if (rig == null || !rig.Visible) return;
            rig.Visible = false;
            rig.SmoothedIntensity = 0f;
            rig.SmoothedOverdrive = 0f;
            if (rig.Particles != null)
            {
                for (int p = 0; p < rig.Particles.Length; p++)
                    if (rig.Particles[p] != null)
                        rig.Particles[p].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (rig.DemonLight != null) rig.DemonLight.intensity = 0f;
            SetDemonRigActive(rig, false);
        }

        static void CleanupMetalBatDemonAuraRig(ref MetalBatDemonAuraRig rig)
        {
            if (rig == null) return;
            if (rig.Root != null) Destroy(rig.Root);
            rig = null;
        }

        static void DisposeSharedMetalBatDemonAuraAssets()
        {
            DestroyRuntimeObj(ref mbDemonGroundMesh);
            DestroyRuntimeObj(ref mbDemonEyeQuadMesh);
            DestroyRuntimeObj(ref mbDemonBodyMat);
            DestroyRuntimeObj(ref mbDemonBatMat);
            DestroyRuntimeObj(ref mbDemonGroundMat);
            DestroyRuntimeObj(ref mbDemonDarkFlameMat);
            DestroyRuntimeObj(ref mbDemonScarletFlameMat);
            DestroyRuntimeObj(ref mbDemonSparkMat);
            DestroyRuntimeObj(ref mbDemonTendrilMat);
            DestroyRuntimeObj(ref mbDemonEyeMat);
            DestroyRuntimeObj(ref mbDemonFlameTex);
            DestroyRuntimeObj(ref mbDemonSparkTex);
            DestroyRuntimeObj(ref mbDemonTendrilTex);
            DestroyRuntimeObj(ref mbDemonEyeTex);
        }
    }
}
