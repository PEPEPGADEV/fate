using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kiritsugu F: Kiritsugu's Shot (player_support_kiritsugu_master_ability) — LVL 6 Origin Bullet with strong
    /// buff dispel, silence/break/cripple/revoke, upgraded invulnerability pierce + 25% MaxHP pure, and enemy Master Ambush.
    /// </summary>
    public sealed class KiritsuguShot : MasterCastAbility, IHeroKillListener
    {
        public const string Name = "player_support_kiritsugu_master_ability";
        public const int KillGoldBonus = 3000;
        public const float Linger = 0.6f;
        public const float AmbushBehind = 135f;
        public const float BulletSpeed = 1620f;
        public const float BulletDistance = 1380f;

        public int CombatLevel { get; set; } = 6;
        public float AmbushCastTime { get; set; }
        public float IntMultiplier { get; set; }
        public float UpgradedMaxHealthPct { get; set; }
        public float StunDuration { get; set; }
        public float RevokeDuration { get; set; }
        public float UpgradedRevokeDuration { get; set; }
        public float ProjectileRadius { get; set; }
        public float HitRadius { get; set; }
        public float HitForwardRadius { get; set; }
        public float AmbushRadius { get; set; }
        public float AmbushRange { get; set; }
        public float AmbushTimeScale { get; set; }

        public bool IsAmbush { get; private set; }
        public int AmbushedMasterId { get; private set; } = -1;
        public int MarkedMasterId { get; private set; } = -1;
        public Vector2 AimPoint { get; private set; }
        public int DashEvent { get; private set; }
        public int ShotEvent { get; private set; }
        public int HitEvent { get; private set; }
        public int LastHitUnitId { get; private set; } = -1;
        public Vector2 LastHitDirection { get; private set; } = Vector2.UnitX;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool SnapsToLockedEnemyMaster(Unit caster) => caster != null && caster.MasterUpgraded;

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (!sim.IsAuthority || killer == null || victim == null || killer.Team == victim.Team) return;
            if (sim.GetHero(owner) == killer)
                killer.Gold = Math.Min(10_000_000, killer.Gold + KillGoldBonus);
        }
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => BulletDistance;

        public static KiritsuguShot FromData()
        {
            var kv = HeroData.Ability(Name);
            return new KiritsuguShot
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 6f),
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                AmbushCastTime = HeroData.Value(Name, "ambush_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                IntMultiplier = HeroData.Value(Name, "int_multiplier"),
                UpgradedMaxHealthPct = HeroData.Value(Name, "upgraded_max_health_pct"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
                RevokeDuration = HeroData.Value(Name, "revoke_duration"),
                UpgradedRevokeDuration = HeroData.Value(Name, "upgraded_revoke_duration"),
                ProjectileRadius = HeroData.Value(Name, "projectile_radius"),
                HitRadius = HeroData.Value(Name, "hit_radius"),
                HitForwardRadius = HeroData.Value(Name, "hit_forward_radius"),
                AmbushRadius = HeroData.Value(Name, "ambush_radius"),
                AmbushRange = HeroData.Value(Name, "ambush_range"),
                AmbushTimeScale = HeroData.Value(Name, "ambush_time_scale"),
            };
        }

        public static KiritsuguShot Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is KiritsuguShot s) return s;
            return null;
        }

        public override float CastTimeFor(Unit caster) => IsAmbush ? AmbushCastTime : CastTime;
        protected override float MinCastTime => Math.Min(CastTime, AmbushCastTime);

        static Unit FindEnemyMaster(Simulation sim, Unit hero, Vector2 cursor, float radius, float maxHeroRange)
        {
            Unit closest = null;
            float bestSq = radius * radius;
            float rangeSq = maxHeroRange * maxHeroRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Master || u.MasterState != MasterState.Active || u.Team == hero.Team || !sim.IsVisibleTo(u, hero)) continue;
                var seen = sim.SeenPosition(hero, u);
                if (Vector2.DistanceSquared(seen, hero.Position) > rangeSq) continue;
                float d2 = Vector2.DistanceSquared(seen, cursor);
                if (d2 <= bestSq)
                {
                    bestSq = d2;
                    closest = u;
                }
            }
            return closest;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            EndAmbushSlow(sim);
            AimPoint = caster.CastTarget.Point;
            var enemy = caster.MasterUpgraded
                ? FindEnemyMaster(sim, hero, AimPoint, AmbushRadius, AmbushRange)
                : null;

            if (enemy != null)
            {
                var back = MasterCore.SafeForward(enemy);
                var spawnPos = sim.ClampBlink(enemy.Position, enemy.Position - back * AmbushBehind);
                MasterCore.Manifest(sim, caster, AmbushCastTime + Linger, spawnPos);
                Simulation.Face(caster, MasterCore.SafeDirection(spawnPos, enemy.Position, back), instant: true);
                caster.MasterCastFacingLocked = true;
                caster.CastRemaining = AmbushCastTime;
                IsAmbush = true;
                AmbushedMasterId = enemy.Id;
                enemy.BaseTimeScale = AmbushTimeScale;
                sim.SyncTimeScales();
            }
            else
            {
                var facing = MasterCore.SafeDirection(hero.Position, AimPoint, MasterCore.SafeForward(hero));
                var spawnPos = hero.Position - facing * 200f;
                MasterCore.Manifest(sim, caster, CastTime + Linger, spawnPos);
                Simulation.Face(caster, facing, instant: true);
                caster.MasterCastFacingLocked = true;
                IsAmbush = false;
                AmbushedMasterId = -1;
            }
            DashEvent++;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            EndAmbushSlow(sim);
            IsAmbush = false;
            AmbushedMasterId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            EndAmbushSlow(sim);
            IsAmbush = false;
            AmbushedMasterId = -1;
            MarkedMasterId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, IsAmbush ? AmbushCastTime : CastTime);
            var ambushed = AmbushedMasterId >= 0 ? sim.GetUnit(AmbushedMasterId) : null;
            bool wasAmbush = IsAmbush;
            EndAmbushSlow(sim);
            IsAmbush = false;
            AmbushedMasterId = -1;

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            Vector2 dir;
            if (wasAmbush)
            {
                if (ambushed == null || !ambushed.IsTargetable) return;
                dir = MasterCore.SafeDirection(caster.Position, ambushed.Position, caster.Facing);
                MarkedMasterId = ambushed.Id;
            }
            else
            {
                dir = MasterCore.SafeDirection(caster.Position, AimPoint, caster.Facing);
                MarkedMasterId = -1;
            }

            bool upgraded = caster.MasterUpgraded;
            var p = new ProjectileParams
            {
                Radius = HitRadius,
                ForwardRadius = HitForwardRadius,
                CollisionRadius = ProjectileRadius,
                FrontOnly = true,
                Level = CombatLevel,
                CollideWithAttacks = true,
                HitUnits = true,
                DestroyOnHit = true,
                RehitDelay = -1f,
                TargetUnitId = -1,
                BypassInvulnerability = upgraded,
            };
            sim.LaunchProjectile(caster, this, dir, BulletSpeed, BulletDistance, 1f, p, origin: caster.Position);
            ShotEvent++;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if ((IsAmbush || AmbushedMasterId >= 0) && (sim.GetMasterTargetHero(caster) is not Unit h || !h.IsAlive))
            {
                EndAmbushSlow(sim);
                IsAmbush = false;
                if (caster.Casting == this) sim.CancelCast(caster, startCooldown: true);
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetMasterTargetHero(source);
            if (hero == null || target == null) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetMasterTargetHero(attacker) ?? hero;
            if (MarkedMasterId >= 0 && target.Id == MarkedMasterId)
                return sim.EstimateHitDamage(attackerHero, target, target.MaxHealth, magical: false);
            float dmg = sim.EstimateHitDamage(attackerHero, target, hero.Intelligence * IntMultiplier, magical: true);
            if (source.MasterUpgraded)
                dmg += sim.EstimateHitDamage(attackerHero, target, target.MaxHealth * (UpgradedMaxHealthPct / 100f), magical: false);
            return dmg;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetMasterTargetHero(source);
            if (hero == null) return;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetMasterTargetHero(attacker) ?? hero;

            LastHitUnitId = target.Id;
            LastHitDirection = projectile.Direction;
            HitEvent++;

            bool upgraded = source.MasterUpgraded;
            sim.Dispel(target, strong: true, buffs: true, debuffs: false);

            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Master;
            try
            {
                if (MarkedMasterId >= 0 && target.Id == MarkedMasterId)
                {
                    MarkedMasterId = -1;
                    sim.ApplyDamage(attackerHero, target, target.MaxHealth, bypassInvulnerability: upgraded, isDirect: true);
                    return;
                }

                sim.ApplyMagicalDamage(attackerHero, target, hero.Intelligence * IntMultiplier, bypassInvulnerability: upgraded, isDirect: true);
                if (!target.IsAlive || !target.IsTargetable) return;

                if (upgraded)
                {
                    float pureDamage = target.MaxHealth * (UpgradedMaxHealthPct / 100f);
                    sim.ApplyDamage(attackerHero, target, pureDamage, bypassInvulnerability: true, isDirect: true);
                    if (!target.IsAlive || !target.IsTargetable) return;

                    var bullet = sim.ApplyModifier<KiritsuguBulletModifier>(target, attackerHero, UpgradedRevokeDuration, isDirect: true);
                    if (bullet != null) bullet.TotalDuration = UpgradedRevokeDuration;
                    var revoke = sim.ApplyModifier<RevokeModifier>(target, attackerHero, UpgradedRevokeDuration, isDirect: true);
                    if (revoke != null) revoke.TotalDuration = UpgradedRevokeDuration;
                }
                else
                {
                    sim.ApplyModifier<StunModifier>(target, attackerHero, StunDuration, isDirect: true);
                    var bullet = sim.ApplyModifier<KiritsuguBulletModifier>(target, attackerHero, RevokeDuration, isDirect: true);
                    if (bullet != null) bullet.TotalDuration = RevokeDuration;
                    var revoke = sim.ApplyModifier<RevokeModifier>(target, attackerHero, RevokeDuration, isDirect: true);
                    if (revoke != null) revoke.TotalDuration = RevokeDuration;
                }
            }
            finally { sim.activeDamageSource = prevSource; }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (MarkedMasterId >= 0) MarkedMasterId = -1;
        }

        void EndAmbushSlow(Simulation sim)
        {
            if (AmbushedMasterId < 0) return;
            var enemy = sim.GetUnit(AmbushedMasterId);
            AmbushedMasterId = -1;
            if (enemy != null)
            {
                enemy.BaseTimeScale = 1f;
                sim.SyncTimeScales();
            }
        }

        internal override bool HasSnapshotState => IsAmbush || AmbushedMasterId != -1 || MarkedMasterId != -1
            || AimPoint != default || DashEvent != 0 || ShotEvent != 0 || HitEvent != 0
            || LastHitUnitId != -1 || LastHitDirection != Vector2.UnitX;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(IsAmbush);
            w.Write(AmbushedMasterId);
            w.Write(MarkedMasterId);
            w.Write(AimPoint.X);
            w.Write(AimPoint.Y);
            w.Write(DashEvent);
            w.Write(ShotEvent);
            w.Write(HitEvent);
            w.Write(LastHitUnitId);
            w.Write(LastHitDirection.X);
            w.Write(LastHitDirection.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            IsAmbush = r.ReadBoolean();
            AmbushedMasterId = r.ReadInt32();
            MarkedMasterId = r.ReadInt32();
            AimPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashEvent = r.ReadInt32();
            ShotEvent = r.ReadInt32();
            HitEvent = r.ReadInt32();
            LastHitUnitId = r.ReadInt32();
            LastHitDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            if ((AmbushedMasterId != -1 && sim.GetUnit(AmbushedMasterId) == null)
                || (MarkedMasterId != -1 && sim.GetUnit(MarkedMasterId) == null)
                || (LastHitUnitId != -1 && sim.GetUnit(LastHitUnitId) == null)
                || !Simulation.IsFinite(AimPoint) || !Simulation.IsFinite(LastHitDirection)
                || DashEvent < 0 || ShotEvent < 0 || HitEvent < 0)
                throw new InvalidDataException("Bad Kiritsugu shot state.");
        }

        internal override void ResetSnapshotState()
        {
            IsAmbush = false;
            AmbushedMasterId = MarkedMasterId = LastHitUnitId = -1;
            AimPoint = default;
            LastHitDirection = Vector2.UnitX;
            DashEvent = ShotEvent = HitEvent = 0;
        }
    }
}
