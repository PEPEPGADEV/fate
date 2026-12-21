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

        public static KiraContactBombModifier Of(Unit unit) => unit?.FindModifier<KiraContactBombModifier>();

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

    /// <summary>Short movement haste after a Vector Blast Jump (<see cref="KiraTalents.ReactiveTailoring"/>).</summary>
    public sealed class KiraTailoredStrideModifier : Modifier
    {
        public float BonusPercent { get; internal set; } = KiraTalents.TailoredStrideSpeedPercent;
        public override float MoveSpeedPercent => BonusPercent;
        public override float TurnRatePercent => BonusPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void Write(BinaryWriter w) => w.Write(BonusPercent);

        internal override void Read(BinaryReader r)
        {
            BonusPercent = r.ReadSingle();
            if (!float.IsFinite(BonusPercent) || BonusPercent < 0f || BonusPercent > 200f)
                throw new InvalidDataException("Bad tailored stride bonus.");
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

    /// <summary>Hidden Bites the Dust host implant placed on an ally, Kira's Master, or desperation-self.</summary>
    public sealed class KiraBitesTheDustHostModifier : Modifier
    {
        public bool IsDesperationSelf { get; internal set; }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static KiraBitesTheDustHostModifier Of(Unit unit) => unit?.FindModifier<KiraBitesTheDustHostModifier>();

        internal override void Write(BinaryWriter w) => w.Write(IsDesperationSelf);

        internal override void Read(BinaryReader r) => IsDesperationSelf = r.ReadBoolean();
    }

    /// <summary>
    /// Global time stop applied to Kira while the Bites the Dust 3D cinematic (<see cref="KiraBtdStage.Cinematic"/>)
    /// plays out before the 4-second authoritative world rewind executes: freezes all other units, projectiles,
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
    /// Undispellable 4-second predestined detonation on victims after Bites the Dust rewinds the world:
    /// replays up to 4 recorded explosion timestamps from the erased timeline and finishes with the fated blast
    /// unless Kira dies or recalls Killer Queen first.
    /// </summary>
    public sealed class KiraFatedExplosionModifier : Modifier
    {
        public const int MaxEchoes = 4;

        public float TotalLoopDuration { get; internal set; } = 4.0f;
        public float ElapsedInLoop { get; internal set; }
        public byte EchoCount { get; internal set; }
        public byte FiredEchoMask { get; internal set; }
        public float EchoAt0 { get; internal set; }
        public float EchoAt1 { get; internal set; }
        public float EchoAt2 { get; internal set; }
        public float EchoAt3 { get; internal set; }
        public float EchoDamage { get; internal set; }
        public float FinalDamage { get; internal set; }
        public float FinalStun { get; internal set; }
        public float FinalRadius { get; internal set; }
        public int SourceAbilityIndex { get; internal set; } = -1;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override int DamageRecapAbilityIndex(Unit caster) => SourceAbilityIndex;

        public static KiraFatedExplosionModifier Of(Unit unit) => unit?.FindModifier<KiraFatedExplosionModifier>();

        public float GetEchoAt(int index) => index switch
        {
            0 => EchoAt0,
            1 => EchoAt1,
            2 => EchoAt2,
            3 => EchoAt3,
            _ => -1f,
        };

        public void SetEchoAt(int index, float time)
        {
            switch (index)
            {
                case 0: EchoAt0 = time; break;
                case 1: EchoAt1 = time; break;
                case 2: EchoAt2 = time; break;
                case 3: EchoAt3 = time; break;
            }
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Caster == null || !Caster.IsAlive)
                return true;

            ElapsedInLoop += dt;
            Remaining -= dt;

            if (sim != null && sim.IsAuthority && unit.IsAlive)
            {
                for (int i = 0; i < EchoCount; i++)
                {
                    byte bit = (byte)(1 << i);
                    if ((FiredEchoMask & bit) != 0) continue;
                    float triggerAt = GetEchoAt(i);
                    if (triggerAt >= 0f && ElapsedInLoop >= triggerAt)
                    {
                        FiredEchoMask |= bit;
                        sim.ApplyMagicalDamage(Caster, unit, EchoDamage);
                        if (SourceAbilityIndex >= 0)
                            sim.EmitEvent(Caster.Id, SimEventKind.AbilityCue, SourceAbilityIndex, position: unit.Position, secondaryId: KiraCue.BtdEchoBlast);
                    }
                }
            }

            if (Remaining > Simulation.Epsilon)
                return false;

            if (sim != null && sim.IsAuthority && unit.IsAlive)
            {
                if (SourceAbilityIndex >= 0)
                    sim.EmitEvent(Caster.Id, SimEventKind.AbilityCue, SourceAbilityIndex, position: unit.Position, secondaryId: KiraCue.BtdFinalExplosion);

                float rSq = FinalRadius * FinalRadius;
                var center = unit.Position;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var other = sim.Units[i];
                    if (other != unit && !sim.CanHitEnemy(Caster, other)) continue;
                    if (!other.IsAlive || other.IsProtected || other.IsComboProtected) continue;
                    if (other != unit && Vector2.DistanceSquared(center, other.Position) > rSq) continue;
                    float dmg = other == unit ? FinalDamage : FinalDamage * 0.55f;
                    sim.ApplyMagicalDamage(Caster, other, dmg);
                    if (other.IsAlive && FinalStun > 0f)
                        sim.ApplyModifier<StunModifier>(other, Caster, FinalStun);
                }
            }
            return true;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalLoopDuration);
            w.Write(ElapsedInLoop);
            w.Write(EchoCount);
            w.Write(FiredEchoMask);
            for (int i = 0; i < EchoCount; i++) w.Write(GetEchoAt(i));
            w.Write(EchoDamage);
            w.Write(FinalDamage);
            w.Write(FinalStun);
            w.Write(FinalRadius);
            w.Write((sbyte)SourceAbilityIndex);
        }

        internal override void Read(BinaryReader r)
        {
            TotalLoopDuration = r.ReadSingle();
            ElapsedInLoop = r.ReadSingle();
            EchoCount = r.ReadByte();
            FiredEchoMask = r.ReadByte();
            if (!float.IsFinite(TotalLoopDuration) || TotalLoopDuration <= 0f || TotalLoopDuration > 30f
                || !float.IsFinite(ElapsedInLoop) || ElapsedInLoop < -1f || ElapsedInLoop > 60f
                || EchoCount > MaxEchoes)
                throw new InvalidDataException("Bad Kira fated explosion header.");
            EchoAt0 = EchoAt1 = EchoAt2 = EchoAt3 = -1f;
            for (int i = 0; i < EchoCount; i++)
            {
                float t = r.ReadSingle();
                if (!float.IsFinite(t) || t < 0f || t > 30f) throw new InvalidDataException("Bad echo time.");
                SetEchoAt(i, t);
            }
            EchoDamage = r.ReadSingle();
            FinalDamage = r.ReadSingle();
            FinalStun = r.ReadSingle();
            FinalRadius = r.ReadSingle();
            SourceAbilityIndex = r.ReadSByte();
            if (!float.IsFinite(EchoDamage) || EchoDamage < 0f || EchoDamage > 100000f
                || !float.IsFinite(FinalDamage) || FinalDamage < 0f || FinalDamage > 100000f
                || !float.IsFinite(FinalStun) || FinalStun < 0f || FinalStun > 20f
                || !float.IsFinite(FinalRadius) || FinalRadius < 0f || FinalRadius > 5000f
                || SourceAbilityIndex < -1 || SourceAbilityIndex > 64)
                throw new InvalidDataException("Bad Kira fated explosion payload.");
        }
    }
}
