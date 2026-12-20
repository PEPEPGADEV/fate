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

    /// <summary>
    /// Notified on both sides of every resolved clash; <paramref name="ownAbility"/> is the owner's clashing ability or
    /// defense source (null when unknown: item defenses, a parried projectile now owned by its parrier).
    /// Runs on the authority and the client mirror alike (keep it deterministic). Attack-vs-attack outcomes arrive after
    /// the whole clash pass (<c>Simulation.ResolveAttackClashes</c>); attack-vs-defense outcomes arrive at once, right
    /// after the defense resolved (like <see cref="Ability.OnDefenseParried"/>).
    /// </summary>
    internal interface IClashOutcomeListener
    {
        void OnClashOutcome(Simulation sim, Unit owner, Ability ownAbility, in ClashInfo info);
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

    /// <summary>
    /// Evasion / counter-strike hook, asked (authority only, inside <see cref="Simulation.ApplyDamage"/>) before an enemy
    /// skill hit damages the owner. Return true to negate the hit (0 damage, no on-damage callbacks); otherwise
    /// <paramref name="amount"/> may be scaled (graze) before damage multipliers. Only for
    /// <see cref="DamageSourceKind.Ability"/>, and for items if <see cref="InterceptsItems"/>: never for damage over time,
    /// basic attacks, procs or Master skills, and never for Master owners.
    /// </summary>
    internal interface IIncomingHitInterceptor
    {
        /// <summary>Asked about item hits too: no ability and no cast behind them, the LVL is known for a thrown item only.</summary>
        bool InterceptsItems => false;
        bool InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount);
    }

    /// <summary>
    /// Evasion of skill control: asked (authority only) before an enemy skill stuns or knocks back the owner, so a
    /// skill that pushes or holds without a damaging hit can still be read. Return true to negate that control.
    /// After a damaging hit it is asked again with the same <see cref="IncomingHit.Cast"/>: remember the verdict.
    /// Only control whose ability is known (the caller's source, the ability whose hook is running, or a skill
    /// executed this tick); never for damage over time, items, Master skills or Master owners.
    /// </summary>
    internal interface IIncomingControlInterceptor
    {
        bool InterceptControl(Simulation sim, Unit owner, in IncomingHit hit);
    }

    /// <summary>
    /// A dash that slips past an opposing attack instead of clashing with it: asked (authority only) by every ability of the
    /// dashing unit when their contact is about to be judged. True = neither side is cancelled and the pair never clashes again.
    /// The opposing attack may still reach the dasher, so the same ability answers its hit (<see cref="IIncomingHitInterceptor"/>).
    /// Both LVLs are the ones the clash would compare.
    /// </summary>
    internal interface IClashEvader
    {
        bool EvadesClash(Simulation sim, Unit owner, int ownLevel, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentLevel);
    }

    /// <summary>
    /// Attack that is never cancelled by a lost or tied clash: the dash goes on, and a lost clash scales its
    /// remaining damage by <see cref="DashState.ClashDamageScale"/> (the ability applies it to its own hits).
    /// Also against defenses: a block or parry neither stops nor reflects it, but that defender is not hit.
    /// Each opposing attack is resolved once per dash. The opponent resolves as usual.
    /// </summary>
    internal interface IUnbreakableAttack
    {
        bool IsUnbreakable(Unit caster, DashState dash);
        /// <summary>Damage scale applied to the dash after a lost clash (e.g. 0.5).</summary>
        float LostClashDamageScale(Unit caster, DashState dash);
    }

    /// <summary>
    /// Dash that passes through some units untouched (no defense check, no hit, the dash goes on), e.g. a hunting
    /// dash that stops only on its prey. Asked every tick for every unit in reach, on the authority and the client
    /// mirror alike (keep it deterministic). Clashes with other attacks are not filtered.
    /// </summary>
    internal interface IDashTargetFilter
    {
        bool DashCanHit(Simulation sim, Unit caster, DashState dash, Unit target);
    }

    /// <summary>A dash with <see cref="DashParams.StopOnHit"/> that stops only at some of the units it hits and runs through the rest.</summary>
    internal interface IDashStopFilter
    {
        bool DashStopsAt(Unit caster, DashState dash, Unit target);
    }

    /// <summary>
    /// A cast that stuns and silences do not prevent, e.g. the next strike of a series already running. Holds that also
    /// block actions and undispellable stuns (enemy combos) still do: ask <see cref="Simulation.CanCastThroughControl"/>.
    /// </summary>
    public interface ICastsThroughControl
    {
        bool CastsThroughControl(Unit caster);
    }

    /// <summary>
    /// The owner's damage killed <paramref name="victim"/> (enemy heroes only; the owner is the attacking hero, also for
    /// its summons). Called once, after the kill: the victim is dead and <see cref="SimEventKind.HeroKilled"/> is emitted.
    /// <paramref name="abilityIndex"/> is the victim's last damage code (<see cref="Unit.LastDamageAbilityCode"/>, negative for items).
    /// </summary>
    internal interface IKillListener
    {
        void OnOwnerKilledUnit(Simulation sim, Unit owner, Unit victim, int abilityIndex);
    }

    /// <summary>
    /// The owner's basic attack instead of the shared one hit of <see cref="Unit.Agility"/>: several hits per swing, their share of damage,
    /// its pace and what a hit adds. Read on the authority and the client mirror alike (keep it deterministic).
    /// Wards are still struck by the shared rule.
    /// </summary>
    internal interface IBasicAttackOverride
    {
        int BasicHitCount { get; }
        /// <summary>Seconds from the start of the swing to hit <paramref name="hit"/> (0-based, ascending) at pace 1.</summary>
        float BasicHitAt(int hit);
        /// <summary>Share of the attacker's Agility this hit deals.</summary>
        float BasicHitDamage(int hit);
        /// <summary>1 = the shared pace; shortens the swing and the pause after it.</summary>
        float BasicAttackRate(Unit owner);
        /// <summary>A hit in reach. <paramref name="blocked"/>: no damage came through (intercepted, untouchable), guessed by the mirror; the target may be dead.</summary>
        void OnBasicHit(Simulation sim, Unit owner, Unit target, int hit, bool blocked);
        /// <summary>From how far the next attack on <paramref name="target"/> (never a ward) may start.</summary>
        float BasicReach(Unit owner, Unit target) => Simulation.WardAttackRange;
        /// <summary>True = the owner attacked in its own way (a dash) instead of the swing; the shared pause follows.</summary>
        bool TryBeginBasic(Simulation sim, Unit owner, Unit target) => false;
    }

    /// <summary>An ability whose own state (not a modifier) makes its owner walk faster; same on both sides.</summary>
    internal interface IMoveSpeedSource
    {
        float MoveSpeedBonus(Unit owner);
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
