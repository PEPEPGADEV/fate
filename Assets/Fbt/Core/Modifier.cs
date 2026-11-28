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
        public virtual bool DisablesPassives => false;
        public virtual float StrengthBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_STATS_AGILITY_BONUS.</summary>
        public virtual float AgilityBonus => 0f;
        public virtual float IntelligenceBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_MOVESPEED_ABSOLUTE; negative: none.</summary>
        public virtual float MoveSpeedAbsolute => -1f;
        // Created by ChatGPT/Codex: T slows movement and turning independently of action clocks.
        public virtual float MoveSpeedPercent => 0f;
        public virtual float TurnRatePercent => 0f;
        public virtual float OutgoingDamagePercent => 0f;
        public virtual float ResourceGainPercent => 0f;
        public virtual int CombatLevelBonus => 0;

        /// <summary>Extra snapshot state of the modifier type, written after the common fields.</summary>
        internal virtual void Write(BinaryWriter w) { }
        internal virtual void Read(BinaryReader r) { }
    }

    /// <summary>Blocks movement, orders and casts; interrupts the current cast or dash.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
    }

    /// <summary>
    /// Lua modifier_custom_invisible: enemies do not see the unit. Ends when the unit starts a cast or
    /// deals damage (<see cref="Simulation.IssueCast"/>, <see cref="Simulation.ApplyDamage"/>).
    /// </summary>
    // shortcut: no true sight (Lua modifier_truesight): nothing reveals an invisible unit.
    public sealed class InvisibleModifier : Modifier { }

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

        internal override void Write(BinaryWriter w)
        {
            w.Write(Level);
            w.Write(Angle);
            w.Write((byte)Parry);
            w.Write(SourceAbility);
        }

        internal override void Read(BinaryReader r)
        {
            Level = r.ReadInt32();
            Angle = r.ReadSingle();
            byte parry = r.ReadByte();
            SourceAbility = r.ReadInt32();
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

    /// <summary>Kiritsugu Origin Bullet debuff: -99% move/turn speed, silence, and passive break.</summary>
    public sealed class KiritsuguBulletModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.5f;
        public override float MoveSpeedPercent => -99f;
        public override float TurnRatePercent => -99f;
        public override bool Silences => true;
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
            var desired = StartPosition + Direction * (LenCatDash.JuggleSpeed * TotalElapsed);
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(unit.Position, desired, out var safe))
                unit.Position = safe;
            else
                unit.Position = desired;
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
            // Created by ChatGPT/Codex: append to preserve existing network ids.
            Register<HeavySlashSlowModifier>();
            Register<IkkiComboTimeSlowModifier>();
            Register<RecoveryStatsModifier>();
            Register<ProtectionModifier>();
            Register<KiritsuguBulletModifier>();
            Register<RevokeModifier>();
            Register<IlyasvielBlessingModifier>();
            Register<LenJuggleModifier>();
            Register<AntiStunModifier>();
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
