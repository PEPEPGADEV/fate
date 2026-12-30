using System.Collections.Generic;

namespace Fbt.Core
{
    /// <summary>
    /// The addon's npc KV (heroes and abilities), loaded once at startup by whoever has the files
    /// (GameNet from Resources, tests from disk). Server and client load the same build's copy.
    /// </summary>
    public static class HeroData
    {
        static readonly Dictionary<string, Dictionary<string, object>> abilities = new Dictionary<string, Dictionary<string, object>>();
        static readonly Dictionary<string, Dictionary<string, object>> heroes = new Dictionary<string, Dictionary<string, object>>();
        internal static int Version { get; private set; }

        /// <summary>Adds every entry of a "DOTAAbilities", "DOTAHeroes", or "DOTAUnits" file; later files replace same names.</summary>
        public static void Load(string kvText)
        {
            foreach (var root in Kv1.Parse(kvText))
            {
                if (!(root.Value is Dictionary<string, object> entries)) continue;
                var into = root.Key == "DOTAHeroes" || root.Key == "DOTAUnits" ? heroes
                    : root.Key == "DOTAAbilities" ? abilities : null;
                if (into == null) continue;
                foreach (var e in entries)
                    if (e.Value is Dictionary<string, object> d) into[e.Key] = d;
            }
            Version++;
        }

        public static bool HasAbility(string name) => abilities.ContainsKey(name);

        public static bool HasHero(string name) => heroes.ContainsKey(name);

        public static Dictionary<string, object> Ability(string name) =>
            abilities.TryGetValue(name, out var d) ? d : throw new KeyNotFoundException($"Ability '{name}' is not loaded (HeroData.Load).");

        public static Dictionary<string, object> Hero(string name) =>
            heroes.TryGetValue(name, out var d) ? d : throw new KeyNotFoundException($"Hero '{name}' is not loaded (HeroData.Load).");

        /// <summary>A number from the ability's AbilityValues block.</summary>
        public static float Value(string ability, string key) => Kv1.Float(Kv1.Block(Ability(ability), "AbilityValues"), key);

        /// <summary>A number from the ability's AbilityValues block, or <paramref name="def"/> when omitted.</summary>
        public static float Value(string ability, string key, float def) => Kv1.Float(Kv1.Block(Ability(ability), "AbilityValues"), key, def);
    }
}
