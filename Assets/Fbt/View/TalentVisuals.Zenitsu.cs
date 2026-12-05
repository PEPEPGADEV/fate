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
                ZenitsuTalents.ThunderclapFinisher => "Оглушительное добивание",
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
                ZenitsuTalents.LightningAgility =>
                    $"Увеличивает ловкость Зеницу на +{ZenitsuTalents.LightningAgilityBonus:0} (57 → 69).",
                ZenitsuTalents.StormFortitude =>
                    $"Увеличивает максимальное здоровье на +{ZenitsuTalents.StormFortitudeMaxHealthBonus:0} (2000 → 2300).",
                ZenitsuTalents.GaleStep =>
                    $"Увеличивает скорость бега на +{ZenitsuTalents.GaleStepMoveSpeedBonus:0} (350 → 385) и ускоряет ручную зарядку способностей (Q, W, E, R, T, F) на +{ZenitsuTalents.GaleStepCastRateBonus * 100f:0}%.",
                ZenitsuTalents.ThunderclapFinisher =>
                    $"Усиливает взрыв меток Громового добивания (D): +{ZenitsuTalents.FinisherDamageBonus:0.##} × ЛОВ маг. урона (3 → 3.8 × ЛОВ) и +{ZenitsuTalents.FinisherStunBonus:0.##} с к оглушению (1 → 1.25 с).",
                ZenitsuTalents.ThunderCapacity =>
                    $"Увеличивает максимальный запас заряда на +{ZenitsuTalents.CapacityMaxChargeBonus:0} (10 → 12) и базовый заряд от Громового добивания (D) на +{ZenitsuTalents.CapacityGainBonus:0} (3 → 4, складывается с зарядом от лечения в «Дыхании грома»; старт с 12 в «Бесконечном громе»).",
                ZenitsuTalents.FirstFormFlash =>
                    $"Снижает перезарядку Громового рывка (Q) и Громового подброса (E) на {ZenitsuTalents.FirstFormCooldownReduction:0.#} с (15 → 12.5 с) и увеличивает дальность их рывков на +{ZenitsuTalents.FirstFormDashRangeBonus:0} (1200 → 1400).",
                ZenitsuTalents.ZigzagSurge =>
                    $"Снижает перезарядку Громового зигзага (W) на {ZenitsuTalents.ZigzagCooldownReduction:0.#} с (15 → 12.5 с), увеличивает макс. дальность на +{ZenitsuTalents.ZigzagRangeBonus:0} (2000 → 2250) и добавляет +{ZenitsuTalents.ZigzagDamagePerJumpBonus:0.##} × ЛОВ урона за каждый прыжок (1 → 1.4 × ЛОВ).",
                ZenitsuTalents.TempestWrath =>
                    $"Снижает перезарядку Громового запуска (R) и Громового танца (T) на {ZenitsuTalents.TempestRTCooldownReduction:0.#} с (30 → 25 с), Божественной скорости (F) — на {ZenitsuTalents.TempestFCooldownReduction:0.#} с (75 → 65 с), и добавляет +{ZenitsuTalents.TempestFinalDamageBonus:0.##} × ЛОВ к урону финальных рывков R и T.",
                ZenitsuTalents.OverchargedMarks =>
                    $"• Метки (D): каждый взрыв метки Громового добивания (D) даёт +{ZenitsuTalents.MarkBurstChargeGain:0.#} заряда в запас (или продлевает полёт Громового комбо (G)).\n" +
                    "• Пороги заряда: снижает требуемый заряд всех способностей на 25% (Q/W/E: 3 → 2.25, R/T: 6 → 4.5, F: 10 → 7.5, порог метки D: 1 → 0.75).",
                ZenitsuTalents.LightningForm =>
                    "• Чистый урон: способности с полным зарядом (Q, W, E вместе с приземлением, R, T, F) наносят чистый урон вместо магического.\n" +
                    "• Проход сквозь препятствия: рывки Зеницу (Q, W, E, R, T, F) свободно проходят сквозь стены, здания и возвышенности.\n" +
                    "• Защита от AoE: во время молниеносных рывков (полный заряд Q/W/E, от половины заряда R/T) по Зеницу попадают только таргетные способности.",
                ZenitsuTalents.ThunderBreathing =>
                    $"• Перезарядка (D): Громовое добивание (D) теряет ограничение «раз за раунд» и получает КД {ZenitsuTalents.BreathCooldown:0} с.\n" +
                    $"• Лечение и зарядка: время каста растёт от потерянного здоровья (до 1000 ХП / 10 с); во время каста постепенно восстанавливает {ZenitsuTalents.BreathHealPerSecond:0} ХП/с и даёт +1 заряд за каждые {ZenitsuTalents.BreathHpPerCharge:0} ХП.\n" +
                    "• Завершение и отмена: по окончании каста дополнительно даёт базовый заряд D (+3, или +4 с «Ёмкостью грома») сверх заряда от лечения. Каст можно прервать движением, другим навыком или повторным D — сохраняет накопленное лечение и заряд (без финального бонуса) и запускает КД.",
                ZenitsuTalents.RicochetFlash =>
                    "• F (Божественная скорость): открывает способность (КД 75 с) — заряд до 10 ед., Q прокладывает маршрут (до 10 отрезков по 1000), W запускает рывок LVL 3 (до 10 × ЛОВ урона, стан до 3.5 с, ставит метки D).\n" +
                    "• Векторный отскок (Q / E / R): зажатие кнопки включает векторное наведение — если первый путь упирается в стену или здание, рывок отскакивает по заданному вектору ещё на полную дальность (работает и с «Формой молнии»).\n" +
                    "• Молнии при зарядке (Q / W / E / R / F): начиная с 50% заряда каждые 0.25 с вокруг Зеницу (радиус 256) бьют разряды как в Громовом танце (T) на 0.325 × ЛОВ маг. урона со станом 0.3 с.",
                ZenitsuTalents.ThunderRetaliation =>
                    $"• Заряд от урона (D): получение урона пополняет запас заряда (+1 заряд за каждые {ZenitsuTalents.RetaliationDamagePerCharge:0} полученного урона).\n" +
                    $"• Срабатывание на максимуме (КД {ZenitsuTalents.RetaliationCooldown:0} с): получение урона на максимуме заряда (или при достижении максимума) применяет на Зеницу сильный диспел дебаффов, снимая контроль (включая оглушение от самого удара).\n" +
                    $"• Кольцо молний: вместе с диспелом вокруг Зеницу бьют {ZenitsuTalents.RetaliationLightningCount} молний (как в Громовом комбо (G)), нанося задетым врагам 5 × ЛОВ маг. урона и оглушая на 0.7 с.",
                ZenitsuTalents.EndlessThunder =>
                    "• Старт раунда (D): Зеницу начинает каждый раунд с полным запасом заряда (10, или 12 с «Ёмкостью грома»).\n" +
                    $"• Пассивное восстановление (D): запас заряда пассивно восстанавливается со скоростью +{ZenitsuTalents.PassiveChargePerSecond:0.#} заряда/с.",
                _ => null,
            };
            return desc != null;
        }
    }
}
