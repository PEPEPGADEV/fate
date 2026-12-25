using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Swordsmanship form synthesized by Okada Izo's Shimatsuken upon parrying an enemy ability.</summary>
    public enum OkadaShimatsukenForm : byte
    {
        /// <summary>No stolen skill loaded — executes Okada's base hitokiri forward pierce.</summary>
        None = 0,
        /// <summary>Parried an enemy dash — executes a slashing dash copying the enemy's reach, speed, and LVL.</summary>
        DashSlash = 1,
        /// <summary>Parried an enemy projectile — fires a fast iaido vacuum slash copying range, speed, and LVL.</summary>
        WindBlade = 2,
        /// <summary>Parried a targeted / gap-closing skill — forward somersault roll into a backstab thrust.</summary>
        ShadowAmbush = 3,
        /// <summary>Parried a melee / AoE strike — wide two-handed X-cleave with knockback and heal reduction.</summary>
        CrossCleaver = 4,
        /// <summary>Parried a Pure-damage or heavy ultimate — rapid 2-hit Pure flurry granting Strong Dispel on hit.</summary>
        FlurryCounter = 5,
        /// <summary>Parried a tactical / non-damaging skill — marks enemies with a Blood Scar detonated on R recast.</summary>
        DelayedCut = 6,
    }

    [Flags]
    public enum OkadaStolenTraits : byte
    {
        None = 0,
        /// <summary>Copied dash/projectile passes through terrain walls.</summary>
        PiercesTerrain = 1 << 0,
        /// <summary>Copied strike deals Pure damage.</summary>
        PureEdge = 1 << 1,
        /// <summary>Parried LVL >= 2 attack — adds brief impact stun/knockback punch.</summary>
        HeavyImpact = 1 << 2,
        /// <summary>Stolen while Manslayer or Genius Eye parry was active — empowered clone/damage boost.</summary>
        ManslayerEmpowered = 1 << 3,
        /// <summary>Yellow 8 (GeniusEye): stolen via D parry — +20% damage bonus.</summary>
        ParryMastered = 1 << 4,
        /// <summary>Yellow 8 (GeniusEye): passively sight-copied without D parry (LVL 1, can sit in separate reserve behind a parried skill).</summary>
        ObservedCopy = 1 << 5,
    }

    /// <summary>
    /// Okada R — Hybrid Shimatsuken («Симацукэн: Подражание»).
    /// Parrying or blocking any enemy ability during <see cref="OkadaD"/> steals that skill into R for 25 s:
    /// dynamically classifies the enemy's real attack delivery (dash, projectile, targeted gap-close, melee/AoE,
    /// Pure/heavy flurry, or tactical control) into one of six swordsmanship forms with inherited LVL, reach,
    /// speed, and hybrid traits, while displaying the stolen ability's exact icon and name on the R HUD slot.
    /// With Yellow 8 (<see cref="OkadaTalents.GeniusEye"/>): passively sight-copies nearby enemy hero casts into an
    /// empty R slot (LVL 1, 8 s internal CD), while D-parry steals are always Manslayer-empowered with +20% damage.
    /// </summary>
    public sealed class OkadaShimatsuken : Ability, ISlotHighlightAbility, ISandboxPresetAbility, ICastAndItemObserver
    {
        public const string Name = "okada_shimatsuken";
        public const string MimicryKvName = "okada_shimatsuken_mimicry";

        static int cachedMimicryVersion = -1;
        static readonly Dictionary<string, OkadaShimatsukenForm> cachedMimicryOverrides =
            new Dictionary<string, OkadaShimatsukenForm>(StringComparer.Ordinal);

        /// <summary>Looks up an explicit data-driven mimicry form override from <c>okada_abilities.kv.txt</c>.</summary>
        public static bool TryGetMimicryOverride(string abilityTypeName, out OkadaShimatsukenForm form)
        {
            form = OkadaShimatsukenForm.None;
            if (string.IsNullOrEmpty(abilityTypeName)) return false;
            EnsureMimicryCache();
            return cachedMimicryOverrides.TryGetValue(abilityTypeName, out form) && form != OkadaShimatsukenForm.None;
        }

        static void EnsureMimicryCache()
        {
            int ver = HeroData.Version;
            if (cachedMimicryVersion == ver) return;
            cachedMimicryVersion = ver;
            cachedMimicryOverrides.Clear();
            if (!HeroData.HasAbility(MimicryKvName)) return;
            var block = HeroData.Ability(MimicryKvName);
            if (!block.TryGetValue("AbilityValues", out var avObj) || !(avObj is Dictionary<string, object> av))
                return;
            foreach (var kv in av)
            {
                if (kv.Value is string s && Enum.TryParse<OkadaShimatsukenForm>(s.Trim(), ignoreCase: true, out var parsed)
                    && parsed != OkadaShimatsukenForm.None)
                {
                    cachedMimicryOverrides[kv.Key] = parsed;
                }
            }
        }

        // KV-backed base tuning
        const float DefaultRange = 450f;
        public float StolenCooldown { get; private set; } = 1.0f;
        public float StolenDuration { get; private set; } = 25.0f;
        public float DashAgiMult { get; private set; } = 3.10f;
        public float WindAgiMult { get; private set; } = 3.10f;
        public float AmbushAgiMult { get; private set; } = 3.60f;
        public float CleaverAgiMult { get; private set; } = 3.80f;
        public float FlurryHit1AgiMult { get; private set; } = 1.65f;
        public float FlurryHit2AgiMult { get; private set; } = 2.65f;
        public float DelayedMarkAgiMult { get; private set; } = 1.80f;
        public float DelayedBoomAgiMult { get; private set; } = 2.60f;
        public float DelayedRecastWindow { get; private set; } = 4.0f;

        // Serialized stolen-technique state
        public OkadaShimatsukenForm StolenForm { get; private set; }
        public OkadaStolenTraits StolenTraits { get; private set; }
        public int StolenLevel { get; private set; } = 1;
        public float StolenRange { get; private set; } = 550f;
        public float StolenSpeed { get; private set; } = 1800f;
        public float StolenRemaining { get; private set; }
        public int StolenSourceUnitId { get; private set; } = -1;
        public int StolenSourceAbilityIndex { get; private set; } = -1;
        public byte StolenLoadoutWireId { get; private set; }

        // Serialized active follow-up / recast / leap / tempest state
        public float DelayedRecastRemaining { get; private set; }
        public Vector2 LastBlinkOrigin { get; private set; }
        public bool LeapActive { get; private set; }
        public Vector2 LeapTargetPos { get; private set; }
        public byte TempestTicksRemaining { get; private set; }
        public float TempestTickTimer { get; private set; }
        public int TempestLevel { get; private set; } = 2;
        public bool TempestEmpowered { get; private set; }

        public float CrossCloneTimer { get; private set; }
        public Vector2 CrossCloneOrigin { get; private set; }
        public Vector2 CrossCloneDir { get; private set; } = Vector2.UnitX;
        public int CrossCloneLevel { get; private set; } = 1;
        public bool CrossClonePure { get; private set; }
        public bool CrossCloneEmpowered { get; private set; }

        public bool DashCloneActive { get; private set; }
        public Vector2 DashCloneStart { get; private set; }
        public Vector2 DashCloneEnd { get; private set; }
        public float DashCloneTimer { get; private set; }
        public int DashCloneLevel { get; private set; } = 1;
        public bool DashClonePure { get; private set; }
        public float ObserveCooldownRemaining { get; private set; }
        float castSheathMult = 1f;
        bool castParryMastered;

        const byte WindVarPure = 1 << 0;
        const byte WindVarHeavy = 1 << 1;
        const byte WindVarSide = 1 << 2;
        const byte WindVarEmpowered = 1 << 3;

        // Dash execution state (snapshot-synced with active dash)
        byte activeDashMode; // 0 = none, 1 = DashSlash, 2 = CrossCleaver AoE leap
        int dashLevel = 1;
        bool dashPure;
        bool dashHeavy;
        bool dashEmpowered;
        Vector2 leapDir = Vector2.UnitX;
        readonly HashSet<int> dashHitIds = new HashSet<int>();

        // Serialized passive sight-copy reserve slot (Yellow 8 GeniusEye — sits behind a D-parried skill and promotes into R once the active skill is spent)
        public OkadaShimatsukenForm ObservedForm { get; private set; }
        public OkadaStolenTraits ObservedTraits { get; private set; }
        public float ObservedRange { get; private set; } = 550f;
        public float ObservedSpeed { get; private set; } = 1800f;
        public float ObservedRemaining { get; private set; }
        public int ObservedSourceUnitId { get; private set; } = -1;
        public int ObservedSourceAbilityIndex { get; private set; } = -1;
        public byte ObservedLoadoutWireId { get; private set; }

        public bool HasStolenMove => StolenForm != OkadaShimatsukenForm.None && StolenRemaining > 1e-4f;
        public bool HasObservedReserve => ObservedForm != OkadaShimatsukenForm.None && ObservedRemaining > 1e-4f;
        public bool IsActiveStolenObserved => HasStolenMove && (StolenTraits & OkadaStolenTraits.ObservedCopy) != 0;
        public bool CanDetonateDelayedCut => DelayedRecastRemaining > 1e-4f;
        public bool IsTempestActive => TempestTicksRemaining > 0;

        public int CombatLevel { get; private set; } = 1;
        public override int BaseCombatLevel => CombatLevel;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DefaultRange;

        public static OkadaShimatsuken FromData() => new OkadaShimatsuken
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            StolenCooldown = HeroData.Value(Name, "stolen_cooldown"),
            StolenDuration = HeroData.Value(Name, "stolen_duration"),
            DashAgiMult = HeroData.Value(Name, "dash_agi_mult"),
            WindAgiMult = HeroData.Value(Name, "wind_agi_mult"),
            AmbushAgiMult = HeroData.Value(Name, "ambush_agi_mult"),
            CleaverAgiMult = HeroData.Value(Name, "cleaver_agi_mult"),
            FlurryHit1AgiMult = HeroData.Value(Name, "flurry_hit1_agi_mult"),
            FlurryHit2AgiMult = HeroData.Value(Name, "flurry_hit2_agi_mult"),
            DelayedMarkAgiMult = HeroData.Value(Name, "delayed_mark_agi_mult"),
            DelayedBoomAgiMult = HeroData.Value(Name, "delayed_boom_agi_mult"),
            DelayedRecastWindow = HeroData.Value(Name, "delayed_recast_window"),
        };

        public static OkadaShimatsuken Of(Unit u) => u?.FindAbility<OkadaShimatsuken>();

        public Unit FindDeathblowTarget(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (sim == null || caster == null || !caster.IsAlive || !OkadaTalents.HasSteelRhythm(caster))
                return null;
            float maxRangeSq = OkadaTalents.SteelRhythmDeathblowDashRange * OkadaTalents.SteelRhythmDeathblowDashRange;
            Unit best = null;
            float bestAimSq = float.MaxValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (!sim.IsVisibleTo(u, caster)) continue;
                var posture = OkadaPostureModifier.Of(u, caster);
                if (posture == null || !posture.IsBroken) continue;
                float reach = OkadaTalents.SteelRhythmDeathblowDashRange + u.HullRadius;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > reach * reach)
                    continue;
                float aimSq = Vector2.DistanceSquared(aimPoint, u.Position);
                if (aimSq < bestAimSq)
                {
                    bestAimSq = aimSq;
                    best = u;
                }
            }
            return best;
        }

        public bool HasDeathblowTargetInRange(Unit caster) =>
            !CanDetonateDelayedCut && FindDeathblowTarget(caster?.ownerSim, caster, caster?.Position ?? Vector2.Zero) != null;

        public override int EffectiveCombatLevel(Unit caster)
        {
            if (HasDeathblowTargetInRange(caster)) return Simulation.BoostCombatLevel(caster, 3);
            if (CanDetonateDelayedCut) return Simulation.BoostCombatLevel(caster, Math.Clamp(StolenLevel > 0 ? StolenLevel : 2, 1, 3));
            if (!HasStolenMove) return Simulation.BoostCombatLevel(caster, CombatLevel);
            return Simulation.BoostCombatLevel(caster, Math.Clamp(StolenLevel, 1, 3));
        }

        public override DamageKind DamageKindFor(Unit caster)
        {
            if (HasDeathblowTargetInRange(caster)) return DamageKind.Pure;
            if (CanDetonateDelayedCut) return DamageKind.Pure;
            if (!HasStolenMove) return DamageKind.Magical;
            if (StolenForm == OkadaShimatsukenForm.FlurryCounter || (StolenTraits & OkadaStolenTraits.PureEdge) != 0)
                return DamageKind.Pure;
            return DamageKind.Magical;
        }

        public float EffectiveStolenRange(Unit caster) =>
            StolenRange * (OkadaTalents.HasBladeMirror(caster) ? (1f + OkadaTalents.BladeMirrorRangeBonus) : 1f);

        public float EffectiveStolenDamageMultiplier(Unit caster) =>
            OkadaTalents.HasBladeMirror(caster) ? (1f + OkadaTalents.BladeMirrorDamageBonus) : 1f;

        public override bool RequiresUnitTargetFor(Unit caster) =>
            !HasDeathblowTargetInRange(caster) && HasStolenMove && !CanDetonateDelayedCut && StolenForm == OkadaShimatsukenForm.ShadowAmbush;

        public override float UnitCastRangeFor(Unit caster) =>
            RequiresUnitTargetFor(caster)
                ? Math.Clamp(StolenRange, 550f, 800f) * (OkadaTalents.HasBladeMirror(caster) ? (1f + OkadaTalents.BladeMirrorRangeBonus) : 1f)
                : 0f;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (!RequiresUnitTargetFor(caster)) return true;
            var u = target.Unit;
            if (u == null || !u.IsAlive || !caster.IsSkillOpponent(u) || u.Kind == UnitKind.Ward) return false;
            return sim.CanHitEnemy(caster, u, isDirect: true) && !u.IsComboProtected;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (!RequiresUnitTargetFor(caster)) return true;
            if (caster.IsTeleportLocked || caster.IsRooted) return false;
            if (!CanTarget(sim, caster, target)) return false;
            float maxR = UnitCastRangeFor(caster) + 220f;
            return Vector2.DistanceSquared(caster.Position, target.Unit.Position) <= maxR * maxR;
        }

        public override float CastTimeFor(Unit caster)
        {
            if (HasDeathblowTargetInRange(caster)) return 0.06f;
            if (CanDetonateDelayedCut) return 0.10f;
            if (!HasStolenMove) return 0.14f;
            return StolenForm switch
            {
                OkadaShimatsukenForm.DashSlash => 0.08f,
                OkadaShimatsukenForm.WindBlade => 0.16f,
                OkadaShimatsukenForm.ShadowAmbush => 0.08f,
                OkadaShimatsukenForm.CrossCleaver => 0.12f,
                OkadaShimatsukenForm.FlurryCounter => 0.06f,
                OkadaShimatsukenForm.DelayedCut => 0.14f,
                _ => 0.14f,
            };
        }

        public override float RangeHintFor(Unit caster)
        {
            if (HasDeathblowTargetInRange(caster)) return OkadaTalents.SteelRhythmDeathblowDashRange;
            if (CanDetonateDelayedCut) return 1500f;
            if (!HasStolenMove) return DefaultRange;
            return EffectiveStolenRange(caster);
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (!LeapActive || unit == null || owner == null || unit.Id != owner.Id) return 0f;
            var dash = unit.Dash;
            if (dash == null || dash.Params.Duration <= 1e-4f) return 0f;
            float u = Math.Clamp(dash.Elapsed / dash.Params.Duration, 0f, 1f);
            return 310f * 4f * u * (1f - u);
        }

        public override float EffectiveCooldown(Unit caster) =>
            HasDeathblowTargetInRange(caster) || HasStolenMove || CanDetonateDelayedCut ? StolenCooldown : Cooldown;

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            HasDeathblowTargetInRange(caster) || HasStolenMove || CanDetonateDelayedCut || IsTempestActive;

        public override (int current, int max) SlotCounter(Unit caster) =>
            HasStolenMove && HasObservedReserve ? (2, 2)
            : HasStolenMove ? (1, 1)
            : (0, 0);

        public override string SlotBadgeText(Unit caster)
        {
            if (HasDeathblowTargetInRange(caster)) return "КАЗНЬ";
            if (CanDetonateDelayedCut) return "ВЗР!";
            if (!HasStolenMove) return null;
            return StolenForm switch
            {
                OkadaShimatsukenForm.DashSlash => "РЫВ",
                OkadaShimatsukenForm.WindBlade => "ВОЛН",
                OkadaShimatsukenForm.ShadowAmbush => "ТЕНЬ",
                OkadaShimatsukenForm.CrossCleaver => "ПРЫЖ",
                OkadaShimatsukenForm.FlurryCounter => "ВИХР",
                OkadaShimatsukenForm.DelayedCut => "ЗАР",
                _ => null,
            };
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (CanDetonateDelayedCut && DelayedRecastWindow > 1e-4f)
            {
                remainingSeconds = DelayedRecastRemaining;
                return Math.Clamp(DelayedRecastRemaining / DelayedRecastWindow, 0f, 1f);
            }
            if (HasStolenMove && StolenDuration > 1e-4f)
            {
                remainingSeconds = StolenRemaining;
                return Math.Clamp(StolenRemaining / StolenDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        /// <summary>Resolves the original stolen enemy ability in <paramref name="world"/> for HUD icon and title display.</summary>
        public bool TryResolveStolenSource(Simulation world, out Unit sourceOwner, out Ability sourceAbility) =>
            TryResolveSourceById(world, StolenSourceUnitId, StolenSourceAbilityIndex, out sourceOwner, out sourceAbility);

        /// <summary>Resolves the queued passive reserve enemy ability (Yellow 8 GeniusEye) in <paramref name="world"/>.</summary>
        public bool TryResolveObservedReserveSource(Simulation world, out Unit sourceOwner, out Ability sourceAbility) =>
            TryResolveSourceById(world, ObservedSourceUnitId, ObservedSourceAbilityIndex, out sourceOwner, out sourceAbility);

        static bool TryResolveSourceById(Simulation world, int unitId, int abilityIndex, out Unit sourceOwner, out Ability sourceAbility)
        {
            sourceOwner = null;
            sourceAbility = null;
            if (world == null || unitId < 0 || abilityIndex < 0) return false;
            var u = world.GetUnit(unitId);
            if (u == null || abilityIndex >= u.Abilities.Count) return false;
            sourceOwner = u;
            sourceAbility = u.Abilities[abilityIndex];
            return sourceAbility != null;
        }

        /// <summary>
        /// Yellow 8 (<see cref="OkadaTalents.GeniusEye"/>): passively sight-copies an enemy hero ability cast
        /// within 600 u of Okada (or 320 u of any active W decoy) at LVL 1 (8 s internal CD).
        /// Loads into active R if empty, or caches into the separate passive reserve slot behind an active D-parried skill.
        /// </summary>
        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability)
        {
            if (sim == null || !sim.IsAuthority || owner == null || caster == null || ability == null) return;
            if (!owner.IsAlive || owner.ArePassivesDisabled || !OkadaTalents.HasGeniusEye(owner)) return;
            if (caster.Kind != UnitKind.Hero || !sim.AreHostile(owner, caster) || !caster.IsAlive) return;
            if (ability.IsPassiveFor(caster) || ability.IsComboFor(caster) || ability.IsHiddenSlot(caster)) return;
            if (!sim.IsVisibleTo(caster, owner)) return;
            if (ObserveCooldownRemaining > 1e-4f) return;
            // Already holding a passively observed copy (either active in R or queued in reserve).
            if (IsActiveStolenObserved || HasObservedReserve) return;

            float obsSq = OkadaTalents.GeniusEyeObserveRadius * OkadaTalents.GeniusEyeObserveRadius;
            bool inRange = Vector2.DistanceSquared(owner.Position, caster.Position) <= obsSq;
            if (!inRange)
            {
                var okW = OkadaW.Of(owner);
                if (okW != null && okW.DecoyCount > 0)
                {
                    float decSq = OkadaTalents.GeniusEyeDecoyObserveRadius * OkadaTalents.GeniusEyeDecoyObserveRadius;
                    for (int i = 0; i < okW.DecoyCount; i++)
                    {
                        if (Vector2.DistanceSquared(okW.GetDecoy(i).Position, caster.Position) <= decSq)
                        {
                            inRange = true;
                            break;
                        }
                    }
                }
            }
            if (!inRange) return;

            int abIdx = caster.abilities.IndexOf(ability);
            StealFromObserve(sim, owner, caster, ability, abIdx);
        }

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId) { }

        void StealFromObserve(Simulation sim, Unit caster, Unit enemyHero, Ability enemyAbility, int enemyAbilityIndex)
        {
            bool intoReserve = HasStolenMove || CanDetonateDelayedCut;
            ClassifyAndLoadStolen(sim, caster, enemyHero, enemyHero, enemyAbility, enemyAbilityIndex,
                isProjectile: false, isDash: false, attackLevel: 1, fromParry: false, loadIntoReserve: intoReserve);
            ObserveCooldownRemaining = OkadaTalents.GeniusEyeObserveCooldown;
        }

        /// <summary>
        /// Hybrid classification: inspects the parried enemy ability's real delivery, combat level, damage kind,
        /// range, and terrain behavior (100% hero-agnostic) and loads the matching Shimatsuken form into R.
        /// Under Yellow 8 (<see cref="OkadaTalents.GeniusEye"/>), any passively observed move currently sitting in R
        /// is preserved in the separate reserve slot so it drops back into R after the parried move is cast.
        /// </summary>
        internal void StealFromParry(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner,
            Ability enemyAbility, int enemyAbilityIndex, bool isProjectile, bool isDash, int attackLevel)
        {
            if (OkadaTalents.HasGeniusEye(caster) && IsActiveStolenObserved && !CanDetonateDelayedCut)
                DemoteActiveObservedToReserve();

            ClassifyAndLoadStolen(sim, caster, attacker, abilityOwner, enemyAbility, enemyAbilityIndex,
                isProjectile, isDash, attackLevel, fromParry: true, loadIntoReserve: false);
        }

        void DemoteActiveObservedToReserve()
        {
            ObservedForm = StolenForm;
            ObservedTraits = StolenTraits | OkadaStolenTraits.ObservedCopy;
            ObservedRange = StolenRange;
            ObservedSpeed = StolenSpeed;
            ObservedRemaining = StolenRemaining;
            ObservedSourceUnitId = StolenSourceUnitId;
            ObservedSourceAbilityIndex = StolenSourceAbilityIndex;
            ObservedLoadoutWireId = StolenLoadoutWireId;
        }

        void TryPromoteObservedReserve()
        {
            if (HasStolenMove || CanDetonateDelayedCut || !HasObservedReserve) return;
            StolenForm = ObservedForm;
            StolenTraits = ObservedTraits | OkadaStolenTraits.ObservedCopy;
            StolenLevel = 1;
            StolenRange = ObservedRange;
            StolenSpeed = ObservedSpeed;
            StolenRemaining = ObservedRemaining;
            StolenSourceUnitId = ObservedSourceUnitId;
            StolenSourceAbilityIndex = ObservedSourceAbilityIndex;
            StolenLoadoutWireId = ObservedLoadoutWireId;
            ClearObservedReserve();
        }

        void ClassifyAndLoadStolen(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner,
            Ability enemyAbility, int enemyAbilityIndex, bool isProjectile, bool isDash, int attackLevel, bool fromParry, bool loadIntoReserve)
        {
            if (sim == null || caster == null || enemyAbility == null) return;

            var dmgKind = enemyAbility.DamageKindFor(abilityOwner);
            float hintRange = enemyAbility.RangeHintFor(abilityOwner);
            int baseLvl = fromParry
                ? Math.Max(1, attackLevel > 0 ? attackLevel : enemyAbility.EffectiveCombatLevel(abilityOwner))
                : 1;

            OkadaShimatsukenForm form;
            if (TryGetMimicryOverride(enemyAbility.GetType().Name, out var kvForm))
                form = kvForm;
            else if (enemyAbility.MimicKind != AbilityMimicKind.Auto)
                form = (OkadaShimatsukenForm)(byte)enemyAbility.MimicKind;
            else if (isProjectile)
                form = OkadaShimatsukenForm.WindBlade;
            else if (dmgKind == DamageKind.None)
                form = OkadaShimatsukenForm.DelayedCut;
            else if (enemyAbility.RequiresUnitTargetFor(abilityOwner))
                form = OkadaShimatsukenForm.ShadowAmbush;
            else if (isDash)
                form = OkadaShimatsukenForm.DashSlash;
            else
                form = OkadaShimatsukenForm.CrossCleaver;

            var traits = fromParry ? OkadaStolenTraits.None : OkadaStolenTraits.ObservedCopy;
            if (dmgKind == DamageKind.Pure) traits |= OkadaStolenTraits.PureEdge;
            if (fromParry && baseLvl >= 2) traits |= OkadaStolenTraits.HeavyImpact;
            if (OkadaCommon.HasManslayer(caster))
                traits |= OkadaStolenTraits.ManslayerEmpowered;
            if (fromParry && OkadaTalents.HasGeniusEye(caster))
                traits |= OkadaStolenTraits.ManslayerEmpowered | OkadaStolenTraits.ParryMastered;

            // Inherit terrain piercing when parrying a wall-ignoring dash or high-mobility unit.
            if (fromParry && isDash && attacker?.Dash != null
                && (attacker.Dash.Params.TerrainMode == DashTerrainMode.PassThrough
                    || attacker.Dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle))
                traits |= OkadaStolenTraits.PiercesTerrain;
            else if (fromParry && isProjectile && abilityOwner != null && abilityOwner.HasFreePathing)
                traits |= OkadaStolenTraits.PiercesTerrain;

            bool perfectUpgrade = fromParry && OkadaTalents.HasSteelRhythm(caster)
                && (OkadaD.Of(caster)?.LastParryWasPerfect ?? false);
            int copiedLvl = fromParry ? Math.Clamp(baseLvl + (perfectUpgrade ? 1 : 0), 1, 3) : 1;

            float copiedRange = form switch
            {
                OkadaShimatsukenForm.DashSlash => Math.Clamp(hintRange > 100f ? hintRange : 750f, 500f, 1000f),
                OkadaShimatsukenForm.WindBlade => Math.Clamp(hintRange > 200f ? hintRange : 1000f, 750f, 1300f),
                OkadaShimatsukenForm.ShadowAmbush => Math.Clamp(hintRange > 150f ? hintRange : 700f, 550f, 800f),
                OkadaShimatsukenForm.CrossCleaver => Math.Clamp(hintRange > 150f ? hintRange : 680f, 520f, 760f),
                OkadaShimatsukenForm.FlurryCounter => 360f,
                OkadaShimatsukenForm.DelayedCut => 500f,
                _ => DefaultRange,
            };

            float copiedSpeed = form switch
            {
                OkadaShimatsukenForm.DashSlash => attacker?.Dash != null
                    ? Math.Clamp(attacker.Dash.Speed, 1500f, 2600f)
                    : 2000f,
                OkadaShimatsukenForm.WindBlade => 2100f,
                _ => 1800f,
            };

            if (loadIntoReserve)
            {
                ObservedForm = form;
                ObservedTraits = traits | OkadaStolenTraits.ObservedCopy;
                ObservedRange = copiedRange;
                ObservedSpeed = copiedSpeed;
                ObservedRemaining = StolenDuration;
                ObservedSourceUnitId = abilityOwner != null ? abilityOwner.Id : -1;
                ObservedSourceAbilityIndex = enemyAbilityIndex;
                ObservedLoadoutWireId = abilityOwner != null ? Loadouts.WireIdOf(abilityOwner.Loadout) : (byte)0;
                EmitCue(sim, caster, OkadaCues.ShimatsukenSteal, caster.Position);
                return;
            }

            StolenForm = form;
            StolenTraits = traits;
            StolenLevel = copiedLvl;
            StolenRange = copiedRange;
            StolenSpeed = copiedSpeed;
            StolenRemaining = StolenDuration;
            StolenSourceUnitId = abilityOwner != null ? abilityOwner.Id : -1;
            StolenSourceAbilityIndex = enemyAbilityIndex;
            StolenLoadoutWireId = abilityOwner != null ? Loadouts.WireIdOf(abilityOwner.Loadout) : (byte)0;

            DelayedRecastRemaining = 0f;
            CooldownRemaining = 0f;

            EmitCue(sim, caster, OkadaCues.ShimatsukenSteal, caster.Position);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (CanDetonateDelayedCut) return true;
            if (FindDeathblowTarget(sim, caster, caster.Position) != null)
                return !caster.IsRooted && !caster.IsTeleportLocked;
            if (!HasStolenMove) return false;
            if ((StolenForm == OkadaShimatsukenForm.DashSlash || StolenForm == OkadaShimatsukenForm.CrossCleaver) && caster.IsRooted)
                return false;
            if (StolenForm == OkadaShimatsukenForm.ShadowAmbush && (caster.IsRooted || caster.IsTeleportLocked))
                return false;
            return true;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // DelayedCut opens its recast window without locking R on cooldown until detonation/expiry.
            if (DelayedRecastRemaining > 1e-4f)
            {
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (CanDetonateDelayedCut)
            {
                ExecuteDelayedDetonate(sim, caster);
                return;
            }

            var deathblowVictim = FindDeathblowTarget(sim, caster, target.Point);
            if (deathblowVictim != null)
            {
                ExecuteDeathblow(sim, caster, deathblowVictim);
                return;
            }

            if (!HasStolenMove) return;

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            Simulation.Face(caster, dir, instant: true);

            var form = StolenForm;
            var traits = StolenTraits;
            int rawLvl = Math.Clamp(StolenLevel, 1, 3);
            int lvl = Simulation.BoostCombatLevel(caster, rawLvl, out int clampDelta);
            float range = EffectiveStolenRange(caster);
            float speed = StolenSpeed;
            bool pure = (traits & OkadaStolenTraits.PureEdge) != 0 || form == OkadaShimatsukenForm.FlurryCounter;
            bool heavy = (traits & OkadaStolenTraits.HeavyImpact) != 0;
            bool empowered = OkadaCommon.HasManslayer(caster)
                || (traits & OkadaStolenTraits.ManslayerEmpowered) != 0;
            castSheathMult = OkadaCommon.ConsumeSheathDamageMultiplier(caster);
            castParryMastered = (traits & OkadaStolenTraits.ParryMastered) != 0;

            // White 6 (BladeMirror): casting a stolen technique grants or extends Manslayer by 2.0 s.
            if (sim.IsAuthority && OkadaTalents.HasBladeMirror(caster))
                OkadaD.Of(caster)?.ExtendManslayer(sim, caster, OkadaTalents.BladeMirrorManslayerDuration);

            // Consume the stolen charge (DelayedCut keeps icon/level until recast completes or expires).
            if (form != OkadaShimatsukenForm.DelayedCut)
            {
                ClearStolenMove();
                TryPromoteObservedReserve();
            }

            switch (form)
            {
                case OkadaShimatsukenForm.DashSlash:
                    ExecuteDashSlash(sim, caster, origin, target.Point, dir, range, speed, lvl, clampDelta, traits, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.WindBlade:
                    ExecuteWindBlade(sim, caster, origin, dir, range, speed, lvl, traits, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.ShadowAmbush:
                    ExecuteShadowAmbush(sim, caster, target, lvl, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.CrossCleaver:
                    ExecuteCrossCleaverLeap(sim, caster, origin, target.Point, dir, range, lvl, clampDelta, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.FlurryCounter:
                    ExecuteBladeTempest(sim, caster, lvl, empowered);
                    break;
                case OkadaShimatsukenForm.DelayedCut:
                    ExecuteDelayedMark(sim, caster, origin, dir, range, lvl, empowered);
                    break;
            }
        }

        void ExecuteDeathblow(Simulation sim, Unit caster, Unit victim)
        {
            if (victim == null || !victim.IsAlive || caster.IsRooted || caster.IsTeleportLocked) return;

            Vector2 origin = caster.Position;
            Vector2 victimPos = victim.Position;
            Vector2 dir = OkadaCommon.SafeDir(victimPos - origin, caster.Facing);
            Vector2 throughDesired = victimPos + dir * 135f;
            Vector2 landed = sim.FindClearSpace(caster, sim.ClampBlink(origin, throughDesired));

            LastBlinkOrigin = origin;
            caster.SnapPosition(landed, sim.Tick);
            Simulation.Face(caster, dir, instant: true);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: landed);
            EmitCue(sim, caster, OkadaCues.DDeathblow, victimPos);

            if (!sim.IsAuthority) return;
            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;

            int lvl = Simulation.BoostCombatLevel(caster, 3, out int clampDelta);
            float missingHp = MathF.Max(0f, victim.MaxHealth - victim.Health);
            float raw = caster.Agility * OkadaTalents.SteelRhythmDeathblowActiveAgiMult
                + missingHp * OkadaTalents.SteelRhythmDeathblowActiveMissingHpFraction;
            var def = sim.ResolveDefense(victim, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            var posture = OkadaPostureModifier.Of(victim, caster);
            if (posture != null) victim.modifiers.Remove(posture);

            var okD = OkadaD.Of(caster);
            if (okD != null) okD.SuppressDamagePosture = true;
            try { sim.ApplyDamage(caster, victim, raw, isDirect: true); }
            finally { if (okD != null) okD.SuppressDamagePosture = false; }
            OkadaCommon.ResetDeathblowCooldowns(caster);
        }

        float ComputeStolenRaw(Unit caster, float agiMult, bool empowered) =>
            caster.Agility * agiMult
            * EffectiveStolenDamageMultiplier(caster)
            * (castSheathMult > 0.1f ? castSheathMult : 1f)
            * (castParryMastered ? (1f + OkadaTalents.GeniusEyeParryDamageBonus) : 1f);

        void ExecuteDashSlash(
            Simulation sim, Unit caster, Vector2 origin, Vector2 targetPoint, Vector2 dir,
            float maxRange, float speed, int lvl, int clampDelta, OkadaStolenTraits traits, bool pure, bool heavy, bool empowered)
        {
            if (caster.IsRooted) return;
            float dist = Math.Clamp(Vector2.Distance(origin, targetPoint), 220f, maxRange);
            Vector2 dest = origin + dir * dist;

            dashHitIds.Clear();
            activeDashMode = 1;
            dashLevel = lvl;
            dashPure = pure;
            dashHeavy = heavy;
            dashEmpowered = empowered;

            var dp = DashParams.Default(115f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.CollisionRadius = 115f;
            dp.TerrainMode = (traits & OkadaStolenTraits.PiercesTerrain) != 0 ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop;
            dp.Duration = dist / MathF.Max(1f, speed) + Simulation.TickDt;
            sim.StartDash(caster, this, dest, speed, dp);
            EmitCue(sim, caster, OkadaCues.ShimatsukenDashStart, origin);

            if (empowered)
            {
                DashCloneActive = true;
                DashCloneStart = origin;
                DashCloneEnd = dest;
                DashCloneTimer = 0.22f;
                DashCloneLevel = lvl;
                DashClonePure = pure;
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (sim == null || caster == null || target == null) return 0f;
            if (activeDashMode == 1)
                return sim.EstimateHitDamage(caster, target, ComputeStolenRaw(caster, DashAgiMult, dashEmpowered), magical: !dashPure);
            if (activeDashMode == 2)
                return sim.EstimateHitDamage(caster, target, ComputeStolenRaw(caster, CleaverAgiMult, dashEmpowered), magical: !dashPure);
            return 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (activeDashMode != 1 || target == null || !sim.IsAuthority) return;
            if (!dashHitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            float raw = ComputeStolenRaw(caster, DashAgiMult, dashEmpowered);
            float dealt = dashPure
                ? sim.ApplyDamage(caster, target, raw, isDirect: false)
                : sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (dashHeavy && !target.IsComboProtected)
                    sim.ApplyModifier<StunModifier>(target, caster, 0.45f, isDirect: false);
                EmitCue(sim, caster, OkadaCues.ShimatsukenDashSlash, target.Position);
                OkadaCommon.TryConsumeDeathblowProc(sim, caster, target, this);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            byte mode = activeDashMode;
            if (mode == 0) return;
            activeDashMode = 0;

            if (mode == 1)
            {
                EmitCue(sim, caster, OkadaCues.ShimatsukenDashEnd, caster.Position);
                return;
            }

            if (mode == 2)
            {
                LeapActive = false;
                if (caster != null && caster.IsAlive && reason != DashEnd.Stunned && reason != DashEnd.Parried
                    && reason != DashEnd.Blocked && reason != DashEnd.Collide)
                    FireCrossLeapSlam(sim, caster, caster.Position, leapDir, dashLevel, dashPure, dashHeavy, dashEmpowered);
            }
        }

        void ExecuteWindBlade(
            Simulation sim, Unit caster, Vector2 origin, Vector2 dir,
            float range, float speed, int lvl, OkadaStolenTraits traits, bool pure, bool heavy, bool empowered)
        {
            var pp = ProjectileParams.Linear(radius: 200f, level: lvl, destroyOnHit: false, dieWithSource: false);
            pp.StopOnTerrain = false;
            pp.StopOnProps = false;
            float dur = range / MathF.Max(1f, speed) + 0.10f;

            byte mainVar = (byte)((pure ? WindVarPure : 0) | (heavy ? WindVarHeavy : 0) | (empowered ? WindVarEmpowered : 0));
            float baseScale = (castSheathMult > 0.1f ? castSheathMult : 1f)
                * (castParryMastered ? (1f + OkadaTalents.GeniusEyeParryDamageBonus) : 1f);

            var mainProj = sim.LaunchProjectile(caster, this, dir, speed, range, dur, pp, origin: origin + dir * 40f);
            if (mainProj != null)
            {
                mainProj.Variant = mainVar;
                mainProj.DamageScale = baseScale;
            }
            if (empowered)
            {
                // Side clone blades at +-16 deg for Manslayer / Sword Genius flair.
                const float angle = 16f * MathF.PI / 180f;
                float c = MathF.Cos(angle), s = MathF.Sin(angle);
                var leftDir = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c);
                var rightDir = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
                var sideP = pp;
                sideP.Radius = 170f;
                byte sideVar = (byte)(mainVar | WindVarSide);
                var lp = sim.LaunchProjectile(caster, this, leftDir, speed * 0.95f, range * 0.88f, dur, sideP, origin: origin + leftDir * 40f);
                if (lp != null) { lp.Variant = sideVar; lp.DamageScale = baseScale * 0.35f; }
                var rp = sim.LaunchProjectile(caster, this, rightDir, speed * 0.95f, range * 0.88f, dur, sideP, origin: origin + rightDir * 40f);
                if (rp != null) { rp.Variant = sideVar; rp.DamageScale = baseScale * 0.35f; }
            }
            EmitCue(sim, caster, OkadaCues.ShimatsukenWindCast, origin);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || projectile == null || target == null) return 0f;
            bool pure = (projectile.Variant & WindVarPure) != 0;
            float scale = projectile.DamageScale > 1e-4f ? projectile.DamageScale : 1f;
            float raw = source.Agility * WindAgiMult * EffectiveStolenDamageMultiplier(source) * scale;
            return sim.EstimateHitDamage(source, target, raw, magical: !pure);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!sim.IsAuthority || source == null || target == null) return;
            if (!sim.CanHitEnemy(source, target, isDirect: false)) return;

            bool isSide = (projectile.Variant & WindVarSide) != 0 || projectile.Params.Radius < 185f;
            bool pure = (projectile.Variant & WindVarPure) != 0;
            bool heavy = (projectile.Variant & WindVarHeavy) != 0;
            float scale = projectile.DamageScale > 1e-4f ? projectile.DamageScale : (isSide ? 0.35f : 1f);
            float raw = source.Agility * WindAgiMult * EffectiveStolenDamageMultiplier(source) * scale;
            float dealt = pure
                ? sim.ApplyDamage(source, target, raw, isDirect: false)
                : sim.ApplyMagicalDamage(source, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (heavy && !isSide && !target.IsComboProtected)
                    sim.ApplyModifier<StunModifier>(target, source, 0.50f, isDirect: false);
                // Heavy slashing knockback along the wave trajectory so the wave feels weighty!
                if (!isSide && !target.IsComboProtected && !sim.IsKnockbackBlocked(target, source))
                {
                    Vector2 pushDir = OkadaCommon.SafeDir(projectile.Direction, source.Facing);
                    sim.ApplyKnockback(target, source, pushDir, 210f, 0.20f, 0f, isDirect: false, source: this);
                }
                EmitCue(sim, source, OkadaCues.ShimatsukenWindHit, target.Position);
                OkadaCommon.TryConsumeDeathblowProc(sim, source, target, this);
            }
        }

        void ExecuteShadowAmbush(
            Simulation sim, Unit caster, CastTarget target,
            int lvl, bool pure, bool heavy, bool empowered)
        {
            var victim = target.Unit;
            if (victim == null || !victim.IsAlive || !caster.IsSkillOpponent(victim)) return;

            Vector2 origin = caster.Position;
            Vector2 targetPos = victim.Position;
            Vector2 enemyFwd = OkadaCommon.SafeDir(victim.Facing, OkadaCommon.SafeDir(targetPos - origin, caster.Facing));
            Vector2 behindDesired = targetPos - enemyFwd * 130f;
            Vector2 behindPos = sim.FindClearSpace(caster, sim.ClampBlink(origin, behindDesired));

            LastBlinkOrigin = origin;
            caster.SnapPosition(behindPos, sim.Tick);
            Vector2 strikeDir = OkadaCommon.SafeDir(targetPos - behindPos, enemyFwd);
            Simulation.Face(caster, strikeDir, instant: true);

            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: behindPos);
            EmitCue(sim, caster, OkadaCues.ShimatsukenAmbushBlink, origin);
            EmitCue(sim, caster, OkadaCues.ShimatsukenAmbushStrike, targetPos);

            if (!sim.IsAuthority) return;
            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;

            float raw = ComputeStolenRaw(caster, AmbushAgiMult, empowered);
            var def = sim.ResolveDefense(victim, lvl, strikeDir, behindPos, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = pure
                ? sim.ApplyDamage(caster, victim, raw, isDirect: true)
                : sim.ApplyMagicalDamage(caster, victim, raw, isDirect: true);
            if (dealt > 0f && !victim.IsComboProtected)
                sim.ApplyModifier<StunModifier>(victim, caster, heavy ? 0.85f : 0.65f, isDirect: true);
            if (dealt > 0f)
                OkadaCommon.TryConsumeDeathblowProc(sim, caster, victim, this);
        }

        void ExecuteCrossCleaverLeap(
            Simulation sim, Unit caster, Vector2 origin, Vector2 targetPoint, Vector2 dir,
            float maxRange, int lvl, int clampDelta, bool pure, bool heavy, bool empowered)
        {
            if (caster.IsRooted) return;
            float maxCap = 760f * (OkadaTalents.HasBladeMirror(caster) ? (1f + OkadaTalents.BladeMirrorRangeBonus) : 1f);
            float dist = Math.Clamp(Vector2.Distance(origin, targetPoint), 180f, Math.Clamp(maxRange, 520f, maxCap));
            Vector2 dest = origin + dir * dist;

            const float leapSpeed = 1480f;
            float leapDur = Math.Clamp(dist / leapSpeed, 0.24f, 0.48f);

            activeDashMode = 2;
            LeapActive = true;
            LeapTargetPos = dest;
            dashLevel = lvl;
            dashPure = pure;
            dashHeavy = heavy;
            dashEmpowered = empowered;
            leapDir = dir;

            var dp = DashParams.Default(90f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.NoUnitHits = true;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = leapDur;
            sim.StartDash(caster, this, dest, leapSpeed, dp);
            EmitCue(sim, caster, OkadaCues.ShimatsukenCrossLeap, origin);

            if (caster.Dash == null)
            {
                activeDashMode = 0;
                LeapActive = false;
                FireCrossLeapSlam(sim, caster, caster.Position, dir, lvl, pure, heavy, empowered);
            }
        }

        void FireCrossLeapSlam(
            Simulation sim, Unit caster, Vector2 center, Vector2 dir,
            int lvl, bool pure, bool heavy, bool empowered)
        {
            EmitCue(sim, caster, OkadaCues.ShimatsukenCrossCleaver, center);

            if (empowered)
            {
                CrossCloneTimer = 0.22f;
                CrossCloneOrigin = center;
                CrossCloneDir = dir;
                CrossCloneLevel = lvl;
                CrossClonePure = pure;
                CrossCloneEmpowered = true;
            }

            if (!sim.IsAuthority) return;

            const float slamRadius = 340f;
            float baseRaw = ComputeStolenRaw(caster, CleaverAgiMult, empowered);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = slamRadius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                Vector2 pushDir = OkadaCommon.SafeDir(enemy.Position - center, dir);
                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, lvl, pushDir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = pure
                    ? sim.ApplyDamage(caster, enemy, raw, isDirect: false)
                    : sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (heavy && !enemy.IsComboProtected)
                        sim.ApplyModifier<StunModifier>(enemy, caster, 0.50f, isDirect: false);
                    if (!enemy.IsComboProtected && !sim.IsKnockbackBlocked(enemy, caster))
                        sim.ApplyKnockback(enemy, caster, pushDir, heavy ? 380f : 290f, 0.26f, 65f, isDirect: false, source: this);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }
        }

        void ExecuteBladeTempest(Simulation sim, Unit caster, int lvl, bool empowered)
        {
            // Instant 360° moving Blade Tempest: immediate Strong Dispel + LVL shield + 4 spinning Pure slash waves!
            if (sim.IsAuthority)
            {
                sim.Dispel(caster, strong: true, buffs: false, debuffs: true);
                sim.ApplyDefense(caster, caster, Simulation.BoostDefenseLevel(caster, Math.Clamp(lvl, 1, 3)), 0.65f, angle: 360f, ParryKind.None, source: this);
            }

            TempestLevel = lvl;
            TempestEmpowered = empowered;
            TempestTicksRemaining = 4;
            TempestTickTimer = 0f;
            FireTempestTick(sim, caster);
        }

        void FireTempestTick(Simulation sim, Unit caster)
        {
            if (TempestTicksRemaining == 0) return;
            if (!caster.IsAlive || caster.IsStunned)
            {
                TempestTicksRemaining = 0;
                TempestTickTimer = 0f;
                return;
            }

            bool isFinal = TempestTicksRemaining == 1;
            TempestTicksRemaining--;
            TempestTickTimer = TempestTicksRemaining > 0 ? 0.16f : 0f;

            Vector2 center = caster.Position;
            EmitCue(sim, caster, isFinal ? OkadaCues.ShimatsukenFlurry2 : OkadaCues.ShimatsukenFlurry1, center);
            if (!sim.IsAuthority) return;

            float radius = 360f * (OkadaTalents.HasBladeMirror(caster) ? (1f + OkadaTalents.BladeMirrorRangeBonus) : 1f);
            float agiMult = isFinal ? FlurryHit2AgiMult : FlurryHit1AgiMult * 0.55f;
            float baseRaw = ComputeStolenRaw(caster, agiMult, TempestEmpowered);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                Vector2 outDir = OkadaCommon.SafeDir(enemy.Position - center, caster.Facing);
                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, TempestLevel, outDir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                    if (!isFinal)
                    {
                        // Gentle vortex pull inward during the spinning slashes
                        float dist = Vector2.Distance(center, enemy.Position);
                        if (dist > 110f && !enemy.IsComboProtected && !sim.IsKnockbackBlocked(enemy, caster))
                            sim.ApplyKnockback(enemy, caster, -outDir, MathF.Min(75f, dist - 90f), 0.12f, 0f, isDirect: false, source: this);
                    }
                    else if (!enemy.IsComboProtected && !sim.IsKnockbackBlocked(enemy, caster))
                    {
                        sim.ApplyKnockback(enemy, caster, outDir, 300f, 0.24f, 0f, isDirect: false, source: this);
                    }
                }
            }
        }

        void ExecuteDelayedMark(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, float range, int lvl, bool empowered)
        {
            Vector2 end = origin + dir * range;
            EmitCue(sim, caster, OkadaCues.ShimatsukenDelayedMark, origin);

            bool markedAny = false;
            if (sim.IsAuthority)
            {
                float markRaw = ComputeStolenRaw(caster, DelayedMarkAgiMult, empowered);
                float boomRaw = ComputeStolenRaw(caster, DelayedBoomAgiMult, empowered);
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                    if (!OkadaCommon.IsPointInLine(enemy.Position, origin, end, 120f, enemy.HullRadius)) continue;

                    float raw = markRaw;
                    var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                    if (dealt > 0f)
                    {
                        var markHost = OkadaCommon.ResolveHeroOrUnit(sim, enemy);
                        if (markHost != null && markHost.IsAlive)
                        {
                            var scar = sim.ApplyModifier<OkadaDelayedCutModifier>(markHost, caster, DelayedRecastWindow, isDirect: false);
                            if (scar != null)
                            {
                                scar.DetonateDamage = boomRaw;
                                scar.StunDuration = 0.65f;
                                scar.TotalDuration = DelayedRecastWindow;
                                scar.AttackLevel = lvl;
                                scar.PureDamage = true;
                                markedAny = true;
                            }
                        }
                        OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                    }
                }
            }

            if (markedAny || !sim.IsAuthority)
            {
                DelayedRecastRemaining = DelayedRecastWindow;
                StolenRemaining = MathF.Max(StolenRemaining, DelayedRecastWindow);
                CooldownRemaining = 0f;
            }
            else
            {
                ClearStolenMove();
                DelayedRecastRemaining = 0f;
                TryPromoteObservedReserve();
            }
        }

        void ExecuteDelayedDetonate(Simulation sim, Unit caster)
        {
            DelayedRecastRemaining = 0f;
            ClearStolenMove();
            TryPromoteObservedReserve();
            CooldownRemaining = sim.Wtf ? 0f : StolenCooldown;
            EmitCue(sim, caster, OkadaCues.ShimatsukenDelayedDetonate, caster.Position);
            if (!sim.IsAuthority) return;

            const float maxRangeSq = 1500f * 1500f;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!enemy.IsAlive || !caster.IsSkillOpponent(enemy)) continue;
                var scar = enemy.FindModifier<OkadaDelayedCutModifier>();
                if (scar == null || scar.Caster == null || scar.Caster.Id != caster.Id) continue;
                if (Vector2.DistanceSquared(caster.Position, enemy.Position) > maxRangeSq) continue;

                float dmg = scar.DetonateDamage;
                float stun = scar.StunDuration;
                int lvl = scar.AttackLevel;
                bool pure = scar.PureDamage;
                enemy.modifiers.Remove(scar);

                if (!sim.CanHitEnemy(caster, enemy, isDirect: true)) continue;
                var dir = OkadaCommon.SafeDir(enemy.Position - caster.Position, caster.Facing);
                var def = sim.ResolveDefense(enemy, lvl, dir, caster.Position, canParry: false, out _, blockedDamage: dmg, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = pure
                    ? sim.ApplyDamage(caster, enemy, dmg, isDirect: true)
                    : sim.ApplyMagicalDamage(caster, enemy, dmg, isDirect: true);
                if (dealt > 0f)
                {
                    if (!enemy.IsComboProtected && stun > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, stun, isDirect: true);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
                EmitCue(sim, caster, OkadaCues.ShimatsukenDelayedBoom, enemy.Position);
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (ObserveCooldownRemaining > 0f)
                ObserveCooldownRemaining = MathF.Max(0f, ObserveCooldownRemaining - dt);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ObserveCooldownRemaining > 0f)
                ObserveCooldownRemaining = MathF.Max(0f, ObserveCooldownRemaining - dt);

            if (HasObservedReserve)
            {
                ObservedRemaining = MathF.Max(0f, ObservedRemaining - dt);
                if (ObservedRemaining <= 1e-4f)
                    ClearObservedReserve();
            }

            if (DelayedRecastRemaining > 0f)
            {
                DelayedRecastRemaining = MathF.Max(0f, DelayedRecastRemaining - dt);
                if (DelayedRecastRemaining <= 1e-4f)
                {
                    DelayedRecastRemaining = 0f;
                    ClearStolenMove();
                    TryPromoteObservedReserve();
                    if (CooldownRemaining <= 0f)
                        CooldownRemaining = sim.Wtf ? 0f : StolenCooldown;
                }
            }

            if (StolenRemaining > 0f && DelayedRecastRemaining <= 1e-4f)
            {
                StolenRemaining = MathF.Max(0f, StolenRemaining - dt);
                if (StolenRemaining <= 1e-4f)
                {
                    ClearStolenMove();
                    TryPromoteObservedReserve();
                }
            }

            if (LeapActive && caster.Dash == null)
                LeapActive = false;

            if (TempestTicksRemaining > 0)
            {
                TempestTickTimer -= dt;
                if (TempestTickTimer <= 0f)
                {
                    using (sim.Acting(caster, this))
                        FireTempestTick(sim, caster);
                }
            }

            if (CrossCloneTimer > 0f)
            {
                CrossCloneTimer -= dt;
                if (CrossCloneTimer <= 0f)
                {
                    CrossCloneTimer = 0f;
                    using (sim.Acting(caster, this))
                        FireCrossCloneStrike(sim, caster);
                }
            }

            if (DashCloneActive)
            {
                DashCloneTimer -= dt;
                if (DashCloneTimer <= 0f)
                {
                    DashCloneActive = false;
                    DashCloneTimer = 0f;
                    using (sim.Acting(caster, this))
                        FireDashCloneSlash(sim, caster);
                }
            }
        }

        void FireCrossCloneStrike(Simulation sim, Unit caster)
        {
            EmitCue(sim, caster, OkadaCues.ShimatsukenCrossClone, CrossCloneOrigin);
            if (!sim.IsAuthority) return;

            float baseRaw = ComputeStolenRaw(caster, CleaverAgiMult * 0.30f, CrossCloneEmpowered);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = 320f + enemy.HullRadius;
                if (Vector2.DistanceSquared(CrossCloneOrigin, enemy.Position) > reach * reach) continue;

                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, CrossCloneLevel, CrossCloneDir, CrossCloneOrigin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = CrossClonePure
                    ? sim.ApplyDamage(caster, enemy, raw, isDirect: false)
                    : sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
            }
        }

        void FireDashCloneSlash(Simulation sim, Unit caster)
        {
            EmitCue(sim, caster, OkadaCues.ShimatsukenDashSlash, DashCloneEnd);
            if (!sim.IsAuthority) return;

            Vector2 dir = OkadaCommon.SafeDir(DashCloneEnd - DashCloneStart, caster.Facing);
            float baseRaw = ComputeStolenRaw(caster, DashAgiMult * 0.30f, true);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, DashCloneStart, DashCloneEnd, 110f, enemy.HullRadius)) continue;

                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, DashCloneLevel, dir, DashCloneStart, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = DashClonePure
                    ? sim.ApplyDamage(caster, enemy, raw, isDirect: false)
                    : sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
            }
        }

        void ClearStolenMove()
        {
            StolenForm = OkadaShimatsukenForm.None;
            StolenTraits = OkadaStolenTraits.None;
            StolenLevel = CombatLevel;
            StolenRange = DefaultRange;
            StolenSpeed = 1800f;
            StolenRemaining = 0f;
            StolenSourceUnitId = -1;
            StolenSourceAbilityIndex = -1;
            StolenLoadoutWireId = 0;
        }

        void ClearObservedReserve()
        {
            ObservedForm = OkadaShimatsukenForm.None;
            ObservedTraits = OkadaStolenTraits.None;
            ObservedRange = DefaultRange;
            ObservedSpeed = 1800f;
            ObservedRemaining = 0f;
            ObservedSourceUnitId = -1;
            ObservedSourceAbilityIndex = -1;
            ObservedLoadoutWireId = 0;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            activeDashMode = 0;
            LeapActive = false;
            TempestTicksRemaining = 0;
            TempestTickTimer = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ClearStolenMove();
            ClearObservedReserve();
            DelayedRecastRemaining = 0f;
            LeapActive = false;
            TempestTicksRemaining = 0;
            TempestTickTimer = 0f;
            CrossCloneTimer = 0f;
            DashCloneActive = false;
            DashCloneTimer = 0f;
            activeDashMode = 0;
            dashHitIds.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)StolenForm);
            w.Write((byte)StolenTraits);
            w.Write((byte)Math.Clamp(StolenLevel, 1, 6));
            w.Write(StolenRange);
            w.Write(StolenSpeed);
            w.Write(StolenRemaining);
            w.Write(StolenSourceUnitId);
            w.Write(StolenSourceAbilityIndex);
            w.Write(StolenLoadoutWireId);

            w.Write(DelayedRecastRemaining);
            w.Write(LastBlinkOrigin.X); w.Write(LastBlinkOrigin.Y);
            w.Write(LeapActive);
            w.Write(LeapTargetPos.X); w.Write(LeapTargetPos.Y);
            w.Write(TempestTicksRemaining);
            w.Write(TempestTickTimer);
            w.Write((byte)Math.Clamp(TempestLevel, 1, 6));
            w.Write(TempestEmpowered);

            w.Write(CrossCloneTimer);
            w.Write(CrossCloneOrigin.X); w.Write(CrossCloneOrigin.Y);
            w.Write(CrossCloneDir.X); w.Write(CrossCloneDir.Y);
            w.Write((byte)Math.Clamp(CrossCloneLevel, 1, 6));
            w.Write(CrossClonePure);
            w.Write(CrossCloneEmpowered);

            w.Write(DashCloneActive);
            w.Write(DashCloneStart.X); w.Write(DashCloneStart.Y);
            w.Write(DashCloneEnd.X); w.Write(DashCloneEnd.Y);
            w.Write(DashCloneTimer);
            w.Write((byte)Math.Clamp(DashCloneLevel, 1, 6));
            w.Write(DashClonePure);
            w.Write(ObserveCooldownRemaining);
            w.Write(castSheathMult);
            w.Write(castParryMastered);
            w.Write(activeDashMode);
            if (activeDashMode != 0)
            {
                w.Write((byte)Math.Clamp(dashLevel, 1, 6));
                w.Write(dashPure);
                w.Write(dashHeavy);
                w.Write(dashEmpowered);
                w.Write(leapDir.X); w.Write(leapDir.Y);
            }

            bool hasObs = HasObservedReserve;
            w.Write(hasObs);
            if (hasObs)
            {
                w.Write((byte)ObservedForm);
                w.Write((byte)ObservedTraits);
                w.Write(ObservedRange);
                w.Write(ObservedSpeed);
                w.Write(ObservedRemaining);
                w.Write(ObservedSourceUnitId);
                w.Write(ObservedSourceAbilityIndex);
                w.Write(ObservedLoadoutWireId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte form = r.ReadByte();
            if (form > (byte)OkadaShimatsukenForm.DelayedCut)
                throw new InvalidDataException("Bad OkadaShimatsuken form.");
            StolenForm = (OkadaShimatsukenForm)form;
            StolenTraits = (OkadaStolenTraits)r.ReadByte();
            StolenLevel = r.ReadByte();
            StolenRange = r.ReadSingle();
            StolenSpeed = r.ReadSingle();
            StolenRemaining = r.ReadSingle();
            StolenSourceUnitId = r.ReadInt32();
            StolenSourceAbilityIndex = r.ReadInt32();
            StolenLoadoutWireId = r.ReadByte();

            DelayedRecastRemaining = r.ReadSingle();
            LastBlinkOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            LeapActive = r.ReadBoolean();
            LeapTargetPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            TempestTicksRemaining = r.ReadByte();
            TempestTickTimer = r.ReadSingle();
            TempestLevel = r.ReadByte();
            TempestEmpowered = r.ReadBoolean();

            CrossCloneTimer = r.ReadSingle();
            CrossCloneOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            CrossCloneDir = OkadaCommon.ReadFiniteDir(r);
            CrossCloneLevel = r.ReadByte();
            CrossClonePure = r.ReadBoolean();
            CrossCloneEmpowered = r.ReadBoolean();

            DashCloneActive = r.ReadBoolean();
            DashCloneStart = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashCloneEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashCloneTimer = r.ReadSingle();
            DashCloneLevel = r.ReadByte();
            DashClonePure = r.ReadBoolean();
            ObserveCooldownRemaining = r.ReadSingle();
            castSheathMult = r.ReadSingle();
            castParryMastered = r.ReadBoolean();
            activeDashMode = r.ReadByte();
            if (activeDashMode > 2) throw new InvalidDataException("Bad OkadaShimatsuken dash mode.");
            if (activeDashMode != 0)
            {
                dashLevel = r.ReadByte();
                dashPure = r.ReadBoolean();
                dashHeavy = r.ReadBoolean();
                dashEmpowered = r.ReadBoolean();
                leapDir = OkadaCommon.ReadFiniteDir(r);
                if (dashLevel < 1 || dashLevel > 6)
                    throw new InvalidDataException("Bad OkadaShimatsuken dash level.");
            }
            else
            {
                dashLevel = 1;
                dashPure = false;
                dashHeavy = false;
                dashEmpowered = false;
                leapDir = Vector2.UnitX;
            }

            bool hasObs = r.ReadBoolean();
            if (hasObs)
            {
                byte obsForm = r.ReadByte();
                if (obsForm > (byte)OkadaShimatsukenForm.DelayedCut)
                    throw new InvalidDataException("Bad OkadaShimatsuken observed form.");
                ObservedForm = (OkadaShimatsukenForm)obsForm;
                ObservedTraits = (OkadaStolenTraits)r.ReadByte();
                ObservedRange = r.ReadSingle();
                ObservedSpeed = r.ReadSingle();
                ObservedRemaining = r.ReadSingle();
                ObservedSourceUnitId = r.ReadInt32();
                ObservedSourceAbilityIndex = r.ReadInt32();
                ObservedLoadoutWireId = r.ReadByte();
                if (!(ObservedRange >= 0f && ObservedRange <= 5000f)
                    || !(ObservedSpeed >= 0f && ObservedSpeed <= 10000f)
                    || !(ObservedRemaining >= 0f && ObservedRemaining <= 120f))
                    throw new InvalidDataException("Bad OkadaShimatsuken observed state.");
            }
            else
            {
                ClearObservedReserve();
            }

            if (StolenLevel < 1 || StolenLevel > 6
                || !(StolenRange >= 0f && StolenRange <= 5000f)
                || !(StolenSpeed >= 0f && StolenSpeed <= 10000f)
                || !(StolenRemaining >= 0f && StolenRemaining <= 120f)
                || !(DelayedRecastRemaining >= 0f && DelayedRecastRemaining <= 30f)
                || TempestTicksRemaining > 8
                || !(TempestTickTimer >= 0f && TempestTickTimer <= 10f)
                || !(CrossCloneTimer >= 0f && CrossCloneTimer <= 10f)
                || !(DashCloneTimer >= 0f && DashCloneTimer <= 10f)
                || !(ObserveCooldownRemaining >= 0f && ObserveCooldownRemaining <= 30f)
                || !(castSheathMult >= 0.1f && castSheathMult <= 5f))
                throw new InvalidDataException("Bad OkadaShimatsuken state.");
        }

        internal override void ResetSnapshotState()
        {
            ClearStolenMove();
            ClearObservedReserve();
            DelayedRecastRemaining = 0f;
            LastBlinkOrigin = Vector2.Zero;
            LeapActive = false;
            LeapTargetPos = Vector2.Zero;
            TempestTicksRemaining = 0;
            TempestTickTimer = 0f;
            CrossCloneTimer = 0f;
            DashCloneActive = false;
            DashCloneTimer = 0f;
            ObserveCooldownRemaining = 0f;
            castSheathMult = 1f;
            castParryMastered = false;
            activeDashMode = 0;
            dashLevel = 1;
            dashPure = false;
            dashHeavy = false;
            dashEmpowered = false;
            leapDir = Vector2.UnitX;
            dashHitIds.Clear();
        }

        // ── F10 Sandbox / Training Presets ──────────────────────────────────

        public string SandboxSectionTitle => "СИМАЦУКЭН (R)";

        public int GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets)
        {
            if (caster == null || presets.Length < 7) return 0;
            bool baseActive = !HasStolenMove && !CanDetonateDelayedCut;
            presets[0] = new SandboxPresetInfo(
                "Сброс (пусто)",
                "Сбросить украденный приём и рекаст (слот R становится пустым и недоступным)",
                isActive: baseActive, presetId: 0);
            presets[1] = new SandboxPresetInfo(
                "Рывок (РЫВ)",
                "Выдать форму «Рывок клинка» (DashSlash) на R без КД",
                isActive: HasStolenMove && StolenForm == OkadaShimatsukenForm.DashSlash, presetId: 1);
            presets[2] = new SandboxPresetInfo(
                "Волна (ВОЛН)",
                "Выдать форму «Лезвие ветра» (WindBlade) на R без КД",
                isActive: HasStolenMove && StolenForm == OkadaShimatsukenForm.WindBlade, presetId: 2);
            presets[3] = new SandboxPresetInfo(
                "Блинк (ТЕНЬ)",
                "Выдать таргетный блинк за спину «Теневой перенос» (ShadowAmbush) на R без КД",
                isActive: HasStolenMove && StolenForm == OkadaShimatsukenForm.ShadowAmbush, presetId: 3);
            presets[4] = new SandboxPresetInfo(
                "Прыжок (ПРЫЖ)",
                "Выдать прыжок по области через стены «Прыжок-крест» (CrossCleaver) на R без КД",
                isActive: HasStolenMove && StolenForm == OkadaShimatsukenForm.CrossCleaver, presetId: 4);
            presets[5] = new SandboxPresetInfo(
                "Вихрь (ВИХР)",
                "Выдать 360° движущийся «Вихрь клинков» (FlurryCounter, Strong Dispel + щит) на R без КД",
                isActive: HasStolenMove && StolenForm == OkadaShimatsukenForm.FlurryCounter, presetId: 5);
            presets[6] = new SandboxPresetInfo(
                "Зарубка (ЗАР)",
                "Выдать форму «Кровавая зарубка» (DelayedCut с рекастом-детонацией) на R без КД",
                isActive: (HasStolenMove && StolenForm == OkadaShimatsukenForm.DelayedCut) || CanDetonateDelayedCut, presetId: 6);
            return 7;
        }

        public void ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;

            if (presetIndex <= 0)
            {
                ClearStolenMove();
                ClearObservedReserve();
                DelayedRecastRemaining = 0f;
                CooldownRemaining = 0f;
                return;
            }

            if (presetIndex > (int)OkadaShimatsukenForm.DelayedCut) return;

            var form = (OkadaShimatsukenForm)presetIndex;
            var traits = OkadaStolenTraits.HeavyImpact;
            if (form == OkadaShimatsukenForm.WindBlade) traits |= OkadaStolenTraits.PiercesTerrain;
            if (form == OkadaShimatsukenForm.FlurryCounter) traits |= OkadaStolenTraits.PureEdge;
            if (OkadaCommon.HasManslayer(caster))
                traits |= OkadaStolenTraits.ManslayerEmpowered;

            StolenForm = form;
            StolenTraits = traits;
            StolenLevel = 2;
            StolenRange = form switch
            {
                OkadaShimatsukenForm.DashSlash => 850f,
                OkadaShimatsukenForm.WindBlade => 1150f,
                OkadaShimatsukenForm.ShadowAmbush => 720f,
                OkadaShimatsukenForm.CrossCleaver => 700f,
                OkadaShimatsukenForm.FlurryCounter => 360f,
                OkadaShimatsukenForm.DelayedCut => 500f,
                _ => DefaultRange,
            };
            StolenSpeed = form switch
            {
                OkadaShimatsukenForm.DashSlash => 2000f,
                OkadaShimatsukenForm.WindBlade => 2100f,
                _ => 1800f,
            };
            StolenRemaining = StolenDuration;
            StolenSourceUnitId = -1;
            StolenSourceAbilityIndex = -1;
            StolenLoadoutWireId = 0;
            DelayedRecastRemaining = 0f;
            CooldownRemaining = 0f;

            EmitCue(sim, caster, OkadaCues.ShimatsukenSteal, caster.Position);
        }
    }
}
