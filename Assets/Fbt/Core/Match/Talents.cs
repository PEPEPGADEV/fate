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
        public readonly byte ExclusiveGroup;

        public TalentNodeDef(int index, string id, TalentTier tier, int cost, int[] parents, float layoutX, float layoutY, byte exclusiveGroup = 0)
        {
            Index = index;
            Id = id;
            Tier = tier;
            Cost = cost;
            Parents = parents ?? Array.Empty<int>();
            LayoutX = layoutX;
            LayoutY = layoutY;
            ExclusiveGroup = exclusiveGroup;
        }
    }

    public static class TalentCatalog
    {
        public const int WhiteCount = 8;
        internal const int MaxLostRoundWhiteTalents = WhiteCount;
        public const int YellowCount = 4;
        public const int RedCount = 2;
        public const int TotalCount = WhiteCount + YellowCount + RedCount;
        public const int MaxCurrency = 999;
        public const ushort ValidMask = (1 << TotalCount) - 1;

        public const byte NoExclusiveGroup = 0;
        public const byte LeftYellowGroup = 1;
        public const byte RightYellowGroup = 2;
        public const byte RedGroup = 3;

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

            new TalentNodeDef(8, "yellow_1", TalentTier.Yellow, 1, Array.Empty<int>(), 0.145f, 0.50f, LeftYellowGroup),
            new TalentNodeDef(9, "yellow_2", TalentTier.Yellow, 1, Array.Empty<int>(), 0.365f, 0.50f, LeftYellowGroup),
            new TalentNodeDef(10, "yellow_3", TalentTier.Yellow, 1, Array.Empty<int>(), 0.635f, 0.50f, RightYellowGroup),
            new TalentNodeDef(11, "yellow_4", TalentTier.Yellow, 1, Array.Empty<int>(), 0.855f, 0.50f, RightYellowGroup),

            new TalentNodeDef(12, "red_1", TalentTier.Red, 1, Array.Empty<int>(), 0.255f, 0.17f, RedGroup),
            new TalentNodeDef(13, "red_2", TalentTier.Red, 1, Array.Empty<int>(), 0.745f, 0.17f, RedGroup),
        };

        /// <summary>
        /// Vespa Crabro's emblem-shaped talent tree (coordinates in 0..1 square crest space):
        /// 8 White nodes on the central crest/eyes, 4 Yellow nodes on the left/right wings (no per-wing exclusion,
        /// allowing both yellow talents on the same wing simultaneously), and 2 Red nodes on the split stinger (1 total).
        /// </summary>
        public static readonly TalentNodeDef[] VespaTree =
        {
            // Left crest Whites (0..3): top horn, outer elbow, left eye, lower corner
            new TalentNodeDef(VespaTalents.HigherSpeedMovement, "vespa_higher_speed_movement", TalentTier.White, 1, Array.Empty<int>(), 0.440f, 0.193f),
            new TalentNodeDef(VespaTalents.HarpoonOfReverberation, "vespa_harpoon_of_reverberation", TalentTier.White, 1, Array.Empty<int>(), 0.333f, 0.333f),
            new TalentNodeDef(VespaTalents.MangMastery, "vespa_mang_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.455f, 0.462f),
            new TalentNodeDef(VespaTalents.Relic, "vespa_relic", TalentTier.White, 1, Array.Empty<int>(), 0.384f, 0.590f),
            // Right crest Whites (4..7): symmetric mirror
            new TalentNodeDef(VespaTalents.ProtectionOfHeart, "vespa_protection_of_heart", TalentTier.White, 1, Array.Empty<int>(), 0.560f, 0.193f),
            new TalentNodeDef(VespaTalents.PerfectAttunement, "vespa_perfect_attunement", TalentTier.White, 1, Array.Empty<int>(), 0.667f, 0.333f),
            new TalentNodeDef(VespaTalents.ShinMastery, "vespa_shin_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.545f, 0.462f),
            new TalentNodeDef(VespaTalents.Instinct, "vespa_instinct", TalentTier.White, 1, Array.Empty<int>(), 0.616f, 0.590f),

            // Left wing Yellows (8..9, both allowed): outer wing, inner wing
            new TalentNodeDef(VespaTalents.Beesting, "vespa_beesting", TalentTier.Yellow, 1, Array.Empty<int>(), 0.184f, 0.264f, NoExclusiveGroup),
            new TalentNodeDef(VespaTalents.Waspsting, "vespa_waspsting", TalentTier.Yellow, 1, Array.Empty<int>(), 0.282f, 0.188f, NoExclusiveGroup),
            // Right wing Yellows (10..11, both allowed): inner wing, outer wing
            new TalentNodeDef(VespaTalents.MaximizeSpeed, "vespa_maximize_speed", TalentTier.Yellow, 1, Array.Empty<int>(), 0.718f, 0.188f, NoExclusiveGroup),
            new TalentNodeDef(VespaTalents.CautiousMovement, "vespa_cautious_movement", TalentTier.Yellow, 1, Array.Empty<int>(), 0.816f, 0.264f, NoExclusiveGroup),

            // Split stinger Reds (12..13, pick 1): left blade, right blade
            new TalentNodeDef(VespaTalents.GungnirMastery, "vespa_gungnir_mastery", TalentTier.Red, 1, Array.Empty<int>(), 0.470f, 0.782f, RedGroup),
            new TalentNodeDef(VespaTalents.Hwando, "vespa_hwando", TalentTier.Red, 1, Array.Empty<int>(), 0.530f, 0.782f, RedGroup),
        };

        /// <summary>
        /// Li Shuwen's talent tree: standard 14-node layout with unrestricted Yellow selection (allowing any combination
        /// of Yellow talents simultaneously, matching VespaTree) and mutually exclusive Red capstones.
        /// </summary>
        public static readonly TalentNodeDef[] LiShuwenTree =
        {
            new TalentNodeDef(0, "li_shuwen_white_1", TalentTier.White, 1, Array.Empty<int>(), 0.09f, 0.83f),
            new TalentNodeDef(1, "li_shuwen_white_2", TalentTier.White, 1, Array.Empty<int>(), 0.20f, 0.83f),
            new TalentNodeDef(2, "li_shuwen_white_3", TalentTier.White, 1, Array.Empty<int>(), 0.31f, 0.83f),
            new TalentNodeDef(3, "li_shuwen_white_4", TalentTier.White, 1, Array.Empty<int>(), 0.42f, 0.83f),
            new TalentNodeDef(4, "li_shuwen_white_5", TalentTier.White, 1, Array.Empty<int>(), 0.58f, 0.83f),
            new TalentNodeDef(5, "li_shuwen_white_6", TalentTier.White, 1, Array.Empty<int>(), 0.69f, 0.83f),
            new TalentNodeDef(6, "li_shuwen_white_7", TalentTier.White, 1, Array.Empty<int>(), 0.80f, 0.83f),
            new TalentNodeDef(7, "li_shuwen_white_8", TalentTier.White, 1, Array.Empty<int>(), 0.91f, 0.83f),

            new TalentNodeDef(LiShuwenTalents.FlurryOfStrikes, "li_shuwen_flurry_of_strikes", TalentTier.Yellow, 1, Array.Empty<int>(), 0.145f, 0.50f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.TwinBarge, "li_shuwen_twin_barge", TalentTier.Yellow, 1, Array.Empty<int>(), 0.365f, 0.50f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.PhantomAssault, "li_shuwen_phantom_assault", TalentTier.Yellow, 1, Array.Empty<int>(), 0.635f, 0.50f, NoExclusiveGroup),
            new TalentNodeDef(LiShuwenTalents.GhostLunge, "li_shuwen_ghost_lunge", TalentTier.Yellow, 1, Array.Empty<int>(), 0.855f, 0.50f, NoExclusiveGroup),

            new TalentNodeDef(LiShuwenTalents.LethalShadow, "li_shuwen_lethal_shadow", TalentTier.Red, 1, Array.Empty<int>(), 0.255f, 0.17f, RedGroup),
            new TalentNodeDef(LiShuwenTalents.GrandmasterFlow, "li_shuwen_grandmaster_flow", TalentTier.Red, 1, Array.Empty<int>(), 0.745f, 0.17f, RedGroup),
        };

        /// <summary>
        /// Lei Heng's sword-shaped talent tree (normalized coordinates on Tiantui Star's Blade, 778x450 ref box):
        /// 8 White nodes on the wrapped handle, revolver drum, and 6 Damascus blade bays between tubes;
        /// 4 Yellow nodes on exhaust tubes 1–4 (unrestricted combination); 2 Red capstones on tip exhaust tubes 5–6 (pick 1).
        /// </summary>
        public static readonly TalentNodeDef[] LeiHengTree =
        {
            new TalentNodeDef(LeiHengTalents.ReloadMastery, "lei_heng_reload_mastery", TalentTier.White, 1, Array.Empty<int>(), 0.4708f, 0.5790f),
            new TalentNodeDef(LeiHengTalents.BeastlyInstinct, "lei_heng_beastly_instinct", TalentTier.White, 1, Array.Empty<int>(), 0.5412f, 0.5199f),
            new TalentNodeDef(LeiHengTalents.LetsDance, "lei_heng_lets_dance", TalentTier.White, 1, Array.Empty<int>(), 0.6085f, 0.4605f),
            new TalentNodeDef(LeiHengTalents.TheThumb, "lei_heng_the_thumb", TalentTier.White, 1, Array.Empty<int>(), 0.2110f, 0.7933f),
            new TalentNodeDef(LeiHengTalents.BiggerWeapons, "lei_heng_bigger_weapons", TalentTier.White, 1, Array.Empty<int>(), 0.3878f, 0.6539f),
            new TalentNodeDef(LeiHengTalents.StaggeringStrength, "lei_heng_staggering_strength", TalentTier.White, 1, Array.Empty<int>(), 0.6750f, 0.3983f),
            new TalentNodeDef(LeiHengTalents.BladeDeflection, "lei_heng_blade_deflection", TalentTier.White, 1, Array.Empty<int>(), 0.7401f, 0.3303f),
            new TalentNodeDef(LeiHengTalents.PowderChoke, "lei_heng_powder_choke", TalentTier.White, 1, Array.Empty<int>(), 0.8017f, 0.2496f),

            new TalentNodeDef(LeiHengTalents.CapoIIII, "lei_heng_capo_iiii", TalentTier.Yellow, 1, Array.Empty<int>(), 0.4911f, 0.4874f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.TiantuiStarsBlade, "lei_heng_tiantui_stars_blade", TalentTier.Yellow, 1, Array.Empty<int>(), 0.5577f, 0.4251f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.WingedTiger, "lei_heng_winged_tiger", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6229f, 0.3577f, NoExclusiveGroup),
            new TalentNodeDef(LeiHengTalents.UnrelentingHunt, "lei_heng_unrelenting_hunt", TalentTier.Yellow, 1, Array.Empty<int>(), 0.6865f, 0.2843f, NoExclusiveGroup),

            new TalentNodeDef(LeiHengTalents.LeiHengRed, "lei_heng_red_lei_heng", TalentTier.Red, 1, Array.Empty<int>(), 0.7478f, 0.2026f, RedGroup),
            new TalentNodeDef(LeiHengTalents.TiantuiStar, "lei_heng_tiantui_star", TalentTier.Red, 1, Array.Empty<int>(), 0.8066f, 0.1109f, RedGroup),
        };

        public static IReadOnlyList<TalentNodeDef> TreeForHero(string loadout) =>
            loadout == Loadouts.Vespa ? VespaTree
            : loadout == Loadouts.LiShuwen ? LiShuwenTree
            : loadout == Loadouts.LeiHeng ? LeiHengTree
            : DefaultTree;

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

        public static bool TryGetExcludedBy(string loadout, ushort unlockedMask, int nodeIndex, out int chosenIndex)
        {
            chosenIndex = -1;
            if (!TryGetNode(loadout, nodeIndex, out var node)) return false;
            if (node.ExclusiveGroup == NoExclusiveGroup || (unlockedMask & (1 << nodeIndex)) != 0) return false;
            var tree = TreeForHero(loadout);
            for (int i = 0; i < tree.Count; i++)
            {
                if (i == nodeIndex) continue;
                if (tree[i].ExclusiveGroup == node.ExclusiveGroup && (unlockedMask & (1 << i)) != 0)
                {
                    chosenIndex = i;
                    return true;
                }
            }
            return false;
        }

        public static bool IsExcluded(string loadout, ushort unlockedMask, int nodeIndex) =>
            TryGetExcludedBy(loadout, unlockedMask, nodeIndex, out _);

        public static bool CanUnlock(Unit hero, int nodeIndex)
        {
            if (hero == null || hero.Kind != UnitKind.Hero) return false;
            if (!TryGetNode(hero.Loadout, nodeIndex, out var node)) return false;
            return !hero.HasTalent(nodeIndex)
                && !IsExcluded(hero.Loadout, hero.TalentMask, nodeIndex)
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
            VespaTalents.OnTalentsChanged(this, hero, nodeIndex);
            LiShuwenTalents.OnTalentsChanged(this, hero, nodeIndex);
            LeiHengTalents.OnTalentsChanged(this, hero, nodeIndex);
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
            VespaTalents.OnTalentsChanged(this, hero, -1);
            LiShuwenTalents.OnTalentsChanged(this, hero, -1);
            LeiHengTalents.OnTalentsChanged(this, hero, -1);
            return true;
        }

        void GrantLostRoundWhiteTalents(int losingTeam)
        {
            if (!IsAuthority || (losingTeam != 0 && losingTeam != 1)) return;
            for (int i = 0; i < units.Count; i++)
            {
                var hero = units[i];
                if (!IsRoundHero(hero) || hero.Team != losingTeam) continue;
                if (hero.LostRoundWhiteTalentsGranted >= TalentCatalog.MaxLostRoundWhiteTalents) continue;
                hero.LostRoundWhiteTalentsGranted++;
                AddTalentCurrency(hero, TalentTier.White, 1);
            }
        }

        void GrantGrailYellowTalent(Unit hero)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || hero.GrailYellowTalentGranted) return;
            hero.GrailYellowTalentGranted = true;
            AddTalentCurrency(hero, TalentTier.Yellow, 1);
        }
    }
}
