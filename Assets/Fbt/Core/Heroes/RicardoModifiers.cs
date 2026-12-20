using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Mark of Vengeance on an enemy hero who triggered a passive stack gain on Ricardo.
    /// Does not stack by default (MaxStacks = 1); with The Middle stacks up to 3, and the
    /// previous round's top damage dealer to Ricardo starts with 3 permanent marks until consumed.
    /// </summary>
    public sealed class RicardoVendettaModifier : Modifier
    {
        public int Stacks { get; internal set; } = 1;
        public int MaxStacks { get; internal set; } = 1;
        public float TotalDuration { get; internal set; } = 10f;
        public bool PermanentUntilConsumed { get; internal set; }

        public override bool InfiniteDuration => PermanentUntilConsumed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override bool TryGetOverheadBadge(out string prefix, out int count, out int max)
        {
            if (Stacks > 0 && MaxStacks > 1)
            {
                prefix = "МЕТКА";
                count = Stacks;
                max = MaxStacks;
                return true;
            }
            prefix = null;
            count = 0;
            max = 0;
            return false;
        }

        public static RicardoVendettaModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoVendettaModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(TotalDuration);
            w.Write(PermanentUntilConsumed);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            PermanentUntilConsumed = r.ReadBoolean();
            if (Stacks < 0 || Stacks > 10 || MaxStacks < 1 || MaxStacks > 10
                || !(TotalDuration >= 0f && TotalDuration <= 180f))
                throw new InvalidDataException("Bad Ricardo vendetta modifier.");
        }
    }

    /// <summary>
    /// Legacy bleed modifier retained for append-only <see cref="ModifierTypes"/> snapshot index stability.
    /// Ricardo now applies shared <see cref="VespaBleedModifier"/> (Strength-scaled).
    /// </summary>
    public sealed class RicardoBleedModifier : Modifier
    {
        public int Charges { get; internal set; } = 5;
        public int MaxCharges { get; internal set; } = 5;
        public float TotalDuration { get; internal set; } = 10f;
        public float TickInterval { get; internal set; } = 5f;
        public float TickTimer { get; internal set; } = 5f;
        public float DamageMultiplier { get; internal set; } = 0.55f;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static RicardoBleedModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoBleedModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Charges);
            w.Write(MaxCharges);
            w.Write(TotalDuration);
            w.Write(TickInterval);
            w.Write(TickTimer);
            w.Write(DamageMultiplier);
        }

        internal override void Read(BinaryReader r)
        {
            Charges = r.ReadInt32();
            MaxCharges = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            TickInterval = r.ReadSingle();
            TickTimer = r.ReadSingle();
            DamageMultiplier = r.ReadSingle();
            if (Charges < 0 || Charges > 20 || MaxCharges < 1 || MaxCharges > 20
                || !(TotalDuration > 0f && TotalDuration <= 120f)
                || !(TickInterval > 0f && TickInterval <= 60f)
                || !(TickTimer >= 0f && TickTimer <= 60f)
                || !(DamageMultiplier >= 0f && DamageMultiplier <= 10f))
                throw new InvalidDataException("Bad Ricardo bleed modifier.");
        }
    }

    /// <summary>
    /// Legacy soundtrack buff retained for append-only <see cref="ModifierTypes"/> snapshot index stability.
    /// </summary>
    public sealed class RicardoSoundtrackModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 30f;
        public float StrengthAdd { get; internal set; } = 15f;
        public float RegenAdd { get; internal set; } = 25f;
        public float MoveSpeedAdd { get; internal set; } = 95f;
        public float MoveSpeedCapValue { get; internal set; } = 520f;

        public override float StrengthBonus => StrengthAdd;
        public override float MoveSpeedBonus => MoveSpeedAdd;
        public override float MoveSpeedCap => MoveSpeedCapValue;

        public static RicardoSoundtrackModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoSoundtrackModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim.IsAuthority && unit != null && unit.IsAlive && RegenAdd > 0f && dt > 0f)
                sim.Heal(unit, RegenAdd * dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(StrengthAdd);
            w.Write(RegenAdd);
            w.Write(MoveSpeedAdd);
            w.Write(MoveSpeedCapValue);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            StrengthAdd = r.ReadSingle();
            RegenAdd = r.ReadSingle();
            MoveSpeedAdd = r.ReadSingle();
            MoveSpeedCapValue = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 180f)
                || !(StrengthAdd >= 0f && StrengthAdd <= 200f)
                || !(RegenAdd >= 0f && RegenAdd <= 500f)
                || !(MoveSpeedAdd >= 0f && MoveSpeedAdd <= 1000f)
                || !(MoveSpeedCapValue >= 0f && MoveSpeedCapValue <= 2000f))
                throw new InvalidDataException("Bad Ricardo soundtrack modifier.");
        }
    }

    /// <summary>F Guard all-damage barrier (scales with missing health).</summary>
    public sealed class RicardoBarrierModifier : Modifier
    {
        public float CurrentAmount { get; internal set; }
        public float MaxAmount { get; internal set; }
        public float TotalDuration { get; internal set; } = 3f;

        public override float BarrierAmount => CurrentAmount;
        public override float BarrierMaxAmount => MaxAmount;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override float AbsorbBarrier(float amount)
        {
            if (!(amount > 0f) || !(CurrentAmount > 0f)) return 0f;
            float absorbed = Math.Min(amount, CurrentAmount);
            CurrentAmount = Math.Max(0f, CurrentAmount - absorbed);
            return absorbed;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (CurrentAmount <= 1e-4f) return true;
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        public static RicardoBarrierModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoBarrierModifier m) return m;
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
            if (!(CurrentAmount >= 0f && CurrentAmount <= 100000f)
                || !(MaxAmount >= 0f && MaxAmount <= 100000f)
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Ricardo barrier modifier.");
        }
    }

    /// <summary>W finisher move-speed slow debuff.</summary>
    public sealed class RicardoSlowModifier : Modifier
    {
        public float SlowPct { get; internal set; } = 30f;
        public float TotalDuration { get; internal set; } = 2f;

        public override float MoveSpeedPercent => -SlowPct;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static RicardoSlowModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoSlowModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPct);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPct >= 0f && SlowPct <= 95f) || !(TotalDuration > 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Ricardo slow modifier.");
        }
    }

    /// <summary>
    /// Grab-hold, combo-pin, and F counter lock used during R sky-carry, F/E/T counter delivery, and G sequence.
    /// During G (<see cref="AllowSupportTeleport"/> = false), the caught victim cannot move, cast, dispel,
    /// or escape via Master W seal or teleports until impact; when <see cref="AllowKnockback"/> is true
    /// (in-flight G throw), knockback may move the victim while stuns/action-block/teleport-lock stay enforced.
    /// During R and F/E/T counter lock (<see cref="AllowSupportTeleport"/> = true), the victim remains stunned
    /// and action-blocked (with external knockbacks blocked by the owning ability), but may escape via Master W seal.
    /// </summary>
    public sealed class RicardoGrabHoldModifier : Modifier
    {
        public bool AllowKnockback { get; internal set; }
        public bool AllowSupportTeleport { get; internal set; }

        public override bool Stuns => true;
        public override bool Anchors => !AllowKnockback && !AllowSupportTeleport;
        public override bool BlocksActions => true;
        public override bool DisablesTeleport => !AllowSupportTeleport;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static RicardoGrabHoldModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoGrabHoldModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Caster == null || !Caster.IsAlive || !RicardoR.CanCarry(unit)) return true;
            // The hold/counter-lock ends on Ricardo's impact or cancellation, even when the victim's clock is faster.
            var combo = RicardoCombo.Of(Caster);
            var carry = RicardoR.Of(Caster);
            var counterF = RicardoF.Of(Caster);
            var counterE = RicardoE.Of(Caster);
            var counterT = RicardoT.Of(Caster);
            bool held = (combo != null && combo.Protected && combo.VictimId == unit.Id)
                || (carry != null && carry.Carrying && carry.VictimId == unit.Id)
                || (counterF != null && counterF.IsCounterLocking(unit.Id))
                || (counterE != null && counterE.IsCounterLocking(unit.Id))
                || (counterT != null && counterT.IsCounterLocking(unit.Id));
            if (!held) return true;
            Remaining = Math.Max(Simulation.TickDt, Remaining - Simulation.TickDt * Caster.TimeScale);
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(AllowKnockback);
            w.Write(AllowSupportTeleport);
        }

        internal override void Read(BinaryReader r)
        {
            AllowKnockback = r.ReadBoolean();
            AllowSupportTeleport = r.ReadBoolean();
        }
    }

    /// <summary>
    /// Red talent "The Family" active D ("БРАТАААН!") watch buff on an allied hero.
    /// On enemy damage, Ricardo teleports in, pushes the ally toward his previous position,
    /// and takes the damage instead (activating counter F if Ricardo has 10 stacks).
    /// </summary>
    public sealed class RicardoFamilyGuardModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = RicardoTalents.TheFamilyGuardDuration;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static RicardoFamilyGuardModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoFamilyGuardModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Ricardo family guard modifier.");
        }
    }

    /// <summary>
    /// Red talent "The Middle" active D ("Tatoos Overload") buff on Ricardo:
    /// Raises magic resistance and doubles cooldown recovery until <see cref="RicardoTattooCrashModifier"/> starts.
    /// </summary>
    public sealed class RicardoTattooOverloadModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = RicardoTalents.TheMiddleOverloadDuration;
        public float MagicResistAdd { get; internal set; } = RicardoTalents.TheMiddleOverloadMrBonus;
        public float CooldownRate { get; internal set; } = RicardoTalents.TheMiddleOverloadCdRate;

        public override float MagicResistanceBonus => MagicResistAdd;
        public override float CooldownTickRateMultiplier => CooldownRate;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static RicardoTattooOverloadModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoTattooOverloadModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            bool expired = base.StepModifier(sim, unit, dt, ref syncTime);
            if (expired && sim.IsAuthority && unit != null && unit.IsAlive)
            {
                var crash = sim.ApplyModifier<RicardoTattooCrashModifier>(unit, unit, RicardoTalents.TheMiddleCrashDuration);
                if (crash != null) crash.TotalDuration = RicardoTalents.TheMiddleCrashDuration;
                var d = RicardoD.Of(unit);
                if (d != null) d.EmitTattooCrashCue(sim, unit);
            }
            return expired;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(MagicResistAdd);
            w.Write(CooldownRate);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            MagicResistAdd = r.ReadSingle();
            CooldownRate = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f)
                || !(MagicResistAdd >= 0f && MagicResistAdd <= 1f)
                || !(CooldownRate >= 0.1f && CooldownRate <= 10f))
                throw new InvalidDataException("Bad Ricardo tattoo overload modifier.");
        }
    }

    /// <summary>
    /// Post-overload crash debuff from "Tatoos Overload": -20 all stats, -30% MR, -50 Move Speed (25 s).
    /// </summary>
    public sealed class RicardoTattooCrashModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = RicardoTalents.TheMiddleCrashDuration;

        public override float StrengthBonus => RicardoTalents.TheMiddleCrashAllStats;
        public override float AgilityBonus => RicardoTalents.TheMiddleCrashAllStats;
        public override float IntelligenceBonus => RicardoTalents.TheMiddleCrashAllStats;
        public override float MagicResistanceBonus => RicardoTalents.TheMiddleCrashMr;
        public override float MoveSpeedBonus => RicardoTalents.TheMiddleCrashMs;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static RicardoTattooCrashModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoTattooCrashModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Ricardo tattoo crash modifier.");
        }
    }

    /// <summary>
    /// Yellow talent "Strict Rules" violation penalty (30s, undispellable):
    /// -15 all stats, -15% MR, optional fog reveal, and optional non-removable Mark of Vengeance with 10 s A-blink CD (enemies only).
    /// </summary>
    public sealed class RicardoStrictRulePenaltyModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = RicardoTalents.StrictRulePenaltyDuration;
        public bool HasStrictMark { get; internal set; }
        public bool RevealsToEnemies { get; internal set; }
        public float BlinkCooldownRemaining { get; internal set; }
        public bool BlinkAvailable => HasStrictMark && BlinkCooldownRemaining <= 1e-4f;

        public override float StrengthBonus => RicardoTalents.StrictRulePenaltyAllStats;
        public override float AgilityBonus => RicardoTalents.StrictRulePenaltyAllStats;
        public override float IntelligenceBonus => RicardoTalents.StrictRulePenaltyAllStats;
        public override float MagicResistanceBonus => RicardoTalents.StrictRulePenaltyMr;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            RevealsToEnemies && Parent != null && viewerTeam != Parent.Team;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (BlinkCooldownRemaining > 0f)
                BlinkCooldownRemaining = Math.Max(0f, BlinkCooldownRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        public static RicardoStrictRulePenaltyModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RicardoStrictRulePenaltyModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(HasStrictMark);
            w.Write(RevealsToEnemies);
            w.Write(BlinkCooldownRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            HasStrictMark = r.ReadBoolean();
            RevealsToEnemies = r.ReadBoolean();
            BlinkCooldownRemaining = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f)
                || !(BlinkCooldownRemaining >= 0f && BlinkCooldownRemaining <= 60f))
                throw new InvalidDataException("Bad Ricardo strict rule penalty modifier.");
        }
    }
}
