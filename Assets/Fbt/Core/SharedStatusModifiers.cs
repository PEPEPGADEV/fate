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
        public const float DefaultReverbDamageAmpPerStack = 2f;

        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 10;
        public float TotalDuration { get; internal set; } = 9f;
        public float StunPerStack { get; internal set; } = 0.2f;
        public TremorFlavor Flavors { get; internal set; }
        public float ReverbAmpPerStack { get; internal set; }
        public int HemorrhageSourceId { get; internal set; } = -1;
        public int ReverbSourceId { get; internal set; } = -1;
        public int ScorchSourceId { get; internal set; } = -1;

        public override float IncomingDamageAmpPercent
        {
            get
            {
                if (Stacks <= 0) return 0f;
                bool hasReverb = Flavors.HasFlag(TremorFlavor.Reverb);
                if (!hasReverb && Caster != null)
                {
                    for (int i = 0; i < Caster.abilities.Count; i++)
                    {
                        if (Caster.abilities[i] is ITremorBurstListener listener
                            && (listener.ContributeTremorBurstFlavors(Caster) & TremorFlavor.Reverb) != 0)
                        {
                            hasReverb = true;
                            break;
                        }
                    }
                }
                if (!hasReverb) return 0f;
                float perStack = ReverbAmpPerStack > 0f ? ReverbAmpPerStack : DefaultReverbDamageAmpPerStack;
                return Math.Min(Stacks, MaxStacks) * perStack;
            }
        }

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

    /// <summary>Shared Mang (望) self-buff: glowing rings of light on the active weapon granting +1 attack LVL per stack on abilities (not shields or items; plus optional Agility).</summary>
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
}
