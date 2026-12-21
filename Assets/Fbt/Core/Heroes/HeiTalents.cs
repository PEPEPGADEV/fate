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
        /// Yellow 1 — Shadow Double («Теневой двойник»): grants a second E dash within the ambush window,
        /// electrifies conductive street props Hei passes near, and spawns an opposite-side shadow clone
        /// during E backstab strikes (plus Q charges/damage/tether bonuses).
        /// </summary>
        public const int ShadowDouble = 8;

        /// <summary>
        /// Yellow 2 — Fake Death («Притворная смерть»): unlocks an active trigger on D (fakes death on enemy damage
        /// and leaps away in chameleon camouflage), makes thrown daggers (A-click) and ground F pierce buildings/walls,
        /// and grants team vision around flying and planted daggers.
        /// </summary>
        public const int FakeDeath = 9;

        /// <summary>
        /// Yellow 3 — Air Volley («Залп клинков»): while airborne on W, unlocks pressing F (separate 30 s CD) to
        /// hurl all remaining electric daggers into a ring around the cursor, teleport above the center, and slam down
        /// with an empowered LVL 2 electric SS impact, and pressing T (separate 30 s CD) to plunge downward, damage
        /// and stun nearby enemies, electrify conductive props within 2000 u, and shut off arena lighting at night.
        /// </summary>
        public const int AirVolley = 10;

        /// <summary>
        /// Yellow 4 — Dagger Network («Сеть клинков»): upgrades electric dagger charges (3 → 6, 6.0 s recharge,
        /// longer range, higher wire shock damage) and buffs ground F (+240 range, +25% projectile speed, 2.0 s web trap).
        /// </summary>
        public const int DaggerNetwork = 11;

        // Red talents (12..13, mutually exclusive)
        /// <summary>
        /// Red 1 — Contractor's Judgment («Приговор Контрактора»): upgrades non-targeted AoE R (23 s CD, 0.8 s cast,
        /// +30% speed, 6-dagger ring scatter), allows casting targeted R during W, and unlocks
        /// targeted R on an enemy whose range (+50/stack up to 3, global at 4+) and effects scale with 0–5 lightning
        /// conditions (finisher-only → 7 strikes + finisher → pure single-impact strikes → 6-dagger ring → global
        /// range → 750 u prop electrify + 1500 u electrified prop pull), applying a 15 s reveal + 9%/stack
        /// Hei-specific sight reduction debuff and 20 s + 3.5 s/stack CD.
        /// </summary>
        public const int ContractorJudgment = 12;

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
        /// <summary>Basekit passive night vision bonus granted to Hei whenever <see cref="Simulation.IsNight"/> is true.</summary>
        public const float NightPassiveVisionBonus = 200f;

        // Electrified prop self-surge & shock slow tuning
        public const float ElectrifiedPropSlowPercent = 99f;
        public const float ElectrifiedPropSlowDuration = 0.45f;
        public const float ElectricPropSurgeMoveSpeed = 600f;
        public const float ElectricPropSurgeDuration = 1.0f;
        public const float ElectricPropSurgeIcd = 1.15f;
        public const float ElectricPropSurgeExtendEDuration = 1.0f;
        public const float ElectricPropSurgeExtendEIcd = 1.15f;
        public const float ElectricPropSurgeExtendEMaxTotal = 2.0f;

        public const float ShadowDoubleDamageRatio = 0.45f;
        public const float ShadowDoubleElectrifyRadius = 145f;
        public const float ShadowDoubleElectrifyDuration = 6.0f;
        public const float ShadowDoubleElectrifyShockRange = 100f;
        public const float ShadowDoubleElectrifyAgiMult = 0.55f;
        public const float ShadowDoubleElectrifyStun = 0f;
        public const int ShadowDoubleBonusQCharges = 1;
        public const float ShadowDoubleQDamageMult = 1.25f;
        public const float ShadowDoubleQTetherDurationBonus = 1.0f;

        // AoE R dagger ring scatter tuning (ring count equals Hei's max dagger charges: 3 base, 6 with Yellow 4)
        public const float AoERDaggerRingRadius = 330f;

        public const float FakeDeathArmDuration = 4.0f;
        public const float FakeDeathCooldown = 150.0f;
        public const float FakeDeathInvisDuration = 3.5f;
        public const float FakeDeathLeapDistance = 360f;
        public const float FakeDeathLeapSpeed = 1350f;
        public const float FakeDeathMoveSpeedBonusPercent = 25f;
        public const float FakeDeathDaggerVisionRadius = 380f;

        // Red 1 (ContractorJudgment) tuning
        public const float RedRCastTime = 0.8f;
        public const float RedRAoECooldown = 23.0f;
        public const float RedRTargetRange = 450f;
        public const float RedRRangePerLightning = 50f;
        public const float RedRCastLeashBuffer = 350f;
        public const float RedRStormSpeedMultiplier = 1.30f;
        public const float RedRTargetBaseCooldown = 20.0f;
        public const float RedRCooldownPerLightning = 3.5f;
        public const float RedRIsolationRadius = 800f;
        public const float RedRMarkDuration = 15.0f;
        public const float RedRVisionReductionPerStackPct = 9.0f;
        public const float RedR5ElectrifyRadius = 750f;
        public const float RedR5PullRadius = 1500f;
        public const float RedR4ShadowMaxDuration = 5.0f;
        public const float RedR5ShadowMaxDuration = 10.0f;
        public const int RedR5PropMaxLaunchCount = 24;
        public const float RedR5PropSpeedMin = 1350f;
        public const float RedR5PropSpeedMax = 2150f;
        public const float RedR5PropHeavyAgiMult = 0.42f;
        public const float RedR5PropLightAgiMult = 0.30f;
        public const float RedR5PropHeavyStun = 0f;
        public const float RedR5PropLightStun = 0f;
        public const float RedR5PropElectrifyDuration = 5.0f;
        public const float RedR5PropShockRange = 100f;
        public const float RedR5PropShockAgiMult = 0.64f;
        public const float RedR5PropShockStun = 0f;

        // Basekit Dagger Network + Yellow 4 (Dagger Network) tuning
        public const int DaggerBaseMaxCharges = 3;
        public const int DaggerTalentBonusCharges = 3;
        public const int DaggerMaxCharges = DaggerBaseMaxCharges + DaggerTalentBonusCharges;
        public const float DaggerChargeRestoreTime = 8.0f;
        public const float DaggerTalentChargeRestoreTime = 6.0f;
        public const float DaggerThrowRange = 760f;
        public const float DaggerTalentRangeBonus = 120f;
        public const float DaggerProjectileSpeed = 2800f;
        public const float DaggerLifetime = 7.0f;
        public const float DaggerMaxLinkRange = 560f;
        public const float DaggerNodeRadius = 110f;
        public const float DaggerWireTouchRadius = 56f;
        public const float DaggerWireSlowPercent = 45f;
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
        public const float DaggerVolleySlamBaseAgiMult = 1.85f;
        public const float DaggerVolleySlamBonusAgiMultPerDagger = 0.25f;
        public const float DaggerVolleySlamRadiusBonus = 50f;
        public const int DaggerVolleySlamCombatLevel = 2;

        // Yellow 3 (AirVolley) airborne W + T plunge & expanding electric wave tuning
        public const float AirTDropCooldown = 30.0f;
        public const float AirTDropWindupDuration = 0.14f;
        public const float AirTDropLandLock = 0.14f;
        public const int AirTDropSlamCombatLevel = 2;
        public const float AirTDropSlamRadius = 320f;
        public const float AirTDropSlamAgiMult = 3.50f;
        public const float AirTDropSlamStunDuration = 0.85f;
        public const float AirTDropElectrifyRadius = 2000f;
        public const float AirTDropElectrifyDuration = 6.0f;
        public const float AirTDropElectrifyShockRange = 100f;
        public const float AirTDropElectrifyAgiMult = 0.64f;
        public const float AirTDropElectrifyStun = 0f;
        public const float AirTDropWaveSpeed = 1850f;
        public const float AirTDropWaveBandWidth = 280f;
        public const int AirTDropWaveShockHits = 3;
        public const float AirTDropWaveShockInterval = 0.085f;
        public const float AirTDropWaveShockAgiMult = 0.20f;
        public const float AirTDropWaveSlowPercent = 35f;
        public const float AirTDropWaveSlowDuration = 0.30f;
        public const float AirTDropLightsOutDuration = 12.0f;
        public const float DaggerAirHoverHeight = 380f;
        public const float DaggerAirHoverDuration = 3.2f;
        public const float DaggerAirLaunchSpeed = 2400f;
        public const float DaggerAirFallSpeed = 1350f;
        public const float DaggerAirThrowRangeMultiplier = 1.55f;
        public const float DaggerQAirTargetRangeMultiplier = 1.45f;
        public const float DaggerAirMoveMaxRange = 1400f;
        public const float DaggerConsumeDamageMultiplier = 1.25f;
        public const float DaggerPropElectrifyDuration = 6.0f;
        public const float DaggerPropElectrifyShockRange = 100f;
        public const float DaggerPropElectrifyAgiMult = 0.55f;
        public const float DaggerPropElectrifyStun = 0f;

        // Aerial W prop spin-throw empowerment (vs ground Q2 prop throw)
        public const float AirPropThrowDamageMultiplier = 1.40f;
        public const float AirPropThrowStunBonus = 0.35f;

        // Taking enemy damage >= WInterruptMinDamage during W interrupts W and knocks Hei down with a stun.
        public const float WInterruptMinDamage = 25f;
        public const float WInterruptAirStunDuration = 0.90f;
        public const float WInterruptGroundStunDuration = 0.65f;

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
        public static bool HasAirVolley(Unit unit) => Has(unit, AirVolley);
        public static bool HasDaggerNetwork(Unit unit) => Has(unit, DaggerNetwork);
        public static bool HasContractorJudgment(Unit unit) => Has(unit, ContractorJudgment);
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
