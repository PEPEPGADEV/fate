using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public static partial class TalentVisual
    {
        const float ZenitsuBoltAspect = 1.48f;
        const float ZenitsuBoltCenterY = 0.500f;

        // Pure classic 7-vertex lightning bolt (Left Bolt, mirrored across x = 0.5 for Right Bolt).
        static readonly Vector2 ZenitsuTL = new Vector2(0.135f, 0.068f);
        static readonly Vector2 ZenitsuTR = new Vector2(0.271f, 0.068f);
        static readonly Vector2 ZenitsuNL = new Vector2(0.261f, 0.436f);
        static readonly Vector2 ZenitsuOL = new Vector2(0.151f, 0.456f);
        static readonly Vector2 ZenitsuOR = new Vector2(0.435f, 0.542f);
        static readonly Vector2 ZenitsuNR = new Vector2(0.323f, 0.566f);
        static readonly Vector2 ZenitsuTipPt = new Vector2(0.437f, 0.934f);

        // Exact collinear split vertices partitioning the pure lightning bolt with zero gaps or seam drift.
        static readonly Vector2 ZenitsuL1 = Vector2.Lerp(ZenitsuTL, ZenitsuNL, 0.34f);
        static readonly Vector2 ZenitsuR1 = Vector2.Lerp(ZenitsuTR, ZenitsuOR, 0.28f);
        static readonly Vector2 ZenitsuL2 = Vector2.Lerp(ZenitsuTL, ZenitsuNL, 0.68f);
        static readonly Vector2 ZenitsuR2 = Vector2.Lerp(ZenitsuTR, ZenitsuOR, 0.56f);
        static readonly Vector2 ZenitsuR3 = Vector2.Lerp(ZenitsuTR, ZenitsuOR, 0.81f);
        static readonly Vector2 ZenitsuSL1 = Vector2.Lerp(ZenitsuOL, ZenitsuTipPt, 0.33f);
        static readonly Vector2 ZenitsuSL2 = Vector2.Lerp(ZenitsuOL, ZenitsuTipPt, 0.56f);
        static readonly Vector2 ZenitsuSR2 = Vector2.Lerp(ZenitsuNR, ZenitsuTipPt, 0.30f);

        // Unified seamless bolt silhouette for idle/preview fill and electric storm-cyan outer aura.
        static readonly Vector2[] ZenitsuBoltUnifiedLeft =
        {
            ZenitsuTL, ZenitsuTR, ZenitsuOR, ZenitsuNR, ZenitsuTipPt, ZenitsuOL, ZenitsuNL,
        };

        // Four abutting White segments inside Left Bolt (0..2 upper blade, 3 lower neck); Right Bolt (4..7) mirrors X.
        static readonly Vector2[][] ZenitsuWhiteSegsLeft =
        {
            new[] { ZenitsuTL, ZenitsuTR, ZenitsuR1, ZenitsuL1 },
            new[] { ZenitsuL1, ZenitsuR1, ZenitsuR2, ZenitsuL2 },
            new[] { ZenitsuL2, ZenitsuR2, ZenitsuR3, ZenitsuNL },
            new[] { ZenitsuSL1, ZenitsuNR, ZenitsuSR2, ZenitsuSL2 },
        };

        // Two abutting Yellow wings across the wide central Z-step (8 outer peak, 9 inner peak; 10/11 mirror X).
        static readonly Vector2[] ZenitsuYellowOuterLeft = { ZenitsuOL, ZenitsuNL, ZenitsuNR, ZenitsuSL1 };
        static readonly Vector2[] ZenitsuYellowInnerLeft = { ZenitsuNL, ZenitsuR3, ZenitsuOR, ZenitsuNR };

        // Piercing Red capstone tip (12 left, 13 right).
        static readonly Vector2[] ZenitsuTipLeft = { ZenitsuSL2, ZenitsuSR2, ZenitsuTipPt };

        // Thunder Breathing palette: iconic golden lightning bolts in an electric sky-cyan storm halo,
        // igniting to white-hot plasma (White), rich solar gold (Yellow), and crimson thunder (Red).
        static readonly Color ZenitsuBoltBase = new Color(0.92f, 0.78f, 0.22f, 1.00f);
        static readonly Color ZenitsuBoltIdleRim = new Color(1.00f, 0.96f, 0.72f, 0.45f);
        static readonly Color ZenitsuShaftHover = new Color(1.00f, 0.94f, 0.58f, 1.00f);
        static readonly Color ZenitsuShaftUnlocked = new Color(0.93f, 0.98f, 1.00f, 1.00f);
        static readonly Color ZenitsuWingHover = new Color(1.00f, 0.92f, 0.50f, 1.00f);
        static readonly Color ZenitsuWingUnlocked = new Color(0.94f, 0.72f, 0.14f, 1.00f);
        static readonly Color ZenitsuTipHover = new Color(0.98f, 0.42f, 0.34f, 1.00f);
        static readonly Color ZenitsuTipUnlocked = new Color(0.92f, 0.22f, 0.26f, 1.00f);
        static readonly Color ZenitsuTipExcluded = new Color(0.22f, 0.19f, 0.14f, 1.00f);
        static readonly Color ZenitsuTipExcludedHover = new Color(0.32f, 0.26f, 0.22f, 1.00f);
        static readonly Color ZenitsuRejectTint = new Color(0.92f, 0.24f, 0.26f, 1.00f);

        static readonly Color ZenitsuStormCyan = new Color(0.24f, 0.74f, 1.00f, 1.00f);
        static readonly Color ZenitsuGlowPlasma = new Color(0.76f, 0.95f, 1.00f, 1.00f);
        static readonly Color ZenitsuGlowGold = new Color(1.00f, 0.78f, 0.16f, 1.00f);
        static readonly Color ZenitsuGlowCrimson = new Color(0.96f, 0.22f, 0.24f, 1.00f);

        // Post-factum lightning conduits traced down each bolt + an electric spark arc bridging the two Z-cores.
        static readonly Vector2[] ZenitsuPath0To1 = { new Vector2(0.225f, 0.138f), new Vector2(0.269f, 0.264f) };
        static readonly Vector2[] ZenitsuPath1To2 = { new Vector2(0.269f, 0.264f), new Vector2(0.313f, 0.388f) };
        static readonly Vector2[] ZenitsuPath2To8 = { new Vector2(0.313f, 0.388f), new Vector2(0.269f, 0.456f), new Vector2(0.239f, 0.512f) };
        static readonly Vector2[] ZenitsuPath2To9 = { new Vector2(0.313f, 0.388f), new Vector2(0.345f, 0.450f), new Vector2(0.361f, 0.506f) };
        static readonly Vector2[] ZenitsuPath8To9 = { new Vector2(0.239f, 0.512f), new Vector2(0.300f, 0.509f), new Vector2(0.361f, 0.506f) };
        static readonly Vector2[] ZenitsuPath8To3 = { new Vector2(0.239f, 0.512f), new Vector2(0.274f, 0.574f), new Vector2(0.307f, 0.630f) };
        static readonly Vector2[] ZenitsuPath9To3 = { new Vector2(0.361f, 0.506f), new Vector2(0.334f, 0.570f), new Vector2(0.307f, 0.630f) };
        static readonly Vector2[] ZenitsuPath3To12 = { new Vector2(0.307f, 0.630f), new Vector2(0.361f, 0.766f) };
        static readonly Vector2[] ZenitsuPath9To10 =
        {
            new Vector2(0.361f, 0.506f), new Vector2(0.455f, 0.532f),
            new Vector2(0.500f, 0.494f),
            new Vector2(0.545f, 0.532f), new Vector2(0.639f, 0.506f),
        };

        static readonly EmblemConduit[] ZenitsuConduits =
        {
            // Left lightning bolt
            new EmblemConduit(0, 1, ZenitsuPath0To1),
            new EmblemConduit(1, 2, ZenitsuPath1To2),
            new EmblemConduit(2, 8, ZenitsuPath2To8),
            new EmblemConduit(2, 9, ZenitsuPath2To9),
            new EmblemConduit(8, 9, ZenitsuPath8To9),
            new EmblemConduit(8, 3, ZenitsuPath8To3),
            new EmblemConduit(9, 3, ZenitsuPath9To3),
            new EmblemConduit(3, 12, ZenitsuPath3To12),
            // Right lightning bolt (mirrored)
            new EmblemConduit(4, 5, ZenitsuPath0To1, mirrorX: true),
            new EmblemConduit(5, 6, ZenitsuPath1To2, mirrorX: true),
            new EmblemConduit(6, 11, ZenitsuPath2To8, mirrorX: true),
            new EmblemConduit(6, 10, ZenitsuPath2To9, mirrorX: true),
            new EmblemConduit(11, 10, ZenitsuPath8To9, mirrorX: true),
            new EmblemConduit(11, 7, ZenitsuPath8To3, mirrorX: true),
            new EmblemConduit(10, 7, ZenitsuPath9To3, mirrorX: true),
            new EmblemConduit(7, 13, ZenitsuPath3To12, mirrorX: true),
            // Electric spark arc jumping across the central gap between Left & Right Z-cores
            new EmblemConduit(9, 10, ZenitsuPath9To10),
        };

        static EmblemSpace ZenitsuSpace(float stageW, float stageH)
        {
            float unit = Mathf.Min(stageH * 0.92f, (stageW * 0.92f) / ZenitsuBoltAspect);
            return new EmblemSpace(stageW, stageH, unit * ZenitsuBoltAspect, unit, ZenitsuBoltCenterY, 414f);
        }

        static int HitTestZenitsuEmblem(Rect rect, Vector2 localPos)
        {
            if (rect.width <= 4f || rect.height <= 4f) return -1;
            var p = ZenitsuSpace(rect.width, rect.height).Unmap(localPos);
            if (p.x < 0.05f || p.x > 0.95f || p.y < 0.03f || p.y > 0.97f) return -1;

            bool right = p.x >= 0.500f;

            // Exact polygon containment first (prevents margin bleed across abutting internal seams).
            if (PointInPolygon(p, ZenitsuTipLeft, right))
                return right ? ZenitsuTalents.EndlessThunder : ZenitsuTalents.ThunderRetaliation;
            if (PointInPolygon(p, ZenitsuYellowOuterLeft, right))
                return right ? ZenitsuTalents.RicochetFlash : ZenitsuTalents.OverchargedMarks;
            if (PointInPolygon(p, ZenitsuYellowInnerLeft, right))
                return right ? ZenitsuTalents.ThunderBreathing : ZenitsuTalents.LightningForm;
            for (int k = 0; k < ZenitsuWhiteSegsLeft.Length; k++)
                if (PointInPolygon(p, ZenitsuWhiteSegsLeft[k], right))
                    return right ? 4 + k : k;

            // Slight outer edge forgiveness for sharp corners & piercing tips.
            if (PointInPolygonOrNear(p, ZenitsuTipLeft, right, 0.008f, ZenitsuBoltAspect))
                return right ? ZenitsuTalents.EndlessThunder : ZenitsuTalents.ThunderRetaliation;
            if (PointInPolygonOrNear(p, ZenitsuYellowOuterLeft, right, 0.007f, ZenitsuBoltAspect))
                return right ? ZenitsuTalents.RicochetFlash : ZenitsuTalents.OverchargedMarks;
            if (PointInPolygonOrNear(p, ZenitsuYellowInnerLeft, right, 0.007f, ZenitsuBoltAspect))
                return right ? ZenitsuTalents.ThunderBreathing : ZenitsuTalents.LightningForm;
            for (int k = 0; k < ZenitsuWhiteSegsLeft.Length; k++)
                if (PointInPolygonOrNear(p, ZenitsuWhiteSegsLeft[k], right, 0.007f, ZenitsuBoltAspect))
                    return right ? 4 + k : k;

            return HitTestNearestAnchor(p, TalentCatalog.ZenitsuTree, 0.025f, ZenitsuBoltAspect);
        }

        static void DrawZenitsuEmblemStage(
            Painter2D p, Rect rect, IReadOnlyList<TalentNodeDef> tree,
            ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex)
        {
            var space = ZenitsuSpace(rect.width, rect.height);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            var states = new EmblemPartState[TalentCatalog.TotalCount];
            for (int i = 0; i < states.Length; i++)
                states[i] = new EmblemPartState(Loadouts.Zenitsu, mask, availMask, i, hoveredNodeIndex, rejectedNodeIndex);

            // 1. Unified electric sky-cyan storm aura behind both bolts + active per-part radiance.
            DrawEmblemPolygonGlow(p, space, ZenitsuBoltUnifiedLeft, false, 1.25f, ZenitsuStormCyan);
            DrawEmblemPolygonGlow(p, space, ZenitsuBoltUnifiedLeft, true, 1.25f, ZenitsuStormCyan);

            for (int i = 0; i < 8; i++)
                DrawZenitsuActiveGlow(p, space, ZenitsuWhiteSegsLeft[i & 3], mirrorX: i >= 4, TalentTier.White, states[i]);
            DrawZenitsuActiveGlow(p, space, ZenitsuYellowOuterLeft, false, TalentTier.Yellow, states[8]);
            DrawZenitsuActiveGlow(p, space, ZenitsuYellowInnerLeft, false, TalentTier.Yellow, states[9]);
            DrawZenitsuActiveGlow(p, space, ZenitsuYellowInnerLeft, true, TalentTier.Yellow, states[10]);
            DrawZenitsuActiveGlow(p, space, ZenitsuYellowOuterLeft, true, TalentTier.Yellow, states[11]);
            DrawZenitsuActiveGlow(p, space, ZenitsuTipLeft, false, TalentTier.Red, states[12]);
            DrawZenitsuActiveGlow(p, space, ZenitsuTipLeft, true, TalentTier.Red, states[13]);

            // 2. Seamless pure golden lightning bolts (zero internal cracks in idle/preview).
            FillEmblemPolygon(p, space, ZenitsuBoltUnifiedLeft, false, ZenitsuBoltBase);
            FillEmblemPolygon(p, space, ZenitsuBoltUnifiedLeft, true, ZenitsuBoltBase);
            StrokeEmblemPolygon(p, space, ZenitsuBoltUnifiedLeft, false, ZenitsuBoltIdleRim, 1.4f * space.ScaleNorm);
            StrokeEmblemPolygon(p, space, ZenitsuBoltUnifiedLeft, true, ZenitsuBoltIdleRim, 1.4f * space.ScaleNorm);

            // 3. Active overlays (unlocked/excluded first, hovered/rejected on top for crisp rims).
            for (int pass = 0; pass < 2; pass++)
            {
                bool focusPass = pass == 1;
                for (int i = 0; i < 8; i++)
                    DrawZenitsuShaftOverlay(p, space, ZenitsuWhiteSegsLeft[i & 3], mirrorX: i >= 4, states[i], focusPass);
                DrawZenitsuWingOverlay(p, space, ZenitsuYellowOuterLeft, false, states[8], focusPass);
                DrawZenitsuWingOverlay(p, space, ZenitsuYellowInnerLeft, false, states[9], focusPass);
                DrawZenitsuWingOverlay(p, space, ZenitsuYellowInnerLeft, true, states[10], focusPass);
                DrawZenitsuWingOverlay(p, space, ZenitsuYellowOuterLeft, true, states[11], focusPass);
                DrawZenitsuTipOverlay(p, space, false, states[12], focusPass);
                DrawZenitsuTipOverlay(p, space, true, states[13], focusPass);
            }

            // 4. Post-factum lightning conduits & concentric diamond gem markers.
            if (tree != null && tree.Count > 0)
            {
                DrawEmblemConduits(p, space, Loadouts.Zenitsu, ZenitsuConduits, tree, mask, hoveredNodeIndex, contrastWhite: true);
                DrawEmblemGemMarkers(p, space, Loadouts.Zenitsu, tree, mask, availMask, hoveredNodeIndex, rejectedNodeIndex, backingExtra: 2.0f, backingAlpha: 0.86f);
            }
        }

        static void DrawZenitsuActiveGlow(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, TalentTier tier, EmblemPartState s)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            if (s.Excluded && !s.Hovered && !s.Rejected) return;
            Color tint = s.Rejected ? ZenitsuGlowCrimson
                : tier == TalentTier.Red ? ZenitsuGlowCrimson
                : tier == TalentTier.Yellow ? ZenitsuGlowGold
                : ZenitsuGlowPlasma;
            float boost = s.Rejected ? 1.85f
                : s.Excluded ? 0.35f
                : s.Hovered ? 1.85f
                : tier == TalentTier.White ? 1.40f
                : 1.55f;
            DrawEmblemPolygonGlow(p, space, poly, mirrorX, boost, tint);
        }

        static void DrawZenitsuShaftOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? ZenitsuRejectTint
                : s.Unlocked ? ZenitsuShaftUnlocked
                : ZenitsuShaftHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.44f, 0.98f)
                : s.Unlocked ? new Color(0.28f, 0.76f, 1.00f, s.Hovered ? 0.98f : 0.90f)
                : new Color(1.00f, 0.99f, 0.86f, 0.98f);
            float rw = (isFocus ? 2.3f : 1.5f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, mirrorX, rim, rw);
        }

        static void DrawZenitsuWingOverlay(Painter2D p, in EmblemSpace space, Vector2[] poly, bool mirrorX, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? ZenitsuRejectTint
                : s.Unlocked ? ZenitsuWingUnlocked
                : ZenitsuWingHover;
            FillEmblemPolygon(p, space, poly, mirrorX, fill);

            Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.44f, 0.98f)
                : s.Hovered ? new Color(1.00f, 0.98f, 0.78f, 0.98f)
                : new Color(1.00f, 0.94f, 0.64f, 0.88f);
            float rw = (isFocus ? 2.3f : 1.6f) * space.ScaleNorm;
            StrokeEmblemPolygon(p, space, poly, mirrorX, rim, rw);
        }

        static void DrawZenitsuTipOverlay(Painter2D p, in EmblemSpace space, bool mirrorX, EmblemPartState s, bool focusPass)
        {
            if (!s.Rejected && !s.Excluded && !s.Unlocked && !s.Hovered) return;
            bool isFocus = s.Hovered || s.Rejected;
            if (isFocus != focusPass) return;

            Color fill = s.Rejected ? ZenitsuRejectTint
                : s.Excluded ? (s.Hovered ? ZenitsuTipExcludedHover : ZenitsuTipExcluded)
                : s.Unlocked ? ZenitsuTipUnlocked
                : ZenitsuTipHover;
            FillEmblemPolygon(p, space, ZenitsuTipLeft, mirrorX, fill);

            if (s.Hovered || s.Unlocked || s.Rejected)
            {
                Color rim = s.Rejected ? new Color(1.00f, 0.46f, 0.46f, 0.98f)
                    : s.Excluded ? new Color(0.70f, 0.40f, 0.42f, 0.60f)
                    : s.Hovered ? new Color(1.00f, 0.86f, 0.78f, 0.96f)
                    : new Color(1.00f, 0.66f, 0.64f, 0.88f);
                float rw = (isFocus ? 2.2f : 1.6f) * space.ScaleNorm;
                StrokeEmblemPolygon(p, space, ZenitsuTipLeft, mirrorX, rim, rw);
            }
        }

        static bool TryGetZenitsuTitle(TalentNodeDef node, out string title)
        {
            title = node.Index switch
            {
                ZenitsuTalents.LightningAgility => "Молниеносная ловкость",
                ZenitsuTalents.StormFortitude => "Грозовая стойкость",
                ZenitsuTalents.GaleStep => "Порыв ветра",
                ZenitsuTalents.ThunderclapFinisher => "Усиленное добивание",
                ZenitsuTalents.ThunderCapacity => "Ёмкость грома",
                ZenitsuTalents.FirstFormFlash => "Первый стиль: Быстрый разряд",
                ZenitsuTalents.ZigzagSurge => "Раскат зигзага",
                ZenitsuTalents.TempestWrath => "Гнев бури",
                ZenitsuTalents.OverchargedMarks => "Перегрузка меток",
                ZenitsuTalents.LightningForm => "Форма молнии",
                ZenitsuTalents.ThunderBreathing => "Дыхание грома",
                ZenitsuTalents.RicochetFlash => "Отражённая вспышка",
                ZenitsuTalents.ThunderRetaliation => "Громовой отпор",
                ZenitsuTalents.EndlessThunder => "Бесконечный гром",
                _ => null,
            };
            return title != null;
        }

        static bool TryGetZenitsuDescription(TalentNodeDef node, out string desc)
        {
            desc = node.Index switch
            {
                ZenitsuTalents.LightningAgility => DescriptionBlocks.Create()
                    .Summary("Повышает базовую Ловкость Зеницу.")
                    .Stat("Ловкость", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.LightningAgilityBonus, "0")}")} {DescriptionBlocks.Muted("(62 → 66)")}")
                    .ToString(),
                ZenitsuTalents.StormFortitude => DescriptionBlocks.Create()
                    .Summary("Повышает максимальный запас здоровья.")
                    .Stat("Макс. здоровье", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.StormFortitudeMaxHealthBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2300)")}")
                    .ToString(),
                ZenitsuTalents.GaleStep => DescriptionBlocks.Create()
                    .Summary("Повышает скорость передвижения и ускоряет ручную зарядку способностей Q, W, E, R, T и F.")
                    .Stat("Скорость передвижения", $"{DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.GaleStepMoveSpeedBonus, "0")}")} {DescriptionBlocks.Muted("(350 → 385)")}")
                    .Stat("Скорость зарядки", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.GaleStepCastRateBonus * 100f, "0")}%")} {DescriptionBlocks.Muted("Q, W, E, R, T, F")}")
                    .ToString(),
                ZenitsuTalents.ThunderclapFinisher => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Усиливает урон от взрыва меток «Громового добивания» (D).")
                    .Stat("Урон метки", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ZenitsuTalents.FinisherDamageBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(1.3125 → 1.5625 × ЛОВ · маг.)")}")
                    .ToString(),
                ZenitsuTalents.ThunderCapacity => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Увеличивает предельный запас заряда и базовый заряд от активного «Громового добивания» (D).")
                    .Stat("Макс. запас заряда", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.CapacityMaxChargeBonus, "0")}")} {DescriptionBlocks.Muted("(10 → 12)")}")
                    .Stat("Заряд от D", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.CapacityGainBonus, "0")}")} {DescriptionBlocks.Muted("(3 → 4)")}")
                    .Note("Складывается с зарядом от лечения в «Дыхании грома»; в «Бесконечном громе» раунд начинается с 12 ед. заряда.")
                    .ToString(),
                ZenitsuTalents.FirstFormFlash => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/zenitsu_q", "Громовой рывок")
                    .AbilityIcon("E", "Hud/zenitsu_e", "Громовой подброс")
                    .Summary("Сокращает перезарядку и увеличивает дальность рывков Q и E.")
                    .Stat("Перезарядка Q и E", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.FirstFormCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(20 → 17.5\u00A0с)")}")
                    .Stat("Дальность рывка", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.FirstFormDashRangeBonus, "0")}")} {DescriptionBlocks.Muted("(1200 → 1400)")}")
                    .ToString(),
                ZenitsuTalents.ZigzagSurge => DescriptionBlocks.Create()
                    .AbilityIcon("W", "Hud/zenitsu_w", "Громовой зигзаг")
                    .Summary("Сокращает перезарядку «Громового зигзага» (W), увеличивает его дальность и урон за каждый прыжок.")
                    .Stat("Перезарядка W", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.ZigzagCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(20 → 17.5\u00A0с)")}")
                    .Stat("Макс. дальность", $"{DescriptionBlocks.Val($"+{DescriptionBlocks.Num(ZenitsuTalents.ZigzagRangeBonus, "0")}")} {DescriptionBlocks.Muted("(2000 → 2250)")}")
                    .Stat("Бонус за прыжок", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ZenitsuTalents.ZigzagDamagePerJumpBonus, "0.##")} × ЛОВ")} {DescriptionBlocks.Muted("(0.2 → 0.25 × ЛОВ)")}")
                    .ToString(),
                ZenitsuTalents.TempestWrath => DescriptionBlocks.Create()
                    .AbilityIcon("R", "Hud/zenitsu_r", "Громовой запуск")
                    .AbilityIcon("T", "Hud/zenitsu_t", "Громовой танец")
                    .AbilityIcon("F", "Hud/zenitsu_f", "Божественная скорость")
                    .Summary("Сокращает перезарядку R, T и F и усиливает финальные рывки R и T.")
                    .Stat("Перезарядка R и T", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.TempestRTCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(30 → 25\u00A0с)")}")
                    .Stat("Перезарядка F", $"{DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.TempestFCooldownReduction, "0.#")}")} {DescriptionBlocks.Muted("(75 → 65\u00A0с)")}")
                    .Stat("Финальные рывки R и T", $"{DescriptionBlocks.Accent($"+{DescriptionBlocks.Num(ZenitsuTalents.TempestFinalDamageBonus, "0.####")} × ЛОВ")} {DescriptionBlocks.Muted("к урону финального рывка")}")
                    .ToString(),
                ZenitsuTalents.OverchargedMarks => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Взрывы меток D возвращают заряд, а все заряжаемые способности быстрее достигают максимума.")
                    .TalentPoints("yellow", "ПЕРЕГРУЗКА ЗАРЯДА", "Hud/zenitsu_d",
                        $"Каждый взрыв метки D возвращает {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.MarkBurstChargeGain, "0.#")}")} заряда в запас D.",
                        $"Снижает требуемый заряд всех способностей на {DescriptionBlocks.Val("25%")}: Q/W/E {DescriptionBlocks.Muted("3 → 2.25")}, R/T {DescriptionBlocks.Muted("6 → 4.5")}, F {DescriptionBlocks.Muted("10 → 7.5")}, порог метки D {DescriptionBlocks.Muted("1 → 0.75")}.")
                    .ToString(),
                ZenitsuTalents.LightningForm => DescriptionBlocks.Create()
                    .AbilityIcon("Q", "Hud/zenitsu_q", "Громовой рывок")
                    .AbilityIcon("W", "Hud/zenitsu_w", "Громовой зигзаг")
                    .AbilityIcon("E", "Hud/zenitsu_e", "Громовой подброс")
                    .AbilityIcon("R", "Hud/zenitsu_r", "Громовой запуск")
                    .AbilityIcon("T", "Hud/zenitsu_t", "Громовой танец")
                    .AbilityIcon("F", "Hud/zenitsu_f", "Божественная скорость")
                    .Summary("Наделяет рывки Зеницу силой молнии: чистый урон на полном заряде и проход сквозь препятствия.")
                    .TalentPoints("yellow", "ФОРМА МОЛНИИ", null,
                        $"{DescriptionBlocks.Accent("Чистый урон:")} при полном заряде способности Q, W, E {DescriptionBlocks.Muted("(включая приземление)")}, R, T и F наносят чистый урон вместо магического.",
                        $"{DescriptionBlocks.Val("Сквозь препятствия:")} рывки Q, W, E, R, T и F свободно проходят сквозь стены, здания и возвышенности на любом заряде.")
                    .ToString(),
                ZenitsuTalents.ThunderBreathing => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Превращает «Громовое добивание» (D) в повторяемое восстановление здоровья и заряда.")
                    .TalentPoints("yellow", "ДЫХАНИЕ ГРОМА (D)", "Hud/zenitsu_d",
                        $"Снимает ограничение «раз за раунд» и задаёт перезарядку {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.BreathCooldown, "0"))}.",
                        $"Длительность подготовки растёт от потерянного здоровья {DescriptionBlocks.Muted("(0.4–10\u00A0с, до 1000 HP)")}: восстанавливает {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.BreathHealPerSecond, "0")} HP/с")} и даёт {DescriptionBlocks.Val("+1")} заряд за каждые {DescriptionBlocks.Val($"{DescriptionBlocks.Num(ZenitsuTalents.BreathHpPerCharge, "0")} HP")}.",
                        $"При полном завершении дополнительно даёт базовый заряд D {DescriptionBlocks.Val("+3")} {DescriptionBlocks.Muted("(+4 с «Ёмкостью грома»)")}.",
                        "Подготовку можно прервать движением, другой способностью или повторным D — накопленное лечение и заряд сохраняются (без финального бонуса), запускается перезарядка.")
                    .ToString(),
                ZenitsuTalents.RicochetFlash => DescriptionBlocks.Create()
                    .AbilityIcon("F", "Hud/zenitsu_f", "Божественная скорость")
                    .Summary("Открывает способность «Божественная скорость» (F).")
                    .TalentPoints("yellow", "F · БОЖЕСТВЕННАЯ СКОРОСТЬ", "Hud/zenitsu_f",
                        $"Перезарядка {DescriptionBlocks.Val("75\u00A0с")} · заряд до {DescriptionBlocks.Val("10")} · {DescriptionBlocks.Val("Q")} добавляет до {DescriptionBlocks.Val("10")} отрезков по {DescriptionBlocks.Val("1000")}, {DescriptionBlocks.Val("W")} запускает рывок {DescriptionBlocks.Val("LVL 3")}.",
                        $"Урон до {DescriptionBlocks.Accent("8.75 × ЛОВ")} {DescriptionBlocks.Muted("(маг.)")} · всегда накладывает метки D.")
                    .ToString(),
                ZenitsuTalents.ThunderRetaliation => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Накапливает урон обычных способностей и меток D на вражеских героях для взрывного телепорта с молнией, а также заряжается от полученного урона с защитным сбросом контроля.")
                    .TalentPoints("red", "ГРОМОВОЙ ОТПОР (D)", "Hud/zenitsu_d",
                        $"Обычные способности {DescriptionBlocks.Muted("(Q, W, E, R, T, F)")} и метки D не наносят урон вражеским героям сразу, а накапливают его на цели {DescriptionBlocks.Muted("(комбо G и предметы бьют сразу как обычно; накопление работает всегда, в том числе во время перезарядки телепорта)")}.",
                        $"Накопленный урон держится {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.RetaliationStackDecayDelay, "0"))} после последнего удара, затем спадает по {DescriptionBlocks.Accent($"−{DescriptionBlocks.Num(ZenitsuTalents.RetaliationStackDecayPctPerSec * 100f, "0")}%/с")} {DescriptionBlocks.Muted("(нельзя развеять)")}.",
                        $"Команда атаки {DescriptionBlocks.Muted("(A)")} по видимому врагу с накопленным уроном в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.RetaliationExecuteRange, "0"))} {DescriptionBlocks.Muted($"(КД {DescriptionBlocks.Sec(ZenitsuTalents.RetaliationExecuteCooldown, "0")})")} телепортирует Зеницу к цели с ударом молнии и наносит весь накопленный урон разом.",
                        $"Получение урона пополняет запас на {DescriptionBlocks.Val("+1")} заряд за каждые {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.RetaliationDamagePerCharge, "0"))} урона; при уроне на максимуме заряда {DescriptionBlocks.Muted($"(КД {DescriptionBlocks.Sec(ZenitsuTalents.RetaliationCooldown, "0")})")} применяет {DescriptionBlocks.Guard("сильное развеивание")} негативных эффектов и бьёт {DescriptionBlocks.Val(ZenitsuTalents.RetaliationLightningCount.ToString())} молниями вокруг {DescriptionBlocks.Muted($"(кольцо {DescriptionBlocks.Num(ZenitsuTalents.RetaliationRingRadius, "0")}, радиус удара 172)")}: {DescriptionBlocks.Accent("3.75 × ЛОВ")} {DescriptionBlocks.Muted("маг. урона")}.")
                    .ToString(),
                ZenitsuTalents.EndlessThunder => DescriptionBlocks.Create()
                    .AbilityIcon("D", "Hud/zenitsu_d", "Громовое добивание")
                    .Summary("Обеспечивает Зеницу постоянным запасом заряда, усиливает взрывы меток D молнией и открывает точки громового телепорта.")
                    .TalentPoints("red", "БЕСКОНЕЧНЫЙ ГРОМ (D)", "Hud/zenitsu_d",
                        $"Каждый раунд начинается с полным запасом заряда ({DescriptionBlocks.Val("10")}, или {DescriptionBlocks.Val("12")} с «Ёмкостью грома») и добавляет {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.PassiveChargePerSecond, "0.##")}/с")} к пассивному восстановлению заряда {DescriptionBlocks.Muted($"(итого +{DescriptionBlocks.Num(Core.ZenitsuD.BasePassiveChargePerSecond + ZenitsuTalents.PassiveChargePerSecond, "0.##")}/с)")}.",
                        $"При взрыве метки D по цели бьёт молния: {DescriptionBlocks.Accent($"{DescriptionBlocks.Num(ZenitsuTalents.EndlessMarkLightningMaxHpPct * 100f, "0.#")}%")} от макс. здоровья цели {DescriptionBlocks.Muted("(чист.)")}, {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.EndlessMarkLightningChargeGain, "0")}")} заряд и {DescriptionBlocks.Val($"−{DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconCooldownReductionOnMark, "0")}")} к перезарядке громового круга.",
                        $"Раз в {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconCooldown, "0"))} в радиусе {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconSpawnRadius, "0"))} вокруг Зеницу появляется круг радиусом {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconRadius, "0"))} на {DescriptionBlocks.Val(DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconDuration, "0"))} {DescriptionBlocks.Muted("(виден только Зеницу)")}.",
                        $"Клик атакой (A) по кругу {DescriptionBlocks.Muted("(переключается на ПКМ правой кнопкой по иконке D)")} в пределах {DescriptionBlocks.Val(DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconInteractRange, "0"))} от Зеницу бьёт молнией и телепортирует в выбранную точку, даёт {DescriptionBlocks.Guard($"+{DescriptionBlocks.Num(ZenitsuTalents.EndlessBeaconTeleportChargeGain, "0")}")} заряд и снижает перезарядку всех умений {DescriptionBlocks.Muted("(кроме G)")} на {DescriptionBlocks.Guard($"−{DescriptionBlocks.Sec(ZenitsuTalents.EndlessBeaconTeleportCdr, "0.#")}")}.")
                    .ToString(),
                _ => null,
            };
            return desc != null;
        }
    }
}
