using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ryougi Shiki E (<c>ryougi_shiki_e</c>): Shoichi-style backhop knife throw.
    /// Throws a fast linear knife forward while hopping slightly backwards away from the throw direction.
    /// Spawns a ground knife behind the hit target ONLY when the thrown knife connects with an enemy.
    /// </summary>
    public sealed class RyougiShikiE : Ability
    {
        public const string Name = "ryougi_shiki_e";

        public int CombatLevel { get; set; } = 1;
        public float Range { get; set; } = 760f;
        public float Speed { get; set; } = 2000f;
        public float HitRadius { get; set; } = 52f;
        public float DamageAgiMult { get; set; } = 1.55f;
        public float BackhopDistance { get; set; } = 240f;
        public float BackhopDuration { get; set; } = 0.34f;
        public float BackhopHeight { get; set; } = 24f;
        public float KnifeDropOffset { get; set; } = 75f;

        public static RyougiShikiE Of(Unit unit) => unit?.FindAbility<RyougiShikiE>();

        public static RyougiShikiE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiE
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.15f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 8.5f)),
                Range = Math.Max(150f, Kv1.Float(v, "range", 760f)),
                Speed = Math.Max(300f, Kv1.Float(v, "speed", 2000f)),
                HitRadius = Math.Max(16f, Kv1.Float(v, "hit_radius", 52f)),
                DamageAgiMult = Math.Max(0f, Kv1.Float(v, "damage_agi_mult", 1.55f)),
                BackhopDistance = Math.Max(0f, Kv1.Float(v, "backhop_distance", 240f)),
                BackhopDuration = Math.Max(0.05f, Kv1.Float(v, "backhop_duration", 0.34f)),
                BackhopHeight = Math.Max(0f, Kv1.Float(v, "backhop_height", 24f)),
                KnifeDropOffset = Math.Max(0f, Kv1.Float(v, "knife_drop_offset", 75f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override bool AimOnHudClick => true;
        internal override bool PreservesAirArcOnWallHit => true;

        public float RawDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageAgiMult;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float dur = Speed > 1f ? Range / Speed + 0.10f : 0.5f;
            var pp = ProjectileParams.Linear(radius: HitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: true);
            pp.StopOnTerrain = true;
            pp.StopOnProps = false;

            sim.LaunchProjectile(caster, this, dir, Speed, Range, dur, pp);

            if (!caster.IsRooted && BackhopDistance > 0.5f)
            {
                sim.ApplyKnockback(caster, caster, -dir, BackhopDistance, BackhopDuration,
                    height: BackhopHeight, isDirect: true, source: this);
            }

            EmitCue(sim, caster, RyougiShikiCues.EThrow, caster.Position);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, RawDamage(attacker) * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = RawDamage(attacker) * projectile.DamageScale;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: false);

            // Spawn a ground knife behind the hit target ONLY when the throw connects cleanly.
            bool landed = (dealt > 0f && !sim.WasHitIntercepted(attacker, target))
                || (!sim.IsAuthority && !sim.WasHitCountered(attacker, target, dealt));
            if (landed && !projectile.Parried && source != null && source.IsAlive)
            {
                var dropPos = target.Position + projectile.Direction * KnifeDropOffset;
                float angle = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
                RyougiShikiD.Of(source)?.SpawnKnife(sim, source, dropPos, angle, armDelay: 0.06f);
                EmitCue(sim, source, RyougiShikiCues.EHit, target.Position);
            }
        }
    }
}
