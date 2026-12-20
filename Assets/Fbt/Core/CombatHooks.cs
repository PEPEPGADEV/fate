using System;

namespace Fbt.Core
{
    /// <summary>Identity of one cast: every dash, projectile or area hit spawned by the same cast shares it.</summary>
    public readonly struct CastRef : IEquatable<CastRef>
    {
        public readonly int UnitId;
        public readonly int AbilityIndex;
        public readonly int Tick;

        public CastRef(int unitId, int abilityIndex, int tick)
        {
            UnitId = unitId;
            AbilityIndex = abilityIndex;
            Tick = tick;
        }

        public static CastRef None => new CastRef(-1, -1, -1);
        public bool IsValid => UnitId >= 0;
        public bool Equals(CastRef other) => UnitId == other.UnitId && AbilityIndex == other.AbilityIndex && Tick == other.Tick;
        public override bool Equals(object obj) => obj is CastRef other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(UnitId, AbilityIndex, Tick);
    }

    public enum ClashOutcome : byte { Won, Tied, Lost }

    /// <summary>One side's view of a resolved clash (attack vs attack, or attack vs defense).</summary>
    public readonly struct ClashInfo
    {
        public readonly int OpponentId;
        public readonly int OpponentAbilityIndex;
        public readonly CastRef OpponentCast;
        public readonly ClashOutcome Outcome;
        /// <summary>True when one side was a defense (block / parry / pierce) rather than an attack.</summary>
        public readonly bool ViaDefense;
        /// <summary>LVL of that defense against this attacker; 0 without a defense. The defense itself may be gone by now.</summary>
        public readonly int DefenseLevel;

        public ClashInfo(int opponentId, int opponentAbilityIndex, CastRef opponentCast, ClashOutcome outcome, bool viaDefense, int defenseLevel = 0)
        {
            OpponentId = opponentId;
            OpponentAbilityIndex = opponentAbilityIndex;
            OpponentCast = opponentCast;
            Outcome = outcome;
            ViaDefense = viaDefense;
            DefenseLevel = defenseLevel;
        }
    }

    /// <summary>An enemy hit about to land on the owner, with the data needed to evade or counter it.</summary>
    internal readonly struct IncomingHit
    {
        /// <summary><see cref="Level"/> of a hit whose ability is unknown or has no LVL of its own. A real LVL 0 skill is 0.</summary>
        public const int UnknownLevel = -1;

        public readonly Unit Source;
        public readonly int AbilityIndex;
        public readonly int Level;
        /// <summary>Unit-targeted cast (not an area, dash or projectile).</summary>
        public readonly bool Targeted;
        public readonly CastRef Cast;
        public readonly DamageSourceKind SourceKind;

        public IncomingHit(Unit source, int abilityIndex, int level, bool targeted, CastRef cast, DamageSourceKind sourceKind)
        {
            Source = source;
            AbilityIndex = abilityIndex;
            Level = level;
            Targeted = targeted;
            Cast = cast;
            SourceKind = sourceKind;
        }
    }

    /// <summary>Which part of a split Tremor Burst is detonating (a whole burst is part 0 of 1).</summary>
    public readonly struct TremorBurstPart
    {
        public readonly int Index;
        public readonly int Count;

        public TremorBurstPart(int index, int count)
        {
            Count = Math.Max(1, count);
            Index = Math.Clamp(index, 0, Count - 1);
        }

        public static TremorBurstPart Whole => new TremorBurstPart(0, 1);
        public int PartsLeft => Math.Max(1, Count - Index);
        public bool IsFinal => Index >= Count - 1;
        /// <summary>Share of a full burst's flavor payload (e.g. Scorch damage) this part carries.</summary>
        public float Share => 1f / Math.Max(1, Count);
    }
}
