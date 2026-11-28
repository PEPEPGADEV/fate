// Created by ChatGPT/Codex.
using System;

namespace Fbt.Core
{
    public enum ItemId : byte
    {
        None = 0,
        IkkiRelic = 1,
        ZenitsuRelic = 2,
        ZelretchSword = 3,
        HolyGrailAntiStun = 4,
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
    }

    public enum ItemTargetKind : byte
    {
        None = 0,
        NoTarget = 1,
        Point = 2,
        UnitEnemy = 3,
    }

    public struct ItemSlot
    {
        public ItemId Id;
        public byte Charges;
        public float CooldownRemaining;

        public bool IsEmpty => Id == ItemId.None;
        public bool IsReady => CooldownRemaining <= 0f;

        public void Clear()
        {
            Id = ItemId.None;
            Charges = 0;
            CooldownRemaining = 0f;
        }
    }

    /// <summary>Data-driven item constants read from copied Dota KV files (with defaults for headless tests).</summary>
    public static class ItemCatalog
    {
        public const int MainSlotCount = 6;
        public const int StashSlotCount = 6;
        public const int TotalSlotCount = MainSlotCount + StashSlotCount;

        public const string RelicTokenKey = "item_hero_relic";
        public const string IkkiRelicKey = "item_ikki_relic";
        public const string ZenitsuRelicKey = "item_zenitsu_relic";
        public const string ZelretchSwordKey = "item_zelretch_sword";
        public const string HolyGrailAntiStunKey = "item_holy_grail_anti_stun";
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

        public const ItemId MaxItemId = ItemId.Strashilka;

        public static readonly ItemId[] BaseShopItems =
        {
            ItemId.PigBrick,
            ItemId.PigBrickPoint,
            ItemId.GuardCharm,
            ItemId.VanishStep,
            ItemId.TohsakaTokiomi,
            ItemId.Bat,
            ItemId.Kawarimi,
            ItemId.WardObserver,
            ItemId.WardSentry,
        };

        public static readonly ItemId[] BlackMarketExclusives =
        {
            ItemId.FatePig,
            ItemId.DanteClock,
            ItemId.BlackMarketGuard,
            ItemId.Strashilka,
        };

        public static string KeyOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => IkkiRelicKey,
            ItemId.ZenitsuRelic => ZenitsuRelicKey,
            ItemId.ZelretchSword => ZelretchSwordKey,
            ItemId.HolyGrailAntiStun => HolyGrailAntiStunKey,
            ItemId.PigBrick => PigBrickKey,
            ItemId.PigBrickPoint => PigBrickPointKey,
            ItemId.GuardCharm => GuardCharmKey,
            ItemId.VanishStep => VanishStepKey,
            ItemId.TohsakaTokiomi => TohsakaTokiomiKey,
            ItemId.Bat => BatKey,
            ItemId.Kawarimi => KawarimiKey,
            ItemId.WardObserver => WardObserverKey,
            ItemId.WardSentry => WardSentryKey,
            ItemId.FatePig => FatePigKey,
            ItemId.DanteClock => DanteClockKey,
            ItemId.BlackMarketGuard => BlackMarketGuardKey,
            ItemId.Strashilka => StrashilkaKey,
            _ => null,
        };

        public static ItemTargetKind TargetKindOf(ItemId id) => id switch
        {
            ItemId.ZelretchSword => ItemTargetKind.NoTarget,
            ItemId.HolyGrailAntiStun => ItemTargetKind.NoTarget,
            ItemId.GuardCharm => ItemTargetKind.NoTarget,
            ItemId.TohsakaTokiomi => ItemTargetKind.NoTarget,
            ItemId.Bat => ItemTargetKind.NoTarget,
            ItemId.Kawarimi => ItemTargetKind.NoTarget,
            ItemId.DanteClock => ItemTargetKind.NoTarget,
            ItemId.PigBrickPoint => ItemTargetKind.Point,
            ItemId.VanishStep => ItemTargetKind.Point,
            ItemId.WardObserver => ItemTargetKind.Point,
            ItemId.WardSentry => ItemTargetKind.Point,
            ItemId.FatePig => ItemTargetKind.Point,
            ItemId.Strashilka => ItemTargetKind.Point,
            ItemId.PigBrick => ItemTargetKind.UnitEnemy,
            _ => ItemTargetKind.None,
        };

