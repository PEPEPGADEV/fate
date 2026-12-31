using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ModifierSourceKind : byte
    {
        None = 0,
        HeroAbility = 1,
        MasterAbility = 2,
        Item = 3,
    }

    public abstract class Modifier
    {
        internal int CachedTypeId = -1;
        internal bool IsAttached;
        public Unit Parent { get; internal set; }
        public Unit Caster { get; internal set; }
        /// <summary>Simulated seconds left, on the parent's clock.</summary>
        public float Remaining { get; internal set; }
        /// <summary>Optional caster ability index attributed to damage dealt by this modifier (for Death Recap).</summary>
        internal virtual int DamageRecapAbilityIndex(Unit caster) => -1;

        /// <summary>
        /// Resolves the originating ability or item for HUD presentation. By default derives from
        /// <see cref="DamageRecapAbilityIndex"/> on <see cref="Caster"/>; multi-source modifiers override this.
        /// </summary>
        public virtual bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            int ab = DamageRecapAbilityIndex(Caster);
            if (ab >= 0)
            {
                kind = Caster != null && Caster.Kind == UnitKind.Master
                    ? ModifierSourceKind.MasterAbility
                    : ModifierSourceKind.HeroAbility;
                index = (short)ab;
                return true;
            }
            kind = ModifierSourceKind.None;
            index = -1;
            return false;
        }

        internal static void WriteSource(BinaryWriter w, ModifierSourceKind kind, short index)
        {
            if (kind == ModifierSourceKind.None || index < 0
                || (kind == ModifierSourceKind.Item && (index < 1 || index > (short)ItemCatalog.MaxItemId)))
            {
                w.Write((byte)ModifierSourceKind.None);
                w.Write((short)-1);
                return;
            }
            w.Write((byte)kind);
            w.Write(index);
        }

        internal static void ReadSource(BinaryReader r, out ModifierSourceKind kind, out short index)
        {
            byte k = r.ReadByte();
            short idx = r.ReadInt16();
            if (k > (byte)ModifierSourceKind.Item || idx < -1 || idx > 512
                || (k == (byte)ModifierSourceKind.None && idx != -1)
                || (k != (byte)ModifierSourceKind.None && idx < 0)
                || (k == (byte)ModifierSourceKind.Item && (idx < 1 || idx > (short)ItemCatalog.MaxItemId)))
                throw new InvalidDataException("Bad modifier source.");
            kind = (ModifierSourceKind)k;
            index = idx;
        }

        public virtual bool Stuns => false;
        /// <summary>Blocks movement and dash abilities while active without stunning (targets can still cast non-dash skills, shields, and items).</summary>
        public virtual bool Roots => false;
        public virtual bool Silences => false;
        public virtual bool Disarms => false;
        public virtual bool DisablesPassives => false;
        public virtual bool DisablesHealing => false;
        /// <summary>Blocks blinks and teleport seals while active (Dimensional Lock).</summary>
        public virtual bool DisablesTeleport => false;
        public virtual bool BlocksActions => false;
        /// <summary>True when this modifier protects <see cref="Parent"/> like an active combo (untargetable, invulnerable, no unit collision).</summary>
        public virtual bool GrantsComboProtection => false;
        /// <summary>True when this modifier grants invulnerable protection like <see cref="ProtectionModifier"/>.</summary>
        public virtual bool GrantsProtection => false;
        /// <summary>True when <see cref="Parent"/> must not activate ground/world proximity objects (Strashilka, Squash, Hitogami Rat, traps, electrified props, dagger wires).</summary>
        public virtual bool IgnoresGroundObjectTriggers => false;
        public virtual bool Anchors => false;
        /// <summary>True when this modifier temporarily revokes both common seals and Master abilities on <see cref="Parent"/>.</summary>
        public virtual bool RevokesMasterAbilities => false;
        public virtual bool GrantsUncancelableInvisibility => false;
        /// <summary>True when this modifier makes invisibility immune to True Sight (wards, Dust, reveal marks).</summary>
        public virtual bool IgnoresTrueSight => false;
        /// <summary>True while this modifier optically blends the unit into the environment (chameleon camouflage).</summary>
        public virtual bool GrantsCamouflage => false;
        /// <summary>True when this camouflage modifier also evades non-direct AoE/skillshots (<see cref="Simulation.IsDirectOnlyFrom"/>). Defaults to <see cref="GrantsCamouflage"/>.</summary>
        public virtual bool GrantsCamouflageDirectOnly => GrantsCamouflage;
        /// <summary>True while this modifier disguises a living unit as dead to enemies (top bar, fake corpse).</summary>
        public virtual bool FakesDeathToEnemies => false;
        /// <summary>True while this modifier banishes/hides the unit from the map (untargetable, e.g. dragged into a zipper).</summary>
        public virtual bool HidesFromMap => false;
        public virtual bool SurvivesDeath => false;
        /// <summary>False when a modifier that survives hero death must still be cleared on round reset.</summary>
        public virtual bool SurvivesRoundReset => SurvivesDeath;
        public virtual bool InfiniteDuration => false;
        public virtual float VerticalOffset => 0f;
        public virtual float StrengthBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_STATS_AGILITY_BONUS.</summary>
        public virtual float AgilityBonus => 0f;
        public virtual float IntelligenceBonus => 0f;
        /// <summary>Additive percentage modifier on Strength, Agility and Intelligence (e.g. -20 or +15).</summary>
        public virtual float AllStatsPercent => 0f;
        /// <summary>Additive percentage modifier on ability cooldowns (+20 = 20% longer, -15 = 15% CDR).</summary>
        public virtual float CooldownPercent => 0f;
        /// <summary>Multiplicative factor on active cooldown tick speed (e.g. 2 = cooldowns recover twice as fast).</summary>
        public virtual float CooldownTickRateMultiplier => 1f;
        /// <summary>Additive magic resistance modifier (0.005 = +0.5% MR; negative reduces MR).</summary>
        public virtual float MagicResistanceBonus => 0f;
        /// <summary>Dota MODIFIER_PROPERTY_MOVESPEED_ABSOLUTE; negative: none.</summary>
        public virtual float MoveSpeedAbsolute => -1f;
        public virtual float MoveSpeedBonus => 0f;
        /// <summary>Raises the unit's move speed cap above <see cref="Unit.DefaultMoveSpeedCap"/> when positive (e.g. 1000 for Master Len).</summary>
        public virtual float MoveSpeedCap => 0f;
        /// <summary>Hard upper ceiling on <see cref="Unit.CurrentMoveSpeed"/> when &gt;= 0, overriding buffs, haste, absolute speeds, and slow immunity; negative means uncapped.</summary>
        public virtual float MoveSpeedHardCap => -1f;
        // T slows movement and turning independently of action clocks.
        public virtual float MoveSpeedPercent => 0f;
        /// <summary>Additive percentage modifier on cast-point progression speed (e.g. -30 slows cast points by 30%).</summary>
        public virtual float CastSpeedPercent => 0f;
        /// <summary>True when this modifier grants immunity to move-speed slows (not time slows).</summary>
        public virtual bool IgnoresMoveSpeedSlows => false;
        public virtual float TurnRatePercent => 0f;
        /// <summary>Additive percentage modifier on dash speed (e.g. -20 slows all dashes by 20%).</summary>
        public virtual float DashSpeedPercent => 0f;
        /// <summary>Multiplicative factor on the parent unit's effective <see cref="Unit.TimeScale"/> (1 = normal, 0.25 = 75% time slow).</summary>
        public virtual float UnitTimeScaleFactor => 1f;
        /// <summary>Additive percentage modifier on unit vision radius (e.g. -75 reduces vision to 25% of base).</summary>
        public virtual float VisionRadiusPercent => 0f;
        /// <summary>Additive flat modifier on unit vision radius in game units (e.g. +600).</summary>
        public virtual float VisionRadiusBonus => 0f;
        /// <summary>Maximum vision radius cap in game units when &gt;= 0 (e.g. 200 for blind/near-sight); negative means uncapped.</summary>
        public virtual float VisionRadiusCap => -1f;
        /// <summary>True when this modifier isolates <see cref="Parent"/> to personal-only vision (no allies, wards, base, or capture zone).</summary>
        public virtual bool IsolatesOwnerVision => false;
        /// <summary>
        /// Optional per-target sight reduction applied by a debuff on the viewer: when returning true for
        /// <paramref name="target"/>, <paramref name="visionMultiplier"/> (in [0, 1], e.g. 0.25 for -75%)
        /// caps how far <see cref="Parent"/> can personally see <paramref name="target"/>, ignoring shared
        /// ally, ward, base, and capture-zone sight for that target.
        /// </summary>
        public virtual bool TryGetPersonalTargetVisionMultiplier(Unit target, out float visionMultiplier)
        {
            visionMultiplier = 1f;
            return false;
        }
        public virtual float OutgoingDamagePercent => 0f;
        public virtual float OutgoingDamageFactor => 1f;
        public virtual float OutgoingDamageFactorAgainst(Unit target) => 1f;
        public virtual bool AffectsDamageOverTime => true;
        /// <summary>True when this modifier's outgoing damage scaling also applies to active items.</summary>
        public virtual bool OutgoingDamageAppliesToItems => true;
        public virtual float IncomingDamageReductionPercent => 0f;
        public virtual float IncomingDamageAmpPercent => 0f;
        /// <summary>Source-aware incoming damage multiplier (e.g. Contract x2 from partner's allies).</summary>
        public virtual float IncomingDamageFactorFrom(Unit source, Unit sourceHero) => 1f;
        /// <summary>Grants fog-of-war visibility of <see cref="Parent"/> to <paramref name="viewerTeam"/> without granting True Sight.</summary>
        public virtual bool RevealsParentThroughFogToTeam(int viewerTeam) => false;
        /// <summary>Grants True Sight over <see cref="Parent"/> to <paramref name="viewerTeam"/> (e.g. Dust of Appearance).</summary>
        public virtual bool RevealsParentWithTrueSightToTeam(int viewerTeam) => false;
        /// <summary>Positive radius when <see cref="Parent"/> emits a True Sight aura around itself for its team.</summary>
        public virtual float TrueSightAuraRadius => 0f;
        public virtual float IncomingHealingReductionPercent => 0f;
        public virtual float BaseShopDiscountPercent => 0f;
        public virtual bool PreventsMasterReturn => false;
        public virtual bool PreventsLethalDamage => false;
        public virtual bool GrantsFreePathing => false;
        public virtual float BarrierAmount => 0f;
        public virtual float BarrierMaxAmount => 0f;
        internal virtual float BarrierAmountFor(Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel) => BarrierAmount;
        /// <summary>Stored deferred-damage wounds currently pending detonation on <see cref="Parent"/> (rendered as a grey HP-bar segment).</summary>
        public virtual float DeferredDamageAmount => 0f;
        /// <summary>Poisoned health currently tainting <see cref="Parent"/>'s remaining HP (rendered as a purple HP-bar segment and cleansed first by incoming heals).</summary>
        public virtual float PoisonedHealthAmount => 0f;
        /// <summary>Absorbs up to <paramref name="amount"/> of incoming healing before missing health is restored (e.g. cleansing poisoned health 1:1).</summary>
        internal virtual float AbsorbIncomingHeal(Simulation sim, Unit target, float amount) => 0f;
        /// <summary>Positive distance cap (in game units) beyond which hostile unit-targeted abilities and items must walk closer before locking <see cref="Parent"/>; negative means uncapped.</summary>
        public virtual float MaxHostileUnitTargetRange => -1f;
        internal virtual float AbsorbBarrier(float amount) => 0f;
        internal virtual float AbsorbBarrier(Simulation sim, float amount, Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel) =>
            AbsorbBarrier(amount);
        internal virtual float RefundBarrier(float amount) => 0f;
        public virtual float ResourceGainPercent => 0f;
        public virtual int CombatLevelBonus => 0;
        public virtual int DefenseLevelBonus => CombatLevelBonus;
        /// <summary>Maximum LVL this modifier's positive combat LVL bonus can raise an ability up to (default 5 = uncapped).</summary>
        public virtual int CombatLevelBonusCap => 5;
        /// <summary>Maximum LVL this modifier's positive defense LVL bonus can raise a defense up to (defaults to <see cref="CombatLevelBonusCap"/>).</summary>
        public virtual int DefenseLevelBonusCap => CombatLevelBonusCap;
        /// <summary>Hard ceiling on effective combat &amp; defense LVL >= 1 (LVL 0 non-clashable stays untouched; default 6 = uncapped).</summary>
        public virtual int HardCombatLevelCap => 6;
        /// <summary>True when this modifier forbids casting combo (G) abilities on <see cref="Parent"/>.</summary>
        public virtual bool BlocksComboAbilities => false;
        /// <summary>True when this modifier forbids using active item <paramref name="id"/> on <see cref="Parent"/>.</summary>
        public virtual bool BlocksItemUse(ItemId id) => false;
        /// <summary>Hero unit id currently possessing and controlling <see cref="Parent"/>, or -1 if unpossessed.</summary>
        public virtual int PossessorHeroId => -1;
        /// <summary>When &gt;= 0, overrides <see cref="Parent"/>'s outgoing combat hostility team (attacking opposing teams of this team instead of <see cref="Unit.Team"/>).</summary>
        public virtual int OutgoingHostileTeam => -1;
        /// <summary>True when <see cref="Parent"/>'s local player should remain inside a forked local delusion illusion simulation while possessed.</summary>
        public virtual bool GrantsLocalDelusionIllusion => false;
        /// <summary>Monotonic session id for <see cref="GrantsLocalDelusionIllusion"/> so consecutive possessions fork cleanly.</summary>
        public virtual byte DelusionSessionId => 0;
        /// <summary>Remaining seconds until the local delusion illusion shatters (positive infinity when not collapsing).</summary>
        public virtual float DelusionDecayRemaining => float.PositiveInfinity;
        /// <summary>Lead time in seconds before shatter during which the victim's world visibly darkens and fractures.</summary>
        public virtual float DelusionDecayLeadTime => 0f;
        /// <summary>True when this modifier marks a controllable corrupted hero copy (Heaven's Feel corruption).</summary>
        public virtual bool IsCorruptedHero => false;
        /// <summary>Hero unit id directly controlling this companion unit (e.g. a dead ally controlling their raised corrupted body), or -1 to default to the owner's hero.</summary>
        public virtual int CompanionControllerHeroId => -1;
        /// <summary>True when dead allied heroes on the same team (without a dedicated companion of their own) may also control this companion.</summary>
        internal virtual bool AllowsDeadAllyCompanionControl => false;
        /// <summary>
        /// Optional chromatic color-sever state rendered by hero shaders:
        /// <paramref name="cutCount"/> in [0..10] (1..8 progressive color-band slicing, 9 pure grayscale, 10 pure pitch black),
        /// <paramref name="hueMask"/> = 10-bit bitmask of severed spectral hue bands,
        /// <paramref name="severFlash"/> in [0..1] = brief post-cut severance pulse.
        /// </summary>
        public virtual bool TryGetChromaticDrain(out int cutCount, out int hueMask, out float severFlash)
        {
            cutCount = 0;
            hueMask = 0;
            severFlash = 0f;
            return false;
        }
        /// <summary>Full-screen chromatic drain weight [0..1] for the affected player's own camera (defaults to 1).</summary>
        public virtual float ChromaticScreenWeight => 1f;
        /// <summary>When true, negative level modifiers may reduce LVL 1 skills, items, and shields down to weak LVL 0 (instead of clamping at LVL 1).</summary>
        public virtual bool CanLowerLevelToZero => false;
        /// <summary>True when this modifier's LVL bonuses also apply to active items; hero self-buffs override to false so LVL only boosts skills.</summary>
        public virtual bool CombatLevelAppliesToItems => true;
        /// <summary>Combat/defense LVL bonus granted to this modifier's <see cref="Caster"/> whenever clashing against <see cref="Parent"/>.</summary>
        public virtual int CasterVsParentLevelBonus => 0;

        /// <summary>Optional overhead counter pill shown above the unit's HP bar (e.g. orbiting sword pool).</summary>
        public virtual bool TryGetOverheadBadge(out string prefix, out int count, out int max)
        {
            prefix = null;
            count = 0;
            max = 0;
            return false;
        }

        public virtual bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        public virtual bool RemovedOnMasterReturn => false;
        /// <summary>True when this modifier depends on its caster's ability loadout and must be stripped if the caster switches hero/master.</summary>
        internal virtual bool RemovedOnCasterLoadoutChange => false;
        internal virtual void OnDispelled(Simulation sim, Unit target) { }
        internal virtual void OnParentDefenseBlocked(Simulation sim, Unit target, Unit attacker, bool parried) { }
        internal virtual bool RemovedOnDisplace(Ability source) => false;
        internal virtual void OnDisplaced(Simulation sim, Unit target) { }
        internal virtual bool RemovedOnDamage(Unit source, float dealtDamage) => false;
        /// <summary>Called on the authority when <paramref name="parent"/> takes positive damage (after HP/barrier loss, while still alive).</summary>
        internal virtual void OnParentTookDamage(Simulation sim, Unit parent, Unit source, float dealtDamage) { }
        /// <summary>Called on the authority when <paramref name="parent"/> deals positive damage to an opposing hero.</summary>
        internal virtual void OnParentDealtHeroDamage(Simulation sim, Unit parent, Unit victimHero, float dealtDamage) { }
        /// <summary>True when dealing damage removes this modifier from the damage source.</summary>
        internal virtual bool RemovedOnDealDamage => false;
        /// <summary>Advances the modifier by <paramref name="dt"/>; returns true if the modifier should be removed from the parent.</summary>
        internal virtual bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (InfiniteDuration) return false;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }
        internal virtual void StepPostCooldown(Simulation sim, Unit unit) { }
        internal virtual void OnParentSkillCast(Simulation sim, Unit parent) { }
        internal virtual void OnParentAbilityExecuted(Simulation sim, Unit parent, Ability ability) { }
        public virtual bool CanSteerParentActive(Unit parent) => false;
        /// <summary>True when pressing <paramref name="slotIndex"/> must fire an immediate cast order directly to this modifier (bypassing normal aim/cooldown checks, e.g. allied portal Q-exit).</summary>
        public virtual bool InterceptsDirectSlotCast(Unit parent, int slotIndex) => false;
        /// <summary>Unit id of a controlled rideable vehicle whose skill bar and HP replace the parent's while active, or -1.</summary>
        public virtual int DrivenVehicleUnitId => -1;
        internal virtual bool OnParentAim(Simulation sim, Unit parent, Vector2 point) => false;
        internal virtual bool OnParentOrder(Simulation sim, Unit parent, Order order) => false;
        internal virtual bool BlocksParentOrder(Unit parent, Order order) => false;
        internal virtual bool TryInterceptParentOrder(Simulation sim, Unit parent, Order order) => false;
        /// <summary>True when this modifier disables a specific ability slot on <paramref name="parent"/>.</summary>
        public virtual bool DisablesAbilitySlot(Unit parent, int abilityIndex, Ability activeAbility) => false;
        /// <summary>Remaining disable duration (seconds) for <paramref name="abilityIndex"/>, or 0 when not disabled by this modifier.</summary>
        public virtual float DisabledSlotRemaining(Unit parent, int abilityIndex, Ability activeAbility) => 0f;
        /// <summary>True when this modifier prevents <paramref name="parent"/> from targeting, attacking, or harming <paramref name="target"/>.</summary>
        public virtual bool PreventsHarmingUnit(Simulation sim, Unit parent, Unit target) => false;
        /// <summary>True when this modifier forbids casting <paramref name="ability"/> with <paramref name="target"/>.</summary>
        public virtual bool BlocksAbilityCast(Simulation sim, Unit parent, Ability ability, CastTarget target) => false;
        /// <summary>Short UI reason label when <see cref="BlocksAbilityCast"/> or <see cref="DisablesAbilitySlot"/> rejects a cast.</summary>
        public virtual string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) => null;

        /// <summary>Extra snapshot state of the modifier type, written after the common fields.</summary>
        internal virtual void Write(BinaryWriter w) { }
        internal virtual void Read(BinaryReader r) { }
    }

    internal interface IGlobalTimeSlowModifier
    {
        float GlobalTimeFactor { get; }
        float PinnedOwnerTimeScale { get; }
    }

    /// <summary>Blocks movement, orders and casts; interrupts the current cast or dash.</summary>
    public sealed class StunModifier : Modifier
    {
        public override bool Stuns => true;
        public long CreatedTick { get; internal set; }
        public ModifierSourceKind SourceKind { get; internal set; }
        public short SourceIndex { get; internal set; } = -1;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = SourceKind;
            index = SourceIndex;
            return kind != ModifierSourceKind.None && index >= 0;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(CreatedTick);
            WriteSource(w, SourceKind, SourceIndex);
        }

        internal override void Read(BinaryReader r)
        {
            CreatedTick = r.ReadInt64();
            if (CreatedTick < 0) throw new InvalidDataException("Bad stun created tick.");
            ReadSource(r, out var kind, out var idx);
            SourceKind = kind;
            SourceIndex = idx;
        }
    }

    /// <summary>
    /// Dispellable root/airborne-lock modifier: blocks walking and stops dashes from moving the unit
    /// (dash buttons remain pressable like Hei's web trap, but do not displace the target) without stunning.
    /// </summary>
    public sealed class RootModifier : Modifier
    {
        public override bool Roots => true;
        public override float MoveSpeedAbsolute => 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            if (unit.Dash != null && !Simulation.IsRootImmuneDash(unit, unit.Dash))
                sim.EndDash(unit, DashEnd.Interrupted);
            unit.MoveTarget = null;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }
    }

    /// <summary>
    /// Lua modifier_custom_invisible: enemies do not see the unit. Ends when the unit starts a cast or
    /// deals damage (<see cref="Simulation.IssueCast"/>, <see cref="Simulation.ApplyDamage"/>).
    /// </summary>
    // shortcut: no true sight (Lua modifier_truesight): nothing reveals an invisible unit.
    public sealed class InvisibleModifier : Modifier
    {
        public ModifierSourceKind SourceKind { get; internal set; }
        public short SourceIndex { get; internal set; } = -1;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = SourceKind;
            index = SourceIndex;
            return kind != ModifierSourceKind.None && index >= 0;
        }

        internal override void Write(BinaryWriter w) => WriteSource(w, SourceKind, SourceIndex);

        internal override void Read(BinaryReader r)
        {
            ReadSource(r, out var kind, out var idx);
            SourceKind = kind;
            SourceIndex = idx;
        }
    }

    public enum ParryKind : byte { None, Deflect, Reflect, ReflectProjectiles }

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
        /// <summary>When true, blocks/parries projectiles only and lets melee attacks pass through.</summary>
        public bool ProjectilesOnly { get; internal set; }
        /// <summary>When true, unit-targeted skills (and tracking unit-targeted projectiles/dashes) bypass this defense.</summary>
        public bool BypassedByUnitTarget { get; internal set; }
        /// <summary>When true, unit-targeted enemy casts executing directly onto the defender are intercepted and parried before execution.</summary>
        public bool InterceptsUnitTargetCasts { get; internal set; }
        public ModifierSourceKind SourceKind { get; internal set; }
        public short SourceIndex { get; internal set; } = -1;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && !Persistent;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = SourceKind;
            index = SourceIndex;
            return kind != ModifierSourceKind.None && index >= 0;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            if (target != null && SourceAbility >= 0 && SourceAbility < target.abilities.Count)
                target.abilities[SourceAbility].OnDefenseEnded(sim, target);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Level);
            w.Write(Angle);
            w.Write((byte)Parry);
            w.Write(SourceAbility);
            w.Write(Persistent);
            w.Write(ProjectilesOnly);
            w.Write(BypassedByUnitTarget);
            w.Write(InterceptsUnitTargetCasts);
            WriteSource(w, SourceKind, SourceIndex);
        }

        internal override void Read(BinaryReader r)
        {
            Level = r.ReadInt32();
            Angle = r.ReadSingle();
            byte parry = r.ReadByte();
            SourceAbility = r.ReadInt32();
            Persistent = r.ReadBoolean();
            ProjectilesOnly = r.ReadBoolean();
            BypassedByUnitTarget = r.ReadBoolean();
            InterceptsUnitTargetCasts = r.ReadBoolean();
            ReadSource(r, out var kind, out var idx);
            if (Level < 0 || Level > 6 || !(Angle > 0f && Angle <= 360f) || parry > (byte)ParryKind.ReflectProjectiles
                || SourceAbility < -1 || SourceAbility >= Parent.Abilities.Count)
                throw new InvalidDataException("Bad defense modifier.");
            Parry = (ParryKind)parry;
            SourceKind = kind;
            SourceIndex = idx;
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
        public override bool RemovedOnMasterReturn => true;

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

    /// <summary>Ilyasviel F buff: hero outgoing damage %, resource gain %, and (when upgraded) +1 Combat/Defense LVL capped at LVL 2; does not affect items.</summary>
    public sealed class IlyasvielBlessingModifier : Modifier
    {
        public const int UpgradedLevelCap = 2;

        public float DamagePct { get; internal set; }
        public float GainPct { get; internal set; }
        public float TotalDuration { get; internal set; } = 15f;
        public int LevelBonus { get; internal set; } = 1;
        public override float OutgoingDamagePercent => DamagePct;
        public override bool OutgoingDamageAppliesToItems => false;
        public override float ResourceGainPercent => GainPct;
        public override int CombatLevelBonus => LevelBonus;
        public override int CombatLevelBonusCap => UpgradedLevelCap;
        public override bool CombatLevelAppliesToItems => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public static IlyasvielBlessingModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is IlyasvielBlessingModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(DamagePct);
            w.Write(GainPct);
            w.Write(TotalDuration);
            w.Write((byte)Math.Clamp(LevelBonus, 0, 5));
        }
        internal override void Read(BinaryReader r)
        {
            DamagePct = r.ReadSingle();
            GainPct = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            byte levelBonus = r.ReadByte();
            if (!(DamagePct >= 0f && DamagePct <= 500f) || !(GainPct >= 0f && GainPct <= 500f)
                || !(TotalDuration > 0f) || float.IsInfinity(TotalDuration) || levelBonus > 5)
                throw new InvalidDataException("Bad Ilyasviel blessing modifier.");
            LevelBonus = levelBonus;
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
        internal override void OnDispelled(Simulation sim, Unit target) => SettleTarget(sim, target);
        internal override void OnDisplaced(Simulation sim, Unit target) => SettleTarget(sim, target);
        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (!base.StepModifier(sim, unit, dt, ref syncTime)) return false;
            SettleTarget(sim, unit);
            return true;
        }
        internal override void StepPostCooldown(Simulation sim, Unit unit) => Step(sim, unit);

        void SettleTarget(Simulation sim, Unit unit)
        {
            if (unit != null && unit.IsAlive && sim?.Nav != null && sim.Nav.IsLoaded)
                unit.Position = sim.Nav.SettleDashPosition(unit.Position, StartPosition);
        }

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
            unit.Position = sim.SlideStep(unit, unit.Position, Direction, LenCatDash.JuggleSpeed * dt);
            if (ArcElapsed >= LenCatDash.JuggleTime - 1e-4f)
            {
                SettleTarget(sim, unit);
                unit.modifiers.Remove(this);
            }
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

    /// <summary>Reaction charm window (items/reaction_charms.lua): taking >75 raw damage in one hit or accumulating >=150 raw non-DoT damage triggers dispel + item reaction next frame.</summary>
    public sealed class ReactionCharmModifier : Modifier
    {
        public ItemId CharmId { get; internal set; }
        public float DamageThreshold { get; internal set; } = 75f;
        public float AccumulatedThreshold { get; internal set; } = 150f;
        public float AccumulatedDamage { get; internal set; }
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
            w.Write(AccumulatedThreshold);
            w.Write(AccumulatedDamage);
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
            AccumulatedThreshold = r.ReadSingle();
            AccumulatedDamage = r.ReadSingle();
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
                || !(AccumulatedThreshold >= 0f && AccumulatedThreshold <= 10000f)
                || !(AccumulatedDamage >= 0f && AccumulatedDamage <= 10000f)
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

    /// <summary>Dante's Clock (items/dante_clock.lua): snapshots HP &amp; rewindable hero resource, revives in place on expiry unless dispelled.</summary>
    public sealed class DanteClockModifier : Modifier
    {
        public float SavedHealth { get; internal set; }
        public float SavedZenitsuCharge { get; internal set; } = -1f;
        public float TotalDuration { get; internal set; } = 5f;
        public override bool SurvivesDeath => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override void OnDispelled(Simulation sim, Unit target) => target.SyncRoundRevivePending();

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
                || !float.IsFinite(SavedZenitsuCharge) || SavedZenitsuCharge < -1f || SavedZenitsuCharge > 10000f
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
            if (sim.IsAuthority && unit.IsAlive)
            {
                unit.Health = 0f;
                ItemId wardItem = unit.Loadout == Loadouts.WardSentry ? ItemId.WardSentry : ItemId.WardObserver;
                sim.EmitEvent(unit.Id, SimEventKind.ItemEffect, (int)wardItem, position: unit.Position, secondaryId: 1);
            }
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

    /// <summary>Teteriv Beer consumable heal-over-time buff: restores HP smoothly over duration, cancelled on taking damage.</summary>
    public sealed class TeterivBeerModifier : Modifier
    {
        public float HealPerSecond { get; internal set; } = 80f;
        public float TotalDuration { get; internal set; } = 5f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;
        internal override bool RemovedOnDamage(Unit source, float dealtDamage) => dealtDamage > 0f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            float rem = Math.Max(0f, Remaining);
            bool finishing = rem - dt <= 1e-4f;
            float step = finishing ? rem : dt;
            if (sim.IsAuthority && step > 0f && HealPerSecond > 0f)
                sim.Heal(unit, HealPerSecond * step);
            Remaining = rem - dt;
            return finishing;
        }

        public static TeterivBeerModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is TeterivBeerModifier b) return b;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(HealPerSecond);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            HealPerSecond = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(HealPerSecond >= 0f && HealPerSecond <= 10000f) || !(TotalDuration > 0f && TotalDuration <= 120f))
                throw new InvalidDataException("Bad Teteriv beer modifier.");
        }
    }

    /// <summary>Round-start movement boost (+300 move speed for 15 s; countdown pauses during Buy Phase).</summary>
    public sealed class RoundStartHasteModifier : Modifier
    {
        public override float MoveSpeedBonus => RoundState.RoundStartMoveSpeedBonus;
        public override float MoveSpeedCap => 1000f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim.Rounds.InBuyPhase) return false;
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        public static RoundStartHasteModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is RoundStartHasteModifier h) return h;
            return null;
        }
    }

    /// <summary>
    /// Dispellable heavy movement-speed slow applied by electrified conductive map props on shock
    /// (replaces micro-stun so casts are not interrupted while contact still punishes positioning).
    /// </summary>
    public sealed class ElectrifiedPropSlowModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 0.45f;
        public float SlowPercent { get; internal set; } = 99f;
        public ModifierSourceKind SourceKind { get; internal set; }
        public short SourceIndex { get; internal set; } = -1;

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = SourceKind;
            index = SourceIndex;
            return kind != ModifierSourceKind.None && index >= 0;
        }

        public static ElectrifiedPropSlowModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is ElectrifiedPropSlowModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(SlowPercent);
            WriteSource(w, SourceKind, SourceIndex);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            ReadSource(r, out var kind, out var idx);
            if (!(TotalDuration > 0f && TotalDuration <= 15f && SlowPercent >= 0f && SlowPercent <= 99f))
                throw new InvalidDataException("Bad electrified prop slow modifier.");
            SourceKind = kind;
            SourceIndex = idx;
        }
    }

    /// <summary>Duel Event Pig Merchant Horse Motivation (+15 all stats for 60 s, unpurgable).</summary>
    public sealed class DuelHorseMotivationModifier : Modifier
    {
        public override float StrengthBonus => DuelState.HorseAllStatsBonus;
        public override float AgilityBonus => DuelState.HorseAllStatsBonus;
        public override float IntelligenceBonus => DuelState.HorseAllStatsBonus;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static DuelHorseMotivationModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is DuelHorseMotivationModifier m) return m;
            return null;
        }
    }

    /// <summary>Duel Event Pig Merchant Horse Disrespect (-15 all stats for 60 s on enemy duelist, unpurgable).</summary>
    public sealed class DuelHorseDisrespectModifier : Modifier
    {
        public override float StrengthBonus => -DuelState.HorseAllStatsBonus;
        public override float AgilityBonus => -DuelState.HorseAllStatsBonus;
        public override float IntelligenceBonus => -DuelState.HorseAllStatsBonus;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static DuelHorseDisrespectModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is DuelHorseDisrespectModifier m) return m;
            return null;
        }
    }

    /// <summary>Duel Event Pig Merchant Trained Assassin knee-breaker (-100 flat move speed for 30 s, undispellable, reveals victim).</summary>
    public sealed class DuelKneeBrokenModifier : Modifier
    {
        public override float MoveSpeedBonus => -DuelState.AssassinSlowAmount;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            Parent != null && viewerTeam >= 0 && viewerTeam != Parent.Team;
        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            Parent != null && viewerTeam >= 0 && viewerTeam != Parent.Team;

        public static DuelKneeBrokenModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is DuelKneeBrokenModifier m) return m;
            return null;
        }
    }

    /// <summary>Round 8 Duel Pig Merchant Tag-In intrusion (benched ally enters ZoneDuel for 3 s, then returns to lobby).</summary>
    public sealed class DuelIntrusionModifier : Modifier
    {
        public static DuelIntrusionModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is DuelIntrusionModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                if (sim != null && sim.IsAuthority && unit != null)
                    sim.ReturnIntrudingDuelAlly(unit);
                return true;
            }
            return false;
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
            Register<TremorReverbDebuffModifier>();
            Register<LiShuwenDisorientModifier>();
            Register<LiShuwenShredModifier>();
            Register<LiShuwenTStanceModifier>();
            Register<LeiHengPassiveStatsModifier>();
            Register<BurnModifier>();
            Register<LeiHengPreyModifier>();
            Register<LeiHengSlowModifier>();
            Register<LeiHengComboHoldModifier>();
            Register<LeiHengInnerStrengthModifier>();
            Register<LeiHengShinModifier>();
            Register<LeiHengOverheatModifier>();
            Register<TeterivBeerModifier>();
            Register<ShiroEvolutionModifier>();
            Register<ShiroSwordOrbitModifier>();
            Register<LiShuwenComboHoldModifier>();
            Register<IkkiShuraDrainModifier>();
            Register<LiShuwenShadowBlindModifier>();
            Register<LiShuwenTSlowModifier>();
            Register<RoundStartHasteModifier>();
            Register<LiShuwenRVisionModifier>();
            Register<LenPassiveModifier>();
            Register<ContractModifier>();
            Register<TohsakaGuardBuffModifier>();
            Register<KawarimiStealthModifier>();
            Register<BatMarkModifier>();
            Register<BatRecastModifier>();
            Register<DustRevealModifier>();
            Register<MetalBatSpiritAuraModifier>();
            Register<MetalBatUndyingModifier>();
            RegisterRetired("MetalBatComboHoldModifier");
            Register<MetalBatLaunchedModifier>();
            Register<MetalBatCrippledModifier>();
            Register<MetalBatBarrierModifier>();
            Register<MetalBatHasteModifier>();
            Register<ZenitsuMarkSlowModifier>();
            Register<BillyQuickTurnModifier>();
            Register<BillySkedaddleBuffModifier>();
            Register<BillyTripleShotSlowModifier>();
            RegisterRetired("BillyDimensionalLockModifier");
            Register<BillyHighnoonSlowModifier>();
            Register<BillyThundererMarkModifier>();
            Register<BillyThundererSlowModifier>();
            Register<BillyEscapeBlindModifier>();
            Register<BillyWantedRewardModifier>();
            Register<BillyStashHasteModifier>();
            Register<RicardoVendettaModifier>();
            RegisterRetired("RicardoBleedModifier");
            RegisterRetired("RicardoSoundtrackModifier");
            Register<RicardoBarrierModifier>();
            Register<RicardoSlowModifier>();
            Register<RicardoGrabHoldModifier>();
            Register<RicardoFamilyGuardModifier>();
            Register<RicardoTattooOverloadModifier>();
            Register<RicardoTattooCrashModifier>();
            Register<RicardoStrictRulePenaltyModifier>();
            Register<HeiWireTetherModifier>();
            Register<HeiAmbushModifier>();
            Register<HeiFakeDeathModifier>();
            RegisterRetired("HeiRStormSlowModifier");
            Register<HeiWebTrapModifier>();
            Register<HeiBlackoutModifier>();
            Register<HeiShadowExitHasteModifier>();
            Register<HeiAirComboModifier>();
            Register<HeiDaggerWireSlowModifier>();
            Register<KaleidoscopeModifier>();
            Register<SquashFlattenedModifier>();
            Register<HeiComboPropSlowModifier>();
            Register<IkkiBookEmpowerModifier>();
            Register<RinFieldLockModifier>();
            Register<BrunoZipperGrabModifier>();
            Register<BrunoZipperHookModifier>();
            Register<BrunoSlamHoldModifier>();
            Register<BrunoArrivederciHoldModifier>();
            Register<BrunoStandBarrierModifier>();
            Register<BrunoRushHoldModifier>();
            Register<RootModifier>();
            Register<BrunoZipperMarkModifier>();
            Register<BrunoZipperMineModifier>();
            Register<BrunoAllyPortalModifier>();
            Register<BrunoAllyPortalCooldownModifier>();
            Register<BrunoBodyZipperModifier>();
            Register<BrunoZipperRipSlowModifier>();
            Register<ZenitsuCloseTSlowModifier>();
            Register<ElectrifiedPropSlowModifier>();
            Register<LenSleepMarkModifier>();
            Register<LenSnowstormDebuffModifier>();
            Register<LenSleepSightModifier>();
            Register<LenSnowstormIntroModifier>();
            Register<HeiRMarkModifier>();
            Register<DuelHorseMotivationModifier>();
            Register<DuelKneeBrokenModifier>();
            Register<DuelIntrusionModifier>();
            Register<DuelHorseDisrespectModifier>();
            Register<ZenitsuStoredDamageModifier>();
            Register<TohnoShikiRSlowModifier>();
            Register<TohnoMysticEyesModifier>();
            Register<ShiroAvalonModifier>();
            Register<TohnoResonanceModifier>();
            RegisterRetired("TohnoAnemiaModifier");
            Register<TohnoVoidBanishModifier>();
            Register<HitogamiPoisonModifier>();
            Register<RohanRippedPageModifier>();
            Register<RohanSafetyLockModifier>();
            Register<RohanInspirationModifier>();
            Register<RohanArtBookModifier>();
            Register<RohanThrowCarryModifier>();
            Register<RohanThrowSlowModifier>();
            Register<RohanWrittenRuleModifier>();
            // Retire the five legacy command IDs without renumbering later modifiers.
            for (int i = 0; i < 5; i++)
                RegisterRetired("RohanCommand");
            Register<RohanPaperMarkModifier>();
            Register<RohanPunchHoldModifier>();
            Register<RohanCursorModifier>();
            Register<RohanHealthModifier>();
            Register<RohanFriendlyFireModifier>();
            Register<RohanInventoryModifier>();
            Register<RohanDoublesModifier>();
            Register<RohanCooldownModifier>();
            Register<RohanCirclesModifier>();
            Register<RohanSoundModifier>();
            Register<RohanArtSlowModifier>();
            Register<RohanComboAwakenedModifier>();
            Register<RohanHarmfulArtModifier>();
            Register<RohanComboTimeStopModifier>();
            Register<RohanAllyRuleModifier>();
            Register<RohanPlotArmorModifier>();
            Register<RohanWAllyBarrierModifier>();
            Register<RohanProtagonistModifier>();
            Register<RohanMontageModifier>();
            Register<RohanSecondWindModifier>();
            Register<RohanOffscreenModifier>();
            Register<RohanOmniscientModifier>();
            Register<TohnoDeferredDamageModifier>();
            Register<ValencinaIncisionModifier>();
            Register<PepsimanRunnerModifier>();
            Register<PepsimanVendingModifier>();
            RegisterRetired("PepsimanTargetMachineModifier");
            Register<BigPepsiCanDriverModifier>();
            Register<BigPepsiCanVehicleModifier>();
            Register<PepsimanEventHeroModifier>();
            Register<KiraContactBombModifier>();
            Register<KiraHeatMarkModifier>();
            Register<KiraLeftHandWeightModifier>();
            RegisterRetired("KiraTailoredStrideModifier");
            Register<KiraBitesTheDustHostModifier>();
            Register<KiraFatedExplosionModifier>();
            Register<KiraRushHoldModifier>();
            Register<KiraBtdTimeStopModifier>();
            Register<KiraSeveredHandStealthModifier>();
            Register<KiraAirShieldModifier>();
            Register<KiraAllyBombModifier>();
            RegisterRetired("TohnoSchizoRouteModifier");
            Register<MansionBeaconVisionModifier>();
            Register<MansionEventHeroModifier>();
            Register<MansionBeaconHealModifier>();
            Register<OkadaManslayerModifier>();
            Register<OkadaIaidoStanceModifier>();
            Register<OkadaSkyVisionModifier>();
            Register<OkadaUltProtectModifier>();
            Register<OkadaComboHoldModifier>();
            Register<OkadaComboProtectModifier>();
            Register<OkadaDelayedCutModifier>();
            Register<OkadaPostureModifier>();
            Register<OkadaSheathChargeModifier>();
            Register<PepsimanColaMarkModifier>();
            Register<OkadaSwapHasteModifier>();
            Register<OkadaPincerShredModifier>();
            Register<OkadaDomainSlowModifier>();
            Register<BuildingRiftModifier>();
            Register<CorruptedHeroModifier>();
            Register<DarkSakuraDevourHealModifier>();
            Register<AngraGrailBossModifier>();
            Register<AngraMudSlowModifier>();
            Register<AngraGrailAbsorbModifier>();
            Register<DarkSakuraCrestWormModifier>();
            Register<HassanPoisonModifier>();
            Register<HassanWallPerchModifier>();
            RegisterRetired("HassanVortexBlindModifier");
            Register<HassanWindCloakModifier>();
            Register<HassanZabaniyaLinkModifier>();
            RegisterRetired("HassanAlamutShroudModifier");
            Register<HassanComboHoldModifier>();
            RegisterRetired("HassanMasterSenseModifier");
            Register<HassanCloakHideModifier>();
            Register<HassanCloakInvulnModifier>();
            Register<HassanZabaniyaCurseModifier>();
            Register<HassanSandCloudDebuffModifier>();
            Register<HassanDelusionStalkModifier>();
            Register<HassanDelusionPossessionModifier>();
            Register<HassanComboRecoveryModifier>();
        }

        static void Register<T>() where T : Modifier, new()
        {
            int id = factories.Count;
            ids.Add(typeof(T), id);
            factories.Add(() =>
            {
                var m = new T();
                m.CachedTypeId = id;
                return m;
            });
        }

        static void RegisterRetired(string name) =>
            factories.Add(() => throw new InvalidDataException($"Obsolete modifier: {name}."));

        internal static int IdOf(Modifier m)
        {
            int cached = m.CachedTypeId;
            if (cached >= 0) return cached;
            if (!ids.TryGetValue(m.GetType(), out int id))
                throw new InvalidOperationException($"{m.GetType().Name} is not registered in ModifierTypes.");
            m.CachedTypeId = id;
            return id;
        }

        internal static Modifier Create(int id) =>
            id >= 0 && id < factories.Count ? factories[id]() : throw new InvalidDataException($"Bad modifier type {id}.");
    }
}
