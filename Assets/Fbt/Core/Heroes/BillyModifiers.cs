using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Billy Q/W quick-turn buff (+300% turn rate for 1.5 s; dispellable).</summary>
    public sealed class BillyQuickTurnModifier : Modifier
    {
        public float TurnPercent { get; internal set; } = 300f;
        public float TotalDuration { get; internal set; } = 1.5f;
        public override float TurnRatePercent => TurnPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static BillyQuickTurnModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyQuickTurnModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(TurnPercent); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            TurnPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(TurnPercent >= 0f && TurnPercent <= 1000f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy quick turn modifier.");
        }
    }

    /// <summary>Billy E Skedaddle post-dash buff (+600 Q/W range, +600 vision, +10 AGI (+20 with Steady Aim) for 3 s (4.5 s with Steady Aim); undispellable).</summary>
    public sealed class BillySkedaddleBuffModifier : Modifier
    {
        public float BonusAgi { get; internal set; } = 10f;
        public float BonusVision { get; internal set; } = 600f;
        public float BonusRange { get; internal set; } = 600f;
        public float TotalDuration { get; internal set; } = 3f;
        public override float AgilityBonus => BonusAgi;
        public override float VisionRadiusBonus => BonusVision;

        public static BillySkedaddleBuffModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillySkedaddleBuffModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(BonusAgi);
            w.Write(BonusVision);
            w.Write(BonusRange);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            BonusAgi = r.ReadSingle();
            BonusVision = r.ReadSingle();
            BonusRange = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(BonusAgi >= 0f && BonusAgi <= 500f) || !(BonusVision >= 0f && BonusVision <= 5000f)
                || !(BonusRange >= 0f && BonusRange <= 5000f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy skedaddle buff modifier.");
        }
    }

    /// <summary>Billy W pellet stacking slow (-8% MS per stack, up to 6 stacks, 2 s; dispellable).</summary>
    public sealed class BillyTripleShotSlowModifier : Modifier
    {
        public int Stacks { get; internal set; } = 1;
        public int MaxStacks { get; internal set; } = 6;
        public float SlowPerStack { get; internal set; } = 8f;
        public float TotalDuration { get; internal set; } = 2f;
        public override float MoveSpeedPercent => -Stacks * SlowPerStack;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BillyTripleShotSlowModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyTripleShotSlowModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(Stacks, 1, 255));
            w.Write((byte)Math.Clamp(MaxStacks, 1, 255));
            w.Write(SlowPerStack);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadByte();
            MaxStacks = r.ReadByte();
            SlowPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (Stacks < 1 || MaxStacks < 1 || Stacks > MaxStacks
                || !(SlowPerStack >= 0f && SlowPerStack <= 100f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy triple shot slow modifier.");
        }
    }

    /// <summary>Billy W+D Dimensional Lock (blocks blinks and teleport seals for 1 s; dispellable).</summary>
    public sealed class BillyDimensionalLockModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1f;
        public override bool DisablesTeleport => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BillyDimensionalLockModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyDimensionalLockModifier l) return l;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);
        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy dimensional lock modifier.");
        }
    }

    /// <summary>Billy R+D Highnoon slow (-30% MS for 3 s; dispellable).</summary>
    public sealed class BillyHighnoonSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 30f;
        public float TotalDuration { get; internal set; } = 3f;
        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BillyHighnoonSlowModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyHighnoonSlowModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(SlowPercent); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 100f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy highnoon slow modifier.");
        }
    }

    /// <summary>Billy T Thunderer mark (-7.5% magic resistance per bullet hole stack, fog reveal, 1..3 bullet holes; undispellable).</summary>
    public sealed class BillyThundererMarkModifier : Modifier
    {
        public float MrReductionPct { get; internal set; } = 7.5f;
        public float TotalDuration { get; internal set; } = 3f;
        public byte Holes { get; internal set; } = 1;
        public override float MagicResistanceBonus => -MrReductionPct * Holes / 100f;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => Caster != null && Caster.Team == viewerTeam;
        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) => Caster != null && Caster.Team == viewerTeam;

        public static BillyThundererMarkModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyThundererMarkModifier m2) return m2;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MrReductionPct);
            w.Write(TotalDuration);
            w.Write(Holes);
        }

        internal override void Read(BinaryReader r)
        {
            MrReductionPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            Holes = r.ReadByte();
            if (!(MrReductionPct >= 0f && MrReductionPct <= 100f) || !(TotalDuration > 0f && TotalDuration <= 30f)
                || Holes < 1 || Holes > 3)
                throw new InvalidDataException("Bad Billy thunderer mark modifier.");
        }
    }

    /// <summary>Billy T Thunderer heavy slow (-100% MS for 3 s; dispellable).</summary>
    public sealed class BillyThundererSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 100f;
        public float TotalDuration { get; internal set; } = 3f;
        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BillyThundererSlowModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyThundererSlowModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(SlowPercent); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 100f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy thunderer slow modifier.");
        }
    }

    /// <summary>Billy Yellow 2 (Art of Escape) empowered-E vision cap (limits victim vision to 200 u for 1.5 s; dispellable).</summary>
    public sealed class BillyEscapeBlindModifier : Modifier
    {
        public float VisionCap { get; internal set; } = BillyTalents.EscapeArtVisionCap;
        public float TotalDuration { get; internal set; } = BillyTalents.EscapeArtBlindDuration;
        public override float VisionRadiusCap => VisionCap;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BillyEscapeBlindModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyEscapeBlindModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(VisionCap);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            VisionCap = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(VisionCap >= 0f && VisionCap <= 5000f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy escape blind modifier.");
        }
    }

    /// <summary>
    /// Billy Yellow 4 (Wanted) bounty claim reward on Billy and nearby allies:
    /// 500 all-damage barrier + +30% Move Speed for 10 s (dispellable; MS persists full duration after barrier breaks).
    /// </summary>
    public sealed class BillyWantedRewardModifier : Modifier
    {
        public float CurrentBarrier { get; internal set; } = BillyTalents.WantedBarrierAmount;
        public float MaxBarrier { get; internal set; } = BillyTalents.WantedBarrierAmount;
        public float MoveSpeedPct { get; internal set; } = BillyTalents.WantedMoveSpeedPct;
        public float TotalDuration { get; internal set; } = BillyTalents.WantedRewardDuration;

        public override float BarrierAmount => CurrentBarrier;
        public override float BarrierMaxAmount => MaxBarrier;
        public override float MoveSpeedPercent => MoveSpeedPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override float AbsorbBarrier(float amount)
        {
            if (!(amount > 0f) || !(CurrentBarrier > 0f)) return 0f;
            float absorbed = Math.Min(CurrentBarrier, amount);
            CurrentBarrier = Math.Max(0f, CurrentBarrier - absorbed);
            return absorbed;
        }

        public static BillyWantedRewardModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyWantedRewardModifier r) return r;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(CurrentBarrier);
            w.Write(MaxBarrier);
            w.Write(MoveSpeedPct);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            CurrentBarrier = r.ReadSingle();
            MaxBarrier = r.ReadSingle();
            MoveSpeedPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(CurrentBarrier >= 0f && CurrentBarrier <= 50000f)
                || !(MaxBarrier >= 0f && MaxBarrier <= 50000f)
                || !(MoveSpeedPct >= 0f && MoveSpeedPct <= 200f)
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Billy wanted reward modifier.");
        }
    }

    /// <summary>
    /// Billy Yellow 1 (Stash) Reload haste buff: sets move speed to 600 with move-speed slow immunity
    /// for 2 s (does not block time slows; dispellable).
    /// </summary>
    public sealed class BillyStashHasteModifier : Modifier
    {
        public float MoveSpeed { get; internal set; } = BillyTalents.StashHasteMoveSpeed;
        public float TotalDuration { get; internal set; } = BillyTalents.StashHasteDuration;

        public override float MoveSpeedAbsolute => MoveSpeed;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static BillyStashHasteModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BillyStashHasteModifier h) return h;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSpeed);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            MoveSpeed = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(MoveSpeed >= 0f && MoveSpeed <= 2000f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Billy stash haste modifier.");
        }
    }
}
