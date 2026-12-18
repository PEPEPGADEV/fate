using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public enum ShiroCastMode : byte { Point = 0, SelfOrbit = 1, EnemyHoming = 2 }

    public struct ShiroLatchedSword
    {
        public int AttackId, TargetUnitId, ProjectileId;
        public float OffsetX, OffsetY, PushAngle, Elapsed;
        public bool FromHoming;
        public float OffsetAngle => MathF.Atan2(OffsetY, OffsetX);
    }

    public struct ShiroOrbitInterceptor { public int ProjectileId, TargetAttackId; public sbyte AimLane; }

    public struct ShiroMaterializingSword
    {
        public Vector2 Position, Direction, HeroOffset;
        public float Elapsed, Duration;
        public int TargetAttackId, AnchorUnitId;
        public byte Level, SeqId;
        public bool IsPipe;
        public sbyte AimLane;
    }

    /// <summary>
    /// Shirou F: Projected Weaponry (player_support_shiro_master_ability) — 0.75 s cast + 0.6 s linger (25 s CD):
    /// - Base: LVL 1 metal pipe projectile toward point.
    /// - Stage 4 (20 spent seals, sequential): LVL 1 projected sword.
    /// - Stage 5 (4 max seals): 2 swords; with Master Upgrade, self/ally-hero cast grants 12 s orbiting sword shield (+1 sword / 5 s) that auto-clashes incoming dashes/projectiles.
    /// - Stage 6 (5 max seals): 3 swords.
    /// - Stage 7 (Master Upgrade after Stage 6): 4 swords; losing a LVL clash latches onto the enemy dash/projectile slowing it -30%/sword;
    ///   enemy-target cast summons 4 homing swords around the enemy that strike after 0.5 s with micro-stuns.
    /// </summary>
    public sealed partial class ShiroSwordBarrage : MasterCastAbility, IMasterRouteAbility, IRightClickToggleAbility
    {
        public const string Name = "player_support_shiro_master_ability";
        public const int MaxLatchedSwords = 8;
        public const int MaxMaterializingSwords = 12;
        public const float MaxClashLatchDuration = 0.85f;
        public const float MaterializeDelay = 0.05f;
        public const float OrbitInterceptSpeed = 2400f;
        public const float OrbitInterceptTurnRate = 8.0f;
        public const float OrbitMaterializeTurnRate = 9.0f;
        public const float OrbitSpawnDelay = 0.07f;
        public const float HomingStaggerInterval = 0.20f;
        public const float HomingOrbitAngularSpeed = 2.6f;
        public const float SwordVolleySpacing = 44f;

        public const int CueSelfOrbit = 1, CueEnemyHoming = 2, CuePipeHit = 3, CueSwordHit = 4, CueSwordClashLatch = 5, CueHomingSwordHit = 6, CueRouteSelected = 7;

        public ShiroCaliburn Caliburn { get; internal set; }
        public ShiroAvalon Avalon { get; internal set; }
        public ShiroNineLives NineLives { get; internal set; }
        public ShiroAzoth Azoth { get; internal set; }

        public ShiroRoute SelectedRoute { get; internal set; }
        public bool FateUseAvalon { get; internal set; }
        public bool HfUseAzoth { get; internal set; }

        internal override bool HasActiveForm => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (!ShiroEvolution.RoutesEnabled) return this;
            if (SelectedRoute == ShiroRoute.Fate)
            {
                if (FateUseAvalon && Avalon != null) return Avalon;
                if (Caliburn != null) return Caliburn;
            }
            if (SelectedRoute == ShiroRoute.HeavensFeel)
            {
                if (HfUseAzoth && Azoth != null) return Azoth;
                if (NineLives != null) return NineLives;
            }
            return this;
        }

        public bool IsRouteUnlocked(Unit caster) => ShiroEvolution.RoutesEnabled && ShiroEvolution.HasStage(caster, 4);
        public int SelectedRouteId => ShiroEvolution.RoutesEnabled ? (int)SelectedRoute : (int)ShiroRoute.None;
        public bool CanSelectRoute(Simulation sim, Unit caster) =>
            ShiroEvolution.RoutesEnabled && IsRouteUnlocked(caster) && (SelectedRoute == ShiroRoute.None || sim?.Rounds.UniversalShop == true);

        public bool TrySelectRoute(Simulation sim, Unit caster, int routeId)
        {
            if (!ShiroEvolution.RoutesEnabled) return false;
            if (sim == null || !sim.IsAuthority || caster == null || caster.Kind != UnitKind.Master) return false;
            if (routeId < (int)ShiroRoute.Fate || routeId > (int)ShiroRoute.HeavensFeel) return false;
            if (!CanSelectRoute(sim, caster)) return false;
            var next = (ShiroRoute)routeId;
            if (SelectedRoute == next) return false;
            if (caster.Casting != null && (caster.Casting == this || caster.Casting.CastFrom == this)) return false;

            Caliburn?.CancelActive(sim, caster);
            Avalon?.CancelActive(sim, caster);
            NineLives?.CancelActive(sim, caster);
            Azoth?.CancelActive(sim, caster);
            SelectedRoute = next;
            if (next != ShiroRoute.Fate) FateUseAvalon = false;
            if (next != ShiroRoute.HeavensFeel) HfUseAzoth = false;
            SyncSharedCooldown(CooldownRemaining);
            ShiroEvolution.Sync(sim, caster);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: caster.Position, secondaryId: CueRouteSelected);
            return true;
        }

        public bool CanRightClickToggle(Unit caster)
        {
            if (!ShiroEvolution.RoutesEnabled || caster == null) return false;
            if (SelectedRoute == ShiroRoute.Fate)
                return caster.Casting == null || (caster.Casting != Caliburn && caster.Casting != Avalon);
            if (SelectedRoute == ShiroRoute.HeavensFeel)
                return (caster.Casting == null || (caster.Casting != NineLives && caster.Casting != Azoth))
                    && (NineLives == null || !NineLives.IsActiveSequence);
            return false;
        }

        public bool ToggleRightClickMode(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || !CanRightClickToggle(caster)) return false;
            if (SelectedRoute == ShiroRoute.Fate) FateUseAvalon = !FateUseAvalon;
            else if (SelectedRoute == ShiroRoute.HeavensFeel) HfUseAzoth = !HfUseAzoth;
            else return false;
            SyncSharedCooldown(CooldownRemaining);
            return true;
        }

        internal void SyncSharedCooldown(float cd)
        {
            CooldownRemaining = cd;
            if (Caliburn != null) Caliburn.CooldownRemaining = cd;
            if (Avalon != null) Avalon.CooldownRemaining = cd;
            if (NineLives != null) NineLives.CooldownRemaining = cd;
            if (Azoth != null) Azoth.CooldownRemaining = cd;
        }

        readonly List<ShiroLatchedSword> latchedSwords = new List<ShiroLatchedSword>(MaxLatchedSwords);
        readonly List<ShiroOrbitInterceptor> orbitInterceptors = new List<ShiroOrbitInterceptor>(8);
        readonly List<ShiroMaterializingSword> materializingSwords = new List<ShiroMaterializingSword>(MaxMaterializingSwords);
        float orbitSpawnCooldown;
        byte materializingSeq;
        bool orbitMayBeActive;

        public float LingerDuration { get; set; } = 0.6f;
        public float Range { get; set; } = 1200f;
        public float Speed { get; set; } = 1500f;
        public float PipeRadius { get; set; } = 28f;
        public float PipeForwardRadius { get; set; } = 36f;
        public float PipeCollisionRadius { get; set; } = 38f;
        public float PipeIntMultiplier { get; set; } = 2.5f;
        public float PipeStunDuration { get; set; } = 0.4f;
        public float SwordRadius { get; set; } = 16f;
        public float SwordForwardRadius { get; set; } = 26f;
        public float SwordCollisionRadius { get; set; } = 28f;
        public float SwordIntMultiplier { get; set; } = 2.0f;
        public float SwordMicroStun { get; set; } = 0.27f;
        public float SwordCarryDistance { get; set; } = 360f;
        public float SwordCarryDuration { get; set; } = 0.27f;
        public float OrbitDuration { get; set; } = 12f;
        public float OrbitRegenInterval { get; set; } = 5f;
        public float OrbitDetectRadius { get; set; } = 880f;
        public float OrbitInterceptCollisionRadius { get; set; } = 32f;
        public float EnemyCastRange { get; set; } = 900f;
        public float EnemySwordDelay { get; set; } = 0.5f;
        public float EnemySwordRingRadius { get; set; } = 220f;
        public float EnemySwordSpeed { get; set; } = 1800f;
        public float ClashSlowPerSwordPct { get; set; } = 30f;
        public float ClashPushSpeedProjectile { get; set; } = 260f;
        public float ClashPushSpeedDash { get; set; } = 240f;

        public ShiroCastMode ActiveMode { get; private set; }
        public Vector2 AimPoint { get; private set; }
        public int AimTargetUnitId { get; private set; } = -1;

        public int PendingHomingTargetId { get; private set; } = -1;
        public float PendingHomingTimer { get; private set; }
        public byte PendingHomingTotal { get; private set; }
        public byte PendingHomingFired { get; private set; }
        public byte PendingHomingSeq { get; private set; }
        public float PendingHomingBaseAngle { get; private set; }

        public IReadOnlyList<ShiroLatchedSword> LatchedSwords => latchedSwords;
        public IReadOnlyList<ShiroMaterializingSword> MaterializingSwords => materializingSwords;

        public bool IsOrbitInterceptor(int projectileId)
        {
            for (int i = 0; i < orbitInterceptors.Count; i++)
                if (orbitInterceptors[i].ProjectileId == projectileId) return true;
            return false;
        }

        public bool IsSwordProjectile(in ProjectileParams p) =>
            p.Level >= 2 || p.TargetUnitId >= 0 || p.Radius < (SwordRadius + PipeRadius) * 0.5f;

        static bool HasSelfOrbit(Unit caster) =>
            caster != null && caster.MasterUpgraded && ShiroEvolution.HasStage(caster, 5);

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => HasSelfOrbit(caster) || ShiroEvolution.HasStage(caster, 7);
        public override bool AllowsPointTarget(Unit caster) => true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return true;
            var hero = sim?.GetMasterTargetHero(caster);
            return hero != null && hero.IsAlive && ResolveMode(sim, caster, hero, target, out _) != ShiroCastMode.Point;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (ActiveMode != ShiroCastMode.EnemyHoming) return true;
            var hero = sim?.GetMasterTargetHero(caster);
            var enemy = sim?.GetUnit(AimTargetUnitId) ?? target.Unit;
            return hero != null && hero.IsAlive
                && enemy != null && enemy.IsAlive && enemy.Team != hero.Team
                && sim.CanHitEnemy(hero, enemy, isDirect: true)
                && sim.IsVisibleTo(enemy, hero);
        }

        public override int BaseCombatLevel => 1;
        public override int EffectiveCombatLevel(Unit caster) => 1;
        protected internal override bool EngagesIgnoringHigherClash(Unit source) => ShiroEvolution.HasStage(source, 7);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;

        public static ShiroSwordBarrage FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new ShiroSwordBarrage
            {
                CastTime = Val("custom_cast_time", 0.75f), LingerDuration = Val("linger_duration", 0.6f), Cooldown = Val("custom_cooldown", 25f),
                Range = Val("range", 1200f), Speed = Val("speed", 1500f),
                PipeRadius = Val("pipe_radius", 28f), PipeForwardRadius = Val("pipe_forward_radius", 36f), PipeCollisionRadius = Val("pipe_collision_radius", 38f),
                PipeIntMultiplier = Val("pipe_int_multiplier", 2.5f), PipeStunDuration = Val("pipe_stun", 0.4f),
                SwordRadius = Val("sword_radius", 16f), SwordForwardRadius = Val("sword_forward_radius", 26f), SwordCollisionRadius = Val("sword_collision_radius", 28f),
                SwordIntMultiplier = Val("sword_int_multiplier", 2.0f), SwordMicroStun = Val("sword_microstun", 0.27f),
                SwordCarryDistance = Val("sword_carry_distance", 360f), SwordCarryDuration = Val("sword_carry_duration", 0.27f),
                OrbitDuration = Val("orbit_duration", 12f), OrbitRegenInterval = Val("orbit_regen_interval", 5f),
                OrbitDetectRadius = Val("orbit_detect_radius", 880f), OrbitInterceptCollisionRadius = Val("orbit_intercept_collision_radius", 32f),
                EnemyCastRange = Val("enemy_cast_range", 900f), EnemySwordDelay = Val("enemy_sword_delay", 0.5f),
                EnemySwordRingRadius = Val("enemy_sword_ring_radius", 220f), EnemySwordSpeed = Val("enemy_sword_speed", 1800f),
                ClashSlowPerSwordPct = Val("clash_slow_per_sword_pct", 30f),
            };
        }

        public static ShiroSwordBarrage Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroSwordBarrage b) return b;
            return null;
        }

        ShiroCastMode ResolveMode(Simulation sim, Unit caster, Unit hero, CastTarget target, out Unit resolvedTarget)
        {
            resolvedTarget = null;
            if (target.Unit == null) return ShiroCastMode.Point;
            if (ShiroEvolution.HasStage(caster, 7)
                && target.Unit.Team != hero.Team
                && sim.CanHitEnemy(hero, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, hero)
                && Vector2.Distance(hero.Position, sim.SeenPosition(caster, target.Unit)) <= EnemyCastRange)
            {
                resolvedTarget = target.Unit;
                return ShiroCastMode.EnemyHoming;
            }
            if (HasSelfOrbit(caster))
            {
                if (target.Unit == hero || target.Unit == caster)
                {
                    resolvedTarget = hero;
                    return ShiroCastMode.SelfOrbit;
                }
                if (target.Unit.Team == hero.Team
                    && target.Unit.Kind == UnitKind.Hero
                    && target.Unit.IsAlive
                    && target.Unit.IsTargetable
                    && Vector2.Distance(hero.Position, target.Unit.Position) <= Range)
                {
                    resolvedTarget = target.Unit;
                    return ShiroCastMode.SelfOrbit;
                }
            }
            return ShiroCastMode.Point;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            SyncSharedCooldown(CooldownRemaining);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            AimPoint = caster.CastTarget.Point;
            ActiveMode = ResolveMode(sim, caster, hero, caster.CastTarget, out var resolvedTarget);
            AimTargetUnitId = resolvedTarget?.Id ?? -1;

            Vector2 aimDir = ActiveMode == ShiroCastMode.SelfOrbit
                ? (resolvedTarget != null && resolvedTarget != hero
                    ? MasterCore.SafeDirection(hero.Position, resolvedTarget.Position, MasterCore.SafeForward(hero))
                    : MasterCore.SafeForward(hero))
                : ActiveMode == ShiroCastMode.EnemyHoming && resolvedTarget != null
                    ? MasterCore.SafeDirection(hero.Position, resolvedTarget.Position, MasterCore.SafeForward(hero))
                    : MasterCore.SafeDirection(hero.Position, AimPoint, MasterCore.SafeForward(hero));

            var spawnPos = hero.Position - aimDir * 200f;
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, aimDir, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ActiveMode = ShiroCastMode.Point;
            AimTargetUnitId = -1;
            caster.MasterCastFacingLocked = false;
            SyncSharedCooldown(CooldownRemaining);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ActiveMode = ShiroCastMode.Point;
            AimTargetUnitId = -1;
            PendingHomingTargetId = -1;
            PendingHomingTimer = 0f;
            PendingHomingTotal = PendingHomingFired = 0;
            if (sim != null)
                for (int i = 0; i < latchedSwords.Count; i++)
                    if (latchedSwords[i].AttackId >= 0) ApplyLatchedSlowToAttack(sim, latchedSwords[i].AttackId, 0);
            latchedSwords.Clear();
            orbitInterceptors.Clear();
            materializingSwords.Clear();
            orbitSpawnCooldown = 0f;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            SyncSharedCooldown(CooldownRemaining);
            var mode = ActiveMode;
            int targetId = AimTargetUnitId;
            ActiveMode = ShiroCastMode.Point;
            AimTargetUnitId = -1;
            caster.MasterCastFacingLocked = false;

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            bool isSword = ShiroEvolution.UsesSwords(caster);
            int swordCount = ShiroEvolution.SwordCount(caster);
            int level = 1;

            if (mode == ShiroCastMode.SelfOrbit)
            {
                var orbitTarget = sim.GetUnit(targetId);
                if (orbitTarget == null || !orbitTarget.IsAlive || orbitTarget.Team != hero.Team || orbitTarget.Kind != UnitKind.Hero)
                {
                    if (targetId == hero.Id) orbitTarget = hero;
                    else return;
                }
                if (sim.IsAuthority)
                {
                    var mod = sim.ApplyModifier<ShiroSwordOrbitModifier>(orbitTarget, caster, OrbitDuration, bypassInvulnerability: true);
                    if (mod != null)
                    {
                        mod.InitSlots((byte)swordCount);
                        mod.SwordLevel = 1;
                        mod.RegenInterval = OrbitRegenInterval;
                        mod.RegenTimer = OrbitRegenInterval;
                        mod.TotalDuration = OrbitDuration;
                        mod.MasterUnitId = caster.Id;
                        orbitMayBeActive = true;
                    }
                }
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: orbitTarget.Position, secondaryId: CueSelfOrbit);
                return;
            }

            if (mode == ShiroCastMode.EnemyHoming)
            {
                var enemy = sim.GetUnit(targetId);
                if (enemy == null || !enemy.IsAlive || enemy.Team == hero.Team
                    || !sim.CanHitEnemy(hero, enemy, isDirect: true)
                    || !sim.IsVisibleTo(enemy, hero))
                    return;

                PendingHomingTargetId = enemy.Id;
                PendingHomingTimer = EnemySwordDelay;
                PendingHomingTotal = (byte)Math.Max(4, swordCount);
                PendingHomingFired = 0;
                PendingHomingSeq++;
                PendingHomingBaseAngle = MathF.Atan2(caster.Facing.Y, caster.Facing.X);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: enemy.Position, secondaryId: CueEnemyHoming);
                return;
            }

            // Point-Shot mode: materialize 1 LVL 1 pipe or N LVL 1 swords in place before launching toward AimPoint.
            var dir = MasterCore.SafeDirection(caster.Position, AimPoint, caster.Facing);
            var right = new Vector2(-dir.Y, dir.X);
            int count = isSword ? swordCount : 1;
            float forwardOffset = isSword ? 116f : 72f;

            for (int i = 0; i < count; i++)
            {
                float sideOffset = (i - (count - 1) * 0.5f) * SwordVolleySpacing;
                var origin = caster.Position + dir * forwardOffset + right * sideOffset;
                QueueMaterializingSword(origin, dir, default, MaterializeDelay, targetAttackId: -1, anchorUnitId: -1, (byte)level, isPipe: !isSword, aimLane: 0);
            }
        }

        ProjectileParams CreateWeaponParams(bool isPipe, byte level, float collisionRadius = -1f)
        {
            var p = ProjectileParams.Linear(isPipe ? PipeRadius : SwordRadius, level, destroyOnHit: true);
            p.ForwardRadius = isPipe ? PipeForwardRadius : SwordForwardRadius;
            p.CollisionRadius = collisionRadius >= 0f ? collisionRadius : (isPipe ? PipeCollisionRadius : SwordCollisionRadius);
            return p;
        }

        void QueueMaterializingSword(Vector2 pos, Vector2 dir, Vector2 heroOffset, float duration, int targetAttackId, int anchorUnitId, byte level, bool isPipe, sbyte aimLane)
        {
            if (materializingSwords.Count >= MaxMaterializingSwords) return;
            materializingSeq = (byte)(materializingSeq == 255 ? 1 : materializingSeq + 1);
            materializingSwords.Add(new ShiroMaterializingSword
            {
                Position = pos, Direction = dir, HeroOffset = heroOffset, Elapsed = 0f, Duration = duration,
                TargetAttackId = targetAttackId, AnchorUnitId = anchorUnitId, Level = level, IsPipe = isPipe, SeqId = materializingSeq, AimLane = aimLane,
            });
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (ShiroEvolution.RoutesEnabled && sim.IsAuthority && SelectedRoute == ShiroRoute.Fate && ShiroEvolution.HasStage(master, 4))
            {
                var ownerHero = sim.GetMasterTargetHero(master);
                if (ownerHero != null && ownerHero.IsAlive && !ownerHero.HealingDisabled && ownerHero.Health < ownerHero.MaxHealth)
                {
                    float hps = ShiroEvolutionModifier.Of(ownerHero)?.RouteAvalonRegenPerSec ?? 0f;
                    if (hps > 0f) sim.Heal(ownerHero, hps * heroDt);
                }
            }

            if (materializingSwords.Count == 0
                && PendingHomingTargetId < 0
                && latchedSwords.Count == 0
                && orbitInterceptors.Count == 0
                && orbitSpawnCooldown <= 0f
                && !orbitMayBeActive)
                return;

            var hero = sim.GetMasterTargetHero(master);
            if (materializingSwords.Count > 0) StepMaterializingSwords(sim, master, hero, masterDt);
            if (PendingHomingTargetId >= 0) StepPendingHoming(sim, master, hero, masterDt);
            if (orbitMayBeActive || orbitInterceptors.Count > 0 || orbitSpawnCooldown > 0f)
                StepOrbitShield(sim, master, hero, masterDt);
            if (latchedSwords.Count > 0) StepLatchedSwords(sim, masterDt);
        }

        static Vector2 TurnDirectionClamped(Vector2 current, Vector2 desired, float maxRad)
        {
            if (desired.LengthSquared() <= 1e-6f) return current;
            if (current.LengthSquared() <= 1e-6f) return Vector2.Normalize(desired);
            var c = Vector2.Normalize(current);
            var d = Vector2.Normalize(desired);
            float dot = Math.Clamp(Vector2.Dot(c, d), -1f, 1f);
            float angle = MathF.Acos(dot);
            if (angle <= maxRad || angle <= 1e-4f) return d;
            float cross = c.X * d.Y - c.Y * d.X;
            float step = cross >= 0f ? maxRad : -maxRad;
            float cs = MathF.Cos(step), sn = MathF.Sin(step);
            return Vector2.Normalize(new Vector2(c.X * cs - c.Y * sn, c.X * sn + c.Y * cs));
        }

        void StepMaterializingSwords(Simulation sim, Unit master, Unit hero, float dt)
        {
            for (int i = materializingSwords.Count - 1; i >= 0; i--)
            {
                var s = materializingSwords[i];
                s.Elapsed += dt;
                if (s.TargetAttackId >= 0)
                {
                    var anchor = sim.GetUnit(s.AnchorUnitId) ?? hero;
                    if (anchor != null && anchor.IsAlive) s.Position = anchor.Position + s.HeroOffset;
                    if (TryGetAttackInterceptPoint(sim, s.TargetAttackId, s.Position, OrbitInterceptSpeed, s.AimLane, out var aimPos))
                    {
                        var toAim = aimPos - s.Position;
                        float d = toAim.Length();
                        if (d > 1f)
                        {
                            var desired = toAim / d;
                            if (Vector2.Dot(desired, s.Direction) > -0.15f)
                                s.Direction = TurnDirectionClamped(s.Direction, desired, OrbitMaterializeTurnRate * MathF.Max(Simulation.TickDt, dt));
                        }
                    }
                }

                if (s.Elapsed >= s.Duration - 1e-4f)
                {
                    if (s.TargetAttackId >= 0)
                    {
                        var p = CreateWeaponParams(isPipe: false, s.Level, OrbitInterceptCollisionRadius);
                        var launched = sim.LaunchProjectile(master, this, s.Direction, OrbitInterceptSpeed, OrbitDetectRadius + 650f, 1.6f, p, origin: s.Position);
                        if (launched != null && orbitInterceptors.Count < 32)
                            orbitInterceptors.Add(new ShiroOrbitInterceptor { ProjectileId = launched.Id, TargetAttackId = s.TargetAttackId, AimLane = s.AimLane });
                    }
                    else
                    {
                        float duration = Range / Math.Max(1f, Speed) + 0.1f;
                        var p = CreateWeaponParams(s.IsPipe, s.Level);
                        sim.LaunchProjectile(master, this, s.Direction, Speed, Range, duration, p, origin: s.Position);
                    }
                    materializingSwords.RemoveAt(i);
                }
                else
                {
                    materializingSwords[i] = s;
                }
            }
        }

        void StepPendingHoming(Simulation sim, Unit master, Unit hero, float dt)
        {
            if (PendingHomingTargetId < 0 || PendingHomingFired >= PendingHomingTotal) return;
            var enemy = sim.GetUnit(PendingHomingTargetId);
            if (hero == null || !hero.IsAlive || enemy == null || !enemy.IsAlive || !enemy.IsTargetable)
            {
                PendingHomingTargetId = -1;
                PendingHomingTimer = 0f;
                PendingHomingTotal = PendingHomingFired = 0;
                return;
            }

            // Orbit remaining suspended swords around the target until each launches (0.2 s stagger).
            const float TwoPi = MathF.PI * 2f;
            PendingHomingBaseAngle = (PendingHomingBaseAngle + HomingOrbitAngularSpeed * dt) % TwoPi;

            PendingHomingTimer -= dt;
            while (PendingHomingFired < PendingHomingTotal && PendingHomingTimer <= -PendingHomingFired * HomingStaggerInterval + 1e-4f)
            {
                float angle = PendingHomingBaseAngle + (PendingHomingFired * TwoPi / Math.Max(1, (int)PendingHomingTotal));
                var origin = enemy.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * EnemySwordRingRadius;
                var p = ProjectileParams.Tracking(enemy.Id, SwordForwardRadius, level: 1);
                p.CollisionRadius = SwordCollisionRadius;
                sim.LaunchTrackingProjectile(master, this, enemy, EnemySwordSpeed, 2.5f, p, distance: 3000f, origin: origin);
                PendingHomingFired++;
            }
            if (PendingHomingFired >= PendingHomingTotal)
            {
                PendingHomingTargetId = -1;
                PendingHomingTimer = 0f;
                PendingHomingTotal = PendingHomingFired = 0;
            }
        }

        void StepOrbitShield(Simulation sim, Unit master, Unit hero, float dt)
        {
            if (orbitInterceptors.Count > 0) StepOrbitInterceptors(sim, dt);
            if (orbitSpawnCooldown > 0f) orbitSpawnCooldown = MathF.Max(0f, orbitSpawnCooldown - dt);
            if (!orbitMayBeActive || orbitSpawnCooldown > 1e-4f) return;

            int team = hero != null ? hero.Team : master.Team;
            float detectSq = OrbitDetectRadius * OrbitDetectRadius;
            const float closeDetectSq = 320f * 320f;
            bool stage7 = ShiroEvolution.HasStage(master, 7);
            bool foundAnyOrbit = false;

            for (int h = 0; h < sim.Units.Count && orbitSpawnCooldown <= 1e-4f; h++)
            {
                var orbitHolder = sim.Units[h];
                if (!orbitHolder.IsAlive || orbitHolder.Team != team || orbitHolder.modifiers.Count == 0) continue;
                for (int m = 0; m < orbitHolder.modifiers.Count && orbitSpawnCooldown <= 1e-4f; m++)
                {
                    if (!(orbitHolder.modifiers[m] is ShiroSwordOrbitModifier orbit) || orbit.MasterUnitId != master.Id)
                        continue;
                    foundAnyOrbit = true;
                    if (orbit.Swords == 0) continue;

                    // 1) Scan incoming enemy dashes — materialize 1 sword per stagger when needed.
                    for (int i = 0; i < sim.Units.Count && orbit.Swords > 0 && orbitSpawnCooldown <= 1e-4f; i++)
                    {
                        var u = sim.Units[i];
                        if (u.Team == team || !u.IsAlive || u.Dash == null || u.Dash.Params.Level < 0
                            || (u.Dash.Params.Level == 0 && !u.Dash.Params.ClashesAtZeroLevel)
                            || u.Dash.PendingEnd != null) continue;

                        var toHolder = orbitHolder.Position - u.Position;
                        float distSq = toHolder.LengthSquared();
                        if (distSq > detectSq) continue;
                        var dashDir = MasterCore.SafeDirection(u.Position, u.Dash.Destination, u.Facing);
                        if (distSq > closeDetectSq && Vector2.Dot(dashDir, Vector2.Normalize(toHolder)) < 0.15f) continue;

                        int atkId = u.Dash.Clock.Id;
                        int atkLevel = u.Dash.Params.Level;
                        if (!ShouldLaunchOrbitSword(atkId, atkLevel, orbit, stage7)) continue;

                        LaunchOrbitSword(sim, master, orbitHolder, orbit, u.Position, atkId);
                        return;
                    }

                    // 2) Scan incoming enemy attacking projectiles — materialize 1 sword per stagger when needed.
                    for (int i = 0; i < sim.Projectiles.Count && orbit.Swords > 0 && orbitSpawnCooldown <= 1e-4f; i++)
                    {
                        var pr = sim.Projectiles[i];
                        if (pr.Team == team || !pr.Params.CollideWithAttacks || pr.Params.Level < 0 || pr.PendingEnd != null) continue;

                        var toHolder = orbitHolder.Position - pr.Position;
                        float distSq = toHolder.LengthSquared();
                        if (distSq > detectSq) continue;
                        if (distSq > closeDetectSq && Vector2.Dot(pr.Direction, Vector2.Normalize(toHolder)) < 0.15f) continue;

                        int atkId = pr.Clock.Id;
                        int atkLevel = pr.Params.Level;
                        if (!ShouldLaunchOrbitSword(atkId, atkLevel, orbit, stage7)) continue;

                        LaunchOrbitSword(sim, master, orbitHolder, orbit, pr.Position, atkId);
                        return;
                    }
                }
            }
            if (!foundAnyOrbit)
                orbitMayBeActive = false;
        }

        bool ShouldLaunchOrbitSword(int attackId, int attackLevel, ShiroSwordOrbitModifier orbit, bool stage7)
        {
            int live = CountLiveInterceptors(attackId);
            if (attackLevel <= orbit.SwordLevel)
                return live == 0;
            if (stage7)
                return CountIntercepted(attackId) < Math.Min((int)orbit.MaxSwords, 4);
            // Non-upgraded vs higher LVL: wait until the previous sword breaks before sending another.
            return live == 0;
        }

        void LaunchOrbitSword(Simulation sim, Unit master, Unit orbitHolder, ShiroSwordOrbitModifier orbit, Vector2 threatPos, int threatAttackId)
        {
            int sentIndex = CountIntercepted(threatAttackId);
            if (!orbit.ConsumeClosestSlot(orbitHolder.Position, threatPos, out _)) return;

            var toThreat = threatPos - orbitHolder.Position;
            float dist = toThreat.Length();
            var dir = dist > 1e-3f ? toThreat / dist : MasterCore.SafeForward(orbitHolder);
            var right = new Vector2(-dir.Y, dir.X);

            int fanSlot = sentIndex == 0 ? 0 : ((sentIndex + 1) / 2) * (sentIndex % 2 == 1 ? 1 : -1);
            sbyte aimLane = sentIndex switch
            {
                0 => 0,
                1 => 14,
                2 => -14,
                _ => 20,
            };

            // Spawn cleanly beside/in front of the orbit holder and strictly on their side of the incoming threat
            // so close fast dashes never cause swords to spawn behind them and flip 180 degrees.
            float forwardOff;
            float sideOff;
            if (dist > 260f)
            {
                forwardOff = 128f - MathF.Abs(fanSlot) * 14f;
                sideOff = fanSlot * 54f;
            }
            else
            {
                forwardOff = Math.Clamp(dist * 0.35f, -35f, 95f);
                int sideSlot = fanSlot != 0 ? fanSlot : ((sentIndex & 1) == 0 ? 1 : -1);
                sideOff = sideSlot * Math.Clamp(64f + (260f - dist) * 0.12f, 54f, 96f);
            }

            var heroOffset = dir * forwardOff + right * sideOff;
            var origin = orbitHolder.Position + heroOffset;

            float frontGap = Vector2.Dot(threatPos - origin, dir);
            if (frontGap < 28f)
            {
                heroOffset -= dir * MathF.Min(28f - frontGap, 110f);
                origin = orbitHolder.Position + heroOffset;
            }

            var aimTarget = TryGetAttackInterceptPoint(sim, threatAttackId, origin, OrbitInterceptSpeed, aimLane, out var leadPos)
                ? leadPos : threatPos;
            var aimDir = MasterCore.SafeDirection(origin, aimTarget, dir);

            QueueMaterializingSword(origin, aimDir, heroOffset, MaterializeDelay, threatAttackId, orbitHolder.Id, orbit.SwordLevel, isPipe: false, aimLane);
            orbitSpawnCooldown = OrbitSpawnDelay;
        }

        void StepOrbitInterceptors(Simulation sim, float dt)
        {
            float maxTurn = OrbitInterceptTurnRate * MathF.Max(Simulation.TickDt, dt);
            for (int i = orbitInterceptors.Count - 1; i >= 0; i--)
            {
                var entry = orbitInterceptors[i];
                if (!IsAttackIdAlive(sim, entry.TargetAttackId))
                {
                    orbitInterceptors.RemoveAt(i);
                    continue;
                }
                if (entry.ProjectileId <= 0) continue;
                Projectile sword = null;
                for (int p = 0; p < sim.Projectiles.Count; p++)
                    if (sim.Projectiles[p].Id == entry.ProjectileId) { sword = sim.Projectiles[p]; break; }
                if (sword == null || sword.PendingEnd != null || sword.Parried)
                {
                    entry.ProjectileId = 0;
                    orbitInterceptors[i] = entry;
                    continue;
                }
                if (!TryGetAttackInterceptPoint(sim, entry.TargetAttackId, sword.Position, OrbitInterceptSpeed, entry.AimLane, out var interceptPos))
                    continue;
                var toTarget = interceptPos - sword.Position;
                float dist = toTarget.Length();
                if (dist > 1f)
                {
                    var desired = toTarget / dist;
                    // Never whip 180 degrees back if the sword already overshot past the target.
                    if (Vector2.Dot(desired, sword.Direction) >= 0.25f)
                        sword.Direction = TurnDirectionClamped(sword.Direction, desired, maxTurn);
                }
            }
        }

        int CountInterceptors(int attackId, bool liveOnly)
        {
            int c = 0;
            for (int i = 0; i < orbitInterceptors.Count; i++)
                if (orbitInterceptors[i].TargetAttackId == attackId && (!liveOnly || orbitInterceptors[i].ProjectileId > 0)) c++;
            for (int i = 0; i < materializingSwords.Count; i++)
                if (materializingSwords[i].TargetAttackId == attackId) c++;
            return c;
        }
        int CountLiveInterceptors(int attackId) => CountInterceptors(attackId, liveOnly: true);
        int CountIntercepted(int attackId) => CountInterceptors(attackId, liveOnly: false);

        static bool TryGetAttackMotion(Simulation sim, int attackId, out Vector2 pos, out Vector2 vel, out float maxLat)
        {
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || !(u.Dash is DashState d) || d.Clock.Id != attackId || d.PendingEnd != null) continue;
                pos = u.Position;
                vel = MasterCore.SafeDirection(u.Position, d.Destination, u.Facing) * (d.Speed * u.TimeScaleFor(TimeChannel.Dash) * d.Clock.Scale);
                maxLat = 20f;
                return true;
            }
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.Clock.Id != attackId || p.PendingEnd != null) continue;
                pos = p.Position;
                vel = p.Direction * (p.CurrentSpeed * (sim.GetUnit(p.SourceId)?.TimeScaleFor(TimeChannel.Projectile) ?? 1f) * p.Clock.Scale);
                maxLat = Math.Clamp(p.EffectiveCollisionRadius * 0.55f, 14f, 38f);
                return true;
            }
            pos = vel = default;
            maxLat = 0f;
            return false;
        }

        static bool TryGetAttackInterceptPoint(Simulation sim, int attackId, Vector2 fromPos, float swordSpeed, sbyte aimLane, out Vector2 aimPoint)
        {
            if (!TryGetAttackMotion(sim, attackId, out var pos, out var vel, out float maxLat)) { aimPoint = default; return false; }
            float spd = MathF.Max(1f, swordSpeed);
            float tLead = MathF.Min(0.22f, Vector2.Distance(fromPos, pos) / spd);
            var predicted = pos + vel * tLead;
            tLead = MathF.Min(0.22f, Vector2.Distance(fromPos, predicted) / spd);
            predicted = pos + vel * tLead;
            if (aimLane != 0)
            {
                var toPred = predicted - fromPos;
                if (toPred.LengthSquared() > 1f)
                {
                    var fwd = Vector2.Normalize(toPred);
                    var right = new Vector2(-fwd.Y, fwd.X);
                    predicted += right * Math.Clamp((float)aimLane, -maxLat, maxLat);
                }
            }
            aimPoint = predicted;
            return true;
        }
        static bool IsAttackIdAlive(Simulation sim, int attackId) => TryGetAttackMotion(sim, attackId, out _, out _, out _);
    }
}
