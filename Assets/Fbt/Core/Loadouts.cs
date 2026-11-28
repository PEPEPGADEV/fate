using System;

namespace Fbt.Core
{
    // Abilities a unit spawns with, by key. The key travels in snapshots so a client builds the same unit.
    public static class Loadouts
    {
        /// <summary>Prototype hero for the network test: Q = LinearDash.</summary>
        public const string Proto = "proto";
        /// <summary>Ikki; needs <see cref="HeroData"/> loaded with ikki.kv and ikki_abilities.kv.</summary>
        public const string Ikki = "ikki";
        /// <summary>Ikki's entry in ikki.kv.</summary>
        public const string IkkiHero = "npc_dota_hero_juggernaut_template";

        // Created by ChatGPT/Codex.
        public const string Zenitsu = "zenitsu";
        public const string ZenitsuHero = "npc_dota_hero_zuus_template";

        // Created by ChatGPT/Codex: Masters & companion summons.
        public const string Kiritsugu = "kiritsugu";
        public const string Rin = "rin";
        public const string Ilyasviel = "ilyasviel";
        public const string Len = "len";
        public const string HeraclesSummon = "heracles_summon";
        public const string HeroDecoy = "hero_decoy";
        public const string WardObserver = "ward_observer";
        public const string WardSentry = "ward_sentry";
        public const string StrashilkaMine = "strashilka_mine";
        public const string StrashilkaHunter = "strashilka_hunter";

        public static readonly System.Collections.Generic.IReadOnlyList<string> PlayableHeroes = new[] { Ikki, Zenitsu };
        public static readonly System.Collections.Generic.IReadOnlyList<string> PlayableMasters = new[] { Kiritsugu, Rin, Ilyasviel, Len };

        public static bool IsMaster(string loadout) =>
            loadout == Kiritsugu || loadout == Rin || loadout == Ilyasviel || loadout == Len;

        public static bool IsKnownLoadout(string loadout) =>
            HeroKey(loadout) != null || IsMaster(loadout)
            || loadout == Proto || loadout == HeraclesSummon || loadout == HeroDecoy
            || loadout == WardObserver || loadout == WardSentry
            || loadout == StrashilkaMine || loadout == StrashilkaHunter;

        // Created by ChatGPT/Codex: the playable hero keys are also used to validate lobby picks.
        public static string HeroKey(string loadout) => loadout switch
        {
            Ikki => IkkiHero,
            Zenitsu => ZenitsuHero,
            _ => null,
        };

        static readonly int[] NoSlots = new int[0];
        static readonly int[] ProtoSlots = { 0 };
        // Created by ChatGPT/Codex: Q W E R D F T G; hidden recasts keep their existing indexes.
        static readonly int[] IkkiSlots = { 0, 1, 2, 5, 9, 4, 10, 12 };
        // Created by ChatGPT/Codex: new skills are appended to preserve existing input indexes.
        static readonly int[] ZenitsuSlots = { 0, 2, 3, 7, 1, 4, 8, 9 };
        // Created by ChatGPT/Codex: Q W E [skip R] D F + passive Provision & ManaRestore.
        static readonly int[] MasterSlots = { 0, 1, 2, -1, 3, 4, 5, 6 };

        /// <summary>Ability index behind each key slot, or -1 for an empty slot.</summary>
        public static System.Collections.Generic.IReadOnlyList<int> Slots(string loadout) => loadout switch
        {
            Proto => ProtoSlots,
            Ikki => IkkiSlots,
            Zenitsu => ZenitsuSlots,
            Kiritsugu or Rin or Ilyasviel or Len => MasterSlots,
            _ => NoSlots,
        };

