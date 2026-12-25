using System;

namespace Fbt.Core
{
    public enum ItemId : byte
    {
        None = 0,
        IkkiRelic = 1,
        ZenitsuRelic = 2,
        ZelretchSword = 3,
        PigBrick = 5,
        PigBrickPoint = 6,
        GuardCharm = 7,
        VanishStep = 8,
        TohsakaTokiomi = 9,
        Bat = 10,
        Kawarimi = 11,
        WardObserver = 12,
        WardSentry = 13,
        FatePig = 14,
        DanteClock = 15,
        BlackMarketGuard = 16,
        Strashilka = 17,
        VespaRelic = 18,
        LeiHengRelic = 19,
        TeterivBeer = 20,
        LiShuwenRelic = 21,
        BlinkDagger = 22,
        Contract = 23,
        DustOfAppearance = 24,
        MetalBatRelic = 25,
        DoomShroom = 26,
        CraftBeer = 27,
        BillyRelic = 28,
        RicardoRelic = 29,
        HeiRelic = 30,
        Kaleidoscope = 31,
        Squash = 32,
        MegaPigShroom = 33,
        MegaStrashilkaSquash = 34,
        MegaBlinkShroom = 35,
        MegaShadowGuard = 36,
        BrunoRelic = 37,
        DuelTagIn = 38,
        DuelSquashRain = 39,
        DuelSquashSquad = 40,
        DuelTomato = 41,
        DuelBigBob = 42,
        BigBob = 43,
        HitogamiRat = 44,
        RohanRelic = 45,
        ValencinaRelic = 46,
        PepsiCan = 47,
        ColaCan = 48,
        BigPepsiCan = 49,
        KiraRelic = 50,
        OkadaRelic = 51,
        Nanatsuyoru = 52,
        LancelotRelic = 53,
    }

    public enum ItemCombineFailReason : byte
    {
        None = 0,
        NotShiroMaster = 1,
        NoRecipe = 2,
        MissingIngredient = 3,
        StashRequiresBase = 4,
        NoRoom = 5,
        Unavailable = 6,
    }

    public readonly struct ItemSynthesisRecipe
    {
        public readonly ItemId First;
        public readonly ItemId Second;
        public readonly ItemId Result;

        public ItemSynthesisRecipe(ItemId first, ItemId second, ItemId result)
        {
            First = first;
            Second = second;
            Result = result;
        }

        public bool Matches(ItemId a, ItemId b) => (First == a && Second == b) || (First == b && Second == a);
        public ItemId OtherOf(ItemId id) => First == id ? Second : Second == id ? First : ItemId.None;
    }

    public enum ItemTransferFailReason : byte
    {
        None = 0,
        InvalidUnit = 1,
        MatchEnded = 2,
        InvalidSlot = 3,
        NotShareable = 4,
        StashRequiresBase = 5,
        NotAlive = 6,
        SenderBlocked = 7,
        RecipientBlocked = 8,
        OutOfRange = 9,
        NoRoom = 10,
    }

    public enum ItemTargetKind : byte
    {
        None = 0,
        NoTarget = 1,
        Point = 2,
        UnitEnemy = 3,
        EnemyHeroPicker = 4,
        Building = 5,
        PepsimanTarget = 6,
    }

    public struct ItemSlot
    {
        public ItemId Id;
        public ushort Charges;
        public float CooldownRemaining;
        public float RefundRemaining;
        public bool Projected;
        public ushort RefundCharges;
        /// <summary>Unit gold price paid when purchased (used for 100% grace-window refunds regardless of later discount changes).</summary>
        public int RefundUnitCost;

        public bool IsEmpty => Id == ItemId.None;
        public bool IsReady => CooldownRemaining <= 0f;

        public void Clear()
        {
            Id = ItemId.None;
            Charges = 0;
            CooldownRemaining = 0f;
            RefundRemaining = 0f;
            Projected = false;
            RefundCharges = 0;
            RefundUnitCost = 0;
        }
    }

    /// <summary>Data-driven item constants read from copied Dota KV files (cached per <see cref="HeroData"/> load, with defaults for headless tests).</summary>
    public static class ItemCatalog
    {
        public const int MainSlotCount = 6;
        public const int StashSlotCount = 6;
        public const int TotalSlotCount = MainSlotCount + StashSlotCount;

        public const string RelicTokenKey = "item_hero_relic";
        public const string IkkiRelicKey = "item_ikki_relic";
        public const string ZenitsuRelicKey = "item_zenitsu_relic";
        public const string VespaRelicKey = "item_vespa_relic";
        public const string LiShuwenRelicKey = "item_li_shuwen_relic";
        public const string LeiHengRelicKey = "item_lei_heng_relic";
        public const string MetalBatRelicKey = "item_metal_bat_relic";
        public const string BillyRelicKey = "item_billy_relic";
        public const string RicardoRelicKey = "item_ricardo_relic";
        public const string HeiRelicKey = "item_hei_relic";
        public const string BrunoRelicKey = "item_bruno_relic";
        public const string RohanRelicKey = "item_rohan_relic";
        public const string ValencinaRelicKey = "item_valencina_relic";
        public const string KiraRelicKey = "item_kira_relic";
        public const string OkadaRelicKey = "item_okada_relic";
        public const string LancelotRelicKey = "item_lancelot_relic";
        public const string ZelretchSwordKey = "item_zelretch_sword";
        public const string PigBrickKey = "item_pig_brick";
        public const string PigBrickPointKey = "item_pig_brick_point";
        public const string GuardCharmKey = "item_guard_charm";
        public const string VanishStepKey = "item_vanish_step";
        public const string TohsakaTokiomiKey = "item_tohsaka_tokiomi";
        public const string BatKey = "item_bat";
        public const string KawarimiKey = "item_kawarimi";
        public const string WardObserverKey = "item_fate_ward_observer";
        public const string WardSentryKey = "item_fate_ward_sentry";
        public const string FatePigKey = "item_fate_pig";
        public const string DanteClockKey = "item_dante_clock";
        public const string BlackMarketGuardKey = "item_black_market_guard";
        public const string StrashilkaKey = "item_strashilka";
        public const string BlinkDaggerKey = "item_blink_dagger";
        public const string TeterivBeerKey = "item_teteriv_beer";
        public const string ContractKey = "item_contract";
        public const string DustOfAppearanceKey = "item_dust_of_appearance";
        public const string DoomShroomKey = "item_doom_shroom";
        public const string CraftBeerKey = "item_craft_beer";
        public const string KaleidoscopeKey = "item_kaleidoscope";
        public const string SquashKey = "item_squash";
        public const string HitogamiRatKey = "item_hitogami_rat";

        public const ItemId MaxItemId = ItemId.LancelotRelic;

        public static bool IsPepsimanEventCan(ItemId id) => id == ItemId.PepsiCan || id == ItemId.ColaCan;

        public static bool IsDuelExclusiveItem(ItemId id) =>
            id == ItemId.DuelTagIn || id == ItemId.DuelSquashRain || id == ItemId.DuelSquashSquad
            || id == ItemId.DuelTomato || id == ItemId.DuelBigBob;

        public const float MegaShadowGuardCooldown = 40f;
        public const float BigBobCooldown = 60f;
        public const float BigBobLifetime = 30f;
        public const float MegaShadowGuardDefenseDuration = 4f;
        public const float MegaStrashilkaSquashPopDuration = 0.30f;
        public const float NanatsuyoruCooldown = 15f;
        public const float NanatsuyoruCastRange = 360f;
        public const float NanatsuyoruRiftDuration = BuildingRiftGeometry.DefaultRiftDuration;
        public const float NanatsuyoruRiftHalfWidth = BuildingRiftGeometry.DefaultRiftHalfWidth;
        public const int NanatsuyoruRiftMaxCount = 2;

        /// <summary>Emiya Shirou's item synthesis recipes (2 items → 1 mega-item).</summary>
        public static readonly ItemSynthesisRecipe[] SynthesisRecipes =
        {
            new ItemSynthesisRecipe(ItemId.FatePig, ItemId.DoomShroom, ItemId.MegaPigShroom),
            new ItemSynthesisRecipe(ItemId.Strashilka, ItemId.Squash, ItemId.MegaStrashilkaSquash),
            new ItemSynthesisRecipe(ItemId.BlinkDagger, ItemId.DoomShroom, ItemId.MegaBlinkShroom),
            new ItemSynthesisRecipe(ItemId.GuardCharm, ItemId.VanishStep, ItemId.MegaShadowGuard),
        };

