using System;
using System.Collections.Generic;

namespace Fbt.Core
{
    public enum TalentTier : byte
    {
        White = 0,
        Yellow = 1,
        Red = 2,
    }

    public readonly struct TalentNodeDef
    {
        public readonly int Index;
        public readonly string Id;
        public readonly TalentTier Tier;
        public readonly int Cost;
        public readonly int[] Parents;
        public readonly float LayoutX;
        public readonly float LayoutY;
        public readonly byte ExclusiveGroup;
        public readonly bool Disabled;
        public readonly bool AutoUnlocked;

        public TalentNodeDef(int index, string id, TalentTier tier, int cost, int[] parents, float layoutX, float layoutY, byte exclusiveGroup = 0, bool disabled = false, bool autoUnlocked = false)
        {
            Index = index;
            Id = id;
            Tier = tier;
            Cost = cost;
            Parents = parents ?? Array.Empty<int>();
            LayoutX = layoutX;
            LayoutY = layoutY;
            ExclusiveGroup = exclusiveGroup;
            Disabled = disabled;
            AutoUnlocked = autoUnlocked;
        }
    }

    public static class TalentCatalog
    {
        public const int WhiteCount = 8;
        internal const int MaxLostRoundWhiteTalents = WhiteCount;
        public const int YellowCount = 4;
        public const int RedCount = 2;
        public const int TotalCount = WhiteCount + YellowCount + RedCount;
        public const int MaxCurrency = 999;
        public const ushort ValidMask = (1 << TotalCount) - 1;

        public const byte NoExclusiveGroup = 0;
        public const byte LeftYellowGroup = 1;
        public const byte RightYellowGroup = 2;
        public const byte RedGroup = 3;

        public static readonly TalentNodeDef[] DefaultTree =
        {
            new TalentNodeDef(0, "white_1", TalentTier.White, 1, Array.Empty<int>(), 0.09f, 0.83f),
            new TalentNodeDef(1, "white_2", TalentTier.White, 1, Array.Empty<int>(), 0.20f, 0.83f),
            new TalentNodeDef(2, "white_3", TalentTier.White, 1, Array.Empty<int>(), 0.31f, 0.83f),
            new TalentNodeDef(3, "white_4", TalentTier.White, 1, Array.Empty<int>(), 0.42f, 0.83f),
            new TalentNodeDef(4, "white_5", TalentTier.White, 1, Array.Empty<int>(), 0.58f, 0.83f),
            new TalentNodeDef(5, "white_6", TalentTier.White, 1, Array.Empty<int>(), 0.69f, 0.83f),
            new TalentNodeDef(6, "white_7", TalentTier.White, 1, Array.Empty<int>(), 0.80f, 0.83f),
            new TalentNodeDef(7, "white_8", TalentTier.White, 1, Array.Empty<int>(), 0.91f, 0.83f),

            new TalentNodeDef(8, "yellow_1", TalentTier.Yellow, 1, Array.Empty<int>(), 0.145f, 0.50f, LeftYellowGroup),
            new TalentNodeDef(9, "yellow_2", TalentTier.Yellow, 1, Array.Empty<int>(), 0.365f, 0.50f, LeftYellowGroup),
            new TalentNodeDef(10, "yellow_3", TalentTier.Yellow, 1, Array.Empty<int>(), 0.635f, 0.50f, RightYellowGroup),
            new TalentNodeDef(11, "yellow_4", TalentTier.Yellow, 1, Array.Empty<int>(), 0.855f, 0.50f, RightYellowGroup),

            new TalentNodeDef(12, "red_1", TalentTier.Red, 1, Array.Empty<int>(), 0.255f, 0.17f, RedGroup),
            new TalentNodeDef(13, "red_2", TalentTier.Red, 1, Array.Empty<int>(), 0.745f, 0.17f, RedGroup),
        };