        internal static void Apply(Unit unit)
        {
            // Created by ChatGPT/Codex: hero stats are reconstructed from the same KV on both peers.
            string key = HeroKey(unit.Loadout);
            if (key != null)
            {
                var hero = HeroData.Hero(key);
                unit.BaseStrength = Kv1.Float(hero, "AttributeBaseStrength", 0f);
                unit.BaseAgility = Kv1.Float(hero, "AttributeBaseAgility");
                unit.BaseIntelligence = Kv1.Float(hero, "AttributeBaseIntelligence", 0f);
                unit.MagicResistance = Kv1.Float(hero, "MagicalResistance", 0f) / 100f;
            }

            switch (unit.Loadout)
            {
                case null:
                    return;
                case Proto:
                    unit.AddAbility(new LinearDash { Cooldown = 2f });
                    return;
                case Ikki:
                    unit.AddAbility(IkkiQ.FromData());
                    unit.AddAbility(IkkiW.FromData());
                    // Slot 2 is E; its recast lives in slot 3 and is cast through E's slot (IkkiE.ActiveForm).
                    var e = unit.AddAbility(IkkiE.FromData());
                    e.Recast = unit.AddAbility(IkkiEE.FromData());
                    e.Recast.Marker = e;
                    e.Recast.CastFrom = e;
                    // Slot 4 is F (Combat Boost).
                    unit.AddAbility(IkkiF.FromData());
                    // Created by ChatGPT/Codex: book dashes cast through the original Q/W/E slots.
                    var book = unit.AddAbility(new IkkiR());
                    book.Dashes = new[]
                    {
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.Q)),
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.W)),
                        unit.AddAbility(IkkiBookDash.FromData(IkkiBookDash.E)),
                    };
                    for (int i = 0; i < book.Dashes.Length; i++) book.Dashes[i].CastFrom = unit.Abilities[i];
                    // Created by ChatGPT/Codex: append D to preserve existing input indexes.
                    unit.AddAbility(IkkiD.FromData());
                    // Created by ChatGPT/Codex: T is available in both regular and book panels.
                    unit.AddAbility(IkkiT.FromData());
                    // Created by ChatGPT/Codex: append F-F without changing existing input indexes.
                    var boost = (IkkiF)unit.Abilities[4];
                    boost.Dash = unit.AddAbility(IkkiFF.FromData());
                    boost.Dash.CastFrom = boost;
                    // Append G combo at index 12 without shifting existing input indexes.
                    unit.AddAbility(IkkiCombo.FromData());
                    return;
                // Created by ChatGPT/Codex.
                case Zenitsu:
                    unit.AddAbility(ZenitsuQ.FromData());
                    unit.AddAbility(ZenitsuD.FromData());
                    unit.AddAbility(ZenitsuW.FromData());
                    // Created by ChatGPT/Codex.
                    unit.AddAbility(ZenitsuE.FromData());
                    // Created by ChatGPT/Codex: route helpers swap Q/W only during F's charge.
                    var godspeed = unit.AddAbility(ZenitsuF.FromData());
                    godspeed.RouteQ = unit.AddAbility(new ZenitsuRouteOrder(godspeed, false));
                    godspeed.RouteW = unit.AddAbility(new ZenitsuRouteOrder(godspeed, true));
                    godspeed.RouteQ.CastFrom = unit.Abilities[0];
                    godspeed.RouteW.CastFrom = unit.Abilities[2];
                    // Created by ChatGPT/Codex: append R after F's hidden route actions.
                    unit.AddAbility(ZenitsuR.FromData());
                    // Created by ChatGPT/Codex: T follows R without shifting existing orders.
                    unit.AddAbility(ZenitsuT.FromData());
                    // Created by ChatGPT/Codex: G and its hidden Q retain all previous ability indexes.
                    var combo = unit.AddAbility(ZenitsuCombo.FromData());
                    combo.DashAbility = unit.AddAbility(new ZenitsuComboDash(combo));
                    combo.DashAbility.CastFrom = unit.Abilities[0];
                    return;
                case Kiritsugu:
                case Rin:
                case Ilyasviel:
                case Len:
                    var q = unit.AddAbility(SealDelayedTeleport.FromData());
                    unit.AddAbility(SealShortTeleport.FromData());
                    unit.AddAbility(SealRecoveryBurst.FromData());
                    unit.AddAbility(SealProtection.FromData());
                    Ability masterF = unit.Loadout switch
                    {
                        Kiritsugu => KiritsuguShot.FromData(),
                        Rin => RinBarrage.FromData(),
                        Ilyasviel => IlyasvielBlessing.FromData(),
                        _ => LenDream.FromData(),
                    };
                    unit.AddAbility(masterF);
                    unit.AddAbility(new MasterProvisionPassive(unit.Loadout));
                    unit.AddAbility(ManaRestoreAbility.FromData(unit.Loadout));
                    unit.AddAbility(new MasterCoreAbility());
                    if (unit.Loadout == Ilyasviel)
                    {
                        q.UpgradedQ = unit.AddAbility(HeraclesCharge.FromData());
                        q.UpgradedQ.CastFrom = q;
                    }
                    else if (unit.Loadout == Len)
                    {
                        unit.AddAbility(new LenCatDash());
                        var dream = (LenDream)masterF;
                        dream.Swap = unit.AddAbility(LenSwap.FromData());
                        dream.Swap.CastFrom = dream;
                    }
                    unit.MasterMaxMana = MasterCore.DefaultMaxMana(unit.Loadout);
                    return;
                case HeraclesSummon:
                    unit.AddAbility(new HeraclesDashAbility());
                    return;
                case HeroDecoy:
                case WardObserver:
                case WardSentry:
                    return;
                case StrashilkaMine:
                    unit.AddAbility(new StrashilkaMineAbility());
                    return;
                case StrashilkaHunter:
                    unit.AddAbility(new StrashilkaHunterAbility());
                    return;
                default:
                    throw new ArgumentException($"Unknown loadout '{unit.Loadout}'.");
            }
        }
    }
}