        public static bool IsActive(ItemId id) => TargetKindOf(id) != ItemTargetKind.None;

        /// <summary>True for immediate items that do not interrupt casts or require facing (DOTA_ABILITY_BEHAVIOR_IMMEDIATE).</summary>
        public static bool IsImmediate(ItemId id, bool hasUpgradedIlya = false) => id switch
        {
            ItemId.ZelretchSword => true,
            ItemId.HolyGrailAntiStun => true,
            ItemId.GuardCharm => true,
            ItemId.TohsakaTokiomi => true,
            ItemId.Bat => true,
            ItemId.Kawarimi => true,
            ItemId.DanteClock => true,
            ItemId.VanishStep => hasUpgradedIlya,
            _ => false,
        };

        public static bool IsRelic(ItemId id) =>
            id == ItemId.IkkiRelic || id == ItemId.ZenitsuRelic;

        public static bool IsBaseShopItem(ItemId id) => id switch
        {
            ItemId.PigBrick or ItemId.PigBrickPoint or ItemId.GuardCharm or ItemId.VanishStep
                or ItemId.TohsakaTokiomi or ItemId.Bat or ItemId.Kawarimi
                or ItemId.WardObserver or ItemId.WardSentry => true,
            _ => false,
        };

        public static bool IsReactionCharm(ItemId id) =>
            id == ItemId.TohsakaTokiomi || id == ItemId.Bat || id == ItemId.Kawarimi;

        public static bool IsStackable(ItemId id) =>
            id == ItemId.WardObserver || id == ItemId.WardSentry;

        public static bool IsSoulbound(ItemId id) =>
            id == ItemId.IkkiRelic || id == ItemId.ZenitsuRelic || id == ItemId.ZelretchSword || id == ItemId.HolyGrailAntiStun;

        public static string SharedCooldownGroup(ItemId id) => id switch
        {
            ItemId.PigBrick or ItemId.PigBrickPoint => "pig_brick",
            ItemId.TohsakaTokiomi or ItemId.Bat or ItemId.Kawarimi => "reaction_charm",
            _ => null,
        };

        public static ItemId RelicForHero(string loadout) => loadout switch
        {
            Loadouts.Ikki => ItemId.IkkiRelic,
            Loadouts.Zenitsu => ItemId.ZenitsuRelic,
            _ => ItemId.None,
        };

        static float KvFloat(string key, string field, float fallback) =>
            HeroData.HasAbility(key) ? Kv1.Float(HeroData.Ability(key), field, fallback) : fallback;

        static float AbilityVal(string key, string field, float fallback) =>
            HeroData.HasAbility(key) && HeroData.Ability(key).TryGetValue("AbilityValues", out var block)
                && block is System.Collections.Generic.Dictionary<string, object> d
                ? Kv1.Float(d, field, fallback)
                : fallback;

        public static int Cost(ItemId id) => id switch
        {
            ItemId.PigBrick => (int)KvFloat(PigBrickKey, "ItemCost", 1000f),
            ItemId.PigBrickPoint => (int)KvFloat(PigBrickPointKey, "ItemCost", 600f),
            ItemId.GuardCharm => (int)KvFloat(GuardCharmKey, "ItemCost", 5000f),
            ItemId.VanishStep => (int)KvFloat(VanishStepKey, "ItemCost", 5000f),
            ItemId.TohsakaTokiomi => (int)KvFloat(TohsakaTokiomiKey, "ItemCost", 5000f),
            ItemId.Bat => (int)KvFloat(BatKey, "ItemCost", 5000f),
            ItemId.Kawarimi => (int)KvFloat(KawarimiKey, "ItemCost", 5000f),
            ItemId.WardObserver => (int)KvFloat(WardObserverKey, "ItemCost", 1000f),
            ItemId.WardSentry => (int)KvFloat(WardSentryKey, "ItemCost", 1000f),
            ItemId.FatePig => (int)KvFloat(FatePigKey, "ItemCost", 6000f),
            ItemId.DanteClock => (int)KvFloat(DanteClockKey, "ItemCost", 6000f),
            ItemId.BlackMarketGuard => (int)KvFloat(BlackMarketGuardKey, "ItemCost", 6000f),
            ItemId.Strashilka => (int)KvFloat(StrashilkaKey, "ItemCost", 10000f),
            ItemId.IkkiRelic or ItemId.ZenitsuRelic => RelicCost,
            _ => 0,
        };

