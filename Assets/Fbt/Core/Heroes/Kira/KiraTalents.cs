namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira's 14-node emblem tree indices and tuning constants matching <see cref="TalentCatalog.KiraTree"/>.
    /// Design invariant: zero talents modify or buff Kira's G combo (Bites the Dust).
    /// </summary>
    public static class KiraTalents
    {
        // White nodes (0..7)
        public const int CoinVelocity = 0;         // +350 W coin flight speed, +100 W cast range
        public const int VectorForce = 1;          // +80 D vector knockback & Blast Jump distance
        public const int BubbleLongevity = 2;      // +4 s E bubble hover duration, +80 E cast range
        public const int QuickTouch = 3;           // -1.2 s Q cooldown
        public const int Demolitionist = 4;        // +45 D mined-prop blast radius, +0.25x INT prop blast scaling
        public const int TrackSpeed = 5;           // +75 Sheer Heart Attack move speed
        public const int PinballMomentum = 6;      // +10% bonus damage per pinball chain link on D (15% -> 25%)
        public const int QuietLifeStride = 7;      // +100 max HP, +25 move speed

        // Yellow nodes (8..11)
        public const int PocketChange = 8;         // +1 max W coin charge; wall ricochet arms coin immediately (0 s arm delay)
        public const int ReactiveTailoring = 9;    // D Vector Blast Jump reduces Q CD by 2.5 s and grants 1.2 s +25% move/turn haste
        public const int HeatTrace = 10;           // 2nd+ pinball link extends Heat Mark by +3 s and refreshes SHA rearm 0.7 s faster (no Burn)
        public const int DoubleTouch = 11;         // Q hitting an enemy airborne from D or R adds +1 extra contact stack without halting flight

        // Red nodes (12..13, mutually exclusive; neither modifies G)
        public const int PerfectKillGeometry = 12; // Enemy colliding with 2nd+ mine in pinball refunds 1 W coin charge & resets D micro-CD (up to 3/chain)
        public const int StrayCatVacuum = 13;      // D vector blast aimed through an E bubble launches it as a fast vacuum shot carrying first hit enemy 320 u + double blast

        // White tuning
        public const float BonusCoinSpeed = 350f;
        public const float BonusCoinRange = 100f;
        public const float BonusVectorDistance = 80f;
        public const float BonusBubbleHoverSeconds = 4.0f;
        public const float BonusBubbleRange = 80f;
        public const float QuickTouchCooldownReduction = 1.2f;
        public const float BonusPropBlastRadius = 45f;
        public const float BonusPropDamageIntScale = 0.25f;
        public const float BonusShaMoveSpeed = 75f;
        public const float BonusChainPercent = 10f;
        public const float QuietLifeBonusHealth = 100f;
        public const float QuietLifeBonusMoveSpeed = 25f;

        // Yellow tuning
        public const int PocketChangeExtraCharges = 1;
        public const float BlastJumpQCooldownRefund = 2.5f;
        public const float TailoredStrideDuration = 1.2f;
        public const float TailoredStrideSpeedPercent = 25f;
        public const float HeatTraceBonusDuration = 3.0f;
        public const float HeatTraceRearmRefund = 0.7f;

        // Red tuning
        public const int MaxGeometryRefundsPerChain = 3;
        public const float VacuumShotSpeed = 1650f;
        public const float VacuumCarryDistance = 320f;
        public const float VacuumSecondBlastDelay = 0.18f;
    }
}