        public const int ObserverWardMaxStock = 5;
        public const int SentryWardMaxStock = 10;
        public const float WardRestockInterval = 60f;
        public const float SentryWardRestockInterval = 30f;
        /// <summary>Maximum distance (game units) between allies for direct item handoff outside own base.</summary>
        public const float ItemTransferRange = 600f;

        public const float TohsakaGuardHealFraction = 0.25f;
        public const float TohsakaGuardMagicResist = 0.15f;
        public const float TohsakaGuardDuration = 10f;
        public const float KawarimiGuardDuration = 3.5f;
        public const float KawarimiGuardMoveSpeedPercent = 30f;
        public const float KawarimiGuardVisionPercent = 30f;
        public const float BatGuardVisionDuration = 5f;
        public const float BatGuardMicroStunDuration = 0.35f;
        public const float BatGuardRecastLockout = 1f;

        public static readonly ItemId[] BaseShopItems =
        {
            ItemId.PigBrick,
            ItemId.PigBrickPoint,
            ItemId.GuardCharm,
            ItemId.VanishStep,
            ItemId.Kaleidoscope,
            ItemId.TohsakaTokiomi,
            ItemId.Bat,
            ItemId.Kawarimi,
            ItemId.DoomShroom,
            ItemId.WardObserver,
            ItemId.WardSentry,
            ItemId.DustOfAppearance,
            ItemId.TeterivBeer,
        };

        public static readonly ItemId[] BlackMarketExclusives =
        {
            ItemId.FatePig,
            ItemId.DanteClock,
            ItemId.BlackMarketGuard,
            ItemId.BlinkDagger,
            ItemId.Contract,
            ItemId.Strashilka,
            ItemId.BigBob,
            ItemId.CraftBeer,
            ItemId.Squash,
            ItemId.HitogamiRat,
        };

        public static readonly ItemId[] ProjectionSpecialItems =
        {
            ItemId.ZelretchSword,
        };

        static int cachedVersion = -1;
        static readonly int[] costs = new int[(int)MaxItemId + 1];
        static readonly float[] castRanges = new float[(int)MaxItemId + 1];
        static readonly int[] combatLevels = new int[(int)MaxItemId + 1];
        static readonly bool[] sellable = new bool[(int)MaxItemId + 1];
        static readonly bool[] droppable = new bool[(int)MaxItemId + 1];
        static readonly bool[] shareable = new bool[(int)MaxItemId + 1];

        static int relicCost;
        static float ikkiRelicDuration, ikkiRelicBonusAgility, zenitsuRelicMarkChargeGain;
        static float zelretchCooldown, zelretchEmptyCooldown;
        static byte pigBrickCharges;
        static float pigBrickCooldown, pigBrickDamage, pigBrickStunDuration, pigBrickSpeed, pigBrickRadius, pigBrickLifetime;
        static float pigBrickPointDistance, pigBrickKnockbackDistance, pigBrickKnockbackDuration;
        static float fatePigCooldown, fatePigSpeed, fatePigChargeTime, fatePigMaxDamage, fatePigMaxRadius, fatePigMaxStun;
        static float guardCharmCooldown, guardCharmDuration;
        static int guardCharmLevel;
        static float vanishStepCooldown, vanishStepHideDelay, vanishStepHideDuration, vanishStepBlinkRange;
        static float reactionCharmCooldown, reactionCharmDuration, reactionCharmThreshold, reactionCharmAccumulatedThreshold;
        static float tohsakaRadius, tohsakaStunDuration, batBehindDistance, kawarimiMinRadius, kawarimiMaxRadius, kawarimiBaseInvisDuration;
        static float wardObserverLifetime, wardSentryLifetime, wardSentryTrueSightRange;
        static float danteClockCooldown, danteClockDuration;
        static float blinkDaggerCooldown, blinkDaggerRange, blinkDaggerInvisDuration;
        static float strashilkaRadius, strashilkaMinStunDuration, strashilkaStunDuration, strashilkaRampDuration, strashilkaHitDamage, strashilkaHitStun, strashilkaThrowDamage, strashilkaThrowDistance;
        static float teterivBeerCooldown, teterivBeerHealTotal, teterivBeerDuration;
        static float lancelotRelicCooldown, lancelotRelicEmojiDuration;
        static float contractCooldown, contractAllyDamageMultiplier, contractMirrorDamagePercent;
        static float dustCooldown, dustDuration, dustRadius;
        static float doomShroomCooldown, doomShroomFuseDuration, doomShroomInnerRadius, doomShroomOuterRadius;
        static float doomShroomInnerDamage, doomShroomOuterDamage, doomShroomInnerStun, doomShroomOuterStun;
        static float craftBeerCooldown, craftBeerRefillPercent;
        static float kaleidoscopeCooldown, kaleidoscopeDuration, kaleidoscopeDamageAmpPercent;
        static float squashCooldown, squashLifetime, squashDetectionRadius, squashMaxJumpRange, squashDirectRadius, squashImpactRadius;
        static float squashDirectDamage, squashDamage, squashDirectStunDuration, squashStunDuration;
        static float squashLookDuration, squashPreLaunchDuration, squashRiseDuration, squashFallDuration, squashSlamHoldDuration;
        static float hitogamiRatCooldown, hitogamiRatTriggerRadius, hitogamiRatInfestLifetime;
        static float hitogamiRatMoveSpeed, hitogamiRatChaseLifetime, hitogamiRatLatchRange;
        static float hitogamiRatLeapDuration, hitogamiRatInflateDuration, hitogamiRatExplosionRadius, hitogamiRatExplosionDamage;
        static float hitogamiRatPoisonDuration, hitogamiRatPoisonDps, hitogamiRatPoisonTickInterval;

        static float KvFloat(string key, string field, float fallback) =>
            HeroData.HasAbility(key) ? Kv1.Float(HeroData.Ability(key), field, fallback) : fallback;

        static float AbilityVal(string key, string field, float fallback) =>
            HeroData.HasAbility(key) && HeroData.Ability(key).TryGetValue("AbilityValues", out var block)
                && block is System.Collections.Generic.Dictionary<string, object> d
                ? Kv1.Float(d, field, fallback)
                : fallback;

