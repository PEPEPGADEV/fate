using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-extensible display descriptors, layout mapping, and custom emblem canvas hooks for talent trees.
    /// </summary>
    public static partial class TalentVisual
    {
        public const float DefaultWhiteNodeSize = 60f;
        public const float DefaultYellowNodeSize = 72f;
        public const float DefaultRedNodeSize = 84f;

        static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };
        static readonly Color WhiteTierColor = HudTheme.Hex(0xE8ECF4);

        static int LocalIndex(TalentNodeDef node) => node.Tier == TalentTier.White ? node.Index
            : node.Tier == TalentTier.Yellow ? node.Index - TalentCatalog.WhiteCount
            : node.Index - TalentCatalog.WhiteCount - TalentCatalog.YellowCount;

        public static string TitleOf(TalentNodeDef node, string loadout = null)
        {
            if (loadout == Loadouts.Vespa && TryGetVespaTitle(node, out var custom)) return custom;
            if (loadout == Loadouts.LiShuwen && TryGetLiShuwenTitle(node, out var liCustom)) return liCustom;
            if (loadout == Loadouts.LeiHeng && TryGetLeiHengTitle(node, out var lhCustom)) return lhCustom;
            int local = LocalIndex(node);
            string num = (uint)local < (uint)Numerals.Length ? Numerals[local] : (local + 1).ToString();
            return $"{TierName(node.Tier)} талант {num}";
        }

        public static string GlyphOf(TalentNodeDef node, string loadout = null) =>
            $"{(node.Tier == TalentTier.Yellow ? "Ж" : node.Tier == TalentTier.Red ? "К" : "Б")}{LocalIndex(node) + 1}";

        public static string TierName(TalentTier tier) =>
            tier == TalentTier.Yellow ? "Жёлтый" : tier == TalentTier.Red ? "Красный" : "Белый";

        public static string TierTag(TalentTier tier) =>
            tier == TalentTier.Yellow ? "ЖЁЛТЫЙ · МЕХАНИКА" : tier == TalentTier.Red ? "КРАСНЫЙ · КЛЮЧЕВОЙ" : "БЕЛЫЙ · МАЛЫЙ БОНУС";

        public static string CurrencyName(TalentTier tier) =>
            tier == TalentTier.Yellow ? "жёлтой валюты" : tier == TalentTier.Red ? "красной валюты" : "белой валюты";

        public static string CurrencyShort(TalentTier tier) =>
            tier == TalentTier.Yellow ? "жёлтая" : tier == TalentTier.Red ? "красная" : "белая";

        public static string DescriptionOf(TalentNodeDef node, string loadout = null)
        {
            if (loadout == Loadouts.Vespa && TryGetVespaDescription(node, out var custom)) return custom;
            if (loadout == Loadouts.LiShuwen && TryGetLiShuwenDescription(node, out var liCustom)) return liCustom;
            if (loadout == Loadouts.LeiHeng && TryGetLeiHengDescription(node, out var lhCustom)) return lhCustom;
            return node.Tier switch
            {
                TalentTier.Yellow => "Ощутимое усиление и изменение механики одного из умений героя (можно выбрать только 1 в крыле).\nЗаготовка: игровой эффект будет добавлен позже.",
                TalentTier.Red => "Ключевой талант, сильно меняющий механику умений героя (можно выбрать только 1 из 2).\nЗаготовка: игровой эффект будет добавлен позже.",
                _ => "Небольшой пассивный бонус к характеристикам героя.\nЗаготовка: игровой эффект будет добавлен позже.",
            };
        }

        public static string StageHint(string loadout = null, bool preview = false)
        {
            string action = preview ? "Наведите или нажмите ЛКМ на талант для просмотра." : "ЛКМ — изучить.";
            return loadout == Loadouts.Vespa || loadout == Loadouts.LiShuwen || loadout == Loadouts.LeiHeng
                ? $"Белые (до 8, +1 за проигранный раунд) · Жёлтые (Грааль +1, Реликвия +1; можно оба с одного крыла) · Красные (1 из 2, Реликвия). {action}"
                : $"Белые (до 8, +1 за проигранный раунд) · Жёлтые (Грааль +1, Реликвия +1; по 1 с крыла) · Красные (1 из 2, Реликвия). {action}";
        }

        public static Color TierColor(TalentTier tier) =>
            tier == TalentTier.Yellow ? HudTheme.Gold : tier == TalentTier.Red ? HudTheme.Crimson : WhiteTierColor;

        public static bool UsesCompactNodes(string loadout) =>
            loadout == Loadouts.Vespa || loadout == Loadouts.LeiHeng;

        public static bool UsesEmblemHitTest(string loadout) =>
            loadout == Loadouts.Vespa || loadout == Loadouts.LeiHeng;

        public static int HitTestCustomStage(string loadout, Rect rect, Vector2 localPos)
        {
            if (loadout == Loadouts.Vespa) return HitTestVespaEmblem(rect, localPos);
            if (loadout == Loadouts.LeiHeng) return HitTestLeiHengSword(rect, localPos);
            return -1;
        }

        public static float NodeSize(string loadout, TalentTier tier, float stageWidth, float stageHeight)
        {
            if (loadout == Loadouts.Vespa) return VespaNodeSize(tier, stageWidth, stageHeight);
            if (loadout == Loadouts.LeiHeng) return LeiHengNodeSize(tier, stageWidth, stageHeight);
            return tier == TalentTier.Yellow ? DefaultYellowNodeSize
                : tier == TalentTier.Red ? DefaultRedNodeSize
                : DefaultWhiteNodeSize;
        }

        public static Vector2 MapNodePosition(string loadout, TalentNodeDef node, float stageWidth, float stageHeight)
        {
            if (loadout == Loadouts.Vespa) return VespaMapPoint(node.LayoutX, node.LayoutY, stageWidth, stageHeight);
            if (loadout == Loadouts.LeiHeng) return LeiHengMapPoint(node.LayoutX, node.LayoutY, stageWidth, stageHeight);
            return new Vector2(node.LayoutX * stageWidth, node.LayoutY * stageHeight);
        }

        public static bool DrawCustomStage(
            Painter2D painter, Rect rect, string loadout,
            IReadOnlyList<TalentNodeDef> tree, ushort unlockedMask, ushort availableMask,
            int hoveredNodeIndex, int rejectedNodeIndex)
        {
            if (loadout == Loadouts.Vespa)
            {
                DrawVespaEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.LeiHeng)
            {
                DrawLeiHengSwordStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            return false;
        }

        readonly struct EmblemPartState
        {
            public readonly bool Unlocked;
            public readonly bool Excluded;
            public readonly bool Available;
            public readonly bool Hovered;
            public readonly bool Rejected;

            public EmblemPartState(string loadout, ushort mask, ushort availMask, int idx, int hoveredIdx, int rejectedIdx)
            {
                Unlocked = (mask & (1 << idx)) != 0;
                Excluded = !Unlocked && TalentCatalog.IsExcluded(loadout, mask, idx);
                Available = !Unlocked && !Excluded && (availMask & (1 << idx)) != 0;
                Hovered = hoveredIdx == idx;
                Rejected = rejectedIdx == idx;
            }
        }

        static void DrawEmblemGemMarker(
            Painter2D p, Vector2 center, TalentTier tier, float scaleNorm, EmblemPartState s)
        {
            float baseR = tier == TalentTier.Yellow ? 8.2f : tier == TalentTier.Red ? 7.8f : 7.0f;
            float mult = s.Hovered ? 1.24f : s.Unlocked ? 1.08f : 1.0f;
            float r = baseR * scaleNorm * mult;
            float innerR = r * 0.45f;

            Color tierCol = TierColor(tier);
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

            FillDiamond(p, center, r + 1.8f * scaleNorm, new Color(0.02f, 0.03f, 0.06f, s.Excluded ? 0.35f : 0.72f));
            FillDiamond(p, center, r, outerFill);
            StrokeDiamond(p, center, r, rimCol, (s.Hovered ? 2.1f : 1.7f) * scaleNorm);
            FillDiamond(p, center, innerR, coreCol);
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
    }
}
