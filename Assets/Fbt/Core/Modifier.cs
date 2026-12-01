using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public abstract class Modifier
    {
        public Unit Parent { get; internal set; }
        public Unit Caster { get; internal set; }
        /// <summary>Simulated seconds left, on the parent's clock.</summary>
        public float Remaining { get; internal set; }
        public virtual bool Stuns => false;
        public virtual bool Silences => false;
        public virtual bool Disarms => false;
        public virtual bool DisablesPassives => false;
        public virtual bool DisablesHealing => false;
        public virtual bool BlocksActions => false;
        public virtual bool SurvivesDeath => false;
        public virtual bool InfiniteDuration => false;
        public virtual float VerticalOffset => 0f;
        public virtual float StrengthBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_STATS_AGILITY_BONUS.</summary>
        public virtual float AgilityBonus => 0f;
        public virtual float IntelligenceBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_MOVESPEED_ABSOLUTE; negative: none.</summary>
        public virtual float MoveSpeedAbsolute => -1f;
        public virtual float MoveSpeedBonus => 0f;
        // T slows movement and turning independently of action clocks.
        public virtual float MoveSpeedPercent => 0f;
        public virtual float TurnRatePercent => 0f;
        public virtual float OutgoingDamagePercent => 0f;
        public virtual float IncomingDamageReductionPercent => 0f;
        public virtual float ResourceGainPercent => 0f;
        public virtual int CombatLevelBonus => 0;
        public virtual int DefenseLevelBonus => CombatLevelBonus;

        public virtual bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal virtual void OnDispelled(Simulation sim, Unit target) { }
        internal virtual bool RemovedOnDisplace(Ability source) => false;
        /// <summary>Advances the modifier by <paramref name="dt"/>; returns true if the modifier should be removed from the parent.</summary>
        internal virtual bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (InfiniteDuration) return false;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }
        internal virtual void StepPostCooldown(Simulation sim, Unit unit) { }

        /// <summary>Extra snapshot state of the modifier type, written after the common fields.</summary>
        internal virtual void Write(BinaryWriter w) { }
        internal virtual void Read(BinaryReader r) { }
    }

    /// <summary>Blocks movement, orders and casts; interrupts the current cast or dash.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
        public long CreatedTick { get; internal set; }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w) => w.Write(CreatedTick);
        internal override void Read(BinaryReader r)
        {
            CreatedTick = r.ReadInt64();
            if (CreatedTick < 0) throw new InvalidDataException("Bad stun created tick.");
        }
    }

    /// <summary>
    /// Lua modifier_custom_invisible: enemies do not see the unit. Ends when the unit starts a cast or
    /// deals damage (<see cref="Simulation.IssueCast"/>, <see cref="Simulation.ApplyDamage"/>).
    /// </summary>
    // shortcut: no true sight (Lua modifier_truesight): nothing reveals an invisible unit.
    public sealed class InvisibleModifier : Modifier
    {
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
    }

    public enum ParryKind : byte { None, Deflect, Reflect }

    /// <summary>
    /// Lua CustomDefense (regular slot): blocks attacks of its LVL or lower arriving inside its frontal
    /// arc; a stronger one pierces and breaks it. See <see cref="Simulation.ResolveDefense"/>.
    /// </summary>
    public sealed class DefenseModifier : Modifier
    {
        /// <summary>Combat LVL 1-5 (0 means none; 6 is the unblockable top tier).</summary>
        public int Level { get; internal set; }
        /// <summary>Full arc in degrees around the facing; 360 covers every side.</summary>
        public float Angle { get; internal set; } = 360f;
        public ParryKind Parry { get; internal set; }
        /// <summary>Index of the parent's ability that gave it and hears its parries, or -1.</summary>
        public int SourceAbility { get; internal set; } = -1;
        /// <summary>Lua CustomDefense persistent slot (Guard Charm): coexists with skill defenses and does not break when pierced.</summary>
        public bool Persistent { get; internal set; }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && !Persistent;

        internal override void Write(BinaryWriter w)
        {
            w.Write(Level);
            w.Write(Angle);
            w.Write((byte)Parry);
            w.Write(SourceAbility);
            w.Write(Persistent);
        }

        internal override void Read(BinaryReader r)
        {
            Level = r.ReadInt32();
            Angle = r.ReadSingle();
            byte parry = r.ReadByte();
            SourceAbility = r.ReadInt32();
            Persistent = r.ReadBoolean();
            if (Level < 0 || Level > 6 || !(Angle > 0f && Angle <= 360f) || parry > (byte)ParryKind.Reflect
                || SourceAbility < -1 || SourceAbility >= Parent.Abilities.Count)
                throw new InvalidDataException("Bad defense modifier.");
            Parry = (ParryKind)parry;
        }
    }

    /// <summary>E Seal stat buff (+STR/AGI/INT for 10 s).</summary>
    public sealed class RecoveryStatsModifier : Modifier
    {
        public float Bonus { get; internal set; }
        public float TotalDuration { get; internal set; } = 10f;
        public override float StrengthBonus => Bonus;
        public override float AgilityBonus => Bonus;
        public override float IntelligenceBonus => Bonus;

        public static RecoveryStatsModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is RecoveryStatsModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(Bonus); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            Bonus = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(Bonus >= 0f && Bonus <= 1000f) || !(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad recovery stats modifier.");
        }
    }

    /// <summary>D Seal invulnerability + hidden healthbar on the hero (pierced by upgraded Kiritsugu F).</summary>
    public sealed class ProtectionModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static ProtectionModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is ProtectionModifier p) return p;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);
        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad protection modifier.");
        }
    }

    /// <summary>Kiritsugu Origin Bullet debuff: -99% move/turn speed, silence, disarm, and passive break.</summary>
    public sealed class KiritsuguBulletModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.5f;
        public override float MoveSpeedPercent => -99f;
        public override float TurnRatePercent => -99f;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool DisablesPassives => true;

        public static KiritsuguBulletModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is KiritsuguBulletModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);
        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad Kiritsugu bullet modifier.");
        }
    }

    /// <summary>Blocks Command Seals (and optionally Master abilities) on the affected hero.</summary>
    public sealed class RevokeModifier : Modifier
    {
        public bool BlocksMasterAbilities { get; internal set; }
        public float TotalDuration { get; internal set; } = 1.5f;

        public static RevokeModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is RevokeModifier r) return r;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(BlocksMasterAbilities); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            BlocksMasterAbilities = r.ReadBoolean();
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad revoke modifier.");
        }
    }

    /// <summary>Ilyasviel F buff: +1 Combat LVL (up to 5), outgoing damage %, and resource gain %.</summary>
    public sealed class IlyasvielBlessingModifier : Modifier
    {
        public float DamagePct { get; internal set; }
        public float GainPct { get; internal set; }
        public float TotalDuration { get; internal set; } = 30f;
        public override float OutgoingDamagePercent => DamagePct;
        public override float ResourceGainPercent => GainPct;
        public override int CombatLevelBonus => 1;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static IlyasvielBlessingModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is IlyasvielBlessingModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w) { w.Write(DamagePct); w.Write(GainPct); w.Write(TotalDuration); }
        internal override void Read(BinaryReader r)
        {
            DamagePct = r.ReadSingle();
            GainPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(DamagePct >= 0f && DamagePct <= 500f) || !(GainPct >= 0f && GainPct <= 500f)
                || !(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad Ilyasviel blessing modifier.");
        }
    }

    /// <summary>Parabolic juggle trajectory along Len's carry-dash line across up to 3 clone traps.</summary>
    public sealed class LenJuggleModifier : Modifier
    {
        public Vector2 Direction { get; internal set; } = Vector2.UnitX;
        public Vector2 StartPosition { get; internal set; }
        public float BaseHeight { get; internal set; }
        public float TotalElapsed { get; internal set; }
        public float ArcElapsed { get; internal set; }
        public int ClockOwnerId { get; internal set; } = -1;
        public float ClockScale { get; internal set; } = 1f;

        public override float VerticalOffset => CurrentHeight;
        internal override bool RemovedOnDisplace(Ability source) => !(source is LenCatDash);
        internal override void StepPostCooldown(Simulation sim, Unit unit) => Step(sim, unit);

        public float CurrentHeight
        {
            get
            {
                float u = Math.Clamp(ArcElapsed / LenCatDash.JuggleTime, 0f, 1f);
                return Math.Max(0f, BaseHeight * (1f - u) + LenCatDash.JuggleHeight * 4f * u * (1f - u));
            }
        }

        public static LenJuggleModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is LenJuggleModifier j) return j;
            return null;
        }

        internal void AddHit()
        {
            BaseHeight = CurrentHeight;
            ArcElapsed = 0f;
            Remaining = Math.Max(Remaining, LenCatDash.JuggleTime + 1f);
        }

        internal void Step(Simulation sim, Unit unit)
        {
            var owner = sim.GetUnit(ClockOwnerId) ?? unit;
            float dt = Simulation.TickDt * owner.TimeScale * ClockScale;
            TotalElapsed += dt;
            ArcElapsed += dt;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                unit.Position = Simulation.SlideStep(sim.Nav, unit.Position, Direction, LenCatDash.JuggleSpeed * dt);
            else
                unit.Position = StartPosition + Direction * (LenCatDash.JuggleSpeed * TotalElapsed);
            if (ArcElapsed >= LenCatDash.JuggleTime - 1e-4f)
                unit.modifiers.Remove(this);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Direction.X); w.Write(Direction.Y);
            w.Write(StartPosition.X); w.Write(StartPosition.Y);
            w.Write(BaseHeight);
            w.Write(TotalElapsed);
            w.Write(ArcElapsed);
            w.Write(ClockOwnerId);
            w.Write(ClockScale);
        }

        internal override void Read(BinaryReader r)
        {
            Direction = new Vector2(r.ReadSingle(), r.ReadSingle());
            StartPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            BaseHeight = r.ReadSingle();
            TotalElapsed = r.ReadSingle();
            ArcElapsed = r.ReadSingle();
            ClockOwnerId = r.ReadInt32();
            ClockScale = r.ReadSingle();
            if (!Simulation.IsFinite(Direction) || !Simulation.IsFinite(StartPosition)
                || !(BaseHeight >= 0f && BaseHeight <= 10000f)
                || !(TotalElapsed >= 0f && TotalElapsed <= 30f)
                || !(ArcElapsed >= 0f && ArcElapsed <= LenCatDash.JuggleTime + 1f)
                || ClockOwnerId < -1 || !(ClockScale > 0f && ClockScale <= 100f))
                throw new InvalidDataException("Bad Len juggle modifier.");
        }
    }

    /// <summary>Holy Grail Shard of Anti-Magic buff: rejects new stuns for 7 s without dispelling existing stuns.</summary>
    public sealed class AntiStunModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 7f;

        public static AntiStunModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is AntiStunModifier a) return a;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);
        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f) || float.IsInfinity(TotalDuration))
                throw new InvalidDataException("Bad anti-stun modifier.");
        }
    }

    /// <summary>Vanish Step (items/vanish_step.lua): optional 0.5 s fade lock, then 2 s hidden invulnerability at blinked target.</summary>
    public sealed class VanishStepModifier : Modifier
    {
        public bool Hidden { get; internal set; }
        public Vector2 TargetPoint { get; internal set; }
        public float BlinkRange { get; internal set; } = 500f;
        public float HideDelay { get; internal set; } = 0.5f;
        public float HideDuration { get; internal set; } = 2f;
        public override bool BlocksActions => true;

        public float FadeProgress => Hidden ? 1f : HideDelay > 1e-4f ? Math.Clamp(1f - Remaining / HideDelay, 0f, 1f) : 1f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (!Hidden && unit.IsStunned) return true;
            Remaining -= dt;
            if (Remaining > 1e-4f) return false;
            if (!Hidden)
            {
                sim.ActivateVanishHide(unit, this);
                return false;
            }
            return true;
        }

        public static VanishStepModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is VanishStepModifier v) return v;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Hidden);
            w.Write(TargetPoint.X);
            w.Write(TargetPoint.Y);
            w.Write(BlinkRange);
            w.Write(HideDelay);
            w.Write(HideDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Hidden = r.ReadBoolean();
            TargetPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
            BlinkRange = r.ReadSingle();
            HideDelay = r.ReadSingle();
            HideDuration = r.ReadSingle();
            if (!Simulation.IsFinite(TargetPoint) || !(BlinkRange >= 0f && BlinkRange <= 5000f)
                || !(HideDelay >= 0f && HideDelay <= 10f) || !(HideDuration > 0f && HideDuration <= 30f))
                throw new InvalidDataException("Bad vanish step modifier.");
        }
    }

    /// <summary>Reaction charm window (items/reaction_charms.lua): taking >75 raw damage triggers dispel + item reaction next frame.</summary>
    public sealed class ReactionCharmModifier : Modifier
    {
        public ItemId CharmId { get; internal set; }
        public float DamageThreshold { get; internal set; } = 75f;
        public float TotalDuration { get; internal set; } = 1f;
        public bool Triggered { get; internal set; }
        public float TriggerDelayRemaining { get; internal set; }
        public int AttackerId { get; internal set; } = -1;
        public bool StunGuardActive { get; internal set; }

        public static ReactionCharmModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is ReactionCharmModifier r) return r;
            return null;
        }

        public static bool IsStunGuarded(Unit unit) => Of(unit)?.StunGuardActive == true;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Triggered)
            {
                TriggerDelayRemaining -= Simulation.TickDt;
                if (TriggerDelayRemaining <= 1e-4f)
                {
                    unit.modifiers.Remove(this);
                    sim.ExecuteReactionCharm(unit, this);
                }
                return false;
            }
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)CharmId);
            w.Write(DamageThreshold);
            w.Write(TotalDuration);
            w.Write(Triggered);
            if (Triggered)
            {
                w.Write(TriggerDelayRemaining);
                w.Write(AttackerId);
                w.Write(StunGuardActive);
            }
        }

        internal override void Read(BinaryReader r)
        {
            byte id = r.ReadByte();
            DamageThreshold = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            Triggered = r.ReadBoolean();
            if (Triggered)
            {
                TriggerDelayRemaining = r.ReadSingle();
                AttackerId = r.ReadInt32();
                StunGuardActive = r.ReadBoolean();
            }
            else
            {
                TriggerDelayRemaining = 0f;
                AttackerId = -1;
                StunGuardActive = false;
            }
            if (id == 0 || id > (byte)ItemCatalog.MaxItemId || !(DamageThreshold >= 0f && DamageThreshold <= 10000f)
                || !(TotalDuration > 0f && TotalDuration <= 30f) || !(TriggerDelayRemaining >= 0f && TriggerDelayRemaining <= 5f)
                || AttackerId < -1)
                throw new InvalidDataException("Bad reaction charm modifier.");
            CharmId = (ItemId)id;
        }
    }

    /// <summary>Permanent Black Market Guard buff (modifier_black_market_guard): reaction charms block the triggering hit's stuns.</summary>
    public sealed class BlackMarketGuardModifier : Modifier
    {
        public override bool SurvivesDeath => true;
        public override bool InfiniteDuration => true;

        public static BlackMarketGuardModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BlackMarketGuardModifier g) return g;
            return null;
        }
    }

    /// <summary>Dante's Clock (items/dante_clock.lua): snapshots HP &amp; Zenitsu charge, revives in place on expiry unless strongly dispelled.</summary>
    public sealed class DanteClockModifier : Modifier
    {
        public float SavedHealth { get; internal set; }
        public float SavedZenitsuCharge { get; internal set; } = -1f;
        public float TotalDuration { get; internal set; } = 5f;
        public override bool SurvivesDeath => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;
        internal override void OnDispelled(Simulation sim, Unit target) => target.RoundRevivePending = false;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining > 1e-4f) return false;
            unit.modifiers.Remove(this);
            sim.FinishDanteClock(unit, this);
            return false;
        }

        public static DanteClockModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is DanteClockModifier d) return d;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SavedHealth);
            w.Write(SavedZenitsuCharge);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SavedHealth = r.ReadSingle();
            SavedZenitsuCharge = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SavedHealth >= 0f && SavedHealth <= 100000f)
                || !float.IsFinite(SavedZenitsuCharge) || SavedZenitsuCharge < -1f || SavedZenitsuCharge > 100f
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad Dante clock modifier.");
        }
    }

    /// <summary>Observer / Sentry ward lifetime and optional true sight aura (items/wards.lua).</summary>
    public sealed class WardModifier : Modifier
    {
        public float TrueSightRadius { get; internal set; }
        public float TotalDuration { get; internal set; } = 360f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining > 1e-4f) return false;
            if (sim.IsAuthority) unit.Health = 0f;
            return true;
        }

        public static WardModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is WardModifier w) return w;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TrueSightRadius);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            TrueSightRadius = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(TrueSightRadius >= 0f && TrueSightRadius <= 10000f) || !(TotalDuration > 0f && TotalDuration <= 3600f))
                throw new InvalidDataException("Bad ward modifier.");
        }
    }

    /// <summary>Vespa D passive debuff stacks; detonated by Tremor Burst into a stack-scaled stun.</summary>
    public sealed class TremorModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 10;
        public float TotalDuration { get; internal set; } = 9f;
        public float StunPerStack { get; internal set; } = 0.2f;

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
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            StunPerStack = r.ReadSingle();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(TotalDuration > 0f && TotalDuration <= 120f)
                || !(StunPerStack >= 0f && StunPerStack <= 5f))
                throw new InvalidDataException("Bad tremor modifier.");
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

    /// <summary>Vespa Mang (望) self-buff: glowing rings of light on the active weapon granting +10 Agility per stack.</summary>
    public sealed class MangModifier : Modifier
    {
        public int Stacks { get; internal set; } = 1;
        public float AgilityPerStack { get; internal set; } = 10f;

        public override bool InfiniteDuration => true;
        public override float AgilityBonus => Stacks * AgilityPerStack;
        public override int CombatLevelBonus => Stacks;
        public override int DefenseLevelBonus => 0;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static MangModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is MangModifier mang) return mang;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(AgilityPerStack);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            AgilityPerStack = r.ReadSingle();
            if (Stacks < 0 || Stacks > 10 || !(AgilityPerStack >= 0f && AgilityPerStack <= 500f))
                throw new InvalidDataException("Bad mang modifier.");
        }
    }

    /// <summary>
    /// Vespa Crabro Shin (心) buff: granted at 1000 Shin charge; grants incoming damage reduction,
    /// flat move speed bonus, +1 shield combat level on W/E2, and pairs with the first Mang stack.
    /// </summary>
    public sealed class ShinModifier : Modifier
    {
        public float DamageReductionPercent { get; internal set; } = 10f;
        public float MoveSpeedFlatBonus { get; internal set; } = 50f;
        public int ShieldLevelBonus { get; internal set; } = 1;

        public override bool InfiniteDuration => true;
        public override float MoveSpeedBonus => MoveSpeedFlatBonus;
        public override float IncomingDamageReductionPercent => DamageReductionPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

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
        }

        internal override void Read(BinaryReader r)
        {
            DamageReductionPercent = r.ReadSingle();
            MoveSpeedFlatBonus = r.ReadSingle();
            ShieldLevelBonus = r.ReadInt32();
            if (!(DamageReductionPercent >= 0f && DamageReductionPercent <= 90f)
                || !(MoveSpeedFlatBonus >= 0f && MoveSpeedFlatBonus <= 2000f)
                || ShieldLevelBonus < 0 || ShieldLevelBonus > 5)
                throw new InvalidDataException("Bad shin modifier.");
        }
    }

    // Type ids for snapshots. Ids follow registration order, so server and client
    // (same build) agree. Every modifier type must be registered here.
    public static class ModifierTypes
    {
        static readonly List<Func<Modifier>> factories = new List<Func<Modifier>>();
        static readonly Dictionary<Type, int> ids = new Dictionary<Type, int>();

        static ModifierTypes()
        {
            Register<StunModifier>();
            Register<DefenseModifier>();
            Register<InvisibleModifier>();
            Register<CombatBoostModifier>();
            // Append to preserve existing network ids.
            Register<HeavySlashSlowModifier>();
            Register<IkkiComboTimeSlowModifier>();
            Register<RecoveryStatsModifier>();
            Register<ProtectionModifier>();
            Register<KiritsuguBulletModifier>();
            Register<RevokeModifier>();
            Register<IlyasvielBlessingModifier>();
            Register<LenJuggleModifier>();
            Register<AntiStunModifier>();
            Register<VanishStepModifier>();
            Register<ReactionCharmModifier>();
            Register<BlackMarketGuardModifier>();
            Register<DanteClockModifier>();
            Register<WardModifier>();
            Register<TremorModifier>();
            Register<YellowHarpoonModifier>();
            Register<LightningFastModifier>();
            Register<MangModifier>();
            Register<ShinModifier>();
            Register<VespaBleedModifier>();
            Register<VespaComboHoldModifier>();
        }

        static void Register<T>() where T : Modifier, new()
        {
            ids.Add(typeof(T), factories.Count);
            factories.Add(() => new T());
        }

        internal static int IdOf(Modifier m) =>
            ids.TryGetValue(m.GetType(), out int id)
                ? id
                : throw new InvalidOperationException($"{m.GetType().Name} is not registered in ModifierTypes.");

        internal static Modifier Create(int id) =>
            id >= 0 && id < factories.Count ? factories[id]() : throw new InvalidDataException($"Bad modifier type {id}.");
    }
}