        static void EnsureCache()
        {
            int ver = HeroData.Version;
            if (cachedVersion == ver) return;
            cachedVersion = ver;

            relicCost = (int)KvFloat(RelicTokenKey, "ItemCost", 10000f);
            ikkiRelicDuration = AbilityVal(IkkiRelicKey, "duration", 45f);
            ikkiRelicBonusAgility = AbilityVal(IkkiRelicKey, "bonus_agility", 60f);
            zenitsuRelicMarkChargeGain = AbilityVal(ZenitsuRelicKey, "mark_charge_gain", 0f);
            zelretchCooldown = AbilityVal(ZelretchSwordKey, "custom_cooldown", 180f);
            zelretchEmptyCooldown = AbilityVal(ZelretchSwordKey, "empty_refresh_cooldown", 5f);

            pigBrickCharges = (byte)Math.Clamp((int)KvFloat(PigBrickKey, "ItemInitialCharges", 6f), 1, 99);
            pigBrickCooldown = AbilityVal(PigBrickKey, "custom_cooldown", 15f);
            pigBrickDamage = AbilityVal(PigBrickKey, "damage", 80f);
            pigBrickStunDuration = AbilityVal(PigBrickKey, "stun_duration", 1f);
            pigBrickSpeed = AbilityVal(PigBrickKey, "projectile_speed", 900f);
            pigBrickRadius = AbilityVal(PigBrickKey, "projectile_radius", 72f);
            pigBrickLifetime = AbilityVal(PigBrickKey, "projectile_lifetime", 1.5f);
            pigBrickPointDistance = AbilityVal(PigBrickPointKey, "projectile_distance", 900f);
            pigBrickKnockbackDistance = AbilityVal(PigBrickKey, "knockback_distance", 30f);
            pigBrickKnockbackDuration = AbilityVal(PigBrickKey, "knockback_duration", 0.1f);

            fatePigCooldown = AbilityVal(FatePigKey, "custom_cooldown", 15f);
            fatePigSpeed = AbilityVal(FatePigKey, "projectile_speed", 600f);
            fatePigChargeTime = AbilityVal(FatePigKey, "charge_time", 3f);
            fatePigMaxDamage = AbilityVal(FatePigKey, "max_damage", 1500f);
            fatePigMaxRadius = AbilityVal(FatePigKey, "max_radius", 1500f);
            fatePigMaxStun = AbilityVal(FatePigKey, "max_stun_duration", 3f);

            guardCharmCooldown = AbilityVal(GuardCharmKey, "custom_cooldown", 20f);
            guardCharmLevel = (int)AbilityVal(GuardCharmKey, "defense_level", 1f);
            guardCharmDuration = AbilityVal(GuardCharmKey, "duration", 3f);

            vanishStepCooldown = AbilityVal(VanishStepKey, "custom_cooldown", 45f);
            vanishStepHideDelay = AbilityVal(VanishStepKey, "hide_delay", 1f);
            vanishStepHideDuration = AbilityVal(VanishStepKey, "hide_duration", 2f);
            vanishStepBlinkRange = AbilityVal(VanishStepKey, "blink_range", 500f);

            reactionCharmCooldown = AbilityVal(TohsakaTokiomiKey, "custom_cooldown", 20f);
            reactionCharmDuration = AbilityVal(TohsakaTokiomiKey, "duration", 1f);
            reactionCharmThreshold = AbilityVal(TohsakaTokiomiKey, "damage_threshold", 75f);
            reactionCharmAccumulatedThreshold = AbilityVal(TohsakaTokiomiKey, "accumulated_damage_threshold", 150f);
            tohsakaRadius = AbilityVal(TohsakaTokiomiKey, "radius", 350f);
            tohsakaStunDuration = AbilityVal(TohsakaTokiomiKey, "stun_duration", 1f);
            batBehindDistance = AbilityVal(BatKey, "behind_distance", 100f);
            kawarimiMinRadius = AbilityVal(KawarimiKey, "blink_min_radius", 600f);
            kawarimiMaxRadius = AbilityVal(KawarimiKey, "blink_radius", 900f);
            kawarimiBaseInvisDuration = AbilityVal(KawarimiKey, "invis_duration", 1.5f);

            wardObserverLifetime = AbilityVal(WardObserverKey, "lifetime", 360f);
            wardSentryLifetime = AbilityVal(WardSentryKey, "lifetime", 420f);
            wardSentryTrueSightRange = AbilityVal(WardSentryKey, "true_sight_range", 1050f);

            danteClockCooldown = AbilityVal(DanteClockKey, "custom_cooldown", 180f);
            danteClockDuration = AbilityVal(DanteClockKey, "duration", 5f);

            blinkDaggerCooldown = AbilityVal(BlinkDaggerKey, "custom_cooldown", 15f);
            blinkDaggerRange = AbilityVal(BlinkDaggerKey, "blink_range", 700f);
            blinkDaggerInvisDuration = AbilityVal(BlinkDaggerKey, "invisibility_duration", 1f);

            strashilkaRadius = AbilityVal(StrashilkaKey, "radius", 300f);
            strashilkaMinStunDuration = Math.Max(0f, AbilityVal(StrashilkaKey, "min_stun_duration", 0.5f));
            strashilkaStunDuration = AbilityVal(StrashilkaKey, "stun_duration", 4.5f);
            strashilkaRampDuration = Math.Max(0f, AbilityVal(StrashilkaKey, "ramp_duration", 20f));
            strashilkaHitDamage = AbilityVal(StrashilkaKey, "hunter_hit_damage", 35f);
            strashilkaHitStun = AbilityVal(StrashilkaKey, "hunter_hit_stun_duration", 1f);
            strashilkaThrowDamage = AbilityVal(StrashilkaKey, "hunter_throw_damage", 75f);
            strashilkaThrowDistance = AbilityVal(StrashilkaKey, "hunter_throw_distance", 500f);

            teterivBeerCooldown = AbilityVal(TeterivBeerKey, "custom_cooldown", 20f);
            lancelotRelicCooldown = AbilityVal(LancelotRelicKey, "custom_cooldown", 120f);
            lancelotRelicEmojiDuration = AbilityVal(LancelotRelicKey, "emoji_duration", 4f);
            teterivBeerHealTotal = AbilityVal(TeterivBeerKey, "heal_total", 400f);
            teterivBeerDuration = AbilityVal(TeterivBeerKey, "duration", 5f);

            contractCooldown = AbilityVal(ContractKey, "custom_cooldown", 180f);
            contractAllyDamageMultiplier = AbilityVal(ContractKey, "ally_damage_multiplier", 2f);
            contractMirrorDamagePercent = AbilityVal(ContractKey, "mirror_damage_percent", 150f);

            dustCooldown = AbilityVal(DustOfAppearanceKey, "custom_cooldown", 15f);
            dustDuration = AbilityVal(DustOfAppearanceKey, "duration", 10f);
            dustRadius = AbilityVal(DustOfAppearanceKey, "radius", 1050f);

            doomShroomCooldown = AbilityVal(DoomShroomKey, "custom_cooldown", 60f);
            doomShroomFuseDuration = AbilityVal(DoomShroomKey, "fuse_duration", 3f);
            doomShroomInnerRadius = AbilityVal(DoomShroomKey, "inner_radius", 500f);
            doomShroomOuterRadius = AbilityVal(DoomShroomKey, "outer_radius", 1100f);
            doomShroomInnerDamage = AbilityVal(DoomShroomKey, "inner_damage", 1600f);
            doomShroomOuterDamage = AbilityVal(DoomShroomKey, "outer_damage", 500f);
            doomShroomInnerStun = AbilityVal(DoomShroomKey, "inner_stun_duration", 2f);
            doomShroomOuterStun = AbilityVal(DoomShroomKey, "outer_stun_duration", 1f);

            craftBeerCooldown = AbilityVal(CraftBeerKey, "custom_cooldown", 30f);
            craftBeerRefillPercent = Math.Clamp(AbilityVal(CraftBeerKey, "refill_percent", 25f), 0f, 100f);

            kaleidoscopeCooldown = AbilityVal(KaleidoscopeKey, "custom_cooldown", 70f);
            kaleidoscopeDuration = AbilityVal(KaleidoscopeKey, "duration", 3f);
            kaleidoscopeDamageAmpPercent = AbilityVal(KaleidoscopeKey, "damage_amp_percent", 15f);

            squashCooldown = AbilityVal(SquashKey, "custom_cooldown", 20f);
            squashLifetime = AbilityVal(SquashKey, "lifetime", 120f);
            squashDetectionRadius = AbilityVal(SquashKey, "detection_radius", 320f);
            squashMaxJumpRange = AbilityVal(SquashKey, "max_jump_range", 420f);
            squashDirectRadius = AbilityVal(SquashKey, "direct_radius", 125f);
            squashImpactRadius = AbilityVal(SquashKey, "impact_radius", 240f);
            squashDirectDamage = AbilityVal(SquashKey, "direct_damage", 1000f);
            squashDamage = AbilityVal(SquashKey, "damage", 400f);
            squashDirectStunDuration = AbilityVal(SquashKey, "direct_stun_duration", 1.8f);
            squashStunDuration = AbilityVal(SquashKey, "stun_duration", 0.8f);
            squashLookDuration = AbilityVal(SquashKey, "look_duration", 0.80f);
            squashPreLaunchDuration = AbilityVal(SquashKey, "pre_launch_duration", 0.45f);
            squashRiseDuration = AbilityVal(SquashKey, "rise_duration", 0.50f);
            squashFallDuration = AbilityVal(SquashKey, "fall_duration", 0.28f);
            squashSlamHoldDuration = AbilityVal(SquashKey, "slam_hold_duration", 0.38f);

            hitogamiRatCooldown = AbilityVal(HitogamiRatKey, "custom_cooldown", 25f);
            hitogamiRatTriggerRadius = AbilityVal(HitogamiRatKey, "trigger_radius", 300f);
            hitogamiRatInfestLifetime = Math.Max(0f, AbilityVal(HitogamiRatKey, "infest_lifetime", 0f));
            hitogamiRatMoveSpeed = AbilityVal(HitogamiRatKey, "move_speed", 460f);
            hitogamiRatChaseLifetime = AbilityVal(HitogamiRatKey, "chase_lifetime", 3.0f);
            hitogamiRatLatchRange = AbilityVal(HitogamiRatKey, "latch_range", 85f);
            hitogamiRatLeapDuration = AbilityVal(HitogamiRatKey, "leap_duration", 0.28f);
            hitogamiRatInflateDuration = AbilityVal(HitogamiRatKey, "inflate_duration", 3.37f);
            hitogamiRatExplosionRadius = AbilityVal(HitogamiRatKey, "explosion_radius", 450f);
            hitogamiRatExplosionDamage = AbilityVal(HitogamiRatKey, "explosion_damage", 450f);
            hitogamiRatPoisonDuration = AbilityVal(HitogamiRatKey, "poison_duration", 5f);
            hitogamiRatPoisonDps = AbilityVal(HitogamiRatKey, "poison_dps", 70f);
            hitogamiRatPoisonTickInterval = Math.Max(0.1f, AbilityVal(HitogamiRatKey, "poison_tick_interval", 0.5f));

            Array.Clear(costs, 0, costs.Length);
            costs[(int)ItemId.PigBrick] = (int)KvFloat(PigBrickKey, "ItemCost", 1000f);
            costs[(int)ItemId.PigBrickPoint] = (int)KvFloat(PigBrickPointKey, "ItemCost", 600f);
            costs[(int)ItemId.GuardCharm] = (int)KvFloat(GuardCharmKey, "ItemCost", 5000f);
            costs[(int)ItemId.VanishStep] = (int)KvFloat(VanishStepKey, "ItemCost", 5000f);
            costs[(int)ItemId.Kaleidoscope] = (int)KvFloat(KaleidoscopeKey, "ItemCost", 5000f);
            costs[(int)ItemId.TohsakaTokiomi] = (int)KvFloat(TohsakaTokiomiKey, "ItemCost", 5000f);
            costs[(int)ItemId.Bat] = (int)KvFloat(BatKey, "ItemCost", 5000f);
            costs[(int)ItemId.Kawarimi] = (int)KvFloat(KawarimiKey, "ItemCost", 5000f);
            costs[(int)ItemId.DoomShroom] = (int)KvFloat(DoomShroomKey, "ItemCost", 7500f);
            costs[(int)ItemId.HitogamiRat] = (int)KvFloat(HitogamiRatKey, "ItemCost", 4500f);
            costs[(int)ItemId.Squash] = (int)KvFloat(SquashKey, "ItemCost", 5000f);
            costs[(int)ItemId.WardObserver] = (int)KvFloat(WardObserverKey, "ItemCost", 2500f);
            costs[(int)ItemId.WardSentry] = (int)KvFloat(WardSentryKey, "ItemCost", 750f);
            costs[(int)ItemId.DustOfAppearance] = (int)KvFloat(DustOfAppearanceKey, "ItemCost", 500f);
            costs[(int)ItemId.TeterivBeer] = (int)KvFloat(TeterivBeerKey, "ItemCost", 500f);
            costs[(int)ItemId.FatePig] = (int)KvFloat(FatePigKey, "ItemCost", 6000f);
            costs[(int)ItemId.DanteClock] = (int)KvFloat(DanteClockKey, "ItemCost", 10000f);
            costs[(int)ItemId.BlackMarketGuard] = (int)KvFloat(BlackMarketGuardKey, "ItemCost", 6000f);
            costs[(int)ItemId.BlinkDagger] = (int)KvFloat(BlinkDaggerKey, "ItemCost", 3000f);
            costs[(int)ItemId.Contract] = (int)KvFloat(ContractKey, "ItemCost", 6000f);
            costs[(int)ItemId.Strashilka] = (int)KvFloat(StrashilkaKey, "ItemCost", 12500f);
            costs[(int)ItemId.CraftBeer] = (int)KvFloat(CraftBeerKey, "ItemCost", 2000f);
            costs[(int)ItemId.IkkiRelic] = relicCost;
            costs[(int)ItemId.ZenitsuRelic] = relicCost;
            costs[(int)ItemId.VespaRelic] = relicCost;
            costs[(int)ItemId.LiShuwenRelic] = relicCost;
            costs[(int)ItemId.LeiHengRelic] = relicCost;
            costs[(int)ItemId.MetalBatRelic] = relicCost;
            costs[(int)ItemId.BillyRelic] = relicCost;
            costs[(int)ItemId.RicardoRelic] = relicCost;
            costs[(int)ItemId.HeiRelic] = relicCost;
            costs[(int)ItemId.BrunoRelic] = relicCost;
            costs[(int)ItemId.RohanRelic] = relicCost;
            for (int i = 0; i < SynthesisRecipes.Length; i++)
            {
                var r = SynthesisRecipes[i];
                costs[(int)r.Result] = costs[(int)r.First] + costs[(int)r.Second];
            }
            costs[(int)ItemId.DuelTagIn] = DuelState.TagInCost;
            costs[(int)ItemId.DuelSquashRain] = DuelState.SquashRainCost;
            costs[(int)ItemId.DuelSquashSquad] = DuelState.SquashSquadCost;
            costs[(int)ItemId.DuelTomato] = DuelState.TomatoCost;
            costs[(int)ItemId.DuelBigBob] = DuelState.BigBobCost;
            costs[(int)ItemId.BigBob] = DuelState.BigBobCost;
            costs[(int)ItemId.ValencinaRelic] = relicCost;
            costs[(int)ItemId.KiraRelic] = relicCost;
            costs[(int)ItemId.OkadaRelic] = relicCost;
            costs[(int)ItemId.LancelotRelic] = relicCost;

            Array.Clear(castRanges, 0, castRanges.Length);
            castRanges[(int)ItemId.PigBrick] = KvFloat(PigBrickKey, "AbilityCastRange", 585f);
            castRanges[(int)ItemId.HitogamiRat] = KvFloat(HitogamiRatKey, "AbilityCastRange", 600f);
            castRanges[(int)ItemId.PigBrickPoint] = pigBrickPointDistance;
            castRanges[(int)ItemId.VanishStep] = vanishStepBlinkRange;
            castRanges[(int)ItemId.WardObserver] = KvFloat(WardObserverKey, "AbilityCastRange", 500f);
            castRanges[(int)ItemId.WardSentry] = KvFloat(WardSentryKey, "AbilityCastRange", 500f);
            castRanges[(int)ItemId.Strashilka] = KvFloat(StrashilkaKey, "AbilityCastRange", 400f);
            castRanges[(int)ItemId.Squash] = KvFloat(SquashKey, "AbilityCastRange", 450f);
            castRanges[(int)ItemId.BigBob] = castRanges[(int)ItemId.Squash];
            castRanges[(int)ItemId.BlinkDagger] = blinkDaggerRange;
            castRanges[(int)ItemId.MegaStrashilkaSquash] = castRanges[(int)ItemId.Strashilka];
            castRanges[(int)ItemId.MegaBlinkShroom] = blinkDaggerRange;
            castRanges[(int)ItemId.MegaShadowGuard] = vanishStepBlinkRange;

            Array.Clear(combatLevels, 0, combatLevels.Length);
            combatLevels[(int)ItemId.PigBrick] = (int)KvFloat(PigBrickKey, "CombatLevel", 1f);
            combatLevels[(int)ItemId.HitogamiRat] = (int)KvFloat(HitogamiRatKey, "CombatLevel", 2f);
            combatLevels[(int)ItemId.PigBrickPoint] = (int)KvFloat(PigBrickPointKey, "CombatLevel", 1f);
            combatLevels[(int)ItemId.GuardCharm] = (int)KvFloat(GuardCharmKey, "CombatLevel", 1f);
            combatLevels[(int)ItemId.FatePig] = (int)KvFloat(FatePigKey, "CombatLevel", 3f);
            combatLevels[(int)ItemId.MegaPigShroom] = combatLevels[(int)ItemId.FatePig];
            combatLevels[(int)ItemId.MegaShadowGuard] = combatLevels[(int)ItemId.GuardCharm];

            Array.Clear(sellable, 0, sellable.Length);
            Array.Clear(droppable, 0, droppable.Length);
            Array.Clear(shareable, 0, shareable.Length);
            CacheItemFlags(ItemId.PigBrick, PigBrickKey, defaultDroppable: true);
            CacheItemFlags(ItemId.PigBrickPoint, PigBrickPointKey, defaultDroppable: true);
            CacheItemFlags(ItemId.GuardCharm, GuardCharmKey, defaultDroppable: true);
            CacheItemFlags(ItemId.VanishStep, VanishStepKey, defaultDroppable: true);
            CacheItemFlags(ItemId.Kaleidoscope, KaleidoscopeKey, defaultDroppable: true);
            CacheItemFlags(ItemId.TohsakaTokiomi, TohsakaTokiomiKey, defaultDroppable: true);
            CacheItemFlags(ItemId.Bat, BatKey, defaultDroppable: true);
            CacheItemFlags(ItemId.Kawarimi, KawarimiKey, defaultDroppable: true);
            CacheItemFlags(ItemId.DoomShroom, DoomShroomKey, defaultDroppable: true);
            CacheItemFlags(ItemId.HitogamiRat, HitogamiRatKey, defaultDroppable: true);
            CacheItemFlags(ItemId.Squash, SquashKey, defaultDroppable: true);
            CacheItemFlags(ItemId.WardObserver, WardObserverKey, defaultDroppable: true);
            CacheItemFlags(ItemId.WardSentry, WardSentryKey, defaultDroppable: true);
            CacheItemFlags(ItemId.DustOfAppearance, DustOfAppearanceKey, defaultDroppable: true);
            CacheItemFlags(ItemId.TeterivBeer, TeterivBeerKey, defaultDroppable: true);
            CacheItemFlags(ItemId.FatePig, FatePigKey, defaultDroppable: true);
            CacheItemFlags(ItemId.DanteClock, DanteClockKey, defaultDroppable: true);
            CacheItemFlags(ItemId.BlinkDagger, BlinkDaggerKey, defaultDroppable: true);
            CacheItemFlags(ItemId.Contract, ContractKey, defaultDroppable: true, defaultShareable: false);
            CacheItemFlags(ItemId.Strashilka, StrashilkaKey, defaultDroppable: true);
            CacheItemFlags(ItemId.CraftBeer, CraftBeerKey, defaultDroppable: true);
            CacheItemFlags(ItemId.IkkiRelic, IkkiRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.ZenitsuRelic, ZenitsuRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.VespaRelic, VespaRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.LiShuwenRelic, LiShuwenRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.LeiHengRelic, LeiHengRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.MetalBatRelic, MetalBatRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.BillyRelic, BillyRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.RicardoRelic, RicardoRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.HeiRelic, HeiRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.BrunoRelic, BrunoRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.RohanRelic, RohanRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.ValencinaRelic, ValencinaRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.KiraRelic, KiraRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.OkadaRelic, OkadaRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.LancelotRelic, LancelotRelicKey, defaultDroppable: false);
            CacheItemFlags(ItemId.ZelretchSword, ZelretchSwordKey, defaultDroppable: false);
            CacheItemFlags(ItemId.BlackMarketGuard, BlackMarketGuardKey, defaultDroppable: false);
            for (int i = 0; i < SynthesisRecipes.Length; i++)
            {
                int idx = (int)SynthesisRecipes[i].Result;
                sellable[idx] = true;
                droppable[idx] = true;
                shareable[idx] = true;
            }
            sellable[(int)ItemId.DuelTagIn] = false;
            droppable[(int)ItemId.DuelTagIn] = true;
            shareable[(int)ItemId.DuelTagIn] = true;
            sellable[(int)ItemId.DuelSquashRain] = false;
            droppable[(int)ItemId.DuelSquashRain] = true;
            shareable[(int)ItemId.DuelSquashRain] = true;
            sellable[(int)ItemId.DuelSquashSquad] = false;
            droppable[(int)ItemId.DuelSquashSquad] = true;
            shareable[(int)ItemId.DuelSquashSquad] = true;
            sellable[(int)ItemId.DuelTomato] = false;
            droppable[(int)ItemId.DuelTomato] = true;
            shareable[(int)ItemId.DuelTomato] = true;
            sellable[(int)ItemId.DuelBigBob] = false;
            droppable[(int)ItemId.DuelBigBob] = true;
            shareable[(int)ItemId.DuelBigBob] = true;
            sellable[(int)ItemId.BigBob] = true;
            droppable[(int)ItemId.BigBob] = true;
            shareable[(int)ItemId.BigBob] = true;
            sellable[(int)ItemId.PepsiCan] = false;
            droppable[(int)ItemId.PepsiCan] = true;
            shareable[(int)ItemId.PepsiCan] = true;
            castRanges[(int)ItemId.PepsiCan] = PepsimanRaceState.CanThrowRange;
            sellable[(int)ItemId.ColaCan] = false;
            droppable[(int)ItemId.ColaCan] = true;
            shareable[(int)ItemId.ColaCan] = true;
            castRanges[(int)ItemId.ColaCan] = PepsimanRaceState.CanThrowRange;
            sellable[(int)ItemId.BigPepsiCan] = false;
            droppable[(int)ItemId.BigPepsiCan] = true;
            shareable[(int)ItemId.BigPepsiCan] = true;
            sellable[(int)ItemId.Nanatsuyoru] = false;
            droppable[(int)ItemId.Nanatsuyoru] = false;
            shareable[(int)ItemId.Nanatsuyoru] = false;
            castRanges[(int)ItemId.Nanatsuyoru] = NanatsuyoruCastRange;
        }