        /// <summary>
        /// Vespa Crabro's emblem-shaped talent tree (coordinates in 0..1 square crest space):
        /// 8 White nodes on the central crest/eyes, 4 Yellow nodes on the left/right wings (no per-wing exclusion,
        /// allowing both yellow talents on the same wing simultaneously), and 2 Red nodes on the split stinger (1 total).
        /// </summary>
        public static readonly TalentNodeDef[] VespaTree =
        {
            // Left crest Whites (0..3): top horn, outer elbow, left eye, lower corner
            new TalentNodeDef(VespaTalents.HigherSpeedMovement, "vespa_higher_speed_movement", TalentTier.White, 1, Array.Empty<int>(), 0.440f, 0.193f),
            new TalentNodeDef(VespaTalents.HarpoonOfReverberation, "vespa_harpoon_of_reverberation", TalentTier.White, 1, Array.Empty<int>(), 0.333f, 0.333f),
            new TalentNodeDef(VespaTalents.MangMastery, "vespa_mang_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.455f, 0.462f),
            new TalentNodeDef(VespaTalents.Relic, "vespa_relic", TalentTier.White, 1, Array.Empty<int>(), 0.384f, 0.590f),
            // Right crest Whites (4..7): symmetric mirror
            new TalentNodeDef(VespaTalents.ProtectionOfHeart, "vespa_protection_of_heart", TalentTier.White, 1, Array.Empty<int>(), 0.560f, 0.193f),
            new TalentNodeDef(VespaTalents.PerfectAttunement, "vespa_perfect_attunement", TalentTier.White, 1, Array.Empty<int>(), 0.667f, 0.333f),
            new TalentNodeDef(VespaTalents.ShinMastery, "vespa_shin_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.545f, 0.462f),
            new TalentNodeDef(VespaTalents.Instinct, "vespa_instinct", TalentTier.White, 1, Array.Empty<int>(), 0.616f, 0.590f),

            // Left wing Yellows (8..9, both allowed): outer wing, inner wing
            new TalentNodeDef(VespaTalents.Beesting, "vespa_beesting", TalentTier.Yellow, 1, Array.Empty<int>(), 0.184f, 0.264f, NoExclusiveGroup),
            new TalentNodeDef(VespaTalents.Waspsting, "vespa_waspsting", TalentTier.Yellow, 1, Array.Empty<int>(), 0.282f, 0.188f, NoExclusiveGroup),
            // Right wing Yellows (10..11, both allowed): inner wing, outer wing
            new TalentNodeDef(VespaTalents.MaximizeSpeed, "vespa_maximize_speed", TalentTier.Yellow, 1, Array.Empty<int>(), 0.718f, 0.188f, NoExclusiveGroup),
            new TalentNodeDef(VespaTalents.CautiousMovement, "vespa_cautious_movement", TalentTier.Yellow, 1, Array.Empty<int>(), 0.816f, 0.264f, NoExclusiveGroup),

            // Split stinger Reds (12..13, pick 1): left blade, right blade
            new TalentNodeDef(VespaTalents.GungnirMastery, "vespa_gungnir_mastery", TalentTier.Red, 1, Array.Empty<int>(), 0.470f, 0.782f, RedGroup),
            new TalentNodeDef(VespaTalents.Hwando, "vespa_hwando", TalentTier.Red, 1, Array.Empty<int>(), 0.530f, 0.782f, RedGroup),
        };

        /// <summary>
        /// Li Shuwen's Yin-Yang (Taijitu) emblem talent tree (coordinates in 0..1 square crest space with 180-degree
        /// rotational symmetry): 8 White nodes flowing along the outer Yang (0..3) and Yin (4..7) magatama bodies,
        /// 4 Yellow nodes forming the swirling S-curve waves around the opposing eyes (all 4 learnable), and 2 mutually
        /// exclusive Red capstones on the opposing eyes (<see cref="LiShuwenTalents.LethalShadow"/> top black eye,
        /// <see cref="LiShuwenTalents.GrandmasterFlow"/> bottom white eye).
        /// </summary>
        public static readonly TalentNodeDef[] LiShuwenTree =
        {
            // Left Yang (white) magatama body Whites (0..3): crown, upper back, lower flank, sweeping tail
            new TalentNodeDef(LiShuwenTalents.IronFist, "li_shuwen_iron_fist", TalentTier.White, 1, Array.Empty<int>(), 0.320f, 0.205f),
            new TalentNodeDef(LiShuwenTalents.TemperedBody, "li_shuwen_tempered_body", TalentTier.White, 1, Array.Empty<int>(), 0.252f, 0.402f),
            new TalentNodeDef(LiShuwenTalents.WallCrusher, "li_shuwen_wall_crusher", TalentTier.White, 1, Array.Empty<int>(), 0.214f, 0.586f),
            new TalentNodeDef(LiShuwenTalents.OneInchPower, "li_shuwen_one_inch_power", TalentTier.White, 1, Array.Empty<int>(), 0.254f, 0.768f),
            // Right Yin (black) magatama body Whites (4..7): exact 180-degree twin (tail, upper flank, lower back, crown)
            new TalentNodeDef(LiShuwenTalents.SwiftStep, "li_shuwen_swift_step", TalentTier.White, 1, Array.Empty<int>(), 0.746f, 0.232f),
            new TalentNodeDef(LiShuwenTalents.RelentlessAdvance, "li_shuwen_relentless_advance", TalentTier.White, 1, Array.Empty<int>(), 0.786f, 0.414f),
            new TalentNodeDef(LiShuwenTalents.CloseQuarters, "li_shuwen_close_quarters", TalentTier.White, 1, Array.Empty<int>(), 0.748f, 0.598f),
            new TalentNodeDef(LiShuwenTalents.YinYangFlow, "li_shuwen_yin_yang_flow", TalentTier.White, 1, Array.Empty<int>(), 0.680f, 0.795f),

            // Swirling golden S-curve head waves Yellows (8..11, all learnable): upper Yang S-wave (8..9), lower Yin S-wave (10..11)
            new TalentNodeDef(LiShuwenTalents.FlurryOfStrikes, "li_shuwen_flurry_of_strikes", TalentTier.Yellow, 1, Array.Empty<int>(), 0.599f, 0.188f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.TwinBarge, "li_shuwen_twin_barge", TalentTier.Yellow, 1, Array.Empty<int>(), 0.599f, 0.387f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.PhantomAssault, "li_shuwen_phantom_assault", TalentTier.Yellow, 1, Array.Empty<int>(), 0.401f, 0.613f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.GhostLunge, "li_shuwen_ghost_lunge", TalentTier.Yellow, 1, Array.Empty<int>(), 0.401f, 0.812f, NoExclusiveGroup),

            // Opposing Taijitu eye Reds (12..13, pick 1): top black Destruction eye, bottom white Harmony eye
            new TalentNodeDef(LiShuwenTalents.LethalShadow, "li_shuwen_lethal_shadow", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.2875f, RedGroup),
            new TalentNodeDef(LiShuwenTalents.GrandmasterFlow, "li_shuwen_grandmaster_flow", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.7125f, RedGroup),
        };

        /// <summary>
        /// Ikki Kurogane's rat-emblem talent tree (coordinates in normalized 1.66:1 crest space):
        /// 8 White nodes across the seamless tail, body, sleek snout, and piercing eye, 4 Yellow nodes on the
        /// agile extremities (tail whip tip, far front arm, coiled hind legs, near front arm; all 4 learnable),
        /// and 2 mutually exclusive Red capstones on the twin cupped rat ears (1 total).
        /// </summary>
        public static readonly TalentNodeDef[] IkkiTree =
        {
            // Core rat skeleton & head Whites (0..7): tail mid, tail base, haunch, spine, belly, shoulder, snout/head, eye
            new TalentNodeDef(IkkiTalents.HonedTechnique, "ikki_honed_technique", TalentTier.White, 1, Array.Empty<int>(), 0.068f, 0.564f),
            new TalentNodeDef(IkkiTalents.SwordsmanVigor, "ikki_swordsman_vigor", TalentTier.White, 1, Array.Empty<int>(), 0.246f, 0.722f),
            new TalentNodeDef(IkkiTalents.ShuraStride, "ikki_shura_stride", TalentTier.White, 1, Array.Empty<int>(), 0.376f, 0.548f),
            new TalentNodeDef(IkkiTalents.KeenEdge, "ikki_keen_edge", TalentTier.White, 1, Array.Empty<int>(), 0.494f, 0.346f),
            new TalentNodeDef(IkkiTalents.PiercingLunge, "ikki_piercing_lunge", TalentTier.White, 1, Array.Empty<int>(), 0.514f, 0.548f),
            new TalentNodeDef(IkkiTalents.ElusiveShadow, "ikki_elusive_shadow", TalentTier.White, 1, Array.Empty<int>(), 0.630f, 0.492f),
            new TalentNodeDef(IkkiTalents.MasterPages, "ikki_master_pages", TalentTier.White, 1, Array.Empty<int>(), 0.836f, 0.492f),
            new TalentNodeDef(IkkiTalents.FirstLevelEye, "ikki_first_level_eye", TalentTier.White, 1, Array.Empty<int>(), 0.775f, 0.428f),

            // Agile extremity Yellows (8..11, all learnable): tail whip tip, far front arm, hind legs, near front arm
            new TalentNodeDef(IkkiTalents.PhantomStrike, "ikki_phantom_strike", TalentTier.Yellow, 1, Array.Empty<int>(), 0.184f, 0.264f, NoExclusiveGroup),
            new TalentNodeDef(IkkiTalents.BladeParry, "ikki_blade_parry", TalentTier.Yellow, 1, Array.Empty<int>(), 0.748f, 0.680f, NoExclusiveGroup),
            new TalentNodeDef(IkkiTalents.ShuraMastery, "ikki_shura_mastery", TalentTier.Yellow, 1, Array.Empty<int>(), 0.396f, 0.818f, NoExclusiveGroup),
            new TalentNodeDef(IkkiTalents.BookMastery, "ikki_book_mastery", TalentTier.Yellow, 1, Array.Empty<int>(), 0.658f, 0.762f, NoExclusiveGroup),

            // Twin cupped rat-ear Reds (12..13, pick 1): back ear, front ear
            new TalentNodeDef(IkkiTalents.EternalShura, "ikki_eternal_shura", TalentTier.Red, 1, Array.Empty<int>(), 0.630f, 0.256f, RedGroup),
            new TalentNodeDef(IkkiTalents.CursedShura, "ikki_cursed_shura", TalentTier.Red, 1, Array.Empty<int>(), 0.724f, 0.262f, RedGroup),
        };

        /// <summary>
        /// Zenitsu Agatsuma's twin-lightning-bolts emblem talent tree (coordinates in normalized 1.48:1 crest space,
        /// mirrored across x = 0.5): two pure classic lightning bolts with 8 White nodes along the upper blades and
        /// lower necks (0..3 left bolt, 4..7 right bolt), 4 Yellow nodes on the wide central Z-step wings (all 4
        /// learnable, enabling Yellow 2 + Yellow 4 synergy), and 2 mutually exclusive Red capstones on the piercing
        /// bottom strike tips (12 left, 13 right).
        /// </summary>
        public static readonly TalentNodeDef[] ZenitsuTree =
        {
            // Left lightning bolt Whites (0..3): top crown, upper blade, mid-upper blade, lower spear neck
            new TalentNodeDef(ZenitsuTalents.LightningAgility, "zenitsu_lightning_agility", TalentTier.White, 1, Array.Empty<int>(), 0.225f, 0.138f),
            new TalentNodeDef(ZenitsuTalents.StormFortitude, "zenitsu_storm_fortitude", TalentTier.White, 1, Array.Empty<int>(), 0.269f, 0.264f),
            new TalentNodeDef(ZenitsuTalents.GaleStep, "zenitsu_gale_step", TalentTier.White, 1, Array.Empty<int>(), 0.313f, 0.388f),
            new TalentNodeDef(ZenitsuTalents.ThunderclapFinisher, "zenitsu_thunderclap_finisher", TalentTier.White, 1, Array.Empty<int>(), 0.307f, 0.630f),
            // Right lightning bolt Whites (4..7): symmetric mirror
            new TalentNodeDef(ZenitsuTalents.ThunderCapacity, "zenitsu_thunder_capacity", TalentTier.White, 1, Array.Empty<int>(), 0.775f, 0.138f),
            new TalentNodeDef(ZenitsuTalents.FirstFormFlash, "zenitsu_first_form_flash", TalentTier.White, 1, Array.Empty<int>(), 0.731f, 0.264f),
            new TalentNodeDef(ZenitsuTalents.ZigzagSurge, "zenitsu_zigzag_surge", TalentTier.White, 1, Array.Empty<int>(), 0.687f, 0.388f),
            new TalentNodeDef(ZenitsuTalents.TempestWrath, "zenitsu_tempest_wrath", TalentTier.White, 1, Array.Empty<int>(), 0.693f, 0.630f),

            // Iconic central Z-step wings Yellows (8..11, all learnable): outer & inner Z-peaks per bolt
            new TalentNodeDef(ZenitsuTalents.OverchargedMarks, "zenitsu_overcharged_marks", TalentTier.Yellow, 1, Array.Empty<int>(), 0.239f, 0.512f, NoExclusiveGroup),
            new TalentNodeDef(ZenitsuTalents.LightningForm, "zenitsu_lightning_form", TalentTier.Yellow, 1, Array.Empty<int>(), 0.361f, 0.506f, NoExclusiveGroup),
            new TalentNodeDef(ZenitsuTalents.ThunderBreathing, "zenitsu_thunder_breathing", TalentTier.Yellow, 1, Array.Empty<int>(), 0.639f, 0.506f, NoExclusiveGroup),
            new TalentNodeDef(ZenitsuTalents.RicochetFlash, "zenitsu_ricochet_flash", TalentTier.Yellow, 1, Array.Empty<int>(), 0.761f, 0.512f, NoExclusiveGroup),

            // Twin piercing strike tip Reds (12..13, pick 1): left bolt tip, right bolt tip
            new TalentNodeDef(ZenitsuTalents.ThunderRetaliation, "zenitsu_thunder_retaliation", TalentTier.Red, 1, Array.Empty<int>(), 0.361f, 0.766f, RedGroup),
            new TalentNodeDef(ZenitsuTalents.EndlessThunder, "zenitsu_endless_thunder", TalentTier.Red, 1, Array.Empty<int>(), 0.639f, 0.766f, RedGroup),
        };

        /// <summary>
        /// Lei Heng's sword-shaped talent tree (normalized coordinates on Tiantui Star's Blade, 778x450 ref box):
        /// 8 White nodes on the wrapped handle, revolver drum, and 6 Damascus blade bays between tubes;
        /// 4 Yellow nodes on exhaust tubes 1–4 (unrestricted combination); 2 Red capstones on tip exhaust tubes 5–6 (pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] LeiHengTree =
        {
            new TalentNodeDef(LeiHengTalents.ReloadMastery, "lei_heng_reload_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.4708f, 0.5790f),
            new TalentNodeDef(LeiHengTalents.BeastlyInstinct, "lei_heng_beastly_instinct", TalentTier.White, 1, Array.Empty<int>(), 0.5412f, 0.5199f),
            new TalentNodeDef(LeiHengTalents.LetsDance, "lei_heng_lets_dance", TalentTier.White, 1, Array.Empty<int>(), 0.6085f, 0.4605f),
            new TalentNodeDef(LeiHengTalents.TheThumb, "lei_heng_the_thumb", TalentTier.White, 1, Array.Empty<int>(), 0.2110f, 0.7933f),
            new TalentNodeDef(LeiHengTalents.BiggerWeapons, "lei_heng_bigger_weapons", TalentTier.White, 1, Array.Empty<int>(), 0.3878f, 0.6539f),
            new TalentNodeDef(LeiHengTalents.StaggeringStrength, "lei_heng_staggering_strength", TalentTier.White, 1, Array.Empty<int>(), 0.6750f, 0.3983f),
            new TalentNodeDef(LeiHengTalents.BladeDeflection, "lei_heng_blade_deflection", TalentTier.White, 1, Array.Empty<int>(), 0.7401f, 0.3303f),
            new TalentNodeDef(LeiHengTalents.PowderChoke, "lei_heng_powder_choke", TalentTier.White, 1, Array.Empty<int>(), 0.8017f, 0.2496f),

            new TalentNodeDef(LeiHengTalents.CapoIIII, "lei_heng_capo_iiii", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4911f, 0.4874f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.TiantuiStarsBlade, "lei_heng_tiantui_stars_blade", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5577f, 0.4251f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.WingedTiger, "lei_heng_winged_tiger", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6229f, 0.3577f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.UnrelentingHunt, "lei_heng_unrelenting_hunt", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6865f, 0.2843f, NoExclusiveGroup),

            new TalentNodeDef(LeiHengTalents.LeiHengRed, "lei_heng_red_lei_heng", TalentTier.Red, 1, Array.Empty<int>(), 0.7478f, 0.2026f, RedGroup),
            new TalentNodeDef(LeiHengTalents.TiantuiStar, "lei_heng_tiantui_star", TalentTier.Red, 1, Array.Empty<int>(), 0.8066f, 0.1109f, RedGroup),
        };

        /// <summary>
        /// Metal Bat's twin-steel-bats &amp; impact-crest talent tree (normalized 1.44:1 crest space, mirrored across x = 0.5):
        /// 8 White nodes along the twin steel baseball bats (0..3 left bat, 4..7 right bat), 4 Yellow nodes on the
        /// outer jagged shockwave fins (all 4 learnable), and 2 mutually exclusive Red capstones in the central
        /// Fighting Spirit crown &amp; Grand Slam home-plate core (12 top, 13 bottom).
        /// </summary>
        public static readonly TalentNodeDef[] MetalBatTree =
        {
            // Left steel bat Whites (0..3): grip, neck, lower barrel, upper barrel
            new TalentNodeDef(MetalBatTalents.HeavyAlloy, "metal_bat_heavy_alloy", TalentTier.White, 1, Array.Empty<int>(), 0.398f, 0.785f),
            new TalentNodeDef(MetalBatTalents.TemperedBat, "metal_bat_tempered_bat", TalentTier.White, 1, Array.Empty<int>(), 0.352f, 0.618f),
            new TalentNodeDef(MetalBatTalents.CurbRicochet, "metal_bat_curb_ricochet", TalentTier.White, 1, Array.Empty<int>(), 0.296f, 0.435f),
            new TalentNodeDef(MetalBatTalents.UrbanArsenal, "metal_bat_urban_arsenal", TalentTier.White, 1, Array.Empty<int>(), 0.242f, 0.245f),
            // Right steel bat Whites (4..7): symmetric mirror
            new TalentNodeDef(MetalBatTalents.RecklessCharge, "metal_bat_reckless_charge", TalentTier.White, 1, Array.Empty<int>(), 0.602f, 0.785f),
            new TalentNodeDef(MetalBatTalents.StreetTough, "metal_bat_street_tough", TalentTier.White, 1, Array.Empty<int>(), 0.648f, 0.618f),
            new TalentNodeDef(MetalBatTalents.PitchKing, "metal_bat_pitch_king", TalentTier.White, 1, Array.Empty<int>(), 0.704f, 0.435f),
            new TalentNodeDef(MetalBatTalents.SpiritGrip, "metal_bat_spirit_grip", TalentTier.White, 1, Array.Empty<int>(), 0.758f, 0.245f),

            // Outer steel shockwave fins Yellows (8..11, all learnable)
            new TalentNodeDef(MetalBatTalents.Baseball, "metal_bat_baseball", TalentTier.Yellow, 1, Array.Empty<int>(), 0.145f, 0.315f, NoExclusiveGroup),
            new TalentNodeDef(MetalBatTalents.HeavyBall, "metal_bat_heavy_ball", TalentTier.Yellow, 1, Array.Empty<int>(), 0.188f, 0.540f, NoExclusiveGroup),
            new TalentNodeDef(MetalBatTalents.HurricaneTornado, "metal_bat_hurricane_tornado", TalentTier.Yellow, 1, Array.Empty<int>(), 0.855f, 0.315f, NoExclusiveGroup),
            new TalentNodeDef(MetalBatTalents.ProAthlete, "metal_bat_pro_athlete", TalentTier.Yellow, 1, Array.Empty<int>(), 0.812f, 0.540f, NoExclusiveGroup),

            // Central Fighting Spirit crown & Technicality home-plate Reds (12..13, pick 1)
            new TalentNodeDef(MetalBatTalents.UnbrokenSpirit, "metal_bat_unbroken_spirit", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.295f, RedGroup),
            new TalentNodeDef(MetalBatTalents.Technicality, "metal_bat_technicality", TalentTier.Red, 1, Array.Empty<int>(), 0.500f, 0.560f, RedGroup),
        };

        /// <summary>
        /// Billy the Kid's revolver-cylinder &amp; cartridge-rack talent tree (normalized 1.62:1 emblem space):
        /// 8 White nodes arranged as 2 rows of 4 upright cartridges on the right (0..3 top row, 4..7 bottom row),
        /// 4 Yellow nodes in the left/right revolver cylinder chambers at 10, 8, 2, and 4 o'clock (all 4 learnable),
        /// and 2 mutually exclusive Red capstones in the top (12 o'clock) and bottom (6 o'clock) chambers (pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] BillyTree =
        {
            // Right cartridge rack Whites — top row (0..3) and bottom row (4..7)
            new TalentNodeDef(BillyTalents.LongBarrel, "billy_long_barrel", TalentTier.White, 1, Array.Empty<int>(), 0.600f, 0.340f),
            new TalentNodeDef(BillyTalents.HollowPoint, "billy_hollow_point", TalentTier.White, 1, Array.Empty<int>(), 0.704f, 0.340f),
            new TalentNodeDef(BillyTalents.QuickHands, "billy_quick_hands", TalentTier.White, 1, Array.Empty<int>(), 0.808f, 0.340f),
            new TalentNodeDef(BillyTalents.EagleEye, "billy_eagle_eye", TalentTier.White, 1, Array.Empty<int>(), 0.912f, 0.340f),
            new TalentNodeDef(BillyTalents.Deadeye, "billy_deadeye", TalentTier.White, 1, Array.Empty<int>(), 0.600f, 0.732f),
            new TalentNodeDef(BillyTalents.SlipGuard, "billy_slip_guard", TalentTier.White, 1, Array.Empty<int>(), 0.704f, 0.732f),
            new TalentNodeDef(BillyTalents.LuckyCoin, "billy_lucky_coin", TalentTier.White, 1, Array.Empty<int>(), 0.808f, 0.732f),
            new TalentNodeDef(BillyTalents.SteadyAim, "billy_steady_aim", TalentTier.White, 1, Array.Empty<int>(), 0.912f, 0.732f),

            // Revolver cylinder flanking chambers Yellows (8..11, all learnable): 10, 8, 2, 4 o'clock
            new TalentNodeDef(BillyTalents.Stash, "billy_stash", TalentTier.Yellow, 1, Array.Empty<int>(), 0.1510f, 0.3840f, NoExclusiveGroup),
            new TalentNodeDef(BillyTalents.EscapeArt, "billy_escape_art", TalentTier.Yellow, 1, Array.Empty<int>(), 0.1510f, 0.6160f, NoExclusiveGroup),
            new TalentNodeDef(BillyTalents.Thunderer, "billy_thunderer", TalentTier.Yellow, 1, Array.Empty<int>(), 0.3990f, 0.3840f, NoExclusiveGroup),
            new TalentNodeDef(BillyTalents.Wanted, "billy_wanted", TalentTier.Yellow, 1, Array.Empty<int>(), 0.3990f, 0.6160f, NoExclusiveGroup),

            // Revolver cylinder vertical axis Reds (12..13, pick 1): 12 o'clock firing chamber & 6 o'clock chamber
            new TalentNodeDef(BillyTalents.FirstPerson, "billy_first_person", TalentTier.Red, 1, Array.Empty<int>(), 0.2750f, 0.2680f, RedGroup),
            new TalentNodeDef(BillyTalents.Quickdraw, "billy_quickdraw", TalentTier.Red, 1, Array.Empty<int>(), 0.2750f, 0.7320f, RedGroup),
        };

        /// <summary>
        /// Ricardo's fiery Middle Big Brother silhouette talent tree (normalized 1:1 emblem space):
        /// 8 White nodes across the 4 outer violet flames (0..3) and 4 top spiky-hair crown blades (4..7),
        /// 4 Yellow nodes on the 4 sharp lower cloak collar spikes (8..11, all learnable),
        /// and 2 mutually exclusive Red capstones on the twin glowing eyes &amp; glare flares (12 left The Family, 13 right The Middle).
        /// </summary>
        public static readonly TalentNodeDef[] RicardoTree =
        {
            // Outer violet flames Whites (0..3): left flame, top-left flame, top-crown wave flame, right flame wing
            new TalentNodeDef(RicardoTalents.ThickSkin, "ricardo_thick_skin", TalentTier.White, 1, Array.Empty<int>(), 0.154f, 0.348f),
            new TalentNodeDef(RicardoTalents.HeavyKnuckles, "ricardo_heavy_knuckles", TalentTier.White, 1, Array.Empty<int>(), 0.354f, 0.184f),
            new TalentNodeDef(RicardoTalents.StreetStride, "ricardo_street_stride", TalentTier.White, 1, Array.Empty<int>(), 0.614f, 0.098f),
            new TalentNodeDef(RicardoTalents.JaggedStrikes, "ricardo_jagged_strikes", TalentTier.White, 1, Array.Empty<int>(), 0.822f, 0.542f),
            // Top spiky hair crown Whites (4..7): left to right across the pompadour spikes
            new TalentNodeDef(RicardoTalents.IronGuard, "ricardo_iron_guard", TalentTier.White, 1, Array.Empty<int>(), 0.398f, 0.282f),
            new TalentNodeDef(RicardoTalents.RelentlessBrawler, "ricardo_relentless_brawler", TalentTier.White, 1, Array.Empty<int>(), 0.538f, 0.256f),
            new TalentNodeDef(RicardoTalents.LongGrudge, "ricardo_long_grudge", TalentTier.White, 1, Array.Empty<int>(), 0.638f, 0.250f),
            new TalentNodeDef(RicardoTalents.CrushingImpact, "ricardo_crushing_impact", TalentTier.White, 1, Array.Empty<int>(), 0.736f, 0.334f),

            // Lower cloak collar spikes Yellows (8..11, all learnable): left upper/lower, right upper/lower
            new TalentNodeDef(RicardoTalents.Vengeance, "ricardo_vengeance", TalentTier.Yellow, 1, Array.Empty<int>(), 0.236f, 0.774f, NoExclusiveGroup),
            new TalentNodeDef(RicardoTalents.DontResist, "ricardo_dont_resist", TalentTier.Yellow, 1, Array.Empty<int>(), 0.256f, 0.868f, NoExclusiveGroup),
            new TalentNodeDef(RicardoTalents.BrushItOff, "ricardo_brush_it_off", TalentTier.Yellow, 1, Array.Empty<int>(), 0.742f, 0.774f, NoExclusiveGroup),
            new TalentNodeDef(RicardoTalents.StrictRules, "ricardo_strict_rules", TalentTier.Yellow, 1, Array.Empty<int>(), 0.720f, 0.868f, NoExclusiveGroup),

            // Twin glowing eyes Reds (12..13, pick 1): left eye The Family / right eye The Middle
            new TalentNodeDef(RicardoTalents.TheFamily, "ricardo_the_family", TalentTier.Red, 1, Array.Empty<int>(), 0.370f, 0.698f, RedGroup),
            new TalentNodeDef(RicardoTalents.TheMiddle, "ricardo_the_middle", TalentTier.Red, 1, Array.Empty<int>(), 0.606f, 0.698f, RedGroup),
        };

        /// <summary>
        /// Hei's porcelain-mask emblem talent tree (coordinates in normalized 0..1 square emblem space, mirrored across x = 0.5):
        /// 8 White nodes forming the outer sculpted porcelain shell (0..3 left temple, cheekbone, jawline, chin; 4..7 mirror),
        /// 4 Yellow nodes on the inner facial plates (8 upper-left cobalt lightning bolt, 9 inner-left cheek &amp; bolt fang,
        /// 10..11 symmetric right brow &amp; inner cheek; all 4 learnable), and 2 mutually exclusive Red capstones in the twin
        /// slanted black almond eyes (12 left eye, 13 right eye; pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] HeiTree =
        {
            // Outer left porcelain shell Whites (0..3): upper temple, outer cheekbone, jawline, left chin
            new TalentNodeDef(HeiTalents.ExtraWireCharge, "hei_extra_wire_charge", TalentTier.White, 1, Array.Empty<int>(), 0.2401f, 0.1796f),
            new TalentNodeDef(HeiTalents.ContractorAgility, "hei_contractor_agility", TalentTier.White, 1, Array.Empty<int>(), 0.2205f, 0.5312f),
            new TalentNodeDef(HeiTalents.BulletproofCoat, "hei_bulletproof_coat", TalentTier.White, 1, Array.Empty<int>(), 0.2642f, 0.6780f),
            new TalentNodeDef(HeiTalents.HighVoltageWire, "hei_high_voltage_wire", TalentTier.White, 1, Array.Empty<int>(), 0.4288f, 0.8364f),
            // Outer right porcelain shell Whites (4..7): exact symmetric mirror
            new TalentNodeDef(HeiTalents.ShadowStep, "hei_shadow_step", TalentTier.White, 1, Array.Empty<int>(), 0.7599f, 0.1796f),
            new TalentNodeDef(HeiTalents.ConductiveOverload, "hei_conductive_overload", TalentTier.White, 1, Array.Empty<int>(), 0.7795f, 0.5312f),
            new TalentNodeDef(HeiTalents.SteelThreadMastery, "hei_steel_thread_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.7358f, 0.6780f),
            new TalentNodeDef(HeiTalents.NightEyes, "hei_night_eyes", TalentTier.White, 1, Array.Empty<int>(), 0.5712f, 0.8364f),

            // Inner facial plates & cobalt lightning bolt Yellows (8..11, all learnable)
            new TalentNodeDef(HeiTalents.ShadowDouble, "hei_shadow_double", TalentTier.Yellow, 1, Array.Empty<int>(), 0.3888f, 0.3095f, NoExclusiveGroup),
            new TalentNodeDef(HeiTalents.FakeDeath, "hei_fake_death", TalentTier.Yellow, 1, Array.Empty<int>(), 0.3888f, 0.5961f, NoExclusiveGroup),
            new TalentNodeDef(HeiTalents.AirVolley, "hei_air_volley", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6112f, 0.3095f, NoExclusiveGroup),
            new TalentNodeDef(HeiTalents.DaggerNetwork, "hei_dagger_network", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6112f, 0.5961f, NoExclusiveGroup),

            // Twin slanted obsidian eyes Reds (12..13, pick 1): left Contractor eye, right Contractor eye
            new TalentNodeDef(HeiTalents.ContractorJudgment, "hei_contractor_judgment", TalentTier.Red, 1, Array.Empty<int>(), 0.3060f, 0.4181f, RedGroup),
            new TalentNodeDef(HeiTalents.SkyReaper, "hei_sky_reaper", TalentTier.Red, 1, Array.Empty<int>(), 0.6940f, 0.4181f, RedGroup),
        };

        /// <summary>
        /// Bruno Bucciarati's Sticky Fingers Stand bust talent tree (torso and upwards in normalized 1.20:1 emblem space,
        /// mirrored across x = 0.5): 8 White nodes across the upper helmet domes, upper chest pecs, mid-torso abs/flanks,
        /// and ribbed waist belt (0..3 left, 4..7 right), 4 Yellow nodes on the closed eye-visor halves and ribbed shoulder
        /// pauldrons (8 left visor, 9 left shoulder, 10 right visor, 11 right shoulder; all 4 learnable), and 2 mutually
        /// exclusive Red capstones on the Stand's muscular arms (12 left arm, 13 right arm; pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] BrunoTree =
        {
            // Left bust Whites (0..3): helmet dome, upper chest pec, mid-torso abs/oblique, ribbed waist belt
            new TalentNodeDef(BrunoTalents.CapoAgility, "bruno_capo_agility", TalentTier.White, 1, Array.Empty<int>(), 0.4515f, 0.1596f),
            new TalentNodeDef(BrunoTalents.LongZipperArm, "bruno_long_zipper_arm", TalentTier.White, 1, Array.Empty<int>(), 0.4244f, 0.5284f),
            new TalentNodeDef(BrunoTalents.SwiftZipperGlide, "bruno_swift_zipper_glide", TalentTier.White, 1, Array.Empty<int>(), 0.4457f, 0.7156f),
            new TalentNodeDef(BrunoTalents.CleanSplit, "bruno_clean_split", TalentTier.White, 1, Array.Empty<int>(), 0.4147f, 0.8990f),
            // Right bust Whites (4..7): exact symmetric mirror
            new TalentNodeDef(BrunoTalents.LeaderResolve, "bruno_leader_resolve", TalentTier.White, 1, Array.Empty<int>(), 0.5485f, 0.1596f),
            new TalentNodeDef(BrunoTalents.SteadfastBarrier, "bruno_steadfast_barrier", TalentTier.White, 1, Array.Empty<int>(), 0.5756f, 0.5284f),
            new TalentNodeDef(BrunoTalents.DeepPocket, "bruno_deep_pocket", TalentTier.White, 1, Array.Empty<int>(), 0.5543f, 0.7156f),
            new TalentNodeDef(BrunoTalents.RelentlessAri, "bruno_relentless_ari", TalentTier.White, 1, Array.Empty<int>(), 0.5853f, 0.8990f),

            // Closed eye-visor halves & ribbed white pauldrons Yellows (8..11, all learnable)
            new TalentNodeDef(BrunoTalents.AreYouPrepared, "bruno_are_you_prepared", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4564f, 0.2599f, NoExclusiveGroup),
            new TalentNodeDef(BrunoTalents.HoleExpert, "bruno_hole_expert", TalentTier.Yellow, 1, Array.Empty<int>(), 0.2886f, 0.4953f, NoExclusiveGroup),
            new TalentNodeDef(BrunoTalents.UnzipYourAss, "bruno_unzip_your_ass", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5436f, 0.2599f, NoExclusiveGroup),
            new TalentNodeDef(BrunoTalents.ZipperMine, "bruno_zipper_mine", TalentTier.Yellow, 1, Array.Empty<int>(), 0.7114f, 0.4953f, NoExclusiveGroup),

            // Both Stand arms Reds (12..13, pick 1): left arm, right arm
            new TalentNodeDef(BrunoTalents.OldOpezdalMemories, "bruno_old_opezdal_memories", TalentTier.Red, 1, Array.Empty<int>(), 0.1625f, 0.6844f, RedGroup),
            new TalentNodeDef(BrunoTalents.RandomBullshitGo, "bruno_random_bullshit_go", TalentTier.Red, 1, Array.Empty<int>(), 0.8375f, 0.6844f, RedGroup),
        };

        /// <summary>
        /// Kishibe Rohan's manga manuscript page &amp; fountain pen talent tree (normalized 1.553:1 emblem space):
        /// 8 White manga panels (0..7) distributed across the page, 3 Yellow featured manga panels on the page
        /// (8 top-center, 9 lower-left, 10 bottom-right) plus 1 separate Yellow fountain pen on the right (11; all 4 learnable),
        /// and 2 mutually exclusive Red climax showdown panels in the center row (12 classic pig, 13 rooster; pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] RohanTree =
        {
            // Manga page White panels (0..7)
            new TalentNodeDef(0, "rohan_white_vitality_speed", TalentTier.White, 1, Array.Empty<int>(), 0.1824f, 0.2091f),
            new TalentNodeDef(1, "rohan_white_int", TalentTier.White, 1, Array.Empty<int>(), 0.5758f, 0.2088f),
            new TalentNodeDef(2, "rohan_white_ripped_duration", TalentTier.White, 1, Array.Empty<int>(), 0.3082f, 0.7001f),
            new TalentNodeDef(3, "rohan_white_ripped_slow", TalentTier.White, 1, Array.Empty<int>(), 0.4354f, 0.7001f),
            new TalentNodeDef(4, "rohan_white_range_rw", TalentTier.White, 1, Array.Empty<int>(), 0.1653f, 0.8971f),
            new TalentNodeDef(5, "rohan_white_melee_q_stun", TalentTier.White, 1, Array.Empty<int>(), 0.2922f, 0.8971f),
            new TalentNodeDef(6, "rohan_white_damage_er", TalentTier.White, 1, Array.Empty<int>(), 0.4206f, 0.8972f),
            new TalentNodeDef(7, "rohan_white_enemy_gold", TalentTier.White, 1, Array.Empty<int>(), 0.5758f, 0.7000f),

            // 3 Yellow featured manga panels (8..10) + separate Yellow fountain pen on the right (11), all learnable
            new TalentNodeDef(8, "rohan_yellow_zeal", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4040f, 0.2091f, NoExclusiveGroup),
            new TalentNodeDef(9, "rohan_yellow_immortal_art", TalentTier.Yellow, 1, Array.Empty<int>(), 0.1778f, 0.7001f, NoExclusiveGroup),
            new TalentNodeDef(RohanTalents.ManuscriptDetonation, "rohan_yellow_manuscript", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5758f, 0.8971f, NoExclusiveGroup),
            new TalentNodeDef(11, "rohan_yellow_pen", TalentTier.Yellow, 1, Array.Empty<int>(), 0.8223f, 0.4660f, NoExclusiveGroup),

            // Center climax Red showdown panels (12 classic pig, 13 rooster; pick 1)
            new TalentNodeDef(12, "rohan_red_pig", TalentTier.Red, 1, Array.Empty<int>(), 0.0777f, 0.5000f, RedGroup),
            new TalentNodeDef(RohanTalents.HarmfulArt, "rohan_red_rooster", TalentTier.Red, 1, Array.Empty<int>(), 0.5758f, 0.5029f, RedGroup),
        };

        /// <summary>
        /// Valencina's tree on the Game Target sign: the rapier is Contrappunto, whites 0..3 and yellows 8..9, the saber Candela,
        /// whites 4..7 and yellows 10..11; each sword holds the yellows that suit its red.
        /// </summary>
        public static readonly TalentNodeDef[] ValencinaTree =
        {
            new TalentNodeDef(ValencinaTalents.Incendiary, "valencina_white_1", TalentTier.White, 1, Array.Empty<int>(), 0.3472f, 0.3455f),
            new TalentNodeDef(ValencinaTalents.CoolHead, "valencina_white_2", TalentTier.White, 1, Array.Empty<int>(), 0.4285f, 0.4277f),
            new TalentNodeDef(ValencinaTalents.RedLine, "valencina_white_3", TalentTier.White, 1, Array.Empty<int>(), 0.5771f, 0.5780f),
            new TalentNodeDef(ValencinaTalents.BorrowedBeat, "valencina_white_4", TalentTier.White, 1, Array.Empty<int>(), 0.6584f, 0.6602f),
            new TalentNodeDef(ValencinaTalents.InStep, "valencina_white_5", TalentTier.White, 1, Array.Empty<int>(), 0.6539f, 0.3553f),
            new TalentNodeDef(ValencinaTalents.NoBow, "valencina_white_6", TalentTier.White, 1, Array.Empty<int>(), 0.5786f, 0.4358f),
            new TalentNodeDef(ValencinaTalents.Duelist, "valencina_white_7", TalentTier.White, 1, Array.Empty<int>(), 0.4348f, 0.5812f),
            new TalentNodeDef(ValencinaTalents.DeepCut, "valencina_white_8", TalentTier.White, 1, Array.Empty<int>(), 0.3573f, 0.6553f),

            new TalentNodeDef(ValencinaTalents.Contrattempo, "valencina_yellow_1", TalentTier.Yellow, 1, Array.Empty<int>(), 0.7538f, 0.7565f, NoExclusiveGroup),
            new TalentNodeDef(ValencinaTalents.Fuoco, "valencina_yellow_2", TalentTier.Yellow, 1, Array.Empty<int>(), 0.8590f, 0.8628f, NoExclusiveGroup),
            new TalentNodeDef(ValencinaTalents.Preda, "valencina_yellow_3", TalentTier.Yellow, 1, Array.Empty<int>(), 0.2640f, 0.7409f, NoExclusiveGroup),
            new TalentNodeDef(ValencinaTalents.Spada, "valencina_yellow_4", TalentTier.Yellow, 1, Array.Empty<int>(), 0.1660f, 0.8266f, NoExclusiveGroup),

            new TalentNodeDef(ValencinaTalents.Contrappunto, "valencina_contrappunto", TalentTier.Red, 1, Array.Empty<int>(), 0.1494f, 0.1457f, RedGroup),
            new TalentNodeDef(ValencinaTalents.Candela, "valencina_candela", TalentTier.Red, 1, Array.Empty<int>(), 0.8315f, 0.1527f, RedGroup),
        };

        /// <summary>
        /// Yoshikage Kira's Killer Queen Stand bust emblem tree (normalized 1.2:1 emblem space, zero G-combo modifiers):
        /// 8 symmetric White segments on the Stand's feline head &amp; torso (0/4 cat ears &amp; crown, 1/5 upper pectorals,
        /// 2/6 sculpted abs, 3/7 studded waist belt), 4 Yellow nodes on the piercing feline eye sockets (8/10) and
        /// golden skull shoulders (9/11; all learnable), and 2 mutually exclusive Red capstones on the Stand's
        /// muscular detonator arms (12 left arm, 13 right arm; pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] KiraTree =
        {
            // Left bust Whites (0..3): cat ear & crown, upper chest pec, mid-torso abs, studded waist belt
            new TalentNodeDef(KiraTalents.ColdCalculation, "kira_white_cold_calc", TalentTier.White, 1, Array.Empty<int>(), 0.4560f, 0.1480f),
            new TalentNodeDef(KiraTalents.QuietLifeStride, "kira_white_quiet_life", TalentTier.White, 1, Array.Empty<int>(), 0.4150f, 0.5060f),
            new TalentNodeDef(KiraTalents.PocketChange, "kira_white_pocket_change", TalentTier.White, 1, Array.Empty<int>(), 0.4360f, 0.7060f),
            new TalentNodeDef(KiraTalents.Demolitionist, "kira_white_demolition", TalentTier.White, 1, Array.Empty<int>(), 0.4020f, 0.8780f),
            // Right bust Whites (4..7): exact symmetric mirror
            new TalentNodeDef(KiraTalents.BlastJumpShield, "kira_white_blast_jump", TalentTier.White, 1, Array.Empty<int>(), 0.5440f, 0.1480f),
            new TalentNodeDef(KiraTalents.CompressedAir, "kira_white_compressed_air", TalentTier.White, 1, Array.Empty<int>(), 0.5850f, 0.5060f),
            new TalentNodeDef(KiraTalents.HeavyArmor, "kira_white_heavy_armor", TalentTier.White, 1, Array.Empty<int>(), 0.5640f, 0.7060f),
            new TalentNodeDef(KiraTalents.RelentlessRush, "kira_white_relentless_rush", TalentTier.White, 1, Array.Empty<int>(), 0.5980f, 0.8780f),

            // Piercing feline eye sockets (8, 10) & golden cat-skull shoulders (9, 11) Yellows (all learnable)
            new TalentNodeDef(KiraTalents.SeveredHand, "kira_yellow_severed_hand", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4480f, 0.2700f, NoExclusiveGroup),
            new TalentNodeDef(KiraTalents.StrayCatVacuum, "kira_yellow_vacuum", TalentTier.Yellow, 1, Array.Empty<int>(), 0.3020f, 0.4680f, NoExclusiveGroup),
            new TalentNodeDef(KiraTalents.DetonatorShow, "kira_yellow_detonator_show", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5520f, 0.2700f, NoExclusiveGroup),
            new TalentNodeDef(KiraTalents.StrayCatMath, "kira_yellow_stray_cat_math", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6980f, 0.4680f, NoExclusiveGroup),

            // Both Stand detonator arms Reds (12..13, pick 1): left arm, right arm
            new TalentNodeDef(KiraTalents.NoWeaknesses, "kira_red_no_weaknesses", TalentTier.Red, 1, Array.Empty<int>(), 0.1580f, 0.6880f, RedGroup),
            new TalentNodeDef(KiraTalents.AlreadyTouched, "kira_red_already_touched", TalentTier.Red, 1, Array.Empty<int>(), 0.8420f, 0.6880f, RedGroup),
        };

        /// <summary>
        /// Okada Izo's sculpted Japanese Tsubaki Kamon (crimson camellia crest) emblem tree (14 nodes, zero G-combo
        /// modifiers, normalized 1.22:1 crest space): 8 symmetric White sculpted camellia petals (0..3 left, 4..7 right),
        /// 4 cardinal gold Tosa Hishi-mon crests (8..11, all learnable), and 2 mutually exclusive Red capstones forming
        /// the iaido-split crimson-obsidian moon core in the center (12 left Phantom Iaido, 13 right Steel Rhythm).
        /// </summary>
        public static readonly TalentNodeDef[] OkadaTree =
        {
            // Left camellia petals Whites (0..3, top to bottom)
            new TalentNodeDef(OkadaTalents.HitokiriBlood, "okada_white_hitokiri_blood", TalentTier.White, 1, Array.Empty<int>(), 0.4034f, 0.2154f),
            new TalentNodeDef(OkadaTalents.CompressedStride, "okada_white_compressed_stride", TalentTier.White, 1, Array.Empty<int>(), 0.2668f, 0.3821f),
            new TalentNodeDef(OkadaTalents.PhantomGlint, "okada_white_phantom_glint", TalentTier.White, 1, Array.Empty<int>(), 0.2668f, 0.6179f),
            new TalentNodeDef(OkadaTalents.ThroatNoose, "okada_white_throat_noose", TalentTier.White, 1, Array.Empty<int>(), 0.4034f, 0.7846f),
            // Right camellia petals Whites (4..7, top to bottom — exact X-mirror)
            new TalentNodeDef(OkadaTalents.ColdSheath, "okada_white_cold_sheath", TalentTier.White, 1, Array.Empty<int>(), 0.5966f, 0.2154f),
            new TalentNodeDef(OkadaTalents.DuelistNerves, "okada_white_duelist_nerves", TalentTier.White, 1, Array.Empty<int>(), 0.7332f, 0.3821f),
            new TalentNodeDef(OkadaTalents.BladeMirror, "okada_white_blade_mirror", TalentTier.White, 1, Array.Empty<int>(), 0.7332f, 0.6179f),
            new TalentNodeDef(OkadaTalents.SilenceBorder, "okada_white_silence_border", TalentTier.White, 1, Array.Empty<int>(), 0.5966f, 0.7846f),

            // Four cardinal gold Tosa Hishi-mon crests Yellows (8..11, all 4 learnable)
            new TalentNodeDef(OkadaTalents.GeniusEye, "okada_yellow_genius_eye", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5000f, 0.1480f, NoExclusiveGroup),
            new TalentNodeDef(OkadaTalents.CompressedStep, "okada_yellow_compressed_step", TalentTier.Yellow, 1, Array.Empty<int>(), 0.2115f, 0.5000f, NoExclusiveGroup),
            new TalentNodeDef(OkadaTalents.SheathPoise, "okada_yellow_sheath_poise", TalentTier.Yellow, 1, Array.Empty<int>(), 0.7885f, 0.5000f, NoExclusiveGroup),
            new TalentNodeDef(OkadaTalents.SkyOnThatDay, "okada_yellow_sky", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5000f, 0.8520f, NoExclusiveGroup),

            // Central iaido-split moon core halves Reds (12..13, pick 1)
            new TalentNodeDef(OkadaTalents.PhantomIaido, "okada_red_phantom_iaido", TalentTier.Red, 1, Array.Empty<int>(), 0.4328f, 0.4940f, RedGroup),
            new TalentNodeDef(OkadaTalents.SteelRhythm, "okada_red_steel_rhythm", TalentTier.Red, 1, Array.Empty<int>(), 0.5672f, 0.5060f, RedGroup),
        };

        /// <summary>
        /// Hassan of the Cursed Arm custom 14-node KFC bucket &amp; feast raster emblem tree:
        /// 8 KFC drumsticks (White 0..7), 4 unrestricted golden nuggets (Yellow 8..11),
        /// and 2 mutually exclusive Reds (12 Watermelon / 13 Coca-Cola cup).
        /// </summary>
        public static readonly TalentNodeDef[] HassanTree =
        {
            // 8 KFC drumsticks fanning out of the bucket (White 0..7)
            new TalentNodeDef(HassanTalents.DesertVeil, "hassan_white_desert_veil", TalentTier.White, 1, Array.Empty<int>(), 0.3354f, 0.2675f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.VirulentBlade, "hassan_white_virulent_blade", TalentTier.White, 1, Array.Empty<int>(), 0.4327f, 0.2085f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.SwiftWrist, "hassan_white_swift_wrist", TalentTier.White, 1, Array.Empty<int>(), 0.5413f, 0.2006f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.WindAcrobat, "hassan_white_wind_acrobat", TalentTier.White, 1, Array.Empty<int>(), 0.6576f, 0.2620f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.SandstormShroud, "hassan_white_sandstorm_shroud", TalentTier.White, 1, Array.Empty<int>(), 0.3240f, 0.4164f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.StitchedFlesh, "hassan_white_stitched_flesh", TalentTier.White, 1, Array.Empty<int>(), 0.4372f, 0.3808f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.DesertTempest, "hassan_white_desert_tempest", TalentTier.White, 1, Array.Empty<int>(), 0.5536f, 0.3781f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.ArteryPulse, "hassan_white_artery_pulse", TalentTier.White, 1, Array.Empty<int>(), 0.6580f, 0.4249f, NoExclusiveGroup),

            // 4 golden chicken nuggets in front of the bucket (Yellow 8..11, unrestricted)
            new TalentNodeDef(HassanTalents.WallShadow, "hassan_yellow_wall_shadow", TalentTier.Yellow, 1, Array.Empty<int>(), 0.2605f, 0.8706f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.AmbushWeb, "hassan_yellow_ambush_web", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4201f, 0.9058f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.PhantomCloak, "hassan_yellow_phantom_cloak", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5832f, 0.8974f, NoExclusiveGroup),
            new TalentNodeDef(HassanTalents.DjinnGale, "hassan_yellow_djinn_gale", TalentTier.Yellow, 1, Array.Empty<int>(), 0.7521f, 0.8547f, NoExclusiveGroup),

            // Flanking Red capstones: Watermelon (12) & Coca-Cola cup (13, pick 1)
            new TalentNodeDef(HassanTalents.ShitCoatedKnives, "hassan_red_shit_coated_knives", TalentTier.Red, 1, Array.Empty<int>(), 0.1531f, 0.6194f, RedGroup),
            new TalentNodeDef(HassanTalents.VesselOfShaytan, "hassan_red_vessel_of_shaytan", TalentTier.Red, 1, Array.Empty<int>(), 0.8219f, 0.6550f, RedGroup),
        };

        /// <summary>
        /// Tohno Shiki / Nanaya Shiki evolution-driven talent tree (6 nodes: 4 Yellow + 2 Red, zero White):
        /// left emblem is Tohno's Mystic Eye Killer glasses (<see cref="TohnoShikiTalents.DeathFissure"/>,
        /// <see cref="TohnoShikiTalents.MysticEyesMastery"/>, <see cref="TohnoShikiTalents.TrueTohnoForm"/>),
        /// right emblem is Nanaya's Nanatsu-Yoru knife (<see cref="TohnoShikiTalents.NanayaFollowUps"/>,
        /// <see cref="TohnoShikiTalents.NanayaSensa"/>, <see cref="TohnoShikiTalents.PureNanayaForm"/>).
        /// Nodes are never manually purchased; evolving into True Tohno or Pure Nanaya auto-unlocks its 2 Yellow + 1 Red.
        /// </summary>
        public static readonly TalentNodeDef[] TohnoShikiTree =
        {
            new TalentNodeDef(TohnoShikiTalents.DeathFissure, "tohno_death_fissure", TalentTier.Yellow, 0, Array.Empty<int>(), 0.190f, 0.520f, NoExclusiveGroup, autoUnlocked: true),
            new TalentNodeDef(TohnoShikiTalents.MysticEyesMastery, "tohno_mystic_eyes_mastery", TalentTier.Yellow, 0, Array.Empty<int>(), 0.360f, 0.520f, NoExclusiveGroup, autoUnlocked: true),
            new TalentNodeDef(TohnoShikiTalents.NanayaFollowUps, "nanaya_follow_ups", TalentTier.Yellow, 0, Array.Empty<int>(), 0.768f, 0.432f, NoExclusiveGroup, autoUnlocked: true),
            new TalentNodeDef(TohnoShikiTalents.NanayaSensa, "nanaya_sensa", TalentTier.Yellow, 0, Array.Empty<int>(), 0.838f, 0.290f, NoExclusiveGroup, autoUnlocked: true),
            new TalentNodeDef(TohnoShikiTalents.TrueTohnoForm, "tohno_true_tohno", TalentTier.Red, 0, Array.Empty<int>(), 0.275f, 0.455f, RedGroup, autoUnlocked: true),
            new TalentNodeDef(TohnoShikiTalents.PureNanayaForm, "nanaya_pure_nanaya", TalentTier.Red, 0, Array.Empty<int>(), 0.652f, 0.668f, RedGroup, autoUnlocked: true),
        };

        public static IReadOnlyList<TalentNodeDef> TreeForHero(string loadout) =>
            loadout == Loadouts.Vespa ? VespaTree
            : loadout == Loadouts.LiShuwen ? LiShuwenTree
            : loadout == Loadouts.Ikki ? IkkiTree
            : loadout == Loadouts.Zenitsu ? ZenitsuTree
            : loadout == Loadouts.LeiHeng ? LeiHengTree
            : loadout == Loadouts.MetalBat ? MetalBatTree
            : loadout == Loadouts.Billy ? BillyTree
            : loadout == Loadouts.Ricardo ? RicardoTree
            : loadout == Loadouts.Hei ? HeiTree
            : loadout == Loadouts.Bruno ? BrunoTree
            : loadout == Loadouts.Rohan ? RohanTree
            : loadout == Loadouts.Valencina ? ValencinaTree
            : loadout == Loadouts.TohnoShiki ? TohnoShikiTree
            : loadout == Loadouts.Kira ? KiraTree
            : loadout == Loadouts.Okada ? OkadaTree
            : loadout == Loadouts.Hassan ? HassanTree
            : DefaultTree;

        public static bool TryGetNode(string loadout, int index, out TalentNodeDef node)
        {
            var tree = TreeForHero(loadout);
            if ((uint)index < (uint)tree.Count)
            {
                node = tree[index];
                return true;
            }
            node = default;
            return false;
        }

        public static bool ArePrerequisitesMet(string loadout, ushort unlockedMask, int nodeIndex)
        {
            if (!TryGetNode(loadout, nodeIndex, out var node)) return false;
            if (node.Parents.Length == 0) return true;
            for (int i = 0; i < node.Parents.Length; i++)
            {
                int p = node.Parents[i];
                if ((uint)p < TotalCount && (unlockedMask & (1 << p)) != 0) return true;
            }
            return false;
        }

        public static bool TryGetExcludedBy(string loadout, ushort unlockedMask, int nodeIndex, out int chosenIndex)
        {
            chosenIndex = -1;
            if (!TryGetNode(loadout, nodeIndex, out var node)) return false;
            if (loadout == Loadouts.TohnoShiki)
                return TohnoShikiTalents.TryGetExcludedBy(unlockedMask, nodeIndex, out chosenIndex);
            if (node.ExclusiveGroup == NoExclusiveGroup || (unlockedMask & (1 << nodeIndex)) != 0) return false;
            var tree = TreeForHero(loadout);
            for (int i = 0; i < tree.Count; i++)
            {
                if (i == nodeIndex) continue;
                if (tree[i].ExclusiveGroup == node.ExclusiveGroup && (unlockedMask & (1 << i)) != 0)
                {
                    chosenIndex = i;
                    return true;
                }
            }
            return false;
        }

        public static bool IsExcluded(string loadout, ushort unlockedMask, int nodeIndex) =>
            TryGetExcludedBy(loadout, unlockedMask, nodeIndex, out _);

        public static bool IsDisabled(string loadout, int nodeIndex) =>
            TryGetNode(loadout, nodeIndex, out var node) && node.Disabled;

        public static int ResolveTreeVariant(Unit hero) =>
            hero != null && hero.Loadout == Loadouts.TohnoShiki
                ? TohnoShikiTalents.ResolveTreeVariant(hero)
                : 0;

        public static bool IsNodeVisibleInVariant(string loadout, int variant, int nodeIndex) =>
            loadout == Loadouts.TohnoShiki
                ? TohnoShikiTalents.IsNodeVisibleInVariant(variant, nodeIndex)
                : TryGetNode(loadout, nodeIndex, out _);

        public static int CountTierNodes(string loadout, TalentTier tier, int variant = 0)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
                if (tree[i].Tier == tier && IsNodeVisibleInVariant(loadout, variant, tree[i].Index))
                    count++;
            return count;
        }

        public static int CountVisibleNodes(string loadout, int variant = 0)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
                if (IsNodeVisibleInVariant(loadout, variant, tree[i].Index))
                    count++;
            return count;
        }

        public static bool UsesManualCurrency(string loadout)
        {
            var tree = TreeForHero(loadout);
            for (int i = 0; i < tree.Count; i++)
                if (!tree[i].AutoUnlocked) return true;
            return false;
        }

        public static bool HasManualNodesInTier(string loadout, TalentTier tier)
        {
            var tree = TreeForHero(loadout);
            for (int i = 0; i < tree.Count; i++)
                if (tree[i].Tier == tier && !tree[i].AutoUnlocked) return true;
            return false;
        }

        public static int SpendableTalentCurrency(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return 0;
            int sum = 0;
            if (HasManualNodesInTier(hero.Loadout, TalentTier.White)) sum += hero.WhiteTalentCurrency;
            if (HasManualNodesInTier(hero.Loadout, TalentTier.Yellow)) sum += hero.YellowTalentCurrency;
            if (HasManualNodesInTier(hero.Loadout, TalentTier.Red)) sum += hero.RedTalentCurrency;
            return sum;
        }

        public static string AutoUnlockReason(string loadout, int nodeIndex) =>
            loadout == Loadouts.TohnoShiki
                ? TohnoShikiTalents.AutoUnlockRequirement(nodeIndex)
                : "Открывается автоматически";

        public static bool TryGetUnavailableReason(Simulation sim, Unit hero, int nodeIndex, out string reason)
        {
            reason = null;
            if (hero == null || !TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            if (node.Disabled)
            {
                reason = "Выбор отключён";
                return true;
            }
            if (hero.Loadout == Loadouts.Ricardo && nodeIndex == RicardoTalents.TheFamily && !RicardoTalents.CanUnlockTheFamily(sim, hero))
            {
                reason = "Нельзя выбрать, если Рикардо единственный герой в команде";
                return true;
            }
            if (hero.Loadout == Loadouts.Rohan && nodeIndex == RohanTalents.BeneficialArt && !RohanTalents.CanUnlockBeneficialArt(sim, hero))
            {
                reason = "Нельзя выбрать, если Рохан единственный герой в команде";
                return true;
            }
            return false;
        }

        public static bool CanUnlock(Unit hero, int nodeIndex) => CanUnlock(null, hero, nodeIndex);

        public static bool CanUnlock(Simulation sim, Unit hero, int nodeIndex)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            if (node.AutoUnlocked) return false;
            if (TryGetUnavailableReason(sim, hero, nodeIndex, out _)) return false;
            return !hero.HasTalent(nodeIndex)
                && !IsExcluded(hero.Loadout, hero.TalentMask, nodeIndex)
                && ArePrerequisitesMet(hero.Loadout, hero.TalentMask, nodeIndex)
                && hero.GetTalentCurrency(node.Tier) >= node.Cost;
        }

        public static bool HasAnyUnlockable(Unit hero) => HasAnyUnlockable(null, hero);

        public static bool HasAnyUnlockable(Simulation sim, Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            var tree = TreeForHero(hero.Loadout);
            for (int i = 0; i < tree.Count; i++)
                if (CanUnlock(sim, hero, i)) return true;
            return false;
        }

        public static int CountUnlocked(ushort unlockedMask, TalentTier tier, string loadout = null, int variant = 0)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
            {
                int idx = tree[i].Index;
                if (tree[i].Tier == tier && IsNodeVisibleInVariant(loadout, variant, idx) && (unlockedMask & (1 << idx)) != 0)
                    count++;
            }
            return count;
        }

        public static int CountUnlockedTotal(ushort unlockedMask, string loadout = null, int variant = 0)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
            {
                int idx = tree[i].Index;
                if (IsNodeVisibleInVariant(loadout, variant, idx) && (unlockedMask & (1 << idx)) != 0)
                    count++;
            }
            return count;
        }
    }

