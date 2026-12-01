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

        public TalentNodeDef(int index, string id, TalentTier tier, int cost, int[] parents, float layoutX, float layoutY)
        {
            Index = index;
            Id = id;
            Tier = tier;
            Cost = cost;
            Parents = parents ?? Array.Empty<int>();
            LayoutX = layoutX;
            LayoutY = layoutY;
        }
    }

    public static class TalentCatalog
    {
        public const int WhiteCount = 8;
        public const int YellowCount = 4;
        public const int RedCount = 2;
        public const int TotalCount = WhiteCount + YellowCount + RedCount;
        public const int MaxCurrency = 999;
        public const ushort ValidMask = (1 << TotalCount) - 1;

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

            new TalentNodeDef(8, "yellow_1", TalentTier.Yellow, 1, new[] { 0, 1 }, 0.145f, 0.50f),
            new TalentNodeDef(9, "yellow_2", TalentTier.Yellow, 1, new[] { 2, 3 }, 0.365f, 0.50f),
            new TalentNodeDef(10, "yellow_3", TalentTier.Yellow, 1, new[] { 4, 5 }, 0.635f, 0.50f),
            new TalentNodeDef(11, "yellow_4", TalentTier.Yellow, 1, new[] { 6, 7 }, 0.855f, 0.50f),

            new TalentNodeDef(12, "red_1", TalentTier.Red, 1, new[] { 8, 9 }, 0.255f, 0.17f),
            new TalentNodeDef(13, "red_2", TalentTier.Red, 1, new[] { 10, 11 }, 0.745f, 0.17f),
        };

        public static IReadOnlyList<TalentNodeDef> TreeForHero(string loadout) => DefaultTree;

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

        public static bool CanUnlock(Unit hero, int nodeIndex)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            return !hero.HasTalent(nodeIndex)
                && ArePrerequisitesMet(hero.Loadout, hero.TalentMask, nodeIndex)
                && hero.GetTalentCurrency(node.Tier) >= node.Cost;
        }

        public static bool HasAnyUnlockable(Unit hero)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            var tree = TreeForHero(hero.Loadout);
            for (int i = 0; i < tree.Count; i++)
                if (CanUnlock(hero, i)) return true;
            return false;
        }

        public static int CountUnlocked(ushort unlockedMask, TalentTier tier, string loadout = null)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
                if (tree[i].Tier == tier && (unlockedMask & (1 << i)) != 0) count++;
            return count;
        }

        public static int CountUnlockedTotal(ushort unlockedMask, string loadout = null)
        {
            var tree = TreeForHero(loadout);
            int count = 0;
            for (int i = 0; i < tree.Count; i++)
                if ((unlockedMask & (1 << i)) != 0) count++;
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
            if (!IsAuthority || !TalentCatalog.CanUnlock(hero, nodeIndex)) return false;
            if (!TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            hero.SetTalentCurrency(node.Tier, hero.GetTalentCurrency(node.Tier) - node.Cost);
            hero.TalentMask |= (ushort)(1 << nodeIndex);
            // shortcut: talent scaffold has no gameplay effects yet; apply node bonuses once hero talents are defined.
            return true;
        }

        public bool ResetTalents(Unit hero, bool refundCurrency = true)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || hero.TalentMask == 0) return false;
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
            return true;
        }
    }
}