        static void CacheItemFlags(ItemId id, string key, bool defaultDroppable, bool? defaultShareable = null)
        {
            sellable[(int)id] = KvFloat(key, "ItemSellable", defaultDroppable ? 1f : 0f) > 0f;
            droppable[(int)id] = KvFloat(key, "ItemDroppable", defaultDroppable ? 1f : 0f) > 0f;
            bool fallbackShare = defaultShareable ?? defaultDroppable;
            if (HeroData.HasAbility(key) && HeroData.Ability(key).TryGetValue("ItemShareability", out var raw) && raw is string s)
                shareable[(int)id] = string.Equals(s, "ITEM_FULLY_SHAREABLE", StringComparison.OrdinalIgnoreCase);
            else
                shareable[(int)id] = fallbackShare;
        }

        public static ItemTargetKind TargetKindOf(ItemId id) => id switch
        {
            ItemId.ZelretchSword => ItemTargetKind.NoTarget,
            ItemId.GuardCharm => ItemTargetKind.NoTarget,
            ItemId.Kaleidoscope => ItemTargetKind.NoTarget,
            ItemId.TohsakaTokiomi => ItemTargetKind.NoTarget,
            ItemId.Bat => ItemTargetKind.NoTarget,
            ItemId.Kawarimi => ItemTargetKind.NoTarget,
            ItemId.DanteClock => ItemTargetKind.NoTarget,
            ItemId.DustOfAppearance => ItemTargetKind.NoTarget,
            ItemId.TeterivBeer => ItemTargetKind.NoTarget,
            ItemId.CraftBeer => ItemTargetKind.NoTarget,
            ItemId.LancelotRelic => ItemTargetKind.NoTarget,
            ItemId.DuelTagIn => ItemTargetKind.NoTarget,
            ItemId.DuelSquashRain => ItemTargetKind.NoTarget,
            ItemId.DuelSquashSquad => ItemTargetKind.NoTarget,
            ItemId.DuelBigBob => ItemTargetKind.NoTarget,
            ItemId.BigPepsiCan => ItemTargetKind.NoTarget,
            ItemId.Contract => ItemTargetKind.EnemyHeroPicker,
            ItemId.PigBrickPoint => ItemTargetKind.Point,
            ItemId.VanishStep => ItemTargetKind.Point,
            ItemId.WardObserver => ItemTargetKind.Point,
            ItemId.WardSentry => ItemTargetKind.Point,
            ItemId.FatePig => ItemTargetKind.Point,
            ItemId.BlinkDagger => ItemTargetKind.Point,
            ItemId.Strashilka => ItemTargetKind.Point,
            ItemId.BigBob => ItemTargetKind.Point,
            ItemId.Squash => ItemTargetKind.Point,
            ItemId.MegaPigShroom => ItemTargetKind.Point,
            ItemId.MegaStrashilkaSquash => ItemTargetKind.Point,
            ItemId.MegaBlinkShroom => ItemTargetKind.Point,
            ItemId.MegaShadowGuard => ItemTargetKind.Point,
            ItemId.DuelTomato => ItemTargetKind.Point,
            ItemId.PigBrick => ItemTargetKind.UnitEnemy,
            ItemId.PepsiCan => ItemTargetKind.PepsimanTarget,
            ItemId.ColaCan => ItemTargetKind.UnitEnemy,
            ItemId.HitogamiRat => ItemTargetKind.Building,
            ItemId.Nanatsuyoru => ItemTargetKind.Building,
            _ => ItemTargetKind.None,
        };

