using System;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki / Nanaya Shiki evolution-driven talent constants and helpers
    /// (6 nodes total: 4 Yellow + 2 Red, zero White, all auto-unlocked on evolution).
    /// <list type="bullet">
    /// <item>Tohno path (Mystic Eye Killer glasses): <see cref="DeathFissure"/>, <see cref="MysticEyesMastery"/>, <see cref="TrueTohnoForm"/>.</item>
    /// <item>Nanaya path (Nanatsu-Yoru knife): <see cref="NanayaFollowUps"/>, <see cref="NanayaSensa"/>, <see cref="PureNanayaForm"/>.</item>
    /// </list>
    /// </summary>
    public static class TohnoShikiTalents
    {
        public const int DeathFissure = 0;      // Yellow 1 (Tohno: D in TrueTohno, F in Satsujinki Tohno stance — SatsujinkiF)
        public const int MysticEyesMastery = 1; // Yellow 2 (Tohno: F upgraded Eyes)
        public const int NanayaFollowUps = 2;   // Yellow 3 (Nanaya: post-W Q2 & E2)
        public const int NanayaSensa = 3;       // Yellow 4 (Nanaya: F — NanayaF wall parkour)
        public const int TrueTohnoForm = 4;     // Red 1 (True Tohno capstone)
        public const int PureNanayaForm = 5;    // Red 2 (Pure Nanaya capstone)

        public const int TreeVariantDual = 0;
        public const int TreeVariantTrueTohno = 1;
        public const int TreeVariantPureNanaya = 2;
        public const int TreeVariantSatsujinki = 3;

        public const ushort TrueTohnoMask =
            (1 << DeathFissure) | (1 << MysticEyesMastery) | (1 << TrueTohnoForm);

        public const ushort PureNanayaMask =
            (1 << NanayaFollowUps) | (1 << NanayaSensa) | (1 << PureNanayaForm);

        public const ushort SatsujinkiMask =
            TrueTohnoMask | (1 << NanayaFollowUps) | (1 << PureNanayaForm);

        public static bool IsTohnoNode(int nodeIndex) =>
            nodeIndex == DeathFissure || nodeIndex == MysticEyesMastery || nodeIndex == TrueTohnoForm;

        public static bool IsNanayaNode(int nodeIndex) =>
            nodeIndex == NanayaFollowUps || nodeIndex == NanayaSensa || nodeIndex == PureNanayaForm;

        public static ushort MaskForEvolution(TohnoEvolution evolution) => evolution switch
        {
            TohnoEvolution.TrueTohno => TrueTohnoMask,
            TohnoEvolution.PureNanaya => PureNanayaMask,
            TohnoEvolution.Satsujinki => SatsujinkiMask,
            _ => 0,
        };

        public static int ResolveTreeVariant(Unit hero)
        {
            if (hero == null || hero.Loadout != Loadouts.TohnoShiki) return TreeVariantDual;
            var evo = TohnoShikiD.Of(hero)?.Evolution ?? TohnoEvolution.None;
            return evo switch
            {
                TohnoEvolution.TrueTohno => TreeVariantTrueTohno,
                TohnoEvolution.PureNanaya => TreeVariantPureNanaya,
                TohnoEvolution.Satsujinki => TreeVariantSatsujinki,
                _ => TreeVariantDual,
            };
        }

        public static bool IsNodeVisibleInVariant(int variant, int nodeIndex) => variant switch
        {
            TreeVariantTrueTohno => IsTohnoNode(nodeIndex),
            TreeVariantPureNanaya => IsNanayaNode(nodeIndex),
            _ => (uint)nodeIndex <= PureNanayaForm,
        };

        public static bool TryGetExcludedBy(ushort unlockedMask, int nodeIndex, out int chosenIndex)
        {
            chosenIndex = -1;
            if ((unlockedMask & (1 << nodeIndex)) != 0) return false;

            if (IsTohnoNode(nodeIndex) && (unlockedMask & PureNanayaMask) != 0)
            {
                chosenIndex = (unlockedMask & (1 << PureNanayaForm)) != 0
                    ? PureNanayaForm
                    : ((unlockedMask & (1 << NanayaFollowUps)) != 0 ? NanayaFollowUps : NanayaSensa);
                return true;
            }

            if (IsNanayaNode(nodeIndex) && (unlockedMask & TrueTohnoMask) != 0)
            {
                chosenIndex = (unlockedMask & (1 << TrueTohnoForm)) != 0
                    ? TrueTohnoForm
                    : ((unlockedMask & (1 << DeathFissure)) != 0 ? DeathFissure : MysticEyesMastery);
                return true;
            }

            return false;
        }

        public static string AutoUnlockRequirement(int nodeIndex) =>
            nodeIndex == NanayaSensa
                ? "Открывается автоматически при эволюции в Чистого Нанаю"
                : IsTohnoNode(nodeIndex)
                    ? "Открывается автоматически при эволюции в Истинного Тоно или Сацудзинки"
                    : IsNanayaNode(nodeIndex)
                        ? "Открывается автоматически при эволюции в Чистого Нанаю или Сацудзинки"
                        : "Открывается автоматически при эволюции";

        internal static void SyncEvolutionTalents(Unit hero, TohnoEvolution evolution)
        {
            if (hero == null || hero.Loadout != Loadouts.TohnoShiki) return;
            ushort expected = MaskForEvolution(evolution);
            if (hero.TalentMask != expected)
                hero.TalentMask = expected;
        }
    }
}
