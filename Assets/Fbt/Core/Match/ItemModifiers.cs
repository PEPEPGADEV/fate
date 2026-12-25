using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Active round-long Black Market Contract ("Контракт (НЕ СВО)") between two enemy heroes:
    /// mutual fog vision, 2x incoming damage from the partner's allies, and 100% lethal mirror damage
    /// when the contracted pair damage each other.
    /// </summary>
    public sealed class ContractModifier : Modifier
    {
        public int PartnerUnitId { get; internal set; } = -1;
        public int PartnerTeam { get; internal set; } = -1;
        public bool IsInitiator { get; internal set; }
        public float AllyDamageMultiplier { get; internal set; } = 2f;

        public override bool SurvivesDeath => true;
        public override bool InfiniteDuration => true;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            PartnerTeam >= 0 && viewerTeam == PartnerTeam;

        public override float IncomingDamageFactorFrom(Unit source, Unit sourceHero)
        {
            if (Parent != null && Parent.InFreeForAll) return 1f;
            if (PartnerTeam < 0 || AllyDamageMultiplier <= 1f) return 1f;
            if (source == null) return 1f;
            if (source.Team != PartnerTeam) return 1f;
            int heroId = sourceHero != null ? sourceHero.Id : source.Id;
            return heroId != PartnerUnitId ? AllyDamageMultiplier : 1f;
        }

        public static ContractModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is ContractModifier c) return c;
            return null;
        }

        public static ContractModifier FindPartnerLink(Unit unit, int partnerUnitId)
        {
            if (unit == null || partnerUnitId < 0) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is ContractModifier c && c.PartnerUnitId == partnerUnitId)
                    return c;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(PartnerUnitId);
            w.Write((sbyte)PartnerTeam);
            w.Write(IsInitiator);
            w.Write(AllyDamageMultiplier);
        }

        internal override void Read(BinaryReader r)
        {
            PartnerUnitId = r.ReadInt32();
            PartnerTeam = r.ReadSByte();
            IsInitiator = r.ReadBoolean();
            AllyDamageMultiplier = r.ReadSingle();
            if (PartnerUnitId < 0 || PartnerTeam < 0 || PartnerTeam > 1
                || !(AllyDamageMultiplier >= 1f && AllyDamageMultiplier <= 10f) || float.IsNaN(AllyDamageMultiplier))
                throw new InvalidDataException("Bad contract modifier.");
        }
    }

    /// <summary>Upgraded Tohsaka Tokiomi proc buff: +15% magic resistance for 10 s.</summary>
    public sealed class TohsakaGuardBuffModifier : Modifier
    {
        public float BonusMagicResistance { get; internal set; } = 0.15f;
        public override float MagicResistanceBonus => BonusMagicResistance;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static TohsakaGuardBuffModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is TohsakaGuardBuffModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(BonusMagicResistance);

        internal override void Read(BinaryReader r)
        {
            BonusMagicResistance = r.ReadSingle();
            if (!(BonusMagicResistance >= 0f && BonusMagicResistance <= 1f) || float.IsNaN(BonusMagicResistance))
                throw new InvalidDataException("Bad Tohsaka guard buff modifier.");
        }
    }

    /// <summary>Upgraded Kawarimi proc buff: 3.5 s uncancelable invisibility plus +30% move speed and +30% vision.</summary>
    public sealed class KawarimiStealthModifier : Modifier
    {
        public float BonusMoveSpeedPercent { get; internal set; } = 30f;
        public float BonusVisionPercent { get; internal set; } = 30f;

        public override bool GrantsUncancelableInvisibility => true;
        public override float MoveSpeedPercent => BonusMoveSpeedPercent;
        public override float VisionRadiusPercent => BonusVisionPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public static KawarimiStealthModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is KawarimiStealthModifier k) return k;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(BonusMoveSpeedPercent);
            w.Write(BonusVisionPercent);
        }

        internal override void Read(BinaryReader r)
        {
            BonusMoveSpeedPercent = r.ReadSingle();
            BonusVisionPercent = r.ReadSingle();
            if (!(BonusMoveSpeedPercent >= 0f && BonusMoveSpeedPercent <= 300f) || float.IsNaN(BonusMoveSpeedPercent)
                || !(BonusVisionPercent >= 0f && BonusVisionPercent <= 300f) || float.IsNaN(BonusVisionPercent))
                throw new InvalidDataException("Bad Kawarimi stealth modifier.");
        }
    }

    /// <summary>Upgraded Bat proc debuff on the triggering enemy: grants fog vision to the Bat holder's team for 5 s.</summary>
    public sealed class BatMarkModifier : Modifier
    {
        public int ViewerTeam { get; internal set; } = -1;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BatMarkModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is BatMarkModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write((sbyte)ViewerTeam);

        internal override void Read(BinaryReader r)
        {
            ViewerTeam = r.ReadSByte();
            if (ViewerTeam < 0 || ViewerTeam > 1)
                throw new InvalidDataException("Bad Bat mark modifier.");
        }
    }

    /// <summary>Upgraded Bat recast window on the holder: after a 1 s lockout, Bat can be recast within 5 s to blink behind the marked attacker again.</summary>
    public sealed class BatRecastModifier : Modifier
    {
        public int TargetUnitId { get; internal set; } = -1;
        public float LockoutRemaining { get; internal set; } = 1f;

        public bool CanRecastNow => TargetUnitId >= 0 && LockoutRemaining <= 1e-4f && Remaining > 1e-4f;

        public static BatRecastModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is BatRecastModifier b) return b;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (LockoutRemaining > 0f)
                LockoutRemaining = LockoutRemaining - dt <= 1e-4f ? 0f : LockoutRemaining - dt;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TargetUnitId);
            w.Write(LockoutRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            TargetUnitId = r.ReadInt32();
            LockoutRemaining = r.ReadSingle();
            if (TargetUnitId < 0 || !(LockoutRemaining >= 0f && LockoutRemaining <= 30f) || float.IsNaN(LockoutRemaining))
                throw new InvalidDataException("Bad Bat recast modifier.");
        }
    }

    /// <summary>Dust of Appearance anti-invisibility debuff: grants True Sight to the casting team (10 s normal, 5 s vs upgraded Master Len).</summary>
    public sealed class DustRevealModifier : Modifier
    {
        public int ViewerTeam { get; internal set; } = -1;

        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static DustRevealModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is DustRevealModifier d) return d;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write((sbyte)ViewerTeam);

        internal override void Read(BinaryReader r)
        {
            ViewerTeam = r.ReadSByte();
            if (ViewerTeam < 0 || ViewerTeam > 1)
                throw new InvalidDataException("Bad Dust reveal modifier.");
        }
    }

    /// <summary>
    /// Kaleidoscope (WC3 jo_fbt I02Z / A0CM): marks caster's current position, increases incoming damage
    /// by +15% for 3 s, and on expiry removes stun and teleports the hero back to the marked location.
    /// </summary>
    public sealed class KaleidoscopeModifier : Modifier
    {
        public Vector2 MarkedPosition { get; internal set; }
        public float TotalDuration { get; internal set; } = 3f;
        public float DamageAmpPercent { get; internal set; } = 15f;

        public override float IncomingDamageAmpPercent => DamageAmpPercent;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining > 1e-4f) return false;
            unit.modifiers.Remove(this);
            sim.FinishKaleidoscope(unit, this);
            return false;
        }

        public static KaleidoscopeModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is KaleidoscopeModifier k) return k;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MarkedPosition.X);
            w.Write(MarkedPosition.Y);
            w.Write(TotalDuration);
            w.Write(DamageAmpPercent);
        }

        internal override void Read(BinaryReader r)
        {
            MarkedPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            TotalDuration = r.ReadSingle();
            DamageAmpPercent = r.ReadSingle();
            if (!Simulation.IsFinite(MarkedPosition)
                || !(TotalDuration > 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration)
                || !(DamageAmpPercent >= 0f && DamageAmpPercent <= 300f) || float.IsNaN(DamageAmpPercent))
                throw new InvalidDataException("Bad Kaleidoscope modifier.");
        }
    }

    /// <summary>
    /// Victim crushed flat into a pancake by PvZ Squash ("Кабачок"): stuns and visually squashes
    /// the victim flat into the ground for the stun duration (dispellable debuff).
    /// </summary>
    public sealed class SquashFlattenedModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.5f;
        public override bool Stuns => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = ModifierSourceKind.Item;
            index = (short)ItemId.Squash;
            return true;
        }

        public static SquashFlattenedModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is SquashFlattenedModifier s) return s;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Squash flattened modifier.");
        }
    }

    /// <summary>
    /// 10-second toxic poison debuff applied by the Apostle of Hitogami ("Апостол Хитогами") rat explosion.
    /// Deals periodic magical damage every <see cref="TickInterval"/> seconds; basic-dispellable.
    /// </summary>
    public sealed class HitogamiPoisonModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 5f;
        public float DamagePerSecond { get; internal set; } = 70f;
        public float TickInterval { get; internal set; } = 0.5f;
        public float TickTimer { get; internal set; } = 0.5f;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static HitogamiPoisonModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HitogamiPoisonModifier p) return p;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            float stepDt = Math.Min(dt, Math.Max(0f, Remaining));
            Remaining -= dt;
            if (sim.IsAuthority && unit.IsAlive && DamagePerSecond > 0f && TickInterval > 1e-4f)
            {
                TickTimer -= stepDt;
                while (TickTimer <= 1e-4f && unit.IsAlive)
                {
                    TickTimer += TickInterval;
                    sim.ApplyHitogamiPoisonTick(Caster, unit, DamagePerSecond * TickInterval);
                }
            }
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(DamagePerSecond);
            w.Write(TickInterval);
            w.Write(TickTimer);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            DamagePerSecond = r.ReadSingle();
            TickInterval = r.ReadSingle();
            TickTimer = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 60f) || !float.IsFinite(TotalDuration)
                || !(DamagePerSecond >= 0f && DamagePerSecond <= 10000f) || !float.IsFinite(DamagePerSecond)
                || !(TickInterval > 0.05f && TickInterval <= 10f) || !float.IsFinite(TickInterval)
                || !(TickTimer >= -1f && TickTimer <= 10f) || !float.IsFinite(TickTimer))
                throw new InvalidDataException("Bad Hitogami poison modifier.");
        }
    }

    /// <summary>
    /// Private owner-only building rifts opened by the Round 10 Tohno Mansion victory trophy
    /// (<see cref="ItemId.Nanatsuyoru"/>). Allows any hero to see and walk/dash through their own
    /// sliced Fuyuki building passage for 5 s, with safe ejection if a rift closes while inside terrain.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class BuildingRiftModifier : Modifier
    {
        public const int ItemRiftIdOffset = 0x40000000;
        const int MaxSerializedRifts = 6;

        readonly List<BuildingRiftViewEntry> rifts = new List<BuildingRiftViewEntry>(ItemCatalog.NanatsuyoruRiftMaxCount);
        int nextRiftId = 1;

        public IReadOnlyList<BuildingRiftViewEntry> Rifts => rifts;
        public bool HasActiveRifts => rifts.Count > 0;

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static BuildingRiftModifier Of(Unit unit) => unit?.FindModifier<BuildingRiftModifier>();

        public bool HasBuildingRift(int buildingId)
        {
            for (int i = 0; i < rifts.Count; i++)
                if (rifts[i].BuildingId == buildingId) return true;
            return false;
        }

        public int CopyRifts(Span<BuildingRiftViewEntry> buffer)
        {
            int n = Math.Min(buffer.Length, rifts.Count);
            for (int i = 0; i < n; i++)
                buffer[i] = rifts[i];
            return n;
        }

        internal void AddRift(int buildingId, Vector2 entryA, Vector2 exitB, Vector2 cutOrigin, Vector2 cutDir, float halfWidth, float duration)
        {
            for (int i = rifts.Count - 1; i >= 0; i--)
                if (rifts[i].BuildingId == buildingId)
                    rifts.RemoveAt(i);

            while (rifts.Count >= ItemCatalog.NanatsuyoruRiftMaxCount)
                rifts.RemoveAt(0);

            int id = ItemRiftIdOffset | (nextRiftId++ & 0x3FFFFFFF);
            rifts.Add(new BuildingRiftViewEntry(
                id, buildingId, style: 1, entryA, exitB, cutOrigin, cutDir, halfWidth, duration, age: 0f));
            SyncRemaining();
        }

        void SyncRemaining()
        {
            float maxRem = 0f;
            for (int i = 0; i < rifts.Count; i++)
                if (rifts[i].Remaining > maxRem) maxRem = rifts[i].Remaining;
            Remaining = maxRem;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            bool anyExpired = false;
            for (int i = rifts.Count - 1; i >= 0; i--)
            {
                var r = rifts[i];
                float nextAge = r.Age + dt;
                if (nextAge >= r.Duration - 1e-4f)
                {
                    rifts.RemoveAt(i);
                    anyExpired = true;
                }
                else
                {
                    rifts[i] = new BuildingRiftViewEntry(
                        r.Id, r.BuildingId, r.Style, r.EntryA, r.ExitB, r.CutOrigin, r.CutDir, r.HalfWidth, r.Duration, nextAge);
                }
            }

            SyncRemaining();

            if (anyExpired)
                BuildingRiftGeometry.EjectStuckUnitsFromClosedRifts(sim);

            return rifts.Count == 0;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(nextRiftId);
            int count = Math.Min(MaxSerializedRifts, rifts.Count);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var r = rifts[i];
                w.Write(r.Id);
                w.Write(r.BuildingId);
                w.Write(r.Style);
                w.Write(r.EntryA.X); w.Write(r.EntryA.Y);
                w.Write(r.ExitB.X); w.Write(r.ExitB.Y);
                w.Write(r.CutOrigin.X); w.Write(r.CutOrigin.Y);
                w.Write(r.CutDir.X); w.Write(r.CutDir.Y);
                w.Write(r.HalfWidth);
                w.Write(r.Duration);
                w.Write(r.Age);
            }
        }

        internal override void Read(BinaryReader r)
        {
            int nextId = r.ReadInt32();
            byte count = r.ReadByte();
            if (nextId < 1 || nextId > 100000000 || count > MaxSerializedRifts)
                throw new InvalidDataException("Bad BuildingRiftModifier header.");
            nextRiftId = nextId;
            rifts.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                int bId = r.ReadInt32();
                byte style = r.ReadByte();
                float ax = r.ReadSingle(), ay = r.ReadSingle();
                float bx = r.ReadSingle(), by = r.ReadSingle();
                float ox = r.ReadSingle(), oy = r.ReadSingle();
                float dx = r.ReadSingle(), dy = r.ReadSingle();
                float hw = r.ReadSingle(), dur = r.ReadSingle(), age = r.ReadSingle();
                if (bId < 0 || style > 2
                    || !float.IsFinite(ax) || !float.IsFinite(ay)
                    || !float.IsFinite(bx) || !float.IsFinite(by)
                    || !float.IsFinite(ox) || !float.IsFinite(oy)
                    || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !float.IsFinite(hw) || hw <= 0f || hw > 500f
                    || !float.IsFinite(dur) || dur <= 0f || dur > 60f
                    || !float.IsFinite(age) || age < 0f || age > dur + 1f)
                    throw new InvalidDataException("Bad BuildingRiftModifier entry.");
                rifts.Add(new BuildingRiftViewEntry(
                    id, bId, style, new Vector2(ax, ay), new Vector2(bx, by),
                    new Vector2(ox, oy), new Vector2(dx, dy), hw, dur, age));
            }
        }
    }
}