        public static bool IsActive(ItemId id) => TargetKindOf(id) != ItemTargetKind.None;

        /// <summary>True for immediate items that do not interrupt casts or require facing (DOTA_ABILITY_BEHAVIOR_IMMEDIATE).</summary>
        public static bool IsImmediate(ItemId id) => id switch
        {
            ItemId.ZelretchSword => true,
            ItemId.GuardCharm => true,
            ItemId.Kaleidoscope => true,
            ItemId.TohsakaTokiomi => true,
            ItemId.Bat => true,
            ItemId.Kawarimi => true,
            ItemId.DanteClock => true,
            ItemId.DustOfAppearance => true,
            ItemId.TeterivBeer => true,
            ItemId.CraftBeer => true,
            ItemId.LancelotRelic => true,
            ItemId.DuelTagIn => true,
            ItemId.DuelSquashRain => true,
            ItemId.DuelSquashSquad => true,
            ItemId.DuelTomato => true,
            ItemId.DuelBigBob => true,
            ItemId.BigPepsiCan => true,
            ItemId.Contract => true,
            _ => false,
        };

        /// <summary>Items that may be activated even during the round Buy Phase (e.g. Contract targeting next round).</summary>
        public static bool UsableInBuyPhase(ItemId id) => id == ItemId.Contract || id == ItemId.LancelotRelic;

