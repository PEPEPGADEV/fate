using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat D (metal_bat_d — Fighting Spirit &amp; Batter's Eye):
    /// - Passive Fighting Spirit (0..100): builds from taking damage, hitting enemies with skills or launched objects,
    ///   deflecting enemy projectiles, and bowling collisions (never from whiffed casts, empty prop launches, or own/allied bats).
    ///   Scales Move Speed (+95), cast &amp; animation speed (+30%), and slight outgoing damage (+15%).
    ///   Never grants bonus Combat Level.
    /// - Passive Bullet-Time Slow: strongly slows un-batted projectiles in a tight frontal arc (360 u, 160°;
    ///   360° all around with Red 2 Technicality) to 0.12× speed so they can be home-run batted.
    /// - With Yellow 2 (Heavy Ball), swaps into the active unit-targeted <see cref="MetalBatDHeavyBall"/> uppercut via <see cref="ActiveForm"/>.
    /// - Hosts shared batting, map-prop launching/landing/shattering, Pro Athlete click-point aiming, and bowling collisions.
    /// </summary>
    public sealed class MetalBatD : Ability, IPassiveStatsAbility, IRewindableResourceAbility
    {
        public const string Name = "metal_bat_d";

        public const int CueUndyingProc = 3;
        public const int CueWallSlam = 10;
        public const int CueUnitCollision = 11;
        public const int CuePropImpact = 12;
        public const int CuePropLaunch = 13;
        public const int CueBatHomeRun = 14;
        public const int CuePropShatter = 15;

        public const float MinCastSpeedScale = 1f / 1.35f;
        public const float AirborneBattedMinMultiplier = 2.0f;

        readonly List<Projectile> scratchBatted = new List<Projectile>(8);
        readonly List<int> scratchEnemyProjIds = new List<int>(8);
        readonly List<(int propId, float distSq, bool airborne)> scratchPropCandidates = new List<(int, float, bool)>(16);
        bool inOwnPropHit;
        bool inSpiritGripBonus;

        public float SlowRadius { get; private set; } = 360f;
        public float SlowAngle { get; private set; } = 160f;
        public float SlowSpeedScale { get; private set; } = 0.12f;
        public float MaxBaseSpirit { get; private set; } = 100f;
        public float SpiritDecayDelay { get; private set; } = 5.0f;
        public float SpiritDecayPerSec { get; private set; } = 8.0f;
        public float SpiritPerDamageDivisor { get; private set; } = 20f;
        public float SpiritOnAbilityHit { get; private set; } = 4f;
        public float SpiritOnBat { get; private set; } = 8f;
        public float MaxSpiritDamagePct { get; private set; } = 15f;
        public float MaxSpiritMoveSpeed { get; private set; } = 95f;
        public float MaxSpiritCastSpeedPct { get; private set; } = 30f;
        public float WallSlamDamageMult { get; private set; } = 1.15f;
        public float WallSlamStun { get; private set; } = 0.90f;
        public float UnitCollisionDamageMult { get; private set; } = 1.3f;
        public float UnitCollisionStun { get; private set; } = 0.85f;
        public float UnitCollisionBumpDist { get; private set; } = 280f;
        public float UnitCollisionBumpDur { get; private set; } = 0.26f;
        public float PropCollisionDamageMult { get; private set; } = 1.05f;
        public float PropCollisionStun { get; private set; } = 0.70f;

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
                MaxSpiritDamagePct = Math.Max(0f, Kv1.Float(v, "max_spirit_damage_pct", 15f)),
                MaxSpiritMoveSpeed = Math.Max(0f, Kv1.Float(v, "max_spirit_move_speed", 95f)),
                MaxSpiritCastSpeedPct = Math.Clamp(Kv1.Float(v, "max_spirit_cast_speed_pct", 30f), 0f, 35f),
                WallSlamDamageMult = Math.Max(0f, Kv1.Float(v, "wall_slam_damage_mult", 1.15f)),
                WallSlamStun = Math.Max(0f, Kv1.Float(v, "wall_slam_stun", 0.90f)),
                UnitCollisionDamageMult = Math.Max(0f, Kv1.Float(v, "unit_collision_damage_mult", 1.3f)),
                UnitCollisionStun = Math.Max(0f, Kv1.Float(v, "unit_collision_stun", 0.85f)),
                UnitCollisionBumpDist = Math.Max(0f, Kv1.Float(v, "unit_collision_bump_dist", 280f)),
                UnitCollisionBumpDur = Math.Max(0.05f, Kv1.Float(v, "unit_collision_bump_dur", 0.26f)),
                PropCollisionDamageMult = Math.Max(0f, Kv1.Float(v, "prop_collision_damage_mult", 1.05f)),
                PropCollisionStun = Math.Max(0f, Kv1.Float(v, "prop_collision_stun", 0.70f)),
            };
        }

        public float MaxSpirit(Unit caster) =>
            MetalBatTalents.HasUnbrokenSpirit(caster) ? MetalBatTalents.UnbrokenSpiritMaxSpirit : MaxBaseSpirit;
        public float SpiritFraction(Unit caster) =>
            caster != null && caster.ArePassivesDisabled ? 0f : Math.Clamp(Spirit / Math.Max(1f, MaxSpirit(caster)), 0f, 1f);
        float BaseSpiritRatio(Unit caster) =>
            caster != null && caster.ArePassivesDisabled ? 0f : Math.Clamp(Spirit / Math.Max(1f, MaxBaseSpirit), 0f, 1.5f);
        public bool IsPumpedUp(Unit caster) => Spirit >= 70f;
        public static float AttackPower(Unit caster) => caster == null ? 60f : Math.Max(1f, caster.Strength);

        /// <summary>Animation/cast speed multiplier from Fighting Spirit (1.0× at 0 Spirit, 1.30× at 100, up to 1.35× at 150).</summary>
        public static float CastSpeedMultiplierFor(Unit caster)
        {
            var d = Of(caster);
            if (d == null) return 1f;
            float bonus = Math.Min(0.35f, (d.MaxSpiritCastSpeedPct * 0.01f) * d.BaseSpiritRatio(caster));
            return 1f + bonus;
        }

        /// <summary>Cast time divisor from Fighting Spirit (1.0× down to ~0.741× at 150 Spirit).</summary>
        public static float CastTimeScaleFor(Unit caster) => 1f / CastSpeedMultiplierFor(caster);

        public float EffectiveSlowAngle(Unit caster) =>
            MetalBatTalents.HasTechnicality(caster) ? 360f : SlowAngle;

        /// <summary>Max total HP that Red 1 Unbroken Spirit may heal Metal Bat across the current round.</summary>
        public float UnbrokenRoundHealCap(Unit caster) =>
            caster == null ? 0f
                : caster.MaxHealth * (MetalBatTalents.UnbrokenHealBaseRoundCapFraction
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

        internal void FillMaxSpirit(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.ArePassivesDisabled) return;
            OutOfCombatElapsed = 0f;
            float max = MaxSpirit(caster);
            float added = Math.Max(0f, max - Spirit);
            if (added > 0f) RoundSpiritGained = Math.Min(50000f, RoundSpiritGained + added);
            Spirit = max;
            SyncSpiritAura(sim, caster);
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
            // Release batted projectiles and own freshly launched street props immediately at full velocity.
            if (projectile.BatBoostCount > 0) return 1f;
            if (projectile.MapPropId >= 0 && projectile.Team == owner.Team) return 1f;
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
            if (target == null || target.Team == owner.Team || target.Kind == UnitKind.Ward) return;
            OutOfCombatElapsed = 0f;
            if (sim.activeDamageSource == DamageSourceKind.Ability && !owner.ArePassivesDisabled)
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
            Vector2? clickPoint = null, bool skipUnitTargetedEnemy = false) =>
            BatInArcCore(sim, caster, aimDir, radius, angle, maxEnemyProjLevel,
                includeOwn: true, includeAlly: true, includeEnemy: true,
                includeMapProps: includeMapProps, maxProps: maxProps, speedMultiplier: 1.85f, clickPoint: clickPoint,
                skipUnitTargetedEnemy: skipUnitTargetedEnemy);

        internal int BatOwnAllyAndPropsInArc(Simulation sim, Unit caster, Ability source, Vector2 aimDir,
            float radius, float angle, int maxProps = 2, Vector2? clickPoint = null) =>
            BatInArcCore(sim, caster, aimDir, radius, angle, maxEnemyProjLevel: 0,
                includeOwn: true, includeAlly: true, includeEnemy: false,
                includeMapProps: true, maxProps: maxProps, speedMultiplier: 1.85f, clickPoint: clickPoint,
                skipUnitTargetedEnemy: false);

        internal int BatOwnAllyAndPropsInArcWithCounts(Simulation sim, Unit caster, Ability source, Vector2 aimDir,
            float radius, float angle, int maxProps, Vector2? clickPoint, out int propsLaunched)
        {
            propsLaunched = 0;
            if (sim == null || caster == null || !caster.IsAlive) return 0;
            var dir = Simulation.SafeForwardOr(aimDir, caster.Facing);

            scratchBatted.Clear();
            int projCount = sim.BatProjectilesInArc(caster, dir, radius, angle, maxEnemyLevel: 0,
                minSpeed: 2900f, speedMultiplier: 1.85f, minRemainingDistance: 1700f,
                bonusDuration: 1.4f, levelBonus: BattingLevelBonus(caster), maxLevelCap: 5,
                includeOwn: true, includeAlly: true, includeEnemy: false, outBatted: scratchBatted);

            for (int i = 0; i < scratchBatted.Count; i++)
            {
                var p = scratchBatted[i];
                if (clickPoint.HasValue && MetalBatTalents.HasProAthlete(caster))
                    p.Direction = ResolveAimedLaunchDir(caster, p.Position, clickPoint, dir);
                OnBattedProjectileEffects(sim, caster, p, emitHomeRunCue: true, grantSpirit: false);
            }
            scratchBatted.Clear();

            if (maxProps > 0)
                propsLaunched = LaunchPropsInArc(sim, caster, caster.Position, dir, radius, angle, maxProps, clickPoint);
            return projCount + propsLaunched;
        }

        int BatInArcCore(Simulation sim, Unit caster, Vector2 aimDir, float radius, float angle,
            int maxEnemyProjLevel, bool includeOwn, bool includeAlly, bool includeEnemy,
            bool includeMapProps, int maxProps, float speedMultiplier, Vector2? clickPoint,
            bool skipUnitTargetedEnemy = false)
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
                    if (p.PendingEnd == null && p.Params.HitUnits && p.Team != caster.Team)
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
                bool wasEnemy = includeEnemy && scratchEnemyProjIds.Contains(p.Id);
                OnBattedProjectileEffects(sim, caster, p, emitHomeRunCue: true, grantSpirit: wasEnemy);
            }
            scratchBatted.Clear();
            scratchEnemyProjIds.Clear();

            if (includeMapProps && maxProps > 0)
                count += LaunchPropsInArc(sim, caster, caster.Position, dir, radius, angle, maxProps, clickPoint);
            return count;
        }

        internal int BatProjectilesInLine(Simulation sim, Unit caster, Vector2 start, Vector2 end, float halfWidth,
            int maxEnemyProjLevel, float speedMultiplier = 2.0f, Vector2? clickPoint = null)
        {
            if (sim == null || caster == null || !caster.IsAlive) return 0;
            var dir = Simulation.SafeDirection(start, end, caster.Facing, out _);
            int levelBonus = BattingLevelBonus(caster), count = 0;
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.PendingEnd != null || !p.Params.HitUnits || p.LastBattedTick == sim.Tick) continue;
                bool isEnemy = p.Team != caster.Team;
                if (isEnemy && (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxEnemyProjLevel))
                    continue;
                if (Simulation.DistanceToSegment(p.Position, start, end) > halfWidth + p.Params.Radius) continue;
                var launchDir = ResolveAimedLaunchDir(caster, p.Position, clickPoint, dir);
                if (BatSingleProjectile(sim, caster, p, p.Position, launchDir, minSpeed: 2900f, speedMultiplier: speedMultiplier, levelBonus: levelBonus, emitHomeRunCue: true))
                    count++;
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
            bool wasEnemy = p.Team != batter.Team;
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
            if (levelBonus > 0 && pr.Level < 5) pr.Level = Math.Min(5, pr.Level + levelBonus);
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

            var source = sim.GetUnit(p.SourceId);
            if (p.SourceItem == ItemId.None && source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count)
                source.abilities[p.AbilityIndex].OnProjectileBatted(sim, source, p, batter);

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

        static int BattingLevelBonus(Unit caster) =>
            1 + (MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityExtraBatLevel : 0);

        public const float PointBlankPropGraceExtra = 52f;

        /// <summary>
        /// Read-only query matching <see cref="BatEverythingInArc"/> &amp; Heavy Ball Q logic:
        /// true when at least one battable street/airborne prop, projectile, or Heavy-Ball-launched enemy lies inside the swing arc.
        /// </summary>
        public bool HasObjectOrBallInArc(Simulation sim, Unit caster, Vector2 aimDir, float radius, float angle, int maxEnemyProjLevel)
        {
            if (sim == null || caster == null || !caster.IsAlive || !(radius > 0f)) return false;
            var dir = Simulation.SafeForwardOr(aimDir, caster.Facing);
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;

            // 1. Dynamic props (airborne W/R or resting street objects).
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                var offset = dp.Position - caster.Position;
                float dist = offset.Length();
                if (dist > radius + dp.Radius) continue;
                if (angle < 360f && dist > dp.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            // 2. Untouched static map props.
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                for (int i = 0; i < props.Length; i++)
                {
                    var prop = props[i];
                    if (sim.FindDynamicProp(prop.Id) != null) continue;
                    var offset = prop.Position - caster.Position;
                    float dist = offset.Length();
                    if (dist > radius + prop.Radius) continue;
                    if (angle < 360f && dist > prop.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                    return true;
                }
            }

            // 3. Battable projectiles in arc.
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.PendingEnd != null || !p.Params.HitUnits) continue;
                bool isEnemy = p.Team != caster.Team;
                if (isEnemy && (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxEnemyProjLevel))
                    continue;
                var offset = p.Position - caster.Position;
                float dist = offset.Length();
                if (dist > radius + p.Params.Radius) continue;
                if (angle < 360f && dist > p.Params.Radius + Simulation.HullRadius + 8f && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            // 4. Enemy hero launched airborne by Yellow 2 Heavy Ball (Q bats them like a heavy baseball!).
            float maxHeroReach = radius + Simulation.HullRadius;
            const float pointBlankGrace = Simulation.HullRadius * 2.2f;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy) || MetalBatLaunchedModifier.Of(enemy) == null) continue;
                var offset = enemy.Position - caster.Position;
                float dist = offset.Length();
                if (dist > maxHeroReach) continue;
                if (angle < 360f && dist > pointBlankGrace && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            return false;
        }

        int LaunchPropsInArc(Simulation sim, Unit caster, Vector2 center, Vector2 dir, float radius, float angle, int maxProps, Vector2? clickPoint = null)
        {
            if (maxProps <= 0) return 0;
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;
            scratchPropCandidates.Clear();

            // 1. Dynamic props (Resting & Airborne W/R objects).
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                var offset = dp.Position - center;
                float dist = offset.Length();
                if (dist > radius + dp.Radius) continue;
                if (angle < 360f && dist > dp.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                scratchPropCandidates.Add((dp.Id, offset.LengthSquared(), dp.State == DynamicPropState.Airborne));
            }

            // 2. Untouched static map props.
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                for (int i = 0; i < props.Length; i++)
                {
                    var prop = props[i];
                    if (sim.FindDynamicProp(prop.Id) != null) continue;
                    var offset = prop.Position - center;
                    float dist = offset.Length();
                    if (dist > radius + prop.Radius) continue;
                    if (angle < 360f && dist > prop.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                    scratchPropCandidates.Add((prop.Id, offset.LengthSquared(), false));
                }
            }

            return SortAndLaunchCandidates(sim, caster, dir, maxProps, clickPoint);
        }

        internal int LaunchPropsInRadius(Simulation sim, Unit caster, Vector2 center, float radius, Vector2 launchDir, int maxProps, Vector2? clickPoint = null)
        {
            if (maxProps <= 0) return 0;
            var dir = Simulation.SafeForwardOr(launchDir, caster.Facing);
            scratchPropCandidates.Clear();

            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                float d = Vector2.Distance(center, dp.Position);
                if (d <= radius + dp.Radius)
                    scratchPropCandidates.Add((dp.Id, d * d, dp.State == DynamicPropState.Airborne));
            }
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                for (int i = 0; i < props.Length; i++)
                {
                    var pr = props[i];
                    if (sim.FindDynamicProp(pr.Id) != null) continue;
                    float d = Vector2.Distance(center, pr.Position);
                    if (d <= radius + pr.Radius)
                        scratchPropCandidates.Add((pr.Id, d * d, false));
                }
            }

            return SortAndLaunchCandidates(sim, caster, dir, maxProps, clickPoint);
        }

        int SortAndLaunchCandidates(Simulation sim, Unit caster, Vector2 dir, int maxProps, Vector2? clickPoint)
        {
            if (scratchPropCandidates.Count == 0) return 0;

            // Insertion sort: Airborne W/R props first, then nearest distance, then deterministic Id tie-break.
            for (int i = 1; i < scratchPropCandidates.Count; i++)
            {
                var key = scratchPropCandidates[i];
                int j = i - 1;
                while (j >= 0)
                {
                    var cur = scratchPropCandidates[j];
                    bool curBeforeKey = (cur.airborne && !key.airborne)
                        || (cur.airborne == key.airborne && (cur.distSq < key.distSq || (cur.distSq == key.distSq && cur.propId <= key.propId)));
                    if (curBeforeKey) break;
                    scratchPropCandidates[j + 1] = cur;
                    j--;
                }
                scratchPropCandidates[j + 1] = key;
            }

            int launched = 0, limit = Math.Min(maxProps, scratchPropCandidates.Count);
            for (int i = 0; i < limit; i++)
                if (LaunchPropById(sim, caster, scratchPropCandidates[i].propId, dir, clickPoint: clickPoint) != null) launched++;
            scratchPropCandidates.Clear();
            return launched;
        }

        static Vector2 ResolvePropLaunchOrigin(Simulation sim, Unit caster, Vector2 propPos, Vector2 launchDir)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return propPos;
            var nav = sim.Nav;
            if (nav.IsDashTraversablePoint(propPos.X, propPos.Y)
                && nav.TraceDashSegment(propPos, propPos + launchDir * 72f, out _))
                return propPos;

            // Step clear along launchDir for props anchored on fence plinths, curbs, or wall edges.
            for (float d = 32f; d <= 128f; d += 32f)
            {
                var cand = propPos + launchDir * d;
                if (nav.IsDashTraversablePoint(cand.X, cand.Y)
                    && nav.TraceDashSegment(cand, cand + launchDir * 64f, out _))
                    return cand;
            }
            // Pull back toward caster's walkable arena position so corner-flush props exit cleanly.
            for (float t = 0.35f; t <= 1.0f; t += 0.325f)
            {
                var cand = Vector2.Lerp(propPos, caster.Position, Math.Min(1f, t));
                if (nav.IsDashTraversablePoint(cand.X, cand.Y)
                    && nav.TraceDashSegment(cand, cand + launchDir * 64f, out _))
                    return cand;
            }
            var ahead = caster.Position + launchDir * 48f;
            if (nav.IsDashTraversablePoint(ahead.X, ahead.Y)) return ahead;
            return nav.IsDashTraversablePoint(caster.Position.X, caster.Position.Y) ? caster.Position : propPos;
        }

        public Projectile LaunchPropById(Simulation sim, Unit caster, int propId, Vector2 dir, float speedScale = 1f, Vector2? clickPoint = null)
        {
            if (sim == null || caster == null || !caster.IsAlive) return null;
            var dp = sim.TakeMapPropForLaunch(propId, out bool wasAirborne);
            if (dp == null) return null;

            (float radius, int baseLvl, float baseSpeed, float range, float dur) = dp.Kind switch
            {
                MapPropKind.Car => (145f, 2, 1750f, 1450f, 1.3f),
                MapPropKind.Tree => (125f, 2, 1850f, 1500f, 1.3f),
                MapPropKind.Bench => (108f, 1, 2200f, 1500f, 1.15f),
                MapPropKind.VendingMachine => (104f, 1, 2150f, 1550f, 1.2f),
                MapPropKind.StreetLamp => (94f, 1, 2650f, 1750f, 1.1f),
                MapPropKind.Manhole => (92f, 1, 2600f, 1750f, 1.15f),
                MapPropKind.Crate => (90f, 1, 2300f, 1600f, 1.15f),
                MapPropKind.TrashBin => (88f, 1, 2400f, 1650f, 1.15f),
                MapPropKind.Tire => (88f, 1, 2500f, 1700f, 1.15f),
                MapPropKind.Hydrant => (86f, 1, 2350f, 1600f, 1.15f),
                MapPropKind.Cone => (82f, 1, 2600f, 1700f, 1.1f),
                _ => (88f, 1, 2400f, 1650f, 1.15f), // TrashBin
            };

            // Batting an airborne W/R object turns it into a heavy home-run projectile (+1 LVL, faster, consistent 92 u width).
            if (wasAirborne)
            {
                radius = Math.Max(radius, 92f);
                baseLvl = Math.Max(baseLvl + 1, 2);
                baseSpeed = Math.Max(baseSpeed, 2550f);
                range = Math.Max(range, 1700f);
            }

            int level = Simulation.BoostCombatLevel(caster, baseLvl);
            float speed = baseSpeed * (MetalBatTalents.HasUrbanArsenal(caster) ? MetalBatTalents.UrbanArsenalSpeedScale : 1f) * Math.Max(0.05f, speedScale);

            var pp = ProjectileParams.Linear(radius: radius, level: level, destroyOnHit: true, dieWithSource: false);
            pp.StopOnTerrain = true;
            pp.CollideWithAttacks = true;

            var launchDir = ResolveAimedLaunchDir(caster, dp.Position, clickPoint, dir);
            var launchOrigin = ResolvePropLaunchOrigin(sim, caster, dp.Position, launchDir);
            var proj = sim.LaunchProjectile(caster, this, launchDir, speed, range, dur, pp, origin: launchOrigin);
            proj.MapPropId = dp.Id;
            if (wasAirborne) proj.BatBoostCount = 1;

            ApplyBatReward(sim, caster, launchOrigin, emitHomeRunCue: false, grantSpirit: false);

            // Yellow 1 (Baseball): batting an airborne object popped by W or R immediately resets Q's cooldown (or refunds 1 charge with Pro Athlete)!
            if (wasAirborne && MetalBatTalents.HasBaseball(caster))
            {
                if (MetalBatQ.Of(caster) is MetalBatQ q)
                    q.RefundFromBaseball(caster);
            }

            // Red 2 (Technicality): arm T Catch on this launched object!
            MetalBatTCatch.Of(caster)?.TrackProjectile(proj.Id, proj.Position);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: launchOrigin, secondaryId: wasAirborne ? CueBatHomeRun : CuePropLaunch);
            return proj;
        }

        static void ComputePropHitStats(Unit attacker, Projectile p, MapPropKind kind,
            out float rawDmg, out float stunDur, out float kbDist, out float kbDur)
        {
            float mult;
            (mult, stunDur, kbDist, kbDur) = kind switch
            {
                MapPropKind.Car => (2.4f, 0.95f, 560f, 0.40f),
                MapPropKind.Tree => (2.1f, 0.80f, 500f, 0.38f),
                MapPropKind.VendingMachine => (1.8f, 0.70f, 440f, 0.34f),
                MapPropKind.Bench => (1.75f, 0.65f, 420f, 0.34f),
                MapPropKind.StreetLamp => (1.55f, 0.50f, 340f, 0.28f),
                MapPropKind.Hydrant => (1.8f, 0.65f, 440f, 0.34f),
                MapPropKind.Crate => (1.75f, 0.60f, 420f, 0.32f),
                MapPropKind.Tire => (1.8f, 0.60f, 440f, 0.32f),
                MapPropKind.Cone => (1.55f, 0.50f, 360f, 0.28f),
                MapPropKind.Manhole => (1.95f, 0.65f, 460f, 0.34f),
                _ => (1.8f, 0.65f, 440f, 0.34f), // TrashBin
            };
            if (p != null && p.BatBoostCount > 0)
            {
                mult = Math.Max(mult, AirborneBattedMinMultiplier);
                stunDur = Math.Max(stunDur, 0.65f);
                kbDist = Math.Max(kbDist, 520f);
            }
            rawDmg = AttackPower(attacker) * mult;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            ComputePropHitStats(attacker, projectile, sim.GetMapPropKind(projectile.MapPropId), out float rawDmg, out _, out _, out _);
            return sim.EstimateHitDamage(attacker, target, rawDmg, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var kind = sim.GetMapPropKind(projectile.MapPropId);
            ComputePropHitStats(attacker, projectile, kind, out float rawDmg, out float stunDur, out float kbDist, out float kbDur);

            float preHp = target.Health;
            inOwnPropHit = true;
            float dealt;
            try { dealt = sim.ApplyMagicalDamage(attacker, target, rawDmg); }
            finally { inOwnPropHit = false; }

            bool lethalSavedAtOneHp = dealt <= 0f && target.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(attacker, target);
            if (lethalSavedAtOneHp || !sim.WasHitCountered(attacker, target, dealt))
            {
                if (!projectile.Parried && target.Team != attacker.Team && target.Kind != UnitKind.Ward)
                    Of(attacker)?.AddBatSpirit(attacker);
                if (target.IsAlive && stunDur > 0f) sim.ApplyModifier<StunModifier>(target, attacker, stunDur);
                if (kbDist > 0f && sim.CanDisplaceAfterHit(attacker, target, preHp, dealt))
                {
                    sim.ApplyKnockback(target, attacker, projectile.Direction, kbDist, kbDur, source: this);
                    MetalBatTCatch.Of(attacker)?.TrackHero(target.Id, target.Position, projectile.Direction);
                }
            }

            if (kind == MapPropKind.Car)
            {
                DealPropShrapnelSplash(sim, attacker, projectile.Position, rawDmg * 0.65f, 0.40f, 260f, excludeUnitId: target.Id);
            }
            else if (MetalBatTalents.HasUrbanArsenal(attacker))
            {
                DealPropShrapnelSplash(sim, attacker, projectile.Position,
                    rawDmg * MetalBatTalents.UrbanArsenalShrapnelDamageRatio,
                    MetalBatTalents.UrbanArsenalShrapnelStun,
                    MetalBatTalents.UrbanArsenalShrapnelRadius,
                    excludeUnitId: target.Id);
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile.MapPropId < 0) return;

            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var kind = sim.GetMapPropKind(projectile.MapPropId);
            bool isCar = kind == MapPropKind.Car;
            bool hitEnemy = projectile.HitEnemy || reason == ProjectileEnd.Hit;

            if (reason == ProjectileEnd.Blocked && isCar)
            {
                ComputePropHitStats(attacker, projectile, kind, out float rawDmg, out _, out _, out _);
                DealPropShrapnelSplash(sim, attacker, projectile.Position, rawDmg * 0.65f, 0.40f, 260f, excludeUnitId: -1);
            }

            MetalBatTCatch.Of(attacker)?.OnProjectileEnded(projectile.Id, projectile.Position);

            // Cars ALWAYS remain permanently where they stop; all smaller props shatter on enemy collision and stay on miss/wall!
            if (!isCar && hitEnemy)
            {
                sim.BreakMapProp(projectile.MapPropId);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this),
                    position: projectile.Position, secondaryId: CuePropShatter);
            }
            else
            {
                float landYaw = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
                sim.LandMapProp(projectile.MapPropId, projectile.Position, landYaw);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this),
                    position: projectile.Position, secondaryId: CuePropImpact);
            }
        }

        void DealPropShrapnelSplash(Simulation sim, Unit attacker, Vector2 center, float rawSplashDmg, float stunDur, float radius, int excludeUnitId)
        {
            if (sim == null || attacker == null || !(rawSplashDmg > 0f)) return;
            float reachSq = (radius + Simulation.HullRadius) * (radius + Simulation.HullRadius);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == excludeUnitId || !sim.CanHitEnemy(attacker, u, isDirect: false)) continue;
                if (Vector2.DistanceSquared(center, sim.SeenPosition(attacker, u)) > reachSq) continue;
                inOwnPropHit = true;
                float dealt;
                try { dealt = sim.ApplyMagicalDamage(attacker, u, rawSplashDmg, isDirect: false); }
                finally { inOwnPropHit = false; }
                if (!sim.WasHitCountered(attacker, u, dealt) && u.IsAlive && stunDur > 0f)
                    sim.ApplyModifier<StunModifier>(u, attacker, stunDur, isDirect: false);
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            HandlePropCollision(sim, caster, this, knocked, propId);

        public void HandleWallSlam(Simulation sim, Unit caster, Ability source, Unit victim)
        {
            if (sim == null || caster == null || victim == null || !victim.IsAlive) return;
            float dmg = AttackPower(caster) * WallSlamDamageMult;
            float stun = WallSlamStun;

            float preHp = victim.Health;
            float dealt = sim.ApplyMagicalDamage(caster, victim, dmg);
            if (sim.WasHitCountered(caster, victim, dealt)) return;

            if (victim.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(victim, caster, stun);
            if (victim.IsAlive && MetalBatTalents.HasTemperedBat(caster))
            {
                var crip = sim.ApplyModifier<MetalBatCrippledModifier>(victim, caster, MetalBatTalents.TemperedBatCrippleDuration);
                if (crip != null)
                {
                    crip.TotalDuration = MetalBatTalents.TemperedBatCrippleDuration;
                    crip.SlowPct = MetalBatTalents.TemperedBatSlowPct;
                    crip.HealReductionPct = MetalBatTalents.TemperedBatHealReductionPct;
                }
            }

            if (victim.Kind != UnitKind.Ward) AddSpirit(caster, 8f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: victim.Position, secondaryId: CueWallSlam);

            if (MetalBatTalents.HasCurbRicochet(caster) && sim.CanDisplaceAfterHit(caster, victim, preHp, dealt))
            {
                var backDir = Simulation.SafeDirection(victim.Position, caster.Position, -caster.Facing, out _);
                sim.ApplyKnockback(victim, caster, backDir,
                    MetalBatTalents.CurbRicochetBounceDistance, MetalBatTalents.CurbRicochetBounceDuration,
                    height: 60f, source: null);
            }
        }

        public void HandleUnitCollision(Simulation sim, Unit caster, Ability source, Unit knocked, Unit hitUnit)
        {
            if (sim == null || caster == null || knocked == null || hitUnit == null) return;
            float dmg = AttackPower(caster) * UnitCollisionDamageMult;
            float stun = UnitCollisionStun;
            bool isSweep = knocked.Knockback?.SweepEnemies == true;

            var mid = (knocked.Position + hitUnit.Position) * 0.5f;
            var impactDir = Simulation.SafeDirection(knocked.Position, hitUnit.Position,
                Simulation.SafeDirection(caster.Position, hitUnit.Position, caster.Facing, out _), out _);

            bool anyHit = false;
            if (!isSweep && knocked.IsAlive)
            {
                float d1 = sim.ApplyMagicalDamage(caster, knocked, dmg);
                if (!sim.WasHitCountered(caster, knocked, d1))
                {
                    if (knocked.Kind != UnitKind.Ward) anyHit = true;
                    if (knocked.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(knocked, caster, stun);
                }
            }
            if (hitUnit.IsAlive)
            {
                float preHp2 = hitUnit.Health;
                float d2 = sim.ApplyMagicalDamage(caster, hitUnit, dmg);
                if (!sim.WasHitCountered(caster, hitUnit, d2))
                {
                    if (hitUnit.Kind != UnitKind.Ward) anyHit = true;
                    if (hitUnit.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(hitUnit, caster, stun);
                    if (!isSweep && UnitCollisionBumpDist > 0f && sim.CanDisplaceAfterHit(caster, hitUnit, preHp2, d2))
                        sim.ApplyKnockback(hitUnit, caster, impactDir, UnitCollisionBumpDist, UnitCollisionBumpDur, source: null);
                }
            }

            if (anyHit) AddSpirit(caster, 10f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: mid, secondaryId: CueUnitCollision);
        }

        public void HandlePropCollision(Simulation sim, Unit caster, Ability source, Unit knocked, int propId)
        {
            if (sim == null || caster == null || knocked == null) return;
            bool validProp = sim.TryGetMapPropInfo(propId, out _, out var propPos, out _, out _);
            if (!validProp) propPos = knocked.Position;

            bool hit = false;
            if (knocked.IsAlive)
            {
                float dealt = sim.ApplyMagicalDamage(caster, knocked, AttackPower(caster) * PropCollisionDamageMult);
                if (!sim.WasHitCountered(caster, knocked, dealt))
                {
                    hit = knocked.Kind != UnitKind.Ward;
                    if (knocked.IsAlive && PropCollisionStun > 0f)
                        sim.ApplyModifier<StunModifier>(knocked, caster, PropCollisionStun);
                }
            }

            if (hit) AddSpirit(caster, 8f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: propPos, secondaryId: CuePropImpact);
        }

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
            float dmgPct = MaxSpiritDamagePct * Math.Min(1.333f, baseRatio);
            float msAdd = MaxSpiritMoveSpeed * Math.Min(1.25f, baseRatio);
            float drPct = MetalBatTalents.HasUnbrokenSpirit(caster)
                ? MetalBatTalents.UnbrokenSpiritMaxDrPct * Math.Clamp(Spirit / MetalBatTalents.UnbrokenSpiritMaxSpirit, 0f, 1f)
                : 0f;
            float msPct = MetalBatCombo.Of(caster) is MetalBatCombo gCombo && gCombo.IsSlamming
                ? gCombo.SlamMoveSpeedPct
                : (MetalBatF.Of(caster) is MetalBatF f && f.IsSpinning ? f.SpinMoveSpeedPct : 0f);

            var aura = MetalBatSpiritAuraModifier.Of(caster);
            if (dmgPct > 1e-4f || msAdd > 1e-4f || Math.Abs(msPct) > 1e-4f || drPct > 1e-4f)
            {
                if (aura == null)
                {
                    aura = new MetalBatSpiritAuraModifier { Parent = caster, Caster = caster, Remaining = 1f };
                    caster.modifiers.Add(aura);
                }
                aura.OutgoingDamagePct = dmgPct;
                aura.MoveSpeedAdd = msAdd;
                aura.MoveSpeedPctAdd = msPct;
                aura.IncomingDrPct = drPct;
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
            SyncSpiritAura(sim, caster);
        }

        internal override bool HasSnapshotState =>
            Spirit > 0f || OutOfCombatElapsed > 0f || UndyingUsedThisRound
            || RoundSpiritGained > 0f || RoundSpiritHealed > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Spirit);
            w.Write(OutOfCombatElapsed);
            w.Write(UndyingUsedThisRound);
            w.Write(RoundSpiritGained);
            w.Write(RoundSpiritHealed);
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
        }

        internal override void ResetSnapshotState()
        {
            Spirit = 0f;
            OutOfCombatElapsed = 0f;
            UndyingUsedThisRound = false;
            RoundSpiritGained = 0f;
            RoundSpiritHealed = 0f;
        }
    }
}
