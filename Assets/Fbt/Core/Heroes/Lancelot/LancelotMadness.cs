using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot G, Madness: for a few seconds he fights with Arondight. The whole gain of stats comes at once, every button is
    /// another skill, and nothing can be stolen. Blows that land keep the form alive, blows into the air burn it.
    /// All the while it eats his own health, so a long form is paid for.
    /// The time left lives in <see cref="LancelotMadnessModifier"/>.
    /// </summary>
    public sealed class LancelotMadness : Ability
    {
        public const string Name = "lancelot_madness";

        public float Duration { get; private set; }
        /// <summary>The form never lasts longer than this from its start.</summary>
        public float MaxDuration { get; private set; }
        public float HitGain { get; private set; }
        public float MissLoss { get; private set; }
        public float Strength { get; private set; }
        public float Agility { get; private set; }
        public float MoveSpeed { get; private set; }
        /// <summary>In percent points.</summary>
        public float MagicResistance { get; private set; }
        /// <summary>Percent of his own maximum health the form eats every second. It never kills him.</summary>
        public float HealthBurn { get; private set; }

        public LancelotOnslaught Onslaught { get; internal set; }
        public LancelotCleave Cleave { get; internal set; }
        public LancelotPursuit Pursuit { get; internal set; }
        public LancelotBreak Break { get; internal set; }
        public LancelotShackle Shackle { get; internal set; }
        public LancelotOverload Overload { get; internal set; }

        // The form was on at the last step: its end is noticed once.
        bool running;

        public static LancelotMadness FromData() => new LancelotMadness
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            Duration = LancelotCommon.Value(Name, "duration"),
            MaxDuration = LancelotCommon.Value(Name, "max_duration"),
            HitGain = LancelotCommon.Value(Name, "hit_gain"),
            MissLoss = LancelotCommon.Value(Name, "miss_loss"),
            Strength = LancelotCommon.Value(Name, "bonus_strength"),
            Agility = LancelotCommon.Value(Name, "bonus_agility"),
            MoveSpeed = LancelotCommon.Value(Name, "bonus_move_speed"),
            MagicResistance = LancelotCommon.Value(Name, "bonus_magic_resistance"),
            HealthBurn = LancelotCommon.Value(Name, "health_burn_pct"),
        };

        public static LancelotMadness Of(Unit unit) => unit?.FindAbility<LancelotMadness>();

        /// <summary>The running form, or null.</summary>
        public static LancelotMadnessModifier FormOf(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is LancelotMadnessModifier form) return form;
            return null;
        }

        public override bool IsCombo => true;
        public override bool AimOnHudClick => false;
        internal override bool IsComboAnchoredActive(Unit caster) => caster.IsAlive && caster.Casting == this;
        internal override bool IgnoresStunDuringCast(Unit caster) => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.LancelotRelic));
        protected internal override bool CanCast(Simulation sim, Unit caster) => !IsLocked(sim, caster) && FormOf(caster) == null;

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (FormOf(caster) == null) return null;
            return slot switch
            {
                LancelotQ _ => Onslaught,
                LancelotW _ => Cleave,
                LancelotE _ => Pursuit,
                LancelotR _ => Break,
                LancelotD _ => Shackle,
                LancelotMadness _ => Overload,
                _ => null,
            };
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) => EmitCue(sim, caster, LancelotCues.Series);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.DropAll();
            LancelotD.Of(caster)?.ResetComboCuts();
            ResetButtons();
            EmitCue(sim, caster, LancelotCues.Start);
            sim.ApplyModifier<LancelotMadnessModifier>(caster, caster, Duration);
        }

        /// <summary>A press has landed on a hero or missed: the form gets longer or shorter.</summary>
        internal static void Report(Simulation sim, Unit caster, bool hit)
        {
            if (!sim.IsAuthority || !(FormOf(caster) is LancelotMadnessModifier form) || !(Of(caster) is LancelotMadness kit)) return;
            form.Remaining = hit
                ? MathF.Max(form.Remaining, MathF.Min(form.Remaining + kit.HitGain, kit.MaxDuration - form.Age))
                : MathF.Max(0.01f, form.Remaining - kit.MissLoss);
        }

        /// <summary>Only heroes and Masters feed the form.</summary>
        internal static bool Feeds(Unit enemy) => enemy.Kind == UnitKind.Hero || enemy.Kind == UnitKind.Master;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            bool active = FormOf(caster) != null;
            if (active == running) return;
            if (!active) EmitCue(sim, caster, LancelotCues.Faded);
            running = active;
            if (!active) Cleave.Forget();
        }

        /// <summary>Ends the form at once and without its own cue.</summary>
        internal void End(Simulation sim, Unit caster)
        {
            running = false;
            Cleave.Forget();
            if (sim != null && sim.IsAuthority && FormOf(caster) is LancelotMadnessModifier form) caster.modifiers.Remove(form);
        }

        void ResetButtons()
        {
            foreach (var button in new Ability[] { Onslaught, Cleave, Pursuit, Break, Shackle })
            {
                button.CooldownRemaining = 0f;
                button.ResetSnapshotState();
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this || caster.Casting is LancelotOverload) sim.CancelCast(caster, startCooldown: caster.Casting == this);
            End(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => End(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => End(sim, caster);

        internal override bool HasSnapshotState => running;
        internal override void WriteState(BinaryWriter w) => w.Write(running);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => running = r.ReadBoolean();
        internal override void ResetSnapshotState() => running = false;
    }

    /// <summary>
    /// G again: all the time left in the form goes into one blow, and the form is over. The form does not burn while he swings.
    /// </summary>
    public sealed class LancelotOverload : LancelotMadnessButton
    {
        public const string Name = "lancelot_madness_overload";
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float StunDuration { get; private set; }
        /// <summary>× STR for every second of the form that was left.</summary>
        public float SecondMultiplier { get; private set; }
        /// <summary>The form must be this old, so that a double press of G does not waste it.</summary>
        public float MinAge { get; private set; }

        public static LancelotOverload FromData()
        {
            var a = new LancelotOverload
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                StunDuration = LancelotCommon.Value(Name, "stun_duration"),
                SecondMultiplier = LancelotCommon.Value(Name, "second_strength_mult"),
                MinAge = LancelotCommon.Value(Name, "min_age"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override bool IsCombo => true;
        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;
        public float MultiplierFor(Unit caster) => DamageMultiplier + SecondMultiplier * MathF.Max(0f, LancelotMadness.FormOf(caster)?.Remaining ?? 0f);
        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) is LancelotMadnessModifier form && form.Age >= MinAge;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var form = LancelotMadness.FormOf(caster);
            remainingSeconds = form?.Remaining ?? 0f;
            float most = LancelotMadness.Of(caster)?.Duration ?? 0f;
            return form != null && most > 0f ? Math.Clamp(remainingSeconds / most, 0f, 1f) : -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeForward(caster);
            float multiplier = MultiplierFor(caster);
            EmitCue(sim, caster, LancelotCues.Start);
            LancelotCommon.StrikeArc(sim, caster, this, CombatLevel, dir, Reach, Angle, multiplier, Knockback, KnockbackDuration, stun: StunDuration);
            LancelotMadness.Of(caster)?.End(sim, caster);
        }
    }
}