        /// <summary>Items forbidden from Emiya Shirou's Projection crafting.</summary>
        public static bool IsProjectionForbidden(ItemId id) =>
            id == ItemId.BlackMarketGuard || id == ItemId.CraftBeer || id == ItemId.Contract || IsDuelExclusiveItem(id)
            || IsPepsimanEventCan(id) || id == ItemId.BigPepsiCan || id == ItemId.Nanatsuyoru;

        /// <summary>True for items whose Shirou-projected copy is single-use and shatters with sound after one activation.</summary>
        public static bool BreaksAfterSingleUseWhenProjected(ItemId id) =>
            IsBlackMarketExclusive(id) && IsActive(id);

        /// <summary>Starting charge count for an item, granting 1 charge to single-use Shirou projections (Zelretch Sword, Black Market actives).</summary>
        public static ushort InitialChargesFor(ItemId id, bool projected) =>
            projected && (id == ItemId.ZelretchSword || BreaksAfterSingleUseWhenProjected(id))
                ? Math.Max((ushort)1, InitialCharges(id))
                : InitialCharges(id);

        public static bool HasShopStock(ItemId id) => id == ItemId.WardObserver || id == ItemId.WardSentry;

        public static int MaxShopStock(ItemId id) => id switch
        {
            ItemId.WardObserver => ObserverWardMaxStock,
            ItemId.WardSentry => SentryWardMaxStock,
            _ => 0,
        };

        public static bool IsRelic(ItemId id) =>
            id == ItemId.IkkiRelic || id == ItemId.ZenitsuRelic || id == ItemId.VespaRelic || id == ItemId.LiShuwenRelic
            || id == ItemId.LeiHengRelic || id == ItemId.MetalBatRelic || id == ItemId.BillyRelic
            || id == ItemId.RicardoRelic || id == ItemId.HeiRelic || id == ItemId.BrunoRelic || id == ItemId.RohanRelic
            || id == ItemId.ValencinaRelic || id == ItemId.KiraRelic || id == ItemId.OkadaRelic || id == ItemId.LancelotRelic;

        public static bool GrantsTalentCurrencyOnAcquire(ItemId id) => IsRelic(id);

        public static bool IsBaseShopItem(ItemId id) => id switch
        {
            ItemId.PigBrick or ItemId.PigBrickPoint or ItemId.GuardCharm or ItemId.VanishStep or ItemId.Kaleidoscope
                or ItemId.TohsakaTokiomi or ItemId.Bat or ItemId.Kawarimi or ItemId.DoomShroom
                or ItemId.WardObserver or ItemId.WardSentry or ItemId.DustOfAppearance
                or ItemId.TeterivBeer => true,
            _ => false,
        };

        /// <summary>Base-shop consumables that can be purchased outside both bases (at <see cref="RoundState.RemoteShopPriceMultiplier"/> price, directly into main inventory only).</summary>
        public static bool IsBuyableAnywhere(ItemId id) =>
            id == ItemId.PigBrick || id == ItemId.PigBrickPoint
            || id == ItemId.WardObserver || id == ItemId.WardSentry
            || id == ItemId.DustOfAppearance || id == ItemId.TeterivBeer;

        public static bool IsBlackMarketExclusive(ItemId id) => id switch
        {
            ItemId.FatePig or ItemId.DanteClock or ItemId.BlackMarketGuard
                or ItemId.BlinkDagger or ItemId.Contract or ItemId.Strashilka or ItemId.BigBob or ItemId.CraftBeer
                or ItemId.Squash or ItemId.HitogamiRat => true,
            _ => false,
        };

        public static bool IsMegaItem(ItemId id) => id switch
        {
            ItemId.MegaPigShroom or ItemId.MegaStrashilkaSquash or ItemId.MegaBlinkShroom or ItemId.MegaShadowGuard => true,
            _ => false,
        };

        public static bool TryFindSynthesisRecipe(ItemId a, ItemId b, out ItemSynthesisRecipe recipe)
        {
            for (int i = 0; i < SynthesisRecipes.Length; i++)
            {
                if (SynthesisRecipes[i].Matches(a, b))
                {
                    recipe = SynthesisRecipes[i];
                    return true;
                }
            }
            recipe = default;
            return false;
        }

        public static bool TryGetSynthesisRecipeForResult(ItemId result, out ItemSynthesisRecipe recipe)
        {
            for (int i = 0; i < SynthesisRecipes.Length; i++)
            {
                if (SynthesisRecipes[i].Result == result)
                {
                    recipe = SynthesisRecipes[i];
                    return true;
                }
            }
            recipe = default;
            return false;
        }

        public static bool HasSynthesisRecipeForIngredient(ItemId id)
        {
            for (int i = 0; i < SynthesisRecipes.Length; i++)
                if (SynthesisRecipes[i].First == id || SynthesisRecipes[i].Second == id) return true;
            return false;
        }

        public static bool IsStackable(ItemId id) =>
            id == ItemId.WardObserver || id == ItemId.WardSentry || id == ItemId.DustOfAppearance || id == ItemId.TeterivBeer
            || id == ItemId.PigBrick || id == ItemId.PigBrickPoint || id == ItemId.FatePig || id == ItemId.Squash || id == ItemId.HitogamiRat
            || id == ItemId.MegaPigShroom || IsDuelExclusiveItem(id) || IsPepsimanEventCan(id);

        public static ushort MaxStackCharges(ItemId id) => IsStackable(id) ? ushort.MaxValue : InitialCharges(id);

        public static string SharedCooldownGroup(ItemId id) => id switch
        {
            ItemId.PigBrick or ItemId.PigBrickPoint => "pig_brick",
            ItemId.TohsakaTokiomi or ItemId.Bat or ItemId.Kawarimi => "reaction_charm",
            ItemId.PepsiCan or ItemId.ColaCan => "pepsiman_can",
            _ => null,
        };

        /// <summary>True for defensive, shield, and counter/reaction items checked by anti-counter rules (Rohan D, Ricardo Strict Rules).</summary>
        public static bool IsCounterOrDefensiveItem(ItemId id) =>
            SharedCooldownGroup(id) == "reaction_charm"
            || id is ItemId.GuardCharm or ItemId.MegaShadowGuard or ItemId.BlackMarketGuard or ItemId.DanteClock;

