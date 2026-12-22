using System;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa Crabro talent node indices, constants, and synchronization hooks for <see cref="TalentCatalog.VespaTree"/>.
    /// </summary>
    public static class VespaTalents
    {
        // White talents (0..7): Left edge (0,1,3), Right edge (4,5,7), Eyes (2,6)
        public const int HigherSpeedMovement = 0;
        public const int HarpoonOfReverberation = 1;
        public const int MangMastery = 2;
        public const int Relic = 3;
        public const int ProtectionOfHeart = 4;
        public const int PerfectAttunement = 5;
        public const int ShinMastery = 6;
        public const int Instinct = 7;

        // Yellow talents (8..11): Left wing (8,9), Right wing (10,11) — no per-wing exclusion
        public const int Beesting = 8;
        public const int Waspsting = 9;
        public const int MaximizeSpeed = 10;
        public const int CautiousMovement = 11;

        // Red talents (12..13): Split stinger (1 of 2)
        public const int GungnirMastery = 12;
        public const int Hwando = 13;

        // Gameplay tuning defaults (KV-backed values live on VespaD / VespaT / VespaW / VespaE where applicable)
        public const int HigherSpeedBonusCharges = 1;
        public const int HarpoonReverbBonusTremor = 2;
        public const float RelicAgiPerTremor = 0.18f;
        public const float MaximizeSpeedCooldownReduction = 1.0f;
        public const float ShinMasteryBonusDrPercent = 10f;
        public const float ShinMasteryBonusMoveSpeed = 30f;
        public const float ProtectionOfHeartBarrierPercent = 20f;
        public const float MangMasteryFirstStackAgi = 10f;
        public const float MangMasterySecondStackAgi = 20f;
        public const float WaspstingDamageAmpPerStack = 2f;
        public const float WaspstingStatReductionPerStack = 2f;
        public const float WaspstingStatDebuffDuration = 9f;
        public const float GungnirBaseCooldown = 20f;
        public const float GungnirHitCooldownReduction = 1f;
        public const float GungnirMinCooldown = 15f;
        public const float GungnirDashDamageMultiplier = 1.15f;
        public const int GungnirDashTremorStacks = 1;
        public const int InstinctR1ShieldLevel = 1;
        public const float HwandoShinLifestealPercent = 20f;
        public const float HwandoWSlashStartDelay = 0.06f;
        public const float HwandoWSlashInterval = 0.15f;
        public const float HwandoWSlashStun = 0.18f;
        public const float HwandoWFollowMaxDistance = 500f;
        public const float HwandoWFollowSpeed = 1600f;
        public const int HwandoECombatLevel = 1;
        public const float HwandoECastTime = 0.45f;
        public const float HwandoECooldown = 14f;
        public const float HwandoEDamageMultiplier = 3.4f;
        public const float HwandoEWaveRange = 1050f;
        public const float HwandoEWaveSpeed = 2850f;
        public const float HwandoEWaveRadius = 320f;
        public const int HwandoETremorStacks = 3;
        public const float HwandoEMeleeStun = 0.3f;
        public const float HwandoEMeleeKnockback = 160f;
        public const float HwandoEMeleeKnockbackDuration = 0.15f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Vespa && unit.HasTalent(index);

        public static bool HasHigherSpeedMovement(Unit unit) => Has(unit, HigherSpeedMovement);
        public static bool HasHarpoonOfReverberation(Unit unit) => Has(unit, HarpoonOfReverberation);
        public static bool HasMangMastery(Unit unit) => Has(unit, MangMastery);
        public static bool HasRelic(Unit unit) => Has(unit, Relic);
        public static bool HasProtectionOfHeart(Unit unit) => Has(unit, ProtectionOfHeart);
        public static bool HasPerfectAttunement(Unit unit) => Has(unit, PerfectAttunement);
        public static bool HasShinMastery(Unit unit) => Has(unit, ShinMastery);
        public static bool HasInstinct(Unit unit) => Has(unit, Instinct);
        public static bool HasBeesting(Unit unit) => Has(unit, Beesting);
        public static bool HasWaspsting(Unit unit) => Has(unit, Waspsting);
        public static bool HasMaximizeSpeed(Unit unit) => Has(unit, MaximizeSpeed);
        public static bool HasCautiousMovement(Unit unit) => Has(unit, CautiousMovement);
        public static bool HasGungnirMastery(Unit unit) => Has(unit, GungnirMastery);
        public static bool HasHwando(Unit unit) => Has(unit, Hwando);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Vespa) return;
            var w = VespaW.Of(hero);
            w?.SyncMaxCharges(hero, grantBonusCharge: unlockedNodeIndex == HigherSpeedMovement);
            if (!HasHwando(hero))
            {
                w?.CancelHwandoFlurry(sim, hero);
                VespaHwandoD.Of(hero)?.CancelActive(sim, hero);
            }
            VespaD.Of(hero)?.SyncTalents(sim, hero);
            if (!HasCautiousMovement(hero))
                VespaGuard.Of(hero)?.CancelActive(sim, hero);
            if (HasGungnirMastery(hero))
                VespaQ.Of(hero)?.ConsumeRecast();
            VespaT.Of(hero)?.SyncGungnirTalent(sim, hero, unlockedNodeIndex == GungnirMastery);
        }
    }
}
