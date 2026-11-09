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

        static readonly int[] NoSlots = new int[0];
        static readonly int[] ProtoSlots = { 0 };
        // Q W E F: E's recast (3) is cast through E's slot, so it has none.
        static readonly int[] IkkiSlots = { 0, 1, 2, 4 };

        /// <summary>Ability index behind each key slot, in key order (the view binds keys and draws icons by it).</summary>
        public static System.Collections.Generic.IReadOnlyList<int> Slots(string loadout) => loadout switch
        {
            Proto => ProtoSlots,
            Ikki => IkkiSlots,
            _ => NoSlots,
        };

        internal static void Apply(Unit unit)
        {
            switch (unit.Loadout)
            {
                case null:
                    return;
                case Proto:
                    unit.AddAbility(new LinearDash { Cooldown = 2f });
                    return;
                case Ikki:
                    // shortcut: base attributes only; hero levels and stat gains come with rounds.
                    unit.BaseAgility = Kv1.Float(HeroData.Hero(IkkiHero), "AttributeBaseAgility");
                    unit.AddAbility(IkkiQ.FromData());
                    unit.AddAbility(IkkiW.FromData());
                    // Slot 2 is E; its recast lives in slot 3 and is cast through E's slot (IkkiE.ActiveForm).
                    var e = unit.AddAbility(IkkiE.FromData());
                    e.Recast = unit.AddAbility(IkkiEE.FromData());
                    e.Recast.Marker = e;
                    e.Recast.CastFrom = e;
                    // Slot 4 is F (Combat Boost); D (slot 4 in the addon's order) is not ported yet.
                    unit.AddAbility(IkkiF.FromData());
                    return;
                default:
                    throw new ArgumentException($"Unknown loadout '{unit.Loadout}'.");
            }
        }
    }
}