        public static ItemId RelicForHero(string loadout) => loadout switch
        {
            Loadouts.Ikki => ItemId.IkkiRelic,
            Loadouts.Zenitsu => ItemId.ZenitsuRelic,
            Loadouts.Vespa => ItemId.VespaRelic,
            Loadouts.LiShuwen => ItemId.LiShuwenRelic,
            Loadouts.LeiHeng => ItemId.LeiHengRelic,
            Loadouts.MetalBat => ItemId.MetalBatRelic,
            Loadouts.Billy => ItemId.BillyRelic,
            Loadouts.Ricardo => ItemId.RicardoRelic,
            Loadouts.Hei => ItemId.HeiRelic,
            Loadouts.Bruno => ItemId.BrunoRelic,
            Loadouts.Rohan => ItemId.RohanRelic,
            Loadouts.Valencina => ItemId.ValencinaRelic,
            Loadouts.Kira => ItemId.KiraRelic,
            Loadouts.Okada => ItemId.OkadaRelic,
            Loadouts.Lancelot => ItemId.LancelotRelic,
            _ => ItemId.None,
        };

        public static int Cost(ItemId id) { EnsureCache(); return (uint)id < (uint)costs.Length ? costs[(int)id] : 0; }
        public static float CastRange(ItemId id) { EnsureCache(); return (uint)id < (uint)castRanges.Length ? castRanges[(int)id] : 0f; }
        public static int CombatLevelOf(ItemId id) { EnsureCache(); return (uint)id < (uint)combatLevels.Length ? combatLevels[(int)id] : 0; }
        public static bool IsSellable(ItemId id) { EnsureCache(); return (uint)id < (uint)sellable.Length && sellable[(int)id]; }
        public static bool IsDroppable(ItemId id) { EnsureCache(); return (uint)id < (uint)droppable.Length && droppable[(int)id]; }
        public static bool IsShareable(ItemId id) { EnsureCache(); return (uint)id < (uint)shareable.Length && shareable[(int)id]; }

        public static float AreaHint(ItemId id) => id switch
        {
            ItemId.WardSentry => WardSentryTrueSightRange,
            ItemId.Strashilka => StrashilkaRadius,
            ItemId.BigBob => DuelState.BigBobImpactRadius,
            ItemId.Squash => SquashDetectionRadius,
            ItemId.HitogamiRat => HitogamiRatTriggerRadius,
            ItemId.MegaStrashilkaSquash => StrashilkaRadius,
            ItemId.DuelTomato => 110f,
            _ => 0f,
        };

        public static int RelicCost { get { EnsureCache(); return relicCost; } }
        public static float IkkiRelicDuration { get { EnsureCache(); return ikkiRelicDuration; } }
        public static float IkkiRelicBonusAgility { get { EnsureCache(); return ikkiRelicBonusAgility; } }
        public static float ZenitsuRelicMarkChargeGain { get { EnsureCache(); return zenitsuRelicMarkChargeGain; } }
        public static float ZelretchCooldown { get { EnsureCache(); return zelretchCooldown; } }
        public static float ZelretchEmptyCooldown { get { EnsureCache(); return zelretchEmptyCooldown; } }

        public static byte PigBrickCharges { get { EnsureCache(); return pigBrickCharges; } }
        public static float PigBrickCooldown { get { EnsureCache(); return pigBrickCooldown; } }
        public static float PigBrickDamage { get { EnsureCache(); return pigBrickDamage; } }
        public static float PigBrickStunDuration { get { EnsureCache(); return pigBrickStunDuration; } }
        public static float PigBrickSpeed { get { EnsureCache(); return pigBrickSpeed; } }
        public static float PigBrickRadius { get { EnsureCache(); return pigBrickRadius; } }
        public static float PigBrickLifetime { get { EnsureCache(); return pigBrickLifetime; } }
        public static float PigBrickPointDistance { get { EnsureCache(); return pigBrickPointDistance; } }
        public static float PigBrickKnockbackDistance { get { EnsureCache(); return pigBrickKnockbackDistance; } }
        public static float PigBrickKnockbackDuration { get { EnsureCache(); return pigBrickKnockbackDuration; } }

        public static float FatePigCooldown { get { EnsureCache(); return fatePigCooldown; } }
        public static float FatePigSpeed { get { EnsureCache(); return fatePigSpeed; } }
        public static float FatePigChargeTime { get { EnsureCache(); return fatePigChargeTime; } }
        public static float FatePigMaxDamage { get { EnsureCache(); return fatePigMaxDamage; } }
        public static float FatePigMaxRadius { get { EnsureCache(); return fatePigMaxRadius; } }
        public static float FatePigMaxStun { get { EnsureCache(); return fatePigMaxStun; } }

        public static float GuardCharmCooldown { get { EnsureCache(); return guardCharmCooldown; } }
        public static int GuardCharmLevel { get { EnsureCache(); return guardCharmLevel; } }
        public static float GuardCharmDuration { get { EnsureCache(); return guardCharmDuration; } }

        public static float VanishStepCooldown { get { EnsureCache(); return vanishStepCooldown; } }
        public static float VanishStepHideDelay { get { EnsureCache(); return vanishStepHideDelay; } }
        public static float VanishStepHideDuration { get { EnsureCache(); return vanishStepHideDuration; } }
        public static float VanishStepBlinkRange { get { EnsureCache(); return vanishStepBlinkRange; } }

        public static float ReactionCharmCooldown { get { EnsureCache(); return reactionCharmCooldown; } }
        public static float ReactionCharmDuration { get { EnsureCache(); return reactionCharmDuration; } }
        public static float ReactionCharmThreshold { get { EnsureCache(); return reactionCharmThreshold; } }
        public static float ReactionCharmAccumulatedThreshold { get { EnsureCache(); return reactionCharmAccumulatedThreshold; } }
        public static float TohsakaRadius { get { EnsureCache(); return tohsakaRadius; } }
        public static float TohsakaStunDuration { get { EnsureCache(); return tohsakaStunDuration; } }
        public static float BatBehindDistance { get { EnsureCache(); return batBehindDistance; } }
        public static float KawarimiMinRadius { get { EnsureCache(); return kawarimiMinRadius; } }
        public static float KawarimiMaxRadius { get { EnsureCache(); return kawarimiMaxRadius; } }
        public static float KawarimiBaseInvisDuration { get { EnsureCache(); return kawarimiBaseInvisDuration; } }

        public static float WardObserverLifetime { get { EnsureCache(); return wardObserverLifetime; } }
        public static float WardSentryLifetime { get { EnsureCache(); return wardSentryLifetime; } }
        public static float WardSentryTrueSightRange { get { EnsureCache(); return wardSentryTrueSightRange; } }

        public static float DanteClockCooldown { get { EnsureCache(); return danteClockCooldown; } }
        public static float DanteClockDuration { get { EnsureCache(); return danteClockDuration; } }

        public static float BlinkDaggerCooldown { get { EnsureCache(); return blinkDaggerCooldown; } }
        public static float BlinkDaggerRange { get { EnsureCache(); return blinkDaggerRange; } }
        public static float BlinkDaggerInvisDuration { get { EnsureCache(); return blinkDaggerInvisDuration; } }

        public static float StrashilkaRadius { get { EnsureCache(); return strashilkaRadius; } }
        public static float StrashilkaMinStunDuration { get { EnsureCache(); return strashilkaMinStunDuration; } }
        public static float StrashilkaStunDuration { get { EnsureCache(); return strashilkaStunDuration; } }
        public static float StrashilkaRampDuration { get { EnsureCache(); return strashilkaRampDuration; } }
        public static float StrashilkaHitDamage { get { EnsureCache(); return strashilkaHitDamage; } }
        public static float StrashilkaHitStun { get { EnsureCache(); return strashilkaHitStun; } }
        public static float StrashilkaThrowDamage { get { EnsureCache(); return strashilkaThrowDamage; } }
        public static float StrashilkaThrowDistance { get { EnsureCache(); return strashilkaThrowDistance; } }

        public static float LancelotRelicCooldown { get { EnsureCache(); return lancelotRelicCooldown; } }
        /// <summary>How long the horse stays over Lancelot's head. Pure decoration.</summary>
        public static float LancelotRelicEmojiDuration { get { EnsureCache(); return lancelotRelicEmojiDuration; } }
        public static float TeterivBeerCooldown { get { EnsureCache(); return teterivBeerCooldown; } }
        public static float TeterivBeerHealTotal { get { EnsureCache(); return teterivBeerHealTotal; } }
        public static float TeterivBeerDuration { get { EnsureCache(); return teterivBeerDuration; } }

