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

        // ── Clean, non-smoky audited WC3 MDX accents (100% cohesive BY_Wood / crimson anime lineage; zero muddy clouds!) ──
        public const string MdxCrimsonWaveSlash = "war3mapimported/by_wood_effect_order_dange_bh3_daoguang_1_2_red.mdx"; // crimson calligraphic blade wave (seq[1] death swipe)
        public const string MdxCrimsonDashCone  = "war3mapimported/chongcitexiao.mdx";     // 0.50s 3D crimson arrowhead dash slipstream + silver speed lines + V-wake (W dash)
        public const string MdxAnimeWindCone    = "war3mapimported/by_wood_eff_ord_dange_wid_chongfengqiliu.mdx"; // crisp black-ink-outlined anime sonic air-break cone (W Launch, R Launch, Vault, Knife Throw)
        public const string MdxBloodSlash       = "war3mapimported/blood_slash.mdx";       // 0.33s crisp crimson X-sever impact burst
        public const string MdxMysticSever      = "war3mapimported/by_wood_effect_order_dange_liangyishi_zhisizhimoyanzhanji.mdx"; // Ryougi Mystic Eyes petal + cross sever
        public const string MdxCutSilver        = "war3mapimported/re1.mdx";               // 1-frame razor Death-Line slice (HueShift 0.41 -> crimson-white)
        public const string MdxFlashLine        = "war3mapimported/zhanji-blue-shu.mdx";   // 0.33s razor cut-beam (HueShift 0.41 -> pure crimson + white core)
        public const string MdxAirKickRing      = "war3mapimported/white-qiquan.mdx";      // crisp white expanding air-kick ring (Vault)
        public const string MdxSonicCone        = "war3mapimported/cf2.mdx";               // 0.27s aerodynamic white release cone (Knife Throw)

        internal const float CrimsonHueShiftFromBlue = 0.41f; // Rotates WC3 sapphire-blue VFX cleanly to arterial crimson with white core

        // ── Unified Kara no Kyoukai Linear HDR Palette (Incandescent Razor-White + Blazing Arterial Scarlet + Obsidian Sumi-Ink) ──
        // Subtle rose G/B lift on HotScarlet/CrimsonFlash lets the cutting core cleanly cross URP Bloom threshold without turning orange.
        internal static readonly Color BladeWhite      = Hdr(0xFFF6F9, 3.45f);
        internal static readonly Color SilverEdge      = Hdr(0xE2EAF6, 2.35f);
        internal static readonly Color GunmetalInk     = Hdr(0x323646, 0.95f);
        internal static readonly Color CharcoalInk     = Hdr(0x181822, 0.68f);
        internal static readonly Color ObsidianInk     = Hdr(0x0D040C, 0.58f);

        internal static readonly Color SeverWhite      = Hdr(0xFFF2F5, 3.80f);
        internal static readonly Color HotScarlet      = Hdr(0xFF283E, 3.15f);
        internal static readonly Color CrimsonFlash    = Hdr(0xE81228, 2.50f);
        internal static readonly Color BloodCarmine    = Hdr(0xB40A1E, 1.78f);
        internal static readonly Color DeepCrimson     = Hdr(0x6E0512, 1.18f);
        internal static readonly Color GarnetInk       = Hdr(0x34030B, 0.82f);

        // Restrained Mystic Eyes turquoise — used ONLY for Mystic Eyes glints, WRefresh, QRicochetKnife, F outbound/turn & W-ready knives
        internal static readonly Color MysticCore      = Hdr(0xF0FFFE, 3.10f);
        internal static readonly Color MysticGlint     = Hdr(0x28F0E0, 2.50f);

        internal static readonly Color SilverHotTint   = new Color(0.98f, 0.96f, 1.00f, 1f);
        internal static readonly Color CrimsonHotTint  = new Color(1.00f, 0.84f, 0.88f, 1f);

        internal static readonly Color HaloSilver      = Hdr(0xF0E2E8, 0.58f);
        internal static readonly Color HaloSilverEnd   = Hdr(0x682438, 0.05f);
        internal static readonly Color HaloMystic      = Hdr(0x28ECE0, 0.72f);
        internal static readonly Color HaloMysticEnd   = Hdr(0x105478, 0.05f);
        internal static readonly Color HaloCrimson     = Hdr(0xFF2438, 0.96f);
        internal static readonly Color HaloCrimsonEnd  = Hdr(0x8A0818, 0.06f);
        internal static readonly Color DustInk         = Hdr(0x282632, 0.50f);

        // Beat 1 / lighter cuts: Surgical Ruby-Crimson blade (punchy saturation, zero dark mud!)
        internal static readonly SkillFxLayer.Ramp DarkRubyBladeRamp = new SkillFxLayer.Ramp(
            HotScarlet, CrimsonFlash, BloodCarmine, DeepCrimson, GarnetInk);
        // Primary skills & empowered strikes: Blazing Arterial Scarlet -> Crimson -> Blood Carmine -> Garnet Ink
        internal static readonly SkillFxLayer.Ramp CrimsonBladeRamp = new SkillFxLayer.Ramp(
            HotScarlet, CrimsonFlash, BloodCarmine, DeepCrimson, ObsidianInk);
        // Calligraphic Obsidian Sumi-Ink backing stroke: dark garnet-obsidian bristles framing the blade without black blotches
        internal static readonly SkillFxLayer.Ramp ObsidianUnderRamp = new SkillFxLayer.Ramp(
            BloodCarmine, DeepCrimson, GarnetInk, ObsidianInk, ObsidianInk);
        // Narrow outer razor-edge cutting lip ONLY: incandescent rose-white edge bleeding into hot scarlet!
        internal static readonly SkillFxLayer.Ramp RazorRimRamp = new SkillFxLayer.Ramp(
            SeverWhite, HotScarlet, CrimsonFlash, BloodCarmine, DeepCrimson);
        internal static readonly SkillFxLayer.Ramp SteelCounterRamp = new SkillFxLayer.Ramp(
            BladeWhite, SilverEdge, GunmetalInk, CharcoalInk, ObsidianInk);

        internal static readonly SkillFxLayer.Ramp AirSilkRamp = new SkillFxLayer.Ramp(
            Hdr(0xFAF4F8, 2.45f), Hdr(0xDCD2DC, 1.70f), Hdr(0x8A8290, 1.10f), GunmetalInk, CharcoalInk);
        internal static readonly SkillFxLayer.Ramp KickInkRamp = new SkillFxLayer.Ramp(
            SeverWhite, HotScarlet, DeepCrimson, CharcoalInk, ObsidianInk);
        internal static readonly SkillFxLayer.Ramp MysticRefreshRamp = new SkillFxLayer.Ramp(
            MysticCore, MysticGlint, Hdr(0x18C8C8, 1.90f), Hdr(0x0E7488, 1.25f), Hdr(0x083044, 0.72f));
        internal static readonly SkillFxLayer.Ramp ScuffRamp = new SkillFxLayer.Ramp(
            Hdr(0x322632, 0.85f), Hdr(0x241A24, 0.74f), Hdr(0x181018, 0.62f), ObsidianInk, ObsidianInk);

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

        internal static readonly AnimationCurve LaunchAge     = Line(0f, 0.04f, 0.12f, 0.16f, 0.26f, 0.56f, 0.40f, 0.96f);
        internal static readonly AnimationCurve LaunchErode   = Line(0f, 0.06f, 0.12f, 0.16f, 0.27f, 0.54f, 0.40f, 1f);
        internal static readonly AnimationCurve LaunchAlpha   = Line(0f, 1f, 0.22f, 0.94f, 0.40f, 0f);

        internal static readonly AnimationCurve ScarAge       = Line(0f, 0.12f, 0.20f, 0.44f, 0.52f, 0.95f);
        internal static readonly AnimationCurve ScarErode     = Line(0f, 0.06f, 0.24f, 0.22f, 0.52f, 1f);
        internal static readonly AnimationCurve ScarAlpha     = Line(0f, 0.92f, 0.28f, 0.70f, 0.52f, 0f);

        internal static readonly AnimationCurve VaultAge      = Line(0f, 0.02f, 0.16f, 0.22f, 0.42f, 0.88f);
        internal static readonly AnimationCurve VaultErode    = Line(0f, 0.04f, 0.20f, 0.16f, 0.42f, 1f);
        internal static readonly AnimationCurve VaultAlpha    = Line(0f, 0f, 0.045f, 0.96f, 0.28f, 0.78f, 0.42f, 0f);

        internal static readonly AnimationCurve KickRingAge   = Line(0f, 0.04f, 0.16f, 0.30f, 0.34f, 0.90f);
        internal static readonly AnimationCurve KickRingErode = Line(0f, 0.05f, 0.16f, 0.18f, 0.34f, 1f);
        internal static readonly AnimationCurve KickRingAlpha = Line(0f, 0.98f, 0.18f, 0.82f, 0.34f, 0f);

        static readonly AnimationCurve SeverRiftAge     = Line(0f, 0.04f, 0.10f, 0.16f, 0.28f, 0.54f, 0.44f, 0.92f);
        static readonly AnimationCurve SeverRiftErode   = Line(0f, 0.03f, 0.20f, 0.10f, 0.34f, 0.54f, 0.44f, 1f);
        static readonly AnimationCurve SeverRiftAlpha   = Line(0f, 1f, 0.22f, 0.94f, 0.34f, 0.50f, 0.44f, 0f);

        static readonly AnimationCurve SeverCoreAge     = Line(0f, 0.00f, 0.09f, 0.08f, 0.24f, 0.46f, 0.38f, 0.85f);
        static readonly AnimationCurve SeverCoreErode   = Line(0f, 0f, 0.18f, 0.08f, 0.38f, 1f);
        static readonly AnimationCurve SeverCoreAlpha   = Line(0f, 1f, 0.17f, 0.92f, 0.29f, 0.46f, 0.38f, 0f);

        static readonly AnimationCurve CounterRiftAge   = Line(0f, 0.02f, 0.12f, 0.20f, 0.26f, 0.60f, 0.38f, 0.90f);
        static readonly AnimationCurve CounterRiftErode = Line(0f, 0.04f, 0.16f, 0.14f, 0.38f, 1f);
        static readonly AnimationCurve CounterRiftAlpha = Line(0f, 1f, 0.17f, 0.88f, 0.28f, 0.42f, 0.38f, 0f);

        static readonly AnimationCurve ScuffErode       = Line(0f, 0.04f, 0.18f, 0.24f, 0.32f, 1f);
        static readonly AnimationCurve ScuffAlpha       = Line(0f, 0.84f, 0.18f, 0.56f, 0.32f, 0f);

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

        // ── Shared Static Meshes (HideAndDontSave, disposed on reload & UnitViews.OnDestroy) ──
        static Mesh slashMain1, slashUnder1, slashSheen1, slashWhip1;
        static Mesh slashMain2, slashUnder2, slashSheen2, slashWhip2;
        static Mesh slashMain3, slashUnder3, slashSheen3, slashWhip3;
        static Mesh launchArcMain, launchArcUnder, launchArcSheen, launchArcWhip;
        static Mesh vaultKickRingMesh, vaultStreamMesh, vaultCrimsonThreadMesh;
        static Mesh knifeWakeUnderMesh, knifeGlowWakeMesh, knifeSpineWakeMesh;
        static Mesh severMainMesh, severCoreMesh, severCounterMesh;
        static Mesh scuffMesh, groundScarMesh;
        static Mesh wDashUnderMesh, wDashBodyMesh, wDashCoreMesh, wDashThreadsMesh, wDashFloorMesh;
        static Mesh wHitMainMesh, wHitUnderMesh, wHitSheenMesh, wHitWhipMesh;
        static Mesh qThrowSnapMesh, qBaseUnderMesh, qBaseBodyMesh, qRicoUnderMesh, qRicoBodyMesh, qRicoSpineMesh;
        static Mesh qBounceVecMesh, qPierceBaseMesh, qPierceRicoMesh, qPierceCoreMesh;
        static Mesh qHitArcMain, qHitArcUnder, qHitArcSheen, qHitArcWhip;
        static Mesh pickupMainMesh, pickupUnderMesh, pickupSheenMesh, pickupWhipMesh, pickupInnerRingMesh;
        static Mesh wRefreshRingMesh;

        const float SlashLen1 = 4.35f;
        const float SlashLen2 = 4.75f;
        const float SlashLen3 = 5.45f;
        const float LaunchArcLen = 5.35f;
        const float VaultKickLen = 2.85f;
        const float VaultStreamLen = 3.50f;
        const float KnifeWakeLen = 2.45f;
        const float SeverMainLen = 3.65f;
        const float SeverCounterLen = 2.15f;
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
        readonly QProjSlot[] qProjSlots = new QProjSlot[8];
        VfxPlayer.Effect wDashConeFx;
        float wDashConeAge;
        float knifeWakeCooldown;
        float dashTrailCooldown;

        public RyougiShikiFx(Transform parent)
        {
            layer = new SkillFxLayer("RyougiShiki FX", parent, SpriteAtlas);
            layer.Riding = false;
            Kit = new RyougiShikiKitFx(this, parent);
        }

        public bool IsIdle => layer.IsIdle;

        public static void PrewarmSharedAssets()
        {
            SkillFxLayer.PrewarmMaterials(SpriteAtlas);
            SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref slashMain1);
            ViewRuntimeUtils.DestroySafe(ref slashUnder1);
            ViewRuntimeUtils.DestroySafe(ref slashSheen1);
            ViewRuntimeUtils.DestroySafe(ref slashWhip1);
            ViewRuntimeUtils.DestroySafe(ref slashMain2);
            ViewRuntimeUtils.DestroySafe(ref slashUnder2);
            ViewRuntimeUtils.DestroySafe(ref slashSheen2);
            ViewRuntimeUtils.DestroySafe(ref slashWhip2);
            ViewRuntimeUtils.DestroySafe(ref slashMain3);
            ViewRuntimeUtils.DestroySafe(ref slashUnder3);
            ViewRuntimeUtils.DestroySafe(ref slashSheen3);
            ViewRuntimeUtils.DestroySafe(ref slashWhip3);
            ViewRuntimeUtils.DestroySafe(ref launchArcMain);
            ViewRuntimeUtils.DestroySafe(ref launchArcUnder);
            ViewRuntimeUtils.DestroySafe(ref launchArcSheen);
            ViewRuntimeUtils.DestroySafe(ref launchArcWhip);
            ViewRuntimeUtils.DestroySafe(ref vaultKickRingMesh);
            ViewRuntimeUtils.DestroySafe(ref vaultStreamMesh);
            ViewRuntimeUtils.DestroySafe(ref vaultCrimsonThreadMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeWakeUnderMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeGlowWakeMesh);
            ViewRuntimeUtils.DestroySafe(ref knifeSpineWakeMesh);
            ViewRuntimeUtils.DestroySafe(ref severMainMesh);
            ViewRuntimeUtils.DestroySafe(ref severCoreMesh);
            ViewRuntimeUtils.DestroySafe(ref severCounterMesh);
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
            knifeWakeCooldown = 0f;
            dashTrailCooldown = 0f;
            Array.Clear(qProjSlots, 0, qProjSlots.Length);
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
            wDashConeAge = 0f;
            if (wDashConeFx == null) return;
            if (immediate) wDashConeFx.Destroy();
            else wDashConeFx.Stop();
            wDashConeFx = null;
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
                if (!layer.Riding || wDashConeFx.Destroyed || wDashConeAge > 0.85f)
                    StopWDashCone(immediate: false);
            }
            if (knifeWakeCooldown > 0f) knifeWakeCooldown = Mathf.Max(0f, knifeWakeCooldown - dt);
            if (dashTrailCooldown > 0f) dashTrailCooldown = Mathf.Max(0f, dashTrailCooldown - dt);
            for (int i = 0; i < qProjSlots.Length; i++)
            {
                if (qProjSlots[i].ProjectileId == 0) continue;
                qProjSlots[i].WakeCooldown = Mathf.Max(0f, qProjSlots[i].WakeCooldown - dt);
                qProjSlots[i].Ttl -= dt;
                if (qProjSlots[i].Ttl <= 0f) qProjSlots[i] = default;
            }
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

            // 1. Crisp aerodynamic wrist-release cone + steel-crimson star flash
            SpawnMdx(owner, unit, MdxSonicCone,
                launchPos + throwDir * 0.10f,
                rot,
                scale: 0.22f, duration: 0.24f, speedMult: 1.35f, destroyImmediate: false);

            EmitStar(launchPos, throwDir * 1.6f, 0.68f, 0.16f, BladeWhite, SilverEdge, roll: 0f);
            EmitGlow(launchPos, 1.32f, 0.15f, HaloSilver, HaloSilverEnd);
            layer.Flash(launchPos, new Color(0.92f, 0.88f, 1.0f), 3.4f, 4.2f, 0.14f);

            // 2. Whip-snap steel throw streak bridging Ryougi's hand into the launched tanto
            var snap = layer.Ribbon(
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
            snap.Colors = SteelCounterRamp;
            snap.HotTint = SilverHotTint;
            snap.AgeCurve = Line(0f, 0.02f, 0.09f, 0.16f, 0.20f, 0.68f);
            snap.ErodeCurve = Line(0f, 0.04f, 0.11f, 0.18f, 0.20f, 1f);
            snap.AlphaCurve = Line(0f, 1f, 0.11f, 0.88f, 0.20f, 0f);
            snap.Intensity = 1.46f;
            snap.Cover = 0.86f;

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
                    // Pre-ricochet: high-contrast razor steel + obsidian ink backing readable on sunlit tile & dark asphalt!
                    float underLen = Mathf.Min(QBaseWakeLen, maxDist);
                    float steelLen = Mathf.Min(QBaseWakeLen * 0.94f, maxDist);

                    var under = layer.Ribbon(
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
                    under.Colors = ObsidianUnderRamp;
                    under.HotTint = SilverHotTint;
                    under.AgeCurve = Line(0f, 0.10f, 0.16f, 0.72f);
                    under.ErodeCurve = Line(0f, 0.06f, 0.16f, 1f);
                    under.AlphaCurve = Line(0f, 0.86f, 0.08f, 0.72f, 0.16f, 0f);
                    under.Intensity = 1.12f;
                    under.Cover = 0.84f;

                    var steel = layer.Ribbon(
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
                    steel.Colors = SteelCounterRamp;
                    steel.HotTint = SilverHotTint;
                    steel.AgeCurve = Line(0f, 0.02f, 0.15f, 0.56f);
                    steel.ErodeCurve = Line(0f, 0.05f, 0.15f, 1f);
                    steel.AlphaCurve = Line(0f, 1f, 0.08f, 0.86f, 0.15f, 0f);
                    steel.Intensity = 1.54f;
                    steel.Cover = 0.88f;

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

                    var under = layer.Ribbon(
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
                    under.Colors = ObsidianUnderRamp;
                    under.HotTint = CrimsonHotTint;
                    under.AgeCurve = Line(0f, 0.10f, 0.19f, 0.70f);
                    under.ErodeCurve = Line(0f, 0.06f, 0.19f, 1f);
                    under.AlphaCurve = Line(0f, 0.88f, 0.10f, 0.74f, 0.19f, 0f);
                    under.Intensity = 1.15f;
                    under.Cover = 0.84f;

                    var body = layer.Ribbon(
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
                    body.Colors = CrimsonBladeRamp;
                    body.HotTint = CrimsonHotTint;
                    body.AgeCurve = Line(0f, 0.03f, 0.185f, 0.56f);
                    body.ErodeCurve = Line(0f, 0.05f, 0.185f, 1f);
                    body.AlphaCurve = Line(0f, 1f, 0.10f, 0.88f, 0.185f, 0f);
                    body.Intensity = 1.52f;
                    body.Cover = 0.88f;

                    var spine = layer.Ribbon(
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
                    spine.Colors = RazorRimRamp;
                    spine.HotTint = CrimsonHotTint;
                    spine.AgeCurve = Line(0f, 0.01f, 0.17f, 0.52f);
                    spine.ErodeCurve = Line(0f, 0.05f, 0.17f, 1f);
                    spine.AlphaCurve = Line(0f, 1f, 0.09f, 0.88f, 0.17f, 0f);
                    spine.Intensity = 1.60f;
                    spine.Cover = 0.72f;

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

            SpawnMdx(owner, unit, MdxAnimeWindCone,
                at + outDir * 0.72f,
                outRot,
                scale: 0.42f, duration: 0.25f, speedMult: 2.75f, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, -24f),
                scale: 1.55f, duration: 0.25f, speedMult: 3.55f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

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

            // 1. Bold Mystic Eyes turquoise-silver homing resonance ring around the ground knife!
            var ring = layer.Ribbon(
                wRefreshRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiWRefreshRing", 0.96f, 0.22f, RefreshRingLen),
                SkillFxLayer.Anchor.World, 0.32f);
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
            ring.Colors = MysticRefreshRamp;
            ring.HotTint = new Color(0.86f, 1.00f, 0.98f, 1f);
            ring.AgeCurve = RefreshRingAge;
            ring.ErodeCurve = RefreshRingErode;
            ring.AlphaCurve = RefreshRingAlpha;
            ring.Intensity = 1.48f;
            ring.Cover = 0.78f;

            // 2. Dual crisp steel/crimson X-clang + horizontal crimson Death-Line redirect beam along outDir!
            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, -36f),
                scale: 1.48f, duration: 0.26f, speedMult: 3.45f, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxCutSilver,
                at,
                outRot * Quaternion.Euler(0f, 0f, +36f),
                scale: 1.54f, duration: 0.26f, speedMult: 3.45f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxFlashLine,
                at + outDir * 0.85f,
                outRot * Quaternion.Euler(90f, 0f, 0f),
                scale: 0.135f, duration: 0.26f, speedMult: 1.30f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            EmitQRedirectVector(new Vector3(knifeGroundPos.x, floorY + 1.15f, knifeGroundPos.z), outRot, CrimsonBladeRamp, CrimsonHotTint);

            // 3. Pinpoint Mystic Eyes glint + bright metallic clash shards
            EmitImpactCross(at, 1.85f, 2.85f, 0.24f, 0.26f, MysticCore, MysticGlint, +36f, cover: 0.80f);
            EmitStar(at, outDir * 0.9f, 0.96f, 0.22f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(at, 1.85f, 0.20f, HaloMystic, HaloMysticEnd);
            layer.Flash(at + Vector3.up * 0.15f, new Color(0.28f, 0.96f, 0.94f), 5.4f, 5.6f, 0.18f);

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
                mainRamp: ricocheted ? CrimsonBladeRamp : DarkRubyBladeRamp,
                life: ricocheted ? 0.34f : 0.28f,
                headTime: 0.036f,
                ageCurve: SlashAge, erodeCurve: SlashErode, alphaCurve: SlashAlpha,
                intensity: ricocheted ? 1.50f : 1.32f);

            float pierceLen = ricocheted ? QPierceRicoLen : QPierceBaseLen;
            Vector3 pierceStart = impactPoint - flyDir * (ricocheted ? 0.72f : 0.56f);

            // 2. Through-pierce spear passing cleanly through the target along flyDir
            var pierceUnder = layer.Ribbon(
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
            pierceUnder.Colors = ObsidianUnderRamp;
            pierceUnder.HotTint = CrimsonHotTint;
            pierceUnder.AgeCurve = SlashAge;
            pierceUnder.ErodeCurve = SlashErode;
            pierceUnder.AlphaCurve = SlashAlpha;
            pierceUnder.Intensity = ricocheted ? 1.18f : 1.08f;
            pierceUnder.Cover = 0.86f;

            var pierceCore = layer.Ribbon(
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
            pierceCore.Colors = ricocheted ? CrimsonBladeRamp : DarkRubyBladeRamp;
            pierceCore.HotTint = CrimsonHotTint;
            pierceCore.AgeCurve = SlashAge;
            pierceCore.ErodeCurve = SlashErode;
            pierceCore.AlphaCurve = SlashAlpha;
            pierceCore.Intensity = ricocheted ? 1.54f : 1.38f;
            pierceCore.Cover = 0.90f;

            // 3. Full-sweep volumetric 3D MDX impale accents (BloodSlash + CrimsonWaveSlash + Death-Line beam!)
            SpawnMdx(owner, unit, MdxBloodSlash,
                impactPoint,
                flyRot,
                scale: ricocheted ? 0.96f : 0.76f, duration: 0.28f, speedMult: 1.65f, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxCutSilver,
                impactPoint,
                flyRot * Quaternion.Euler(0f, 0f, -26f),
                scale: ricocheted ? 1.82f : 1.50f, duration: 0.28f, speedMult: 3.20f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            if (ricocheted)
            {
                SpawnMdx(owner, unit, MdxFlashLine,
                    impactPoint + flyDir * 0.35f,
                    flyRot * Quaternion.Euler(90f, 0f, 0f),
                    scale: 0.155f, duration: 0.28f, speedMult: 1.25f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

                SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                    impactPoint + flyDir * 0.06f,
                    arcRot,
                    scale: 1.98f, duration: 0.36f, speedMult: 2.40f, destroyImmediate: false, sequenceIndex: 1);
            }
            else
            {
                SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                    impactPoint + flyDir * 0.04f,
                    arcRot,
                    scale: 1.54f, duration: 0.34f, speedMult: 2.50f, destroyImmediate: false, sequenceIndex: 1);
            }

            // 4. Impact point Death-Line incision + exit spray bursting out the target's back!
            EmitImpactCross(impactPoint, ricocheted ? 2.45f : 1.85f, ricocheted ? 3.85f : 2.95f,
                ricocheted ? 0.30f : 0.23f, ricocheted ? 0.30f : 0.24f,
                HotScarlet, DeepCrimson, -26f, cover: 0.96f);
            EmitCut(impactPoint, ricocheted ? 1.88f : 1.38f, ricocheted ? 2.85f : 2.12f,
                ricocheted ? 0.115f : 0.090f, 0.24f, ObsidianInk, ObsidianInk, -26f, cover: 0.98f);
            EmitStar(impactPoint, flyDir * 1.5f, ricocheted ? 0.96f : 0.72f, 0.20f, SeverWhite, CrimsonFlash, roll: -26f);
            EmitGlow(impactPoint, ricocheted ? 2.15f : 1.55f, 0.19f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(impactPoint + Vector3.up * 0.20f, new Color(1.0f, 0.16f, 0.26f), ricocheted ? 6.4f : 4.4f, ricocheted ? 6.4f : 5.0f, 0.20f);

            int shards = ricocheted ? 16 : 11;
            for (int i = 0; i < shards; i++)
            {
                bool bright = i % 3 == 0;
                Vector3 dir = (flyDir * 1.55f + right * UnityEngine.Random.Range(-0.52f, 0.52f) + Vector3.up * UnityEngine.Random.Range(-0.24f, 0.48f)).normalized;
                EmitShard(impactPoint + flyDir * 0.18f + dir * 0.08f, dir * UnityEngine.Random.Range(7.0f, 12.6f),
                    bright ? SeverWhite : (ricocheted ? HotScarlet : BladeWhite),
                    bright ? CrimsonFlash : (ricocheted ? DeepCrimson : SilverEdge),
                    lifeMin: 0.14f, lifeMax: 0.26f);
                if (i < (ricocheted ? 12 : 7))
                    EmitInkFlake(impactPoint + flyDir * 0.16f, dir * UnityEngine.Random.Range(2.8f, 5.8f), isCrimson: ricocheted || i % 2 == 0, lifeMax: 0.32f);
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
            var vec = layer.Ribbon(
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
            vec.Colors = ramp;
            vec.HotTint = hotTint;
            vec.AgeCurve = Line(0f, 0.03f, 0.11f, 0.18f, 0.26f, 0.72f);
            vec.ErodeCurve = Line(0f, 0.05f, 0.14f, 0.20f, 0.26f, 1f);
            vec.AlphaCurve = Line(0f, 1f, 0.14f, 0.88f, 0.26f, 0f);
            vec.Intensity = 1.48f;
            vec.Cover = 0.88f;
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

            // 1. Signature anime sonic air-break cone anchored cleanly at launch!
            SpawnMdx(owner, unit, MdxAnimeWindCone,
                launchMid + dashDir * 1.15f,
                dashRot,
                scale: 0.54f, duration: 0.25f, speedMult: 2.55f, destroyImmediate: false);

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

            // 2. Bold HeadAtHero calligraphic dash corridor (wider than her shoulders so W cuts visibly across the arena!)
            // Layer A: Jagged Obsidian Sumi-Ink backing stroke
            var under = layer.Ribbon(
                wDashUnderMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashUnder", WDashMaxLen, 0.84f, crossed: true),
                SkillFxLayer.Anchor.World, 0.44f);
            ConfigureWDashCorridor(under, launchMid - Vector3.up * 0.02f, dashRot, ahead: 0.56f);
            under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            under.ShapeRect = new Vector4(0.05f, 0.93f, 0.05f, 0.95f);
            under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            under.NoiseScale = new Vector4(0.66f, 1.75f, 0f, 0f);
            under.ChevTex = SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            under.Chev = new Vector4(1.30f, 0.52f, 0.82f, 0.72f);
            under.Colors = ObsidianUnderRamp;
            under.HotTint = CrimsonHotTint;
            under.AgeCurve = DashBodyAge;
            under.ErodeCurve = DashBodyErode;
            under.AlphaCurve = DashBodyAlpha;
            under.Intensity = 1.12f;
            under.Cover = 0.84f;

            // Layer B: Wide blazing Arterial-Crimson brush slash wake
            var body = layer.Ribbon(
                wDashBodyMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashBody", WDashMaxLen, 0.56f, crossed: true),
                SkillFxLayer.Anchor.World, 0.44f);
            ConfigureWDashCorridor(body, launchMid, dashRot, ahead: 0.54f);
            body.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            body.ShapeRect = new Vector4(0.08f, 0.93f, 0.09f, 0.90f);
            body.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            body.NoiseScale = new Vector4(0.68f, 1.75f, 0f, 0f);
            body.ChevTex = SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            body.Chev = new Vector4(1.35f, 0.55f, 0.65f, 0.58f);
            body.Colors = CrimsonBladeRamp;
            body.HotTint = CrimsonHotTint;
            body.AgeCurve = DashBodyAge;
            body.ErodeCurve = DashBodyErode;
            body.AlphaCurve = DashBodyAlpha;
            body.Intensity = 1.44f;
            body.Cover = 0.88f;

            // Layer C: Incandescent white-scarlet center steel spine
            var core = layer.Ribbon(
                wDashCoreMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashCore", WDashMaxLen, 0.18f, crossed: true),
                SkillFxLayer.Anchor.World, 0.38f);
            ConfigureWDashCorridor(core, launchMid + Vector3.up * 0.015f, dashRot, ahead: 0.72f);
            core.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            core.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
            core.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            core.NoiseScale = new Vector4(0.34f, 1.25f, 0f, 0f);
            core.Colors = RazorRimRamp;
            core.HotTint = CrimsonHotTint;
            core.AgeCurve = DashCoreAge;
            core.ErodeCurve = DashCoreErode;
            core.AlphaCurve = DashCoreAlpha;
            core.Intensity = 1.60f;
            core.Cover = 0.66f;

            // Layer D: Two sleek silver-white flanking air-speed threads conveying supersonic blade rush
            var threads = layer.Ribbon(
                wDashThreadsMesh ??= RyougiShikiFxMeshes.BuildDashAirThreads("RyougiWDashThreads", WDashMaxLen),
                SkillFxLayer.Anchor.World, 0.38f);
            ConfigureWDashCorridor(threads, launchMid, dashRot, ahead: 0.52f);
            threads.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            threads.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            threads.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            threads.NoiseScale = new Vector4(0.32f, 1.05f, 0f, 0f);
            threads.Colors = AirSilkRamp;
            threads.HotTint = SilverHotTint;
            threads.AgeCurve = DashCoreAge;
            threads.ErodeCurve = DashCoreErode;
            threads.AlphaCurve = DashCoreAlpha;
            threads.Intensity = 1.38f;
            threads.Cover = 0.68f;

            // Layer E: Grounded obsidian-crimson pavement slash gouge racing beneath her boots
            var floor = layer.Ribbon(
                wDashFloorMesh ??= RyougiShikiFxMeshes.BuildDashCorridorStrip("RyougiWDashFloor", WDashMaxLen, 0.46f, crossed: false),
                SkillFxLayer.Anchor.World, 0.44f);
            ConfigureWDashCorridor(floor, basePos + Vector3.up * 0.042f, dashRot, ahead: 0.28f);
            floor.Shape = SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            floor.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
            floor.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            floor.NoiseScale = new Vector4(0.65f, 1.65f, 0f, 0f);
            floor.Colors = ObsidianUnderRamp;
            floor.HotTint = CrimsonHotTint;
            floor.AgeCurve = DashBodyAge;
            floor.ErodeCurve = DashBodyErode;
            floor.AlphaCurve = DashBodyAlpha;
            floor.Intensity = 1.06f;
            floor.Cover = 0.86f;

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

            // 2. Full-sweep volumetric crimson blade wave + BloodSlash impact + Death-Line flash beam!
            SpawnMdx(owner, unit, MdxBloodSlash,
                impactPoint,
                dashRot,
                scale: 0.92f, duration: 0.28f, speedMult: 1.65f, destroyImmediate: true);

            SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                impactPoint - dashDir * 0.08f,
                arcRot * Quaternion.Euler(0f, -8f, -18f),
                scale: 2.05f, duration: 0.36f, speedMult: 2.40f, destroyImmediate: false, sequenceIndex: 1);

            SpawnMdx(owner, unit, MdxFlashLine,
                impactPoint,
                dashRot * Quaternion.Euler(0f, -44f, -32f),
                scale: 0.150f, duration: 0.28f, speedMult: 1.25f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxCutSilver,
                impactPoint - dashDir * 0.04f,
                dashRot * Quaternion.Euler(0f, 0f, -30f),
                scale: 1.75f, duration: 0.28f, speedMult: 3.25f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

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

            // 1b. Inner arterial-crimson shockwave ring filling the center so the 360 cleave feels explosive, not hollow!
            var innerRing = layer.Ribbon(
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
            innerRing.Colors = RazorRimRamp;
            innerRing.HotTint = CrimsonHotTint;
            innerRing.AgeCurve = RefreshRingAge;
            innerRing.ErodeCurve = RefreshRingErode;
            innerRing.AlphaCurve = RefreshRingAlpha;
            innerRing.Intensity = 1.42f;
            innerRing.Cover = 0.78f;

            // 2. Volumetric crimson sweep + crisp 360 air-shock ring
            SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                center,
                fwdRot * Quaternion.Euler(8f, 0f, -8f),
                scale: 2.15f * scaleRatio, duration: 0.36f, speedMult: 2.40f, destroyImmediate: false, sequenceIndex: 1);

            SpawnMdx(owner, unit, MdxAirKickRing,
                new Vector3(centerGroundPos.x, centerGroundPos.y + 0.42f, centerGroundPos.z),
                Quaternion.Euler(90f, 0f, 0f),
                scale: 0.42f * scaleRatio, duration: 0.26f, speedMult: 2.20f, destroyImmediate: false);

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

            SpawnMdx(owner, unit, MdxBloodSlash, hitAt, outRot,
                scale: 0.78f, duration: 0.26f, speedMult: 1.70f, destroyImmediate: true);
            EmitImpactCross(hitAt, 1.85f, 2.95f, 0.24f, 0.26f, HotScarlet, DeepCrimson, -28f, cover: 0.96f);
            EmitCut(hitAt, 1.40f, 2.20f, 0.095f, 0.22f, ObsidianInk, ObsidianInk, -28f, cover: 0.98f);
            EmitStar(hitAt, outDir * 1.1f, 0.72f, 0.18f, SeverWhite, CrimsonFlash, roll: -28f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = (outDir * 1.2f + UnityEngine.Random.insideUnitSphere * 0.55f).normalized;
                EmitShard(hitAt + d * 0.08f, d * UnityEngine.Random.Range(6.0f, 10.8f),
                    i % 2 == 0 ? SeverWhite : HotScarlet, i % 2 == 0 ? CrimsonFlash : DeepCrimson, lifeMin: 0.12f, lifeMax: 0.22f);
            }
        }

        /// <summary>Unmistakable Mystic Eyes turquoise-silver resonance cue signalling instant W cooldown reset.</summary>
        public void PlayWRefreshCue(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 eyePos = heroPos + Vector3.up * 1.44f + fwd * 0.14f;
            Vector3 waistPos = heroPos + Vector3.up * 0.92f;

            // 1. Crisp expanding Mystic Eyes turquoise-silver reset ring around Ryougi
            var ring = layer.Ribbon(
                wRefreshRingMesh ??= RyougiShikiFxMeshes.BuildHorizontalCircleRing("RyougiWRefreshRing", 0.96f, 0.22f, RefreshRingLen),
                SkillFxLayer.Anchor.World, 0.32f);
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
            ring.Colors = MysticRefreshRamp;
            ring.HotTint = new Color(0.86f, 1.00f, 0.98f, 1f);
            ring.AgeCurve = RefreshRingAge;
            ring.ErodeCurve = RefreshRingErode;
            ring.AlphaCurve = RefreshRingAlpha;
            ring.Intensity = 1.46f;
            ring.Cover = 0.72f;

            // 2. Pinpoint Mystic Eyes glint + rising turquoise-silver needles
            EmitStar(eyePos, fwd * 0.30f, 0.82f, 0.22f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(eyePos, 1.42f, 0.20f, HaloMystic, HaloMysticEnd);
            layer.Flash(waistPos, new Color(0.24f, 0.96f, 0.92f), 3.8f, 4.6f, 0.16f);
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

        // ── R Cast Windup: Restrained Mystic Eyes Awakening Glint ───────────

        public void PlayRCastGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 right = heroRot * Vector3.right;
            Vector3 eyePos = heroPos + Vector3.up * 1.46f + fwd * 0.14f;
            Vector3 bladeCoil = heroPos + Vector3.up * 0.88f + right * 0.38f - fwd * 0.14f;

            EmitStar(eyePos, fwd * 0.25f, 0.62f, 0.17f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(eyePos, 1.18f, 0.16f, HaloMystic, HaloMysticEnd);
            EmitStar(bladeCoil, fwd * 0.45f, 0.42f, 0.16f, BladeWhite, SilverEdge, roll: 18f);
        }

        // ── R Beats 1–3: Escalating Crimson-Obsidian & Razor-Rim Calligraphic Slashes ("Ichi! / Ni no! / San!") ──

        public void PlayRThrust(UnitViews owner, Unit unit, int index, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY)
        {
            forward = FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 right = fwdRot * Vector3.right;
            float hitH = index == 0 ? 0.96f : (index == 1 ? 0.84f : 0.92f);
            Vector3 impactPoint = new Vector3(hitPos.x, groundY + hitH, hitPos.z);
            Vector3 slashOrigin = casterPos + Vector3.up * hitH + forward * (index == 2 ? 0.08f : 0.04f);

            Mesh mainMesh, underMesh, sheenMesh, whipMesh;
            float arcLen, fromDeg, toDeg, debrisR;
            Quaternion arcRot;

            if (index == 0)
            {
                fromDeg = -74f; toDeg = +116f; debrisR = 1.62f; arcLen = SlashLen1;
                mainMesh  = slashMain1  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Main",  fromDeg, toDeg, 1.18f, 1.68f, 0.72f, arcLen);
                underMesh = slashUnder1 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Under", fromDeg - 10f, toDeg + 8f, 1.20f, 1.78f, 0.96f, arcLen);
                sheenMesh = slashSheen1 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS1Sheen", fromDeg + 18f, toDeg + 4f, 1.24f, 1.71f, 0.17f, arcLen);
                whipMesh  = slashWhip1  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS1Whip",      fromDeg + 16f, toDeg + 10f, 1.72f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(+18f, -12f, -20f);
            }
            else if (index == 1)
            {
                fromDeg = +130f; toDeg = -72f; debrisR = 1.76f; arcLen = SlashLen2;
                mainMesh  = slashMain2  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Main",  fromDeg, toDeg, 1.28f, 1.82f, 0.78f, arcLen);
                underMesh = slashUnder2 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Under", fromDeg + 10f, toDeg - 8f, 1.30f, 1.94f, 1.04f, arcLen);
                sheenMesh = slashSheen2 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS2Sheen", fromDeg - 18f, toDeg - 4f, 1.34f, 1.86f, 0.19f, arcLen);
                whipMesh  = slashWhip2  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS2Whip",      fromDeg - 16f, toDeg - 10f, 1.87f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(-18f, +16f, +14f);
            }
            else
            {
                fromDeg = -120f; toDeg = +114f; debrisR = 1.94f; arcLen = SlashLen3;
                mainMesh  = slashMain3  ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Main",  fromDeg, toDeg, 1.38f, 2.02f, 0.86f, arcLen);
                underMesh = slashUnder3 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Under", fromDeg - 10f, toDeg + 8f, 1.40f, 2.14f, 1.12f, arcLen);
                sheenMesh = slashSheen3 ??= RyougiShikiFxMeshes.BuildCalligraphicSlash("RyougiS3Sheen", fromDeg + 18f, toDeg + 4f, 1.44f, 2.05f, 0.21f, arcLen);
                whipMesh  = slashWhip3  ??= RyougiShikiFxMeshes.BuildTightEdgeWhip("RyougiS3Whip",      fromDeg + 16f, toDeg + 10f, 2.06f, arcLen);
                arcRot = fwdRot * Quaternion.Euler(+8f, 0f, +10f);
            }

            EmitCalligraphicBladeLayers(
                slashOrigin, arcRot, arcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: index == 0 ? DarkRubyBladeRamp : CrimsonBladeRamp,
                life: index == 0 ? 0.30f : (index == 1 ? 0.32f : 0.36f),
                headTime: 0.040f,
                ageCurve: index == 0 ? Slash1Age : SlashAge,
                erodeCurve: SlashErode,
                alphaCurve: SlashAlpha,
                intensity: index == 0 ? 1.36f : (index == 1 ? 1.44f : 1.54f));

            // 2. Full-sweep volumetric 3D MDX & Death-Line impact focal point
            if (index == 0)
            {
                SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                    impactPoint - forward * 0.08f,
                    arcRot * Quaternion.Euler(0f, -14f, -24f),
                    scale: 1.72f, duration: 0.34f, speedMult: 2.50f, destroyImmediate: false, sequenceIndex: 1);

                SpawnMdx(owner, unit, MdxCutSilver,
                    impactPoint - forward * 0.04f,
                    fwdRot * Quaternion.Euler(0f, 0f, -34f),
                    scale: 1.62f, duration: 0.26f, speedMult: 3.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

                EmitImpactCross(impactPoint, 2.15f, 3.35f, 0.26f, 0.27f, HotScarlet, DeepCrimson, -34f, cover: 0.96f);
                EmitCut(impactPoint, 1.65f, 2.60f, 0.10f, 0.22f, ObsidianInk, ObsidianInk, -34f, cover: 0.98f);
                EmitStar(impactPoint, forward * 0.9f, 0.80f, 0.18f, SeverWhite, CrimsonFlash, roll: -34f);
                EmitGlow(impactPoint, 1.75f, 0.17f, HaloCrimson, HaloCrimsonEnd);
                layer.Flash(impactPoint + Vector3.up * 0.22f, new Color(1.0f, 0.20f, 0.28f), 4.6f, 5.2f, 0.18f);

                EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 13, flakes: 14);
                EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, -34f, 0f));
            }
            else if (index == 1)
            {
                SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                    impactPoint - forward * 0.06f,
                    arcRot * Quaternion.Euler(0f, 0f, 180f),
                    scale: 2.02f, duration: 0.36f, speedMult: 2.40f, destroyImmediate: false, sequenceIndex: 1);

                SpawnMdx(owner, unit, MdxBloodSlash,
                    impactPoint,
                    fwdRot,
                    scale: 0.84f, duration: 0.26f, speedMult: 1.70f, destroyImmediate: true);

                SpawnMdx(owner, unit, MdxCutSilver,
                    impactPoint - forward * 0.04f,
                    fwdRot * Quaternion.Euler(0f, 0f, +38f),
                    scale: 1.76f, duration: 0.26f, speedMult: 3.30f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

                SpawnMdx(owner, unit, MdxFlashLine,
                    impactPoint,
                    fwdRot * Quaternion.Euler(0f, -52f, +34f),
                    scale: 0.130f, duration: 0.26f, speedMult: 1.35f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

                EmitImpactCross(impactPoint, 2.45f, 3.80f, 0.30f, 0.29f, HotScarlet, DeepCrimson, +38f, cover: 0.97f);
                EmitCut(impactPoint, 1.88f, 2.95f, 0.115f, 0.24f, ObsidianInk, ObsidianInk, +38f, cover: 0.98f);
                EmitStar(impactPoint, forward * 1.0f, 0.92f, 0.20f, SeverWhite, CrimsonFlash, roll: +38f);
                EmitGlow(impactPoint, 2.05f, 0.19f, HaloCrimson, HaloCrimsonEnd);
                layer.Flash(impactPoint + Vector3.up * 0.22f, new Color(1.0f, 0.16f, 0.26f), 5.6f, 5.8f, 0.20f);

                EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 15, flakes: 16);
                EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, +38f, 0f));
            }
            else
            {
                SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                    impactPoint - forward * 0.06f,
                    arcRot,
                    scale: 2.20f, duration: 0.38f, speedMult: 2.35f, destroyImmediate: false, sequenceIndex: 1);

                SpawnMdx(owner, unit, MdxBloodSlash,
                    impactPoint,
                    fwdRot,
                    scale: 0.98f, duration: 0.28f, speedMult: 1.65f, destroyImmediate: true);

                SpawnMdx(owner, unit, MdxFlashLine,
                    impactPoint,
                    fwdRot * Quaternion.Euler(0f, 62f, -22f),
                    scale: 0.155f, duration: 0.28f, speedMult: 1.25f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

                EmitImpactCross(impactPoint, 2.75f, 4.20f, 0.34f, 0.32f, HotScarlet, DeepCrimson, -24f, cover: 0.97f);
                EmitCut(impactPoint, 2.15f, 3.30f, 0.125f, 0.26f, ObsidianInk, ObsidianInk, -24f, cover: 0.98f);
                EmitStar(impactPoint, forward * 1.1f, 1.05f, 0.22f, SeverWhite, CrimsonFlash, roll: -24f);
                EmitGlow(impactPoint, 2.35f, 0.21f, HaloCrimson, HaloCrimsonEnd);
                layer.Flash(impactPoint + Vector3.up * 0.25f, new Color(1.0f, 0.14f, 0.24f), 6.8f, 6.6f, 0.22f);

                EmitArcDebris(slashOrigin, arcRot, fromDeg, toDeg, debrisR, shards: 18, flakes: 18);
                EmitGroundCutScar(new Vector3(hitPos.x, groundY, hitPos.z), fwdRot * Quaternion.Euler(0f, -22f, 0f));
                EmitGroundCutScar(new Vector3(hitPos.x, groundY + 0.005f, hitPos.z), fwdRot * Quaternion.Euler(0f, +46f, 0f));
            }

            // 3. Directional impact shards along the strike vector + grounded foot scuff
            int shardCount = index == 0 ? 10 : (index == 1 ? 12 : 15);
            for (int i = 0; i < shardCount; i++)
            {
                bool crimsonShard = i % 3 != 0;
                Vector3 dir = (forward * 1.10f + right * (index == 1 ? -0.45f : 0.45f) + UnityEngine.Random.insideUnitSphere * 0.45f).normalized;
                EmitShard(
                    impactPoint + dir * UnityEngine.Random.Range(0.05f, 0.20f),
                    dir * UnityEngine.Random.Range(6.2f, 11.2f),
                    crimsonShard ? SeverWhite : BladeWhite,
                    crimsonShard ? CrimsonFlash : SilverEdge,
                    lifeMin: 0.14f, lifeMax: 0.26f);
            }

            EmitStepScuff(new Vector3(casterPos.x, groundY + 0.035f, casterPos.z), fwdRot);
        }

        // ── R Beat 4: Towering Skyward Arterial-Crimson & Obsidian Uppercut ("Hanero! / Tobe!") ──

        public void PlayRLaunch(UnitViews owner, Unit unit, Vector3 casterPos, Vector3 forward, Vector3 hitPos, float groundY)
        {
            forward = FlatDir(forward);
            Quaternion fwdRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 impactBase = new Vector3(hitPos.x, groundY, hitPos.z);
            Vector3 impactMid = impactBase + Vector3.up * 1.25f;

            // 1. Rich Arterial-Crimson + Obsidian-Ink + Razor White-Rim towering rising uppercut
            var mainMesh  = launchArcMain  ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchMain",  rMul: 1.08f, wMul: 1.14f, singlePlane: false, LaunchArcLen);
            var underMesh = launchArcUnder ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchUnder", rMul: 1.14f, wMul: 1.48f, singlePlane: false, LaunchArcLen);
            var sheenMesh = launchArcSheen ??= RyougiShikiFxMeshes.BuildToweringLaunchArc("RyougiLaunchSheen", rMul: 1.10f, wMul: 0.22f, singlePlane: true, LaunchArcLen);
            var whipMesh  = launchArcWhip  ??= RyougiShikiFxMeshes.BuildToweringLaunchSingleWhip(LaunchArcLen);

            EmitCalligraphicBladeLayers(
                casterPos + Vector3.up * 0.06f, fwdRot, LaunchArcLen,
                mainMesh, underMesh, sheenMesh, whipMesh,
                mainRamp: CrimsonBladeRamp,
                life: 0.40f,
                headTime: 0.044f,
                ageCurve: LaunchAge,
                erodeCurve: LaunchErode,
                alphaCurve: LaunchAlpha,
                intensity: 1.44f);

            // 2. Clean 3D skyward launch climax: rising crimson BY_Wood blade wave + vertical Death-Line beam + BloodSlash!
            SpawnMdx(owner, unit, MdxCrimsonWaveSlash,
                impactMid + Vector3.up * 0.14f,
                fwdRot * Quaternion.Euler(-72f, 0f, +14f),
                scale: 2.35f, duration: 0.38f, speedMult: 2.35f, destroyImmediate: false, sequenceIndex: 1);

            SpawnMdx(owner, unit, MdxAnimeWindCone,
                impactBase + Vector3.up * 0.28f,
                fwdRot * Quaternion.Euler(+90f, 0f, 0f),
                scale: 0.46f, duration: 0.24f, speedMult: 2.70f, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxFlashLine,
                impactMid + Vector3.up * 0.55f,
                fwdRot * Quaternion.Euler(-68f, 0f, 0f),
                scale: 0.175f, duration: 0.32f, speedMult: 1.18f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxBloodSlash,
                impactMid + Vector3.up * 0.16f,
                fwdRot * Quaternion.Euler(-24f, 0f, 0f),
                scale: 0.96f, duration: 0.28f, speedMult: 1.65f, destroyImmediate: true);

            // 3. Steep vertical obsidian-crimson launch cross + upward razor shards & obsidian-crimson droplets + 3-cut ground star
            EmitImpactCross(impactMid + Vector3.up * 0.24f, 2.75f, 4.30f, 0.32f, 0.34f, HotScarlet, DeepCrimson, +76f, cover: 0.96f);
            EmitCut(impactMid + Vector3.up * 0.24f, 2.15f, 3.40f, 0.12f, 0.26f, ObsidianInk, ObsidianInk, +76f, cover: 0.98f);
            EmitStar(impactMid, Vector3.up * 2.4f, 1.08f, 0.22f, SeverWhite, CrimsonFlash, roll: 0f);
            EmitGlow(impactMid, 2.45f, 0.22f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(impactMid, new Color(1.0f, 0.16f, 0.24f), 7.6f, 7.0f, 0.24f);

            // Skyward arc-perimeter sparks & ink splatters streaming tangentially along the rising uppercut
            Vector3 launchOrigin = casterPos + Vector3.up * 0.06f + fwdRot * new Vector3(0f, 0.62f, 0.24f);
            Quaternion launchTilt = fwdRot * Quaternion.Euler(0f, -10f, +16f);
            for (int i = 0; i < 18; i++)
            {
                float f = UnityEngine.Random.Range(0.16f, 0.96f);
                float ang = Mathf.Lerp(-36f, +116f, f) * Mathf.Deg2Rad;
                Vector3 localDir = new Vector3(0f, Mathf.Sin(ang) * 1.18f, Mathf.Cos(ang) * 1.02f);
                Vector3 worldPos = launchOrigin + launchTilt * (localDir * Mathf.Lerp(1.34f, 1.78f, Mathf.Sin(f * Mathf.PI)));
                Vector3 upTang = (launchTilt * new Vector3(0f, Mathf.Cos(ang), -Mathf.Sin(ang))).normalized;
                Vector3 outward = (launchTilt * localDir).normalized;
                bool brightRim = (i % 4 == 0);
                EmitShard(worldPos, upTang * UnityEngine.Random.Range(6.8f, 10.6f) + outward * UnityEngine.Random.Range(0.65f, 1.35f),
                    brightRim ? SeverWhite : HotScarlet, brightRim ? CrimsonFlash : DeepCrimson, delay: f * 0.036f, lifeMin: 0.16f, lifeMax: 0.28f);
                if (i < 14)
                    EmitInkFlake(worldPos - outward * 0.14f, upTang * 3.4f + outward * 1.2f + Vector3.up * 1.4f, isCrimson: i % 3 != 0, delay: f * 0.038f + 0.012f, lifeMax: 0.32f);
            }

            // Three crossing ground-fracture slash scars under target
            for (int c = 0; c < 3; c++)
                EmitGroundCutScar(impactBase + Vector3.up * (c * 0.004f), fwdRot * Quaternion.Euler(0f, -45f + c * 58f, 0f));

            EmitStepScuff(impactBase + Vector3.up * 0.035f, fwdRot);
        }

        // ── R Beat 5: Weightless Backward Air-Vault (Pearl-Silver Wind Silk + Razor Crimson Thread) ──

        public void PlayRVault(UnitViews owner, Unit unit, Vector3 takeoffPos, Vector3 lookForward, Vector3 vaultBackDir, float groundY)
        {
            lookForward = FlatDir(lookForward);
            vaultBackDir = FlatDir(vaultBackDir);
            Quaternion backRot = Quaternion.LookRotation(vaultBackDir, Vector3.up);
            Vector3 takeoffBase = new Vector3(takeoffPos.x, groundY, takeoffPos.z);
            Vector3 kickSpot = takeoffBase + Vector3.up * 0.68f + lookForward * 0.18f;

            // 1. Crisp anime air-break shockwave cone anchored cleanly on takeoff + expanding air ring
            SpawnMdx(owner, unit, MdxAnimeWindCone,
                kickSpot + vaultBackDir * 0.95f + Vector3.up * 0.24f,
                backRot * Quaternion.Euler(-18f, 0f, 0f),
                scale: 0.52f, duration: 0.26f, speedMult: 2.35f, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxAirKickRing,
                kickSpot + vaultBackDir * 0.20f,
                backRot * Quaternion.Euler(68f, 0f, 0f),
                scale: 0.36f, duration: 0.28f, speedMult: 2.05f, destroyImmediate: false);

            // 2. High-contrast obsidian-crimson push-off ring angled so it opens as a dynamic 3D ellipse from isometric camera!
            var kickRing = layer.Ribbon(
                vaultKickRingMesh ??= RyougiShikiFxMeshes.BuildVaultPushOffRing(VaultKickLen),
                SkillFxLayer.Anchor.World, 0.34f);
            kickRing.Position = kickSpot + vaultBackDir * 0.25f;
            kickRing.Rotation = backRot * Quaternion.Euler(-28f, +24f, 0f);
            kickRing.PathLength = kickRing.TrailLength = VaultKickLen;
            kickRing.HeadSpeed = VaultKickLen / 0.048f;
            kickRing.HeadStops = true;
            kickRing.GrowTo = 0.34f;
            kickRing.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            kickRing.ShapeRect = new Vector4(0.08f, 0.93f, 0.10f, 0.88f);
            kickRing.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            kickRing.NoiseScale = new Vector4(0.35f, 0.75f, 0f, 0f);
            kickRing.Colors = KickInkRamp;
            kickRing.HotTint = CrimsonHotTint;
            kickRing.AgeCurve = KickRingAge;
            kickRing.ErodeCurve = KickRingErode;
            kickRing.AlphaCurve = KickRingAlpha;
            kickRing.Intensity = 1.32f;
            kickRing.Cover = 0.86f;

            // 3. Sleek pearl-silver wind streams + bold razor crimson thread echoing her red jacket
            var streams = layer.Ribbon(
                vaultStreamMesh ??= RyougiShikiFxMeshes.BuildElevatedVaultStreams(VaultStreamLen),
                SkillFxLayer.Anchor.World, 0.42f);
            streams.Position = takeoffBase;
            streams.Rotation = backRot;
            streams.PathLength = VaultStreamLen;
            streams.TrailLength = VaultStreamLen;
            streams.HeadSpeed = VaultStreamLen / 0.055f;
            streams.HeadStops = true;
            streams.GrowTo = 0.22f;
            streams.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            streams.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            streams.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            streams.NoiseScale = new Vector4(0.32f, 0.85f, 0f, 0f);
            streams.Colors = AirSilkRamp;
            streams.HotTint = SilverHotTint;
            streams.AgeCurve = VaultAge;
            streams.ErodeCurve = VaultErode;
            streams.AlphaCurve = VaultAlpha;
            streams.Intensity = 1.28f;
            streams.Cover = 0.64f;

            var crimsonThread = layer.Ribbon(
                vaultCrimsonThreadMesh ??= RyougiShikiFxMeshes.BuildVaultCrimsonThread(VaultStreamLen),
                SkillFxLayer.Anchor.World, 0.40f);
            crimsonThread.Position = takeoffBase;
            crimsonThread.Rotation = backRot;
            crimsonThread.PathLength = VaultStreamLen;
            crimsonThread.TrailLength = VaultStreamLen;
            crimsonThread.HeadSpeed = VaultStreamLen / 0.055f;
            crimsonThread.HeadStops = true;
            crimsonThread.GrowTo = 0.24f;
            crimsonThread.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            crimsonThread.ShapeRect = new Vector4(0.04f, 0.92f, 0.14f, 0.88f);
            crimsonThread.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            crimsonThread.NoiseScale = new Vector4(0.28f, 0.80f, 0f, 0f);
            crimsonThread.Colors = CrimsonBladeRamp;
            crimsonThread.HotTint = CrimsonHotTint;
            crimsonThread.AgeCurve = VaultAge;
            crimsonThread.ErodeCurve = VaultErode;
            crimsonThread.AlphaCurve = VaultAlpha;
            crimsonThread.Intensity = 1.44f;
            crimsonThread.Cover = 0.88f;

            // 4. Subtle obsidian & crimson wisps trailing back toward takeoff
            for (int i = 0; i < 9; i++)
            {
                Vector3 vel = lookForward * UnityEngine.Random.Range(0.5f, 1.8f)
                    + Vector3.up * UnityEngine.Random.Range(1.2f, 2.6f)
                    + UnityEngine.Random.insideUnitSphere * 0.60f;
                EmitInkFlake(takeoffBase + vaultBackDir * UnityEngine.Random.Range(0.20f, 1.15f) + Vector3.up * 0.95f, vel, isCrimson: i < 5, lifeMax: 0.30f);
            }
        }

        /// <summary>Restrained turquoise Mystic Eyes apex glint just before throwing the aerial knife.</summary>
        public void PlayRVaultApexGlint(Vector3 heroPos, Quaternion heroRot)
        {
            Vector3 fwd = heroRot * Vector3.forward;
            Vector3 eyePos = heroPos + Vector3.up * 1.40f + fwd * 0.16f;
            EmitStar(eyePos, fwd * 0.35f, 0.72f, 0.18f, MysticCore, MysticGlint, roll: 0f);
            EmitGlow(eyePos, 1.32f, 0.17f, HaloMystic, HaloMysticEnd);
        }

        // ── R Beat 6: Mid-Air Knife Throw ("Kushizasu! / Jaa na!") ──────────

        public void PlayRKnifeThrow(UnitViews owner, Unit unit, Vector3 casterAirPos, Vector3 aimDir, float knifePlaneY, float targetDistMeters)
        {
            Vector3 flatDir = FlatDir(aimDir);
            Quaternion flatRot = Quaternion.LookRotation(flatDir, Vector3.up);
            Vector3 launchPos = new Vector3(casterAirPos.x, knifePlaneY, casterAirPos.z) + flatDir * 0.55f;
            Vector3 eyePos = casterAirPos + Vector3.up * 1.02f + flatDir * 0.24f;

            // 1. Mystic Eyes pinpoint glint + bold sonic air-break cone bursting off her throwing wrist!
            EmitStar(eyePos, flatDir * 0.45f, 0.66f, 0.17f, MysticCore, MysticGlint, roll: 0f);
            EmitStar(launchPos, flatDir * 1.6f, 0.80f, 0.17f, SeverWhite, CrimsonFlash, roll: 0f);
            EmitGlow(launchPos, 1.55f, 0.16f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(launchPos, new Color(1.0f, 0.20f, 0.28f), 4.6f, 5.2f, 0.16f);

            SpawnMdx(owner, unit, MdxAnimeWindCone,
                launchPos + flatDir * 0.72f,
                flatRot,
                scale: 0.44f, duration: 0.24f, speedMult: 2.85f, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxSonicCone,
                launchPos + flatDir * 0.10f,
                flatRot,
                scale: 0.24f, duration: 0.24f, speedMult: 1.35f, destroyImmediate: false);

            // Bold whip-snap throw streak bridging Ryougi's fingertips into the flying 3D tanto!
            var throwSnap = layer.Ribbon(
                knifeSpineWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeSpineWake", KnifeWakeLen * 0.92f, 0.22f),
                SkillFxLayer.Anchor.World, 0.20f);
            throwSnap.Position = launchPos;
            throwSnap.Rotation = flatRot;
            throwSnap.PathLength = throwSnap.TrailLength = KnifeWakeLen * 0.92f;
            throwSnap.HeadSpeed = (KnifeWakeLen * 0.92f) / 0.028f;
            throwSnap.HeadStops = true;
            throwSnap.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            throwSnap.ShapeRect = new Vector4(0.06f, 0.94f, 0.10f, 0.90f);
            throwSnap.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            throwSnap.NoiseScale = new Vector4(0.24f, 1.10f, 0f, 0f);
            throwSnap.Colors = RazorRimRamp;
            throwSnap.HotTint = CrimsonHotTint;
            throwSnap.AgeCurve = Line(0f, 0.02f, 0.09f, 0.16f, 0.20f, 0.68f);
            throwSnap.ErodeCurve = Line(0f, 0.04f, 0.11f, 0.18f, 0.20f, 1f);
            throwSnap.AlphaCurve = Line(0f, 1f, 0.11f, 0.88f, 0.20f, 0f);
            throwSnap.Intensity = 1.54f;
            throwSnap.Cover = 0.88f;

            for (int i = 0; i < 11; i++)
            {
                Vector3 dir = (flatDir * 1.45f + UnityEngine.Random.insideUnitSphere * 0.30f).normalized;
                EmitShard(launchPos + flatDir * UnityEngine.Random.Range(0.05f, 0.45f),
                    dir * UnityEngine.Random.Range(7.2f, 12.2f),
                    i % 2 == 0 ? SeverWhite : BladeWhite,
                    i % 2 == 0 ? CrimsonFlash : SilverEdge,
                    lifeMin: 0.12f, lifeMax: 0.21f);
            }
        }

        /// <summary>Live per-frame bold crimson-obsidian slipstream trailing cleanly BEHIND the flying 3D tanto.</summary>
        public void EmitAirKnifeWake(Vector3 knifePos, Quaternion knifeRot)
        {
            Vector3 fwd = knifeRot * Vector3.forward;
            Vector3 back = -fwd;
            if (knifeWakeCooldown <= 0f)
            {
                knifeWakeCooldown = 0.020f;
                Vector3 wakeStart = knifePos + back * 0.22f;
                Quaternion backRot = Quaternion.LookRotation(back, Vector3.up);

                var underWake = layer.Ribbon(
                    knifeWakeUnderMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeUnderWake", KnifeWakeLen, 0.58f),
                    SkillFxLayer.Anchor.World, 0.17f);
                underWake.Position = wakeStart;
                underWake.Rotation = backRot;
                underWake.PathLength = underWake.TrailLength = KnifeWakeLen;
                underWake.HeadSpeed = 0f;
                underWake.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                underWake.ShapeRect = new Vector4(0.05f, 0.94f, 0.06f, 0.94f);
                underWake.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                underWake.NoiseScale = new Vector4(0.45f, 1.45f, 0f, 0f);
                underWake.Colors = ObsidianUnderRamp;
                underWake.HotTint = CrimsonHotTint;
                underWake.AgeCurve = Line(0f, 0.10f, 0.17f, 0.70f);
                underWake.ErodeCurve = Line(0f, 0.06f, 0.17f, 1f);
                underWake.AlphaCurve = Line(0f, 0.88f, 0.09f, 0.74f, 0.17f, 0f);
                underWake.Intensity = 1.14f;
                underWake.Cover = 0.84f;

                var glowWake = layer.Ribbon(
                    knifeGlowWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeGlowWake", KnifeWakeLen * 0.96f, 0.42f),
                    SkillFxLayer.Anchor.World, 0.16f);
                glowWake.Position = wakeStart;
                glowWake.Rotation = backRot;
                glowWake.PathLength = glowWake.TrailLength = KnifeWakeLen * 0.96f;
                glowWake.HeadSpeed = 0f;
                glowWake.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                glowWake.ShapeRect = new Vector4(0.08f, 0.94f, 0.10f, 0.90f);
                glowWake.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                glowWake.NoiseScale = new Vector4(0.35f, 1.35f, 0f, 0f);
                glowWake.Colors = CrimsonBladeRamp;
                glowWake.HotTint = CrimsonHotTint;
                glowWake.AgeCurve = Line(0f, 0.03f, 0.16f, 0.56f);
                glowWake.ErodeCurve = Line(0f, 0.05f, 0.16f, 1f);
                glowWake.AlphaCurve = Line(0f, 1f, 0.09f, 0.88f, 0.16f, 0f);
                glowWake.Intensity = 1.54f;
                glowWake.Cover = 0.86f;

                var spine = layer.Ribbon(
                    knifeSpineWakeMesh ??= RyougiShikiFxMeshes.BuildTaperedKnifeWake("RyougiKnifeSpineWake", KnifeWakeLen * 0.90f, 0.16f),
                    SkillFxLayer.Anchor.World, 0.15f);
                spine.Position = wakeStart;
                spine.Rotation = backRot;
                spine.PathLength = spine.TrailLength = KnifeWakeLen * 0.90f;
                spine.HeadSpeed = 0f;
                spine.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                spine.ShapeRect = new Vector4(0.04f, 0.94f, 0.14f, 0.88f);
                spine.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                spine.NoiseScale = new Vector4(0.24f, 1.10f, 0f, 0f);
                spine.Colors = RazorRimRamp;
                spine.HotTint = CrimsonHotTint;
                spine.AgeCurve = Line(0f, 0.01f, 0.15f, 0.54f);
                spine.ErodeCurve = Line(0f, 0.05f, 0.15f, 1f);
                spine.AlphaCurve = Line(0f, 1f, 0.08f, 0.88f, 0.15f, 0f);
                spine.Intensity = 1.62f;
                spine.Cover = 0.74f;

                EmitShard(wakeStart, back * UnityEngine.Random.Range(4.2f, 7.6f) + UnityEngine.Random.insideUnitSphere * 1.2f,
                    SeverWhite, CrimsonFlash, lifeMin: 0.10f, lifeMax: 0.18f);
            }

            layer.EmitOnce(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star,
                Position = knifePos + fwd * 0.16f,
                SizeFrom = Vector2.one * 0.38f,
                SizeTo = Vector2.one * 0.38f,
                From = SeverWhite,
                To = CrimsonFlash,
                Cover = 0.22f,
            });
        }

        // ── R Beat 7: Climax — 3D Obsidian-Cored Point-of-Death Sever ("—Mieta!") ──

        public void PlayRKnifeFinisher(UnitViews owner, Unit unit, Vector3 hitAirPos, Vector3 knifeDir, Vector3 knifeDropGroundPos)
        {
            Vector3 flatDir = FlatDir(knifeDir);
            Quaternion flatRot = Quaternion.LookRotation(flatDir, Vector3.up);
            Vector3 right = flatRot * Vector3.right;
            Vector3 severCenter = hitAirPos + Vector3.up * 0.12f;

            Vector3 mainAxis = (flatDir * 0.86f - right * 0.44f + Vector3.up * 0.25f).normalized;
            Vector3 mainUp = Vector3.Cross(Vector3.up, mainAxis).normalized;
            if (mainUp.sqrMagnitude < 1e-4f) mainUp = Vector3.right;

            Vector3 counterAxis = (-flatDir * 0.36f + right * 0.54f + Vector3.up * 0.76f).normalized;
            Vector3 counterUp = Vector3.Cross(flatDir, counterAxis).normalized;
            if (counterUp.sqrMagnitude < 1e-4f) counterUp = Vector3.right;

            // 1. Authentic Ryougi Shiki Mystic Eyes petal + cross-sever burst (.mdx)
            SpawnMdx(owner, unit, MdxMysticSever,
                severCenter,
                flatRot,
                scale: 1.20f, duration: 0.44f, speedMult: 3.45f, destroyImmediate: false);

            // 2. Lethal crimson X-sever impact punch (.mdx)
            SpawnMdx(owner, unit, MdxBloodSlash,
                severCenter,
                flatRot,
                scale: 1.02f, duration: 0.30f, speedMult: 1.65f, destroyImmediate: true);

            // 3. Blazing crimson + white-core Death-Line flash-cuts intersecting cleanly across both axes
            SpawnMdx(owner, unit, MdxFlashLine,
                severCenter,
                Quaternion.LookRotation(mainAxis, mainUp),
                scale: 0.160f, duration: 0.34f, speedMult: 1.05f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            SpawnMdx(owner, unit, MdxCutSilver,
                severCenter,
                Quaternion.LookRotation(counterAxis, counterUp),
                scale: 1.65f, duration: 0.32f, speedMult: 3.05f, hueShift: CrimsonHueShiftFromBlue, destroyImmediate: false);

            // 4. Obsidian-cored Death-Line fracture slits
            EmitCut(severCenter, 3.15f, 4.65f, 0.34f, 0.40f, HotScarlet, DeepCrimson, -24f, cover: 0.98f);
            EmitCut(severCenter, 2.55f, 3.90f, 0.13f, 0.32f, ObsidianInk, ObsidianInk, -24f, cover: 0.98f);
            EmitCut(severCenter, 1.75f, 2.65f, 0.20f, 0.34f, BladeWhite, GunmetalInk, +62f, delay: 0.01f, cover: 0.92f);

            // 5. World-space 3D Death-Line Rift ribbons
            var mainRift = layer.Ribbon(
                severMainMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverMain3D", SeverMainLen, 0.28f),
                SkillFxLayer.Anchor.World, 0.44f);
            mainRift.Position = severCenter - mainAxis * (SeverMainLen * 0.5f);
            mainRift.Rotation = Quaternion.LookRotation(mainAxis, mainUp);
            mainRift.PathLength = mainRift.TrailLength = SeverMainLen;
            mainRift.HeadSpeed = SeverMainLen / 0.032f;
            mainRift.HeadStops = true;
            mainRift.GrowTo = 0.08f;
            mainRift.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            mainRift.ShapeRect = new Vector4(0.04f, 0.94f, 0.12f, 0.90f);
            mainRift.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            mainRift.NoiseScale = new Vector4(0.18f, 2.40f, 0f, 0f);
            mainRift.Colors = CrimsonBladeRamp;
            mainRift.HotTint = CrimsonHotTint;
            mainRift.AgeCurve = SeverRiftAge;
            mainRift.ErodeCurve = SeverRiftErode;
            mainRift.AlphaCurve = SeverRiftAlpha;
            mainRift.Intensity = 1.54f;
            mainRift.Cover = 0.88f;

            var coreFilament = layer.Ribbon(
                severCoreMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverCore3D", SeverMainLen * 0.92f, 0.095f),
                SkillFxLayer.Anchor.World, 0.38f);
            coreFilament.Position = severCenter - mainAxis * (SeverMainLen * 0.46f);
            coreFilament.Rotation = Quaternion.LookRotation(mainAxis, mainUp);
            coreFilament.PathLength = coreFilament.TrailLength = SeverMainLen * 0.92f;
            coreFilament.HeadSpeed = SeverMainLen / 0.028f;
            coreFilament.HeadStops = true;
            coreFilament.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            coreFilament.ShapeRect = new Vector4(0.03f, 0.94f, 0.16f, 0.88f);
            coreFilament.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            coreFilament.NoiseScale = new Vector4(0.18f, 1.80f, 0f, 0f);
            coreFilament.Colors = RazorRimRamp;
            coreFilament.HotTint = CrimsonHotTint;
            coreFilament.AgeCurve = SeverCoreAge;
            coreFilament.ErodeCurve = SeverCoreErode;
            coreFilament.AlphaCurve = SeverCoreAlpha;
            coreFilament.Intensity = 1.62f;
            coreFilament.Cover = 0.68f;

            var counterRift = layer.Ribbon(
                severCounterMesh ??= RyougiShikiFxMeshes.BuildCenteredSlash("RyougiSeverCounter3D", SeverCounterLen, 0.16f),
                SkillFxLayer.Anchor.World, 0.38f);
            counterRift.Position = severCenter - counterAxis * (SeverCounterLen * 0.5f);
            counterRift.Rotation = Quaternion.LookRotation(counterAxis, counterUp);
            counterRift.PathLength = counterRift.TrailLength = SeverCounterLen;
            counterRift.HeadSpeed = SeverCounterLen / 0.030f;
            counterRift.HeadStops = true;
            counterRift.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            counterRift.ShapeRect = new Vector4(0.03f, 0.92f, 0.14f, 0.88f);
            counterRift.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            counterRift.NoiseScale = new Vector4(0.20f, 2.00f, 0f, 0f);
            counterRift.Colors = SteelCounterRamp;
            counterRift.HotTint = SilverHotTint;
            counterRift.AgeCurve = CounterRiftAge;
            counterRift.ErodeCurve = CounterRiftErode;
            counterRift.AlphaCurve = CounterRiftAlpha;
            counterRift.Intensity = 1.38f;
            counterRift.Cover = 0.82f;

            // 6. Point-of-Death core glint + razor radial needles
            EmitStar(severCenter, Vector3.zero, 1.05f, 0.22f, SeverWhite, CrimsonFlash, roll: 0f);
            EmitGlow(severCenter, 2.65f, 0.22f, HaloCrimson, HaloCrimsonEnd);
            layer.Flash(hitAirPos, new Color(1.0f, 0.14f, 0.24f), 8.6f, 7.2f, 0.25f);

            for (int i = 0; i < 20; i++)
            {
                bool alongCut = i < 12;
                float sign = (i & 1) == 0 ? 1f : -1f;
                bool isCrimson = (i % 3 != 0);
                Vector3 burstDir = alongCut
                    ? (mainAxis * (sign * UnityEngine.Random.Range(0.85f, 1.40f))
                        + counterAxis * UnityEngine.Random.Range(-0.35f, 0.35f)
                        + flatDir * UnityEngine.Random.Range(-0.20f, 0.45f)).normalized
                    : (flatDir * UnityEngine.Random.Range(-0.5f, 1.0f)
                        + right * UnityEngine.Random.Range(-1f, 1f)
                        + Vector3.up * UnityEngine.Random.Range(-0.6f, 0.9f)).normalized;

                EmitSeverNeedle(
                    hitAirPos + burstDir * UnityEngine.Random.Range(0.06f, 0.22f),
                    burstDir * UnityEngine.Random.Range(7.8f, 14.8f),
                    isCrimson ? SeverWhite : BladeWhite,
                    isCrimson ? CrimsonFlash : SilverEdge,
                    lifeMin: 0.16f, lifeMax: 0.30f);
            }

            // 7. Compact angled plant glint at the dropped ground knife
            EmitStar(knifeDropGroundPos + Vector3.up * 0.14f, Vector3.zero, 0.56f, 0.20f, BladeWhite, CrimsonFlash, roll: 45f, delay: 0.02f);
            EmitGlow(knifeDropGroundPos + Vector3.up * 0.12f, 1.05f, 0.19f, HaloCrimson, HaloCrimsonEnd, delay: 0.02f);
        }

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
            // Layer 1: Jagged Obsidian Sumi-Ink calligraphic backing (frames the blade crisply without muddy black blotches)
            var under = layer.Ribbon(underMesh, SkillFxLayer.Anchor.World, life + 0.04f);
            under.Position = origin - Vector3.up * 0.028f;
            under.Rotation = rot;
            under.PathLength = arcLen;
            under.TrailLength = arcLen;
            under.HeadSpeed = arcLen / (headTime * 1.18f);
            under.HeadStops = true;
            under.GrowTo = 0.26f;
            under.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
            under.ShapeRect = new Vector4(0.05f, 0.93f, 0.05f, 0.95f);
            under.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            under.NoiseScale = new Vector4(0.60f, 1.50f, 0f, 0f);
            under.ChevTex = SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            under.Chev = new Vector4(1.30f, 0.45f, 0.85f, 0.70f);
            under.Colors = ObsidianUnderRamp;
            under.HotTint = CrimsonHotTint;
            under.AgeCurve = UnderAge;
            under.ErodeCurve = UnderErode;
            under.AlphaCurve = UnderAlpha;
            under.Intensity = 1.12f;
            under.Cover = 0.86f;

            // Layer 2: Rich incandescent Arterial-Crimson blade body
            var main = layer.Ribbon(mainMesh, SkillFxLayer.Anchor.World, life);
            main.Position = origin;
            main.Rotation = rot;
            main.PathLength = arcLen;
            main.TrailLength = arcLen * 0.92f;
            main.HeadSpeed = arcLen / headTime;
            main.HeadStops = true;
            main.GrowTo = 0.16f;
            main.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
            main.ShapeRect = new Vector4(0.08f, 0.93f, 0.09f, 0.90f);
            main.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            main.NoiseScale = new Vector4(0.45f, 1.65f, 0f, 0f);
            main.ChevTex = SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
            main.Chev = new Vector4(1.35f, 0.48f, 0.65f, 0.56f);
            main.Colors = mainRamp;
            main.HotTint = CrimsonHotTint;
            main.AgeCurve = ageCurve;
            main.ErodeCurve = erodeCurve;
            main.AlphaCurve = alphaCurve;
            main.Intensity = intensity;
            main.Cover = 0.88f;

            // Layer 3: Narrow incandescent razor-white cutting lip along the outer blade edge
            var sheen = layer.Ribbon(sheenMesh, SkillFxLayer.Anchor.World, life - 0.02f);
            sheen.Position = origin + Vector3.up * 0.016f;
            sheen.Rotation = rot;
            sheen.PathLength = arcLen;
            sheen.TrailLength = arcLen * 0.76f;
            sheen.HeadSpeed = arcLen / (headTime * 0.92f);
            sheen.HeadStops = true;
            sheen.GrowTo = 0.10f;
            sheen.Shape = SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            sheen.ShapeRect = new Vector4(0.06f, 0.92f, 0.10f, 0.92f);
            sheen.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            sheen.NoiseScale = new Vector4(0.48f, 1.45f, 0f, 0f);
            sheen.Colors = RazorRimRamp;
            sheen.HotTint = CrimsonHotTint;
            sheen.AgeCurve = SheenAge;
            sheen.ErodeCurve = SheenErode;
            sheen.AlphaCurve = SheenAlpha;
            sheen.Intensity = intensity * 1.24f;
            sheen.Cover = 0.42f;

            // Layer 4: Tightly hugged sliced-air edge filament
            var whip = layer.Ribbon(whipMesh, SkillFxLayer.Anchor.World, life - 0.01f);
            whip.Position = origin;
            whip.Rotation = rot;
            whip.PathLength = arcLen;
            whip.TrailLength = arcLen * 0.76f;
            whip.HeadSpeed = arcLen / (headTime * 0.92f);
            whip.HeadStops = true;
            whip.GrowTo = 0.16f;
            whip.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            whip.ShapeRect = new Vector4(0.03f, 0.92f, 0.12f, 0.90f);
            whip.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            whip.NoiseScale = new Vector4(0.35f, 0.85f, 0f, 0f);
            whip.Colors = CrimsonBladeRamp;
            whip.HotTint = CrimsonHotTint;
            whip.AgeCurve = AirWhipAge;
            whip.ErodeCurve = AirWhipErode;
            whip.AlphaCurve = AirWhipAlpha;
            whip.Intensity = 1.32f;
            whip.Cover = 0.78f;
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
            var scar = layer.Ribbon(
                groundScarMesh ??= RyougiShikiFxMeshes.BuildGroundStrip("RyougiGroundCutScar", GroundScarLen, 0.36f),
                SkillFxLayer.Anchor.World, 0.52f);
            scar.Position = groundPos + Vector3.up * 0.042f - (rot * Vector3.forward) * (GroundScarLen * 0.5f);
            scar.Rotation = rot;
            scar.PathLength = scar.TrailLength = GroundScarLen;
            scar.HeadSpeed = GroundScarLen / 0.045f;
            scar.HeadStops = true;
            scar.GrowTo = 0.28f;
            scar.Shape = SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            scar.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
            scar.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            scar.NoiseScale = new Vector4(0.55f, 1.25f, 0f, 0f);
            scar.Colors = CrimsonBladeRamp;
            scar.HotTint = CrimsonHotTint;
            scar.AgeCurve = ScarAge;
            scar.ErodeCurve = ScarErode;
            scar.AlphaCurve = ScarAlpha;
            scar.Intensity = 1.18f;
            scar.Cover = 0.90f;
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

        void EmitSeverNeedle(Vector3 at, Vector3 velocity, Color from, Color to, float lifeMin, float lifeMax)
        {
            float len = UnityEngine.Random.Range(0.38f, 0.80f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Dot,
                Stretch = true,
                Position = at,
                Velocity = velocity,
                Drag = 6.2f,
                Gravity = 0.9f,
                Life = UnityEngine.Random.Range(lifeMin, lifeMax),
                SizeFrom = new Vector2(0.044f, len),
                SizeTo = new Vector2(0.020f, len * 0.28f),
                From = from,
                To = to,
                Cover = 0.38f,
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
            var scuff = layer.Ribbon(
                scuffMesh ??= RyougiShikiFxMeshes.BuildGroundStrip("RyougiStepScuff", ScuffLen, 0.18f),
                SkillFxLayer.Anchor.World, 0.25f);
            scuff.Position = groundPos - (rot * Vector3.forward) * 0.20f;
            scuff.Rotation = rot;
            scuff.PathLength = scuff.TrailLength = ScuffLen;
            scuff.Shape = SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            scuff.ShapeRect = new Vector4(0.08f, 0.92f, 0.14f, 0.90f);
            scuff.Noise = SkillFxLayer.Texture("Valencina/fx_t_noise_08");
            scuff.NoiseScale = new Vector4(0.90f, 0.90f, 0f, 0f);
            scuff.Colors = ScuffRamp;
            scuff.HotTint = SilverHotTint;
            scuff.AgeCurve = Line(0f, 0.25f, 0.25f, 0.90f);
            scuff.ErodeCurve = ScuffErode;
            scuff.AlphaCurve = ScuffAlpha;
            scuff.Intensity = 0.78f;
            scuff.Cover = 0.78f;

            var back = -(rot * Vector3.forward);
            for (int i = 0; i < 2; i++)
            {
                var c = DustInk;
                c.a = 0.20f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Smoke,
                    Position = groundPos + Vector3.up * 0.10f + UnityEngine.Random.insideUnitSphere * 0.10f,
                    Velocity = back * 1.1f + Vector3.up * 0.45f,
                    Drag = 3.6f,
                    Life = 0.19f,
                    SizeFrom = Vector2.one * 0.20f,
                    SizeTo = Vector2.one * 0.40f,
                    Roll = UnityEngine.Random.Range(0f, 360f),
                    Spin = 40f,
                    From = c,
                    To = c,
                    Cover = 0.58f,
                });
            }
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
