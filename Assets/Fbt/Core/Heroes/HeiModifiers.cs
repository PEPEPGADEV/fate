using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei Q electrified steel-cable tether on an enemy: delivers periodic electric slows and magical damage
    /// over <see cref="ShockDuration"/> (default 0.70 s), blocks blinks/teleports, and maintains a taut leash of
    /// <see cref="LeashRadius"/> while keeping the enemy tethered for <see cref="HeiQRecast"/> or <see cref="HeiW"/> tow.
    /// Breaks on dispel, death, or exceeding <see cref="BreakRange"/>.
    /// </summary>
    public sealed class HeiWireTetherModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 3.0f;
        public float ShockDuration { get; internal set; } = 0.70f;
        public int ShockTicksRemaining { get; internal set; }
        public float ShockInterval { get; internal set; } = 0.233f;
        public float ShockNextIn { get; internal set; }
        public float ShockTickAgiMult { get; internal set; } = 0.38f;
        public float ShockSlowPercent { get; internal set; } = 35f;
        public float ShockSlowDuration { get; internal set; } = 0.45f;
        public float ShockSlowRemaining { get; internal set; }
        public float BreakRange { get; internal set; } = 1450f;
        public int SourceAbilityIndex { get; internal set; } = -1;
        public bool IsTowed { get; internal set; }
        public float LeashRadius { get; internal set; } = 1150f;
        public float MinLeashRadius { get; internal set; } = 240f;
        public Vector2 LastCasterPos { get; internal set; }
        public Vector2 LastVictimPos { get; internal set; }
        public bool HasLastPositions { get; internal set; }

        public override bool Stuns => IsTowed;
        public override bool BlocksActions => IsTowed;
        public override bool DisablesTeleport => true;
        public override float MoveSpeedPercent => ShockSlowRemaining > 1e-4f ? -ShockSlowPercent : 0f;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            SourceAbilityIndex >= 0 ? SourceAbilityIndex : (caster != null && HeiQ.Of(caster) is Ability q ? caster.abilities.IndexOf(q) : -1);
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiWireTetherModifier Of(Unit target)
        {
            if (target != null)
                for (int i = 0; i < target.modifiers.Count; i++)
                    if (target.modifiers[i] is HeiWireTetherModifier m) return m;
            return null;
        }

        public static HeiWireTetherModifier Of(Unit target, Unit caster)
        {
            if (target != null)
                for (int i = 0; i < target.modifiers.Count; i++)
                    if (target.modifiers[i] is HeiWireTetherModifier m && (caster == null || m.Caster == caster))
                        return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Caster == null || !Caster.IsAlive || unit == null || !unit.IsAlive || !unit.IsTargetable)
            {
                NotifyCasterCleared(unit);
                return true;
            }
            if (BreakRange > 0f && Vector2.DistanceSquared(Caster.Position, unit.Position) > BreakRange * BreakRange)
            {
                NotifyCasterCleared(unit);
                return true;
            }

            if (ShockSlowRemaining > 0f)
                ShockSlowRemaining = MathF.Max(0f, ShockSlowRemaining - dt);

            if (ShockTicksRemaining > 0 && ShockInterval > 1e-4f)
            {
                ShockNextIn -= dt;
                while (ShockTicksRemaining > 0 && ShockNextIn <= 1e-4f)
                {
                    ShockTicksRemaining--;
                    ShockNextIn += ShockInterval;
                    if (sim.IsAuthority)
                    {
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        try
                        {
                            if (ShockTickAgiMult > 0f)
                                sim.ApplyMagicalDamage(Caster, unit, Caster.Agility * ShockTickAgiMult, isDirect: true);
                        }
                        finally { sim.activeDamageSource = prevSource; }

                        if (unit.IsAlive && unit.IsTargetable && ShockSlowDuration > 0f)
                            ShockSlowRemaining = MathF.Max(ShockSlowRemaining, ShockSlowDuration);

                        int abIdx = SourceAbilityIndex >= 0 && SourceAbilityIndex < Caster.abilities.Count
                            ? SourceAbilityIndex
                            : Caster.abilities.IndexOf(HeiQ.Of(Caster));
                        if (abIdx >= 0)
                            sim.EmitEvent(Caster.Id, SimEventKind.AbilityCue, abIdx, position: unit.Position, secondaryId: HeiQ.CueShockTick);
                    }
                    if (!unit.IsAlive || !unit.IsTargetable)
                    {
                        NotifyCasterCleared(unit);
                        return true;
                    }
                }
            }

            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                NotifyCasterCleared(unit);
                return true;
            }
            return false;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            if (IsTowed && Caster != null && target != null && HeiW.Of(Caster) is HeiW w && w.TowTargetId == target.Id)
                w.ReleaseTow(sim, Caster, launchBallistic: false);
            NotifyCasterCleared(target);
        }

        void NotifyCasterCleared(Unit target)
        {
            if (Caster != null && target != null && HeiQ.Of(Caster) is HeiQ q && q.TetheredTargetId == target.Id)
                q.ClearTetherLocal();
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(ShockDuration);
            w.Write((byte)Math.Clamp(ShockTicksRemaining, 0, 32));
            w.Write(ShockInterval);
            w.Write(ShockNextIn);
            w.Write(ShockTickAgiMult);
            w.Write(ShockSlowPercent);
            w.Write(ShockSlowDuration);
            w.Write(ShockSlowRemaining);
            w.Write(BreakRange);
            w.Write((sbyte)Math.Clamp(SourceAbilityIndex, -1, 127));
            w.Write(IsTowed);
            w.Write(LeashRadius);
            w.Write(MinLeashRadius);
            w.Write(HasLastPositions);
            if (HasLastPositions)
            {
                w.Write(LastCasterPos.X);
                w.Write(LastCasterPos.Y);
                w.Write(LastVictimPos.X);
                w.Write(LastVictimPos.Y);
            }
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            ShockDuration = r.ReadSingle();
            ShockTicksRemaining = r.ReadByte();
            ShockInterval = r.ReadSingle();
            ShockNextIn = r.ReadSingle();
            ShockTickAgiMult = r.ReadSingle();
            ShockSlowPercent = r.ReadSingle();
            ShockSlowDuration = r.ReadSingle();
            ShockSlowRemaining = r.ReadSingle();
            BreakRange = r.ReadSingle();
            SourceAbilityIndex = r.ReadSByte();
            IsTowed = r.ReadBoolean();
            LeashRadius = r.ReadSingle();
            MinLeashRadius = r.ReadSingle();
            HasLastPositions = r.ReadBoolean();
            if (HasLastPositions)
            {
                LastCasterPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                LastVictimPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            }
            else
            {
                LastCasterPos = default;
                LastVictimPos = default;
            }
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(ShockDuration >= 0f && ShockDuration <= 15f)
                || ShockTicksRemaining > 32
                || !(ShockInterval >= 0f && ShockInterval <= 15f)
                || !(ShockNextIn >= -1f && ShockNextIn <= 15f)
                || !(ShockTickAgiMult >= 0f && ShockTickAgiMult <= 20f)
                || !(ShockSlowPercent >= 0f && ShockSlowPercent <= 100f)
                || !(ShockSlowDuration >= 0f && ShockSlowDuration <= 10f)
                || !(ShockSlowRemaining >= 0f && ShockSlowRemaining <= 10f)
                || !(BreakRange >= 0f && BreakRange <= 10000f)
                || !(LeashRadius >= 0f && LeashRadius <= 10000f)
                || !(MinLeashRadius >= 0f && MinLeashRadius <= 5000f)
                || (HasLastPositions && (!Simulation.IsFinite(LastCasterPos) || !Simulation.IsFinite(LastVictimPos))))
                throw new InvalidDataException("Bad Hei wire tether modifier.");
        }
    }

    /// <summary>
    /// Hei E post-dash ambush window: grants bonus movement speed and displays a caster-only <see cref="Radius"/> (450 u) range ring;
    /// right-clicking / attacking an enemy within that radius blinks Hei behind their back and strikes.
    /// </summary>
    public sealed class HeiAmbushModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 3.5f;
        public float Radius { get; internal set; } = 450f;
        public float BonusMoveSpeed { get; set; } = 200f;

        public override float MoveSpeedBonus => BonusMoveSpeed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiAmbushModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiAmbushModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(Radius);
            w.Write(BonusMoveSpeed);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            Radius = r.ReadSingle();
            BonusMoveSpeed = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !(Radius > 0f && Radius <= 5000f)
                || !(BonusMoveSpeed >= 0f && BonusMoveSpeed <= 1000f))
                throw new InvalidDataException("Bad Hei ambush modifier.");
        }
    }

    /// <summary>
    /// Hei D yellow talent («Притворная смерть»): while active, enemies see Hei as dead on the top bar while a
    /// fake corpse lies at the trigger spot, and Hei moves in chameleon camouflage (broken on taking or dealing damage).
    /// </summary>
    public sealed class HeiFakeDeathModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = HeiTalents.FakeDeathInvisDuration;
        public float BonusMoveSpeedPercent { get; internal set; } = HeiTalents.FakeDeathMoveSpeedBonusPercent;

        public override bool GrantsCamouflage => true;
        public override bool FakesDeathToEnemies => true;
        public override float MoveSpeedPercent => BonusMoveSpeedPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override bool RemovedOnDamage(Unit source, float dealtDamage) => dealtDamage > 0f;
        internal override bool RemovedOnDealDamage => true;

        public static HeiFakeDeathModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiFakeDeathModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive)
                return true;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(BonusMoveSpeedPercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            BonusMoveSpeedPercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f) || !(BonusMoveSpeedPercent >= 0f && BonusMoveSpeedPercent <= 200f))
                throw new InvalidDataException("Bad Hei fake death modifier.");
        }
    }

    /// <summary>
    /// Hei R yellow talent («Неотвратимый шквал»): slows struck enemies by 45% movement speed.
    /// </summary>
    public sealed class HeiRStormSlowModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.20f;
        public float SlowPercent { get; internal set; } = 45f;

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiRStormSlowModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiRStormSlowModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 30f) || !(SlowPercent >= 0f && SlowPercent <= 99f))
                throw new InvalidDataException("Bad Hei R slow modifier.");
        }
    }

    /// <summary>
    /// Hei F («Стальная паутина»): pins the hit victim in the center of a 3D 5-dagger braided steel-wire web
    /// anchored to surrounding walls, props, or ground. Immobilizes movement and dashes without blocking
    /// stuns, enemy defenses, or teleports / Master W seal; dispellable as a debuff.
    /// </summary>
    public sealed class HeiWebTrapModifier : Modifier
    {
        public const int MaxAnchors = 5;

        public float TotalDuration { get; internal set; } = 1.25f;
        public Vector2 Center { get; internal set; }
        public int ActiveStakes { get; internal set; }
        public bool IsLocked { get; internal set; }
        public readonly Vector2[] AnchorXY = new Vector2[MaxAnchors];
        public readonly float[] AnchorZ = new float[MaxAnchors];
        public readonly bool[] AnchorIsWall = new bool[MaxAnchors];

        public override float MoveSpeedAbsolute => 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiWebTrapModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiWebTrapModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive)
                return true;

            // Keep the trapped target pinned in the center of the steel web and cancel any escape dash.
            if (unit.Dash != null)
                sim.EndDash(unit, DashEnd.Interrupted);
            unit.MoveTarget = null;
            unit.Position = Center;

            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(Center.X);
            w.Write(Center.Y);
            w.Write((byte)Math.Clamp(ActiveStakes, 0, MaxAnchors));
            w.Write(IsLocked);
            for (int i = 0; i < MaxAnchors; i++)
            {
                w.Write(AnchorXY[i].X);
                w.Write(AnchorXY[i].Y);
                w.Write(AnchorZ[i]);
                w.Write(AnchorIsWall[i]);
            }
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            Center = new Vector2(r.ReadSingle(), r.ReadSingle());
            ActiveStakes = r.ReadByte();
            IsLocked = r.ReadBoolean();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || !Simulation.IsFinite(Center)
                || ActiveStakes > MaxAnchors)
                throw new InvalidDataException("Bad Hei web trap modifier.");
            for (int i = 0; i < MaxAnchors; i++)
            {
                AnchorXY[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                AnchorZ[i] = r.ReadSingle();
                AnchorIsWall[i] = r.ReadBoolean();
                if (!Simulation.IsFinite(AnchorXY[i]) || !float.IsFinite(AnchorZ[i])
                    || AnchorZ[i] < -2000f || AnchorZ[i] > 10000f)
                    throw new InvalidDataException("Bad Hei web trap anchor.");
            }
        }
    }

    /// <summary>
    /// Hei G combo blackout debuff on opposing heroes: caps personal vision radius to <see cref="VisionCap"/>
    /// (900 u) for the full blackout round (or sandbox duration), undispellable and surviving death.
    /// </summary>
    public sealed class HeiBlackoutModifier : Modifier
    {
        public float VisionCap { get; internal set; } = 900f;

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        public override float VisionRadiusCap => VisionCap;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiBlackoutModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiBlackoutModifier m) return m;
            return null;
        }

        public static HeiBlackoutModifier Of(Unit unit, Unit caster)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiBlackoutModifier m && (caster == null || m.Caster == caster))
                        return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(VisionCap);

        internal override void Read(BinaryReader r)
        {
            VisionCap = r.ReadSingle();
            if (!(VisionCap >= 0f && VisionCap <= 5000f))
                throw new InvalidDataException("Bad Hei blackout modifier.");
        }
    }

    /// <summary>
    /// Hei surge haste buff: sets exact 700 move speed (ignoring slows) after Red 1 shadow-exit
    /// (<see cref="SourceShadowExit"/>) or absorbing an electrified street prop arc (<see cref="SourceElectricSurge"/>).
    /// </summary>
    public sealed class HeiShadowExitHasteModifier : Modifier
    {
        public const byte SourceShadowExit = 0;
        public const byte SourceElectricSurge = 1;

        public float TotalDuration { get; internal set; } = HeiTalents.ElectricPropSurgeDuration;
        public float SpeedAbsolute { get; internal set; } = HeiTalents.ElectricPropSurgeMoveSpeed;
        public byte SourceKind { get; internal set; } = SourceElectricSurge;

        public override float MoveSpeedAbsolute => SpeedAbsolute;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiShadowExitHasteModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiShadowExitHasteModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SpeedAbsolute);
            w.Write(SourceKind);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SpeedAbsolute = r.ReadSingle();
            SourceKind = r.ReadByte();
            if (!(TotalDuration > 0f && TotalDuration <= 30f && SpeedAbsolute >= 0f && SpeedAbsolute <= 3000f)
                || SourceKind > SourceElectricSurge)
                throw new InvalidDataException("Bad Hei shadow exit haste modifier.");
        }
    }

    /// <summary>
    /// Hei Red 2 aerial grab/slash/slam victim lock: suspends the caught enemy in mid-air alongside Hei
    /// during the carry-launch, 4 aerial slashes, and joint SS slam descent.
    /// </summary>
    public sealed class HeiAirComboModifier : Modifier
    {
        public int CasterId { get; internal set; } = -1;

        public override bool InfiniteDuration => true;
        public override bool BlocksActions => true;
        public override bool PreventsMasterReturn => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiAirComboModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiAirComboModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive || (unit.Kind == UnitKind.Master && unit.MasterState != MasterState.Active)) return true;
            var caster = sim?.GetUnit(CasterId);
            var w = HeiW.Of(caster);
            if (caster == null || !caster.IsAlive || w == null || !w.IsAirComboHolding(unit.Id))
                return true;
            unit.MoveTarget = null;
            if (unit.Dash != null) sim.EndDash(unit, DashEnd.Interrupted);
            return false;
        }

        internal override void Write(BinaryWriter w) => w.Write(CasterId);

        internal override void Read(BinaryReader r)
        {
            CasterId = r.ReadInt32();
            if (CasterId < -1) throw new InvalidDataException("Bad Hei air combo modifier.");
        }
    }

    /// <summary>
    /// Hei Yellow 4 («Сеть клинков») electric wire slow debuff: heavy movement and dash speed slow (no micro-stun)
    /// and per-victim shock throttle while crossing stretched dagger wires or electrified dagger nodes.
    /// </summary>
    public sealed class HeiDaggerWireSlowModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = HeiTalents.DaggerWireSlowDuration;
        public float SlowPercent { get; internal set; } = HeiTalents.DaggerWireSlowPercent;
        public float ShockCooldownRemaining { get; internal set; }

        public override float MoveSpeedPercent => -SlowPercent;
        public override float DashSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiDaggerWireSlowModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiDaggerWireSlowModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (ShockCooldownRemaining > 0f)
                ShockCooldownRemaining = MathF.Max(0f, ShockCooldownRemaining - dt);
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPercent);
            w.Write(ShockCooldownRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            ShockCooldownRemaining = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 15f
                && SlowPercent >= 0f && SlowPercent <= 95f
                && ShockCooldownRemaining >= 0f && ShockCooldownRemaining <= 10f))
                throw new InvalidDataException("Bad Hei dagger wire slow modifier.");
        }
    }

    /// <summary>
    /// Hei G («Ночь Чёрного Жнеца») electrified prop shock slow debuff: heavily slows enemy movement speed
    /// (no micro-stun) when struck by a conductive street prop during blackout; dispellable debuff.
    /// </summary>
    public sealed class HeiComboPropSlowModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 0.85f;
        public float SlowPercent { get; internal set; } = 80f;

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiComboPropSlowModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is HeiComboPropSlowModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPercent);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            if (!(TotalDuration > 0f && TotalDuration <= 15f && SlowPercent >= 0f && SlowPercent <= 99f))
                throw new InvalidDataException("Bad Hei combo prop slow modifier.");
        }
    }

    /// <summary>
    /// Post-R mark applied for 15 s after Hei's Red 1 targeted R (<see cref="HeiTalents.ContractorJudgment"/>):
    /// reveals the marked enemy through Fog of War and True Sight to Hei's team, and when <see cref="Stacks"/> &gt; 0
    /// reduces how far the victim can personally see Hei by 7.5% per lightning stack (ignoring shared team/ward/base/zone
    /// vision for Hei, matching Master Len's R sight impairment). Dispellable debuff.
    /// </summary>
    public sealed class HeiRMarkModifier : Modifier
    {
        public sbyte ViewerTeam { get; internal set; } = -1;
        public int HiddenHeroId { get; internal set; } = -1;
        public byte Stacks { get; internal set; }
        public float VisionReductionPercent { get; internal set; }
        public float TotalDuration { get; internal set; } = HeiTalents.RedRMarkDuration;

        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            ViewerTeam >= 0 && viewerTeam == ViewerTeam;

        public override bool TryGetPersonalTargetVisionMultiplier(Unit target, out float visionMultiplier)
        {
            if (VisionReductionPercent > 0f && target != null && HiddenHeroId >= 0 && target.Id == HiddenHeroId)
            {
                visionMultiplier = Math.Clamp(1f - VisionReductionPercent / 100f, 0f, 1f);
                return true;
            }
            visionMultiplier = 1f;
            return false;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static HeiRMarkModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is HeiRMarkModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(ViewerTeam);
            w.Write(HiddenHeroId);
            w.Write(Stacks);
            w.Write(VisionReductionPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            ViewerTeam = r.ReadSByte();
            HiddenHeroId = r.ReadInt32();
            Stacks = r.ReadByte();
            VisionReductionPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (ViewerTeam < -1 || ViewerTeam > 1
                || HiddenHeroId < -1
                || Stacks > 5
                || !(VisionReductionPercent >= 0f && VisionReductionPercent <= 100f) || float.IsNaN(VisionReductionPercent)
                || !(TotalDuration >= 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Hei R mark modifier.");
        }
    }
}
