using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Cinematic presentation and 3D skinned-arm stretching controller for Hassan R — Zabaniya: Delusional Heartbeat:
    /// - Real 3D skinned Shaytan right-arm bone stretching (<c>arm_r</c>.. <c>sforearm_r_d_ex_wj</c>.. <c>wrist_r</c>)
    ///   from Hassan's live shoulder straight to the flying projectile tip (and smooth retraction carrying the stolen heart).
    /// - Animated sweeping linen bandage-rip ribbons, fluttering torn cloth shreds, grounded obsidian-crimson stance rings,
    ///   and live inward-converging Shaytan energy charge during the 0.50 s cast windup.
    /// - Textured ground-draped steerable aim corridor (<c>Fbt/HassanZabaniyaLane</c>) conformed to <see cref="WorldScale.GroundY"/>.
    /// - Live tracking 1.50 s cardiac implosion escalation on both Hassan's clenching hand and the moving victim's chest,
    ///   culminating in dual-layered painted <see cref="SkillFxLayer"/> cardiac rupture shockwaves.
    /// Zero runtime GC allocations; disposes all <see cref="HideFlags.HideAndDontSave"/> GPU assets on domain reload
    /// and <see cref="UnitViews.OnDestroy"/>.
    /// </summary>
    internal static class HassanZabaniyaFx
    {
        const string SpriteAtlas = "Valencina/valencina_sprites";
        const string SlashTex = "LeiHeng/Fx_T_Shape_Slash_01_hw";
        const string SlashHeavyTex = "LeiHeng/Fx_T_Shape_Slash_16";
        const string WindTex = "LeiHeng/Fx_T_Shape_Ground_Wind_01";
        const string SmokeTex = "LeiHeng/FX_Tex_Smoke3";
        const string NoiseSoftTex = "Valencina/fx_t_noise_08";
        const string NoiseVeinTex = "Valencina/fx_t_noise_21_hw";
        const string NoiseSwirlTex = "LeiHeng/fx_t_noise_18";
        const string FogTex = "Angra/angra_fog";

        const string LaneShaderResource = "Vfx/Hassan/HassanZabaniyaLane";
        const string LaneShaderName = "Fbt/HassanZabaniyaLane";

        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdVeinTex = Shader.PropertyToID("_VeinTex");
        static readonly int IdSwirlTex = Shader.PropertyToID("_SwirlTex");
        static readonly int IdCharge = Shader.PropertyToID("_Charge");
        static readonly int IdClock = Shader.PropertyToID("_Clock");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");

        // Unified Zabaniya / Shaytan palette: midnight obsidian-ink backing (crisp on bright sunlit tile) +
        // rich arterial crimson + blazing scarlet peaks (calibrated HDR for night URP Bloom + ACES) + pale linen bandages.
        static readonly Color EmberLip    = SkillFxLayer.Ramp.Hdr(0xFFF3EA, 2.85f);
        static readonly Color ScarHot     = SkillFxLayer.Ramp.Hdr(0xFF3A24, 2.45f);
        static readonly Color ScarBright  = SkillFxLayer.Ramp.Hdr(0xE01026, 1.98f);
        static readonly Color CrimsonMid  = SkillFxLayer.Ramp.Hdr(0x8E0618, 1.35f);
        static readonly Color BloodDark   = SkillFxLayer.Ramp.Hdr(0x32030C, 0.90f);
        static readonly Color AbyssInk    = SkillFxLayer.Ramp.Hdr(0x0A0208, 0.72f);

        static readonly Color BandageLit   = SkillFxLayer.Ramp.Hdr(0xF2ECE0, 1.50f);
        static readonly Color BandageMid   = SkillFxLayer.Ramp.Hdr(0xB4A99A, 1.08f);
        static readonly Color BandageShade = SkillFxLayer.Ramp.Hdr(0x554D47, 0.88f);

        static readonly SkillFxLayer.Ramp ArterialCrimsonRamp = new SkillFxLayer.Ramp(
            ScarHot, ScarBright, CrimsonMid, BloodDark, AbyssInk);
        static readonly SkillFxLayer.Ramp DarkInkBackRamp = new SkillFxLayer.Ramp(
            CrimsonMid, BloodDark, AbyssInk, AbyssInk, AbyssInk);
        static readonly SkillFxLayer.Ramp BandageRamp = new SkillFxLayer.Ramp(
            BandageLit, BandageMid, BandageShade, BloodDark, AbyssInk);

        static readonly AnimationCurve BurstAge    = FxLine(0f, 0.02f, 0.14f, 0.40f, 0.46f, 0.94f);
        static readonly AnimationCurve BurstErode  = FxLine(0f, 0.02f, 0.18f, 0.22f, 0.46f, 0.98f);
        static readonly AnimationCurve BurstAlpha  = FxLine(0f, 0.0f, 0.025f, 0.96f, 0.22f, 0.72f, 0.46f, 0f);

        static readonly AnimationCurve RingAge     = FxLine(0f, 0.02f, 0.12f, 0.36f, 0.34f, 0.94f);
        static readonly AnimationCurve RingErode   = FxLine(0f, 0.02f, 0.14f, 0.22f, 0.34f, 0.98f);
        static readonly AnimationCurve RingAlpha   = FxLine(0f, 0.0f, 0.02f, 0.96f, 0.18f, 0.68f, 0.34f, 0f);

        static readonly AnimationCurve SnapAge     = FxLine(0f, 0.02f, 0.10f, 0.38f, 0.26f, 0.94f);
        static readonly AnimationCurve SnapErode   = FxLine(0f, 0.03f, 0.12f, 0.24f, 0.26f, 0.98f);
        static readonly AnimationCurve SnapAlpha   = FxLine(0f, 0.0f, 0.02f, 0.96f, 0.14f, 0.70f, 0.26f, 0f);

        static readonly AnimationCurve BandageAge   = FxLine(0f, 0.03f, 0.14f, 0.36f, 0.36f, 0.90f);
        static readonly AnimationCurve BandageErode = FxLine(0f, 0.02f, 0.16f, 0.18f, 0.36f, 0.98f);
        static readonly AnimationCurve BandageAlpha = FxLine(0f, 0.0f, 0.025f, 0.96f, 0.20f, 0.72f, 0.36f, 0f);

        static bool reloadHooked;
        static Material laneMeshMat;
        static Material armMiasmaMat;
        static Material victimRingMat;
        static Material victimAddRingMat;
        static MaterialPropertyBlock laneMpb;

        // Shared procedural authored-texture ribbon meshes for SkillFxLayer (0 GC per cast)
        static Mesh groundPulseRingMesh;
        static Mesh bandageWhipMeshA;
        static Mesh bandageWhipMeshB;
        static Mesh shockRingOuterMesh;
        static Mesh shockRingInnerMesh;
        static Mesh crushContractMesh;
        static Mesh miasmaStreamMesh;

        static AnimationCurve FxLine(params float[] pairs)
        {
            var keys = new Keyframe[pairs.Length / 2];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Keyframe(pairs[i * 2], pairs[i * 2 + 1]);
            return new AnimationCurve(keys);
        }

        public static void PrewarmAssets(GameObject hassanS01Prefab)
        {
            EnsureAssets(hassanS01Prefab);
            SkillFxLayer.PrewarmMaterials(SpriteAtlas);
            SkillFxLayer.Texture(SlashTex);
            SkillFxLayer.Texture(SlashHeavyTex);
            SkillFxLayer.Texture(WindTex);
            SkillFxLayer.Texture(SmokeTex);
            SkillFxLayer.Texture(NoiseSoftTex);
            SkillFxLayer.Texture(NoiseVeinTex);
            SkillFxLayer.Texture(NoiseSwirlTex);
            SkillFxLayer.Texture(FogTex);
        }

        public static void EnsureAssets(GameObject hassanS01Prefab = null)
        {
            HookReload();

            if (laneMeshMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(LaneShaderResource, LaneShaderName, "Universal Render Pipeline/Particles/Unlit");
                if (sh != null)
                {
                    laneMeshMat = new Material(sh) { name = "HassanZabaniyaLaneMat", hideFlags = HideFlags.HideAndDontSave };
                    var vein = SkillFxLayer.Texture(NoiseVeinTex);
                    var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
                    if (laneMeshMat.HasProperty(IdVeinTex) && vein != null) laneMeshMat.SetTexture(IdVeinTex, vein);
                    if (laneMeshMat.HasProperty(IdSwirlTex) && swirl != null) laneMeshMat.SetTexture(IdSwirlTex, swirl);
                    VfxPlayer.EnqueueMaterialWarmup(laneMeshMat);
                }
            }

            if (armMiasmaMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
                if (sh != null)
                {
                    armMiasmaMat = CreateTransparentMat(sh, "HassanZabaniyaArmMiasmaMat", additive: true, queue: 3050);
                    victimRingMat = CreateTransparentMat(sh, "HassanZabaniyaVictimRingMat", additive: false, queue: 3108);
                    victimAddRingMat = CreateTransparentMat(sh, "HassanZabaniyaVictimAddRingMat", additive: true, queue: 3114);
                    VfxPlayer.EnqueueMaterialWarmup(armMiasmaMat);
                    VfxPlayer.EnqueueMaterialWarmup(victimRingMat);
                    VfxPlayer.EnqueueMaterialWarmup(victimAddRingMat);
                }
            }

            EnsureSkillMeshes();
        }

        static Material CreateTransparentMat(Shader sh, string name, bool additive, int queue)
        {
            var mat = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty(IdBaseColor)) mat.SetColor(IdBaseColor, Color.white);
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.renderQueue = queue;
            return mat;
        }

        static void EnsureSkillMeshes()
        {
            if (groundPulseRingMesh == null)
                groundPulseRingMesh = BuildRingBandMesh("HassanZabaniyaGroundPulse", 36, innerR: 0.72f, outerR: 1.72f, liftOuter: 0.08f);
            if (bandageWhipMeshA == null)
                bandageWhipMeshA = BuildHelixBandMesh("HassanBandageWhipA", 28, r0: 0.22f, r1: 1.15f, startDeg: -35f, sweepDeg: 340f, y0: -0.20f, y1: 0.82f, width: 0.22f);
            if (bandageWhipMeshB == null)
                bandageWhipMeshB = BuildHelixBandMesh("HassanBandageWhipB", 28, r0: 0.26f, r1: 1.28f, startDeg: 145f, sweepDeg: -325f, y0: -0.28f, y1: 0.70f, width: 0.20f);
            if (shockRingOuterMesh == null)
                shockRingOuterMesh = BuildRingBandMesh("HassanZabaniyaRingOuter", 36, innerR: 0.78f, outerR: 1.85f, liftOuter: 0.12f);
            if (shockRingInnerMesh == null)
                shockRingInnerMesh = BuildRingBandMesh("HassanZabaniyaRingInner", 32, innerR: 0.56f, outerR: 1.26f, liftOuter: 0.22f);
            if (crushContractMesh == null)
                crushContractMesh = BuildRingBandMesh("HassanZabaniyaCrushContract", 34, innerR: 0.92f, outerR: 1.62f, liftOuter: 0.18f);
            if (miasmaStreamMesh == null)
                miasmaStreamMesh = BuildStreamBandMesh("HassanZabaniyaMiasmaStream", 18, length: 2.75f, width: 0.54f);
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload -= DisposeSharedAssets;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref laneMeshMat);
            ViewRuntimeUtils.DestroySafe(ref armMiasmaMat);
            ViewRuntimeUtils.DestroySafe(ref victimRingMat);
            ViewRuntimeUtils.DestroySafe(ref victimAddRingMat);
            ViewRuntimeUtils.DestroySafe(ref groundPulseRingMesh);
            ViewRuntimeUtils.DestroySafe(ref bandageWhipMeshA);
            ViewRuntimeUtils.DestroySafe(ref bandageWhipMeshB);
            ViewRuntimeUtils.DestroySafe(ref shockRingOuterMesh);
            ViewRuntimeUtils.DestroySafe(ref shockRingInnerMesh);
            ViewRuntimeUtils.DestroySafe(ref crushContractMesh);
            ViewRuntimeUtils.DestroySafe(ref miasmaStreamMesh);
            laneMpb = null;
        }

        // ── Procedural Authored-Texture VFX Meshes (SkillFxLayer.AddBand UV + UV1 compliant!) ──

        static Mesh BuildHelixBandMesh(string name, int n, float r0, float r1, float startDeg, float sweepDeg, float y0, float y1, float width)
        {
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * ((r0 + r1) * 0.5f);

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float rad = (startDeg + sweepDeg * f) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(r0, r1, f);
                float y = Mathf.Lerp(y0, y1, f);
                float taper = Mathf.Sin(f * Mathf.PI);
                float hw = width * 0.5f * Mathf.Lerp(0.22f, 1.0f, Mathf.Sqrt(Mathf.Max(0f, taper)));
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 c = radial * r + Vector3.up * y;
                Vector3 span = (radial * 0.62f + Vector3.up * 0.78f) * hw;
                inner[i] = c - span;
                outer[i] = c + span;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildRingBandMesh(string name, int n, float innerR, float outerR, float liftOuter)
        {
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.PI * 2f * ((innerR + outerR) * 0.5f);

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                inner[i] = d * innerR;
                outer[i] = d * outerR + Vector3.up * liftOuter;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildStreamBandMesh(string name, int n, float length, float width)
        {
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float z = -f * length;
                float lead = Mathf.Clamp01(f / 0.16f);
                float tail = Mathf.Clamp01((1f - f) / 0.84f);
                float hw = width * 0.5f * Mathf.Sqrt(lead) * tail;
                inner[i] = new Vector3(-hw, 0f, z);
                outer[i] = new Vector3(+hw, 0f, z);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        // ── One-Shot & Live SkillFxLayer Effects ─────────────────────────────

        static void ConfigureRibbon(
            SkillFxLayer.Elem r,
            Vector3 pos,
            Quaternion rot,
            float pathLen,
            float trailLen,
            float headSpeed,
            bool headStops,
            float growTo,
            Texture2D shape,
            Texture2D noise,
            SkillFxLayer.Ramp colors,
            Color hotTint,
            AnimationCurve age,
            AnimationCurve erode,
            AnimationCurve alpha,
            float intensity,
            float cover,
            float seed)
        {
            r.Position = pos;
            r.Rotation = rot;
            r.PathLength = pathLen;
            r.TrailLength = trailLen;
            r.HeadSpeed = headSpeed;
            r.HeadStops = headStops;
            r.GrowTo = growTo;
            r.Shape = shape;
            r.ShapeRect = new Vector4(0.03f, 0.97f, 0.08f, 0.92f);
            r.Noise = noise;
            r.NoiseScale = new Vector4(0.85f, 1.95f, 0f, 0f);
            r.Colors = colors;
            r.HotTint = hotTint;
            r.AgeCurve = age;
            r.ErodeCurve = erode;
            r.AlphaCurve = alpha;
            r.Intensity = intensity;
            r.Cover = cover;
            r.Seed = seed;
        }

        /// <summary>
        /// Emits the dynamic Zabaniya cast-start unseal burst: grounded obsidian-crimson stance shockwave,
        /// fast-whipping linen bandage tear ribbons (animated head motion, never static hanging arcs),
        /// fluttering torn cloth shreds, crimson arm flash, and arterial sparks.
        /// </summary>
        public static void EmitUnwrapBandageBurst(SkillFxLayer layer, Vector3 casterPos, Vector3 armPos, Quaternion casterRot)
        {
            if (layer == null) return;
            EnsureSkillMeshes();
            var wind = SkillFxLayer.Texture(WindTex);
            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
            var soft = SkillFxLayer.Texture(NoiseSoftTex);
            var fog = SkillFxLayer.Texture(FogTex);
            float seed = UnityEngine.Random.value * 9f;

            // 1. Grounded obsidian-ink + arterial crimson stance pulse planted right at Hassan's feet
            Vector3 groundPos = new Vector3(casterPos.x, WorldScale.GroundY(casterPos.x, casterPos.z) + 0.07f, casterPos.z);
            ConfigureRibbon(
                layer.Ribbon(groundPulseRingMesh, SkillFxLayer.Anchor.World, 0.34f),
                groundPos, casterRot, pathLen: 7.7f, trailLen: 7.7f, headSpeed: 230f, headStops: true, growTo: 0.44f,
                wind, fog, DarkInkBackRamp, CrimsonMid,
                RingAge, RingErode, RingAlpha, intensity: 1.52f, cover: 0.94f, seed: seed);

            ConfigureRibbon(
                layer.Ribbon(groundPulseRingMesh, SkillFxLayer.Anchor.World, 0.32f),
                groundPos + Vector3.up * 0.04f, casterRot * Quaternion.Euler(0f, 52f, 0f),
                pathLen: 7.7f, trailLen: 6.4f, headSpeed: 210f, headStops: true, growTo: 0.52f,
                heavySlash, swirl, ArterialCrimsonRamp, EmberLip,
                RingAge, RingErode, RingAlpha, intensity: 1.98f, cover: 0.60f, seed: seed + 1.1f);

            // 2. Fast-whipping linen bandage strips tearing up and away from Hassan's unsealed right arm
            ConfigureRibbon(
                layer.Ribbon(bandageWhipMeshA, SkillFxLayer.Anchor.World, 0.36f),
                armPos, casterRot, pathLen: 4.1f, trailLen: 1.95f, headSpeed: 16.5f, headStops: false, growTo: 0.24f,
                wind, soft, BandageRamp, BandageLit,
                BandageAge, BandageErode, BandageAlpha, intensity: 1.52f, cover: 0.90f, seed: seed + 2.0f);

            ConfigureRibbon(
                layer.Ribbon(bandageWhipMeshB, SkillFxLayer.Anchor.World, 0.34f),
                armPos, casterRot * Quaternion.Euler(0f, 44f, 0f), pathLen: 4.4f, trailLen: 2.05f, headSpeed: 17.5f, headStops: false, growTo: 0.28f,
                wind, soft, BandageRamp, BandageLit,
                BandageAge, BandageErode, BandageAlpha, intensity: 1.44f, cover: 0.86f, seed: seed + 3.2f);

            // 3. Fluttering torn linen bandage shreds scattering spirally in the wind
            for (int i = 0; i < 14; i++)
            {
                float ang = (i / 14f) * Mathf.PI * 2f + seed;
                float spd = Mathf.Lerp(2.0f, 4.6f, (i * 5 % 14) / 13f);
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 vel = radial * spd + Vector3.up * Mathf.Lerp(0.85f, 2.55f, (i % 4) / 3f);
                SkillFxTile tile = (SkillFxTile)((int)SkillFxTile.Flake0 + (i & 3));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = tile,
                    Position = armPos + radial * 0.22f + Vector3.up * Mathf.Lerp(-0.14f, 0.24f, (i % 3) * 0.5f),
                    Velocity = vel,
                    SizeFrom = new Vector2(0.11f, 0.25f) * Mathf.Lerp(0.80f, 1.28f, (i % 3) * 0.5f),
                    SizeTo = new Vector2(0.05f, 0.10f),
                    Life = Mathf.Lerp(0.28f, 0.45f, (i % 5) / 4f),
                    Drag = 3.2f,
                    Gravity = 1.5f,
                    Roll = ang * Mathf.Rad2Deg,
                    Spin = (i & 1) == 0 ? 330f : -350f,
                    From = BandageLit,
                    To = BandageShade,
                    Cover = 0.85f,
                });
            }

            // 4. Ground dark-ink shadow mist puff (replaces striped blackblink.mdx cleanly!)
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f + seed * 0.7f;
                Vector3 rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = groundPos + rad * 0.42f + Vector3.up * 0.22f,
                    Velocity = rad * 2.4f + Vector3.up * 1.1f,
                    SizeFrom = Vector2.one * 0.58f,
                    SizeTo = Vector2.one * 1.25f,
                    Life = 0.34f,
                    Drag = 3.4f,
                    Roll = ang * Mathf.Rad2Deg,
                    Spin = (i & 1) == 0 ? 120f : -120f,
                    From = AbyssInk,
                    To = BloodDark,
                    Cover = 0.78f,
                });
            }

            // 5. Arm unseal scarlet flash + twin star flare + burst sparks
            layer.Flash(armPos, new Color(0.95f, 0.14f, 0.20f, 1f), intensity: 3.1f, range: 4.8f, seconds: 0.24f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = armPos,
                SizeFrom = Vector2.one * 1.10f,
                SizeTo = Vector2.one * 0.20f,
                Life = 0.24f,
                Roll = 22f,
                From = ScarBright,
                To = CrimsonMid,
                Cover = 0.50f,
            });
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = armPos,
                SizeFrom = Vector2.one * 0.68f,
                SizeTo = Vector2.one * 0.12f,
                Life = 0.18f,
                Roll = 67f,
                From = EmberLip,
                To = ScarHot,
                Cover = 0.36f,
            });
            EmitScarletSparks(layer, armPos, count: 12, speedMin: 2.2f, speedMax: 5.5f, scale: 0.98f);
        }

        /// <summary>
        /// Drives continuous live R1 windup energy convergence into Hassan's raised Shaytan arm
        /// (inward-sucking arterial wisps, dark miasma curl, trailing torn linen flakes, and a priming focal flare).
        /// Stops immediately when cast finishes or is interrupted; 0 runtime GC allocations.
        /// </summary>
        public static void StepWindupCharge(
            SkillFxLayer layer,
            Vector3 casterPos,
            Vector3 armPos,
            Vector3 aimDir,
            float castFrac01,
            float dt,
            ref float emitTimer,
            ref int pulseIndex)
        {
            if (layer == null) return;
            float frac = Mathf.Clamp01(castFrac01);
            Vector3 fwd = aimDir.sqrMagnitude > 1e-4f ? aimDir.normalized : Vector3.forward;

            // Live twin-layer priming scarlet glint pinned directly to Hassan's raised cursed hand
            float primeScale = Mathf.Lerp(0.36f, 0.98f, frac);
            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = armPos,
                SizeFrom = Vector2.one * primeScale,
                SizeTo = Vector2.one * primeScale,
                Roll = frac * 110f,
                From = Color.Lerp(CrimsonMid, ScarHot, frac),
                To = ScarHot,
                Cover = 0.44f,
            });
            if (frac > 0.35f)
            {
                float coreScale = Mathf.Lerp(0.18f, 0.60f, (frac - 0.35f) / 0.65f);
                layer.EmitOnce(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = armPos,
                    SizeFrom = Vector2.one * coreScale,
                    SizeTo = Vector2.one * coreScale,
                    Roll = -frac * 150f + 45f,
                    From = EmberLip,
                    To = ScarHot,
                    Cover = 0.32f,
                });
            }

            if (dt <= 0f) return;
            emitTimer -= dt;
            if (emitTimer > 0f) return;

            emitTimer = Mathf.Lerp(0.040f, 0.022f, frac);
            int p = pulseIndex++;

            // 1. Inward-converging arterial needles rushing into the raised cursed arm
            int streakCount = frac > 0.55f ? 3 : 2;
            for (int i = 0; i < streakCount; i++)
            {
                float ang = (p * 1.618f + i * 2.094f) * 2.3f;
                float elev = Mathf.Lerp(-0.35f, 0.65f, ((p + i) % 4) / 3f);
                Vector3 dirOut = new Vector3(Mathf.Cos(ang), elev, Mathf.Sin(ang)).normalized;
                float dist = Mathf.Lerp(1.42f, 0.90f, frac);
                float life = Mathf.Lerp(0.18f, 0.12f, frac);
                Vector3 spawnPos = armPos + dirOut * dist;
                Vector3 velIn = -dirOut * (dist / life);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = spawnPos,
                    Velocity = velIn,
                    SizeFrom = new Vector2(0.048f, 0.36f),
                    SizeTo = new Vector2(0.016f, 0.08f),
                    Life = life,
                    Drag = 0.4f,
                    Stretch = true,
                    From = ((p + i) & 1) == 0 ? ScarHot : ScarBright,
                    To = EmberLip,
                    Cover = 0.58f,
                });
            }

            // 1b. Rising cursed crimson ember drifting from Hassan's stance up toward his raised Shaytan arm
            if ((p % 2) == 0)
            {
                float eAng = p * 2.4f;
                Vector3 footOff = new Vector3(Mathf.Cos(eAng) * 0.72f, 0.14f, Mathf.Sin(eAng) * 0.72f);
                Vector3 startFoot = casterPos + footOff;
                Vector3 toArm = (armPos - startFoot).normalized;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = startFoot,
                    Velocity = toArm * 5.2f + Vector3.up * 0.8f,
                    SizeFrom = new Vector2(0.045f, 0.28f),
                    SizeTo = new Vector2(0.015f, 0.06f),
                    Life = 0.24f,
                    Drag = 1.2f,
                    Stretch = true,
                    From = ScarBright,
                    To = EmberLip,
                    Cover = 0.52f,
                });
            }

            // 2. Dark obsidian-crimson miasma curl rising from the unsealed arm (high daytime tile readability)
            if ((p & 1) == 0)
            {
                float sAng = p * 2.15f;
                Vector3 off = new Vector3(Mathf.Cos(sAng) * 0.24f, -0.14f, Mathf.Sin(sAng) * 0.24f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = armPos + off,
                    Velocity = -fwd * 0.85f + Vector3.up * 1.35f - off * 0.8f,
                    SizeFrom = Vector2.one * 0.36f,
                    SizeTo = Vector2.one * 0.72f,
                    Life = 0.26f,
                    Drag = 2.6f,
                    Roll = sAng * Mathf.Rad2Deg,
                    Spin = (p & 2) == 0 ? 110f : -110f,
                    From = AbyssInk,
                    To = BloodDark,
                    Cover = 0.84f,
                });
            }

            // 3. Stray torn linen bandage flake blowing backward off the unwrapping arm
            if (frac < 0.72f && (p % 2) == 0)
            {
                Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
                float sSign = (p & 2) == 0 ? 1f : -1f;
                SkillFxTile tile = (SkillFxTile)((int)SkillFxTile.Flake0 + (p & 3));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = tile,
                    Position = armPos + side * (sSign * 0.18f),
                    Velocity = -fwd * 2.4f + side * (sSign * 1.45f) + Vector3.up * 1.15f,
                    SizeFrom = new Vector2(0.09f, 0.20f),
                    SizeTo = new Vector2(0.04f, 0.08f),
                    Life = 0.30f,
                    Drag = 2.8f,
                    Gravity = 1.4f,
                    Roll = p * 57f,
                    Spin = sSign * 310f,
                    From = BandageLit,
                    To = BandageShade,
                    Cover = 0.84f,
                });
            }
        }

        /// <summary>Emits a rushing crimson-black miasma, sonic shoulder snap ring, &amp; spark wake at arm launch.</summary>
        public static void EmitArmLaunchBurst(SkillFxLayer layer, Vector3 shoulderPos, Vector3 dir)
        {
            if (layer == null) return;
            EnsureSkillMeshes();
            Vector3 fwd = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            var slash = SkillFxLayer.Texture(SlashTex);
            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
            var soft = SkillFxLayer.Texture(NoiseSoftTex);
            float seed = UnityEngine.Random.value * 9f;

            // Sonic launch pressure ring snapping open around the stretching arm exit vector
            ConfigureRibbon(
                layer.Ribbon(shockRingInnerMesh, SkillFxLayer.Anchor.World, 0.24f),
                shoulderPos + fwd * 0.42f, rot * Quaternion.Euler(90f, 0f, 0f),
                pathLen: 5.7f, trailLen: 5.7f, headSpeed: 96f, headStops: true, growTo: 0.45f,
                heavySlash, swirl, ArterialCrimsonRamp, EmberLip,
                SnapAge, SnapErode, SnapAlpha, intensity: 1.92f, cover: 0.58f, seed: seed + 0.6f);

            ConfigureRibbon(
                layer.Ribbon(miasmaStreamMesh, SkillFxLayer.Anchor.World, 0.30f),
                shoulderPos + fwd * 1.35f, rot, pathLen: 2.75f, trailLen: 2.25f, headSpeed: 28f, headStops: true, growTo: 0.26f,
                slash, soft, DarkInkBackRamp, CrimsonMid,
                RingAge, RingErode, RingAlpha, intensity: 1.48f, cover: 0.90f, seed: seed);

            ConfigureRibbon(
                layer.Ribbon(miasmaStreamMesh, SkillFxLayer.Anchor.World, 0.26f),
                shoulderPos + fwd * 1.45f, rot * Quaternion.Euler(0f, 0f, 45f), pathLen: 2.75f, trailLen: 2.05f, headSpeed: 32f, headStops: true, growTo: 0.32f,
                slash, swirl, ArterialCrimsonRamp, EmberLip,
                SnapAge, SnapErode, SnapAlpha, intensity: 1.92f, cover: 0.58f, seed: seed + 1.5f);

            layer.Flash(shoulderPos + fwd * 0.45f, new Color(1.0f, 0.16f, 0.18f, 1f), intensity: 3.4f, range: 5.0f, seconds: 0.18f);
            EmitScarletSparks(layer, shoulderPos + fwd * 0.35f, count: 12, speedMin: 3.2f, speedMax: 7.4f, scale: 0.95f);
        }

        /// <summary>Emits the ominous crimson heart-mold capture flash at the victim's chest when the arm touches.</summary>
        public static void EmitHeartMoldedFlash(SkillFxLayer layer, Vector3 chestPos)
        {
            if (layer == null) return;
            EnsureSkillMeshes();
            var slash = SkillFxLayer.Texture(SlashTex);
            var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
            float seed = UnityEngine.Random.value * 9f;

            ConfigureRibbon(
                layer.Ribbon(shockRingInnerMesh, SkillFxLayer.Anchor.World, 0.30f),
                chestPos, Quaternion.Euler(18f, 0f, -12f), pathLen: 5.7f, trailLen: 4.8f, headSpeed: 42f, headStops: true, growTo: 0.32f,
                slash, swirl, DarkInkBackRamp, CrimsonMid,
                RingAge, RingErode, RingAlpha, intensity: 1.48f, cover: 0.92f, seed: seed);

            ConfigureRibbon(
                layer.Ribbon(shockRingInnerMesh, SkillFxLayer.Anchor.World, 0.26f),
                chestPos, Quaternion.Euler(-22f, 45f, 14f), pathLen: 5.7f, trailLen: 4.2f, headSpeed: 46f, headStops: true, growTo: 0.28f,
                slash, swirl, ArterialCrimsonRamp, EmberLip,
                SnapAge, SnapErode, SnapAlpha, intensity: 1.92f, cover: 0.56f, seed: seed + 1.9f);

            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = chestPos,
                SizeFrom = Vector2.one * 0.96f,
                SizeTo = Vector2.one * 0.18f,
                Life = 0.22f,
                Roll = 22f,
                From = EmberLip,
                To = CrimsonMid,
                Cover = 0.50f,
            });
            EmitScarletSparks(layer, chestPos, count: 12, speedMin: 2.2f, speedMax: 5.2f, scale: 1.0f);
        }

        /// <summary>Emits a clean shadow-crimson dissipation puff when a molded Zabaniya link breaks or is cancelled.</summary>
        public static void EmitLinkBrokenDissipate(SkillFxLayer layer, Vector3 pos)
        {
            if (layer == null) return;
            for (int i = 0; i < 5; i++)
            {
                float ang = (i / 5f) * Mathf.PI * 2f;
                Vector3 v = new Vector3(Mathf.Cos(ang), 0.35f, Mathf.Sin(ang)).normalized * 1.9f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = pos + v * 0.12f,
                    Velocity = v,
                    SizeFrom = Vector2.one * 0.42f,
                    SizeTo = Vector2.one * 0.88f,
                    Life = 0.28f,
                    Drag = 3.2f,
                    Roll = ang * Mathf.Rad2Deg,
                    Spin = (i & 1) == 0 ? 110f : -110f,
                    From = AbyssInk,
                    To = BloodDark,
                    Cover = 0.76f,
                });
            }
            EmitScarletSparks(layer, pos, count: 6, speedMin: 1.4f, speedMax: 3.4f, scale: 0.72f);
        }

        /// <summary>Emits a compact blazing glint + sparks on Hassan's hand when the 1.0 s arming finishes.</summary>
        public static void EmitHeartArmedFlare(SkillFxLayer layer, Vector3 palmPos)
        {
            if (layer == null) return;

            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = palmPos,
                SizeFrom = Vector2.one * 0.74f,
                SizeTo = Vector2.one * 0.14f,
                Life = 0.20f,
                Roll = 45f,
                From = EmberLip,
                To = ScarBright,
                Cover = 0.46f,
            });
            EmitScarletSparks(layer, palmPos, count: 7, speedMin: 1.5f, speedMax: 3.6f, scale: 0.75f);
        }

        /// <summary>
        /// Emits a sharp inward-contracting cardiac-lock initiation snap at the start of the R2 heart-crush cast
        /// (short 0.32 s dynamic snap — live tracking across the full 1.50 s windup is driven by <see cref="StepCrushBuildup"/>).
        /// </summary>
        public static void EmitCrushCastSnap(SkillFxLayer layer, Vector3 pos, bool isVictimCenter)
        {
            if (layer == null) return;
            EnsureSkillMeshes();
            EmitContractingCardiacPulse(layer, pos, isVictimCenter, intensityBoost: 1.0f);

            float scale = isVictimCenter ? 1.18f : 0.72f;
            layer.Flash(pos, new Color(0.95f, 0.10f, 0.16f, 1f), intensity: isVictimCenter ? 3.2f : 2.1f, range: isVictimCenter ? 5.2f : 3.6f, seconds: 0.22f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = pos,
                SizeFrom = Vector2.one * (1.30f * scale),
                SizeTo = Vector2.one * (0.24f * scale),
                Life = 0.24f,
                Roll = isVictimCenter ? -18f : 22f,
                From = ScarBright,
                To = CrimsonMid,
                Cover = 0.54f,
            });
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = pos,
                SizeFrom = Vector2.one * (0.82f * scale),
                SizeTo = Vector2.one * (0.14f * scale),
                Life = 0.20f,
                Roll = isVictimCenter ? 27f : 67f,
                From = EmberLip,
                To = ScarHot,
                Cover = 0.38f,
            });
            EmitInwardSuctionSparks(layer, pos, count: isVictimCenter ? 12 : 7, radiusMin: 1.15f * scale, radiusMax: 1.95f * scale, life: 0.26f, scale: scale);
        }

        /// <summary>
        /// Live-tracking cardiac pressure buildup running across the entire 1.50 s R2 crush cast on Hassan's clenching hand
        /// and on the moving victim's chest: inward-sucking arterial filaments, obsidian-crimson pressure wisps,
        /// trembling cardiac star flare, and 3 escalating heartbeat-synced inward-contracting shock rings.
        /// Stops immediately on interrupt/death/FoW; 0 GC allocations.
        /// </summary>
        public static void StepCrushBuildup(
            SkillFxLayer layer,
            Vector3 focusPos,
            bool isVictimCenter,
            float squeeze01,
            float dt,
            ref float emitTimer,
            ref int pulseIndex,
            ref int beatStage)
        {
            if (layer == null) return;
            float sq = Mathf.Clamp01(squeeze01);
            float scale = isVictimCenter ? 1.15f : 0.68f;

            // Live trembling twin-layer cardiac rupture flare right on the cracking heart / victim chest
            float starSize = Mathf.Lerp(0.36f, 1.24f, sq * sq) * scale;
            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = focusPos,
                SizeFrom = Vector2.one * starSize,
                SizeTo = Vector2.one * starSize,
                Roll = sq * 180f,
                From = Color.Lerp(ScarBright, ScarHot, sq),
                To = ScarHot,
                Cover = 0.48f,
            });
            if (sq > 0.45f)
            {
                float hotStar = Mathf.Lerp(0.22f, 0.76f, (sq - 0.45f) / 0.55f) * scale;
                layer.EmitOnce(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = focusPos,
                    SizeFrom = Vector2.one * hotStar,
                    SizeTo = Vector2.one * hotStar,
                    Roll = -sq * 260f + 45f,
                    From = EmberLip,
                    To = ScarHot,
                    Cover = 0.34f,
                });
            }

            // 3 escalating systolic heartbeat inward-contracting shockwaves (0.34, 0.66, 0.88)
            int desiredStage = sq >= 0.88f ? 3 : (sq >= 0.66f ? 2 : (sq >= 0.34f ? 1 : 0));
            if (desiredStage > beatStage)
            {
                beatStage = desiredStage;
                EmitContractingCardiacPulse(layer, focusPos, isVictimCenter, intensityBoost: 1.0f + desiredStage * 0.16f);
                if (desiredStage == 3)
                    layer.Flash(focusPos, new Color(1.0f, 0.20f, 0.16f, 1f), intensity: isVictimCenter ? 4.2f : 2.6f, range: 5.5f, seconds: 0.18f);
            }

            if (dt <= 0f) return;
            emitTimer -= dt;
            if (emitTimer > 0f) return;

            emitTimer = Mathf.Lerp(0.058f, 0.022f, sq);
            int p = pulseIndex++;

            // 1. Accelerating inward-rushing arterial filaments converging directly into the cracking heart
            int needles = sq > 0.60f ? 3 : 2;
            for (int i = 0; i < needles; i++)
            {
                float ang = (p * 2.39996f) + i * 2.094f;
                float elev = Mathf.Lerp(-0.42f, 0.58f, ((p + i * 3) % 5) / 4f);
                Vector3 dirOut = new Vector3(Mathf.Cos(ang), elev, Mathf.Sin(ang)).normalized;
                float dist = Mathf.Lerp(1.75f, 1.05f, sq) * scale;
                float life = Mathf.Lerp(0.24f, 0.14f, sq);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = focusPos + dirOut * dist,
                    Velocity = -dirOut * (dist / life),
                    SizeFrom = new Vector2(0.052f * scale, 0.36f * scale),
                    SizeTo = new Vector2(0.015f * scale, 0.06f * scale),
                    Life = life,
                    Drag = 0.3f,
                    Stretch = true,
                    From = ((p + i) & 1) == 0 ? ScarHot : ScarBright,
                    To = EmberLip,
                    Cover = 0.68f,
                });
            }

            // 2. Dark obsidian-crimson pressure smoke curling inward (unmistakable daytime contrast!)
            if ((p & 1) == 0)
            {
                float sAng = p * 1.92f;
                Vector3 off = new Vector3(Mathf.Cos(sAng), Mathf.Lerp(-0.25f, 0.35f, (p % 3) * 0.5f), Mathf.Sin(sAng)) * (0.72f * scale);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = focusPos + off,
                    Velocity = -off * 2.4f + Vector3.up * 0.35f,
                    SizeFrom = Vector2.one * (0.48f * scale),
                    SizeTo = Vector2.one * (0.16f * scale),
                    Life = 0.26f,
                    Drag = 1.8f,
                    Roll = sAng * Mathf.Rad2Deg,
                    Spin = (p & 2) == 0 ? 150f : -150f,
                    From = AbyssInk,
                    To = CrimsonMid,
                    Cover = 0.86f,
                });
            }
        }

        static void EmitContractingCardiacPulse(SkillFxLayer layer, Vector3 pos, bool isVictimCenter, float intensityBoost)
        {
            var slash = SkillFxLayer.Texture(SlashHeavyTex);
            var wind = SkillFxLayer.Texture(WindTex);
            var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
            var fog = SkillFxLayer.Texture(FogTex);
            float seed = UnityEngine.Random.value * 9f;
            Mesh ringMesh = isVictimCenter ? crushContractMesh : shockRingInnerMesh;
            float pathLen = isVictimCenter ? 8.0f : 5.7f;
            float negGrow = isVictimCenter ? -0.48f : -0.56f;

            // Fast animated inward-contracting dark-ink + scarlet pressure ring (0.28 s — NEVER hangs!)
            ConfigureRibbon(
                layer.Ribbon(ringMesh, SkillFxLayer.Anchor.World, 0.28f),
                pos, Quaternion.Euler(isVictimCenter ? 10f : 18f, seed * 36f, -8f),
                pathLen: pathLen, trailLen: pathLen, headSpeed: isVictimCenter ? 58f : 48f, headStops: true, growTo: negGrow,
                wind, fog, DarkInkBackRamp, CrimsonMid,
                SnapAge, SnapErode, SnapAlpha, intensity: 1.52f * intensityBoost, cover: 0.92f, seed: seed);

            ConfigureRibbon(
                layer.Ribbon(ringMesh, SkillFxLayer.Anchor.World, 0.25f),
                pos, Quaternion.Euler(isVictimCenter ? -14f : -22f, seed * 36f + 65f, 10f),
                pathLen: pathLen, trailLen: pathLen * 0.80f, headSpeed: isVictimCenter ? 64f : 54f, headStops: true, growTo: negGrow - 0.08f,
                slash, swirl, ArterialCrimsonRamp, EmberLip,
                SnapAge, SnapErode, SnapAlpha, intensity: 1.98f * intensityBoost, cover: 0.60f, seed: seed + 1.4f);
        }

        static void EmitInwardSuctionSparks(SkillFxLayer layer, Vector3 center, int count, float radiusMin, float radiusMax, float life, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + (i % 3) * 0.35f;
                float elev = Mathf.Lerp(-0.35f, 0.65f, ((i * 7) % count) / (float)Mathf.Max(1, count - 1));
                Vector3 dirOut = new Vector3(Mathf.Cos(ang), elev, Mathf.Sin(ang)).normalized;
                float dist = Mathf.Lerp(radiusMin, radiusMax, (i % 4) / 3f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = center + dirOut * dist,
                    Velocity = -dirOut * (dist / Mathf.Max(0.08f, life)),
                    SizeFrom = new Vector2(0.055f * scale, 0.36f * scale),
                    SizeTo = new Vector2(0.015f * scale, 0.05f * scale),
                    Life = life,
                    Drag = 0.4f,
                    Stretch = true,
                    From = (i & 1) == 0 ? ScarHot : ScarBright,
                    To = EmberLip,
                    Cover = 0.65f,
                });
            }
        }

        /// <summary>
        /// Emits the signature cinematic Heart Explosion burst (dual-layered dark-ink + HDR crimson rupture waves,
        /// expanding arterial shockwave rings, ground crater, and dense blood-spark shower — crisp day and night).
        /// </summary>
        public static void EmitHeartExplosionBurst(SkillFxLayer layer, Vector3 pos, bool isVictimCenter, bool executed)
        {
            if (layer == null) return;
            EnsureSkillMeshes();
            float size = isVictimCenter ? (executed ? 1.55f : 1.32f) : 0.85f;
            var wind = SkillFxLayer.Texture(WindTex);
            var smoke = SkillFxLayer.Texture(SmokeTex);
            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var swirl = SkillFxLayer.Texture(NoiseSwirlTex);
            var soft = SkillFxLayer.Texture(NoiseSoftTex);
            float seed = UnityEngine.Random.value * 9f;

            // 1. Dark-ink shadow backing shockwave ring so daytime sunlit tile has razor-sharp contrast
            ConfigureRibbon(
                layer.Ribbon(shockRingOuterMesh, SkillFxLayer.Anchor.World, 0.46f),
                pos, Quaternion.Euler(4f, 0f, 0f), pathLen: 8.3f, trailLen: 8.3f, headSpeed: 72f, headStops: true, growTo: 0.72f * size,
                smoke, soft, DarkInkBackRamp, CrimsonMid,
                BurstAge, BurstErode, BurstAlpha, intensity: 1.50f, cover: 0.94f, seed: seed);

            // 2. Blazing scarlet inner painterly cardiac wave
            ConfigureRibbon(
                layer.Ribbon(shockRingInnerMesh, SkillFxLayer.Anchor.World, 0.42f),
                pos, Quaternion.Euler(-12f, 35f, 8f), pathLen: 5.7f, trailLen: 5.2f, headSpeed: 64f, headStops: true, growTo: 0.84f * size,
                heavySlash, swirl, ArterialCrimsonRamp, EmberLip,
                BurstAge, BurstErode, BurstAlpha, intensity: 2.08f, cover: 0.66f, seed: seed + 1.4f);

            // 3. Cross-angled crimson rupture shock ring
            ConfigureRibbon(
                layer.Ribbon(shockRingInnerMesh, SkillFxLayer.Anchor.World, 0.40f),
                pos, Quaternion.Euler(22f, isVictimCenter ? 105f : 70f, -14f), pathLen: 5.7f, trailLen: 4.8f, headSpeed: 68f, headStops: true, growTo: 0.78f * size,
                wind, swirl, ArterialCrimsonRamp, ScarHot,
                BurstAge, BurstErode, BurstAlpha, intensity: 1.92f, cover: 0.74f, seed: seed + 2.8f);

            // 4. Core blazing twin cardiac star burst (zero dark horizontal Cross bar!)
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = pos,
                SizeFrom = Vector2.one * (2.15f * size),
                SizeTo = Vector2.one * (0.34f * size),
                Life = 0.28f,
                Roll = isVictimCenter ? -16f : 24f,
                From = ScarBright,
                To = BloodDark,
                Cover = 0.58f,
            });
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = pos,
                SizeFrom = Vector2.one * (1.50f * size),
                SizeTo = Vector2.one * (0.24f * size),
                Life = 0.24f,
                Roll = 38f,
                From = EmberLip,
                To = ScarHot,
                Cover = 0.44f,
            });

            if (isVictimCenter)
            {
                // Ground cardiac crater wave right beneath the victim
                Vector3 groundPos = new Vector3(pos.x, WorldScale.GroundY(pos.x, pos.z) + 0.08f, pos.z);
                ConfigureRibbon(
                    layer.Ribbon(shockRingOuterMesh, SkillFxLayer.Anchor.World, 0.48f),
                    groundPos, Quaternion.identity, pathLen: 8.3f, trailLen: 8.3f, headSpeed: 84f, headStops: true, growTo: 0.92f * size,
                    wind, swirl, ArterialCrimsonRamp, ScarBright,
                    BurstAge, BurstErode, BurstAlpha, intensity: 1.88f, cover: 0.88f, seed: seed + 4.1f);
            }

            EmitScarletSparks(layer, pos,
                count: isVictimCenter ? (executed ? 28 : 22) : 14,
                speedMin: isVictimCenter ? 3.4f : 2.0f,
                speedMax: isVictimCenter ? 8.6f : 5.0f,
                scale: isVictimCenter ? (executed ? 1.45f : 1.25f) : 0.90f);
        }

        static void EmitScarletSparks(SkillFxLayer layer, Vector3 center, int count, float speedMin, float speedMax, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                float ang = u * Mathf.PI * 2f + (i % 3) * 0.41f;
                float elev = Mathf.Lerp(-0.12f, 0.82f, ((i * 7) % count) / (float)Mathf.Max(1, count - 1));
                Vector3 vel = new Vector3(Mathf.Cos(ang), elev, Mathf.Sin(ang)).normalized
                    * Mathf.Lerp(speedMin, speedMax, ((i * 5) % count) / (float)Mathf.Max(1, count - 1));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = center + vel.normalized * 0.14f,
                    Velocity = vel,
                    SizeFrom = new Vector2(0.065f * scale, 0.34f * scale),
                    SizeTo = new Vector2(0.015f * scale, 0.04f * scale),
                    Life = Mathf.Lerp(0.24f, 0.42f, (i % 5) / 4f),
                    Drag = 4.0f,
                    Stretch = true,
                    From = (i % 2 == 0) ? ScarHot : ScarBright,
                    To = BloodDark,
                    Cover = 0.65f,
                });
            }
        }

        // ── Real 3D Skinned Shaytan Arm Bone Stretcher ───────────────────────

        internal sealed class ArmBoneCache
        {
            public Transform Root;
            public SkinnedMeshRenderer Smr;
            public Transform ArmR;
            public Transform[] UpperSegments = new Transform[4];
            public Transform ElbowW;
            public Transform ForearmR;
            public Transform[] ForearmSegments = new Transform[4];
            public Transform WristR;
            public bool OffscreenOverrideActive;
            public bool SavedUpdateWhenOffscreen;

            public void Bind(Transform modelRoot)
            {
                if (Root == modelRoot) return;
                Restore();
                Root = modelRoot;
                if (modelRoot == null) return;

                Smr = modelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
                ArmR = Find(modelRoot, "arm_r");
                UpperSegments[0] = Find(modelRoot, "sarm_r_a_wj");
                UpperSegments[1] = Find(modelRoot, "sarm_r_b_ex_wj");
                UpperSegments[2] = Find(modelRoot, "sarm_r_c_ex_wj");
                UpperSegments[3] = Find(modelRoot, "sarm_r_d_ex_wj");
                ElbowW = Find(modelRoot, "elbow_r_a_ex_wj");
                ForearmR = Find(modelRoot, "forearm_r");
                ForearmSegments[0] = Find(modelRoot, "sforearm_r_a_wj");
                ForearmSegments[1] = Find(modelRoot, "sforearm_r_b_ex_wj");
                ForearmSegments[2] = Find(modelRoot, "sforearm_r_c_ex_wj");
                ForearmSegments[3] = Find(modelRoot, "sforearm_r_d_ex_wj");
                WristR = Find(modelRoot, "wrist_r");
            }

            public void Restore()
            {
                if (OffscreenOverrideActive && Smr != null)
                    Smr.updateWhenOffscreen = SavedUpdateWhenOffscreen;
                OffscreenOverrideActive = false;

                if (WristR != null) WristR.localScale = Vector3.one;
                if (ForearmR != null) ForearmR.localScale = Vector3.one;
                for (int i = 0; i < 4; i++)
                {
                    if (UpperSegments[i] != null) UpperSegments[i].localScale = Vector3.one;
                    if (ForearmSegments[i] != null) ForearmSegments[i].localScale = Vector3.one;
                }
            }

            public void Clear()
            {
                Restore();
                Root = null;
                Smr = null;
                ArmR = null;
                ElbowW = null;
                ForearmR = null;
                WristR = null;
                Array.Clear(UpperSegments, 0, UpperSegments.Length);
                Array.Clear(ForearmSegments, 0, ForearmSegments.Length);
            }

            static Transform Find(Transform parent, string exactName)
            {
                if (parent == null) return null;
                if (string.Equals(parent.name, exactName, StringComparison.Ordinal)) return parent;
                int n = parent.childCount;
                for (int i = 0; i < n; i++)
                {
                    var found = Find(parent.GetChild(i), exactName);
                    if (found != null) return found;
                }
                return null;
            }
        }

        /// <summary>
        /// Stretches Hassan's actual skinned <c>hassan_s03.fbx</c> Shaytan right-arm bone hierarchy directly
        /// from his live shoulder to <paramref name="tipWorldPos"/> along a dynamic whip-sinew curve,
        /// preserving crisp 5-fingered clawed hand geometry at the tip and preventing frustum culling.
        /// Call strictly in <c>LateUpdate</c> after <c>Animation</c> sampling.
        /// </summary>
        public static void ApplyStretchedArmPose(
            ArmBoneCache bones,
            Vector3 tipWorldPos,
            float fxClock,
            bool retracting,
            float retractFrac01,
            bool straightPierce = false)
        {
            if (bones == null || bones.ArmR == null || bones.ForearmR == null || bones.WristR == null)
                return;

            if (bones.Smr != null && !bones.OffscreenOverrideActive)
            {
                bones.SavedUpdateWhenOffscreen = bones.Smr.updateWhenOffscreen;
                bones.Smr.updateWhenOffscreen = true;
                bones.OffscreenOverrideActive = true;
            }

            Vector3 shoulder = bones.ArmR.position;
            Vector3 chord = tipWorldPos - shoulder;
            float totalLen = chord.magnitude;
            if (totalLen < 0.35f)
                return;

            Vector3 dir = chord / totalLen;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();

            if (straightPierce)
            {
                // True 2-bone sequential straightening:
                // 1) Rotate upper arm (ArmR) so ForearmR lies strictly along `dir` (eliminates shoulder kink/twist).
                Vector3 curUpper = bones.ForearmR.position - shoulder;
                if (curUpper.sqrMagnitude > 1e-5f)
                {
                    Quaternion upperAlign = Quaternion.FromToRotation(curUpper.normalized, dir);
                    bones.ArmR.rotation = upperAlign * bones.ArmR.rotation;
                }
                // 2) Rotate forearm (ForearmR) so WristR lies strictly along `dir` (eliminates bent elbow & twisted wrist!).
                Vector3 curFore = bones.WristR.position - bones.ForearmR.position;
                if (curFore.sqrMagnitude > 1e-5f)
                {
                    Quaternion foreAlign = Quaternion.FromToRotation(curFore.normalized, dir);
                    bones.ForearmR.rotation = foreAlign * bones.ForearmR.rotation;
                }

                // 3) Smoothly place & slightly reinforce segments along the exact straight line shoulder -> tipWorldPos.
                float straightGirth = 1.12f;
                Vector3 straightSegScale = new Vector3(1f, straightGirth, straightGirth);
                for (int i = 0; i < 4; i++)
                {
                    var b = bones.UpperSegments[i];
                    if (b == null) continue;
                    b.position = Vector3.Lerp(shoulder, tipWorldPos, StraightUpperTs[i]);
                    b.localScale = straightSegScale;
                }

                Vector3 straightElbow = Vector3.Lerp(shoulder, tipWorldPos, 0.46f);
                bones.ForearmR.position = straightElbow;
                bones.ForearmR.localScale = Vector3.one;
                if (bones.ElbowW != null) bones.ElbowW.position = straightElbow;

                for (int i = 0; i < 4; i++)
                {
                    var b = bones.ForearmSegments[i];
                    if (b == null) continue;
                    b.position = Vector3.Lerp(shoulder, tipWorldPos, StraightForeTs[i]);
                    b.localScale = straightSegScale;
                }

                bones.WristR.position = tipWorldPos;
                float straightHandScale = retracting ? Mathf.Lerp(1.36f, 1.04f, retractFrac01) : 1.36f;
                bones.WristR.localScale = Vector3.one * straightHandScale;
                return;
            }

            // Align the base arm chain toward the live projectile direction while keeping wrist & fingers intact.
            Quaternion baseWristRot = bones.WristR.rotation;
            Vector3 curArmVec = bones.WristR.position - shoulder;
            if (curArmVec.sqrMagnitude > 1e-4f)
            {
                Quaternion align = Quaternion.FromToRotation(curArmVec.normalized, dir);
                bones.ArmR.rotation = align * bones.ArmR.rotation;
                baseWristRot = align * baseWristRot;
            }

            // Organic whip curve that damps strictly to 0 at shoulder (t=0) and grasping hand (t=1).
            float stretch01 = Mathf.Clamp01((totalLen - 1.5f) / 8.0f);
            float whipAmp = (retracting ? 0.15f : 0.24f) * Mathf.Clamp(totalLen * 0.042f, 0.05f, 0.28f);
            float liftAmp = Mathf.Clamp(totalLen * 0.025f, 0.06f, 0.22f);
            float phase = fxClock * (retracting ? 22f : 16f);

            Vector3 EvalCurve(float t)
            {
                float env = Mathf.Sin(t * Mathf.PI);
                float whip = Mathf.Sin(t * Mathf.PI * 1.85f - phase) * whipAmp * env;
                float lift = env * liftAmp;
                return Vector3.Lerp(shoulder, tipWorldPos, t) + side * whip + Vector3.up * lift;
            }

            // Slight cross-section girth boost so the stretched demonic arm stays bold and readable at 15 m camera.
            float girth = Mathf.Lerp(1.06f, 1.24f, stretch01);
            Vector3 segScale = new Vector3(1f, girth, girth);

            // Place upper arm segments (0 -> elbow at 0.42)
            for (int i = 0; i < 4; i++)
            {
                var b = bones.UpperSegments[i];
                if (b == null) continue;
                b.position = EvalCurve(CurvedUpperTs[i]);
                b.localScale = segScale;
            }

            Vector3 elbowPos = EvalCurve(0.42f);
            bones.ForearmR.position = elbowPos;
            bones.ForearmR.localScale = Vector3.one;
            if (bones.ElbowW != null) bones.ElbowW.position = elbowPos;

            // Place forearm segments (elbow 0.42 -> wrist 1.0)
            for (int i = 0; i < 4; i++)
            {
                var b = bones.ForearmSegments[i];
                if (b == null) continue;
                b.position = EvalCurve(CurvedForeTs[i]);
                b.localScale = segScale;
            }

            // Place & hero-scale the 5-fingered clawed demonic hand right at the projectile tip!
            bones.WristR.position = tipWorldPos;
            bones.WristR.rotation = baseWristRot;
            float handScale = retracting
                ? Mathf.Lerp(1.48f, 1.05f, retractFrac01)
                : Mathf.Lerp(1.22f, 1.54f, stretch01);
            bones.WristR.localScale = Vector3.one * handScale;
        }

        static readonly float[] StraightUpperTs = { 0.10f, 0.20f, 0.30f, 0.38f };
        static readonly float[] StraightForeTs = { 0.56f, 0.68f, 0.80f, 0.90f };
        static readonly float[] CurvedUpperTs = { 0.08f, 0.18f, 0.28f, 0.36f };
        static readonly float[] CurvedForeTs = { 0.52f, 0.65f, 0.78f, 0.90f };

        internal static int CollectVictimRings(UnitViews owner, Simulation drawnWorld, Unit hassanUnit, VictimRingInfo[] buffer)
        {
            if (owner == null || drawnWorld == null || hassanUnit == null || buffer == null) return 0;
            int count = 0;
            var hr = HassanR.Of(hassanUnit);
            float armTotal = hr != null ? Mathf.Max(0.1f, hr.EffectiveArmDelay(hassanUnit)) : 1.0f;
            var units = drawnWorld.Units;
            int n = units.Count;
            for (int i = 0; i < n && count < buffer.Length; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Id == hassanUnit.Id) continue;
                if ((uint)u.Id >= (uint)owner.entries.Count) continue;
                var ue = owner.entries[u.Id];
                if (ue == null || ue.HiddenByFog || ue.Transform == null) continue;

                var link = HassanZabaniyaLinkModifier.Of(u);
                bool hasLink = link != null && link.Caster == hassanUnit;
                var curse = HassanZabaniyaCurseModifier.Of(u);
                bool hasCurse = curse != null && curse.Caster == hassanUnit;
                if (!hasLink && !hasCurse) continue;

                bool isDetonating = hasLink && hr != null && hr.Detonating && hr.MarkedTargetId == u.Id;
                float armFrac = hasLink && link.ArmingRemaining > 0f
                    ? Mathf.Clamp01(link.ArmingRemaining / armTotal)
                    : 0f;
                buffer[count++] = new VictimRingInfo
                {
                    WorldPos = ue.Transform.position,
                    WorldRot = ue.Transform.rotation,
                    IsArmingHeart = hasLink && !link.IsArmed && !isDetonating,
                    IsArmedHeart = hasLink && link.IsArmed && !isDetonating,
                    IsDetonating = isDetonating,
                    IsCurseOnly = !hasLink && hasCurse,
                    ArmingFrac01 = armFrac,
                    DetonateFrac01 = isDetonating ? hr.DetonateProgress01 : 0f,
                };
            }
            return count;
        }

        // ── Per-Hassan Pooled World Rig (Textured Aim Corridor, Arm Miasma, Victim Heart Marks & Curse Auras) ──

        internal sealed class ZabaniyaRig
        {
            const int LaneSegs = 20;
            const int ArmSegs = 14;
            const int RingSegs = 32;
            const int MaxVictimMarkers = 4;

            GameObject hostGo;
            Mesh laneMesh;
            MeshRenderer laneRenderer;
            Vector3[] laneVerts;
            Vector2[] laneUvs;
            int[] laneTris;
            LineRenderer[] victimOuterRings;
            LineRenderer[] victimInnerRings;
            LineRenderer armMiasmaLine;

            void EnsureHost()
            {
                EnsureAssets();
                if (hostGo != null) return;
                hostGo = new GameObject("HassanZabaniyaRig") { hideFlags = HideFlags.HideAndDontSave };

                BuildLaneMeshRenderer();
                armMiasmaLine = CreateLine("ZabaniyaArmMiasma", ArmSegs, armMiasmaMat, loop: false);

                victimOuterRings = new LineRenderer[MaxVictimMarkers];
                victimInnerRings = new LineRenderer[MaxVictimMarkers];
                for (int i = 0; i < MaxVictimMarkers; i++)
                {
                    victimOuterRings[i] = CreateLine($"ZabaniyaVictimOuter_{i}", RingSegs, victimRingMat, loop: true);
                    victimInnerRings[i] = CreateLine($"ZabaniyaVictimInner_{i}", RingSegs, victimAddRingMat, loop: true);
                }
                HideAll();
            }

            void BuildLaneMeshRenderer()
            {
                var go = new GameObject("ZabaniyaAimCorridor") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(hostGo.transform, worldPositionStays: false);

                laneMesh = new Mesh { name = "HassanZabaniyaLaneMesh", hideFlags = HideFlags.HideAndDontSave };
                laneMesh.MarkDynamic();

                laneVerts = new Vector3[LaneSegs * 2];
                laneUvs = new Vector2[LaneSegs * 2];
                laneTris = new int[(LaneSegs - 1) * 6];
                for (int i = 0; i < LaneSegs; i++)
                {
                    float u = i / (float)(LaneSegs - 1);
                    laneUvs[i * 2] = new Vector2(u, 0f);
                    laneUvs[i * 2 + 1] = new Vector2(u, 1f);
                }
                int ti = 0;
                for (int i = 0; i < LaneSegs - 1; i++)
                {
                    int a = i * 2;
                    int b = a + 2;
                    laneTris[ti++] = a;
                    laneTris[ti++] = b;
                    laneTris[ti++] = a + 1;
                    laneTris[ti++] = a + 1;
                    laneTris[ti++] = b;
                    laneTris[ti++] = b + 1;
                }
                laneMesh.vertices = laneVerts;
                laneMesh.uv = laneUvs;
                laneMesh.triangles = laneTris;
                laneMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = laneMesh;
                laneRenderer = go.AddComponent<MeshRenderer>();
                laneRenderer.sharedMaterial = laneMeshMat;
                laneRenderer.shadowCastingMode = ShadowCastingMode.Off;
                laneRenderer.receiveShadows = false;
                laneRenderer.lightProbeUsage = LightProbeUsage.Off;
                laneRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                laneRenderer.enabled = false;
            }

            LineRenderer CreateLine(string name, int pts, Material mat, bool loop)
            {
                var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(hostGo.transform, worldPositionStays: false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = loop;
                lr.positionCount = pts;
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.lightProbeUsage = LightProbeUsage.Off;
                lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lr.numCapVertices = 3;
                lr.numCornerVertices = 2;
                lr.textureMode = LineTextureMode.Tile;
                lr.enabled = false;
                return lr;
            }

            /// <summary>Updates the textured, terrain-draped steerable Zabaniya cast aim corridor (0 GC).</summary>
            public void UpdateWindup(bool active, Vector3 casterPos, Vector3 aimDir, float rangeMeters, float halfWidthMeters, float castFrac01, float clock)
            {
                if (!active)
                {
                    if (laneRenderer != null) laneRenderer.enabled = false;
                    return;
                }
                EnsureHost();
                if (laneRenderer == null || laneMesh == null || laneMeshMat == null) return;

                Vector3 dir = aimDir.sqrMagnitude > 1e-4f ? aimDir.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                else side.Normalize();

                float frac = Mathf.Clamp01(castFrac01);
                float alphaIn = Mathf.Clamp01(frac * 5.0f);
                float hw = Mathf.Max(0.45f, halfWidthMeters * 1.12f);
                float maxDist = Mathf.Max(1.2f, rangeMeters);

                for (int i = 0; i < LaneSegs; i++)
                {
                    float t = i / (float)(LaneSegs - 1);
                    float d = Mathf.Lerp(0.40f, maxDist, t);
                    Vector3 center = casterPos + dir * d;
                    Vector3 lPt = center - side * hw;
                    Vector3 rPt = center + side * hw;
                    float gyL = WorldScale.GroundY(lPt.x, lPt.z) + 0.06f;
                    float gyR = WorldScale.GroundY(rPt.x, rPt.z) + 0.06f;
                    laneVerts[i * 2] = new Vector3(lPt.x, gyL, lPt.z);
                    laneVerts[i * 2 + 1] = new Vector3(rPt.x, gyR, rPt.z);
                }

                laneMesh.vertices = laneVerts;
                laneMesh.bounds = new Bounds(casterPos + dir * (maxDist * 0.5f), new Vector3(maxDist + 4f, 6f, maxDist + 4f));

                laneMpb ??= new MaterialPropertyBlock();
                laneMpb.Clear();
                laneMpb.SetFloat(IdCharge, frac);
                laneMpb.SetFloat(IdClock, clock);
                laneMpb.SetFloat(IdAlpha, alphaIn);
                laneRenderer.sharedMaterial = laneMeshMat;
                laneRenderer.SetPropertyBlock(laneMpb);
                laneRenderer.enabled = true;
            }

            /// <summary>Draws a subtle glowing crimson arterial streak along the stretched 3D arm during flight.</summary>
            public void UpdateArmMiasma(bool active, Vector3 shoulderPos, Vector3 tipPos, float clock)
            {
                if (!active)
                {
                    if (armMiasmaLine != null) armMiasmaLine.enabled = false;
                    return;
                }
                EnsureHost();
                if (armMiasmaLine == null) return;

                Vector3 chord = tipPos - shoulderPos;
                float dist = chord.magnitude;
                if (dist < 0.6f) { armMiasmaLine.enabled = false; return; }

                Vector3 dir = chord / dist;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                else side.Normalize();

                armMiasmaLine.enabled = true;
                armMiasmaLine.startWidth = 0.04f;
                armMiasmaLine.endWidth = 0.14f;
                armMiasmaLine.startColor = new Color(0.65f, 0.04f, 0.12f, 0.22f);
                armMiasmaLine.endColor = new Color(1.00f, 0.28f, 0.22f, 0.72f);

                for (int i = 0; i < ArmSegs; i++)
                {
                    float t = i / (float)(ArmSegs - 1);
                    float env = Mathf.Sin(t * Mathf.PI);
                    float helix = Mathf.Sin(t * 10f - clock * 22f) * 0.14f * env;
                    float up = Mathf.Cos(t * 10f - clock * 22f) * 0.09f * env + env * 0.12f;
                    armMiasmaLine.SetPosition(i, Vector3.Lerp(shoulderPos, tipPos, t) + side * helix + Vector3.up * up);
                }
            }

            /// <summary>Updates victim-side ground cardiac omen rings (molded heart arming/ready &amp; post-detonation curse).</summary>
            public void UpdateVictimRings(ReadOnlySpan<VictimRingInfo> victims, float clock)
            {
                if (victims.Length == 0)
                {
                    if (victimOuterRings != null)
                        for (int i = 0; i < victimOuterRings.Length; i++)
                        {
                            if (victimOuterRings[i] != null) victimOuterRings[i].enabled = false;
                            if (victimInnerRings[i] != null) victimInnerRings[i].enabled = false;
                        }
                    return;
                }
                EnsureHost();

                int count = Mathf.Min(victims.Length, MaxVictimMarkers);
                for (int idx = 0; idx < MaxVictimMarkers; idx++)
                {
                    if (idx >= count)
                    {
                        victimOuterRings[idx].enabled = false;
                        victimInnerRings[idx].enabled = false;
                        continue;
                    }
                    var v = victims[idx];
                    var outer = victimOuterRings[idx];
                    var inner = victimInnerRings[idx];
                    outer.enabled = true;
                    inner.enabled = true;

                    // Double cardiac lub-dub pulse (accelerates & contracts rapidly during imminent detonation!)
                    float freq = v.IsDetonating ? 5.8f : (v.IsArmedHeart ? 2.65f : (v.IsArmingHeart ? 1.80f : 1.35f));
                    float ph = ViewRuntimeUtils.Frac(clock * freq);
                    float beat = Mathf.Clamp01(
                        Mathf.Exp(-Mathf.Pow((ph - 0.12f) * 14f, 2f))
                        + 0.65f * Mathf.Exp(-Mathf.Pow((ph - 0.30f) * 16f, 2f)));

                    float baseR = v.IsCurseOnly ? 0.72f : 0.88f;
                    float outerR = v.IsDetonating
                        ? Mathf.Lerp(baseR * 1.25f, 0.38f, v.DetonateFrac01)
                        : baseR * Mathf.Lerp(1.00f, 1.18f, beat);
                    float innerR = v.IsDetonating
                        ? Mathf.Lerp(baseR * 0.92f, 0.18f, v.DetonateFrac01)
                        : (v.IsArmingHeart
                            ? Mathf.Lerp(baseR * 1.15f, 0.32f, 1f - v.ArmingFrac01)
                            : baseR * Mathf.Lerp(0.62f, 0.84f, beat));

                    outer.widthMultiplier = v.IsDetonating ? Mathf.Lerp(0.11f, 0.18f, v.DetonateFrac01) : (v.IsArmedHeart ? Mathf.Lerp(0.085f, 0.135f, beat) : 0.075f);
                    inner.widthMultiplier = v.IsDetonating ? Mathf.Lerp(0.08f, 0.14f, v.DetonateFrac01) : (v.IsArmedHeart ? Mathf.Lerp(0.055f, 0.095f, beat) : 0.048f);

                    Color oCol = v.IsCurseOnly
                        ? new Color(0.24f, 0.02f, 0.06f, 0.78f)
                        : new Color(0.18f, 0.01f, 0.04f, 0.90f);
                    Color iCol = v.IsDetonating
                        ? Color.Lerp(new Color(1.00f, 0.18f, 0.20f, 0.92f), new Color(1.00f, 0.62f, 0.34f, 1.00f), v.DetonateFrac01)
                        : (v.IsArmedHeart
                            ? Color.Lerp(new Color(0.95f, 0.10f, 0.22f, 0.82f), new Color(1.00f, 0.42f, 0.36f, 1.00f), beat)
                            : (v.IsArmingHeart
                                ? Color.Lerp(new Color(0.62f, 0.06f, 0.16f, 0.68f), new Color(0.96f, 0.22f, 0.28f, 0.94f), 1f - v.ArmingFrac01)
                                : Color.Lerp(new Color(0.55f, 0.05f, 0.14f, 0.55f), new Color(0.86f, 0.14f, 0.24f, 0.82f), beat)));

                    outer.startColor = oCol; outer.endColor = oCol;
                    inner.startColor = iCol; inner.endColor = iCol;

                    float spin = clock * (v.IsArmedHeart ? 2.4f : 1.1f);
                    for (int i = 0; i < RingSegs; i++)
                    {
                        float a = (i / (float)RingSegs) * Mathf.PI * 2f + spin;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float ox = v.WorldPos.x + ca * outerR;
                        float oz = v.WorldPos.z + sa * outerR;
                        outer.SetPosition(i, new Vector3(ox, WorldScale.GroundY(ox, oz) + 0.065f, oz));

                        float ix = v.WorldPos.x + ca * innerR;
                        float iz = v.WorldPos.z + sa * innerR;
                        inner.SetPosition(i, new Vector3(ix, WorldScale.GroundY(ix, iz) + 0.085f, iz));
                    }
                }
            }

            public void HideAll()
            {
                if (laneRenderer != null) laneRenderer.enabled = false;
                if (armMiasmaLine != null) armMiasmaLine.enabled = false;
                if (victimOuterRings != null)
                    for (int i = 0; i < victimOuterRings.Length; i++)
                    {
                        if (victimOuterRings[i] != null) victimOuterRings[i].enabled = false;
                        if (victimInnerRings[i] != null) victimInnerRings[i].enabled = false;
                    }
            }

            public void Dispose()
            {
                laneRenderer = null;
                laneVerts = null;
                laneUvs = null;
                laneTris = null;
                armMiasmaLine = null;
                victimOuterRings = null;
                victimInnerRings = null;
                ViewRuntimeUtils.DestroySafe(ref laneMesh);
                ViewRuntimeUtils.DestroySafe(ref hostGo);
            }
        }

        internal struct VictimRingInfo
        {
            public Vector3 WorldPos;
            public Quaternion WorldRot;
            public bool IsArmingHeart;
            public bool IsArmedHeart;
            public bool IsDetonating;
            public bool IsCurseOnly;
            public float ArmingFrac01;
            public float DetonateFrac01;
        }
    }
}
