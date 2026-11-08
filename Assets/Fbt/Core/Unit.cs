using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class Unit
    {
        internal readonly List<Modifier> modifiers = new List<Modifier>();
        internal readonly List<Ability> abilities = new List<Ability>();
        float timeScale = 1f;

        internal Unit(int id, int team, Vector2 position, float maxHealth, float moveSpeed, string loadout)
        {
            Id = id;
            Team = team;
            Loadout = loadout;
            Position = position;
            MaxHealth = maxHealth;
            Health = maxHealth;
            MoveSpeed = moveSpeed;
        }

        public int Id { get; }
        public int Team { get; }
        /// <summary>Key in <see cref="Loadouts"/>, or null.</summary>
        public string Loadout { get; }
        public Vector2 Position { get; internal set; }
        public float MaxHealth { get; }
        public float Health { get; internal set; }
        public bool IsAlive => Health > 0f;
        /// <summary>Distance per simulated second.</summary>
        public float MoveSpeed { get; set; }

        /// <summary>Speed of this unit's clock; scales movement, casts, cooldowns and modifier lifetimes.</summary>
        // shortcut: one clock per unit; add the source's per-channel scales (cast, dash, cooldown) when a hero needs them.
        public float TimeScale
        {
            get => timeScale;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Time scale must be finite.");
                timeScale = Math.Max(value, 0.0001f);
            }
        }

        public Vector2? MoveTarget { get; internal set; }
        public Ability Casting { get; internal set; }
        public CastTarget CastTarget { get; internal set; }
        /// <summary>Simulated seconds left on the current cast, on this unit's clock.</summary>
        public float CastRemaining { get; internal set; }
        public DashState Dash { get; internal set; }

        public IReadOnlyList<Modifier> Modifiers => modifiers;
        public IReadOnlyList<Ability> Abilities => abilities;

        public bool IsStunned
        {
            get
            {
                foreach (var m in modifiers)
                    if (m.Stuns) return true;
                return false;
            }
        }

        public T AddAbility<T>(T ability) where T : Ability
        {
            abilities.Add(ability);
            return ability;
        }

        public bool HasAbility(Ability ability) => abilities.Contains(ability);
    }
}