        public static float ContractCooldown { get { EnsureCache(); return contractCooldown; } }
        public static float ContractAllyDamageMultiplier { get { EnsureCache(); return contractAllyDamageMultiplier; } }
        public static float ContractMirrorDamagePercent { get { EnsureCache(); return contractMirrorDamagePercent; } }

        public static float DustCooldown { get { EnsureCache(); return dustCooldown; } }
        public static float DustDuration { get { EnsureCache(); return dustDuration; } }
        public static float DustRadius { get { EnsureCache(); return dustRadius; } }

        public static float DoomShroomCooldown { get { EnsureCache(); return doomShroomCooldown; } }
        public static float DoomShroomFuseDuration { get { EnsureCache(); return doomShroomFuseDuration; } }
        public static float DoomShroomInnerRadius { get { EnsureCache(); return doomShroomInnerRadius; } }
        public static float DoomShroomOuterRadius { get { EnsureCache(); return doomShroomOuterRadius; } }
        public static float DoomShroomInnerDamage { get { EnsureCache(); return doomShroomInnerDamage; } }
        public static float DoomShroomOuterDamage { get { EnsureCache(); return doomShroomOuterDamage; } }
        public static float DoomShroomInnerStun { get { EnsureCache(); return doomShroomInnerStun; } }
        public static float DoomShroomOuterStun { get { EnsureCache(); return doomShroomOuterStun; } }
        public static float CraftBeerCooldown { get { EnsureCache(); return craftBeerCooldown; } }
        public static float CraftBeerRefillPercent { get { EnsureCache(); return craftBeerRefillPercent; } }
        public static float CraftBeerRefillFraction => CraftBeerRefillPercent * 0.01f;
        public static float KaleidoscopeCooldown { get { EnsureCache(); return kaleidoscopeCooldown; } }
        public static float KaleidoscopeDuration { get { EnsureCache(); return kaleidoscopeDuration; } }
        public static float KaleidoscopeDamageAmpPercent { get { EnsureCache(); return kaleidoscopeDamageAmpPercent; } }
        public static float SquashCooldown { get { EnsureCache(); return squashCooldown; } }
        public static float SquashLifetime { get { EnsureCache(); return squashLifetime; } }
        public static float SquashDetectionRadius { get { EnsureCache(); return squashDetectionRadius; } }
        public static float SquashMaxJumpRange { get { EnsureCache(); return squashMaxJumpRange; } }
        public static float SquashDirectRadius { get { EnsureCache(); return squashDirectRadius; } }
        public static float SquashImpactRadius { get { EnsureCache(); return squashImpactRadius; } }
        public static float SquashDirectDamage { get { EnsureCache(); return squashDirectDamage; } }
        public static float SquashDamage { get { EnsureCache(); return squashDamage; } }
        public static float SquashDirectStunDuration { get { EnsureCache(); return squashDirectStunDuration; } }
        public static float SquashStunDuration { get { EnsureCache(); return squashStunDuration; } }
        public static float SquashLookDuration { get { EnsureCache(); return squashLookDuration; } }
        public static float SquashPreLaunchDuration { get { EnsureCache(); return squashPreLaunchDuration; } }
        public static float SquashRiseDuration { get { EnsureCache(); return squashRiseDuration; } }
        public static float SquashFallDuration { get { EnsureCache(); return squashFallDuration; } }
        public static float SquashSlamHoldDuration { get { EnsureCache(); return squashSlamHoldDuration; } }
        public static float HitogamiRatCooldown { get { EnsureCache(); return hitogamiRatCooldown; } }
        public static float HitogamiRatTriggerRadius { get { EnsureCache(); return hitogamiRatTriggerRadius; } }
        public static float HitogamiRatInfestLifetime { get { EnsureCache(); return hitogamiRatInfestLifetime; } }
        public static float HitogamiRatMoveSpeed { get { EnsureCache(); return hitogamiRatMoveSpeed; } }
        public static float HitogamiRatChaseLifetime { get { EnsureCache(); return hitogamiRatChaseLifetime; } }
        public static float HitogamiRatLatchRange { get { EnsureCache(); return hitogamiRatLatchRange; } }
        public static float HitogamiRatLeapDuration { get { EnsureCache(); return hitogamiRatLeapDuration; } }
        public static float HitogamiRatInflateDuration { get { EnsureCache(); return hitogamiRatInflateDuration; } }
        public static float HitogamiRatExplosionRadius { get { EnsureCache(); return hitogamiRatExplosionRadius; } }
        public static float HitogamiRatExplosionDamage { get { EnsureCache(); return hitogamiRatExplosionDamage; } }
        public static float HitogamiRatPoisonDuration { get { EnsureCache(); return hitogamiRatPoisonDuration; } }
        public static float HitogamiRatPoisonDps { get { EnsureCache(); return hitogamiRatPoisonDps; } }
        public static float HitogamiRatPoisonTickInterval { get { EnsureCache(); return hitogamiRatPoisonTickInterval; } }

        public static byte InitialCharges(ItemId id) => id switch
        {
            ItemId.PigBrick => PigBrickCharges,
            ItemId.PigBrickPoint => PigBrickCharges,
            ItemId.WardObserver => 1,
            ItemId.WardSentry => 1,
            ItemId.DustOfAppearance => 1,
            ItemId.FatePig => 1,
            ItemId.BlinkDagger => 1,
            ItemId.Contract => 1,
            ItemId.Strashilka => 1,
            ItemId.BigBob => 1,
            ItemId.TeterivBeer => 1,
            ItemId.DoomShroom => 1,
            ItemId.HitogamiRat => 1,
            ItemId.Squash => 1,
            ItemId.CraftBeer => 1,
            ItemId.MegaPigShroom => 1,
            ItemId.MegaStrashilkaSquash => 1,
            ItemId.MegaBlinkShroom => 1,
            ItemId.DuelTagIn => 1,
            ItemId.DuelSquashRain => 1,
            ItemId.DuelSquashSquad => 1,
            ItemId.DuelTomato => DuelState.TomatoCharges,
            ItemId.DuelBigBob => 1,
            ItemId.PepsiCan => 1,
            ItemId.ColaCan => 1,
            ItemId.BigPepsiCan => 1,
            _ => 0,
        };

        public static float BaseCooldown(ItemId id) => id switch
        {
            ItemId.ZelretchSword => ZelretchCooldown,
            ItemId.PigBrick => PigBrickCooldown,
            ItemId.PigBrickPoint => PigBrickCooldown,
            ItemId.GuardCharm => GuardCharmCooldown,
            ItemId.VanishStep => VanishStepCooldown,
            ItemId.Kaleidoscope => KaleidoscopeCooldown,
            ItemId.TohsakaTokiomi => ReactionCharmCooldown,
            ItemId.Bat => ReactionCharmCooldown,
            ItemId.Kawarimi => ReactionCharmCooldown,
            ItemId.FatePig => FatePigCooldown,
            ItemId.DanteClock => DanteClockCooldown,
            ItemId.BlinkDagger => BlinkDaggerCooldown,
            ItemId.Contract => ContractCooldown,
            ItemId.DustOfAppearance => DustCooldown,
            ItemId.TeterivBeer => TeterivBeerCooldown,
            ItemId.DoomShroom => DoomShroomCooldown,
            ItemId.HitogamiRat => HitogamiRatCooldown,
            ItemId.Squash => SquashCooldown,
            ItemId.BigBob => BigBobCooldown,
            ItemId.CraftBeer => CraftBeerCooldown,
            ItemId.LancelotRelic => LancelotRelicCooldown,
            ItemId.MegaPigShroom => FatePigCooldown,
            ItemId.MegaBlinkShroom => BlinkDaggerCooldown,
            ItemId.MegaShadowGuard => MegaShadowGuardCooldown,
            ItemId.DuelTagIn => DuelState.TagInTeamCooldown,
            ItemId.DuelTomato => DuelState.TomatoCooldown,
            ItemId.PepsiCan => PepsimanRaceState.CanThrowCooldown,
            ItemId.ColaCan => PepsimanRaceState.CanThrowCooldown,
            ItemId.Nanatsuyoru => NanatsuyoruCooldown,
            _ => 0f,
        };
    }
}
