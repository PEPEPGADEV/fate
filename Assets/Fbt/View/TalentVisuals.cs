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

        static int LocalIndex(TalentNodeDef node, string loadout = null)
        {
            var tree = TalentCatalog.TreeForHero(loadout);
            int local = 0;
            for (int i = 0; i < tree.Count; i++)
            {
                if (tree[i].Index == node.Index) return local;
                if (tree[i].Tier == node.Tier) local++;
            }
            return node.Tier == TalentTier.White ? node.Index
                : node.Tier == TalentTier.Yellow ? Mathf.Max(0, node.Index - TalentCatalog.WhiteCount)
                : Mathf.Max(0, node.Index - TalentCatalog.WhiteCount - TalentCatalog.YellowCount);
        }

        public static string TitleOf(TalentNodeDef node, string loadout = null)
        {
            if (loadout == Loadouts.Vespa && TryGetVespaTitle(node, out var custom)) return custom;
            if (loadout == Loadouts.LiShuwen && TryGetLiShuwenTitle(node, out var liCustom)) return liCustom;
            if (loadout == Loadouts.Ikki && TryGetIkkiTitle(node, out var ikkiCustom)) return ikkiCustom;
            if (loadout == Loadouts.Zenitsu && TryGetZenitsuTitle(node, out var zenCustom)) return zenCustom;
            if (loadout == Loadouts.LeiHeng && TryGetLeiHengTitle(node, out var lhCustom)) return lhCustom;
            if (loadout == Loadouts.MetalBat && TryGetMetalBatTitle(node, out var mbCustom)) return mbCustom;
            if (loadout == Loadouts.Billy && TryGetBillyTitle(node, out var billyCustom)) return billyCustom;
            if (loadout == Loadouts.Ricardo && TryGetRicardoTitle(node, out var ricCustom)) return ricCustom;
            if (loadout == Loadouts.Hei && TryGetHeiTitle(node, out var heiCustom)) return heiCustom;
            if (loadout == Loadouts.Bruno && TryGetBrunoTitle(node, out var brunoCustom)) return brunoCustom;
            if (loadout == Loadouts.Rohan && TryGetRohanTitle(node, out var rohanCustom)) return rohanCustom;
            if (loadout == Loadouts.Valencina && TryGetValencinaTitle(node, out var valencinaCustom)) return valencinaCustom;
            if (loadout == Loadouts.TohnoShiki && TryGetTohnoShikiTitle(node, out var tohnoCustom)) return tohnoCustom;
            if (loadout == Loadouts.Kira && TryGetKiraTitle(node, out var kiraCustom)) return kiraCustom;
            if (loadout == Loadouts.Okada && TryGetOkadaTitle(node, out var okadaCustom)) return okadaCustom;
            if (loadout == Loadouts.Lancelot && TryGetLancelotTitle(node, out var lancelotCustom)) return lancelotCustom;
            int local = LocalIndex(node, loadout);
            string num = (uint)local < (uint)Numerals.Length ? Numerals[local] : (local + 1).ToString();
            return $"{TierName(node.Tier)} талант {num}";
        }

        public static string GlyphOf(TalentNodeDef node, string loadout = null) =>
            $"{(node.Tier == TalentTier.Yellow ? "Ж" : node.Tier == TalentTier.Red ? "К" : "Б")}{LocalIndex(node, loadout) + 1}";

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
            if (loadout == Loadouts.Ikki && TryGetIkkiDescription(node, out var ikkiCustom)) return ikkiCustom;
            if (loadout == Loadouts.Zenitsu && TryGetZenitsuDescription(node, out var zenCustom)) return zenCustom;
            if (loadout == Loadouts.LeiHeng && TryGetLeiHengDescription(node, out var lhCustom)) return lhCustom;
            if (loadout == Loadouts.MetalBat && TryGetMetalBatDescription(node, out var mbCustom)) return mbCustom;
            if (loadout == Loadouts.Billy && TryGetBillyDescription(node, out var billyCustom)) return billyCustom;
            if (loadout == Loadouts.Ricardo && TryGetRicardoDescription(node, out var ricCustom)) return ricCustom;
            if (loadout == Loadouts.Hei && TryGetHeiDescription(node, out var heiCustom)) return heiCustom;
            if (loadout == Loadouts.Bruno && TryGetBrunoDescription(node, out var brunoCustom)) return brunoCustom;
            if (loadout == Loadouts.Rohan && TryGetRohanDescription(node, out var rohanCustom)) return rohanCustom;
            if (loadout == Loadouts.Valencina && TryGetValencinaDescription(node, out var valencinaCustom)) return valencinaCustom;
            if (loadout == Loadouts.TohnoShiki && TryGetTohnoShikiDescription(node, out var tohnoCustom)) return tohnoCustom;
            if (loadout == Loadouts.Kira && TryGetKiraDescription(node, out var kiraCustom)) return kiraCustom;
            if (loadout == Loadouts.Okada && TryGetOkadaDescription(node, out var okadaCustom)) return okadaCustom;
            if (loadout == Loadouts.Lancelot && TryGetLancelotDescription(node, out var lancelotCustom)) return lancelotCustom;
            return node.Tier switch
            {
                TalentTier.Yellow => node.ExclusiveGroup == TalentCatalog.NoExclusiveGroup
                    ? "Ощутимое усиление и изменение механики одного из умений героя (можно выбрать любые 2).\nЗаготовка: игровой эффект будет добавлен позже."
                    : "Ощутимое усиление и изменение механики одного из умений героя (можно выбрать только 1 в крыле).\nЗаготовка: игровой эффект будет добавлен позже.",
                TalentTier.Red => "Ключевой талант, сильно меняющий механику умений героя (можно выбрать только 1 из 2).\nЗаготовка: игровой эффект будет добавлен позже.",
                _ => "Небольшой пассивный бонус к характеристикам героя.\nЗаготовка: игровой эффект будет добавлен позже.",
            };
        }

        public static string HeroTitleForVariant(string loadout, int variant)
        {
            if (loadout == Loadouts.TohnoShiki)
                return TohnoShikiHeroTitleForVariant(variant);
            return null;
        }

        public static string HeaderBadgeText(string loadout, int variant, bool preview)
        {
            if (preview) return "ОБЗОР";
            if (loadout == Loadouts.TohnoShiki)
                return TohnoShikiHeaderBadgeText(variant);
            return "АВТО";
        }

        public static string StageHint(string loadout = null, bool preview = false, int variant = 0)
        {
            if (loadout == Loadouts.TohnoShiki)
                return TohnoShikiStageHint(preview, variant);
            string action = preview ? "Наведите или нажмите ЛКМ на талант для просмотра." : "ЛКМ — изучить.";
            if (loadout == Loadouts.Billy)
                return $"Белые — 8 пуль справа (до 8, +1 за проигранный раунд) · Жёлтые — 4 каморы барабана (Грааль +1, Реликвия +1; любые 2) · Красные — 2 каморы барабана (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Ricardo)
                return $"Белые — 8 пик и огней сверху (до 8, +1 за проигранный раунд) · Жёлтые — 4 нижние пики плаща (Грааль +1, Реликвия +1; любые 2) · Красные — 2 глаза (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Bruno)
                return $"Белые — 8 сегментов шлема и торса стенда (до 8, +1 за проигранный раунд) · Жёлтые — визор и плечи стенда (Грааль +1, Реликвия +1; любые 2) · Красные — левая и правая руки стенда (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Rohan)
                return $"Белые — 8 фреймов манги (до 8, +1 за проигранный раунд) · Жёлтые — 3 фрейма манги и перьевая ручка (Грааль +1, Реликвия +1; любые 2) · Красные — фреймы со свиньёй и петухом (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Kira)
                return $"Белые — 8 сегментов головы и торса Killer Queen (до 8, +1 за проигранный раунд) · Жёлтые — глаза и плечи стенда (Грааль +1, Реликвия +1; любые 2) · Красные — левая и правая руки стенда (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Okada)
                return $"Белые — 8 лепестков алой камелии (до 8, +1 за проигранный раунд) · Жёлтые — 4 золотых клейма Тосы (Грааль +1, Реликвия +1; любые 2) · Красные — две половины расколотого ядра (1 из 2, Реликвия). {action}";
            if (loadout == Loadouts.Lancelot)
                return $"Белые — руки и ноги обоих рыцарей (до 8, +1 за проигранный раунд) · Жёлтые — их плечи (Грааль +1, Реликвия +1; любые 2) · Красные — Берсеркер или его отражение (1 из 2, Реликвия). {action}";
            return loadout == Loadouts.Vespa || loadout == Loadouts.LiShuwen || loadout == Loadouts.Ikki || loadout == Loadouts.Zenitsu || loadout == Loadouts.LeiHeng || loadout == Loadouts.MetalBat || loadout == Loadouts.Hei || loadout == Loadouts.Valencina
                ? $"Белые (до 8, +1 за проигранный раунд) · Жёлтые (Грааль +1, Реликвия +1; можно оба с одного крыла) · Красные (1 из 2, Реликвия). {action}"
                : $"Белые (до 8, +1 за проигранный раунд) · Жёлтые (Грааль +1, Реликвия +1; по 1 с крыла) · Красные (1 из 2, Реликвия). {action}";
        }

        public static Color TierColor(TalentTier tier) =>
            tier == TalentTier.Yellow ? HudTheme.Gold : tier == TalentTier.Red ? HudTheme.Crimson : WhiteTierColor;

        public static bool UsesCompactNodes(string loadout) =>
            loadout == Loadouts.Vespa || loadout == Loadouts.Ikki || loadout == Loadouts.LiShuwen || loadout == Loadouts.Zenitsu || loadout == Loadouts.LeiHeng || loadout == Loadouts.MetalBat || loadout == Loadouts.Billy || loadout == Loadouts.Ricardo || loadout == Loadouts.Hei || loadout == Loadouts.Bruno || loadout == Loadouts.Rohan || loadout == Loadouts.Valencina || loadout == Loadouts.TohnoShiki || loadout == Loadouts.Kira || loadout == Loadouts.Okada || loadout == Loadouts.Lancelot;

        public static bool UsesEmblemHitTest(string loadout) =>
            loadout == Loadouts.Vespa || loadout == Loadouts.Ikki || loadout == Loadouts.LiShuwen || loadout == Loadouts.Zenitsu || loadout == Loadouts.LeiHeng || loadout == Loadouts.MetalBat || loadout == Loadouts.Billy || loadout == Loadouts.Ricardo || loadout == Loadouts.Hei || loadout == Loadouts.Bruno || loadout == Loadouts.Rohan || loadout == Loadouts.Valencina || loadout == Loadouts.TohnoShiki || loadout == Loadouts.Kira || loadout == Loadouts.Okada || loadout == Loadouts.Lancelot;

        public static int HitTestCustomStage(string loadout, Rect rect, Vector2 localPos, int variant = 0)
        {
            if (loadout == Loadouts.Vespa) return HitTestVespaEmblem(rect, localPos);
            if (loadout == Loadouts.Ikki) return HitTestIkkiEmblem(rect, localPos);
            if (loadout == Loadouts.LiShuwen) return HitTestLiShuwenEmblem(rect, localPos);
            if (loadout == Loadouts.Zenitsu) return HitTestZenitsuEmblem(rect, localPos);
            if (loadout == Loadouts.LeiHeng) return HitTestLeiHengSword(rect, localPos);
            if (loadout == Loadouts.MetalBat) return HitTestMetalBatEmblem(rect, localPos);
            if (loadout == Loadouts.Billy) return HitTestBillyEmblem(rect, localPos);
            if (loadout == Loadouts.Ricardo) return HitTestRicardoEmblem(rect, localPos);
            if (loadout == Loadouts.Hei) return HitTestHeiMask(rect, localPos);
            if (loadout == Loadouts.Bruno) return HitTestBrunoEmblem(rect, localPos);
            if (loadout == Loadouts.Rohan) return HitTestRohanEmblem(rect, localPos);
            if (loadout == Loadouts.Valencina) return HitTestValencinaSwords(rect, localPos);
            if (loadout == Loadouts.TohnoShiki) return HitTestTohnoShikiEmblem(rect, localPos, variant);
            if (loadout == Loadouts.Kira) return HitTestKiraEmblem(rect, localPos);
            if (loadout == Loadouts.Okada) return HitTestOkadaEmblem(rect, localPos);
            if (loadout == Loadouts.Lancelot) return HitTestLancelotLake(rect, localPos);
            return -1;
        }

        public static float NodeSize(string loadout, TalentTier tier, float stageWidth, float stageHeight, int variant = 0)
        {
            if (loadout == Loadouts.Vespa) return EmblemNodeSize(VespaSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Ikki) return EmblemNodeSize(IkkiSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.LiShuwen) return EmblemNodeSize(LiShuwenSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Zenitsu) return EmblemNodeSize(ZenitsuSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.LeiHeng) return LeiHengNodeSize(tier, stageWidth, stageHeight);
            if (loadout == Loadouts.MetalBat) return EmblemNodeSize(MetalBatSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Billy) return EmblemNodeSize(BillySpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Ricardo) return EmblemNodeSize(RicardoSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Hei) return EmblemNodeSize(HeiSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Bruno) return EmblemNodeSize(BrunoSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Rohan) return EmblemNodeSize(RohanSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Valencina) return EmblemNodeSize(ValencinaSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.TohnoShiki) return EmblemNodeSize(TohnoShikiSpace(stageWidth, stageHeight, variant).NodeScaleNorm, tier);
            if (loadout == Loadouts.Kira) return EmblemNodeSize(KiraSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Okada) return EmblemNodeSize(OkadaSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            if (loadout == Loadouts.Lancelot) return EmblemNodeSize(LancelotSpace(stageWidth, stageHeight).NodeScaleNorm, tier);
            return tier == TalentTier.Yellow ? DefaultYellowNodeSize
                : tier == TalentTier.Red ? DefaultRedNodeSize
                : DefaultWhiteNodeSize;
        }

        public static Vector2 MapNodePosition(string loadout, TalentNodeDef node, float stageWidth, float stageHeight, int variant = 0)
        {
            if (loadout == Loadouts.Vespa) return VespaSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Ikki) return IkkiSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.LiShuwen) return LiShuwenSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Zenitsu) return ZenitsuSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.LeiHeng) return LeiHengMapPoint(node.LayoutX, node.LayoutY, stageWidth, stageHeight);
            if (loadout == Loadouts.MetalBat) return MetalBatSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Billy) return BillySpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Ricardo) return RicardoSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Hei) return HeiSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Bruno) return BrunoSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Rohan) return RohanSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Valencina) return ValencinaSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.TohnoShiki) return TohnoShikiMapNode(node.Index, stageWidth, stageHeight, variant);
            if (loadout == Loadouts.Kira) return KiraSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Okada) return OkadaSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            if (loadout == Loadouts.Lancelot) return LancelotSpace(stageWidth, stageHeight).Map(node.LayoutX, node.LayoutY);
            return new Vector2(node.LayoutX * stageWidth, node.LayoutY * stageHeight);
        }

        public static bool DrawCustomStage(
            Painter2D painter, Rect rect, string loadout,
            IReadOnlyList<TalentNodeDef> tree, ushort unlockedMask, ushort availableMask,
            int hoveredNodeIndex, int rejectedNodeIndex, int variant = 0)
        {
            if (loadout == Loadouts.Vespa)
            {
                DrawVespaEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Ikki)
            {
                DrawIkkiEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.LiShuwen)
            {
                DrawLiShuwenEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Zenitsu)
            {
                DrawZenitsuEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.LeiHeng)
            {
                DrawLeiHengSwordStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.MetalBat)
            {
                DrawMetalBatEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Billy)
            {
                DrawBillyEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Ricardo)
            {
                DrawRicardoEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Hei)
            {
                DrawHeiMaskStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Bruno)
            {
                DrawBrunoEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Rohan)
            {
                DrawRohanEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Valencina)
            {
                DrawValencinaSwordsStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.TohnoShiki)
            {
                DrawTohnoShikiEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex, variant);
                return true;
            }
            if (loadout == Loadouts.Kira)
            {
                DrawKiraEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Okada)
            {
                DrawOkadaEmblemStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            if (loadout == Loadouts.Lancelot)
            {
                DrawLancelotLakeStage(painter, rect, tree, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex);
                return true;
            }
            return false;
        }

        public static bool TryBuildCustomBackdrop(
            string loadout, Rect rect,
            ushort unlockedMask, ushort availableMask, int hoveredNodeIndex, int rejectedNodeIndex,
            out Texture2D texture, out Rect bounds)
        {
            if (loadout == Loadouts.Bruno)
                return TryBuildBrunoBackdrop(rect, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);
            if (loadout == Loadouts.Rohan)
                return TryBuildRohanBackdrop(rect, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);
            if (loadout == Loadouts.Kira)
                return TryBuildKiraBackdrop(rect, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);
            if (loadout == Loadouts.Lancelot)
                return TryBuildLancelotBackdrop(rect, unlockedMask, availableMask, hoveredNodeIndex, rejectedNodeIndex, out texture, out bounds);
            texture = null;
            bounds = default;
            return false;
        }

        // --- Shared emblem geometry, hit-testing, gem markers, glow, and post-factum conduits ---

        readonly struct EmblemSpace
        {
            public readonly float OriginX;
            public readonly float OriginY;
            public readonly float ScaleX;
            public readonly float ScaleY;
            public readonly float CenterY;
            public readonly float Aspect;
            public readonly float ScaleNorm;
            public readonly float NodeScaleNorm;

            public EmblemSpace(float stageW, float stageH, float scaleX, float scaleY, float centerY, float refScale)
            {
                OriginX = stageW * 0.5f;
                OriginY = stageH * 0.5f;
                ScaleX = scaleX;
                ScaleY = scaleY;
                CenterY = centerY;
                Aspect = scaleY > 1e-4f ? scaleX / scaleY : 1f;
                float norm = scaleY / refScale;
                ScaleNorm = Mathf.Clamp(norm, 0.70f, 1.25f);
                NodeScaleNorm = Mathf.Clamp(norm, 0.80f, 1.16f);
            }

            public Vector2 Map(float lx, float ly, bool mirrorX = false) =>
                new Vector2(
                    OriginX + ((mirrorX ? 1f - lx : lx) - 0.5f) * ScaleX,
                    OriginY + (ly - CenterY) * ScaleY);

            public Vector2 Map(Vector2 pt, bool mirrorX = false) => Map(pt.x, pt.y, mirrorX);

            public Vector2 Unmap(Vector2 localPos) =>
                new Vector2(
                    (localPos.x - OriginX) / Mathf.Max(1f, ScaleX) + 0.5f,
                    (localPos.y - OriginY) / Mathf.Max(1f, ScaleY) + CenterY);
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
                Excluded = !Unlocked && (TalentCatalog.IsExcluded(loadout, mask, idx) || TalentCatalog.IsDisabled(loadout, idx));
                Available = !Unlocked && !Excluded && (availMask & (1 << idx)) != 0;
                Hovered = hoveredIdx == idx;
                Rejected = rejectedIdx == idx;
            }
        }

        readonly struct EmblemConduit
        {
            public readonly int A;
            public readonly int B;
            public readonly Vector2[] Path;
            public readonly bool MirrorX;

            public EmblemConduit(int a, int b, Vector2[] path, bool mirrorX = false)
            {
                A = a;
                B = b;
                Path = path;
                MirrorX = mirrorX;
            }
        }

        static float EmblemNodeSize(float nodeScaleNorm, TalentTier tier)
        {
            float baseSize = tier == TalentTier.Yellow ? 14f : tier == TalentTier.Red ? 13f : 12f;
            return Mathf.Round(baseSize * nodeScaleNorm);
        }

        static bool PointInPolygonOrNear(Vector2 p, Vector2[] poly, bool mirrorX, float margin, float aspect = 1f)
        {
            if (PointInPolygon(p, poly, mirrorX)) return true;
            if (margin <= 0f) return false;
            float m2 = margin * margin;
            var ps = new Vector2(p.x * aspect, p.y);
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = (mirrorX ? 1f - poly[j].x : poly[j].x) * aspect;
                float bx = (mirrorX ? 1f - poly[i].x : poly[i].x) * aspect;
                if (DistSqToSegment(ps, new Vector2(ax, poly[j].y), new Vector2(bx, poly[i].y)) <= m2) return true;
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

        static int HitTestNearestAnchor(Vector2 p, TalentNodeDef[] tree, float maxRadius, float aspect = 1f)
        {
            int best = -1;
            float bestD2 = maxRadius * maxRadius;
            for (int i = 0; i < tree.Length; i++)
            {
                float dx = (p.x - tree[i].LayoutX) * aspect;
                float dy = p.y - tree[i].LayoutY;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }

        static void DrawEmblemGemMarkers(
            Painter2D p, in EmblemSpace space, string loadout,
            IReadOnlyList<TalentNodeDef> tree, ushort mask, ushort availMask, int hoveredIdx, int rejectedIdx,
            float backingExtra = 1.8f, float backingAlpha = 0.72f)
        {
            float scaleNorm = space.ScaleNorm;
            p.lineJoin = LineJoin.Miter;
            for (int i = 0; i < tree.Count; i++)
            {
                var node = tree[i];
                var s = new EmblemPartState(loadout, mask, availMask, node.Index, hoveredIdx, rejectedIdx);
                var center = space.Map(node.LayoutX, node.LayoutY);
                DrawEmblemGemMarker(p, center, node.Tier, scaleNorm, s, backingExtra, backingAlpha);
            }
            p.lineJoin = LineJoin.Round;
        }

        static void DrawEmblemGemMarker(
            Painter2D p, Vector2 center, TalentTier tier, float scaleNorm, EmblemPartState s,
            float backingExtra = 1.8f, float backingAlpha = 0.72f)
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

            FillDiamond(p, center, r + backingExtra * scaleNorm, new Color(0.02f, 0.03f, 0.06f, s.Excluded ? 0.35f : backingAlpha));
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
        static void DrawEmblemPolygonGlow(Painter2D p, in EmblemSpace space, Vector2[] pts, bool mirrorX, float boost, Color tint)
        {
            float scaleNorm = space.ScaleNorm;
            StrokeEmblemPolygon(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.055f * boost), 18f * scaleNorm);
            StrokeEmblemPolygon(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.095f * boost), 9.5f * scaleNorm);
            StrokeEmblemPolygon(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.135f * boost), 4.2f * scaleNorm);
        }

        static void DrawEmblemPolylineGlow(Painter2D p, in EmblemSpace space, Vector2[] pts, bool mirrorX, float boost, Color tint)
        {
            float scaleNorm = space.ScaleNorm;
            StrokeEmblemPath(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.055f * boost), 16f * scaleNorm);
            StrokeEmblemPath(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.095f * boost), 8.5f * scaleNorm);
            StrokeEmblemPath(p, space, pts, mirrorX, new Color(tint.r, tint.g, tint.b, 0.135f * boost), 3.8f * scaleNorm);
        }

        static void FillEmblemPolygon(Painter2D p, in EmblemSpace space, Vector2[] pts, bool mirrorX, Color color)
        {
            if (pts == null || pts.Length < 3) return;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(space.Map(pts[0], mirrorX));
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(space.Map(pts[i], mirrorX));
            p.ClosePath();
            p.Fill();
        }

        static void StrokeEmblemPolygon(Painter2D p, in EmblemSpace space, Vector2[] pts, bool mirrorX, Color color, float width)
        {
            if (pts == null || pts.Length < 3) return;
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(space.Map(pts[0], mirrorX));
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(space.Map(pts[i], mirrorX));
            p.ClosePath();
            p.Stroke();
        }

        static void StrokeEmblemPath(Painter2D p, in EmblemSpace space, Vector2[] path, bool mirrorX, Color color, float width)
        {
            if (path == null || path.Length < 2) return;
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(space.Map(path[0], mirrorX));
            for (int i = 1; i < path.Length; i++)
                p.LineTo(space.Map(path[i], mirrorX));
            p.Stroke();
        }

        static void DrawEmblemConduits(
            Painter2D p, in EmblemSpace space, string loadout, EmblemConduit[] conduits,
            IReadOnlyList<TalentNodeDef> tree, ushort mask, int hoveredDefIdx, bool contrastWhite = false)
        {
            float scaleNorm = space.ScaleNorm;
            // Pass 0: subtle hover preview when hovering a node that would link to an already-unlocked node.
            // Pass 1: post-factum lit conduits connecting pairs of unlocked talents together.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < conduits.Length; i++)
                {
                    var c = conduits[i];
                    if ((uint)c.A >= (uint)tree.Count || (uint)c.B >= (uint)tree.Count) continue;
                    bool aUnlocked = (mask & (1 << c.A)) != 0;
                    bool bUnlocked = (mask & (1 << c.B)) != 0;
                    bool bothUnlocked = aUnlocked && bUnlocked;

                    TalentTier topTier = tree[c.A].Tier > tree[c.B].Tier ? tree[c.A].Tier : tree[c.B].Tier;
                    Color tierColor = contrastWhite && topTier == TalentTier.White
                        ? new Color(0.67f, 0.80f, 0.97f, 1f)
                        : TierColor(topTier);
                    bool hi = hoveredDefIdx == c.A || hoveredDefIdx == c.B;

                    if (pass == 0)
                    {
                        if (bothUnlocked || !hi || (!aUnlocked && !bUnlocked)) continue;
                        int unlearnedIdx = aUnlocked ? c.B : c.A;
                        if (TalentCatalog.IsExcluded(loadout, mask, unlearnedIdx)) continue;
                        StrokeEmblemPath(p, space, c.Path, c.MirrorX, new Color(tierColor.r, tierColor.g, tierColor.b, 0.24f), 6.5f * scaleNorm);
                        StrokeEmblemPath(p, space, c.Path, c.MirrorX, new Color(tierColor.r, tierColor.g, tierColor.b, 0.72f), 2.3f * scaleNorm);
                    }
                    else
                    {
                        if (!bothUnlocked) continue;
                        if (contrastWhite && topTier == TalentTier.White)
                            StrokeEmblemPath(p, space, c.Path, c.MirrorX, new Color(0.07f, 0.10f, 0.17f, 0.38f), (hi ? 6.2f : 5.0f) * scaleNorm);
                        var glow = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.48f : 0.32f);
                        var core = contrastWhite && topTier == TalentTier.White
                            ? new Color(1.00f, 1.00f, 1.00f, 0.98f)
                            : HudTheme.Lighten(tierColor, 0.30f);
                        core.a = 0.96f;
                        StrokeEmblemPath(p, space, c.Path, c.MirrorX, glow, (hi ? 9.5f : 7.2f) * scaleNorm);
                        StrokeEmblemPath(p, space, c.Path, c.MirrorX, core, (hi ? 3.5f : 2.7f) * scaleNorm);
                    }
                }
            }
        }
    }
}