    public sealed partial class Simulation
    {
        public bool AddTalentCurrency(Unit hero, TalentTier tier, int amount)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || amount <= 0) return false;
            if (tier != TalentTier.White && tier != TalentTier.Yellow && tier != TalentTier.Red) return false;
            int cur = hero.GetTalentCurrency(tier);
            int room = TalentCatalog.MaxCurrency - cur;
            if (room <= 0) return false;
            int next = cur + Math.Min(amount, room);
            hero.SetTalentCurrency(tier, next);
            return next != cur;
        }

        public bool UnlockTalent(Unit hero, int nodeIndex)
        {
            if (!IsAuthority || IsInVoidTrial(hero) || !TalentCatalog.CanUnlock(this, hero, nodeIndex)) return false;
            if (!TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            float oldMax = hero.MaxHealth;
            hero.SetTalentCurrency(node.Tier, hero.GetTalentCurrency(node.Tier) - node.Cost);
            hero.TalentMask |= (ushort)(1 << nodeIndex);
            SyncTalentMaxHealthDelta(hero, oldMax);
            VespaTalents.OnTalentsChanged(this, hero, nodeIndex);
            LiShuwenTalents.OnTalentsChanged(this, hero, nodeIndex);
            IkkiTalents.OnTalentsChanged(this, hero, nodeIndex);
            ZenitsuTalents.OnTalentsChanged(this, hero, nodeIndex);
            LeiHengTalents.OnTalentsChanged(this, hero, nodeIndex);
            MetalBatTalents.OnTalentsChanged(this, hero, nodeIndex);
            BillyTalents.OnTalentsChanged(this, hero, nodeIndex);
            RicardoTalents.OnTalentsChanged(this, hero, nodeIndex);
            HeiTalents.OnTalentsChanged(this, hero, nodeIndex);
            BrunoTalents.OnTalentsChanged(this, hero, nodeIndex);
            RohanTalents.OnTalentsChanged(this, hero, nodeIndex);
            ValencinaTalents.OnTalentsChanged(this, hero, nodeIndex);
            OkadaTalents.OnTalentsChanged(this, hero, nodeIndex);
            HassanTalents.OnTalentsChanged(this, hero);
            return true;
        }

        public bool ResetTalents(Unit hero, bool refundCurrency = true)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || hero.TalentMask == 0) return false;
            float oldMax = hero.MaxHealth;
            bool hadFreePathing = hero.HasFreePathing;
            if (refundCurrency)
            {
                var tree = TalentCatalog.TreeForHero(hero.Loadout);
                for (int i = 0; i < tree.Count; i++)
                {
                    if ((hero.TalentMask & (1 << i)) == 0) continue;
                    var node = tree[i];
                    int cur = hero.GetTalentCurrency(node.Tier);
                    int room = TalentCatalog.MaxCurrency - cur;
                    if (room > 0 && node.Cost > 0)
                        hero.SetTalentCurrency(node.Tier, cur + Math.Min(node.Cost, room));
                }
            }
            hero.TalentMask = 0;
            hero.ClearBufferedOrders();
            SyncTalentMaxHealthDelta(hero, oldMax);
            VespaTalents.OnTalentsChanged(this, hero, -1);
            LiShuwenTalents.OnTalentsChanged(this, hero, -1);
            IkkiTalents.OnTalentsChanged(this, hero, -1);
            ZenitsuTalents.OnTalentsChanged(this, hero, -1);
            LeiHengTalents.OnTalentsChanged(this, hero, -1);
            MetalBatTalents.OnTalentsChanged(this, hero, -1);
            BillyTalents.OnTalentsChanged(this, hero, -1);
            RicardoTalents.OnTalentsChanged(this, hero, -1);
            HeiTalents.OnTalentsChanged(this, hero, -1);
            BrunoTalents.OnTalentsChanged(this, hero, -1);
            RohanTalents.OnTalentsChanged(this, hero, -1);
            ValencinaTalents.OnTalentsChanged(this, hero, -1);
            OkadaTalents.OnTalentsChanged(this, hero, -1);
            HassanTalents.OnTalentsChanged(this, hero);
            if (hadFreePathing && !hero.HasFreePathing) SettleAfterFreePathing(hero);
            return true;
        }

        static void SyncTalentMaxHealthDelta(Unit hero, float oldMax)
        {
            if (hero == null || !hero.IsAlive) return;
            float newMax = hero.MaxHealth;
            if (newMax > oldMax + 1e-4f)
                hero.Health = Math.Min(newMax, hero.Health + (newMax - oldMax));
            else if (newMax < oldMax - 1e-4f)
                hero.Health = Math.Min(hero.Health, newMax);
        }

        void GrantLostRoundWhiteTalents(int losingTeam)
        {
            if (!IsAuthority || (losingTeam != 0 && losingTeam != 1)) return;
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero) || hero.Team != losingTeam) continue;
                if (!TalentCatalog.HasManualNodesInTier(hero.Loadout, TalentTier.White)) continue;
                if (hero.LostRoundWhiteTalentsGranted >= TalentCatalog.MaxLostRoundWhiteTalents) continue;
                hero.LostRoundWhiteTalentsGranted++;
                AddTalentCurrency(hero, TalentTier.White, 1);
            }
        }

        void GrantGrailYellowTalent(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || hero.GrailYellowTalentGranted) return;
            if (!TalentCatalog.HasManualNodesInTier(hero.Loadout, TalentTier.Yellow)) return;
            hero.GrailYellowTalentGranted = true;
            AddTalentCurrency(hero, TalentTier.Yellow, 1);
        }
    }
}
