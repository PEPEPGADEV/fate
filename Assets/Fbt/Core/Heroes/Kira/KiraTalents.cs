namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira's 14-node emblem tree indices and tuning constants matching <see cref="TalentCatalog.KiraTree"/>.
    /// Design invariant: zero talents modify or buff Kira's G combo (Bites the Dust), and White talents never reduce cooldowns,
    /// buff mine blast radius, or weaken Sheer Heart Attack's left-hand weight slow.
    /// </summary>
    public static class KiraTalents
    {
        // White nodes (0..7)
        public const int ColdCalculation = 0;      // +10 Intelligence
        public const int QuietLifeStride = 1;      // +200 max HP, +25 move speed
        public const int PocketChange = 2;         // +1 max W coin charge, +150 W cast range, instant arm (0 s) after wall ricochet
        public const int Demolitionist = 3;        // +70 Q lunge range, +0.30x INT Q touch dmg, +0.40x INT mined-prop blast dmg
        public const int BlastJumpShield = 4;      // +1 max active mines, +90 Blast Jump dist, LVL 1 360° shield during Blast Jump flight
        public const int CompressedAir = 5;        // +250 E bubble drift speed, +150 E cast range, +0.35x INT E bubble blast dmg
        public const int HeavyArmor = 6;           // +200 SHA max HP, +70 SHA move speed, +0.35x INT SHA blast dmg
        public const int RelentlessRush = 7;       // +20% R damage, +90 R rush & T grab range, +70 Killer Queen leash range

        // Yellow nodes (8..11, all 4 learnable)
        public const int SeveredHand = 8;          // 1/round Alt+F (works while stunned): -25% max HP until round end (current HP unchanged), dispel + leap + invis + crawling hand mine + SHA enrage
        public const int StrayCatVacuum = 9;       // Q-kicked or D-pushed E bubble becomes fast vacuum shot carrying first enemy 340 u + 2nd blast; shot-down mines explode & destroy LVL 1 projectiles
        public const int DetonatorShow = 10;       // Steerable R finisher + secondary wall-slam explosion; T blasts gain 250 u AoE, chain-detonate mines, and unlock 4th blast on wall/mine hit
        public const int StrayCatMath = 11;        // Flying E bubbles pass walls, steer toward cursor & home on Heat Mark (no stealth buff); Alt+E wraps Kira in 2.5 s LVL 2 Air Shield with counter-blast

        // Red nodes (12..13, mutually exclusive; neither modifies G)
        public const int NoWeaknesses = 12;        // SHA has no weaknesses: no left-hand slow, +400 HP, +5 s dur, ignores small dmg punts/interrupts (flips at >=200 dmg within 2 s), Heat Gauge (+55% dmg / +130 rad), chains mines, recast F command-pounce, 0.5x rearm on marked hit
        public const int AlreadyTouched = 13;      // Killer Queen already touched it: +3 max mines, spacing 180->85, invisible mines (True Sight reveals), D chain cascade, Q ally/Master live bomb, pure-damage 3-stack / <15% HP vaporization execute

        // White tuning
        public const float ColdCalculationBonusInt = 10f;
        public const float QuietLifeBonusHealth = 200f;
        public const float QuietLifeBonusMoveSpeed = 25f;
        public const int PocketChangeExtraCharges = 1;
        public const float PocketChangeBonusRange = 150f;
        public const float DemolitionistBonusQRange = 70f;
        public const float DemolitionistBonusQIntScale = 0.30f;
        public const float DemolitionistBonusPropIntScale = 0.40f;
        public const int BlastJumpExtraMaxMines = 1;
        public const float BlastJumpBonusDistance = 90f;
        public const int BlastJumpShieldLevel = 1;
        public const float BlastJumpShieldExtraDuration = 0.08f;
        public const float CompressedAirBonusDriftSpeed = 250f;
        public const float CompressedAirBonusRange = 150f;
        public const float CompressedAirBonusIntScale = 0.35f;
        public const float HeavyArmorBonusShaHp = 200f;
        public const float HeavyArmorBonusShaSpeed = 70f;
        public const float HeavyArmorBonusShaIntScale = 0.35f;
        public const float RelentlessRushRDamageMultiplier = 1.20f;
        public const float RelentlessRushBonusRangeRT = 90f;
        public const float RelentlessRushBonusLeash = 70f;

        // Yellow 8: Severed Hand
        public const float SeveredHandMaxHpLossFraction = 0.25f;
        public const float SeveredHandEscapeDistance = 420f;
        public const float SeveredHandEscapeDuration = 0.24f;
        public const float SeveredHandEscapeHeight = 95f;
        public const float SeveredHandStealthDuration = 2.2f;
        public const float SeveredHandHastePercent = 30f;
        public const float SeveredHandMineDuration = 10.0f;
        public const float SeveredHandMineSpeed = 210f;
        public const float SeveredHandMineTriggerRadius = 115f;
        public const float SeveredHandMineDamageMultiplier = 1.60f;
        public const float SeveredHandShaEnrageDuration = 3.0f;
        public const float SeveredHandShaEnrageSpeedBonus = 120f;

        // Yellow 9: Stray Cat Vacuum
        public const float VacuumShotSpeed = 1650f;
        public const float VacuumShotDistance = 1000f;
        public const float VacuumCarryDistance = 340f;
        public const float VacuumSecondBlastDelay = 0.18f;
        public const int VacuumProjectileInterceptMaxLevel = 1;

        // Yellow 10: Detonator Show
        public const float DetonatorShowRWallDamageMult = 1.25f;
        public const float DetonatorShowRWallRadius = 235f;
        public const float DetonatorShowRWallStun = 0.45f;
        public const float DetonatorShowTAoeRadius = 250f;
        public const float DetonatorShowTSplashRatio = 0.75f;
        public const float DetonatorShowTWallDamageMult = 0.85f;
        public const float DetonatorShowTBlast4DamageMult = 1.75f;
        public const float DetonatorShowTBlast4LaunchDist = 500f;
        public const float DetonatorShowTBlast4Stun = 0.75f;
        public const float DetonatorShowRSteerDegPerSec = 240f;

        // Yellow 11: Stray Cat Math
        public const float MathBubbleCursorTurnDegPerSec = 155f;
        public const float MathBubbleHeatHomeRadius = 380f;
        public const float MathBubbleHeatHomeTurnDegPerSec = 115f;
        public const float AirShieldDuration = 2.5f;
        public const float AirShieldCooldown = 15.0f;
        public const int AirShieldDefenseLevel = 2;
        public const float AirShieldBurstRadius = 260f;
        public const float AirShieldBurstDamageMult = 1.32f;
        public const float AirShieldEnemyKnockback = 340f;
        public const float AirShieldSelfLeapDistance = 320f;

        // Red 12: Sheer Heart Attack Has No Weaknesses
        public const float NoWeaknessesBonusShaHp = 400f;
        public const float NoWeaknessesBonusShaDuration = 5.0f;
        public const float NoWeaknessesHeatMax = 100f;
        public const float NoWeaknessesHeatPerKiraBlast = 20f;
        public const float NoWeaknessesHeatKiraBlastRadius = 800f;
        public const float NoWeaknessesHeatPerEnemyCast = 15f;
        public const float NoWeaknessesHeatEnemyCastRadius = 700f;
        public const float NoWeaknessesHeatPerMarkedHit = 10f;
        public const float NoWeaknessesMaxDamageBonusFraction = 0.55f;
        public const float NoWeaknessesMaxRadiusBonus = 130f;
        public const float NoWeaknessesPostBlastHeatKeepFraction = 0.40f;
        public const float NoWeaknessesCommandPounceRange = 450f;
        public const float NoWeaknessesCommandPounceCooldown = 3.0f;
        public const float NoWeaknessesCommandMoveDuration = 3.0f;
        public const float NoWeaknessesMarkedRearmScale = 0.50f;
        public const float NoWeaknessesBurstStaggerDamage = 200f;
        public const float NoWeaknessesBurstStaggerWindow = 2.0f;

        // Red 13: Killer Queen Already Touched That
        public const int AlreadyTouchedExtraMaxMines = 3;
        public const float AlreadyTouchedMinMineSpacing = 85f;
        public const float AlreadyTouchedChainDelay = 0.12f;
        public const int AlreadyTouchedMaxChainDepth = 8;
        public const float AlreadyTouchedAllyBombDuration = 12.0f;
        public const float AlreadyTouchedAllyBombRadius = 280f;
        public const float AlreadyTouchedAllyBombDamageMult = 1.65f;
        public const float AlreadyTouchedExecuteThresholdFraction = 0.15f;
    }
}
