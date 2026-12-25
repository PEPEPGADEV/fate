using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>How a street prop fights: a long one reaches further, a heavy one hits harder and slower, a light one is quick.</summary>
    public sealed class LancelotPropStats
    {
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float Knockback { get; private set; }
        public float SwingTime { get; private set; }
        /// <summary>Radius of the vault's landing blow; 0 for a prop that is too small for the vault.</summary>
        public float SlamRadius { get; private set; }
        /// <summary>How far in front of his feet the head of the prop meets the ground after the vault: the middle of the blow.</summary>
        public float SlamReach { get; private set; }
        /// <summary>Radius of the two turns before a full-circle throw.</summary>
        public float SpinRadius { get; private set; }
        public float ThrowSpeed { get; private set; }
        public float ThrowDistance { get; private set; }
        public float ThrowRadius { get; private set; }
        public float ThrowKnockback { get; private set; }
        /// <summary>A crate bursts: everyone this close to the hit is struck too.</summary>
        public float SplashRadius { get; private set; }
        /// <summary>A manhole cover cuts through everyone on its way.</summary>
        public bool Pierces { get; private set; }

        public bool IsLight => SlamRadius <= 0f;

        static readonly string[] names =
        {
            null, "vending_machine", "street_lamp", "tree", "bench", "trash_bin", "tire", "crate", "hydrant", "cone", "manhole",
        };

        /// <summary>One entry per <see cref="MapPropKind"/>; a car has none.</summary>
        internal static LancelotPropStats[] LoadAll()
        {
            var all = new LancelotPropStats[names.Length];
            for (int i = 0; i < names.Length; i++)
                if (names[i] != null) all[i] = Load("lancelot_prop_" + names[i]);
            return all;
        }

        static LancelotPropStats Load(string name) => new LancelotPropStats
        {
            Reach = LancelotCommon.Value(name, "reach"),
            Angle = LancelotCommon.Value(name, "angle"),
            DamageMultiplier = LancelotCommon.Value(name, "strength_mult"),
            Knockback = LancelotCommon.Value(name, "knockback"),
            SwingTime = LancelotCommon.Value(name, "swing_time"),
            SlamRadius = LancelotCommon.Value(name, "slam_radius"),
            SlamReach = LancelotCommon.Value(name, "slam_reach"),
            SpinRadius = LancelotCommon.Value(name, "spin_radius"),
            ThrowSpeed = LancelotCommon.Value(name, "throw_speed"),
            ThrowDistance = LancelotCommon.Value(name, "throw_distance"),
            ThrowRadius = LancelotCommon.Value(name, "throw_radius"),
            ThrowKnockback = LancelotCommon.Value(name, "throw_knockback"),
            SplashRadius = LancelotCommon.Value(name, "splash_radius"),
            Pierces = LancelotCommon.Value(name, "pierces") > 0f,
        };
    }

    /// <summary>
    /// D with a weapon already in hand: the back cables tear out the nearest street prop. A club flies at the cursor and the new prop
    /// takes its place with fresh buttons; a stolen weapon stays in his hands and the prop itself is hurled.
    /// </summary>
    public sealed class LancelotHurl : Ability
    {
        public const string Name = "lancelot_cable_hurl";

        public int CombatLevel { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }

        /// <summary>The prop on the cables while he aims, then the one in flight.</summary>
        public LancelotProp Prop { get; private set; } = LancelotProp.None;

        public static LancelotHurl Of(Unit unit) => unit?.FindAbility<LancelotHurl>();

        public static LancelotHurl FromData() => new LancelotHurl
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            CombatLevel = LancelotCommon.Level(Name),
            DamageMultiplier = LancelotCommon.Value(Name, "strength_mult"),
            Knockback = LancelotCommon.Value(Name, "knockback"),
            KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
        };

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool EnablesProceduralMapClutter(Unit caster) => true;
        public override float RangeHintFor(Unit caster) => LancelotD.Of(caster)?.StatsOf(MapPropKind.Bench).ThrowDistance ?? 0f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            LancelotD.Of(caster) is LancelotD d && d.TryFindProp(sim, caster, caster.Position, out _, out _, out _);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Prop = LancelotProp.None;
            if (!LancelotD.Of(caster).TryFindProp(sim, caster, caster.Position, out int id, out var kind, out var position)) return;
            Prop = new LancelotProp(id, kind, sim.FindDynamicProp(id)?.IsSnowThemed == true);
            sim.BreakMapProp(id);
            EmitCue(sim, caster, LancelotCues.WeaponTaken, position);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Prop.IsNone) return;
            var d = LancelotD.Of(caster);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            if (d.Weapon is LancelotWeapon.None or LancelotWeapon.Club)
            {
                // A club that burned out during the cast leaves nothing to throw, the new prop is his anyway.
                Prop = d.SwapClub(caster, Prop);
                d.CooldownRemaining = MathF.Max(d.CooldownRemaining, Cooldown * caster.CooldownMultiplier);
            }
            EmitCue(sim, caster, LancelotCues.Start);
            if (Prop.IsNone) return;
            var stats = d.StatsOf(Prop.Kind);
            var p = ProjectileParams.Linear(stats.ThrowRadius, EffectiveCombatLevel(caster), destroyOnHit: !stats.Pierces);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, dir, stats.ThrowSpeed, stats.ThrowDistance, stats.ThrowDistance / stats.ThrowSpeed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (canDisplace)
                sim.ApplyKnockback(target, sim.EffectiveProjectileAttacker(projectile, source), projectile.Direction, Knockback, KnockbackDuration, source: this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => Prop = LancelotProp.None;
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => !Prop.IsNone;
        internal override void WriteState(BinaryWriter w) => Prop.Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Prop = LancelotProp.Read(r);
        internal override void ResetSnapshotState() => Prop = LancelotProp.None;
    }
}