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
        /// <summary>Stolen while Manslayer or Sword Genius was active — empowered clone/damage boost.</summary>
        ManslayerEmpowered = 1 << 3,
    }

    /// <summary>
    /// Okada R — Hybrid Shimatsuken («Симацукэн: Подражание»).
    /// Parrying or blocking any enemy ability during <see cref="OkadaD"/> steals that skill into R for 25 s:
    /// dynamically classifies the enemy's real attack delivery (dash, projectile, targeted gap-close, melee/AoE,
    /// Pure/heavy flurry, or tactical control) into one of six swordsmanship forms with inherited LVL, reach,
    /// speed, and hybrid traits, while displaying the stolen ability's exact icon and name on the R HUD slot.
    /// When no stolen skill is loaded, R performs a fast base hitokiri forward pierce.
    /// </summary>
    public sealed class OkadaShimatsuken : Ability, ISlotHighlightAbility, ISandboxPresetAbility
    {
        public const string Name = "okada_shimatsuken";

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

        // Dash execution transient state (synced with active dash)
        byte activeDashMode; // 0 = none, 1 = DashSlash, 2 = CrossCleaver AoE leap
        int dashLevel = 1;
        bool dashPure;
        bool dashHeavy;
        bool dashEmpowered;
        Vector2 leapDir = Vector2.UnitX;
        readonly HashSet<int> dashHitIds = new HashSet<int>();

        public bool HasStolenMove => StolenForm != OkadaShimatsukenForm.None && StolenRemaining > 1e-4f;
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

        public override int EffectiveCombatLevel(Unit caster)
        {
            if (CanDetonateDelayedCut) return Math.Clamp(StolenLevel > 0 ? StolenLevel : 2, 1, 3);
            if (!HasStolenMove) return CombatLevel;
            return Math.Clamp(StolenLevel, 1, 3);
        }

        public override DamageKind DamageKindFor(Unit caster)
        {
            if (CanDetonateDelayedCut) return DamageKind.Pure;
            if (!HasStolenMove) return DamageKind.Magical;
            if (StolenForm == OkadaShimatsukenForm.FlurryCounter || (StolenTraits & OkadaStolenTraits.PureEdge) != 0)
                return DamageKind.Pure;
            return DamageKind.Magical;
        }

        public override bool RequiresUnitTargetFor(Unit caster) =>
            HasStolenMove && !CanDetonateDelayedCut && StolenForm == OkadaShimatsukenForm.ShadowAmbush;

        public override float UnitCastRangeFor(Unit caster) =>
            RequiresUnitTargetFor(caster) ? Math.Clamp(StolenRange, 550f, 800f) : 0f;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (!RequiresUnitTargetFor(caster)) return true;
            var u = target.Unit;
            if (u == null || !u.IsAlive || u.Team == caster.Team || u.Kind == UnitKind.Ward) return false;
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
            if (CanDetonateDelayedCut) return 1500f;
            if (!HasStolenMove) return DefaultRange;
            return StolenRange;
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
            HasStolenMove || CanDetonateDelayedCut ? StolenCooldown : Cooldown;

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => HasStolenMove || CanDetonateDelayedCut || IsTempestActive;

        public override (int current, int max) SlotCounter(Unit caster) =>
            HasStolenMove ? (1, 1) : (0, 0);

        public override string SlotBadgeText(Unit caster)
        {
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
        public bool TryResolveStolenSource(Simulation world, out Unit sourceOwner, out Ability sourceAbility)
        {
            sourceOwner = null;
            sourceAbility = null;
            if (world == null || StolenSourceUnitId < 0 || StolenSourceAbilityIndex < 0) return false;
            var u = world.GetUnit(StolenSourceUnitId);
            if (u == null || StolenSourceAbilityIndex >= u.Abilities.Count) return false;
            sourceOwner = u;
            sourceAbility = u.Abilities[StolenSourceAbilityIndex];
            return sourceAbility != null;
        }

        /// <summary>
        /// Hybrid classification: inspects the parried enemy ability's real delivery, combat level, damage kind,
        /// range, and terrain behavior (100% hero-agnostic) and loads the matching Shimatsuken form into R.
        /// </summary>
        internal void StealFromParry(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner,
            Ability enemyAbility, int enemyAbilityIndex, bool isProjectile, bool isDash, int attackLevel)
        {
            if (sim == null || caster == null || enemyAbility == null) return;

            var dmgKind = enemyAbility.DamageKindFor(abilityOwner);
            float hintRange = enemyAbility.RangeHintFor(abilityOwner);
            int baseLvl = Math.Max(1, attackLevel > 0 ? attackLevel : enemyAbility.EffectiveCombatLevel(abilityOwner));

            OkadaShimatsukenForm form;
            var explicitKind = enemyAbility.MimicKind;
            if (explicitKind != AbilityMimicKind.Auto)
                form = (OkadaShimatsukenForm)(byte)explicitKind;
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

            var traits = OkadaStolenTraits.None;
            if (dmgKind == DamageKind.Pure) traits |= OkadaStolenTraits.PureEdge;
            if (baseLvl >= 2) traits |= OkadaStolenTraits.HeavyImpact;
            if (OkadaCommon.HasManslayer(caster) || OkadaTalents.HasSwordGenius(caster))
                traits |= OkadaStolenTraits.ManslayerEmpowered;

            // Inherit terrain piercing when parrying a wall-ignoring dash or high-mobility unit.
            if (isDash && attacker?.Dash != null
                && (attacker.Dash.Params.TerrainMode == DashTerrainMode.PassThrough
                    || attacker.Dash.Params.TerrainMode == DashTerrainMode.PassThroughAndSettle))
                traits |= OkadaStolenTraits.PiercesTerrain;
            else if (isProjectile && abilityOwner != null && abilityOwner.HasFreePathing)
                traits |= OkadaStolenTraits.PiercesTerrain;

            int copiedLvl = Math.Clamp(baseLvl + (OkadaTalents.HasHitokiriOfTosa(caster) ? 1 : 0), 1, 3);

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
            if (!HasStolenMove) return;

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            Simulation.Face(caster, dir, instant: true);

            var form = StolenForm;
            var traits = StolenTraits;
            int lvl = EffectiveCombatLevel(caster);
            float range = StolenRange;
            float speed = StolenSpeed;
            bool pure = (traits & OkadaStolenTraits.PureEdge) != 0 || form == OkadaShimatsukenForm.FlurryCounter;
            bool heavy = (traits & OkadaStolenTraits.HeavyImpact) != 0;
            bool empowered = OkadaCommon.HasManslayer(caster)
                || (traits & OkadaStolenTraits.ManslayerEmpowered) != 0
                || OkadaTalents.HasSwordGenius(caster);

            // Consume the stolen charge (DelayedCut keeps icon/level until recast completes or expires).
            if (form != OkadaShimatsukenForm.DelayedCut)
                ClearStolenMove();

            switch (form)
            {
                case OkadaShimatsukenForm.DashSlash:
                    ExecuteDashSlash(sim, caster, origin, target.Point, dir, range, speed, lvl, traits, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.WindBlade:
                    ExecuteWindBlade(sim, caster, origin, dir, range, speed, lvl, traits, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.ShadowAmbush:
                    ExecuteShadowAmbush(sim, caster, target, lvl, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.CrossCleaver:
                    ExecuteCrossCleaverLeap(sim, caster, origin, target.Point, dir, range, lvl, pure, heavy, empowered);
                    break;
                case OkadaShimatsukenForm.FlurryCounter:
                    ExecuteBladeTempest(sim, caster, lvl, empowered);
                    break;
                case OkadaShimatsukenForm.DelayedCut:
                    ExecuteDelayedMark(sim, caster, origin, dir, range, lvl, empowered);
                    break;
            }
        }

        float ComputeStolenRaw(Unit caster, float agiMult, bool empowered)
        {
            float raw = caster.Agility * agiMult;
            if (empowered && OkadaTalents.HasSwordGenius(caster))
                raw *= 1f + OkadaTalents.SwordGeniusShimatsukenBonusFraction;
            return raw;
        }

        void ExecuteDashSlash(
            Simulation sim, Unit caster, Vector2 origin, Vector2 targetPoint, Vector2 dir,
            float maxRange, float speed, int lvl, OkadaStolenTraits traits, bool pure, bool heavy, bool empowered)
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

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (activeDashMode != 1 || target == null || !sim.IsAuthority) return;
            if (!dashHitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            float raw = OkadaCommon.ApplyPreyBonus(caster, target, ComputeStolenRaw(caster, DashAgiMult, dashEmpowered));
            float dealt = dashPure
                ? sim.ApplyDamage(caster, target, raw, isDirect: false)
                : sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (dashHeavy && !target.IsComboProtected)
                    sim.ApplyModifier<StunModifier>(target, caster, 0.45f, isDirect: false);
                EmitCue(sim, caster, OkadaCues.ShimatsukenDashSlash, target.Position);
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

            // Encode pure/heavy/empowered into projectile collision/meta via member fields for hit callback.
            dashLevel = lvl;
            dashPure = pure;
            dashHeavy = heavy;
            dashEmpowered = empowered;

            sim.LaunchProjectile(caster, this, dir, speed, range, dur, pp, origin: origin + dir * 40f);
            if (empowered)
            {
                // Side clone blades at +-16 deg for Manslayer / Sword Genius flair.
                const float angle = 16f * MathF.PI / 180f;
                float c = MathF.Cos(angle), s = MathF.Sin(angle);
                var leftDir = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c);
                var rightDir = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
                var sideP = pp;
                sideP.Radius = 170f;
                sim.LaunchProjectile(caster, this, leftDir, speed * 0.95f, range * 0.88f, dur, sideP, origin: origin + leftDir * 40f);
                sim.LaunchProjectile(caster, this, rightDir, speed * 0.95f, range * 0.88f, dur, sideP, origin: origin + rightDir * 40f);
            }
            EmitCue(sim, caster, OkadaCues.ShimatsukenWindCast, origin);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!sim.IsAuthority || source == null || target == null) return;
            if (!sim.CanHitEnemy(source, target, isDirect: false)) return;

            bool isSide = projectile.Params.Radius < 185f;
            float mult = isSide ? WindAgiMult * 0.50f : WindAgiMult;
            float raw = OkadaCommon.ApplyPreyBonus(source, target, ComputeStolenRaw(source, mult, dashEmpowered));
            float dealt = dashPure
                ? sim.ApplyDamage(source, target, raw, isDirect: false)
                : sim.ApplyMagicalDamage(source, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (dashHeavy && !isSide && !target.IsComboProtected)
                    sim.ApplyModifier<StunModifier>(target, source, 0.50f, isDirect: false);
                // Heavy slashing knockback along the wave trajectory so the wave feels weighty!
                if (!isSide && !target.IsComboProtected && !sim.IsKnockbackBlocked(target, source))
                {
                    Vector2 pushDir = OkadaCommon.SafeDir(projectile.Direction, source.Facing);
                    sim.ApplyKnockback(target, source, pushDir, 210f, 0.20f, 0f, isDirect: false, source: this);
                }
                EmitCue(sim, source, OkadaCues.ShimatsukenWindHit, target.Position);
            }
        }

        void ExecuteShadowAmbush(
            Simulation sim, Unit caster, CastTarget target,
            int lvl, bool pure, bool heavy, bool empowered)
        {
            var victim = target.Unit;
            if (victim == null || !victim.IsAlive || victim.Team == caster.Team) return;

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

            float baseRaw = ComputeStolenRaw(caster, AmbushAgiMult, empowered);
            float raw = OkadaCommon.ApplyPreyBonus(caster, victim, baseRaw);
            var def = sim.ResolveDefense(victim, lvl, strikeDir, behindPos, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = (pure || empowered)
                ? sim.ApplyDamage(caster, victim, raw, isDirect: true)
                : sim.ApplyMagicalDamage(caster, victim, raw, isDirect: true);
            if (dealt > 0f && !victim.IsComboProtected)
                sim.ApplyModifier<StunModifier>(victim, caster, heavy ? 0.85f : 0.65f, isDirect: true);
        }

        void ExecuteCrossCleaverLeap(
            Simulation sim, Unit caster, Vector2 origin, Vector2 targetPoint, Vector2 dir,
            float maxRange, int lvl, bool pure, bool heavy, bool empowered)
        {
            if (caster.IsRooted) return;
            float dist = Math.Clamp(Vector2.Distance(origin, targetPoint), 180f, Math.Clamp(maxRange, 520f, 760f));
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
                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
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
                }
            }
        }

        void ExecuteBladeTempest(Simulation sim, Unit caster, int lvl, bool empowered)
        {
            // Instant 360° moving Blade Tempest: immediate Strong Dispel + LVL shield + 4 spinning Pure slash waves!
            if (sim.IsAuthority)
            {
                sim.Dispel(caster, strong: true, buffs: false, debuffs: true);
                sim.ApplyDefense(caster, caster, Math.Clamp(lvl, 1, 3), 0.65f, angle: 360f, ParryKind.None, source: this);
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

            const float radius = 360f;
            float agiMult = isFinal ? FlurryHit2AgiMult : FlurryHit1AgiMult * 0.55f;
            float baseRaw = ComputeStolenRaw(caster, agiMult, TempestEmpowered);
            bool landedAny = false;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                Vector2 outDir = OkadaCommon.SafeDir(enemy.Position - center, caster.Facing);
                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, TempestLevel, outDir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    landedAny = true;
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

            if (isFinal && landedAny)
                sim.Dispel(caster, strong: true, buffs: false, debuffs: true);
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

                    float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, markRaw);
                    var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                    if (dealt > 0f)
                    {
                        var scar = sim.ApplyModifier<OkadaDelayedCutModifier>(enemy, caster, DelayedRecastWindow, isDirect: false);
                        if (scar != null)
                        {
                            scar.DetonateDamage = OkadaCommon.ApplyPreyBonus(caster, enemy, boomRaw);
                            scar.StunDuration = 0.65f;
                            scar.TotalDuration = DelayedRecastWindow;
                            scar.AttackLevel = lvl;
                            scar.PureDamage = true;
                            markedAny = true;
                        }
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
            }
        }

        void ExecuteDelayedDetonate(Simulation sim, Unit caster)
        {
            DelayedRecastRemaining = 0f;
            ClearStolenMove();
            CooldownRemaining = sim.Wtf ? 0f : StolenCooldown;
            EmitCue(sim, caster, OkadaCues.ShimatsukenDelayedDetonate, caster.Position);
            if (!sim.IsAuthority) return;

            const float maxRangeSq = 1500f * 1500f;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!enemy.IsAlive || enemy.Team == caster.Team) continue;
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
                if (dealt > 0f && !enemy.IsComboProtected && stun > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, stun, isDirect: true);
                EmitCue(sim, caster, OkadaCues.ShimatsukenDelayedBoom, enemy.Position);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (DelayedRecastRemaining > 0f)
            {
                DelayedRecastRemaining = MathF.Max(0f, DelayedRecastRemaining - dt);
                if (DelayedRecastRemaining <= 1e-4f)
                {
                    DelayedRecastRemaining = 0f;
                    ClearStolenMove();
                    if (CooldownRemaining <= 0f)
                        CooldownRemaining = sim.Wtf ? 0f : StolenCooldown;
                }
            }

            if (StolenRemaining > 0f && DelayedRecastRemaining <= 1e-4f)
            {
                StolenRemaining = MathF.Max(0f, StolenRemaining - dt);
                if (StolenRemaining <= 1e-4f)
                    ClearStolenMove();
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

            float baseRaw = ComputeStolenRaw(caster, CleaverAgiMult * 0.40f, CrossCloneEmpowered);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = 320f + enemy.HullRadius;
                if (Vector2.DistanceSquared(CrossCloneOrigin, enemy.Position) > reach * reach) continue;

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, CrossCloneLevel, CrossCloneDir, CrossCloneOrigin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                if (CrossClonePure) sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                else sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
            }
        }

        void FireDashCloneSlash(Simulation sim, Unit caster)
        {
            EmitCue(sim, caster, OkadaCues.ShimatsukenDashSlash, DashCloneEnd);
            if (!sim.IsAuthority) return;

            Vector2 dir = OkadaCommon.SafeDir(DashCloneEnd - DashCloneStart, caster.Facing);
            float baseRaw = caster.Agility * DashAgiMult * 0.45f;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, DashCloneStart, DashCloneEnd, 110f, enemy.HullRadius)) continue;

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, DashCloneLevel, dir, DashCloneStart, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                if (DashClonePure) sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                else sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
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

            if (StolenLevel < 1 || StolenLevel > 6
                || !(StolenRange >= 0f && StolenRange <= 5000f)
                || !(StolenSpeed >= 0f && StolenSpeed <= 10000f)
                || !(StolenRemaining >= 0f && StolenRemaining <= 120f)
                || !(DelayedRecastRemaining >= 0f && DelayedRecastRemaining <= 30f)
                || TempestTicksRemaining > 8
                || !(TempestTickTimer >= 0f && TempestTickTimer <= 10f)
                || !(CrossCloneTimer >= 0f && CrossCloneTimer <= 10f)
                || !(DashCloneTimer >= 0f && DashCloneTimer <= 10f))
                throw new InvalidDataException("Bad OkadaShimatsuken state.");
        }

        internal override void ResetSnapshotState()
        {
            ClearStolenMove();
            DelayedRecastRemaining = 0f;
            LastBlinkOrigin = Vector2.Zero;
            LeapActive = false;
            LeapTargetPos = Vector2.Zero;
            TempestTicksRemaining = 0;
            TempestTickTimer = 0f;
            CrossCloneTimer = 0f;
            DashCloneActive = false;
            DashCloneTimer = 0f;
            activeDashMode = 0;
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
                DelayedRecastRemaining = 0f;
                CooldownRemaining = 0f;
                return;
            }

            if (presetIndex > (int)OkadaShimatsukenForm.DelayedCut) return;

            var form = (OkadaShimatsukenForm)presetIndex;
            var traits = OkadaStolenTraits.HeavyImpact;
            if (form == OkadaShimatsukenForm.WindBlade) traits |= OkadaStolenTraits.PiercesTerrain;
            if (form == OkadaShimatsukenForm.FlurryCounter) traits |= OkadaStolenTraits.PureEdge;
            if (OkadaCommon.HasManslayer(caster) || OkadaTalents.HasSwordGenius(caster))
                traits |= OkadaStolenTraits.ManslayerEmpowered;

            StolenForm = form;
            StolenTraits = traits;
            StolenLevel = Math.Clamp(2 + (OkadaTalents.HasHitokiriOfTosa(caster) ? 1 : 0), 1, 3);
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
