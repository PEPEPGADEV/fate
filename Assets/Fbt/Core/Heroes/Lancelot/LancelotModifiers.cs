using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Three lightning rips about to open on an enemy he dashed through (<see cref="LancelotRift"/>).</summary>
    public sealed class LancelotRiftModifier : Modifier
    {
        internal const int MaxRips = 8;
        public int RipsLeft { get; internal set; }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) => caster?.FindAbility<LancelotRift>() is Ability a ? caster.abilities.IndexOf(a) : -1;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            var move = Caster?.FindAbility<LancelotRift>();
            if (move == null || !unit.IsAlive) return true;
            // The deadline is the last rip, so the others are counted back from it.
            while (sim.IsAuthority && RipsLeft > 0 && unit.IsAlive && Remaining <= (RipsLeft - 1) * move.RipInterval + 1e-4f)
            {
                RipsLeft--;
                move.Rip(sim, Caster, unit);
            }
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w) => w.Write((byte)RipsLeft);

        internal override void Read(BinaryReader r)
        {
            RipsLeft = r.ReadByte();
            if (RipsLeft > MaxRips) throw new InvalidDataException("Bad LancelotRiftModifier.");
        }
    }

    /// <summary>One skill is torn out of an enemy (<see cref="LancelotPage"/>).</summary>
    public sealed class LancelotTornPageModifier : Modifier
    {
        public int AbilityIndex { get; internal set; } = -1;
        public int HudSlot { get; internal set; }
        public float TotalDuration { get; internal set; } = 1f;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override bool DisablesAbilitySlot(Unit parent, int abilityIndex, Ability activeAbility) =>
            AbilityIndex >= 0 && (abilityIndex == AbilityIndex
                || (activeAbility?.CastFrom != null && parent != null && parent.abilities.IndexOf(activeAbility.CastFrom) == AbilityIndex));

        public override float DisabledSlotRemaining(Unit parent, int abilityIndex, Ability activeAbility) =>
            DisablesAbilitySlot(parent, abilityIndex, activeAbility) ? Remaining : 0f;

        public override string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) => "СТРАНИЦА ВЫРВАНА";

        internal override void Write(BinaryWriter w)
        {
            w.Write((short)AbilityIndex);
            w.Write((byte)HudSlot);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            AbilityIndex = r.ReadInt16();
            HudSlot = r.ReadByte();
            TotalDuration = r.ReadSingle();
            if (AbilityIndex < -1 || (Parent != null && AbilityIndex >= Parent.Abilities.Count) || HudSlot > 15 || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad LancelotTornPageModifier.");
        }
    }

    /// <summary>The enemy hangs on Lancelot's wire until he yanks it or it lets go (<see cref="LancelotWire"/>).</summary>
    public sealed class LancelotWireModifier : Modifier
    {
        /// <summary>Where they stood at the end of the last step.</summary>
        internal Vector2 LastPosition;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write(LastPosition.X);
            w.Write(LastPosition.Y);
        }

        internal override void Read(BinaryReader r)
        {
            LastPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(LastPosition)) throw new InvalidDataException("Bad LancelotWireModifier.");
        }
    }

    /// <summary>The enemy is caught by the cables of his armour and cannot go far (<see cref="LancelotShackle"/>).</summary>
    public sealed class LancelotShackleModifier : Modifier
    {
        /// <summary>Where they stood at the end of the last step.</summary>
        internal Vector2 LastPosition;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write(LastPosition.X);
            w.Write(LastPosition.Y);
        }

        internal override void Read(BinaryReader r)
        {
            LastPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(LastPosition)) throw new InvalidDataException("Bad LancelotShackleModifier.");
        }
    }

    /// <summary>
    /// Madness is on (<see cref="LancelotMadness"/>): its deadline is the time left in the form, its stats are flat and whole from
    /// the first moment.
    /// </summary>
    public sealed class LancelotMadnessModifier : Modifier
    {
        /// <summary>Seconds between two portions of the burning health.</summary>
        internal const float BurnStep = 0.5f;
        /// <summary>Seconds since the form began.</summary>
        public float Age { get; internal set; }
        LancelotMadness Kit => LancelotMadness.Of(Parent);

        public override float StrengthBonus => Kit?.Strength ?? 0f;
        public override float AgilityBonus => Kit?.Agility ?? 0f;
        public override float MoveSpeedBonus => Kit?.MoveSpeed ?? 0f;
        public override float MagicResistanceBonus => (Kit?.MagicResistance ?? 0f) / 100f;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Age += dt;
            // Neither the form nor his health burns while its last blow is being swung.
            if (unit.Casting is LancelotOverload) return false;
            // In portions: a point every tick would drown all the other damage numbers.
            bool portion = (int)(Age / BurnStep + 1e-3f) > (int)((Age - dt) / BurnStep + 1e-3f);
            if (portion && sim.IsAuthority && unit.IsAlive && unit.Health > 1f && Kit is LancelotMadness kit)
                unit.Health = System.MathF.Max(1f, unit.Health - unit.MaxHealth * kit.HealthBurn / 100f * BurnStep);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w) => w.Write(Age);

        internal override void Read(BinaryReader r)
        {
            Age = r.ReadSingle();
            if (!(Age >= 0f && Age <= 600f)) throw new InvalidDataException("Bad LancelotMadnessModifier.");
        }
    }

    /// <summary>He has just given a stolen weapon back to its owner (<see cref="LancelotTalents.ThiefDebt"/>).</summary>
    public sealed class LancelotDebtModifier : Modifier
    {
        public override float StrengthBonus => LancelotTalents.DebtStrength;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
    }

    /// <summary>Slowed by a weapon left in the body or by a stolen page.</summary>
    public sealed class LancelotSlowModifier : Modifier
    {
        public float Percent { get; internal set; }

        public override float MoveSpeedPercent => -Percent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w) => w.Write(Percent);

        internal override void Read(BinaryReader r)
        {
            Percent = r.ReadSingle();
            if (!(Percent >= 0f && Percent <= 99f)) throw new InvalidDataException("Bad LancelotSlowModifier.");
        }
    }

    /// <summary>The enemy is a bomb until Lancelot presses Q again or the fuse runs out (<see cref="LancelotTouch"/>).</summary>
    public sealed class LancelotBombModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) => caster?.FindAbility<LancelotTouch>() is Ability a ? caster.abilities.IndexOf(a) : -1;
    }
}