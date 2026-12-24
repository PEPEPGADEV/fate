namespace Fbt.Core
{
    /// <summary>
    /// Okada Izo's 14-node talent emblem indices and tuning constants matching <see cref="TalentCatalog.OkadaTree"/>.
    /// Yellow 8..11 preserve all four original fate/balance attributes (SA1-SA4); Red 12..13 are mutually exclusive capstones.
    /// Zero talents modify or buff G (<see cref="OkadaCombo"/>).
    /// </summary>
    public static class OkadaTalents
    {
        // White nodes (0..7)
        /// <summary>White 0 — «Острота клинка»: +10 permanent Agility.</summary>
        public const int KeenBlade = 0;
        /// <summary>White 1 — «Шаг убийцы»: +150 Max Health and +25 Move Speed.</summary>
        public const int KillersStride = 1;
        /// <summary>White 2 — «Лёгкий шаг»: +150 Q cast/execute range and +0.35x AGI Q damage.</summary>
        public const int ReducedStep = 2;
        /// <summary>White 3 — «Закалённый всплеск»: +120 W backstep distance and +60 W slash radius.</summary>
        public const int SwiftFlash = 3;
        /// <summary>White 4 — «Глубокий разрез»: +120 E iaido lunge distance, +0.50x AGI E damage, +0.25 s E counter stun.</summary>
        public const int DeepCut = 4;
        /// <summary>White 5 — «Кровавый инстинкт»: -5 s D cooldown and +1.5 s passive Manslayer duration.</summary>
        public const int BloodInstinct = 5;
        /// <summary>White 6 — «Хватка клещей»: +150 F pincer cast range, +50 F radius, +0.25 s F stun, -2 s F CD.</summary>
        public const int ThroatMark = 6;
        /// <summary>White 7 — «Домен тишины»: +80 T domain radius and +10% T incoming damage reduction.</summary>
        public const int ShimatsukenTempo = 7;

        // Yellow nodes (8..11 — 4 fate/balance SA attributes, all 4 learnable)
        /// <summary>Yellow 8 (SA1) — «Фехтование стремительное, как сокол»: +0.90x AGI W, +1.20x AGI E/F, +0.12x AGI T hits &amp; +1.60x AGI T finisher.</summary>
        public const int FalconSwordplay = 8;
        /// <summary>Yellow 9 (SA2) — «Небо того дня»: passive Manslayer refreshes D/Q/W CDs, heals 25% Max HP, and reveals enemies within 2000 u for 5 s.</summary>
        public const int SkyOnThatDay = 9;
        /// <summary>Yellow 10 (SA3) — «Контрактор»: +3.0 s active D duration, +300 u passive D radius, and F Pincers grants 2.0 s Manslayer on cast.</summary>
        public const int Contractor = 10;
        /// <summary>Yellow 11 (SA4) — «Мечта наёмника»: +50% gold on kills/assists, -25% item cooldowns, and Q roots for 0.65 s.</summary>
        public const int MoneyMakerDream = 11;

        // Red nodes (12..13 — mutually exclusive capstones)
        /// <summary>Red 12 — «Бесконечный гений меча»: Q/E/F summon clones even without D (under D: +15% clone dmg &amp; +1 LVL), W hit under D reduces Q/E/F CD by 3 s.</summary>
        public const int SwordGenius = 12;
        /// <summary>Red 13 — «Хитокири Тосы»: Manslayer becomes undispellable and grants +20 AGI &amp; +80 MS; pressing T again triggers early emerge; stunned/rooted enemies take +20% Okada damage and E/T gain +1 LVL under D.</summary>
        public const int HitokiriOfTosa = 13;

        // White tuning
        public const float KeenBladeBonusAgi = 10f;
        public const float KillersStrideBonusHp = 150f;
        public const float KillersStrideBonusMs = 25f;
        public const float ReducedStepBonusQRange = 150f;
        public const float ReducedStepBonusQAgiMult = 0.35f;
        public const float SwiftFlashBonusWDistance = 120f;
        public const float SwiftFlashBonusWRadius = 60f;
        public const float DeepCutBonusEDashDist = 120f;
        public const float DeepCutBonusEAgiMult = 0.50f;
        public const float DeepCutBonusEStun = 0.25f;
        public const float BloodInstinctDCooldownReduction = 5.0f;
        public const float BloodInstinctPassiveDurationBonus = 1.5f;
        public const float ThroatMarkBonusFRange = 150f;
        public const float ThroatMarkBonusFRadius = 50f;
        public const float ThroatMarkBonusFStun = 0.25f;
        public const float ThroatMarkFCooldownReduction = 2.0f;
        public const float ShimatsukenTempoBonusRRange = 80f;
        public const float ShimatsukenTempoBonusRDmgReduct = 10f;

        // Yellow tuning (SA1..SA4)
        public const float FalconBonusWAgiMult = 0.90f;
        public const float FalconBonusEAgiMult = 1.20f;
        public const float FalconBonusRStrikeAgiMult = 0.12f;
        public const float FalconBonusRLastAgiMult = 1.60f;

        public const float SkyHealMaxHpFraction = 0.25f;
        public const float SkyVisionRadius = 2000f;
        public const float SkyVisionDuration = 5.0f;

        public const float ContractorActiveDurationBonus = 3.0f;
        public const float ContractorPassiveRadiusBonus = 300f;
        public const float ContractorFMarkManslayerDuration = 2.0f;

        public const float MoneyMakerGoldBonusFraction = 0.50f;
        public const float MoneyMakerItemCdrPercent = 25f;
        public const int MoneyMakerKillBaseGold = 500;
        public const int MoneyMakerAssistBaseGold = 250;

        // Red tuning
        public const float SwordGeniusQECloneDamagePct = 50f;
        public const float SwordGeniusRCloneDamagePct = 85f;
        public const float SwordGeniusManslayerCloneBonusFraction = 0.15f;
        public const float SwordGeniusWRefundSeconds = 3.0f;
        public const float SwordGeniusShimatsukenBonusFraction = 0.20f;

        public const float HitokiriManslayerBonusAgi = 20f;
        public const float HitokiriManslayerBonusMs = 80f;
        public const float HitokiriPreyDamageAmpFraction = 0.20f;
        public const float HitokiriParryDurationBonus = 0.15f;

        public static bool Has(Unit u, int node) => u != null && u.Loadout == Loadouts.Okada && u.HasTalent(node);
        public static bool HasKeenBlade(Unit u) => Has(u, KeenBlade);
        public static bool HasKillersStride(Unit u) => Has(u, KillersStride);
        public static bool HasReducedStep(Unit u) => Has(u, ReducedStep);
        public static bool HasSwiftFlash(Unit u) => Has(u, SwiftFlash);
        public static bool HasDeepCut(Unit u) => Has(u, DeepCut);
        public static bool HasBloodInstinct(Unit u) => Has(u, BloodInstinct);
        public static bool HasThroatMark(Unit u) => Has(u, ThroatMark);
        public static bool HasShimatsukenTempo(Unit u) => Has(u, ShimatsukenTempo);

        public static bool HasFalconSwordplay(Unit u) => Has(u, FalconSwordplay);
        public static bool HasSkyOnThatDay(Unit u) => Has(u, SkyOnThatDay);
        public static bool HasContractor(Unit u) => Has(u, Contractor);
        public static bool HasMoneyMakerDream(Unit u) => Has(u, MoneyMakerDream);

        public static bool HasSwordGenius(Unit u) => Has(u, SwordGenius);
        public static bool HasHitokiriOfTosa(Unit u) => Has(u, HitokiriOfTosa);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.Okada) return;
            var manslayer = hero.FindModifier<OkadaManslayerModifier>();
            if (manslayer != null)
                manslayer.EmpoweredHitokiri = HasHitokiriOfTosa(hero);
        }
    }
}
