using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Rin F: Rin's Barrage (player_support_rin_master_ability) — backward hop + 4 curving Gandr shots at
    /// 0.45/0.70/0.95/1.20 s, or upgraded close-range (<= 350) 0.55 s fan of 6 LVL 1 gem grenades.
    /// </summary>
    public sealed class RinBarrage : MasterCastAbility
    {
        public const string Name = "player_support_rin_master_ability";
        public const float JumpDuration = 0.2f;
        public const float JumpDistance = 250f;
        public const float JumpHeight = 80f;
        public const float StonesReleaseTime = 0.34f;
        public const float BarrageSpeed = 1500f;
        public const float BarrageDistance = 1200f;
        public const float BarrageRadius = 42f;
        public const float BarrageKnockbackDistance = 40f;

        public int CombatLevel { get; set; } = 1;
        public int UpgradedCombatLevel { get; set; } = 2;
        public float StonesCastTime { get; set; }
        public float IntMultiplier { get; set; }
        public float StonesIntMultiplier { get; set; }
        public float StonesRange { get; set; }
        public int StonesCount { get; set; }
        public float StonesAngleStep { get; set; }
        public float StonesDistance { get; set; }
        public float StonesSpeed { get; set; }
        public float StonesRadius { get; set; }
        public float StonesKnockbackDistance { get; set; }
        public float StonesKnockbackDuration { get; set; }

        public bool StonesMode { get; private set; }
        public Vector2 AimDirection { get; private set; } = Vector2.UnitX;
        public int ShotsFired { get; private set; }
        public int CastStartEvent { get; private set; }
        public int ShotEvent { get; private set; }
        public int StonesReleaseEvent { get; private set; }
        public int HitEvent { get; private set; }
        public int LastHitUnitId { get; private set; } = -1;
        public Vector2 LastHitPosition { get; private set; }
        public bool LastHitWasStone { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override float CloseAlternateAimDistance(Unit caster) => caster != null && caster.MasterUpgraded ? 200f : 0f;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            caster != null && caster.MasterUpgraded ? UpgradedCombatLevel : CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => BarrageDistance;

        public static RinBarrage FromData()
        {
            var kv = HeroData.Ability(Name);
            return new RinBarrage
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                StonesCastTime = HeroData.Value(Name, "stones_cast_time"),
                IntMultiplier = HeroData.Value(Name, "int_multiplier"),
                StonesIntMultiplier = HeroData.Value(Name, "stones_int_multiplier"),
                UpgradedCombatLevel = (int)HeroData.Value(Name, "upgraded_combat_level"),
                StonesRange = HeroData.Value(Name, "stones_range"),
                StonesCount = (int)HeroData.Value(Name, "stones_count"),
                StonesAngleStep = HeroData.Value(Name, "stones_angle_step"),
                StonesDistance = HeroData.Value(Name, "stones_distance"),
                StonesSpeed = HeroData.Value(Name, "stones_speed"),
                StonesRadius = HeroData.Value(Name, "stones_radius"),
                StonesKnockbackDistance = HeroData.Value(Name, "stones_knockback_distance"),
                StonesKnockbackDuration = HeroData.Value(Name, "stones_knockback_duration"),
            };
        }

        public static RinBarrage Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is RinBarrage b) return b;
            return null;
        }

        public override float CastTimeFor(Unit caster) => StonesMode ? StonesCastTime : CastTime;
        protected override float MinCastTime => Math.Min(CastTime, StonesCastTime);
        internal override bool AffectsUnitHeight => true;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner != unit || owner.Casting != this) return 0f;
            float total = StonesMode ? StonesCastTime : CastTime;
            float elapsed = total - owner.CastRemaining;
            if (elapsed <= 0f || elapsed >= JumpDuration) return 0f;
            float u = elapsed / JumpDuration;
            return JumpHeight * 4f * u * (1f - u);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            var target = caster.CastTarget.Point;
            StonesMode = caster.MasterUpgraded && Vector2.DistanceSquared(hero.Position, target) <= StonesRange * StonesRange;
            float duration = StonesMode ? StonesCastTime : CastTime;
            caster.CastRemaining = duration;

            AimDirection = MasterCore.SafeDirection(hero.Position, target, MasterCore.SafeForward(hero));
            MasterCore.Manifest(sim, caster, duration, hero.Position);
            Simulation.Face(caster, AimDirection, instant: true);
            caster.MasterCastFacingLocked = true;
            // Self-knockback hop backward runs deterministically on both authority and mirror.
            caster.Knockback = new KnockbackState(caster.Position, caster.Position - AimDirection * JumpDistance, JumpDuration, caster.Id);
            ShotsFired = 0;
            CastStartEvent++;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            StonesMode = false;
            ShotsFired = 0;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            StonesMode = false;
            ShotsFired = 0;
            owner.MasterCastFacingLocked = false;
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetHero(master);
            if (hero == null || !hero.IsAlive)
            {
                sim.CancelCast(master, startCooldown: true);
                return;
            }
            if (StonesMode) return;

            float elapsed = CastTime - master.CastRemaining;
            while (ShotsFired < 4 && elapsed >= 0.45f + 0.25f * ShotsFired - 1e-4f)
            {
                ShotsFired++;
                int level = master.MasterUpgraded ? UpgradedCombatLevel : CombatLevel;
                var p = ProjectileParams.Linear(BarrageRadius, level, destroyOnHit: true);
                var proj = sim.LaunchProjectile(master, this, AimDirection, BarrageSpeed, BarrageDistance, 1f, p, origin: master.Position);

                uint hash = unchecked((uint)sim.Tick * 747796405u + (uint)master.Id * 2891336453u + (uint)ShotsFired * 1664525u);
                float side = (hash & 1u) == 0u ? -1f : 1f;
                float degrees = 5f + ((hash >> 8) & 0xFFFFu) / 65535f * 10f;
                sim.TweenProjectileDirection(proj, side * degrees, 1f);
                ShotEvent++;
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, StonesMode ? StonesCastTime : CastTime);
            bool stones = StonesMode;
            StonesMode = false;
            ShotsFired = 0;

            var hero = sim.GetHero(caster);
            if (stones && hero != null && hero.IsAlive)
            {
                float firstAngle = -StonesAngleStep * (StonesCount - 1) * 0.5f;
                for (int i = 0; i < StonesCount; i++)
                {
                    float rad = (firstAngle + i * StonesAngleStep) * (MathF.PI / 180f);
                    float c = MathF.Cos(rad), s = MathF.Sin(rad);
                    var dir = new Vector2(AimDirection.X * c - AimDirection.Y * s, AimDirection.X * s + AimDirection.Y * c);
                    var p = ProjectileParams.Linear(StonesRadius, level: 1, destroyOnHit: true);
                    sim.LaunchProjectile(caster, this, dir, StonesSpeed, StonesDistance, 1f, p, origin: caster.Position);
                }
                StonesReleaseEvent++;
            }
            MasterCore.ReturnWhenFree(caster);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetHero(source);
            if (hero == null || target == null) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetHero(attacker) ?? hero;
            bool isStone = MathF.Abs(projectile.Params.Radius - StonesRadius) < 0.5f;
            float mult = isStone ? StonesIntMultiplier : IntMultiplier;
            return sim.EstimateHitDamage(attackerHero, target, hero.Intelligence * mult, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetHero(source);
            if (hero == null) return;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetHero(attacker) ?? hero;

            bool isStone = MathF.Abs(projectile.Params.Radius - StonesRadius) < 0.5f;
            LastHitUnitId = target.Id;
            LastHitPosition = projectile.Position;
            LastHitWasStone = isStone;
            HitEvent++;

            float mult = isStone ? StonesIntMultiplier : IntMultiplier;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Master;
            try { sim.ApplyMagicalDamage(attackerHero, target, hero.Intelligence * mult); }
            finally { sim.activeDamageSource = prevSource; }
            if (!target.IsAlive || !target.IsTargetable) return;

            float kbDist = isStone ? StonesKnockbackDistance : BarrageKnockbackDistance;
            sim.ApplyModifier<StunModifier>(target, attackerHero, StonesKnockbackDuration);
            sim.ApplyKnockback(target, attackerHero, projectile.Direction, kbDist, StonesKnockbackDuration);
        }

        internal override bool HasSnapshotState => StonesMode || AimDirection != Vector2.UnitX || ShotsFired != 0
            || CastStartEvent != 0 || ShotEvent != 0 || StonesReleaseEvent != 0 || HitEvent != 0
            || LastHitUnitId != -1 || LastHitPosition != default || LastHitWasStone;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StonesMode);
            w.Write(AimDirection.X);
            w.Write(AimDirection.Y);
            w.Write((byte)ShotsFired);
            w.Write(CastStartEvent);
            w.Write(ShotEvent);
            w.Write(StonesReleaseEvent);
            w.Write(HitEvent);
            w.Write(LastHitUnitId);
            w.Write(LastHitPosition.X);
            w.Write(LastHitPosition.Y);
            w.Write(LastHitWasStone);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StonesMode = r.ReadBoolean();
            AimDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            ShotsFired = r.ReadByte();
            CastStartEvent = r.ReadInt32();
            ShotEvent = r.ReadInt32();
            StonesReleaseEvent = r.ReadInt32();
            HitEvent = r.ReadInt32();
            LastHitUnitId = r.ReadInt32();
            LastHitPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastHitWasStone = r.ReadBoolean();
            if (!Simulation.IsFinite(AimDirection) || ShotsFired > 4
                || CastStartEvent < 0 || ShotEvent < 0 || StonesReleaseEvent < 0 || HitEvent < 0
                || (LastHitUnitId != -1 && sim.GetUnit(LastHitUnitId) == null)
                || !Simulation.IsFinite(LastHitPosition))
                throw new InvalidDataException("Bad Rin barrage state.");
        }

        internal override void ResetSnapshotState()
        {
            StonesMode = false;
            AimDirection = Vector2.UnitX;
            ShotsFired = 0;
            CastStartEvent = ShotEvent = StonesReleaseEvent = HitEvent = 0;
            LastHitUnitId = -1;
            LastHitPosition = default;
            LastHitWasStone = false;
        }
    }
}
