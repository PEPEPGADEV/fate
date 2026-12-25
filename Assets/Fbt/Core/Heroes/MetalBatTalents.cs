namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat talent node indices, tuning constants, and sync hooks for <see cref="TalentCatalog.MetalBatTree"/>.
    /// Zero White cooldown-reduction nodes: all 8 Whites provide tactile combat/combo mechanics, 4 Yellows reshape batting
    /// and knockback control, and 2 mutually exclusive Red capstones unlock distinct active T abilities.
    /// </summary>
    public static class MetalBatTalents
    {
        // White talents (0..7, unrestricted, zero cooldown reductions)
        /// <summary>Heavy Alloy («Тяжёлый сплав»): +150 Max HP and +10 Strength.</summary>
        public const int HeavyAlloy = 0;
        /// <summary>Tempered Bat («Закалённая бита»): Q &amp; E knockback +70 u; wall-slammed enemies suffer -50% Move Speed for 1.0 s.</summary>
        public const int TemperedBat = 1;
        /// <summary>Curb Ricochet («Отскок от бровки»): launched street objects ricochet once off solid walls and deal +20% bonus damage after bouncing.</summary>
        public const int CurbRicochet = 2;
        /// <summary>Urban Arsenal («Городской арсенал»): launched street objects fly +25% faster and explode in a 240 u shrapnel splash (50% damage) to other nearby enemies on impact.</summary>
        public const int UrbanArsenal = 3;
        /// <summary>Reckless Charge («Лихой разбег»): E dash distance +200 u and grants a 10% Max HP barrier for 2.5 s on enemy hero hit or object launch during E.</summary>
        public const int RecklessCharge = 4;
        /// <summary>Street Tough («Уличная закалка»): +25% Fighting Spirit gained from taking damage and +3.5 s Spirit decay delay out of combat.</summary>
        public const int StreetTough = 5;
        /// <summary>Pitch King («Король подачи»): W gains +1 max charge (2 -&gt; 3) and airborne W/R objects gain a LVL 1 shield.</summary>
        public const int PitchKing = 6;
        /// <summary>Spirit Grip («Сила духа»): batted enemy projectiles deal +30% bonus damage; deflecting enemy projectiles or hitting enemies with launched objects grants +12 Spirit (instead of +8), and batting any projectile/object grants +7.5% Move Speed for 1.5 s.</summary>
        public const int SpiritGrip = 7;

        // Yellow talents (8..11, unrestricted combination)
        /// <summary>Baseball («Бейсбол»): batting an airborne object popped by W or R resets Q's cooldown (with 2 Q charges, triggers once 0 charges remain); each subsequent Baseball-thrown object launched within 1.0 s deals -20% damage (up to -60%).</summary>
        public const int Baseball = 8;
        /// <summary>Heavy Ball («Тяжёлый мяч»): unlocks active unit-targeted D uppercut (350 u); batting the airborne enemy with Q gains +1 LVL, launches 680 u (+Tempered Bat), and sweeps all collided enemies along together.</summary>
        public const int HeavyBall = 9;
        /// <summary>Hurricane Tornado («Ураганный торнадо»): F duration +0.8 s, +1 F Deflect/Defense LVL (LVL 2 -&gt; LVL 3), +7.5% extra Move Speed, and immunity to move-speed slows (not time slows) while spinning.</summary>
        public const int HurricaneTornado = 10;
        /// <summary>Pro Athlete («Профессиональный спортсмен»): batted projectiles, launched objects, and knocked-back enemies launch directly toward the clicked point; Q gains a 2nd charge (1 -&gt; 2) and casts 20% faster.</summary>
        public const int ProAthlete = 11;

        // Red talents (12..13, mutually exclusive capstones)
        /// <summary>Unbroken Spirit («Несломленный дух»): lethal damage enters Undying at 1 HP while Spirit &gt; 0 (drains 20/s for 5 s, 40/s after 5 s, guaranteed death at 10 s or 0 Spirit without Dante's Clock revive); +45% Spirit gain; +0.5 extra STR per 10 Spirit (2.0 total); up to +10% Magic Resistance; slow &lt;50% HP heal up to 49% (round cap 12.5% + 0.02% per Spirit gained, hard cap 25% MaxHP); unlocks T «НЕ УПАЛ» (25 s CD, procs on &gt;= 75 damage, consumes all Spirit for +0.75% damage per Spirit).</summary>
        public const int UnbrokenSpirit = 12;
        /// <summary>Technicality («Техничность»): unlocks T «ЛОВЛЮ!» (18.75 s CD); Q CD -1.5 s &amp; Q damage 1.73x STR; E (+1 -&gt; 2) and R (+1 -&gt; 3) launch an extra object; R pops 3 airborne objects (instead of 2); launched objects stun on direct hit (0.40 s); passive D projectile slow works 360° all around.</summary>
        public const int Technicality = 13;

        // White tuning
        public const float HeavyAlloyMaxHealthBonus = 150f;
        public const float HeavyAlloyStrengthBonus = 10f;
        public const float TemperedBatKnockbackBonus = 70f;
        public const float TemperedBatCrippleDuration = 1.0f;
        public const float TemperedBatSlowPct = 50f;
        public const float CurbRicochetBankDamageBonus = 0.20f;
        public const float CurbRicochetMinRange = 950f;
        public const float UrbanArsenalSpeedScale = 1.25f;
        public const float UrbanArsenalShrapnelRadius = 240f;
        public const float UrbanArsenalShrapnelDamageRatio = 0.50f;
        public const float UrbanArsenalShrapnelStun = 0f;
        public const float RecklessChargeEDashBonus = 200f;
        public const float RecklessChargeBarrierPct = 0.10f;
        public const float RecklessChargeBarrierDuration = 2.5f;
        public const float StreetToughSpiritTakenScale = 1.25f;
        public const float StreetToughDecayDelayBonus = 3.5f;
        public const int PitchKingBonusCharges = 1;
        public const int PitchKingShieldLevel = 1;
        public const float SpiritGripBattedDamageBonus = 0.30f;
        public const float SpiritGripBatSpirit = 12f;
        public const float SpiritGripHastePct = 7.5f;
        public const float SpiritGripHasteDuration = 1.5f;

        // Yellow tuning
        public const float BaseballChainWindow = 1.0f;
        public const float BaseballDamagePenaltyStep = 0.20f;
        public const int BaseballMaxPenaltySteps = 3;
        public const float HeavyBallLaunchDuration = 1.15f;
        public const float HeavyBallPeakHeight = 200f;
        public const float HeavyBallQBonusDamageMult = 0.52f;
        public const float HeavyBallQKnockbackDistance = 680f;
        public const float HeavyBallQKnockbackDuration = 0.42f;
        public const float HeavyBallQKnockbackHeight = 110f;
        public const float HeavyBallQStunDuration = 0.55f;
        public const float HurricaneTornadoDurationBonus = 0.8f;
        public const int HurricaneTornadoDeflectLevelBonus = 1;
        public const float HurricaneTornadoMoveSpeedBonusPct = 7.5f;
        public const int ProAthleteBonusQCharges = 1;
        public const float ProAthleteQCastSpeedScale = 1.20f;

        // Red tuning
        public const float UnbrokenSpiritMaxSpirit = 150f;
        public const float UnbrokenSpiritGainScale = 1.45f;
        public const float UnbrokenSpiritMaxMagicResist = 0.10f;
        public const float UnbrokenSpiritExtraStrengthPer10 = 0.5f;
        public const float UnbrokenUndyingDrainEarly = 20f;
        public const float UnbrokenUndyingDrainLate = 40f;
        public const float UnbrokenUndyingEscalationTime = 5.0f;
        public const float UnbrokenUndyingMaxDuration = 10.0f;
        public const float UnbrokenHealTriggerFraction = 0.50f;
        public const float UnbrokenHealMaxFraction = 0.49f;
        public const float UnbrokenHealBaseRoundCapFraction = 0.125f;
        public const float UnbrokenHealCapFractionPerSpirit = 0.0002f; // +0.02% MaxHP cap per 1 Spirit gained this round (+2% MaxHP per 100 Spirit)
        public const float UnbrokenHealMaxRoundCapFraction = 0.25f;
        public const float UnbrokenHealBasePctPerSec = 0.0045f;
        public const float UnbrokenHealSpiritPctPerSec = 0.008f;
        public const int TechnicalityBonusProps = 1;
        public const int TechnicalityBonusRPopProps = 1;
        public const float TechnicalityQCooldownReduction = 1.5f;
        public const float TechnicalityQDamageMultiplier = 1.73f;
        public const float TechnicalityPropStunDuration = 0.40f;

        public static bool Has(Unit unit, int index) =>
            unit != null && unit.Loadout == Loadouts.MetalBat && unit.HasTalent(index);

        public static bool HasHeavyAlloy(Unit unit) => Has(unit, HeavyAlloy);
        public static bool HasTemperedBat(Unit unit) => Has(unit, TemperedBat);
        public static bool HasCurbRicochet(Unit unit) => Has(unit, CurbRicochet);
        public static bool HasUrbanArsenal(Unit unit) => Has(unit, UrbanArsenal);
        public static bool HasRecklessCharge(Unit unit) => Has(unit, RecklessCharge);
        public static bool HasStreetTough(Unit unit) => Has(unit, StreetTough);
        public static bool HasPitchKing(Unit unit) => Has(unit, PitchKing);
        public static bool HasSpiritGrip(Unit unit) => Has(unit, SpiritGrip);

        public static bool HasBaseball(Unit unit) => Has(unit, Baseball);
        public static bool HasHeavyBall(Unit unit) => Has(unit, HeavyBall);
        public static bool HasHurricaneTornado(Unit unit) => Has(unit, HurricaneTornado);
        public static bool HasProAthlete(Unit unit) => Has(unit, ProAthlete);

        public static bool HasUnbrokenSpirit(Unit unit) => Has(unit, UnbrokenSpirit);
        public static bool HasTechnicality(Unit unit) => Has(unit, Technicality);

        internal static void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNodeIndex)
        {
            if (hero == null || hero.Loadout != Loadouts.MetalBat) return;
            MetalBatD.Of(hero)?.SyncTalents(sim, hero, unlockedNodeIndex);
            MetalBatQ.Of(hero)?.SyncTalents(hero, unlockedNodeIndex == ProAthlete);
            MetalBatW.Of(hero)?.SyncTalents(hero, unlockedNodeIndex == PitchKing);
            if (!HasTechnicality(hero))
                MetalBatTCatch.Of(hero)?.ClearTracking();
            if (!HasUnbrokenSpirit(hero))
            {
                MetalBatTUnbroken.Of(hero)?.CancelActive(sim, hero);
                if (sim != null && sim.IsAuthority)
                {
                    for (int i = hero.modifiers.Count - 1; i >= 0; i--)
                        if (hero.modifiers[i] is MetalBatUndyingModifier)
                            hero.modifiers.RemoveAt(i);
                }
            }
        }
    }
}
