using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Bitmask of active Tremor variants stacked via Amplitude Entanglement (Hemorrhage, Reverb, Scorch).</summary>
    [Flags]
    public enum TremorFlavor : byte
    {
        None = 0,
        Hemorrhage = 1 << 0,
        Reverb = 1 << 1,
        Scorch = 1 << 2,
    }

    /// <summary>Shared Tremor debuff stacks; supports Amplitude Entanglement across Hemorrhage, Reverb, and Scorch.</summary>
    public sealed class TremorModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 10;
        public float TotalDuration { get; internal set; } = 9f;
        public float StunPerStack { get; internal set; } = 0.2f;
        public TremorFlavor Flavors { get; internal set; }
        public float ReverbAmpPerStack { get; internal set; }
        public int HemorrhageSourceId { get; internal set; } = -1;
        public int ReverbSourceId { get; internal set; } = -1;
        public int ScorchSourceId { get; internal set; } = -1;

        public override float IncomingDamageAmpPercent =>
            (Flavors.HasFlag(TremorFlavor.Reverb) || VespaTalents.HasWaspsting(Caster)) && Stacks > 0
                ? Math.Min(Stacks, MaxStacks) * (ReverbAmpPerStack > 0f ? ReverbAmpPerStack : (VespaD.Of(Caster)?.WaspstingDamageAmpPerStack ?? VespaTalents.WaspstingDamageAmpPerStack))
                : 0f;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static TremorModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is TremorModifier t) return t;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(TotalDuration);
            w.Write(StunPerStack);
            w.Write((byte)Flavors);
            w.Write(ReverbAmpPerStack);
            w.Write(HemorrhageSourceId);
            w.Write(ReverbSourceId);
            w.Write(ScorchSourceId);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            StunPerStack = r.ReadSingle();
            byte rawFlavors = r.ReadByte();
            ReverbAmpPerStack = r.ReadSingle();
            HemorrhageSourceId = r.ReadInt32();
            ReverbSourceId = r.ReadInt32();
            ScorchSourceId = r.ReadInt32();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(TotalDuration > 0f && TotalDuration <= 120f)
                || !(StunPerStack >= 0f && StunPerStack <= 5f)
                || (rawFlavors & ~(byte)(TremorFlavor.Hemorrhage | TremorFlavor.Reverb | TremorFlavor.Scorch)) != 0
                || !(ReverbAmpPerStack >= 0f && ReverbAmpPerStack <= 50f)
                || HemorrhageSourceId < -1 || ReverbSourceId < -1 || ScorchSourceId < -1)
                throw new InvalidDataException("Bad tremor modifier.");
            Flavors = (TremorFlavor)rawFlavors;
        }
    }

    /// <summary>
    /// Waspsting (Tremor - Reverb) burst debuff: reduces STR, AGI, and INT by <see cref="StatReductionPerStack"/>
    /// per detonated Tremor stack. Subsequent bursts refresh duration and keep the strongest reduction (non-stacking).
    /// </summary>
    public sealed class TremorReverbDebuffModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public float StatReductionPerStack { get; internal set; } = VespaTalents.WaspstingStatReductionPerStack;
        public float TotalDuration { get; internal set; } = VespaTalents.WaspstingStatDebuffDuration;

        public float StatReduction => Stacks * StatReductionPerStack;
        public override float StrengthBonus => -StatReduction;
        public override float AgilityBonus => -StatReduction;
        public override float IntelligenceBonus => -StatReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(StatReductionPerStack);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            StatReductionPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (Stacks <= 0 || Stacks > 100
                || !(StatReductionPerStack >= 0f && StatReductionPerStack <= 100f)
                || !(TotalDuration > 0f && TotalDuration <= 120f))
                throw new InvalidDataException("Bad tremor reverb debuff modifier.");
        }
    }

    /// <summary>Vespa E self-buff stacks; at MaxStacks (3) transforms Flashburst Blade into Yellow Apic Stinger.</summary>
    public sealed class YellowHarpoonModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 3;
        public float TotalDuration { get; internal set; } = 3f;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static YellowHarpoonModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is YellowHarpoonModifier h) return h;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            if (Stacks < 0 || Stacks > 20 || MaxStacks <= 0 || MaxStacks > 20
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad yellow harpoon modifier.");
        }
    }

    /// <summary>Vespa F (Lightning Fast) self-buff: locks move speed to 1500 (slow-immune, non-dispellable) and tracks distance stacks.</summary>
    public sealed class LightningFastModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 5;
        public int MinTriggerStacks { get; internal set; } = 3;
        public float FixedMoveSpeed { get; internal set; } = 1500f;
        public float TotalDuration { get; internal set; } = 3f;

        public override float MoveSpeedAbsolute => FixedMoveSpeed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LightningFastModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LightningFastModifier lf) return lf;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(MinTriggerStacks);
            w.Write(FixedMoveSpeed);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            MinTriggerStacks = r.ReadInt32();
            FixedMoveSpeed = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (Stacks < 0 || Stacks > 20 || MaxStacks <= 0 || MaxStacks > 20
                || MinTriggerStacks < 0 || MinTriggerStacks > MaxStacks
                || !(FixedMoveSpeed >= 0f && FixedMoveSpeed <= 10000f)
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad lightning fast modifier.");
        }
    }

    /// <summary>Vespa Mang (望) self-buff: glowing rings of light on the active weapon granting +1 attack LVL per stack on abilities (not shields or items; and Agility with Mang mastery).</summary>
    public sealed class MangModifier : Modifier
    {
        public int Stacks { get; internal set; } = 1;
        public float AgilityBonusAmount { get; internal set; }

        public override bool InfiniteDuration => true;
        public override float AgilityBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : AgilityBonusAmount;
        public override int CombatLevelBonus => Parent != null && Parent.ArePassivesDisabled ? 0 : Stacks;
        public override int DefenseLevelBonus => 0;
        public override bool CombatLevelAppliesToItems => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static MangModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MangModifier mang) return mang;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(AgilityBonusAmount);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            AgilityBonusAmount = r.ReadSingle();
            if (Stacks < 0 || Stacks > 10 || !(AgilityBonusAmount >= 0f && AgilityBonusAmount <= 1000f))
                throw new InvalidDataException("Bad mang modifier.");
        }
    }

    /// <summary>
    /// Vespa Crabro Shin (心) buff: granted at 1000 Shin charge; grants incoming damage reduction,
    /// flat move speed bonus, optional +1 shield combat level on shields (Hwando talent), optional all-damage barrier (Protection of heart),
    /// and pairs with the first Mang stack.
    /// </summary>
    public sealed class ShinModifier : Modifier
    {
        public float DamageReductionPercent { get; internal set; } = 10f;
        public float MoveSpeedFlatBonus { get; internal set; } = 50f;
        public int ShieldLevelBonus { get; internal set; } = 0;
        public float Barrier { get; internal set; }
        public float BarrierMax { get; internal set; }

        public int EffectiveShieldLevelBonus => Parent != null && Parent.ArePassivesDisabled ? 0 : ShieldLevelBonus;
        public override bool InfiniteDuration => true;
        public override float MoveSpeedBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : MoveSpeedFlatBonus;
        public override float IncomingDamageReductionPercent => Parent != null && Parent.ArePassivesDisabled ? 0f : DamageReductionPercent;
        public override float BarrierAmount => Parent != null && Parent.ArePassivesDisabled ? 0f : Barrier;
        public override float BarrierMaxAmount => Parent != null && Parent.ArePassivesDisabled ? 0f : BarrierMax;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override float AbsorbBarrier(float amount)
        {
            if ((Parent != null && Parent.ArePassivesDisabled) || !(amount > 0f) || !(Barrier > 0f)) return 0f;
            float absorbed = Math.Min(Barrier, amount);
            Barrier = Math.Max(0f, Barrier - absorbed);
            if (Barrier <= 1e-4f) Barrier = 0f;
            return absorbed;
        }

        public static ShinModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is ShinModifier shin) return shin;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamageReductionPercent);
            w.Write(MoveSpeedFlatBonus);
            w.Write(ShieldLevelBonus);
            w.Write(Barrier);
            w.Write(BarrierMax);
        }

        internal override void Read(BinaryReader r)
        {
            DamageReductionPercent = r.ReadSingle();
            MoveSpeedFlatBonus = r.ReadSingle();
            ShieldLevelBonus = r.ReadInt32();
            Barrier = r.ReadSingle();
            BarrierMax = r.ReadSingle();
            if (!(DamageReductionPercent >= 0f && DamageReductionPercent <= 90f)
                || !(MoveSpeedFlatBonus >= 0f && MoveSpeedFlatBonus <= 2000f)
                || ShieldLevelBonus < 0 || ShieldLevelBonus > 5
                || !(Barrier >= 0f && Barrier <= 100000f)
                || !(BarrierMax >= 0f && BarrierMax <= 100000f)
                || Barrier > BarrierMax + 1e-3f)
                throw new InvalidDataException("Bad shin modifier.");
        }
    }
}
