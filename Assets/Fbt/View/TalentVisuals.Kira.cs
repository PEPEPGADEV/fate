using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Yoshikage Kira's 14-node Killer Queen Stand raster emblem stage and strict Russian talent cards.
    /// Design invariant: zero talents modify or reference Kira's G combo (Bites the Dust), and Heat Mark never mentions burn.
    /// </summary>
    public static partial class TalentVisual
    {
        const float KiraAspect = 960f / 800f; // 1.200 exact emblem texture aspect
        const float KiraCenterY = 0.500f;
        const string KiraEmblemResourcePath = "Hud/kira_stand_emblem";
        const string KiraPartsResourcePath = "Hud/kira_stand_parts";

        static readonly RasterEmblemCompositor KiraCompositor = new RasterEmblemCompositor(
            Loadouts.Kira,
            KiraEmblemResourcePath,
            KiraPartsResourcePath,
            "KiraStandEmblemComposite",
            KiraAspect,
            KiraCenterY,
            ComputeKiraAuraColor,
            ApplyKiraPartGrading);

        // Post-factum constellation conduits routed strictly inside Killer Queen's head, torso & arms.
        static readonly Vector2[] KiraPath0To8 = { new Vector2(0.4560f, 0.1480f), new Vector2(0.4520f, 0.2090f), new Vector2(0.4480f, 0.2700f) };
        static readonly Vector2[] KiraPath0To4 = { new Vector2(0.4560f, 0.1480f), new Vector2(0.5000f, 0.1280f), new Vector2(0.5440f, 0.1480f) };
        static readonly Vector2[] KiraPath8To10 = { new Vector2(0.4480f, 0.2700f), new Vector2(0.5000f, 0.2620f), new Vector2(0.5520f, 0.2700f) };
        static readonly Vector2[] KiraPath8To1 = { new Vector2(0.4480f, 0.2700f), new Vector2(0.4560f, 0.3680f), new Vector2(0.4340f, 0.4400f), new Vector2(0.4150f, 0.5060f) };
        static readonly Vector2[] KiraPath9To1 = { new Vector2(0.3020f, 0.4680f), new Vector2(0.3580f, 0.4870f), new Vector2(0.4150f, 0.5060f) };
        static readonly Vector2[] KiraPath9To12 =
        {
            new Vector2(0.3020f, 0.4680f),
            new Vector2(0.2680f, 0.5920f),
            new Vector2(0.2140f, 0.7360f),
            new Vector2(0.1580f, 0.6880f),
        };
        static readonly Vector2[] KiraPath1To5 = { new Vector2(0.4150f, 0.5060f), new Vector2(0.5000f, 0.4940f), new Vector2(0.5850f, 0.5060f) };
        static readonly Vector2[] KiraPath1To2 = { new Vector2(0.4150f, 0.5060f), new Vector2(0.4260f, 0.6060f), new Vector2(0.4360f, 0.7060f) };
        static readonly Vector2[] KiraPath2To6 = { new Vector2(0.4360f, 0.7060f), new Vector2(0.5000f, 0.6980f), new Vector2(0.5640f, 0.7060f) };
        static readonly Vector2[] KiraPath2To3 = { new Vector2(0.4360f, 0.7060f), new Vector2(0.4190f, 0.7920f), new Vector2(0.4020f, 0.8780f) };
        static readonly Vector2[] KiraPath3To7 = { new Vector2(0.4020f, 0.8780f), new Vector2(0.5000f, 0.8640f), new Vector2(0.5980f, 0.8780f) };

        static readonly EmblemConduit[] KiraConduits =
        {
            new EmblemConduit(KiraTalents.ColdCalculation, KiraTalents.SeveredHand, KiraPath0To8),
            new EmblemConduit(KiraTalents.BlastJumpShield, KiraTalents.DetonatorShow, KiraPath0To8, mirrorX: true),
            new EmblemConduit(KiraTalents.ColdCalculation, KiraTalents.BlastJumpShield, KiraPath0To4),
            new EmblemConduit(KiraTalents.SeveredHand, KiraTalents.DetonatorShow, KiraPath8To10),
            new EmblemConduit(KiraTalents.SeveredHand, KiraTalents.QuietLifeStride, KiraPath8To1),
            new EmblemConduit(KiraTalents.DetonatorShow, KiraTalents.CompressedAir, KiraPath8To1, mirrorX: true),
            new EmblemConduit(KiraTalents.StrayCatVacuum, KiraTalents.QuietLifeStride, KiraPath9To1),
            new EmblemConduit(KiraTalents.StrayCatMath, KiraTalents.CompressedAir, KiraPath9To1, mirrorX: true),
            new EmblemConduit(KiraTalents.StrayCatVacuum, KiraTalents.NoWeaknesses, KiraPath9To12),
            new EmblemConduit(KiraTalents.StrayCatMath, KiraTalents.AlreadyTouched, KiraPath9To12, mirrorX: true),
            new EmblemConduit(KiraTalents.QuietLifeStride, KiraTalents.CompressedAir, KiraPath1To5),
            new EmblemConduit(KiraTalents.QuietLifeStride, KiraTalents.PocketChange, KiraPath1To2),
            new EmblemConduit(KiraTalents.CompressedAir, KiraTalents.HeavyArmor, KiraPath1To2, mirrorX: true),
            new EmblemConduit(KiraTalents.PocketChange, KiraTalents.HeavyArmor, KiraPath2To6),
            new EmblemConduit(KiraTalents.PocketChange, KiraTalents.Demolitionist, KiraPath2To3),
            new EmblemConduit(KiraTalents.HeavyArmor, KiraTalents.RelentlessRush, KiraPath2To3, mirrorX: true),
            new EmblemConduit(KiraTalents.Demolitionist, KiraTalents.RelentlessRush, KiraPath3To7),
        };

        static EmblemSpace KiraSpace(float stageW, float stageH)
        {
            KiraCompositor.ComputeBounds(stageW, stageH, out float w, out float h, out _, out _, out _);
            return new EmblemSpace(stageW, stageH, w, h, KiraCenterY, 432f);
        }

        static int HitTestKiraEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = KiraSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return -1;

            int hit = KiraCompositor.HitTestPixel(p, rimAuraMin: 180);
            if (hit >= 0) return hit;

            // Fallback to nearest diamond gem anchor.
            return HitTestNearestAnchor(p, TalentCatalog.KiraTree, 0.024f, KiraAspect);
        }

        static bool TryBuildKiraBackdrop(
            Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds) =>
            KiraCompositor.TryBuildBackdrop(rect, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);

        static void DrawKiraEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (tree == null || tree.Count == 0) return;
            var space = KiraSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            DrawEmblemConduits(p, space, Loadouts.Kira, KiraConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
            DrawEmblemGemMarkers(p, space, Loadouts.Kira, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.2f, backingAlpha: 0.90f);
        }

        static void ComputeKiraAuraColor(int pid, RasterEmblemPartMode mode, out float r, out float g, out float b, out float strength)
        {
            if (mode == RasterEmblemPartMode.Rejected)
            {
                r = 1.00f; g = 0.22f; b = 0.26f; strength = 0.90f;
                return;
            }

            // Red Detonator Arms (12, 13): blaze detonation crimson when active/hovered, dimmed obsidian-slate when excluded.
            if (pid == 12 || pid == 13)
            {
                if (mode == RasterEmblemPartMode.Excluded || mode == RasterEmblemPartMode.ExcludedHovered)
                {
                    r = 0.24f; g = 0.18f; b = 0.30f; strength = mode == RasterEmblemPartMode.ExcludedHovered ? 0.42f : 0.22f;
                    return;
                }
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    r = 1.00f; g = 0.16f; b = 0.30f; strength = mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered ? 0.96f : 0.86f;
                    return;
                }
            }

            // Yellow Feline Eyes (8, 10) & Skull Shoulders (9, 11): blaze 24k gold when active/hovered.
            if (pid >= 8 && pid <= 11 && (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered))
            {
                r = 1.00f; g = 0.82f; b = 0.22f; strength = mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered ? 0.94f : 0.82f;
                return;
            }

            // White Cat Ears & Torso (0..7): luminous orchid-pearl glow when active/hovered.
            if (pid >= 0 && pid < 8 && (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered))
            {
                r = 0.96f; g = 0.86f; b = 1.00f; strength = mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered ? 0.88f : 0.74f;
                return;
            }

            // Unified cohesive Killer Queen royal orchid-violet Stand aura when idle.
            r = 0.76f; g = 0.24f; b = 0.98f; strength = 0.56f;
        }

        static void ApplyKiraPartGrading(int pid, RasterEmblemPartMode mode, float rim, float gold, ref float r, ref float g, ref float b)
        {
            float lum = 0.299f * r + 0.587f * g + 0.114f * b;
            // Smooth ink-line guard: keeps pure black Araki outlines and cat slit pupils razor sharp.
            float ink = Mathf.Clamp01((lum - 0.08f) / 0.16f);

            if (mode == RasterEmblemPartMode.Rejected)
            {
                float k = 0.60f * ink;
                r = Mathf.Lerp(r, 0.96f, k);
                g = Mathf.Lerp(g, 0.18f, k);
                b = Mathf.Lerp(b, 0.24f, k);
                BlendRim(ref r, ref g, ref b, rim * 0.85f, 1.00f, 0.48f, 0.48f);
                return;
            }

            // --- RED DETONATOR ARMS (12 Left Arm, 13 Right Arm) ---
            if (pid == 12 || pid == 13)
            {
                if (mode == RasterEmblemPartMode.Excluded || mode == RasterEmblemPartMode.ExcludedHovered)
                {
                    float lift = mode == RasterEmblemPartMode.ExcludedHovered ? 0.06f : 0.02f;
                    r = lum * 0.36f + lift * 1.05f;
                    g = lum * 0.34f + lift * 0.95f;
                    b = lum * 0.44f + lift * 1.15f;
                    BlendRim(ref r, ref g, ref b, rim * (mode == RasterEmblemPartMode.ExcludedHovered ? 0.50f : 0.28f), 0.62f, 0.22f, 0.30f);
                    return;
                }

                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    float preserveGold = 1f - gold * 0.84f;
                    bool isLeather = lum < 0.38f;
                    float tr, tg, tb;
                    if (isLeather)
                    {
                        tr = Mathf.Clamp01(lum * (bright ? 1.85f : 1.65f) + 0.12f);
                        tg = Mathf.Clamp01(lum * 0.22f);
                        tb = Mathf.Clamp01(lum * 0.30f);
                    }
                    else
                    {
                        tr = Mathf.Clamp01(lum * (bright ? 1.20f : 1.12f) + 0.08f);
                        tg = Mathf.Clamp01(lum * (bright ? 0.44f : 0.36f));
                        tb = Mathf.Clamp01(lum * (bright ? 0.50f : 0.42f));
                    }
                    float k = ink * preserveGold * (bright ? 0.86f : 0.90f);
                    r = Mathf.Lerp(r, tr, k);
                    g = Mathf.Lerp(g, tg, k);
                    b = Mathf.Lerp(b, tb, k);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.88f : 0.66f), 1.00f, bright ? 0.64f : 0.38f, bright ? 0.68f : 0.44f);
                    return;
                }

                // Idle / Available Red Arm: pure unblemished Killer Queen artwork.
                return;
            }

            // --- YELLOW FELINE EYE SOCKETS (8 Left Eye, 10 Right Eye) ---
            if (pid == 8 || pid == 10)
            {
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    bool isEyeSclera = (r - g > 0.12f) && r > 0.32f;
                    float tr, tg, tb, k;
                    if (isEyeSclera)
                    {
                        tr = Mathf.Clamp01(lum * 1.35f + 0.52f);
                        tg = Mathf.Clamp01(lum * 1.10f + 0.36f);
                        tb = Mathf.Clamp01(lum * 0.16f + 0.04f);
                        k = ink * 0.98f;
                    }
                    else
                    {
                        // Smooth eye-centered radial golden radiance (`rim` carries the elliptical eye bloom).
                        tr = Mathf.Clamp01(lum * (bright ? 1.20f : 1.12f) + 0.14f);
                        tg = Mathf.Clamp01(lum * (bright ? 0.98f : 0.88f) + 0.08f);
                        tb = Mathf.Clamp01(lum * (bright ? 0.38f : 0.32f));
                        k = ink * rim * (bright ? 0.86f : 0.72f);
                    }
                    r = Mathf.Lerp(r, tr, k);
                    g = Mathf.Lerp(g, tg, k);
                    b = Mathf.Lerp(b, tb, k);

                    float flare = (isEyeSclera ? (bright ? 0.22f : 0.12f) : rim * rim * (bright ? 0.38f : 0.24f)) * ink;
                    BlendRim(ref r, ref g, ref b, flare, 1.00f, 0.92f, 0.44f);
                    return;
                }
                return;
            }

            // --- YELLOW SKULL SHOULDERS (9 Left Pauldron, 11 Right Pauldron) ---
            if (pid == 9 || pid == 11)
            {
                if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
                {
                    bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                    float preserveGold = 1f - gold * 0.72f;
                    float spec = Mathf.Clamp01((lum - 0.74f) / 0.24f);
                    float tr = Mathf.Clamp01(lum * (bright ? 1.24f : 1.14f) + 0.07f);
                    float tg = Mathf.Clamp01(lum * (bright ? 0.96f : 0.85f) + 0.03f + spec * 0.10f);
                    float tb = Mathf.Clamp01(lum * (bright ? 0.34f : 0.22f) + spec * 0.32f);
                    float k = ink * preserveGold * (bright ? 0.86f : 0.90f);
                    r = Mathf.Lerp(r, tr, k);
                    g = Mathf.Lerp(g, tg, k);
                    b = Mathf.Lerp(b, tb, k);
                    BlendRim(ref r, ref g, ref b, rim * (bright ? 0.84f : 0.64f), 1.00f, 0.94f, 0.58f);
                    return;
                }
                return;
            }

            // --- WHITE CAT EARS & CROWN (0, 4) & TORSO/BELT SEGMENTS (1..3, 5..7) ---
            if (mode == RasterEmblemPartMode.Unlocked || mode == RasterEmblemPartMode.UnlockedHovered || mode == RasterEmblemPartMode.Hovered)
            {
                bool bright = mode == RasterEmblemPartMode.Hovered || mode == RasterEmblemPartMode.UnlockedHovered;
                float preserveGold = 1f - gold * 0.85f;
                float k = ink * preserveGold;
                bool isDarkBelt = lum < 0.35f;
                float lift = isDarkBelt ? (bright ? 0.24f : 0.16f) : (bright ? 0.15f : 0.095f);
                r = Mathf.Clamp01(r + lift * 1.02f * k);
                g = Mathf.Clamp01(g + lift * 0.98f * k);
                b = Mathf.Clamp01(b + lift * 1.12f * k);
                BlendRim(ref r, ref g, ref b, rim * (bright ? 0.78f : 0.52f), 0.98f, 0.92f, 1.00f);
            }
        }

        static bool TryGetKiraTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                KiraTalents.ColdCalculation => "Холодный расчёт",
                KiraTalents.QuietLifeStride => "Поступь тихой жизни",
                KiraTalents.PocketChange => "Карманная мелочь",
                KiraTalents.Demolitionist => "Подрывник",
                KiraTalents.BlastJumpShield => "Взрывной манёвр",
                KiraTalents.CompressedAir => "Сжатый воздух",
                KiraTalents.HeavyArmor => "Тяжёлый панцирь",
                KiraTalents.RelentlessRush => "Неумолимый натиск",
                KiraTalents.SeveredHand => "Отрезать руку!",
                KiraTalents.StrayCatVacuum => "Вакуумный выстрел Stray Cat",
                KiraTalents.DetonatorShow => "Шоу детонатора",
                KiraTalents.StrayCatMath => "Stray Cat: Математический расчёт",
                KiraTalents.NoWeaknesses => "Sheer Heart Attack не имеет слабостей!",
                KiraTalents.AlreadyTouched => "Killer Queen уже прикоснулся к этому…",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetKiraDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                KiraTalents.ColdCalculation => DescriptionBlocks.Create()
                    .Summary($"Повышает интеллект Киры на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(KiraTalents.ColdCalculationBonusInt, "0")}")}, усиливая урон всех его бомб и ударов стенда.")
                    .ToString(),

                KiraTalents.QuietLifeStride => DescriptionBlocks.Create()
                    .Summary("Укрепляет выносливость и шаг Киры в затяжной дуэли.")
                    .TalentPoints("white", "ПОСТУПЬ ТИХОЙ ЖИЗНИ", "Hud/kira_portrait",
                        $"+{DescriptionBlocks.Num(KiraTalents.QuietLifeBonusHealth, "0")} к максимальному здоровью.",
                        $"+{DescriptionBlocks.Num(KiraTalents.QuietLifeBonusMoveSpeed, "0")} к скорости передвижения.")
                    .ToString(),

                KiraTalents.PocketChange => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/kira_w", "Монета в 100 иен")
                    .Summary("Расширяет запас монет, увеличивает дальность броска и убирает задержку взвода после рикошета.")
                    .TalentPoints("white", "КАРМАННАЯ МЕЛОЧЬ", "Hud/kira_w",
                        $"+{KiraTalents.PocketChangeExtraCharges} к максимуму зарядов монеты W и +{DescriptionBlocks.Num(KiraTalents.PocketChangeBonusRange, "0")} к дальности броска.",
                        "Отскок монеты от стены взводит её для урона мгновенно (без задержки 0.30 с), но не ускоряет 4 с на земле до отбрасывания врагов.")
                    .ToString(),

                KiraTalents.Demolitionist => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary("Удлиняет выпад Killer Queen и усиливает урон от касаний и заминированных объектов карты.")
                    .TalentPoints("white", "ПОДРЫВНИК", "Hud/kira_q",
                        $"+{DescriptionBlocks.Num(KiraTalents.DemolitionistBonusQRange, "0")} к дальности выпада Q и +{DescriptionBlocks.Num(KiraTalents.DemolitionistBonusQIntScale, "0.##")} × ИНТ к урону касания.",
                        $"+{DescriptionBlocks.Num(KiraTalents.DemolitionistBonusPropIntScale, "0.##")} × ИНТ к урону взрыва заминированного объекта.")
                    .ToString(),

                KiraTalents.BlastJumpShield => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary("Позволяет держать на поле на одну мину больше и защищает Киру во время взрывного прыжка.")
                    .TalentPoints("white", "ВЗРЫВНОЙ МАНЁВР", "Hud/kira_d",
                        $"+{KiraTalents.BlastJumpExtraMaxMines} к максимуму одновременно активных мин и +{DescriptionBlocks.Num(KiraTalents.BlastJumpBonusDistance, "0")} к дальности взрывного прыжка.",
                        "Во время полёта во взрывном прыжке Кира получает круговой щит 1-го уровня.")
                    .ToString(),

                KiraTalents.CompressedAir => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/kira_e", "Stray Cat: Воздушная бомба")
                    .Summary("Ускоряет дрейф воздушных пузырей, увеличивает дальность их выпуска и урон взрыва.")
                    .TalentPoints("white", "СЖАТЫЙ ВОЗДУХ", "Hud/kira_e",
                        $"+{DescriptionBlocks.Num(KiraTalents.CompressedAirBonusDriftSpeed, "0")} к скорости полёта пузыря и +{DescriptionBlocks.Num(KiraTalents.CompressedAirBonusRange, "0")} к дальности применения E.",
                        $"+{DescriptionBlocks.Num(KiraTalents.CompressedAirBonusIntScale, "0.##")} × ИНТ к урону взрыва воздушных пузырей.")
                    .ToString(),

                KiraTalents.HeavyArmor => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/kira_f", "Sheer Heart Attack")
                    .Summary("Укрепляет корпус Sheer Heart Attack, повышает скорость преследования и мощность взрыва.")
                    .TalentPoints("white", "ТЯЖЁЛЫЙ ПАНЦИРЬ", "Hud/kira_f",
                        $"+{DescriptionBlocks.Num(KiraTalents.HeavyArmorBonusShaHp, "0")} к запасу здоровья и +{DescriptionBlocks.Num(KiraTalents.HeavyArmorBonusShaSpeed, "0")} к скорости Sheer Heart Attack.",
                        $"+{DescriptionBlocks.Num(KiraTalents.HeavyArmorBonusShaIntScale, "0.##")} × ИНТ к урону взрыва Sheer Heart Attack.")
                    .ToString(),

                KiraTalents.RelentlessRush => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/kira_r", "Шквал Killer Queen")
                    .AbilityIcon("T", "Hud/kira_t", "Первая бомба: Казнь")
                    .Summary("Увеличивает напор стенда в ближнем бою, дальность выпадов и длину поводка Killer Queen.")
                    .TalentPoints("white", "НЕУМОЛИМЫЙ НАТИСК", "Hud/kira_r",
                        $"+{DescriptionBlocks.Num((KiraTalents.RelentlessRushRDamageMultiplier - 1f) * 100f, "0")}% к урону шквала и финала R.",
                        $"+{DescriptionBlocks.Num(KiraTalents.RelentlessRushBonusRangeRT, "0")} к дальности рывка R и выпада T; +{DescriptionBlocks.Num(KiraTalents.RelentlessRushBonusLeash, "0")} к дальности поводка стенда.")
                    .ToString(),

                KiraTalents.SeveredHand => BuildKiraSeveredHandTalentDescription(),

                KiraTalents.StrayCatVacuum => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/kira_e", "Stray Cat: Воздушная бомба")
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary("Превращает пнутые и выбитые взрывом пузыри в вакуумные снаряды, а сбитые мины — в контрвзрыв.")
                    .TalentPoints("yellow", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT", "Hud/kira_e",
                        $"Пинок Q или волна соседнего взрыва D запускают парящий пузырь E со скоростью {DescriptionBlocks.Num(KiraTalents.VacuumShotSpeed, "0")}, увлекая первого врага на {DescriptionBlocks.Num(KiraTalents.VacuumCarryDistance, "0")} с повторным взрывом через {DescriptionBlocks.Sec(KiraTalents.VacuumSecondBlastDelay, "0.##")}.",
                        "Вражеские снаряды, сбивающие монеты W или пузыри E, вызывают их мгновенный взрыв на месте и уничтожаются, если их уровень не выше 1-го.")
                    .ToString(),

                KiraTalents.DetonatorShow => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/kira_r", "Шквал Killer Queen")
                    .AbilityIcon("T", "Hud/kira_t", "Первая бомба: Казнь")
                    .Summary("Позволяет направлять шквал R в стены, вызывает повторный взрыв при ударе о стену и превращает T в цепное зрелище.")
                    .TalentPoints("yellow", "ШОУ ДЕТОНАТОРА", "Hud/kira_t",
                        $"Направление шквала и финала R можно поворачивать к курсору; влёт цели в стену после финала R вызывает дополнительный взрыв ({DescriptionBlocks.Num(KiraTalents.DetonatorShowRWallDamageMult, "0.##")} × ИНТ, оглушение {DescriptionBlocks.Sec(KiraTalents.DetonatorShowRWallStun, "0.##")}).",
                        $"Взрывы T наносят {DescriptionBlocks.Num(KiraTalents.DetonatorShowTSplashRatio * 100f, "0")}% урона по области {DescriptionBlocks.Num(KiraTalents.DetonatorShowTAoeRadius, "0")}, подрывают мины поблизости, дополнительно взрываются о стены ({DescriptionBlocks.Num(KiraTalents.DetonatorShowTWallDamageMult, "0.##")} × ИНТ) и при попадании по мине или в стену открывают 4-й ручной взрыв ({DescriptionBlocks.Num(KiraTalents.DetonatorShowTBlast4DamageMult, "0.##")} × ИНТ).")
                    .ToString(),

                KiraTalents.StrayCatMath => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/kira_e", "Stray Cat: Воздушная бомба")
                    .Summary("Открывает управляемый полёт пузырей сквозь преграды и защитную воздушную сферу вокруг Киры.")
                    .TalentPoints("yellow", "STRAY CAT: МАТЕМАТИЧЕСКИЙ РАСЧЁТ", "Hud/kira_e",
                        "Летящие пузыри E проходят сквозь стены, плавно доворачивают к курсору и мягко наводятся на врагов под «Тепловой меткой».",
                        $"Применение E на себя (Alt+E, отдельная перезарядка {DescriptionBlocks.Sec(KiraTalents.AirShieldCooldown, "0")}, не тратит заряды E) окружает Киру круговым щитом 2-го уровня на {DescriptionBlocks.Sec(KiraTalents.AirShieldDuration, "0.#")}: при блоке атаки или ручном подрыве по D щит взрывается ({DescriptionBlocks.Num(KiraTalents.AirShieldBurstDamageMult, "0.##")} × ИНТ), отбрасывает врагов и откидывает Киру на {DescriptionBlocks.Num(KiraTalents.AirShieldSelfLeapDistance, "0")}.")
                    .ToString(),

                KiraTalents.NoWeaknesses => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/kira_f", "Sheer Heart Attack")
                    .Summary("Превращает Sheer Heart Attack в неудержимого охотника со шкалой жара, ручным управлением по F и подрывом мин.")
                    .TalentPoints("red", "SHEER HEART ATTACK НЕ ИМЕЕТ СЛАБОСТЕЙ!", "Hud/kira_f",
                        $"Полностью убирает замедление левой руки Киры, даёт +{DescriptionBlocks.Num(KiraTalents.NoWeaknessesBonusShaHp, "0")} здоровья и +{DescriptionBlocks.Sec(KiraTalents.NoWeaknessesBonusShaDuration, "0")} длительности; игнорирует мелкие отбрасывания и сбивания уроном, но получение {DescriptionBlocks.Num(KiraTalents.NoWeaknessesBurstStaggerDamage, "0")} урона за {DescriptionBlocks.Sec(KiraTalents.NoWeaknessesBurstStaggerWindow, "0.#")} переворачивает бомбу на спину (обычные оглушения и смещения также действуют).",
                        $"Набирает жар от взрывов Киры (+{DescriptionBlocks.Num(KiraTalents.NoWeaknessesHeatPerKiraBlast, "0")}) и применений способностей и предметов врагов рядом (+{DescriptionBlocks.Num(KiraTalents.NoWeaknessesHeatPerEnemyCast, "0")}): до +{DescriptionBlocks.Num(KiraTalents.NoWeaknessesMaxDamageBonusFraction * 100f, "0")}% урона и +{DescriptionBlocks.Num(KiraTalents.NoWeaknessesMaxRadiusBonus, "0")} к радиусу взрыва.",
                        $"Повторное F по земле (перезарядка {DescriptionBlocks.Sec(KiraTalents.NoWeaknessesCommandPounceCooldown, "0")}) перенаправляет Sheer Heart Attack к курсору — даже если она уже захватила цель или присела для прыжка (сразу прыгает к точке, либо едет туда во время взвода); Alt+F отзывает бомбу. Взрыв F подрывает мины Киры в радиусе, а попадание по «Тепловой метке» ускоряет повторный взвод вдвое.")
                    .ToString(),

                KiraTalents.AlreadyTouched => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .Summary("Превращает арену в скрытое минное поле с цепными взрывами, живыми бомбами на союзниках и полным испарением жертв.")
                    .TalentPoints("red", "KILLER QUEEN УЖЕ ПРИКОСНУЛСЯ К ЭТОМУ…", "Hud/kira_d",
                        $"+{KiraTalents.AlreadyTouchedExtraMaxMines} к максимуму мин, шаг между ними снижен до {DescriptionBlocks.Num(KiraTalents.AlreadyTouchedMinMineSpacing, "0")}; неподвижные монеты, пузыри и объекты скрыты от врагов без истинного зрения, а взрыв D запускает цепную детонацию соседних мин.",
                        $"Касание Q можно применить на союзного героя или своего Мастера — на нём на {DescriptionBlocks.Sec(KiraTalents.AlreadyTouchedAllyBombDuration, "0")} вешается скрытая бомба ({DescriptionBlocks.Num(KiraTalents.AlreadyTouchedAllyBombDamageMult, "0.##")} × ИНТ по врагам в радиусе {DescriptionBlocks.Num(KiraTalents.AlreadyTouchedAllyBombRadius, "0")}, без вреда союзнику).",
                        $"Подрыв 3 зарядов контакта наносит чистый урон, а любой взрыв D добивает вражеского героя, если после него осталось не более {DescriptionBlocks.Num(KiraTalents.AlreadyTouchedExecuteThresholdFraction * 100f, "0")}% максимального здоровья.")
                    .ToString(),

                _ => null,
            };
            return desc != null;
        }

        static string FormatKiraSeveredHandBind()
        {
            string label = GameSettings.Current != null
                ? GameSettings.Current.GetActionBind(ActionBinding.SeveredHand).FormatShort()
                : null;
            return string.IsNullOrEmpty(label) ? "Z" : label;
        }

        static string BuildKiraSeveredHandTalentDescription()
        {
            string bind = FormatKiraSeveredHandBind();
            return DescriptionBlocks.Create()
                .AbilityIcon(bind, "Hud/kira_f", "Отрезать руку!")
                .Summary($"Один раз за раунд по клавише {DescriptionBlocks.Val(bind)} (в том числе под оглушением; настраивается в «Клавишах») Кира отрубает левую руку, чтобы вырваться из западни и оставить за собой ползучую мину.")
                .TalentPoints("yellow", "ОТРЕЗАТЬ РУКУ!", "Hud/kira_f",
                    $"Снимает обычные ослабления, отпрыгивает на {DescriptionBlocks.Num(KiraTalents.SeveredHandEscapeDistance, "0")} и уходит в невидимость с +{DescriptionBlocks.Num(KiraTalents.SeveredHandHastePercent, "0")}% скорости на {DescriptionBlocks.Sec(KiraTalents.SeveredHandStealthDuration, "0.#")}.",
                    $"Оставляет ползучую кисть-мину ({DescriptionBlocks.Num(KiraTalents.SeveredHandMineDamageMultiplier, "0.##")} × ИНТ, сама взрывается при сближении с врагом) и вводит активную Sheer Heart Attack в «Ярость» на {DescriptionBlocks.Sec(KiraTalents.SeveredHandShaEnrageDuration, "0.#")}.",
                    $"Ярость Sheer Heart Attack ({DescriptionBlocks.Sec(KiraTalents.SeveredHandShaEnrageDuration, "0.#")}): мгновенно поднимает перевёрнутую бомбу обратно на гусеницы, сбрасывает задержку повторного взвода, даёт +{DescriptionBlocks.Num(KiraTalents.SeveredHandShaEnrageSpeedBonus, "0")} к скорости и сразу запускает прыжок, если в радиусе есть враг.",
                    $"Цена: снижает максимальное здоровье Киры на {DescriptionBlocks.Num(KiraTalents.SeveredHandMaxHpLossFraction * 100f, "0")}% до конца раунда (если текущее здоровье выше нового максимума, оно опускается до него).")
                .Note("Не срабатывает внутри комбо-захватов и не снимает неразвеиваемое оглушение.")
                .ToString();
        }
    }
}