        public static float CastRange(ItemId id) => id switch
        {
            ItemId.PigBrick => KvFloat(PigBrickKey, "AbilityCastRange", 585f),
            ItemId.PigBrickPoint => PigBrickPointDistance,
            ItemId.VanishStep => VanishStepBlinkRange,
            ItemId.WardObserver => KvFloat(WardObserverKey, "AbilityCastRange", 500f),
            ItemId.WardSentry => KvFloat(WardSentryKey, "AbilityCastRange", 500f),
            ItemId.Strashilka => KvFloat(StrashilkaKey, "AbilityCastRange", 400f),
            _ => 0f,
        };

        public static float AreaHint(ItemId id) => id switch
        {
            ItemId.WardSentry => WardSentryTrueSightRange,
            ItemId.Strashilka => StrashilkaRadius,
            _ => 0f,
        };

        public static int CombatLevelOf(ItemId id) => id switch
        {
            ItemId.PigBrick => (int)KvFloat(PigBrickKey, "CombatLevel", 1f),
            ItemId.PigBrickPoint => (int)KvFloat(PigBrickPointKey, "CombatLevel", 1f),
            ItemId.GuardCharm => (int)KvFloat(GuardCharmKey, "CombatLevel", 1f),
            ItemId.FatePig => (int)KvFloat(FatePigKey, "CombatLevel", 3f),
            _ => 0,
        };

        public static int RelicCost => (int)KvFloat(RelicTokenKey, "ItemCost", 10000f);
        public static float IkkiRelicDuration => AbilityVal(IkkiRelicKey, "duration", 45f);
        public static float IkkiRelicBonusAgility => AbilityVal(IkkiRelicKey, "bonus_agility", 60f);
        public static float ZenitsuRelicMarkChargeGain => AbilityVal(ZenitsuRelicKey, "mark_charge_gain", 1.5f);
        public static float ZelretchCooldown => AbilityVal(ZelretchSwordKey, "custom_cooldown", 360f);
        public static float ZelretchEmptyCooldown => AbilityVal(ZelretchSwordKey, "empty_refresh_cooldown", 5f);
        public static byte AntiStunCharges => (byte)Math.Clamp((int)KvFloat(HolyGrailAntiStunKey, "ItemInitialCharges", 3f), 1, 99);
        public static float AntiStunCooldown => AbilityVal(HolyGrailAntiStunKey, "custom_cooldown", 15f);
        public static float AntiStunDuration => AbilityVal(HolyGrailAntiStunKey, "duration", 7f);

        // Pig Brick / Point / Fate Pig
        public static byte PigBrickCharges => (byte)Math.Clamp((int)KvFloat(PigBrickKey, "ItemInitialCharges", 6f), 1, 99);
        public static float PigBrickCooldown => AbilityVal(PigBrickKey, "custom_cooldown", 15f);
        public static float PigBrickDamage => AbilityVal(PigBrickKey, "damage", 80f);
        public static float PigBrickStunDuration => AbilityVal(PigBrickKey, "stun_duration", 1f);
        public static float PigBrickSpeed => AbilityVal(PigBrickKey, "projectile_speed", 900f);
        public static float PigBrickRadius => AbilityVal(PigBrickKey, "projectile_radius", 72f);
        public static float PigBrickLifetime => AbilityVal(PigBrickKey, "projectile_lifetime", 1.5f);
        public static float PigBrickPointDistance => AbilityVal(PigBrickPointKey, "projectile_distance", 900f);
        public static float PigBrickKnockbackDistance => AbilityVal(PigBrickKey, "knockback_distance", 30f);
        public static float PigBrickKnockbackDuration => AbilityVal(PigBrickKey, "knockback_duration", 0.1f);

        public static float FatePigCooldown => AbilityVal(FatePigKey, "custom_cooldown", 15f);
        public static float FatePigSpeed => AbilityVal(FatePigKey, "projectile_speed", 600f);
        public static float FatePigChargeTime => AbilityVal(FatePigKey, "charge_time", 3f);
        public static float FatePigMaxDamage => AbilityVal(FatePigKey, "max_damage", 1500f);
        public static float FatePigMaxRadius => AbilityVal(FatePigKey, "max_radius", 1500f);
        public static float FatePigMaxStun => AbilityVal(FatePigKey, "max_stun_duration", 3f);

