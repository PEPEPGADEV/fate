using System;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng talent node indices, tuning constants, and synchronization hooks for <see cref="TalentCatalog.LeiHengTree"/>.
    /// </summary>
    public static class LeiHengTalents
    {
        // White talents (0..7)
        public const int Quickload = 0;
        public const int WhiteHeat = 1;
        public const int TiantuiStride = 2;
        public const int InnerGrit = 3;
        public const int ShinTempering = 4;
        public const int CapoPhysique = 5;
        public const int ScorchedSteel = 6;
        public const int PredatorGaze = 7;

        // Yellow talents (8..11) — unrestricted selection
        public const int ThumbMunitions = 8;
        public const int BlastVault = 9;
        public const int SavageIgnition = 10;
        public const int TremorScorchMastery = 11;

        // Red capstones (12..13) — mutually exclusive
        public const int UnbreakableTiantui = 12;
        public const int PerfectedFlurry = 13;

        // Talent tuning constants
        public const float QuickloadCastReduction = 0.30f;
        public const float QuickloadCooldownReduction = 1.0f;
        public const int WhiteHeatBonusMaxStacks = 4;
        public const float WhiteHeatBonusDps = 4f;
        public const float TiantuiStrideMoveSpeed = 18f;
        public const float InnerGritGainMultiplier = 1.25f;
        public const float ShinTemperingBonusDr = 8f;
        public const float ShinTemperingBonusMs = 25f;
        public const float CapoPhysiqueBonusStat = 14f;
        public const float ScorchedSteelBonusPerStack = 8f;
        public const float PredatorGazeBonusDuration = 2.0f;
        public const float PredatorGazeBonusAmpPct = 6f;
        public const float UnbreakableCapstoneChipRatio = 0.50f;
        public const int UnbreakableCapstoneBurnStacks = 2;
        public const float PerfectedFlurryShinCdRate = 1.35f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.LeiHeng && unit.HasTalent(index);

        public static bool HasQuickload(Unit unit) => Has(unit, Quickload);
        public static bool HasWhiteHeat(Unit unit) => Has(unit, WhiteHeat);
        public static bool HasTiantuiStride(Unit unit) => Has(unit, TiantuiStride);
        public static bool HasInnerGrit(Unit unit) => Has(unit, InnerGrit);
        public static bool HasShinTempering(Unit unit) => Has(unit, ShinTempering);
        public static bool HasCapoPhysique(Unit unit) => Has(unit, CapoPhysique);
        public static bool HasScorchedSteel(Unit unit) => Has(unit, ScorchedSteel);
        public static bool HasPredatorGaze(Unit unit) => Has(unit, PredatorGaze);
        public static bool HasThumbMunitions(Unit unit) => Has(unit, ThumbMunitions);
        public static bool HasBlastVault(Unit unit) => Has(unit, BlastVault);
        public static bool HasSavageIgnition(Unit unit) => Has(unit, SavageIgnition);
        public static bool HasTremorScorchMastery(Unit unit) => Has(unit, TremorScorchMastery);
        public static bool HasUnbreakableTiantui(Unit unit) => Has(unit, UnbreakableTiantui);
        public static bool HasPerfectedFlurry(Unit unit) => Has(unit, PerfectedFlurry);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.LeiHeng) return;
            LeiHengD.Of(hero)?.SyncTalents(sim, hero, unlockedNodeIndex == ThumbMunitions);
            if (!HasBlastVault(hero))
                LeiHengBlastVault.Of(hero)?.CancelActive(sim, hero);
        }
    }
}
