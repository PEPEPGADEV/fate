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

        static float VespaEmblemScale(float stageW, float stageH) =>
            Mathf.Min(stageH * 0.94f, stageW * 0.86f) / VespaLogoSpan;

        static Vector2 VespaMapPoint(float lx, float ly, float stageW, float stageH)
        {
            float scale = VespaEmblemScale(stageW, stageH);
            return new Vector2(
                stageW * 0.5f + (lx - 0.5f) * scale,
                stageH * 0.5f + (ly - VespaLogoCenterY) * scale);
        }

        static Vector2 VespaUnmapPoint(Vector2 localPos, float stageW, float stageH)
        {
            float scale = Mathf.Max(1f, VespaEmblemScale(stageW, stageH));
            return new Vector2(
                (localPos.x - stageW * 0.5f) / scale + 0.5f,
                (localPos.y - stageH * 0.5f) / scale + VespaLogoCenterY);
        }

        // Sleek small colored diamond markers (no text clutter) so Vespa's emblem remains unobstructed.
        static float VespaNodeSize(TalentTier tier, float stageW, float stageH)
        {
            float scaleNorm = Mathf.Clamp(VespaEmblemScale(stageW, stageH) / 500f, 0.80f, 1.16f);
            float baseSize = tier == TalentTier.Yellow ? 14f : tier == TalentTier.Red ? 13f : 12f;
            return Mathf.Round(baseSize * scaleNorm);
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
                VespaTalents.HigherSpeedMovement =>
                    "Увеличивает максимальное количество зарядов High Speed Movement (W) на 1 (с 3 до 4).",
                VespaTalents.HarpoonOfReverberation =>
                    "Harpoon Impalement (R) и Harpoon Return (R2) перед вызовом Tremor Burst дополнительно накладывают +2 стака Тремора.",
                VespaTalents.MangMastery =>
                    "Манг (望) даёт бонус к ловкости: +10 ловкости за первый Манг и +20 ловкости за второй Манг.",
                VespaTalents.Relic =>
                    "Harpoon Return (R2) наносит дополнительно 0.3 × ЛОВ маг. урона за каждый взорванный стак Тремора.",
                VespaTalents.ProtectionOfHeart =>
                    "Активация Shin (心) даёт барьер от всего урона в размере 20% макс. ХП. Не пополняется, пока Shin не будет полностью сброшен через полную трату полоски и получен заново.",
                VespaTalents.PerfectAttunement =>
                    "Гарпун (R), воткнутый во врага, даёт обзор на цель и раскрывает её сквозь невидимость.",
                VespaTalents.ShinMastery =>
                    "Усиливает Shin (心): дополнительно +10% к снижению входящего урона и +30 к скорости бега.",
                VespaTalents.Instinct =>
                    "Даёт Веспе круговой щит LVL 1 (как от предмета) на время каста Harpoon Impalement (R1). Получает бонус к уровню щитов от Shin.",
                VespaTalents.Beesting =>
                    "Превращает Тремор в Tremor - Hemorrhage: навыки вместе с Тремором накладывают Кровотечение на 9 с (до 10 стаков; каждый нажатый целью навык наносит 0.2 × ЛОВ × стаки маг. урона и снимает 2 стака). Tremor Burst дополнительно накладывает Кровотечение в размере половины взорванных стаков.",
                VespaTalents.Waspsting =>
                    "Превращает Тремор в Tremor - Reverb: увеличивает получаемый целью урон на 2% за стак, а при Tremor Burst снижает все атрибуты цели (Силу, Ловкость, Интеллект) на 2 за стак на 9 с (эффекты от разных взрывов складываются независимо).",
                VespaTalents.MaximizeSpeed =>
                    "Во время Lightning Fast (F) Веспа может свободно пробегать сквозь стены, здания и возвышенности. Успешное попадание способностью с уроном сокращает перезарядку F на 1 с (1 раз за применение навыка, не работает от статусов вроде Кровотечения).",
                VespaTalents.CautiousMovement =>
                    "Открывает способность Cautious Movement (T, каст 0 с, КД 20 с): встаёт в защитную стойку до 3 с с фронтальным (180°) щитом LVL 2 (усиливается через Shin), отражая снаряды и блокируя атаки. Заблокированный урон идёт в зарядку Shin (не расходуя активный Shin). Повторное нажатие T отменяет стойку и отпрыгивает назад на 600 (не срабатывает при пробитии или оглушении).",
                VespaTalents.GungnirMastery =>
                    "• R: по земле пробивает всех и втыкается в землю на 5 с; по юниту — летит прямо в цель и застревает в ней. КД снижен до 10 с (−1 с за каждую цель броском и возвратом, мин. 6 с).\n" +
                    "• R2 / D: возврат R2 пробивает всех с Tremor Burst; на D — быстрый рывок к копью (можно нажать даже пока копьё ещё летит!) с прорезанием всех и Tremor Burst. Оба получают бонусы талантов на R.\n" +
                    "• Q (Chaincleave): убирает рекаст Q2 и оставляет копьё в первой задетой цели.\n" +
                    "• E2 (Yellow Apic Stinger): оставляет копьё в первой задетой цели — к цели можно придешиться через D или вырвать копьё через R2.",
                VespaTalents.Hwando =>
                    "• Shin (心): даёт +1 LVL к щитам Веспы (W, E2, T, R1, D), снимает обычное оглушение при активации и лечит Веспу на 20% от нанесённого урона.\n" +
                    "• D (Whirling Deflect): открывает активное применение на D (каст 0.15 с, КД 25 с) — Веспа прокручивается на месте с круговой защитой LVL 3, отбивает все вражеские снаряды, расталкивает врагов вокруг себя и оглушает всех задетых на 0.5 с.\n" +
                    "• Смертельный урон: 1 раз за раунд оставляет 1 ХП и даёт неуязвимость на 0.3 с (можно свободно действовать).\n" +
                    "• W (High Speed Movement): тратит все текущие заряды за 1 рывок, после чего разрубает ближайшую цель мечом по разу за каждый заряд с микро-станом 0.18 с, преследуя цель до 500 дистанции.\n" +
                    "• E (Flashburst Blade): больше не сбрасывает КД от Q/W/R; вместо этого наносит мощный удар мечом (0.45 с каст, 10 с КД, LVL 2, стан 0.3 с и лёгкое отталкивание) и отдельно посылает широкую волну разреза на 6 × ЛОВ (+3 Тремора; вблизи попадают оба удара), сразу открывая рекаст E2.\n" +
                    "• E2 (Yellow Apic Stinger): игнорирует обычные оглушения во время каста и рывка (если стан длиннее — его остаток подействует после рывка; нельзя нажать уже в стане).",
                _ => null,
            };
            return desc != null;
        }

        static int HitTestVespaEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = VespaUnmapPoint(localPos, rect.width, rect.height);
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
            int best = -1;
            float bestD2 = 0.024f * 0.024f;
            var tree = TalentCatalog.VespaTree;
            for (int i = 0; i < tree.Length; i++)
            {
                float dx = p.x - tree[i].LayoutX;
                float dy = p.y - tree[i].LayoutY;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }

        static bool PointInPolygonOrNear(Vector2 p, Vector2[] poly, bool mirrorX, float margin)
        {
            if (PointInPolygon(p, poly, mirrorX)) return true;
            if (margin <= 0f) return false;
            float m2 = margin * margin;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = mirrorX ? new Vector2(1f - poly[j].x, poly[j].y) : poly[j];
                var b = mirrorX ? new Vector2(1f - poly[i].x, poly[i].y) : poly[i];
                if (DistSqToSegment(p, a, b) <= m2) return true;
            }
            return false;
        }

        static bool PointInPolygon(Vector2 p, Vector2[] poly, bool mirrorX)
        {
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = mirrorX ? 1f - poly[i].x : poly[i].x;
                float yi = poly[i].y;
                float xj = mirrorX ? 1f - poly[j].x : poly[j].x;
                float yj = poly[j].y;
                if (((yi > p.y) != (yj > p.y)) && (p.x < (xj - xi) * (p.y - yi) / ((yj - yi) + 1e-6f) + xi))
                    inside = !inside;
            }
            return inside;
        }

        static float DistSqToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float ab2 = ab.x * ab.x + ab.y * ab.y;
            float t = ab2 <= 1e-8f ? 0f : Mathf.Clamp01(((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / ab2);
            float dx = p.x - (a.x + ab.x * t);
            float dy = p.y - (a.y + ab.y * t);
            return dx * dx + dy * dy;
        }

        readonly struct PartState
        {
            public readonly bool Unlocked;
            public readonly bool Excluded;
            public readonly bool Available;
            public readonly bool Hovered;
            public readonly bool Rejected;

            public PartState(ushort mask, ushort availMask, int idx, int hoveredIdx, int rejectedIdx)
            {
                Unlocked = (mask & (1 << idx)) != 0;
                Excluded = !Unlocked && TalentCatalog.IsExcluded(Loadouts.Vespa, mask, idx);
                Available = !Unlocked && !Excluded && (availMask & (1 << idx)) != 0;
                Hovered = hoveredIdx == idx;
                Rejected = rejectedIdx == idx;
            }
        }

        static void DrawVespaEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            float w = rect.width, h = rect.height;
            float scale = VespaEmblemScale(w, h);
            float scaleNorm = Mathf.Clamp(scale / 500f, 0.70f, 1.25f);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            // Evaluate all 14 emblem objects.
            var sHornL = new PartState(mask, availMask, 0, hoveredNodeIndex, rejectedNodeIndex);
            var sElbowL = new PartState(mask, availMask, 1, hoveredNodeIndex, rejectedNodeIndex);
            var sEyeL = new PartState(mask, availMask, 2, hoveredNodeIndex, rejectedNodeIndex);
            var sCornerL = new PartState(mask, availMask, 3, hoveredNodeIndex, rejectedNodeIndex);
            var sHornR = new PartState(mask, availMask, 4, hoveredNodeIndex, rejectedNodeIndex);
            var sElbowR = new PartState(mask, availMask, 5, hoveredNodeIndex, rejectedNodeIndex);
            var sEyeR = new PartState(mask, availMask, 6, hoveredNodeIndex, rejectedNodeIndex);
            var sCornerR = new PartState(mask, availMask, 7, hoveredNodeIndex, rejectedNodeIndex);
            var sWingOuterL = new PartState(mask, availMask, 8, hoveredNodeIndex, rejectedNodeIndex);
            var sWingInnerL = new PartState(mask, availMask, 9, hoveredNodeIndex, rejectedNodeIndex);
            var sWingInnerR = new PartState(mask, availMask, 10, hoveredNodeIndex, rejectedNodeIndex);
            var sWingOuterR = new PartState(mask, availMask, 11, hoveredNodeIndex, rejectedNodeIndex);
            var sStingerL = new PartState(mask, availMask, 12, hoveredNodeIndex, rejectedNodeIndex);
            var sStingerR = new PartState(mask, availMask, 13, hoveredNodeIndex, rejectedNodeIndex);

            bool headLit = sEyeL.Unlocked || sEyeR.Unlocked;

            // 1. Warm amber aura behind the unified crest (no internal cut strokes).
            DrawWingGlow(p, VespaOuterWingLeft, false, w, h, scaleNorm, sWingOuterL);
            DrawWingGlow(p, VespaInnerWingLeft, false, w, h, scaleNorm, sWingInnerL);
            DrawWingGlow(p, VespaInnerWingLeft, true, w, h, scaleNorm, sWingInnerR);
            DrawWingGlow(p, VespaOuterWingLeft, true, w, h, scaleNorm, sWingOuterR);
            DrawPolygonGlow(p, VespaBodyHalfLeft, false, w, h, scaleNorm, 0.95f, VespaGlowAmber);
            DrawPolygonGlow(p, VespaBodyHalfLeft, true, w, h, scaleNorm, 0.95f, VespaGlowAmber);
            DrawPolygonGlow(p, VespaHead, false, w, h, scaleNorm, headLit ? 1.15f : 0.90f, VespaGlowAmber);
            DrawActiveFrameSegGlow(p, VespaFrameHornOuter, VespaFrameHornInner, false, w, h, scaleNorm, sHornL);
            DrawActiveFrameSegGlow(p, VespaFrameElbowOuter, VespaFrameElbowInner, false, w, h, scaleNorm, sElbowL);
            DrawActiveFrameSegGlow(p, VespaFrameCornerOuter, VespaFrameCornerInner, false, w, h, scaleNorm, sCornerL);
            DrawActiveFrameSegGlow(p, VespaFrameHornOuter, VespaFrameHornInner, true, w, h, scaleNorm, sHornR);
            DrawActiveFrameSegGlow(p, VespaFrameElbowOuter, VespaFrameElbowInner, true, w, h, scaleNorm, sElbowR);
            DrawActiveFrameSegGlow(p, VespaFrameCornerOuter, VespaFrameCornerInner, true, w, h, scaleNorm, sCornerR);
            DrawStingerGlow(p, false, w, h, scaleNorm, sStingerL);
            DrawStingerGlow(p, true, w, h, scaleNorm, sStingerR);

            // 2. Opaque base crest (seamless frame + stinger + head) -> active segment overlays -> wings -> eyes.
            DrawWingFacets(p, VespaOuterWingLeft, false, w, h, scaleNorm, sWingOuterL);
            DrawWingFacets(p, VespaInnerWingLeft, false, w, h, scaleNorm, sWingInnerL);
            DrawWingFacets(p, VespaInnerWingLeft, true, w, h, scaleNorm, sWingInnerR);
            DrawWingFacets(p, VespaOuterWingLeft, true, w, h, scaleNorm, sWingOuterR);

            FillPolygon(p, VespaBodyHalfLeft, false, w, h, VespaGoldBase);
            FillPolygon(p, VespaBodyHalfLeft, true, w, h, VespaGoldBase);

            DrawFrameSegOverlay(p, VespaFrameHornLeft, VespaFrameHornOuter, VespaFrameHornInner, false, w, h, scaleNorm, sHornL);
            DrawFrameSegOverlay(p, VespaFrameElbowLeft, VespaFrameElbowOuter, VespaFrameElbowInner, false, w, h, scaleNorm, sElbowL);
            DrawFrameSegOverlay(p, VespaFrameCornerLeft, VespaFrameCornerOuter, VespaFrameCornerInner, false, w, h, scaleNorm, sCornerL);
            DrawFrameSegOverlay(p, VespaFrameHornLeft, VespaFrameHornOuter, VespaFrameHornInner, true, w, h, scaleNorm, sHornR);
            DrawFrameSegOverlay(p, VespaFrameElbowLeft, VespaFrameElbowOuter, VespaFrameElbowInner, true, w, h, scaleNorm, sElbowR);
            DrawFrameSegOverlay(p, VespaFrameCornerLeft, VespaFrameCornerOuter, VespaFrameCornerInner, true, w, h, scaleNorm, sCornerR);

            DrawStingerBladeOverlay(p, false, w, h, scaleNorm, sStingerL);
            DrawStingerBladeOverlay(p, true, w, h, scaleNorm, sStingerR);

            FillPolygon(p, VespaHead, false, w, h, headLit ? VespaGoldAvail : VespaGoldBase);
            DrawEye(p, false, w, h, scaleNorm, sEyeL);
            DrawEye(p, true, w, h, scaleNorm, sEyeR);

            // 3. Post-factum constellation conduits (ignite along the emblem between unlocked talents).
            if (tree != null && tree.Count > 0)
            {
                DrawVespaConduits(p, w, h, scaleNorm, tree, mask, hoveredNodeIndex);
                DrawVespaGemMarkers(p, w, h, scaleNorm, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex);
            }
        }

        static void DrawVespaGemMarkers(
            Painter2D p, float w, float h, float scaleNorm,
            IReadOnlyList<TalentNodeDef> tree, ushort mask, ushort availMask, int hoveredIdx, int rejectedIdx)
        {
            p.lineJoin = LineJoin.Miter;
            for (int i = 0; i < tree.Count; i++)
            {
                var node = tree[i];
                var s = new PartState(mask, availMask, node.Index, hoveredIdx, rejectedIdx);
                var center = VespaMapPoint(node.LayoutX, node.LayoutY, w, h);

                float baseR = node.Tier == TalentTier.Yellow ? 8.2f : node.Tier == TalentTier.Red ? 7.6f : 7.0f;
                float mult = s.Hovered ? 1.24f : s.Unlocked ? 1.08f : 1.0f;
                float r = baseR * scaleNorm * mult;
                float innerR = r * 0.45f;

                Color tierCol = TierColor(node.Tier);
                Color outerFill, rimCol, coreCol;
                if (s.Rejected)
                {
                    outerFill = new Color(0.62f, 0.10f, 0.14f, 0.96f);
                    rimCol = new Color(1.00f, 0.42f, 0.44f, 1.00f);
                    coreCol = new Color(1.00f, 0.72f, 0.72f, 1.00f);
                }
                else if (s.Excluded)
                {
                    outerFill = new Color(0.08f, 0.06f, 0.08f, 0.62f);
                    rimCol = new Color(0.42f, 0.24f, 0.26f, 0.56f);
                    coreCol = new Color(0.32f, 0.18f, 0.20f, 0.52f);
                }
                else if (s.Unlocked)
                {
                    outerFill = new Color(tierCol.r, tierCol.g, tierCol.b, 0.96f);
                    rimCol = HudTheme.Lighten(tierCol, 0.42f);
                    rimCol.a = 1.00f;
                    coreCol = new Color(1.00f, 1.00f, 1.00f, 0.98f);
                }
                else if (s.Available)
                {
                    outerFill = new Color(0.05f, 0.06f, 0.10f, 0.92f);
                    rimCol = HudTheme.Lighten(tierCol, 0.14f);
                    rimCol.a = 1.00f;
                    coreCol = HudTheme.Lighten(tierCol, 0.30f);
                    coreCol.a = 1.00f;
                }
                else
                {
                    outerFill = new Color(0.05f, 0.06f, 0.10f, 0.90f);
                    rimCol = new Color(tierCol.r, tierCol.g, tierCol.b, 0.92f);
                    coreCol = new Color(tierCol.r, tierCol.g, tierCol.b, 0.95f);
                }

                if (s.Hovered && !s.Rejected)
                    rimCol = new Color(1.00f, 0.98f, 0.88f, 1.00f);

                // Subtle dark backing diamond for crisp contrast over gold/white emblem fills.
                FillDiamond(p, center, r + 1.8f * scaleNorm, new Color(0.02f, 0.03f, 0.06f, s.Excluded ? 0.35f : 0.72f));
                FillDiamond(p, center, r, outerFill);
                StrokeDiamond(p, center, r, rimCol, (s.Hovered ? 2.1f : 1.7f) * scaleNorm);
                FillDiamond(p, center, innerR, coreCol);
            }
            p.lineJoin = LineJoin.Round;
        }

        static void FillDiamond(Painter2D p, Vector2 c, float r, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - r));
            p.LineTo(new Vector2(c.x + r, c.y));
            p.LineTo(new Vector2(c.x, c.y + r));
            p.LineTo(new Vector2(c.x - r, c.y));
            p.ClosePath();
            p.Fill();
        }

        static void StrokeDiamond(Painter2D p, Vector2 c, float r, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - r));
            p.LineTo(new Vector2(c.x + r, c.y));
            p.LineTo(new Vector2(c.x, c.y + r));
            p.LineTo(new Vector2(c.x - r, c.y));
            p.ClosePath();
            p.Stroke();
        }

        static void DrawWingGlow(Painter2D p, Vector2[][] polys, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (s.Excluded && !s.Hovered) return;
            var tint = s.Rejected ? VespaGlowCrimson : VespaGlowAmber;
            float boost = s.Rejected ? 1.85f
                : s.Hovered ? (s.Excluded ? 0.45f : 1.95f)
                : s.Unlocked ? 1.65f
                : 0.75f;
            for (int i = 0; i < polys.Length; i++)
                DrawPolygonGlow(p, polys[i], mirrorX, w, h, scaleNorm, boost, tint);
        }

        static void DrawWingFacets(Painter2D p, Vector2[][] polys, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            Color fill = s.Rejected ? VespaRejectTint
                : s.Excluded ? (s.Hovered ? new Color(0.42f, 0.34f, 0.24f, 0.56f) : VespaGoldDim)
                : s.Unlocked ? VespaGoldRadiant
                : s.Hovered ? VespaGoldHover
                : VespaGoldBase;
            for (int i = 0; i < polys.Length; i++)
                FillPolygon(p, polys[i], mirrorX, w, h, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1f, 0.45f, 0.42f, 0.95f)
                    : s.Excluded ? new Color(0.68f, 0.40f, 0.40f, 0.58f)
                    : s.Hovered ? new Color(1f, 0.98f, 0.80f, 0.95f)
                    : new Color(1f, 0.96f, 0.68f, 0.68f);
                float rw = (s.Hovered || s.Rejected ? 2.1f : 1.4f) * scaleNorm;
                for (int i = 0; i < polys.Length; i++)
                    StrokePolygon(p, polys[i], mirrorX, w, h, rim, rw);
            }
        }

        static void DrawActiveFrameSegGlow(
            Painter2D p, Vector2[] outerWall, Vector2[] innerWall, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (!s.Hovered && !s.Unlocked && !s.Rejected) return;
            var tint = s.Rejected ? VespaGlowCrimson : VespaGlowWhite;
            float boost = s.Rejected ? 1.55f : s.Hovered ? 1.45f : 1.05f;
            DrawPolylineGlow(p, outerWall, mirrorX, w, h, scaleNorm, boost, tint);
            DrawPolylineGlow(p, innerWall, mirrorX, w, h, scaleNorm, boost * 0.75f, tint);
        }

        static void DrawFrameSegOverlay(
            Painter2D p, Vector2[] poly, Vector2[] outerWall, Vector2[] innerWall, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            Color fill = s.Rejected ? VespaRejectTint
                : s.Unlocked ? VespaWhiteUnlocked
                : VespaGoldHover;
            FillPolygon(p, poly, mirrorX, w, h, fill);

            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.42f, 0.96f)
                : s.Hovered ? new Color(1f, 0.99f, 0.86f, 0.96f)
                : new Color(1f, 1f, 1f, 0.82f);
            float rw = (s.Hovered || s.Rejected ? 2.2f : 1.6f) * scaleNorm;
            StrokePath(p, outerWall, mirrorX, w, h, rim, rw);
            StrokePath(p, innerWall, mirrorX, w, h, rim, rw);
        }

        static void DrawStingerGlow(Painter2D p, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            if (s.Excluded && !s.Hovered) return;
            float boost = s.Rejected ? 1.75f
                : s.Hovered ? (s.Excluded ? 0.35f : 1.75f)
                : 1.55f;
            DrawPolylineGlow(p, VespaStingerRim, mirrorX, w, h, scaleNorm, boost, VespaGlowCrimson);
        }

        static void DrawStingerBladeOverlay(Painter2D p, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (!s.Rejected && !s.Excluded && !s.Unlocked && !s.Hovered) return;
            Color fill = s.Rejected ? VespaRejectTint
                : s.Excluded ? (s.Hovered ? new Color(0.32f, 0.25f, 0.20f, 1f) : VespaGoldDim)
                : s.Unlocked ? VespaStingerUnlocked
                : VespaStingerHover;
            FillPolygon(p, VespaStingerLeft, mirrorX, w, h, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                    : s.Excluded ? new Color(0.70f, 0.40f, 0.42f, 0.58f)
                    : s.Hovered ? new Color(1f, 0.86f, 0.78f, 0.96f)
                    : new Color(1f, 0.64f, 0.62f, 0.82f);
                float rw = (s.Hovered || s.Rejected ? 2.2f : 1.6f) * scaleNorm;
                StrokePath(p, VespaStingerRim, mirrorX, w, h, rim, rw);
            }
        }

        static void DrawPolylineGlow(
            Painter2D p, Vector2[] pts, bool mirrorX, float w, float h, float scaleNorm, float boost, Color tint)
        {
            StrokePath(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.055f * boost), 16f * scaleNorm);
            StrokePath(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.095f * boost), 8.5f * scaleNorm);
            StrokePath(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.135f * boost), 3.8f * scaleNorm);
        }

        static void DrawEye(Painter2D p, bool mirrorX, float w, float h, float scaleNorm, PartState s)
        {
            if (s.Unlocked || s.Hovered || s.Rejected)
            {
                var tint = s.Rejected ? VespaGlowCrimson : VespaGlowWhite;
                DrawPolygonGlow(p, VespaEyeLeft, mirrorX, w, h, scaleNorm, s.Unlocked ? 1.65f : 1.40f, tint);
            }

            Color fill = s.Rejected ? VespaRejectTint
                : s.Unlocked ? VespaEyeUnlocked
                : s.Hovered ? VespaEyeHover : VespaEyeDark;
            FillPolygon(p, VespaEyeLeft, mirrorX, w, h, fill);

            Color rim = s.Rejected ? new Color(1f, 0.45f, 0.45f, 0.98f)
                : s.Hovered ? new Color(1f, 0.98f, 0.86f, 0.98f)
                : s.Unlocked ? new Color(1f, 1f, 1f, 0.92f)
                : new Color(0.84f, 0.72f, 0.34f, 0.36f);
            float rw = (s.Hovered || s.Rejected ? 2.4f : s.Unlocked ? 1.7f : 1.1f) * scaleNorm;
            StrokePolygon(p, VespaEyeLeft, mirrorX, w, h, rim, rw);
        }

        static void DrawPolygonGlow(
            Painter2D p, Vector2[] pts, bool mirrorX, float w, float h, float scaleNorm, float boost, Color tint)
        {
            StrokePolygon(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.055f * boost), 18f * scaleNorm);
            StrokePolygon(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.095f * boost), 9.5f * scaleNorm);
            StrokePolygon(p, pts, mirrorX, w, h, new Color(tint.r, tint.g, tint.b, 0.135f * boost), 4.2f * scaleNorm);
        }

        static void FillPolygon(Painter2D p, Vector2[] pts, bool mirrorX, float w, float h, Color color)
        {
            if (pts == null || pts.Length < 3) return;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(MapPt(pts[0], mirrorX, w, h));
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(MapPt(pts[i], mirrorX, w, h));
            p.ClosePath();
            p.Fill();
        }

        static void StrokePolygon(Painter2D p, Vector2[] pts, bool mirrorX, float w, float h, Color color, float width)
        {
            if (pts == null || pts.Length < 3) return;
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(MapPt(pts[0], mirrorX, w, h));
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(MapPt(pts[i], mirrorX, w, h));
            p.ClosePath();
            p.Stroke();
        }

        static Vector2 MapPt(Vector2 pt, bool mirrorX, float w, float h) =>
            VespaMapPoint(mirrorX ? 1f - pt.x : pt.x, pt.y, w, h);

        readonly struct VespaConduit
        {
            public readonly int A;
            public readonly int B;
            public readonly Vector2[] Path;
            public readonly bool MirrorX;

            public VespaConduit(int a, int b, Vector2[] path, bool mirrorX = false)
            {
                A = a;
                B = b;
                Path = path;
                MirrorX = mirrorX;
            }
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

        static readonly VespaConduit[] VespaConduits =
        {
            // Left crest
            new VespaConduit(0, 1, PathHornToElbow),
            new VespaConduit(1, 3, PathElbowToCorner),
            new VespaConduit(0, 2, PathHornToEye),
            new VespaConduit(2, 3, PathEyeToCorner),
            new VespaConduit(0, 9, PathHornToInnerWing),
            new VespaConduit(1, 9, PathElbowToInnerWing),
            new VespaConduit(1, 8, PathElbowToOuterWing),
            new VespaConduit(3, 12, PathCornerToStinger),
            new VespaConduit(8, 12, PathOuterWingToStinger),
            new VespaConduit(9, 12, PathInnerWingToStinger),
            // Right crest (mirrored)
            new VespaConduit(4, 5, PathHornToElbow, mirrorX: true),
            new VespaConduit(5, 7, PathElbowToCorner, mirrorX: true),
            new VespaConduit(4, 6, PathHornToEye, mirrorX: true),
            new VespaConduit(6, 7, PathEyeToCorner, mirrorX: true),
            new VespaConduit(4, 10, PathHornToInnerWing, mirrorX: true),
            new VespaConduit(5, 10, PathElbowToInnerWing, mirrorX: true),
            new VespaConduit(5, 11, PathElbowToOuterWing, mirrorX: true),
            new VespaConduit(7, 13, PathCornerToStinger, mirrorX: true),
            new VespaConduit(11, 13, PathOuterWingToStinger, mirrorX: true),
            new VespaConduit(10, 13, PathInnerWingToStinger, mirrorX: true),
            // Top center V-bridge
            new VespaConduit(0, 4, PathHornBridge),
        };

        static void DrawVespaConduits(
            Painter2D p, float w, float h, float scaleNorm,
            IReadOnlyList<TalentNodeDef> tree, ushort mask, int hoveredDefIdx)
        {
            // Pass 0: subtle hover preview when hovering a node that would link to an already-unlocked node.
            // Pass 1: post-factum lit conduits connecting pairs of unlocked talents together.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < VespaConduits.Length; i++)
                {
                    var c = VespaConduits[i];
                    if ((uint)c.A >= (uint)tree.Count || (uint)c.B >= (uint)tree.Count) continue;
                    bool aUnlocked = (mask & (1 << c.A)) != 0;
                    bool bUnlocked = (mask & (1 << c.B)) != 0;
                    bool bothUnlocked = aUnlocked && bUnlocked;

                    TalentTier topTier = tree[c.A].Tier > tree[c.B].Tier ? tree[c.A].Tier : tree[c.B].Tier;
                    Color tierColor = TierColor(topTier);
                    bool hi = hoveredDefIdx == c.A || hoveredDefIdx == c.B;

                    if (pass == 0)
                    {
                        if (bothUnlocked || !hi || (!aUnlocked && !bUnlocked)) continue;
                        int unlearnedIdx = aUnlocked ? c.B : c.A;
                        if (TalentCatalog.IsExcluded(Loadouts.Vespa, mask, unlearnedIdx)) continue;
                        StrokePath(p, c.Path, c.MirrorX, w, h, new Color(tierColor.r, tierColor.g, tierColor.b, 0.24f), 6.5f * scaleNorm);
                        StrokePath(p, c.Path, c.MirrorX, w, h, new Color(tierColor.r, tierColor.g, tierColor.b, 0.72f), 2.3f * scaleNorm);
                    }
                    else
                    {
                        if (!bothUnlocked) continue;
                        var glow = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.46f : 0.30f);
                        var core = HudTheme.Lighten(tierColor, 0.30f);
                        core.a = 0.96f;
                        StrokePath(p, c.Path, c.MirrorX, w, h, glow, (hi ? 9.5f : 7.2f) * scaleNorm);
                        StrokePath(p, c.Path, c.MirrorX, w, h, core, (hi ? 3.5f : 2.7f) * scaleNorm);
                    }
                }
            }
        }

        static void StrokePath(Painter2D p, Vector2[] path, bool mirror, float w, float h, Color color, float width)
        {
            if (path == null || path.Length < 2) return;
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(MapPt(path[0], mirror, w, h));
            for (int i = 1; i < path.Length; i++)
                p.LineTo(MapPt(path[i], mirror, w, h));
            p.Stroke();
        }
    }
}
