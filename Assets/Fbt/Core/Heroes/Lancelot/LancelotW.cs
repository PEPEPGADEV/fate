using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot W, Intercept: a short frontal stance. A skill that meets it is stopped and leaves a copy of its owner's
    /// weapon in Lancelot's hand; an empty press leaves him open.
    /// </summary>
    public sealed class LancelotW : Ability
    {
        public const string Name = "lancelot_intercept";

        public int CombatLevel { get; private set; }
        public float StanceDuration { get; private set; }
        public float StanceAngle { get; private set; }
        /// <summary>The rest of a multi-hit attack is still stopped for this long after the catch.</summary>
        public float StanceGrace { get; private set; }
        public float SuccessCooldown { get; private set; }
        public float WhiffDuration { get; private set; }
        public float StaggerRadius { get; private set; }
        public float StaggerDuration { get; private set; }

        public float StanceRemaining { get; private set; }
        public float WhiffRemaining { get; private set; }
        // Since the last catch: «Долг вора» never readies W sooner.
        float catchLock;

        public float StanceDurationFor(Unit caster) => StanceDuration + LancelotTalents.Bonus(caster, LancelotTalents.ColdEye, LancelotTalents.ColdEyeStance);
        public float StaggerDurationFor(Unit caster) => StaggerDuration + LancelotTalents.Bonus(caster, LancelotTalents.ColdEye, LancelotTalents.ColdEyeStagger);

        /// <summary>The debt is paid: W is ready again, or as soon as the lock after the catch ends.</summary>
        internal void Settle() => CooldownRemaining = MathF.Min(CooldownRemaining, catchLock);

        public bool IsStanceActive => StanceRemaining > 1e-4f;
        public bool IsExposed => WhiffRemaining > 1e-4f;

        public static LancelotW Of(Unit unit) => unit?.FindAbility<LancelotW>();

        public static LancelotW FromData() => new LancelotW
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            CombatLevel = LancelotCommon.Level(Name),
            StanceDuration = LancelotCommon.Value(Name, "stance_duration"),
            StanceAngle = LancelotCommon.Value(Name, "stance_angle"),
            StanceGrace = LancelotCommon.Value(Name, "stance_grace"),
            SuccessCooldown = LancelotCommon.Value(Name, "success_cooldown"),
            WhiffDuration = LancelotCommon.Value(Name, "whiff_duration"),
            StaggerRadius = LancelotCommon.Value(Name, "stagger_radius"),
            StaggerDuration = LancelotCommon.Value(Name, "stagger_duration"),
        };

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, CombatLevel);
        public override bool IsDefensiveAbility(Unit caster) => true;
        public override bool AimOnHudClick => true;
        internal override bool BlocksActions(Unit caster) => IsStanceActive || IsExposed;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotCommon.FaceAim(caster, target.Point);
            caster.MoveTarget = null;
            StanceRemaining = StanceDurationFor(caster);
            WhiffRemaining = 0f;
            sim.ApplyDefense(caster, caster, EffectiveCombatLevel(caster), StanceRemaining, StanceAngle, ParryKind.None, source: this);
            EmitCue(sim, caster, LancelotCues.Start);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            catchLock = MathF.Max(0f, catchLock - dt);
            if (!IsStanceActive && !IsExposed) return;
            if (caster.IsStunned)
            {
                End(caster);
                return;
            }
            caster.MoveTarget = null;
            if (IsStanceActive)
            {
                StanceRemaining = MathF.Max(0f, StanceRemaining - dt);
                if (IsStanceActive) return;
                StanceRemaining = 0f;
                WhiffRemaining = WhiffDuration;
                EmitCue(sim, caster, LancelotCues.Whiff);
                return;
            }
            WhiffRemaining = MathF.Max(0f, WhiffRemaining - dt);
            if (!IsExposed) WhiffRemaining = 0f;
        }

        protected internal override void OnDefenseBlockedAttack(
            Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner,
            Ability attackerAbility, int attackerAbilityIndex, bool parried,
            bool isProjectile, bool isDash, int attackLevel)
        {
            if (!sim.IsAuthority || !IsStanceActive || !caster.IsAlive || attacker == null) return;
            // A projectile somebody sent back is still the sender's attack, never Lancelot's own weapon.
            var owner = HeroOf(sim, attackerAbilityOwner);
            if (owner == null || owner.Team == caster.Team) owner = HeroOf(sim, attacker);
            if (owner == null || owner == caster) return;

            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, attacker.Position, caster.Facing, out _), instant: true);
            if (!GivesWeapon(attackerAbility, attackerAbilityOwner, isProjectile))
            {
                EmitCue(sim, caster, LancelotCues.Stopped);
                return;
            }

            StanceRemaining = 0f;
            WhiffRemaining = 0f;
            TrimDefense(caster, this, StanceGrace);
            CooldownRemaining = MathF.Min(CooldownRemaining, SuccessCooldown * caster.CooldownMultiplier);
            catchLock = LancelotTalents.DebtCatchLock;
            LancelotD.Of(caster)?.TakeTrophy(caster, owner);
            EmitCue(sim, caster, LancelotCues.Caught);
            if (!isProjectile) Stagger(sim, caster, attacker);
        }

        /// <summary>Only skills give a weapon. Items, basic attacks and G combos are stopped at most.</summary>
        static bool GivesWeapon(Ability ability, Unit owner, bool isProjectile) =>
            ability != null && !ability.IsComboFor(owner) && !(isProjectile && ability is IRangedBasicAttackAbility);

        internal static Unit HeroOf(Simulation sim, Unit unit) =>
            unit == null || unit.Kind == UnitKind.Hero || unit.Kind == UnitKind.Master ? unit : sim.GetHero(unit) ?? unit;

        void Stagger(Simulation sim, Unit caster, Unit attacker)
        {
            float reach = StaggerRadius + attacker.HullRadius;
            if (Vector2.DistanceSquared(caster.Position, attacker.Position) > reach * reach) return;
            // The attack itself is already stopped, so its own dash must not count as protection here.
            if (!Simulation.CanGrabEnemy(sim, caster, attacker, EffectiveCombatLevel(caster), maintainingLeash: true)) return;
            sim.ApplyModifier<StunModifier>(attacker, caster, StaggerDurationFor(caster));
        }

        /// <summary>Basic attacks ignore combat levels, so the stance stops them here.</summary>
        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (!IsStanceActive || source == null || sim.activeDamageSource != DamageSourceKind.BasicAttack) return false;
            var toSource = Simulation.SafeDirection(owner.Position, source.Position, owner.Facing, out _);
            if (!LancelotCommon.InArc(Vector2.Zero, Simulation.SafeForward(owner), toSource * 1000f, 0f, 2000f, StanceAngle)) return false;
            EmitCue(sim, owner, LancelotCues.Stopped);
            return true;
        }

        /// <summary>Shortens the stance <paramref name="source"/> gave, or ends it at zero.</summary>
        internal static void TrimDefense(Unit caster, Ability source, float seconds)
        {
            int self = caster.abilities.IndexOf(source);
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
            {
                if (!(caster.modifiers[i] is DefenseModifier d) || d.SourceAbility != self) continue;
                if (seconds <= 0f) caster.modifiers.RemoveAt(i);
                else d.Remaining = MathF.Min(d.Remaining, seconds);
            }
        }

        void End(Unit caster)
        {
            bool stance = IsStanceActive;
            StanceRemaining = 0f;
            WhiffRemaining = 0f;
            if (stance) TrimDefense(caster, this, 0f);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            StanceRemaining = 0f;
            WhiffRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => End(caster);

        internal override void CancelActive(Simulation sim, Unit caster) => End(caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            End(caster);
            catchLock = 0f;
        }

        internal override bool HasSnapshotState => StanceRemaining > 0f || WhiffRemaining > 0f || catchLock > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StanceRemaining);
            w.Write(WhiffRemaining);
            w.Write(catchLock);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float stance = r.ReadSingle();
            float whiff = r.ReadSingle();
            float locked = r.ReadSingle();
            if (!(stance >= 0f && stance <= 10f) || !(whiff >= 0f && whiff <= 10f) || !(locked >= 0f && locked <= 10f))
                throw new InvalidDataException("Bad LancelotW stance state.");
            StanceRemaining = stance;
            WhiffRemaining = whiff;
            catchLock = locked;
        }

        internal override void ResetSnapshotState()
        {
            StanceRemaining = 0f;
            WhiffRemaining = 0f;
            catchLock = 0f;
        }
    }
}