        // Guard Charm
        public static float GuardCharmCooldown => AbilityVal(GuardCharmKey, "custom_cooldown", 20f);
        public static int GuardCharmLevel => (int)AbilityVal(GuardCharmKey, "defense_level", 1f);
        public static float GuardCharmDuration => AbilityVal(GuardCharmKey, "duration", 3f);

        // Vanish Step
        public static float VanishStepCooldown => AbilityVal(VanishStepKey, "custom_cooldown", 30f);
        public static float VanishStepHideDelay => AbilityVal(VanishStepKey, "hide_delay", 0.5f);
        public static float VanishStepHideDuration => AbilityVal(VanishStepKey, "hide_duration", 2f);
        public static float VanishStepBlinkRange => AbilityVal(VanishStepKey, "blink_range", 500f);

        // Reaction Charms
        public static float ReactionCharmCooldown => AbilityVal(TohsakaTokiomiKey, "custom_cooldown", 20f);
        public static float ReactionCharmDuration => AbilityVal(TohsakaTokiomiKey, "duration", 1f);
        public static float ReactionCharmThreshold => AbilityVal(TohsakaTokiomiKey, "damage_threshold", 75f);
        public static float TohsakaRadius => AbilityVal(TohsakaTokiomiKey, "radius", 350f);
        public static float TohsakaStunDuration => AbilityVal(TohsakaTokiomiKey, "stun_duration", 1f);
        public static float BatBehindDistance => AbilityVal(BatKey, "behind_distance", 100f);
        public static float KawarimiMinRadius => AbilityVal(KawarimiKey, "blink_min_radius", 250f);
        public static float KawarimiMaxRadius => AbilityVal(KawarimiKey, "blink_radius", 550f);

        // Wards
        public static float WardObserverLifetime => AbilityVal(WardObserverKey, "lifetime", 360f);
        public static float WardSentryLifetime => AbilityVal(WardSentryKey, "lifetime", 420f);
        public static float WardSentryTrueSightRange => AbilityVal(WardSentryKey, "true_sight_range", 1050f);

        // Dante Clock
        public static float DanteClockCooldown => AbilityVal(DanteClockKey, "custom_cooldown", 30f);
        public static float DanteClockDuration => AbilityVal(DanteClockKey, "duration", 5f);

        // Strashilka
        public static float StrashilkaRadius => AbilityVal(StrashilkaKey, "radius", 300f);
        public static float StrashilkaStunDuration => AbilityVal(StrashilkaKey, "stun_duration", 4.5f);
        public static float StrashilkaHitDamage => AbilityVal(StrashilkaKey, "hunter_hit_damage", 35f);
        public static float StrashilkaHitStun => AbilityVal(StrashilkaKey, "hunter_hit_stun_duration", 1f);
        public static float StrashilkaThrowDamage => AbilityVal(StrashilkaKey, "hunter_throw_damage", 75f);
        public static float StrashilkaThrowDistance => AbilityVal(StrashilkaKey, "hunter_throw_distance", 500f);

        public static byte InitialCharges(ItemId id) => id switch
        {
            ItemId.HolyGrailAntiStun => AntiStunCharges,
            ItemId.PigBrick => PigBrickCharges,
            ItemId.PigBrickPoint => PigBrickCharges,
            ItemId.WardObserver => 1,
            ItemId.WardSentry => 1,
            ItemId.FatePig => 1,
            ItemId.Strashilka => 1,
            _ => 0,
        };

        public static float BaseCooldown(ItemId id) => id switch
        {
            ItemId.ZelretchSword => ZelretchCooldown,
            ItemId.HolyGrailAntiStun => AntiStunCooldown,
            ItemId.PigBrick => PigBrickCooldown,
            ItemId.PigBrickPoint => PigBrickCooldown,
            ItemId.GuardCharm => GuardCharmCooldown,
            ItemId.VanishStep => VanishStepCooldown,
            ItemId.TohsakaTokiomi => ReactionCharmCooldown,
            ItemId.Bat => ReactionCharmCooldown,
            ItemId.Kawarimi => ReactionCharmCooldown,
            ItemId.FatePig => FatePigCooldown,
            ItemId.DanteClock => DanteClockCooldown,
            _ => 0f,
        };
    }
}
