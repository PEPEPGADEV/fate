using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Authentic 3D dropped cloak renderer for Hassan D (<see cref="Core.HassanD"/>):
    /// extracts the real outer &amp; inner mantle submeshes (<c>mat_mant_clip</c> / <c>mat_mant_ura_clip</c>)
    /// and textures directly from <c>hassan_s01.fbx</c>, drapes them into a grounded 3D cloth mound with hood folds,
    /// renders a soft ground contact shadow underneath, and disposes all runtime GPU assets cleanly on domain reload
    /// and <see cref="UnitViews.OnDestroy"/>.
    /// </summary>
    internal static class HassanCloakFx
    {
        const float TargetCloakWidthMeters = 1.56f;
        const float TargetCloakLengthMeters = 1.72f;
        const float DropAnimDuration = 0.38f;

        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdColor = Shader.PropertyToID("_Color");
        static readonly int IdCutoff = Shader.PropertyToID("_Cutoff");
        static readonly int IdAlphaClip = Shader.PropertyToID("_AlphaClip");
        static readonly int IdSmoothness = Shader.PropertyToID("_Smoothness");
        static readonly int IdEmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int IdEmissionMap = Shader.PropertyToID("_EmissionMap");

        static bool reloadHooked;
        static bool extractionAttempted;
        static Mesh extractedCloakMesh;
        static Mesh fallbackCloakMesh;
        static Material outerCloakMat;
        static Material innerCloakMat;
        static Mesh contactShadowMesh;
        static Material contactShadowMat;
        static MaterialPropertyBlock mpb;

        // Shared SkillFxLayer ribbon meshes for crisp cloth-shed & desert-wind stealth VFX
        static Mesh swirlOuterMesh;
        static Mesh swirlInnerMesh;
        static Mesh swirlHighMesh;
        static Mesh hideVeilMesh;
        static Mesh reclaimSwirlMesh;
        static Mesh slipWakeInkMesh;
        static Mesh slipWakeEdgeMesh;
        static Mesh groundGustMesh;
        static Mesh groundPlumeMesh;
        static Mesh fanRingMesh;

        // Cohesive Desert-Assassin Ink, Shadow-Cloth & Bone-Sand Wind Palette (bold on bright tile AND crisp at night)
        static readonly Color WindBone    = SkillFxLayer.Ramp.Hdr(0xF6F1E6, 2.05f);
        static readonly Color WindSand    = SkillFxLayer.Ramp.Hdr(0xC9C2B4, 1.42f);
        static readonly Color WindSilver  = SkillFxLayer.Ramp.Hdr(0x9CB0C8, 1.32f);
        static readonly Color WindSlate   = SkillFxLayer.Ramp.Hdr(0x46546C, 1.02f);
        static readonly Color ClothIndigo = SkillFxLayer.Ramp.Hdr(0x1D2434, 0.90f);
        static readonly Color ClothShadow = SkillFxLayer.Ramp.Hdr(0x0C1018, 0.78f);

        static readonly Color VeilCyan    = SkillFxLayer.Ramp.Hdr(0x9EEEFB, 1.75f);
        static readonly Color VeilTeal    = SkillFxLayer.Ramp.Hdr(0x36A8C4, 1.30f);
        static readonly Color VeilDeep    = SkillFxLayer.Ramp.Hdr(0x153B4E, 0.88f);

        static readonly SkillFxLayer.Ramp ClothInkRamp = new SkillFxLayer.Ramp(
            WindSlate, ClothIndigo, ClothShadow, ClothShadow, ClothShadow);
        static readonly SkillFxLayer.Ramp DesertWindRamp = new SkillFxLayer.Ramp(
            WindBone, WindSand, WindSilver, WindSlate, ClothIndigo);
        static readonly SkillFxLayer.Ramp WindEdgeRamp = new SkillFxLayer.Ramp(
            WindBone, WindSilver, WindSlate, ClothIndigo, ClothShadow);
        static readonly SkillFxLayer.Ramp HideVeilRamp = new SkillFxLayer.Ramp(
            VeilCyan, VeilTeal, WindSlate, VeilDeep, ClothShadow);

        static readonly AnimationCurve SwirlAge   = FxLine(0f, 0.04f, 0.14f, 0.36f, 0.34f, 0.88f);
        static readonly AnimationCurve SwirlErode = FxLine(0f, 0.05f, 0.14f, 0.22f, 0.34f, 0.96f);
        static readonly AnimationCurve SwirlAlpha = FxLine(0f, 0.0f, 0.035f, 0.94f, 0.18f, 0.66f, 0.34f, 0f);

        static readonly AnimationCurve WakeAge    = FxLine(0f, 0.03f, 0.12f, 0.34f, 0.28f, 0.86f);
        static readonly AnimationCurve WakeErode  = FxLine(0f, 0.06f, 0.12f, 0.24f, 0.28f, 0.96f);
        static readonly AnimationCurve WakeAlpha  = FxLine(0f, 0.0f, 0.03f, 0.92f, 0.15f, 0.58f, 0.28f, 0f);

        static readonly AnimationCurve GustAge    = FxLine(0f, 0.04f, 0.15f, 0.40f, 0.34f, 0.90f);
        static readonly AnimationCurve GustErode  = FxLine(0f, 0.06f, 0.16f, 0.28f, 0.34f, 0.96f);
        static readonly AnimationCurve GustAlpha  = FxLine(0f, 0.0f, 0.035f, 0.86f, 0.17f, 0.52f, 0.34f, 0f);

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
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            SkillFxLayer.Texture("LeiHeng/FX_Tex_Smoke3");
            SkillFxLayer.Texture("Angra/angra_fog");
        }

        public static void EnsureAssets(GameObject hassanS01Prefab = null)
        {
            HookReload();

            if (extractedCloakMesh == null && hassanS01Prefab != null && !extractionAttempted)
            {
                extractionAttempted = true;
                ExtractCloakFromHassanPrefab(hassanS01Prefab, out extractedCloakMesh, out outerCloakMat, out innerCloakMat);
            }

            if (extractedCloakMesh == null && fallbackCloakMesh == null)
            {
                fallbackCloakMesh = BuildFallbackCloakMesh();
                if (outerCloakMat == null)
                    outerCloakMat = CreateCloakMaterial(null, "HassanDroppedCloakFallbackMat", new Color(0.18f, 0.17f, 0.22f, 1f));
            }

            if (contactShadowMesh == null)
                contactShadowMesh = BuildContactShadowDisc();
            if (contactShadowMat == null)
            {
                contactShadowMat = CreateContactShadowMaterial();
                if (contactShadowMat != null)
                    VfxPlayer.EnqueueMaterialWarmup(contactShadowMat);
            }
        }

        internal static string DescribeLoadedMesh()
        {
            var m = extractedCloakMesh != null ? extractedCloakMesh : fallbackCloakMesh;
            if (m == null) return "CloakMesh: null";
            var b = m.bounds;
            var tex = outerCloakMat != null && outerCloakMat.HasProperty(IdBaseMap) ? outerCloakMat.GetTexture(IdBaseMap) : outerCloakMat?.mainTexture;
            return $"CloakMesh='{m.name}' submeshes={m.subMeshCount} verts={m.vertexCount} tris={m.triangles.Length / 3} size=({b.size.x:F3}, {b.size.y:F3}, {b.size.z:F3}) outerMat='{outerCloakMat?.shader?.name}' outerTex='{tex?.name}'";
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
            extractionAttempted = false;
            ViewRuntimeUtils.DestroySafe(ref extractedCloakMesh);
            ViewRuntimeUtils.DestroySafe(ref fallbackCloakMesh);
            ViewRuntimeUtils.DestroySafe(ref outerCloakMat);
            ViewRuntimeUtils.DestroySafe(ref innerCloakMat);
            ViewRuntimeUtils.DestroySafe(ref contactShadowMesh);
            ViewRuntimeUtils.DestroySafe(ref contactShadowMat);
            ViewRuntimeUtils.DestroySafe(ref swirlOuterMesh);
            ViewRuntimeUtils.DestroySafe(ref swirlInnerMesh);
            ViewRuntimeUtils.DestroySafe(ref swirlHighMesh);
            ViewRuntimeUtils.DestroySafe(ref hideVeilMesh);
            ViewRuntimeUtils.DestroySafe(ref reclaimSwirlMesh);
            ViewRuntimeUtils.DestroySafe(ref slipWakeInkMesh);
            ViewRuntimeUtils.DestroySafe(ref slipWakeEdgeMesh);
            ViewRuntimeUtils.DestroySafe(ref groundGustMesh);
            ViewRuntimeUtils.DestroySafe(ref groundPlumeMesh);
            ViewRuntimeUtils.DestroySafe(ref fanRingMesh);
            mpb = null;
        }

        // ── Stylized Desert-Wind & Cloth-Shedding VFX (SkillFxLayer) ─────────

        public static void EmitCloakDropFx(SkillFxLayer layer, Vector3 originWorld, Vector3 dashDir)
        {
            if (layer == null) return;
            Vector3 fwd = new Vector3(dashDir.x, 0f, dashDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float seed = UnityEngine.Random.value * 9f;

            var windTex = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            var plumeTex = SkillFxLayer.Texture("LeiHeng/FX_Tex_Smoke3");
            var noiseTex = SkillFxLayer.Texture("Angra/angra_fog");
            var slashNoise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");

            // 1. Wide, jagged ground desert-wind shockring fanning out from the dropped cloak (15 m readable!).
            var gustInk = layer.Ribbon(
                groundGustMesh ??= BuildGroundGustBand("HassanCloakGroundGust", 0.55f, 1.95f),
                SkillFxLayer.Anchor.World, 0.34f);
            gustInk.Position = originWorld + Vector3.up * 0.08f;
            gustInk.Rotation = facing;
            gustInk.PathLength = gustInk.TrailLength = 7.8f;
            gustInk.HeadSpeed = 0f;
            gustInk.GrowTo = 1.52f;
            gustInk.Shape = windTex;
            gustInk.ShapeRect = new Vector4(0.03f, 0.97f, 0.06f, 0.94f);
            gustInk.Noise = noiseTex;
            gustInk.NoiseScale = new Vector4(0.85f, 1.95f, 0f, 0f);
            gustInk.Colors = ClothInkRamp;
            gustInk.HotTint = WindSand;
            gustInk.AgeCurve = GustAge;
            gustInk.ErodeCurve = GustErode;
            gustInk.AlphaCurve = GustAlpha;
            gustInk.Intensity = 1.25f;
            gustInk.Cover = 0.88f;
            gustInk.Seed = seed;

            var gustRim = layer.Ribbon(
                groundGustMesh,
                SkillFxLayer.Anchor.World, 0.28f);
            gustRim.Position = originWorld + Vector3.up * 0.13f;
            gustRim.Rotation = facing * Quaternion.Euler(0f, 42f, 0f);
            gustRim.PathLength = gustRim.TrailLength = 7.8f;
            gustRim.HeadSpeed = 0f;
            gustRim.GrowTo = 1.62f;
            gustRim.Shape = windTex;
            gustRim.ShapeRect = new Vector4(0.03f, 0.97f, 0.14f, 0.86f);
            gustRim.Noise = slashNoise;
            gustRim.NoiseScale = new Vector4(0.75f, 1.85f, 0f, 0f);
            gustRim.Colors = DesertWindRamp;
            gustRim.HotTint = WindBone;
            gustRim.AgeCurve = WakeAge;
            gustRim.ErodeCurve = WakeErode;
            gustRim.AlphaCurve = WakeAlpha;
            gustRim.Intensity = 1.50f;
            gustRim.Cover = 0.56f;
            gustRim.Seed = seed + 1.1f;

            // 2. Three layered 3D spiraling cloth-wind vortex ribbons whipping up and outward around the shed cloak.
            var outer = layer.Ribbon(
                swirlOuterMesh ??= BuildSwirlArcMesh("HassanCloakSwirlOuter", 1.22f, 0.72f, -150f, 255f, 0.14f, 0.92f),
                SkillFxLayer.Anchor.World, 0.34f);
            outer.Position = originWorld;
            outer.Rotation = facing;
            outer.PathLength = outer.TrailLength = 5.4f;
            outer.HeadSpeed = 0f;
            outer.GrowTo = 1.38f;
            outer.Shape = windTex;
            outer.ShapeRect = new Vector4(0.03f, 0.97f, 0.08f, 0.92f);
            outer.Noise = noiseTex;
            outer.NoiseScale = new Vector4(0.85f, 2.10f, 0f, 0f);
            outer.Colors = ClothInkRamp;
            outer.HotTint = WindSilver;
            outer.AgeCurve = SwirlAge;
            outer.ErodeCurve = SwirlErode;
            outer.AlphaCurve = SwirlAlpha;
            outer.Intensity = 1.30f;
            outer.Cover = 0.92f;
            outer.Seed = seed + 2.0f;

            var inner = layer.Ribbon(
                swirlInnerMesh ??= BuildSwirlArcMesh("HassanCloakSwirlInner", 0.96f, 0.46f, 30f, 235f, 0.24f, 1.08f),
                SkillFxLayer.Anchor.World, 0.30f);
            inner.Position = originWorld;
            inner.Rotation = facing;
            inner.PathLength = inner.TrailLength = 3.9f;
            inner.HeadSpeed = 0f;
            inner.GrowTo = 1.34f;
            inner.Shape = windTex;
            inner.ShapeRect = new Vector4(0.04f, 0.96f, 0.12f, 0.88f);
            inner.Noise = slashNoise;
            inner.NoiseScale = new Vector4(0.75f, 2.00f, 0f, 0f);
            inner.Colors = DesertWindRamp;
            inner.HotTint = WindBone;
            inner.AgeCurve = SwirlAge;
            inner.ErodeCurve = SwirlErode;
            inner.AlphaCurve = SwirlAlpha;
            inner.Intensity = 1.65f;
            inner.Cover = 0.62f;
            inner.Seed = seed + 3.4f;

            var high = layer.Ribbon(
                swirlHighMesh ??= BuildSwirlArcMesh("HassanCloakSwirlHigh", 1.38f, 0.36f, -45f, 200f, 0.48f, 1.35f),
                SkillFxLayer.Anchor.World, 0.26f);
            high.Position = originWorld;
            high.Rotation = facing;
            high.PathLength = high.TrailLength = 4.8f;
            high.HeadSpeed = 0f;
            high.GrowTo = 1.44f;
            high.Shape = plumeTex;
            high.ShapeRect = new Vector4(0.04f, 0.96f, 0.12f, 0.88f);
            high.Noise = slashNoise;
            high.NoiseScale = new Vector4(0.65f, 1.75f, 0f, 0f);
            high.Colors = WindEdgeRamp;
            high.HotTint = WindBone;
            high.AgeCurve = WakeAge;
            high.ErodeCurve = WakeErode;
            high.AlphaCurve = WakeAlpha;
            high.Intensity = 1.50f;
            high.Cover = 0.50f;
            high.Seed = seed + 4.7f;

            // 3. Dramatic twin wing-like ground wind plumes flaring left & right behind the takeoff!
            for (int side = -1; side <= 1; side += 2)
            {
                var plume = layer.Ribbon(
                    groundPlumeMesh ??= BuildSlipWakeMesh("HassanCloakGroundPlume", 2.35f, 1.18f),
                    SkillFxLayer.Anchor.World, 0.30f);
                plume.Position = originWorld + Vector3.up * 0.22f + right * (side * 0.18f);
                plume.Rotation = facing * Quaternion.Euler(0f, side * 128f, 0f);
                plume.PathLength = plume.TrailLength = 2.35f;
                plume.HeadSpeed = 0f;
                plume.GrowTo = 1.36f;
                plume.Shape = plumeTex;
                plume.ShapeRect = new Vector4(0.04f, 0.96f, 0.08f, 0.92f);
                plume.Noise = noiseTex;
                plume.NoiseScale = new Vector4(0.80f, 1.80f, 0f, 0f);
                plume.Colors = ClothInkRamp;
                plume.HotTint = WindSand;
                plume.AgeCurve = GustAge;
                plume.ErodeCurve = GustErode;
                plume.AlphaCurve = GustAlpha;
                plume.Intensity = 1.20f;
                plume.Cover = 0.84f;
                plume.Seed = seed + 5.5f + side;
            }

            // 4. Bold multi-layered directional wind-tunnel wake shooting forward along Hassan's dash vector!
            var wakeInk = layer.Ribbon(
                slipWakeInkMesh ??= BuildSlipWakeMesh("HassanCloakSlipWakeInk", 3.45f, 1.12f),
                SkillFxLayer.Anchor.World, 0.28f);
            wakeInk.Position = originWorld + Vector3.up * 0.52f;
            wakeInk.Rotation = facing;
            wakeInk.PathLength = wakeInk.TrailLength = 3.45f;
            wakeInk.HeadSpeed = 0f;
            wakeInk.GrowTo = 1.16f;
            wakeInk.Shape = plumeTex;
            wakeInk.ShapeRect = new Vector4(0.04f, 0.96f, 0.08f, 0.92f);
            wakeInk.Noise = noiseTex;
            wakeInk.NoiseScale = new Vector4(0.75f, 1.90f, 0f, 0f);
            wakeInk.Colors = ClothInkRamp;
            wakeInk.HotTint = WindSilver;
            wakeInk.AgeCurve = WakeAge;
            wakeInk.ErodeCurve = WakeErode;
            wakeInk.AlphaCurve = WakeAlpha;
            wakeInk.Intensity = 1.25f;
            wakeInk.Cover = 0.88f;
            wakeInk.Seed = seed + 6.2f;

            var wakeCore = layer.Ribbon(
                slipWakeEdgeMesh ??= BuildSlipWakeMesh("HassanCloakSlipWakeEdge", 3.30f, 0.56f),
                SkillFxLayer.Anchor.World, 0.24f);
            wakeCore.Position = originWorld + Vector3.up * 0.62f;
            wakeCore.Rotation = facing;
            wakeCore.PathLength = wakeCore.TrailLength = 3.30f;
            wakeCore.HeadSpeed = 0f;
            wakeCore.GrowTo = 1.14f;
            wakeCore.Shape = windTex;
            wakeCore.ShapeRect = new Vector4(0.04f, 0.96f, 0.10f, 0.90f);
            wakeCore.Noise = slashNoise;
            wakeCore.NoiseScale = new Vector4(0.70f, 1.80f, 0f, 0f);
            wakeCore.Colors = DesertWindRamp;
            wakeCore.HotTint = WindBone;
            wakeCore.AgeCurve = WakeAge;
            wakeCore.ErodeCurve = WakeErode;
            wakeCore.AlphaCurve = WakeAlpha;
            wakeCore.Intensity = 1.75f;
            wakeCore.Cover = 0.64f;
            wakeCore.Seed = seed + 7.1f;

            // 5. Crisp takeoff burst star + dynamic shadow-cloth & desert-sand mist plumes + racing wind streaks.
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = originWorld + Vector3.up * 0.72f + fwd * 0.25f,
                Velocity = fwd * 2.5f,
                SizeFrom = new Vector2(1.45f, 0.55f),
                SizeTo = new Vector2(0.25f, 0.12f),
                Life = 0.14f,
                Roll = 0f,
                From = WindBone,
                To = WindSilver,
                Cover = 0.35f,
            });
            layer.Flash(originWorld + Vector3.up * 0.9f, new Color(0.78f, 0.86f, 0.96f, 1f), 2.2f, 4.5f, 0.15f);

            for (int i = 0; i < 16; i++)
            {
                float a = (i / 16f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bool darkCloth = (i % 3) != 0;
                Vector3 pos = originWorld + Vector3.up * UnityEngine.Random.Range(0.14f, 0.78f)
                    + radial * UnityEngine.Random.Range(0.18f, 0.78f)
                    + fwd * UnityEngine.Random.Range(-0.20f, 0.65f);
                Vector3 vel = radial * UnityEngine.Random.Range(1.8f, 3.8f)
                    + fwd * UnityEngine.Random.Range(1.8f, 4.6f)
                    + Vector3.up * UnityEngine.Random.Range(0.35f, 1.15f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = pos,
                    Velocity = vel,
                    SizeFrom = Vector2.one * UnityEngine.Random.Range(0.55f, 0.88f),
                    SizeTo = Vector2.one * UnityEngine.Random.Range(1.25f, 1.85f),
                    Life = UnityEngine.Random.Range(0.24f, 0.38f),
                    Drag = 4.4f,
                    Roll = UnityEngine.Random.Range(0f, 360f),
                    Spin = UnityEngine.Random.Range(-130f, 130f),
                    From = (darkCloth ? ClothIndigo : WindSand) * new Color(1f, 1f, 1f, darkCloth ? 0.62f : 0.44f),
                    To = ClothShadow * new Color(1f, 1f, 1f, 0f),
                    Cover = darkCloth ? 0.78f : 0.42f,
                });
            }

            for (int i = 0; i < 22; i++)
            {
                float a = (i / 22f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.14f, 0.14f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 vel = fwd * UnityEngine.Random.Range(4.4f, 9.2f)
                    + radial * UnityEngine.Random.Range(1.6f, 4.2f)
                    + Vector3.up * UnityEngine.Random.Range(0.35f, 1.85f);
                bool bright = (i & 1) == 0;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = originWorld + Vector3.up * UnityEngine.Random.Range(0.16f, 0.96f) + radial * 0.42f,
                    Velocity = vel,
                    SizeFrom = new Vector2(0.055f, 0.46f),
                    SizeTo = new Vector2(0.014f, 0.06f),
                    Life = UnityEngine.Random.Range(0.18f, 0.30f),
                    Drag = 5.2f,
                    Stretch = true,
                    From = bright ? WindBone : WindSilver,
                    To = WindSlate,
                    Cover = 0.36f,
                });
            }
        }

        /// <summary>
        /// Enveloping dark-cloth billowing veil emitted when Hassan sheds his cloak during a form shift
        /// (Zabaniya R unwrap or Vessel of Shaytan) — masks the instant s01 -> s03 mesh swap while the
        /// physical cloak billows down onto the ground.
        /// </summary>
        public static void EmitFormShiftCloakVeil(SkillFxLayer layer, Vector3 casterPos, Vector3 facingDir)
        {
            if (layer == null) return;
            Vector3 fwd = new Vector3(facingDir.x, 0f, facingDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(fwd, Vector3.up);
            float seed = UnityEngine.Random.value * 9f;

            var windTex = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            var plumeTex = SkillFxLayer.Texture("LeiHeng/FX_Tex_Smoke3");
            var noiseTex = SkillFxLayer.Texture("Angra/angra_fog");
            var slashNoise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");

            // 1. Dense swirling dark-indigo cloth shroud hugging Hassan's torso to mask the s01 -> s03 transition.
            var outer = layer.Ribbon(
                swirlOuterMesh ??= BuildSwirlArcMesh("HassanCloakSwirlOuter", 1.22f, 0.72f, -150f, 255f, 0.14f, 0.92f),
                SkillFxLayer.Anchor.World, 0.42f);
            outer.Position = casterPos + Vector3.up * 0.36f;
            outer.Rotation = facing;
            outer.PathLength = outer.TrailLength = 5.4f;
            outer.HeadSpeed = 0f;
            outer.GrowTo = 1.26f;
            outer.Shape = plumeTex;
            outer.ShapeRect = new Vector4(0.03f, 0.97f, 0.06f, 0.94f);
            outer.Noise = noiseTex;
            outer.NoiseScale = new Vector4(0.85f, 1.95f, 0f, 0f);
            outer.Colors = ClothInkRamp;
            outer.HotTint = WindSilver;
            outer.AgeCurve = SwirlAge;
            outer.ErodeCurve = SwirlErode;
            outer.AlphaCurve = SwirlAlpha;
            outer.Intensity = 1.35f;
            outer.Cover = 0.96f;
            outer.Seed = seed + 0.8f;

            var inner = layer.Ribbon(
                swirlInnerMesh ??= BuildSwirlArcMesh("HassanCloakSwirlInner", 0.96f, 0.46f, 30f, 235f, 0.24f, 1.08f),
                SkillFxLayer.Anchor.World, 0.36f);
            inner.Position = casterPos + Vector3.up * 0.48f;
            inner.Rotation = facing * Quaternion.Euler(0f, 165f, 0f);
            inner.PathLength = inner.TrailLength = 3.9f;
            inner.HeadSpeed = 0f;
            inner.GrowTo = 1.22f;
            inner.Shape = windTex;
            inner.ShapeRect = new Vector4(0.04f, 0.96f, 0.08f, 0.92f);
            inner.Noise = slashNoise;
            inner.NoiseScale = new Vector4(0.75f, 1.95f, 0f, 0f);
            inner.Colors = ClothInkRamp;
            inner.HotTint = WindSand;
            inner.AgeCurve = SwirlAge;
            inner.ErodeCurve = SwirlErode;
            inner.AlphaCurve = SwirlAlpha;
            inner.Intensity = 1.45f;
            inner.Cover = 0.92f;
            inner.Seed = seed + 2.3f;

            // 2. Settling cloth-draft ring around the feet as the cloak drops to the pavement.
            var gust = layer.Ribbon(
                groundGustMesh ??= BuildGroundGustBand("HassanCloakGroundGust", 0.55f, 1.95f),
                SkillFxLayer.Anchor.World, 0.38f);
            gust.Position = casterPos + Vector3.up * 0.08f;
            gust.Rotation = facing;
            gust.PathLength = gust.TrailLength = 7.8f;
            gust.HeadSpeed = 0f;
            gust.GrowTo = 1.38f;
            gust.Shape = windTex;
            gust.ShapeRect = new Vector4(0.03f, 0.97f, 0.06f, 0.94f);
            gust.Noise = noiseTex;
            gust.NoiseScale = new Vector4(0.85f, 1.95f, 0f, 0f);
            gust.Colors = ClothInkRamp;
            gust.HotTint = WindSand;
            gust.AgeCurve = GustAge;
            gust.ErodeCurve = GustErode;
            gust.AlphaCurve = GustAlpha;
            gust.Intensity = 1.18f;
            gust.Cover = 0.88f;
            gust.Seed = seed + 3.9f;

            // 3. Dense billowing dark-cloth smoke puffs right over torso/shoulders to seamlessly hide the model swap.
            for (int i = 0; i < 18; i++)
            {
                float a = (i / 18f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bool darkCloth = (i % 4) != 0;
                Vector3 pos = casterPos
                    + Vector3.up * UnityEngine.Random.Range(0.28f, 1.32f)
                    + radial * UnityEngine.Random.Range(0.06f, 0.42f);
                Vector3 vel = radial * UnityEngine.Random.Range(0.9f, 2.4f)
                    - fwd * UnityEngine.Random.Range(0.2f, 1.1f)
                    + Vector3.up * UnityEngine.Random.Range(-0.95f, 0.35f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = pos,
                    Velocity = vel,
                    SizeFrom = Vector2.one * UnityEngine.Random.Range(0.68f, 1.05f),
                    SizeTo = Vector2.one * UnityEngine.Random.Range(1.25f, 1.85f),
                    Life = UnityEngine.Random.Range(0.28f, 0.44f),
                    Drag = 3.8f,
                    Roll = UnityEngine.Random.Range(0f, 360f),
                    Spin = UnityEngine.Random.Range(-115f, 115f),
                    From = (darkCloth ? ClothShadow : ClothIndigo) * new Color(1f, 1f, 1f, darkCloth ? 0.84f : 0.66f),
                    To = ClothShadow * new Color(1f, 1f, 1f, 0f),
                    Cover = darkCloth ? 0.94f : 0.82f,
                });
            }

            // 4. Fine desert-cloth dust motes swirling downward with the falling cloak.
            for (int i = 0; i < 14; i++)
            {
                float a = (i / 14f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = casterPos + Vector3.up * UnityEngine.Random.Range(0.45f, 1.35f) + radial * 0.34f,
                    Velocity = radial * UnityEngine.Random.Range(1.2f, 2.8f) + Vector3.up * UnityEngine.Random.Range(-1.4f, 0.4f),
                    SizeFrom = new Vector2(0.05f, 0.32f),
                    SizeTo = new Vector2(0.014f, 0.05f),
                    Life = UnityEngine.Random.Range(0.22f, 0.36f),
                    Drag = 4.6f,
                    Stretch = true,
                    From = (i & 1) == 0 ? WindBone : WindSilver,
                    To = WindSlate,
                    Cover = 0.42f,
                });
            }
        }

        public static void EmitCloakHideFx(SkillFxLayer layer, Vector3 cloakWorld)
        {
            if (layer == null) return;
            var veil = layer.Ribbon(
                hideVeilMesh ??= BuildSwirlArcMesh("HassanCloakHideVeil", 0.74f, 0.24f, 55f, 215f, 0.22f, 0.82f),
                SkillFxLayer.Anchor.World, 0.26f);
            veil.Position = cloakWorld;
            veil.Rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            veil.PathLength = veil.TrailLength = 2.9f;
            veil.HeadSpeed = 14f;
            veil.HeadStops = true;
            veil.GrowTo = 0.78f;
            veil.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            veil.ShapeRect = new Vector4(0.04f, 0.96f, 0.14f, 0.86f);
            veil.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            veil.NoiseScale = new Vector4(0.35f, 1.20f, 0f, 0f);
            veil.Colors = HideVeilRamp;
            veil.HotTint = VeilCyan;
            veil.AgeCurve = WakeAge;
            veil.ErodeCurve = WakeErode;
            veil.AlphaCurve = WakeAlpha;
            veil.Intensity = 1.35f;
            veil.Cover = 0.45f;
        }

        public static void EmitCloakReclaimFx(SkillFxLayer layer, Vector3 posWorld, Vector3 facingDir)
        {
            if (layer == null) return;
            Vector3 fwd = new Vector3(facingDir.x, 0f, facingDir.z);
            Quaternion rot = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;

            var snap = layer.Ribbon(
                reclaimSwirlMesh ??= BuildSwirlArcMesh("HassanCloakReclaimSwirl", 0.96f, 0.50f, -120f, 250f, 0.16f, 0.72f),
                SkillFxLayer.Anchor.World, 0.24f);
            snap.Position = posWorld;
            snap.Rotation = rot;
            snap.PathLength = snap.TrailLength = 4.2f;
            snap.HeadSpeed = 18f;
            snap.HeadStops = true;
            snap.GrowTo = 0.80f;
            snap.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            snap.ShapeRect = new Vector4(0.04f, 0.96f, 0.10f, 0.90f);
            snap.Noise = SkillFxLayer.Texture("Angra/angra_fog");
            snap.NoiseScale = new Vector4(0.75f, 1.80f, 0f, 0f);
            snap.Colors = DesertWindRamp;
            snap.HotTint = WindBone;
            snap.AgeCurve = WakeAge;
            snap.ErodeCurve = WakeErode;
            snap.AlphaCurve = WakeAlpha;
            snap.Intensity = 1.45f;
            snap.Cover = 0.72f;
        }

        public static void EmitStealthShiftFx(SkillFxLayer layer, Vector3 posWorld, bool entering)
        {
            if (layer == null) return;
            var arc = layer.Ribbon(
                swirlInnerMesh ??= BuildSwirlArcMesh("HassanCloakSwirlInner", 0.96f, 0.46f, 30f, 235f, 0.24f, 1.08f),
                SkillFxLayer.Anchor.World, 0.22f);
            arc.Position = posWorld + Vector3.up * 0.18f;
            arc.Rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            arc.PathLength = arc.TrailLength = 3.9f;
            arc.HeadSpeed = 0f;
            arc.GrowTo = entering ? 0.86f : 1.24f;
            arc.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            arc.ShapeRect = new Vector4(0.05f, 0.95f, 0.16f, 0.84f);
            arc.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            arc.NoiseScale = new Vector4(0.65f, 1.65f, 0f, 0f);
            arc.Colors = entering ? ClothInkRamp : WindEdgeRamp;
            arc.HotTint = WindSilver;
            arc.AgeCurve = WakeAge;
            arc.ErodeCurve = WakeErode;
            arc.AlphaCurve = WakeAlpha;
            arc.Intensity = 1.15f;
            arc.Cover = 0.56f;
        }

        public static void EmitFanBurstFx(SkillFxLayer layer, Vector3 posWorld)
        {
            if (layer == null) return;
            var ring = layer.Ribbon(
                fanRingMesh ??= BuildGroundGustBand("HassanFanBurstRing", 0.65f, 1.75f),
                SkillFxLayer.Anchor.World, 0.24f);
            ring.Position = posWorld + Vector3.up * 1.05f;
            ring.Rotation = Quaternion.identity;
            ring.PathLength = ring.TrailLength = 7.2f;
            ring.HeadSpeed = 0f;
            ring.GrowTo = 1.65f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
            ring.ShapeRect = new Vector4(0.04f, 0.96f, 0.10f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            ring.NoiseScale = new Vector4(0.65f, 1.65f, 0f, 0f);
            ring.Colors = DesertWindRamp;
            ring.HotTint = WindBone;
            ring.AgeCurve = WakeAge;
            ring.ErodeCurve = WakeErode;
            ring.AlphaCurve = WakeAlpha;
            ring.Intensity = 1.65f;
            ring.Cover = 0.66f;
        }

        static Mesh BuildSwirlArcMesh(string name, float radius, float width, float startDeg, float sweepDeg, float liftStart, float liftEnd)
        {
            const int n = 28;
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * radius;

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float deg = startDeg + sweepDeg * f;
                float rad = deg * Mathf.Deg2Rad;
                float r = radius * Mathf.Lerp(0.84f, 1.12f, f);
                float y = Mathf.Lerp(liftStart, liftEnd, f);
                float taper = Mathf.Sin(f * Mathf.PI);
                float hw = width * 0.5f * Mathf.Lerp(0.22f, 1.0f, Mathf.Sqrt(Mathf.Max(0f, taper)));

                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 center = radial * r + Vector3.up * y;
                // Tilt ribbon ribbon-face upward/outward ~45° so it reads cleanly from both top-down and side cameras.
                Vector3 span = (radial * 0.68f + Vector3.up * 0.73f) * hw;
                inner[i] = center - span;
                outer[i] = center + span;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildGroundGustBand(string name, float innerRadius, float outerRadius)
        {
            const int n = 33;
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.PI * 2f * ((innerRadius + outerRadius) * 0.5f);

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float a = f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                inner[i] = d * innerRadius;
                outer[i] = d * outerRadius + Vector3.up * 0.08f;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildSlipWakeMesh(string name, float length, float width)
        {
            const int n = 20;
            var v = new List<Vector3>(n * 2);
            var uv = new List<Vector2>(n * 2);
            var uv1 = new List<Vector2>(n * 2);
            var tris = new List<int>((n - 1) * 6);
            var inner = new Vector3[n];
            var outer = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float lead = Mathf.Clamp01(f / 0.16f);
                float tail = Mathf.Clamp01((1f - f) / 0.84f);
                float hw = width * 0.5f * Mathf.Max(0.04f, Mathf.Sqrt(lead) * tail);
                Vector3 p = Vector3.forward * (length * f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 0.14f);
                inner[i] = p - Vector3.right * hw;
                outer[i] = p + Vector3.right * hw;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        public static void DrawDroppedCloak(
            Vector3 worldPos,
            Quaternion facingRot,
            float elapsed,
            bool hidingPulseForAlly,
            float clock,
            Camera cam = null)
        {
            EnsureAssets();
            var mesh = extractedCloakMesh != null ? extractedCloakMesh : fallbackCloakMesh;
            if (mesh == null || outerCloakMat == null) return;

            // Smooth dramatic billowing fall from shoulder height onto the pavement (masks instant s01 -> s02/s03 swap!).
            float dropT = Mathf.Clamp01(elapsed / DropAnimDuration);
            float easeOut = 1f - (1f - dropT) * (1f - dropT) * (1f - dropT);
            float billow = Mathf.Sin(dropT * Mathf.PI);

            // Ground contact shadow expands cleanly as the cloak settles onto the pavement.
            if (contactShadowMesh != null && contactShadowMat != null)
            {
                float shadowScale = Mathf.Lerp(0.45f, 1.0f, easeOut);
                var shadowMatrix = Matrix4x4.TRS(
                    worldPos + Vector3.up * 0.014f,
                    facingRot,
                    new Vector3(TargetCloakWidthMeters * 0.72f * shadowScale, 1f, TargetCloakLengthMeters * 0.68f * shadowScale));
                Graphics.DrawMesh(contactShadowMesh, shadowMatrix, contactShadowMat, 0, cam, 0, null, ShadowCastingMode.Off, false);
            }

            Vector3 fwd = facingRot * Vector3.forward;
            Vector3 right = facingRot * Vector3.right;
            // Starts draped at shoulder height (1.28 m), billows outward & pitches backward as it slips off Hassan's shoulders, then settles cleanly onto the ground.
            float dropLift = Mathf.Pow(1f - dropT, 1.65f) * 1.28f;
            float backSweep = billow * -0.26f;
            float flutter = Mathf.Sin(dropT * Mathf.PI * 2.5f) * (1f - dropT) * 0.06f;
            float settleScaleY = Mathf.Lerp(2.35f, 1.0f, easeOut);
            float settleScaleXZ = Mathf.Lerp(0.76f, 1.0f, easeOut) + billow * 0.24f;
            Quaternion dropTilt = Quaternion.Euler(
                Mathf.Lerp(-38f, 0f, easeOut) + flutter * 110f,
                Mathf.Lerp(-16f, 0f, easeOut),
                billow * 14f);

            // Subtle breathing rustle only visible when Hassan's own player / ally is tucked inside.
            if (hidingPulseForAlly)
            {
                float breath = Mathf.Sin(clock * 4.5f) * 0.035f;
                settleScaleY *= 1f + breath;
            }

            var mtx = Matrix4x4.TRS(
                worldPos + Vector3.up * dropLift + fwd * backSweep + right * flutter,
                facingRot * dropTilt,
                new Vector3(settleScaleXZ, settleScaleY, settleScaleXZ));

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            Color tint = hidingPulseForAlly
                ? Color.Lerp(new Color(1.10f, 1.18f, 1.28f, 1f), new Color(0.88f, 1.24f, 1.38f, 1f), 0.5f + 0.5f * Mathf.Sin(clock * 5.0f))
                : new Color(1.22f, 1.20f, 1.25f, 1f);
            mpb.SetColor(IdBaseColor, tint);
            mpb.SetColor(IdColor, tint);

            Graphics.DrawMesh(mesh, mtx, outerCloakMat, 0, cam, 0, mpb, ShadowCastingMode.On, receiveShadows: true);
            if (mesh.subMeshCount > 1 && innerCloakMat != null)
                Graphics.DrawMesh(mesh, mtx, innerCloakMat, 0, cam, 1, mpb, ShadowCastingMode.On, receiveShadows: true);
        }

        // ── Authentic Mantle Extraction & Ground Draping from hassan_s01.fbx ──

        static void ExtractCloakFromHassanPrefab(
            GameObject prefab,
            out Mesh cloakMesh,
            out Material outOuterMat,
            out Material outInnerMat)
        {
            cloakMesh = null;
            outOuterMat = null;
            outInnerMat = null;
            if (prefab == null) return;

            SkinnedMeshRenderer mantSmr = null;
            int outerSub = -1;
            int innerSub = -1;
            Texture outerTex = null;
            Texture innerTex = null;

            foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                var mats = smr.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    string mn = mat.name;
                    if (mn.IndexOf("mant", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    mantSmr = smr;
                    Texture tex = mat.HasProperty(IdBaseMap) ? mat.GetTexture(IdBaseMap) : null;
                    if (tex == null && mat.HasProperty(IdMainTex)) tex = mat.GetTexture(IdMainTex);
                    if (tex == null) tex = mat.mainTexture;

                    if (mn.IndexOf("ura", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        innerSub = m;
                        innerTex = tex;
                    }
                    else
                    {
                        outerSub = m;
                        outerTex = tex;
                    }
                }
                if (mantSmr != null && (outerSub >= 0 || innerSub >= 0)) break;
            }

            if (mantSmr == null || (outerSub < 0 && innerSub < 0)) return;
            var src = mantSmr.sharedMesh;
            if (src == null || !src.isReadable) return;

            var srcVerts = src.vertices;
            var srcUvs = src.uv;
            if (srcVerts == null || srcVerts.Length < 3) return;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

            // Convert raw bind vertices into prefab-root local space (+Y up, +Z forward, +X right).
            Matrix4x4 toPrefab = prefab.transform.worldToLocalMatrix * mantSmr.transform.localToWorldMatrix;

            int primarySub = outerSub >= 0 ? outerSub : innerSub;
            int secondarySub = outerSub >= 0 && innerSub >= 0 ? innerSub : -1;

            var remap = new Dictionary<int, int>(2048);
            var rawPts = new List<Vector3>(2048);
            var outUvs = new List<Vector2>(2048);
            var sub0Tris = new List<int>(4096);
            var sub1Tris = new List<int>(2048);

            AppendSubmeshTriangles(src, primarySub, toPrefab, srcVerts, srcUvs, hasUvs, remap, rawPts, outUvs, sub0Tris);
            if (secondarySub >= 0)
                AppendSubmeshTriangles(src, secondarySub, toPrefab, srcVerts, srcUvs, hasUvs, remap, rawPts, outUvs, sub1Tris);

            if (rawPts.Count < 12 || sub0Tris.Count < 12) return;

            Vector3 bMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 bMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < rawPts.Count; i++)
            {
                Vector3 p = rawPts[i];
                if (p.x < bMin.x) bMin.x = p.x; if (p.x > bMax.x) bMax.x = p.x;
                if (p.y < bMin.y) bMin.y = p.y; if (p.y > bMax.y) bMax.y = p.y;
                if (p.z < bMin.z) bMin.z = p.z; if (p.z > bMax.z) bMax.z = p.z;
            }

            Vector3 size = bMax - bMin;
            float spanX = Mathf.Max(1e-4f, size.x);
            float spanY = Mathf.Max(1e-4f, size.y);
            float spanZ = Mathf.Max(1e-4f, size.z);
            float cx = (bMin.x + bMax.x) * 0.5f;
            float cz = (bMin.z + bMax.z) * 0.5f;

            // Drape the standing cloak onto the ground:
            // - Original vertical span (hem h=0 .. hood/shoulders h=1) lays along ground Z so hood sits toward +Z and tattered hem trails toward -Z.
            // - Original width spreads naturally along ground X.
            // - Original front/back depth compresses into realistic layered cloth folds with a distinct raised hood mound (clearly legible at 15 m!).
            var drapedVerts = new Vector3[rawPts.Count];
            for (int i = 0; i < rawPts.Count; i++)
            {
                Vector3 p = rawPts[i];
                float nx = (p.x - cx) / (spanX * 0.5f);         // -1..1 left-right
                float h = Mathf.Clamp01((p.y - bMin.y) / spanY); // 0=hem .. 1=hood/shoulders
                float nz = (p.z - cz) / (spanZ * 0.5f);         // -1..1 back-front
                float depth01 = Mathf.Clamp01((p.z - bMin.z) / spanZ);

                // Slight fan-out of the hem as it puddles on the pavement.
                float hemSpread = Mathf.Lerp(1.16f, 0.88f, h);
                float outX = nx * (TargetCloakWidthMeters * 0.5f) * hemSpread;
                float outZ = (h - 0.46f) * TargetCloakLengthMeters + nz * 0.14f;

                // Soft draped fabric height + raised hood/shoulder cowl + organic cloth folds.
                float hoodMound = Mathf.Exp(-Mathf.Pow((h - 0.82f) / 0.21f, 2f)) * 0.24f * Mathf.Clamp01(1f - 0.50f * nx * nx);
                float shoulderArch = Mathf.Exp(-Mathf.Pow((h - 0.55f) / 0.30f, 2f)) * 0.105f * Mathf.Clamp01(1f - 0.35f * nx * nx);
                float foldWave = Mathf.Sin(nx * 5.2f + h * 7.0f) * 0.030f * (1f - 0.35f * h)
                               + Mathf.Cos(nx * 8.4f - h * 4.5f) * 0.016f;
                float layerThick = 0.035f + depth01 * 0.125f;
                float outY = Mathf.Max(0.028f, layerThick + hoodMound + shoulderArch + foldWave);

                drapedVerts[i] = new Vector3(outX, outY, outZ);
            }

            var mesh = new Mesh { name = "HassanDroppedCloakExtracted", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = drapedVerts;
            mesh.uv = outUvs.ToArray();
            mesh.subMeshCount = sub1Tris.Count >= 3 ? 2 : 1;
            mesh.SetTriangles(sub0Tris, 0);
            if (mesh.subMeshCount > 1)
                mesh.SetTriangles(sub1Tris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(markNoLongerReadable: true);

            cloakMesh = mesh;
            outOuterMat = CreateCloakMaterial(outerTex ?? innerTex, "HassanDroppedCloakOuterMat", new Color(1.06f, 1.04f, 1.02f, 1f));
            if (mesh.subMeshCount > 1)
                outInnerMat = CreateCloakMaterial(innerTex ?? outerTex, "HassanDroppedCloakInnerMat", new Color(0.95f, 0.93f, 0.98f, 1f));
        }

        static void AppendSubmeshTriangles(
            Mesh src,
            int submeshIndex,
            Matrix4x4 toPrefab,
            Vector3[] srcVerts,
            Vector2[] srcUvs,
            bool hasUvs,
            Dictionary<int, int> remap,
            List<Vector3> outPts,
            List<Vector2> outUvs,
            List<int> outTris)
        {
            if (submeshIndex < 0 || submeshIndex >= src.subMeshCount) return;
            var tris = src.GetTriangles(submeshIndex);
            if (tris == null || tris.Length < 3) return;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                outTris.Add(MapVertex(tris[t], toPrefab, srcVerts, srcUvs, hasUvs, remap, outPts, outUvs));
                outTris.Add(MapVertex(tris[t + 1], toPrefab, srcVerts, srcUvs, hasUvs, remap, outPts, outUvs));
                outTris.Add(MapVertex(tris[t + 2], toPrefab, srcVerts, srcUvs, hasUvs, remap, outPts, outUvs));
            }
        }

        static int MapVertex(
            int srcIdx,
            Matrix4x4 toPrefab,
            Vector3[] srcVerts,
            Vector2[] srcUvs,
            bool hasUvs,
            Dictionary<int, int> remap,
            List<Vector3> outPts,
            List<Vector2> outUvs)
        {
            if (remap.TryGetValue(srcIdx, out int existing))
                return existing;
            int dst = outPts.Count;
            remap[srcIdx] = dst;
            outPts.Add(toPrefab.MultiplyPoint3x4(srcVerts[srcIdx]));
            outUvs.Add(hasUvs ? srcUvs[srcIdx] : Vector2.zero);
            return dst;
        }

        static Material CreateCloakMaterial(Texture tex, string name, Color tint)
        {
            var sh = ViewRuntimeUtils.ResolveShader("HeroLitTwoSided", "Fbt/HeroLitTwoSided", "Fbt/HeroLit")
                ?? ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            var mat = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (tex != null)
            {
                if (mat.HasProperty(IdBaseMap)) mat.SetTexture(IdBaseMap, tex);
                if (mat.HasProperty(IdMainTex)) mat.SetTexture(IdMainTex, tex);
                if (mat.HasProperty(IdEmissionMap)) mat.SetTexture(IdEmissionMap, tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty(IdBaseColor)) mat.SetColor(IdBaseColor, tint);
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, tint);
            if (mat.HasProperty(IdSmoothness)) mat.SetFloat(IdSmoothness, 0.12f);
            if (mat.HasProperty(IdEmissionColor)) mat.SetColor(IdEmissionColor, new Color(0.18f, 0.19f, 0.24f, 1f));
            if (mat.HasProperty(IdCutoff)) mat.SetFloat(IdCutoff, 0.35f);
            if (mat.HasProperty(IdAlphaClip)) mat.SetFloat(IdAlphaClip, 1f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_ALPHATEST_ON");
            VfxPlayer.EnqueueMaterialWarmup(mat);
            return mat;
        }

        static Mesh BuildFallbackCloakMesh()
        {
            const int segX = 12;
            const int segZ = 14;
            int vCount = (segX + 1) * (segZ + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segX * segZ * 6];

            int vi = 0;
            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ; // 0 hem .. 1 hood
                float widthT = Mathf.Lerp(1.0f, 0.52f, vz * vz);
                for (int ix = 0; ix <= segX; ix++)
                {
                    float ux = (ix / (float)segX) * 2f - 1f;
                    float x = ux * (TargetCloakWidthMeters * 0.5f) * widthT;
                    float z = (vz - 0.45f) * TargetCloakLengthMeters;
                    float hood = Mathf.Exp(-Mathf.Pow((vz - 0.84f) / 0.19f, 2f)) * 0.24f * Mathf.Clamp01(1f - ux * ux);
                    float folds = Mathf.Sin(ux * 5.0f + vz * 6.5f) * 0.032f + 0.05f * (1f - Mathf.Abs(ux) * 0.5f);
                    verts[vi] = new Vector3(x, Mathf.Max(0.03f, hood + folds + 0.03f), z);
                    uvs[vi] = new Vector2(ix / (float)segX, vz);
                    vi++;
                }
            }

            int ti = 0;
            int stride = segX + 1;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * stride + ix;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "HassanDroppedCloakFallback", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildContactShadowDisc()
        {
            const int segs = 20;
            var verts = new Vector3[segs + 1];
            var colors = new Color[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            colors[0] = new Color(0f, 0f, 0f, 0.58f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                colors[i + 1] = new Color(0f, 0f, 0f, 0f);
                tris[i * 3] = 0;
                tris[i * 3 + 1] = ((i + 1) % segs) + 1;
                tris[i * 3 + 2] = i + 1;
            }
            var m = new Mesh { name = "HassanCloakContactShadow", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.colors = colors;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Material CreateContactShadowMaterial()
        {
            var sh = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            if (sh == null) return null;
            var mat = new Material(sh) { name = "HassanCloakContactShadowMat", hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty(IdBaseColor)) mat.SetColor(IdBaseColor, Color.white);
            if (mat.HasProperty(IdColor)) mat.SetColor(IdColor, Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.renderQueue = 2995;
            return mat;
        }
    }
}
