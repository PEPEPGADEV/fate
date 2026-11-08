using System;

namespace Fbt.Core
{
    // Abilities a unit spawns with, by key. The key travels in snapshots so a client builds the same unit.
    public static class Loadouts
    {
        /// <summary>Prototype hero for the network test: Q = LinearDash.</summary>
        public const string Proto = "proto";

        // shortcut: hardcoded until hero data comes from JSON (roadmap step 6).
        internal static void Apply(Unit unit)
        {
            switch (unit.Loadout)
            {
                case null:
                    return;
                case Proto:
                    unit.AddAbility(new LinearDash { Cooldown = 2f });
                    return;
                default:
                    throw new ArgumentException($"Unknown loadout '{unit.Loadout}'.");
            }
        }
    }
}
