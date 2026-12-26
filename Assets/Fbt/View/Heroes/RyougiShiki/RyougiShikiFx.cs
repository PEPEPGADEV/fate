using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>
    /// Stylized Kara no Kyoukai combat VFX for Ryougi Shiki: cohesive Arterial-Crimson / Obsidian Sumi-Ink / Razor
    /// Silver-White calligraphic brushwork (<see cref="SkillFxLayer"/>) paired strictly with crisp, non-smoky audited
    /// WC3 <c>.mdx</c> sever accents (<see cref="VfxPlayer"/> via <see cref="UnitViews.SpawnTimed"/> with true <c>HueShift</c>).
    /// Vertical slice: R ("Четыре шага к разрыву") — escalating surgical Obsidian-Crimson draw slash ->
    /// counter-diagonal blazing crimson slash -> full-weight crimson-obsidian cleave -> towering skyward uppercut ->
    /// pearl-wind &amp; crimson-thread air-vault -> crisp 3D tanto slipstream -> obsidian-cored Point-of-Death sever.
    /// </summary>
    internal sealed class RyougiShikiFx : IDisposable
    {
        public const string SpriteAtlas = "Valencina/valencina_sprites";

        // ── Clean, crisp audited WC3 MDX accents (zero blood-droplet scatter, broken smears, or grey WC3 wind clouds!) ──
        public const string MdxCrimsonDashCone  = "war3mapimported/chongcitexiao.mdx";     // 0.50s 3D crimson arrowhead dash slipstream + silver speed lines + V-wake (W dash)
        public const string MdxMysticSever      = "war3mapimported/by_wood_effect_order_dange_liangyishi_zhisizhimoyanzhanji.mdx"; // Ryougi Mystic Eyes anime cross-flare (R finisher)
        public const string MdxCutSilver        = "war3mapimported/re1.mdx";               // 1-frame razor Death-Line slice (HueShift 0.41 -> crimson-white)
        public const string MdxFlashLine        = "war3mapimported/zhanji-blue-shu.mdx";   // 0.33s razor cut-beam (HueShift 0.41 -> pure crimson + white core)

        internal const float CrimsonHueShiftFromBlue = 0.41f; // Rotates WC3 sapphire-blue VFX cleanly to arterial crimson with white core

        // ── Unified Kara no Kyoukai × MBAACC Linear HDR Palette ──
        // Primary: Pure Razor-White lip + Saturated Arterial Crimson body + Midnight Obsidian-Indigo anime ink (matches red jacket + dark-blue kimono).
        // Secondary accent: Crisp Mystic Ice-Blue (replaces clashing mint-green teal for WRefresh, W-ready knives, Mystic Eyes glint, base/outbound cues).
        internal static readonly Color BladeWhite      = Hdr(0xF6FAFF, 3.35f);
        internal static readonly Color SilverEdge      = Hdr(0xC6DCF5, 2.15f);
        internal static readonly Color GunmetalInk     = Hdr(0x283452, 0.96f);
        internal static readonly Color CharcoalInk     = Hdr(0x121528, 0.66f);
        internal static readonly Color ObsidianInk     = Hdr(0x090A1C, 0.56f);

        internal static readonly Color SeverWhite      = Hdr(0xFFF8FA, 3.55f);
        internal static readonly Color HotScarlet      = Hdr(0xFF1834, 2.90f);
        internal static readonly Color CrimsonFlash    = Hdr(0xE00822, 2.30f);
        internal static readonly Color BloodCarmine    = Hdr(0xA6041A, 1.65f);
        internal static readonly Color DeepCrimson     = Hdr(0x5E0210, 1.12f);
        internal static readonly Color GarnetInk       = Hdr(0x28020E, 0.78f);

        // Cohesive Mystic Ice-Blue accent (zero mint-green clash with Arterial Crimson!)
        internal static readonly Color MysticCore      = Hdr(0xF2FAFF, 3.15f);
        internal static readonly Color MysticGlint     = Hdr(0x46C4FF, 2.45f);
        internal static readonly Color MysticAzure     = Hdr(0x1A84F0, 1.95f);
        internal static readonly Color MysticCobalt    = Hdr(0x0E46A8, 1.38f);
        internal static readonly Color MysticDeep      = Hdr(0x0A1F58, 0.90f);

        // Linear HDR pure-white cutting lip tints consumed by Fbt/RyougiAnimeRibbon (_HotTint)
        internal static readonly Color PureLipWhite    = Hdr(0xFFF9FB, 3.45f);
        internal static readonly Color IceLipWhite     = Hdr(0xF2FBFF, 3.25f);
        internal static readonly Color SilverHotTint   = IceLipWhite;
        internal static readonly Color CrimsonHotTint  = PureLipWhite;

        internal static readonly Color HaloSilver      = Hdr(0xDCEAF8, 0.54f);
        internal static readonly Color HaloSilverEnd   = Hdr(0x2A3E70, 0.05f);
        internal static readonly Color HaloMystic      = Hdr(0x38B8FF, 0.68f);
        internal static readonly Color HaloMysticEnd   = Hdr(0x103888, 0.05f);
        internal static readonly Color HaloCrimson     = Hdr(0xFF1A34, 0.92f);
        internal static readonly Color HaloCrimsonEnd  = Hdr(0x780616, 0.06f);
        internal static readonly Color DustInk         = Hdr(0x1E2234, 0.48f);

        // Beat 1 / lighter cuts: Surgical Ruby-Crimson blade + Midnight Obsidian-Indigo contour
        internal static readonly SkillFxLayer.Ramp DarkRubyBladeRamp = new SkillFxLayer.Ramp(
            HotScarlet, CrimsonFlash, BloodCarmine, DeepCrimson, ObsidianInk);
        // Primary skills & empowered strikes: Blazing Arterial Scarlet -> Crimson -> Blood Carmine -> Deep Crimson -> Midnight-Indigo Ink
        internal static readonly SkillFxLayer.Ramp CrimsonBladeRamp = new SkillFxLayer.Ramp(
            HotScarlet, CrimsonFlash, BloodCarmine, DeepCrimson, ObsidianInk);
        // Pure Midnight-Indigo anime backing stroke with razor crimson seam (eliminates brownish-maroon haze on bright tile!)
        internal static readonly SkillFxLayer.Ramp ObsidianUnderRamp = new SkillFxLayer.Ramp(
            CrimsonFlash, DeepCrimson, Hdr(0x160A24, 0.72f), ObsidianInk, ObsidianInk);
        // Cool Midnight-Indigo backing stroke for Mystic Ice-Blue / steel arcs
        internal static readonly SkillFxLayer.Ramp MysticUnderRamp = new SkillFxLayer.Ramp(
            MysticAzure, MysticCobalt, MysticDeep, ObsidianInk, ObsidianInk);
        // Narrow outer razor-edge cutting lip / core spine
        internal static readonly SkillFxLayer.Ramp RazorRimRamp = new SkillFxLayer.Ramp(
            SeverWhite, HotScarlet, CrimsonFlash, BloodCarmine, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp IceRimRamp = new SkillFxLayer.Ramp(
            MysticCore, MysticGlint, MysticAzure, MysticCobalt, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp SteelCounterRamp = new SkillFxLayer.Ramp(
            BladeWhite, SilverEdge, GunmetalInk, CharcoalInk, ObsidianInk);

        internal static readonly SkillFxLayer.Ramp AirSilkRamp = new SkillFxLayer.Ramp(
            Hdr(0xF4F9FF, 2.35f), Hdr(0xBFD6F2, 1.65f), Hdr(0x5876A8, 1.12f), GunmetalInk, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp KickInkRamp = new SkillFxLayer.Ramp(
            HotScarlet, CrimsonFlash, DeepCrimson, CharcoalInk, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp MysticRefreshRamp = new SkillFxLayer.Ramp(
            MysticGlint, MysticAzure, MysticCobalt, MysticDeep, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp ScuffRamp = new SkillFxLayer.Ramp(
            Hdr(0x242A3E, 0.82f), Hdr(0x1A1E30, 0.72f), CharcoalInk, ObsidianInk, ObsidianInk);

        // ── Calibrated Painterly Curves (readable persistence in live 60 fps combat, clean decay by ~0.36-0.44s) ──
        internal static readonly AnimationCurve Slash1Age     = Line(0f, 0.04f, 0.10f, 0.14f, 0.22f, 0.56f, 0.32f, 0.96f);
        internal static readonly AnimationCurve SlashAge      = Line(0f, 0.03f, 0.10f, 0.12f, 0.22f, 0.52f, 0.34f, 0.96f);
        internal static readonly AnimationCurve SlashErode    = Line(0f, 0.05f, 0.11f, 0.14f, 0.23f, 0.52f, 0.34f, 1f);
        internal static readonly AnimationCurve SlashAlpha    = Line(0f, 1f, 0.18f, 0.94f, 0.34f, 0f);

        // Jagged Obsidian Sumi-Ink calligraphic backing: crisp dark framing without overpowering the crimson body
        internal static readonly AnimationCurve UnderAge      = Line(0f, 0.12f, 0.11f, 0.28f, 0.24f, 0.72f, 0.37f, 0.98f);
        internal static readonly AnimationCurve UnderErode    = Line(0f, 0.08f, 0.12f, 0.18f, 0.25f, 0.56f, 0.37f, 1f);
        internal static readonly AnimationCurve UnderAlpha    = Line(0f, 0.88f, 0.20f, 0.78f, 0.37f, 0f);

        // Narrow razor-white cutting lip along the outer blade edge — incandescent steel pop!
        internal static readonly AnimationCurve SheenAge      = Line(0f, 0.00f, 0.09f, 0.08f, 0.20f, 0.48f, 0.30f, 0.94f);
        internal static readonly AnimationCurve SheenErode    = Line(0f, 0.06f, 0.10f, 0.16f, 0.20f, 0.54f, 0.30f, 1f);
        internal static readonly AnimationCurve SheenAlpha    = Line(0f, 1f, 0.16f, 0.88f, 0.30f, 0f);

        // Tight sliced-air filament hugging the blade tip
        internal static readonly AnimationCurve AirWhipAge    = Line(0f, 0.08f, 0.10f, 0.24f, 0.22f, 0.64f, 0.32f, 0.95f);
        internal static readonly AnimationCurve AirWhipErode  = Line(0f, 0.08f, 0.13f, 0.22f, 0.32f, 1f);
        internal static readonly AnimationCurve AirWhipAlpha  = Line(0f, 0.92f, 0.17f, 0.78f, 0.32f, 0f);

        internal static readonly AnimationCurve ScarAge       = Line(0f, 0.12f, 0.20f, 0.44f, 0.52f, 0.95f);
        internal static readonly AnimationCurve ScarErode     = Line(0f, 0.06f, 0.24f, 0.22f, 0.52f, 1f);
        internal static readonly AnimationCurve ScarAlpha     = Line(0f, 0.92f, 0.28f, 0.70f, 0.52f, 0f);

        static readonly AnimationCurve ScuffErode       = Line(0f, 0.04f, 0.18f, 0.24f, 0.32f, 1f);
        static readonly AnimationCurve ScuffAlpha       = Line(0f, 0.84f, 0.18f, 0.56f, 0.32f, 0f);

        static readonly AnimationCurve SonicAge         = Line(0f, 0.02f, 0.08f, 0.22f, 0.20f, 0.90f);
        static readonly AnimationCurve SonicErode       = Line(0f, 0.04f, 0.10f, 0.24f, 0.20f, 1f);
        static readonly AnimationCurve SonicAlpha       = Line(0f, 1f, 0.10f, 0.86f, 0.20f, 0f);

        // W high-speed dash corridor & floor gouge curves (bold ribbon unrolling behind Ryougi, clean brush decay by +0.44s)
        static readonly AnimationCurve DashBodyAge      = Line(0f, 0.03f, 0.16f, 0.16f, 0.30f, 0.58f, 0.44f, 0.96f);
        static readonly AnimationCurve DashBodyErode    = Line(0f, 0.06f, 0.18f, 0.18f, 0.32f, 0.60f, 0.44f, 1f);
        static readonly AnimationCurve DashBodyAlpha    = Line(0f, 1f, 0.26f, 0.92f, 0.44f, 0f);

        static readonly AnimationCurve DashCoreAge      = Line(0f, 0.00f, 0.14f, 0.08f, 0.26f, 0.50f, 0.38f, 0.92f);
        static readonly AnimationCurve DashCoreErode    = Line(0f, 0.04f, 0.16f, 0.16f, 0.38f, 1f);
        static readonly AnimationCurve DashCoreAlpha    = Line(0f, 1f, 0.22f, 0.88f, 0.38f, 0f);

        internal static readonly AnimationCurve RefreshRingAge   = Line(0f, 0.00f, 0.12f, 0.20f, 0.32f, 0.90f);
        internal static readonly AnimationCurve RefreshRingErode = Line(0f, 0.04f, 0.16f, 0.18f, 0.32f, 1f);
        internal static readonly AnimationCurve RefreshRingAlpha = Line(0f, 1f, 0.16f, 0.88f, 0.32f, 0f);

        // ── Shared Static Meshes & Anime Shader Material (HideAndDontSave, disposed on reload & UnitViews.OnDestroy) ──
        static Material animeRibbonMat;
        static Mesh sonicBurstSmallMesh, sonicBurstLargeMesh;
        static Mesh scuffMesh, groundScarMesh;
        static Mesh wDashUnderMesh, wDashBodyMesh, wDashCoreMesh, wDashThreadsMesh, wDashFloorMesh;
        static Mesh wHitMainMesh, wHitUnderMesh, wHitSheenMesh, wHitWhipMesh;
        static Mesh qThrowSnapMesh, qBaseUnderMesh, qBaseBodyMesh, qRicoUnderMesh, qRicoBodyMesh, qRicoSpineMesh;
        static Mesh qBounceVecMesh, qPierceBaseMesh, qPierceRicoMesh, qPierceCoreMesh;
        static Mesh qHitArcMain, qHitArcUnder, qHitArcSheen, qHitArcWhip;
        static Mesh pickupMainMesh, pickupUnderMesh, pickupSheenMesh, pickupWhipMesh, pickupInnerRingMesh;
        static Mesh wRefreshRingMesh;

        const float SonicSmallLen = 2.15f;
        const float SonicLargeLen = 3.25f;
        const float ScuffLen = 0.95f;
        const float GroundScarLen = 2.25f;
        const float WDashMaxLen = 8.80f;
        const float WHitArcLen = 5.45f;
        const float QThrowSnapLen = 2.55f;
        const float QBaseWakeLen = 2.55f;
        const float QRicoWakeLen = 3.15f;
        const float QBounceVecLen = 3.05f;
        const float QPierceBaseLen = 2.95f;
        const float QPierceRicoLen = 3.75f;
        const float QHitArcLen = 4.75f;
        const float PickupArcLen = 13.80f;
        const float PickupInnerRingLen = 7.25f;
        const float RefreshRingLen = 6.00f;

        struct QProjSlot
        {
            public int ProjectileId;
            public float WakeCooldown;
            public float Ttl;
        }

        internal readonly SkillFxLayer layer;
        public readonly RyougiShikiKitFx Kit;
        readonly RyougiShikiRFx rFx;
        readonly QProjSlot[] qProjSlots = new QProjSlot[8];
        VfxPlayer.Effect wDashConeFx;
        float wDashConeAge;
        float wDashConeStopTimer = -1f;
        float dashTrailCooldown;

        public RyougiShikiFx(Transform parent)
        {
            layer = new SkillFxLayer("RyougiShiki FX", parent, SpriteAtlas);
            layer.Riding = false;
            Kit = new RyougiShikiKitFx(this, parent);
            rFx = new RyougiShikiRFx(this);
        }

        public bool IsIdle => layer.IsIdle;

        internal static Material AnimeRibbonMat => animeRibbonMat != null ? animeRibbonMat : (animeRibbonMat = CreateAnimeRibbonMat());

        static Material CreateAnimeRibbonMat()
        {
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiAnimeRibbon", "Fbt/RyougiAnimeRibbon");
            if (sh == null) return null;
            return new Material(sh) { name = "RyougiAnimeRibbon", hideFlags = HideFlags.HideAndDontSave };
        }

        internal SkillFxLayer.Elem AnimeRibbon(Mesh mesh, SkillFxLayer.Anchor anchor, float life) =>
            layer.Ribbon(mesh, anchor, life, AnimeRibbonMat);

        public static void PrewarmSharedAssets()
        {
            SkillFxLayer.PrewarmMaterials(SpriteAtlas);
            _ = AnimeRibbonMat;
            SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref animeRibbonMat);
            ViewRuntimeUtils.DestroySafe(ref sonicBurstSmallMesh);
            ViewRuntimeUtils.DestroySafe(ref sonicBurstLargeMesh);
            ViewRuntimeUtils.DestroySafe(ref scuffMesh);
            ViewRuntimeUtils.DestroySafe(ref groundScarMesh);
            ViewRuntimeUtils.DestroySafe(ref wDashUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref wDashBodyMesh);
            ViewRuntimeUtils.DestroySafe(ref wDashCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref wDashThreadsMesh);
            ViewRuntimeUtils.DestroySafe(ref wDashFloorMesh);
            ViewRuntimeUtils.DestroySafe(ref wHitMainMesh);
            ViewRuntimeUtils.DestroySafe(ref wHitUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref wHitSheenMesh);
            ViewRuntimeUtils.DestroySafe(ref wHitWhipMesh);
            ViewRuntimeUtils.DestroySafe(ref qThrowSnapMesh);
            ViewRuntimeUtils.DestroySafe(ref qBaseUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref qBaseBodyMesh);
            ViewRuntimeUtils.DestroySafe(ref qRicoUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref qRicoBodyMesh);
            ViewRuntimeUtils.DestroySafe(ref qRicoSpineMesh);
            ViewRuntimeUtils.DestroySafe(ref qBounceVecMesh);
            ViewRuntimeUtils.DestroySafe(ref qPierceBaseMesh);
            ViewRuntimeUtils.DestroySafe(ref qPierceRicoMesh);
            ViewRuntimeUtils.DestroySafe(ref qPierceCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref qHitArcMain);
            ViewRuntimeUtils.DestroySafe(ref qHitArcUnder);
            ViewRuntimeUtils.DestroySafe(ref qHitArcSheen);
            ViewRuntimeUtils.DestroySafe(ref qHitArcWhip);
            ViewRuntimeUtils.DestroySafe(ref pickupMainMesh);
            ViewRuntimeUtils.DestroySafe(ref pickupUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref pickupSheenMesh);
            ViewRuntimeUtils.DestroySafe(ref pickupWhipMesh);
            ViewRuntimeUtils.DestroySafe(ref pickupInnerRingMesh);
            ViewRuntimeUtils.DestroySafe(ref wRefreshRingMesh);
            RyougiShikiRFx.DisposeSharedAssets();
            RyougiShikiKitFx.DisposeSharedAssets();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        public void Clear()
        {
            StopWDashCone(immediate: true);
            layer.Clear();
            dashTrailCooldown = 0f;
            Array.Clear(qProjSlots, 0, qProjSlots.Length);
            rFx.Clear();
            Kit.Clear();
        }

        public void SetRiding(bool riding)
        {
            layer.Riding = riding;
            if (!riding) StopWDashCone(immediate: false);
        }

        public void FadeOut(float seconds = 0.08f)
        {
            StopWDashCone(immediate: false);
            layer.FadeOut(seconds);
        }

        public void Dispose()
        {
            StopWDashCone(immediate: true);
            Kit.Dispose();
            layer.Dispose();
        }

        void StopWDashCone(bool immediate)
        {
            if (wDashConeFx == null)
            {
                wDashConeAge = 0f;
                wDashConeStopTimer = -1f;
                return;
            }
            if (immediate)
            {
                wDashConeFx.Destroy();
                wDashConeFx = null;
                wDashConeAge = 0f;
                wDashConeStopTimer = -1f;
            }
            else
            {
                wDashConeFx.Stop();
                if (wDashConeStopTimer < 0f) wDashConeStopTimer = 0.24f;
            }
        }

        /// <summary>Subtle living crimson/Mystic glint &amp; rising ember fleck on each planted ground knife.</summary>
        public void EmitGroundKnifeAmbient(Vector3 groundPos, bool highlighted, bool warning)
        {
            Color from = warning ? SeverWhite : (highlighted ? MysticCore : SeverWhite);
            Color to = warning ? CrimsonFlash : (highlighted ? MysticGlint : HotScarlet);
            Vector3 glintAt = groundPos + Vector3.up * UnityEngine.Random.Range(0.28f, 0.56f)
                + new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), 0f, UnityEngine.Random.Range(-0.12f, 0.12f));
            EmitStar(glintAt, Vector3.up * 0.45f, highlighted || warning ? 0.30f : 0.22f, 0.22f, from, to, roll: 45f);

            Vector3 riseVel = new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(1.0f, 2.2f), UnityEngine.Random.Range(-0.45f, 0.45f));
            EmitShard(groundPos + Vector3.up * 0.10f + new Vector3(UnityEngine.Random.Range(-0.16f, 0.16f), 0f, UnityEngine.Random.Range(-0.16f, 0.16f)),
                riseVel, from, to, lifeMin: 0.16f, lifeMax: 0.28f);
        }

        public void Step(float dt, Vector3 heroPos, Quaternion heroRot, Camera cam, bool visible)
        {
            if (wDashConeFx != null)
            {
                wDashConeAge += dt;
                if (wDashConeStopTimer >= 0f)
                {
                    wDashConeStopTimer -= dt;
                    if (wDashConeStopTimer <= 0f || wDashConeFx.Destroyed)
                        StopWDashCone(immediate: true);
                }
                else if (!layer.Riding || wDashConeFx.Destroyed || wDashConeAge > 0.60f)
                {
                    StopWDashCone(immediate: false);
                }
            }
            if (dashTrailCooldown > 0f) dashTrailCooldown = Mathf.Max(0f, dashTrailCooldown - dt);
            for (int i = 0; i < qProjSlots.Length; i++)
            {
                if (qProjSlots[i].ProjectileId == 0) continue;
                qProjSlots[i].WakeCooldown = Mathf.Max(0f, qProjSlots[i].WakeCooldown - dt);
                qProjSlots[i].Ttl -= dt;
                if (qProjSlots[i].Ttl <= 0f) qProjSlots[i] = default;
            }
            rFx.Tick(dt);
            Kit.Tick(dt);
            layer.Step(dt, heroPos, heroRot, cam, visible);
        }

        // ── Q: Ricochet Throwing Knife (Steel Base -> Crimson Empowered Ricochet, Wall/Knife Bounce, Pierce & Plant) ──

        public void PlayQCastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 bladeCoil = heroPos + Vector3.up * 1.18f + right * 0.34f - fwd * 0.08f;
            EmitStar(bladeCoil, fwd * 0.40f, 0.52f, 0.16f, BladeWhite, SilverEdge, roll: 24f);
            EmitGlow(bladeCoil, 0.96f, 0.15f, HaloSilver, HaloSilverEnd);
            EmitStepScuff(heroPos + Vector3.up * 0.035f, Quaternion.LookRotation(FlatDir(fwd), Vector3.up));
        }

        public void PlayQThrow(UnitViews owner, Unit unit, Vector3 castPos, Vector3 throwDir, float floorY)
        {
            throwDir = FlatDir(throwDir);
            Quaternion rot = Quaternion.LookRotation(throwDir, Vector3.up);
            Vector3 launchPos = new Vector3(castPos.x, floorY + 1.22f, castPos.z) + throwDir * 0.42f;

            // 1. Snappy 2D-anime wrist-release shock crescent + moonlight-steel star flash
            EmitAnimeSonicBurst(launchPos + throwDir * 0.14f, rot, radius: 0.62f, isCrimson: false);

            EmitStar(launchPos, throwDir * 1.6f, 0.68f, 0.16f, BladeWhite, SilverEdge, roll: 0f);
            EmitGlow(launchPos, 1.32f, 0.15f, HaloSilver, HaloSilverEnd);
            layer.Flash(launchPos, new Color(0.84f, 0.92f, 1.0f), 3.4f, 4.2f, 0.14f);

            // 2. Whip-snap steel throw streak bridging Ryougi's hand into the launched tanto
            var snap = AnimeRibbon(
                qThrowSnapMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQThrowSnap", QThrowSnapLen, 0.28f),
                SkillFxLayer.Anchor.World, 0.20f);
            snap.Position = launchPos;
            snap.Rotation = rot;
            snap.PathLength = snap.TrailLength = QThrowSnapLen;
            snap.HeadSpeed = QThrowSnapLen / 0.032f;
            snap.HeadStops = true;
            snap.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            snap.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
            snap.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            snap.NoiseScale = new Vector4(0.28f, 1.15f, 0f, 0f);
            snap.Chev = new Vector4(3f, 0.82f, 0.45f, 0.32f);
            snap.Colors = SteelCounterRamp;
            snap.HotTint = IceLipWhite;
            snap.AgeCurve = Line(0f, 0.02f, 0.09f, 0.16f, 0.20f, 0.68f);
            snap.ErodeCurve = Line(0f, 0.04f, 0.11f, 0.18f, 0.20f, 1f);
            snap.AlphaCurve = Line(0f, 1f, 0.11f, 0.88f, 0.20f, 0f);
            snap.Intensity = 1.40f;
            snap.Cover = 0.88f;

            for (int i = 0; i < 9; i++)
            {
                Vector3 dir = (throwDir * 1.45f + UnityEngine.Random.insideUnitSphere * 0.28f).normalized;
                EmitShard(launchPos + throwDir * UnityEngine.Random.Range(0.04f, 0.42f),
                    dir * UnityEngine.Random.Range(6.8f, 11.4f),
                    BladeWhite, i % 3 == 0 ? CrimsonFlash : SilverEdge,
                    lifeMin: 0.11f, lifeMax: 0.20f);
            }

            EmitStepScuff(new Vector3(castPos.x, floorY + 0.035f, castPos.z), rot);
        }

        /// <summary>Live per-frame wake behind each flying Q knife: gleaming steel + obsidian pre-bounce, blazing arterial crimson post-ricochet. Clamped to <paramref name="traveledMeters"/> so the wake never pokes behind throw/ricochet origins.</summary>
        public void EmitQKnifeTrail(int projectileId, Vector3 knifePos, Quaternion knifeRot, bool ricocheted, float traveledMeters)
        {
            if (projectileId == 0) return;
            int slot = FindOrAllocQSlot(projectileId);
            qProjSlots[slot].Ttl = 0.16f;

            Vector3 fwd = knifeRot * Vector3.forward;
            Vector3 back = -fwd;
            Quaternion backRot = Quaternion.LookRotation(back, Vector3.up);

            if (qProjSlots[slot].WakeCooldown <= 0f)
            {
                qProjSlots[slot].WakeCooldown = ricocheted ? 0.017f : 0.020f;
                Vector3 wakeStart = knifePos + back * 0.18f;
                float maxDist = Mathf.Max(0.28f, traveledMeters - 0.12f);

                if (!ricocheted)
                {
                    // Pre-ricochet: high-contrast razor steel + midnight-indigo ink backing readable on sunlit tile & dark asphalt!
                    float underLen = Mathf.Min(QBaseWakeLen, maxDist);
                    float steelLen = Mathf.Min(QBaseWakeLen * 0.94f, maxDist);

                    var under = AnimeRibbon(
                        qBaseUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQBaseUnder", QBaseWakeLen, 0.44f),
                        SkillFxLayer.Anchor.World, 0.16f);
                    under.Position = wakeStart;
                    under.Rotation = backRot;
                    under.PathLength = under.TrailLength = underLen;
                    under.HeadSpeed = 0f;
                    under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                    under.ShapeRect = new Vector4(0.06f, 0.94f, 0.08f, 0.92f);
                    under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    under.NoiseScale = new Vector4(0.45f, 1.45f, 0f, 0f);
                    under.Chev = new Vector4(1f, 0.90f, 0.72f, 0.0f);
                    under.Colors = MysticUnderRamp;
                    under.HotTint = IceLipWhite;
                    under.AgeCurve = Line(0f, 0.10f, 0.16f, 0.72f);
                    under.ErodeCurve = Line(0f, 0.06f, 0.16f, 1f);
                    under.AlphaCurve = Line(0f, 0.86f, 0.08f, 0.72f, 0.16f, 0f);
                    under.Intensity = 1.08f;
                    under.Cover = 0.88f;

                    var steel = AnimeRibbon(
                        qBaseBodyMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQBaseBody", QBaseWakeLen * 0.94f, 0.26f),
                        SkillFxLayer.Anchor.World, 0.15f);
                    steel.Position = wakeStart;
                    steel.Rotation = backRot;
                    steel.PathLength = steel.TrailLength = steelLen;
                    steel.HeadSpeed = 0f;
                    steel.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                    steel.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
                    steel.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                    steel.NoiseScale = new Vector4(0.28f, 1.20f, 0f, 0f);
                    steel.Chev = new Vector4(3f, 0.82f, 0.45f, 0.34f);
                    steel.Colors = SteelCounterRamp;
                    steel.HotTint = IceLipWhite;
                    steel.AgeCurve = Line(0f, 0.02f, 0.15f, 0.56f);
                    steel.ErodeCurve = Line(0f, 0.05f, 0.15f, 1f);
                    steel.AlphaCurve = Line(0f, 1f, 0.08f, 0.86f, 0.15f, 0f);
                    steel.Intensity = 1.44f;
                    steel.Cover = 0.90f;

                    EmitShard(wakeStart + UnityEngine.Random.insideUnitSphere * 0.09f,
                        back * UnityEngine.Random.Range(3.6f, 6.4f) + UnityEngine.Random.insideUnitSphere * 1.1f,
                        BladeWhite, SilverEdge, lifeMin: 0.09f, lifeMax: 0.16f);
                }
                else
                {
                    // Post-ricochet (1.85x AGI empowered + spawns ground knife!): bold 3-layer Arterial-Crimson + Obsidian wake!
                    float underLen = Mathf.Min(QRicoWakeLen, maxDist);
                    float bodyLen = Mathf.Min(QRicoWakeLen * 0.96f, maxDist);
                    float spineLen = Mathf.Min(QRicoWakeLen * 0.88f, maxDist);

                    var under = AnimeRibbon(
                        qRicoUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQRicoUnder", QRicoWakeLen, 0.62f),
                        SkillFxLayer.Anchor.World, 0.19f);
                    under.Position = wakeStart;
                    under.Rotation = backRot;
                    under.PathLength = under.TrailLength = underLen;
                    under.HeadSpeed = 0f;
                    under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                    under.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
                    under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    under.NoiseScale = new Vector4(0.55f, 1.65f, 0f, 0f);
                    under.Chev = new Vector4(1f, 0.90f, 0.78f, 0.0f);
                    under.Colors = ObsidianUnderRamp;
                    under.HotTint = PureLipWhite;
                    under.AgeCurve = Line(0f, 0.10f, 0.19f, 0.70f);
                    under.ErodeCurve = Line(0f, 0.06f, 0.19f, 1f);
                    under.AlphaCurve = Line(0f, 0.88f, 0.10f, 0.74f, 0.19f, 0f);
                    under.Intensity = 1.08f;
                    under.Cover = 0.88f;

                    var body = AnimeRibbon(
                        qRicoBodyMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQRicoBody", QRicoWakeLen * 0.96f, 0.42f),
                        SkillFxLayer.Anchor.World, 0.185f);
                    body.Position = wakeStart;
                    body.Rotation = backRot;
                    body.PathLength = body.TrailLength = bodyLen;
                    body.HeadSpeed = 0f;
                    body.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                    body.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                    body.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    body.NoiseScale = new Vector4(0.45f, 1.55f, 0f, 0f);
                    body.Chev = new Vector4(3f, 0.88f, 0.68f, 0.24f);
                    body.Colors = CrimsonBladeRamp;
                    body.HotTint = PureLipWhite;
                    body.AgeCurve = Line(0f, 0.03f, 0.185f, 0.56f);
                    body.ErodeCurve = Line(0f, 0.05f, 0.185f, 1f);
                    body.AlphaCurve = Line(0f, 1f, 0.10f, 0.88f, 0.185f, 0f);
                    body.Intensity = 1.44f;
                    body.Cover = 0.90f;

                    var spine = AnimeRibbon(
                        qRicoSpineMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQRicoSpine", QRicoWakeLen * 0.88f, 0.16f),
                        SkillFxLayer.Anchor.World, 0.17f);
                    spine.Position = wakeStart;
                    spine.Rotation = backRot;
                    spine.PathLength = spine.TrailLength = spineLen;
                    spine.HeadSpeed = 0f;
                    spine.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                    spine.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
                    spine.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                    spine.NoiseScale = new Vector4(0.26f, 1.20f, 0f, 0f);
                    spine.Chev = new Vector4(3f, 0.45f, 0.40f, 0.38f);
                    spine.Colors = RazorRimRamp;
                    spine.HotTint = PureLipWhite;
                    spine.AgeCurve = Line(0f, 0.01f, 0.17f, 0.52f);
                    spine.ErodeCurve = Line(0f, 0.05f, 0.17f, 1f);
                    spine.AlphaCurve = Line(0f, 1f, 0.09f, 0.88f, 0.17f, 0f);
                    spine.Intensity = 1.50f;
                    spine.Cover = 0.76f;

                    Vector3 sprayVel = back * UnityEngine.Random.Range(4.4f, 8.2f) + UnityEngine.Random.insideUnitSphere * 1.5f;
                    EmitShard(wakeStart + UnityEngine.Random.insideUnitSphere * 0.12f, sprayVel,
                        SeverWhite, CrimsonFlash, lifeMin: 0.11f, lifeMax: 0.21f);
                    EmitInkFlake(wakeStart + UnityEngine.Random.insideUnitSphere * 0.12f, sprayVel * 0.55f, isCrimson: true, lifeMax: 0.24f);
                }
            }

            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifePos + fwd * 0.16f,
                SizeFrom = Vector2.one * (ricocheted ? 0.42f : 0.30f),
                SizeTo = Vector2.one * (ricocheted ? 0.42f : 0.30f),
                From = ricocheted ? SeverWhite : BladeWhite,
                To = ricocheted ? CrimsonFlash : SilverEdge,
                Cover = ricocheted ? 0.26f : 0.18f,
            });
        }

        /// <summary>Steel-off-stone wall/prop ricochet: sonic bounce cone, spark fan, and crimson redirect streak.</summary>
        public void PlayQRicochetWall(UnitViews owner, Unit unit, Vector3 hitGroundPos, Vector3 outDir, float floorY)
        {
            outDir = FlatDir(outDir);
            Quaternion outRot = Quaternion.LookRotation(outDir, Vector3.up);
            Vector3 right = outRot * Vector3.right;
            Vector3 at = new Vector3(hitGroundPos.x, floorY + 1.22f, hitGroundPos.z);

            EmitAnimeSonicBurst(at + outDir * 0.22f, outRot, radius: 0.78f, isCrimson: true);

            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, -24f),
                scale: 1.55f, duration: 0.22f, speedMult: 3.55f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            EmitQRedirectVector(at, outRot, CrimsonBladeRamp, CrimsonHotTint);

            EmitImpactCross(at, 1.65f, 2.65f, 0.22f, 0.24f, HotScarlet, DeepCrimson, -24f, cover: 0.92f);
            EmitStar(at, outDir * 1.2f, 0.84f, 0.19f, BladeWhite, CrimsonFlash, roll: 15f);
            EmitGlow(at, 1.65f, 0.18f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(at, new Color(1.0f, 0.22f, 0.30f), 4.4f, 4.8f, 0.16f);

            for (int i = 0; i < 16; i++)
            {
                bool crimson = i % 2 == 0;
                Vector3 dir = (outDir * 1.15f + right * UnityEngine.Random.Range(-0.88f, 0.88f) + Vector3.up * UnityEngine.Random.Range(-0.30f, 0.68f)).normalized;
                EmitShard(at + dir * 0.08f, dir * UnityEngine.Random.Range(6.4f, 11.8f),
                    crimson ? SeverWhite : BladeWhite, crimson ? CrimsonFlash : SilverEdge, lifeMin: 0.13f, lifeMax: 0.24f);
                if (i < 8)
                    EmitInkFlake(at, dir * UnityEngine.Random.Range(2.8f, 5.4f), isCrimson: i % 2 == 0, lifeMax: 0.28f);
            }
        }

        /// <summary>Signature blade-off-blade ricochet with Mystic Eyes homing lock: dual steel/crimson X-clang, turquoise resonance ring, and crimson redirect beam.</summary>
        public void PlayQRicochetKnife(UnitViews owner, Unit unit, Vector3 knifeGroundPos, Vector3 outDir, float floorY)
        {
            outDir = FlatDir(outDir);
            Quaternion outRot = Quaternion.LookRotation(outDir, Vector3.up);
            Vector3 right = outRot * Vector3.right;
            Vector3 at = new Vector3(knifeGroundPos.x, floorY + 0.92f, knifeGroundPos.z);

            // 1. Bold Mystic Ice-Blue homing resonance ring around the ground knife!
            var ring = AnimeRibbon(
                wRefreshRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiWRefreshRing", 0.96f, 0.24f, RefreshRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            ring.Position = new Vector3(knifeGroundPos.x, floorY + 0.42f, knifeGroundPos.z);
            ring.Rotation = outRot;
            ring.PathLength = ring.TrailLength = RefreshRingLen;
            ring.HeadSpeed = RefreshRingLen / 0.044f;
            ring.HeadStops = true;
            ring.GrowTo = 0.72f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            ring.ShapeRect = new Vector4(0.03f, 0.92f, 0.12f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.32f, 0.80f, 0f, 0f);
            ring.Chev = new Vector4(3f, 0.80f, 0.45f, 0.30f);
            ring.Colors = MysticRefreshRamp;
            ring.HotTint = IceLipWhite;
            ring.AgeCurve = RefreshRingAge;
            ring.ErodeCurve = RefreshRingErode;
            ring.AlphaCurve = RefreshRingAlpha;
            ring.Intensity = 1.44f;
            ring.Cover = 0.86f;

            // 2. Dual crisp steel/crimson X-clang + horizontal crimson Death-Line redirect beam along outDir!
            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, -36f),
                scale: 1.48f, duration: 0.22f, speedMult: 3.55f, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, +36f),
                scale: 1.54f, duration: 0.22f, speedMult: 3.55f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxFlashLine,
                at + outDir * 0.85f,
                outRot * Quaternion.Euler(90f, 0f, 0f),
                scale: 0.135f, duration: 0.24f, speedMult: 1.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            EmitQRedirectVector(new Vector3(knifeGroundPos.x, floorY + 1.15f, knifeGroundPos.z), outRot, CrimsonBladeRamp, PureLipWhite);

            // 3. Pinpoint Mystic Eyes glint + bright metallic clash shards
            EmitImpactCross(at, 1.85f, 2.85f, 0.24f, 0.26f, MysticCore, MysticGlint, +36f, cover: 0.84f);
            EmitStar(at, outDir * 0.9f, 0.96f, 0.22f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(at, 1.85f, 0.20f, HaloMystic, HaloMysticEnd);
            layer.Flash(at + Vector3.up * 0.15f, new Color(0.28f, 0.76f, 1.00f), 5.4f, 5.6f, 0.18f);

            for (int i = 0; i < 18; i++)
            {
                bool mystic = i % 3 == 0;
                bool crimson = i % 3 == 1;
                Vector3 dir = (outDir * 1.10f + right * UnityEngine.Random.Range(-0.92f, 0.92f) + Vector3.up * UnityEngine.Random.Range(0.10f, 0.85f)).normalized;
                EmitShard(at + dir * 0.08f, dir * UnityEngine.Random.Range(6.6f, 12.4f),
                    mystic ? MysticCore : (crimson ? SeverWhite : BladeWhite),
                    mystic ? MysticGlint : (crimson ? CrimsonFlash : SilverEdge),
                    lifeMin: 0.14f, lifeMax: 0.26f);
            }
        }

        /// <summary>Directional cleave + through-pierce on Q hit: punchy crimson-ruby slash pre-ricochet, lethal arterial-crimson Death-Line sever post-ricochet.</summary>
        public void PlayQHit(UnitViews owner, Unit unit, Vector3 victimPos, Vector3 flyDir, bool ricocheted, float floorY)
        {
            flyDir = FlatDir(flyDir);
            Quaternion flyRot = Quaternion.LookRotation(flyDir, Vector3.up);
            Vector3 right = flyRot * Vector3.right;
            Vector3 impactPoint = new Vector3(victimPos.x, floorY + 1.15f, victimPos.z);
            Quaternion arcRot = flyRot * Quaternion.Euler(ricocheted ? +14f : +18f, -12f, ricocheted ? -22f : -26f);

            // 1. Diagonal calligraphic sever crescent so Q hits have real volume and silhouette at 15 m (never a thin needle!)
            var arcMain  = qHitArcMain  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiQHitArcMain",  -76f, +100f, 1.22f, 1.84f, 0.62f, QHitArcLen);
            var arcUnder = qHitArcUnder ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiQHitArcUnder", -86f, +108f, 1.24f, 1.94f, 0.88f, QHitArcLen);
            var arcSheen = qHitArcSheen ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiQHitArcSheen", -58f, +102f, 1.28f, 1.86f, 0.17f, QHitArcLen);
            var arcWhip  = qHitArcWhip  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiQHitArcWhip",      -60f, +106f, 1.88f, QHitArcLen);

            EmitCalligraphicBladeLayers(
                impactPoint - flyDir * 0.26f, arcRot, QHitArcLen,
                arcMain, arcUnder, arcSheen, arcWhip,
                mainRamp: ricocheted ? CrimsonBladeRamp : MysticRefreshRamp,
                life: ricocheted ? 0.34f : 0.28f,
                headTime: 0.036f,
                ageCurve: SlashAge, erodeCurve: SlashErode, alphaCurve: SlashAlpha,
                intensity: ricocheted ? 1.50f : 1.36f);

            float pierceLen = ricocheted ? QPierceRicoLen : QPierceBaseLen;
            Vector3 pierceStart = impactPoint - flyDir * (ricocheted ? 0.72f : 0.56f);

            // 2. Through-pierce spear passing cleanly through the target along flyDir
            var pierceUnder = AnimeRibbon(
                ricocheted
                    ? (qPierceRicoMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiQPierceRico", QPierceRicoLen, 0.64f))
                    : (qPierceBaseMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiQPierceBase", QPierceBaseLen, 0.50f)),
                SkillFxLayer.Anchor.World, ricocheted ? 0.32f : 0.27f);
            pierceUnder.Position = pierceStart;
            pierceUnder.Rotation = flyRot;
            pierceUnder.PathLength = pierceUnder.TrailLength = pierceLen;
            pierceUnder.HeadSpeed = pierceLen / 0.030f;
            pierceUnder.HeadStops = true;
            pierceUnder.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            pierceUnder.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
            pierceUnder.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            pierceUnder.NoiseScale = new Vector4(0.55f, 1.55f, 0f, 0f);
            pierceUnder.Chev = new Vector4(1f, 0.90f, 0.78f, 0.0f);
            pierceUnder.Colors = ricocheted ? ObsidianUnderRamp : MysticUnderRamp;
            pierceUnder.HotTint = ricocheted ? PureLipWhite : IceLipWhite;
            pierceUnder.AgeCurve = SlashAge;
            pierceUnder.ErodeCurve = SlashErode;
            pierceUnder.AlphaCurve = SlashAlpha;
            pierceUnder.Intensity = ricocheted ? 1.12f : 1.04f;
            pierceUnder.Cover = 0.88f;

            var pierceCore = AnimeRibbon(
                qPierceCoreMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiQPierceCore", QPierceRicoLen, 0.32f),
                SkillFxLayer.Anchor.World, ricocheted ? 0.30f : 0.25f);
            pierceCore.Position = pierceStart;
            pierceCore.Rotation = flyRot;
            pierceCore.PathLength = pierceCore.TrailLength = ricocheted ? QPierceRicoLen : QPierceBaseLen;
            pierceCore.HeadSpeed = pierceLen / 0.026f;
            pierceCore.HeadStops = true;
            pierceCore.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            pierceCore.ShapeRect = new Vector4(0.08f, 0.93f, 0.10f, 0.90f);
            pierceCore.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            pierceCore.NoiseScale = new Vector4(0.32f, 1.25f, 0f, 0f);
            pierceCore.Chev = new Vector4(3f, 0.88f, 0.65f, 0.24f);
            pierceCore.Colors = ricocheted ? CrimsonBladeRamp : MysticRefreshRamp;
            pierceCore.HotTint = ricocheted ? PureLipWhite : IceLipWhite;
            pierceCore.AgeCurve = SlashAge;
            pierceCore.ErodeCurve = SlashErode;
            pierceCore.AlphaCurve = SlashAlpha;
            pierceCore.Intensity = ricocheted ? 1.46f : 1.36f;
            pierceCore.Cover = 0.92f;

            // 3. Clean razor anime sever accents (steel-ice on base Q -> blazing arterial crimson on 1.85x ricochet!)
            SpawnMdx(owner, unit, MdxCutSilver,
                impactPoint,
                flyRot * Quaternion.Euler(0f, 0f, -26f),
                scale: ricocheted ? 1.85f : 1.52f, duration: 0.24f, speedMult: 3.35f,
                hueShift: ricocheted ? CrimsonHueShiftFromBlue : 0f, destroyImmediate: true);

            if (ricocheted)
            {
                SpawnMdx(owner, unit, MdxFlashLine,
                    impactPoint + flyDir * 0.35f,
                    flyRot * Quaternion.Euler(90f, 0f, 0f),
                    scale: 0.160f, duration: 0.25f, speedMult: 1.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);
            }

            // 4. Impact point Death-Line incision + exit spray bursting out the target's back!
            EmitImpactCross(impactPoint, ricocheted ? 2.45f : 1.85f, ricocheted ? 3.85f : 2.95f,
                ricocheted ? 0.30f : 0.23f, ricocheted ? 0.30f : 0.24f,
                ricocheted ? HotScarlet : MysticGlint, ricocheted ? DeepCrimson : MysticCobalt, -26f, cover: 0.96f);
            EmitCut(impactPoint, ricocheted ? 1.88f : 1.38f, ricocheted ? 2.85f : 2.12f,
                ricocheted ? 0.115f : 0.090f, 0.24f, ObsidianInk, ObsidianInk, -26f, cover: 0.98f);
            EmitStar(impactPoint, flyDir * 1.5f, ricocheted ? 0.96f : 0.72f, 0.20f,
                ricocheted ? SeverWhite : MysticCore, ricocheted ? CrimsonFlash : MysticGlint, roll: -26f);
            EmitGlow(impactPoint, ricocheted ? 2.15f : 1.55f, 0.19f,
                ricocheted ? HaloCrimson : HaloMystic, ricocheted ? HaloCrimsonEnd : HaloMysticEnd);
            layer.Flash(impactPoint + Vector3.up * 0.20f,
                ricocheted ? new Color(1.0f, 0.16f, 0.26f) : new Color(0.28f, 0.76f, 1.00f),
                ricocheted ? 6.4f : 4.2f, ricocheted ? 6.4f : 4.8f, 0.20f);

            int shards = ricocheted ? 16 : 11;
            for (int i = 0; i < shards; i++)
            {
                bool crimsonSpark = ricocheted || (i % 4 == 0);
                bool bright = i % 3 == 0;
                Vector3 dir = (flyDir * 1.55f + right * UnityEngine.Random.Range(-0.52f, 0.52f) + Vector3.up * UnityEngine.Random.Range(-0.24f, 0.48f)).normalized;
                EmitShard(impactPoint + flyDir * 0.18f + dir * 0.08f, dir * UnityEngine.Random.Range(7.0f, 12.6f),
                    crimsonSpark ? (bright ? SeverWhite : HotScarlet) : MysticCore,
                    crimsonSpark ? (bright ? CrimsonFlash : DeepCrimson) : MysticGlint,
                    lifeMin: 0.14f, lifeMax: 0.26f);
                if (i < (ricocheted ? 12 : 7))
                    EmitInkFlake(impactPoint + flyDir * 0.16f, dir * UnityEngine.Random.Range(2.8f, 5.8f), isCrimson: ricocheted || i % 3 == 0, lifeMax: 0.32f);
            }

            if (ricocheted)
                EmitGroundCutScar(new Vector3(victimPos.x, floorY, victimPos.z), flyRot * Quaternion.Euler(0f, -18f, 0f));
        }

        /// <summary>Compact tactile ground-plant spark + dust scuff whenever a knife embeds into the floor.</summary>
        public void PlayKnifePlant(Vector3 groundPos)
        {
            Vector3 at = groundPos + Vector3.up * 0.09f;
            EmitStar(at, Vector3.up * 0.7f, 0.54f, 0.17f, SeverWhite, CrimsonFlash, roll: 45f);
            EmitGlow(at, 1.05f, 0.16f, HaloCrimson, HaloCrimsonEnd);
            for (int i = 0; i < 8; i++)
            {
                float a = (i / 8f) * Mathf.PI * 2f + 0.35f;
                Vector3 v = new Vector3(Mathf.Cos(a) * 3.0f, UnityEngine.Random.Range(2.4f, 4.8f), Mathf.Sin(a) * 3.0f);
                EmitShard(at, v, i % 2 == 0 ? SeverWhite : BladeWhite, i % 2 == 0 ? CrimsonFlash : SilverEdge, lifeMin: 0.12f, lifeMax: 0.20f);
            }
            EmitStepScuff(groundPos + Vector3.up * 0.035f, Quaternion.identity);
        }

        void EmitQRedirectVector(Vector3 at, Quaternion outRot, SkillFxLayer.Ramp ramp, Color hotTint)
        {
            var vec = AnimeRibbon(
                qBounceVecMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiQBounceVec", QBounceVecLen, 0.36f),
                SkillFxLayer.Anchor.World, 0.26f);
            vec.Position = at;
            vec.Rotation = outRot;
            vec.PathLength = vec.TrailLength = QBounceVecLen;
            vec.HeadSpeed = QBounceVecLen / 0.034f;
            vec.HeadStops = true;
            vec.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            vec.ShapeRect = new Vector4(0.08f, 0.93f, 0.10f, 0.90f);
            vec.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            vec.NoiseScale = new Vector4(0.45f, 1.45f, 0f, 0f);
            vec.Chev = new Vector4(3f, 0.86f, 0.65f, 0.26f);
            vec.Colors = ramp;
            vec.HotTint = hotTint;
            vec.AgeCurve = Line(0f, 0.03f, 0.11f, 0.18f, 0.26f, 0.72f);
            vec.ErodeCurve = Line(0f, 0.05f, 0.14f, 0.20f, 0.26f, 1f);
            vec.AlphaCurve = Line(0f, 1f, 0.14f, 0.88f, 0.26f, 0f);
            vec.Intensity = 1.42f;
            vec.Cover = 0.90f;
        }

        int FindOrAllocQSlot(int projectileId)
        {
            int free = 0;
            float lowestTtl = float.PositiveInfinity;
            for (int i = 0; i < qProjSlots.Length; i++)
            {
                if (qProjSlots[i].ProjectileId == projectileId) return i;
                if (qProjSlots[i].ProjectileId == 0) { free = i; lowestTtl = -1f; }
                else if (qProjSlots[i].Ttl < lowestTtl) { free = i; lowestTtl = qProjSlots[i].Ttl; }
            }
            qProjSlots[free] = new QProjSlot { ProjectileId = projectileId, WakeCooldown = 0f, Ttl = 0.15f };
            return free;
        }

        // ── W: Knife-Reset High-Speed Dash, Path Cut, Knife Pickup Slash & WRefresh ──

        public void PlayWCastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 bladeCoil = heroPos + Vector3.up * 0.86f + right * 0.30f - fwd * 0.10f;
            EmitStar(bladeCoil, fwd * 0.60f, 0.54f, 0.15f, SeverWhite, CrimsonFlash, roll: 18f);
            EmitGlow(bladeCoil, 1.08f, 0.14f, HaloCrimson, HaloCrimsonEnd);
            EmitStepScuff(heroPos + Vector3.up * 0.035f, Quaternion.LookRotation(FlatDir(fwd), Vector3.up));
        }

        public void PlayWDashStart(UnitViews owner, Unit unit, Vector3 startPos, Vector3 dashDir, float groundY)
        {
            dashDir = FlatDir(dashDir);
            Quaternion dashRot = Quaternion.LookRotation(dashDir, Vector3.up);
            Vector3 basePos = new Vector3(startPos.x, groundY, startPos.z);
            Vector3 launchMid = basePos + Vector3.up * 0.92f;
            layer.Riding = true;
            dashTrailCooldown = 0f;

            // 1. Crisp 2D-anime takeoff shock crescent (replaces murky grey WC3 wind cone!)
            EmitAnimeSonicBurst(launchMid + dashDir * 0.26f, dashRot, radius: 1.05f, isCrimson: true);

            // 1b. Live 3D crimson arrowhead slipstream + silver speed lines riding right at Ryougi's leading blade during W dash!
            StopWDashCone(immediate: true);
            wDashConeFx = VfxPlayer.Play(MdxCrimsonDashCone,
                new Vector3(startPos.x, groundY + 0.78f, startPos.z) + dashDir * 0.62f,
                dashRot);
            if (wDashConeFx != null)
            {
                wDashConeFx.Scale = 2.55f;
                if (unit != null) wDashConeFx.BindClock(unit.Id, 1.25f);
            }

            // 2. Bold HeadAtHero anime dash corridor (full baseline width with crisp MBAACC cel edges + obsidian-indigo ink borders!)
            // Layer A: Jagged Midnight Obsidian-Indigo ink backing stroke
            var under = AnimeRibbon(
                wDashUnderMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashUnder", WDashMaxLen, 0.84f, crossed: true),
                SkillFxLayer.Anchor.World, 0.42f);
            ConfigureWDashCorridor(under, launchMid - Vector3.up * 0.02f, dashRot, ahead: 0.56f);
            under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            under.ShapeRect = new Vector4(0.05f, 0.93f, 0.05f, 0.95f);
            under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            under.NoiseScale = new Vector4(0.66f, 1.75f, 0f, 0f);
            under.Chev = new Vector4(1f, 0.90f, 0.85f, 0.0f);
            under.Colors = ObsidianUnderRamp;
            under.HotTint = PureLipWhite;
            under.AgeCurve = DashBodyAge;
            under.ErodeCurve = DashBodyErode;
            under.AlphaCurve = DashBodyAlpha;
            under.Intensity = 1.08f;
            under.Cover = 0.88f;

            // Layer B: Wide blazing Arterial-Crimson cel-anime dash wake
            var body = AnimeRibbon(
                wDashBodyMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashBody", WDashMaxLen, 0.56f, crossed: true),
                SkillFxLayer.Anchor.World, 0.42f);
            ConfigureWDashCorridor(body, launchMid, dashRot, ahead: 0.54f);
            body.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            body.ShapeRect = new Vector4(0.08f, 0.93f, 0.09f, 0.90f);
            body.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            body.NoiseScale = new Vector4(0.68f, 1.75f, 0f, 0f);
            body.Chev = new Vector4(3f, 0.88f, 0.78f, 0.22f);
            body.Colors = CrimsonBladeRamp;
            body.HotTint = PureLipWhite;
            body.AgeCurve = DashBodyAge;
            body.ErodeCurve = DashBodyErode;
            body.AlphaCurve = DashBodyAlpha;
            body.Intensity = 1.38f;
            body.Cover = 0.90f;

            // Layer C: Incandescent pure-white center blade spine
            var core = AnimeRibbon(
                wDashCoreMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashCore", WDashMaxLen, 0.18f, crossed: true),
                SkillFxLayer.Anchor.World, 0.36f);
            ConfigureWDashCorridor(core, launchMid + Vector3.up * 0.015f, dashRot, ahead: 0.72f);
            core.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            core.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
            core.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            core.NoiseScale = new Vector4(0.34f, 1.25f, 0f, 0f);
            core.Chev = new Vector4(3f, 0.42f, 0.38f, 0.38f);
            core.Colors = RazorRimRamp;
            core.HotTint = PureLipWhite;
            core.AgeCurve = DashCoreAge;
            core.ErodeCurve = DashCoreErode;
            core.AlphaCurve = DashCoreAlpha;
            core.Intensity = 1.48f;
            core.Cover = 0.74f;

            // Layer D: Two sleek moonlight-silver flanking air-speed threads conveying supersonic blade rush
            var threads = AnimeRibbon(
                wDashThreadsMesh ??= RyougiShikiFxMeshes.BuildDashAirThreads("RyougiWDashThreads", WDashMaxLen),
                SkillFxLayer.Anchor.World, 0.36f);
            ConfigureWDashCorridor(threads, launchMid, dashRot, ahead: 0.52f);
            threads.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            threads.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            threads.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            threads.NoiseScale = new Vector4(0.32f, 1.05f, 0f, 0f);
            threads.Chev = new Vector4(3f, 0.52f, 0.35f, 0.34f);
            threads.Colors = AirSilkRamp;
            threads.HotTint = IceLipWhite;
            threads.AgeCurve = DashCoreAge;
            threads.ErodeCurve = DashCoreErode;
            threads.AlphaCurve = DashCoreAlpha;
            threads.Intensity = 1.32f;
            threads.Cover = 0.72f;

            // Layer E: Grounded obsidian-crimson pavement slash gouge racing beneath her boots
            var floor = AnimeRibbon(
                wDashFloorMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashFloor", WDashMaxLen, 0.46f, crossed: false),
                SkillFxLayer.Anchor.World, 0.40f);
            ConfigureWDashCorridor(floor, basePos + Vector3.up * 0.042f, dashRot, ahead: 0.28f);
            floor.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            floor.ShapeRect = new Vector4(0.07f, 0.92f, 0.10f, 0.90f);
            floor.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            floor.NoiseScale = new Vector4(0.65f, 1.65f, 0f, 0f);
            floor.Chev = new Vector4(1f, 0.92f, 0.72f, 0.0f);
            floor.Colors = ObsidianUnderRamp;
            floor.HotTint = PureLipWhite;
            floor.AgeCurve = DashBodyAge;
            floor.ErodeCurve = DashBodyErode;
            floor.AlphaCurve = DashBodyAlpha;
            floor.Intensity = 1.04f;
            floor.Cover = 0.88f;

            // 4. Launch burst sparks & dark-ink kickback + ground scuff
            EmitStar(launchMid, dashDir * 1.6f, 0.82f, 0.18f, SeverWhite, CrimsonFlash, roll: 0f);
            EmitGlow(launchMid, 1.75f, 0.17f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(launchMid, new Color(1.0f, 0.18f, 0.26f), 4.8f, 5.4f, 0.18f);

            for (int i = 0; i < 12; i++)
            {
                Vector3 backSpray = (-dashDir * UnityEngine.Random.Range(3.6f, 7.6f)
                    + Vector3.up * UnityEngine.Random.Range(0.4f, 2.4f)
                    + UnityEngine.Random.insideUnitSphere * 1.3f);
                if (i < 8)
                    EmitShard(launchMid + UnityEngine.Random.insideUnitSphere * 0.22f, backSpray,
                        i % 2 == 0 ? SeverWhite : HotScarlet, i % 2 == 0 ? CrimsonFlash : DeepCrimson, lifeMin: 0.14f, lifeMax: 0.25f);
                EmitInkFlake(basePos + Vector3.up * 0.35f + UnityEngine.Random.insideUnitSphere * 0.26f, backSpray * 0.65f, isCrimson: i % 3 != 0, lifeMax: 0.28f);
            }

            EmitStepScuff(basePos + Vector3.up * 0.035f, dashRot);
        }

        /// <summary>Keeps the live 3D crimson arrowhead slipstream locked to Ryougi during W dash.</summary>
        public void UpdateWDashAura(Vector3 heroPos, Vector3 dashDir, float groundY)
        {
            if (wDashConeFx == null || wDashConeFx.Destroyed) return;
            dashDir = FlatDir(dashDir);
            wDashConeFx.SetControlPoint(0,
                new Vector3(heroPos.x, groundY + 0.78f, heroPos.z) + dashDir * 0.62f,
                Quaternion.LookRotation(dashDir, Vector3.up));
        }

        /// <summary>Live per-step crimson sparks &amp; obsidian droplets peeling cleanly off Ryougi's tanto during W dash.</summary>
        public void EmitWDashTrailStep(Vector3 heroPos, Vector3 dashDir)
        {
            if (dashTrailCooldown > 0f) return;
            dashTrailCooldown = 0.018f;
            dashDir = FlatDir(dashDir);
            Vector3 right = Vector3.Cross(Vector3.up, dashDir).normalized;
            Vector3 at = heroPos + Vector3.up * 0.88f - dashDir * 0.18f + right * UnityEngine.Random.Range(-0.32f, 0.32f);
            Vector3 vel = -dashDir * UnityEngine.Random.Range(4.2f, 7.8f) + right * UnityEngine.Random.Range(-1.6f, 1.6f) + Vector3.up * UnityEngine.Random.Range(0.2f, 1.5f);
            bool hot = UnityEngine.Random.value < 0.42f;
            EmitShard(at, vel, hot ? SeverWhite : HotScarlet, hot ? CrimsonFlash : DeepCrimson, lifeMin: 0.13f, lifeMax: 0.22f);
            EmitInkFlake(at - Vector3.up * 0.12f, vel * 0.55f, isCrimson: UnityEngine.Random.value < 0.68f, lifeMax: 0.26f);
        }

        /// <summary>Wide sweeping crimson-obsidian Death-Line sever on every enemy sliced during W dash.</summary>
        public void PlayWDashHit(UnitViews owner, Unit unit, Vector3 victimPos, Vector3 dashDir, float groundY)
        {
            dashDir = FlatDir(dashDir);
            Quaternion dashRot = Quaternion.LookRotation(dashDir, Vector3.up);
            Vector3 right = dashRot * Vector3.right;
            Vector3 impactPoint = new Vector3(victimPos.x, groundY + 0.96f, victimPos.z);
            Quaternion arcRot = dashRot * Quaternion.Euler(+16f, -14f, -24f);
            Vector3 arcOrigin = impactPoint - dashDir * 0.42f;

            // 1. Wide bold calligraphic crimson-obsidian pass-through cleave readable at 15 m gameplay zoom!
            var mainMesh  = wHitMainMesh  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiWHitMain",  -82f, +104f, 1.38f, 2.02f, 0.74f, WHitArcLen);
            var underMesh = wHitUnderMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiWHitUnder", -92f, +112f, 1.40f, 2.14f, 1.02f, WHitArcLen);
            var sheenMesh = wHitSheenMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiWHitSheen", -62f, +108f, 1.44f, 2.06f, 0.20f, WHitArcLen);
            var whipMesh  = wHitWhipMesh  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiWHitWhip",      -64f, +112f, 2.08f, WHitArcLen);

            EmitCalligraphicBladeLayers(
                arcOrigin, arcRot, WHitArcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: CrimsonBladeRamp,
                life: 0.34f,
                headTime: 0.040f,
                ageCurve: SlashAge,
                erodeCurve: SlashErode,
                alphaCurve: SlashAlpha,
                intensity: 1.48f);

            // 2. Crisp razor anime Death-Line sever accents (zero gore blood droplets or missing-texture smears!)
            SpawnMdx(owner, unit, MdxFlashLine,
                impactPoint,
                dashRot * Quaternion.Euler(0f, -44f, -32f),
                scale: 0.165f, duration: 0.25f, speedMult: 1.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxCutSilver,
                impactPoint - dashDir * 0.04f,
                dashRot * Quaternion.Euler(0f, 0f, -30f),
                scale: 1.88f, duration: 0.24f, speedMult: 3.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxCutSilver,
                impactPoint + dashDir * 0.06f,
                dashRot * Quaternion.Euler(0f, 0f, +52f),
                scale: 1.18f, duration: 0.21f, speedMult: 3.60f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            // 3. Obsidian-cored arterial-crimson Death-Line sever cross + directional blade sparks along dash vector
            EmitImpactCross(impactPoint, 2.45f, 3.85f, 0.30f, 0.30f, HotScarlet, DeepCrimson, -28f, cover: 0.97f);
            EmitCut(impactPoint, 1.88f, 2.95f, 0.115f, 0.25f, ObsidianInk, ObsidianInk, -28f, cover: 0.98f);
            EmitStar(impactPoint, dashDir * 1.3f, 0.96f, 0.20f, SeverWhite, CrimsonFlash, roll: -28f);
            EmitGlow(impactPoint, 2.10f, 0.20f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(impactPoint + Vector3.up * 0.22f, new Color(1.0f, 0.16f, 0.26f), 6.5f, 6.4f, 0.22f);

            EmitArcDebris(arcOrigin, arcRot, -82f, +104f, 1.90f, shards: 14, flakes: 14);
            for (int i = 0; i < 14; i++)
            {
                bool bright = i % 3 == 0;
                Vector3 dir = (dashDir * 1.25f + right * UnityEngine.Random.Range(-0.58f, 0.58f) + Vector3.up * UnityEngine.Random.Range(-0.25f, 0.58f)).normalized;
                EmitShard(impactPoint + dir * UnityEngine.Random.Range(0.06f, 0.22f), dir * UnityEngine.Random.Range(6.8f, 12.2f),
                    bright ? SeverWhite : HotScarlet, bright ? CrimsonFlash : DeepCrimson, lifeMin: 0.15f, lifeMax: 0.27f);
                if (i < 10)
                    EmitInkFlake(impactPoint + UnityEngine.Random.insideUnitSphere * 0.20f, dir * UnityEngine.Random.Range(2.8f, 5.8f), isCrimson: i % 3 != 0, lifeMax: 0.32f);
            }

            EmitGroundCutScar(new Vector3(victimPos.x, groundY, victimPos.z), dashRot * Quaternion.Euler(0f, -26f, 0f));
        }

        /// <summary>Full 360-degree crimson-obsidian circular slash on picking up a ground knife (matches <c>PickupSlashRadius</c> 1:1).</summary>
        public void PlayKnifePickupSlash(UnitViews owner, Unit unit, Vector3 centerGroundPos, Vector3 forward, float slashRadiusMeters)
        {
            forward = FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 center = new Vector3(centerGroundPos.x, centerGroundPos.y + 0.88f, centerGroundPos.z);
            float rOuter = Mathf.Clamp(slashRadiusMeters, 1.35f, 2.40f);
            float scaleRatio = rOuter / 2.10f;

            // 1. Unified seamless overlapping spiral (384 deg) circular slash matching the exact AoE hit radius (2.10 m)!
            var mainMesh  = pickupMainMesh  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiPickupMain",  -188f, +196f, 1.62f, 2.12f, 0.82f, PickupArcLen);
            var underMesh = pickupUnderMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiPickupUnder", -196f, +204f, 1.64f, 2.22f, 1.08f, PickupArcLen);
            var sheenMesh = pickupSheenMesh ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiPickupSheen", -172f, +198f, 1.70f, 2.15f, 0.20f, PickupArcLen);
            var whipMesh  = pickupWhipMesh  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiPickupWhip",      -178f, +200f, 2.16f, PickupArcLen);

            EmitCalligraphicBladeLayers(
                center, fwdRot * Quaternion.Euler(4f, 0f, -6f), PickupArcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: CrimsonBladeRamp,
                life: 0.34f,
                headTime: 0.056f,
                ageCurve: SlashAge,
                erodeCurve: SlashErode,
                alphaCurve: SlashAlpha,
                intensity: 1.44f);

            // 1b. Inner arterial-crimson cel shockwave ring filling the center so the 360 cleave feels explosive!
            var innerRing = AnimeRibbon(
                pickupInnerRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiPickupInnerRing", 1.15f, 0.34f, PickupInnerRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            innerRing.Position = center - Vector3.up * 0.08f;
            innerRing.Rotation = fwdRot;
            innerRing.PathLength = innerRing.TrailLength = PickupInnerRingLen;
            innerRing.HeadSpeed = PickupInnerRingLen / 0.044f;
            innerRing.HeadStops = true;
            innerRing.GrowTo = 0.56f;
            innerRing.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            innerRing.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            innerRing.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            innerRing.NoiseScale = new Vector4(0.38f, 0.90f, 0f, 0f);
            innerRing.Chev = new Vector4(3f, 0.78f, 0.55f, 0.26f);
            innerRing.Colors = CrimsonBladeRamp;
            innerRing.HotTint = PureLipWhite;
            innerRing.AgeCurve = RefreshRingAge;
            innerRing.ErodeCurve = RefreshRingErode;
            innerRing.AlphaCurve = RefreshRingAlpha;
            innerRing.Intensity = 1.40f;
            innerRing.Cover = 0.84f;

            // 2. Razor anime flash-cut (innerRing already supplies the crisp 2D shockwave!)
            SpawnMdx(owner, unit, MdxCutSilver,
                center,
                fwdRot * Quaternion.Euler(0f, 0f, -18f),
                scale: 1.75f * scaleRatio, duration: 0.24f, speedMult: 3.30f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);

            // 3. Center blade flash + 360 tangential sparks/ink + 3-cut ground star
            EmitStar(center, Vector3.up * 0.6f, 0.96f, 0.20f, SeverWhite, CrimsonFlash, roll: 0f);
            EmitGlow(center, 2.25f, 0.20f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(center + Vector3.up * 0.22f, new Color(1.0f, 0.16f, 0.26f), 6.2f, 6.4f, 0.22f);

            EmitArcDebris(center, fwdRot, -180f, +180f, rOuter * 0.92f, shards: 18, flakes: 18);
            for (int c = 0; c < 3; c++)
                EmitGroundCutScar(centerGroundPos + Vector3.up * (c * 0.004f), fwdRot * Quaternion.Euler(0f, c * 60f - 30f, 0f));
        }

        /// <summary>Focused Death-Line slash impact on each enemy caught in Ryougi's 360 knife-pickup AoE.</summary>
        public void PlayKnifePickupEnemyHit(UnitViews owner, Unit unit, Vector3 victimPos, Vector3 centerPos, float floorY)
        {
            Vector3 outDir = FlatDir(victimPos - centerPos);
            Quaternion outRot = Quaternion.LookRotation(outDir, Vector3.up);
            Vector3 hitAt = new Vector3(victimPos.x, floorY + 1.02f, victimPos.z);

            SpawnMdx(owner, unit, MdxCutSilver, hitAt, outRot * Quaternion.Euler(0f, 0f, -28f),
                scale: 1.62f, duration: 0.24f, speedMult: 3.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: true);
            EmitImpactCross(hitAt, 1.95f, 3.15f, 0.25f, 0.26f, HotScarlet, DeepCrimson, -28f, cover: 0.96f);
            EmitCut(hitAt, 1.40f, 2.20f, 0.095f, 0.22f, ObsidianInk, ObsidianInk, -28f, cover: 0.98f);
            EmitStar(hitAt, outDir * 1.1f, 0.72f, 0.18f, SeverWhite, CrimsonFlash, roll: -28f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = (outDir * 1.2f + UnityEngine.Random.insideUnitSphere * 0.55f).normalized;
                EmitShard(hitAt + d * 0.08f, d * UnityEngine.Random.Range(6.0f, 10.8f),
                    i % 2 == 0 ? SeverWhite : HotScarlet, i % 2 == 0 ? CrimsonFlash : DeepCrimson, lifeMin: 0.12f, lifeMax: 0.22f);
            }
        }

        /// <summary>Unmistakable Mystic Ice-Blue resonance cue signalling instant W cooldown reset.</summary>
        public void PlayWRefreshCue(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 eyePos = heroPos + Vector3.up * 1.44f + fwd * 0.14f;
            Vector3 waistPos = heroPos + Vector3.up * 0.92f;

            // 1. Crisp expanding Mystic Ice-Blue anime reset ring around Ryougi
            var ring = AnimeRibbon(
                wRefreshRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiWRefreshRing", 0.96f, 0.24f, RefreshRingLen),
                SkillFxLayer.Anchor.World, 0.30f);
            ring.Position = waistPos;
            ring.Rotation = heroRot;
            ring.PathLength = ring.TrailLength = RefreshRingLen;
            ring.HeadSpeed = RefreshRingLen / 0.044f;
            ring.HeadStops = true;
            ring.GrowTo = 0.64f;
            ring.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            ring.ShapeRect = new Vector4(0.03f, 0.92f, 0.12f, 0.90f);
            ring.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            ring.NoiseScale = new Vector4(0.32f, 0.80f, 0f, 0f);
            ring.Chev = new Vector4(3f, 0.80f, 0.45f, 0.30f);
            ring.Colors = MysticRefreshRamp;
            ring.HotTint = IceLipWhite;
            ring.AgeCurve = RefreshRingAge;
            ring.ErodeCurve = RefreshRingErode;
            ring.AlphaCurve = RefreshRingAlpha;
            ring.Intensity = 1.42f;
            ring.Cover = 0.84f;

            // 2. Pinpoint Mystic Eyes glint + rising Mystic Ice-Blue needles
            EmitStar(eyePos, fwd * 0.30f, 0.82f, 0.22f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(eyePos, 1.42f, 0.20f, HaloMystic, HaloMysticEnd);
            layer.Flash(waistPos, new Color(0.28f, 0.76f, 1.00f), 3.8f, 4.6f, 0.16f);
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                EmitShard(waistPos + radial * 0.45f, radial * 2.6f + Vector3.up * UnityEngine.Random.Range(4.0f, 6.4f),
                    MysticCore, MysticGlint, lifeMin: 0.15f, lifeMax: 0.24f);
            }
        }

        static void ConfigureWDashCorridor(SkillFxLayer.Elem e, Vector3 pos, Quaternion rot, float ahead)
        {
            e.Position = pos;
            e.Rotation = rot;
            e.HeadAtHero = true;
            e.HeadAhead = ahead;
            e.PathLength = WDashMaxLen;
            e.TrailLength = 0.05f;
        }

        // ── R ("Четыре шага к разрыву") — Delegated to RyougiShikiRFx ───────

        public void PlayRCastGlint(Vector3 heroPos, Quaternion heroRot) =>
            rFx.PlayRCastGlint(heroPos, heroRot);

        public void PlayRThrust(UnitViews owner, Unit unit, int index, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY) =>
            rFx.PlayRThrust(owner, unit, index, casterPos, forward, hitPos, groundY);

        public void PlayRLaunch(UnitViews owner, Unit unit, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY) =>
            rFx.PlayRLaunch(owner, unit, casterPos, forward, hitPos, groundY);

        public void PlayRVault(UnitViews owner, Unit unit, Vector3 takeoffPos, Vector3 lookForward, Vector3 vaultBackDir, float groundY) =>
            rFx.PlayRVault(owner, unit, takeoffPos, lookForward, vaultBackDir, groundY);

        public void PlayRVaultApexGlint(Vector3 heroPos, Quaternion heroRot) =>
            rFx.PlayRVaultApexGlint(heroPos, heroRot);

        public void PlayRKnifeThrow(UnitViews owner, Unit unit, Vector3 casterAirPos, Vector3 aimDir, float knifePlaneY, float targetDistMeters) =>
            rFx.PlayRKnifeThrow(owner, unit, casterAirPos, aimDir, knifePlaneY, targetDistMeters);

        public void EmitAirKnifeWake(Vector3 knifePos, Quaternion knifeRot, float traveledMeters = 99f) =>
            rFx.EmitAirKnifeWake(knifePos, knifeRot, traveledMeters);

        public void PlayRKnifeFinisher(UnitViews owner, Unit unit, Vector3 hitAirPos, Vector3 knifeDir, Vector3 knifeDropGroundPos) =>
            rFx.PlayRKnifeFinisher(owner, unit, hitAirPos, knifeDir, knifeDropGroundPos);

        // ── Shared 3-Layer Sculpted Calligraphic Brushstroke Emitter ────────

        /// <summary>
        /// Emits ONE richly layered anime brushstroke in the unified Crimson / Obsidian-Ink / Razor-Rim palette:
        /// (1) Wide jagged Obsidian Sumi-Ink backing (<c>Slash_09_hw</c>) bursting behind &amp; around the blade,
        /// (2) Saturated carved Crimson blade body (<c>Slash_16</c> with soft organic noise striations — never chalky white!),
        /// (3) Narrow jagged Razor-White cutting lip (<c>Slash_05_hw_Blur</c>, outer 15% only) + 1 tight outer air-edge.
        /// </summary>
        internal void EmitCalligraphicBladeLayers(
            Vector3 origin,
            Quaternion rot,
            float arcLen,
            Mesh mainMesh,
            Mesh underMesh,
            Mesh sheenMesh,
            Mesh whipMesh,
            in SkillFxLayer.Ramp mainRamp,
            float life,
            float headTime,
            AnimationCurve ageCurve,
            AnimationCurve erodeCurve,
            AnimationCurve alphaCurve,
            float intensity)
        {
            bool isCool = mainRamp.C0.z > mainRamp.C0.x * 1.15f;
            var underRamp = isCool ? MysticUnderRamp : ObsidianUnderRamp;
            var rimRamp   = isCool ? IceRimRamp : RazorRimRamp;
            var whipRamp  = isCool ? MysticRefreshRamp : CrimsonBladeRamp;
            var lipTint   = isCool ? IceLipWhite : PureLipWhite;

            // Layer 1: Jagged Midnight Obsidian-Indigo anime ink backing (full wide silhouette, zero fuzzy smoke!)
            var under = AnimeRibbon(underMesh, SkillFxLayer.Anchor.World, life + 0.03f);
            under.Position = origin - Vector3.up * 0.028f;
            under.Rotation = rot;
            under.PathLength = arcLen;
            under.TrailLength = arcLen;
            under.HeadSpeed = arcLen / (headTime * 1.16f);
            under.HeadStops = true;
            under.GrowTo = 0.24f;
            under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            under.ShapeRect = new Vector4(0.05f, 0.93f, 0.05f, 0.95f);
            under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            under.NoiseScale = new Vector4(0.60f, 1.50f, 0f, 0f);
            under.Chev = new Vector4(1f, 0.92f, 0.85f, 0.0f);
            under.Colors = underRamp;
            under.HotTint = lipTint;
            under.AgeCurve = UnderAge;
            under.ErodeCurve = UnderErode;
            under.AlphaCurve = UnderAlpha;
            under.Intensity = 1.08f;
            under.Cover = 0.90f;

            // Layer 2: Full-width razor MBAACC cel-anime blade body (tight ~12.5% white lip + huge saturated body + indigo outline!)
            var main = AnimeRibbon(mainMesh, SkillFxLayer.Anchor.World, life);
            main.Position = origin;
            main.Rotation = rot;
            main.PathLength = arcLen;
            main.TrailLength = arcLen * 0.94f;
            main.HeadSpeed = arcLen / headTime;
            main.HeadStops = true;
            main.GrowTo = 0.16f;
            main.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            main.ShapeRect = new Vector4(0.08f, 0.93f, 0.09f, 0.90f);
            main.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            main.NoiseScale = new Vector4(0.45f, 1.65f, 0f, 0f);
            main.Chev = new Vector4(0f, 0.95f, 0.80f, 0.125f);
            main.Colors = mainRamp;
            main.HotTint = lipTint;
            main.AgeCurve = ageCurve;
            main.ErodeCurve = erodeCurve;
            main.AlphaCurve = alphaCurve;
            main.Intensity = intensity * 0.96f;
            main.Cover = 0.92f;

            // Layer 3: Ultra-tight outer-edge specular glint (intensifies the razor lip without fattening the white band!)
            var sheen = AnimeRibbon(sheenMesh, SkillFxLayer.Anchor.World, life - 0.02f);
            sheen.Position = origin + Vector3.up * 0.016f;
            sheen.Rotation = rot;
            sheen.PathLength = arcLen;
            sheen.TrailLength = arcLen * 0.76f;
            sheen.HeadSpeed = arcLen / (headTime * 0.92f);
            sheen.HeadStops = true;
            sheen.GrowTo = 0.10f;
            sheen.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            sheen.ShapeRect = new Vector4(0.05f, 0.92f, 0.10f, 0.92f);
            sheen.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            sheen.NoiseScale = new Vector4(0.48f, 1.45f, 0f, 0f);
            sheen.Chev = new Vector4(2f, 0.45f, 0.40f, 0.14f);
            sheen.Colors = rimRamp;
            sheen.HotTint = lipTint;
            sheen.AgeCurve = SheenAge;
            sheen.ErodeCurve = SheenErode;
            sheen.AlphaCurve = SheenAlpha;
            sheen.Intensity = intensity * 1.08f;
            sheen.Cover = 0.48f;

            // Layer 4: Parallel Melty Blood kinetic speed-arc floating crisply just outside the blade perimeter
            var whip = AnimeRibbon(whipMesh, SkillFxLayer.Anchor.World, life - 0.01f);
            whip.Position = origin + Vector3.up * 0.024f;
            whip.Rotation = rot;
            whip.PathLength = arcLen;
            whip.TrailLength = arcLen * 0.80f;
            whip.HeadSpeed = arcLen / (headTime * 0.92f);
            whip.HeadStops = true;
            whip.GrowTo = 0.22f;
            whip.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            whip.ShapeRect = new Vector4(0.03f, 0.92f, 0.12f, 0.90f);
            whip.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            whip.NoiseScale = new Vector4(0.35f, 0.85f, 0f, 0f);
            whip.Chev = new Vector4(3f, 0.82f, 0.45f, 0.34f);
            whip.Colors = whipRamp;
            whip.HotTint = lipTint;
            whip.AgeCurve = AirWhipAge;
            whip.ErodeCurve = AirWhipErode;
            whip.AlphaCurve = AirWhipAlpha;
            whip.Intensity = 1.32f;
            whip.Cover = 0.88f;
        }

        /// <summary>
        /// Crisp 2D-anime forward-swept takeoff / throw air-break crescent (replaces murky grey WC3 wind cones with a
        /// stylistically matching cel-anime shockwave).
        /// </summary>
        internal void EmitAnimeSonicBurst(Vector3 pos, Quaternion rot, float radius, bool isCrimson)
        {
            bool large = radius >= 0.88f;
            float len = large ? SonicLargeLen : SonicSmallLen;
            Mesh mesh = large
                ? (sonicBurstLargeMesh ??= RyougiShikiFxMeshes.BuildAnimeSonicCrescent("RyougiSonicBurstL", 1.05f, 0.32f, SonicLargeLen))
                : (sonicBurstSmallMesh ??= RyougiShikiFxMeshes.BuildAnimeSonicCrescent("RyougiSonicBurstS", 0.72f, 0.24f, SonicSmallLen));

            var burst = AnimeRibbon(mesh, SkillFxLayer.Anchor.World, 0.20f);
            burst.Position = pos;
            burst.Rotation = rot;
            burst.PathLength = burst.TrailLength = len;
            burst.HeadSpeed = len / 0.026f;
            burst.HeadStops = true;
            burst.GrowTo = 0.42f;
            burst.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            burst.ShapeRect = new Vector4(0.06f, 0.94f, 0.08f, 0.92f);
            burst.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            burst.NoiseScale = new Vector4(0.42f, 1.15f, 0f, 0f);
            burst.Chev = new Vector4(0f, 0.88f, 0.72f, 0.16f);
            burst.Colors = isCrimson ? CrimsonBladeRamp : AirSilkRamp;
            burst.HotTint = isCrimson ? PureLipWhite : IceLipWhite;
            burst.AgeCurve = SonicAge;
            burst.ErodeCurve = SonicErode;
            burst.AlphaCurve = SonicAlpha;
            burst.Intensity = isCrimson ? 1.38f : 1.30f;
            burst.Cover = isCrimson ? 0.90f : 0.84f;
        }

        // ── WC3 MDX Spawn Helper (always Scale + BindClock + true HueShift, targetId == -1) ──

        internal static VfxPlayer.Effect SpawnMdx(
            UnitViews owner,
            Unit unit,
            string path,
            Vector3 pos,
            Quaternion rot,
            float scale,
            float duration,
            float speedMult = 1f,
            float hueShift = 0f,
            Color? tint = null,
            bool destroyImmediate = false,
            int sequenceIndex = -1)
        {
            VfxPlayer.Effect fx;
            if (owner != null)
            {
                fx = owner.SpawnTimed(path, unit, -1, null, duration, pos, rot, destroyImmediate: destroyImmediate, clockMultiplier: speedMult);
            }
            else
            {
                fx = VfxPlayer.Play(path, pos, rot);
                if (fx != null && unit != null) fx.BindClock(unit.Id, speedMult);
            }
            if (fx == null) return null;
            fx.Scale = scale;
            if (sequenceIndex >= 0)
                fx.SetSequence(sequenceIndex);
            if (fx.Mdx != null && Mathf.Abs(hueShift) > 1e-3f)
                fx.Mdx.HueShift = hueShift;
            if (tint.HasValue)
                fx.SetTint(tint.Value);
            return fx;
        }

        // ── Sprite Primitives ───────────────────────────────────────────────

        internal void EmitCut(Vector3 at, float fromLen, float toLen, float thick, float life, Color from, Color to, float rollDeg, float delay = 0f, float cover = 0.94f)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Cross,
                Position = at,
                Roll = rollDeg,
                Delay = delay,
                Life = life,
                SizeFrom = new Vector2(fromLen, thick),
                SizeTo = new Vector2(toLen, thick * 0.16f),
                From = from,
                To = to,
                Cover = cover,
            });
        }

        internal void EmitImpactCross(Vector3 at, float fromLen, float toLen, float thick, float life, Color from, Color to, float rollDeg, float cover = 0.95f)
        {
            EmitCut(at, fromLen, toLen, thick, life, from, to, rollDeg, cover: cover);
            EmitCut(at, fromLen * 0.66f, toLen * 0.70f, thick * 0.65f, life * 0.88f, from, to, rollDeg + 82f, delay: 0.008f, cover: cover * 0.94f);
        }

        internal void EmitArcDebris(Vector3 origin, Quaternion arcRot, float fromDeg, float toDeg, float radius, int shards, int flakes)
        {
            float dirSign = toDeg >= fromDeg ? 1f : -1f;
            for (int i = 0; i < shards; i++)
            {
                float f = UnityEngine.Random.Range(0.20f, 0.96f);
                float a = Mathf.Lerp(fromDeg, toDeg, f) * Mathf.Deg2Rad;
                var radialLocal = new Vector3(Mathf.Sin(a) * 0.96f, 0f, Mathf.Cos(a) * 1.12f);
                var tangLocal = new Vector3(Mathf.Cos(a) * dirSign, 0f, -Mathf.Sin(a) * dirSign).normalized;
                Vector3 worldPos = origin + arcRot * (radialLocal * (radius * UnityEngine.Random.Range(0.84f, 1.00f)));
                // Stream sleekly TANGENT along the blade motion (zero spiky outward eyelashes!)
                Vector3 vel = arcRot * (tangLocal * UnityEngine.Random.Range(5.6f, 8.8f) + radialLocal.normalized * UnityEngine.Random.Range(0.55f, 1.35f))
                    + Vector3.up * UnityEngine.Random.Range(-0.25f, 0.90f);
                bool brightRim = (i % 4 == 0);
                EmitShard(worldPos, vel, brightRim ? SeverWhite : HotScarlet, brightRim ? CrimsonFlash : DeepCrimson, delay: f * 0.036f, lifeMin: 0.11f, lifeMax: 0.20f);
            }
            for (int i = 0; i < flakes; i++)
            {
                float f = UnityEngine.Random.Range(0.18f, 0.98f);
                float a = Mathf.Lerp(fromDeg, toDeg, f) * Mathf.Deg2Rad;
                var radialLocal = new Vector3(Mathf.Sin(a) * 0.96f, 0f, Mathf.Cos(a) * 1.12f);
                var tangLocal = new Vector3(Mathf.Cos(a) * dirSign, 0f, -Mathf.Sin(a) * dirSign).normalized;
                Vector3 worldPos = origin + arcRot * (radialLocal * (radius * UnityEngine.Random.Range(0.74f, 0.98f)));
                Vector3 vel = arcRot * (tangLocal * UnityEngine.Random.Range(2.8f, 5.2f) + radialLocal.normalized * UnityEngine.Random.Range(0.7f, 1.6f))
                    + Vector3.up * UnityEngine.Random.Range(0.2f, 1.2f);
                EmitInkFlake(worldPos, vel, isCrimson: (i % 3 != 0), delay: f * 0.038f + 0.012f, lifeMax: 0.23f);
            }
        }

        internal void EmitGroundCutScar(Vector3 groundPos, Quaternion rot)
        {
            var scar = AnimeRibbon(
                groundScarMesh ??= RyougiShikiFxMeshes.BuildGroundStrip("RyougiGroundCutScar", GroundScarLen, 0.34f),
                SkillFxLayer.Anchor.World, 0.44f);
            scar.Position = groundPos + Vector3.up * 0.042f - (rot * Vector3.forward) * (GroundScarLen * 0.5f);
            scar.Rotation = rot;
            scar.PathLength = scar.TrailLength = GroundScarLen;
            scar.HeadSpeed = GroundScarLen / 0.040f;
            scar.HeadStops = true;
            scar.GrowTo = 0.24f;
            scar.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            scar.ShapeRect = new Vector4(0.07f, 0.92f, 0.10f, 0.90f);
            scar.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            scar.NoiseScale = new Vector4(0.55f, 1.25f, 0f, 0f);
            scar.Chev = new Vector4(3f, 0.88f, 0.65f, 0.18f);
            scar.Colors = CrimsonBladeRamp;
            scar.HotTint = PureLipWhite;
            scar.AgeCurve = ScarAge;
            scar.ErodeCurve = ScarErode;
            scar.AlphaCurve = ScarAlpha;
            scar.Intensity = 1.18f;
            scar.Cover = 0.92f;
        }

        internal void EmitStar(Vector3 at, Vector3 velocity, float size, float life, Color from, Color to, float roll = 0f, float delay = 0f)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = at,
                Velocity = velocity,
                Drag = 4.5f,
                Delay = delay,
                Life = life,
                Roll = roll,
                SizeFrom = Vector2.one * size,
                SizeTo = Vector2.one * (size * 0.22f),
                From = from,
                To = to,
                Cover = 0.25f,
            });
        }

        internal void EmitGlow(Vector3 at, float size, float life, Color from, Color to, float delay = 0f)
        {
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot,
                Position = at,
                Delay = delay,
                Life = life,
                SizeFrom = Vector2.one * size,
                SizeTo = Vector2.one * (size * 1.15f),
                From = from,
                To = to,
                Cover = 0f,
            });
        }

        internal void EmitShard(Vector3 at, Vector3 velocity, Color from, Color to, float delay = 0f, float lifeMin = 0.13f, float lifeMax = 0.23f)
        {
            float len = UnityEngine.Random.Range(0.26f, 0.48f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot,
                Stretch = true,
                Position = at,
                Velocity = velocity,
                Drag = 5.6f,
                Gravity = 1.4f,
                Delay = delay,
                Life = UnityEngine.Random.Range(lifeMin, lifeMax),
                SizeFrom = new Vector2(0.036f, len),
                SizeTo = new Vector2(0.018f, len * 0.28f),
                From = from,
                To = to,
                Cover = 0.52f,
            });
        }

        internal void EmitInkFlake(Vector3 at, Vector3 velocity, bool isCrimson, float delay = 0f, float lifeMax = 0.26f)
        {
            float s = UnityEngine.Random.Range(0.08f, 0.17f);
            Color from = isCrimson ? BloodCarmine : GunmetalInk;
            Color to = isCrimson ? GarnetInk : ObsidianInk;
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = (Tile)((int)Tile.Flake0 + UnityEngine.Random.Range(0, 4)),
                Position = at,
                Velocity = velocity,
                Drag = 3.8f,
                Gravity = 0.8f,
                Delay = delay,
                Life = UnityEngine.Random.Range(0.15f, lifeMax),
                Roll = UnityEngine.Random.Range(0f, 360f),
                Spin = UnityEngine.Random.Range(-280f, 280f),
                SizeFrom = Vector2.one * s,
                SizeTo = Vector2.one * (s * 0.32f),
                From = from,
                To = to,
                Cover = 0.92f,
            });
        }

        internal void EmitStepScuff(Vector3 groundPos, Quaternion rot)
        {
            var scuff = AnimeRibbon(
                scuffMesh ??= RyougiShikiFxMeshes.BuildGroundStrip("RyougiStepScuff", ScuffLen, 0.16f),
                SkillFxLayer.Anchor.World, 0.22f);
            scuff.Position = groundPos - (rot * Vector3.forward) * 0.20f;
            scuff.Rotation = rot;
            scuff.PathLength = scuff.TrailLength = ScuffLen;
            scuff.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            scuff.ShapeRect = new Vector4(0.08f, 0.92f, 0.14f, 0.90f);
            scuff.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            scuff.NoiseScale = new Vector4(0.90f, 0.90f, 0f, 0f);
            scuff.Chev = new Vector4(1f, 0.85f, 0.55f, 0.0f);
            scuff.Colors = ScuffRamp;
            scuff.HotTint = IceLipWhite;
            scuff.AgeCurve = Line(0f, 0.25f, 0.22f, 0.90f);
            scuff.ErodeCurve = ScuffErode;
            scuff.AlphaCurve = ScuffAlpha;
            scuff.Intensity = 0.82f;
            scuff.Cover = 0.82f;
        }

        internal static Vector3 FlatDir(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        }

        static Color Hdr(int rgb, float brightness) => SkillFxLayer.Ramp.Hdr(rgb, brightness);

        internal static AnimationCurve Line(params float[] tv)
        {
            var keys = new Keyframe[tv.Length / 2];
            for (int i = 0; i < keys.Length; i++)
            {
                float t = tv[i * 2];
                float val = tv[i * 2 + 1];
                float slopeIn = i > 0 ? (val - tv[i * 2 - 1]) / (t - tv[i * 2 - 2]) : 0f;
                float slopeOut = i < keys.Length - 1 ? (tv[i * 2 + 3] - val) / (tv[i * 2 + 2] - t) : 0f;
                keys[i] = new Keyframe(t, val, slopeIn, slopeOut);
            }
            return new AnimationCurve(keys);
        }
    }
}
