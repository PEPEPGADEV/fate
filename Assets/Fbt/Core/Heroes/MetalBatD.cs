using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat D (metal_bat_d — Fighting Spirit &amp; Batter's Eye):
    /// - Passive Fighting Spirit (0..100; 0..150 w/ Unbroken Spirit): builds from taking damage, hitting enemies with
    ///   skills or launched objects, deflecting enemy projectiles, and bowling collisions (never from whiffed casts,
    ///   empty prop launches, or own/allied bats). Scales Strength (+1.5 per 10 Spirit; +2.0 w/ Unbroken Spirit),
    ///   Move Speed (+56; up to +70 w/ Unbroken Spirit), and cast &amp; animation speed (+15%; up to +20% w/ Unbroken Spirit). Never grants bonus Combat Level.
    /// - Passive Bullet-Time Slow: strongly slows non-own un-batted projectiles in a tight frontal arc (360 u, 160°;
    ///   360° all around with Red 2 Technicality) to 0.12× speed so they can be home-run batted.
    /// - With Yellow 2 (Heavy Ball), swaps into the active unit-targeted <see cref="MetalBatDHeavyBall"/> uppercut via <see cref="ActiveForm"/>.
    /// - Hosts shared batting, map-prop launching/landing/shattering/ricochet, Pro Athlete click-point aiming, and bowling collisions.
    /// </summary>
    public sealed partial class MetalBatD : Ability, IPassiveStatsAbility, IRewindableResourceAbility, IUniqueResourceRefillAbility
    {
        public const string Name = "metal_bat_d";

        public const int CueUndyingProc = 3;
        public const int CueWallSlam = 10;
        public const int CueUnitCollision = 11;
        public const int CuePropImpact = 12;
        public const int CuePropLaunch = 13;
        public const int CueBatHomeRun = 14;
        public const int CuePropShatter = 15;

        public const float MinCastSpeedScale = 1f / 1.20f;

        readonly List<Projectile> scratchBatted = new List<Projectile>(8);
        readonly List<int> scratchEnemyProjIds = new List<int>(8);
        readonly List<(int propId, float distSq, bool airborne)> scratchPropCandidates = new List<(int, float, bool)>(16);
        bool inOwnPropHit;
        bool inSpiritGripBonus;
        internal bool SuppressAbilitySpiritGain;

        public float SlowRadius { get; private set; } = 360f;
        public float SlowAngle { get; private set; } = 160f;
        public float SlowSpeedScale { get; private set; } = 0.12f;
        public float MaxBaseSpirit { get; private set; } = 100f;
        public float SpiritDecayDelay { get; private set; } = 5.0f;
        public float SpiritDecayPerSec { get; private set; } = 8.0f;
        public float SpiritPerDamageDivisor { get; private set; } = 20f;
        public float SpiritOnAbilityHit { get; private set; } = 4f;
        public float SpiritOnBat { get; private set; } = 8f;
        public float SpiritStrengthPer10 { get; private set; } = 1.5f;
        public float MaxSpiritMoveSpeed { get; private set; } = 56f;
        public float MaxSpiritCastSpeedPct { get; private set; } = 15f;
        public float WallSlamDamageMult { get; private set; } = 0.86f;
        public float WallSlamStun { get; private set; } = 0.50f;
        public float UnitCollisionDamageMult { get; private set; } = 0.86f;
        public float UnitCollisionStun { get; private set; } = 0.50f;
        public float UnitCollisionBumpDist { get; private set; } = 200f;
        public float UnitCollisionBumpDur { get; private set; } = 0.20f;
        public float PropCollisionDamageMult { get; private set; } = 0.86f;
        public float PropCollisionStun { get; private set; } = 0.50f;

        public MetalBatDHeavyBall HeavyBallActive { get; internal set; }

        public float Spirit { get; internal set; }
        public float OutOfCombatElapsed { get; internal set; }
        public bool UndyingUsedThisRound { get; internal set; }
        public float RoundSpiritGained { get; internal set; }
        public float RoundSpiritHealed { get; internal set; }

        public static MetalBatD Of(Unit unit) => unit?.FindAbility<MetalBatD>();

        public static MetalBatD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new MetalBatD
            {
                CastTime = 0f,
                Cooldown = 0f,
                SlowRadius = Math.Max(80f, Kv1.Float(v, "slow_radius", 360f)),
                SlowAngle = Math.Clamp(Kv1.Float(v, "slow_angle", 160f), 30f, 360f),
                SlowSpeedScale = Math.Clamp(Kv1.Float(v, "slow_speed_scale", 0.12f), 0.04f, 1f),
                MaxBaseSpirit = Math.Max(10f, Kv1.Float(v, "max_spirit", 100f)),
                SpiritDecayDelay = Math.Max(0.5f, Kv1.Float(v, "spirit_decay_delay", 5.0f)),
                SpiritDecayPerSec = Math.Max(0f, Kv1.Float(v, "spirit_decay_per_sec", 8.0f)),
                SpiritPerDamageDivisor = Math.Max(1f, Kv1.Float(v, "spirit_per_damage_divisor", 20f)),
                SpiritOnAbilityHit = Math.Max(0f, Kv1.Float(v, "spirit_on_ability_hit", 4f)),
                SpiritOnBat = Math.Max(0f, Kv1.Float(v, "spirit_on_bat", 8f)),
                SpiritStrengthPer10 = Math.Max(0f, Kv1.Float(v, "spirit_strength_per_10", 1.5f)),
                MaxSpiritMoveSpeed = Math.Max(0f, Kv1.Float(v, "max_spirit_move_speed", 56f)),
                MaxSpiritCastSpeedPct = Math.Clamp(Kv1.Float(v, "max_spirit_cast_speed_pct", 15f), 0f, 20f),
                WallSlamDamageMult = Math.Max(0f, Kv1.Float(v, "wall_slam_damage_mult", 0.86f)),
                WallSlamStun = Math.Max(0f, Kv1.Float(v, "wall_slam_stun", 0.50f)),
                UnitCollisionDamageMult = Math.Max(0f, Kv1.Float(v, "unit_collision_damage_mult", 0.86f)),
                UnitCollisionStun = Math.Max(0f, Kv1.Float(v, "unit_collision_stun", 0.50f)),
                UnitCollisionBumpDist = Math.Max(0f, Kv1.Float(v, "unit_collision_bump_dist", 200f)),
                UnitCollisionBumpDur = Math.Max(0.05f, Kv1.Float(v, "unit_collision_bump_dur", 0.20f)),
                PropCollisionDamageMult = Math.Max(0f, Kv1.Float(v, "prop_collision_damage_mult", 0.86f)),
                PropCollisionStun = Math.Max(0f, Kv1.Float(v, "prop_collision_stun", 0.50f)),
            };
        }

        public float EffectiveStrengthPer10Spirit(Unit caster) =>
            SpiritStrengthPer10 + (MetalBatTalents.HasUnbrokenSpirit(caster) ? MetalBatTalents.UnbrokenSpiritExtraStrengthPer10 : 0f);

        public float MaxSpirit(Unit caster) =>
            MetalBatTalents.HasUnbrokenSpirit(caster) ? MetalBatTalents.UnbrokenSpiritMaxSpirit : MaxBaseSpirit;
        public float SpiritFraction(Unit caster) =>
            caster != null && caster.ArePassivesDisabled ? 0f : Math.Clamp(Spirit / Math.Max(1f, MaxSpirit(caster)), 0f, 1f);
        float BaseSpiritRatio(Unit caster) =>
            caster != null && caster.ArePassivesDisabled ? 0f : Math.Clamp(Spirit / Math.Max(1f, MaxBaseSpirit), 0f, 1.5f);
        public bool IsPumpedUp(Unit caster) => Spirit >= 70f;
        public static float AttackPower(Unit caster) => caster == null ? 60f : Math.Max(1f, caster.Strength);

        /// <summary>Animation/cast speed multiplier from Fighting Spirit (1.0× at 0 Spirit, 1.15× at 100, up to 1.20× at 150).</summary>
        public static float CastSpeedMultiplierFor(Unit caster)
        {
            var d = Of(caster);
            if (d == null) return 1f;
            float bonus = Math.Min(0.20f, (d.MaxSpiritCastSpeedPct * 0.01f) * d.BaseSpiritRatio(caster));
            return 1f + bonus;
        }

        /// <summary>Cast time divisor from Fighting Spirit (1.0× down to ~0.833× at 150 Spirit).</summary>
        public static float CastTimeScaleFor(Unit caster) => 1f / CastSpeedMultiplierFor(caster);

        public float EffectiveSlowAngle(Unit caster) =>
            MetalBatTalents.HasTechnicality(caster) ? 360f : SlowAngle;

        /// <summary>Max total HP that Red 1 Unbroken Spirit may heal Metal Bat across the current round (hard-capped at 50% MaxHP).</summary>
        public float UnbrokenRoundHealCap(Unit caster) =>
            caster == null ? 0f
                : caster.MaxHealth * Math.Min(
                    MetalBatTalents.UnbrokenHealMaxRoundCapFraction,
                    MetalBatTalents.UnbrokenHealBaseRoundCapFraction
                        + RoundSpiritGained * MetalBatTalents.UnbrokenHealCapFractionPerSpirit);

        /// <summary>Remaining HP that Red 1 Unbroken Spirit can still passively heal Metal Bat in the current round.</summary>
        public float UnbrokenRoundHealRemaining(Unit caster) =>
            Math.Max(0f, UnbrokenRoundHealCap(caster) - RoundSpiritHealed);

        public override bool IsPassive => true;
        internal override bool HasActiveForm => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlowRadius;
        public override float AreaHint => SlowRadius;
        public override float ConeAngleHintFor(Unit caster) => EffectiveSlowAngle(caster);
        internal override bool CollidesKnockbackWithUnits => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            HeavyBallActive != null && MetalBatTalents.HasHeavyBall(caster) ? HeavyBallActive : this;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            MetalBatTalents.HasHeavyAlloy(owner) ? MetalBatTalents.HeavyAlloyMaxHealthBonus : 0f;
        float IPassiveStatsAbility.StrengthBonus(Unit owner) =>
            MetalBatTalents.HasHeavyAlloy(owner) ? MetalBatTalents.HeavyAlloyStrengthBonus : 0f;

        float IRewindableResourceAbility.CaptureClockResource() => Spirit;
        void IRewindableResourceAbility.RestoreClockResource(float saved) =>
            Spirit = Math.Clamp(saved, 0f, MetalBatTalents.UnbrokenSpiritMaxSpirit);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = new ResourceBarState(ResourceBarStyle.FightingSpirit, Spirit, 0f, MaxSpirit(caster));
            return true;
        }

        public void AddSpirit(Unit caster, float amount)
        {
            if (caster == null || !caster.IsAlive || caster.ArePassivesDisabled || !(amount > 0f)) return;
            OutOfCombatElapsed = 0f;
            float talentScale = MetalBatTalents.HasUnbrokenSpirit(caster) ? MetalBatTalents.UnbrokenSpiritGainScale : 1f;
            float gain = amount * talentScale * caster.ResourceGainMultiplier;
            if (gain <= 0f) return;
            RoundSpiritGained = Math.Min(50000f, RoundSpiritGained + gain);
            Spirit = Math.Clamp(Spirit + gain, 0f, MaxSpirit(caster));
        }

        internal void AddBatSpirit(Unit caster)
        {
            if (caster == null) return;
            float spiritGain = MetalBatTalents.HasSpiritGrip(caster) ? MetalBatTalents.SpiritGripBatSpirit : SpiritOnBat;
            AddSpirit(caster, spiritGain);
        }

        internal void AddFlatSpirit(Simulation sim, Unit caster, float amount)
        {
            if (caster == null || !caster.IsAlive || caster.ArePassivesDisabled || !(amount > 0f)) return;
            OutOfCombatElapsed = 0f;
            float max = MaxSpirit(caster);
            float next = Math.Min(max, Spirit + amount);
            float added = Math.Max(0f, next - Spirit);
            if (added > 0f) RoundSpiritGained = Math.Min(50000f, RoundSpiritGained + added);
            Spirit = next;
            SyncSpiritAura(sim, caster);
        }

        internal void FillMaxSpirit(Simulation sim, Unit caster) =>
            AddFlatSpirit(sim, caster, MaxSpirit(caster));

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            AddFlatSpirit(sim, owner, MaxSpirit(owner) * Math.Clamp(fraction, 0f, 1f));
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        /// <summary>Resolves launch/knockback direction: straight toward clicked point with Pro Athlete when clicking away from the target's body, otherwise fallbackDir.</summary>
        internal static Vector2 ResolveAimedLaunchDir(Unit caster, Vector2 subjectPos, Vector2? clickPoint, Vector2 fallbackDir)
        {
            if (MetalBatTalents.HasProAthlete(caster) && clickPoint.HasValue
                && Simulation.TryDirection(subjectPos, clickPoint.Value, out var toClick, out double d) && d > 95f)
            {
                // If the player clicked slightly short right between Metal Bat and the target (within 150 u of target),
                // keep the forward swing direction rather than reversing knockback backward into Metal Bat.
                if (caster != null)
                {
                    var casterToClick = clickPoint.Value - caster.Position;
                    var casterToSubject = subjectPos - caster.Position;
                    if (d <= 155f && Vector2.Dot(casterToClick, casterToSubject) > 0f
                        && casterToClick.LengthSquared() < casterToSubject.LengthSquared())
                        return Simulation.SafeForwardOr(fallbackDir, caster.Facing);
                }
                return toClick;
            }
            return Simulation.SafeForwardOr(fallbackDir, caster?.Facing ?? Vector2.UnitX);
        }

        /// <summary>True when a world point lies inside Metal Bat's passive projectile-slow zone (160° frontal base, 360° with Technicality).</summary>
        public bool IsPointInSlowZone(Unit owner, Vector2 point, float extraRadius = 0f)
        {
            if (owner == null || !owner.IsAlive || owner.ArePassivesDisabled || Simulation.IsEffectivelyStunned(owner))
                return false;
            var offset = point - owner.Position;
            float dist = offset.Length();
            float reach = SlowRadius + extraRadius;
            if (dist > reach) return false;
            float angle = EffectiveSlowAngle(owner);
            if (angle >= 359.5f || dist <= 85f) return true;
            var forward = Simulation.SafeForward(owner);
            float minDot = MathF.Cos(angle * MathF.PI / 360f);
            return Vector2.Dot(forward, offset) >= dist * minDot - 1e-6f;
        }

        public bool IsPointInFrontalSlowZone(Unit owner, Vector2 point, float extraRadius = 0f) =>
            IsPointInSlowZone(owner, point, extraRadius);

        internal override float ModifyProjectileSpeedScale(Simulation sim, Unit owner, Projectile projectile)
        {
            if (projectile == null || projectile.PendingEnd != null || !projectile.Params.HitUnits)
                return 1f;
            // Never slow own projectiles, freshly launched props, or already-batted projectiles.
            if (projectile.BatBoostCount > 0) return 1f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, sim.GetUnit(projectile.SourceId));
            bool isOwn = attacker != null
                ? attacker.SharesOwner(owner)
                : (projectile.Team == owner.Team && (projectile.SourceId == owner.Id || projectile.SenderId == owner.Id));
            bool isFriendlyProp = projectile.MapPropId >= 0
                && (attacker != null ? sim.AreAllies(owner, attacker) : (!sim.IsFreeForAll && projectile.Team == owner.Team));
            if (isOwn || isFriendlyProp)
                return 1f;
            if (projectile.LastBattedTick == sim.Tick) return 1f;

            return IsPointInSlowZone(owner, projectile.Position, projectile.Params.Radius)
                ? SlowSpeedScale
                : 1f;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(damage > 0f)) return;
            OutOfCombatElapsed = 0f;
            if (owner.ArePassivesDisabled) return;
            float scale = MetalBatTalents.HasStreetTough(owner) ? MetalBatTalents.StreetToughSpiritTakenScale : 1f;
            AddSpirit(owner, (damage / Math.Max(1f, SpiritPerDamageDivisor)) * scale);
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(damage > 0f)) return;
            if (target == null || !owner.IsSkillOpponent(target) || target.Kind == UnitKind.Ward) return;
            OutOfCombatElapsed = 0f;
            if (!SuppressAbilitySpiritGain && sim.activeDamageSource == DamageSourceKind.Ability && !owner.ArePassivesDisabled)
                AddSpirit(owner, SpiritOnAbilityHit);

            // White 7 (Spirit Grip): batted enemy projectiles deal +30% bonus damage.
            if (sim.activeDamageIsProjectile && !inOwnPropHit && !inSpiritGripBonus
                && sim.activeDamageSource == DamageSourceKind.Ability
                && MetalBatTalents.HasSpiritGrip(owner) && target.IsAlive)
            {
                inSpiritGripBonus = true;
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Proc;
                try
                {
                    sim.ApplyDamage(owner, target, damage * MetalBatTalents.SpiritGripBattedDamageBonus, isDirect: false);
                }
                finally
                {
                    sim.activeDamageSource = prevSource;
                    inSpiritGripBonus = false;
                }
            }
        }

        internal override bool TryPreventLethalDamage(Simulation sim, Unit owner, Unit source, float remainingDamage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !MetalBatTalents.HasUnbrokenSpirit(owner))
                return false;
            if (Spirit <= 1e-4f) return false;
            if (UndyingUsedThisRound && !sim.Wtf) return false;

            if (!sim.Wtf) UndyingUsedThisRound = true;
            OutOfCombatElapsed = 0f;

            var mod = sim.ApplyModifier<MetalBatUndyingModifier>(owner, owner, MetalBatTalents.UnbrokenUndyingMaxDuration, isDirect: true);
            if (mod != null)
            {
                mod.Elapsed = 0f;
                mod.MaxDuration = MetalBatTalents.UnbrokenUndyingMaxDuration;
            }
            SyncSpiritAura(sim, owner);
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this),
                position: owner.Position, secondaryId: CueUndyingProc);
            return true;
        }

        // --- Shared batting, map-prop launching/landing/breaking & bowling collision helpers ---

        public int BatEverythingInArc(Simulation sim, Unit caster, Ability source, Vector2 aimDir,
            float radius, float angle, int maxEnemyProjLevel, bool includeMapProps = true, int maxProps = 1,
            Vector2? clickPoint = null, bool skipUnitTargetedEnemy = false, uint castGroup = 0) =>
            BatInArcCore(sim, caster, aimDir, radius, angle, maxEnemyProjLevel,
                includeOwn: true, includeAlly: true, includeEnemy: true,
                includeMapProps: includeMapProps, maxProps: maxProps, speedMultiplier: 1.85f, clickPoint: clickPoint,
                skipUnitTargetedEnemy: skipUnitTargetedEnemy, fromQ: source is MetalBatQ, castGroup: castGroup);

        internal int BatOwnAllyAndPropsInArc(Simulation sim, Unit caster, Ability source, Vector2 aimDir,
            float radius, float angle, int maxProps = 2, Vector2? clickPoint = null, uint castGroup = 0) =>
            BatInArcCore(sim, caster, aimDir, radius, angle, maxEnemyProjLevel: 0,
                includeOwn: true, includeAlly: true, includeEnemy: false,
                includeMapProps: true, maxProps: maxProps, speedMultiplier: 1.85f, clickPoint: clickPoint,
                skipUnitTargetedEnemy: false, fromQ: source is MetalBatQ, castGroup: castGroup);

        internal int BatOwnAllyAndPropsInArcWithCounts(Simulation sim, Unit caster, Ability source, Vector2 aimDir,
            float radius, float angle, int maxProps, Vector2? clickPoint, List<int> trackedProjIds, out int propsLaunched, uint castGroup = 0)
        {
            propsLaunched = 0;
            if (sim == null || caster == null || !caster.IsAlive) return 0;
            var dir = Simulation.SafeForwardOr(aimDir, caster.Facing);

            scratchBatted.Clear();
            int projCount = sim.BatProjectilesInArc(caster, dir, radius, angle, maxEnemyLevel: 0,
                minSpeed: 2900f, speedMultiplier: 1.85f, minRemainingDistance: 1700f,
                bonusDuration: 1.4f, levelBonus: BattingLevelBonus(caster), maxLevelCap: 5,
                includeOwn: true, includeAlly: true, includeEnemy: false, outBatted: scratchBatted,
                skipProjectileIds: trackedProjIds);

            for (int i = 0; i < scratchBatted.Count; i++)
            {
                var p = scratchBatted[i];
                if (clickPoint.HasValue && MetalBatTalents.HasProAthlete(caster))
                    p.Direction = ResolveAimedLaunchDir(caster, p.Position, clickPoint, dir);
                if (castGroup != 0 && p.MapPropId >= 0)
                    SetProjectileCastGroup(p.Id, castGroup);
                if (trackedProjIds != null && !trackedProjIds.Contains(p.Id))
                    trackedProjIds.Add(p.Id);
                OnBattedProjectileEffects(sim, caster, p, emitHomeRunCue: true, grantSpirit: false);
            }
            scratchBatted.Clear();

            if (maxProps > 0)
                propsLaunched = LaunchPropsInArc(sim, caster, caster.Position, dir, radius, angle, maxProps, clickPoint,
                    fromQ: source is MetalBatQ, outLaunchedProjIds: trackedProjIds, castGroup: castGroup);
            return projCount + propsLaunched;
        }

        internal static bool IsEnemyProjectile(Simulation sim, Unit batter, Projectile p)
        {
            if (sim == null || batter == null || p == null) return false;
            var projAttacker = sim.EffectiveProjectileAttacker(p, sim.GetUnit(p.SourceId));
            bool isOwn = projAttacker != null ? projAttacker.SharesOwner(batter) : (p.Team == batter.Team && p.SourceId == batter.Id);
            return !isOwn && (sim.IsFreeForAll || p.Team != batter.Team);
        }

        int BatInArcCore(Simulation sim, Unit caster, Vector2 aimDir, float radius, float angle,
            int maxEnemyProjLevel, bool includeOwn, bool includeAlly, bool includeEnemy,
            bool includeMapProps, int maxProps, float speedMultiplier, Vector2? clickPoint,
            bool skipUnitTargetedEnemy = false, bool fromQ = false, uint castGroup = 0)
        {
            if (sim == null || caster == null || !caster.IsAlive) return 0;
            var dir = Simulation.SafeForwardOr(aimDir, caster.Facing);

            scratchEnemyProjIds.Clear();
            if (includeEnemy)
            {
                var projs = sim.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.PendingEnd == null && p.Params.HitUnits && IsEnemyProjectile(sim, caster, p))
                        scratchEnemyProjIds.Add(p.Id);
                }
            }

            scratchBatted.Clear();
            int count = sim.BatProjectilesInArc(caster, dir, radius, angle, maxEnemyProjLevel,
                minSpeed: 2900f, speedMultiplier: speedMultiplier, minRemainingDistance: 1700f,
                bonusDuration: 1.4f, levelBonus: BattingLevelBonus(caster), maxLevelCap: 5,
                includeOwn: includeOwn, includeAlly: includeAlly, includeEnemy: includeEnemy, outBatted: scratchBatted,
                skipUnitTargetedEnemy: skipUnitTargetedEnemy);

            for (int i = 0; i < scratchBatted.Count; i++)
            {
                var p = scratchBatted[i];
                if (clickPoint.HasValue && MetalBatTalents.HasProAthlete(caster))
                    p.Direction = ResolveAimedLaunchDir(caster, p.Position, clickPoint, dir);
                if (castGroup != 0 && p.MapPropId >= 0)
                    SetProjectileCastGroup(p.Id, castGroup);
                bool wasEnemy = includeEnemy && scratchEnemyProjIds.Contains(p.Id);
                OnBattedProjectileEffects(sim, caster, p, emitHomeRunCue: true, grantSpirit: wasEnemy);
            }
            scratchBatted.Clear();
            scratchEnemyProjIds.Clear();

            if (includeMapProps && maxProps > 0)
                count += LaunchPropsInArc(sim, caster, caster.Position, dir, radius, angle, maxProps, clickPoint, fromQ: fromQ, castGroup: castGroup);
            return count;
        }

        internal int BatProjectilesInLine(Simulation sim, Unit caster, Vector2 start, Vector2 end, float halfWidth,
            int maxEnemyProjLevel, float speedMultiplier = 2.0f, Vector2? clickPoint = null, uint castGroup = 0)
        {
            if (sim == null || caster == null || !caster.IsAlive) return 0;
            var dir = Simulation.SafeDirection(start, end, caster.Facing, out _);
            int levelBonus = BattingLevelBonus(caster), count = 0;
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || p.LastBattedTick == sim.Tick) continue;
                bool isEnemy = IsEnemyProjectile(sim, caster, p);
                if (isEnemy && (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxEnemyProjLevel))
                    continue;
                if (Simulation.DistanceToSegment(p.Position, start, end) > halfWidth + p.Params.Radius) continue;
                var launchDir = ResolveAimedLaunchDir(caster, p.Position, clickPoint, dir);
                if (BatSingleProjectile(sim, caster, p, p.Position, launchDir, minSpeed: 2900f, speedMultiplier: speedMultiplier, levelBonus: levelBonus, emitHomeRunCue: true))
                {
                    if (castGroup != 0 && p.MapPropId >= 0)
                        SetProjectileCastGroup(p.Id, castGroup);
                    count++;
                }
            }
            return count;
        }

        internal bool DeflectIncomingProjectile(Simulation sim, Unit owner, Projectile p, Vector2 contact,
            Vector2 aimDir, float minSpeed, float speedMultiplier, bool emitDefaultCue, Vector2? clickPoint = null)
        {
            var finalDir = ResolveAimedLaunchDir(owner, contact, clickPoint, aimDir);
            return BatSingleProjectile(sim, owner, p, contact, finalDir, minSpeed, speedMultiplier, BattingLevelBonus(owner), emitDefaultCue);
        }

        bool BatSingleProjectile(Simulation sim, Unit batter, Projectile p, Vector2 contactPos, Vector2 aimDir,
            float minSpeed, float speedMultiplier, int levelBonus, bool emitHomeRunCue)
        {
            if (p == null || p.PendingEnd != null || !p.Params.HitUnits || p.LastBattedTick == sim.Tick) return false;

            var dir = Simulation.SafeForwardOr(aimDir, batter.Facing);
            bool wasEnemy = IsEnemyProjectile(sim, batter, p);
            p.Position = contactPos;
            if (wasEnemy)
            {
                if (!sim.ParryProjectile(p, batter.Team, dir, batter) || p.PendingEnd != null) return false;
            }
            else
            {
                p.From = p.Position;
                p.Team = batter.Team;
                p.SenderId = batter.Id;
                p.TurnRateRad = p.TurnRemaining = 0f;
                p.hitTimes.Clear();
                p.hitTimes[batter.Id] = p.Elapsed;
                sim.EmitEvent(batter.Id, SimEventKind.Parry, position: p.Position);
            }

            p.Direction = dir;
            p.TargetUnitId = -1;
            var pr = p.Params;
            pr.TargetUnitId = -1;
            pr.DirectOnly = false;
            if (!pr.LevelLocked && levelBonus > 0 && pr.Level < 5) pr.Level = Math.Min(5, pr.Level + levelBonus);
            if (pr.Level > 0) pr.CollideWithAttacks = true;
            p.Params = pr;

            p.Speed = Math.Max(p.Speed * Math.Max(1f, speedMultiplier), Math.Max(0f, minSpeed));
            p.SlowAfter = -1f;
            p.SlowSpeed = 0f;
            p.Traveled = 0f;
            p.Distance = Math.Max(p.Distance, 1700f);
            p.Duration = Math.Max(p.Duration, p.Elapsed + 1.4f);
            if (p.BatBoostCount < byte.MaxValue) p.BatBoostCount++;
            p.LastBattedTick = sim.Tick;

            OnBattedProjectileEffects(sim, batter, p, emitHomeRunCue, grantSpirit: wasEnemy);
            return true;
        }

        void OnBattedProjectileEffects(Simulation sim, Unit caster, Projectile proj, bool emitHomeRunCue, bool grantSpirit)
        {
            ApplyBatReward(sim, caster, proj != null ? proj.Position : caster.Position, emitHomeRunCue, grantSpirit);
            if (proj != null)
                MetalBatTCatch.Of(caster)?.TrackProjectile(proj.Id, proj.Position);
        }

        void ApplyBatReward(Simulation sim, Unit caster, Vector2 pos, bool emitHomeRunCue, bool grantSpirit)
        {
            if (grantSpirit)
                AddBatSpirit(caster);
            if (MetalBatTalents.HasSpiritGrip(caster) && sim.IsAuthority)
            {
                var haste = sim.ApplyModifier<MetalBatHasteModifier>(caster, caster, MetalBatTalents.SpiritGripHasteDuration, isDirect: true);
                if (haste != null)
                {
                    haste.MoveSpeedPct = MetalBatTalents.SpiritGripHastePct;
                    haste.TotalDuration = MetalBatTalents.SpiritGripHasteDuration;
                }
            }
            if (emitHomeRunCue)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: pos, secondaryId: CueBatHomeRun);
        }

        static int BattingLevelBonus(Unit caster) => 1;

        internal void SyncTalents(Simulation sim, Unit caster, int unlockedNodeIndex = -1)
        {
            if (caster == null) return;
            float max = MaxSpirit(caster);
            if (Spirit > max) Spirit = max;
            if (sim != null) SyncSpiritAura(sim, caster);
        }

        internal void SyncSpiritAura(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            if (!caster.IsAlive)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is MetalBatSpiritAuraModifier)
                        caster.modifiers.RemoveAt(i);
                return;
            }

            float baseRatio = Math.Clamp(Spirit / Math.Max(1f, MaxBaseSpirit), 0f, 1.5f);
            float strAdd = (Spirit / 10f) * EffectiveStrengthPer10Spirit(caster);
            float msAdd = MaxSpiritMoveSpeed * Math.Min(1.25f, baseRatio);
            float mrAdd = MetalBatTalents.HasUnbrokenSpirit(caster)
                ? MetalBatTalents.UnbrokenSpiritMaxMagicResist * Math.Clamp(Spirit / MetalBatTalents.UnbrokenSpiritMaxSpirit, 0f, 1f)
                : 0f;
            float msPct = MetalBatCombo.Of(caster) is MetalBatCombo gCombo && gCombo.IsSlamming
                ? gCombo.SlamMoveSpeedPct
                : (MetalBatF.Of(caster) is MetalBatF f && f.IsSpinning ? f.EffectiveSpinMoveSpeedPct(caster) : 0f);

            var aura = MetalBatSpiritAuraModifier.Of(caster);
            if (strAdd > 1e-4f || msAdd > 1e-4f || Math.Abs(msPct) > 1e-4f || mrAdd > 1e-4f)
            {
                if (aura == null)
                {
                    aura = new MetalBatSpiritAuraModifier { Parent = caster, Caster = caster, Remaining = 1f };
                    caster.modifiers.Add(aura);
                }
                aura.StrengthAdd = strAdd;
                aura.MoveSpeedAdd = msAdd;
                aura.MoveSpeedPctAdd = msPct;
                aura.MagicResistAdd = mrAdd;
            }
            else if (aura != null) caster.modifiers.Remove(aura);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            bool undying = MetalBatUndyingModifier.Of(caster) != null;

            if (Spirit > 0f && !undying)
            {
                OutOfCombatElapsed += dt;
                float delay = SpiritDecayDelay + (MetalBatTalents.HasStreetTough(caster) ? MetalBatTalents.StreetToughDecayDelayBonus : 0f);
                if (OutOfCombatElapsed >= delay) Spirit = Math.Max(0f, Spirit - SpiritDecayPerSec * dt);
            }
            else if (Spirit <= 0f)
            {
                OutOfCombatElapsed = 0f;
            }

            // Red 1 (Unbroken Spirit): at <50% HP, Fighting Spirit passively heals Metal Bat up to 49% MaxHP
            // (strictly capped per round at 25% MaxHP + scale from total Fighting Spirit gained this round).
            if (sim.IsAuthority && caster.IsAlive && !undying && MetalBatTalents.HasUnbrokenSpirit(caster)
                && !caster.ArePassivesDisabled && !caster.HealingDisabled && Spirit > 1e-4f)
            {
                float maxHp = caster.MaxHealth;
                float triggerLine = maxHp * MetalBatTalents.UnbrokenHealTriggerFraction;
                float ceiling = maxHp * MetalBatTalents.UnbrokenHealMaxFraction;
                if (caster.Health < triggerLine && caster.Health < ceiling)
                {
                    float roundCap = UnbrokenRoundHealCap(caster);
                    float capRoom = Math.Max(0f, roundCap - RoundSpiritHealed);
                    if (capRoom > 1e-4f)
                    {
                        float t = SpiritFraction(caster);
                        float healPerSec = maxHp * (MetalBatTalents.UnbrokenHealBasePctPerSec
                            + MetalBatTalents.UnbrokenHealSpiritPctPerSec * t);
                        float want = Math.Min(healPerSec * dt, Math.Min(capRoom, ceiling - caster.Health));
                        if (want > 1e-5f)
                        {
                            float healed = sim.Heal(caster, want);
                            if (caster.Health > ceiling) caster.Health = ceiling;
                            RoundSpiritHealed += healed;
                        }
                    }
                }
            }

            SyncSpiritAura(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            Spirit = 0f;
            OutOfCombatElapsed = 0f;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            Spirit = 0f;
            OutOfCombatElapsed = 0f;
            UndyingUsedThisRound = false;
            RoundSpiritGained = 0f;
            RoundSpiritHealed = 0f;
            nextCastKnockbackGroup = 0;
            projCastGroups.Clear();
            unitCastKnockbacks.Clear();
            SyncSpiritAura(sim, caster);
        }

        internal override bool HasSnapshotState =>
            Spirit > 0f || OutOfCombatElapsed > 0f || UndyingUsedThisRound
            || RoundSpiritGained > 0f || RoundSpiritHealed > 0f
            || nextCastKnockbackGroup != 0 || projCastGroups.Count > 0 || unitCastKnockbacks.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Spirit);
            w.Write(OutOfCombatElapsed);
            w.Write(UndyingUsedThisRound);
            w.Write(RoundSpiritGained);
            w.Write(RoundSpiritHealed);
            w.Write(nextCastKnockbackGroup);
            int pCount = Math.Min(projCastGroups.Count, MaxTrackedProjCastGroups);
            w.Write((byte)pCount);
            for (int i = 0; i < pCount; i++)
            {
                w.Write(projCastGroups[i].ProjId);
                w.Write(projCastGroups[i].GroupId);
            }
            int uCount = Math.Min(unitCastKnockbacks.Count, MaxTrackedUnitCastKnockbacks);
            w.Write((byte)uCount);
            for (int i = 0; i < uCount; i++)
            {
                w.Write(unitCastKnockbacks[i].UnitId);
                w.Write(unitCastKnockbacks[i].GroupId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Spirit = r.ReadSingle();
            OutOfCombatElapsed = r.ReadSingle();
            UndyingUsedThisRound = r.ReadBoolean();
            RoundSpiritGained = r.ReadSingle();
            RoundSpiritHealed = r.ReadSingle();
            if (!(Spirit >= 0f && Spirit <= Math.Max(MaxBaseSpirit, MetalBatTalents.UnbrokenSpiritMaxSpirit) + 1f)
                || !(OutOfCombatElapsed >= 0f && OutOfCombatElapsed <= 600f)
                || !(RoundSpiritGained >= 0f && RoundSpiritGained <= 100000f)
                || !(RoundSpiritHealed >= 0f && RoundSpiritHealed <= 100000f))
                throw new InvalidDataException("Bad MetalBatD snapshot state.");
            nextCastKnockbackGroup = r.ReadUInt32();
            int pCount = r.ReadByte();
            if (pCount > MaxTrackedProjCastGroups)
                throw new InvalidDataException("Bad MetalBatD projCastGroups count.");
            projCastGroups.Clear();
            for (int i = 0; i < pCount; i++)
            {
                int pid = r.ReadInt32();
                uint gid = r.ReadUInt32();
                if (pid <= 0 || gid == 0) throw new InvalidDataException("Bad MetalBatD projCastGroup entry.");
                projCastGroups.Add(new ProjCastGroup { ProjId = pid, GroupId = gid });
            }
            int uCount = r.ReadByte();
            if (uCount > MaxTrackedUnitCastKnockbacks)
                throw new InvalidDataException("Bad MetalBatD unitCastKnockbacks count.");
            unitCastKnockbacks.Clear();
            for (int i = 0; i < uCount; i++)
            {
                int uid = r.ReadInt32();
                uint gid = r.ReadUInt32();
                if (uid < 0 || gid == 0) throw new InvalidDataException("Bad MetalBatD unitCastKnockback entry.");
                unitCastKnockbacks.Add(new UnitCastKnockback { UnitId = uid, GroupId = gid });
            }
        }

        internal override void ResetSnapshotState()
        {
            Spirit = 0f;
            OutOfCombatElapsed = 0f;
            UndyingUsedThisRound = false;
            RoundSpiritGained = 0f;
            RoundSpiritHealed = 0f;
            nextCastKnockbackGroup = 0;
            projCastGroups.Clear();
            unitCastKnockbacks.Clear();
        }
    }
}
