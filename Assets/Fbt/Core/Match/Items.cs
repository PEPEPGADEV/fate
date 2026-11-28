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

        public const ItemId MaxItemId = ItemId.HolyGrailAntiStun;

        public static string KeyOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => IkkiRelicKey,
            ItemId.ZenitsuRelic => ZenitsuRelicKey,
            ItemId.ZelretchSword => ZelretchSwordKey,
            ItemId.HolyGrailAntiStun => HolyGrailAntiStunKey,
            _ => null,
        };

        public static bool IsActive(ItemId id) =>
            id == ItemId.ZelretchSword || id == ItemId.HolyGrailAntiStun;

        public static bool IsRelic(ItemId id) =>
            id == ItemId.IkkiRelic || id == ItemId.ZenitsuRelic;

        public static bool IsSoulbound(ItemId id) => id != ItemId.None;

        public static ItemId RelicForHero(string loadout) => loadout switch
        {
            Loadouts.Ikki => ItemId.IkkiRelic,
            Loadouts.Zenitsu => ItemId.ZenitsuRelic,
            _ => ItemId.None,
        };

        public static int RelicCost =>
            HeroData.HasAbility(RelicTokenKey)
                ? (int)Kv1.Float(HeroData.Ability(RelicTokenKey), "ItemCost", 10000f)
                : 10000;

        public static float IkkiRelicDuration =>
            HeroData.HasAbility(IkkiRelicKey) ? HeroData.Value(IkkiRelicKey, "duration") : 45f;

        public static float IkkiRelicBonusAgility =>
            HeroData.HasAbility(IkkiRelicKey) ? HeroData.Value(IkkiRelicKey, "bonus_agility") : 60f;

        public static float ZenitsuRelicMarkChargeGain =>
            HeroData.HasAbility(ZenitsuRelicKey) ? HeroData.Value(ZenitsuRelicKey, "mark_charge_gain") : 1.5f;

        public static float ZelretchCooldown =>
            HeroData.HasAbility(ZelretchSwordKey) ? HeroData.Value(ZelretchSwordKey, "custom_cooldown") : 360f;

        public static float ZelretchEmptyCooldown =>
            HeroData.HasAbility(ZelretchSwordKey) ? HeroData.Value(ZelretchSwordKey, "empty_refresh_cooldown") : 5f;

        public static byte AntiStunCharges =>
            HeroData.HasAbility(HolyGrailAntiStunKey)
                ? (byte)Math.Clamp((int)Kv1.Float(HeroData.Ability(HolyGrailAntiStunKey), "ItemInitialCharges", 3f), 1, 99)
                : (byte)3;

        public static float AntiStunCooldown =>
            HeroData.HasAbility(HolyGrailAntiStunKey) ? HeroData.Value(HolyGrailAntiStunKey, "custom_cooldown") : 15f;

        public static float AntiStunDuration =>
            HeroData.HasAbility(HolyGrailAntiStunKey) ? HeroData.Value(HolyGrailAntiStunKey, "duration") : 7f;

        public static byte InitialCharges(ItemId id) => id switch
        {
            ItemId.HolyGrailAntiStun => AntiStunCharges,
            _ => 0,
        };

        public static float BaseCooldown(ItemId id) => id switch
        {
            ItemId.ZelretchSword => ZelretchCooldown,
            ItemId.HolyGrailAntiStun => AntiStunCooldown,
            _ => 0f,
        };
    }
}
