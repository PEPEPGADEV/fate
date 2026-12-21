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
            new EmblemConduit(KiraTalents.CoinVelocity, KiraTalents.PocketChange, KiraPath0To8),
            new EmblemConduit(KiraTalents.Demolitionist, KiraTalents.HeatTrace, KiraPath0To8, mirrorX: true),
            new EmblemConduit(KiraTalents.CoinVelocity, KiraTalents.Demolitionist, KiraPath0To4),
            new EmblemConduit(KiraTalents.PocketChange, KiraTalents.HeatTrace, KiraPath8To10),
            new EmblemConduit(KiraTalents.PocketChange, KiraTalents.VectorForce, KiraPath8To1),
            new EmblemConduit(KiraTalents.HeatTrace, KiraTalents.TrackSpeed, KiraPath8To1, mirrorX: true),
            new EmblemConduit(KiraTalents.ReactiveTailoring, KiraTalents.VectorForce, KiraPath9To1),
            new EmblemConduit(KiraTalents.DoubleTouch, KiraTalents.TrackSpeed, KiraPath9To1, mirrorX: true),
            new EmblemConduit(KiraTalents.ReactiveTailoring, KiraTalents.PerfectKillGeometry, KiraPath9To12),
            new EmblemConduit(KiraTalents.DoubleTouch, KiraTalents.StrayCatVacuum, KiraPath9To12, mirrorX: true),
            new EmblemConduit(KiraTalents.VectorForce, KiraTalents.TrackSpeed, KiraPath1To5),
            new EmblemConduit(KiraTalents.VectorForce, KiraTalents.BubbleLongevity, KiraPath1To2),
            new EmblemConduit(KiraTalents.TrackSpeed, KiraTalents.PinballMomentum, KiraPath1To2, mirrorX: true),
            new EmblemConduit(KiraTalents.BubbleLongevity, KiraTalents.PinballMomentum, KiraPath2To6),
            new EmblemConduit(KiraTalents.BubbleLongevity, KiraTalents.QuickTouch, KiraPath2To3),
            new EmblemConduit(KiraTalents.PinballMomentum, KiraTalents.QuietLifeStride, KiraPath2To3, mirrorX: true),
            new EmblemConduit(KiraTalents.QuickTouch, KiraTalents.QuietLifeStride, KiraPath3To7),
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
                KiraTalents.CoinVelocity => "Начальная скорость монеты",
                KiraTalents.VectorForce => "Векторный импульс",
                KiraTalents.BubbleLongevity => "Стойкий пузырь",
                KiraTalents.QuickTouch => "Быстрое касание",
                KiraTalents.Demolitionist => "Подрывник",
                KiraTalents.TrackSpeed => "Ходовая часть",
                KiraTalents.PinballMomentum => "Цепная инерция",
                KiraTalents.QuietLifeStride => "Поступь тихой жизни",
                KiraTalents.PocketChange => "Карманная мелочь",
                KiraTalents.ReactiveTailoring => "Безупречный крой",
                KiraTalents.HeatTrace => "Тепловой след",
                KiraTalents.DoubleTouch => "Двойное касание",
                KiraTalents.PerfectKillGeometry => "Безупречная геометрия",
                KiraTalents.StrayCatVacuum => "Вакуумный выстрел Stray Cat",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetKiraDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                KiraTalents.CoinVelocity => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/kira_w", "Монета в 100 иен")
                    .Summary("Ускоряет полёт брошенной монеты и увеличивает дальность броска.")
                    .TalentPoints("white", "НАЧАЛЬНАЯ СКОРОСТЬ МОНЕТЫ", "Hud/kira_w",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusCoinSpeed, "0")} к скорости полёта монеты.",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusCoinRange, "0")} к дальности применения W.")
                    .ToString(),

                KiraTalents.VectorForce => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary("Усиливает направленную ударную волну при подрыве мин и зарядов.")
                    .TalentPoints("white", "ВЕКТОРНЫЙ ИМПУЛЬС", "Hud/kira_d",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusVectorDistance, "0")} к дальности векторного отбрасывания врагов.",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusVectorDistance, "0")} к дальности взрывного прыжка Киры.")
                    .ToString(),

                KiraTalents.BubbleLongevity => DescriptionBlocks.Create()
                    .AbilityIcon("E", "Hud/kira_e", "Stray Cat: Воздушная бомба")
                    .Summary("Воздушные пузыри дольше удерживают зоны и летят дальше.")
                    .TalentPoints("white", "СТОЙКИЙ ПУЗЫРЬ", "Hud/kira_e",
                        $"+{DescriptionBlocks.Sec(KiraTalents.BonusBubbleHoverSeconds, "0.#")} к времени парения воздушного пузыря.",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusBubbleRange, "0")} к дальности применения E.")
                    .ToString(),

                KiraTalents.QuickTouch => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .Summary($"Сокращает перезарядку касания Q на {DescriptionBlocks.Val(DescriptionBlocks.Sec(KiraTalents.QuickTouchCooldownReduction, "0.#"))}.")
                    .ToString(),

                KiraTalents.Demolitionist => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary("Усиливает подрыв заминированных разрушаемых объектов карты.")
                    .TalentPoints("white", "ПОДРЫВНИК", "Hud/kira_d",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusPropBlastRadius, "0")} к радиусу взрыва заминированного объекта.",
                        $"+{DescriptionBlocks.Num(KiraTalents.BonusPropDamageIntScale, "0.##")} × ИНТ к урону взрыва объекта.")
                    .ToString(),

                KiraTalents.TrackSpeed => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/kira_f", "Sheer Heart Attack")
                    .Summary($"Увеличивает скорость передвижения Sheer Heart Attack на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(KiraTalents.BonusShaMoveSpeed, "0")}")} в обычном режиме и при погоне по «Тепловой метке».")
                    .ToString(),

                KiraTalents.PinballMomentum => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .Summary($"Увеличивает бонус к урону за каждое звено цепного рикошета мин на {DescriptionBlocks.Val($"+{DescriptionBlocks.Num(KiraTalents.BonusChainPercent, "0")}%")} {DescriptionBlocks.Muted("(с 15% до 25% за звено)")}.")
                    .ToString(),

                KiraTalents.QuietLifeStride => DescriptionBlocks.Create()
                    .Summary("Укрепляет выносливость и шаг Киры в затяжной дуэли.")
                    .TalentPoints("white", "ПОСТУПЬ ТИХОЙ ЖИЗНИ", "Hud/kira_portrait",
                        $"+{DescriptionBlocks.Num(KiraTalents.QuietLifeBonusHealth, "0")} к максимальному здоровью.",
                        $"+{DescriptionBlocks.Num(KiraTalents.QuietLifeBonusMoveSpeed, "0")} к скорости передвижения.")
                    .ToString(),

                KiraTalents.PocketChange => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/kira_w", "Монета в 100 иен")
                    .Summary("Даёт запасную монету и позволяет мгновенно подрывать рикошеты от стен.")
                    .TalentPoints("yellow", "КАРМАННАЯ МЕЛОЧЬ", "Hud/kira_w",
                        $"+{KiraTalents.PocketChangeExtraCharges} к максимуму зарядов монеты W.",
                        "Отскок монеты от стены или здания взводит её мгновенно без задержки 0.30 с.")
                    .ToString(),

                KiraTalents.ReactiveTailoring => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .Summary("Превращает взрывной прыжок на собственной мине в стремительный манёвр сближения или отхода.")
                    .TalentPoints("yellow", "БЕЗУПРЕЧНЫЙ КРОЙ", "Hud/kira_d",
                        $"Взрывной прыжок D сокращает текущую перезарядку Q на {DescriptionBlocks.Sec(KiraTalents.BlastJumpQCooldownRefund, "0.#")}.",
                        $"Даёт +{DescriptionBlocks.Num(KiraTalents.TailoredStrideSpeedPercent, "0")}% к скорости передвижения на {DescriptionBlocks.Sec(KiraTalents.TailoredStrideDuration, "0.#")}.")
                    .ToString(),

                KiraTalents.HeatTrace => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("F", "Hud/kira_f", "Sheer Heart Attack")
                    .Summary("Цепные подрывы мин надолго удерживают «Тепловую метку» и ускоряют натиск Sheer Heart Attack.")
                    .TalentPoints("yellow", "ТЕПЛОВОЙ СЛЕД", "Hud/kira_f",
                        $"Начиная со 2-го звена цепного рикошета, длительность «Тепловой метки» на цели продлевается на +{DescriptionBlocks.Sec(KiraTalents.HeatTraceBonusDuration, "0.#")}.",
                        $"Каждое такое звено ускоряет повторный взвод активной Sheer Heart Attack на {DescriptionBlocks.Sec(KiraTalents.HeatTraceRearmRefund, "0.#")}.")
                    .Note("«Тепловая метка» служит ориентиром наведения и усиления взрыва F и не наносит периодического урона.")
                    .ToString(),

                KiraTalents.DoubleTouch => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/kira_q", "Первая бомба: Касание")
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("R", "Hud/kira_r", "Шквал Killer Queen")
                    .Summary("Позволяет перехватывать подброшенных врагов в воздухе с удвоенной закладкой зарядов.")
                    .TalentPoints("yellow", "ДВОЙНОЕ КАСАНИЕ", "Hud/kira_q",
                        "Попадание Q по врагу, летящему от векторного взрыва D или завершающего удара R, накладывает +1 дополнительный заряд «Первой бомбы».",
                        "Касание в воздухе не гасит импульс отбрасывания, сохраняя полёт цели к следующей мине.")
                    .ToString(),

                KiraTalents.PerfectKillGeometry => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("W", "Hud/kira_w", "Монета в 100 иен")
                    .Summary("Вознаграждает точный расчёт углов рикошета мгновенным возвратом монет и готовности детонатора.")
                    .TalentPoints("red", "БЕЗУПРЕЧНАЯ ГЕОМЕТРИЯ", "Hud/kira_d",
                        "Столкновение отброшенного врага со 2-й и каждой следующей миной в цепи возвращает 1 заряд монеты W.",
                        "Мгновенно сбрасывает перезарядку детонатора D для немедленного продолжения серии.",
                        $"Срабатывает до {KiraTalents.MaxGeometryRefundsPerChain} раз за одну непрерывную цепь подрывов.")
                    .ToString(),

                KiraTalents.StrayCatVacuum => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/kira_d", "Детонатор")
                    .AbilityIcon("E", "Hud/kira_e", "Stray Cat: Воздушная бомба")
                    .Summary("Превращает парящие пузыри Stray Cat в скоростные вакуумные снаряды дальнего перехвата.")
                    .TalentPoints("red", "ВАКУУМНЫЙ ВЫСТРЕЛ STRAY CAT", "Hud/kira_e",
                        $"Направленный взрыв D, проведённый сквозь пузырь E, запускает его по вектору со скоростью {DescriptionBlocks.Num(KiraTalents.VacuumShotSpeed, "0")}.",
                        $"Вакуумный пузырь захватывает первого поражённого врага, проносит его на {DescriptionBlocks.Num(KiraTalents.VacuumCarryDistance, "0")} и детонирует повторно через {DescriptionBlocks.Sec(KiraTalents.VacuumSecondBlastDelay, "0.##")}.")
                    .ToString(),

                _ => null,
            };
            return desc != null;
        }
    }
}
