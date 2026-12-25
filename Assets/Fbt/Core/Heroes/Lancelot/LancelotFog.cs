using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot F, For Someone's Glory. Passive: enemies read his health only at point blank, and until the first damage of the
    /// round, dealt or taken, they see no bar and cannot aim unit-target skills at him. Active, Empty Armour: a double of fog
    /// walks to the cursor while he is invisible; the first hit bursts it.
    /// </summary>
    public sealed class LancelotFog : Ability, IPassiveStatsAbility
    {
        public const string Name = "lancelot_for_someones_glory";

        public float InvisibleDuration { get; private set; }
        public float DoubleDuration { get; private set; }
        public float DoubleDistance { get; private set; }
        public float ReadRadius { get; private set; }

        /// <summary>He has dealt or taken damage since the round began: the veil is off.</summary>
        public bool Touched { get; private set; }
        public int DoubleId { get; private set; } = -1;
        public float DoubleRemaining { get; private set; }
        float doubleHealth;

        public float InvisibleDurationFor(Unit caster) => InvisibleDuration + LancelotTalents.Bonus(caster, LancelotTalents.BlackerThanBlack, LancelotTalents.BlackerInvisible);
        public override float EffectiveCooldown(Unit caster) => base.EffectiveCooldown(caster)
            - LancelotTalents.Bonus(caster, LancelotTalents.BlackerThanBlack, LancelotTalents.BlackerCooldown) * (caster?.CooldownMultiplier ?? 1f);

        public static LancelotFog Of(Unit unit) => unit?.FindAbility<LancelotFog>();

        public static LancelotFog FromData() => new LancelotFog
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            InvisibleDuration = LancelotCommon.Value(Name, "invisible_duration"),
            DoubleDuration = LancelotCommon.Value(Name, "double_duration"),
            DoubleDistance = LancelotCommon.Value(Name, "double_distance"),
            ReadRadius = LancelotCommon.Value(Name, "read_radius"),
        };

        // Madness burns the fog away.
        static bool HasFog(Unit owner) => owner != null && !owner.ArePassivesDisabled && LancelotMadness.FormOf(owner) == null;

        public bool HidesHealthFromEnemies(Unit owner) => HasFog(owner);
        public float HealthReadRadius(Unit owner) => ReadRadius;
        public bool VeilsFromEnemies(Unit owner) => !Touched && HasFog(owner);

        internal override bool AllowsMovementDuringCast => true;
        internal override bool PreservesMoveOnCast => true;
        public override bool AimOnHudClick => true;
        public override float RangeHint => DoubleDistance;
        public override bool IsExhausted(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) != null;
        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) == null;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            EmitCue(sim, caster, LancelotCues.Start);
            SendDouble(sim, caster, target.Point);
            sim.ApplyModifier<InvisibleModifier>(caster, caster, InvisibleDurationFor(caster));
        }

        void SendDouble(Simulation sim, Unit caster, Vector2 point)
        {
            // Units are made by the server only; the client gets this one with the next snapshot.
            if (!sim.IsAuthority) return;
            var fog = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.HeroDecoy, caster.MaxHealth, caster.CurrentMoveSpeed);
            if (fog == null) return;
            fog.Health = caster.Health;
            fog.Position = caster.Position;
            var dir = Simulation.SafeDirection(caster.Position, point, caster.Facing, out _);
            Simulation.Face(fog, dir, instant: true);
            var goal = caster.Position + dir * DoubleDistance;
            sim.IssueMove(fog, sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(caster.Position, goal) : goal);
            DoubleId = fog.Id;
            DoubleRemaining = DoubleDuration;
            doubleHealth = fog.Health;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => StepDouble(sim, caster, dt);
        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) => StepDouble(sim, caster, dt);

        void StepDouble(Simulation sim, Unit caster, float dt)
        {
            if (DoubleId < 0) return;
            DoubleRemaining = MathF.Max(0f, DoubleRemaining - dt);
            if (!sim.IsAuthority) return;
            var fog = sim.GetUnit(DoubleId);
            bool struck = fog == null || !fog.IsAlive || fog.Health < doubleHealth - 0.01f;
            if (!struck && DoubleRemaining > 1e-4f) return;
            if (fog != null) EmitCue(sim, caster, struck ? LancelotCues.Blast : LancelotCues.Faded, fog.Position);
            Dismiss(sim);
        }

        void Dismiss(Simulation sim)
        {
            if (sim != null && sim.IsAuthority && sim.GetUnit(DoubleId) is Unit fog && fog.Kind == UnitKind.Decoy)
            {
                fog.MoveTarget = null;
                fog.Health = 0f;
            }
            DoubleId = -1;
            DoubleRemaining = 0f;
            doubleHealth = 0f;
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage) => Touch(damage);
        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage) => Touch(damage);

        void Touch(float damage)
        {
            if (damage > 0f) Touched = true;
        }

        /// <summary>Another hero or another place: nobody is left to call the double off.</summary>
        internal override void CancelActive(Simulation sim, Unit caster) => Dismiss(sim);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            Dismiss(sim);
            Touched = false;
        }

        internal override bool HasSnapshotState => Touched || DoubleId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Touched);
            w.Write(DoubleId);
            w.Write(DoubleRemaining);
            w.Write(doubleHealth);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool touched = r.ReadBoolean();
            int id = r.ReadInt32();
            float left = r.ReadSingle(), health = r.ReadSingle();
            if (id < -1 || !(left >= 0f && left <= 60f) || !(health >= 0f && health <= 1e7f)) throw new InvalidDataException("Bad LancelotFog state.");
            Touched = touched;
            DoubleId = id;
            DoubleRemaining = left;
            doubleHealth = health;
        }

        internal override void ResetSnapshotState()
        {
            Touched = false;
            DoubleId = -1;
            DoubleRemaining = 0f;
            doubleHealth = 0f;
        }
    }
}
