using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float VespaLogoSpan = 0.85f;
        const float VespaLogoCenterY = 0.497f;

        // Extracted from Vespa Crabro's crest (normalized 0..1 square space, mirrored across x = 0.5).
        static readonly Vector2[][] VespaOuterWingLeft =
        {
            new[] { new Vector2(0.0742f, 0.1582f), new Vector2(0.1982f, 0.2119f), new Vector2(0.1934f, 0.2422f), new Vector2(0.1670f, 0.2422f), new Vector2(0.0830f, 0.1953f) },
            new[] { new Vector2(0.0869f, 0.2100f), new Vector2(0.1621f, 0.2510f), new Vector2(0.1650f, 0.2793f), new Vector2(0.1426f, 0.2949f), new Vector2(0.1035f, 0.2744f) },
            new[] { new Vector2(0.1758f, 0.2529f), new Vector2(0.1973f, 0.2539f), new Vector2(0.2383f, 0.2930f), new Vector2(0.2373f, 0.3018f), new Vector2(0.2178f, 0.3076f), new Vector2(0.1826f, 0.2803f), new Vector2(0.1758f, 0.2744f) },
            new[] { new Vector2(0.2129f, 0.2236f), new Vector2(0.2598f, 0.2764f), new Vector2(0.2402f, 0.2793f), new Vector2(0.2080f, 0.2490f) },
            new[] { new Vector2(0.1719f, 0.2871f), new Vector2(0.2139f, 0.3184f), new Vector2(0.2158f, 0.3330f), new Vector2(0.1543f, 0.3008f) },
            new[] { new Vector2(0.2676f, 0.2852f), new Vector2(0.2891f, 0.3027f), new Vector2(0.2578f, 0.3164f), new Vector2(0.2490f, 0.3057f), new Vector2(0.2490f, 0.2891f) },
            new[] { new Vector2(0.2373f, 0.3115f), new Vector2(0.2471f, 0.3223f), new Vector2(0.2275f, 0.3301f), new Vector2(0.2256f, 0.3164f) },
        };

        static readonly Vector2[][] VespaInnerWingLeft =
        {
            new[] { new Vector2(0.2646f, 0.0742f), new Vector2(0.3027f, 0.1650f), new Vector2(0.2920f, 0.1768f), new Vector2(0.2793f, 0.1758f), new Vector2(0.2549f, 0.1270f) },
            new[] { new Vector2(0.2520f, 0.1396f), new Vector2(0.2715f, 0.1777f), new Vector2(0.2656f, 0.2041f), new Vector2(0.2402f, 0.2041f) },
            new[] { new Vector2(0.2783f, 0.1855f), new Vector2(0.2900f, 0.1865f), new Vector2(0.3018f, 0.2227f), new Vector2(0.2988f, 0.2324f), new Vector2(0.2734f, 0.2070f) },
            new[] { new Vector2(0.2480f, 0.2129f), new Vector2(0.2676f, 0.2129f), new Vector2(0.2822f, 0.2275f), new Vector2(0.2803f, 0.2451f) },
            new[] { new Vector2(0.3057f, 0.1758f), new Vector2(0.3203f, 0.2090f), new Vector2(0.3086f, 0.2158f), new Vector2(0.2979f, 0.1846f) },
            new[] { new Vector2(0.3223f, 0.2178f), new Vector2(0.3262f, 0.2256f), new Vector2(0.3154f, 0.2559f), new Vector2(0.3066f, 0.2373f), new Vector2(0.3096f, 0.2246f) },
            new[] { new Vector2(0.2900f, 0.2354f), new Vector2(0.3115f, 0.2656f), new Vector2(0.3086f, 0.2744f), new Vector2(0.2881f, 0.2529f) },
        };

        // Enclosing hulls for seamless hover/click across wing facets and dark veins.
        static readonly Vector2[] VespaOuterWingHullLeft =
        {
            new Vector2(0.068f, 0.150f), new Vector2(0.205f, 0.208f), new Vector2(0.268f, 0.270f),
            new Vector2(0.296f, 0.303f), new Vector2(0.258f, 0.324f), new Vector2(0.220f, 0.338f),
            new Vector2(0.148f, 0.305f), new Vector2(0.098f, 0.278f), new Vector2(0.080f, 0.208f),
        };

        static readonly Vector2[] VespaInnerWingHullLeft =
        {
            new Vector2(0.264f, 0.066f), new Vector2(0.310f, 0.164f), new Vector2(0.332f, 0.224f),
            new Vector2(0.316f, 0.280f), new Vector2(0.282f, 0.256f), new Vector2(0.242f, 0.214f),
            new Vector2(0.234f, 0.204f), new Vector2(0.248f, 0.126f),
        };

        // Unified seamless left half (frame + stinger) for clean base aura and seamless idle fill.
        static readonly Vector2[] VespaBodyHalfLeft =
        {
            new Vector2(0.5005f, 0.2910f), new Vector2(0.4561f, 0.1689f), new Vector2(0.4424f, 0.1611f),
            new Vector2(0.3232f, 0.3037f), new Vector2(0.3105f, 0.3252f), new Vector2(0.3721f, 0.6025f),
            new Vector2(0.4668f, 0.6592f), new Vector2(0.4805f, 0.6768f), new Vector2(0.4824f, 0.7041f),
            new Vector2(0.4775f, 0.7197f), new Vector2(0.4639f, 0.7412f), new Vector2(0.4424f, 0.7568f),
            new Vector2(0.4922f, 0.9199f), new Vector2(0.4922f, 0.6309f), new Vector2(0.3838f, 0.5693f),
            new Vector2(0.3516f, 0.3369f), new Vector2(0.4385f, 0.2393f), new Vector2(0.4463f, 0.2393f),
            new Vector2(0.4541f, 0.2461f), new Vector2(0.4725f, 0.2988f),
        };

        // Left frame split into 3 seamless interactive segments: Horn (0), Elbow (1), Corner (3).
        static readonly Vector2[] VespaFrameHornLeft =
        {
            new Vector2(0.5005f, 0.2910f), new Vector2(0.4561f, 0.1689f), new Vector2(0.4424f, 0.1611f),
            new Vector2(0.3820f, 0.2340f), new Vector2(0.3950f, 0.2880f),
            new Vector2(0.4385f, 0.2393f), new Vector2(0.4463f, 0.2393f), new Vector2(0.4541f, 0.2461f), new Vector2(0.4725f, 0.2988f),
        };
        static readonly Vector2[] VespaFrameHornOuter = { new Vector2(0.5005f, 0.2910f), new Vector2(0.4561f, 0.1689f), new Vector2(0.4424f, 0.1611f), new Vector2(0.3820f, 0.2340f) };
        static readonly Vector2[] VespaFrameHornInner = { new Vector2(0.3950f, 0.2880f), new Vector2(0.4385f, 0.2393f), new Vector2(0.4463f, 0.2393f), new Vector2(0.4541f, 0.2461f), new Vector2(0.4725f, 0.2988f) };

        static readonly Vector2[] VespaFrameElbowLeft =
        {
            new Vector2(0.3820f, 0.2340f), new Vector2(0.3232f, 0.3037f), new Vector2(0.3105f, 0.3252f),
            new Vector2(0.3415f, 0.4640f), new Vector2(0.3680f, 0.4540f),
            new Vector2(0.3516f, 0.3369f), new Vector2(0.3950f, 0.2880f),
        };
        static readonly Vector2[] VespaFrameElbowOuter = { new Vector2(0.3820f, 0.2340f), new Vector2(0.3232f, 0.3037f), new Vector2(0.3105f, 0.3252f), new Vector2(0.3415f, 0.4640f) };
        static readonly Vector2[] VespaFrameElbowInner = { new Vector2(0.3680f, 0.4540f), new Vector2(0.3516f, 0.3369f), new Vector2(0.3950f, 0.2880f) };

        static readonly Vector2[] VespaFrameCornerLeft =
        {
            new Vector2(0.3415f, 0.4640f), new Vector2(0.3721f, 0.6025f), new Vector2(0.4668f, 0.6592f),
            new Vector2(0.4922f, 0.6600f), new Vector2(0.4922f, 0.6309f), new Vector2(0.3838f, 0.5693f),
            new Vector2(0.3680f, 0.4540f),
        };
        static readonly Vector2[] VespaFrameCornerOuter = { new Vector2(0.3415f, 0.4640f), new Vector2(0.3721f, 0.6025f), new Vector2(0.4668f, 0.6592f) };
        static readonly Vector2[] VespaFrameCornerInner = { new Vector2(0.4922f, 0.6309f), new Vector2(0.3838f, 0.5693f), new Vector2(0.3680f, 0.4540f) };

        static readonly Vector2[] VespaStingerLeft =
        {
            new Vector2(0.4922f, 0.6309f), new Vector2(0.4922f, 0.9199f), new Vector2(0.4424f, 0.7568f),
            new Vector2(0.4639f, 0.7412f), new Vector2(0.4775f, 0.7197f), new Vector2(0.4824f, 0.7041f),
            new Vector2(0.4805f, 0.6768f), new Vector2(0.4668f, 0.6592f),
        };
        static readonly Vector2[] VespaStingerRim =
        {
            new Vector2(0.4668f, 0.6592f), new Vector2(0.4805f, 0.6768f), new Vector2(0.4824f, 0.7041f),
            new Vector2(0.4775f, 0.7197f), new Vector2(0.4639f, 0.7412f), new Vector2(0.4424f, 0.7568f),
            new Vector2(0.4922f, 0.9199f), new Vector2(0.4922f, 0.6309f),
        };

        static readonly Vector2[] VespaHead =
        {
            new Vector2(0.5000f, 0.2860f), new Vector2(0.5273f, 0.2988f), new Vector2(0.5615f, 0.3252f),
            new Vector2(0.5879f, 0.3643f), new Vector2(0.5967f, 0.3936f), new Vector2(0.5957f, 0.4443f),
            new Vector2(0.5781f, 0.4961f), new Vector2(0.5322f, 0.5566f), new Vector2(0.5000f, 0.5908f),
            new Vector2(0.4678f, 0.5566f), new Vector2(0.4219f, 0.4961f), new Vector2(0.4043f, 0.4443f),
            new Vector2(0.4033f, 0.3936f), new Vector2(0.4121f, 0.3643f), new Vector2(0.4385f, 0.3252f),
            new Vector2(0.4727f, 0.2988f),
        };

        static readonly Vector2[] VespaEyeLeft =
        {
            new Vector2(0.4346f, 0.4014f), new Vector2(0.4766f, 0.4580f),
            new Vector2(0.4766f, 0.5176f), new Vector2(0.4346f, 0.4697f),
        };

        // Fully opaque emblem fills so background glow strokes never bleed through as internal seam stripes.
        static readonly Color VespaGoldBase = new Color(0.78f, 0.66f, 0.25f, 1.00f);
        static readonly Color VespaGoldAvail = new Color(0.88f, 0.77f, 0.33f, 1.00f);
        static readonly Color VespaGoldHover = new Color(0.98f, 0.91f, 0.52f, 1.00f);
        static readonly Color VespaGoldRadiant = new Color(1.00f, 0.91f, 0.44f, 1.00f);
        static readonly Color VespaWhiteUnlocked = new Color(0.95f, 0.96f, 0.90f, 1.00f);
        static readonly Color VespaGoldDim = new Color(0.24f, 0.20f, 0.12f, 1.00f);
        static readonly Color VespaStingerHover = new Color(0.96f, 0.40f, 0.32f, 1.00f);
        static readonly Color VespaStingerUnlocked = new Color(0.92f, 0.26f, 0.26f, 1.00f);
        static readonly Color VespaRejectTint = new Color(0.92f, 0.24f, 0.26f, 1.00f);
        static readonly Color VespaEyeDark = new Color(0.06f, 0.04f, 0.04f, 1.00f);
        static readonly Color VespaEyeHover = new Color(0.28f, 0.28f, 0.34f, 1.00f);
        static readonly Color VespaEyeUnlocked = new Color(0.96f, 0.97f, 0.92f, 1.00f);
        static readonly Color VespaGlowAmber = new Color(0.88f, 0.48f, 0.12f, 1.00f);
        static readonly Color VespaGlowWhite = new Color(0.92f, 0.95f, 1.00f, 1.00f);
        static readonly Color VespaGlowCrimson = new Color(0.92f, 0.24f, 0.22f, 1.00f);

        static EmblemSpace VespaSpace(float stageW, float stageH)
        {
            float scale = Mathf.Min(stageH * 0.94f, stageW * 0.86f) / VespaLogoSpan;
            return new EmblemSpace(stageW, stageH, scale, scale, VespaLogoCenterY, 500f);
        }

        static bool TryGetVespaTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                VespaTalents.HigherSpeedMovement => "Higher speed movement",
                VespaTalents.HarpoonOfReverberation => "Harpoon of reverberation",
                VespaTalents.MangMastery => "Mang mastery",
                VespaTalents.Relic => "Relic",
                VespaTalents.ProtectionOfHeart => "Protection of heart",
                VespaTalents.PerfectAttunement => "Perfect attunement",
                VespaTalents.ShinMastery => "Shin mastery",
                VespaTalents.Instinct => "Instinct",
                VespaTalents.Beesting => "Beesting",
                VespaTalents.Waspsting => "Waspsting",
                VespaTalents.MaximizeSpeed => "Maximize speed",
                VespaTalents.CautiousMovement => "Cautious movement",
                VespaTalents.GungnirMastery => "Gungnir mastery",
                VespaTalents.Hwando => "Apic Flashburst Blade Art - Hwando",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetVespaDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                VespaTalents.HigherSpeedMovement => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/vespa_w", "High Speed Movement")
                    .Summary("Увеличивает максимальный запас зарядов High Speed Movement (W).")
                    .Stat("Макс. зарядов W", $"{DescriptionBlocks.Val($"+{VespaTalents.HigherSpeedBonusCharges}")} {DescriptionBlocks.Muted("(3 → 4)")}")
                    .ToString(),
                VespaTalents.HarpoonOfReverberation => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/vespa_t", "Harpoon Impalement")
                    .AbilityIcon("R2", "Hud/vespa_t2", "Harpoon Return")
                    .Summary("Усиливает наложение Тремора перед вызовом Tremor Burst у Harpoon Impalement (R) и Harpoon Return (R2).")
                    .Stat("Тремор R / R2", $"{DescriptionBlocks.Accent($"+{VespaTalents.HarpoonReverbBonusTremor}")} {DescriptionBlocks.Muted("(1 → 3 стака перед взрывом)")}")
                    .Note("С талантом Gungnir mastery бонус действует на все поражённые цели возврата R2 (не действует на рывок D).")
                    .ToString(),
                VespaTalents.MangMastery => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/vespa_mang", "Манг (望)")
                    .Summary("Добавляет бонус к Ловкости за активные стаки Манг (望).")
                    .Stat("1 стак Манг", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(VespaTalents.MangMasteryFirstStackAgi, "0")}")} ловкости {DescriptionBlocks.Muted("(0 → +10)")}")
                    .Stat("2 стака Манг", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(VespaTalents.MangMasterySecondStackAgi, "0")}")} ловкости {DescriptionBlocks.Muted("(0 → +20)")}")
                    .ToString(),
                VespaTalents.Relic => DescriptionBlocks.Create()
                    .AbilityIcon("R2", "Hud/vespa_t2", "Harpoon Return")
                    .Summary("Harpoon Return (R2) наносит дополнительный магический урон за каждый взорванный стак Тремора.")
                    .Stat("Доп. урон R2", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted($"за стак (0 → +{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor, "0.##")} × ЛОВ · до +{DescriptionBlocks.Num(VespaTalents.RelicAgiPerTremor * 10f, "0.##")} × ЛОВ)")}")
                    .Note("С талантом Gungnir mastery также срабатывает на всех поражённых целях возврата R2 (не действует на рывок D).")
                    .ToString(),
                VespaTalents.ProtectionOfHeart => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/vespa_shin", "Shin (心)")
                    .Summary("Активация Shin (心) накладывает на Веспу барьер, поглощающий любой входящий урон.")
                    .Stat("Барьер Shin", $"{DescriptionBlocks.Guard($"{DescriptionBlocks.Num(VespaTalents.ProtectionOfHeartBarrierPercent, "0")}%")} макс. HP {DescriptionBlocks.Muted("(0% → 20%)")}")
                    .Note("Не пополняется повторно, пока полоса Shin не будет полностью израсходована и активирована заново.")
                    .ToString(),
                VespaTalents.PerfectAttunement => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/vespa_t", "Harpoon Impalement")
                    .Summary("Гарпун Harpoon Impalement (R), воткнутый во врага, даёт обзор на цель и раскрывает её сквозь невидимость.")
                    .Stat("Истинное зрение", $"{DescriptionBlocks.Guard("На время застревания")} {DescriptionBlocks.Muted("(нет → до 5\u00A0с)")}")
                    .ToString(),
                VespaTalents.ShinMastery => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/vespa_shin", "Shin (心)")
                    .Summary("Усиливает защиту и ускорение во время действия Shin (心).")
                    .Stat("Снижение урона", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(VespaTalents.ShinMasteryBonusDrPercent, "0")}%")} {DescriptionBlocks.Muted("(10% → 20%)")}")
                    .Stat("Скорость", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(VespaTalents.ShinMasteryBonusMoveSpeed, "0")}")} {DescriptionBlocks.Muted("(+50 → +80)")}")
                    .ToString(),
                VespaTalents.Instinct => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/vespa_t", "Harpoon Impalement")
                    .Summary("Укрывает Веспу круговым щитом на время подготовки Harpoon Impalement (R).")
                    .Stat("Щит при R", $"сектор {DescriptionBlocks.Val("360°")} · {DescriptionBlocks.Guard($"LVL {VespaTalents.InstinctR1ShieldLevel}")} {DescriptionBlocks.Muted("(нет → LVL 1 на 0.3\u00A0с)")}")
                    .Note("Получает +1 LVL при активном Shin (心) с талантом Hwando.")
                    .ToString(),
                VespaTalents.Beesting => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/vespa_tremor_hemorrhage", "Tremor - Hemorrhage")
                    .Summary("Превращает Тремор в Tremor - Hemorrhage, накладывая Кровотечение, наказывающее врага за применение способностей.")
                    .TalentPoints("yellow", "TREMOR - HEMORRHAGE", "Hud/vespa_bleed",
                        $"Вместе с Тремором накладывает Кровотечение на {DescriptionBlocks.Val(DescriptionBlocks.Sec(VespaD.DefaultBleedDuration, "0.#"))} {DescriptionBlocks.Muted($"(до {VespaD.DefaultBleedMaxStacks} стаков, снимается развеиванием)")}.",
                        $"Каждое применение способности целью наносит {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(VespaD.DefaultBleedAgiMultiplier, "0.###")} × ЛОВ")} {DescriptionBlocks.Muted("маг. урона за стак")} и снимает {DescriptionBlocks.Val(VespaD.DefaultBleedStackDecay.ToString())} стака.",
                        $"Tremor Burst дополнительно накладывает Кровотечение в размере {DescriptionBlocks.Val($"{DescriptionBlocks.Num(VespaD.DefaultBleedTremorBurstRatio * 100f, "0")}%")} от взорванных стаков Тремора.",
                        "Совместим с Waspsting в единый эффект Amplitude Entanglement.")
                    .ToString(),
                VespaTalents.Waspsting => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/vespa_tremor_reverb", "Tremor - Reverb")
                    .Summary("Превращает Тремор в Tremor - Reverb, усиливая получаемый целью урон и ослабляя её атрибуты при взрыве.")
                    .TalentPoints("yellow", "TREMOR - REVERB", "Hud/vespa_tremor_reverb",
                        $"Каждый стак Тремора увеличивает получаемый целью урон на {DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(VespaTalents.WaspstingDamageAmpPerStack, "0.#")}%")} {DescriptionBlocks.Muted("(до +20% при 10 стаках)")}.",
                        $"Tremor Burst снижает все атрибуты цели {DescriptionBlocks.Muted("(Силу, Ловкость, Интеллект)")} на {DescriptionBlocks.Ctrl($"−{DescriptionBlocks.Num(VespaTalents.WaspstingStatReductionPerStack, "0.#")}")} за каждый взорванный стак на {DescriptionBlocks.Val(DescriptionBlocks.Sec(VespaTalents.WaspstingStatDebuffDuration, "0.#"))}.",
                        "Повторные взрывы не складывают копии, а обновляют длительность и сохраняют наибольшее ослабление; совместим с Beesting в Amplitude Entanglement.")
                    .ToString(),
                VespaTalents.MaximizeSpeed => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/vespa_f_maximize", "Lightning Fast")
                    .Summary("Снимает ограничения препятствий на время Lightning Fast (F) и позволяет ускорять его перезарядку в бою.")
                    .TalentPoints("yellow", "MAXIMIZE SPEED (F)", "Hud/vespa_f_maximize",
                        "Во время ускорения Lightning Fast (F) Веспа свободно пробегает сквозь стены, здания и возвышенности.",
                        $"Успешное попадание способностью с уроном сокращает перезарядку F на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(VespaTalents.MaximizeSpeedCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(1 раз за применение, без учёта периодических статусов вроде Кровотечения)")}.")
                    .ToString(),
                VespaTalents.CautiousMovement => DescriptionBlocks.Create()
                    .AbilityIcon("T", "Hud/vespa_guard", "Cautious Movement")
                    .Summary("Открывает защитную стойку Cautious Movement (T) с отражением снарядов, зарядкой Shin (心) и отскоком назад.")
                    .TalentPoints("yellow", "T · CAUTIOUS MOVEMENT", "Hud/vespa_guard",
                        $"Подготовка {DescriptionBlocks.Val("0\u00A0с")} · КД {DescriptionBlocks.Val("24\u00A0с")} · стойка до {DescriptionBlocks.Val("3\u00A0с")} с фронтальным сектором {DescriptionBlocks.Val("180°")} и щитом {DescriptionBlocks.Guard("LVL 1")} {DescriptionBlocks.Muted("(+1 LVL при активном Shin с талантом Hwando)")}.",
                        "Блокирует атаки и отражает вражеские снаряды обратно; заблокированный урон пополняет полосу Shin (心), не расходуя активный Shin.",
                        $"Повторное нажатие {DescriptionBlocks.Val("T")} отменяет стойку и мгновенно отскакивает назад на {DescriptionBlocks.Val("600")} сквозь препятствия {DescriptionBlocks.Muted("(не срабатывает при пробитии, оглушении или истечении времени)")}.")
                    .ToString(),
                VespaTalents.GungnirMastery => DescriptionBlocks.Create()
                    .Summary("Перестраивает стиль Веспы вокруг гарпуна: пробивающий бросок по прямой, рывок прямо к копью на D и оставление гарпуна после Q и E2.")
                    .TalentPoints("red", "R · HARPOON IMPALEMENT", "Hud/vespa_t",
                        $"Бросок по прямой пробивает всех на линии {DescriptionBlocks.Muted("(дальность 1500 · ширина 180)")} и втыкается в землю на {DescriptionBlocks.Val("5\u00A0с")}.",
                        $"Базовая перезарядка снижена до {DescriptionBlocks.Guard(DescriptionBlocks.Sec(VespaTalents.GungnirBaseCooldown, "0.#"))} {DescriptionBlocks.Muted("(вместо 26\u00A0с)")}: {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(VespaTalents.GungnirHitCooldownReduction, "0.#")}")} за каждую поражённую цель броском, возвратом R2 и рывком D {DescriptionBlocks.Muted($"(мин. {DescriptionBlocks.Sec(VespaTalents.GungnirMinCooldown, "0.#")})")}.")
                    .TalentPoints("red", "R2 · HARPOON RETURN / D · GUNGNIR RUSH", "Hud/vespa_t2",
                        $"Возврат {DescriptionBlocks.Val("R2")} {DescriptionBlocks.Muted("(радиус 2000 · ширина 200)")} пробивает всех врагов с Tremor Burst и всеми бонусами талантов на R.",
                        $"На {DescriptionBlocks.Val("D")} открывается {DescriptionBlocks.Accent("Gungnir Rush")} {DescriptionBlocks.Muted("(LVL 1 · радиус 2000 · ширина 240)")}: мгновенный рывок сквозь препятствия к воткнутому в землю или в цель гарпуну (не к летящему) — {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(VespaTalents.GungnirDashDamageMultiplier, "0.##")} × ЛОВ")} и {DescriptionBlocks.Accent($"+{VespaTalents.GungnirDashTremorStacks}")} Тремора всем на пути, без Tremor Burst и бонусов талантов на R.")
                    .TalentPoints("red", "Q · CHAINCLEAVE", "Hud/vespa_q",
                        "Убирает повторное применение Q2 (Double Chaincleave).",
                        "Оставляет гарпун в первой поражённой цели (открывает рывок D и возврат R2).")
                    .TalentPoints("red", "E2 · YELLOW APIC STINGER", "Hud/vespa_e2",
                        "Оставляет гарпун в первой поражённой цели — к цели можно совершить рывок через D или вырвать гарпун через R2.")
                    .ToString(),
                VespaTalents.Hwando => DescriptionBlocks.Create()
                    .Summary("Раскрывает фехтовальный стиль Хвандо: усиленный Shin, круговой отпор на D, серия ударов на W и тяжёлый разрез с волной на E.")
                    .TalentPoints("red", "SHIN (心)", "Hud/vespa_shin",
                        $"Даёт {DescriptionBlocks.Guard("+1 LVL")} к щитам Веспы {DescriptionBlocks.Muted("(W, E2, T, R, D)")}.",
                        $"Снимает обычное оглушение при активации и лечит Веспу на {DescriptionBlocks.Guard($"{DescriptionBlocks.Num(VespaTalents.HwandoShinLifestealPercent, "0")}%")} от нанесённого урона.")
                    .TalentPoints("red", "D · WHIRLING DEFLECT", "Hud/vespa_d",
                        $"Открывает активное применение на {DescriptionBlocks.Val("D")} {DescriptionBlocks.Muted("(подготовка 0.15\u00A0с · КД 25\u00A0с · длительность 0.28\u00A0с)")}: круговой щит 360° {DescriptionBlocks.Guard("LVL 2")} {DescriptionBlocks.Muted("(LVL 3 под Shin)")}.",
                        $"Отражает все вражеские снаряды в радиусе {DescriptionBlocks.Val("380")}, отбрасывает врагов на {DescriptionBlocks.Val("420")} и оглушает их на {DescriptionBlocks.Ctrl("0.5\u00A0с")}.")
                    .TalentPoints("red", "W · HIGH SPEED MOVEMENT", "Hud/vespa_w",
                        $"Тратит все текущие заряды за один рывок, затем наносит ближайшему врагу {DescriptionBlocks.Muted("(радиус 450)")} по одному удару мечом за заряд {DescriptionBlocks.Muted($"(интервал {DescriptionBlocks.Sec(VespaTalents.HwandoWSlashInterval)})")}.",
                        $"Каждый удар оглушает на {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(VespaTalents.HwandoWSlashStun))}; Веспа преследует цель на дистанции до {DescriptionBlocks.Val(DescriptionBlocks.Num(VespaTalents.HwandoWFollowMaxDistance, "0"))}.")
                    .TalentPoints("red", "E · FLASHBURST BLADE", "Hud/vespa_e",
                        $"Больше не сбрасывает перезарядку от Q, W и R; подготовка {DescriptionBlocks.Val(DescriptionBlocks.Sec(VespaTalents.HwandoECastTime))} · КД {DescriptionBlocks.Val(DescriptionBlocks.Sec(VespaTalents.HwandoECooldown, "0.#"))} · {DescriptionBlocks.Val($"LVL {VespaTalents.HwandoECombatLevel}")}.",
                        $"Удар мечом {DescriptionBlocks.Muted("(дуга 220° · радиус 360)")}: {DescriptionBlocks.Accent("1.2 × ЛОВ")}, {DescriptionBlocks.Accent("+1")} Тремора, оглушение {DescriptionBlocks.Ctrl(DescriptionBlocks.Sec(VespaTalents.HwandoEMeleeStun))} и отбрасывание на {DescriptionBlocks.Val(DescriptionBlocks.Num(VespaTalents.HwandoEMeleeKnockback, "0"))}.",
                        $"Отдельно выпускает сквозную волну разреза {DescriptionBlocks.Muted($"(дальность {DescriptionBlocks.Num(VespaTalents.HwandoEWaveRange, "0")} · ширина {DescriptionBlocks.Num(VespaTalents.HwandoEWaveRadius * 2f, "0")})")}: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(VespaTalents.HwandoEDamageMultiplier, "0.##")} × ЛОВ")} и {DescriptionBlocks.Accent($"+{VespaTalents.HwandoETremorStacks}")} Тремора {DescriptionBlocks.Muted("(вблизи попадают оба удара)")}.",
                        "Сразу даёт 3/3 стаков The Yellow Harpoon на 3\u00A0с, открывая E2.")
                    .TalentPoints("red", "E2 · YELLOW APIC STINGER", "Hud/vespa_e2",
                        "Игнорирует обычные оглушения во время подготовки и рывка (если оглушение длиннее — его остаток подействует после рывка; нельзя применить уже в оглушении).")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }

        static int HitTestVespaEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = VespaSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.04f || p.x > 0.96f || p.y < 0.04f || p.y > 0.96f) return -1;

            // 1. Eyes (checked first with slight expansion so they feel effortless inside the head).
            if (PointInPolygonOrNear(p, VespaEyeLeft, false, 0.011f)) return 2;
            if (PointInPolygonOrNear(p, VespaEyeLeft, true, 0.011f)) return 6;

            // 2. Four faceted wings (enclosing hulls include dark veins so hovering never drops out).
            if (PointInPolygonOrNear(p, VespaOuterWingHullLeft, false, 0.008f)) return 8;
            if (PointInPolygonOrNear(p, VespaInnerWingHullLeft, false, 0.008f)) return 9;
            if (PointInPolygonOrNear(p, VespaInnerWingHullLeft, true, 0.008f)) return 10;
            if (PointInPolygonOrNear(p, VespaOuterWingHullLeft, true, 0.008f)) return 11;

            // 3. Split stinger blades (split cleanly down x = 0.500).
            if (p.x < 0.500f && PointInPolygonOrNear(p, VespaStingerLeft, false, 0.010f)) return 12;
            if (p.x >= 0.500f && PointInPolygonOrNear(p, VespaStingerLeft, true, 0.010f)) return 13;

            // 4. Six hexagonal frame segments (left side x < 0.5, right side x >= 0.5).
            bool right = p.x >= 0.500f;
            if (PointInPolygonOrNear(p, VespaFrameHornLeft, right, 0.009f)) return right ? 4 : 0;
            if (PointInPolygonOrNear(p, VespaFrameElbowLeft, right, 0.009f)) return right ? 5 : 1;
            if (PointInPolygonOrNear(p, VespaFrameCornerLeft, right, 0.009f)) return right ? 7 : 3;

            // 5. Fallback: marker pin radius so clicking any visible marker always registers.
            return HitTestNearestAnchor(p, TalentCatalog.VespaTree, 0.024f);
        }

        static void DrawVespaEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = VespaSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            // Evaluate all 14 emblem objects.
            var sHornL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 0, hoveredNodeIndex, rejectedNodeIndex);
            var sElbowL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 1, hoveredNodeIndex, rejectedNodeIndex);
            var sEyeL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 2, hoveredNodeIndex, rejectedNodeIndex);
            var sCornerL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 3, hoveredNodeIndex, rejectedNodeIndex);
            var sHornR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 4, hoveredNodeIndex, rejectedNodeIndex);
            var sElbowR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 5, hoveredNodeIndex, rejectedNodeIndex);
            var sEyeR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 6, hoveredNodeIndex, rejectedNodeIndex);
            var sCornerR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 7, hoveredNodeIndex, rejectedNodeIndex);
            var sWingOuterL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 8, hoveredNodeIndex, rejectedNodeIndex);
            var sWingInnerL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 9, hoveredNodeIndex, rejectedNodeIndex);
            var sWingInnerR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 10, hoveredNodeIndex, rejectedNodeIndex);
            var sWingOuterR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 11, hoveredNodeIndex, rejectedNodeIndex);
            var sStingerL = new EmblemPartState(Loadouts.Vespa, mask, availMask, 12, hoveredNodeIndex, rejectedNodeIndex);
            var sStingerR = new EmblemPartState(Loadouts.Vespa, mask, availMask, 13, hoveredNodeIndex, rejectedNodeIndex);

            bool headLit = sEyeL.Unlocked || sEyeR.Unlocked;

            // 1. Warm amber aura behind the unified crest (no internal cut strokes).
            DrawVespaWingGlow(p, space, VespaOuterWingLeft, false, sWingOuterL);
            DrawVespaWingGlow(p, space, VespaInnerWingLeft, false, sWingInnerL);
            DrawVespaWingGlow(p, space, VespaInnerWingLeft, true, sWingInnerR);
            DrawVespaWingGlow(p, space, VespaOuterWingLeft, true, sWingOuterR);
            DrawEmblemPolygonGlow(p, space, VespaBodyHalfLeft, false, 0.95f, VespaGlowAmber);
            DrawEmblemPolygonGlow(p, space, VespaBodyHalfLeft, true, 0.95f, VespaGlowAmber);
            DrawEmblemPolygonGlow(p, space, VespaHead, false, headLit ? 1.15f : 0.90f, VespaGlowAmber);
            DrawVespaFrameSegGlow(p, space, VespaFrameHornOuter, VespaFrameHornInner, false, sHornL);
            DrawVespaFrameSegGlow(p, space, VespaFrameElbowOuter, VespaFrameElbowInner, false, sElbowL);
            DrawVespaFrameSegGlow(p, space, VespaFrameCornerOuter, VespaFrameCornerInner, false, sCornerL);
            DrawVespaFrameSegGlow(p, space, VespaFrameHornOuter, VespaFrameHornInner, true, sHornR);
            DrawVespaFrameSegGlow(p, space, VespaFrameElbowOuter, VespaFrameElbowInner, true, sElbowR);
            DrawVespaFrameSegGlow(p, space, VespaFrameCornerOuter, VespaFrameCornerInner, true, sCornerR);
            DrawVespaStingerGlow(p, space, false, sStingerL);
            DrawVespaStingerGlow(p, space, true, sStingerR);

            // 2. Opaque base crest (seamless frame + stinger + head) -> active segment overlays -> wings -> eyes.
            DrawVespaWingFacets(p, space, VespaOuterWingLeft, false, sWingOuterL);
            DrawVespaWingFacets(p, space, VespaInnerWingLeft, false, sWingInnerL);
            DrawVespaWingFacets(p, space, VespaInnerWingLeft, true, sWingInnerR);
            DrawVespaWingFacets(p, space, VespaOuterWingLeft, true, sWingOuterR);

            FillEmblemPolygon(p, space, VespaBodyHalfLeft, false, VespaGoldBase);
            FillEmblemPolygon(p, space, VespaBodyHalfLeft, true, VespaGoldBase);

            DrawVespaFrameSegOverlay(p, space, VespaFrameHornLeft, VespaFrameHornOuter, VespaFrameHornInner, false, sHornL);
            DrawVespaFrameSegOverlay(p, space, VespaFrameElbowLeft, VespaFrameElbowOuter, VespaFrameElbowInner, false, sElbowL);
            DrawVespaFrameSegOverlay(p, space, VespaFrameCornerLeft, VespaFrameCornerOuter, VespaFrameCornerInner, false, sCornerL);
            DrawVespaFrameSegOverlay(p, space, VespaFrameHornLeft, VespaFrameHornOuter, VespaFrameHornInner, true, sHornR);
            DrawVespaFrameSegOverlay(p, space, VespaFrameElbowLeft, VespaFrameElbowOuter, VespaFrameElbowInner, true, sElbowR);
            DrawVespaFrameSegOverlay(p, space, VespaFrameCornerLeft, VespaFrameCornerOuter, VespaFrameCornerInner, true, sCornerR);

            DrawVespaStingerBladeOverlay(p, space, false, sStingerL);
            DrawVespaStingerBladeOverlay(p, space, true, sStingerR);

            FillEmblemPolygon(p, space, VespaHead, false, headLit ? VespaGoldAvail : VespaGoldBase);
            DrawVespaEye(p, space, false, sEyeL);
            DrawVespaEye(p, space, true, sEyeR);

            // 3. Post-factum constellation conduits (ignite along the emblem between unlocked talents).
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Vespa, VespaConduits, tree, mask, hoveredNodeIndex);
                DrawEmblemGemMarkers(p, space, Loadouts.Vespa, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex);
            }
        }

        static void DrawVespaWingGlow(Painter2D p, in EmblemSpace space, Vector2[][] polys, bool mirrorX, EmblemPartState s)
        {
            if (s.Excluded && !s.Hovered) return;
            var tint = s.Rejected ? VespaGlowCrimson : VespaGlowAmber;
            float boost = s.Rejected ? 1.85f
                : s.Hovered ? (s.Excluded ? 0.45f : 1.95f)
                : s.Unlocked ? 1.65f
                : 0.75f;
            for (int i = 0; i < polys.Length; i++)
                DrawEmblemPolygonGlow(p, space, polys[i], mirrorX, boost, tint);
        }

        static void DrawVespaWingFacets(Painter2D p, in EmblemSpace space, Vector2[][] polys, bool mirrorX, EmblemPartState s)
        {
            Color fill = s.Rejected ? VespaRejectTint
                : s.Excluded ? (s.Hovered ? new Color(0.42f, 0.34f, 0.24f, 0.56f) : VespaGoldDim)
                : s.Unlocked ? VespaGoldRadiant
                : s.Hovered ? VespaGoldHover
                : VespaGoldBase;
            for (int i = 0; i < polys.Length; i++)
                FillEmblemPolygon(p, space, polys[i], mirrorX, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1f, 0.45f, 0.42f, 0.95f)
                    : s.Excluded ? new Color(0.68f, 0.40f, 0.40f, 0.58f)
                    : s.Hovered ? new Color(1f, 0.98f, 0.80f, 0.95f)
                    : new Color(1f, 0.96f, 0.68f, 0.68f);
                float rw = (s.Hovered || s.Rejected ? 2.1f : 1.4f) * space.ScaleNorm;
                for (int i = 0; i < polys.Length; i++)
                    StrokeEmblemPolygon(p, space, polys[i], mirrorX, rim, rw);
            }
        }

        static void DrawVespaFrameSegGlow(
            Painter2D p, in EmblemSpace space, Vector2[] outerWall, Vector2[] innerWall, bool mirrorX, EmblemPartState s)
        {
            if (!s.Hovered && !s.Unlocked && !s.Rejected) return;
            var tint = s.Rejected ? VespaGlowCrimson : VespaGlowWhite;
            float boost = s.Rejected ? 1.55f : s.Hovered ? 1.45f : 1.05f;
            DrawEmblemPolylineGlow(p, space, outerWall, mirrorX, boost, tint);
            DrawEmblemPolylineGlow(p, space, innerWall, mirrorX, boost * 0.75f, tint);
        }

        static void DrawVespaFrameSegOverlay(
            Painter2D p, in EmblemSpace space, Vector2[] poly, Vector2[] outerWall, Vector2[] innerWall, bool mirrorX, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            Color fill = s.Rejected ? VespaRejectTint
                : s.Unlocked ? VespaWhiteUnlocked
                : VespaGoldHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.42f, 0.96f)
                : s.Hovered ? new Color(1f, 0.99f, 0.86f, 0.96f)
                : new Color(1f, 1f, 1f, 0.82f);
            float rw = (s.Hovered || s.Rejected ? 2.2f : 1.6f) * space.ScaleNorm;
            StrokeEmblemPath(p, space, outerWall, mirrorX, rim, rw);
            StrokeEmblemPath(p, space, innerWall, mirrorX, rim, rw);
        }

        static void DrawVespaStingerGlow(Painter2D p, in EmblemSpace space, bool mirrorX, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            if (s.Excluded && !s.Hovered) return;
            float boost = s.Rejected ? 1.75f
                : s.Hovered ? (s.Excluded ? 0.35f : 1.75f)
                : 1.55f;
            DrawEmblemPolylineGlow(p, space, VespaStingerRim, mirrorX, boost, VespaGlowCrimson);
        }

        static void DrawVespaStingerBladeOverlay(Painter2D p, in EmblemSpace space, bool mirrorX, EmblemPartState s)
        {
            if (!s.Rejected && !s.Excluded && !s.Unlocked && !s.Hovered) return;
            Color fill = s.Rejected ? VespaRejectTint
                : s.Excluded ? (s.Hovered ? new Color(0.32f, 0.25f, 0.20f, 1f) : VespaGoldDim)
                : s.Unlocked ? VespaStingerUnlocked
                : VespaStingerHover;
            FillEmblemPolygon(p, space, VespaStingerLeft, mirrorX, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                    : s.Excluded ? new Color(0.70f, 0.40f, 0.42f, 0.58f)
                    : s.Hovered ? new Color(1f, 0.86f, 0.78f, 0.96f)
                    : new Color(1f, 0.64f, 0.62f, 0.82f);
                float rw = (s.Hovered || s.Rejected ? 2.2f : 1.6f) * space.ScaleNorm;
                StrokeEmblemPath(p, space, VespaStingerRim, mirrorX, rim, rw);
            }
        }

        static void DrawVespaEye(Painter2D p, in EmblemSpace space, bool mirrorX, EmblemPartState s)
        {
            if (s.Unlocked || s.Hovered || s.Rejected)
            {
                var tint = s.Rejected ? VespaGlowCrimson : VespaGlowWhite;
                DrawEmblemPolygonGlow(p, space, VespaEyeLeft, mirrorX, s.Unlocked ? 1.65f : 1.40f, tint);
            }

            Color fill = s.Rejected ? VespaRejectTint
                : s.Unlocked ? VespaEyeUnlocked
                : s.Hovered ? VespaEyeHover : VespaEyeDark;
            FillEmblemPolygon(p, space, VespaEyeLeft, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.98f, 0.86f, 0.98f)
                : s.Unlocked ? new Color(1f, 1f, 1f, 0.92f)
                : new Color(0.84f, 0.72f, 0.34f, 0.36f);
            float rw = (s.Hovered || s.Rejected ? 2.4f : s.Unlocked ? 1.7f : 1.1f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, VespaEyeLeft, mirrorX, rim, rw);
        }

        // Post-factum constellation conduits traced strictly along the crest geometry:
        // dormant until both endpoints are learned, then lighting up together along Vespa's logo.
        static readonly Vector2[] PathHornToElbow = { new Vector2(0.440f, 0.193f), new Vector2(0.333f, 0.333f) };
        static readonly Vector2[] PathElbowToCorner = { new Vector2(0.333f, 0.333f), new Vector2(0.384f, 0.590f) };
        static readonly Vector2[] PathHornToEye = { new Vector2(0.440f, 0.193f), new Vector2(0.484f, 0.295f), new Vector2(0.455f, 0.462f) };
        static readonly Vector2[] PathEyeToCorner = { new Vector2(0.455f, 0.462f), new Vector2(0.422f, 0.515f), new Vector2(0.384f, 0.590f) };
        static readonly Vector2[] PathHornToInnerWing = { new Vector2(0.440f, 0.193f), new Vector2(0.360f, 0.190f), new Vector2(0.282f, 0.188f) };
        static readonly Vector2[] PathElbowToInnerWing = { new Vector2(0.333f, 0.333f), new Vector2(0.308f, 0.258f), new Vector2(0.282f, 0.188f) };
        static readonly Vector2[] PathElbowToOuterWing = { new Vector2(0.333f, 0.333f), new Vector2(0.268f, 0.300f), new Vector2(0.184f, 0.264f) };
        static readonly Vector2[] PathCornerToStinger = { new Vector2(0.384f, 0.590f), new Vector2(0.482f, 0.646f), new Vector2(0.482f, 0.720f), new Vector2(0.470f, 0.782f) };
        static readonly Vector2[] PathOuterWingToStinger = { new Vector2(0.184f, 0.264f), new Vector2(0.268f, 0.300f), new Vector2(0.333f, 0.333f), new Vector2(0.384f, 0.590f), new Vector2(0.482f, 0.646f), new Vector2(0.482f, 0.720f), new Vector2(0.470f, 0.782f) };
        static readonly Vector2[] PathInnerWingToStinger = { new Vector2(0.282f, 0.188f), new Vector2(0.333f, 0.333f), new Vector2(0.384f, 0.590f), new Vector2(0.482f, 0.646f), new Vector2(0.482f, 0.720f), new Vector2(0.470f, 0.782f) };
        static readonly Vector2[] PathHornBridge = { new Vector2(0.440f, 0.193f), new Vector2(0.500f, 0.291f), new Vector2(0.560f, 0.193f) };

        static readonly EmblemConduit[] VespaConduits =
        {
            // Left crest
            new EmblemConduit(0, 1, PathHornToElbow),
            new EmblemConduit(1, 3, PathElbowToCorner),
            new EmblemConduit(0, 2, PathHornToEye),
            new EmblemConduit(2, 3, PathEyeToCorner),
            new EmblemConduit(0, 9, PathHornToInnerWing),
            new EmblemConduit(1, 9, PathElbowToInnerWing),
            new EmblemConduit(1, 8, PathElbowToOuterWing),
            new EmblemConduit(3, 12, PathCornerToStinger),
            new EmblemConduit(8, 12, PathOuterWingToStinger),
            new EmblemConduit(9, 12, PathInnerWingToStinger),
            // Right crest (mirrored)
            new EmblemConduit(4, 5, PathHornToElbow, mirrorX: true),
            new EmblemConduit(5, 7, PathElbowToCorner, mirrorX: true),
            new EmblemConduit(4, 6, PathHornToEye, mirrorX: true),
            new EmblemConduit(6, 7, PathEyeToCorner, mirrorX: true),
            new EmblemConduit(4, 10, PathHornToInnerWing, mirrorX: true),
            new EmblemConduit(5, 10, PathElbowToInnerWing, mirrorX: true),
            new EmblemConduit(5, 11, PathElbowToOuterWing, mirrorX: true),
            new EmblemConduit(7, 13, PathCornerToStinger, mirrorX: true),
            new EmblemConduit(11, 13, PathOuterWingToStinger, mirrorX: true),
            new EmblemConduit(10, 13, PathInnerWingToStinger, mirrorX: true),
            // Top center V-bridge
            new EmblemConduit(0, 4, PathHornBridge),
        };
    }
}
