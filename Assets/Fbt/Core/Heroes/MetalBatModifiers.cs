using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Continuous Fighting Spirit aura synced by <see cref="MetalBatD"/> (flat MS, slight outgoing damage %, optional spin haste, and incoming DR with Red 1 Unbroken Spirit; never grants Combat LVL).</summary>
    public sealed class MetalBatSpiritAuraModifier : Modifier
    {
        public float OutgoingDamagePct { get; internal set; }
        public float MoveSpeedAdd { get; internal set; }
        public float MoveSpeedPctAdd { get; internal set; }
        public float IncomingDrPct { get; internal set; }

        public override bool InfiniteDuration => true;
        public override float OutgoingDamagePercent => Parent != null && Parent.ArePassivesDisabled ? 0f : OutgoingDamagePct;
        public override float MoveSpeedBonus => Parent != null && Parent.ArePassivesDisabled ? 0f : MoveSpeedAdd;
        public override float MoveSpeedPercent => MoveSpeedPctAdd;
        public override float IncomingDamageReductionPercent => Parent != null && Parent.ArePassivesDisabled ? 0f : IncomingDrPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static MetalBatSpiritAuraModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatSpiritAuraModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(OutgoingDamagePct);
            w.Write(MoveSpeedAdd);
            w.Write(MoveSpeedPctAdd);
            w.Write(IncomingDrPct);
        }

        internal override void Read(BinaryReader r)
        {
            OutgoingDamagePct = r.ReadSingle();
            MoveSpeedAdd = r.ReadSingle();
            MoveSpeedPctAdd = r.ReadSingle();
            IncomingDrPct = r.ReadSingle();
            if (!(OutgoingDamagePct >= 0f && OutgoingDamagePct <= 300f)
                || !(MoveSpeedAdd >= 0f && MoveSpeedAdd <= 1500f)
                || !(MoveSpeedPctAdd >= -95f && MoveSpeedPctAdd <= 200f)
                || !(IncomingDrPct >= 0f && IncomingDrPct <= 90f))
                throw new InvalidDataException("Bad Metal Bat spirit aura modifier.");
        }
    }

    /// <summary>
    /// Red 1 (Unbroken Spirit / «Несломленный дух») undying immortality window:
    /// Keeps Metal Bat alive at 1 HP as long as Fighting Spirit &gt; 0, draining 20 Spirit/s during [0..5 s]
    /// and 40 Spirit/s after 5 s; guaranteed death once Spirit reaches 0 or after 10 s total.
    /// </summary>
    public sealed class MetalBatUndyingModifier : Modifier
    {
        public float Elapsed { get; internal set; }
        public float MaxDuration { get; internal set; } = MetalBatTalents.UnbrokenUndyingMaxDuration;

        public override bool PreventsLethalDamage => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static MetalBatUndyingModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatUndyingModifier u) return u;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Elapsed += dt;
            Remaining = Math.Max(0f, MaxDuration - Elapsed);
            var d = MetalBatD.Of(unit);
            float drainRate = Elapsed >= MetalBatTalents.UnbrokenUndyingEscalationTime
                ? MetalBatTalents.UnbrokenUndyingDrainLate
                : MetalBatTalents.UnbrokenUndyingDrainEarly;
            if (d != null)
            {
                d.Spirit = Math.Max(0f, d.Spirit - drainRate * dt);
                d.OutOfCombatElapsed = 0f;
            }
            bool outOfSpirit = d == null || d.Spirit <= 1e-4f;
            bool timedOut = Elapsed >= MaxDuration - 1e-4f;
            if (outOfSpirit || timedOut)
            {
                if (sim.IsAuthority && unit != null && unit.IsAlive)
                {
                    unit.modifiers.Remove(this);
                    sim.ForceKill(unit);
                }
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Elapsed);
            w.Write(MaxDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Elapsed = r.ReadSingle();
            MaxDuration = r.ReadSingle();
            if (!(Elapsed >= 0f && Elapsed <= 30f) || !(MaxDuration > 0f && MaxDuration <= 30f))
                throw new InvalidDataException("Bad Metal Bat undying modifier.");
        }
    }

    /// <summary>Immobilizes and anchors the captured victim during Metal Bat's Grand Slam combo.</summary>
    public sealed class MetalBatComboHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool Anchors => true;
        public override bool BlocksActions => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static MetalBatComboHoldModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatComboHoldModifier h) return h;
            return null;
        }

        internal override void Write(BinaryWriter w) { }
        internal override void Read(BinaryReader r) { }
    }

    /// <summary>
    /// Yellow 2 (Heavy Ball / «Тяжёлый мяч») airborne suspension on an enemy hero:
    /// floats them up along <see cref="DynamicMapProp.ComputeFloatArcHeight"/> so Q can bat them like an object
    /// (+1 LVL, 960 u sweeping bowling knockback carrying every collided enemy forward together).
    /// </summary>
    public sealed class MetalBatLaunchedModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = MetalBatTalents.HeavyBallLaunchDuration;
        public float PeakHeight { get; internal set; } = MetalBatTalents.HeavyBallPeakHeight;

        public override bool Stuns => true;
        public override float VerticalOffset =>
            TotalDuration > 1e-4f
                ? DynamicMapProp.ComputeFloatArcHeight(Math.Clamp(1f - Remaining / TotalDuration, 0f, 1f), PeakHeight)
                : 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs && strong;

        public static MetalBatLaunchedModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatLaunchedModifier l) return l;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(PeakHeight);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            PeakHeight = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 15f) || !(PeakHeight >= 0f && PeakHeight <= 1000f))
                throw new InvalidDataException("Bad Metal Bat launched modifier.");
        }
    }

    /// <summary>White 1 (Tempered Bat) wall-slam debuff: -20% Move Speed and -30% incoming healing for 4.0 s.</summary>
    public sealed class MetalBatCrippledModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = MetalBatTalents.TemperedBatCrippleDuration;
        public float SlowPct { get; internal set; } = MetalBatTalents.TemperedBatSlowPct;
        public float HealReductionPct { get; internal set; } = MetalBatTalents.TemperedBatHealReductionPct;

        public override float MoveSpeedPercent => -SlowPct;
        public override float IncomingHealingReductionPercent => HealReductionPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static MetalBatCrippledModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatCrippledModifier c) return c;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPct);
            w.Write(HealReductionPct);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPct = r.ReadSingle();
            HealReductionPct = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 20f) || !(SlowPct >= 0f && SlowPct <= 95f)
                || !(HealReductionPct >= 0f && HealReductionPct <= 100f))
                throw new InvalidDataException("Bad Metal Bat crippled modifier.");
        }
    }

    /// <summary>White 4 (Reckless Charge) temporary all-damage barrier granted on E hit or object launch.</summary>
    public sealed class MetalBatBarrierModifier : Modifier
    {
        public float CurrentAmount { get; internal set; }
        public float MaxAmount { get; internal set; }
        public float TotalDuration { get; internal set; } = MetalBatTalents.RecklessChargeBarrierDuration;

        public override float BarrierAmount => CurrentAmount;
        public override float BarrierMaxAmount => MaxAmount;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override float AbsorbBarrier(float amount)
        {
            if (!(amount > 0f) || !(CurrentAmount > 0f)) return 0f;
            float absorbed = Math.Min(CurrentAmount, amount);
            CurrentAmount = Math.Max(0f, CurrentAmount - absorbed);
            if (CurrentAmount <= 1e-4f) Remaining = 0f;
            return absorbed;
        }

        public static MetalBatBarrierModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatBarrierModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(CurrentAmount);
            w.Write(MaxAmount);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            CurrentAmount = r.ReadSingle();
            MaxAmount = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(CurrentAmount >= 0f && CurrentAmount <= 50000f) || !(MaxAmount >= 0f && MaxAmount <= 50000f)
                || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Metal Bat barrier modifier.");
        }
    }

    /// <summary>White 7 (Spirit Grip) brief +15% Move Speed burst after batting a projectile or street object.</summary>
    public sealed class MetalBatHasteModifier : Modifier
    {
        public float MoveSpeedPct { get; internal set; } = MetalBatTalents.SpiritGripHastePct;
        public float TotalDuration { get; internal set; } = MetalBatTalents.SpiritGripHasteDuration;

        public override float MoveSpeedPercent => MoveSpeedPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static MetalBatHasteModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MetalBatHasteModifier h) return h;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSpeedPct);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            MoveSpeedPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(MoveSpeedPct >= 0f && MoveSpeedPct <= 150f) || !(TotalDuration > 0f && TotalDuration <= 20f))
                throw new InvalidDataException("Bad Metal Bat haste modifier.");
        }
    }
}
