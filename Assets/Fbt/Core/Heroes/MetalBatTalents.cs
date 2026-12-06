namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat talent node indices, tuning constants, and sync hooks for <see cref="TalentCatalog.MetalBatTree"/>.
    /// Zero cooldown-reduction nodes: all 8 Whites provide tactile combat/combo mechanics, 4 Yellows reshape batting
    /// and knockback control, and 2 mutually exclusive Red capstones unlock distinct active T abilities.
    /// </summary>
    public static class MetalBatTalents
    {
        // White talents (0..7, unrestricted, zero cooldown reductions)
        /// <summary>Heavy Alloy («Тяжёлый сплав»): +260 Max HP and +10 Strength.</summary>
        public const int HeavyAlloy = 0;
        /// <summary>Tempered Bat («Закалённая бита»): Q &amp; E knockback +180 u; wall-slammed enemies suffer -20% Move Speed and -30% incoming healing for 4.0 s.</summary>
        public const int TemperedBat = 1;
        /// <summary>Curb Ricochet («Отскок от бровки»): wall-slammed enemies bounce 280 u back toward Metal Bat.</summary>
        public const int CurbRicochet = 2;
        /// <summary>Urban Arsenal («Городской арсенал»): launched street objects fly +25% faster and explode in a 240 u shrapnel splash (50% damage + 0.35 s stun) on enemy impact.</summary>
        public const int UrbanArsenal = 3;
        /// <summary>Reckless Charge («Лихой разбег»): E dash distance +200 u and grants a 10% Max HP barrier for 2.5 s on enemy hero hit or object launch during E.</summary>
        public const int RecklessCharge = 4;
        /// <summary>Street Tough («Уличная закалка»): +25% Fighting Spirit gained from taking damage and +3.5 s Spirit decay delay out of combat.</summary>
        public const int StreetTough = 5;
        /// <summary>Pitch King («Король подачи»): W gains +1 max charge (2 -&gt; 3) and airborne W/R shield objects upgrade from LVL 1 to LVL 2 shields.</summary>
        public const int PitchKing = 6;
        /// <summary>Spirit Grip («Сила духа»): batted enemy projectiles deal +30% bonus damage; deflecting enemy projectiles or hitting enemies with launched objects grants +12 Spirit (instead of +8), and batting any projectile/object grants +15% Move Speed for 1.5 s.</summary>
        public const int SpiritGrip = 7;

        // Yellow talents (8..11, unrestricted combination)
        /// <summary>Baseball («Бейсбол»): batting an airborne object popped by W or R immediately resets Q's cooldown.</summary>
        public const int Baseball = 8;
        /// <summary>Heavy Ball («Тяжёлый мяч»): unlocks active unit-targeted D uppercut; batting the airborne enemy with Q gains +1 LVL, launches 960 u, and sweeps all collided enemies along together.</summary>
        public const int HeavyBall = 9;
        /// <summary>Hurricane Tornado («Ураганный торнадо»): F duration +0.8 s, +1 F Deflect/Defense LVL (LVL 2 -&gt; LVL 3), and ignores dispellable stuns while spinning.</summary>
        public const int HurricaneTornado = 10;
        /// <summary>Pro Athlete («Профессиональный спортсмен»): batted projectiles, launched objects, and knocked-back enemies launch directly toward the clicked point; Q gains a 2nd charge (1 -&gt; 2); E (+1 -&gt; 2) and R (+1 -&gt; 3) launch an extra street object.</summary>
        public const int ProAthlete = 11;

        // Red talents (12..13, mutually exclusive capstones)
        /// <summary>Unbroken Spirit («Несломленный дух»): lethal damage enters Undying at 1 HP while Spirit &gt; 0 (drains 20/s for 5 s, 40/s after 5 s, guaranteed death at 10 s or 0 Spirit); +45% Spirit gain; Spirit grants up to 22% DR and heals &lt;50% HP up to 49% (round cap 25% MaxHP + Spirit scale); unlocks T «НЕ УПАЛ».</summary>
        public const int UnbrokenSpirit = 12;
        /// <summary>Technicality («Техничность»): unlocks T «ЛОВЛЮ!» (zip to flying/just-landed projectile/object for ground slam, or intercept knocked-back hero to bat them back and recast for ground slam); batted projectiles gain +1 extra LVL (+2 total, cap 5); passive D projectile slow works 360° all around.</summary>
        public const int Technicality = 13;

        // White tuning
        public const float HeavyAlloyMaxHealthBonus = 260f;
        public const float HeavyAlloyStrengthBonus = 10f;
        public const float TemperedBatKnockbackBonus = 180f;
        public const float TemperedBatCrippleDuration = 4.0f;
        public const float TemperedBatSlowPct = 20f;
        public const float TemperedBatHealReductionPct = 30f;
        public const float CurbRicochetBounceDistance = 280f;
        public const float CurbRicochetBounceDuration = 0.26f;
        public const float UrbanArsenalSpeedScale = 1.25f;
        public const float UrbanArsenalShrapnelRadius = 240f;
        public const float UrbanArsenalShrapnelDamageRatio = 0.50f;
        public const float UrbanArsenalShrapnelStun = 0.35f;
        public const float RecklessChargeEDashBonus = 200f;
        public const float RecklessChargeBarrierPct = 0.10f;
        public const float RecklessChargeBarrierDuration = 2.5f;
        public const float StreetToughSpiritTakenScale = 1.25f;
        public const float StreetToughDecayDelayBonus = 3.5f;
        public const int PitchKingBonusCharges = 1;
        public const float SpiritGripBattedDamageBonus = 0.30f;
        public const float SpiritGripBatSpirit = 12f;
        public const float SpiritGripHastePct = 15f;
        public const float SpiritGripHasteDuration = 1.5f;

        // Yellow tuning
        public const float HeavyBallLaunchDuration = 1.15f;
        public const float HeavyBallPeakHeight = 200f;
        public const float HeavyBallQBonusDamageMult = 0.60f;
        public const float HeavyBallQKnockbackDistance = 960f;
        public const float HeavyBallQKnockbackDuration = 0.54f;
        public const float HeavyBallQKnockbackHeight = 110f;
        public const float HeavyBallQStunDuration = 0.45f;
        public const float HurricaneTornadoDurationBonus = 0.8f;
        public const int HurricaneTornadoDeflectLevelBonus = 1;
        public const int ProAthleteBonusQCharges = 1;
        public const int ProAthleteBonusProps = 1;

        // Red tuning
        public const float UnbrokenSpiritMaxSpirit = 150f;
        public const float UnbrokenSpiritGainScale = 1.45f;
        public const float UnbrokenSpiritMaxDrPct = 22f;
        public const float UnbrokenUndyingDrainEarly = 20f;
        public const float UnbrokenUndyingDrainLate = 40f;
        public const float UnbrokenUndyingEscalationTime = 5.0f;
        public const float UnbrokenUndyingMaxDuration = 10.0f;
        public const float UnbrokenHealTriggerFraction = 0.50f;
        public const float UnbrokenHealMaxFraction = 0.49f;
        public const float UnbrokenHealBaseRoundCapFraction = 0.25f;
        public const float UnbrokenHealCapFractionPerSpirit = 0.0010f; // +0.10% MaxHP cap per 1 Spirit gained this round (+10% MaxHP per 100 Spirit)
        public const float UnbrokenHealBasePctPerSec = 0.018f;
        public const float UnbrokenHealSpiritPctPerSec = 0.032f;
        public const int TechnicalityExtraBatLevel = 1;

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
