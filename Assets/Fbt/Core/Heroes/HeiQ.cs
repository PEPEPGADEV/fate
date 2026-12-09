using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei Q: throws an electric dagger (Hei's weapon) in a straight line. Stops on solid terrain or first enemy hit;
    /// currently purely a kinetic/visual prototype projectile (no damage or debuff on hit yet).
    /// </summary>
    public sealed class HeiQ : Ability
    {
        public const string Name = "hei_q";

        public const int CueHitUnit = 1;
        public const int CueHitTerrain = 2;

        public float Range { get; set; } = 1150f;
        public float Speed { get; set; } = 2200f;
        public float HitRadius { get; set; } = 65f;
        public float CollisionRadius { get; set; } = 55f;
        public int CombatLevel { get; set; } = 1;

        public int ActiveProjectileId { get; private set; } = -1;

        public override bool AimOnHudClick => true;
        public override float RangeHint => Range;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.None;

        internal override bool HasSnapshotState => ActiveProjectileId >= 0;

        public static HeiQ FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiQ
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0.22f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 4.0f),
                Range = Kv1.Float(v, "range", 1150f),
                Speed = Kv1.Float(v, "speed", 2200f),
                HitRadius = Kv1.Float(v, "radius", 65f),
                CollisionRadius = Kv1.Float(v, "collision_radius", 55f),
                CombatLevel = (int)Kv1.Float(data, "CombatLevel", 1f),
            };
        }

        public static HeiQ Of(Unit unit) => unit?.FindAbility<HeiQ>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float duration = Speed > 1e-3f ? Range / Speed + 0.1f : 0.6f;
            var p = ProjectileParams.Linear(HitRadius, CombatLevel, destroyOnHit: true, dieWithSource: false);
            p.CollisionRadius = CollisionRadius;
            p.StopOnTerrain = true;
            var proj = sim.LaunchProjectile(caster, this, dir, Speed, Range, duration, p);
            ActiveProjectileId = proj?.Id ?? -1;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            // Prototype spec: no damage or status effect on hit yet; emit electric impact cue for View.
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target != null ? target.Position : projectile.Position, secondaryId: CueHitUnit);
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitTerrain);
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ActiveProjectileId = -1;

        internal override void WriteState(BinaryWriter w) => w.Write(ActiveProjectileId);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => ActiveProjectileId = r.ReadInt32();

        internal override void ResetSnapshotState() => ActiveProjectileId = -1;
    }
}
