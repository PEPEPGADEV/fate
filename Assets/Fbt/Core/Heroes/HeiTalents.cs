namespace Fbt.Core
{
    /// <summary>
    /// Hei talent node indices and tuning constants (mapped onto <see cref="TalentCatalog.HeiTree"/>).
    /// </summary>
    public static class HeiTalents
    {
        // White talents (0..7)
        /// <summary>White 1 — Extra Wire Charge («Запасная катушка»): grants +1 max charge to HeiW.</summary>
        public const int ExtraWireCharge = 0;
        /// <summary>White 2 — Contractor Agility («Хладнокровие жнеца»): passive +10 Agility.</summary>
        public const int ContractorAgility = 1;
        /// <summary>White 3 — Bulletproof Coat («Укреплённый плащ»): passive +200 Max HP and +25 Move Speed.</summary>
        public const int BulletproofCoat = 2;
        /// <summary>White 4 — High Voltage Wire («Высокое напряжение»): Q +200 range, +15% shock slow; Q2 wall slam +0.35× AGI.</summary>
        public const int HighVoltageWire = 3;
        /// <summary>White 5 — Shadow Step («Шаг в тени»): E +130 dash distance, +100 ambush radius, +1.0 s ambush/invis duration.</summary>
        public const int ShadowStep = 4;
        /// <summary>White 6 — Conductive Overload («Пробой изоляции»): T +0.50× AGI conductive bonus; electrified prop surge lasts +0.5 s.</summary>
        public const int ConductiveOverload = 5;
        /// <summary>White 7 — Steel Thread Mastery («Тонкая паутина»): F +0.65× AGI web-lock damage and LVL 1 360° shield while weaving.</summary>
        public const int SteelThreadMastery = 6;
        /// <summary>White 8 — Night Eyes («Ночной хищник»): passive +250 vision radius and +15% R damage.</summary>
        public const int NightEyes = 7;

        // Yellow talents (8..11)
        /// <summary>
        /// Yellow 1 — Shadow Double («Теневой двойник»): grants a second E dash within the ambush window
        /// (blocked by buildings), electrifies conductive street props Hei passes near, and spawns an
        /// opposite-side shadow clone during E backstab strikes.
        /// </summary>
        public const int ShadowDouble = 8;

        /// <summary>
        /// Yellow 2 — Fake Death («Притворная смерть»): unlocks an active trigger on D; while armed, taking
        /// enemy damage fakes Hei's death to enemies (corpse, kill feed, top bar) and leaps Hei away in
        /// chameleon camouflage (broken on taking or dealing damage).
        /// </summary>
        public const int FakeDeath = 9;

        /// <summary>
        /// Yellow 3 — Phantom Storm («Неотвратимый шквал»): lowers R cast time to 0.8 s, grants anti-stun during
        /// cast, allows targeting an enemy within 450 u, and speeds up R strikes &amp; total duration by 30%.
        /// </summary>
        public const int PhantomStorm = 10;

        /// <summary>
        /// Yellow 4 — Dagger Network («Сеть клинков»): grants 5 rechargeable electric dagger charges thrown via
        /// auto-attack (slowing movement and dashes + shock damage without stun), and buffs F (+25% projectile
        /// speed, 2.0 s web trap duration).
        /// </summary>
        public const int DaggerNetwork = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>
        /// Red 1 — Shadow Infiltration («Тень Контрактора»): usable both in Buy Phase (enemy picker) and in combat
        /// (targeting an enemy beyond 450 u, or at any distance without Yellow R; R on self casts normal R).
        /// After a short enter-shadow sink animation, Hei hides inside the enemy's shadow; recasting R fires rapid
        /// R strikes around the host before bursting out in an AoE slash + directional dash and 700 MS for 1.5 s.
        /// </summary>
        public const int ShadowInfiltration = 12;

        /// <summary>
        /// Red 2 — Sky Reaper («ГРОЗА ЧЛЕНОВ»): W gains +1 max charge, can grapple onto allied heroes,
        /// and flying through an enemy snatches them skyward, tosses them higher into open air, carves 4 mid-air
        /// slashes, and slams them down into the ground.
        /// </summary>
        public const int SkyReaper = 13;

        // White talents (0..7) tuning
        public const int ExtraWireBonusWCharges = 1;
        public const float ContractorAgilityBonus = 10f;
        public const float BulletproofCoatMaxHealthBonus = 200f;
        public const float BulletproofCoatMoveSpeedBonus = 25f;
        public const float HighVoltageQRangeBonus = 200f;
        public const float HighVoltageQSlowBonus = 15f;
        public const float HighVoltageQ2WallBonusAgiMult = 0.30f;
        public const float ShadowStepDashDistanceBonus = 130f;
        public const float ShadowStepAmbushRadiusBonus = 100f;
        public const float ShadowStepDurationBonus = 1.0f;
        public const float ConductiveOverloadTBonusAgiMult = 0.42f;
        public const float ConductiveOverloadPropSurgeDurationBonus = 0.5f;
        public const float SteelThreadFLockBonusAgiMult = 0.55f;
        public const float NightEyesVisionBonus = 250f;
        public const float NightEyesRDamageMultiplier = 1.15f;

        // Electrified prop self-surge tuning
        public const float ElectricPropSurgeMoveSpeed = 700f;
        public const float ElectricPropSurgeDuration = 1.0f;
        public const float ElectricPropSurgeIcd = 1.15f;
        public const float ElectricPropSurgeExtendEDuration = 1.0f;
        public const float ElectricPropSurgeExtendEIcd = 1.15f;
        public const float ElectricPropSurgeExtendEMaxTotal = 4.0f;

        public const float ShadowDoubleDamageRatio = 0.45f;
        public const float ShadowDoubleElectrifyRadius = 145f;
        public const float ShadowDoubleElectrifyDuration = 6.0f;
        public const float ShadowDoubleElectrifyShockRange = 155f;
        public const float ShadowDoubleElectrifyAgiMult = 0.55f;
        public const float ShadowDoubleElectrifyStun = 0.20f;
        public const int ShadowDoubleBonusQCharges = 1;
        public const float ShadowDoubleQDamageMult = 1.25f;
        public const float ShadowDoubleQTetherDurationBonus = 1.0f;

        // AoE R dagger ring scatter tuning
        public const int AoERDaggerRingCount = 6;
        public const float AoERDaggerRingRadius = 330f;

        public const float FakeDeathArmDuration = 4.0f;
        public const float FakeDeathCooldown = 150.0f;
        public const float FakeDeathInvisDuration = 3.5f;
        public const float FakeDeathLeapDistance = 360f;
        public const float FakeDeathLeapSpeed = 1350f;
        public const float FakeDeathMoveSpeedBonusPercent = 25f;

        // Yellow 3 (Phantom Storm) tuning
        public const float PhantomStormCastTime = 0.8f;
        public const float PhantomStormTargetRange = 450f;
        public const float PhantomStormSpeedMultiplier = 1.30f;

        // Basekit Dagger Network + Yellow 4 (Dagger Network) tuning
        public const int DaggerBaseMaxCharges = 3;
        public const int DaggerTalentBonusCharges = 3;
        public const int DaggerMaxCharges = DaggerBaseMaxCharges + DaggerTalentBonusCharges;
        public const float DaggerChargeRestoreTime = 7.0f;
        public const float DaggerTalentChargeRestoreTime = 5.5f;
        public const float DaggerThrowRange = 760f;
        public const float DaggerTalentRangeBonus = 120f;
        public const float DaggerProjectileSpeed = 2800f;
        public const float DaggerLifetime = 7.0f;
        public const float DaggerMaxLinkRange = 560f;
        public const float DaggerNodeRadius = 110f;
        public const float DaggerWireTouchRadius = 56f;
        public const float DaggerWireSlowPercent = 72f;
        public const float DaggerWireSlowDuration = 0.55f;
        public const float DaggerWireShockInterval = 0.40f;
        public const float DaggerHitAgiMult = 0.50f;
        public const float DaggerWireShockAgiMult = 0.38f;
        public const float DaggerTalentShockBonusAgiMult = 0.17f;
        public const float DaggerAttackInterval = 0.42f;
        public const float DaggerAttackPoint = 0.14f;
        public const float DaggerNetworkFSpeedMultiplier = 1.25f;
        public const float DaggerNetworkFRangeBonus = 240f;
        public const float DaggerNetworkFWebDuration = 2.0f;
        public const float DaggerVolleyThrowInterval = 0.068f;
        public const float DaggerVolleyCooldown = 30.0f;
        public const float DaggerVolleyGravityScale = 0.14f;
        public const float DaggerVolleyMaxFallSpeed = -140f;
        public const float DaggerVolleyMinHeight = 160f;
        public const float DaggerVolleyWaitDuration = 0.16f;
        public const float DaggerVolleyRingRadius = 135f;
        public const float DaggerVolleyTeleportHeight = 460f;
        public const float DaggerVolleySlamBonusAgiMultPerDagger = 0.30f;
        public const float DaggerVolleySlamRadiusBonus = 50f;
        public const int DaggerVolleySlamCombatLevel = 2;
        public const float DaggerAirHoverHeight = 380f;
        public const float DaggerAirHoverDuration = 3.2f;
        public const float DaggerAirLaunchSpeed = 2400f;
        public const float DaggerAirFallSpeed = 1350f;
        public const float DaggerAirThrowRangeMultiplier = 1.55f;
        public const float DaggerQAirTargetRangeMultiplier = 1.45f;
        public const float DaggerAirMoveMaxRange = 1400f;
        public const float DaggerConsumeDamageMultiplier = 1.25f;
        public const float DaggerPropElectrifyDuration = 6.0f;
        public const float DaggerPropElectrifyShockRange = 155f;
        public const float DaggerPropElectrifyAgiMult = 0.55f;
        public const float DaggerPropElectrifyStun = 0.20f;

        // Aerial W prop spin-throw empowerment (vs ground Q2 prop throw)
        public const float AirPropThrowDamageMultiplier = 1.40f;
        public const float AirPropThrowStunBonus = 0.35f;

        // Taking enemy damage during W interrupts W and knocks Hei down with a stun.
        public const float WInterruptAirStunDuration = 0.90f;
        public const float WInterruptGroundStunDuration = 0.65f;

        // Red 1 tuning
        public const float ShadowEnterDuration = 0.55f;
        public const float ShadowFollowMaxDuration = 30.0f;
        public const float ShadowFromWMaxDuration = 5.0f;
        public const float ShadowChargeDuration = 3.5f;
        public const float ShadowChargeMinRadius = 250f;
        public const float ShadowAutoElectrifyRadius = 450f;
        public const float ShadowChargeMaxRadius = 1000f;
        public const int ShadowPropMaxLaunchCount = 24;
        public const float ShadowPropSpeedMin = 1350f;
        public const float ShadowPropSpeedMax = 2150f;
        public const float ShadowPropHeavyAgiMult = 0.42f;
        public const float ShadowPropLightAgiMult = 0.30f;
        public const float ShadowPropHeavyStun = 0.25f;
        public const float ShadowPropLightStun = 0.15f;
        public const float ShadowPropElectrifyDuration = 5.0f;
        public const float ShadowPropShockRange = 155f;
        public const float ShadowPropShockAgiMult = 0.64f;
        public const float ShadowPropShockStun = 0.22f;
        public const int ShadowExitStrikeCount = 5;
        public const float ShadowExitStrikeInterval = 0.075f;
        public const float ShadowExitStrikeAgiMult = 0.38f;
        public const float ShadowExitDashDistance = 280f;
        public const float ShadowExitDashSpeed = 1550f;
        public const float ShadowExitHitRadius = 185f;
        public const float ShadowExitOriginRadius = 230f;
        public const float ShadowExitAgiMult = 1.40f;
        public const float ShadowExitStun = 0.35f;
        public const float ShadowExitMoveSpeed = 700f;
        public const float ShadowExitHasteDuration = 1.5f;

        // Red 2 tuning
        public const int SkyReaperBonusWCharges = 1;
        public const float SkyReaperTargetCooldown = 3.0f;
        public const float SkyReaperGrabRadius = 135f;
        public const float SkyReaperMaxGrabHeight = 380f;
        public const float SkyReaperCarryDuration = 0.44f;
        public const float SkyReaperTossStartTime = 0.28f;
        public const float SkyReaperCarryMidHeight = 380f;
        public const float SkyReaperPeakHeight = 530f;
        public const int SkyReaperSlashCount = 4;
        public const float SkyReaperSlashInterval = 0.145f;
        public const float SkyReaperSlashAgiMult = 0.78f;
        public const float SkyReaperSlamVictimAgiMult = 1.58f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.Hei && unit.HasTalent(index);

        public static bool HasExtraWireCharge(Unit unit) => Has(unit, ExtraWireCharge);
        public static bool HasContractorAgility(Unit unit) => Has(unit, ContractorAgility);
        public static bool HasBulletproofCoat(Unit unit) => Has(unit, BulletproofCoat);
        public static bool HasHighVoltageWire(Unit unit) => Has(unit, HighVoltageWire);
        public static bool HasShadowStep(Unit unit) => Has(unit, ShadowStep);
        public static bool HasConductiveOverload(Unit unit) => Has(unit, ConductiveOverload);
        public static bool HasSteelThreadMastery(Unit unit) => Has(unit, SteelThreadMastery);
        public static bool HasNightEyes(Unit unit) => Has(unit, NightEyes);

        public static bool HasShadowDouble(Unit unit) => Has(unit, ShadowDouble);
        public static bool HasFakeDeath(Unit unit) => Has(unit, FakeDeath);
        public static bool HasPhantomStorm(Unit unit) => Has(unit, PhantomStorm);
        public static bool HasDaggerNetwork(Unit unit) => Has(unit, DaggerNetwork);
        public static bool HasShadowInfiltration(Unit unit) => Has(unit, ShadowInfiltration);
        public static bool HasSkyReaper(Unit unit) => Has(unit, SkyReaper);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNode)
        {
            if (hero == null || hero.Loadout != Loadouts.Hei) return;
            HeiQ.Of(hero)?.OnTalentsChanged(hero, unlockedNode);
            HeiW.Of(hero)?.OnTalentsChanged(hero, unlockedNode);
            HeiDaggerNetwork.Of(hero)?.OnTalentsChanged(hero, unlockedNode);
        }
    }
}
