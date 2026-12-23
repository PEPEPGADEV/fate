using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Contact First Bomb stacks planted on an enemy by <see cref="KiraQ"/> or <see cref="KiraR"/> (1..3).</summary>
    public sealed class KiraContactBombModifier : Modifier
    {
        public const int MaxStacks = 3;
        public int Stacks { get; internal set; } = 1;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs && strong;

        public static KiraContactBombModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is KiraContactBombModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write((byte)Math.Clamp(Stacks, 1, MaxStacks));

        internal override void Read(BinaryReader r)
        {
            int s = r.ReadByte();
            if (s < 1 || s > MaxStacks) throw new InvalidDataException("Bad Kira contact bomb stacks.");
            Stacks = s;
        }
    }

    /// <summary>
    /// Marks enemies recently struck by Kira's explosions so Sheer Heart Attack (<see cref="KiraF"/>) prioritizes them
    /// without applying generic burn damage-over-time.
    /// </summary>
    public sealed class KiraHeatMarkModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static KiraHeatMarkModifier Of(Unit unit) => unit?.FindModifier<KiraHeatMarkModifier>();
    }

    /// <summary>Left-hand weight feedback on Kira while Sheer Heart Attack is stunned or heavily slowed.</summary>
    public sealed class KiraLeftHandWeightModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 18f;
        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w) => w.Write(SlowPercent);

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            if (!float.IsFinite(SlowPercent) || SlowPercent < 0f || SlowPercent > 95f)
                throw new InvalidDataException("Bad left-hand weight slow.");
        }
    }

    /// <summary>Short movement haste paired with <see cref="InvisibleModifier"/> during <see cref="KiraTalents.SeveredHand"/> escape.</summary>
    public sealed class KiraSeveredHandStealthModifier : Modifier
    {
        public float BonusPercent { get; internal set; } = KiraTalents.SeveredHandHastePercent;
        public override float MoveSpeedPercent => BonusPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnDealDamage => true;
        internal override bool RemovedOnDamage(Unit source, float dealtDamage) => dealtDamage > 0f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            if (unit.FindModifier<InvisibleModifier>() == null) return true;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w) => w.Write(BonusPercent);

        internal override void Read(BinaryReader r)
        {
            BonusPercent = r.ReadSingle();
            if (!float.IsFinite(BonusPercent) || BonusPercent < 0f || BonusPercent > 200f)
                throw new InvalidDataException("Bad severed-hand haste bonus.");
        }
    }

    /// <summary>Active Stray Cat compressed-air protective sphere around Kira (<see cref="KiraTalents.StrayCatMath"/>).</summary>
    public sealed class KiraAirShieldModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static KiraAirShieldModifier Of(Unit unit) => unit?.FindModifier<KiraAirShieldModifier>();
    }

    /// <summary>Live First Bomb planted on an allied Hero or Kira's own Master (<see cref="KiraTalents.AlreadyTouched"/>).</summary>
    public sealed class KiraAllyBombModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static KiraAllyBombModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is KiraAllyBombModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }
    }

    /// <summary>
    /// Normal dispellable stun hold applied while Killer Queen delivers its Stand Rush barrage (<see cref="KiraR"/>).
    /// Respects all non-combo interrupt-safety rules: dispellable by basic/strong debuff dispels and released cleanly on displace or stun.
    /// </summary>
    public sealed class KiraRushHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnDisplace(Ability source) => !(source is KiraR);

        public static KiraRushHoldModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is KiraRushHoldModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }
    }

    /// <summary>Hidden Bites the Dust host implant placed on Kira, an allied Hero, or Kira's Master (invisible to enemies).</summary>
    public sealed class KiraBitesTheDustHostModifier : Modifier
    {
        public bool IsSelfImplant { get; internal set; }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static KiraBitesTheDustHostModifier Of(Unit unit) => unit?.FindModifier<KiraBitesTheDustHostModifier>();

        internal override void Write(BinaryWriter w) => w.Write(IsSelfImplant);

        internal override void Read(BinaryReader r) => IsSelfImplant = r.ReadBoolean();
    }

    /// <summary>
    /// Global time stop applied to Kira while the Bites the Dust 3D cinematic (<see cref="KiraBtdStage.Cinematic"/>)
    /// plays out before the authoritative world rewind executes: freezes all other units, projectiles,
    /// and round clocks at <c>0.0001×</c> while keeping Kira's cinematic clock pinned at <c>1.0×</c>.
    /// </summary>
    public sealed class KiraBtdTimeStopModifier : Modifier, IGlobalTimeSlowModifier
    {
        public float PinnedScale { get; internal set; } = 1f;

        float IGlobalTimeSlowModifier.GlobalTimeFactor => 0.0001f;
        float IGlobalTimeSlowModifier.PinnedOwnerTimeScale => PinnedScale;

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static KiraBtdTimeStopModifier Of(Unit unit) => unit?.FindModifier<KiraBtdTimeStopModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                syncTime = true;
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w) => w.Write(PinnedScale);

        internal override void Read(BinaryReader r)
        {
            float scale = r.ReadSingle();
            if (!(scale > 0f && scale <= 100f))
                throw new InvalidDataException("Bad KiraBtdTimeStopModifier state.");
            PinnedScale = scale;
        }
    }

    /// <summary>
    /// Undispellable predestined detonation on every enemy hero who damaged the implanted Bites the Dust host
    /// before the host died: upon reaching the fated timestamp again with Kira still alive, deals 50% of the
    /// victim's maximum health as pure damage and stuns for 2.0 s. Cancelled immediately if Kira dies.
    /// </summary>
    public sealed class KiraFatedExplosionModifier : Modifier
    {
        public float TotalLoopDuration { get; internal set; } = 10.0f;
        public float ElapsedInLoop { get; internal set; }
        public float FinalMaxHpPercent { get; internal set; } = 50.0f;
        public float FinalStun { get; internal set; } = 2.0f;
        public float FinalRadius { get; internal set; } = 220f;
        public int SourceAbilityIndex { get; internal set; } = -1;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override int DamageRecapAbilityIndex(Unit caster) => SourceAbilityIndex;

        public static KiraFatedExplosionModifier Of(Unit unit) => unit?.FindModifier<KiraFatedExplosionModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Caster == null || !Caster.IsAlive)
                return true;

            ElapsedInLoop += dt;
            Remaining -= dt;

            if (Remaining > Simulation.Epsilon)
                return false;

            if (sim != null && sim.IsAuthority && unit.IsAlive)
            {
                if (SourceAbilityIndex >= 0)
                    sim.EmitEvent(Caster.Id, SimEventKind.AbilityCue, SourceAbilityIndex, position: unit.Position, secondaryId: KiraCue.BtdFinalExplosion);

                if (!unit.IsProtected && !unit.IsComboProtected)
                {
                    float pureDamage = unit.MaxHealth * (FinalMaxHpPercent / 100f);
                    if (SourceAbilityIndex >= 0 && SourceAbilityIndex < Caster.abilities.Count)
                    {
                        using (sim.Acting(Caster, SourceAbilityIndex))
                        {
                            if (pureDamage > 0f)
                                sim.ApplyDamage(Caster, unit, pureDamage, bypassInvulnerability: false, preResistanceAmount: -1f, isDirect: false);
                            if (unit.IsAlive && FinalStun > 0f)
                                sim.ApplyModifier<StunModifier>(unit, Caster, FinalStun, isDirect: false);
                        }
                    }
                    else
                    {
                        if (pureDamage > 0f)
                            sim.ApplyDamage(Caster, unit, pureDamage, bypassInvulnerability: false, preResistanceAmount: -1f, isDirect: false);
                        if (unit.IsAlive && FinalStun > 0f)
                            sim.ApplyModifier<StunModifier>(unit, Caster, FinalStun, isDirect: false);
                    }
                }
            }
            return true;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalLoopDuration);
            w.Write(ElapsedInLoop);
            w.Write(FinalMaxHpPercent);
            w.Write(FinalStun);
            w.Write(FinalRadius);
            w.Write((sbyte)SourceAbilityIndex);
        }

        internal override void Read(BinaryReader r)
        {
            TotalLoopDuration = r.ReadSingle();
            ElapsedInLoop = r.ReadSingle();
            FinalMaxHpPercent = r.ReadSingle();
            FinalStun = r.ReadSingle();
            FinalRadius = r.ReadSingle();
            SourceAbilityIndex = r.ReadSByte();
            if (!float.IsFinite(TotalLoopDuration) || TotalLoopDuration <= 0f || TotalLoopDuration > 30f
                || !float.IsFinite(ElapsedInLoop) || ElapsedInLoop < -1f || ElapsedInLoop > 60f
                || !float.IsFinite(FinalMaxHpPercent) || FinalMaxHpPercent < 0f || FinalMaxHpPercent > 100f
                || !float.IsFinite(FinalStun) || FinalStun < 0f || FinalStun > 20f
                || !float.IsFinite(FinalRadius) || FinalRadius < 0f || FinalRadius > 5000f
                || SourceAbilityIndex < -1 || SourceAbilityIndex > 64)
                throw new InvalidDataException("Bad Kira fated explosion payload.");
        }
    }
}
