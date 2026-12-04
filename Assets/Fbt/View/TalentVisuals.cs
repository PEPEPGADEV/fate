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
                ? $"Белые (8) — малые бонусы · Жёлтые (4, можно оба с одного крыла) — механики · Красные (1 из 2) — ключевые изменения. {action}"
                : $"Белые (8) — малые бонусы · Жёлтые (по 1 с каждого крыла) — механики · Красные (1 из 2) — ключевые изменения. {action}";
        }

        public static Color TierColor(TalentTier tier) =>
            tier == TalentTier.Yellow ? HudTheme.Gold : tier == TalentTier.Red ? HudTheme.Crimson : WhiteTierColor;

        public static bool UsesCompactNodes(string loadout) => loadout == Loadouts.Vespa;

        public static bool UsesEmblemHitTest(string loadout) => loadout == Loadouts.Vespa;

        public static int HitTestCustomStage(string loadout, Rect rect, Vector2 localPos)
        {
            if (loadout == Loadouts.Vespa) return HitTestVespaEmblem(rect, localPos);
            return -1;
        }

        public static float NodeSize(string loadout, TalentTier tier, float stageWidth, float stageHeight)
        {
            if (loadout == Loadouts.Vespa) return VespaNodeSize(tier, stageWidth, stageHeight);
            return tier == TalentTier.Yellow ? DefaultYellowNodeSize
                : tier == TalentTier.Red ? DefaultRedNodeSize
                : DefaultWhiteNodeSize;
        }

        public static Vector2 MapNodePosition(string loadout, TalentNodeDef node, float stageWidth, float stageHeight)
        {
            if (loadout == Loadouts.Vespa) return VespaMapPoint(node.LayoutX, node.LayoutY, stageWidth, stageHeight);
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
            return false;
        }
    }
}
