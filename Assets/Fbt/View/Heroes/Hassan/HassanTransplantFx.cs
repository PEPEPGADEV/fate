using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Stylized combat VFX for Hassan E — Body Reconstruction: Cursed Transplant
    /// (<see cref="Core.HassanE"/> / <see cref="Core.HassanERecast"/>):
    /// - <c>E1</c> (<c>TransplantUnseal</c>): 3D-tilted chest-height Shaytan 3-talon sweep aligned with <c>atk_b01</c>,
    ///   expanding grounded pavement shockwave ring, snapping linen bandages, and cursed arterial sparks.
    /// - Active Stance (<c>IsTransplantActive</c>): full-forearm (<c>forearm_r</c>.. <c>wrist_r</c>) obsidian-crimson breath
    ///   plus sprint talon sparks and live bone-tracked 3-talon swing trails (<see cref="StepLiveClawSwing"/>).
    /// - <c>ShaytanClawHit</c> &amp; <c>TransplantClawCarve</c>: forehand/backhand-synced 3-claw arcs + surgical X-rupture
    ///   with a true curved 3D arterial blood-siphon ribbon whipping into Hassan's <c>wrist_r</c> palm.
    /// - <c>TransplantShotgunThrow</c>: sharp ~60° dark-steel &amp; scarlet fan swipe off Hassan's left hand (<c>wrist_l</c>).
    /// - <c>E2</c> (<c>EmitFinisherCoilFlash</c> -> <c>TransplantFinisherSlash</c> -> <c>TransplantStitchEnd</c>): overhead
    ///   crimson coil flare, towering 3-talon guillotine crescent (~3.0 m reach), 3 parallel glowing ground claw scars,
    ///   backhop push-off wake, and inward bandage re-stitching snap.
    /// Zero runtime GC allocations; disposes all <see cref="HideFlags.HideAndDontSave"/> meshes on domain reload and
    /// <see cref="UnitViews.OnDestroy"/>.
    /// </summary>
    internal static class HassanTransplantFx
    {
        const string SpriteAtlas = "Valencina/valencina_sprites";
        const string SlashSharpTex = "LeiHeng/Fx_T_Shape_Slash_01_hw";
        const string SlashHeavyTex = "LeiHeng/Fx_T_Shape_Slash_16";
        const string SlashBlurTex = "Valencina/Fx_T_Shape_Slash_05_hw_Blur";
        const string WindShapeTex = "LeiHeng/Fx_T_Shape_Ground_Wind_01";
        const string NoiseSharpTex = "LeiHeng/fx_t_noise_15_hw";
        const string NoiseSoftTex = "Valencina/fx_t_noise_08";
        const string FogNoiseTex = "Angra/angra_fog";

        // Noble Shaytan palette: midnight obsidian-ink backing for daytime Fuyuki tile contrast + molten demon-arm
        // ember-scarlet & deep arterial crimson (zero salmon-pink wash; calibrated HDR for night URP Bloom + ACES).
        static readonly Color EmberLipWhite  = SkillFxLayer.Ramp.Hdr(0xFFF3EA, 3.05f);
        static readonly Color HotScarlet     = SkillFxLayer.Ramp.Hdr(0xFF2214, 2.58f);
        static readonly Color BloodCarmine   = SkillFxLayer.Ramp.Hdr(0xD6061A, 2.06f);
        static readonly Color CursedRuby     = SkillFxLayer.Ramp.Hdr(0x740312, 1.34f);
        static readonly Color CoagulatedDark = SkillFxLayer.Ramp.Hdr(0x2A020B, 0.84f);
        static readonly Color ObsidianInk    = SkillFxLayer.Ramp.Hdr(0x090208, 0.68f);

        static readonly Color BandageLit     = SkillFxLayer.Ramp.Hdr(0xF2ECE0, 1.52f);
        static readonly Color BandageMid     = SkillFxLayer.Ramp.Hdr(0xB4A99A, 1.08f);
        static readonly Color BandageShade   = SkillFxLayer.Ramp.Hdr(0x5A514B, 0.88f);

        static readonly Color DarkSteel      = SkillFxLayer.Ramp.Hdr(0xAEC0D2, 1.58f);
        static readonly Color SlateSteel     = SkillFxLayer.Ramp.Hdr(0x2A323E, 0.92f);
        static readonly Color ToxinBurst     = SkillFxLayer.Ramp.Hdr(0x4EE28A, 1.82f);
        static readonly Color ToxinDeep      = SkillFxLayer.Ramp.Hdr(0x14482A, 0.96f);

        static readonly SkillFxLayer.Ramp ObsidianBackingRamp = new SkillFxLayer.Ramp(
            CursedRuby, CoagulatedDark, ObsidianInk, ObsidianInk, ObsidianInk);
        static readonly SkillFxLayer.Ramp ShaytanBladeRamp = new SkillFxLayer.Ramp(
            HotScarlet, BloodCarmine, CursedRuby, CoagulatedDark, ObsidianInk);
        static readonly SkillFxLayer.Ramp GroundShockRamp = new SkillFxLayer.Ramp(
            BloodCarmine, CursedRuby, CoagulatedDark, ObsidianInk, ObsidianInk);
        static readonly SkillFxLayer.Ramp BandageSnapRamp = new SkillFxLayer.Ramp(
            BandageLit, BandageMid, BandageShade, CoagulatedDark, ObsidianInk);
        static readonly SkillFxLayer.Ramp ShotgunSteelCrimsonRamp = new SkillFxLayer.Ramp(
            HotScarlet, DarkSteel, BloodCarmine, SlateSteel, ObsidianInk);
        static readonly SkillFxLayer.Ramp VampiricSiphonRamp = new SkillFxLayer.Ramp(
            EmberLipWhite, HotScarlet, BloodCarmine, CursedRuby, ObsidianInk);

        static readonly AnimationCurve UnsealAge    = FxLine(0f, 0.02f, 0.12f, 0.34f, 0.34f, 0.94f);
        static readonly AnimationCurve UnsealErode  = FxLine(0f, 0.02f, 0.14f, 0.20f, 0.34f, 0.98f);
        static readonly AnimationCurve UnsealAlpha  = FxLine(0f, 0.0f, 0.02f, 0.97f, 0.18f, 0.74f, 0.34f, 0f);

        static readonly AnimationCurve WhooshAge    = FxLine(0f, 0.04f, 0.09f, 0.42f, 0.21f, 0.94f);
        static readonly AnimationCurve WhooshErode  = FxLine(0f, 0.05f, 0.10f, 0.28f, 0.21f, 0.98f);
        static readonly AnimationCurve WhooshAlpha  = FxLine(0f, 0.0f, 0.018f, 0.78f, 0.10f, 0.48f, 0.21f, 0f);

        static readonly AnimationCurve ClawAge      = FxLine(0f, 0.02f, 0.10f, 0.36f, 0.28f, 0.94f);
        static readonly AnimationCurve ClawErode    = FxLine(0f, 0.03f, 0.12f, 0.22f, 0.28f, 0.98f);
        static readonly AnimationCurve ClawAlpha    = FxLine(0f, 0.0f, 0.018f, 0.98f, 0.14f, 0.70f, 0.28f, 0f);

        static readonly AnimationCurve SiphonAge    = FxLine(0f, 0.02f, 0.11f, 0.38f, 0.26f, 0.94f);
        static readonly AnimationCurve SiphonErode  = FxLine(0f, 0.03f, 0.13f, 0.24f, 0.26f, 0.98f);
        static readonly AnimationCurve SiphonAlpha  = FxLine(0f, 0.0f, 0.02f, 0.96f, 0.16f, 0.76f, 0.26f, 0f);

        static readonly AnimationCurve FanAge       = FxLine(0f, 0.03f, 0.08f, 0.38f, 0.22f, 0.94f);
        static readonly AnimationCurve FanErode     = FxLine(0f, 0.05f, 0.09f, 0.26f, 0.22f, 0.98f);
        static readonly AnimationCurve FanAlpha     = FxLine(0f, 0.0f, 0.018f, 0.96f, 0.11f, 0.66f, 0.22f, 0f);

        static readonly AnimationCurve FinisherAge   = FxLine(0f, 0.02f, 0.14f, 0.34f, 0.38f, 0.94f);
        static readonly AnimationCurve FinisherErode = FxLine(0f, 0.02f, 0.16f, 0.18f, 0.38f, 0.98f);
        static readonly AnimationCurve FinisherAlpha = FxLine(0f, 0.0f, 0.02f, 0.98f, 0.22f, 0.78f, 0.38f, 0f);

        static bool reloadHooked;
        static Mesh unsealBackMesh;
        static Mesh unsealTalonMesh;
        static Mesh unsealGroundRingMesh;
        static Mesh unsealBandageMesh;
        static Mesh clawBackMesh;
        static Mesh clawTripleTalonMesh;
        static Mesh carveCrossSlashMesh;
        static Mesh siphonShortMesh;
        static Mesh siphonLongMesh;
        static Mesh shotgunFanBackMesh;
        static Mesh shotgunFanBladeMesh;
        static Mesh finisherBackMesh;
        static Mesh finisherTripleTalonMesh;
        static Mesh finisherTripleGroundScarsMesh;
        static Mesh stitchWrapMesh;

        static AnimationCurve FxLine(params float[] pairs)
        {
            var keys = new Keyframe[pairs.Length / 2];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Keyframe(pairs[i * 2], pairs[i * 2 + 1]);
            return new AnimationCurve(keys);
        }

        public static void PrewarmAssets()
        {
            EnsureAssets();
            SkillFxLayer.PrewarmMaterials(SpriteAtlas);
            SkillFxLayer.Texture(SlashSharpTex);
            SkillFxLayer.Texture(SlashHeavyTex);
            SkillFxLayer.Texture(SlashBlurTex);
            SkillFxLayer.Texture(WindShapeTex);
            SkillFxLayer.Texture(NoiseSharpTex);
            SkillFxLayer.Texture(NoiseSoftTex);
            SkillFxLayer.Texture(FogNoiseTex);
        }

        public static void EnsureAssets()
        {
            HookReload();
            if (unsealBackMesh == null)
                unsealBackMesh = BuildHorizontalArcBand("HassanEUnsealBack", radius: 2.28f, width: 1.02f, startDeg: 148f, sweepDeg: -332f, bankUp: 0.32f);
            if (unsealTalonMesh == null)
                unsealTalonMesh = BuildUnsealTripleTalonRing("HassanEUnsealTalons", outerRadius: 2.38f, startDeg: 148f, sweepDeg: -332f);
            if (unsealGroundRingMesh == null)
                unsealGroundRingMesh = BuildFlatGroundRing("HassanEUnsealGroundRing", radius: 2.05f, width: 0.72f);
            if (unsealBandageMesh == null)
                unsealBandageMesh = BuildBandageHelixMesh("HassanEUnsealBandage", r0: 0.28f, r1: 1.32f, startDeg: -30f, sweepDeg: 295f, y0: -0.18f, y1: 0.58f, width: 0.24f);
            if (clawBackMesh == null)
                clawBackMesh = BuildForwardClawBackingMesh("HassanEClawBack");
            if (clawTripleTalonMesh == null)
                clawTripleTalonMesh = BuildForwardTripleTalonMesh("HassanEClawTripleTalons");
            if (carveCrossSlashMesh == null)
                carveCrossSlashMesh = BuildLinearCutMesh("HassanECarveSlash", length: 1.88f, width: 0.38f, arch: 0.14f);
            if (siphonShortMesh == null)
                siphonShortMesh = BuildSiphonRibbonMesh("HassanESiphonShort", chordLen: 1.70f, archUp: 0.38f, archSide: 0.24f, width: 0.32f);
            if (siphonLongMesh == null)
                siphonLongMesh = BuildSiphonRibbonMesh("HassanESiphonLong", chordLen: 2.65f, archUp: 0.52f, archSide: 0.34f, width: 0.36f);
            if (shotgunFanBackMesh == null)
                shotgunFanBackMesh = BuildHorizontalArcBand("HassanEShotgunFanBack", radius: 1.40f, width: 0.84f, startDeg: -30f, sweepDeg: 60f, bankUp: 0.18f);
            if (shotgunFanBladeMesh == null)
                shotgunFanBladeMesh = BuildShotgunDoubleArcMesh("HassanEShotgunFanBlade");
            if (finisherBackMesh == null)
                finisherBackMesh = BuildFinisherCrescentBackMesh("HassanEFinisherBack");
            if (finisherTripleTalonMesh == null)
                finisherTripleTalonMesh = BuildFinisherTripleTalonMesh("HassanEFinisherTalons");
            if (finisherTripleGroundScarsMesh == null)
                finisherTripleGroundScarsMesh = BuildFinisherTripleGroundScarsMesh("HassanEFinisherGroundScars");
            if (stitchWrapMesh == null)
                stitchWrapMesh = BuildBandageHelixMesh("HassanEStitchWrap", r0: 0.96f, r1: 0.20f, startDeg: 220f, sweepDeg: -315f, y0: 0.34f, y1: -0.12f, width: 0.23f);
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
            ViewRuntimeUtils.DestroySafe(ref unsealBackMesh);
            ViewRuntimeUtils.DestroySafe(ref unsealTalonMesh);
            ViewRuntimeUtils.DestroySafe(ref unsealGroundRingMesh);
            ViewRuntimeUtils.DestroySafe(ref unsealBandageMesh);
            ViewRuntimeUtils.DestroySafe(ref clawBackMesh);
            ViewRuntimeUtils.DestroySafe(ref clawTripleTalonMesh);
            ViewRuntimeUtils.DestroySafe(ref carveCrossSlashMesh);
            ViewRuntimeUtils.DestroySafe(ref siphonShortMesh);
            ViewRuntimeUtils.DestroySafe(ref siphonLongMesh);
            ViewRuntimeUtils.DestroySafe(ref shotgunFanBackMesh);
            ViewRuntimeUtils.DestroySafe(ref shotgunFanBladeMesh);
            ViewRuntimeUtils.DestroySafe(ref finisherBackMesh);
            ViewRuntimeUtils.DestroySafe(ref finisherTripleTalonMesh);
            ViewRuntimeUtils.DestroySafe(ref finisherTripleGroundScarsMesh);
            ViewRuntimeUtils.DestroySafe(ref stitchWrapMesh);
        }

        // ── 1. E1 Unseal (3D Canted Shaytan Claw Sweep + Ground Shockwave + Torn Bandages) ──

        public static void EmitTransplantUnseal(
            SkillFxLayer layer,
            Vector3 casterPos,
            Vector3 armPos,
            Vector3 facingDir,
            float radiusMeters)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 fwd = new Vector3(facingDir.x, 0f, facingDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);
            // Slight 3D slash-plane cant matching atk_b01 (0.11..0.42s) right-high -> front -> left-low Shaytan whip!
            Quaternion cantedRot = baseRot * Quaternion.Euler(7f, 0f, -11f);
            Vector3 center = casterPos + Vector3.up * 0.98f;
            float targetR = radiusMeters > 0.5f ? radiusMeters : 2.65f;
            float grow = Mathf.Clamp(targetR / 2.38f - 1f, -0.15f, 0.35f) + 0.10f;
            float seed = Random.value * 9f;

            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var sharpSlash = SkillFxLayer.Texture(SlashSharpTex);
            var windShape = SkillFxLayer.Texture(WindShapeTex);
            var sharpNoise = SkillFxLayer.Texture(NoiseSharpTex);
            var fogNoise = SkillFxLayer.Texture(FogNoiseTex);

            // 1a. Grounded pavement shockwave ring expanding across the exact 2.65 m peel radius.
            float groundGrow = Mathf.Clamp(targetR / 2.05f - 1f, 0.05f, 0.48f);
            var groundRing = layer.Ribbon(unsealGroundRingMesh, SkillFxLayer.Anchor.World, 0.32f);
            ConfigureRibbon(
                groundRing, casterPos + Vector3.up * 0.06f, baseRot,
                pathLen: 12.9f, trailLen: 12.9f, headSpeed: 240f, headStops: true, growTo: groundGrow,
                windShape, fogNoise, GroundShockRamp, BloodCarmine,
                UnsealAge, UnsealErode, UnsealAlpha, intensity: 1.45f, cover: 0.90f, seed: seed + 0.6f);

            // 1b. Broad obsidian-ink ring backing at chest height so the cleave pops on bright sunlit concrete.
            var back = layer.Ribbon(unsealBackMesh, SkillFxLayer.Anchor.World, 0.34f);
            ConfigureRibbon(
                back, center, cantedRot,
                pathLen: 13.2f, trailLen: 10.6f, headSpeed: 195f, headStops: false, growTo: grow,
                heavySlash, fogNoise, ObsidianBackingRamp, BloodCarmine,
                UnsealAge, UnsealErode, UnsealAlpha, intensity: 1.48f, cover: 0.94f, seed: seed);

            // 1c. Concentric 3-talon Shaytan scarlet razor whip chasing around Hassan's body with staggered needle-tapered tails.
            var blade = layer.Ribbon(unsealTalonMesh, SkillFxLayer.Anchor.World, 0.34f);
            ConfigureRibbon(
                blade, center + Vector3.up * 0.03f, cantedRot,
                pathLen: 13.4f, trailLen: 8.6f, headSpeed: 190f, headStops: false, growTo: grow,
                sharpSlash, sharpNoise, ShaytanBladeRamp, EmberLipWhite,
                UnsealAge, UnsealErode, UnsealAlpha, intensity: 2.18f, cover: 0.60f, seed: seed + 1.4f);

            // 1d. Snapping linen bandage spiral bursting off the unsealed right arm.
            var bandage = layer.Ribbon(unsealBandageMesh, SkillFxLayer.Anchor.World, 0.34f);
            ConfigureRibbon(
                bandage, armPos, baseRot,
                pathLen: 4.1f, trailLen: 2.8f, headSpeed: 36f, headStops: false, growTo: 0.28f,
                windShape, sharpNoise, BandageSnapRamp, BandageMid,
                UnsealAge, UnsealErode, UnsealAlpha, intensity: 1.18f, cover: 0.78f, seed: seed + 2.7f);

            layer.Flash(armPos + Vector3.up * 0.14f, new Color(0.94f, 0.14f, 0.20f, 1f), 3.2f, 4.6f, 0.18f);

            // Crisp ruby seal-shatter spark on wrist_r (compact so Hassan's s03 silhouette stays crystal clear).
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = armPos,
                SizeFrom = Vector2.one * 0.64f,
                SizeTo = Vector2.one * 0.14f,
                Life = 0.15f,
                Roll = 24f,
                From = HotScarlet,
                To = BloodCarmine,
                Cover = 0.44f,
            });

            // Subtle torn linen scraps + radial cursed blood sparks around the 2.65 m perimeter.
            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + 0.4f + Random.Range(-0.25f, 0.25f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = (i & 1) == 0 ? SkillFxTile.Flake0 : SkillFxTile.Flake1,
                    Position = armPos + dir * 0.26f + Vector3.up * Random.Range(-0.06f, 0.20f),
                    Velocity = dir * Random.Range(4.2f, 6.8f) + Vector3.up * Random.Range(1.2f, 2.4f),
                    SizeFrom = new Vector2(0.17f, 0.08f),
                    SizeTo = new Vector2(0.06f, 0.03f),
                    Life = Random.Range(0.20f, 0.30f),
                    Drag = 4.8f,
                    Gravity = 4.2f,
                    Roll = Random.Range(0f, 360f),
                    Spin = Random.Range(-340f, 340f),
                    From = BandageMid,
                    To = ObsidianInk,
                    Cover = 0.72f,
                });
            }

            for (int i = 0; i < 16; i++)
            {
                float a = (i / 16f) * Mathf.PI * 2f + Random.Range(-0.14f, 0.14f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bool hot = (i % 3) != 0;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = center + radial * Random.Range(1.10f, 2.25f) + Vector3.up * Random.Range(-0.20f, 0.22f),
                    Velocity = radial * Random.Range(5.0f, 9.2f) + Vector3.up * Random.Range(0.5f, 1.9f),
                    SizeFrom = new Vector2(0.07f, 0.48f),
                    SizeTo = new Vector2(0.016f, 0.08f),
                    Life = Random.Range(0.16f, 0.28f),
                    Drag = 5.4f,
                    Stretch = true,
                    From = hot ? HotScarlet : BloodCarmine,
                    To = ObsidianInk,
                    Cover = hot ? 0.50f : 0.84f,
                });
            }
        }

        // ── 2. Active Stance (Full-Forearm Shaytan Breath + Live Bone Claw Wake) ──

        public static void StepActiveArmAura(
            SkillFxLayer layer,
            Vector3 wristPos,
            Vector3 heroFwd,
            float dt,
            ref float emitTimer,
            ref int pulseTick) =>
            StepActiveArmAura(layer, wristPos, wristPos, heroFwd, sprinting: false, dt, ref emitTimer, ref pulseTick);

        public static void StepActiveArmAura(
            SkillFxLayer layer,
            Vector3 forearmPos,
            Vector3 wristPos,
            Vector3 heroFwd,
            bool sprinting,
            float dt,
            ref float emitTimer,
            ref int pulseTick)
        {
            if (layer == null || dt <= 0f) return;

            const float Interval = 0.048f; // ~20.8 Hz controlled limb-wide micro-emission, 0 GC
            emitTimer -= dt;
            int guard = 0;
            while (emitTimer <= 0f && guard < 2)
            {
                emitTimer += Interval;
                guard++;
                pulseTick++;

                Vector3 back = heroFwd.sqrMagnitude > 1e-4f ? -heroFwd.normalized : Vector3.back;
                float limbT = Random.Range(0.20f, 1.0f);
                Vector3 samplePos = Vector3.Lerp(forearmPos, wristPos, limbT) + Random.insideUnitSphere * 0.08f;

                // Obsidian-charcoal shadow wisp hugging the elongated demonic forearm & claws.
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Smoke,
                    Position = samplePos,
                    Velocity = Vector3.up * Random.Range(0.60f, 1.15f) + back * Random.Range(0.35f, sprinting ? 1.35f : 0.70f),
                    SizeFrom = Vector2.one * Random.Range(0.24f, 0.34f),
                    SizeTo = Vector2.one * Random.Range(0.42f, 0.56f),
                    Life = Random.Range(0.20f, 0.28f),
                    Drag = 4.2f,
                    Roll = Random.Range(0f, 360f),
                    Spin = Random.Range(-105f, 105f),
                    From = CoagulatedDark * new Color(1f, 1f, 1f, 0.76f),
                    To = ObsidianInk * new Color(1f, 1f, 1f, 0f),
                    Cover = 0.88f,
                });

                // Searing arterial vein ember curling off the Shaytan talons.
                Vector3 sparkVel = Vector3.up * Random.Range(1.2f, 2.4f)
                    + Random.onUnitSphere * 0.90f
                    + back * (sprinting ? 1.65f : 0.50f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = Vector3.Lerp(forearmPos, wristPos, Random.Range(0.45f, 1.05f)) + Random.insideUnitSphere * 0.07f,
                    Velocity = sparkVel,
                    SizeFrom = new Vector2(0.052f, sprinting ? 0.34f : 0.25f),
                    SizeTo = new Vector2(0.014f, 0.045f),
                    Life = Random.Range(0.16f, 0.23f),
                    Drag = 5.0f,
                    Stretch = true,
                    From = (pulseTick & 1) == 0 ? HotScarlet : BloodCarmine,
                    To = CursedRuby,
                    Cover = 0.46f,
                });

                // Periodic arterial knuckle pulse (~5 Hz) so players read the active Shaytan arm instantly at 15 m.
                if ((pulseTick & 3) == 0)
                {
                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = SkillFxTile.Star,
                        Position = wristPos + Vector3.up * 0.04f,
                        Velocity = Vector3.up * 0.35f,
                        SizeFrom = Vector2.one * 0.38f,
                        SizeTo = Vector2.one * 0.08f,
                        Life = 0.13f,
                        Roll = (pulseTick * 37) % 360,
                        From = HotScarlet,
                        To = BloodCarmine,
                        Cover = 0.38f,
                    });
                }
            }
        }

        /// <summary>
        /// Emits razor-sharp triple crimson-obsidian talon streaks along the live world-space curve traced by
        /// <c>wrist_r</c> during active Shaytan swings (<c>E1</c>, basic claw swings, and <c>E2</c> overhead slam).
        /// </summary>
        public static void StepLiveClawSwing(
            SkillFxLayer layer,
            Vector3 wristPos,
            Vector3 heroRight,
            bool active,
            float dt,
            ref bool hasPrevPos,
            ref Vector3 prevWristPos)
        {
            if (!active || layer == null)
            {
                hasPrevPos = false;
                return;
            }
            if (!hasPrevPos)
            {
                prevWristPos = wristPos;
                hasPrevPos = true;
                return;
            }
            if (dt <= 1e-5f) return;

            Vector3 delta = wristPos - prevWristPos;
            float dist = delta.magnitude;
            prevWristPos = wristPos;

            if (dist < 0.045f || dist > 2.60f) return;

            Vector3 dir = delta / dist;
            Vector3 spreadAxis = Vector3.Cross(dir, heroRight.sqrMagnitude > 1e-4f ? heroRight : Vector3.right);
            if (spreadAxis.sqrMagnitude < 1e-4f) spreadAxis = Vector3.up;
            else spreadAxis.Normalize();

            float streakLen = Mathf.Clamp(dist * 2.15f, 0.30f, 0.92f);
            Vector3 trailVel = dir * Mathf.Clamp(dist / Mathf.Max(0.008f, dt) * 0.24f, 1.5f, 7.5f);

            for (int talon = -1; talon <= 1; talon++)
            {
                Vector3 pos = wristPos - delta * 0.35f + spreadAxis * (talon * 0.105f);
                bool center = talon == 0;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = pos,
                    Velocity = trailVel,
                    SizeFrom = new Vector2(center ? 0.078f : 0.058f, streakLen),
                    SizeTo = new Vector2(0.016f, streakLen * 0.25f),
                    Life = 0.13f,
                    Drag = 6.5f,
                    Stretch = true,
                    From = center ? EmberLipWhite : HotScarlet,
                    To = BloodCarmine,
                    Cover = center ? 0.42f : 0.62f,
                });
            }
        }

        // ── 3. Shaytan Claw Swing Whoosh & Impact Slash (Forehand vs Backhand Synced!) ──

        public static void EmitShaytanSwingWhoosh(
            SkillFxLayer layer,
            Vector3 attackerPos,
            Vector3 armPos,
            Vector3 forwardDir,
            bool backhand)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 fwd = new Vector3(forwardDir.x, 0f, forwardDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            // Forehand (atk_b02 0.54..0.88s) sweeps Right-High -> Left-Low (-14° roll);
            // Backhand (atk_b02 0.96..1.32s) flips 180° to sweep Left-Low -> Right-High (162° roll)!
            float rollDeg = backhand ? 162f : -14f;
            Quaternion slashRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
            Vector3 origin = new Vector3(attackerPos.x, Mathf.Clamp(armPos.y, attackerPos.y + 0.65f, attackerPos.y + 1.25f), attackerPos.z);
            float seed = Random.value * 9f;

            var back = layer.Ribbon(clawBackMesh, SkillFxLayer.Anchor.World, 0.21f);
            ConfigureRibbon(
                back, origin, slashRot,
                pathLen: 2.75f, trailLen: 2.10f, headSpeed: 46f, headStops: false, growTo: 0.04f,
                SkillFxLayer.Texture(SlashHeavyTex), SkillFxLayer.Texture(FogNoiseTex),
                ObsidianBackingRamp, BloodCarmine, WhooshAge, WhooshErode, WhooshAlpha,
                intensity: 1.18f, cover: 0.86f, seed: seed);

            var talons = layer.Ribbon(clawTripleTalonMesh, SkillFxLayer.Anchor.World, 0.20f);
            ConfigureRibbon(
                talons, origin, slashRot,
                pathLen: 2.95f, trailLen: 2.25f, headSpeed: 50f, headStops: false, growTo: 0.04f,
                SkillFxLayer.Texture(SlashSharpTex), SkillFxLayer.Texture(NoiseSharpTex),
                ShaytanBladeRamp, EmberLipWhite, WhooshAge, WhooshErode, WhooshAlpha,
                intensity: 1.75f, cover: 0.52f, seed: seed + 1.3f);
        }

        public static void EmitShaytanClawSlash(
            SkillFxLayer layer,
            Vector3 attackerPos,
            Vector3 armPos,
            Vector3 hitWorldPos,
            bool backhand)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 flatDelta = hitWorldPos - attackerPos;
            flatDelta.y = 0f;
            Vector3 dir = flatDelta.sqrMagnitude > 1e-4f ? flatDelta.normalized : Vector3.forward;
            float rollDeg = backhand ? 162f : -14f;
            Quaternion slashRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
            Vector3 origin = new Vector3(attackerPos.x, Mathf.Lerp(armPos.y, hitWorldPos.y, 0.58f), attackerPos.z);
            float seed = Random.value * 9f;

            var back = layer.Ribbon(clawBackMesh, SkillFxLayer.Anchor.World, 0.28f);
            ConfigureRibbon(
                back, origin, slashRot,
                pathLen: 2.75f, trailLen: 2.25f, headSpeed: 52f, headStops: false, growTo: 0.10f,
                SkillFxLayer.Texture(SlashHeavyTex), SkillFxLayer.Texture(FogNoiseTex),
                ObsidianBackingRamp, BloodCarmine, ClawAge, ClawErode, ClawAlpha,
                intensity: 1.46f, cover: 0.92f, seed: seed);

            var talons = layer.Ribbon(clawTripleTalonMesh, SkillFxLayer.Anchor.World, 0.27f);
            ConfigureRibbon(
                talons, origin, slashRot,
                pathLen: 2.95f, trailLen: 2.40f, headSpeed: 56f, headStops: false, growTo: 0.10f,
                SkillFxLayer.Texture(SlashSharpTex), SkillFxLayer.Texture(NoiseSharpTex),
                ShaytanBladeRamp, EmberLipWhite, ClawAge, ClawErode, ClawAlpha,
                intensity: 2.25f, cover: 0.60f, seed: seed + 1.6f);

            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Cross,
                Position = hitWorldPos + Vector3.up * 0.06f,
                SizeFrom = new Vector2(0.92f, 0.22f),
                SizeTo = new Vector2(1.65f, 0.07f),
                Life = 0.15f,
                Roll = backhand ? 18f : -18f,
                From = HotScarlet,
                To = BloodCarmine,
                Cover = 0.56f,
            });

            Vector3 slashTangent = slashRot * Vector3.left;
            for (int i = 0; i < 8; i++)
            {
                Vector3 vel = (slashTangent * Random.Range(2.8f, 6.0f) + dir * Random.Range(1.6f, 4.2f))
                    + Random.insideUnitSphere * 1.4f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = hitWorldPos + Random.insideUnitSphere * 0.16f,
                    Velocity = vel,
                    SizeFrom = new Vector2(0.07f, 0.38f),
                    SizeTo = new Vector2(0.016f, 0.06f),
                    Life = Random.Range(0.15f, 0.24f),
                    Drag = 5.2f,
                    Stretch = true,
                    From = (i & 1) == 0 ? HotScarlet : BloodCarmine,
                    To = ObsidianInk,
                    Cover = 0.62f,
                });
            }
        }

        // ── 4. TransplantClawCarve (Surgical Poison Rupture + 3D Curved Vampiric Siphon Ribbon) ──

        public static void EmitTransplantClawCarve(
            SkillFxLayer layer,
            Vector3 victimChestPos,
            Vector3 hassanArmPos,
            bool hassanVisible)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 toHassan = hassanArmPos - victimChestPos;
            Vector3 flatFace = new Vector3(toHassan.x, 0f, toHassan.z);
            Quaternion faceRot = flatFace.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(flatFace.normalized, Vector3.up)
                : Quaternion.identity;
            float seed = Random.value * 9f;

            var sharpSlash = SkillFxLayer.Texture(SlashSharpTex);
            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var sharpNoise = SkillFxLayer.Texture(NoiseSharpTex);

            // 4a. Intersecting surgical X-cut ribbons ripping accumulated poison out of the victim's chest.
            for (int arm = -1; arm <= 1; arm += 2)
            {
                Quaternion xRot = faceRot * Quaternion.Euler(arm * 38f, 90f, 0f);
                Vector3 cutStart = victimChestPos - (xRot * Vector3.forward) * 0.94f;

                var back = layer.Ribbon(carveCrossSlashMesh, SkillFxLayer.Anchor.World, 0.26f);
                ConfigureRibbon(
                    back, cutStart, xRot,
                    pathLen: 1.88f, trailLen: 1.88f, headSpeed: 34f, headStops: true, growTo: 0.10f,
                    sharpSlash, sharpNoise, ObsidianBackingRamp, BloodCarmine,
                    ClawAge, ClawErode, ClawAlpha, intensity: 1.45f, cover: 0.92f, seed: seed + arm);

                var blade = layer.Ribbon(carveCrossSlashMesh, SkillFxLayer.Anchor.World, 0.24f);
                ConfigureRibbon(
                    blade, cutStart, xRot,
                    pathLen: 1.88f, trailLen: 1.88f, headSpeed: 36f, headStops: true, growTo: 0.12f,
                    sharpSlash, sharpNoise, ShaytanBladeRamp, EmberLipWhite,
                    ClawAge, ClawErode, ClawAlpha, intensity: 2.28f, cover: 0.56f, seed: seed + 2.2f + arm);
            }

            // Compact crimson-scarlet surgical cross glint + extracted dark-emerald toxin burst.
            for (int arm = -1; arm <= 1; arm += 2)
            {
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Cross,
                    Position = victimChestPos,
                    SizeFrom = new Vector2(0.96f, 0.22f),
                    SizeTo = new Vector2(1.80f, 0.07f),
                    Life = 0.17f,
                    Roll = arm * 40f,
                    From = HotScarlet,
                    To = BloodCarmine,
                    Cover = 0.58f,
                });
            }

            for (int i = 0; i < 14; i++)
            {
                bool toxin = (i % 3) == 0;
                Vector3 v = Random.onUnitSphere * Random.Range(4.0f, 8.0f);
                v.y = Mathf.Abs(v.y) * 0.65f + 0.85f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = victimChestPos + v.normalized * 0.18f,
                    Velocity = v,
                    SizeFrom = new Vector2(0.085f, 0.40f),
                    SizeTo = new Vector2(0.018f, 0.06f),
                    Life = Random.Range(0.16f, 0.26f),
                    Drag = 5.0f,
                    Gravity = 3.8f,
                    Stretch = true,
                    From = toxin ? ToxinBurst : HotScarlet,
                    To = toxin ? ToxinDeep : CoagulatedDark,
                    Cover = toxin ? 0.58f : 0.74f,
                });
            }

            // 4b. True 3D Curved Vampiric Blood-Siphon Ribbon whipping from the wound straight into Hassan's wrist_r!
            float dist = toHassan.magnitude;
            if (hassanVisible && dist >= 0.35f && dist <= 9.5f)
            {
                Vector3 dir = toHassan / dist;
                Quaternion siphonRot = Quaternion.LookRotation(dir, Vector3.up);
                bool useLong = dist > 2.15f;
                Mesh siphonMesh = useLong ? siphonLongMesh : siphonShortMesh;
                float meshChord = useLong ? 2.65f : 1.70f;
                float pathLen = useLong ? 2.95f : 1.92f;
                // Anchor so the siphon ribbon's tip lands right inside Hassan's Shaytan palm!
                Vector3 siphonOrigin = hassanArmPos - dir * Mathf.Min(dist, meshChord);

                var sBack = layer.Ribbon(siphonMesh, SkillFxLayer.Anchor.World, 0.26f);
                ConfigureRibbon(
                    sBack, siphonOrigin, siphonRot,
                    pathLen: pathLen, trailLen: pathLen, headSpeed: pathLen / 0.055f, headStops: true, growTo: 0.05f,
                    heavySlash, sharpNoise, ObsidianBackingRamp, BloodCarmine,
                    SiphonAge, SiphonErode, SiphonAlpha, intensity: 1.45f, cover: 0.92f, seed: seed + 4.1f);

                var sCore = layer.Ribbon(siphonMesh, SkillFxLayer.Anchor.World, 0.25f);
                ConfigureRibbon(
                    sCore, siphonOrigin + Vector3.up * 0.02f, siphonRot,
                    pathLen: pathLen, trailLen: pathLen, headSpeed: pathLen / 0.050f, headStops: true, growTo: 0.05f,
                    sharpSlash, sharpNoise, VampiricSiphonRamp, EmberLipWhite,
                    SiphonAge, SiphonErode, SiphonAlpha, intensity: 2.25f, cover: 0.56f, seed: seed + 5.3f);

                // Accompanying high-velocity blood droplets + emerald toxin motes sucked into Hassan's hand.
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                else side.Normalize();

                for (int i = 0; i < 8; i++)
                {
                    float f = i / 7f;
                    float arch = Mathf.Sin(f * Mathf.PI) * Mathf.Clamp(dist * 0.18f, 0.16f, 0.48f);
                    Vector3 startPos = Vector3.Lerp(victimChestPos, hassanArmPos, f * 0.45f)
                        + Vector3.up * arch
                        + side * (arch * 0.42f);
                    float travelLife = Mathf.Lerp(0.16f, 0.10f, f);
                    bool emerald = (i % 4) == 2;

                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = SkillFxTile.Dot,
                        Position = startPos,
                        Velocity = (hassanArmPos - startPos) / travelLife,
                        Delay = i * 0.011f,
                        SizeFrom = new Vector2(0.085f, Mathf.Clamp(dist * 0.28f, 0.40f, 0.80f)),
                        SizeTo = new Vector2(0.024f, 0.14f),
                        Life = travelLife,
                        Stretch = true,
                        From = emerald ? ToxinBurst : HotScarlet,
                        To = emerald ? ToxinDeep : BloodCarmine,
                        Cover = 0.50f,
                    });
                }

                // Unmistakable crimson flesh-stitch heal pulse on Hassan's Shaytan palm when the siphon arrives!
                layer.Flash(hassanArmPos, new Color(0.95f, 0.16f, 0.24f, 1f), 2.8f, 3.8f, 0.18f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = hassanArmPos,
                    Delay = 0.09f,
                    SizeFrom = Vector2.one * 1.05f,
                    SizeTo = Vector2.one * 0.18f,
                    Life = 0.16f,
                    Roll = 45f,
                    From = EmberLipWhite,
                    To = HotScarlet,
                    Cover = 0.40f,
                });
            }
        }

        // ── 5. TransplantShotgunThrow (Left-Hand ~60° Steel-Crimson Fan) ─────

        public static void EmitTransplantShotgunThrow(SkillFxLayer layer, Vector3 leftHandPos, Vector3 aimDir)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 fwd = new Vector3(aimDir.x, 0f, aimDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 anchor = leftHandPos - fwd * 0.35f;
            float seed = Random.value * 9f;

            var back = layer.Ribbon(shotgunFanBackMesh, SkillFxLayer.Anchor.World, 0.22f);
            ConfigureRibbon(
                back, anchor, rot,
                pathLen: 1.48f, trailLen: 1.48f, headSpeed: 20f, headStops: true, growTo: 0.15f,
                SkillFxLayer.Texture(SlashBlurTex), SkillFxLayer.Texture(NoiseSoftTex),
                ObsidianBackingRamp, DarkSteel, FanAge, FanErode, FanAlpha,
                intensity: 1.40f, cover: 0.88f, seed: seed);

            var blade = layer.Ribbon(shotgunFanBladeMesh, SkillFxLayer.Anchor.World, 0.20f);
            ConfigureRibbon(
                blade, anchor + Vector3.up * 0.03f, rot,
                pathLen: 1.60f, trailLen: 1.60f, headSpeed: 22f, headStops: true, growTo: 0.17f,
                SkillFxLayer.Texture(SlashSharpTex), SkillFxLayer.Texture(NoiseSharpTex),
                ShotgunSteelCrimsonRamp, EmberLipWhite, FanAge, FanErode, FanAlpha,
                intensity: 2.15f, cover: 0.56f, seed: seed + 1.7f);

            for (int lane = -1; lane <= 1; lane++)
            {
                Vector3 laneDir = Quaternion.Euler(0f, lane * 13f, 0f) * fwd;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = leftHandPos + laneDir * 0.26f,
                    Velocity = laneDir * 2.8f,
                    SizeFrom = new Vector2(0.48f, 0.25f),
                    SizeTo = new Vector2(0.10f, 0.06f),
                    Life = 0.11f,
                    Roll = lane * 13f,
                    From = lane == 0 ? EmberLipWhite : DarkSteel,
                    To = BloodCarmine,
                    Cover = 0.35f,
                });
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = leftHandPos + laneDir * 0.18f,
                    Velocity = laneDir * Random.Range(6.4f, 9.0f),
                    SizeFrom = new Vector2(0.058f, 0.38f),
                    SizeTo = new Vector2(0.014f, 0.05f),
                    Life = 0.13f,
                    Drag = 5.5f,
                    Stretch = true,
                    From = HotScarlet,
                    To = SlateSteel,
                    Cover = 0.44f,
                });
            }
        }

        // ── 6. E2 Ragged Stitch Overhead Coil, Guillotine Finisher & Arm Re-Stitching ──

        public static void EmitFinisherCoilFlash(SkillFxLayer layer, Vector3 armPos, Vector3 aimDir)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 fwd = new Vector3(aimDir.x, 0f, aimDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;

            layer.Flash(armPos + Vector3.up * 0.35f, new Color(0.95f, 0.15f, 0.22f, 1f), 2.6f, 4.0f, 0.15f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = armPos + Vector3.up * 0.25f,
                Velocity = Vector3.up * 2.2f,
                SizeFrom = Vector2.one * 1.15f,
                SizeTo = Vector2.one * 0.22f,
                Life = 0.15f,
                Roll = 32f,
                From = EmberLipWhite,
                To = HotScarlet,
                Cover = 0.40f,
            });

            for (int i = 0; i < 6; i++)
            {
                Vector3 v = Vector3.up * Random.Range(2.8f, 5.2f) + fwd * Random.Range(-0.8f, 1.4f) + Random.insideUnitSphere * 1.2f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = armPos + Random.insideUnitSphere * 0.14f,
                    Velocity = v,
                    SizeFrom = new Vector2(0.065f, 0.38f),
                    SizeTo = new Vector2(0.016f, 0.06f),
                    Life = 0.14f,
                    Drag = 4.5f,
                    Stretch = true,
                    From = HotScarlet,
                    To = BloodCarmine,
                    Cover = 0.50f,
                });
            }
        }

        public static void EmitTransplantFinisherSlash(
            SkillFxLayer layer,
            Vector3 casterPos,
            Vector3 impactWorldPos,
            Vector3 forwardDir)
        {
            if (layer == null) return;
            EnsureAssets();

            Vector3 fwd = new Vector3(forwardDir.x, 0f, forwardDir.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            // Anchor at chest pivot (y=1.18m, +0.65m forward) and cant 34° diagonally through the strike center
            // so the towering overhead-to-pavement 3-talon guillotine crescent reads unmistakably at 15 m gameplay zoom!
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion slashRot = rot * Quaternion.Euler(0f, 0f, -34f);
            Vector3 crescentPivot = casterPos + Vector3.up * 1.18f + fwd * 0.65f;
            float seed = Random.value * 9f;

            var heavySlash = SkillFxLayer.Texture(SlashHeavyTex);
            var sharpSlash = SkillFxLayer.Texture(SlashSharpTex);
            var sharpNoise = SkillFxLayer.Texture(NoiseSharpTex);
            var fogNoise = SkillFxLayer.Texture(FogNoiseTex);

            var back = layer.Ribbon(finisherBackMesh, SkillFxLayer.Anchor.World, 0.38f);
            ConfigureRibbon(
                back, crescentPivot, slashRot,
                pathLen: 4.35f, trailLen: 4.35f, headSpeed: 54f, headStops: true, growTo: 0.12f,
                heavySlash, fogNoise, ObsidianBackingRamp, BloodCarmine,
                FinisherAge, FinisherErode, FinisherAlpha, intensity: 1.58f, cover: 0.94f, seed: seed);

            var talons = layer.Ribbon(finisherTripleTalonMesh, SkillFxLayer.Anchor.World, 0.36f);
            ConfigureRibbon(
                talons, crescentPivot, slashRot,
                pathLen: 4.50f, trailLen: 4.50f, headSpeed: 58f, headStops: true, growTo: 0.12f,
                sharpSlash, sharpNoise, ShaytanBladeRamp, EmberLipWhite,
                FinisherAge, FinisherErode, FinisherAlpha, intensity: 2.38f, cover: 0.62f, seed: seed + 1.5f);

            // Three parallel glowing crimson claw gouges raked across the street pavement!
            Vector3 scarOrigin = casterPos + fwd * 0.42f + Vector3.up * 0.07f;
            var scarsBack = layer.Ribbon(finisherTripleGroundScarsMesh, SkillFxLayer.Anchor.World, 0.38f);
            ConfigureRibbon(
                scarsBack, scarOrigin, rot,
                pathLen: 2.55f, trailLen: 2.55f, headSpeed: 46f, headStops: true, growTo: 0.08f,
                heavySlash, fogNoise, ObsidianBackingRamp, BloodCarmine,
                FinisherAge, FinisherErode, FinisherAlpha, intensity: 1.50f, cover: 0.94f, seed: seed + 2.4f);

            var scarsGlow = layer.Ribbon(finisherTripleGroundScarsMesh, SkillFxLayer.Anchor.World, 0.36f);
            ConfigureRibbon(
                scarsGlow, scarOrigin + Vector3.up * 0.015f, rot,
                pathLen: 2.55f, trailLen: 2.55f, headSpeed: 48f, headStops: true, growTo: 0.06f,
                sharpSlash, sharpNoise, ShaytanBladeRamp, EmberLipWhite,
                FinisherAge, FinisherErode, FinisherAlpha, intensity: 2.15f, cover: 0.64f, seed: seed + 3.1f);

            Vector3 hitCenter = impactWorldPos + Vector3.up * 0.75f;
            layer.Flash(hitCenter, new Color(0.95f, 0.15f, 0.24f, 1f), 4.6f, 5.4f, 0.20f);

            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Cross,
                Position = hitCenter,
                SizeFrom = new Vector2(1.22f, 0.28f),
                SizeTo = new Vector2(2.25f, 0.09f),
                Life = 0.19f,
                Roll = -36f,
                From = HotScarlet,
                To = BloodCarmine,
                Cover = 0.60f,
            });
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Star,
                Position = hitCenter,
                SizeFrom = Vector2.one * 0.85f,
                SizeTo = Vector2.one * 0.18f,
                Life = 0.16f,
                Roll = 22f,
                From = HotScarlet,
                To = BloodCarmine,
                Cover = 0.44f,
            });

            // Forward crimson rupture sparks + backward push-off dust/bandage streaks as Hassan vaults into his backhop.
            for (int i = 0; i < 16; i++)
            {
                bool backhopWake = i >= 10;
                Vector3 basePos = backhopWake
                    ? casterPos + Vector3.up * Random.Range(0.16f, 0.72f)
                    : hitCenter + Random.insideUnitSphere * 0.24f;
                Vector3 vel = backhopWake
                    ? (-fwd * Random.Range(5.4f, 9.0f) + Random.insideUnitSphere * 1.4f + Vector3.up * 0.9f)
                    : (fwd * Random.Range(2.8f, 7.6f) + Random.onUnitSphere * 3.4f + Vector3.up * 1.8f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = basePos,
                    Velocity = vel,
                    SizeFrom = new Vector2(0.08f, 0.52f),
                    SizeTo = new Vector2(0.018f, 0.08f),
                    Life = Random.Range(0.18f, 0.28f),
                    Drag = 5.0f,
                    Stretch = true,
                    From = backhopWake ? BandageLit : ((i & 1) == 0 ? HotScarlet : BloodCarmine),
                    To = ObsidianInk,
                    Cover = backhopWake ? 0.58f : 0.65f,
                });
            }
        }

        public static void EmitTransplantStitchEnd(
            SkillFxLayer layer,
            Vector3 casterPos,
            Vector3 armPos,
            Quaternion casterRot)
        {
            if (layer == null) return;
            EnsureAssets();

            float seed = Random.value * 9f;
            var wrap = layer.Ribbon(stitchWrapMesh, SkillFxLayer.Anchor.World, 0.30f);
            ConfigureRibbon(
                wrap, armPos, casterRot,
                pathLen: 3.15f, trailLen: 2.65f, headSpeed: 30f, headStops: false, growTo: -0.20f,
                SkillFxLayer.Texture(WindShapeTex), SkillFxLayer.Texture(NoiseSharpTex),
                BandageSnapRamp, BandageLit, ClawAge, ClawErode, ClawAlpha,
                intensity: 1.42f, cover: 0.90f, seed: seed);

            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Cross,
                Position = armPos,
                SizeFrom = new Vector2(0.92f, 0.26f),
                SizeTo = new Vector2(0.18f, 0.06f),
                Life = 0.16f,
                Roll = 28f,
                From = BandageLit,
                To = CursedRuby,
                Cover = 0.64f,
            });

            for (int i = 0; i < 7; i++)
            {
                float a = (i / 7f) * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(a), Random.Range(-0.18f, 0.28f), Mathf.Sin(a)) * 0.62f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = armPos + offset,
                    Velocity = -offset / 0.14f,
                    SizeFrom = new Vector2(0.058f, 0.34f),
                    SizeTo = new Vector2(0.02f, 0.08f),
                    Life = 0.15f,
                    Stretch = true,
                    From = BandageLit,
                    To = BandageShade,
                    Cover = 0.80f,
                });
            }
        }

        // ── Shared Ribbon Config & SkillFxLayer.AddBand Mesh Builders ────────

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
            r.ShapeRect = new Vector4(0f, 1f, 0.04f, 0.96f);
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

        static Mesh BuildFlatGroundRing(string name, float radius, float width)
        {
            const int n = 40;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            const float sweepDeg = -345f;
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * radius;

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float rad = (170f + sweepDeg * f) * Mathf.Deg2Rad;
                float taper = Mathf.Lerp(0.08f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.55f));
                float hw = width * 0.5f * taper;
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 center = radial * radius;
                inner[i] = center - radial * (hw * 1.15f);
                outer[i] = center + radial * (hw * 0.85f) + Vector3.up * 0.03f;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildHorizontalArcBand(string name, float radius, float width, float startDeg, float sweepDeg, float bankUp)
        {
            const int n = 36;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * radius;

            FillHorizontalArcEdges(inner, outer, radius, width, startDeg, sweepDeg, yOffset: 0f, bankUp);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildUnsealTripleTalonRing(string name, float outerRadius, float startDeg, float sweepDeg)
        {
            const int n = 38;
            var v = new List<Vector3>(n * 15);
            var uv = new List<Vector2>(n * 15);
            var uv1 = new List<Vector2>(n * 15);
            var tris = new List<int>((n - 1) * 72);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * outerRadius;

            FillHorizontalArcEdges(inner, outer, outerRadius, width: 0.38f, startDeg: startDeg + 12f, sweepDeg: sweepDeg + 10f, yOffset: 0.08f, bankUp: 0.28f, tiltWave: 0.10f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.00f);

            FillHorizontalArcEdges(inner, outer, outerRadius - 0.27f, width: 0.27f, startDeg: startDeg - 14f, sweepDeg: sweepDeg + 26f, yOffset: 0.00f, bankUp: 0.24f, tiltWave: -0.07f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.24f);

            FillHorizontalArcEdges(inner, outer, outerRadius - 0.52f, width: 0.21f, startDeg: startDeg - 40f, sweepDeg: sweepDeg + 44f, yOffset: -0.08f, bankUp: 0.20f, tiltWave: 0.08f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.48f);

            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static void FillHorizontalArcEdges(
            Vector3[] inner,
            Vector3[] outer,
            float radius,
            float width,
            float startDeg,
            float sweepDeg,
            float yOffset,
            float bankUp,
            float tiltWave = 0f)
        {
            int n = inner.Length;
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float rad = (startDeg + sweepDeg * f) * Mathf.Deg2Rad;
                float taper = Mathf.Lerp(0.01f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.92f));
                float hw = width * 0.5f * taper;
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                float waveY = tiltWave * Mathf.Sin(f * Mathf.PI * 2f);
                Vector3 center = radial * radius + Vector3.up * (yOffset + waveY);
                Vector3 span = (radial + Vector3.up * bankUp).normalized * hw;
                inner[i] = center - span * 1.15f;
                outer[i] = center + span * 0.85f;
            }
        }

        static Mesh BuildShotgunDoubleArcMesh(string name)
        {
            const int n = 22;
            var v = new List<Vector3>(n * 10);
            var uv = new List<Vector2>(n * 10);
            var uv1 = new List<Vector2>(n * 10);
            var tris = new List<int>((n - 1) * 48);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            const float pathLen = 1.60f;

            FillHorizontalArcEdges(inner, outer, radius: 1.52f, width: 0.44f, startDeg: -30f, sweepDeg: 60f, yOffset: 0.02f, bankUp: 0.16f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.00f);

            FillHorizontalArcEdges(inner, outer, radius: 1.16f, width: 0.28f, startDeg: -27f, sweepDeg: 54f, yOffset: -0.02f, bankUp: 0.14f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.12f);

            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildForwardClawBackingMesh(string name)
        {
            const int n = 22;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];

            FillForwardClawArc(inner, outer, radius: 1.66f, width: 0.84f, yPlaneOffset: 0f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length: 2.75f);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildForwardTripleTalonMesh(string name)
        {
            const int n = 22;
            var v = new List<Vector3>(n * 15);
            var uv = new List<Vector2>(n * 15);
            var uv1 = new List<Vector2>(n * 15);
            var tris = new List<int>((n - 1) * 72);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            const float pathLen = 2.95f;

            FillForwardClawArc(inner, outer, radius: 1.82f, width: 0.24f, yPlaneOffset: +0.21f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.04f);

            FillForwardClawArc(inner, outer, radius: 1.96f, width: 0.30f, yPlaneOffset: 0.00f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.00f);

            FillForwardClawArc(inner, outer, radius: 1.70f, width: 0.24f, yPlaneOffset: -0.21f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.10f);

            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static void FillForwardClawArc(Vector3[] inner, Vector3[] outer, float radius, float width, float yPlaneOffset)
        {
            int n = inner.Length;
            Vector3 pivot = new Vector3(0f, yPlaneOffset, 0.28f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float deg = Mathf.Lerp(54f, -54f, f);
                float rad = deg * Mathf.Deg2Rad;
                float taper = Mathf.Lerp(0.02f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.65f));
                float hw = width * 0.5f * taper;
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 center = pivot + radial * radius;
                Vector3 span = (radial * 0.86f + Vector3.up * 0.51f).normalized * hw;
                inner[i] = center - span * 1.20f;
                outer[i] = center + span * 0.80f;
            }
        }

        static Mesh BuildSiphonRibbonMesh(string name, float chordLen, float archUp, float archSide, float width)
        {
            const int n = 20;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = chordLen * 1.12f;

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float env = Mathf.Sin(f * Mathf.PI);
                float hw = width * 0.36f * Mathf.Lerp(0.01f, 1.0f, Mathf.Pow(Mathf.Max(0f, env), 0.90f));
                Vector3 center = new Vector3(env * archSide, env * archUp, f * chordLen);
                Vector3 span = (Vector3.up * 0.72f + Vector3.right * 0.69f).normalized * hw;
                inner[i] = center - span;
                outer[i] = center + span;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildFinisherCrescentBackMesh(string name)
        {
            const int n = 28;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];

            FillVerticalCrescentArc(inner, outer, radius: 2.12f, width: 1.28f, xOffset: 0f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length: 4.35f);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildFinisherTripleTalonMesh(string name)
        {
            const int n = 28;
            var v = new List<Vector3>(n * 15);
            var uv = new List<Vector2>(n * 15);
            var uv1 = new List<Vector2>(n * 15);
            var tris = new List<int>((n - 1) * 72);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            const float pathLen = 4.50f;

            FillVerticalCrescentArc(inner, outer, radius: 2.26f, width: 0.46f, xOffset: 0.00f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.00f);

            FillVerticalCrescentArc(inner, outer, radius: 2.06f, width: 0.34f, xOffset: -0.29f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.10f);

            FillVerticalCrescentArc(inner, outer, radius: 2.00f, width: 0.34f, xOffset: +0.29f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen, lag: 0.16f);

            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static void FillVerticalCrescentArc(Vector3[] inner, Vector3[] outer, float radius, float width, float xOffset)
        {
            int n = inner.Length;
            Vector3 pivot = new Vector3(xOffset, 0f, 0f);
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float pitchRad = Mathf.Lerp(82f, -42f, f) * Mathf.Deg2Rad;
                float taper = Mathf.Lerp(0.015f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.78f));
                float hw = width * 0.5f * taper;
                Vector3 radial = new Vector3(0f, Mathf.Sin(pitchRad), Mathf.Cos(pitchRad));
                Vector3 center = pivot + radial * radius;
                Vector3 span = (radial * 0.72f + Vector3.right * 0.69f).normalized * hw;
                inner[i] = center - span * 1.20f;
                outer[i] = center + span * 0.80f;
            }
        }

        static Mesh BuildFinisherTripleGroundScarsMesh(string name)
        {
            const int n = 18;
            var v = new List<Vector3>(n * 15);
            var uv = new List<Vector2>(n * 15);
            var uv1 = new List<Vector2>(n * 15);
            var tris = new List<int>((n - 1) * 72);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            const float length = 2.55f;

            FillGroundScarLane(inner, outer, length, width: 0.30f, xStart: 0.00f, xEnd: -0.10f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag: 0.00f);

            FillGroundScarLane(inner, outer, length * 0.94f, width: 0.22f, xStart: -0.26f, xEnd: -0.44f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag: 0.08f);

            FillGroundScarLane(inner, outer, length * 0.92f, width: 0.22f, xStart: +0.26f, xEnd: +0.20f);
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length, lag: 0.12f);

            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static void FillGroundScarLane(Vector3[] inner, Vector3[] outer, float length, float width, float xStart, float xEnd)
        {
            int n = inner.Length;
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float taper = Mathf.Lerp(0.04f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.58f));
                float hw = width * 0.5f * taper;
                Vector3 center = new Vector3(Mathf.Lerp(xStart, xEnd, f), 0f, f * length);
                inner[i] = center - Vector3.right * hw;
                outer[i] = center + Vector3.right * hw + Vector3.up * 0.02f;
            }
        }

        static Mesh BuildLinearCutMesh(string name, float length, float width, float arch)
        {
            const int n = 16;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float env = Mathf.Sin(f * Mathf.PI);
                float hw = width * 0.5f * Mathf.Lerp(0.04f, 1.0f, Mathf.Pow(Mathf.Max(0f, env), 0.60f));
                Vector3 center = new Vector3(0f, env * arch, f * length);
                inner[i] = center - Vector3.up * (hw * 1.05f);
                outer[i] = center + Vector3.up * (hw * 0.95f);
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        static Mesh BuildBandageHelixMesh(string name, float r0, float r1, float startDeg, float sweepDeg, float y0, float y1, float width)
        {
            const int n = 24;
            var v = new List<Vector3>(n * 5);
            var uv = new List<Vector2>(n * 5);
            var uv1 = new List<Vector2>(n * 5);
            var tris = new List<int>((n - 1) * 24);
            var inner = new Vector3[n];
            var outer = new Vector3[n];
            float pathLen = Mathf.Abs(sweepDeg) * Mathf.Deg2Rad * ((r0 + r1) * 0.5f);

            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                float rad = (startDeg + sweepDeg * f) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(r0, r1, f);
                float y = Mathf.Lerp(y0, y1, f);
                float hw = width * 0.5f * Mathf.Lerp(0.12f, 1.0f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(f * Mathf.PI)), 0.60f));
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 center = radial * r + Vector3.up * y;
                Vector3 span = (radial * 0.65f + Vector3.up * 0.76f) * hw;
                inner[i] = center - span;
                outer[i] = center + span;
            }
            SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, pathLen);
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }
    }
}
