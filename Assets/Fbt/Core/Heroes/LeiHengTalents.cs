using System;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng talent node indices, constants, and synchronization hooks for <see cref="TalentCatalog.LeiHengTree"/>.
    /// </summary>
    public static class LeiHengTalents
    {
        // White talents (0..7, unrestricted)
        /// <summary>Reload Mastery: Reloading (D) reduces Q, W, E, R cooldowns by 1 s.</summary>
        public const int ReloadMastery = 0;
        /// <summary>Beastly Instinct: +10% damage against targets whose current HP is greater than Lei Heng's.</summary>
        public const int BeastlyInstinct = 1;
        /// <summary>Let's Dance: full charge on Q and W adds +20% dash speed.</summary>
        public const int LetsDance = 2;
        /// <summary>The Thumb: 20% discount in the Base Shop including personal Relic (Black Market excluded).</summary>
        public const int TheThumb = 3;
        /// <summary>Bigger Weapons: cylinder holds 8 rounds instead of 6; reload restores all 8.</summary>
        public const int BiggerWeapons = 4;
        /// <summary>Staggering Strength: Q and W dashes stun hit enemies for 0.3 s.</summary>
        public const int StaggeringStrength = 5;
        /// <summary>Blade Deflection: Lei Heng's melee strikes (not dashes) reflect LVL 1 enemy projectiles.</summary>
        public const int BladeDeflection = 6;
        /// <summary>Powder Choke: enemies afflicted by Burn suffer -10% move speed and -25% healing received.</summary>
        public const int PowderChoke = 7;

        // Yellow talents (8..11, unrestricted combination)
        /// <summary>The Thumb's Officer, Capo IIII: LVL 2 projectile defense during Reload; melee skill hit triggers stunning Double Slash counter then refills ammo.</summary>
        public const int CapoIIII = 8;
        /// <summary>Tiantui Star's Blade [天退星刀]: converts Tremor to Tremor - Scorch (bonus Burn-scaled damage + 1 Burn on burst), fully entangling with other Tremor types.</summary>
        public const int TiantuiStarsBlade = 9;
        /// <summary>Winged Tiger: unlocks T directional bullet-spend dash (0 CD, up to 3 uses before reload; under Shin becomes bullet-free on 8 s CD).</summary>
        public const int WingedTiger = 10;
        /// <summary>Chachihu's Hunt [揷翅虎]: F becomes repeatable with 15 s CD, reveals Prey through fog, Prey is undispellable, and can target enemy Masters trapping them in battle for 3 s.</summary>
        public const int UnrelentingHunt = 11;

        // Red talents (12..13, pick 1 of 2)
        /// <summary>Lei Heng: Extreme Strength [極力] (never decreases, max 20, +0.35% MR &amp; +1.05% dash speed/stack), 0.7%/s HP regen after 5 s OOC, 1×/round reload (+1 Tremor on all skills), -15% all dmg (except Burn), +0.525× base multiplier on R, Shin after 6 rounds spent (-10.5% dmg taken, 14% skill lifesteal, unstoppable Q/W/E, Capo IIII counter &amp; R leap).</summary>
        public const int LeiHengRed = 12;
        /// <summary>Tiantui Star [天退星]: reload activates Savage Tigermark Rounds (faster dashes, 2× Burn), +5 max Burn stacks (20 -> 25), R spends 1 bullet instead of the whole cylinder, +1 Overheat per round spent (-3% out / +3% in, clears 15 s OOC, deferred until after R slam / G finisher), -2 s CD on Q/W/E/R/F per round spent, +1 attack LVL loaded / -1 attack LVL empty.</summary>
        public const int TiantuiStar = 13;

        // Red 1 tuning
        public const int ExtremeStrengthMaxStacks = 20;
        public const float ExtremeStrengthMrPerStack = 0.0035f;
        public const float ExtremeStrengthDashSpeedPctPerStack = 1.05f;
        public const float OutOfCombatRegenDelay = 5f;
        public const float OutOfCombatRegenPctPerSec = 0.7f;
        public const int Red1BonusTremor = 1;
        public const float Red1DamageFactor = 0.85f;
        public const float Red1TanglecleaverBaseBonus = 0.525f;
        public const int ShinRequiredRoundsSpent = 6;
        public const float ShinDamageReductionPct = 10.5f;
        public const float ShinSkillLifestealPct = 14f;

        // Red 2 tuning
        public const int TiantuiStarBurnMaxStacksBonus = 5;
        public const float OverheatOutgoingPctPerStack = 3f;
        public const float OverheatIncomingAmpPctPerStack = 3f;
        public const float OverheatOutOfCombatClearTime = 15f;
        public const float BulletSpendCooldownReduction = 2f;
        public const int LoadedLevelBonus = 1;
        public const int EmptyLevelPenalty = -1;

        // Yellow tuning
        public const int CapoProjectileDefenseLevel = 2;
        public const int CapoCounterCombatLevel = 3;
        public const float CapoCounterTriggerRange = 500f;
        public const float CapoCounterInstantSlashRange = 240f;
        public const float CapoCounterGapDashSpeed = 3800f;
        public const float CapoCounterStunHit1 = 0.35f;
        public const float CapoCounterStunHit2 = 0.45f;
        public const int ScorchBonusBurnStacks = 1;
        public const int WingedTigerMaxUses = 3;
        public const float WingedTigerShinCooldown = 8f;
        public const float UnrelentingHuntCooldown = 15f;
        public const float PreyMasterTrapDuration = 3f;

        // White tuning
        public const float ReloadMasteryCooldownReduction = 1f;
        public const float BeastlyInstinctDamageBonusPct = 10f;
        public const float LetsDanceDashSpeedBonusPct = 20f;
        public const float TheThumbShopDiscountPct = 20f;
        public const int BiggerWeaponsBonusAmmo = 2;
        public const float StaggeringStrengthStunDuration = 0.3f;
        public const int BladeDeflectionMaxLevel = 1;
        public const float BladeDeflectionWindow = 0.12f;
        public const float PowderChokeMoveSlowPct = BurnModifier.ChokeMoveSlowPct;
        public const float PowderChokeHealReductionPct = BurnModifier.ChokeHealReductionPct;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.LeiHeng && unit.HasTalent(index);

        public static bool HasReloadMastery(Unit unit) => Has(unit, ReloadMastery);
        public static bool HasBeastlyInstinct(Unit unit) => Has(unit, BeastlyInstinct);
        public static bool HasLetsDance(Unit unit) => Has(unit, LetsDance);
        public static bool HasTheThumb(Unit unit) => Has(unit, TheThumb);
        public static bool HasBiggerWeapons(Unit unit) => Has(unit, BiggerWeapons);
        public static bool HasStaggeringStrength(Unit unit) => Has(unit, StaggeringStrength);
        public static bool HasBladeDeflection(Unit unit) => Has(unit, BladeDeflection);
        public static bool HasPowderChoke(Unit unit) => Has(unit, PowderChoke);

        public static bool HasCapoIIII(Unit unit) => Has(unit, CapoIIII);
        public static bool HasTiantuiStarsBlade(Unit unit) => Has(unit, TiantuiStarsBlade);
        public static bool HasWingedTiger(Unit unit) => Has(unit, WingedTiger);
        public static bool HasUnrelentingHunt(Unit unit) => Has(unit, UnrelentingHunt);
        public static bool HasLeiHengRed(Unit unit) => Has(unit, LeiHengRed);
        public static bool HasTiantuiStar(Unit unit) => Has(unit, TiantuiStar);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.LeiHeng) return;
            LeiHengD.Of(hero)?.SyncTalents(sim, hero, unlockedNodeIndex);
            LeiHengF.Of(hero)?.SyncTalents(sim, hero);
            if (!HasWingedTiger(hero))
                LeiHengT.Of(hero)?.CancelActive(sim, hero);
        }
    }
}
