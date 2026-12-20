using System;

namespace Fbt.Core
{
    /// <summary>
    /// Ricardo 14-node talent tree indices (8 White / 4 Yellow / 2 Red) and tuning constants.
    /// </summary>
    public static class RicardoTalents
    {
        // White (0..7)
        public const int ThickSkin = 0;
        public const int HeavyKnuckles = 1;
        public const int StreetStride = 2;
        public const int JaggedStrikes = 3;
        public const int IronGuard = 4;
        public const int RelentlessBrawler = 5;
        public const int LongGrudge = 6;
        public const int CrushingImpact = 7;

        // Yellow (8..11)
        public const int Vengeance = 8;
        public const int DontResist = 9;
        public const int BrushItOff = 10;
        public const int StrictRules = 11;

        // Red (12..13, mutually exclusive)
        public const int TheFamily = 12;
        public const int TheMiddle = 13;

        // White tuning (simple stat / single-mechanic bonuses; no CD reductions, no MR boosts)
        public const float ThickSkinHpBonus = 200f;
        public const float HeavyKnucklesStrBonus = 10f;
        public const float StreetStrideMsBonus = 30f;
        public const int JaggedStrikesExtraBleed = 1;
        public const float IronGuardBarrierMissingHpPctBonus = 8f;
        public const float IronGuardBarrierMinBonus = 80f;
        public const float RelentlessBrawlerStrMult = 0.15f;
        public const float LongGrudgeMarkDurationBonus = 8.0f;
        public const float LongGrudgeDecayDurationBonus = 3.0f;
        public const float CrushingImpactWallDamagePct = 35f;
        public const float CrushingImpactWallStunBonus = 0.25f;

        // Yellow: Vengeance ("Книга обид")
        public const float VengeanceTriggerCooldown = 6.0f;
        public const int VengeanceTriggerStacks = 2;
        public const float VengeanceMarkedDamagePct = 20f;
        public const int VengeanceMarkedBleedMultiplier = 2;

        // Yellow: Don't Resist and Accept Your Punishments
        public const int DontResistBaseHits = 3;
        public const int DontResistMidHits = 4;
        public const int DontResistMaxHits = 5;

        // Yellow: Brush it Off
        public const float BrushItOffRegenPctPerSec = 0.75f;
        public const float BrushItOffPointDashCooldown = 8.0f;

        // Yellow: Strict Rules
        public const int RuleNone = 0;
        public const int RuleNoMaster = 1;
        public const int RuleNoCombo = 2;
        public const int RuleNoBeer = 3;
        public const int RuleNoSlacking = 4;
        public const int RuleHaram = 5;
        public const int RuleDontTouchDad = 6;
        public const int RuleEndure = 7;
        public const int RuleCount = 7;
        public const float StrictRuleActiveDuration = 15.0f;
        public const float StrictRuleViolationDurationPenalty = 2.0f;
        public const float StrictRulePenaltyDuration = 30.0f;
        public const float StrictRulePenaltyMr = -0.15f;
        public const float StrictRulePenaltyAllStats = -15f;
        public const float StrictRuleEnemyStunDuration = 0.5f;
        public const float StrictRuleSelfStunDuration = 3.0f;
        public const float StrictRuleStillThreshold = 1.5f;
        public const float StrictRuleDamageThreshold = 1250f;
        public const float StrictRulePickWindow = 15.0f;
        public const float StrictRuleBlinkRange = 1000f;
        public const float StrictRuleBlinkCooldown = 10.0f;
        public const int StrictRuleMinActivationSeconds = 10;
        public const int StrictRuleMaxActivationSeconds = 90;

        // Red: The Family ("БРАТАААН!")
        public const float TheFamilyAuraRadius = 1000f;
        public const float TheFamilyGuardRange = 1200f;
        public const float TheFamilyGuardDuration = 1.0f;
        public const float TheFamilyGuardCooldown = 18.0f;
        public const float TheFamilyPushDistance = 520f;
        public const float TheFamilyPushDuration = 0.36f;
        public const int TheFamilyAllyStackMultiplier = 2;
        public const float TheFamilyPassiveRedirectPct = 10f;
        public const float TheFamilyAllAlliesStrBonus = 20f;

        // Red: The Middle ("Tatoos Overload")
        public const float TheMiddleOverloadDuration = 8.0f;
        public const float TheMiddleOverloadCooldown = 28.0f;
        public const float TheMiddleOverloadMrBonus = 0.15f;
        public const float TheMiddleOverloadCdRate = 2.0f;
        public const float TheMiddleCrashDuration = 25.0f;
        public const float TheMiddleCrashAllStats = -20f;
        public const float TheMiddleCrashMr = -0.30f;
        public const float TheMiddleCrashMs = -50f;
        public const int TheMiddleMaxMarks = 3;

        public static bool IsRicardo(Unit u) => u != null && u.Loadout == Loadouts.Ricardo;

        public static bool HasThickSkin(Unit u) => IsRicardo(u) && u.HasTalent(ThickSkin);
        public static bool HasHeavyKnuckles(Unit u) => IsRicardo(u) && u.HasTalent(HeavyKnuckles);
        public static bool HasStreetStride(Unit u) => IsRicardo(u) && u.HasTalent(StreetStride);
        public static bool HasJaggedStrikes(Unit u) => IsRicardo(u) && u.HasTalent(JaggedStrikes);
        public static bool HasIronGuard(Unit u) => IsRicardo(u) && u.HasTalent(IronGuard);
        public static bool HasRelentlessBrawler(Unit u) => IsRicardo(u) && u.HasTalent(RelentlessBrawler);
        public static bool HasLongGrudge(Unit u) => IsRicardo(u) && u.HasTalent(LongGrudge);
        public static bool HasCrushingImpact(Unit u) => IsRicardo(u) && u.HasTalent(CrushingImpact);

        public static bool HasVengeance(Unit u) => IsRicardo(u) && u.HasTalent(Vengeance);
        public static bool HasDontResist(Unit u) => IsRicardo(u) && u.HasTalent(DontResist);
        public static bool HasBrushItOff(Unit u) => IsRicardo(u) && u.HasTalent(BrushItOff);
        public static bool HasStrictRules(Unit u) => IsRicardo(u) && u.HasTalent(StrictRules);

        public static bool HasTheFamily(Unit u) => IsRicardo(u) && u.HasTalent(TheFamily);
        public static bool HasTheMiddle(Unit u) => IsRicardo(u) && u.HasTalent(TheMiddle);

        public static int CountAlliedHeroes(Simulation sim, Unit hero)
        {
            if (sim == null || hero == null) return 0;
            int count = 0;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u != hero && u.Kind == UnitKind.Hero && u.Team == hero.Team)
                    count++;
            }
            return count;
        }

        public static bool CanUnlockTheFamily(Simulation sim, Unit hero) =>
            sim == null || CountAlliedHeroes(sim, hero) > 0;

        public static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (!IsRicardo(hero) || sim == null) return;
            var d = RicardoD.Of(hero);
            if (d == null) return;

            if (unlockedNodeIndex == -1)
            {
                d.OnTalentsReset(sim, hero);
            }
            else if (unlockedNodeIndex == StrictRules)
            {
                d.OnStrictRulesUnlocked(sim, hero);
            }
        }
    }
}
