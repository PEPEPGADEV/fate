using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Stacking debuff applied by <see cref="LiShuwenD"/> on every skill damage tick dealt:
    /// reduces Strength, Agility, Intelligence and Magic Resistance per stack by default, or slows
    /// move speed and turn rate per stack under <see cref="LiShuwenTalents.LethalShadow"/> (Red #1).
    /// </summary>
    public sealed class LiShuwenShredModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 50;
        public float StatReductionPerStack { get; internal set; } = 1f;
        public float MagicResistReductionPerStack { get; internal set; } = 0.0025f;
        public float MoveSpeedSlowPercentPerStack { get; internal set; }
        public float TurnRateSlowPercentPerStack { get; internal set; }
        public float MaxMoveSpeedSlowPercent { get; internal set; } = 75f;
        public float MaxTurnRateSlowPercent { get; internal set; } = 80f;
        public float DamageAmpPercentPerStack { get; internal set; }
        public float StackRemainder { get; internal set; }
        public float TotalDuration { get; internal set; } = 10f;

        public float TotalStatReduction => Stacks * StatReductionPerStack;
        public float TotalMagicResistReduction => Stacks * MagicResistReductionPerStack;
        public float TotalMoveSpeedSlowPercent => Math.Min(MaxMoveSpeedSlowPercent, Stacks * MoveSpeedSlowPercentPerStack);
        public float TotalTurnRateSlowPercent => Math.Min(MaxTurnRateSlowPercent, Stacks * TurnRateSlowPercentPerStack);
        public float TotalDamageAmpPercent => Stacks * DamageAmpPercentPerStack;

        public override float StrengthBonus => -TotalStatReduction;
        public override float AgilityBonus => -TotalStatReduction;
        public override float IntelligenceBonus => -TotalStatReduction;
        public override float MagicResistanceBonus => -TotalMagicResistReduction;
        public override float MoveSpeedPercent => -TotalMoveSpeedSlowPercent;
        public override float TurnRatePercent => -TotalTurnRateSlowPercent;
        public override float IncomingDamageAmpPercent => TotalDamageAmpPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LiShuwenShredModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenShredModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(StatReductionPerStack);
            w.Write(MagicResistReductionPerStack);
            w.Write(MoveSpeedSlowPercentPerStack);
            w.Write(TurnRateSlowPercentPerStack);
            w.Write(MaxMoveSpeedSlowPercent);
            w.Write(MaxTurnRateSlowPercent);
            w.Write(DamageAmpPercentPerStack);
            w.Write(StackRemainder);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            StatReductionPerStack = r.ReadSingle();
            MagicResistReductionPerStack = r.ReadSingle();
            MoveSpeedSlowPercentPerStack = r.ReadSingle();
            TurnRateSlowPercentPerStack = r.ReadSingle();
            MaxMoveSpeedSlowPercent = r.ReadSingle();
            MaxTurnRateSlowPercent = r.ReadSingle();
            DamageAmpPercentPerStack = r.ReadSingle();
            StackRemainder = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (Stacks < 0 || Stacks > 200 || MaxStacks <= 0 || MaxStacks > 200
                || !(StatReductionPerStack >= 0f && StatReductionPerStack <= 100f)
                || !(MagicResistReductionPerStack >= 0f && MagicResistReductionPerStack <= 1f)
                || !(MoveSpeedSlowPercentPerStack >= 0f && MoveSpeedSlowPercentPerStack <= 100f)
                || !(TurnRateSlowPercentPerStack >= 0f && TurnRateSlowPercentPerStack <= 100f)
                || !(MaxMoveSpeedSlowPercent >= 0f && MaxMoveSpeedSlowPercent <= 100f)
                || !(MaxTurnRateSlowPercent >= 0f && MaxTurnRateSlowPercent <= 100f)
                || !(DamageAmpPercentPerStack >= 0f && DamageAmpPercentPerStack <= 100f)
                || !(StackRemainder >= 0f && StackRemainder <= 1.01f)
                || !(TotalDuration > 0f && TotalDuration <= 120f))
                throw new InvalidDataException("Bad LiShuwenShred modifier.");
        }
    }
}
