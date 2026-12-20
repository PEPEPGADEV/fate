namespace Fbt.Core
{
    public enum RohanBookCondition : byte
    {
        None = 0,
        ShowBack = 1,
        FleeFromRohan = 2,
        UsePig = 3,
        UseCounter = 4,
        ApproachAlly = 5,
        WatchRohan = 6,
    }

    public enum RohanBookEffect : byte
    {
        None = 0,
        Cursors = (byte)PerceptionEffect.Cursors,
        Health = (byte)PerceptionEffect.Health,
        FriendlyFire = (byte)PerceptionEffect.FriendlyFire,
        Inventory = (byte)PerceptionEffect.Inventory,
        Doubles = (byte)PerceptionEffect.Doubles,
        Cooldowns = (byte)PerceptionEffect.Cooldowns,
        Circles = (byte)PerceptionEffect.Circles,
        Sounds = (byte)PerceptionEffect.Sounds,
    }

    public enum RohanBookPower : byte
    {
        None = 0,
        Sketch = 1,
        Draft = 2,
        Ink = 3,
        Masterpiece = 4,
    }

    /// <summary>
    /// Ally-rule trigger conditions for Kishibe Rohan's Red talent «Искусство во благо» (<see cref="RohanTalents.BeneficialArt"/>).
    /// Byte ids 1..6 align 1-to-1 with the six condition badge icons (<c>rohan_book_cond_*</c>).
    /// </summary>
    public enum RohanAllyCondition : byte
    {
        None = 0,
        OnTheBrink = 1,     // < 40% HP or retreating with back to visible enemy within 700 for 0.8 s (cond_show_back)
        DiveIn = 2,         // closes within 325 of a visible opposing hero (cond_flee)
        TrumpCard = 3,      // uses any active item; Pig items also grant bonus heal (cond_pig)
        UnderFire = 4,      // receives enemy stun/silence/root/forced move or takes 300+ enemy damage (cond_counter)
        SideBySide = 5,     // within 380 of Rohan or active Heaven's Door after 0.4 s grace (cond_ally)
        DuelGaze = 6,       // faces a visible opposing hero within 650 for 1.0 s (cond_watch)
    }

    /// <summary>
    /// Ally-rule blessings (6 s) for Kishibe Rohan's Red talent «Искусство во благо» (<see cref="RohanTalents.BeneficialArt"/>).
    /// </summary>
    public enum RohanAllyEffect : byte
    {
        None = 0,
        PlotArmor = 1,          // Strong dispel + 4.5x INT barrier + 250 u repel push
        Protagonist = 2,        // +15 all stats + next non-combo combat skill/dash gets +1 LVL
        Montage = 3,            // 1.6x cooldown recovery speed + 40 move speed
        SecondWind = 4,         // 4x INT instant heal + 30% hero-damage lifesteal
        AuthorImmunity = 5,     // 4 s Safety Lock protecting ally on attacker/nearest enemy in 700 (else LVL 2 shield)
        Offscreen = 6,          // 2.5 s stealth + running ink decoy + 6 s +25% move speed & slow immunity
        OmniscientScript = 7,   // 750 u True Sight aura + +15% outgoing damage vs visible enemies
    }

    /// <summary>
    /// Static constants and power-tier metrics for Kishibe Rohan's Heaven's Door D command book.
    /// </summary>
    public static class RohanBookData
    {
        public const int ConditionCount = (int)RohanBookCondition.WatchRohan;
        public const int EffectCount = (int)RohanBookEffect.Sounds;
        public const int AllyConditionCount = (int)RohanAllyCondition.DuelGaze;
        public const int AllyEffectCount = (int)RohanAllyEffect.OmniscientScript;
        public const int PowerCount = 4;
        public const int HandSize = 3;

        // Keep the draft and wire format for optional tiers, but only expose two choices.
        public static readonly bool PowerChoiceEnabled = false;
        public const float FixedDuration = 10f;
        public const float ApproachDistance = 500f;
        public const float FleeDistance = 800f;
        public const float FleeArmDistance = FleeDistance - 100f;
        public const float FacingMaxDistance = 600f;
        public const float ShowBackRohanMaxDistance = 1500f;
        public const float BackSeconds = 1f;
        public const float WatchSeconds = 1.5f;
        public const float FacingDot = 0.5f;
        public const float ArmGraceSeconds = 1.5f;
        public const float TriggerBannerDuration = 4.2f;

        public static bool IsValidCondition(byte id) => id >= 1 && id <= ConditionCount;
        public static bool IsValidEffect(byte id) => id >= 1 && id <= EffectCount;
        public static bool IsValidAllyCondition(byte id) => id >= 1 && id <= AllyConditionCount;
        public static bool IsValidAllyEffect(byte id) => id >= 1 && id <= AllyEffectCount;
        public static bool IsValidPower(byte id) => id >= 1 && id <= PowerCount;

        public static float DurationFor(RohanBookPower power) => power switch
        {
            RohanBookPower.Sketch => 7f,
            RohanBookPower.Draft => 11f,
            RohanBookPower.Ink => 15f,
            RohanBookPower.Masterpiece => 19f,
            _ => 0f
        };
    }
}
