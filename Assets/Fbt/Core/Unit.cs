using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class Unit
    {
        internal readonly List<Modifier> modifiers = new List<Modifier>();
        internal readonly List<Ability> abilities = new List<Ability>();
        internal readonly List<Vector2> moveWaypoints = new List<Vector2>();
        Vector2? moveTarget;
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
            for (int i = 0; i < history.Length; i++) history[i] = position;
        }

        /// <summary>
        /// Netcode (lag compensation): how many server ticks in the past this unit's player saw the others when
        /// its last input left, 0..<see cref="Simulation.MaxRewindTicks"/>. Its hits test targets there.
        /// </summary>
        public float ViewLag { get; internal set; }
        // Position at the end of each recent tick, indexed by tick modulo the length (Simulation.SeenPosition).
        internal readonly Vector2[] history = new Vector2[Simulation.HistoryLength];

        public int Id { get; }
        public int Team { get; }
        /// <summary>Key in <see cref="Loadouts"/>, or null.</summary>
        public string Loadout { get; }
        public Vector2 Position { get; internal set; }
        public float MaxHealth { get; }
        public float Health { get; internal set; }
        public bool IsAlive => Health > 0f;
        public bool IsDirectOnly
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsDirectOnlyActive(this)) return true;
                return false;
            }
        }
        public bool IsComboProtected
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsComboProtectedActive(this)) return true;
                return false;
            }
        }
        // Created by ChatGPT/Codex: base hero magic resistance as a fraction from KV.
        public float MagicResistance { get; internal set; }
        public float BaseStrength { get; set; }
        public float BaseIntelligence { get; set; }
        /// <summary>Base distance per simulated second.</summary>
        public float MoveSpeed { get; set; }
        /// <summary>Speed the unit walks at: the highest modifier absolute speed, else <see cref="MoveSpeed"/>.</summary>
        public float CurrentMoveSpeed
        {
            get
            {
                float absolute = -1f, percent = 0f;
                foreach (var m in modifiers) { absolute = Math.Max(absolute, m.MoveSpeedAbsolute); percent += m.MoveSpeedPercent; }
                return absolute >= 0f ? absolute : MoveSpeed * Math.Max(0f, 1f + percent / 100f);
            }
        }
        // Created by ChatGPT/Codex: percent turn slows never change cast or dash speeds.
        public float CurrentTurnRate
        {
            get
            {
                float percent = 0f;
                foreach (var m in modifiers) percent += m.TurnRatePercent;
                return TurnRate * Math.Max(0f, 1f + percent / 100f);
            }
        }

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

        /// <summary>Unit vector the unit faces; turns toward <see cref="FacingGoal"/> at <see cref="TurnRate"/>.</summary>
        public Vector2 Facing { get; internal set; } = Vector2.UnitX;
        public Vector2 FacingGoal { get; internal set; } = Vector2.UnitX;
        /// <summary>Dota MovementTurnRate: radians per 0.03 s.</summary>
        public float TurnRate { get; set; } = 0.6f;
        /// <summary>Dota base agility (hero attribute).</summary>
        public float BaseAgility { get; set; }
        /// <summary>Agility with modifier bonuses; scales hero damage.</summary>
        public float Agility
        {
            get
            {
                float agility = BaseAgility;
                foreach (var m in modifiers) agility += m.AgilityBonus;
                return agility;
            }
        }
        /// <summary>Simulated seconds of post-cast control lock left: no orders (Lua CustomControlLock).</summary>
        public float LockRemaining { get; internal set; }
        public KnockbackState Knockback { get; internal set; }
        /// <summary>Last cast start and completion, for the view (animation, effects): ability index and tick.</summary>
        public int LastCastAbility { get; internal set; } = -1;
        public long LastCastTick { get; internal set; } = -1;
        public int LastExecuteAbility { get; internal set; } = -1;
        public long LastExecuteTick { get; internal set; } = -1;
        /// <summary>Last dash end: its ability, why, and the tick (view events, like the cast ticks).</summary>
        public int LastDashAbility { get; internal set; } = -1;
        public DashEnd LastDashEnd { get; internal set; }
        public long LastDashEndTick { get; internal set; } = -1;
        /// <summary>Tick a defense last deflected this unit's dash (parry effect).</summary>
        public long LastParriedTick { get; internal set; } = -1;
        /// <summary>Tick of the last Combat Boost blink; the unit left <see cref="LastBlinkFrom"/>.</summary>
        public long LastBlinkTick { get; internal set; } = -1;
        public Vector2 LastBlinkFrom { get; internal set; }

        public Vector2? MoveTarget
        {
            get => moveTarget;
            internal set
            {
                moveTarget = value;
                if (!value.HasValue) moveWaypoints.Clear();
            }
        }
        public IReadOnlyList<Vector2> MoveWaypoints => moveWaypoints;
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

        public float MaxStunRemaining
        {
            get
            {
                float max = 0f;
                foreach (var m in modifiers)
                    if (m.Stuns && m.Remaining > max) max = m.Remaining;
                return max;
            }
        }

        public bool IsInvisible
        {
            get
            {
                foreach (var m in modifiers)
                    if (m is InvisibleModifier) return true;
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
